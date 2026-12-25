import type { UseQueryResult } from '@tanstack/react-query';
import { Ban, Check, CircleMinus, X, type LucideIcon } from 'lucide-react';
import { useEffect, useRef } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useCase } from '../../api/queries';
import type { CaseStatus } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PermissionGate } from '../../components/PermissionGate';
import { QuarantineChip, StatusChip } from '../../components/StatusChip';
import { Button, Skeleton, Textarea } from '../../components/ui';
import { cn } from '../../lib/cn';
import { joinMeta, plural } from '../../lib/format';
import { statusLabels } from '../../lib/labels';
import { EvidencePanel } from './EvidencePanel';
import { ExecutionAssignee } from './ExecutionAssignee';
import {
  DurationField,
  FailureField,
  Preconditions,
  ResultDefects,
  ResultNotices,
  RunClosedNotice,
  SuggestedVerdict,
} from './executionParts';
import { refuseOnPlainClick } from './refuseOnPlainClick';
import { returnScreen } from './returnAddress';
import { StepLine } from './StepLine';
import type { ExecutionFormState } from './useExecutionForm';
import { VERDICT_KINDS, verdictKey, type VerdictKind } from './verdicts';

const VERDICT_ICON = {
  PASSED: Check,
  FAILED: X,
  BLOCKED: Ban,
  SKIPPED: CircleMinus,
} as const satisfies Record<VerdictKind, LucideIcon>;

const VERDICT_TEST_ID = {
  PASSED: 'Runner.Verdict.Passed',
  FAILED: 'Runner.Verdict.Failed',
  BLOCKED: 'Runner.Verdict.Blocked',
  SKIPPED: 'Runner.Verdict.Skipped',
} as const satisfies Record<VerdictKind, string>;

/**
 * The focus runner (051 S5): one case on the screen, its steps, what actually happened and the four
 * results. Below 600px the results are fixed at the bottom. The state and every rule about what may
 * be recorded are `useExecutionForm`'s; this draws them.
 */
export function FocusRunner({
  form,
  statusesRead,
  from,
}: {
  form: ExecutionFormState;
  statusesRead: UseQueryResult<CaseStatus[]>;
  from: string | null;
}) {
  const { execution, projectId, runId, steps, frozen, failureAsked, failedStep, failureOnTheCase } = form;
  const failureRef = useRef<HTMLTextAreaElement>(null);
  const { commentRef, pendingFailure } = form;

  // Pressing Failed puts the caret where the description is owed; on a phone it also scrolls there.
  useEffect(() => {
    if (pendingFailure) (failureRef.current ?? commentRef.current)?.focus();
  }, [pendingFailure, commentRef]);

  return (
    <article className="flex flex-col gap-4 rounded-xl border border-line bg-panel p-7 max-sm:border-0 max-sm:bg-transparent max-sm:p-0 max-sm:pb-64">
      <ResultNotices form={form} />
      <CaseHeading form={form} />
      <Preconditions form={form} />

      <div data-testid="Execution.Steps">
        {steps.length === 0 ? (
          <p className="m-0 text-[13px] text-ink-3">
            The version being executed has no steps — record the overall result below.
          </p>
        ) : (
          <section aria-label="Steps" className="rounded-lg border border-line px-4 py-2">
            {steps.map((step, index) => (
              <StepLine
                key={step.stepId ?? index}
                step={step}
                index={index}
                statuses={form.statuses}
                value={form.stepResults[step.stepId ?? ''] ?? null}
                current={index === form.currentStepIndex}
                frozen={frozen}
                onChange={(statusId) => form.setStepVerdict(step.stepId ?? '', statusId)}
                projectId={projectId}
                runId={runId}
                executionId={execution.id}
              />
            ))}
          </section>
        )}
      </div>

      {!failureOnTheCase && (
        <div className="flex flex-col gap-1.5">
          <label htmlFor="Runner.Notes" className="text-[13px] font-medium text-ink">
            What actually happened
          </label>
          <Textarea
            id="Runner.Notes"
            rows={3}
            ref={commentRef}
            placeholder="An error message, the data you used, what you tried."
            value={form.comment}
            onChange={(event) => form.setComment(event.target.value)}
            onKeyDown={form.onNotesKeyDown}
            data-testid="Execution.CommentField"
          />
        </div>
      )}
      {failureAsked && (
        <FailureField
          form={form}
          label={failedStep ? `What went wrong at step ${form.failedStepIndex + 1}` : 'What actually happened'}
          textareaRef={failureOnTheCase ? commentRef : failureRef}
        />
      )}

      <RecordResult form={form} statusesRead={statusesRead} from={from} />

      <EvidencePanel
        projectId={projectId}
        runId={runId}
        executionId={execution.id}
        evidence={execution.evidence}
        frozen={frozen}
      />
      <ResultDefects form={form} />

      <details className="rounded-lg border border-line px-3.5 py-2.5">
        <summary className="cursor-pointer text-[13px] font-medium text-ink-2" data-testid="Runner.More">
          Time and assignment
        </summary>
        <div className="mt-3 flex flex-col gap-3">
          <DurationField form={form} />
          <ExecutionAssignee projectId={projectId} runId={runId} execution={execution} frozen={frozen} />
        </div>
      </details>

      <p className="m-0 flex flex-wrap items-center gap-3 border-t border-line pt-3 text-[12px] text-ink-4 max-sm:hidden">
        {steps.length > 0 && (
          <span>
            Recorded {form.markedCount} of {steps.length} steps
          </span>
        )}
        <span className="font-mono text-[11px]">
          1–4 step · P F B S result · J/K case · N notes · ? help
        </span>
        <Button
          size="sm"
          variant="quiet"
          className="ml-auto"
          onClick={() => form.setShortcutsOpen(true)}
          data-testid="Execution.Shortcuts.Open"
        >
          Shortcuts (?)
        </Button>
      </p>
    </article>
  );
}

