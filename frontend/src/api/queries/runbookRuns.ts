/**
 * Runbook runs (plan 045): one run of a cut or closed release, and the runs of one of its parts.
 *
 * Not the test repository's runs: those are `runs.ts`.
 */
import { useMutation, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { TIMEOUTS, api, qs } from '../client';
import type { RunAssumption, RunAssumptionInput, RunSummary, RunbookRun } from '../types';
import { keys } from './keys';

/** How often a run that is still running is read again. */
const RUNNING_REFRESH_MS = 10_000;

export function useRunbookRun(releaseId: string, runId: string): UseQueryResult<RunbookRun> {
  return useQuery({
    queryKey: keys.runbookRun(releaseId, runId),
    queryFn: ({ signal }) =>
      api.get<RunbookRun>(`/releases/${releaseId}/runbook-runs/${runId}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: releaseId !== '' && runId !== '',
    refetchInterval: (query) =>
      query.state.data?.status === 'RUNNING' ? RUNNING_REFRESH_MS : false,
  });
}

/** Newest first. `enabled` is the caller's: a part the release counts no run of is not read. */
export function useRunbookRuns(
  releaseId: string,
  areaId: string | null,
  part: number,
  { enabled }: { enabled: boolean },
): UseQueryResult<RunSummary[]> {
  return useQuery({
    queryKey: keys.runbookRuns(releaseId, areaId, part),
    queryFn: ({ signal }) =>
      api.get<RunSummary[]>(`/releases/${releaseId}/runbook-runs${qs({ areaId, part })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: enabled && releaseId !== '',
  });
}

/**
 * Confirm an assumption, or correct it with a ruling — a signed-in person on a cut release.
 * `meta.handled`: the refusal is shown beside the assumption.
 */
export function useConfirmRunAssumption(releaseId: string, runId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ assumptionId, input }: { assumptionId: string; input: RunAssumptionInput }) =>
      api.put<RunAssumption>(
        `/releases/${releaseId}/runbook-runs/${runId}/assumptions/${assumptionId}`,
        input,
        { timeoutMs: TIMEOUTS.interactive },
      ),
    meta: { handled: true },
    onSuccess: (saved) => {
      client.setQueryData<RunbookRun>(
        keys.runbookRun(releaseId, runId),
        (run) =>
          run && {
            ...run,
            assumptions: run.assumptions.map((held) => (held.id === saved.id ? saved : held)),
          },
      );
    },
    onSettled: () => client.invalidateQueries({ queryKey: keys.release(releaseId) }),
  });
}

/** Remove a result's file — its uploader or a Manager, while the release is not closed. */
export function useRemoveRunFile(releaseId: string, runId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (attachmentId: string) =>
      api.del<void>(`/releases/${releaseId}/runbook-runs/${runId}/attachments/${attachmentId}`, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSettled: () => client.invalidateQueries({ queryKey: keys.release(releaseId) }),
  });
}
