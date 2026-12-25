/**
 * Today (plan 051): what waits on the reader and what is open to anyone, ranked by the server, with
 * one item named as next.
 */
import { useQuery, type UseQueryResult } from '@tanstack/react-query';
import { ApiError, TIMEOUTS, api, qs } from '../client';
import type { Today } from '../types';
import { keys } from './keys';

/** Read again on every return: an item leaves once its cause is gone. */
export function useToday(projectId?: string): UseQueryResult<Today> {
  return useQuery({
    queryKey: keys.homeToday(projectId),
    queryFn: async ({ signal }) => {
      const answer = await api.get<Today>(`/home/today${qs({ projectId })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      });
      // A wrong shape is a failure, never "nothing waits on you".
      if (!Array.isArray(answer?.yours) || !Array.isArray(answer.open)) {
        throw new ApiError(502, 'The answer about what is next was not understood.');
      }
      return answer;
    },
    staleTime: 0,
  });
}
