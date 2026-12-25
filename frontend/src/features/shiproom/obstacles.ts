/**
 * Plan 051, AC19: what stands between a release and its cut, in the order the criterion lists it —
 * blocked, failing, to test, no test case, not built — so the gravest is first and not the most
 * numerous. A kind that counts nothing is left out. Each opens the stories it counts. The stories
 * not built open the release page, whose Targeting list is exactly them: the Board has no chip for
 * them.
 */
import type { ProofIssue, ReleaseProof } from '../../api/types';
import { plural } from '../../lib/format';
import { boardPath, proofPath, releasePath } from './shipPaths';

export type ObstacleKind = 'BLOCKED' | 'FAILING' | 'TO_TEST' | 'NO_CASE' | 'NOT_BUILT';

export interface Obstacle {
  kind: ObstacleKind;
  count: number;
  title: string;
  issueKeys: string[];
  action: string;
  to: string;
}

export function obstaclesOf(proof: ReleaseProof): Obstacle[] {
  const { totals, issues, projectId, stackId, releaseId } = proof;
  const keys = (test: (issue: ProofIssue) => boolean) => issues.filter(test).map((row) => row.key);
  const stories = (count: number, one: string, many: string) =>
    `${plural(count, 'story')} ${count === 1 ? one : many}`;
  const notBuilt = totals.issues - totals.built;

  const all: Obstacle[] = [
    {
      kind: 'BLOCKED',
      count: totals.blocked,
      title: stories(totals.blocked, 'is blocked', 'are blocked'),
      issueKeys: keys((row) => row.blocked),
      action: 'See the blocked stories',
      to: boardPath(projectId, stackId, 'blocked'),
    },
    {
      kind: 'FAILING',
      count: totals.failing,
      title: stories(totals.failing, 'is failing', 'are failing'),
      issueKeys: keys((row) => row.proof === 'FAILING'),
      action: 'See the failures',
      to: proofPath(projectId, stackId),
    },
    {
      kind: 'TO_TEST',
      count: totals.toTest,
      title: stories(totals.toTest, 'is still to test', 'are still to test'),
      issueKeys: keys((row) => row.proof === 'TO_TEST'),
      action: 'See what is to test',
      to: boardPath(projectId, stackId, 'to-test'),
    },
    {
      kind: 'NO_CASE',
      count: totals.noCases,
      title: stories(totals.noCases, 'has no test case', 'have no test case'),
      issueKeys: keys((row) => row.proof === 'NO_CASES'),
      action: 'See stories with no case',
      to: boardPath(projectId, stackId, 'no-case'),
    },
    {
      kind: 'NOT_BUILT',
      count: notBuilt,
      title: stories(notBuilt, 'is not built', 'are not built'),
      issueKeys: keys((row) => row.releaseState !== 'IN'),
      action: 'See what is not built',
      to: releasePath(projectId, releaseId),
    },
  ];

  return all.filter((obstacle) => obstacle.count > 0);
}
