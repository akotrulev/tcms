import { useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAnnounce } from '../../a11y/useAnnounce';
import { ApiError } from '../../api/client';
import { useRun, useSubmitResult } from '../../api/queries';
import type { CaseStatus, PermissionKey, TestExecution } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { durationSecondsField, parseDurationSeconds } from '../../lib/format';
import { isRunClosed, statusLabels } from '../../lib/labels';
import { toast } from '../../notifications/toast';
import {
  isTypingTarget,
  matchNotesShortcut,
  matchShortcut,
  type ExecutionAction,
  type ShortcutEvent,
} from './executionKeys';
import { nextWithoutResult, orderedQueue } from './queueOrder';
import { executionSearch } from './returnAddress';
import { suggestedVerdict } from './suggestedVerdict';
import { STEP_VERDICT_KEYS, type VerdictKind } from './verdicts';

/** A failure without a description is refused, and says so (007 T12, §258). */
export const FAILURE_REFUSAL =
  'A failure needs a description. This is what the next person reads, and what a defect is filed from.';

const UNSAVED_REFUSAL =
  'Record or clear this result first — moving on would discard what you have marked here.';

export interface ExecutionFormOptions {
  execution: TestExecution;
  statuses: CaseStatus[];
  projectId: string;
  runId: string;
  executionId: string;
  /** The `?mode=` to carry across a move, or null when the mode is the default. */
  modeParam: string | null;
  /** The accepted `?from=`: where recording the last case returns to. */
  from: string | null;
}

/**
 * Everything recording a result on one execution is, apart from how it is drawn: the unsaved marks,
 * what each verdict asks for before it is written, the keyboard, and where the tester goes next.
 * The runner and the split layout are two views of this one state, so switching between them keeps
 * what has been marked and neither can relax a rule the other holds.
 *
 * Mount it keyed on the execution: the buffers are initialised from the row once.
 */
