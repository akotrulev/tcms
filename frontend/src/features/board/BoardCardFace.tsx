import { useDraggable } from '@dnd-kit/core';
import { ChevronsUp, CircleX, Flag, GitMerge, GripVertical, Link2, ListChecks } from 'lucide-react';
import {
  useEffect,
  useRef,
  type KeyboardEventHandler,
  type MouseEventHandler,
  type PointerEventHandler,
} from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { BoardIssueCard, BoardOpenRelease, CardNeed } from '../../api/types';
import { BehindMark } from '../../components/BehindMark';
import { Identifier } from '../../components/Identifier';
import { Badge } from '../../components/kit';
import { cn } from '../../lib/cn';
import { mergeWaitingMarkLabels, priorityLabels } from '../../lib/labels';
import { labelFill } from '../../lib/statusColors';
import { AiEligibleMarker } from '../tracker/AiEligibleMarker';
import { TypeIcon } from '../tracker/TypeIcon';
import { useBlockActions } from './blockActions';
import { OPENED_FROM_BOARD, useBoardFrame } from './boardFrame';
import { CardRefinementState } from './CardRefinementState';
import { MoveToMenu } from './MoveToMenu';
import { ProofMark } from './ProofMark';
import { ReadinessSignals } from './ReadinessSignals';
import { useRefinementCards } from './refinementCards';
import type { DropTarget, ServerColumn } from './cardMove';

const CLICK_AFTER_DRAG_WINDOW_MS = 300;

const PRIORITY_INK = {
  CRITICAL: 'text-[color:var(--color-failed)]',
  HIGH: 'text-[color:var(--color-warning)]',
} as const;

const BOARD_CARD_ID = 'ProjectBoard.Card';

/**
 * The board card (037, S1): what the team needs to pick the work up, and nothing from the result of
 * testing, which left the workflow.
 *
 * Row one is the grip, type, key, priority (critical and high only) and assignee. Then the title,
 * the **Blocked** mark, the readiness signals (refinement board only) and a wrapping meta line:
 * epic title, stack chip, `→ version` while the card only targets a release, labels, AI eligible,
 * sub-tasks `n/m`, due or overdue.
 *
 * ~~Estimate, "not in %", the linked-cases row and result bar, **Run linked cases**, the "also on"
 * badges and "Blocked from".~~ → removed (AC14): the estimate and the test results stay on the issue.
 *
 * **The Blocked mark is text.** The word *Blocked* and the reason are both in the DOM, the reason
 * cut to one line by CSS and whole in `title` and in the accessible text, so colour is never the only
 * signal. Its test id is `ProjectBoard.Card.<key>.Blocked`, whatever cell the card is drawn in:
 * a key is on a board once, so the id is unique without the lane's name in it (the drag overlay's
 * copy keeps its own prefix).
 *
 * **A failed verdict is a mark** (plan 043 S5): `Failed in Backend 2.4.0`, the icon and the words, while
 * the server says the issue has failed there and is not done, as `ProjectBoard.Card.<key>.Failed`.
 *
 * **A waiting merge is a mark too** (plan 038 S3): `Merged · needs a stack | a second person | a move`,
 * the icon and the words, under the Blocked mark, as `ProjectBoard.Card.<key>.MergeWaiting`.
 *
 * **On the Board page a story also says where its tests stand** (plan 051), as `Board.Card.Proof`, and
 * its title opens the story drawer rather than the issue page. Both come from `boardFrame.ts`, so a
 * card drawn without it is as it was.
 *
 * **Needs are marks too** (plan 042 S2): `Needs API-7` or `Needs 2`, with the word *behind* when any
 * of them is, and `Needed by …` beside it; with two or more, the keys are in `title` and in the
 * accessible text. Ids `ProjectBoard.Card.<key>.Needs` and `….NeededBy`.
 *
 * **The proposal's state is the card's foot** (plan 048 S2), on a refinement board only: `Proposing`,
 * why the job waits, or `7 to review`, as `BoardCard.RefinementState`.
 *
 * **The stack chip is the parent's decision** (`stackChip`): two or more active stacks, and not
 * inside the card's own group, where the heading already says it.
 *
 * Dragging: the whole card takes the pointer; only the grip takes the keyboard, so the article never
 * nests an interactive role around the title link and the menu. The click that ends a pointer drag
 * is swallowed.
 */
