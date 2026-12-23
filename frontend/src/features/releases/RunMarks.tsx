/**
 * Plan 045, S1 — what the newest finished runbook run said of an issue, apart from its verdict, and
 * whether it waits for a person's check. {@link OutcomeMark} is how every screen writes an outcome.
 */
import { CircleCheck, CircleSlash, CircleX, Clock, type LucideIcon } from 'lucide-react';
import type { RunIssueResult, RunMark, RunResultOutcome } from '../../api/types';
import { Badge } from '../../components/kit';
import { runOutcomeLabels, runWaitingReasonLabels, verdictResultLabels } from '../../lib/labels';

const TEST_ID = 'ReleaseContents';

/** An issue's outcome (`PASS`) and one test's (`PASSED`) read in the same words and colours. */
type Outcome = RunIssueResult | RunResultOutcome;

const PASSED = { Icon: CircleCheck, colour: 'var(--color-passed)' };
const FAILED = { Icon: CircleX, colour: 'var(--color-failed)' };
const NOT_RUN = { Icon: CircleSlash, colour: 'var(--color-skipped)' };

const LOOK: Record<Outcome, { Icon: LucideIcon; colour: string; label: string }> = {
  PASS: { ...PASSED, label: verdictResultLabels.PASS },
  PASSED: { ...PASSED, label: runOutcomeLabels.PASSED },
  FAIL: { ...FAILED, label: verdictResultLabels.FAIL },
  FAILED: { ...FAILED, label: runOutcomeLabels.FAILED },
  NOT_TESTED: { ...NOT_RUN, label: verdictResultLabels.NOT_TESTED },
  NOT_RUN: { ...NOT_RUN, label: runOutcomeLabels.NOT_RUN },
};

export function OutcomeMark({
  outcome,
  run,
  testId,
}: {
  outcome: Outcome;
  /** Names the run before the outcome: "Run 3: Failed". */
  run?: number;
  testId?: string;
}) {
  const { Icon, colour, label } = LOOK[outcome];

  return (
    <Badge tone="plain" style={{ color: colour }} data-testid={testId}>
      <Icon aria-hidden className="size-3" />
      {run === undefined ? label : `Run ${run}: ${label}`}
    </Badge>
  );
}

export function RunMarks({ mark, saving }: { mark: RunMark; saving: boolean }) {
  return (
    <p className="m-0 mt-0.5 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-2">
      <OutcomeMark outcome={mark.result} run={mark.number} testId={`${TEST_ID}.RunChip`} />
      {mark.failedRun && (
        <OutcomeMark
          outcome="FAIL"
          run={mark.failedRun.number}
          testId={`${TEST_ID}.FailedRunChip`}
        />
      )}
      {/* While a verdict is on its way the answer to "does it wait" is not known. */}
      {mark.waiting && !saving && (
        <span className="flex items-center gap-1" data-testid={`${TEST_ID}.WaitingMark`}>
          <Clock aria-hidden className="size-3 text-[color:var(--color-retest)]" />
          {`Waiting for your check: ${runWaitingReasonLabels[mark.waiting]}`}
        </span>
      )}
    </p>
  );
}