/** The case's key line, its title and why it exists. */
function CaseHeading({ form }: { form: ExecutionFormState }) {
  const { execution, projectId, steps } = form;
  const testCase = useCase(projectId, execution.caseId);
  const seconds = testCase.data?.estimatedDurationSec;

  return (
    <div className="flex flex-col gap-2">
      <p className="m-0 flex flex-wrap items-center gap-2 font-mono text-[11px] font-medium tracking-[.06em] text-ink-3 uppercase">
        <Identifier variant="muted">{execution.caseKey}</Identifier>
        <span>
          {joinMeta(
            testCase.data?.suiteName,
            steps.length > 0 && plural(steps.length, 'step'),
            !!seconds && `about ${Math.max(1, Math.round(seconds / 60))} min`,
            `v${execution.caseVersionNo}`,
          )}
        </span>
        {execution.status?.kind && <StatusChip kind={execution.status.kind} />}
        {execution.quarantined && <QuarantineChip testId="Execution.Quarantined" />}
      </p>
      <h1 className="m-0 max-w-[36ch] text-[24px] leading-[1.25] font-semibold tracking-[-.01em] text-ink max-sm:text-[20px]">
        {execution.caseTitle}
      </h1>
      <DataRegion
        testId="Runner.Why"
        state={{ ...testCase, refetch: () => void testCase.refetch() }}
        skeleton={<Skeleton className="h-4 w-3/4 rounded-sm" />}
      >
        {(data) =>
          data.objective && (
            <p className="m-0 max-w-[68ch] text-[14px] text-ink-2" data-testid="Runner.Why">
              {data.objective}
            </p>
          )
        }
      </DataRegion>
    </div>
  );
}

/** Tells the toaster how much of a phone's screen the fixed result bar takes. */
function publishResultBarHeight(bar: HTMLDivElement) {
  const root = document.documentElement.style;
  const observer = new ResizeObserver(() =>
    root.setProperty('--result-bar-height', `${bar.offsetHeight}px`),
  );
  observer.observe(bar, { box: 'border-box' });
  return () => {
    observer.disconnect();
    root.removeProperty('--result-bar-height');
  };
}

