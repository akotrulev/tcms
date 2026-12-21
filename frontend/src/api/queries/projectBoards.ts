/**
 * The **project** board's reads and writes, its backlog, and the project's labels (012 M2).
 *
 * ~~`boards.ts`~~ → **this file's name is the point of this file's name.** `board.ts` beside it
 * already holds the *composite* board's three reads — a different board, a different endpoint and a
 * different card shape (D-a) — so two modules one letter apart is how a wrong import survives
 * review. 009's execution breakdown named the short one and 012 T6 corrected it.
 *
 * ## One optimistic mutation in the module, and it is the rank one
 *
 * `useMoveCard` is **not** optimistic and `useRankIssue` **is**, which reads as a contradiction
 * until the difference is named: it is *information*, not preference (D-c).
 *
 * Legality of a **status** change is on the card — `BoardIssueCard.allowedTransitions` — so
 * `resolveColumnMove` refuses an illegal drop before a request is made, and scope §12.4 is verbatim
 * binding about what happens next: *"A drop that `issue_transition` forbids is refused at the drag,
 * with the reason on screen. It is never accepted optimistically and reverted."* There is nothing
 * left for an optimistic patch to buy except the one failure mode that sentence rules out.
 *
 * Legality of a **rank** change is the server's neighbours, which the client cannot know. So there
 * is nothing to refuse up front, and a rank drag with no optimistic patch is a row that hangs where
 * it was for a round trip and then jumps — which reads worse than a row that moves and, rarely,
 * snaps back saying why. `tcmsFaults.rank('conflict')` is the switch that proves the snap-back, and
 * it landed in the same task as this file, before the screen that uses it.
 */
import {
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
  type UseQueryResult,
} from '@tanstack/react-query';
import { TIMEOUTS, api, qs } from '../client';
import type {
  BacklogFilters,
  BacklogRow,
  BoardConfig,
  BoardContents,
  BoardCoverage,
  BoardFilters,
  BoardInput,
  BoardSummary,
  CardMoveResult,
  IssueLabel,
  IssueLabelInput,
  IssueLabelsInput,
  RankResult,
  WipBreach,
} from '../types';
import type { DataRegionState } from '../../components/DataRegion';
import { toast } from '../../notifications/toast';
import { keys } from './keys';