export function BoardCardFace({
  card,
  columns,
  openReleases = [],
  onMove,
  readiness = false,
  stackChip = false,
  canMove,
  moveRefusal,
  overlay = false,
  testId,
}: {
  card: BoardIssueCard;
  columns: readonly ServerColumn[];
  /** The release column's groups, for the menu's In release entries. */
  openReleases?: readonly BoardOpenRelease[];
  onMove: (drop: DropTarget) => void;
  /** Whether this board grooms work. */
  readiness?: boolean;
  /** Draw the stack's name on the card. */
  stackChip?: boolean;
  /** The caller's `issue:write` verdict. */
  canMove: boolean;
  moveRefusal: string | undefined;
  /** The copy inside `DragOverlay`: no draggable registration, no fading of the original. */
  overlay?: boolean;
  testId: string;
}) {
  const movable = card.allowedTransitions.length > 0 && canMove;
  const immobile = card.allowedTransitions.length === 0;
  const priority =
    card.priority === 'CRITICAL' || card.priority === 'HIGH' ? card.priority : null;

  const { attributes, listeners, setNodeRef, setActivatorNodeRef, isDragging } = useDraggable({
    id: card.key,
    disabled: overlay || !movable,
  });

  const draggedRecently = useRef(false);
  useEffect(() => {
    if (isDragging) {
      draggedRecently.current = true;
      return;
    }
    if (!draggedRecently.current) return;
    const timer = setTimeout(() => {
      draggedRecently.current = false;
    }, CLICK_AFTER_DRAG_WINDOW_MS);
    return () => clearTimeout(timer);
  }, [isDragging]);

  const startPointerDrag = listeners?.onPointerDown as PointerEventHandler | undefined;
  const onPointerDown: PointerEventHandler<HTMLElement> = (event) => {
    draggedRecently.current = false;
    startPointerDrag?.(event);
  };
  const swallowClickThatEndsDrag: MouseEventHandler<HTMLElement> = (event) => {
    if (!draggedRecently.current) return;
    draggedRecently.current = false;
    event.preventDefault();
    event.stopPropagation();
  };

  const blockActions = useBlockActions();
  const refinement = useRefinementCards();
  const frame = useBoardFrame();
  const proof = frame?.proofOf(card.key);
  const drawer = frame?.drawerFor(card);
  const moveMenu = (
    <MoveToMenu
      card={card}
      columns={columns}
      openReleases={openReleases}
      onMove={onMove}
      onBlock={overlay || !blockActions ? undefined : () => blockActions.block(card.key)}
      onUnblock={overlay || !blockActions ? undefined : () => blockActions.unblock(card.key)}
      disabled={!canMove}
      disabledReason={moveRefusal}
      testId={`${testId}.Move`}
    />
  );
  const revealOnHover =
    'opacity-0 group-hover:opacity-100 group-focus-within:opacity-100 focus-within:opacity-100';

  return (
    <article
      ref={overlay ? undefined : setNodeRef}
      data-testid={testId}
      onPointerDown={movable && !overlay ? onPointerDown : undefined}
      onClickCapture={swallowClickThatEndsDrag}
      className={cn(
        'group relative overflow-hidden rounded-lg border border-line bg-raised px-[11px] pt-[9px] pb-2.5 shadow-e1',
        'transition-colors duration-150 hover:border-line-strong motion-reduce:transition-none',
        movable && !overlay && 'cursor-grab',
        isDragging && 'opacity-40',
        overlay && 'shadow-e3 ring-2 ring-steel',
        card.typeLevel === 'EPIC' && 'border-l-2 border-l-[color:var(--color-viz-2)]',
      )}
    >
      <div className="flex min-h-[22px] items-center gap-1.5">
        {movable && !overlay && (
          <button
            type="button"
            ref={setActivatorNodeRef}
            {...attributes}
            onKeyDown={listeners?.onKeyDown as KeyboardEventHandler | undefined}
            aria-label={`Drag ${card.key}`}
            data-testid={`${testId}.DragHandle`}
            className={cn(
              '-ml-1.5 flex size-5 flex-none cursor-grab touch-none items-center justify-center',
              'rounded-sm border-0 bg-transparent p-0 text-ink-4 hover:text-ink-2',
              'opacity-0 group-hover:opacity-100 focus-visible:opacity-100',
              'focus-visible:outline-2 focus-visible:outline-[color:var(--color-given)]',
            )}
          >
            <GripVertical aria-hidden className="size-3.5" />
          </button>
        )}

        <TypeIcon
          type={{
            name: card.typeName,
            level: card.typeLevel,
            countsTowardCompletion: card.countsTowardCompletion,
          }}
          data-testid={`${testId}.Type`}
        />
        <Identifier variant="muted" testId={`${testId}.Key`} className="text-[11.5px] text-ink-3">
          {card.key}
        </Identifier>

        <span className="flex-1" />

        {priority && (
          <span
            data-testid={`${testId}.Priority`}
            className={cn('inline-flex items-center gap-0.5 text-[11px] font-semibold', PRIORITY_INK[priority])}
          >
            <ChevronsUp aria-hidden size={12} />
            {priorityLabels[priority]}
          </span>
        )}

        {card.assignee && (
          <span
            data-testid={`${testId}.Assignee`}
            title={card.assignee.displayName}
            className={cn(
              'grid size-[22px] flex-none place-items-center rounded-full bg-[color:var(--color-viz-2)]',
              'font-mono text-[9px] font-semibold text-rail',
            )}
          >
            <span aria-hidden>{initialsOf(card.assignee.displayName)}</span>
            <span className="sr-only">{card.assignee.displayName}</span>
          </span>
        )}
      </div>

      <RouterLink
        to={drawer ? { search: drawer } : `/issues/${encodeURIComponent(card.key)}`}
        state={drawer ? OPENED_FROM_BOARD : undefined}
        data-testid={`${testId}.Title`}
        className="mt-[5px] mb-2 block text-[13.5px] leading-[1.4] font-medium text-ink no-underline hover:text-steel hover:underline"
      >
        {card.title}
      </RouterLink>

      {card.blocked && (
        <p
          data-testid={overlay ? `${testId}.Blocked` : `${BOARD_CARD_ID}.${card.key}.Blocked`}
          title={card.blocked.reason}
          className={cn(
            'm-0 mb-2 flex min-w-0 items-center gap-1 text-[11.5px] leading-[1.4]',
            'text-[color:var(--color-blocked)]',
          )}
        >
          <Flag aria-hidden size={12} className="flex-none" />
          <span className="flex-none font-semibold">Blocked</span>
          <span className="min-w-0 truncate text-ink-3">{card.blocked.reason}</span>
        </p>
      )}

      {card.failedIn && (
        <p
          data-testid={overlay ? `${testId}.Failed` : `${BOARD_CARD_ID}.${card.key}.Failed`}
          className="m-0 mb-2 flex min-w-0 items-center gap-1 text-[11.5px] leading-[1.4] text-[color:var(--color-failed)]"
        >
          <CircleX aria-hidden size={12} className="flex-none" />
          <span className="min-w-0 truncate font-semibold">
            {`Failed in ${card.failedIn.stackName} ${card.failedIn.version}`}
          </span>
        </p>
      )}

      {card.mergeWaiting && (
        <p
          data-testid={overlay ? `${testId}.MergeWaiting` : `${BOARD_CARD_ID}.${card.key}.MergeWaiting`}
          className="m-0 mb-2 flex min-w-0 items-center gap-1 text-[11.5px] leading-[1.4] text-ink-2"
        >
          <GitMerge aria-hidden size={12} className="flex-none text-steel" />
          <span className="min-w-0 truncate">
            <span className="font-semibold">Merged</span>
            {` · ${mergeWaitingMarkLabels[card.mergeWaiting]}`}
          </span>
        </p>
      )}

      {card.needs.length > 0 && (
        <NeedsMark
          verb="Needs"
          needs={card.needs}
          showBehind
          testId={overlay ? `${testId}.Needs` : `${BOARD_CARD_ID}.${card.key}.Needs`}
        />
      )}
      {card.neededBy.length > 0 && (
        <NeedsMark
          verb="Needed by"
          needs={card.neededBy}
          testId={overlay ? `${testId}.NeededBy` : `${BOARD_CARD_ID}.${card.key}.NeededBy`}
        />
      )}

      {readiness && <ReadinessSignals card={card} testId={`${testId}.Readiness`} />}

      <div
        data-testid={`${testId}.Meta`}
        className="flex flex-wrap items-center gap-x-2.5 gap-y-1 text-[11.5px] text-ink-3"
      >
        {proof && (
          <ProofMark issue={proof} testId={overlay ? `${testId}.Proof` : 'Board.Card.Proof'} />
        )}

        {card.epicTitle && (
          <span data-testid={`${testId}.Epic`} title="Epic" className="max-w-full truncate">
            {card.epicTitle}
          </span>
        )}

        {stackChip && card.stack && (
          <Badge tone="plain" data-testid={`${testId}.Stack`}>
            {card.stack.name}
          </Badge>
        )}

        {card.releaseState === 'TARGETING' && card.releaseVersion && (
          <span data-testid={`${testId}.Target`}>
            <span aria-hidden>{`→ ${card.releaseVersion}`}</span>
            <span className="sr-only">{`targeting release ${card.releaseVersion}`}</span>
          </span>
        )}

        {card.labels.map((label) => (
          <span
            key={label.id}
            data-testid={`${testId}.Label.${label.name}`}
            className="inline-flex items-center gap-1.5"
          >
            <span
              aria-hidden
              className="size-[7px] flex-none rounded-full"
              style={{ backgroundColor: labelFill(label.color) }}
            />
            {label.name}
          </span>
        ))}

        <AiEligibleMarker eligible={card.agentEligible} data-testid={`${testId}.AiEligible`} />

        {card.subtaskTotal > 0 && (
          <span
            data-testid={`${testId}.Subtasks`}
            className={cn(
              'inline-flex items-center gap-1',
              card.subtaskDone === card.subtaskTotal && 'text-[color:var(--color-passed)]',
            )}
          >
            <ListChecks aria-hidden size={12} />
            <Identifier variant="muted" className="text-[11px] text-inherit">
              {`${card.subtaskDone}/${card.subtaskTotal}`}
            </Identifier>
            <span className="sr-only">{' sub-tasks'}</span>
          </span>
        )}

        {card.dueDate && (
          <span
            data-testid={`${testId}.Due`}
            className={cn(card.overdue && 'font-semibold text-[color:var(--color-failed)]')}
          >
            {card.overdue ? `overdue ${card.dueDate}` : `due ${card.dueDate}`}
          </span>
        )}
      </div>

      {refinement && (
        <CardRefinementState
          issueKey={card.key}
          waiting={card.refinementWaiting}
          refinement={refinement}
          testId={overlay ? `${testId}.RefinementState` : 'BoardCard.RefinementState'}
        />
      )}

      {card.allStoriesDone && (
        <p
          data-testid={`${testId}.AllStoriesDone`}
          className="m-0 mt-1.5 text-[11px] leading-[1.4] text-[color:var(--color-passed)]"
        >
          Every story under this epic is done.
        </p>
      )}

      {!overlay && immobile && <div className="mt-1.5">{moveMenu}</div>}
      {!overlay && !immobile && (
        <div className={cn('absolute right-1.5 bottom-1.5', revealOnHover)}>{moveMenu}</div>
      )}
    </article>
  );
}

