/** Plan 045, S5 — the runbook's notes: how to reach the environment, data and what is not covered. */
import { useState } from 'react';
import { useRunbook, useSetRunbookNotes } from '../../api/queries';
import type { RunbookNotes } from '../../api/types';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { MarkdownText } from '../../components/MarkdownText';
import { Panel } from '../../components/PageHeader';
import { Button, Textarea } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { refusalText } from '../../lib/refusalText';
import { useFocusOnClose } from '../releases/useFocusOnClose';
import { History } from './History';
import { isChangedSince, NOTES_LIMIT } from './runbookDraft';
import { TheirText } from './TheirText';

const TEST_ID = 'Runbook';

export function NotesPanel({
  projectId,
  areaId,
  notes,
}: {
  projectId: string;
  areaId: string | null;
  notes: RunbookNotes | null;
}) {
  const [editing, setEditing] = useState(false);
  const editButton = useFocusOnClose(editing);
  const save = useSetRunbookNotes(projectId, areaId);

  return (
    <Panel
      title="Notes"
      testId={`${TEST_ID}.Notes`}
      actions={
        !editing && (
          <Button
            ref={editButton}
            size="sm"
            aria-label={notes ? 'Edit notes' : 'Write notes'}
            onClick={() => setEditing(true)}
            data-testid={`${TEST_ID}.EditNotesButton`}
          >
            {notes ? 'Edit' : 'Write'}
          </Button>
        )
      }
    >
      {editing ? (
        <NotesEditor
          projectId={projectId}
          areaId={areaId}
          notes={notes}
          onClose={() => setEditing(false)}
        />
      ) : notes ? (
        <div className="flex flex-col gap-2">
          <MarkdownText text={notes.body} attachments={[]} />
          <p className="m-0 text-[11.5px] text-ink-3">
            {`Written by ${notes.writtenBy.displayName}${notes.byAssistant ? '’s assistant' : ''}, ${formatDateTime(notes.writtenAt)}`}
          </p>
          <History
            projectId={projectId}
            areaId={areaId}
            testId={null}
            of="the notes"
            currentRevisionId={notes.revisionId}
            onRestore={(revision) =>
              save.mutateAsync({ body: revision.body, replaces: notes.revisionId })
            }
            locator={`${TEST_ID}.NotesHistory`}
          />
        </div>
      ) : (
        <p className="m-0 text-[12.5px] text-ink-3">No notes yet.</p>
      )}
    </Panel>
  );
}

function NotesEditor({
  projectId,
  areaId,
  notes,
  onClose,
}: {
  projectId: string;
  areaId: string | null;
  notes: RunbookNotes | null;
  onClose: () => void;
}) {
  const book = useRunbook(projectId, areaId);
  const save = useSetRunbookNotes(projectId, areaId);
  const [start] = useState(notes?.body ?? '');
  const [body, setBody] = useState(start);
  const [replaces, setReplaces] = useState(notes?.revisionId ?? null);
  const [theirs, setTheirs] = useState<RunbookNotes | null>(null);
  const [refusal, setRefusal] = useState<string | null>(null);
  useUnsavedWork(body !== start, 'the runbook notes');

  const submit = async () => {
    setRefusal(null);
    try {
      await save.mutateAsync({ body, ...(replaces !== null && { replaces }) });
      onClose();
    } catch (error) {
      if (isChangedSince(error)) {
        const now = (await book.refetch()).data?.notes;
        if (now) {
          setTheirs(now);
          setReplaces(now.revisionId);
          return;
        }
      }
      setRefusal(refusalText(error));
    }
  };

  return (
    <form
      aria-label="Edit notes"
      className="flex flex-col gap-2.5"
      data-testid={`${TEST_ID}.NotesEditor`}
      onSubmit={(event) => {
        event.preventDefault();
        void submit();
      }}
    >
      {theirs && (
        <TheirText writtenBy={theirs.writtenBy} writtenAt={theirs.writtenAt} body={theirs.body} />
      )}
      <Textarea
        autoFocus
        aria-label="Notes (Markdown)"
        className="field-sizing-content max-h-[60vh] min-h-28 font-mono"
        maxLength={NOTES_LIMIT}
        value={body}
        onChange={(event) => setBody(event.target.value)}
        data-testid={`${TEST_ID}.NotesInput`}
      />
      {refusal && (
        <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
          {refusal}
        </p>
      )}
      <div className="flex gap-2">
        <Button
          size="sm"
          type="submit"
          aria-label="Save notes"
          disabled={save.isPending}
          aria-busy={save.isPending}
          data-testid={`${TEST_ID}.SaveNotesButton`}
        >
          {save.isPending ? 'Saving…' : 'Save'}
        </Button>
        <Button
          size="sm"
          variant="quiet"
          disabled={save.isPending}
          onClick={onClose}
          data-testid={`${TEST_ID}.CancelNotesButton`}
        >
          Cancel
        </Button>
      </div>
    </form>
  );
}