/** Every board over this project, in name order. Never empty — a project is seeded one. */
export function useBoards(projectId: string): UseQueryResult<BoardSummary[]> {
  return useQuery({
    queryKey: keys.boards(projectId),
    queryFn: ({ signal }) =>
      api.get<BoardSummary[]>(`/projects/${projectId}/boards`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * Every board of **several** projects at once — My work's *Awaiting you* strip (021 §8.4, T8).
 *
 * `useBoards` under the same key, once per project, so a reader who then opens one of those
 * projects finds its board list already cached. The strip is the only caller: no other screen
 * spans projects and needs their boards, and a screen that did would want the same fan-out rather
 * than a cross-project endpoint nobody has asked the backend for.
 *
 * Flat, and each row carries the project it came from, because board ids are unique but board
 * NAMES are not — three projects all call one of their boards `QA board`, and a strip that grouped
 * on the name would merge them into one tile with somebody else's count.
 */
export type ProjectBoard = { projectId: string; board: BoardSummary };

export function useBoardsOf(
  projectIds: readonly string[],
  enabled = true,
): readonly ProjectBoard[] {
  return useQueries({
    queries: projectIds.map((projectId) => ({
      queryKey: keys.boards(projectId),
      queryFn: ({ signal }: { signal: AbortSignal }) =>
        api.get<BoardSummary[]>(`/projects/${projectId}/boards`, {
          signal,
          timeoutMs: TIMEOUTS.interactive,
        }),
      enabled: enabled && projectId !== '',
    })),
    combine: (results) =>
      results.flatMap((result, index) => {
        const projectId = projectIds[index];
        if (result.data === undefined || projectId === undefined) return [];
        return result.data.map((board) => ({ projectId, board }));
      }),
  });
}

/**
 * One board's **configuration** — its columns and its swimlane axis, and no cards.
 *
 * A read of its own rather than a member of the cards read, because the two have different
 * lifetimes (D-h): columns change when somebody edits them, cards on every transition anywhere in
 * the project. One combined read would re-fetch the column layout on every card move and make the
 * board relayout under the reader's hand.
 */
export function useBoardConfig(boardId: string): UseQueryResult<BoardConfig> {
  return useQuery(boardConfigQuery(boardId));
}

/**
 * The options object behind both readers, so the two share a cache entry rather than sitting beside
 * each other under one key with two shapes.
 */
function boardConfigQuery(boardId: string, enabled = true) {
  return {
    queryKey: keys.board(boardId),
    queryFn: ({ signal }: { signal: AbortSignal }) =>
      api.get<BoardConfig>(`/boards/${boardId}`, { signal, timeoutMs: TIMEOUTS.interactive }),
    enabled: enabled && boardId !== '',
  };
}

/**
 * **Every** named board's configuration, as one `DataRegion` state — the board settings screen's
 * read, and the only caller that wants all of them at once.
 *
 * `BoardSummary` carries a column *count* and not the columns, deliberately (the picker renders
 * "4 columns" and shipping the layout there would make switching boards a second read of something
 * already fetched). The coverage check on `settings-boards.html` is a status × board grid, so it
 * needs every board's claims in one place, and `useQueries` is what turns a list whose length is
 * data into a fixed number of hooks.
 *
 * **`data` is `undefined` until every board has answered**, rather than a partial array. A coverage
 * table drawn over three of four boards would report a status as claimed exactly once when the
 * fourth board is where it is claimed twice — the invariant is over the set, so a partial answer to
 * it is a wrong answer rather than an incomplete one.
 */
export function useBoardConfigs(boardIds: readonly string[]): DataRegionState<BoardConfig[]> {
  return useQueries({
    /*
      `(id) => …` and never point-free: `Array.prototype.map` passes the index as the second
      argument, so `map(boardConfigQuery)` would hand `0` to `enabled` and disable the first board
      in every list — a coverage table permanently one board short, with nothing failing.
    */
    queries: boardIds.map((boardId) => boardConfigQuery(boardId)),
    combine: (results) => ({
      data: results.every((result) => result.data !== undefined)
        ? results.map((result) => result.data as BoardConfig)
        : undefined,
      isPending: results.some((result) => result.isPending),
      isError: results.some((result) => result.isError),
      error: results.find((result) => result.isError)?.error,
      isFetching: results.some((result) => result.isFetching),
      dataUpdatedAt: results.length === 0
        ? 0
        : Math.min(...results.map((result) => result.dataUpdatedAt)),
      refetch: () => {
        for (const result of results) void result.refetch();
      },
    }),
  });
}

/**
 * One board's cards, in lanes, filtered.
 *
 * The whole filter object is in the key, so a slow answer for one chip set can never land under
 * another's. `qs` spells a repeated parameter for an array and drops an `undefined`, so an absent
 * filter never reaches the server as an empty one.
 *
 * **`BoardContents.breaches` is counted over the project and is rendered as sent.** It does not
 * shrink when a filter is applied, and nothing here recomputes it from the cards that arrived: a
 * WIP limit is a property of the column, so a header must report the same breach whatever happens
 * to be on screen.
 */
export function useBoardCards(
  boardId: string,
  filters: BoardFilters,
): UseQueryResult<BoardContents> {
  return useQuery(boardCardsQuery(boardId, filters));
}

/** The options object behind both readers, for {@link boardConfigQuery}'s reason. */
function boardCardsQuery(boardId: string, filters: BoardFilters, enabled = true) {
  return {
    queryKey: keys.boardCards(boardId, filters),
    queryFn: ({ signal }: { signal: AbortSignal }) =>
      api.get<BoardContents>(`/boards/${boardId}/cards${qs({ ...filters })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: enabled && boardId !== '',
  };
}

/**
 * What is waiting at each board's **door** — the cards in its first column — and the contents that
 * answer came from (021 §8.3, T8).
 *
 * ## Why this exists rather than a count on the wire
 *
 * T5 badged the ACTIVE segment only, out of the two reads `ProjectBoardView` was already making,
 * and recorded the rest as T8's. This is that: the same two options objects, under the same two
 * keys, for every board in the list — so the active board's badge is a **cache hit** and the
 * inactive ones are the requests that were never made before. No contract changed; T1 deliberately
 * added no per-board count, because a count is a number that can disagree with the column under it
 * and these cannot.
 *
 * **`enabled` is the caller's, and it is not a micro-optimisation.** The strip is drawn on every
 * Work view including Table, Timeline and Calendar, and firing a `GET …/cards` per board there
 * would put N requests behind a screen showing no board at all. The caller passes `false` until
 * the strip is on screen and the board list has answered.
 *
 * **A board with no answer yet has no entry in `waiting`**, rather than a `0`. The badge is drawn
 * only for a positive count, so a defaulted zero would be indistinguishable from an empty door —
 * and the empty door is the one state a reader would act on.
 *
 * `contents` is returned beside the counts because the caller that needs a *second* fact about
 * those cards — My work's blocked list — must read the same snapshot the counts came from. Two
 * reads of the same cards is how two numbers on one strip come to disagree.
 */
export type BoardDoors = {
  /** Cards in each answered board's first column, by board id. */
  waiting: Record<string, number>;
  /** Each answered board's cards, by board id — the same reads, nothing extra. */
  contents: Record<string, BoardContents>;
  /**
   * Each answered board's **first column id** — the door itself, by board id.
   *
   * Returned rather than left implicit because a caller asking a second question about the cards
   * at the door (My work's "can you move anything here") would otherwise have to re-derive
   * `columns[0]` from a config read it does not hold, and a second derivation of *which column is
   * the door* is how a count and a verdict come to be about different columns.
   */
  door: Record<string, string>;
};

export function useBoardDoors(
  boardIds: readonly string[],
  filters: BoardFilters,
  enabled = true,
): BoardDoors {
  const configs = useQueries({
    queries: boardIds.map((boardId) => boardConfigQuery(boardId, enabled)),
    combine: (results) => results.map((result) => result.data),
  });
  const cards = useQueries({
    queries: boardIds.map((boardId) => boardCardsQuery(boardId, filters, enabled)),
    combine: (results) => results.map((result) => result.data),
  });

  const waiting: Record<string, number> = {};
  const contents: Record<string, BoardContents> = {};
  const door: Record<string, string> = {};
  boardIds.forEach((boardId, index) => {
    const board = cards[index];
    if (board !== undefined) contents[boardId] = board;
    const first = configs[index]?.columns[0];
    if (!first) return;
    door[boardId] = first.id;
    if (board === undefined) return;
    waiting[boardId] = board.lanes.reduce(
      (total, lane) => total + lane.cards.filter((card) => card.columnId === first.id).length,
      0,
    );
  });
  return { waiting, contents, door };
}

/**
 * Which boards show each status — the status × board matrix (021 R7).
 *
 * A **read that warns**, replacing a rule that refused (D-e). The old invariant made every board
 * claim every status, which is what forced one board to show the whole lifecycle; what it protected
 * — a card in a status no board shows — is now `BoardCoverage.uncovered`, reported on the settings
 * screen instead of refused at a save.
 *
 * Two readers, and the second is the reason this is not a settings-only read: the board draws an
 * `also on <board>` chip on a card whose **status** is claimed by another board, and this matrix is
 * the only place that fact exists. (`BoardIssueCard.elsewhere` is a different statement — the
 * *descendants* a row header's board does not show.)
 */
export function useBoardCoverage(projectId: string): UseQueryResult<BoardCoverage> {
  return useQuery({
    queryKey: keys.boardCoverage(projectId),
    queryFn: ({ signal }) =>
      api.get<BoardCoverage>(`/projects/${projectId}/boards/coverage`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * The ranked backlog, under the filter **it** declares — one filter, three views (D34).
 *
 * `BacklogFilters` and not `BoardFilters` since 013 T6: this endpoint takes `releaseId` and
 * `unscheduled` and `GET /boards/{boardId}/cards` above does not. The two types exist because the
 * hooks spread their filter into `qs`, so the type IS the set of keys sent — see `BacklogFilters`'
 * own header for the check that proved a widened `BoardFilters` wrong.
 */
export function useBacklog(
  projectId: string,
  filters: BacklogFilters,
): UseQueryResult<BacklogRow[]> {
  return useQuery({
    queryKey: keys.backlog(projectId, filters),
    queryFn: ({ signal }) =>
      api.get<BacklogRow[]>(`/projects/${projectId}/backlog${qs({ ...filters })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * Move a card to a column. **Not optimistic**, per §12.4 and this module's header.
 *
 * Invalidates the cards of **every** board rather than this one's, which is what makes the module's
 * done-criterion true on screen instead of only in the database: a project has several boards over
 * the same statuses (D2), so *"a card moved on one board is in the matching column on the other"*
 * requires the other's cache to go with it. `keys.boardCardsRoot` reaches all of them and touches no
 * board's configuration, which is the shape that key comment argues for.
 *
 * The issue lists and the issue details go too, for the reason `useTransitionIssue` gives: a move
 * changes the parent epic's completion, and the epic is a different cache entry on a different
 * screen. A move into or out of In release changes a release's issues, so `keys.releaseRoot` goes
 * too (037).
 *
 * `meta.handled` because the screen says which move was refused and what is legal instead, which is
 * strictly more useful than the global handler's "couldn't save".
 */
export function useMoveCard(boardId: string, projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({
      key,
      toColumnId,
      stackId,
    }: {
      key: string;
      toColumnId: string;
      /** Only for a card with no stack, dropped where the column's default status is the `DONE` role (D26). */
      stackId?: string;
    }) =>
      api.post<CardMoveResult>(
        `/boards/${boardId}/cards/${encodeURIComponent(key)}/move`,
        stackId === undefined ? { toColumnId } : { toColumnId, stackId },
        { timeoutMs: TIMEOUTS.interactive },
      ),
    meta: { handled: true },
    onSuccess: (result) => {
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
      void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.issueRoot });
      void client.invalidateQueries({ queryKey: keys.workItemRoot });
      void client.invalidateQueries({ queryKey: keys.releaseRoot });
      if (result.breach) toast(breachMessage(result.breach), { variant: 'warning' });
    },
  });
}

/**
 * What a breach says at the moment it is caused — a **warning**, never an error.
 *
 * The move happened; story B3 is explicit that the limit is *reported, never enforced*, and a limit
 * that refused drops is one people route around by not using the board. So the sentence leads with
 * the fact rather than with an apology, and says who decides.
 *
 * It does not name the column: `CardMoveResult.breach` carries `columnId`, `limit` and `count` and
 * no name, and looking one up from a cache the invalidation above has just marked stale would be a
 * name that could disagree with the board. The card the reader just dropped is the referent.
 */
function breachMessage(breach: WipBreach): string {
  return `That column now holds ${breach.count} of a ${breach.limit} limit. The move went through — `
    + `a WIP limit is reported, not enforced.`;
}

/**
 * Place an issue between two neighbours. **Optimistic, with a snapshot rollback** — and this is the
 * one place in the product where that is right (see the module header for why).
 *
 * ## Exactly one neighbour, and "neither" is not "to the top" (D-q)
 *
 * The server answers **400** for both neighbours and for neither, and T4 landed it that way against
 * a `RankInput.afterKey` description that still says an empty body means *"to the top"*. That
 * sentence is stale: the top **is** reachable, as `beforeKey: <the current first row>`, so the
 * caller of this hook always names one row. The asymmetry settles it — answer "to the top" when 400
 * was meant and an empty `PUT` silently moves somebody's issue.
 *
 * ## `rebalanced: true` drops the patch rather than rolling it back
 *
 * It is a **success**, and the easiest thing here to get backwards in either direction. The
 * placement landed; what is now stale is every *other* row's rank, so the optimistic order is no
 * longer a prediction of anything and the list is invalidated. Treating it as a failure would snap
 * back a row the server did move; keeping the patch would show an order the server does not have.
 *
 * The patch, the snapshot and the rollback all target `keys.backlogRoot` rather than one filter's
 * key: a drag on a filtered list reorders rows in the unfiltered one too, and a rollback that
 * restored only the list on screen would leave the other holding the order the server refused.
 */
export function useRankIssue(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ key, afterKey, beforeKey }: RankPlacement) =>
      api.put<RankResult>(
        `/issues/${encodeURIComponent(key)}/rank`,
        afterKey === undefined ? { beforeKey } : { afterKey },
        { timeoutMs: TIMEOUTS.interactive },
      ),
    meta: { handled: true },
    onMutate: async (placement) => {
      // Cancelled first, or an in-flight read resolves after the patch and overwrites it with the
      // order from before the drag — the patch would then vanish with no error and no refetch.
      await client.cancelQueries({ queryKey: keys.backlogRoot(projectId) });
      const snapshot = client.getQueriesData<BacklogRow[]>({
        queryKey: keys.backlogRoot(projectId),
      });
      client.setQueriesData<BacklogRow[]>(
        { queryKey: keys.backlogRoot(projectId) },
        (rows) => (rows ? reorder(rows, placement) : rows),
      );
      return { snapshot };
    },
    onError: (_error, _placement, context) => {
      // The snap-back. `tcmsFaults.rank('conflict')` is what proves this line runs, and without it
      // a board that never fails is indistinguishable from one whose rollback was never written.
      for (const [key, data] of context?.snapshot ?? []) client.setQueryData(key, data);
    },
    onSuccess: (result) => {
      if (result.rebalanced) {
        void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
      }
    },
    onSettled: () => {
      void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
    },
  });
}

