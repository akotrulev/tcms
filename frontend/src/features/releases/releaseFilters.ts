/** Plans 041 S2 and 043 S1 — the release page's filters: read from the address, applied to the contents. */
import type {
  AreaTestState,
  IssueTestState,
  ReleaseContents,
  ReleaseIssue,
  UserRef,
} from '../../api/types';
import { areaTestStateLabels, testStateLabels } from '../../lib/labels';
import { listedId, releaseAreaAt } from './releaseGroups';
import { isMustTest } from './testingSummary';

/** The audience or area filter's "No audience" / "No area". */
export const NONE = 'none';
export const MINE = 'mine';
export const NOBODY = 'nobody';

export const FILTER_PARAMS = [
  'audience',
  'area',
  'owner',
  'state',
  'result',
  'mustTest',
  'q',
] as const;

export interface ReleaseFilters {
  audience: string | null;
  area: string | null;
  /** {@link MINE}, {@link NOBODY} or a person's id. */
  owner: string | null;
  areaState: AreaTestState | null;
  result: IssueTestState | null;
  mustTest: boolean;
  query: string;
}

/**
 * The filters in the address. An audience or area the release no longer lists is dropped: its select
 * would read "All" while hiding everything.
 */
export function readFilters(
  params: URLSearchParams,
  contents?: Pick<ReleaseContents, 'audiences' | 'areas'>,
): ReleaseFilters {
  const listed = (value: string | null, list?: readonly { id: string }[]) =>
    value && (!list || value === NONE || listedId(list, value) !== null) ? value : null;
  const memberOf = <T extends string>(labels: Record<T, string>, value: string | null) =>
    value !== null && Object.hasOwn(labels, value) ? (value as T) : null;

  return {
    audience: listed(params.get('audience'), contents?.audiences),
    area: listed(params.get('area'), contents?.areas),
    owner: params.get('owner') || null,
    areaState: memberOf(areaTestStateLabels, params.get('state')),
    result: memberOf(testStateLabels, params.get('result')),
    mustTest: params.get('mustTest') === 'true',
    query: params.get('q') ?? '',
  };
}

export function isFiltering({ query, mustTest, ...chosen }: ReleaseFilters): boolean {
  return mustTest || query.trim() !== '' || Object.values(chosen).some((value) => value !== null);
}

/** The issues every filter lets through, in the order they arrive. The search is over key, title and summary. */
export function filterIssues(
  contents: ReleaseContents,
  filters: ReleaseFilters,
  me: string | undefined,
): ReleaseIssue[] {
  const wanted = filters.query.trim().toLowerCase();

  return contents.issues.filter((issue) => {
    const audienceId = listedId(contents.audiences, issue.audienceId);
    const areaId = listedId(contents.areas, issue.areaId);
    const held = releaseAreaAt(contents, areaId, issue.part);
    const ownerId = held?.owner?.id ?? null;

    return (
      (filters.audience === null || filters.audience === (audienceId ?? NONE))
      && (filters.area === null || filters.area === (areaId ?? NONE))
      && ownedAs(filters.owner, ownerId, me)
      && (filters.areaState === null || filters.areaState === held?.testState)
      && (filters.result === null || filters.result === issue.testState)
      && (!filters.mustTest || isMustTest(issue))
      && [issue.key, issue.title, issue.summary ?? ''].some((text) =>
        text.toLowerCase().includes(wanted),
      )
    );
  });
}

function ownedAs(wanted: string | null, ownerId: string | null, me: string | undefined): boolean {
  if (wanted === null) return true;
  if (wanted === NOBODY) return ownerId === null;
  if (wanted === MINE) return ownerId !== null && ownerId === me;
  return ownerId === wanted;
}

/**
 * Who a person picker offers: the project's members, and anybody who still owns an area after
 * leaving it. By name, then id.
 */
export function peopleOf(
  members: readonly UserRef[],
  releaseAreas: ReleaseContents['releaseAreas'],
): UserRef[] {
  const byId = new Map<string, UserRef>();
  for (const person of [...releaseAreas.flatMap((entry) => entry.owner ?? []), ...members]) {
    byId.set(person.id, person);
  }
  return [...byId.values()].sort(
    (a, b) => a.displayName.localeCompare(b.displayName) || a.id.localeCompare(b.id),
  );
}
