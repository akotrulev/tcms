/**
 * Plan 047: the existing cases suggested for an issue, asking for suggestions, and adding cases to
 * what an issue already links. Proposed cases are in `proposals.ts`.
 */
import {
  useMutation,
  useQuery,
  useQueryClient,
  type QueryClient,
  type UseQueryResult,
} from '@tanstack/react-query';
import { useEffect, useRef } from 'react';
import { ApiError, TIMEOUTS, api, qs } from '../client';
import type {
  AiJob,
  AiJobPage,
  CaseSuggestion,
  CaseSuggestionRequest,
  IssueTestCase,
  IssueTestCasesInput,
} from '../types';
import { AI_JOB_POLL_MS, inFlight } from './assist';
import { base, keys } from './keys';
import { invalidateReleaseReaders } from './releases';

const SUGGEST_JOB = 'case.suggest';
const JOB_LIST_SIZE = 200;

export function useCaseSuggestions(issueKey: string): UseQueryResult<CaseSuggestion[]> {
  return useQuery({
    queryKey: keys.caseSuggestions(issueKey),
    queryFn: ({ signal }) =>
      api.get<CaseSuggestion[]>(`/issues/${encodeURIComponent(issueKey)}/case-suggestions`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
  });
}

/** What linking a case moves: the issue's cases, the Verifies column and every release verdict. */
function showLinked(
  client: QueryClient,
  projectId: string,
  issueKey: string,
  linked: IssueTestCase[],
) {
  client.setQueryData(keys.issueTestCases(issueKey), linked);
  void client.invalidateQueries({ queryKey: keys.caseVerifications(projectId) });
  void client.invalidateQueries({ queryKey: keys.releaseRoot });
  invalidateReleaseReaders(client, projectId);
}

export function useDecideCaseSuggestion(projectId: string, issueKey: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ suggestionId, decision }: { suggestionId: string; decision: 'accept' | 'reject' }) => {
      const options = { timeoutMs: TIMEOUTS.interactive };
      const issue = encodeURIComponent(issueKey);
      const id = encodeURIComponent(suggestionId);
      return decision === 'accept'
        ? api.post<IssueTestCase[]>(`/issues/${issue}/case-suggestions/${id}/accept`, undefined, options)
        : api.post<IssueTestCase[]>(`/issues/${issue}/case-suggestions/${id}/reject`, undefined, options);
    },
    onSuccess: (linked) => showLinked(client, projectId, issueKey, linked),
    /* A refusal means somebody else decided it: the list is read again either way. */
    onSettled: () => client.invalidateQueries({ queryKey: keys.caseSuggestions(issueKey) }),
  });
}

/** Adds to what the issue links; `usePutIssueTestCases` replaces the whole set. */
export function useAddIssueTestCases(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ key, input }: { key: string; input: IssueTestCasesInput }) =>
      api.post<IssueTestCase[]>(`/issues/${encodeURIComponent(key)}/test-cases`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSuccess: (linked, { key }) => showLinked(client, projectId, key, linked),
  });
}

/** Queues the job for one issue, or answers the one already open. */
export function useRequestCaseSuggestions(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (issueKey: string) =>
      api.post<CaseSuggestionRequest>(
        `/issues/${encodeURIComponent(issueKey)}/case-suggestions/request`,
        undefined,
        { timeoutMs: TIMEOUTS.interactive },
      ),
    onSuccess: () => void client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) }),
  });
}

/**
 * The project's suggestion jobs, newest first, read again while one is queued or running. A job's
 * `subjectKey` is its issue's key. `pollUntil` keeps reading past a quiet list.
 */
export function useCaseSuggestionJobs(
  projectId: string,
  { enabled, pollUntil = 0 }: { enabled: boolean; pollUntil?: number },
): UseQueryResult<AiJob[]> {
  return useQuery({
    queryKey: keys.caseSuggestionJobs(projectId),
    queryFn: async ({ signal }) => {
      const jobs = await api.get<AiJobPage>(
        `${base(projectId)}/ai-jobs${qs({ kind: SUGGEST_JOB, size: JOB_LIST_SIZE })}`,
        { signal, timeoutMs: TIMEOUTS.interactive },
      );
      if (!Array.isArray(jobs?.items)) throw new ApiError(502, 'The AI work list was not understood.');
      return jobs.items.filter((job) => job.kind === SUGGEST_JOB);
    },
    enabled,
    refetchInterval: (query) =>
      query.state.data?.some(inFlight) || Date.now() < pollUntil ? AI_JOB_POLL_MS : false,
  });
}

/** Reads what a job may have filed each time one of `jobs` moves. */
export function useFollowCaseSuggestionJobs(projectId: string, jobs: readonly AiJob[] | undefined) {
  const client = useQueryClient();
  const states = jobs?.map((job) => `${job.id}:${job.state}`).join(' ');
  const seen = useRef<string>(undefined);
  const subjects = useRef<string[]>([]);

  useEffect(() => {
    subjects.current = jobs?.flatMap((job) => job.subjectKey ?? []) ?? [];
  });

  useEffect(() => {
    if (states === undefined) return;
    const before = seen.current;
    seen.current = states;
    if (before === undefined || before === states) return;
    for (const issueKey of subjects.current) {
      void client.invalidateQueries({ queryKey: keys.caseSuggestions(issueKey) });
    }
    void client.invalidateQueries({ queryKey: keys.aiProposalsRoot(projectId) });
    void client.invalidateQueries({ queryKey: keys.releaseRoot });
  }, [states, projectId, client]);
}
