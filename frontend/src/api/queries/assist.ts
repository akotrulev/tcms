/**
 * Plan 039: whether AI is on, the server agent, AI work and connected outside assistants.
 *
 * A save that carries a key, and an approval that carries a token, are **not** mutations here: a
 * mutation's variables stay in the query client's cache. The pages call those directly.
 */
import { useMutation, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { getAuthorization, listGrants, revokeGrant, type Authorization, type Grant } from '../../features/assistant/gatewayClient';
import { ApiError, TIMEOUTS, api, qs } from '../client';
import type { AiJob, AiJobPage, AssistStatus, ServerAgent } from '../types';
import { base, keys } from './keys';

/**
 * Every AI entry point asks this first and shows only on `enabled: true`. A failure is `handled`: while
 * it is unknown whether AI is on, nothing shows and nothing is announced.
 */
export function useAssist({ enabled = true }: { enabled?: boolean } = {}): UseQueryResult<AssistStatus> {
  return useQuery({
    queryKey: keys.assist,
    enabled,
    queryFn: async ({ signal }) => {
      const status = await api.get<AssistStatus>('/assist', { signal });
      // A wrong shape is a failure, never "AI is off".
      if (typeof status?.enabled !== 'boolean' || !Array.isArray(status.models)) {
        throw new ApiError(502, 'The answer about the assistant was not understood.');
      }
      return status;
    },
    staleTime: 5 * 60_000,
    meta: { handled: true },
  });
}

/** How often AI work is read again while something is running or about to. */
export const AI_JOB_POLL_MS = 5_000;
export const AI_JOB_PAGE_SIZE = 50;

export const inFlight = (job: AiJob | undefined) =>
  job?.state === 'QUEUED' || job?.state === 'RUNNING';

export function useServerAgent(projectId: string): UseQueryResult<ServerAgent> {
  return useQuery({
    queryKey: keys.serverAgent(projectId),
    queryFn: async ({ signal }) => {
      const agent = await api.get<ServerAgent>(`${base(projectId)}/server-agent`, { signal });
      if (typeof agent?.configured !== 'boolean') {
        throw new ApiError(502, 'The answer about the server agent was not understood.');
      }
      return agent;
    },
  });
}

/** `pollUntil` keeps reading past a quiet list: a requested job is queued a moment after the request. */
export function useAiJobs(projectId: string, page: number, pollUntil = 0): UseQueryResult<AiJobPage> {
  return useQuery({
    queryKey: keys.aiJobs(projectId, page),
    queryFn: async ({ signal }) => {
      const jobs = await api.get<AiJobPage>(
        `${base(projectId)}/ai-jobs${qs({ page, size: AI_JOB_PAGE_SIZE })}`,
        { signal },
      );
      if (!Array.isArray(jobs?.items)) throw new ApiError(502, 'The AI work list was not understood.');
      return jobs;
    },
    refetchInterval: (query) =>
      query.state.data?.items.some(inFlight) || Date.now() < pollUntil ? AI_JOB_POLL_MS : false,
  });
}

/**
 * One job, followed until it stops moving: the server agent's check, a digest. `pollUntil` keeps reading
 * a job that still says it waits just after it was claimed.
 */
export function useAiJob(projectId: string, jobId: string | undefined, pollUntil = 0): UseQueryResult<AiJob> {
  return useQuery({
    queryKey: keys.aiJob(projectId, jobId ?? ''),
    queryFn: ({ signal }) =>
      api.get<AiJob>(`${base(projectId)}/ai-jobs/${encodeURIComponent(jobId ?? '')}`, { signal }),
    enabled: jobId !== undefined,
    refetchInterval: (query) => {
      const job = query.state.data;
      return inFlight(job) || (job?.state === 'WAITING' && Date.now() < pollUntil) ? AI_JOB_POLL_MS : false;
    },
  });
}

/** Cancel or retry. A refusal (someone got there first) is announced and the list read again. */
export function useAiJobAction(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ jobId, action }: { jobId: string; action: 'cancel' | 'retry' }) => {
      const options = { timeoutMs: TIMEOUTS.interactive };
      const id = encodeURIComponent(jobId);
      return action === 'cancel'
        ? api.post<AiJob>(`${base(projectId)}/ai-jobs/${id}/cancel`, undefined, options)
        : api.post<AiJob>(`${base(projectId)}/ai-jobs/${id}/retry`, undefined, options);
    },
    onSettled: () => client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) }),
  });
}

export function useGrants(enabled: boolean): UseQueryResult<Grant[]> {
  return useQuery({
    queryKey: keys.grants,
    queryFn: ({ signal }) => listGrants(signal),
    enabled,
    // The region says it, beside a token list that still works.
    meta: { handled: true },
  });
}

export function useRevokeGrant() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (grantId: string) => revokeGrant(grantId),
    meta: { handled: true },
    onSuccess: (_, grantId) => {
      client.setQueryData<Grant[]>(keys.grants, (rows) => rows?.filter((row) => row.id !== grantId));
      void client.invalidateQueries({ queryKey: keys.myAssistants });
    },
    onSettled: () => client.invalidateQueries({ queryKey: keys.grants }),
  });
}

export function useAuthorization(id: string): UseQueryResult<Authorization> {
  return useQuery({
    queryKey: keys.authorization(id),
    queryFn: ({ signal }) => getAuthorization(id, signal),
    enabled: id !== '',
    // An expired request is an answer this page draws, not an incident.
    meta: { handled: true },
  });
}