export function useExecutionForm({
  execution,
  statuses,
  projectId,
  runId,
  executionId,
  modeParam,
  from,
}: ExecutionFormOptions) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const announce = useAnnounce();
  const gate = useCan(projectId);
  const submit = useSubmitResult(projectId, runId, executionId);

  /*
    `frozen` is FALSE while the run is pending, deliberately: refusing the verdict buttons during a
    load would tell a tester on an open run that it has ended. The server is the gate.
  */
  const run = useRun(projectId, runId);
  const frozen = run.data ? isRunClosed(run.data.status) : false;

  const steps = execution.steps ?? [];

  const [stepResults, setStepResults] = useState<Record<string, string | null>>(() =>
    Object.fromEntries(steps.map((step) => [step.stepId ?? '', step.statusId ?? null])),
  );
  const [stepComments, setStepComments] = useState<Record<string, string>>({});
  const [comment, setComment] = useState(execution.comment ?? '');
  const [durationSeconds, setDurationSeconds] = useState(
    durationSecondsField(execution.durationMs),
  );
  const [metPreconditions, setMetPreconditions] = useState<Record<string, boolean>>(() =>
    Object.fromEntries((execution.preconditions ?? []).map((c) => [c.id, true])),
  );
  const [blockedDialog, setBlockedDialog] = useState(false);
  const [conflict, setConflict] = useState<string | null>(null);
  /* Failed has been asked for and nothing has been said about it yet. */
  const [pendingFailure, setPendingFailure] = useState(false);
  const [shortcutsOpen, setShortcutsOpen] = useState(false);
  const [refusedMove, setRefusedMove] = useState(false);

  /* A ref rather than an id lookup: two executions can be mounted at once during a transition. */
  const commentRef = useRef<HTMLTextAreaElement>(null);

  /*
    "Dirty" is derived from the buffers rather than flagged in each handler, so a new buffer cannot
    silently not count. An execution is filled in while the test is being run: losing the marks
    means running the test again.
  */
  const markedSomeStep = steps.some(
    (step) => stepResults[step.stepId ?? ''] !== (step.statusId ?? null),
  );
  const typedSomething =
    comment !== (execution.comment ?? '') ||
    durationSeconds !== durationSecondsField(execution.durationMs) ||
    Object.values(stepComments).some((value) => value.trim() !== '');
  const untickedAPrecondition = (execution.preconditions ?? []).some((c) => !metPreconditions[c.id]);
  const unsavedWork = markedSomeStep || typedSomething || untickedAPrecondition;

  useUnsavedWork(unsavedWork || submit.isPending, 'a test result you have not recorded yet');

  const byKind = (kind: string) => statuses.find((s) => s.kind === kind);
  const kindOfStatusId = (statusId: string | null) =>
    statusId ? (statuses.find((s) => s.id === statusId)?.kind ?? null) : null;
  const unmetPreconditions = (execution.preconditions ?? []).filter((c) => !metPreconditions[c.id]);

  const duration = parseDurationSeconds(durationSeconds);
  const durationIsNonsense = duration === undefined;

  const markedCount = steps.filter((step) => stepResults[step.stepId ?? ''] !== null).length;
  const allStepsMarked = steps.length > 0 && markedCount === steps.length;
  const anyStepFailed = steps.some(
    (step) => stepResults[step.stepId ?? ''] === byKind('FAILED')?.id,
  );
  /* The first step with no verdict: what the number keys record. -1 once every step is marked. */
  const currentStepIndex = steps.findIndex((step) => stepResults[step.stepId ?? ''] === null);

  /*
    A failure is about a step when one is marked Failed, or — when the case is being recorded Failed
    with none marked — about the step the tester is standing on. A case with no steps has nowhere to
    hang the sentence, so it goes on the case's own comment.
  */
  const markedFailedIndex = steps.findIndex(
    (step) => kindOfStatusId(stepResults[step.stepId ?? ''] ?? null) === 'FAILED',
  );
  const failedStepIndex =
    markedFailedIndex >= 0
      ? markedFailedIndex
      : pendingFailure && steps.length > 0
        ? Math.max(currentStepIndex, 0)
        : -1;
  const failedStep = failedStepIndex >= 0 ? steps[failedStepIndex] : null;
  const failureOnTheCase = pendingFailure && failedStep === null;
  const failureAsked = failedStep !== null || failureOnTheCase;
  const failureDescription = failedStep
    ? (stepComments[failedStep.stepId ?? ''] ?? '')
    : failureOnTheCase
      ? comment
      : '';
  const failureNeedsDescription = failureAsked && failureDescription.trim() === '';

  /* Another result abandons a failure that no step is marked for, so only a marked one stays owed. */
  const descriptionOwed = (kind: VerdictKind) =>
    failureNeedsDescription && (kind === 'FAILED' || markedFailedIndex >= 0);

  const setFailureDescription = (value: string) => {
    if (failedStep) {
      setStepComments((previous) => ({ ...previous, [failedStep.stepId ?? '']: value }));
      return;
    }
    setComment(value);
  };

  /* A suggestion, never a decision — the rules are in `suggestedVerdict.ts`. */
  const suggestedKind = suggestedVerdict(
    steps.map((step) => kindOfStatusId(stepResults[step.stepId ?? ''] ?? null)),
  );

  /* A first result is `result:submit`; amending one is `project:contribute`, as the server decides. */
  const verdictPermission: PermissionKey = execution.status ? 'project:contribute' : 'result:submit';

  const queue = orderedQueue(run.data?.executions ?? []);
  const position = queue.findIndex((candidate) => candidate.id === executionId);
  const upNext = nextWithoutResult(run.data?.executions ?? [], executionId);

  const moveRefusal = unsavedWork ? UNSAVED_REFUSAL : undefined;

  const addressOf = (id: string) =>
    `/projects/${projectId}/runs/${runId}/executions/${id}${executionSearch(modeParam, from)}`;

  /** Says why a move cannot happen, and answers whether it was refused. */
  const refuseMove = () => {
    if (!moveRefusal) return false;
    setRefusedMove(true);
    announce(moveRefusal);
    return true;
  };

  const moveBy = (direction: -1 | 1) => {
    if (position < 0 || submit.isPending || refuseMove()) return;
    const target = queue[position + direction];
    if (!target) {
      announce(direction === 1 ? 'This is the last case in the run.' : 'This is the first case in the run.');
      return;
    }
    setPendingFailure(false);
    // The arrival announcement belongs to the destination and is raised there.
    navigate(addressOf(target.id));
  };

  const advance = async (recorded: string) => {
    const executions = run.data?.executions ?? (await run.refetch()).data?.executions;
    // Without the run there is no telling whether it is finished, so the tester stays put.
    if (!executions) return;
    const next = nextWithoutResult(executions, executionId);
    if (next) {
      navigate(addressOf(next.id), { state: { recorded } });
      return;
    }
    navigate(from ?? `/projects/${projectId}/runs/${runId}`);
  };

  /**
   * `failing` is passed in rather than read from `pendingFailure`, which a `setPendingFailure(false)`
   * in the same event has not changed yet.
   */
  const record = async (
    statusId: string | undefined,
    { failing, caseComment = comment }: { failing: boolean; caseComment?: string },
  ) => {
    setConflict(null);
    let updated: TestExecution;
    try {
      updated = await submit.mutateAsync({
        statusId,
        comment: caseComment || null,
        // Sent on every save: an empty box clears a duration, a typed 0 means instant.
        durationMs: duration ?? null,
        // Travels as `If-Match`, so a second tester's write is rejected rather than overwritten.
        lockVersion: execution.lockVersion,
        // The step the failure panel adopted travels with its description, so a case is not
        // recorded Failed with no failed step.
        stepResults: Object.entries({
          ...stepResults,
          ...(failing && pendingFailure && failedStep?.stepId
            ? { [failedStep.stepId]: (byKind('FAILED')?.id ?? null) }
            : {}),
        })
          .filter(([, value]) => value !== null)
          .map(([stepId, value]) => ({
            stepId,
            statusId: value ?? undefined,
            // With another result, only a step marked Failed keeps what was typed as its failure.
            comment:
              failing || kindOfStatusId(value) === 'FAILED' ? stepComments[stepId] || null : null,
          })),
      });
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        setConflict(error.detail);
        return;
      }
      toast(
        error instanceof ApiError ? error.detail : "Couldn't record the result. Check your connection and try again.",
        { variant: 'error' },
      );
      return;
    }
    const name = updated.status?.name ?? 'result';
    toast(`Recorded ${name} for ${updated.caseKey}`, {
      variant: updated.status?.countsAsPass ? 'success' : 'warning',
    });
    // Wherever the tester goes back to reads again and shows this result (AC15).
    void queryClient.invalidateQueries({ refetchType: 'none' });
    await advance(`Recorded ${name} for ${updated.caseKey}.`);
  };

  /** The one path a case verdict travels, whichever control asked for it. */
  const requestVerdict = (kind: VerdictKind, statusId: string) => {
    if (kind === 'BLOCKED') {
      setBlockedDialog(true);
      announce('Blocked. Say which precondition did not hold.');
      return;
    }
    if (kind === 'FAILED' && !pendingFailure && markedFailedIndex < 0) {
      setPendingFailure(true);
      announce('Failed. Say what actually happened.');
      return;
    }
    if (descriptionOwed(kind)) {
      announce(FAILURE_REFUSAL);
      return;
    }
    announce(`Recording ${statusLabels[kind]} for ${execution.caseKey}.`);
    if (kind !== 'FAILED') setPendingFailure(false);
    void record(statusId, { failing: kind === 'FAILED' });
  };

  const recordBlocked = (reason: string) => {
    setBlockedDialog(false);
    setPendingFailure(false);
    void record(byKind('BLOCKED')?.id, {
      failing: false,
      caseComment: [comment, reason].filter(Boolean).join('\n\n'),
    });
  };

  const setStepVerdict = (stepId: string, statusId: string | null) =>
    setStepResults((previous) => ({ ...previous, [stepId]: statusId }));

  /* Marking a step writes nothing, so only a frozen run refuses it. */
  const markCurrentStep = (verdict: VerdictKind) => {
    if (frozen) {
      announce('This run has ended, so its results can no longer change.');
      return;
    }
    if (currentStepIndex < 0) {
      announce(
        steps.length === 0
          ? 'This version has no steps. Record the overall result instead.'
          : 'Every step is marked. Record the case result.',
      );
      return;
    }
    const status = byKind(verdict);
    if (!status) return;
    setStepVerdict(steps[currentStepIndex].stepId ?? '', status.id);
    announce(`Step ${currentStepIndex + 1} marked ${statusLabels[verdict]}.`);
  };

  /* Refusals are announced: a dead key and a working one must not be the same experience. */
  const runShortcutAction = (action: ExecutionAction) => {
    if (action.kind === 'toggleHelp') {
      setShortcutsOpen((open) => !open);
      return;
    }
    if (action.kind === 'focusNotes') {
      commentRef.current?.focus();
      announce('Notes. Press Escape to leave the box.');
      return;
    }
    if (action.kind === 'leaveNotes') {
      if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
      announce('Left the notes box. The result keys work again.');
      return;
    }
    if (action.kind === 'move') {
      moveBy(action.direction);
      return;
    }

    if (frozen) {
      announce('This run has ended, so its results can no longer change.');
      return;
    }
    if (!gate.can(verdictPermission)) {
      announce(gate.reason(verdictPermission) ?? 'You cannot record a result here.');
      return;
    }
    if (durationIsNonsense) {
      announce('Give a number of seconds in “How long it took”, or leave it empty.');
      return;
    }
    if (submit.isPending) return;

    const status = byKind(action.verdict);
    if (!status) return;
    requestVerdict(action.verdict, status.id);
  };

  /* `Escape` in a text box: the one binding that fires while a field has focus. */
  const onNotesKeyDown = (event: ShortcutEvent & Pick<KeyboardEvent, 'preventDefault' | 'stopPropagation'>) => {
    const shortcut = matchNotesShortcut(event);
    if (!shortcut) return;
    event.preventDefault();
    event.stopPropagation();
    runShortcutAction(shortcut.action);
  };

  /*
    Bound while the form is mounted. No dependency array: the handler closes over the gate, the
    buffers and the queue position, and a stale one would refuse or allow a verdict wrongly.
  */
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      const stepVerdict =
        !event.ctrlKey && !event.metaKey && !event.altKey && !isTypingTarget(event.target)
          ? STEP_VERDICT_KEYS[event.key as keyof typeof STEP_VERDICT_KEYS]
          : undefined;
      if (stepVerdict) {
        event.preventDefault();
        markCurrentStep(stepVerdict);
        return;
      }
      const shortcut = matchShortcut(event);
      if (!shortcut) return;
      // Only after a match: preventing first would swallow the tester's own text.
      event.preventDefault();
      runShortcutAction(shortcut.action);
    };
    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  });

  return {
    execution,
    statuses,
    projectId,
    runId,
    run: run.data,
    frozen,
    steps,
    stepResults,
    setStepVerdict,
    comment,
    setComment,
    commentRef,
    onNotesKeyDown,
    durationSeconds,
    setDurationSeconds,
    durationIsNonsense,
    metPreconditions,
    setMetPreconditions,
    unmetPreconditions,
    blockedDialog,
    setBlockedDialog,
    recordBlocked,
    conflict,
    pendingFailure,
    failedStep,
    failedStepIndex,
    failureOnTheCase,
    failureAsked,
    failureDescription,
    setFailureDescription,
    failureNeedsDescription,
    suggestedKind,
    anyStepFailed,
    allStepsMarked,
    markedCount,
    currentStepIndex,
    verdictPermission,
    saving: submit.isPending,
    requestVerdict,
    /** Whether the four verdict buttons are off, for a caller who does or does not hold the key. */
    verdictDisabled: (kind: VerdictKind, allowed: boolean) =>
      !allowed
      || submit.isPending
      || frozen
      || durationIsNonsense
      || (kind !== 'BLOCKED' && descriptionOwed(kind)),
    queue,
    position,
    upNext,
    addressOf,
    moveRefusal,
    moveRefused: refusedMove && unsavedWork,
    refuseMove,
    moveBy,
    shortcutsOpen,
    setShortcutsOpen,
  };
}

export type ExecutionFormState = ReturnType<typeof useExecutionForm>;
