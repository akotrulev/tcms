/**
 * Plan 046, S4 — **Verify and log**: the person has checked the finding and says what it becomes: a new bug,
 * a failed verdict on the bug it was found in, or a comment on the issue that already describes it. What was
 * typed stays on a refusal, and what somebody else changed is shown before it is sent again.
 */
import { useState, type FormEvent } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { useLogFinding, useSimilarToFinding } from '../../api/queries';
import type { Finding, FindingLog, FindingOutcome, ReleaseContents } from '../../api/types';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '../../components/ui';
import {
  checkedChoiceLabels,
  findingMissingLabels,
  findingOutcomeLabels,
  verdictResultLabels,
} from '../../lib/labels';
import { Choice, Choices } from './checkDrawerParts';
import type { FindingDialogProps } from './FindingDialogs';
import { changedParts, findingRefusal, isFindingChanged } from './findingReport';
import { fieldErrorsOf } from './findingPageState';
import { TheirChanges } from './TheirChanges';
import { useFocusFirstError } from './useFocusFirstError';
import { useNewBug, type BugValues } from './useNewBug';
import { IssuePicker, type PickedIssue } from './VerifyIssuePicker';
import { NewBugFields } from './VerifyNewBug';
import { SimilarList } from './VerifySimilar';

const TEST_ID = 'VerifyFinding';
const SURFACES = ['SCREEN', 'API_ONLY'] as const;

type Surface = (typeof SURFACES)[number];

