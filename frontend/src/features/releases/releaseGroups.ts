import type { ReleaseArea, ReleaseContents, ReleaseIssue } from '../../api/types';

/** The issues of one part of an area, within one audience. */
export interface PartGroup {
  part: number;
  issues: ReleaseIssue[];
}

export interface AreaGroup {
  /** Null is "No area". */
  areaId: string | null;
  name: string;
  issues: ReleaseIssue[];
  /** The same issues by part, ascending. */
  parts: PartGroup[];
}

export interface AudienceGroup {
  /** Null is "No audience". */
  audienceId: string | null;
  name: string;
  count: number;
  areas: AreaGroup[];
}

/**
 * A release's issues by audience and then by area (AC9): the order of the project's lists, **No
 * audience** and **No area** last, an empty group left out. An id the lists do not name counts as
 * none, so a retired area's issues are under "No area". Issues keep the order they arrive in.
 */
export function byAudienceAndArea(
  contents: Pick<ReleaseContents, 'audiences' | 'areas'>,
  issues: readonly ReleaseIssue[],
): AudienceGroup[] {
  const audiences = [...contents.audiences, { id: null, name: 'No audience' }];
  const areas = [...contents.areas, { id: null, name: 'No area' }];
  return audiences.flatMap((audience) => {
    const mine = issues.filter(
      (issue) => listedId(contents.audiences, issue.audienceId) === audience.id,
    );
    if (mine.length === 0) return [];
    return [
      {
        audienceId: audience.id,
        name: audience.name,
        count: mine.length,
        areas: areas.flatMap((area) => {
          const held = mine.filter((issue) => listedId(contents.areas, issue.areaId) === area.id);
          return held.length === 0
            ? []
            : [{ areaId: area.id, name: area.name, issues: held, parts: byPart(held) }];
        }),
      },
    ];
  });
}

function byPart(issues: readonly ReleaseIssue[]): PartGroup[] {
  return ascending(issues.map((issue) => issue.part)).map((part) => ({
    part,
    issues: issues.filter((issue) => issue.part === part),
  }));
}

const ascending = (parts: readonly number[]) => [...new Set(parts)].sort((a, b) => a - b);

/** The id if the list names it, else null: what an issue's area or audience reads as. */
export function listedId(list: readonly { id: string }[], id: string | null): string | null {
  return id !== null && list.some((entry) => entry.id === id) ? id : null;
}

/** The owner and name of one area, or one part of it. An open release has none. */
export function releaseAreaAt(
  contents: Pick<ReleaseContents, 'releaseAreas'>,
  areaId: string | null,
  part: number,
): ReleaseArea | undefined {
  return contents.releaseAreas.find((entry) => entry.areaId === areaId && entry.part === part);
}

/**
 * Every part an area has in the release, ascending: those with a release area and those an issue
 * reads as. A part left empty is removed and the others keep their numbers, so there can be gaps.
 */
export function partNumbers(
  contents: Pick<ReleaseContents, 'areas' | 'releaseAreas' | 'issues'>,
  areaId: string | null,
): number[] {
  return ascending([
    ...contents.releaseAreas.filter((entry) => entry.areaId === areaId).map((entry) => entry.part),
    ...contents.issues
      .filter((issue) => listedId(contents.areas, issue.areaId) === areaId)
      .map((issue) => issue.part),
  ]);
}

/** How many issues each area holds, across the audiences: what the split at the cut is over. */
export function areaTotals(groups: readonly AudienceGroup[]): Map<string | null, number> {
  const totals = new Map<string | null, number>();
  for (const area of groups.flatMap((group) => group.areas)) {
    totals.set(area.areaId, (totals.get(area.areaId) ?? 0) + area.issues.length);
  }
  return totals;
}

/**
 * The fewest parts an area of this size is split into, or null when it stays whole. A floor and not
 * the figure: the cut keeps the issues of one parent together, and the preview names no parent.
 */
export function partsAtLeast(count: number, limit: number | null): number | null {
  return limit === null || count <= limit ? null : Math.ceil(count / limit);
}

/** The things worth a look before cutting (AC5). None of them blocks it. */
export const cutLooks = [
  {
    key: 'no-area',
    testId: 'NoArea',
    label: 'No area',
    matches: (issue: ReleaseIssue) => issue.areaId === null,
  },
  {
    key: 'no-audience',
    testId: 'NoAudience',
    label: 'No audience',
    matches: (issue: ReleaseIssue) => issue.audienceId === null,
  },
  {
    key: 'unconfirmed',
    testId: 'Unconfirmed',
    label: 'Unconfirmed values',
    matches: (issue: ReleaseIssue) => issue.suggested.length > 0,
  },
  {
    key: 'proposed-area',
    testId: 'ProposedArea',
    label: 'Proposed area',
    matches: (issue: ReleaseIssue) => issue.proposedArea !== null,
  },
  {
    key: 'unsorted',
    testId: 'Unsorted',
    label: 'Waiting to be sorted',
    matches: (issue: ReleaseIssue) => issue.sortingPending,
  },
] as const;