/** The four results and what recording one opens. Fixed to the bottom of a phone's screen. */
function RecordResult({
  form,
  statusesRead,
  from,
}: {
  form: ExecutionFormState;
  statusesRead: UseQueryResult<CaseStatus[]>;
  from: string | null;
}) {
  const { projectId, upNext, queue } = form;

  return (
    <div
      ref={publishResultBarHeight}
      data-result-bar
      className={cn(
        'flex flex-col gap-3 border-t border-line pt-4',
        'max-sm:fixed max-sm:inset-x-0 max-sm:bottom-0 max-sm:z-20 max-sm:gap-2 max-sm:bg-panel max-sm:px-4 max-sm:pt-3',
        'max-sm:pb-[calc(env(safe-area-inset-bottom)+12px)]',
      )}
      data-testid="Execution.Actions"
    >
      {form.frozen && <RunClosedNotice />}
      <SuggestedVerdict form={form} />
      <DataRegion
        testId="Runner.Results"
        state={{ ...statusesRead, refetch: () => void statusesRead.refetch() }}
        isEmpty={(statuses) => statuses.length === 0}
        empty={{ title: 'This project has no result statuses' }}
        skeleton={<Skeleton className="h-11 rounded-lg" />}
      >
        {(statuses) => (
          <div role="group" aria-label="Record the result" className="grid grid-cols-3 gap-2 sm:flex sm:flex-wrap">
            {VERDICT_KINDS.map((kind) => {
              const status = statuses.find((s) => s.kind === kind);
              if (!status) return null;
              const Icon = VERDICT_ICON[kind];
              const colour = `var(--color-${kind.toLowerCase()})`;
              const passed = kind === 'PASSED';
              return (
                <PermissionGate key={kind} projectId={projectId} permission={form.verdictPermission}>
                  {({ allowed, reason }) => (
                    <button
                      type="button"
                      disabled={form.verdictDisabled(kind, allowed)}
                      title={allowed ? undefined : reason}
                      onClick={() => form.requestVerdict(kind, status.id)}
                      data-testid={VERDICT_TEST_ID[kind]}
                      style={passed ? { backgroundColor: colour } : undefined}
                      className={cn(
                        'inline-flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-lg border px-4 text-[15px] font-semibold',
                        'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--color-given)]',
                        'disabled:cursor-not-allowed disabled:opacity-45',
                        passed
                          ? 'border-transparent text-[color:var(--color-surface)] max-sm:col-span-3'
                          : 'border-line-strong bg-panel text-ink hover:bg-wash-1',
                        kind === form.suggestedKind && 'border-2 border-ink',
                      )}
                    >
                      <Icon aria-hidden className="size-4" style={passed ? undefined : { color: colour }} />
                      {form.saving ? 'Saving…' : statusLabels[kind]}
                      <kbd className="rounded-sm border border-current px-1.5 font-mono text-[11px] font-medium max-sm:hidden">
                        {verdictKey(kind)}
                      </kbd>
                    </button>
                  )}
                </PermissionGate>
              );
            })}
          </div>
        )}
      </DataRegion>
      {queue.length > 0 && (
        <p className="m-0 text-right text-[13px] text-ink-2 max-sm:text-center max-sm:text-[12px]" data-testid="Runner.Next">
          {upNext ? (
            <>
              Next:{' '}
              <RouterLink
                to={form.addressOf(upNext.id)}
                onClick={(event) => refuseOnPlainClick(event, form.refuseMove)}
                className="text-steel underline-offset-4 hover:underline"
              >
                <Identifier variant="muted">{upNext.caseKey}</Identifier> {upNext.caseTitle}
              </RouterLink>
            </>
          ) : (
            `Last one. Recording it takes you back to ${
              from === null ? 'the run page' : (returnScreen(from) ?? 'where you started')
            }.`
          )}
        </p>
      )}
      {form.moveRefused && (
        <p className="m-0 text-[12px] text-ink-2" data-testid="Runner.MoveRefused">
          {form.moveRefusal}
        </p>
      )}
    </div>
  );
}
