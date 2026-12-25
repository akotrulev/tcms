/**
 * Plan 051, S3: the Board. The project's board view as it was, inside a frame that adds the sprint
 * strip, the chips, each story's test mark and the story drawer. The stack, the chip and the open
 * story are all in the address. A refinement board gets none of it: its cards are not tested.
 */
import { useCallback, useMemo } from 'react';
import { useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useBoardCards, useBoards, useProject } from '../../api/queries';
import type { BoardIssueCard, ProofIssue } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { PageHeader } from '../../components/PageHeader';
import { SprintStackPicker } from '../releases/SprintStackPicker';
import { useSprint } from '../releases/useSprint';
import { BoardPicker } from '../tracker/BoardPicker';
import {
  WorkStripActionsProvider,
  WorkStripActionsTarget,
} from '../tracker/workStrip';
import {
  asBoardChip,
  BOARD_CHIPS,
  cardsOf,
  chipCounts,
  matchesChip,
  stackOf,
  toTestNotBuilt,
  type BoardChip,
} from './boardChips';
import { BoardFrameContext, type BoardFrame } from './boardFrame';
import { ProjectBoardView } from './ProjectBoardView';
import { StoryDrawer } from './StoryDrawer';
import { BoardChipBar, BoardChipNote, SprintStrip } from './SprintStrip';
import { useBoardProofs } from './useBoardProofs';
import { useWorkFilter } from './useWorkFilter';

export function SprintBoardPage() {
  const { projectId = '' } = useParams();
  return (
    <WorkStripActionsProvider>
      <Board key={projectId} projectId={projectId} />
    </WorkStripActionsProvider>
  );
}

function Board({ projectId }: { projectId: string }) {
  const [params] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  const project = useProject(projectId);
  const boards = useBoards(projectId);
  const boardId = params.get('board') ?? boards.data?.[0]?.id ?? '';
  const tested = boards.data?.find((board) => board.id === boardId)?.kind !== 'REFINEMENT';

  const sprint = useSprint(projectId, { allStacks: true });
  const releaseIds = tested
    ? (sprint.stack ? [sprint.stack] : sprint.stacks).flatMap((stack) =>
        stack.openRelease ? [stack.openRelease.id] : [],
      )
    : [];
  const proofs = useBoardProofs(releaseIds);
  const proofKnown = sprint.state.data !== undefined && !proofs.pending && !proofs.failed;

  const { filters, setParam } = useWorkFilter();
  const cards = useBoardCards(boardId, filters.board);
  const cardByKey = useMemo(() => cardsOf(cards.data?.lanes ?? []), [cards.data]);
  const issueByKey = useMemo(
    () =>
      new Map<string, ProofIssue>(
        proofs.current.flatMap((proof) => proof.issues.map((issue) => [issue.key, issue] as const)),
      ),
    [proofs.current],
  );

  const userId = useCurrentUserId();
  const facts = useMemo(
    () => ({ proofOf: (key: string) => issueByKey.get(key), userId }),
    [issueByKey, userId],
  );
  const chip = asBoardChip(params.get('show'));
  const needsProof = BOARD_CHIPS.some((entry) => entry.id === chip && entry.needsProof);
  /* A chip that cannot be answered narrows nothing: an empty board would read as nothing to test. */
  const applied = needsProof && !proofKnown ? undefined : chip;

  const stackId = sprint.stacks.length > 1 ? sprint.stack?.id : undefined;
  const inStack = useCallback(
    (card: BoardIssueCard) => !stackId || stackOf(card, cardByKey) === stackId,
    [stackId, cardByKey],
  );

  /* One identity until something in it changes: the board rebuilds its drag sensors from it. */
  const frame = useMemo<BoardFrame>(
    () => ({
      shows: (card) => inStack(card) && (!applied || matchesChip(applied, card, facts)),
      stackId,
      proofOf: facts.proofOf,
      proofKnown,
      drawerFor: (card) => {
        if (card.typeLevel === 'EPIC') return undefined;
        const next = new URLSearchParams(params);
        next.set('issue', card.key);
        return `?${next.toString()}`;
      },
    }),
    [inStack, applied, facts, proofKnown, stackId, params],
  );

  const inView = [...cardByKey.values()].filter(inStack);
  const counted = cards.data ? chipCounts(inView, facts) : undefined;
  const counts = Object.fromEntries(
    BOARD_CHIPS.filter((entry) => counted && (proofKnown || !entry.needsProof)).map((entry) => [
      entry.id,
      counted?.[entry.id],
    ]),
  );

  const toggle = (next: BoardChip) =>
    setParam((held) => {
      if (chip === next) held.delete('show');
      else held.set('show', next);
    });

  const notBuilt =
    applied === 'to-test'
      ? toTestNotBuilt(inView, facts).flatMap((card) => {
          const drawer = frame.drawerFor(card);
          return drawer ? [{ key: card.key, drawer }] : [];
        })
      : [];

  const issueKey = tested ? params.get('issue') : null;
  const opened = issueKey ? cardByKey.get(issueKey) : undefined;
  const openedStack = opened && stackOf(opened, cardByKey);
  const close = () => {
    const pushed = (location.state as { openedFromBoard?: boolean } | null)?.openedFromBoard;
    if (pushed) void navigate(-1);
    else setParam((held) => held.delete('issue'));
  };

  return (
    <div>
      <PageHeader
        testId="Board.Header"
        title="Board"
        documentTitle={project.data ? `Board · ${project.data.name}` : 'Board'}
        lead={<BoardPicker projectId={projectId} activeBoardId={boardId} />}
        actions={
          <>
            {tested && <SprintStackPicker sprint={sprint} testId="Board.StackPicker" />}
            <WorkStripActionsTarget />
          </>
        }
      />

      {tested && (
        <div className="mb-3">
          <SprintStrip
            projectId={projectId}
            sprint={sprint}
            proofs={proofs}
            releaseCount={releaseIds.length}
          />
          <BoardChipBar pressed={chip} counts={counts} onToggle={toggle} />
          <BoardChipNote
            pressed={chip}
            waiting={applied !== chip}
            nothing={Boolean(
              applied && cards.data && !inView.some((card) => matchesChip(applied, card, facts)),
            )}
            notBuilt={notBuilt}
            onClear={() => setParam((held) => held.delete('show'))}
          />
        </div>
      )}

      <BoardFrameContext value={tested ? frame : null}>
        <ProjectBoardView projectId={projectId} />
      </BoardFrameContext>

      {issueKey && (
        <StoryDrawer
          key={issueKey}
          projectId={projectId}
          issueKey={issueKey}
          board={
            boards.isError
              ? {
                  data: undefined,
                  isPending: false,
                  isError: true,
                  error: boards.error,
                  refetch: () => void boards.refetch(),
                }
              : { ...cards, refetch: () => void cards.refetch() }
          }
          card={opened}
          releaseId={sprint.stacks.find((stack) => stack.id === openedStack)?.openRelease?.id}
          stacks={{ ...sprint.state, refetch: () => void sprint.state.refetch() }}
          onClose={close}
        />
      )}
    </div>
  );
}
