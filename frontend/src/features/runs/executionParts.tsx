/** The pieces of recording a result that the runner and the split layout draw the same way. */
import type { CaseStatus, TestExecution } from '../../api/types';
import { Badge, Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Checkbox, Input, Textarea } from '../../components/ui';
import { cn } from '../../lib/cn';
import { formatDateTime } from '../../lib/format';
import { statusLabels } from '../../lib/labels';
import { BlockedDialog } from './BlockedDialog';
import { DefectPanel } from './DefectPanel';
import { ShortcutOverlay } from './ShortcutOverlay';
import { FAILURE_REFUSAL, type ExecutionFormState } from './useExecutionForm';

/** What stands between the tester and recording: somebody else's write, or a result already there. */
export function ResultNotices({ form }: { form: ExecutionFormState }) {
  const { conflict, execution } = form;
  return (
    <>
      {conflict && (
        <div role="alert" className="mb-4">
          <Banner tone="warn" data-testid="Execution.Conflict">
            <span className="flex w-full flex-wrap items-center gap-2">
              <span className="flex-1">{conflict}</span>
              <Button size="sm" onClick={() => window.location.reload()}>
                Reload
              </Button>
            </span>
          </Banner>
        </div>
      )}
      {execution.status && (
        <Banner tone="steel" data-testid="Execution.AlreadyRecorded" className="mb-4">
          <span>
            A result was already recorded here — {execution.status.name} by{' '}
            {execution.executedBy?.displayName ?? 'CI'} on {formatDateTime(execution.executedAt)}.
            Saving again amends it and is kept in the audit trail.
          </span>
        </Banner>
      )}
    </>
  );
}

export function RunClosedNotice({ className }: { className?: string }) {
  return (
    <Banner tone="warn" data-testid="Execution.RunClosed" className={className}>
      <span>
        This run has ended, so its results can no longer change. It can be reopened from the run
        page.
      </span>
    </Banner>
  );
}

/**
 * *Before you start*: unticking one is how a tester says the environment was not right, which is
 * what a Blocked result needs — so the ticks are real controls.
 */
export function Preconditions({ form, className }: { form: ExecutionFormState; className?: string }) {
  const { execution, metPreconditions, setMetPreconditions, unmetPreconditions } = form;
  const preconditions = execution.preconditions ?? [];
  if (preconditions.length === 0) return null;

  return (
    <Banner tone="neutral" data-testid="Execution.Preconditions" className={className}>
      <div className="min-w-0 flex-1">
        <div className="flex w-full items-center gap-2">
          <b className="text-[12.5px] font-medium text-ink">Before you start</b>
          {unmetPreconditions.length > 0 && (
            <Badge tone="blocked" data-testid="Execution.Preconditions.UnmetCount">
              {unmetPreconditions.length} not met
            </Badge>
          )}
        </div>
        <ul className="m-0 mt-2 flex w-full list-none flex-col gap-2 p-0">
          {preconditions.map((condition) => (
            <li key={condition.id} data-testid="Execution.Preconditions.Item">
              <div className="flex items-start gap-2">
                <Checkbox
                  id={`Execution.Precondition.${condition.id}`}
                  checked={metPreconditions[condition.id] ?? false}
                  onCheckedChange={(checked) =>
                    setMetPreconditions((previous) => ({
                      ...previous,
                      [condition.id]: checked === true,
                    }))
                  }
                  data-testid="Execution.Preconditions.Checkbox"
                  aria-label={condition.title}
                  className="mt-0.5"
                />
                <label
                  htmlFor={`Execution.Precondition.${condition.id}`}
                  className="flex cursor-pointer flex-wrap items-center gap-2 text-[13px] font-medium text-ink"
                >
                  {condition.title}
                  {condition.inherited && <Badge tone="steel">from {condition.inheritedFrom}</Badge>}
                </label>
              </div>
              <ol className="m-0 mt-0.5 list-none pl-6 text-[12.5px] text-ink-4">
                {condition.body.map((line, i) => (
                  <li key={`${condition.id}-${i}`}>{line}</li>
                ))}
              </ol>
            </li>
          ))}
        </ul>
      </div>
    </Banner>
  );
}

/**
 * The description a failure owes, answered in place beside the step it is about rather than in a
 * dialog that would cover it.
 */
