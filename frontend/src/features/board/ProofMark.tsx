import { CircleCheck, CircleDashed, CircleX, TriangleAlert } from 'lucide-react';
import type { ProofIssue } from '../../api/types';
import { cn } from '../../lib/cn';
import { proofStateLabels } from '../../lib/labels';
import { casesToRun } from '../runs/useStartTesting';
import { isReadyToTest } from './boardChips';

const LOOK = {
  PROVEN: { Icon: CircleCheck, ink: 'text-[color:var(--color-passed)]' },
  FAILING: { Icon: CircleX, ink: 'text-[color:var(--color-failed)]' },
  TO_TEST: { Icon: CircleDashed, ink: 'text-steel' },
  NO_CASES: { Icon: TriangleAlert, ink: 'text-[color:var(--color-warning)]' },
} as const;

/**
 * Where a story's tests stand for its open release (plan 051, S3): one mark, in words beside an
 * icon, so that colour is never the only signal.
 */
export function ProofMark({ issue, testId }: { issue: ProofIssue; testId: string }) {
  const { Icon, ink } = LOOK[issue.proof];

  return (
    <span data-testid={testId} className="inline-flex items-center gap-1 font-medium text-ink-2">
      <Icon aria-hidden className={cn('size-3 flex-none', ink)} />
      <span>{wordsFor(issue)}</span>
    </span>
  );
}

function wordsFor(issue: ProofIssue): string {
  if (issue.proof === 'FAILING') {
    return `${issue.cases.filter((linked) => linked.outcome === 'FAILED').length} failing`;
  }
  if (issue.proof !== 'TO_TEST') return proofStateLabels[issue.proof];

  const toRun = casesToRun(issue).length;
  /* Every case passed, and the story is still to test because it is not in the release. */
  if (toRun === 0) return 'All passed, not built';
  return isReadyToTest(issue) ? `${toRun} to test · Ready to test` : `${toRun} to test`;
}
