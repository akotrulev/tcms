/**
 * Plan 043, S2 — the release's smoke test, in the verdict drawer's frame: passed or failed, a note, and
 * every one recorded before. Recording again replaces it.
 */
import { useState, type RefObject } from 'react';
import { ApiError } from '../../api/client';
import { useRecordSmokeTest, useRemoveSmokeTestFile, useSmokeTests } from '../../api/queries';
import type { ReleaseContents, SmokeTest, SmokeTestInput } from '../../api/types';
import { Button } from '../../components/ui';
import { verdictResultLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { FileRemoveButton } from '../tracker/RemoveFileButton';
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
import { NOTE_LIMIT } from './releaseSteps';

const TEST_ID = 'Verdict';
const RESULTS = ['PASS', 'FAIL'] as const;

export function SmokeTestDrawer({
  projectId,
  contents,
  onClose,
  opener,
  fallback,
}: {
  projectId: string;
  /** As the page now reads it, so a refetch under the drawer shows somebody else's. */
  contents: ReleaseContents;
  onClose: () => void;
  opener: HTMLElement | null;
  fallback?: RefObject<HTMLElement | null>;
}) {
  const record = useRecordSmokeTest(contents.releaseId);
  const [result, setResult] = useState<SmokeTestInput['result'] | null>(null);
  const [note, setNote] = useState('');
  const [uploading, setUploading] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const [openedWith] = useState(contents.smokeTest);
  const [changed, setChanged] = useState(false);
  const seen = changed ? contents.smokeTest : openedWith;
  const missing = missingFrom({ result, note, uploading });

  const save = async () => {
    if (result === null) return;
    setRefusal(null);
    try {
      await record.mutateAsync({ result, note: note.trim() || null, replaces: seen?.id ?? null });
      onClose();
    } catch (error) {
      if (error instanceof ApiError && error.problemType === 'check-changed') setChanged(true);
      else setRefusal(refusalText(error));
    }
  };

  return (
    <CheckDrawer
      title={`Smoke test: ${contents.stackName} ${contents.version}`}
      description="Did the production deployment work?"
      onClose={onClose}
      keepOpen={note !== ''}
      opener={opener}
      fallback={fallback}
    >
      {changed && <Theirs smokeTest={contents.smokeTest} />}

      <Choices legend="Result">
        {RESULTS.map((value) => (
          <Choice
            key={value}
            name="smoke-result"
            label={verdictResultLabels[value]}
            checked={result === value}
            onChoose={() => setResult(value)}
            testId={`${TEST_ID}.ResultRadio`}
          />
        ))}
      </Choices>

      <NoteField
        projectId={projectId}
        value={note}
        onChange={setNote}
        onBusyChange={setUploading}
        placeholder="What did you try? Needed for Failed."
      />

      <Refusal text={refusal} />
      <div className="flex flex-wrap items-center gap-2">
        <Button
          variant="primary"
          disabled={record.isPending || missing !== null}
          onClick={() => void save()}
          data-testid={`${TEST_ID}.SaveButton`}
        >
          {record.isPending ? 'Saving…' : 'Save'}
        </Button>
        {missing !== null && <span className="text-[11.5px] text-ink-3">{missing}</span>}
      </div>

      <History projectId={projectId} releaseId={contents.releaseId} />
    </CheckDrawer>
  );
}

function missingFrom({
  result,
  note,
  uploading,
}: {
  result: SmokeTestInput['result'] | null;
  note: string;
  uploading: boolean;
}): string | null {
  if (uploading) return 'Waiting for the files.';
  if (result === null) return 'Choose a result.';
  if (result === 'FAIL' && note.trim() === '') return 'Say why in the note.';
  if (note.trim().length > NOTE_LIMIT) return 'The note is over 20,000 characters.';
  return null;
}

function Theirs({ smokeTest }: { smokeTest: SmokeTest | null }) {
  return (
    <ChangedNotice
      headline={
        smokeTest
          ? `${smokeTest.recordedBy.displayName} recorded ${verdictResultLabels[smokeTest.result]} while you were here.`
          : 'The smoke test changed while you were here.'
      }
      note={smokeTest?.note ?? null}
    />
  );
}

function History({ projectId, releaseId }: { projectId: string; releaseId: string }) {
  const history = useSmokeTests(releaseId);

  return (
    <CheckHistory state={{ ...history, refetch: () => void history.refetch() }}>
      {(row, heading) => (
        <SmokeEntry projectId={projectId} releaseId={releaseId} row={row} heading={heading} />
      )}
    </CheckHistory>
  );
}

function SmokeEntry({
  projectId,
  releaseId,
  row,
  heading,
}: {
  projectId: string;
  releaseId: string;
  row: SmokeTest;
  heading: RefObject<HTMLHeadingElement | null>;
}) {
  const remove = useRemoveSmokeTestFile(releaseId, row.id);

  return (
    <CheckEntry
      result={verdictResultLabels[row.result]}
      by={row.recordedBy.displayName}
      at={row.recordedAt}
      note={row.note}
      attachments={row.attachments}
      actions={(attachment) => (
        <FileRemoveButton
          projectId={projectId}
          attachment={attachment}
          testId={`${TEST_ID}.RemoveFile`}
          afterRemove={heading}
          remove={remove.mutateAsync}
        />
      )}
    />
  );
}
