import { useState } from 'react';
import type { BoardIssueCard, BoardOpenRelease } from '../../api/types';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogTitle,
} from '../../components/ui';
import { useReturnFocus } from '../settings/useReturnFocus';

const TEST_ID = 'PickStack';

/** What the dialog's radio group holds: a stack's id, or this word for *Done without a release*. */
const WITHOUT = 'without';

/**
 * Pick a release stack (037, S3) — the question a drop on **In release** asks when the card has no
 * stack and the project has several (AC8, J2).
 *
 * One radio per active stack with its open version, then **Done without a release**. Nothing is
 * chosen to begin with, and **Put in release** waits for a choice: a preselected answer would be the
 * guess the server declines to make for an assistant. The choice goes back as a stack id, or as
 * `null` for *without*, which sends the move with no `stackId` — the server then finishes the card
 * with no release, which is what the person asked for.
 *
 * **Cancel sends nothing.** The move was never started — the board's moves are not optimistic — so
 * there is nothing to take back, and the card is where it was.
 */
export function PickStackDialog({
  card,
  openReleases,
  pending,
  onChoose,
  onCancel,
}: {
  card: BoardIssueCard;
  openReleases: readonly BoardOpenRelease[];
  pending: boolean;
  onChoose: (stackId: string | null) => void;
  onCancel: () => void;
}) {
  const [choice, setChoice] = useState<string | null>(null);
  const returnFocus = useReturnFocus();

  return (
    <Dialog open onOpenChange={(open) => !open && onCancel()}>
      <DialogContent data-testid={`${TEST_ID}.Dialog`} onCloseAutoFocus={returnFocus}>
        <DialogTitle>{`Put ${card.key} in a release`}</DialogTitle>
        <DialogDescription>
          {`${card.key} has no stack. Pick the stack whose open release it joins, or finish it without one.`}
        </DialogDescription>

        <fieldset className="m-0 mt-4 flex flex-col gap-2 border-0 p-0">
          <legend className="sr-only">Release stack</legend>
          {openReleases.map((release) => (
            <label key={release.stackId} className="flex cursor-pointer items-center gap-2 text-[13px] text-ink">
              <input
                type="radio"
                name={`${TEST_ID}-stack`}
                value={release.stackId}
                checked={choice === release.stackId}
                onChange={() => setChoice(release.stackId)}
                data-testid={`${TEST_ID}.Option.${release.stackName}`}
              />
              {`${release.stackName} ${release.version}`}
            </label>
          ))}
          <label className="flex cursor-pointer items-center gap-2 text-[13px] text-ink">
            <input
              type="radio"
              name={`${TEST_ID}-stack`}
              value={WITHOUT}
              checked={choice === WITHOUT}
              onChange={() => setChoice(WITHOUT)}
              data-testid={`${TEST_ID}.Option.Without`}
            />
            Done without a release
          </label>
        </fieldset>

        <DialogFooter>
          <Button onClick={onCancel} data-testid={`${TEST_ID}.CancelButton`}>
            Cancel
          </Button>
          <Button
            variant="primary"
            disabled={choice === null || pending}
            title={choice === null ? 'Pick a stack, or Done without a release.' : undefined}
            data-testid={`${TEST_ID}.ConfirmButton`}
            onClick={() => choice !== null && onChoose(choice === WITHOUT ? null : choice)}
          >
            {pending ? 'Moving…' : 'Put in release'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
