/**
 * Releases, readiness, the roadmap and the QA link (013 M3).
 *
 * ## Every write invalidates the list **and** the roadmap
 *
 * They are two endpoints over the same rows — `releases.html`'s table and `work-timeline.html`'s
 * bars — so a create that refreshed only the list leaves the timeline a version behind, on a screen
 * whose whole subject is what ships when. {@link invalidateReleaseReaders} is the one place that
 * pair is spelled, for `invalidateCaseLists`' reason: two call sites is how one of them gets
 * updated and the other does not.
 *
 * ## The QA link lives here rather than in `issues.ts`
 *
 * `useIssueTestCases`, `usePutIssueTestCases` and `useCaseVerifications` read and write
 * `issue_link` rows with a target of `TEST_CASE` — which is what readiness is computed over. The
 * file that owns readiness owns them, so a change to what "linked" means cannot land in one module
 * and be read from another.
 *
 * `PUT /issues/{key}/test-cases` is **the only writer of that edge** (D-p), so without it every
 * release in every instance reads `NOT_TESTED` forever.
 *
 * ## Nothing here is optimistic
 *
 * A release write has no legality the client can predict and no drag to keep up with — the two
 * conditions `projectBoards.ts`' header uses to earn the one optimistic mutation in the product.
 */
import {
  queryOptions,
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
  type UseQueryResult,
} from '@tanstack/react-query';
import { ApiError, TIMEOUTS, api, qs } from '../client';
import type {
  CaseVerification,
  CutInput,
  CutPreview,
  CutResult,
  Issue,
  IssueSummary,
  IssueTestCase,
  IssueTestCasesInput,
  IssueTestState,
  Release,
  ReleaseArea,
  ReleaseAreaInput,
  ReleaseChanges,
  ReleaseContents,
  ReleaseIssue,
  ReleaseIssueCases,
  ReleasePartInput,
  ReleaseProof,
  ReleaseReadiness,
  ReleaseStepInput,
  ReleaseStepResult,
  ReleaseSummary,
  ReleaseUpdate,
  Roadmap,
  SmokeTest,
  SmokeTestInput,
  TestVerdict,
  TestVerdictInput,
} from '../types';
import { keys } from './keys';

/**
 * Every release in the project, in version order, each carrying its readiness inline.
 *
 * **An empty array is the ordinary state of a fresh instance**, not an error: nothing is migrated
 * into releases when M3 ships (D14), so the first row is one a person typed. The screen says so.
 */
