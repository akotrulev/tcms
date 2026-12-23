import { useState } from 'react';
import { Field } from '../../components/kit/Field';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogTitle,
  Textarea,
} from '../../components/ui';

const TEST_ID = 'BoardCard.AskDialog';

/**
 * Asking for a proposal from a card (048, S2). It stays open, note intact, until the server takes the
 * request. A job already waiting keeps its own note, so none is asked for then.
 */
export function AskProposalDialog({
  issueKey,
  waiting,
  opener,
  pending,
  onAsk,
  onClose,
}: {
  issueKey: string;
  /** A job for the issue is waiting already. */
  waiting: boolean;
  /** The menu trigger that opened this, which takes the focus back. */
  opener: HTMLElement | null;
  pending: boolean;
  /** True when the server took the request. */
  onAsk: (note: string | undefined) => Promise<boolean>;
  onClose: () => void;
}) {
  const [note, setNote] = useState('');

  const submit = async () => {
    if (await onAsk(waiting ? undefined : note.trim() || undefined)) onClose();
  };

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent
        data-testid={TEST_ID}
        onCloseAutoFocus={(event) => {
          event.preventDefault();
          opener?.focus();
        }}
      >
        <DialogTitle>{`Ask for a proposal on ${issueKey}`}</DialogTitle>
        <DialogDescription>
          {waiting
            ? 'A request is already waiting. This runs it on your AI key.'
            : 'Acceptance criteria and a breakdown are proposed on your AI key. Nothing is added until you accept it.'}
        </DialogDescription>
        <form
          onSubmit={(event) => {
            event.preventDefault();
            void submit();
          }}
        >
          {!waiting && (
            <Field label="Note (optional)" htmlFor="board-ask-note">
              <Textarea
                id="board-ask-note"
                rows={3}
                maxLength={1000}
                value={note}
                onChange={(event) => setNote(event.target.value)}
                data-testid="Refinement.NoteInput"
              />
            </Field>
          )}
          <DialogFooter>
            <Button onClick={onClose} data-testid={`${TEST_ID}.CancelButton`}>
              Cancel
            </Button>
            <Button
              type="submit"
              variant="primary"
              disabled={pending}
              aria-busy={pending}
              data-testid={`${TEST_ID}.ConfirmButton`}
            >
              Ask
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