function NeedsMark({
  verb,
  needs,
  showBehind = false,
  testId,
}: {
  verb: 'Needs' | 'Needed by';
  needs: readonly CardNeed[];
  showBehind?: boolean;
  testId: string;
}) {
  const behind = showBehind && needs.some((need) => need.behind);
  const keys = needs
    .map((need) => (showBehind && need.behind ? `${need.key} (behind)` : need.key))
    .join(', ');
  const full = `${verb} ${keys}`;

  return (
    <p
      data-testid={testId}
      title={full}
      className="m-0 mb-2 flex min-w-0 items-center gap-1 text-[11.5px] leading-[1.4] text-ink-2"
    >
      <Link2 aria-hidden size={12} className="flex-none text-steel" />
      {needs.length === 1 ? (
        <>
          <span className="min-w-0 truncate">{`${verb} ${needs[0].key}`}</span>
          {behind && <BehindMark />}
        </>
      ) : (
        <>
          <span aria-hidden className="flex min-w-0 items-center gap-1">
            <span className="truncate">{`${verb} ${needs.length}`}</span>
            {behind && <BehindMark />}
          </span>
          <span className="sr-only">{full}</span>
        </>
      )}
    </p>
  );
}

/**
 * The first letter of the first two words, upper-cased.
 *
 * Local and unexported: it has one caller and `lib/format.ts` earns a display helper on the second
 * one. A name with one word answers one letter rather than padding, which is what a mononym should
 * look like.
 */
function initialsOf(displayName: string): string {
  return displayName
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0].toUpperCase())
    .join('');
}
