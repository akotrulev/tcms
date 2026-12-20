import { MoreVertical } from 'lucide-react';
import type { BoardIssueCard, BoardOpenRelease } from '../../api/types';
import {
  Button,
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '../../components/ui';
import {
  columnRefusalFor,
  NO_RELEASE,
  planMove,
  type DropTarget,
  type ServerColumn,
} from './cardMove';

/**
 * The `⋮ Move to…` every card carries.
 *
 * **WCAG 2.2 Dragging Movements (2.5.7)**, and story B3's own non-functional requirement: *"Every
 * board action is reachable from the keyboard, including moving a card between columns."* The
 * mockup makes the same point in prose on the board itself — *"Dragging is never the only way"* —
 * and adds the second audience the criterion does not name: **this is also what a touch user gets.**
 *
 * Every column is listed, and the illegal ones are **disabled with the reason on them** rather than
 * hidden (§31's disable-don't-hide). A hidden control reads as "you may not", and a workflow that
 * has no In Progress → Done transition is configuration, not a permission.
 *
 * Both affordances end in {@link resolveColumnMove}, which is why a refusal reads identically
 * however it was attempted — the reason that function is a module and not a handler. The menu asks
 * it the same question the drop does, so a column can never be offered here and refused there.
 *
 * ## An immobile card gets no control at all, and still says why
 *
 * A card whose `allowedTransitions` is empty is an **Epic** (D-r): D31 derives an epic's status from
 * its stories, so no column is reachable and no target is the reason. A disabled trigger over a menu
 * of every column would repeat one sentence per column, so this renders the sentence once and
 * nothing to press — there is no gesture, keyboard path or pointer path that could succeed, which is
 * what "no affordance" has to mean to be honest rather than merely quiet.
 *
 * ## The release column is one entry per group (037)

`In release — Backend 1.1.0`, `In release — Frontend 2.0.0`: choosing one is a drop on that group, so
it ends in the same {@link planMove} and says the same things — a card with a stack goes to its own
group and a notice names it, an unstacked card takes the stack, and with several stacks the plain
entry asks. A board whose release column has no group yet (no stack) keeps the one plain entry, so
the card can still be finished.

~~`Block…` and `Unblock`, read off `allowedTransitions` and `blockedFromStatus`~~ → gone with the
`blocking` status (037 D8): Blocked is a mark, and its menu entries return with the new dialog (FE2).

The sentence comes from `columnRefusalFor` rather than being written here, because a second copy
 * of it is a second copy to drift: its epic branch answers before reading the target at all — the
 * function's own header says so, and it is why the argument below is any column rather than a
 * meaningful one.
 */
export function MoveToMenu({
  card,
  columns,
  openReleases = [],
  onMove,
  disabled = false,
  disabledReason,
  testId,
}: {
  card: BoardIssueCard;
  columns: readonly ServerColumn[];
  /** Each active stack's open release — what the release column's entries are made of. */
  openReleases?: readonly BoardOpenRelease[];
  onMove: (drop: DropTarget) => void;
  /** The caller's own refusal — a missing `issue:write`, not a workflow rule. */
  disabled?: boolean;
  disabledReason?: string;
  testId: string;
}) {
  if (card.allowedTransitions.length === 0) {
    return (
      <p data-testid={`${testId}.Immobile`} className="m-0 text-[10.5px] leading-[1.45] text-ink-4">
        {columns.length > 0 ? columnRefusalFor(card, columns[0]) : null}
      </p>
    );
  }

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button
          variant="quiet"
          size="sm"
          disabled={disabled}
          title={disabled ? disabledReason : undefined}
          aria-label={`Move ${card.key}`}
          data-testid={testId}
          className="size-6 min-h-6 flex-none p-0"
        >
          <MoreVertical aria-hidden className="size-3.5" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        {entriesOf(card, columns, openReleases).map((entry) => {
          const move = planMove(card, entry.drop, columns, openReleases);
          return (
            <DropdownMenuItem
              key={entry.testId}
              disabled={move.outcome !== 'MOVE' && move.outcome !== 'ASK'}
              onSelect={() => {
                if (move.outcome === 'MOVE' || move.outcome === 'ASK') onMove(entry.drop);
              }}
              data-testid={`${testId}.To.${entry.testId}`}
              className="flex-col items-start gap-0"
            >
              <span>{entry.label}</span>
              {/*
                The refusal on its own second line, in the menu, where the reader already is. A
                disabled control cannot carry a tooltip — `disabled:pointer-events-none` means no
                hover ever reaches one — which is the trap the composite board's card spends a
                paragraph on and a menu item simply does not have.
              */}
              {move.outcome === 'REFUSED' && (
                <span className="text-[10.5px] leading-[1.4] text-ink-4">{move.reason}</span>
              )}
              {/*
                `NONE` is the card's own column, and the coarse column already holding its status
                (`resolveColumnMove`). Neither is a refusal: the drop would mean nothing, so the
                entry says nothing rather than inventing a reason for a non-event.
              */}
              {move.outcome === 'NONE' && (
                <span className="text-[10.5px] leading-[1.4] text-ink-4">already here</span>
              )}
            </DropdownMenuItem>
          );
        })}
      </DropdownMenuContent>
    </DropdownMenu>
  );
}

interface MenuEntry {
  drop: DropTarget;
  label: string;
  /** What follows `.To.` in the test id: the column's name, then the group's. */
  testId: string;
}

/**
 * The menu's entries: one per column, and in the release column one per open release.
 *
 * The plain `In release` entry is kept only where it means something: when there is no group to name
 * (no stack), and — beside the groups — for a card with no stack when there are several, as
 * **No release**, which asks. With one stack an untagged card takes it, so a *No release* entry
 * there would promise what the server does not do.
 */
function entriesOf(
  card: BoardIssueCard,
  columns: readonly ServerColumn[],
  openReleases: readonly BoardOpenRelease[],
): MenuEntry[] {
  return columns.flatMap((column): MenuEntry[] => {
    const plain: MenuEntry = { drop: { columnId: column.id }, label: column.name, testId: column.name };
    if (!column.release || openReleases.length === 0) return [plain];

    const groups = openReleases.map((release) => ({
      drop: { columnId: column.id, group: release.stackId },
      label: `${column.name} — ${release.stackName} ${release.version}`,
      testId: `${column.name}.${release.stackName}`,
    }));
    const unasked = card.stack === null && openReleases.length > 1;
    return unasked
      ? [
          ...groups,
          {
            drop: { columnId: column.id, group: NO_RELEASE },
            label: `${column.name} — No release`,
            testId: `${column.name}.${NO_RELEASE}`,
          },
        ]
      : groups;
  });
}