export function VerifyFindingDialog({
  projectId,
  releaseId,
  finding,
  contents,
  stackName,
  onRecordVerdict,
  onClose,
  onCloseAutoFocus,
}: FindingDialogProps & { contents: ReleaseContents; onRecordVerdict: () => void }) {
  const foundIn = contents.issues.find((issue) => issue.key === finding.foundInKey);
  const [openedAt] = useState(finding);
  const [chosen, setChosen] = useState<FindingOutcome | null>(null);
  const [checked, setChecked] = useState<Surface | null>(null);
  const [picked, setPicked] = useState<PickedIssue | null>(null);
  const [openedWith] = useState(foundIn?.verdict ?? null);
  const [verdictMoved, setVerdictMoved] = useState(false);

  /* **Still fails** can stop being offered under the dialog: the release closes, or the bug leaves it. */
  const outcome =
    chosen === 'RETURNED' && !finding.returnable
      ? null
      : (chosen ?? (finding.stillFails && finding.returnable ? 'RETURNED' : 'NEW_BUG'));
  const bug = useNewBug(projectId, finding, outcome === 'NEW_BUG');
  const similar = useSimilarToFinding(releaseId, finding.id);
  const log = useLogFinding(projectId, releaseId, finding.id);
  const form = useFocusFirstError(false, log.error);
  /* What a failed verdict replaces is the one the person has been shown: theirs, once a log met it. */
  const seen = verdictMoved ? (foundIn?.verdict ?? null) : openedWith;
  const theirs = changedParts(openedAt, finding, stackName);
  const logged = log.data;
  const verifiable = finding.status === 'OPEN' && finding.kind === 'BUG';
  const waits = waitingFor({ finding, outcome, bug: bug.values, pending: bug.pending, checked, picked });

  const send = (event: FormEvent) => {
    event.preventDefault();
    if (outcome === null || waits !== null || log.isPending) return;
    log.mutate(
      logOf(outcome, finding.rowVersion, {
        bug: bug.values,
        checked,
        replaces: seen?.id,
        issueKey: picked?.key,
      }),
      {
        onError: (error) => {
          if (error instanceof ApiError && error.problemType === 'check-changed') {
            setVerdictMoved(true);
          }
        },
      },
    );
  };

  return (
    <Dialog open onOpenChange={(open) => !open && !log.isPending && onClose()}>
      <DialogContent
        className="max-h-[90vh] max-w-xl overflow-y-auto"
        data-testid={`${TEST_ID}.Dialog`}
        onCloseAutoFocus={onCloseAutoFocus}
        onInteractOutside={(event) => {
          if (bug.typed || checked !== null || picked !== null) event.preventDefault();
        }}
      >
        <DialogHeader>
          <DialogTitle>Verify and log</DialogTitle>
          <DialogDescription>
            {logged
              ? `Finding ${finding.number} is verified and logged.`
              : `You have checked finding ${finding.number} yourself. Say what it becomes.`}
          </DialogDescription>
        </DialogHeader>

        {logged ? (
          <Logged
            logged={logged}
            verdictKey={contents.status === 'CUT' ? (foundIn?.key ?? null) : null}
            onRecordVerdict={onRecordVerdict}
            onClose={onClose}
          />
        ) : (
          <form ref={form} noValidate onSubmit={send} className="mt-3 flex flex-col gap-3">
            {verifiable && (theirs.length > 0 || isFindingChanged(log.error)) && (
              <TheirChanges
                parts={theirs}
                kept="What you typed is kept. Confirming logs the finding as it now reads."
              />
            )}
            {!verifiable && <NoLonger finding={finding} />}
            {verifiable && finding.missing.length > 0 && (
              <div
                className="rounded-lg border border-line bg-wash-2 px-3 py-2 text-[12.5px] text-ink"
                data-testid={`${TEST_ID}.MissingList`}
              >
                <p className="m-0">
                  {`The report is not complete: ${finding.missing
                    .map((part) => findingMissingLabels[part])
                    .join(', ')}. Close this and complete it first.`}
                </p>
              </div>
            )}

            {verifiable && (
              <>
                <SimilarList projectId={projectId} similar={similar} />

                <Choices legend="It becomes">
                  <Choice
                    name="verify-outcome"
                    label="New bug"
                    checked={outcome === 'NEW_BUG'}
                    onChoose={() => setChosen('NEW_BUG')}
                    testId={`${TEST_ID}.OutcomeRadio`}
                  />
                  {finding.returnable && (
                    <Choice
                      name="verify-outcome"
                      label={`${finding.foundInKey} still fails`}
                      checked={outcome === 'RETURNED'}
                      onChoose={() => setChosen('RETURNED')}
                      testId={`${TEST_ID}.OutcomeRadio`}
                    />
                  )}
                  <Choice
                    name="verify-outcome"
                    label="Already known"
                    checked={outcome === 'EXISTING'}
                    onChoose={() => setChosen('EXISTING')}
                    testId={`${TEST_ID}.OutcomeRadio`}
                  />
                </Choices>

                {outcome === 'NEW_BUG' && (
                  <NewBugFields bug={bug} finding={finding} errors={fieldErrorsOf(log.error)} />
                )}
                {outcome === 'RETURNED' && (
                  <>
                    <Choices legend="Checked">
                      {SURFACES.map((surface) => (
                        <Choice
                          key={surface}
                          name="verify-checked"
                          label={checkedChoiceLabels[surface]}
                          checked={checked === surface}
                          onChoose={() => setChecked(surface)}
                          testId={`${TEST_ID}.CheckedRadio`}
                        />
                      ))}
                    </Choices>
                    {seen && seen.result !== 'CLEARED' && (
                      <p className="m-0 text-[12px] text-ink-3" data-testid={`${TEST_ID}.Replaces`}>
                        {`Replaces ${verdictResultLabels[seen.result]}, recorded by ${seen.recordedBy.displayName}.`}
                      </p>
                    )}
                  </>
                )}
                {outcome === 'EXISTING' && (
                  <IssuePicker
                    projectId={projectId}
                    similar={similar.data?.issues ?? []}
                    picked={picked}
                    onPick={setPicked}
                  />
                )}
              </>
            )}

            {log.error && !isFindingChanged(log.error) && (
              <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
                {findingRefusal(log.error)}
              </p>
            )}

            <DialogFooter className="mt-2 flex-wrap items-center">
              {verifiable && waits !== null && (
                <span className="mr-auto text-[11.5px] text-ink-3">{waits}</span>
              )}
              <Button onClick={onClose} disabled={log.isPending} data-testid={`${TEST_ID}.CancelButton`}>
                Cancel
              </Button>
              {verifiable && (
                <Button
                  type="submit"
                  variant="primary"
                  disabled={waits !== null || log.isPending}
                  aria-busy={log.isPending}
                  data-testid={`${TEST_ID}.ConfirmButton`}
                >
                  {log.isPending ? 'Logging…' : confirmLabel(outcome, finding, picked)}
                </Button>
              )}
            </DialogFooter>
          </form>
        )}
      </DialogContent>
    </Dialog>
  );
}

