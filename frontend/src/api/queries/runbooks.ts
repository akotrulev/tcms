/**
 * Runbooks (plan 045): the areas that have one, one area's notes and tests, their earlier texts and the
 * three saves. The runs of a runbook are `runbookRuns.ts`.
 *
 * Every save is `meta.handled`: a refusal is shown where the person typed, which keeps what was typed.
 */
import {
  useMutation,
  useQuery,
  useQueryClient,
  type QueryClient,
  type UseQueryResult,
} from '@tanstack/react-query';
import { TIMEOUTS, api, qs } from '../client';
import type {
  Runbook,
  RunbookNotes,
  RunbookNotesInput,
  RunbookRevision,
  RunbookSummary,
  RunbookTest,
  RunbookTestInput,
} from '../types';
import { keys } from './keys';

export function useRunbooks(projectId: string): UseQueryResult<RunbookSummary[]> {
  return useQuery({
    queryKey: keys.runbooks(projectId),
    queryFn: ({ signal }) =>
      api.get<RunbookSummary[]>(`/projects/${projectId}/runbooks`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/** A null `areaId` is "No area". */
export function useRunbook(projectId: string, areaId: string | null): UseQueryResult<Runbook> {
  return useQuery({
    queryKey: keys.runbook(projectId, areaId),
    queryFn: ({ signal }) =>
      api.get<Runbook>(`/projects/${projectId}/runbook${qs({ areaId })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/** Newest first, the current text included. A null `testId` is the notes' history. */
export function useRunbookRevisions(
  projectId: string,
  areaId: string | null,
  testId: string | null,
): UseQueryResult<RunbookRevision[]> {
  return useQuery({
    queryKey: keys.runbookRevisions(projectId, areaId, testId),
    queryFn: ({ signal }) =>
      api.get<RunbookRevision[]>(
        `/projects/${projectId}/runbook/revisions${qs({ areaId, testId })}`,
        { signal, timeoutMs: TIMEOUTS.interactive },
      ),
  });
}

export function useSetRunbookNotes(projectId: string, areaId: string | null) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: RunbookNotesInput) =>
      api.put<RunbookNotes>(`/projects/${projectId}/runbook/notes${qs({ areaId })}`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (notes) =>
      patchRunbook(client, projectId, areaId, (book) => ({ ...book, notes })),
    onSettled: () => reread(client, projectId, areaId),
  });
}

export function useAddRunbookTest(projectId: string, areaId: string | null) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: RunbookTestInput) =>
      api.post<RunbookTest>(`/projects/${projectId}/runbook/tests${qs({ areaId })}`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (test) =>
      patchRunbook(client, projectId, areaId, (book) => ({
        ...book,
        tests: [...book.tests, test],
      })),
    onSettled: () => reread(client, projectId, areaId),
  });
}

/** The input is the whole test: a member left out is cleared by the server. */
export function useUpdateRunbookTest(projectId: string, areaId: string | null) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ testId, input }: { testId: string; input: RunbookTestInput }) =>
      api.put<RunbookTest>(`/runbook-tests/${testId}`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (test) =>
      patchRunbook(client, projectId, areaId, (book) => ({
        ...book,
        tests: book.tests.map((held) => (held.id === test.id ? test : held)),
      })),
    onSettled: () => reread(client, projectId, areaId),
  });
}

function patchRunbook(
  client: QueryClient,
  projectId: string,
  areaId: string | null,
  patch: (book: Runbook) => Runbook,
) {
  client.setQueryData<Runbook>(keys.runbook(projectId, areaId), (book) => book && patch(book));
}

/** A save, refused or not, leaves the runbook, its history and the list of runbooks out of date. */
function reread(client: QueryClient, projectId: string, areaId: string | null) {
  void client.invalidateQueries({ queryKey: keys.runbooks(projectId) });
  return client.invalidateQueries({ queryKey: keys.runbook(projectId, areaId) });
}
