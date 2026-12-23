/**
 * Plan 043 D6: what the release page counts, over the contents it was served. Pure; the server's own
 * counts and refusals decide, these draw the page and follow a saved verdict at once.
 */
import type {
  AreaTestState,
  IssueTestState,
  ReleaseContents,
  ReleaseIssue,
  ReleaseTesting,
  TestVerdictSummary,
} from '../../api/types';
import { testMergeWaitingLabels } from '../../lib/labels';
import { listedId, releaseAreaAt } from './releaseGroups';

/** The counts by test state, named as the contract's `ReleaseTesting` names them. */
export type TestCounts = Pick<
  ReleaseTesting,
  'passed' | 'failed' | 'retest' | 'notTested' | 'toTest'
>;

/** The order counts are read in. */
export const COUNTED: readonly { field: keyof TestCounts; state: IssueTestState }[] = [
  { field: 'passed', state: 'PASSED' },
  { field: 'failed', state: 'FAILED' },
  { field: 'retest', state: 'RETEST' },
  { field: 'notTested', state: 'NOT_TESTED' },
  { field: 'toTest', state: 'TO_TEST' },
];

export function countStates(issues: readonly Pick<ReleaseIssue, 'testState'>[]): TestCounts {
  const counts: TestCounts = { passed: 0, failed: 0, retest: 0, notTested: 0, toTest: 0 };
  for (const { field, state } of COUNTED) {
    counts[field] = issues.filter((issue) => issue.testState === state).length;
  }
  return counts;
}

/** What is neither passed nor failed: still to test, to test again, or left untested. */
export function leftOf({ toTest, retest, notTested }: TestCounts): number {
  return toTest + retest + notTested;
}

/** Who a verdict is by: a run records in the name of the person whose assistant ran it (plan 045). */
export function verdictAuthor({
  recordedBy,
  byRun,
  runNumber,
}: Pick<TestVerdictSummary, 'recordedBy' | 'byRun' | 'runNumber'>): string {
  return byRun
    ? `${recordedBy.displayName}’s assistant, run ${runNumber}`
    : recordedBy.displayName;
}

/** A story is must-test when it or a task listed under it is. */
export function isMustTest(issue: Pick<ReleaseIssue, 'mustTest' | 'tasks'>): boolean {
  return issue.mustTest || issue.tasks.some((task) => task.mustTest);
}

const byNumber = (a: string, b: string) => a.localeCompare(b, 'en', { numeric: true });

/** The must-test issues that have not passed: what stops the close. */
export function blockingKeys(issues: readonly ReleaseIssue[]): string[] {
  return issues
    .filter((issue) => isMustTest(issue) && issue.testState !== 'PASSED')
    .map((issue) => issue.key)
    .sort(byNumber);
}

/**
 * The keys one press copies, in number order: every passed one, or every failed and ready-to-re-test
 * one — the carried-over ones of a closed release included.
 */
export function keysToCopy(
  contents: Pick<ReleaseContents, 'issues' | 'carried'>,
  which: 'passed' | 'failed',
): string[] {
  if (which === 'passed') {
    return contents.issues
      .filter((issue) => issue.testState === 'PASSED')
      .map((issue) => issue.key)
      .sort(byNumber);
  }
  return [
    ...contents.issues
      .filter((issue) => issue.testState === 'FAILED' || issue.testState === 'RETEST')
      .map((issue) => issue.key),
    ...contents.carried.map((issue) => issue.key),
  ].sort(byNumber);
}

/** A release closed by import has no production mark and no verdict, so it has nothing to count. */
export function hasTesting(
  contents: Pick<ReleaseContents, 'status' | 'productionAt' | 'issues' | 'carried'>,
): boolean {
  return (
    contents.status === 'CUT'
    || contents.productionAt !== null
    || contents.carried.length > 0
    || contents.issues.some((issue) => issue.verdict !== null)
  );
}

export function areasTested({ releaseAreas }: Pick<ReleaseContents, 'releaseAreas'>): {
  tested: number;
  total: number;
} {
  return {
    tested: releaseAreas.filter((area) => area.testState === 'TESTED').length,
    total: releaseAreas.length,
  };
}

export interface OwnedArea {
  key: string;
  name: string;
  testState: AreaTestState;
}

export interface OwnerSummary {
  /** Null is the areas nobody owns. */
  ownerId: string | null;
  name: string;
  areas: OwnedArea[];
  counts: TestCounts;
}

/** Each owner's areas and issues, by name, the areas nobody owns last. */
export function byOwner(
  contents: Pick<ReleaseContents, 'areas' | 'releaseAreas' | 'issues'>,
): OwnerSummary[] {
  const owners = new Map<string | null, { name: string; areas: OwnedArea[] }>();
  for (const area of contents.releaseAreas) {
    const ownerId = area.owner?.id ?? null;
    const owner = owners.get(ownerId) ?? { name: area.owner?.displayName ?? 'Nobody', areas: [] };
    owners.set(ownerId, owner);
    const name = contents.areas.find((entry) => entry.id === area.areaId)?.name ?? 'No area';
    const split = contents.releaseAreas.filter((entry) => entry.areaId === area.areaId).length > 1;
    owner.areas.push({
      key: `${area.areaId}:${area.part}`,
      name: split ? `${name}, part ${area.part}` : name,
      testState: area.testState,
    });
  }

  const ownerOf = (issue: ReleaseIssue) =>
    releaseAreaAt(contents, listedId(contents.areas, issue.areaId), issue.part)?.owner?.id ?? null;

  return [...owners]
    .map(([ownerId, owner]) => ({
      ownerId,
      ...owner,
      counts: countStates(contents.issues.filter((issue) => ownerOf(issue) === ownerId)),
    }))
    .sort(
      (a, b) =>
        Number(a.ownerId === null) - Number(b.ownerId === null)
        || a.name.localeCompare(b.name)
        || (a.ownerId ?? '').localeCompare(b.ownerId ?? ''),
    );
}

/** What a row says beyond its result: where a failed issue's fix stands. */
export function followUpOf({
  testState,
  mergeWaiting,
  status,
}: Pick<ReleaseIssue, 'testState' | 'mergeWaiting' | 'status'>): string | null {
  if (testState === 'RETEST') return 'Fix merged, ready to re-test';
  if (testState !== 'FAILED') return null;
  if (mergeWaiting !== null) return testMergeWaitingLabels[mergeWaiting];
  return status.kind === 'DONE' ? 'Still marked done' : null;
}