/** Why the confirmation waits, or null when it need not. */
function waitingFor({
  finding,
  outcome,
  bug,
  pending,
  checked,
  picked,
}: {
  finding: Finding;
  outcome: FindingOutcome | null;
  bug: BugValues;
  pending: boolean;
  checked: Surface | null;
  picked: PickedIssue | null;
}): string | null {
  if (finding.missing.length > 0) return 'Complete the report first.';
  if (outcome === null) return 'Choose what it becomes.';
  if (outcome === 'RETURNED') return checked ? null : 'Choose Screen checked or API only.';
  if (outcome === 'EXISTING') return picked ? null : 'Pick the issue that already describes it.';
  if (!bug.title.trim()) return 'Give the bug a title.';
  return pending ? 'Reading what the bug starts with…' : null;
}

/** Only what the outcome takes; **Not sure** and **No area** send no member. */
function logOf(
  outcome: FindingOutcome,
  rowVersion: number,
  {
    bug,
    checked,
    replaces,
    issueKey,
  }: { bug: BugValues; checked: Surface | null; replaces?: string; issueKey?: string },
): FindingLog {
  if (outcome === 'RETURNED') {
    return { rowVersion, outcome, checked, ...(replaces && { replaces }) };
  }
  if (outcome === 'EXISTING') return { rowVersion, outcome, issueKey };
  return {
    rowVersion,
    outcome,
    title: bug.title.trim(),
    priority: bug.priority,
    ...(bug.stackId && { stackId: bug.stackId }),
    ...(bug.areaId && { areaId: bug.areaId }),
  };
}

function confirmLabel(
  outcome: FindingOutcome | null,
  finding: Finding,
  picked: PickedIssue | null,
): string {
  if (outcome === 'RETURNED') return `Record ${finding.foundInKey} as failed`;
  if (outcome === 'EXISTING') return picked ? `Add to ${picked.key}` : 'Add to the issue';
  return 'Log new bug';
}

/** Somebody else logged or closed it, or made it a question, while the dialog was open. */
function NoLonger({ finding }: { finding: Finding }) {
  return (
    <p role="status" className="m-0 text-[12.5px] text-ink" data-testid={`${TEST_ID}.NoLonger`}>
      {finding.status !== 'OPEN'
        ? `This finding is no longer to verify${finding.issueKey ? `: it is logged as ${finding.issueKey}` : ''}.`
        : 'This finding is now a question: it is ruled before it is logged.'}
    </p>
  );
}

function Logged({
  logged,
  verdictKey,
  onRecordVerdict,
  onClose,
}: {
  logged: Finding;
  /** The found-in issue a verdict can still be recorded on. */
  verdictKey: string | null;
  onRecordVerdict: () => void;
  onClose: () => void;
}) {
  const offered = logged.outcome === 'NEW_BUG' && verdictKey !== null;

  return (
    <div className="mt-3 flex flex-col gap-2">
      <p role="status" className="m-0 text-[13px] text-ink">
        {logged.outcome ? findingOutcomeLabels[logged.outcome] : 'Logged'}
        {': '}
        {logged.issueKey && (
          <RouterLink
            to={`/issues/${encodeURIComponent(logged.issueKey)}`}
            data-testid={`${TEST_ID}.IssueLink`}
            className="font-mono text-steel no-underline hover:underline"
          >
            {logged.issueKey}
          </RouterLink>
        )}
      </p>
      <DialogFooter className="mt-2 flex-wrap">
        <Button autoFocus={!offered} onClick={onClose} data-testid={`${TEST_ID}.DoneButton`}>
          Done
        </Button>
        {offered && (
          <Button
            autoFocus
            variant="primary"
            onClick={onRecordVerdict}
            data-testid={`${TEST_ID}.VerdictButton`}
          >
            {`Record a verdict on ${verdictKey}`}
          </Button>
        )}
      </DialogFooter>
    </div>
  );
}
