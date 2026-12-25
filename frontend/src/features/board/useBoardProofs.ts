/**
 * Plan 051: the proof of every open release in view, one read each, joined to the cards by issue
 * key.
 */
import { useQueries, type UseQueryResult } from '@tanstack/react-query';
import { releaseProofQueryOptions } from '../../api/queries';
import type { ReleaseProof } from '../../api/types';

/** Outside the hook so that its answer keeps one identity between reads, which the board relies on. */
function combine(results: UseQueryResult<ReleaseProof>[]) {
  return {
    /** Every proof read, a stale one included: the strip says how old it is. */
    loaded: results.flatMap((result) => (result.data ? [result.data] : [])),
    /** The ones whose last read succeeded: a card never marks a state that may be wrong. */
    current: results.flatMap((result) => (result.data && !result.isError ? [result.data] : [])),
    pending: results.some((result) => result.isPending),
    failed: results.some((result) => result.isError),
    error: results.find((result) => result.isError)?.error ?? null,
    fetching: results.some((result) => result.isFetching),
    updatedAt: results.length === 0 ? 0 : Math.min(...results.map((result) => result.dataUpdatedAt)),
    refetch: () => {
      for (const result of results) void result.refetch();
    },
  };
}

export type BoardProofs = ReturnType<typeof combine>;

export function useBoardProofs(releaseIds: readonly string[]): BoardProofs {
  return useQueries({ queries: releaseIds.map((id) => releaseProofQueryOptions(id)), combine });
}
