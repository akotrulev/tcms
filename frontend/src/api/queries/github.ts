/**
 * A repository's link to GitHub (plan 038): the connections list and the two writes.
 *
 * ## The secret is the mutation's result and nothing else
 *
 * `connectGithub` is the only place the webhook secret is ever served. It is not in a query key, not
 * in the connections list (which has none to read), not in a URL and not in a toast. The mutation
 * has `gcTime: 0`, so the cache drops the result the moment its observer unmounts, and the screen
 * that asked holds it in its own state for exactly as long as the dialog is open. A lost secret is
 * replaced by connecting again.
 *
 * ## The list costs `project:settings`
 *
 * Reads included, as the notification channels' do, so the hook takes an `enabled` the caller
 * drives from the permission verdict: a Member opening the page must not fire a read that can only
 * end in a 403.
 */
import { useMutation, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { TIMEOUTS, api } from '../client';
import type { GithubConnection, GithubConnectionSecret } from '../types';
import { base, keys } from './keys';

const connectionOf = (projectId: string, repositoryId: string) =>
  `${base(projectId)}/repositories/${encodeURIComponent(repositoryId)}/github-connection`;

export function useGithubConnections(
  projectId: string,
  enabled: boolean,
): UseQueryResult<GithubConnection[]> {
  return useQuery({
    queryKey: keys.githubConnections(projectId),
    queryFn: ({ signal }) =>
      api.get<GithubConnection[]>(`${base(projectId)}/github-connections`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: enabled && projectId !== '',
    staleTime: 0,
  });
}

/**
 * Connects the repository, or replaces its secret when it is connected already (`200` against
 * `201`); the address stays. `meta.handled`: the dialog words a refusal itself.
 */
export function useConnectGithub(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (repositoryId: string) =>
      api.post<GithubConnectionSecret>(connectionOf(projectId, repositoryId), undefined, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    gcTime: 0,
    onSuccess: () => {
      void client.invalidateQueries({ queryKey: keys.githubConnections(projectId) });
    },
  });
}

/** Drops the connection. Pull requests already recorded on issues stay. Idempotent. */
export function useDisconnectGithub(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (repositoryId: string) =>
      api.del<void>(connectionOf(projectId, repositoryId), { timeoutMs: TIMEOUTS.interactive }),
    meta: { handled: true },
    onSuccess: () => {
      void client.invalidateQueries({ queryKey: keys.githubConnections(projectId) });
    },
  });
}
