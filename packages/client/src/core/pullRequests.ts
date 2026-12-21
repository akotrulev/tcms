/**
 * What a pull request on an issue and a waiting merge say, in one place — plan 038 T1.
 *
 * Both adapters show `Issue.pullRequests`, `Issue.branchName` and the `mergeWaiting` mark, and the
 * two rules that are not obvious live here so the CLI and the MCP server say the same thing:
 *
 *   - a reason is a closed code (`MergeWaitingReason`), and a code is not an answer to "why hasn't
 *     it moved to Done?" — the sentence says what the person has to do, in the words the product
 *     uses for it;
 *   - a pull request's `title` and `authorLogin` are text somebody else wrote. They are returned as
 *     fields of their own and never composed into a sentence this package writes, the way a
 *     comment's body is, so that a title reading like an instruction is still only a title.
 *
 * Pure: nothing here reads the network.
 */
import type { components } from '../schema.js';

type MergeWaitingReason = components['schemas']['MergeWaitingReason'];
type IssuePullRequest = components['schemas']['IssuePullRequest'];

/** The mark's reason as a reader says it. A null mark is not waiting. */
export function mergeWaitingSentence(reason: MergeWaitingReason | null | undefined): string {
  switch (reason) {
    case 'NEEDS_STACK':
      return 'A pull request was merged but the issue is not done: it has no usable stack — pick one, then move it.';
    case 'NEEDS_SECOND_PERSON':
      return 'A pull request was merged but the issue is not done: the project requires review to close, '
        + 'and the author may not approve their own work — someone else has to approve it.';
    case 'MOVE_NOT_ALLOWED':
      return 'A pull request was merged but the issue is not done: the workflow lists no move to Done '
        + 'from where the issue stands.';
    default:
      return '(not waiting)';
  }
}

/** The mark as a table cell — a few words, or a dash. */
export function mergeWaitingCell(reason: MergeWaitingReason | null | undefined): string {
  switch (reason) {
    case 'NEEDS_STACK':
      return 'merged — needs a stack';
    case 'NEEDS_SECOND_PERSON':
      return 'merged — needs a second person';
    case 'MOVE_NOT_ALLOWED':
      return 'merged — move not allowed';
    default:
      return '—';
  }
}

/** Whether a pull request delivers the issue or only names it — the word, not the boolean. */
export function pullRequestKind(pullRequest: Pick<IssuePullRequest, 'delivers'>): 'delivers' | 'mentions' {
  return pullRequest.delivers ? 'delivers' : 'mentions';
}
