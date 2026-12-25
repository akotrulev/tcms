/**
 * Home (plan 049): what is in progress and done, and the share of changes AI made. Each is read live
 * from the rows that hold the fact, and is its own query, so one failing leaves the others. ~~What
 * waits on the reader~~ is Today's (`today.ts`, plan 051).
 */
import { useMutation, useQuery, type UseQueryResult } from '@tanstack/react-query';
import { ApiError, TIMEOUTS, api, qs } from '../client';
import type { AiJob, AiShare, HomeActivity, HomePeriod } from '../types';
import { base, keys } from './keys';

/** What happened changes under the reader, so a return to it reads again. */
const HOME_STALE_MS = 0;

export function useHomeActivity(
  projectId: string | undefined,
  since: HomePeriod,
): UseQueryResult<HomeActivity> {
  return useQuery({
    queryKey: keys.homeActivity(projectId, since),
    queryFn: async ({ signal }) => {
      const answer = await api.get<HomeActivity>(`/home/activity${qs({ projectId, since })}`, {
        signal,
      });
      if (
        !Array.isArray(answer?.done) ||
        !Array.isArray(answer.issues) ||
        !Array.isArray(answer.digests)
      ) {
        throw new ApiError(502, 'The answer about what happened was not understood.');
      }
      return answer;
    },
    staleTime: HOME_STALE_MS,
  });
}

export function useAiShare(projectId: string | undefined): UseQueryResult<AiShare> {
  return useQuery({
    queryKey: keys.homeAiShare(projectId),
    queryFn: async ({ signal }) => {
      const answer = await api.get<AiShare>(`/home/ai-share${qs({ projectId })}`, { signal });
      if (!Array.isArray(answer?.weeks) || !Array.isArray(answer.projects) || !answer.last30Days) {
        throw new ApiError(502, 'The answer about the AI share was not understood.');
      }
      return answer;
    },
    staleTime: HOME_STALE_MS,
  });
}

/** Stores a project's digest job, or answers the open one. */
export function useAskForDigest(projectId: string) {
  return useMutation({
    mutationFn: async (since: HomePeriod) => {
      const job = await api.post<AiJob>(
        `${base(projectId)}/digest/request`,
        { since },
        { timeoutMs: TIMEOUTS.interactive },
      );
      if (typeof job?.id !== 'string') {
        throw new ApiError(502, 'The answer about the digest was not understood.');
      }
      return job;
    },
  });
}
