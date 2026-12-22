/**
 * A release's contents as its page reads them, and what `setReleaseArea` must be sent — plan 041 T1.
 *
 * Both adapters group one `ReleaseContents` the same way (audience, then area, then part) and both
 * must state an area's owner **and** name on every write, because `ReleaseAreaInput` is the two "as
 * they should now be" and has no "leave it alone". Pure: nothing here reads the network.
 */
import { TcmsClientError } from '../errors.js';
import type { components } from '../schema.js';

type Contents = components['schemas']['ReleaseContents'];
type ReleaseIssue = components['schemas']['ReleaseIssue'];
type ReleaseArea = components['schemas']['ReleaseArea'];
type UserRef = components['schemas']['UserRef'];

/** One part of one area, within one audience. `area: null` is "No area". */
export interface ContentsGroup {
  readonly areaId: string | null;
  readonly area: string | null;
  readonly part: number;
  /** The area's highest part number across the release, so `part` reads as "part n of m". */
  readonly parts: number;
  readonly name: string | null;
  readonly owner: UserRef | null;
  readonly issues: readonly ReleaseIssue[];
}

/** `audience: null` is "No audience". */
export interface ContentsAudience {
  readonly audienceId: string | null;
  readonly audience: string | null;
  readonly issueCount: number;
  readonly groups: readonly ContentsGroup[];
}

/**
 * Audiences in the answer's order with "No audience" after them, and within each the areas in the
 * answer's order with "No area" last, parts ascending. An empty group is not listed.
 *
 * An id the answer does not name falls into the "No" group rather than out of the list: every issue
 * of the release is in exactly one group.
 */
export function groupContents(contents: Contents): ContentsAudience[] {
  const areaIds = new Set(contents.areas.map((area) => area.id));
  const audienceIds = new Set(contents.audiences.map((audience) => audience.id));
  const areaOf = (id: string | null) => (id !== null && areaIds.has(id) ? id : null);
  const audienceOf = (id: string | null) => (id !== null && audienceIds.has(id) ? id : null);

  const partsOf = (areaId: string | null) => Math.max(
    1,
    ...contents.issues.filter((issue) => areaOf(issue.areaId) === areaId).map((issue) => issue.part),
    ...contents.releaseAreas.filter((row) => row.areaId === areaId).map((row) => row.part),
  );

  const audiences = [...contents.audiences, { id: null, name: null }];
  const areas = [...contents.areas, { id: null, name: null }];

  return audiences.flatMap((audience) => {
    const mine = contents.issues.filter((issue) => audienceOf(issue.audienceId) === audience.id);
    if (mine.length === 0) return [];

    const groups = areas.flatMap((area) => {
      const inArea = mine.filter((issue) => areaOf(issue.areaId) === area.id);
      return [...new Set(inArea.map((issue) => issue.part))]
        .sort((left, right) => left - right)
        .map((part) => {
          const row = releaseAreaAt(contents, area.id, part);
          return {
            areaId: area.id,
            area: area.name,
            part,
            parts: partsOf(area.id),
            name: row?.name ?? null,
            owner: row?.owner ?? null,
            issues: inArea.filter((issue) => issue.part === part),
          };
        });
    });

    return [{ audienceId: audience.id, audience: audience.name, issueCount: mine.length, groups }];
  });
}

export function releaseAreaAt(
  contents: Contents,
  areaId: string | null,
  part: number,
): ReleaseArea | undefined {
  return contents.releaseAreas.find((row) => row.areaId === areaId && row.part === part);
}

/**
 * The `PUT …/areas` body: what the caller changed, and the current value of what they did not.
 *
 * `undefined` means "leave it", `null` clears. An area with no row yet has nothing to keep.
 */
export function releaseAreaBody(
  current: ReleaseArea | undefined,
  areaId: string | null,
  part: number,
  change: {
    ownerId?: string | null | undefined;
    name?: string | null | undefined;
    /** **Start testing** (plan 043). Sent only when true: absent and false both leave it alone. */
    started?: boolean | undefined;
  },
): components['schemas']['ReleaseAreaInput'] {
  return {
    areaId,
    part,
    ownerId: change.ownerId === undefined ? current?.owner?.id ?? null : change.ownerId,
    name: change.name === undefined ? current?.name ?? null : change.name,
    ...(change.started ? { started: true } : {}),
  };
}

/**
 * The verdict an issue carries now, or null. A `CLEARED` row is still served, for the id a next
 * verdict replaces (plan 043 D16); it is not a result.
 */
export function currentVerdict(issue: ReleaseIssue): ReleaseIssue['verdict'] {
  return issue.verdict?.result === 'CLEARED' ? null : issue.verdict;
}

/**
 * The keys that passed, and those that failed — ready to re-test among them — each in number order.
 * Of the whole release; a task is tested with its story and has no state of its own.
 */
export function testKeys(contents: Contents): { passed: string[]; failed: string[] } {
  const number = (key: string) => Number(key.slice(key.lastIndexOf('-') + 1));
  const inState = (...states: ReleaseIssue['testState'][]) => contents.issues
    .filter((issue) => states.includes(issue.testState))
    .map((issue) => issue.key)
    .sort((left, right) => number(left) - number(right));

  return { passed: inState('PASSED'), failed: inState('FAILED', 'RETEST') };
}

/**
 * The owner to set, from a display name, an email or a user id; `null` or `none` clears.
 *
 * A name two members share is refused with their emails: picking the first would hand the area to a
 * person nobody named. An id outside the list is passed through for the server to judge.
 */
export function releaseOwnerToSet(members: readonly UserRef[], wanted: string | null): string | null {
  if (wanted === null) return null;

  const word = wanted.trim().toLowerCase();
  const found = members.filter(
    (row) => row.id === wanted
      || row.email.toLowerCase() === word
      || row.displayName.toLowerCase() === word,
  );
  if (found.length === 1) return found[0]!.id;
  if (found.length > 1) {
    throw new TcmsClientError(
      `More than one member is called '${wanted}'. Name one by email: `
        + `${found.map((row) => row.email).join(', ')}.`,
    );
  }
  if (word === 'none' || word === '') return null;
  if (/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(wanted)) return wanted;

  throw new TcmsClientError(
    `Nobody called '${wanted}' holds a grant on this project. It has: `
      + `${members.map((row) => row.displayName).join(', ') || '(nobody)'}.`,
  );
}
