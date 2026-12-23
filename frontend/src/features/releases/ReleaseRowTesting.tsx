/** Plan 043, S1 — a row's test result and where its fix stands, and the two things a tester does to it. */
import { Circle, CircleCheck, CircleSlash, CircleX, RotateCcw, type LucideIcon } from 'lucide-react';
import type { IssueTestState, ReleaseIssue } from '../../api/types';
import { Badge } from '../../components/kit';
import { Button, Checkbox } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { checkedSurfaceLabels, testStateLabels } from '../../lib/labels';
import { followUpOf, verdictAuthor } from './testingSummary';

const TEST_ID = 'ReleaseContents';

const LOOK: Record<IssueTestState, { Icon: LucideIcon; colour: string }> = {
  TO_TEST: { Icon: Circle, colour: 'var(--color-untested)' },
  PASSED: { Icon: CircleCheck, colour: 'var(--color-passed)' },
  FAILED: { Icon: CircleX, colour: 'var(--color-failed)' },
  RETEST: { Icon: RotateCcw, colour: 'var(--color-retest)' },
  NOT_TESTED: { Icon: CircleSlash, colour: 'var(--color-skipped)' },
};

/** What a tester may do to a row of a cut release. */
export interface RowActions {
  saving: boolean;
  recordDisabled: boolean;
  onRecord: (opener: HTMLElement) => void;
  mustTestDisabled: boolean;
  onToggleMustTest: () => void;
}

export function RowResult({ issue, saving }: { issue: ReleaseIssue; saving: boolean }) {
  const { Icon, colour } = LOOK[issue.testState];
  /* While a save is in flight the check and the status behind these are the old ones. */
  const verdict = saving || issue.verdict?.result === 'CLEARED' ? null : issue.verdict;
  const followUp = saving ? null : followUpOf(issue);

  return (
    <p className="m-0 mt-0.5 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
      <Badge tone="plain" style={{ color: colour }} data-testid={`${TEST_ID}.ResultChip`}>
        <Icon aria-hidden className="size-3" />
        {testStateLabels[issue.testState]}
      </Badge>
      {saving && <span role="status">Saving…</span>}
      {verdict && (
        <>
          {verdict.checked && <span>{checkedSurfaceLabels[verdict.checked]}</span>}
          <span>{`by ${verdictAuthor(verdict)}`}</span>
          <span>{formatDateTime(verdict.recordedAt)}</span>
        </>
      )}
      {followUp && <span className="text-ink-2">{followUp}</span>}
    </p>
  );
}

export function RowTestingButtons({ issue, actions }: { issue: ReleaseIssue; actions: RowActions }) {
  return (
    <>
      <label className="flex min-h-6 cursor-pointer items-center gap-1.5 text-[11.5px] text-ink-3 has-disabled:cursor-not-allowed">
        <Checkbox
          aria-label={`Must test: ${issue.key}`}
          checked={issue.mustTest}
          disabled={actions.mustTestDisabled}
          onCheckedChange={actions.onToggleMustTest}
          data-testid={`${TEST_ID}.MustTestToggle`}
        />
        Must test
      </label>
      <Button
        size="sm"
        aria-label={`Record verdict: ${issue.key}`}
        disabled={actions.recordDisabled || actions.saving}
        onClick={(event) => actions.onRecord(event.currentTarget)}
        data-testid={`${TEST_ID}.RecordButton`}
      >
        Record
      </Button>
    </>
  );
}
