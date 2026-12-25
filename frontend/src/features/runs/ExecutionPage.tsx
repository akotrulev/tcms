import type { UseQueryResult } from '@tanstack/react-query';
import { useEffect, useRef, useState, type ReactNode, type RefObject } from 'react';
import { Link as RouterLink, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { useAnnounce } from '../../a11y/useAnnounce';
import type { CaseStatus, TestExecutionSummary } from '../../api/types';
import { useExecution, useRun, useStatuses, useSubmitResult } from '../../api/queries';
import { HeaderActions } from '../../app/HeaderActions';
import { PageStrip } from '../../components/PageStrip';
import { DataRegion } from '../../components/DataRegion';
import { DocumentSurface, DocumentTitle } from '../../components/kit';
import { Button, Textarea } from '../../components/ui';
import { cn } from '../../lib/cn';
import { toast } from '../../notifications/toast';
import { Identifier } from '../../components/Identifier';
import { PermissionGate } from '../../components/PermissionGate';
import { QuarantineChip, StatusChip } from '../../components/StatusChip';
import { BlockedDialog } from './BlockedDialog';
import { ElapsedSince } from './ElapsedSince';
import { EvidencePanel } from './EvidencePanel';
import { ExecutionAssignee } from './ExecutionAssignee';
import { ExecutionGrid } from './ExecutionGrid';
import { ExecutionQueue } from './ExecutionQueue';
import {
  DurationField,
  ExecutionDialogs,
  FailureField,
  Preconditions,
  ResultDefects,
  ResultNotices,
  RunClosedNotice,
  SuggestedVerdict,
} from './executionParts';
import { isRunClosed, statusLabels } from '../../lib/labels';
import { executionModeParam, parseExecutionMode, type ExecutionMode } from './executionMode';
import { FocusRunner } from './FocusRunner';
import { ModeSwitch } from './ModeSwitch';
import { orderedQueue } from './queueOrder';
import { returnAddress } from './returnAddress';
import { RunnerHeader } from './RunnerHeader';
import { RunQueue } from './RunQueue';
import { StepLine } from './StepLine';
import { useExecutionForm, type ExecutionFormOptions, type ExecutionFormState } from './useExecutionForm';
import { VERDICT_KINDS, verdictKey } from './verdicts';

/**
 * Recording a result.
 *
 * The two rules that shape this screen:
 *
 *   1. **Preconditions are a checklist that gates Blocked.** A tester who can't get the
 *      preconditions to hold is not looking at a failing feature, they're looking at a
 *      broken environment — and recording that as *Failed* poisons the pass rate and sends
 *      someone chasing a defect that doesn't exist. So Blocked requires saying which
 *      precondition didn't hold. **This holds in all three modes** — it is why Grid's `B`
 *      opens the dialog rather than writing.
 *   2. **The case version is pinned and displayed.** This execution records a result against
 *      the text shown here, not against whatever the case says next week.
 *
 * The screen has three layouts over one queue — Focus, Split, Grid — chosen in the URL.
 * `executionMode.ts` carries what each is for. Focus is the runner (`FocusRunner`, 051 S5) and the
 * default; it and Split are two views of one `useExecutionForm`, and none of the three relaxes
 * rule 1.
 *
 * <h3>007 T12 — the runner drawn as a document</h3>
 *
 * Ported against `docs/specs/assets/renders/03-execution.html`. Three of the render's four notes
 * land here, and the fourth is recorded in the plan as blocked rather than half-built:
 *
 *   - **The procedure gets the reading width and the ink.** The steps are the document, at the
 *     editor's own 74ch measure, with a verdict gutter beside each line: the current step at full
 *     ink behind a steel edge, the ones already recorded ticked and quiet, the ones ahead legible
 *     but dimmed. A tester reads ahead to know what is coming, so nothing is hidden.
 *   - **The verdict is a number key.** `1`–`4` record the step the tester is on and move to the
 *     next, and the digits are printed on that step's own marks rather than left in a help page.
 *   - **A failure is answered in place, not in a dialog.** Marking a step Failed turns the rail's
 *     recording section into the failure panel — the step it is about stays on screen and readable
 *     while the description is typed, which a modal would have covered (UX#55).
 */
export function ExecutionPage() {
  const { projectId = '', runId = '', executionId = '' } = useParams();
  const [searchParams, setSearchParams] = useSearchParams();
  /*
    ~~`useProject`, for the project's name in this screen's own breadcrumb.~~ →
    **superseded (021 R2): the shell names the project**, from the read it already makes
    for the rail's switcher — so this page's copy of that read went with its trail.
  */
  const execution = useExecution(projectId, runId, executionId);
  const statuses = useStatuses(projectId);

  /*
    The run, for three things now: whether it has ended (since §72), the queue Split and Grid
    render, and the case count in the header. Still normally free — the tester arrived from the
    run detail, so this key is already in the cache.
  */
  const run = useRun(projectId, runId);
  const mode = parseExecutionMode(searchParams.get('mode'));
  const modeParam = executionModeParam(mode);
  const from = returnAddress(searchParams.get('from'));
  const recorded = (useLocation().state as { recorded?: string } | null)?.recorded;
  /* The form registers its refusal here, so the run's list beside it can ask before leaving. */
  const leaveGuard = useRef<(() => boolean) | null>(null);
  const [queueShownFor, setQueueShownFor] = useState<string | null>(null);
  const queueOpen = queueShownFor === executionId;

  /*
    What arriving here announces — which case, and how far through the run. Raised on ARRIVAL
    rather than from `moveBy` on the keypress (§248), because the keypress's own announcement was
    overwritten by the generic "page loaded" a moment later, every single time: the sentence was
    written, shipped, and never heard. Announcing it here also covers arriving from the rail or
    from a link, which the keyboard's version never did.

    Undefined until both reads land, so the fallback sentence is used rather than a position
    computed from an empty queue.

    ~~`PageHeader` raised this from its `announcement` prop.~~ → **superseded by 007 T12**: this
    screen has no page heading, for T11's reason — the case's own title is the document's subject
    and repeating it above the rail's active item is design language rule 1's named failure. React
    19 hoists a bare `<title>`, so the two things the header did that nothing else does survive it.
  */
  const arrivalQueue = orderedQueue(run.data?.executions ?? []);
  const arrivalAt = arrivalQueue.findIndex((candidate) => candidate.id === executionId);
  const arrival =
    execution.data && arrivalAt >= 0
      ? `Case ${arrivalAt + 1} of ${arrivalQueue.length}. `
        + `${execution.data.caseKey}, ${execution.data.caseTitle}.`
      : undefined;

  const pageTitle = execution.data ? `${execution.data.caseKey} in this run` : 'Execution';
  const announce = useAnnounce();
  useEffect(() => {
    // The result just recorded is said again here: arriving would otherwise talk over it.
    announce(joinSentences(recorded, arrival ?? `${pageTitle} page loaded`));
  }, [announce, arrival, pageTitle, recorded]);

  const setMode = (next: ExecutionMode) => {
    const params = new URLSearchParams(searchParams);
    const value = executionModeParam(next);
    if (value === null) params.delete('mode');
    else params.set('mode', value);
    // `replace`, so flipping between layouts does not fill the back button with them — Back
    // belongs to the case the tester came from, not to the last three times they changed view.
    setSearchParams(params, { replace: true });
  };

  return (
    <div className={cn('flex min-h-full flex-col', mode === 'focus' && 'mx-auto w-full max-w-[1180px]')}>
      <title>{`${pageTitle} · TCMS`}</title>

      {/*
        The way back and the layout switch render outside the region on purpose: a tester whose case
        failed to load still needs both.
      */}
      {mode === 'focus' ? (
        <RunnerHeader
          run={run}
          executionId={executionId}
          projectId={projectId}
          runId={runId}
          from={from}
          queueOpen={queueOpen}
          onToggleQueue={() => setQueueShownFor(queueOpen ? null : executionId)}
          mode={mode}
          onModeChange={setMode}
        />
      ) : (
        <PageStrip
          testId="Execution.Strip"
          views={<ModeSwitch mode={mode} onChange={setMode} testId="Execution.Mode" />}
          actions={
          <HeaderActions data-testid="Execution.TopStrip">
            {/*
              **One cluster, not five controls** — which is what `HeaderActions`' two-child cap is
              asking for (021 §8.2). Everything up to and including the elapsed timer is one
              *indicator*: it states which case, which version, how it stands and how long the run has
              been open, and none of it is an action. The layout switch is the strip's only control.
              Grouping them says that, and it is also what the cap counts.
            */}
            <span className="flex min-w-0 items-center gap-2">
              {execution.data && (
                <>
                  {arrivalAt >= 0 && (
                    <span className="hidden min-w-0 truncate text-[12px] text-ink-4 md:block">
                      Case <b className="font-mono font-medium text-ink-2">{arrivalAt + 1}</b> of{' '}
                      <b className="font-mono font-medium text-ink-2">{arrivalQueue.length}</b>
                    </span>
                  )}
                  {/*
                    An execution has no display key of its own (plan §6t) — it is identified by the
                    case it ran and the run it belongs to. So the case key IS the subject identifier
                    here, and it links to the case. Showing "TE_1401" told a tester nothing; "TC-3"
                    is what they recognise and what they'd paste into a message.
                  */}
                  <RouterLink
                    to={`/projects/${projectId}/cases/${execution.data.caseId}`}
                    data-testid="Execution.CaseLink"
                  >
                    <Identifier variant="strong">{execution.data.caseKey}</Identifier>
                  </RouterLink>
                  <span
                    className="hidden md:inline"
                    title="This execution is recorded against this version of the case. Later edits do not change it."
                  >
                    <Identifier variant="muted">v{execution.data.caseVersionNo}</Identifier>
                  </span>
                  {execution.data.status?.kind && <StatusChip kind={execution.data.status.kind} />}
                  {execution.data.quarantined && <QuarantineChip testId="Execution.Quarantined" />}
                </>
              )}
              {/*
                How long this run has been open — the render's top strip carries it, and a tester who
                has been on a run for two hours reads it differently from one ten minutes in.

                Driven by the RUN's `startedAt`, never by when this tab opened: a counter that starts on
                mount measures the tab, and two testers on the same run would read two different
                elapsed times for it.

                The render also draws **Pause run** beside this, and it is deliberately not here: this
                product's run lifecycle is `NOT_STARTED → IN_PROGRESS → COMPLETED → ABORTED` and has no
                paused state, so the control would either lie or abort the run under a gentler word.
                That divergence is recorded in the design language rather than invented in the client.
              */}
              {run.data?.startedAt && !isRunClosed(run.data.status) && (
                <ElapsedSince startedAt={run.data.startedAt} />
              )}
            </span>
          </HeaderActions>
          }
        />
      )}

      <Workspace
        mode={mode}
        modeParam={modeParam}
        from={from}
        projectId={projectId}
        runId={runId}
        executionId={executionId}
        executions={run.data?.executions ?? []}
        statuses={statuses.data ?? []}
        frozen={run.data ? isRunClosed(run.data.status) : false}
        runQueue={
          <RunQueue
            run={run}
            projectId={projectId}
            runId={runId}
            currentExecutionId={executionId}
            modeParam={modeParam}
            from={from}
            open={queueOpen}
            refuseLeave={() => leaveGuard.current?.() ?? false}
          />
        }
      >
        <DataRegion testId="Execution.Content" state={{ ...execution, refetch: () => void execution.refetch() }}>
          {(data) => (
            <ExecutionForm
              // The buffers belong to one row: a cached next case must not inherit them.
              key={data.id}
              mode={mode}
              statusesRead={statuses}
              leaveGuard={leaveGuard}
              execution={data}
              statuses={statuses.data ?? []}
              projectId={projectId}
              runId={runId}
              executionId={executionId}
              modeParam={modeParam}
              from={from}
            />
          )}
        </DataRegion>
      </Workspace>
    </div>
  );
}

/**
 * One row's state, drawn by whichever of the two layouts is chosen — above both, so switching
 * keeps what has been marked.
 */
function ExecutionForm({
  mode,
  statusesRead,
  leaveGuard,
  ...options
}: ExecutionFormOptions & {
  mode: ExecutionMode;
  statusesRead: UseQueryResult<CaseStatus[]>;
  leaveGuard: RefObject<(() => boolean) | null>;
}) {
  const form = useExecutionForm(options);

  useEffect(() => {
    leaveGuard.current = form.refuseMove;
    return () => {
      leaveGuard.current = null;
    };
  });

  return (
    <>
      {mode === 'focus' ? (
        <FocusRunner form={form} statusesRead={statusesRead} from={options.from} />
      ) : (
        <SplitForm form={form} />
      )}
      <ExecutionDialogs form={form} />
    </>
  );
}

/**
 * The layout each mode produces, and the one place the queue is rendered beside the detail.
 *
 * Focus and Split share one shape with the case's column in the same place, so switching between
 * them does not remount the form inside it.
 */
function Workspace({
  mode,
  modeParam,
  from,
  projectId,
  runId,
  executionId,
  executions,
  statuses,
  frozen,
  runQueue,
  children,
}: {
  mode: ExecutionMode;
  modeParam: string | null;
  from: string | null;
  projectId: string;
  runId: string;
  executionId: string;
  executions: TestExecutionSummary[];
  statuses: CaseStatus[];
  frozen: boolean;
  /** Focus mode's *This run*. */
  runQueue: ReactNode;
  children: ReactNode;
}) {
  /* Grid's Blocked, held here because the dialog outlives the row that opened it. */
  const [blockedFor, setBlockedFor] = useState<TestExecutionSummary | null>(null);

  if (mode === 'grid') {
    return (
      <>
        <ExecutionGrid
          executions={executions}
          statuses={statuses}
          projectId={projectId}
          runId={runId}
          currentExecutionId={executionId}
          modeParam={modeParam}
          from={from}
          frozen={frozen}
          onBlockedRequested={setBlockedFor}
        />
        {blockedFor && (
          <GridBlockedDialog
            // Keyed on the execution, so opening the dialog for a second row mounts a fresh one
            // rather than inheriting the first row's ticked conditions and typed reason.
            key={blockedFor.id}
            execution={blockedFor}
            statuses={statuses}
            projectId={projectId}
            runId={runId}
            onClose={() => setBlockedFor(null)}
          />
        )}
      </>
    );
  }

  return (
    <div className={cn('flex min-w-0 flex-1 items-start', mode === 'focus' && 'flex-wrap gap-6')}>
      {mode === 'split' && (
        <div className="w-[260px] shrink-0 border-r border-line">
          <ExecutionQueue
            executions={executions}
            currentExecutionId={executionId}
            projectId={projectId}
            runId={runId}
            modeParam={modeParam}
            from={from}
          />
        </div>
      )}
      {/*
        `@container` in Split: the procedure and the rail lay themselves out against the space left
        by the queue, which a media query cannot see (renders audit 3.2). Not in Focus, where a
        container would capture the results bar that is fixed to the bottom of a phone.
      */}
      <div className={mode === 'split' ? '@container min-w-0 flex-1' : 'min-w-0 flex-[999_1_560px]'}>
        {children}
      </div>
      {mode === 'focus' && runQueue}
    </div>
  );
}

/**
 * Blocked from Grid mode: read the execution, show its preconditions, write the verdict.
 *
 * A component rather than inline state because it calls two hooks bound to one execution id —
 * and because mounting it only when a row asks means Grid makes no per-row detail request until
 * somebody actually presses `B`.
 */
function GridBlockedDialog({
  execution,
  statuses,
  projectId,
  runId,
  onClose,
}: {
  execution: TestExecutionSummary;
  statuses: CaseStatus[];
  projectId: string;
  runId: string;
  onClose: () => void;
}) {
  const detail = useExecution(projectId, runId, execution.id);
  const submit = useSubmitResult(projectId, runId, execution.id);

  const record = async (reason: string) => {
    const blocked = statuses.find((s) => s.kind === 'BLOCKED');
    if (!blocked || !detail.data) return;
    try {
      await submit.mutateAsync({
        statusId: blocked.id,
        // The existing comment is kept and the reason appended — the same composition the
        // detail screen does, because a PATCH overwrites `comment` with whatever it is sent.
        comment: [detail.data.comment, reason].filter(Boolean).join('\n\n'),
        // Carried for the same reason the comment is, and it is easier to miss: this dialog has
        // no duration control, so an omitted field here would CLEAR a duration the tester
        // recorded on the detail screen, from a dialog that never showed it to them.
        durationMs: detail.data.durationMs ?? null,
        lockVersion: detail.data.lockVersion,
      });
      toast(`Recorded Blocked for ${execution.caseKey}`, { variant: 'warning' });
      onClose();
    } catch (failure) {
      toast(
        failure instanceof ApiError ? failure.detail : "Couldn't record the result. Check your connection and try again.",
        { variant: 'error' },
      );
    }
  };

  return (
    <BlockedDialog
      open
      onClose={onClose}
      // `conditions` rather than `unmet`: Grid has no checklist on screen, so the dialog renders
      // one. Undefined while the read is in flight — the dialog then shows the free-text reason
      // alone, which is still a valid Blocked, rather than an empty checklist claiming the case
      // has no preconditions.
      conditions={detail.data?.preconditions}
      pending={submit.isPending || detail.isPending}
      onConfirm={(reason) => void record(reason)}
    />
  );
}

/** `.sec h3` from `renders/tcms.css` — one spelling of a rail section heading on this screen. */
const SECTION_HEADING =
  'm-0 mb-2.5 flex items-center gap-2 text-[11px] font-semibold tracking-[.08em] text-ink-3 uppercase';

/**
 * One `.sec` of the runner's rail.
 *
 * It replaces `PageHeader`'s `Panel` on this screen only. A panel is a titled box with a border of
 * its own; a rail section is a heading and a rule, and stacking six panels 300px wide is what the
 * render's note calls *everything that is not the current step failing to get out of the way*.
 */
function RailSection({
  title,
  aside,
  testId,
  className,
  children,
}: {
  title: ReactNode;
  aside?: ReactNode;
  testId?: string;
  className?: string;
  children: ReactNode;
}) {
  return (
    <section className={cn('border-b border-line px-4 py-3.5', className)} data-testid={testId}>
      <h2 className={SECTION_HEADING}>
        {title}
        {aside && <span className="ml-auto font-mono tracking-normal normal-case">{aside}</span>}
      </h2>
      {children}
    </section>
  );
}

function SplitForm({ form }: { form: ExecutionFormState }) {
  const {
    execution,
    statuses,
    projectId,
    runId,
    frozen,
    steps,
    stepResults,
    setStepVerdict,
    comment,
    setComment,
    commentRef,
    failedStep,
    failedStepIndex,
    failureOnTheCase,
    failureAsked,
    suggestedKind,
    allStepsMarked,
    markedCount,
    currentStepIndex,
    position,
    queue,
    moveRefusal,
    moveBy,
    setShortcutsOpen,
  } = form;

  return (
    <div className="flex min-w-0 flex-1 flex-col @[58rem]:flex-row">
      {/*
        THE DOCUMENT COLUMN — `renders/03-execution.html` frame A. The tester is reading a
        procedure, so it gets the case editor's own 74ch measure and the same ink: what a case
        looks like when it is written is what it looks like when it is run.
      */}
      <DocumentSurface measure="procedure" className="min-w-0 flex-1">
        <ResultNotices form={form} />

        <Preconditions form={form} className="mb-5" />

        <DocumentTitle>{execution.caseTitle}</DocumentTitle>

        <div data-testid="Execution.Steps">
          {steps.length === 0 ? (
            <p className="m-0 text-[13px] text-ink-4">
              {/*
                §255 removed the other half of this sentence, which said "structured" and meant
                "the case is Gherkin, so there is nothing to tick". A case is step rows in either
                lens now, so the only version of the pinned snapshot with no rows is one written
                before the backfill reached it — and that is not something the tester can act on
                beyond recording the overall result, which is what this says.
              */}
              The version being executed has no steps — record the overall result below.
            </p>
          ) : (
            steps.map((step, index) => (
              <StepLine
                key={step.stepId ?? index}
                step={step}
                index={index}
                statuses={statuses}
                value={stepResults[step.stepId ?? ''] ?? null}
                current={index === currentStepIndex}
                frozen={frozen}
                onChange={(statusId) => setStepVerdict(step.stepId ?? '', statusId)}
                projectId={projectId}
                runId={runId}
                executionId={execution.id}
              />
            ))
          )}
        </div>

        {/*
          The render's footer strip, kept inside the document because the shell's own footer is not
          this screen's to write into. It is where the number keys are printed for a reader who has
          not yet noticed them on the current step.
        */}
        {steps.length > 0 && (
          <p className="mt-5 flex flex-wrap items-center gap-3 border-t border-line pt-3 text-[12px] text-ink-4">
            <span>
              Recorded{' '}
              <b className="font-medium text-ink-3">
                {markedCount} of {steps.length} steps
              </b>
            </span>
            <span className="ml-auto font-mono text-[11px]">1–4 verdict · J/K case · N notes · ? help</span>
          </p>
        )}
      </DocumentSurface>

      {/* THE RAIL — the render's right `.side`: record, describe, attach, assign. */}
      <aside className="w-full shrink-0 border-line bg-panel @[58rem]:w-[300px] @[58rem]:border-l">
        <RailSection
          title={
            failedStep
              ? `Failed at step ${failedStepIndex + 1}`
              : failureOnTheCase
                ? 'Failed'
                : 'Record the result'
          }
          testId="Execution.Actions"
          className={
            failureAsked ? 'bg-[color-mix(in_oklab,var(--color-failed)_6%,transparent)]' : undefined
          }
        >
          {frozen && <RunClosedNotice className="mb-2.5" />}

          <SuggestedVerdict form={form} className="mb-2.5" />

          {/* The render's `.verdicts` — four buttons in one row, each printing its own key. */}
          <div className="flex gap-[7px]">
            {VERDICT_KINDS.map((kind) => {
              const status = statuses.find((s) => s.kind === kind);
              if (!status) return null;
              const suggested = kind === suggestedKind;
              const lit = failedStep !== null && kind === 'FAILED';

              return (
                // All four verdicts ride ONE permission, but WHICH one depends on the row: a
                // first result needs `result:submit`, and changing one that is already there
                // needs `project:contribute` — a separate key, which the CI credential does not
                // hold. The server decides the same way, so the disabled
                // state and the refusal cannot disagree; gating both on `result:submit` would
                // show a caller holding only that key four enabled buttons, every one of which
                // 403s.
                //
                // Gated per button rather than around the group so each keeps its own
                // `data-testid` and its own title.
                <PermissionGate
                  key={kind}
                  projectId={projectId}
                  permission={form.verdictPermission}
                >
                  {({ allowed }) => (
                    <button
                      type="button"
                      disabled={form.verdictDisabled(kind, allowed)}
                      onClick={() => form.requestVerdict(kind, status.id)}
                      data-testid={`Execution.Action.${kind}`}
                      style={
                        lit || suggested
                          ? {
                              color: `var(--color-${kind.toLowerCase()})`,
                              borderColor: `color-mix(in oklab, var(--color-${kind.toLowerCase()}) 45%, transparent)`,
                              backgroundColor: lit
                                ? `color-mix(in oklab, var(--color-${kind.toLowerCase()}) 13%, transparent)`
                                : undefined,
                            }
                          : undefined
                      }
                      className={cn(
                        'flex-1 cursor-pointer rounded-md border border-line px-1.5 py-2 text-center',
                        'text-[12.5px] font-medium text-ink-2 hover:border-line-strong hover:bg-wash-1',
                        'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--color-given)]',
                        'disabled:cursor-not-allowed disabled:opacity-45',
                        // The suggestion is a weight, not a state: a heavier border on the verdict
                        // the steps point at. Deliberately NOT a colour change, a disabled sibling
                        // or a preselection — the tester's judgement outranks the arithmetic, and
                        // every other verdict stays exactly as clickable.
                        suggested && 'border-2',
                      )}
                    >
                      {form.saving ? 'Saving…' : statusLabels[kind]}
                      <span className="mt-[3px] block font-mono text-[10px] text-ink-4">
                        {verdictKey(kind)}
                      </span>
                    </button>
                  )}
                </PermissionGate>
              );
            })}
          </div>

          {failureAsked ? (
            <FailureField form={form} label="What actually happened" className="mt-3" />
          ) : (
            <p className="m-0 mt-2.5 text-[12px] leading-[1.55] text-ink-4">
              {allStepsMarked
                ? 'Every step is marked. Recording the case result closes it and opens the next case without one.'
                : 'Press 1–4 to record the step you are on. The case result below is what the run counts.'}
            </p>
          )}

          <div className="mt-3">
            <DurationField form={form} />
          </div>

          {/* The visible half of `j` and `k`: a shortcut is never the only route to something. */}
          <div className="mt-3 flex gap-2">
            <span
              className="flex-1"
              title={moveRefusal ?? (position <= 0 ? 'This is the first case in the run.' : 'Previous case (K)')}
            >
              <Button
                size="sm"
                className="w-full"
                disabled={position <= 0 || !!moveRefusal}
                onClick={() => moveBy(-1)}
                data-testid="Execution.Nav.Previous"
              >
                Previous case
              </Button>
            </span>
            <span
              className="flex-1"
              title={
                moveRefusal ??
                (position < 0 || position >= queue.length - 1
                  ? 'This is the last case in the run.'
                  : 'Next case (J)')
              }
            >
              <Button
                size="sm"
                className="w-full"
                disabled={position < 0 || position >= queue.length - 1 || !!moveRefusal}
                onClick={() => moveBy(1)}
                data-testid="Execution.Nav.Next"
              >
                Next case
              </Button>
            </span>
          </div>

          <div className="mt-2 flex gap-2">
            <Button asChild size="sm" variant="quiet" className="flex-1" data-testid="Execution.Cancel">
              <RouterLink to={`/projects/${projectId}/runs/${runId}`}>Back to the run</RouterLink>
            </Button>
            {/*
              The visible route to the help, and it is not optional: an overlay reachable only by
              a keyboard shortcut is circular help for precisely the people who do not yet know
              the shortcuts.
            */}
            <Button
              size="sm"
              variant="quiet"
              className="flex-1"
              onClick={() => setShortcutsOpen(true)}
              data-testid="Execution.Shortcuts.Open"
            >
              Shortcuts (?)
            </Button>
          </div>
        </RailSection>

        <RailSection title="Notes" testId="Execution.Notes">
          <Textarea
            aria-label="What happened"
            rows={3}
            placeholder="Anything the next person should know"
            value={comment}
            onChange={(event) => setComment(event.target.value)}
            onKeyDown={form.onNotesKeyDown}
            ref={commentRef}
            data-testid="Execution.CommentField"
          />
          <p className="m-0 mt-1 text-[12px] text-ink-4">
            An error message, the data you used, what you tried.
          </p>
        </RailSection>

        {/* Below Notes rather than beside the verdicts: attaching a screenshot is part of
            describing what happened, not part of choosing the verdict. */}
        <EvidencePanel
          projectId={projectId}
          runId={runId}
          executionId={execution.id}
          evidence={execution.evidence}
          frozen={frozen}
        />

        {/* Below Evidence: linking a defect is what a tester does after attaching the proof. */}
        <ResultDefects form={form} />

        {/*
          A4. A section of its own below the verdicts rather than a row inside them: it is not part
          of recording a result — a different key gates it (`project:contribute`, not `result:*`), it
          writes a different column, and a control mixed into that stack would read as a fifth
          thing to do before saving.
        */}
        <RailSection title="Assignment" testId="Execution.AssignmentPanel">
          <ExecutionAssignee projectId={projectId} runId={runId} execution={execution} frozen={frozen} />
        </RailSection>
      </aside>
    </div>
  );
}

/** The sentences of one announcement, dropping the absent ones. */
function joinSentences(...parts: (string | undefined)[]): string {
  return parts.filter(Boolean).join(' ');
}