export function useReleases(projectId: string): UseQueryResult<ReleaseSummary[]> {
  return useQuery({
    queryKey: keys.releases(projectId),
    queryFn: ({ signal }) =>
      api.get<ReleaseSummary[]>(`/projects/${projectId}/releases`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * The project's `OPEN` releases — one per active stack — each with its counts. `Stack.openRelease`
 * carries no counts, so the overview's line per stack reads them here.
 */
export function useOpenReleases(projectId: string): UseQueryResult<ReleaseSummary[]> {
  return useQuery({
    queryKey: keys.openReleases(projectId),
    queryFn: ({ signal }) =>
      api.get<ReleaseSummary[]>(`/projects/${projectId}/releases${qs({ status: 'OPEN' })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * The issues targeting or in one release; `IssueSummary.releaseState` splits them into the
 * release screen's two lists. Under the release's own key prefix, so an include, an exclude or a
 * stack change that sweeps `['releases']` refreshes it.
 */
export function useReleaseIssues(
  projectId: string,
  releaseId: string,
): UseQueryResult<IssueSummary[]> {
  return useQuery({
    queryKey: keys.releaseIssues(releaseId),
    queryFn: ({ signal }) =>
      api.get<IssueSummary[]>(`/issues${qs({ projectId, releaseId, sort: 'key' })}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '' && releaseId !== '',
  });
}

/** One release, **without** its readiness — that is {@link useReadiness}, a second endpoint. */
export function useRelease(releaseId: string): UseQueryResult<Release> {
  return useQuery({
    queryKey: keys.release(releaseId),
    queryFn: ({ signal }) =>
      api.get<Release>(`/releases/${releaseId}`, { signal, timeoutMs: TIMEOUTS.interactive }),
    enabled: releaseId !== '',
  });
}

/**
 * Can we ship this version — the whole of `release.html`.
 *
 * A read of its own rather than a field on the release, because the answer is over two halves and
 * one of them is null-bearing: `tests.hasRun` false means every count under it is `null` rather
 * than `0`, and a screen that read a zero would draw an untested version as a clean one.
 */
export function useReadiness(releaseId: string): UseQueryResult<ReleaseReadiness> {
  return useQuery({
    queryKey: keys.readiness(releaseId),
    queryFn: ({ signal }) =>
      api.get<ReleaseReadiness>(`/releases/${releaseId}/readiness`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: releaseId !== '',
  });
}

/**
 * How a release's stories stand against their test cases (plan 051). Never served stale: a result
 * recorded in the runner changes it and nothing sweeps it from there.
 */
export function releaseProofQueryOptions(releaseId: string) {
  return queryOptions({
    queryKey: keys.releaseProof(releaseId),
    queryFn: async ({ signal }) => {
      const answer = await api.get<ReleaseProof>(`/releases/${releaseId}/proof`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      });
      // A wrong shape is a failure, never "nothing to test".
      if (!Array.isArray(answer?.issues) || !answer.totals?.cases) {
        throw new ApiError(502, 'The answer about what is proven was not understood.');
      }
      return answer;
    },
    staleTime: 0,
  });
}

export function useReleaseProof(releaseId: string | undefined): UseQueryResult<ReleaseProof> {
  return useQuery({ ...releaseProofQueryOptions(releaseId ?? ''), enabled: !!releaseId });
}

/** What changed in a release since the start of the previous working day (plan 051). */
export function useReleaseChanges(releaseId: string | undefined): UseQueryResult<ReleaseChanges> {
  return useQuery({
    queryKey: keys.releaseChanges(releaseId ?? ''),
    queryFn: async ({ signal }) => {
      const answer = await api.get<ReleaseChanges>(`/releases/${releaseId}/changes`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      });
      if (!Array.isArray(answer?.items)) {
        throw new ApiError(502, 'The answer about what changed was not understood.');
      }
      return answer;
    },
    staleTime: 0,
    enabled: !!releaseId,
  });
}

/** Releases in version order with their epics inside them, and the unscheduled lane (D-o). */
export function useRoadmap(projectId: string): UseQueryResult<Roadmap> {
  return useQuery({
    queryKey: keys.roadmap(projectId),
    queryFn: ({ signal }) =>
      api.get<Roadmap>(`/projects/${projectId}/roadmap`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * Edit a version, a date or a description — `project:contribute`, and **never the status** (D-m).
 * The version and the date only while the release is open.
 *
 * Renaming the version recomputes the server's ordering key, so an edit from `1.9` to `1.10` moves
 * the row: both list readers are invalidated rather than patched in place. The stacks are swept too
 * (`Stack.openRelease` names the version) and so are the issue lists, whose rows say "Backend 2.4".
 *
 * `meta.handled`: a version already taken in the stack is the server's own sentence on the field.
 */
export function useUpdateRelease(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ releaseId, input }: { releaseId: string; input: ReleaseUpdate }) =>
      api.patch<Release>(`/releases/${releaseId}`, input, { timeoutMs: TIMEOUTS.interactive }),
    meta: { handled: true },
    onSuccess: (release) => {
      invalidateReleaseReaders(client, projectId);
      void client.invalidateQueries({ queryKey: keys.release(release.id) });
      void client.invalidateQueries({ queryKey: keys.stacksRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
    },
  });
}

/**
 * Move an issue **in** the release — `issue:write`. It targets the stack's open release first when
 * it has none, so the issue form's "Move in" is one call from either state.
 *
 * `meta.handled`: the refusals (`release-needs-stack`, `release-frozen`) are the server's own
 * sentences on the field that asked.
 */
export function useIncludeInRelease() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (issueKey: string) =>
      api.post<Issue>(`/issues/${encodeURIComponent(issueKey)}/release/include`, {}, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (issue) => settleMembership(client, issue),
  });
}

/** Back to targeting — `issue:write`. The mirror of {@link useIncludeInRelease}. */
export function useExcludeFromRelease() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (issueKey: string) =>
      api.post<Issue>(`/issues/${encodeURIComponent(issueKey)}/release/exclude`, {}, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (issue) => settleMembership(client, issue),
  });
}

/**
 * The answer is the whole issue, so it replaces the cached one; every list that draws the issue and
 * both counts of the release it is in move with it (`includedCount`, `targetingCount`, readiness).
 */
function settleMembership(client: ReturnType<typeof useQueryClient>, issue: Issue) {
  client.setQueryData(keys.issue(issue.key), issue);
  invalidateReleaseReaders(client, issue.projectId);
  void client.invalidateQueries({ queryKey: keys.releaseRoot });
  void client.invalidateQueries({ queryKey: keys.issuesRoot(issue.projectId) });
  void client.invalidateQueries({ queryKey: keys.backlogRoot(issue.projectId) });
  void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
}

/**
 * Never served from cache: it is the confirmation of an irreversible write, and the write sends back
 * exactly the keys this read showed.
 */
function cutPreviewQuery(releaseId: string) {
  return queryOptions({
    queryKey: keys.cutPreview(releaseId),
    queryFn: ({ signal }) =>
      api.get<CutPreview>(`/releases/${releaseId}/cut-preview`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    gcTime: 0,
  });
}

/** What cutting the release would do (plan 041) — `release:cut`, so the caller says whether to ask. */
export function useCutPreview(
  releaseId: string,
  options: { enabled: boolean },
): UseQueryResult<CutPreview> {
  return useQuery({
    ...cutPreviewQuery(releaseId),
    enabled: releaseId !== '' && options.enabled,
  });
}

/** The previews of the further releases of a joint cut (plan 042), in the order they were added. */
export function useAddedCutPreviews(releaseIds: readonly string[]): UseQueryResult<CutPreview>[] {
  return useQueries({ queries: releaseIds.map(cutPreviewQuery) });
}

/**
 * Cut the release — `release:cut`. The release is frozen, the stack's next one opens and issues
 * move to it, so every reader of releases, stacks, issues and boards is stale.
 *
 * `meta.handled`: `release-changed`, a taken version and the rest are answered on the cut page.
 */
export function useCutRelease(projectId: string, releaseId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: CutInput) =>
      api.post<CutResult>(`/releases/${releaseId}/cut`, input, { timeoutMs: TIMEOUTS.interactive }),
    meta: { handled: true },
    onSuccess: () => {
      invalidateReleaseReaders(client, projectId);
      void client.invalidateQueries({ queryKey: keys.releaseRoot });
      void client.invalidateQueries({ queryKey: keys.stacksRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.issueRoot });
      void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
    },
  });
}

