/**
 * Stacks (plan 036) — a project's product lines, each with exactly one open release while active.
 *
 * ## Every stack write sweeps its readers
 *
 * A stack is read by Settings → Stacks, by the Repositories picker, by both issue forms and by the
 * release list, roadmap and burn-up. {@link invalidateStackReaders} is the one place that set is
 * spelled, for `invalidateReleaseReaders`' reason: two spellings is how one reader goes stale. A
 * write that opens, removes or renames the open release moves the release readers; a delete clears
 * the repositories' `stackId`; an archive or a rename changes the `stack` an issue row carries.
 *
 * ## Reorder is the one optimistic write
 *
 * The drag is the reason, as `useRankIssue`'s: a row that waited for the round trip would snap back
 * and forward under the pointer. The patch is to every cached stacks read of the project and rolls
 * back on a refusal, which the screen words itself (`meta.handled`).
 *
 * The other six writes are not optimistic: each has a refusal the client cannot predict (a name
 * taken, a stack in use, one with history) and the answer to it is a sentence on the dialog.
 */
import { useMutation, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { TIMEOUTS, api, qs } from '../client';
import type { Stack, StackInput, StackOrder, StackUpdate } from '../types';
import { invalidateReleaseReaders } from './releases';
import { keys } from './keys';

/**
 * The project's stacks in position order, active ones first.
 *
 * `includeArchived` is Settings → Stacks' read; the pickers leave it off. **A project always has at
 * least one active stack** (a new one starts with "Main"), so an empty array is an unusual state the
 * screen words rather than hides.
 */
export function useStacks(
  projectId: string,
  options: { includeArchived?: boolean; enabled?: boolean } = {},
): UseQueryResult<Stack[]> {
  const includeArchived = options.includeArchived ?? false;
  return useQuery({
    queryKey: keys.stacks(projectId, includeArchived),
    queryFn: ({ signal }) =>
      api.get<Stack[]>(
        `/projects/${projectId}/stacks${qs({ includeArchived: includeArchived ? true : undefined })}`,
        { signal, timeoutMs: TIMEOUTS.interactive },
      ),
    enabled: projectId !== '' && (options.enabled ?? true),
  });
}

/**
 * Add a stack — `project:settings`. Its open release is made in the same call, at `firstVersion`
 * (default `1.0.0` on the server).
 *
 * `meta.handled`: a `stack-name-taken` lands on the name field as the server's own sentence.
 */
export function useCreateStack(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: StackInput) =>
      api.post<Stack>(`/projects/${projectId}/stacks`, input, { timeoutMs: TIMEOUTS.interactive }),
    meta: { handled: true },
    onSuccess: () => invalidateStackReaders(client, projectId),
  });
}

/**
 * Rename, or set the test procedure — `project:settings`, and the procedure a signed-in person's only.
 * The row the server answers with replaces the cached one at once, so a form reads what was saved.
 */
export function useUpdateStack(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ stackId, input }: { stackId: string; input: StackUpdate }) =>
      api.patch<Stack>(`/stacks/${encodeURIComponent(stackId)}`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (saved) => {
      client.setQueriesData<Stack[]>({ queryKey: keys.stacksRoot(projectId) }, (rows) =>
        rows?.map((row) => (row.id === saved.id ? saved : row)),
      );
      invalidateStackReaders(client, projectId);
    },
  });
}

/**
 * Put the active stacks in this order — `project:settings`. Every active stack once; the server
 * refuses anything else with `stack-order-incomplete`.
 */
export function useReorderStacks(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: StackOrder) =>
      api.put<Stack[]>(`/projects/${projectId}/stacks/order`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onMutate: async ({ stackIds }) => {
      await client.cancelQueries({ queryKey: keys.stacksRoot(projectId) });
      const snapshot = client.getQueriesData<Stack[]>({ queryKey: keys.stacksRoot(projectId) });
      client.setQueriesData<Stack[]>({ queryKey: keys.stacksRoot(projectId) }, (rows) =>
        rows ? inOrder(rows, stackIds) : rows,
      );
      return { snapshot };
    },
    onError: (_error, _order, context) => {
      for (const [key, data] of context?.snapshot ?? []) client.setQueryData(key, data);
    },
    onSettled: () => invalidateStackReaders(client, projectId),
  });
}

/**
 * The rows in the wanted order, archived ones after, `position` renumbered.
 *
 * A pure function of the cached rows and the ids the user dropped into place; an id the list does
 * not hold is skipped and a row the ids do not name keeps its place after them.
 */
export function inOrder(rows: readonly Stack[], stackIds: readonly string[]): Stack[] {
  const byId = new Map(rows.map((row) => [row.id, row]));
  const named = stackIds.flatMap((id) => byId.get(id) ?? []);
  const rest = rows.filter((row) => !stackIds.includes(row.id));
  return [...named, ...rest].map((row, position) => (row.archivedAt ? row : { ...row, position }));
}

/**
 * Archive — `project:settings`. **`409 stack-in-use`** while its open release holds an issue or a
 * release of the stack is `CUT`; the screen words it from the server's `detail`.
 */
export function useArchiveStack(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (stackId: string) =>
      api.post<Stack>(`/stacks/${encodeURIComponent(stackId)}/archive`, {}, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: () => invalidateStackReaders(client, projectId),
  });
}

/** Unarchive — `project:settings`. Opens a release at the next version after the stack's last. */
export function useUnarchiveStack(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (stackId: string) =>
      api.post<Stack>(`/stacks/${encodeURIComponent(stackId)}/unarchive`, {}, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: () => invalidateStackReaders(client, projectId),
  });
}

/** Delete — `project:settings`. **`409 stack-has-history`** once any issue has carried it. */
export function useDeleteStack(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (stackId: string) =>
      api.del<void>(`/stacks/${encodeURIComponent(stackId)}`, { timeoutMs: TIMEOUTS.interactive }),
    meta: { handled: true },
    onSuccess: () => invalidateStackReaders(client, projectId),
  });
}

/**
 * Everything a stack write can change on screen: the stacks, the release readers, the issue lists
 * (an issue row names its stack) and the repositories (a delete clears their `stackId`).
 */
export function invalidateStackReaders(
  client: ReturnType<typeof useQueryClient>,
  projectId: string,
) {
  void client.invalidateQueries({ queryKey: keys.stacksRoot(projectId) });
  invalidateReleaseReaders(client, projectId);
  void client.invalidateQueries({ queryKey: keys.releaseRoot });
  void client.invalidateQueries({ queryKey: keys.projectRepositories(projectId) });
  void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
  void client.invalidateQueries({ queryKey: keys.issueRoot });
}
