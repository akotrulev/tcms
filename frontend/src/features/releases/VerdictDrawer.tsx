/**
 * Plan 043, S2 — record or clear one issue's verdict, over the release page, with its history below.
 * What was typed stays on a refusal, and somebody else's verdict is shown before it can be replaced.
 * A runbook run's result fills the result and the note (plan 045), never what was looked at.
 */
import { useState, type RefObject } from 'react';
import { ApiError } from '../../api/client';
import { useTestVerdicts } from '../../api/queries';
import type {
  CheckedSurface,
  ReleaseContents,
  ReleaseIssue,
  TestVerdictInput,
  TestVerdictSummary,
} from '../../api/types';
import { Button } from '../../components/ui';
import { checkedChoiceLabels, checkedSurfaceLabels, verdictResultLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { RemoveFileButton } from '../tracker/RemoveFileButton';
import {
  ChangedNotice,
  CheckDrawer,
  CheckEntry,
  CheckHistory,
  Choice,
  Choices,
  NoteField,
  Refusal,
} from './checkDrawerParts';
import { ReleaseCases, type SuggestedResult } from './ReleaseCases';
import { NOTE_LIMIT } from './releaseSteps';
import { RunPanel, type FromRun } from './RunPanel';
import { filledNote } from './runReport';
import { verdictAuthor } from './testingSummary';

const TEST_ID = 'Verdict';
const RESULTS = ['PASS', 'FAIL', 'NOT_TESTED'] as const;
const SURFACES = ['SCREEN', 'API_ONLY', 'EVIDENCE'] as const;

type Result = TestVerdictInput['result'];

export interface VerdictDrawerProps {
  projectId: string;
  releaseId: string;
  /** A closed release takes no verdict: the drawer then only lists the cases. */
  release: Pick<ReleaseContents, 'version' | 'stackName' | 'status'>;
  /** The row as it now reads, which a refetch under the drawer keeps current. */
  issue: ReleaseIssue;
  saving: boolean;
  onRecord: (input: TestVerdictInput) => Promise<unknown>;
  onClear: (replaces: string) => Promise<unknown>;
  onClose: () => void;
  /** Takes the focus back when the drawer closes. */
  opener: HTMLElement | null;
  /** Takes it instead when a filter has taken the opener's row away. */
  fallback?: RefObject<HTMLElement | null>;
}

export function VerdictDrawer({
  projectId,
  releaseId,
  release,
  issue,
  saving,
  onRecord,
  onClear,
  onClose,
  opener,
  fallback,
}: VerdictDrawerProps) {
  const [result, setResult] = useState<Result | null>(null);
  const [checked, setChecked] = useState<CheckedSurface | null>(null);
  const [note, setNote] = useState('');
  const [linked, setLinked] = useState<string | null>(null);
  const [uploading, setUploading] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const [openedWith] = useState(issue.verdict);
  const [changed, setChanged] = useState(false);
  /* What a save replaces is the verdict the person has been shown: theirs, once a save met it. */
  const seen = changed ? issue.verdict : openedWith;
  const tried = result === 'PASS' || result === 'FAIL';
  const missing = missingFrom({ result, checked, note, uploading });

  const send = async (write: () => Promise<unknown>) => {
    setRefusal(null);
    try {
      await write();
      onClose();
    } catch (error) {
      if (error instanceof ApiError && error.problemType === 'check-changed') setChanged(true);
      else setRefusal(refusalText(error));
    }
  };

  const fillFromRun = (from: FromRun) => {
    setResult(from.result);
    setNote((typed) => filledNote(typed, from.note));
    setLinked(from.runId);
  };
  const linkedNumber =
    linked === null
      ? null
      : linked === issue.run?.runId
        ? issue.run.number
        : issue.run?.failedRun?.number;

  const save = () => {
    if (result === null) return;
    void send(() =>
      onRecord({
        result,
        checked: tried ? checked : null,
        note: note.trim() || null,
        replaces: seen?.id ?? null,
        ...(linked !== null && { runId: linked }),
      }),
    );
  };

  const open = release.status === 'CUT';

  const fillFrom = (suggested: SuggestedResult, lines: string) => {
    setResult(suggested);
    setNote((typed) => (typed.trim() === '' ? lines : typed));
  };

  return (
    <CheckDrawer
      title={
        <>
          <span className="font-mono text-[12.5px] text-ink-3">{issue.key}</span> {issue.title}
        </>
      }
      description={issue.summary ?? (open ? 'Record what you tested.' : 'What its test cases say.')}
      onClose={onClose}
      keepOpen={note !== ''}
      opener={opener}
      fallback={fallback}
    >
      {changed && <Theirs verdict={issue.verdict} />}
      {open && <RunPanel projectId={projectId} releaseId={releaseId} issue={issue} onUse={fillFromRun} />}

      <ReleaseCases
        projectId={projectId}
        releaseId={releaseId}
        issue={issue}
        release={release}
        onUseResults={fillFrom}
      />

      {open && (
        <>
          <Choices legend="Result">
            {RESULTS.map((value) => (
              <Choice
                key={value}
                name="verdict-result"
                label={verdictResultLabels[value]}
                checked={result === value}
                onChoose={() => setResult(value)}
                testId={`${TEST_ID}.ResultRadio`}
              />
            ))}
          </Choices>
          <Choices legend="Checked">
            {SURFACES.map((value) => (
              <Choice
                key={value}
                name="verdict-checked"
                label={checkedChoiceLabels[value]}
                checked={result !== 'NOT_TESTED' && checked === value}
                disabled={result === 'NOT_TESTED'}
                onChoose={() => setChecked(value)}
                testId={`${TEST_ID}.CheckedRadio`}
              />
            ))}
          </Choices>

          <NoteField
            projectId={projectId}
            value={note}
            onChange={setNote}
            onBusyChange={setUploading}
            placeholder="What happened? Needed for Failed and Not tested."
          />

          {linkedNumber != null && (
            <p role="status" className="m-0 text-[11.5px] text-ink-3">
              {`Saving records this from run ${linkedNumber}.`}
            </p>
          )}
          <Refusal text={refusal} />
          <div className="flex flex-wrap items-center gap-2">
            <Button
              variant="primary"
              disabled={saving || missing !== null}
              onClick={save}
              data-testid={`${TEST_ID}.SaveButton`}
            >
              {saving ? 'Saving…' : 'Save'}
            </Button>
            <Button
              disabled={saving || seen === null || seen.result === 'CLEARED'}
              onClick={() => seen && void send(() => onClear(seen.id))}
              data-testid={`${TEST_ID}.ClearButton`}
            >
              Clear
            </Button>
            {missing !== null && <span className="text-[11.5px] text-ink-3">{missing}</span>}
          </div>

          <History projectId={projectId} releaseId={releaseId} issueKey={issue.key} />
        </>
      )}
    </CheckDrawer>
  );
}

/** Why Save waits, or null when it need not. */
function missingFrom({
  result,
  checked,
  note,
  uploading,
}: {
  result: Result | null;
  checked: CheckedSurface | null;
  note: string;
  uploading: boolean;
}): string | null {
  if (uploading) return 'Waiting for the files.';
  if (result === null) return 'Choose a result.';
  if (result !== 'NOT_TESTED' && checked === null) return 'Choose Screen checked, API only or Evidence only.';
  if (result !== 'PASS' && note.trim() === '') return 'Say why in the note.';
  if (note.trim().length > NOTE_LIMIT) return 'The note is over 20,000 characters.';
  return null;
}

/** Somebody else recorded or cleared while the drawer was open. */
function Theirs({ verdict }: { verdict: TestVerdictSummary | null }) {
  return (
    <ChangedNotice
      headline={
        verdict
          ? `${verdict.recordedBy.displayName} recorded ${verdictResultLabels[verdict.result]} while you were here.`
          : 'The verdict changed while you were here.'
      }
      note={verdict?.note ?? null}
    />
  );
}

function History({
  projectId,
  releaseId,
  issueKey,
}: {
  projectId: string;
  releaseId: string;
  issueKey: string;
}) {
  const history = useTestVerdicts(releaseId, issueKey);

  return (
    <CheckHistory state={{ ...history, refetch: () => void history.refetch() }}>
      {(row, heading) => (
        <CheckEntry
          result={verdictResultLabels[row.result]}
          checked={row.checked ? checkedSurfaceLabels[row.checked] : undefined}
          by={verdictAuthor(row)}
          at={row.recordedAt}
          note={row.note}
          attachments={row.attachments}
          actions={(attachment) => (
            <RemoveFileButton
              issueKey={issueKey}
              projectId={projectId}
              attachment={attachment}
              testId={`${TEST_ID}.RemoveFile`}
              afterRemove={heading}
            />
          )}
        />
      )}
    </CheckHistory>
  );
}