/**
 * Put a merged or done issue that is outside into a release, from the cut page. An issue with no
 * stack is given one first (`stackId`), then included in that stack's open release.
 *
 * Settled rather than succeeded: the stack may have been saved although the include was refused. A
 * joint cut (plan 042) reads several previews and any of them may name the issue, so all are swept.
 */
export function useAddWaitingIssue(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: async ({ key, stackId }: { key: string; stackId: string | null }) => {
      if (stackId !== null) {
        await api.patch<Issue>(`/issues/${encodeURIComponent(key)}`, { stackId }, {
          timeoutMs: TIMEOUTS.interactive,
        });
      }
      return api.post<Issue>(`/issues/${encodeURIComponent(key)}/release/include`, {}, {
        timeoutMs: TIMEOUTS.interactive,
      });
    },
    meta: { handled: true },
    onSuccess: (issue) => settleMembership(client, issue),
    onSettled: () => {
      void client.invalidateQueries({ queryKey: keys.cutPreviewRoot });
      void client.invalidateQueries({ queryKey: keys.issueRoot });
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
    },
  });
}

function releaseContentsQuery(releaseId: string) {
  return queryOptions({
    queryKey: keys.releaseContents(releaseId),
    queryFn: ({ signal }) =>
      api.get<ReleaseContents>(`/releases/${releaseId}/contents`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
  });
}

/**
 * A release's issues with their areas, parts and owners (plan 041) — `project:contribute`. Read again
 * on every visit: the case counts move in runs, which invalidate nothing here (plan 047).
 */
export function useReleaseContents(releaseId: string): UseQueryResult<ReleaseContents> {
  return useQuery({
    ...releaseContentsQuery(releaseId),
    enabled: releaseId !== '',
    refetchOnMount: 'always',
  });
}

/** One issue's linked cases, their results for this release and the run that holds them (plan 047). */
export function useReleaseIssueCases(
  releaseId: string,
  key: string,
): UseQueryResult<ReleaseIssueCases> {
  return useQuery({
    queryKey: keys.releaseIssueCases(releaseId, key),
    queryFn: ({ signal }) =>
      api.get<ReleaseIssueCases>(`/releases/${releaseId}/issues/${encodeURIComponent(key)}/cases`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    refetchOnMount: 'always',
  });
}

/**
 * The contents of the releases a step dialog shows (plan 043). Read again when it opens: it confirms an
 * irreversible write with what these reads showed.
 */
export function useStepContents(releaseIds: readonly string[]): UseQueryResult<ReleaseContents>[] {
  return useQueries({
    queries: releaseIds.map((id) => ({
      ...releaseContentsQuery(id),
      refetchOnMount: 'always' as const,
    })),
  });
}

/**
 * Mark releases in production, or close them — `project:contribute`, one transaction for all of them.
 *
 * `meta.handled`: the refusal is shown in the dialog. A refused step reads every named release again, so
 * the dialog shows what the server refused it for.
 */
export function useReleaseStep(projectId: string, releaseId: string, step: 'production' | 'close') {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: ReleaseStepInput) =>
      step === 'production'
        ? api.put<ReleaseStepResult>(`/releases/${releaseId}/production`, input, {
            timeoutMs: TIMEOUTS.interactive,
          })
        : api.post<ReleaseStepResult>(`/releases/${releaseId}/close`, input, {
            timeoutMs: TIMEOUTS.interactive,
          }),
    meta: { handled: true },
    onError: (_error, input) => {
      for (const id of [releaseId, ...(input.also ?? []).map((other) => other.releaseId)]) {
        void client.invalidateQueries({ queryKey: keys.release(id) });
      }
    },
    onSuccess: ({ releases }) => {
      /* A close moves the failed issues on, so the stacks, the lists and the boards are stale too. */
      sweepAfterStep(client, projectId);
      return Promise.all(releases.map((contents) => settleContents(client, contents)));
    },
  });
}

