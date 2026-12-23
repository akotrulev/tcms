/**
 * Story refinement (plan 048): an epic's or story's waiting items, accepting and rejecting them, asking
 * for a new round and the `story.refine` jobs that write it.
 */
import { useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { ApiError, TIMEOUTS, api, qs } from '../client';
import type {
  AiJob,
  AiJobPage,
  Refinement,
  RefinementAcceptInput,
  RefinementAcceptResult,
  RefinementRejectInput,
  RefinementRequest,
  RefinementRequestInput,
} from '../types';
import { AI_JOB_POLL_MS, inFlight } from './assist';
import { base, keys } from './keys';

const REFINE_STORY = 'story.refine';

/** The server's largest page: jobs are listed newest first. */
const JOB_LIST_SIZE = 200;

const path = (key: string) => `/issues/${encodeURIComponent(key)}/refinement`;

export function useRefinement(key: string): UseQueryResult<Refinement> {
  return useQuery({
    queryKey: keys.refinement(key),
    queryFn: async ({ signal }) => {
      const refinement = await api.get<Refinement>(path(key), {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      });
      // A wrong shape is a failure, never "nothing was proposed".
      if (!Array.isArray(refinement?.waiting)) {
        throw new ApiError(502, 'The answer about the refinement was not understood.');
      }
      return refinement;
    },
    enabled: key !== '',
  });
}

/** Accept creates issues and appends criteria, so the issue, its lists and the boards are all read again. */
export function useAcceptRefinement(key: string, projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: RefinementAcceptInput) =>
      api.post<RefinementAcceptResult>(`${path(key)}/accept`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSuccess: ({ refinement }) => {
      client.setQueryData(keys.refinement(key), refinement);
      void client.invalidateQueries({ queryKey: keys.issueRoot });
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.workItemRoot });
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
      void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.stacksRoot(projectId) });
    },
    // A refusal means the screen is behind: a newer round, or somebody else's decision.
    onError: () => client.invalidateQueries({ queryKey: keys.issue(key) }),
  });
}

export function useRejectRefinement(key: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: RefinementRejectInput) =>
      api.post<Refinement>(`${path(key)}/reject`, input, { timeoutMs: TIMEOUTS.interactive }),
    onSuccess: (refinement) => {
      client.setQueryData(keys.refinement(key), refinement);
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
    },
    onError: () => client.invalidateQueries({ queryKey: keys.issue(key) }),
  });
}

/** Ask for a proposal. A job already open for the issue is answered again, and keeps its own note. */
export function useAskForRefinement(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ issueKey, note }: { issueKey: string; note?: string }) => {
      const input: RefinementRequestInput = note ? { note } : {};
      return api.post<RefinementRequest>(`${path(issueKey)}/request`, input, {
        timeoutMs: TIMEOUTS.interactive,
      });
    },
    onSettled: () => client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) }),
  });
}

/**
 * The project's refinement jobs, newest first, of one issue when `issueKey` is given. Read again while
 * one is queued or running, and until `pollUntil` for a claim the list does not show yet.
 */
export function useRefinementJobs(
  projectId: string,
  { issueKey, enabled, pollUntil = 0 }: { issueKey?: string; enabled: boolean; pollUntil?: number },
): UseQueryResult<AiJob[]> {
  const ofIssue = (jobs: AiJob[]) => (issueKey ? jobs.filter((job) => job.subjectKey === issueKey) : jobs);

  return useQuery({
    queryKey: keys.refinementJobs(projectId),
    queryFn: async ({ signal }) => {
      const jobs = await api.get<AiJobPage>(
        `${base(projectId)}/ai-jobs${qs({ kind: REFINE_STORY, size: JOB_LIST_SIZE })}`,
        { signal, timeoutMs: TIMEOUTS.interactive },
      );
      if (!Array.isArray(jobs?.items)) throw new ApiError(502, 'The AI work list was not understood.');
      return jobs.items.filter((job) => job.kind === REFINE_STORY);
    },
    select: ofIssue,
    enabled: enabled && projectId !== '',
    refetchInterval: (query) =>
      ofIssue(query.state.data ?? []).some(inFlight) || Date.now() < pollUntil ? AI_JOB_POLL_MS : false,
  });
}

/** Calls `reread` each time one of `jobs` moves, the list's first answer excepted. */
function useOnJobsMoved(jobs: readonly AiJob[] | undefined, reread: () => void) {
  const states = jobs?.map((job) => `${job.id}:${job.state}`).join(' ');
  const seen = useRef<string>(undefined);

  useEffect(() => {
    if (states === undefined) return;
    const before = seen.current;
    seen.current = states;
    if (before === undefined || before === states) return;
    reread();
  }, [states, reread]);
}

/** Reads the issue and its refinement again each time one of `jobs` moves: a run files what waits. */
export function useFollowRefinementJobs(issueKey: string, jobs: readonly AiJob[] | undefined) {
  const client = useQueryClient();
  useOnJobsMoved(jobs, () => void client.invalidateQueries({ queryKey: keys.issue(issueKey) }));
}

/** The board's half: the cards carry the count, and an issue read earlier is behind too. */
export function useFollowBoardRefinementJobs(jobs: readonly AiJob[] | undefined) {
  const client = useQueryClient();
  useOnJobsMoved(jobs, () => {
    void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
    void client.invalidateQueries({ queryKey: keys.issueRoot });
  });
}