/**
 * Where a row is going, as the endpoint spells it: the issue, and **one** neighbour.
 *
 * A union rather than two optional properties, so "both" and "neither" — the two payloads the server
 * answers 400 for — cannot be constructed by a caller at all. The cross-field rule no `required`
 * array can express is expressible here.
 */
export type RankPlacement =
  | { key: string; afterKey: string; beforeKey?: undefined }
  | { key: string; beforeKey: string; afterKey?: undefined };

/**
 * The backlog in the order the drag predicts — the optimistic patch, and nothing else.
 *
 * `position` is renumbered because it is the 1-based number the row *shows*, derived from rank order
 * and never stored: leaving it would draw the moved row with its old number beside its new place.
 * `rank` is deliberately **not** touched — the server owns the midpoint, this cannot compute it
 * without arithmetic on a decimal string the contract forbids doing arithmetic on, and the refetch
 * `onSettled` fires replaces the whole list within the round trip anyway.
 *
 * A placement naming a row this list does not hold returns the list unchanged: the drag was against
 * a different filter's list, and inventing a position in this one would be a reorder nobody asked
 * for.
 */
export function reorder(rows: readonly BacklogRow[], placement: RankPlacement): BacklogRow[] {
  const moved = rows.findIndex((row) => row.key === placement.key);
  const neighbourKey = placement.afterKey ?? placement.beforeKey;
  const neighbour = rows.findIndex((row) => row.key === neighbourKey);
  if (moved === -1 || neighbour === -1) return [...rows];

  const without = rows.filter((_row, index) => index !== moved);
  const at = without.findIndex((row) => row.key === neighbourKey);
  const insertAt = placement.afterKey === undefined ? at : at + 1;

  const next = [...without.slice(0, insertAt), rows[moved], ...without.slice(insertAt)];
  return next.map((row, index) => ({ ...row, position: index + 1 }));
}