/** Take the production mark back, and the smoke test with it — while the release is not closed. */
export function useUndoProduction(projectId: string, releaseId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: () =>
      api.del<ReleaseContents>(`/releases/${releaseId}/production`, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (contents) => {
      sweepAfterStep(client, projectId);
      return settleContents(client, contents);
    },
  });
}

/** Every smoke test recorded on a release, newest first — `project:contribute`. */
export function useSmokeTests(releaseId: string): UseQueryResult<SmokeTest[]> {
  return useQuery({
    queryKey: keys.smokeTests(releaseId),
    queryFn: ({ signal }) =>
      api.get<SmokeTest[]>(`/releases/${releaseId}/smoke-tests`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: releaseId !== '',
  });
}

/**
 * Record the release's smoke test; recording again replaces it. `replaces` names the one the person
 * saw (`409 check-changed`). `meta.handled`: the refusal is shown in the drawer.
 */
export function useRecordSmokeTest(releaseId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: SmokeTestInput) =>
      api.post<SmokeTest>(`/releases/${releaseId}/smoke-tests`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (smokeTest) => {
      client.setQueryData<ReleaseContents>(
        keys.releaseContents(releaseId),
        (contents) => contents && { ...contents, smokeTest },
      );
    },
    onSettled: () => client.invalidateQueries({ queryKey: keys.release(releaseId) }),
  });
}

/** Remove a smoke test's file — its uploader or a Manager, while the release is not closed. */
export function useRemoveSmokeTestFile(releaseId: string, checkId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (attachmentId: string) =>
      api.del<void>(`/releases/${releaseId}/smoke-tests/${checkId}/attachments/${attachmentId}`, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSettled: () => client.invalidateQueries({ queryKey: keys.release(releaseId) }),
  });
}

function sweepAfterStep(client: ReturnType<typeof useQueryClient>, projectId: string) {
  invalidateReleaseReaders(client, projectId);
  void client.invalidateQueries({ queryKey: keys.stacksRoot(projectId) });
  void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
  void client.invalidateQueries({ queryKey: keys.issueRoot });
  void client.invalidateQueries({ queryKey: keys.backlogRoot(projectId) });
  void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
}

/** The answer is the release's whole contents; its header is a second read. */
function settleContents(client: ReturnType<typeof useQueryClient>, contents: ReleaseContents) {
  client.setQueryData(keys.releaseContents(contents.releaseId), contents);
  return client.invalidateQueries({ queryKey: keys.release(contents.releaseId) });
}

/**
 * Set an area's owner and part name — both as they should now be, so the caller sends the one it is
 * not changing at its current value. `meta.handled`: the refusal is shown beside the control.
 */
export function useSetReleaseArea(releaseId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: ReleaseAreaInput) =>
      api.put<ReleaseArea>(`/releases/${releaseId}/areas`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: () => client.invalidateQueries({ queryKey: keys.releaseContents(releaseId) }),
  });
}

