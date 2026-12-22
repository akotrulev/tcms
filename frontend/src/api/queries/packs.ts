/**
 * Area packs (plan 044): one part of a cut release, its sheet, its tester note, its prompt and the
 * `pack.write` jobs that write it.
 *
 * A part is addressed by `areaId` (null is "No area") and `part`. A save and a note are
 * `meta.handled`: the refusal is shown beside what was typed.
 */
import { useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { ApiError, TIMEOUTS, api, qs } from '../client';
import type {
  AiJob,
  AiJobPage,
  PackEntryInput,
  PackIssue,
  PackNoteInput,
  PackPrompt,
  PackWriteInput,
  PackWriteResult,
  ReleasePack,
} from '../types';
import { AI_JOB_POLL_MS, inFlight } from './assist';
import { base, keys } from './keys';

/** The job kind that writes sheet entries. */
const PACK_WRITE = 'pack.write';

/** The server's largest page: a release's writing jobs are listed newest first. */
const JOB_LIST_SIZE = 200;

/** How long after a job moves the list is read once more: a follow-up run is queued a moment later. */
const FOLLOW_UP_MS = 3_000;

/** `poll` while entries of this part are being written. */
export function usePack(
  releaseId: string,
  areaId: string | null,
  part: number,
  { poll }: { poll: boolean },
): UseQueryResult<ReleasePack> {
  return useQuery({
    queryKey: keys.releasePack(releaseId, areaId, part),
    queryFn: ({ signal }) =>
      api.get<ReleasePack>(`/releases/${releaseId}/pack${qs({ areaId, part })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: releaseId !== '',
    refetchInterval: poll ? AI_JOB_POLL_MS : false,
  });
}

/** Reads the part's prompt as it is now. A failure has been announced by the time it rejects. */
export function usePackPrompt(
  releaseId: string,
  areaId: string | null,
  part: number,
): () => Promise<PackPrompt> {
  const client = useQueryClient();
  return () =>
    client.fetchQuery({
      queryKey: keys.packPrompt(releaseId, areaId, part),
      queryFn: ({ signal }) =>
        api.get<PackPrompt>(`/releases/${releaseId}/pack/prompt${qs({ areaId, part })}`, {
          signal,
          timeoutMs: TIMEOUTS.interactive,
        }),
      staleTime: 0,
      gcTime: 0,
    });
}

/** Save one issue's entry as it should now be. `409 entry-changed` when it was written since. */
export function useSavePackEntry(releaseId: string, areaId: string | null, part: number) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ key, input }: { key: string; input: PackEntryInput }) =>
      api.put<PackIssue>(
        `/releases/${releaseId}/issues/${encodeURIComponent(key)}/sheet`,
        input,
        { timeoutMs: TIMEOUTS.interactive },
      ),
    meta: { handled: true },
    onSuccess: (saved) => {
      client.setQueryData<ReleasePack>(
        keys.releasePack(releaseId, areaId, part),
        (pack) =>
          pack && {
            ...pack,
            issues: pack.issues.map((issue) => (issue.key === saved.key ? saved : issue)),
          },
      );
      /* The part's own heading and the release page's counts move with the entry. */
      void client.invalidateQueries({ queryKey: keys.release(releaseId) });
    },
  });
}

export function useSetPackNote(releaseId: string, areaId: string | null, part: number) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: PackNoteInput) =>
      api.put<ReleasePack>(`/releases/${releaseId}/pack/note`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (pack) => client.setQueryData(keys.releasePack(releaseId, areaId, part), pack),
  });
}

/** Ask for entries to be written or redrafted, on the caller's account. */
export function useRequestPackWrite(projectId: string, releaseId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: PackWriteInput) =>
      api.post<PackWriteResult>(`/releases/${releaseId}/pack/write`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSuccess: () => {
      void client.invalidateQueries({ queryKey: keys.release(releaseId) });
      void client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });
    },
  });
}

/**
 * The release's writing jobs, read again while one is queued or running. `pollUntil` keeps reading
 * past a quiet list: a requested job is queued a moment after the request.
 */
export function usePackWriteJobs(
  projectId: string,
  releaseId: string,
  { enabled, pollUntil = 0 }: { enabled: boolean; pollUntil?: number },
): UseQueryResult<AiJob[]> {
  return useQuery({
    queryKey: keys.packWriteJobs(projectId, releaseId),
    queryFn: async ({ signal }) => {
      const jobs = await api.get<AiJobPage>(
        `${base(projectId)}/ai-jobs${qs({ kind: PACK_WRITE, subjectId: releaseId, size: JOB_LIST_SIZE })}`,
        { signal, timeoutMs: TIMEOUTS.interactive },
      );
      if (!Array.isArray(jobs?.items)) throw new ApiError(502, 'The AI work list was not understood.');
      return jobs.items.filter((job) => job.kind === PACK_WRITE && job.subjectId === releaseId);
    },
    enabled: enabled && projectId !== '' && releaseId !== '',
    refetchInterval: (query) =>
      query.state.data?.some(inFlight) || Date.now() < pollUntil ? AI_JOB_POLL_MS : false,
  });
}

/**
 * Reads the release again each time one of `jobs` moves: what a job wrote between the last poll and
 * its end would otherwise stay unread.
 */
export function useFollowPackWriting(
  releaseId: string,
  jobs: readonly AiJob[] | undefined,
  rereadJobs: () => unknown,
) {
  const client = useQueryClient();
  const states = jobs?.map((job) => `${job.id}:${job.state}`).join(' ');
  const seen = useRef<string>(undefined);
  const reread = useRef(rereadJobs);

  useEffect(() => {
    reread.current = rereadJobs;
  });

  useEffect(() => {
    if (states === undefined) return;
    const before = seen.current;
    seen.current = states;
    if (before === undefined || before === states) return;
    void client.invalidateQueries({ queryKey: keys.release(releaseId) });
    const followUp = setTimeout(() => void reread.current(), FOLLOW_UP_MS);
    return () => clearTimeout(followUp);
  }, [states, releaseId, client]);
}