export function useLabels(projectId: string): UseQueryResult<IssueLabel[]> {
  return useQuery({
    queryKey: keys.labels(projectId),
    queryFn: ({ signal }) =>
      api.get<IssueLabel[]>(`/projects/${projectId}/labels`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * Creating, renaming and deleting a project's labels — `project:settings`, and no `label:*` key
 * exists (D-e).
 *
 * All three invalidate the label list **and** every board's cards: a card wears its labels, so a
 * rename that refreshed only the settings screen would leave the old word on every card until
 * something else happened to refetch.
 */
export function useCreateLabel(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: IssueLabelInput) =>
      api.post<IssueLabel>(`/projects/${projectId}/labels`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSuccess: () => invalidateLabelReaders(client, projectId),
  });
}

export function useUpdateLabel(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ labelId, input }: { labelId: string; input: IssueLabelInput }) =>
      api.patch<IssueLabel>(`/labels/${labelId}`, input, { timeoutMs: TIMEOUTS.interactive }),
    onSuccess: () => invalidateLabelReaders(client, projectId),
  });
}

/**
 * Takes the project as well as the label, and needs it: the delete answers 204 with no body, so
 * there is nothing to read the project id back out of.
 */
export function useDeleteLabel(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (labelId: string) =>
      api.del<void>(`/labels/${labelId}`, { timeoutMs: TIMEOUTS.interactive }),
    onSuccess: () => invalidateLabelReaders(client, projectId),
  });
}

