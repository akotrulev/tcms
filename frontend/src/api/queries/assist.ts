/** Whether AI is on for this instance (plan 039). */
import { useQuery, type UseQueryResult } from '@tanstack/react-query';
import { ApiError, api } from '../client';
import type { AssistStatus } from '../types';
import { keys } from './keys';

/**
 * Every AI entry point asks this first and shows only on `enabled: true`. A failure is `handled`: while
 * it is unknown whether AI is on, nothing shows and nothing is announced.
 */
export function useAssist(): UseQueryResult<AssistStatus> {
  return useQuery({
    queryKey: keys.assist,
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
