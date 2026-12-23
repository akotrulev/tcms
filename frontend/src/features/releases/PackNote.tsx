/** Plan 044, S2 — the tester note of one part: text testers' assistants follow. */
import { useState } from 'react';
import { useSetPackNote } from '../../api/queries';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { MarkdownText } from '../../components/MarkdownText';
import { Button, Textarea } from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { PACK_NOTE_LIMIT, type PartAddress } from './packView';
import { useFocusOnClose } from './useFocusOnClose';

const TEST_ID = 'Pack';

export function PackNote({
  releaseId,
  address,
  note,
  editable,
}: {
  releaseId: string;
  address: PartAddress;
  note: string | null;
  editable: boolean;
}) {
  const save = useSetPackNote(releaseId, address.areaId, address.part);
  const [draft, setDraft] = useState<string | null>(null);
  const [refusal, setRefusal] = useState<string | null>(null);
  const tooLong = (draft?.trim().length ?? 0) > PACK_NOTE_LIMIT;
  useUnsavedWork(draft !== null && draft !== (note ?? ''), 'the tester note');
  const editButton = useFocusOnClose(draft !== null);

  const close = () => {
    setDraft(null);
    setRefusal(null);
  };

  const send = async () => {
    setRefusal(null);
    try {
      await save.mutateAsync({ ...address, note: draft?.trim() || null });
      close();
    } catch (error) {
      setRefusal(refusalText(error));
    }
  };

  return (
    <section
      aria-labelledby="pack-note-heading"
      className="rounded-xl border border-line bg-panel px-4 py-3"
      data-testid={`${TEST_ID}.Note`}
    >
      <div className="flex items-center gap-2">
        <h2 id="pack-note-heading" className="m-0 flex-1 text-[13px] font-semibold text-ink">
          Tester note
        </h2>
        {editable && draft === null && (
          <Button
            ref={editButton}
            size="sm"
            variant="quiet"
            aria-label="Edit the tester note"
            onClick={() => setDraft(note ?? '')}
            data-testid={`${TEST_ID}.NoteEditButton`}
          >
            Edit
          </Button>
        )}
      </div>
      {draft === null ? (
        note ? (
          <MarkdownText text={note} attachments={[]} />
        ) : (
          <p className="m-0 text-[12.5px] text-ink-3">No note.</p>
        )
      ) : (
        <div className="mt-2 flex flex-col gap-2">
          <Textarea
            autoFocus
            aria-label="Tester note"
            className="field-sizing-content min-h-24"
            value={draft}
            readOnly={save.isPending}
            onChange={(event) => setDraft(event.target.value)}
            data-testid={`${TEST_ID}.NoteInput`}
          />
          {refusal && (
            <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
              {refusal}
            </p>
          )}
          <div className="flex flex-wrap items-center gap-2">
            <Button
              size="sm"
              variant="primary"
              disabled={save.isPending || tooLong}
              aria-busy={save.isPending}
              onClick={() => void send()}
              data-testid={`${TEST_ID}.NoteSaveButton`}
            >
              {save.isPending ? 'Saving…' : 'Save'}
            </Button>
            <Button
              size="sm"
              disabled={save.isPending}
              onClick={close}
              data-testid={`${TEST_ID}.NoteCancelButton`}
            >
              Cancel
            </Button>
            {tooLong && <span className="text-[11.5px] text-ink-3">The note is over 2,000 characters.</span>}
          </div>
        </div>
      )}
    </section>
  );
}