/**
 * Replacing an issue's labels — `issue:write`, because it edits the issue (D-e).
 *
 * A `PUT` of the whole set rather than an add and a remove: the screen's control is a set of chips
 * and the server's rule is about the set, so two verbs would let a client hold a half-applied
 * selection.
 */
export function usePutIssueLabels(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ key, input }: { key: string; input: IssueLabelsInput }) =>
      api.put<IssueLabel[]>(`/issues/${encodeURIComponent(key)}/labels`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSuccess: () => {
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
      void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.issueRoot });
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
    },
  });
}

function invalidateLabelReaders(client: ReturnType<typeof useQueryClient>, projectId: string) {
  void client.invalidateQueries({ queryKey: keys.labels(projectId) });
  void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
  void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
}

/**
 * Defining a board — its name, its swimlane axis and its columns. `project:settings`.
 *
 * `columns` on the update is a **replacement, not a patch**: a column with an `id` is kept and
 * updated, one without is created, and one whose id is absent from the array is deleted. Position is
 * the array index. No issue moves either way, because a column never owned one.
 *
 * The create and the delete invalidate the picker's list; the update invalidates this board's
 * configuration **and** its cards, because a column removed or a status re-claimed changes which
 * column a card is in.
 */
export function useCreateBoard(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: BoardInput) =>
      api.post<BoardConfig>(`/projects/${projectId}/boards`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSuccess: () => client.invalidateQueries({ queryKey: keys.boards(projectId) }),
  });
}

export function useUpdateBoard(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ boardId, input }: { boardId: string; input: BoardInput }) =>
      api.patch<BoardConfig>(`/boards/${boardId}`, input, { timeoutMs: TIMEOUTS.interactive }),
    onSuccess: (board) => {
      void client.invalidateQueries({ queryKey: keys.boards(projectId) });
      void client.invalidateQueries({ queryKey: keys.board(board.id) });
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
    },
  });
}

export function useDeleteBoard(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (boardId: string) =>
      api.del<void>(`/boards/${boardId}`, { timeoutMs: TIMEOUTS.interactive }),
    onSuccess: () => client.invalidateQueries({ queryKey: keys.boards(projectId) }),
  });
}
