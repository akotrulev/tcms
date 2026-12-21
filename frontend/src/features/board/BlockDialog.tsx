import { useState } from 'react';
import { useBlockIssue } from '../../api/queries';
import { Banner } from '../../components/kit';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogTitle,
  Textarea,
} from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { useReturnFocus } from '../settings/useReturnFocus';

const TEST_ID = 'BlockDialog';

/** The contract's limit on `BlockInput.reason`. */
export const BLOCK_REASON_LIMIT = 500;

/**
 * Marking an issue Blocked (037, S4): **a required reason, then `POST /issues/{key}/block`.**
 *
 * ~~One line of reason posted as a comment, then a transition to the `blocking` status.~~ →
 * superseded (037 D8): Blocked is a mark on the issue, so the dialog posts no comment and moves
 * nothing — the card stays in its column and carries the mark and the reason.
 *
 * The reason is validated here the way the server will (present, at most 500 characters) so the
 * dialog says what is wrong without a round trip, and a request is never sent for either mistake.
 * Anything the server still refuses (a `422 issue-done` when the card finished in another tab) is
 * shown in place by `describeError`, like every other write. On an issue that is already blocked
 * the server replaces the reason, so `currentReason` seeds the field.
 */
export function BlockDialog({
  issueKey,
  currentReason,
  onClose,
}: {
  issueKey: string;
  /** The reason already on the issue, when it is being replaced. */
  currentReason?: string;
  onClose: () => void;
}) {
  const block = useBlockIssue();
  const returnFocus = useReturnFocus();
  const [reason, setReason] = useState(currentReason ?? '');
  const [refused, setRefused] = useState<string | null>(null);

  const trimmed = reason.trim();
  const tooLong = trimmed.length > BLOCK_REASON_LIMIT;
  const problem = trimmed === ''
    ? 'A blocked card says what it is waiting on.'
    : tooLong
      ? `The reason is held to ${BLOCK_REASON_LIMIT} characters; this one is ${trimmed.length}.`
      : null;

  const submit = async () => {
    if (problem !== null) return;
    setRefused(null);
    try {
      await block.mutateAsync({ key: issueKey, reason: trimmed });
      onClose();
    } catch (error) {
      setRefused(describeError(error).body);
    }
  };

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent data-testid={`${TEST_ID}.Dialog`} onCloseAutoFocus={returnFocus}>
        <DialogTitle>{`Block ${issueKey}`}</DialogTitle>
        <DialogDescription>
          It stays in its column and shows a Blocked mark with your reason, until someone unblocks
          it.
        </DialogDescription>

        <form
          className="flex flex-col gap-3"
          onSubmit={(event) => {
            event.preventDefault();
            void submit();
          }}
        >
          <div>
            <label className="mb-1 block text-[12.5px] text-ink-2" htmlFor={`${TEST_ID}-reason`}>
              What is it waiting on?
            </label>
            <Textarea
              id={`${TEST_ID}-reason`}
              rows={3}
              value={reason}
              placeholder="Waiting on the provider's sandbox credentials"
              aria-invalid={tooLong}
              aria-describedby={`${TEST_ID}-hint`}
              onChange={(event) => setReason(event.target.value)}
              data-testid={`${TEST_ID}.ReasonInput`}
            />
            <p
              id={`${TEST_ID}-hint`}
              data-testid={`${TEST_ID}.Hint`}
              className={`m-0 mt-1 text-[11.5px] ${tooLong ? 'text-[color:var(--color-failed)]' : 'text-ink-4'}`}
            >
              {problem ?? `${trimmed.length} of ${BLOCK_REASON_LIMIT}`}
            </p>
          </div>

          {refused && (
            <div role="alert">
              <Banner tone="bad" data-testid={`${TEST_ID}.Refused`}>
                <span>{refused}</span>
              </Banner>
            </div>
          )}
        </form>

        <DialogFooter>
          <Button onClick={onClose} data-testid={`${TEST_ID}.CancelButton`}>
            Cancel
          </Button>
          <Button
            variant="primary"
            disabled={block.isPending || problem !== null}
            data-testid={`${TEST_ID}.ConfirmButton`}
            onClick={() => void submit()}
          >
            {block.isPending ? 'Blocking…' : 'Block'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