/** Move an issue to another part of its area, or a new one. The answer is the whole contents. */
export function useMoveReleaseIssue(releaseId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ key, input }: { key: string; input: ReleasePartInput }) =>
      api.put<ReleaseContents>(
        `/releases/${releaseId}/issues/${encodeURIComponent(key)}/part`,
        input,
        { timeoutMs: TIMEOUTS.interactive },
      ),
    meta: { handled: true },
    onSuccess: (contents) => client.setQueryData(keys.releaseContents(releaseId), contents),
  });
}

/** One issue's verdicts in one release, newest first — `project:contribute`. */
export function useTestVerdicts(releaseId: string, key: string): UseQueryResult<TestVerdict[]> {
  return useQuery({
    queryKey: keys.testVerdicts(key, releaseId),
    queryFn: ({ signal }) =>
      api.get<TestVerdict[]>(`${verdictPath(releaseId, key)}s`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: releaseId !== '' && key !== '',
  });
}

/**
 * Record a verdict on one issue of a cut release. `replaces` in the input names the verdict the
 * person saw, so somebody else's is never overwritten (`409 check-changed`).
 *
 * `meta.handled`: the refusal is shown in the drawer, which keeps what was typed.
 */
export function useRecordVerdict(projectId: string, releaseId: string) {
  const writes = useVerdictWrite(projectId, releaseId);
  return useMutation({
    mutationFn: ({ key, input }: { key: string; input: TestVerdictInput }) =>
      api.put<ReleaseIssue>(verdictPath(releaseId, key), input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onMutate: ({ key, input }) => writes.showAs(key, STATE_AFTER[input.result]),
    onError: (_error, _variables, previous) => writes.restore(previous),
    onSuccess: writes.replace,
    onSettled: (_issue, _error, { key }) => writes.reread(key),
  });
}

/** Clear the current verdict: a `CLEARED` one is recorded and the earlier ones are kept. */
export function useClearVerdict(projectId: string, releaseId: string) {
  const writes = useVerdictWrite(projectId, releaseId);
  return useMutation({
    mutationFn: ({ key, replaces }: { key: string; replaces: string }) =>
      api.del<ReleaseIssue>(`${verdictPath(releaseId, key)}${qs({ replaces })}`, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onMutate: ({ key }) => writes.showAs(key, 'TO_TEST'),
    onError: (_error, _variables, previous) => writes.restore(previous),
    onSuccess: writes.replace,
    onSettled: (_issue, _error, { key }) => writes.reread(key),
  });
}

/**
 * Mark an issue of a cut release must-test, or unmark it — `issue:write`. The row changes at once and
 * changes back if the server refuses, which the global notification says.
 */
export function useSetMustTest(releaseId: string) {
  const client = useQueryClient();
  const rows = useContentsRows(releaseId);
  return useMutation({
    mutationFn: ({ key, mustTest }: { key: string; mustTest: boolean }) =>
      api.patch<Issue>(`/issues/${encodeURIComponent(key)}`, { mustTest }, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onMutate: ({ key, mustTest }) => rows.patch(key, { mustTest }),
    onError: (_error, _variables, previous) => rows.restore(previous),
    onSettled: (_issue, _error, { key }) =>
      Promise.all([
        client.invalidateQueries({ queryKey: keys.release(releaseId) }),
        client.invalidateQueries({ queryKey: keys.issue(key) }),
      ]),
  });
}

const verdictPath = (releaseId: string, key: string) =>
  `/releases/${releaseId}/issues/${encodeURIComponent(key)}/verdict`;

const STATE_AFTER: Record<TestVerdictInput['result'], IssueTestState> = {
  PASS: 'PASSED',
  FAIL: 'FAILED',
  NOT_TESTED: 'NOT_TESTED',
};

/** One row of the cached contents, changed ahead of the server and put back when it refuses. */
function useContentsRows(releaseId: string) {
  const client = useQueryClient();
  const queryKey = keys.releaseContents(releaseId);
  const write = (key: string, change: (row: ReleaseIssue) => ReleaseIssue) =>
    client.setQueryData<ReleaseContents>(queryKey, (contents) =>
      contents && {
        ...contents,
        issues: contents.issues.map((row) => (row.key === key ? change(row) : row)),
      },
    );

  return {
    patch: async (key: string, change: Partial<ReleaseIssue>) => {
      await client.cancelQueries({ queryKey, exact: true });
      const previous = client
        .getQueryData<ReleaseContents>(queryKey)
        ?.issues.find((row) => row.key === key);
      write(key, (row) => ({ ...row, ...change }));
      return previous;
    },
    restore: (previous: ReleaseIssue | undefined) => {
      if (previous) write(previous.key, () => previous);
    },
    replace: (issue: ReleaseIssue) => write(issue.key, () => issue),
  };
}

/** What recording and clearing share: the row, and everything a verdict moves. */
function useVerdictWrite(projectId: string, releaseId: string) {
  const client = useQueryClient();
  const rows = useContentsRows(releaseId);
  return {
    showAs: (key: string, testState: IssueTestState) => rows.patch(key, { testState }),
    restore: rows.restore,
    replace: rows.replace,
    /* A verdict can move the issue, so the board and the lists are stale with the release. */
    reread: (key: string) => {
      invalidateReleaseReaders(client, projectId);
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
      return Promise.all([
        client.invalidateQueries({ queryKey: keys.release(releaseId) }),
        client.invalidateQueries({ queryKey: keys.issue(key) }),
      ]);
    },
  };
}

/**
 * The cases that prove one story (H7), each with the latest result it has **anywhere**.
 *
 * Deliberately not scoped to a release: this asks *does this case pass*, and readiness asks *did it
 * pass for the version we are shipping*. The two are different questions and this is the one a
 * story's own panel is about.
 */
export function useIssueTestCases(
  key: string,
  { enabled = true }: { enabled?: boolean } = {},
): UseQueryResult<IssueTestCase[]> {
  return useQuery({
    queryKey: keys.issueTestCases(key),
    queryFn: ({ signal }) =>
      api.get<IssueTestCase[]>(`/issues/${encodeURIComponent(key)}/test-cases`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: enabled && key !== '',
  });
}

/**
 * Replace the cases a story is proven by — `issue:write`, because linking a case edits the story.
 *
 * A `PUT` of the whole set rather than add/remove pairs, for `usePutIssueLabels`' reason: the
 * control is a multi-select whose state *is* the set, and pairs let a stale client unlink a case
 * somebody else had just linked.
 *
 * It invalidates **readiness and the release list** as well as the story: what readiness counts is
 * these rows, so a link written on a story's own screen changes the verdict on a release screen
 * nobody navigated away from.
 */
export function usePutIssueTestCases(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ key, input }: { key: string; input: IssueTestCasesInput }) =>
      api.put<IssueTestCase[]>(`/issues/${encodeURIComponent(key)}/test-cases`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSuccess: (_cases, { key }) => {
      void client.invalidateQueries({ queryKey: keys.issueTestCases(key) });
      /* A case linked by hand is no longer a suggestion (plan 047). */
      void client.invalidateQueries({ queryKey: keys.caseSuggestions(key) });
      void client.invalidateQueries({ queryKey: keys.caseVerifications(projectId) });
      invalidateReleaseReaders(client, projectId);
      void client.invalidateQueries({ queryKey: keys.releaseRoot });
    },
  });
}

/**
 * Which stories each case verifies — the reverse direction of the same fact (D-i).
 *
 * **Only cases with at least one link appear**, so the payload is proportional to the links and not
 * to the catalogue; a caller merges it into its own grid and renders an em dash for a missing key.
 */
export function useCaseVerifications(projectId: string): UseQueryResult<CaseVerification[]> {
  return useQuery({
    queryKey: keys.caseVerifications(projectId),
    queryFn: ({ signal }) =>
      api.get<CaseVerification[]>(`/projects/${projectId}/case-verifications`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: projectId !== '',
  });
}

/**
 * The list and the roadmap, together, because they are two renderings of the same rows.
 *
 * Spelled once here rather than at seven call sites — the failure mode of the second copy is that
 * one write refreshes the table and leaves the timeline showing a release that no longer exists.
 *
 * **Exported since 013 T6, for one caller outside this file.** `useBulkUpdateIssues` in `issues.ts`
 * is the backlog's `Move to release`, and a story changing which version it targets moves the
 * readiness of the release it left as well as the one it joined — so that mutation sweeps
 * {@link keys.releaseRoot} and calls this. Exported rather than copied for the reason it exists at
 * all: a second spelling of the pair is how one of the two stops being invalidated.
 */
export function invalidateReleaseReaders(
  client: ReturnType<typeof useQueryClient>,
  projectId: string,
) {
  void client.invalidateQueries({ queryKey: keys.releases(projectId) });
  void client.invalidateQueries({ queryKey: keys.roadmap(projectId) });
}