export function FailureField({
  form,
  label,
  textareaRef,
  className,
}: {
  form: ExecutionFormState;
  label: string;
  textareaRef?: React.Ref<HTMLTextAreaElement>;
  className?: string;
}) {
  return (
    <div className={className} data-testid="Execution.Failure">
      <Field
        label={label}
        htmlFor="Execution.FailureDescription"
        error={form.failureNeedsDescription ? FAILURE_REFUSAL : undefined}
        help={
          form.failedStep
            ? 'This travels with the step, not with the case, so the next reader finds it where it happened.'
            : 'This case has no steps, so the description travels with the case itself.'
        }
      >
        <Textarea
          id="Execution.FailureDescription"
          required
          rows={4}
          ref={textareaRef}
          value={form.failureDescription}
          onChange={(event) => form.setFailureDescription(event.target.value)}
          onKeyDown={form.onNotesKeyDown}
          data-testid="Execution.Failure.Description"
          className="max-sm:scroll-mb-64"
        />
      </Field>
    </div>
  );
}

export function SuggestedVerdict({ form, className }: { form: ExecutionFormState; className?: string }) {
  const { suggestedKind, failedStep, anyStepFailed } = form;
  if (!suggestedKind || failedStep) return null;
  return (
    <p className={cn('m-0 text-[12px] text-ink-4', className)} data-testid="Execution.SuggestedVerdict">
      {anyStepFailed
        ? `A step failed, so the steps point at ${statusLabels[suggestedKind]}.`
        : `Every step is marked, and they point at ${statusLabels[suggestedKind]}.`}{' '}
      Record whichever verdict is right.
    </p>
  );
}

/** Seconds here, milliseconds on the wire — `lib/format.ts` owns the conversion. */
export function DurationField({ form }: { form: ExecutionFormState }) {
  return (
    <Field
      label="How long it took"
      htmlFor="Execution.Duration"
      error={form.durationIsNonsense ? 'Give a number of seconds, or leave it empty.' : undefined}
      help="Optional. Leave it empty if you did not time this run — an empty box clears a duration that was there."
    >
      <Input
        id="Execution.Duration"
        type="number"
        min={0}
        step="any"
        value={form.durationSeconds}
        onChange={(event) => form.setDurationSeconds(event.target.value)}
        data-testid="Execution.DurationField"
      />
    </Field>
  );
}

/** The defect links, with what a filed defect would say composed from the row on screen. */
export function ResultDefects({ form }: { form: ExecutionFormState }) {
  const { execution, run, statuses, projectId, runId, frozen } = form;
  return (
    <DefectPanel
      projectId={projectId}
      runId={runId}
      executionId={execution.id}
      defects={execution.defects}
      frozen={frozen}
      // Omitted while the run loads: a report naming an empty environment is worse than a late button.
      filing={
        run && {
          caseKey: execution.caseKey,
          caseTitle: execution.caseTitle,
          runName: run.name,
          environment: run.configuration?.name ?? null,
          releaseVersion: execution.releaseVersion ?? run.releaseVersion,
          verdict: execution.status?.name ?? null,
          failedStep: firstUnpassedStep(execution, statuses),
        }
      }
    />
  );
}

/** The two dialogs a verdict or a key can open, whichever layout is on screen. */
export function ExecutionDialogs({ form }: { form: ExecutionFormState }) {
  return (
    <>
      <ShortcutOverlay open={form.shortcutsOpen} onClose={() => form.setShortcutsOpen(false)} />
      <BlockedDialog
        open={form.blockedDialog}
        onClose={() => form.setBlockedDialog(false)}
        unmet={form.unmetPreconditions.map((c) => c.title)}
        onConfirm={form.recordBlocked}
      />
    </>
  );
}

/**
 * The first step whose recorded status is not a pass — what a filed defect is about (004 Phase 3).
 * Resolved by `kind`, since a project names its statuses itself; `null` when nothing was recorded
 * per step.
 */
function firstUnpassedStep(execution: TestExecution, statuses: CaseStatus[]): string | null {
  const kindOf = (statusId: string | null) =>
    statusId ? (statuses.find((s) => s.id === statusId)?.kind ?? null) : null;
  const step = (execution.steps ?? []).find((s) => {
    const kind = kindOf(s.statusId ?? null);
    return kind !== null && kind !== 'PASSED' && kind !== 'UNTESTED';
  });
  return step ? `step ${step.position} — ${step.action}` : null;
}
