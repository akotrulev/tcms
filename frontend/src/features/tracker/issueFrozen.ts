import type { Issue } from '../../api/types';

/** True when the issue sits in a release that is no longer open — stack and release stop editing. */
export function isFrozen(issue: Pick<Issue, 'release'>): boolean {
  return issue.release != null && issue.release.status !== 'OPEN';
}
