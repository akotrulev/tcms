/**
 * Stacks and releases by the words a person types — plan 036 T1.
 *
 * A release belongs to a **stack** and a version is unique only *within* one (Backend and Frontend
 * may both ship `1.0.0`), so a version alone no longer names a release. Both adapters therefore
 * take `STACK [VERSION]`, and the rules for resolving them live here once: the CLI's `release show`
 * and the MCP's `tcms_read_release` must refuse the same mistake with the same sentence.
 *
 * Everything here is pure. The adapter makes the two reads (`GET …/stacks`, `GET …/releases`) and
 * hands the rows over, which keeps the refusals testable without a transport and keeps the one
 * decision that is not obvious — what an issue's `release` word means — in a single table.
 */
import { TcmsClientError } from '../errors.js';
import type { components } from '../schema.js';

type Stack = components['schemas']['Stack'];
type ReleaseSummary = components['schemas']['ReleaseSummary'];

/** A stack's name is unique per project in any case, so a case-insensitive match is unambiguous. */
function sameName(left: string, right: string): boolean {
  return left.trim().toLowerCase() === right.trim().toLowerCase();
}

/** What the project has, for a refusal: a caller who mistyped needs the list, not the apology. */
function namesOf(stacks: readonly Stack[]): string {
  return stacks.map((row) => row.name).join(', ') || '(none — a Manager adds one with tcms stack add)';
}

/**
 * The stack a caller named — by NAME, case-insensitively.
 *
 * A model handed a bare UUID field invents one, and a name that matches nothing would otherwise
 * read as *an empty stack* rather than as a mistake, so an unknown name is refused with the list.
 * A UUID is still accepted because `GET …/stacks` rows carry one and a script may hold it.
 */
export function stackNamed(stacks: readonly Stack[], wanted: string): Stack {
  const found = stacks.find((row) => sameName(row.name, wanted) || row.id === wanted);
  if (!found) {
    throw new TcmsClientError(
      `No stack '${wanted}' in this project. It has: ${namesOf(stacks)}.`,
    );
  }
  return found;
}

/** Whether a stack word clears the stack: null (the MCP) or `none` (a flag cannot carry null). */
export function clearsStack(wanted: string | null): boolean {
  return wanted === null || wanted.trim().toLowerCase() === 'none';
}

/**
 * The stack to set on an issue: an active one by name, or `null` for none.
 *
 * `none` is the CLI's spelling of null (a flag cannot carry one) and the MCP sends a real null, so
 * both arrive here as `null`. An archived stack is refused here, naming the active ones, because the
 * server's `stack-archived` would say what is wrong but not what to type instead.
 */
export function stackToSet(
  stacks: readonly Stack[],
  wanted: string | null,
): { id: string; name: string } | null {
  if (wanted === null || clearsStack(wanted)) return null;

  const found = stackNamed(stacks, wanted);
  if (found.archivedAt !== null) {
    const active = stacks.filter((row) => row.archivedAt === null);
    throw new TcmsClientError(
      `Stack '${found.name}' is archived and cannot be set on an issue. The active stacks are: `
        + `${namesOf(active)}.`,
    );
  }
  return { id: found.id, name: found.name };
}

/**
 * The release of `stack` a caller meant: its open one with no version, otherwise that version.
 *
 * `releases` is the project's list narrowed to the stack. The refusal lists the stack's versions,
 * because a version is text a person typed and a typo is the expected input.
 */
export function releaseOfStack(
  stack: Stack,
  releases: readonly ReleaseSummary[],
  version: string | undefined,
): ReleaseSummary {
  const mine = releases.filter((row) => row.stackId === stack.id);

  if (version === undefined) {
    // `openRelease` is null exactly while the stack is archived; there is then nothing to default to.
    const open = mine.find((row) => row.status === 'OPEN');
    if (!open) {
      throw new TcmsClientError(
        `Stack '${stack.name}' has no open release (it is archived). Name a version: `
          + `${mine.map((row) => row.version).join(', ') || '(none — it has no releases)'}.`,
      );
    }
    return open;
  }

  const found = mine.find(
    (row) => sameName(row.version, version) || row.id === version,
  );
  if (!found) {
    throw new TcmsClientError(
      `No release '${version}' in stack '${stack.name}'. It has: `
        + `${mine.map((row) => row.version).join(', ') || '(none)'}.`,
    );
  }
  return found;
}

/**
 * The three words an issue's release takes on this surface, and the calls each one spells.
 *
 * The contract's `IssueUpdate.release` is `TARGET | NONE` — **`in` is not a value of it**, because
 * moving work into the release is its own operation (`POST /issues/{key}/release/include`, which F5's
 * merge will call too), and so is moving it back (`…/release/exclude`). One word on the surface is
 * therefore up to two calls, and {@link releasePlanFor} is the only place that says which.
 */
export const RELEASE_WORDS = ['target', 'in', 'none'] as const;
export type ReleaseWord = (typeof RELEASE_WORDS)[number];

/** The word, lower-cased, or a refusal naming the three. `null` is `none` (the MCP's spelling). */
export function releaseWordOf(value: string | null): ReleaseWord {
  if (value === null) return 'none';

  const word = value.trim().toLowerCase();
  if ((RELEASE_WORDS as readonly string[]).includes(word)) return word as ReleaseWord;

  throw new TcmsClientError(
    `Release '${value}' is not one of: ${RELEASE_WORDS.join(', ')}. `
      + '`target` plans the issue for its stack\'s open release, `in` says the work is in it, '
      + '`none` takes it off. A version is not named — the release is always the stack\'s open one.',
  );
}

/** What to send for one release word. */
export interface ReleasePlan {
  /** The `release` field of the create or PATCH body, when one is sent. */
  readonly intent: 'TARGET' | 'NONE' | undefined;
  /** Whether `POST …/release/include` follows the write. */
  readonly include: boolean;
  /** Whether `POST …/release/exclude` follows it — an update only; a new issue is in nothing. */
  readonly exclude: boolean;
}

/**
 * The calls one word spells.
 *
 * - `target` — `release: TARGET`, then exclude. The PATCH alone leaves an issue that is already in
 *   the release **in** it ("an issue already in it stays in"), and a person who says `target` means
 *   *planned for it, work not yet in*. Exclude answers `200` unchanged for an issue that is only
 *   targeting, so sending it always costs no read of the issue's current state and is idempotent.
 * - `in` — the include call alone: it targets the open release first when the issue is not already
 *   targeting it, so a PATCH of `TARGET` before it would change nothing the include does not.
 * - `none` — `release: NONE`: leave the release entirely.
 */
export function releasePlanFor(word: ReleaseWord): ReleasePlan {
  if (word === 'in') return { intent: undefined, include: true, exclude: false };
  if (word === 'target') return { intent: 'TARGET', include: false, exclude: true };
  return { intent: 'NONE', include: false, exclude: false };
}
