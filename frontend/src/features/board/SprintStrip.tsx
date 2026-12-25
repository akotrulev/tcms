/**
 * Plan 051, S3: the sprint strip. The open release of the stack in view, and the chips that narrow
 * the board. The two load and fail on their own: a chip stays where it is while the release does not
 * read.
 */
import { Link as RouterLink } from 'react-router-dom';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { Chip, ResultBar } from '../../components/kit';
import { Button, Skeleton } from '../../components/ui';
import type { ReleaseProof } from '../../api/types';
import { formatDate } from '../../lib/format';
import { AddStackHint } from '../releases/AddStackHint';
import type { Sprint } from '../releases/useSprint';
import { BOARD_CHIPS, type BoardChip } from './boardChips';
import { OPENED_FROM_BOARD } from './boardFrame';
import type { BoardProofs } from './useBoardProofs';

export function SprintStrip({
  projectId,
  sprint,
  proofs,
  releaseCount,
}: {
  projectId: string;
  sprint: Sprint;
  proofs: BoardProofs;
  /** How many open releases are in view, each with a proof of its own to read. */
  releaseCount: number;
}) {
  const { state } = sprint;

  return (
    <DataRegion
      testId="Board.Sprint.Region"
      state={{
        data: state.data && proofs.loaded.length === releaseCount ? proofs.loaded : undefined,
        isPending: state.isPending || proofs.pending,
        isError: state.isError || proofs.failed,
        error: state.error ?? proofs.error,
        isFetching: state.isFetching || proofs.fetching,
        dataUpdatedAt: proofs.updatedAt || state.dataUpdatedAt,
        refetch: () => {
          void state.refetch();
          proofs.refetch();
        },
      }}
      skeleton={
        /* With every stack in view nothing is coming, so nothing holds its place. */
        sprint.stacks.length > 1 && !sprint.stack ? <></> : <Skeleton className="mb-3 h-11 rounded-md" />
      }
    >
      {(loaded) => {
        if (sprint.stacks.length === 0) {
          return (
            <p className="m-0 mb-3 text-[12.5px] text-ink-2">
              <AddStackHint projectId={projectId} testId="Board.Sprint.AddStack" />
            </p>
          );
        }
        if (sprint.stack && !sprint.release) {
          return (
            <p data-testid="Board.Sprint" className="m-0 mb-3 text-[12.5px] text-ink-2">
              {`${sprint.stack.name} has no open release.`}
            </p>
          );
        }
        /* With every stack in view there is no one release to show. */
        const proof = loaded.find((row) => row.releaseId === sprint.release?.id);
        return proof ? <ReleaseSummary proof={proof} /> : null;
      }}
    </DataRegion>
  );
}

function ReleaseSummary({ proof }: { proof: ReleaseProof }) {
  const { total, passed, failed, blockedOrSkipped, notRun, stale } = proof.totals.cases;
  const left = notRun + stale;

  return (
    <section
      data-testid="Board.Sprint"
      aria-label="Sprint"
      className="mb-3 flex flex-wrap items-center gap-x-6 gap-y-2"
    >
      <div>
        <h2 className="m-0 text-[15px] font-semibold text-ink">
          {`${proof.stackName} ${proof.version}`}
        </h2>
        <p className="m-0 text-[12px] text-ink-2">
          {proof.targetDate ? `Target ${formatDate(proof.targetDate)}` : 'No target date'}
        </p>
      </div>
      {total === 0 ? (
        <p className="m-0 text-[12px] text-ink-2">No linked test case in this release yet.</p>
      ) : (
        <div className="flex min-w-0 max-w-[420px] flex-1 basis-[220px] flex-col gap-1">
          <ResultBar
            passed={passed}
            failed={failed}
            blocked={blockedOrSkipped}
            untested={left}
          />
          <p className="m-0 text-[12px] text-ink-2">
            {`${passed} passed · ${failed} failed · ${blockedOrSkipped} blocked or skipped · ${left} not run`}
          </p>
        </div>
      )}
    </section>
  );
}

export function BoardChipBar({
  pressed,
  counts,
  onToggle,
}: {
  pressed: BoardChip | undefined;
  /** A chip with no entry is one whose count is not known, which is not zero. */
  counts: Partial<Record<BoardChip, number>>;
  onToggle: (chip: BoardChip) => void;
}) {
  return (
    <div role="group" aria-label="Show cards" className="flex flex-wrap gap-1.5">
      {BOARD_CHIPS.map((chip) => (
        <Chip
          key={chip.id}
          selected={pressed === chip.id}
          aria-pressed={pressed === chip.id}
          onClick={() => onToggle(chip.id)}
          data-testid={`Board.Chip.${chip.testId}`}
        >
          {chip.label}{' '}
          {counts[chip.id] !== undefined && (
            <span className="font-mono text-[11px]">{counts[chip.id]}</span>
          )}
        </Chip>
      ))}
    </div>
  );
}

/** What the pressed chip is doing, where the board alone would not say. */
export function BoardChipNote({
  pressed,
  waiting,
  nothing,
  notBuilt = [],
  onClear,
}: {
  pressed: BoardChip | undefined;
  /** The chip needs test results that are not in, so it narrows nothing yet. */
  waiting: boolean;
  /** No card on the board is what the chip asks for. */
  nothing: boolean;
  /** Stories still to test that Ready to test leaves out, each with its drawer's query string. */
  notBuilt?: readonly { key: string; drawer: string }[];
  onClear: () => void;
}) {
  const label = BOARD_CHIPS.find((chip) => chip.id === pressed)?.label;
  if (!label) return null;

  return (
    <>
      {(waiting || nothing) && (
        <p
          role="status"
          data-testid={waiting ? 'Board.Chip.Waiting' : 'Board.Chip.Empty'}
          className="m-0 mt-2 flex flex-wrap items-center gap-2 text-[12.5px] text-ink-2"
        >
          <span>
            {waiting
              ? `Test results are not in, so “${label}” is not applied.`
              : `No card on this board matches “${label}”.`}
          </span>
          <Button size="sm" onClick={onClear} data-testid="Board.Chip.Clear">
            Show every card
          </Button>
        </p>
      )}
      {notBuilt.length > 0 && (
        <p
          data-testid="Board.Chip.NotBuilt"
          className="m-0 mt-2 flex flex-wrap items-center gap-x-2 gap-y-1 text-[12.5px] text-ink-2"
        >
          <span>Also still to test, but not in the release yet:</span>
          {notBuilt.map((story) => (
            <RouterLink
              key={story.key}
              to={{ search: story.drawer }}
              state={OPENED_FROM_BOARD}
              data-testid="Board.Chip.NotBuilt.Story"
              className="text-steel underline-offset-4 hover:underline"
            >
              <Identifier>{story.key}</Identifier>
            </RouterLink>
          ))}
        </p>
      )}
    </>
  );
}
