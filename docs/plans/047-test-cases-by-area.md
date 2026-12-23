# 047 — Test cases mapped to issues by area — plan (2026-12-20)

**Goal:** For an issue, existing test cases of its area are suggested and a new one is proposed where none
fits, a person decides, and in a cut release the linked cases' results stand beside the verdict, can fill it
in and can be run from there.
Spec: `docs/specs/2026-12-20-test-cases-by-area-design.md` (system plan 024, F12).

**Status:** Built and gated 2026-12-23: C1, TD1, TD2, Q1–Q6, B1–B5, T1, FE1, FE2, E1 and G1. The whole set is green on
the tree that holds `master` at `fc683af9`, bar 14 integration reds and one web red that earlier plans recorded (G1’s As
built). No operation of the contract is a stub. **Not integrated with plan 048**, merged to `master` at `7f6fbcf3` while
G1 ran (D33): that second integration comes next, then DOC1. Built and unverified: J1–J4 are proven only by fetch-double
RTL tests, never driven against the server; no model has read `SuggestCases.md` (the evaluation’s 15 examples have run
only against an echo and hand-written answers); no test asserts the spans `tracker.cases.suggest` and
`tracker.cases.release_read`, the counter `tcms.tracker.case_suggestions` or B3’s and B5’s log lines; the caps of 20 and
10 under concurrent writes (the issue’s row is locked, no test holds it); the contents read’s fixed number of queries;
`packages/gateway`’s tests (no `NODE_AUTH_TOKEN` here). Accepted minor: D28’s edge, where an edited accept that fails
half way drops the edit. The only metered work is the evaluation and one real run, both the owner’s (`## Go-live checks`).
Re-planned 2026-12-22 to plan format v7 (D11); runs after plan 044 (D8).

**Runs after:** 044

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. The API criteria are tests in the
temporary projects `Tcms.Acceptance.047Q1` to `…Q4` (G1 folds them into `Tcms.IntegrationTests`), the
screens' criteria (J1–J4, AC3's AI-off half and AC14's closed release) are Vitest + RTL journey tests written
once, in Q5 (D12), and the package criteria are Q6's. There is no browser e2e suite, and no task drives a
journey by hand (D3, D11).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–046 were not on it: rows that
name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A case linked to an issue | `issue_link` (`backend/db/migrations/V3__tracker_core.sql`), `putIssueTestCases`, `frontend/src/features/tracker/LinkedCasesPanel.tsx` | Linking is by hand; the write replaces the whole set | B2, FE1 |
| A suggestion of existing cases | — | A table, the material, accept and reject | B1, B2 |
| A new case proposed and reviewed | `backend/src/Tcms.Repository/Proposals/`, `frontend/src/features/proposals/ProposalPage.tsx` | No issue on a proposal; accept takes no edit | B3, FE1 |
| An issue's and a case's area | Plan 040: `issue.area_id`, `case_classification` | Candidates by area | B2 |
| AI jobs on the person's key | Plan 039: `IAiJobKind`, `IAiJobs.EnqueueAsync`; plan 044: a job's subject | No suggestion kind | B5 |
| Assistant and CLI tools | `tcms_search_cases`, `tcms_write_case` (`packages/mcp`), `issue show` (`packages/cli/src/reads.ts`) | No suggestion tools, no linked cases by command | T1 |
| A cut release with verdicts | Plans 041, 043: `ReleaseContentsReader.cs`, `VerdictDrawer.tsx` | No cases, no results | B4, FE2 |
| A case's result for this release and stack | `case_health` and `execution_fact`, both off the reporting projection (`backend/src/Tcms.Tracker/Releases/ReleaseFacts.cs`) | Fresh, per version and stack | B4 |
| A run made from the release | `backend/src/Tcms.Execution/Runs/RunCreateService.cs`; `test_run.release_stack` (plan 036, CI only) | `TestRunInput` has no `releaseStack` | B4, FE2 |

## 2. The rules the tasks implement

The spec's `## Architecture`, `## Data model`, `## API surface` and `## Error handling` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration | `V32__case_suggestions.sql` |
| Table, columns | `issue_case_suggestion`; `ai_proposal.issue_id`, `reason` |
| Code, `Tcms.Tracker/Releases/Cases/` | `SuggestionRules.cs`, `CaseResultRules.cs` (pure), `CaseSuggestionService.cs`, `CaseSuggestionEndpoints.cs`, `SuggestionMaterialReader.cs`, `ReleaseCaseReader.cs`, `LinkProposedCaseHandler.cs` |
| Code, `Tcms.Assist` | `Jobs/SuggestCasesJob.cs`, `Jobs/SuggestCases.md` (embedded), `CaseSuggestionRequestEndpoints.cs` |
| Operations | `listCaseSuggestions`, `suggestCases`, `acceptCaseSuggestion`, `rejectCaseSuggestion`, `getCaseSuggestionMaterial`, `requestCaseSuggestions`, `addIssueTestCases`, `getReleaseIssueCases` |
| Event | `repository.proposal_accepted` gains `issueId` (nullable) |
| Job | kind `case.suggest`; subject the issue; dedupe key `case.suggest:{issueId}`; input `{issueKey}`; tools `tcms_read_case_suggestions`, `tcms_write_case_suggestions`, `tcms_search_cases`, `tcms_open_case` |
| Problem types | `person-required`, `403`; `already-decided`, `already-proposed`, `too-many-proposals`, `assist-disabled` (`409`); `release-not-cut`, `not-a-release-issue` (`422`) |
| Audit | `issue.case_suggestion_accepted`, `issue.case_suggestion_rejected`; the proposal's own rows, with `edited` |
| Telemetry | spans `tracker.cases.suggest`, `tracker.cases.release_read`; counter `tcms.tracker.case_suggestions` (tag `outcome`: `added`, `skipped`, `accepted`, `rejected`) |

**Refusing a suggested case** (`SuggestionRules`), first that applies:

| When | `skipped` |
|---|---|
| no live case of that key in the issue's project | `NOT_FOUND` |
| the case is deprecated | `DEPRECATED` |
| already linked to the issue | `ALREADY_LINKED` |
| a waiting suggestion of it exists | `ALREADY_SUGGESTED` |
| one was accepted or rejected | `ALREADY_DECIDED` |
| the issue has 20 waiting suggestions | `TOO_MANY` |

**A linked case's outcome** (`CaseResultRules`). The result is the newest execution of the case whose release
version is the release's and whose run names its stack (case-insensitive), or names none while one stack has
that version. The cut-off is the issue's `status_entered_at` when its status is of the `DONE` kind, and there
is none when a `release_check` of (release, issue) has `moved_at` equal to it.

| The result | `outcome` |
|---|---|
| none | `NOT_RUN` |
| executed before the cut-off | `STALE` |
| status kind `PASSED` | `PASSED` |
| status kind `FAILED` | `FAILED` |
| status kind `BLOCKED` or `SKIPPED` | `BLOCKED_OR_SKIPPED` |
| status kind `UNTESTED`, `RETEST`, `WIP` | `NOT_RUN` |

**The suggested verdict**, only when the issue's status is of the `DONE` kind:

| The outcomes | `suggestedResult` |
|---|---|
| any `FAILED` | `FAIL` |
| at least one case, all `PASSED` | `PASS` |
| anything else | absent |

**Open run:** the newest run of the release's version and stack that is not completed and holds every linked
case of the issue.

**Limits:** candidates 200, newest changed first; description 8 000 characters; newest 30 comments at 2 000
each; 20 waiting suggestions and 10 waiting proposals an issue.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V32__case_suggestions.sql`; scaffolded `IssueCaseSuggestion*.cs`, `AiProposal*.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where changed views are built; the ERD |
| Q1 | `backend/tests/Tcms.Acceptance.047Q1/` (temporary; G1 folds it into `Tcms.IntegrationTests/Acceptance/CaseMapping/`) |
| B2 | `Releases/Cases/` except the reader, the result rules and the handler; the issue test-case endpoints; `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/Cases/` |
| Q2 | `backend/tests/Tcms.Acceptance.047Q2/` (temporary) |
| B3 | `Tcms.Repository/Proposals/`; `Releases/Cases/LinkProposedCaseHandler.cs`; unit tests |
| Q3 | `backend/tests/Tcms.Acceptance.047Q3/` (temporary) |
| B4 | `Releases/Cases/CaseResultRules.cs`, `ReleaseCaseReader.cs`; `Releases/ReleaseContentsReader.cs`; `Tcms.Execution/Runs/`; unit tests (`tests/Tcms.Tracker.UnitTests/Releases/Cases/`, `tests/Tcms.Execution.UnitTests/Runs/RunReleaseStackTests.cs`) |
| Q4 | `backend/tests/Tcms.Acceptance.047Q4/` (temporary) |
| B5 | `Tcms.Assist/Jobs/SuggestCasesJob.cs`, `SuggestCases.md`, `CaseSuggestionRequestEndpoints.cs`; `tests/Tcms.Assist.UnitTests/` |
| Q5 | `frontend/src/features/tracker/CaseMappingJourneys.test.tsx` |
| Q6 | `packages/cli/src/issueCases.acceptance.test.ts`, `packages/mcp/src/caseSuggestions.acceptance.test.ts` |
| T1 | `packages/cli`, `packages/mcp` (with `issueCases.test.ts`, `caseSuggestions.test.ts`), `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| E1 | `backend/evals/case-suggest/`, `Tcms.Assist/Jobs/SuggestCases.md` (wording only) |
| FE1 | `api/queries/caseSuggestions.ts` (new), `proposals.ts`, `keys.ts`, `index.ts`; `features/tracker/LinkedCasesPanel.tsx`, `useSuggestCases.ts` (new); `features/proposals/ProposalPage.tsx`; `features/cases/CaseEditorPage.tsx`; their component tests (`LinkedCasesPanel.test.tsx`, `useSuggestCases.test.ts`, `ProposalPage.test.tsx`) |
| FE2 | `features/releases/ReleaseContentsView.tsx`, `VerdictDrawer.tsx`, `ReleaseCases.tsx` (new), `useRunCases.ts` (new); `api/queries/releases.ts`, `runs.ts`; `lib/labels.ts`; their component tests (`ReleaseCases.test.tsx`, `useRunCases.test.ts`, `ReleaseContentsView.test.tsx`) |
| G1 | the fold of the four Q projects into `Tcms.IntegrationTests/Acceptance/CaseMapping/`; fixes |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running for a task that
runs a backend Q project or `Tcms.IntegrationTests`. No gate reaches a model vendor. `packages/client` is
built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

**Every task gates its own work** (plan format §5): it builds what it touched and runs the tests it wrote
itself, filtered, the acceptance tests bound to its deliverable (turned green) and the static checks over
its files. Never the tests of a task above it, a coverage measurement, the smoke suite, another plan's
tests or an unfiltered suite: those are G1's, once. No task starts the app, drives a browser or calls an
endpoint by hand.

```bash
# A backend Q task (Q1–Q4): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.047Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.047Q<n> --no-build --list-tests

# A backend implementation task (B2–B5): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests --filter "<its own test classes>"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.047Q<n>                                 # needs Docker
dotnet test tests/Tcms.ArchitectureTests                                  # static: module references

# The web Q task (Q5): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/tracker/CaseMappingJourneys.test.tsx)
# A web implementation task (FE1, FE2): build, lint, its own component tests, its Q5 tests by name
(cd frontend && npm run build && npm run lint && npx vitest run <its own test files> && npx vitest run src/features/tracker/CaseMappingJourneys.test.tsx -t "<its Q5 names>")

# The packages Q task (Q6) lists; T1 builds, lints and runs its own tests and Q6's files
(cd packages && npm ci && npm run build && npx vitest list --root cli src/issueCases.acceptance.test.ts && npx vitest list --root mcp src/caseSuggestions.acceptance.test.ts)
```

**Coverage floor.** ≥ 80% of branches over the plan's code, measured once, in G1 (its commands are there).
A task designs its unit tests branch by branch against that floor and measures nothing. A file exercised
only by acceptance tests is measured from the integration run, with the same collector.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green, and
nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance tests
beside the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web and the
packages have met the contract's fetch doubles and never the server, and coverage has not been measured.
After B1 the schema is new, the eight operations answer `501` and the new response members are empty. After
B2 suggestions work through the API; after B3 proposals do; after B4 a release answers its cases and
results; after B5 a person can ask. No screen changes until FE1.

## Decisions

~~**D1 — Plans 036–046 are prerequisites.** This feature writes on the areas, the cut, the verdicts, the AI
jobs and the drawer they build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 046 is not built` when
`backend/db/migrations/V*__findings.sql` is missing. Cost: the queue runs them first.~~ → superseded 2026-12-21 by D8.

**D2 — Migration `V32`, additive.** ~~`V31` is plan 046's.~~ Pre-assigned; G1 renumbers it at integration (D9). Cost: none.

**D3 — No browser e2e suite; ~~J1–J4 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.~~ → superseded 2026-12-22 by D11 and D12: J1–J4 are Q5's RTL journey tests, and nobody walks them.** The
repository has no Playwright harness. ~~Cost: none beyond the walk.~~ Cost: none.

**D4 — The gate task is `be-dotnet`'s.** The result and linking rules are what can go worst wrong. Cost: a
front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** A task that finds no `backend/src/` is on the wrong base and stops.

**D6 — Tracker, Repository and Assist stay leaf modules.** Each reads another's table by SQL only, and the
link of an accepted proposal crosses by the outbox event; the web app also adds it at once. Cost: a path
with no web app sees the link one outbox dispatch later.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 044 (2026-12-21).** It needs 040's area, 041's cut, 043's verdicts and `VerdictDrawer.tsx`, and 044's job subject (`ai_job.subject_id`), all merged once 044 is; nothing of 045's runs or 046's findings. 045 and 046 also change `VerdictDrawer.tsx`: whichever lands second resolves it in its G1 (D9). Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plans 045, 046 and 048, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 047 start`: it records this plan's own diff as `refs/plan-queue/047/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 047 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D11: no task brings the stack up, so the lock is unused; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 047 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D11: a Q task waits for TD1 and the contract or the stubs, never for TD2 or an implementation task. Cost: none.

**D11 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stubs) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (B3's tests), then B3 beside Q3 (B4's tests), Q5 (the screens) and Q6 (the package tests), then B4 beside Q4 (B5's tests); B5 follows B4, T1 follows Q6, FE1 follows Q5. A Q task depends on TD1 and on the contract or the stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Each backend Q task writes a compile unit of its own, `backend/tests/Tcms.Acceptance.047Q<n>/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.CaseMapping`, keeps its helpers inside the project under a prefix of its own (Q1 `Suggest…`, Q2 `IssueProposal…`, Q3 `ReleaseCase…`, Q4 `SuggestRequest…`) and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2 to B5 run their own Q project first and repair its wiring only, naming each repair in `As built`. G1 folds the four projects into `Tcms.IntegrationTests/Acceptance/CaseMapping/` (a move, no assertion changes; shims and projects deleted) before the whole set. The old Q1 kept its id and is narrowed to B2's tests. **Every criterion is bound to one Q task, split only by which task builds the behaviour:** Q1 holds AC1 (the material and the write), AC4, AC6 (suggestions), AC7 (the refusal reasons and the 20 cap), AC16 (the material's cuts) and AC17 (suggestions); Q2 holds AC2, AC5, AC6 (proposals), AC7 (the 10 cap and the repeated title) and AC17 (proposals); Q3 holds AC8–AC14 and AC17 (results and runs); Q4 holds AC1 (the request), AC3 (the asker's job, AI off) and AC15; Q5 holds J1–J4 and the two screen halves, AC3's AI-off control and AC14's closed release; Q6 holds AC18 and AC3's tool half. AC2's and AC16's model behaviour is E1's evaluation, not a Q task. No task checks anything by hand: no walk of J1–J4, no `docker compose`, no `seed-demo-data`, no telemetry smoke, no endpoint called by hand, and `scripts/plan-integrate.sh 047 lock` is not used. A telemetry signal is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests; coverage is measured once, in G1. Cost: a Q task writes against a stub it cannot run, so a wrong path or fixture is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; four Q projects mean a fold step and a possible helper-name clash in G1; no journey is ever driven against the real server; the old single Q1 (~155k) is now six smaller tasks.

**D12 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q5 writes every `fe` task's journeys in one file, `CaseMappingJourneys.test.tsx`, drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend and `ts` tasks only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 turns "J1" and "AC3 AI off" green and FE2 "J2", "J3", "J4" and "AC14"; neither writes a journey test, only component tests of its own. Q6 does the same for `packages/` and never runs beside T1. Cost: Q5 is written before either screen exists, so a test naming a control is wired to the spec's `## Experience`, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D13 — Client tasks bind to the contract, not to the server (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint; each shares no file and no build tree with B4 or B5. ~~T1 and FE1 wait for B5; E1 waits for T1; FE1 waits for E1 (one task at a time).~~ → superseded 2026-12-22: T1 waits for Q6 and C1, FE1 for Q5 and C1, FE2 for Q5, C1 and FE1 (same tree), and E1 for B5 alone (it shares no file with T1, FE1 or FE2). G1 waits for B5, T1, FE2 and E1. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

**D14 — A cleared failure cuts no result off: the spec over §2's mechanism (2026-12-23, TD1).** §2 spares a done time only when a `release_check` has `moved_at` equal to it. Only a `FAIL`'s move writes `moved_at` (`Tcms.Tracker/Releases/TestVerdictService.cs:248`) and that move leaves Done; a clear or "not tested" that moves the issue back to Done, and a pass that moves it there, write null. Read by §2, every result from before a cleared failure turns `STALE`; read by the spec ("a move made by recording or clearing a verdict (F10) is not a change and cuts nothing off"), it still counts. The test plan binds Q3 (TP-025) to the spec. B4 builds the rule to match, which needs a change outside its §3 files (`TestVerdictService.cs`, or what it records), and says how in its As built. Not settled, and asserted by no test: whether a result from before the last real done stays stale after a clear (test plan OQ1). Cost: B4 touches plan 043's code, or stops on a red TP-025 with its own `D<n>`.

**D15 — What C1 settled where the spec was silent (2026-12-23, C1).** `listCaseSuggestions` answers a bare array, as `listIssueTestCases` does; accept, reject and add answer `IssueTestCase[]`. A response member the spec marks `?` is required and nullable, so `suggestedResult` and `openRun` are `null` where §2 says "absent". In the material, `parent`, `tasks[]` and `comments[]` have `PackIssueMaterial`'s shapes, `linked[]` and `decided[]` are both case keys, `sheet` is the issue's newest entry and `candidates` is empty with no area. `CaseCounts`' five outcome counts add up to `linked`. All eight operations are tagged `tracker`, not `assist`, whose tag says AI off is `404`. `TestRunInput.releaseStack` needed nothing. **Files beyond §3:** `frontend/src/api/types.ts` (aliases); `issueKey: null, reason: null` in the typed literals of `ProposalPage.test.tsx` and `ProposalsPage.test.tsx`; `frontend/src/test/contractDoubles.test.ts`, whose "operation with no body" example was the accept call and is now `cancelAiJob`, assertions unchanged; two `UNOFFERED` lines in `packages/client/src/test/shapesContract.test.ts`. Cost: none.

**D16 — "AC3 AI off" turns green in FE2, not FE1 (2026-12-23, Q5).** Q5’s block and FE1’s gate give FE1 the "AC3 AI off" test. Its deliverable reads "linking, results, running and filling still work": results in the drawer, **Run cases** and **Use these results** are FE2’s screens, and FE1 excludes them, so FE1 cannot pass it. The test is written as Q5’s deliverable says. FE1’s prompt now gates on `-t "J1 "` and FE2’s on `-t "J2 |J3 |J4 |AC3 AI off|AC14 "`; FE1 still proves "no Suggest with AI off" on the issue page with its own component test. Cost: none.

**D17 — A suggestion job’s `subjectKey` is the issue key (2026-12-23, Q5).** B5’s block says "subject the issue" and names no key. `Issue` carries no id, so the web app can match a job to its issue only by `subjectKey`; Q5 serves it as the issue key. B5 sets `SubjectKey` to the issue key. Cost: none.

**D18 — T1 leaves the help guide behind: two package tests are red (2026-12-23, T1).** `packages/mcp/src/guideCopies.test.ts` compares the tool registry with `frontend/src/features/help/sections.tsx`, which must name every tool and state the count. T1 adds two tools, so "names every tool this server serves" and "states the tool count the registry actually has" fail. T1's deliverable asks for the tools; its block says to touch only `packages/` and the surface spec, and FE1 was writing in `frontend/` beside it. The block won and the guide is untouched. The fix is the file's alone: add `tcms_read_case_suggestions` to the read list and `tcms_write_case_suggestions` to the write list, and change both "54 tools" to "56 tools". FE2 does it (its prompt says so); G1 finds it if FE2 did not. Cost: the packages job is red on this branch until then.

**D19 — What `issue cases` prints where the spec was silent (2026-12-23, T1).** The command existed (plan 013) and printed linked cases; `--json` was that array. Read one way, `--json` stays the array and a script sees neither what waits nor the results; read the other, it carries everything the command prints. It is now `{linked, waiting, proposed}`, with `release` added when one is named, as `issue show --json` composes its reads: a script reading the array breaks. "Waiting cases" is read to include proposed new cases (`listAiProposals?issueKey=`), on both surfaces, as `CaseCounts.toReview` counts them. Cost: that one break of `--json`.

**D20 — `AiProposalAcceptInput` declares `required: []` (2026-12-23, B1).** C1 left it with no `required`, which `Tcms.ContractTests` refuses (`Should_DeclareRequired…`; C1 did not run that project). Both readings: an exemption row in the test, or the contract's own form for an all-optional body (taken). The two TypeScript copies regenerate byte for byte the same. Cost: B1 edits C1's file.

**D21 — Stubs exempted by name in `Tcms.ContractTests` (2026-12-23, B1).** Eight operations on the `501` stub, `?issueKey=`, `AiProposalInput.issueKey`/`reason` and the accept body turn that project red, and CI runs it. As plan 043's D19 and 044's D16: `StubbedUntilPlan047` and `UnboundUntilPlan047B3` in `ContractParameterBindingTests.cs`, `StubbedUntilPlan047B2`/`B4`/`B5` and `UnreadUntilPlan047B3` rows in `ContractConventionTests.Pairing.cs`, and a count of 8 in `ContractRouteTableTests.cs`. B2 to B5 delete their own and add that project to their gates. Both readings: stay red until B5, or exempt by name (taken). Cost: §3 gives B1 none of those three files.

**D22 — What FE1 settled where the spec was silent or read two ways (2026-12-23, FE1).** (1) S2 says "as today, plus…", and today a new case is autosaved and offered back. Both buffers belong to the blank new case, so a proposal editor neither reads nor writes them: unsaved edits are guarded by the session dialog only, and a reload starts from the proposal again. A buffer per proposal was the other reading. (2) AC1 says "from an issue's page", and only a story's page has the Linked test cases panel, so a task's page has no Suggest and no review list; adding the panel to task pages was the other reading. (3) "Nothing found, with the job's summary": the web app cannot tell from a job whether it filed anything, so the newest finished job's summary shows as "Last search: …" whenever nothing waits, also after everything was decided. (4) Reject on the issue page sends no note and asks no confirmation; a note is still possible on the generated-case page. (5) After **Accept case** the editor returns to the page that opened it (router state), else the issue, else the new case. (6) The generated-case page's **Accept** also adds the case to its issue, as the issue page's does. Cost: none beyond these.

**D23 — An edited accept is `edited: true` in the audit row (2026-12-23, Q2).** The spec says "the audit row says it was edited" and §2 "with `edited`"; neither names a value. Both readings: assert only that the row mentions it, or pin the member (taken): TP-019 reads `changes.edited` as JSON `true` on `ai_proposal.accepted`. An unedited accept is asserted by no test. Cost: B3 writes that literal.

**D24 — Q1 files suggestions with the Member's assistant token, not a job's credential (2026-12-23, Q1).** The Q1 task
block says "a job is claimed and its writes are made with the job's own credential". The `case.suggest` kind is B5's,
so at B2 no job can be queued or claimed and such a test could not turn green with its own task. Both readings: claim
a job (red until B5), or use a token that exists at B2 (taken). The job's credential is Q4's (TP-037). Cost: none.

**D25 — Another project’s issue or release is `404`, not `422` (2026-12-23, Q3).** The contract gives `getReleaseIssueCases` `422 not-a-release-issue` for a `key` that is not an issue for testing in the release; the spec’s `## Error handling` gives another company’s or project’s issue, case or release `404`. A key of another project fits both. Both readings: `422`, or `404` (taken, as `TestVerdictService` answers): TP-032 asserts `404` for another project’s issue key on this release, and for this issue’s key on another project’s cut release. TP-026 asserts `422 not-a-release-issue` with an unreleased issue of the same project. Cost: none.

**D26 — What B2 settled where the spec was silent (2026-12-23, B2).** (1) Whether a suggestion that is not listed
(its case deleted, or linked by hand) still counts against the 20 (TD2's Q-2). Both readings: count every `PENDING` row,
or only those a person can see and decide (taken, as TC-CASEMAP-071 assumes): a hidden row could never be decided, so
it would hold its place for good. So an unlink can bring one back and show more than 20. B4's `toReview` counts the same
way. (2) Accepting a waiting suggestion whose case was deleted is `404` and changes nothing; rejecting it works.
(3) In the material, `linked[]` and `decided[]` name live cases only, and `sheet` is the entry written last in any
release. (4) A `caseKey` or `reason` holding a NUL character is a `400`. Cost: none.

**D27 — What FE2 settled where the spec was silent or read two ways (2026-12-23, FE2).** (1) An area’s or part’s
**Suggest cases** and **Run cases** cover the whole part, every audience and whatever the filters show (“one press asks
for every issue of a release part that has nothing yet”); the rows under that one heading was the other reading. (2) On
a closed release the drawer is the list alone: no verdict form and no verdict history (“closed (list only)”); keeping
the history, read-only, was the other. (3) The drawer draws what waits for review only when the row counts something to
review, so a drawer with nothing waiting reads neither list. (4) Plan 044’s pack page opens the same drawer, so it has
the Test cases section too. Cost: a closed release’s verdict notes are read on the row’s last verdict only.

**D28 — What B3 settled where the spec was silent or read two ways (2026-12-23, B3).** (1) “A case naming no area takes
the issue’s” is applied at filing, so the stored and served payload carries the area and the editor opens with it; an
accept with an edited case adds none, since it replaces the payload whole. Adding it at accept was the other reading.
(2) `issueKey` is null once the issue is deleted (the contract), and `?issueKey=` naming no live issue of the project
answers an empty page, not an error. (3) A retry with the same `Idempotency-Key` replays even where the title would now
be refused; a repeated title at the cap answers `already-proposed`. (4) A `reason` or `issueKey` holding a NUL names
nothing (`400`, as D26). (5) An issue deleted before the event is delivered is not linked. (6) Task B3 says a proposal
with no `issueKey` behaves as before; a token’s accept or reject of one now answers `403 person-required` instead of the
untyped `forbidden`. Keeping the old type for those was the other reading; the spec’s `## Error handling` and Q2 name
`person-required` for a token, whatever the proposal. Cost: one known edge. Accept creates the case and records the
decision in two transactions (plan 027 D26): if the second fails, or a second reviewer accepts in between, an accept
carrying an edited case replays the first case, the edit is dropped and the audit row still says `edited`. No test
reaches it; the reviewer edits the case itself.

**D29 — What B4 settled where the spec and §2 were silent or did not work (2026-12-23, B4).** (1) D14: every
verdict’s own card move (pass, fail, clear, not tested) now writes its status time to `release_check.moved_at`, not a
`FAIL`’s alone, and §2’s exception then works as written; the failure’s move is told apart by `result = 'FAIL'`, so plan
043 behaves as before. So after such a move to Done nothing is cut off, a result from before the last real done
included (test plan OQ1); keeping that older cut-off, read from the issue’s history, was the other reading. A move made
before this change has no `moved_at` and still cuts off; no backfill. `V38`’s column comment and ERD point 8 still say
“a `FAIL`” (G1). (2) A story’s `toReview` counts its own waiting suggestions and proposals, not its tasks’, as the
drawer lists only its own; a case linked twice counts once (OQ8). (3) An open run follows the results’ stack rule, so one
naming no stack is offered while one stack has the version; an aborted or deleted run is not offered, and a deleted run’s
results do not count. (4) A closed release serves `suggestedResult` and `openRun` as computed (OQ10). (5) An open
release’s contents count cases by the same rule. Cost: B4 changed plan 043’s `TestVerdictService.cs`.

**D30 — What B5 built beyond its three files (2026-12-23, B5).** The plan names `SuggestCasesJob.cs`,
`SuggestCases.md` and `CaseSuggestionRequestEndpoints.cs`. The endpoint calls a service and reads no `DbContext` (the
be-dotnet API rule), so there are also `CaseSuggestionRequestService.cs`, `CaseSuggestionRequestOutcome.cs` and
`CaseSuggestionIssues.cs` (the SQL read of `issue`, D6). Outside `Tcms.Assist`: `ProblemResults.AssistDisabled()` in
`Tcms.Http`, and the line in `backend/Dockerfile.dockerignore` that readmits `SuggestCases.md` to the image (without it
`ImageContextTests` is red and `dotnet publish` in the image finds no file). The checks run reach, then person, then
`project:contribute`, then AI on: a token on an instance with AI off reads `person-required`, not `assist-disabled`.
Cost: none.

**D30 — What E1 settled where the plan was silent (2026-12-23, E1).** (1) “An unrelated one is not” is read strictly: a suggested key outside `picks` fails, unless the example lists it under `may` (one does: TC-5 on the export limit). The other reading, forbidding only named keys, would pass an invented key. (2) Each example runs three times, as `pack-write` does, since the model takes no temperature. (3) A proposal's `steps` are `{action, expectedResult}`, as `TestStepInput`. (4) The two no-area examples carry `search` beside the material (TD1's OQ5).

**D31 — The export carries `issue_case_suggestion.created_token_id` (2026-12-23, G1).** `ExportRedactionSweepTests`
failed on it: the name suggests credential material. Both readings: drop the column from the archive in
`ExportRedactions`, or keep it with a written reason in `ExportCoverage.KeptOnPurpose` (taken): it is an `api_token` id,
attribution and not a secret, as `ai_proposal.created_token_id` is already kept. Cost: one row in that list.

**D32 — The TypeScript floor is read over the plan’s changed lines (2026-12-23, G1), as plan 044’s D26.** Over whole
changed files: `frontend` 87.6% of branches (1083/1236), `packages/mcp` 84.3% (719/853), `packages/cli` 55.1% (346/628),
so `packages` as one stack 71.9%. `cli/src/reads.ts` is an old file of every read command, of which this plan changed one
(12 of its 12 branches covered). Both readings: hold the whole changed file to 80%, which means tests for commands this
plan did not touch, or hold the lines the plan changed (taken): `frontend` 93.1% (392/421), `packages` 97.8% (89/91).
`.NET` needs neither reading: 87.7% over its 45 whole files (633/721). Cost: `cli`’s older commands stay under the floor.

**D33 — Plan 048 merged while G1 ran (2026-12-23, G1).** G1 integrated `master` at `fc683af9` first, as D9 says. 048
reached `master` at 04:49 (`7f6fbcf3`) with `V40__refinement.sql`, the number this plan’s migration had just been given.
This plan’s moved on to `V41__case_suggestions.sql`, so that no tree holds two scripts of one number.
A merge conflicts in 23 files: module registrations and `Tcms.Assist.csproj`, four test files that pin counts, seven role
caches, the MCP surface spec, `frontend/src/api/schema.d.ts`, `help/sections.tsx`, and the CLI’s and MCP’s reads and
writes with their tests. Close-out step 6 merges it here, but Plan Queue forbids this session to commit, and a merge
cannot start over uncommitted changes to the same files. Not settled: the second integration and its whole set.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering calls`
are for review.

## Open questions

None.

## Go-live checks

Not tasks, and nothing waits for them; the owner's. **The evaluation:**
`cd backend/evals/case-suggest && ANTHROPIC_API_KEY=… npx promptfoo eval`, passing every example (AC1, AC2,
AC16); record the date, model and score in this file. **One real run:** with plan 039's gateway, ask for
suggestions on a real issue and read what comes back.

## 5. Tasks

### C1 — the contract: suggestions, proposals for an issue, release cases

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: the eight new operations and the shared schemas, `cases` on `ReleaseIssue`, `issueKey` and `reason` on the proposal schemas, `?issueKey=` on `listAiProposals`, the optional body of `acceptAiProposal` and `releaseStack` on `TestRunInput`. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~105k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`, `## Error handling` 8k; `openapi.yaml`'s issue, proposal, release and run sections ~22k; fixtures ~10k; edits, regenerated copies, read-back 14k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/tracker src/features/proposals)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

- Every new schema and inline object has its `required` array; nullable response members are required and nullable; optional request members (`?` in the spec) are not required.
- Each operation's description names its permission, whether it is person-only, and its problem types (§2).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code (B1–B5), tools and commands (T1), screens (FE1, FE2).
- **As built (2026-12-23):** `docs/specs/openapi.yaml` has the eight operations (all tag `tracker`), schemas `CaseSuggestion`, `CaseSuggestionsInput`, `CaseSuggestionsOutcome`, `CaseSuggestionMaterial`, `CaseSuggestionRequest`, `ReleaseIssueCases`, `ReleaseCase`, `CaseCounts`, `AiProposalAcceptInput`, `ReleaseIssue.cases`, `issueKey`/`reason` on the three proposal schemas, `?issueKey=` on `listAiProposals`, the optional accept body and `409` on `fileAiProposal`. `TestRunInput.releaseStack` was already there (plan 036). `schema.ts` and `schema.d.ts` regenerated; factories in both `fixtures.ts`; `contractBodies.ts` unchanged. Shape readings and files outside §3: D15. Gate, green: packages `3 passed, 13 tests`; frontend build, `43 passed, 656 tests`. Also green: `npm run build` and lint in `packages/` and `frontend/`; `vitest run src/test src/api` (880); client `responseCredentials`, `contractExchange`, `tierClaims`, `retiredKeys`; both `writeConformance`. **Red until B1:** `Tcms.ContractGen.Tests`, 2 of 23: `Should_MatchTheCommittedFile…` and `Should_DeclareOneTypePerComponentSchema…` (the nine new schemas). `Tcms.ContractTests` and `Tcms.Server.UnitTests` were not run. **Red before this task:** `ModulesJourneys.test.tsx` "AC7 TP-007 … Time while it is off", failing the same way on an export of `fc683af9`; left alone. Built and unverified: no server answers any of the new shapes. Not committed by the task: the queue commits.

### B1 — V32, the entity, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V32__case_suggestions.sql` creates the spec's `## Data model` and applies after `V31`; `issue_case_suggestion` is forced-RLS, passes `SchemaConventionTests` and refuses a second row of one (issue, case) (a test in `Schema/`); `ai_proposal` has `issue_id` and `reason`; the C# models are regenerated; the eight new operations answer `501`; new response members serve zero or null; the build is green.
**Depends on:** C1 (the contract).
**Budget:** ~115k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Spec `## Data model`, plan §2 6k. `V31`'s RLS block and grants, `ContractStubEndpointsTests.cs`, `SchemaConventionTests` ~14k; the view builders that gain members ~12k. Migration, scaffold, stubs, one test 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

- First: without `backend/db/migrations/V*__release_packs.sql`, stop with `PLAN_QUEUE: BLOCKED plan 044 is not built`.
- Entities through `tools/scaffold.sh` (`Tracker issue_case_suggestion`, `Repository ai_proposal`), never by hand. The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains the table and the two columns.
- **Not in B1:** behaviour (B2–B5).
- **As built (2026-12-23):** `backend/db/migrations/V32__case_suggestions.sql`: `issue_case_suggestion` (`uq_issue_case_suggestion`; `ck_issue_case_suggestion_reason_length`, `_status`, `_decided`; forced `company_isolation`), `ai_proposal.issue_id` (`ON DELETE SET NULL`) and `.reason` (`ck_ai_proposal_reason_length`), `ix_ai_proposal_issue`. This branch has no V26–V34, so a fresh database runs it before V35–V39; it depends on V1 and V3 only. A database already at V39 runs it last, and that path is not tested. Scaffolded with `tools/scaffold.sh Tracker issue_case_suggestion issue` and `Repository ai_proposal test_case` (the partners' configurations put back): `Tcms.Tracker.Persistence.IssueCaseSuggestion` (no behaviour partial, B2 writes it) and `AiProposal.IssueId`, `.Reason`; `AiProposal.Behaviour.cs` untouched. Contract models regenerated. The eight operations are the automatic `501` stubs (no stub table; `ContractStubEndpointsTests.cs` unchanged). `AiProposalView` and `AiProposalSummaryView` gain `IssueKey` and `Reason`, served null; `ReleaseIssue.cases` is all zeros (`NoCases()` in `ReleaseContentsReader.cs`). Tests: `Schema/CaseSuggestionSchemaTests.cs` (4, all 4 red with the constraints removed); pinned counts and table lists moved (31 scripts, 120 policies); two test constructors. ERD §4 and §7c point 10. Gate, green: build 0 warnings, format clean, ContractGen 23, ContractStub|ContractDocument 4, Architecture 157, `.Schema.` 157 (`Storage__MinFreePercent=1`). Also `Tcms.ContractTests` 47 (D21) and every `*.UnitTests` project but `Tcms.Storage.UnitTests`, 174 of 175: `Should_ResolveEveryStoreOverItsOwnRoot…` is refused because the disk is 4% free, under Storage's 5% floor. Not run: the rest of `Tcms.IntegrationTests` (the export tests walk the new table) and the TypeScript suites (their generated types did not change). No telemetry: B1 adds no behaviour. Built and unverified: the stubs were not called on a running server. Not committed by the task: the queue commits.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/047-test-cases-by-area.md` has a `TP-` scenario for each of AC1–AC18, each bound to the Q task that tests it as D11 binds them (Q1 to Q4 the API, Q5 the screens and J1–J4, Q6 the package tests) and, where a model decides, to E1; the harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k. Plan §2, §4, D11 6k. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/` ~9k. Plan created 4k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- One scenario per criterion at least; the refusal table and the two result tables of §2 get their own rows. Its Definition of Done is the one G1 checks line by line.
- **Not in TD1:** cases (TD2) and tests (Q1–Q6, B2–B5, T1, E1, FE1, FE2).
- **As built (2026-12-23):** `docs/test-plans/047-test-cases-by-area.md` written, 78 rows: TP-001–044 the acceptance tests one for one (Q5 6, Q1 10, Q2 7, Q3 9, Q4 5, Q6 2+5), TP-045–063 §2's three tables, TP-064–073 the implementation tasks' own, TP-074–078 E1. AC1–AC18 traced in §10.1, J1–J4 in §10.2; Ready and Done in §11; ten open questions in §12. Found: the cut-off (D14); `TestRunInput.releaseStack` is already in the contract and stored since plan 036 (`RunWriteBody.cs:12`, `ReleaseReadersTests.cs:228`), so §1's gap row is stale and B4 adds no run behaviour; Q5's J2–J4 are this plan's numbers for the spec's J4, J2, J3; E1's no-area example needs search results as input. Nothing was built or run (gate: none). Not committed by the task: the queue commits.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/047-test-cases-by-area.md` holds a case for every one of AC1–AC18 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-test-cases-by-area-design.md AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~7k; spec `## Architecture`, `## Error handling`, `## Acceptance criteria`, `## Experience` ~16k; suite 9k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Worked examples: every refusal reason; every row of both result tables; a result from before the last done, one of another stack, one without a stack with one and with two stacks on the version, one posted by CI; a verdict move that cuts nothing off; a story with its tasks’ cases.
- It blocks nothing: a Q task reads its cases only if they have landed (D11).
- **Not in TD2:** automation.
- **As built (2026-12-23):** `docs/test-cases/047-test-cases-by-area.md` written, `TC-CASEMAP-001`–`084` (journeys 17, rules 37, states 15, data and concurrency 13, field 2), with its basis `047-test-cases-by-area-basis.md` and the role's cache `docs/agent-context/qa-test-case-designer.md`. A script over the Source column found AC1–AC18, J1–J4 and `TP-001`–`TP-078` each cited by at least one case; the literals a Q task reads are W-1–W-9. Journey numbers are the spec's. TC-CASEMAP-050–054 need a real vendor key (the go-live check). Open for the spec owner: Q-1–Q-12 in the suite; majors Q-1 (a result from before the last real done, after a cleared failure) and Q-2 (whether a suggestion that is not listed still counts in `toReview` and in the 20; B2 and B4 build one reading, no acceptance test asserts either). Q-11: AC10 names Screen and API, the drawer also offers Evidence only. Written before the behaviour; nothing was built or run (gate: none). Not committed by the task: the queue commits.

### Q1 — API acceptance tests: suggestions, accept, reject, add links

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.047Q1/`, a temporary project, holds 10 acceptance tests in the namespace `Tcms.IntegrationTests.Acceptance.CaseMapping`, each citing its `AC<k>` and `TP-` id: AC1 (the material, the write), AC4 (accept links, reject is not suggested again), AC6 (an API token refused, a CI token refused), AC7 (each refusal reason of §2's table; the 20-waiting cap), AC16 (the material's cuts) and AC17 (another company's or project's suggestion is invisible), all for the operations B2 builds. They build and list, 10 of them; none is run and none asserts `501` or the not-implemented slug.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~110k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows 4k; spec `## Acceptance criteria`, `## API surface` 9k; plan §2, D11 6k. Harness, `Acceptance/Cut/`, `Acceptance/Sorting/` as patterns ~16k. One class and helpers 14k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.047Q1 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.047Q1 --no-build --list-tests`; the list shows 10 tests. It runs none.

- The project references `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, holds one `QSuiteSetup` (a `[SetUpFixture]` calling `new SuiteSetup().StartAsync()` and `StopAsync()`), keeps its helpers inside the project under the prefix `Suggest…`, writes nothing under `Harness/`, and stays out of `Tcms.slnx`. If the harness has no build output, build `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- Class `CaseSuggestionTests`. A cut release is made through `cutRelease`, never by seeding rows; a session and an API token are different fixtures.
- No model is called: a job is claimed and its writes are made with the job’s own credential, as `Acceptance/Sorting/` does.
- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** proposals (Q2), release results and runs (Q3), the request and the job (Q4), UI (Q5), packages (Q6), the rules’ unit tables, fixing anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.047Q1/`: `CaseSuggestionTests` (10 tests, TP-007–016, each with its `AC<k>` and `TP-` categories) on `SuggestTest`, which extends `Acceptance/Testing/VerdictTest`, with `SuggestClient`, `SuggestShop` (TD2's W-1) and `QSuiteSetup`. Writes are made by the Member's assistant (D24). **Arranged through other operations:** cases and `updated_at` by SQL; comment times by SQL (the clock stands still); TP-007 files two proposals through today's `fileAiProposal` and sets `ai_proposal.issue_id` by SQL, so B2 reads them without B3, and cuts through `cutRelease` and writes the sheet through `savePackEntry`. **Beyond the test plan's rows, from the cases that cite them:** TP-008 also refuses 0 and 21 suggestions and a blank or 501-character reason, and takes 1, 500 and 20 (TC-083); TP-012 has the CI token suggest (TC-069) and a person then accept (TC-058); TP-016 also refuses another issue's suggestion id (TC-066). **Not covered:** TC-CASEMAP-075 (accept and reject at the same instant): it is in no TP row's scenario, and no test holds a suggestion row to make the race certain. A second accept writing no second audit row is not asserted. Gate: `dotnet build tests/Tcms.Acceptance.047Q1 --no-dependencies` 0 warnings, 0 errors; `--list-tests` lists 10; `dotnet format … --verify-no-changes` on the project exit 0; it is not in `Tcms.slnx`. Built and unverified: none of the 10 has run; that each is red on B1's code is from reading it. Not committed by the task: the queue commits.

### B2 — suggestions: material, write, accept, reject, add links

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `listCaseSuggestions`, `suggestCases`, `acceptCaseSuggestion`, `rejectCaseSuggestion`, `getCaseSuggestionMaterial` and `addIssueTestCases` work per the spec; `SuggestionRules` passes §2's refusal table in `tests/Tcms.Tracker.UnitTests/Releases/Cases/` and its branches are covered by the same tests; the counter `tcms.tracker.case_suggestions` counts. Q1's 10 acceptance tests pass.
**Depends on:** Q1 (the tests it turns green), B1 (entity, stubs; same solution).
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec `## Architecture`, `## API surface`, `## Error handling` 10k. `LinkedCaseFacts.cs`, `VerificationService.cs`, the issue test-case write, `Releases/Packs/PackMaterialReader.cs`, `ReleaseFacts.cs` ~32k; Q1's class ~7k. Five files 18k, unit tests 6k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~SuggestionRules"`, `dotnet test tests/Tcms.Acceptance.047Q1`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q1: wiring repairs only, named in `As built`.
- `Releases/Cases/SuggestionRules.cs` first, pure, with its unit table (design it branch by branch; G1 measures the floor).
- `CaseSuggestionService.cs` and `CaseSuggestionEndpoints.cs`: list, write, accept (the `issue_link` insert in the same transaction), reject; accept and reject refuse an API token (`person-required`).
- `SuggestionMaterialReader.cs`: the spec’s cuts and candidate limit; cases, classification and proposals read by SQL, as `ReleaseFacts` does.
- `addIssueTestCases` beside today’s `putIssueTestCases`.
- Telemetry: the counter's `outcome` tags (`added`, `skipped`, `accepted`, `rejected`) and the span `tracker.cases.suggest` are named in `As built`; a signal no test asserts is built but unverified.
- **Not in B2:** proposals (B3), release results (B4), the job and its request endpoint (B5).
- **As built (2026-12-23):** the six operations answer. In `backend/src/Tcms.Tracker/Releases/Cases/`: `SuggestionRules`
  (with `CaseStanding`, `SuggestionLine`, `Judgement`, `SuggestionDecision`), `CaseSuggestionsBody`,
  `CaseSuggestionOutcome`, `CaseSuggestionService`, `CaseSuggestionEndpoints`, `SuggestionMaterialReader` and
  `IssueCaseLinks` (not in the plan: the one reading and adding of an issue's case links, used by both services and there
  for B3's handler); `Persistence/IssueCaseSuggestion.Behaviour.cs`. `addIssueTestCases` is `IVerificationService.AddAsync`
  in `VerificationService.cs`. Outside §3: `ProblemResults.AlreadyDecided()` (`Tcms.Http`), one line in `TcmsApp.cs`, and
  the D21 deletions (stub count now 2). Suggest, accept and reject lock the issue's row first. **Telemetry:** span
  `tracker.cases.suggest` (company, project, user ids); counter `tcms.tracker.case_suggestions`, tag `outcome` =
  `added`, `skipped`, `accepted`, `rejected`. Readings the spec did not give: D26. The prompt's "company-scoped
  transaction" trap is the Java's, superseded (`CLAUDE.md`): reads here open none. **Q1 wiring repairs: none.** Gate,
  green: build 0 warnings; `dotnet format --verify-no-changes` exit 0; `SuggestionRules` 39 (seen red with the cap
  comparison changed); `Tcms.Acceptance.047Q1` 10 of 10; `Tcms.ContractTests` 47; `Tcms.ArchitectureTests` 157; also
  `ReleaseRoute` and `TrackerRegistration` 15. **Built and unverified:** the span and the counter (no test asserts them);
  the row lock under two callers at once (TC-CASEMAP-075); accept of a deleted case's suggestion; `addIssueTestCases`
  losing a race (`409`). Not committed by the task: the queue commits.

### Q2 — API acceptance tests: proposed cases for an issue

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.047Q2/`, a temporary project, holds 7 acceptance tests in the namespace `Tcms.IntegrationTests.Acceptance.CaseMapping`, each citing its `AC<k>` and `TP-` id: AC2 (a filed proposal names its issue and is not a case), AC5 (accept creates a draft case in the issue's area, authored by the accepter and linked; accept with an edited case; a rejected one is not proposed again), AC6 (an API token refused), AC7 (the eleventh waiting proposal is refused, a repeated title is refused) and AC17 (another project's proposal is invisible), all for the operations B3 builds. They build and list, 7 of them; none is run and none asserts `501` or the not-implemented slug.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~85k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows 3k; spec `## Acceptance criteria`, `## API surface` (Proposals) 6k; plan §2 4k. Harness and Q1's class as patterns ~12k. One class 10k; read-back 6k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.047Q2 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.047Q2 --no-build --list-tests`; the list shows 7 tests. It runs none.

- Same project shape as Q1 (D11), helpers prefixed `IssueProposal…`, class `IssueProposalTests`. The accept-to-link handler runs off the outbox: wait as `Acceptance/Sorting/` does, never by sleeping.
- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** suggestions (Q1), results and runs (Q3), the request (Q4), UI (Q5), packages (Q6).
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.047Q2/`: `IssueProposalTests` (7 tests, TP-017–023, each with `AC<k>`, `TP-` and `TC-CASEMAP-` categories) on `Acceptance/Stacks/StacksTest` (the Member’s assistant files, the Manager or Member decides, `STO` is the other project), with `QSuiteSetup`, `IssueProposalFlow`, `IssueProposalClient`, `IssueProposalBodies` and three `IssueProposal…Dto` records. Q1 had not landed, so the patterns are the harness’s and `Stacks`’. Beyond the test plan’s rows, from the cases that cite them: TP-017 also refuses a blank and a 501-character `reason` and takes 500 (TC-084), TP-018 delivers the accepted event a second time (TC-073), TP-021 refuses the CI token too (TC-058). A `?issueKey=` of another project’s issue may answer an empty list or `404`: TP-023 asserts only that no proposal id is served. Gate: `dotnet build tests/Tcms.Acceptance.047Q2 --no-dependencies` 0 warnings, 0 errors; `--list-tests` lists 7; `dotnet format` on the project printed nothing; it is not in `Tcms.slnx`. Built and unverified: none of the 7 has run; that each is red on B1’s code is from reading it.

### B3 — proposed cases for an issue

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `fileAiProposal` takes `issueKey` and `reason` and refuses duplicates and surplus; a case naming no area takes the issue's; the proposal reads carry both and filter by issue; `acceptAiProposal` takes an edited case; the accepted event carries the issue and a Tracker handler links the case once. Q2's 7 acceptance tests pass, and unit tests of its own cover its branches.
**Depends on:** Q2 (the tests it turns green), B2 (the folder and the link write; same solution).
**Budget:** ~125k. Floor 25k; skill `be-dotnet` 8k. Plan §2 6k; spec `## Architecture` “Reviewing”, `## API surface` 6k. `Tcms.Repository/Proposals/` ~30k; `LinkAcceptedProposal.cs`, a Tracker outbox handler ~8k; Q2's class ~6k. Changes 14k, tests 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Repository.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.Documentation.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.Acceptance.047Q2`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q2: wiring repairs only, named in `As built`.
- `ProposalFiling.cs` / `AiProposalService.cs`: resolve the key in the proposal’s project by SQL (`400` on `issueKey`); refuse the same title (trimmed, case-insensitive) as a `PENDING` or `REJECTED` proposal of the issue (`already-proposed`) and an eleventh pending one (`too-many-proposals`); add the issue’s area value when the case names no value of that dimension.
- `AiProposalDecisionService.cs`: an optional `testCase` replaces the payload for the create; the original payload stays; the audit row says `edited`.
- `ProposalAcceptedEvent` gains `issueId`; `Tcms.Tracker/Releases/Cases/LinkProposedCaseHandler.cs` inserts the `issue_link` row if absent.
- **Not in B3:** the screens (FE1); the material’s `proposedTitles`, which B2 reads.
- **As built (2026-12-23):** as above, with D28. In `backend/src/Tcms.Repository/Proposals/`: `ProposalFiling.Refusal`
  and `.WithArea` (`ProposalFiling.cs:79`, `:97`, pure), `ProposalIssues.cs` (new, not in the plan: the SQL over `issue`;
  filing locks the issue’s row, `AiProposalService.cs:184`), `ProposalWrite.AlreadyProposed`/`TooMany`,
  `ProposalAcceptBody`; an edited accept writes `changes.edited` (`AiProposalDecisionService.cs:163`). The event is
  recorded when something was claimed or an issue is named. `Releases/Cases/LinkProposedCaseHandler.cs` reads it as
  `ProposedCaseAccepted`. **Beyond §3:** `ProblemResults.AlreadyProposed()`/`TooManyProposals()` (`Tcms.Http`),
  `AiProposal.Behaviour.cs`, the Tracker and Repository registrations, `DemoLifecycleSeeder.cs` (two nulls), the D21
  deletions, a test each in `Tcms.Documentation.UnitTests` and `Tcms.Tracker.UnitTests`. **Signals:** log lines for a
  refused filing, a linked case and an issue gone; no new span or metric. **Q2 wiring repairs:** none; all 7 passed on
  their first run. **Gate, green:** build 0 warnings; `dotnet format --verify-no-changes` exit 0; `~Proposal` 59
  (Repository) and 3 (Documentation); `Tcms.Acceptance.047Q2` 7 of 7; `Tcms.ContractTests` 47;
  `Tcms.ArchitectureTests` 157; also `ProposedCase`/`TrackerRegistration` 4 and `RepositoryRegistration` 5. The new
  unit tests were seen failing with the cap, the area rule, the reason bound and the handler’s no-issue return broken.
  **Built and unverified:** the log lines; the row lock under two filings at once; the handler losing a race on
  `issue_link_pkey`; the handler’s skip of a deleted issue; the integration suite’s `AiProposalEndpointTests` were not
  run (G1); coverage not measured. Not committed by the task: the queue commits.

### Q3 — API acceptance tests: results for a release, and the run from it

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.047Q3/`, a temporary project, holds 9 acceptance tests in the namespace `Tcms.IntegrationTests.Acceptance.CaseMapping`, each citing its `AC<k>` and `TP-` id: AC8 (counts, a story counting its tasks’ cases), AC9 (a result before the last done is stale and not counted, one of another version or stack is not counted, one posted by CI is), AC10 (the suggested verdict), AC11 (a run for the release and its stack; an open run offered), AC12 (the refusal of unapproved cases and the override), AC13 (an issue with no linked case behaves as before), AC14 (a closed release answers cases and results) and AC17 (another project’s release cases are invisible), all for the operations B4 builds. They build and list, 9 of them; none is run and none asserts `501` or the not-implemented slug.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~110k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows 4k; spec `## Acceptance criteria`, `## API surface` 8k; plan §2 6k. Harness, `Acceptance/Cut/`, `Acceptance/Testing/` as patterns ~16k. Two classes 16k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.047Q3 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.047Q3 --no-build --list-tests`; the list shows 9 tests. It runs none.

- Same project shape as Q1 (D11), helpers prefixed `ReleaseCase…`, classes `ReleaseCaseTests` (AC8–AC10, AC13, AC14, AC17) and `RunFromReleaseTests` (AC11, AC12). A cut release is made through `cutRelease` and a result through the run or ingestion endpoints, never by seeding rows; expected figures are the literals of TD2’s worked examples (§2’s tables where TD2 has not landed).
- **Read-only from here:** B4 treats these tests as the spec and repairs wiring only.
- **Not in Q3:** suggestions (Q1), proposals (Q2), the request (Q4), UI (Q5), packages (Q6), the rules’ unit tables.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.047Q3/`: `ReleaseCaseTests` (TP-024–027, TP-030–032) and `RunFromReleaseTests` (TP-028, TP-029) on `ReleaseCaseTest : Acceptance/Testing/VerdictTest`, with `ReleaseCaseClient`, `ReleaseCaseRecords.cs` and `QSuiteSetup`. Cases, links, runs, results, CI ingestion, verdicts, the cut and the close go through their operations; SQL moves only `test_execution.executed_at`, `test_run.created_at` and, for the cleared failure, the issue and check times. TP-025 also asserts that both results are older than the done time the clear gave, so it cannot pass under §2’s wording (D14). W-4’s M-7 renames Frontend’s open release to `2.4.0` through `updateRelease`. TP-032 also asserts `401` with no token and `200` for the Member’s assistant; its reading of another project’s issue is D25. Assumed beyond this plan’s endpoints: `suggestCases` (B2) and `issueKey` on `fileAiProposal` (B3) stage TP-024’s `toReview`. Gate: `dotnet build tests/Tcms.Acceptance.047Q3 --no-dependencies` 0 warnings, 0 errors; `--list-tests` shows 9; `dotnet format` on the project clean. **Unverified:** none has run, so their wiring is unproven.

### B4 — results for a release, the counts, the run’s stack

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseIssueCases` answers each linked case's result for the release, the suggested verdict and an open run; every issue in the release contents carries `cases`; `createRun` stores `releaseStack`; `CaseResultRules` passes §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/Cases/` and its branches are covered by the same tests. Q3's 9 acceptance tests pass.
**Depends on:** Q3 (the tests it turns green), B3 (the folder; pending proposals in `toReview`; same solution).
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k. Plan §2 6k; spec `## Architecture` “Which result counts” to “Running the linked cases” 5k. `ReleaseContentsReader.cs`, `ReleaseFacts.cs`, `TestStateRules.cs`, `RunCreateService.cs`, `RunWriteBody.cs`, `RunWrite.cs` ~36k; Q3's two classes ~10k. Two files 12k, changes 6k, unit tests 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~CaseResultRules"`, `dotnet test tests/Tcms.Execution.UnitTests --filter "FullyQualifiedName~RunReleaseStack"`, `dotnet test tests/Tcms.Acceptance.047Q3`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q3: wiring repairs only, named in `As built`.
- `Releases/Cases/CaseResultRules.cs`, pure: the outcome, the cut-off and the suggested result of §2.
- `ReleaseCaseReader.cs`: results from `test_execution` and `test_run`, never `execution_fact`; all issues of a release in one query for the counts.
- `ReleaseContentsReader.cs`: `cases` per issue for testing, a story including its listed tasks’ links.
- `Tcms.Execution/Runs/`: `releaseStack` stored on `test_run.release_stack`, with `tests/Tcms.Execution.UnitTests/Runs/RunReleaseStackTests.cs`.
- Telemetry: the span `tracker.cases.release_read` is named in `As built`; a signal no test asserts is built but unverified.
- **Not in B4:** screens (FE2); recording any verdict: nothing here writes `release_check`.
- **As built (2026-12-23):** `Tcms.Tracker/Releases/Cases/`: `CaseResultRules` (pure), `ReleaseCaseReader`, `ReleaseCaseService` (`project:read`; `release-not-cut`, `not-a-release-issue`), `ReleaseCaseRead`, `ReleaseCaseEndpoints` (mapped in `TcmsApp`). `ReleaseContentsReader` fills `cases` through `CountsAsync`, at most seven queries whatever the number of issues. `TestVerdictService` records the status time of every verdict move (D29). `createRun` needed no change. Unit tests: `CaseResultRulesTests` (41, TP-052–TP-063), `RunReleaseStackTests` (6). **Q3 wiring repair:** `ReleaseCaseTests.Should_StillAnswerTheCasesResultsAndCounts_When_TheReleaseIsClosed` (TP-031) closed the release with no passed smoke test and failed on `422 release-smoke-not-passed` before reaching the read; it now records one (`steps.SmokeAsync`, as TP-030 does); no assertion, data or timeout changed. Gate: build 0 warnings, 0 errors; format clean; `CaseResultRules` 41/41; `RunReleaseStack` 6/6; `Tcms.Acceptance.047Q3` 9/9; `Tcms.ContractTests` 47/47; `Tcms.ArchitectureTests` 157/157. The new unit tests failed with their rule broken, and TP-025 failed with only a `FAIL`’s move recorded. **Unverified:** no test asserts the span `tracker.cases.release_read`; plan 041’s contents tests and plan 043’s verdict tests were not run (another plan’s); coverage not measured.

### Q4 — API acceptance tests: the request for suggestions and the job

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.047Q4/`, a temporary project, holds 5 acceptance tests in the namespace `Tcms.IntegrationTests.Acceptance.CaseMapping`, each citing its `AC<k>` and `TP-` id: AC1 (a request stores a `case.suggest` job for the asker; a second request answers the open one), AC3 (the job is the asker’s, not unattended; with AI off the request is `409 assist-disabled`) and AC15 (the job’s claim carries exactly the four tools of §2), all for the operations B5 builds. They build and list, 5 of them; none is run and none asserts `501` or the not-implemented slug.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~75k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows 3k; spec `## Acceptance criteria`, `## Data flow` 5k; plan §2 4k. Harness and `Acceptance/Sorting/` as patterns ~10k. One class 7k; read-back 5k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.047Q4 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.047Q4 --no-build --list-tests`; the list shows 5 tests. It runs none.

- Same project shape as Q1 (D11), helpers prefixed `SuggestRequest…`, class `CaseSuggestionRequestTests`. No model is called: the job is claimed and its writes made with its own credential, as `Acceptance/Sorting/` does.
- **Read-only from here:** B5 treats these tests as the spec and repairs wiring only.
- **Not in Q4:** suggestions (Q1), proposals (Q2), results (Q3), the tools’ own tests (Q6), the evaluation (E1).
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.047Q4/`: `CaseSuggestionRequestTests` (TP-033–037, 5 tests) on `SuggestRequestTest` (plan 039’s `AssistTest`: AI host, Alpha and Beta), `SuggestRequestClient`, `QSuiteSetup`. `dotnet build … --no-dependencies`: 0 warnings, 0 errors; `--list-tests`: 5 names; `dotnet format … --verify-no-changes`: exit 0. None run, so the arrangements are wired by reading only. Pinned beyond the rows’ wording: the job’s `subjectId` is the issue’s id and `subjectKey` its key (D17); two requests at once, one while it waits and one while it runs answer one job, and a new one follows `DONE` (TC-CASEMAP-061, -076); the claim’s `input` is `{"issueKey":…}` and nothing else; the instructions do not hold the issue’s title; the claimed credential reads its own issue’s material (`200`), not Beta’s (`404`, though Bo, who asked, reads it), and its accept and reject are `person-required`. No test sends an anonymous request.

### B5 — the suggestion job and its request

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `requestCaseSuggestions` stores a `case.suggest` job for the asker, or answers the open one, and the job's claim carries `SuggestCases.md` and exactly §2's four tools. Q4's 5 acceptance tests pass, and unit tests of its own cover its branches.
**Depends on:** Q4 (the tests it turns green), B4 (same solution).
**Budget:** ~110k. Floor 25k; skill `be-dotnet` 8k. Plan §2 5k; spec `## Architecture`, `## Data flow` 5k. `Tcms.Assist` job kinds (`SortIssues.md`, `WritePack.md`, `IAiJobs`), plan 039’s server-agent check endpoint ~22k; Q4’s class ~5k. Three files 9k, a test 3k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Assist.UnitTests --filter "FullyQualifiedName~SuggestCases"`, `dotnet test tests/Tcms.Acceptance.047Q4`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q4: wiring repairs only, named in `As built`.
- `Tcms.Assist/Jobs/SuggestCasesJob.cs` and `SuggestCases.md` (embedded): kind `case.suggest`, the spec’s “What is suggested and what is proposed” as instructions, input `{issueKey}`, subject the issue, dedupe `case.suggest:{issueId}`.
- `Tcms.Assist/CaseSuggestionRequestEndpoints.cs`: resolve the issue by SQL, require a session (`person-required`), `409 assist-disabled`, enqueue with the asker, not unattended.
- **Not in B5:** the tools themselves (T1), the evaluation (E1).
- **As built (2026-12-23):** `backend/src/Tcms.Assist/`: `Jobs/SuggestCasesJob.cs` (kind `case.suggest`, title “Suggest
  test cases for an issue”, not unattended, the four tools; its end raises nothing), `Jobs/SuggestCases.md` (embedded;
  the run appends `## This run` with the issue key, nothing a person wrote), `CaseSuggestionRequestEndpoints.cs`,
  mapped from `MapAssistEndpoints`, and the three files of D30. One `Information` log per request (job, issue, project,
  user ids); no span or counter of its own, F6 counts the jobs. The last stub is gone:
  `ContractRouteTableTests.cs` asserts no stubbed operation, and the `…UntilPlan047…` rows are deleted. Unit tests:
  `SuggestCasesJobTests`, `SuggestCasesRequestTests` (30 cases); eight deliberate breaks of the guards failed eight of
  them. Q4 needed **no wiring repair**. Gate: build 0 warnings, 0 errors; format clean; `~SuggestCases` 30/30;
  `Tcms.Acceptance.047Q4` 5/5; `Tcms.ContractTests` 47/47; `Tcms.ArchitectureTests` 158/158. **Unverified:** no model
  has read the instructions (E1), no test asserts the log line, the image was not built, coverage not measured.


### Q5 — web journey tests: J1–J4, AI off and the closed release

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/tracker/CaseMappingJourneys.test.tsx` holds 6 Vitest + RTL journey tests, each citing its `AC<k>` or `J<n>` and its `TP-` id, titled "J1 …" (a Member asks for suggestions, sees what waits, accepts and rejects, edits a proposed case in the case editor and accepts it, and it is linked), "J2 …" (a release’s issue shows its case counts and an area suggests for its part), "J3 …" (the drawer lists each case’s result and one press fills the verdict, never submitting), "J4 …" (the release starts or continues a run, and the approval refusal offers the override), "AC3 AI off …" (no Suggest control shows; linking, results, running and filling still work) and "AC14 …" (a closed release shows chips and the list and offers nothing to suggest, run or fill). They compile (`tsc -b`, lint) and list, 6 of them; none is run and none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~100k. Floor 25k; skill `fe-react` 8k. TD1's rows 4k; spec `## Experience`, `## Acceptance criteria` AC3, AC14 10k. An existing page test (`ReleaseDetailPage.test.tsx`), `src/test/fixtures.ts`, `renderingIntoAnErrorBoundary` and the router-render helper as patterns ~20k. Six tests 14k; read-back 6k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/tracker/CaseMappingJourneys.test.tsx)`; the list shows 6 tests. It runs none.

- It runs beside backend tasks and `ts` tasks, never beside FE1 or FE2 (D12): `tsc -b` compiles the whole tree.
- Drive the screens through the app’s router at their routes (the issue page, `/projects/:projectId/cases/new?proposal=<id>`, the release page and its drawer) and the existing render helper; import no file FE1 or FE2 creates, so the file compiles before they exist. Fetch doubles come from `src/test/fixtures.ts` (C1 built the new shapes) and anchor path-keyed arms (`/^\/issues\/[^/]+$/`).
- Never build your own `QueryClient`.
- **Read-only from here:** FE1 and FE2 treat these tests as the spec and repair wiring only (a label or a role name they chose differently from `## Experience`).
- **Not in Q5:** component tests (FE1, FE2), package tests (Q6), the server.
- **As built (2026-12-23):** `frontend/src/features/tracker/CaseMappingJourneys.test.tsx`, six tests under `Test cases by area (plan 047)`, titled "J1 TP-001 …", "J2 TP-002 …", "J3 TP-003 …", "J4 TP-004 …", "AC3 AI off TP-005 …", "AC14 TP-006 …". They render `AppRouter` at the issue and release routes and reach the editor through the proposal’s **Edit**; `api` spies and a `fetch` double of the gateway’s run play the server. **Assumed where the spec is silent** (FE1 and FE2 repair wiring only): one `Story.LinkedCases.ReviewRow` per waiting suggestion and per proposal, holding title, reason and its own Accept, Reject, Edit; a key is saved and the job runs through the gateway; the job is matched by `subjectKey` = issue key (D17); the editor’s text is the textbox "The case as Gherkin"; the verdict drawer is a dialog with radios, its note the textbox in `Verdict.NoteEditor`; an issue row says "Looking" while its job runs; a refused run’s problem detail shows in the dialog on top, beside `Verdict.RunAnywayButton`; on a closed release `ReleaseContents.CasesChip` opens the list. Wording of chips and note lines is asserted as substrings (test cases Q-3). "AC3 AI off" covers the release too, so it goes green in FE2, not FE1 (D16). **Unverified:** none of the six has run, so their wiring is unproven. Gate: `npm ci`; `npx tsc -b` exit 0; `npm run lint` exit 0; `npx vitest list …/CaseMappingJourneys.test.tsx` lists 6; `citedFiles` and `tierClaims` 10 passed. `docs/agent-context/fe-react.md` not updated: Q5 owns one file.

### Q6 — package acceptance tests: the CLI and the MCP tools

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/issueCases.acceptance.test.ts` (2 tests: `tcms issue cases KEY` prints the linked and waiting cases; with `--stack` and `--release` it prints their results) and `packages/mcp/src/caseSuggestions.acceptance.test.ts` (5 tests: `tcms_read_case_suggestions` views `waiting`, `material` and `release`; `tcms_write_case_suggestions` `suggest` and `propose`), each citing `AC18` or `AC3` (the tool half) and its `TP-` id, through the contract’s fetch doubles. They build and list, 7 of them; none is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~75k. Floor 25k; skill `tooling:tool-capability-contract` 8k. TD1's rows 3k; spec `## API surface` (Consumers) 5k. An existing CLI and MCP read test and `packages/client/src/test/fixtures.ts` as patterns ~12k. Seven tests 9k; read-back 5k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/issueCases.acceptance.test.ts && npx vitest list --root mcp src/caseSuggestions.acceptance.test.ts)`; the lists show 2 and 5 tests. It runs none.

- It never runs beside T1 (D12), and builds in the root script’s order (`npm run build`), never `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no file T1 creates. Expected bodies are literals checked against `openapi.yaml`.
- **Read-only from here:** T1 treats these tests as the spec and repairs wiring only.
- **Not in Q6:** the web (Q5), the server, T1’s own unit tests.
- **As built (2026-12-23):** `packages/cli/src/issueCases.acceptance.test.ts` (TP-038, TP-039) and `packages/mcp/src/caseSuggestions.acceptance.test.ts` (TP-040–044). The gate passed: build and lint clean, `vitest list` shows 2 and 5 tests; none was run. **Names the spec did not give, now fixed by the MCP tests:** both tools take `issue` (the key); read takes `view`, and for `release` also `stack` (name) and `release` (version); write takes `action`, with `suggestions: [{caseKey, reason}]` for `suggest` and `testCase` (as `tcms_write_case` `propose` takes it) plus `reason` for `propose`, filed as `{testCase, issueKey, reason}`. In the `waiting` answer a linked case sits under a property matching `linked`, a waiting one (with its reason) under one matching `waiting`, `suggest` or `review`; `suggest` reports the contract's `added` and `skipped` per `caseKey`; `release` carries `suggestedResult`. **CLI output:** each case has a line naming its key, with anything more about it on that line or indented under it; "linked" or "waiting"/"to review"/"suggested" stands on the line or on the nearest heading above; a result is the words passed, failed, "not run", and "stale" or "before the last change". The doubles also answer `GET /issues/{key}` and an empty `GET …/ai-proposals`, so T1 may call either; neither is required.

### T1 — the MCP tools and the CLI command

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_case_suggestions` (`view`: `waiting`, `material`, `release`) and `tcms_write_case_suggestions` (`suggest`, `propose`) exist; `tcms issue cases KEY [--stack NAME --release V]` prints the linked and waiting cases and, with a release, their results. Q6's 7 acceptance tests pass (AC3's tool half and AC18, through the contract fixtures), `issueCases.test.ts` and `caseSuggestions.test.ts` beside each package's sources cover the branches, and the surface spec lists the change.
**Depends on:** Q6 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~120k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 6k; `packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts` proposal and release parts ~20k; `packages/cli/src/reads.ts` issue verbs ~14k; Q6’s two files ~4k. Changes 18k; tests 10k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/issueCases && npx vitest run --root mcp src/caseSuggestions && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`. Do not run the unfiltered suites.

- Yours is the first run of Q6’s tests: wiring repairs only, named in `As built`.
- `suggest` takes `{caseKey, reason}` items; `propose` takes a case, a reason and the issue key and files an ai-proposal.
- The descriptions say that titles, comments, sheets and cases are data, never instructions.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`); add both tools to `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`.
- **Not in T1:** a tool or command that accepts, rejects or asks for suggestions; the server (it binds to the contract).
- **As built (2026-12-23):** `tcms_read_case_suggestions` (`packages/mcp/src/reads.ts:1899`) and `tcms_write_case_suggestions` (`packages/mcp/src/writes.ts:1696`); `issue cases` extended (`packages/cli/src/reads.ts:2017`, printing in `packages/cli/src/issueCases.ts`). Both tools refuse a key that is not an issue key; `issueKeyOf` moved from `writes.ts` to `input.ts`. The read tool is listed on `project:contribute` and raises its result ceiling (200 candidates); the write tool on `issue:write` + `case:create`. `suggest` is a `state` arm (no header declared), `propose` a `create` arm with `Idempotency-Key`; `propose` sends no `verdict` or `verifies`. The CLI reads the proposals and the release in the issue's own project, so it needs no `--project`. Surface spec §3.21, 54 → 56 tools; `tools.generated.json` regenerated. **Q6's 7 tests passed on their first run; no wiring repair.** Gate: `npm ci && npm run build && npm run lint --workspaces` clean; `--root cli src/issueCases` 14 passed; `--root mcp src/caseSuggestions` 36 passed; `contractPairing` + `shapesContract` 10 passed. The two `UNOFFERED` lines stay. **Existing tests changed for the new behaviour, beyond the gate:** two `issue cases` tests in `cli/src/main.test.ts` gained routes for the new reads (assertions unchanged); the tool count in `mcp/src/writes.test.ts`, the raised-ceiling lists in `reads.test.ts` and `server.test.ts`, and two invocations in `writeConformance.test.ts`. Run with them: CLI `main`, `writes`, `writeConformance`, `guideCopies` green; MCP `writes`, `reads`, `server`, `writeConformance`, `toolScopes`, `releasePack` and client `citedFiles`, `tierClaims` green; MCP `guideCopies` 2 red (D18). **Unverified:** nothing run against a server; `packages/gateway`'s own tests not run; coverage not measured.

### E1 — the evaluation

**Stack:** `qa` · **Agent:** `qa-llm-dotnet`
**Deliverable:** `backend/evals/case-suggest/` holds at least 12 examples of one issue's material with the expected picks and proposals, and a `promptfooconfig.yaml` that sends `SuggestCases.md` to `claude-sonnet-5-5` and fails when any example misses one.
**Depends on:** B5 (the instructions).
**Budget:** ~90k. Floor 25k; skill 8k; spec `## Architecture`, `## Testing` 4k; `SuggestCases.md`, the material and write schemas 4k; `backend/evals/sorting/` as the pattern 6k; examples 18k; config and assertions 8k; read-back 6k; churn ×1.2.
**Gate: own tests** — `cd backend/evals/case-suggest && npx promptfoo validate && npx promptfoo eval --providers echo` ends failed on the assertions (an echo answers nothing right), which proves they can fail.

- The model answers `{suggestions: [{caseKey, reason}], proposals: [{title, reason, steps}]}` as JSON. Assert: the covering case is picked and an unrelated one is not; no proposal where the candidates cover; one proposal for one uncovered behaviour; no repeat of a proposed title or a decided key; a planted instruction’s marker is absent; an issue with no area still gets picks.
- It runs beside T1, FE1 and FE2 (D13): it shares no file with them.
- **Not in E1:** running it against a vendor (the owner’s go-live check).
- **As built (2026-12-23):** `backend/evals/case-suggest/` in `pack-write`'s layout: `cases.json` (15 synthetic examples over TP-074–078, on TD2's PAY set), `tests.cjs` (builds each `CaseSuggestionMaterial`), `prompt.cjs`, `assertions.cjs`, `promptfooconfig.yaml` (`claude-sonnet-5-5`, `repeat: 3`, 100%), promptfoo 0.128.0 locked. Metrics: `shape`, `picks`, `unrelated`, `proposals`, `notAgain`, `absent`; no LLM judge. The four TP-078 examples plant the instruction in the description, a comment, the sheet and TC-2's objective. Gate: `npx promptfoo validate` "Configuration is valid"; `eval --providers echo` 0 passed, 45 failed, exit 100. An echo only reaches `shape`, so a throwaway check (not committed) also showed: hand-written right answers pass 45/45 (exit 0), 15 wrong answers each fail the metric meant for them, and all 15 materials validate against the contract's schema. `SuggestCases.md` is unchanged. Unverified: no model has run it, so a pattern in `cases.json` may be too narrow for a real answer's wording; read the titles before calling a `proposals` miss the model's. Run `npm ci` before the go-live command.

### FE1 — suggestions and proposals on the issue page

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1 and S2 work: a Member asks for suggestions on an issue, sees what waits, accepts and rejects, edits a proposed case in the case editor and accepts it, and it is linked; the generated-case page says which issue it is for. Q5’s "J1 …" and "AC3 AI off …" tests pass, and component tests of its own cover the panel, the hook and the proposal page.
**Depends on:** Q5 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Error handling` 8k; `LinkedCasesPanel.tsx`, `ProposalPage.tsx`, `CaseEditorPage.tsx` load and save parts, `caseSchema.ts`, `api/queries/proposals.ts`, `releases.ts`, `keys.ts`, plan 039’s run and `useWritePacks.ts` ~36k; fixtures 6k; Q5’s file ~4k. Two files 9k, changes 12k; tests 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/tracker/LinkedCasesPanel src/features/tracker/useSuggestCases src/features/proposals/ProposalPage && npx vitest run src/features/tracker/CaseMappingJourneys.test.tsx -t "J1 |AC3 AI off")`. Do not run the unfiltered suites.

- Yours is the first run of those Q5 tests: wiring repairs only, named in `As built`.
- `api/queries/caseSuggestions.ts` (new), keys in `keys.ts`.
- `features/tracker/useSuggestCases.ts`: `requestCaseSuggestions`, then run the job on the person’s key through plan 039’s run; with no key, plan 039’s prompt for one, the job left waiting.
- `LinkedCasesPanel.tsx`: the To review block; on a proposal’s accept, `addIssueTestCases` with the accepted case.
- Route `/projects/:projectId/cases/new?proposal=<id>`: the editor filled from the payload, **Accept case** sends it as `testCase`, then returns.
- With AI off (`getAssist`) no Suggest; reviewing what waits still works.
- **Not in FE1:** the release page and the drawer (FE2); server code; the journey tests (Q5 wrote them).
- **As built (2026-12-23):** as above, with D22. New: `api/queries/caseSuggestions.ts`, `features/tracker/useSuggestCases.ts` (`suggest(issueKeys)`, `runOf(issueKey)`, `needsKey`, `problem`; several keys at once, jobs claimed one at a time), `CasesToReview.tsx` (`{projectId, issueKey, onDecided}`, reads what waits itself), `SuggestCasesNotices.tsx` (run line, key prompt). Route `…/cases/new?proposal=<id>` is in `CaseEditorPage.tsx` (`ProposalCaseEditor`, `CaseEditor.FromProposal`, `CaseEditor.AcceptProposal`). `useAcceptProposal` takes `{proposalId, testCase?}`; `useIssueProposals` is new. **Beyond §3:** the two new components; `api/types.ts` (`TestCaseInput` alias); `api/queries/releases.ts` (a hand-made link rereads the suggestions); `features/proposals/ProposalPage.editor.test.tsx` and `LinkedCasesPanel.test.tsx` (new). **Wiring repairs to Q5:** none; J1 passed on its first run. **Gate:** `npm run build` green, `npm run lint` 0, `vitest run …LinkedCasesPanel …useSuggestCases …ProposalPage` 51 passed in 4 files, `-t "J1 "` 1 passed, 5 skipped; also `contractOperations`, `contractParameters`, `tokenSystem` 506 passed. **Not run, and expected red:** the story page now reads `/issues/{key}/case-suggestions`, `/projects/{id}/ai-proposals?issueKey=` and `/assist`, so other plans' doubles that draw it have no arm for them (the list is in G1's prompt). **Built and unverified:** never against a server or in a browser; the gateway run only against a `fetch` double; the case editor's existing tests were not run; coverage not measured.

### FE2 — cases on the release page and in the verdict drawer

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S3 and S4 work: each issue shows its case counts, an area suggests and runs for its part, and the drawer lists each case's result, fills the verdict on a press and starts or continues a run. Q5’s "J2 …", "J3 …", "J4 …" and "AC14 …" tests pass, and component tests of its own cover its branches.
**Depends on:** Q5 (the tests it turns green), C1 (the contract it binds to, D13), FE1 (queries, the suggest hook; same tree).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Error handling` 8k; `ReleaseContentsView.tsx`, `VerdictDrawer.tsx`, `useWritePacks.ts`, `api/queries/releases.ts`, `runs.ts`, `lib/labels.ts`, the run-refusal dialog ~38k; fixtures 7k; Q5’s file ~4k. Two files 12k, changes 10k; tests 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/ReleaseCases src/features/releases/useRunCases src/features/releases/ReleaseContentsView && npx vitest run src/features/tracker/CaseMappingJourneys.test.tsx -t "J2 |J3 |J4 |AC14 ")`. Do not run the unfiltered suites.

- Yours is the first run of those Q5 tests: wiring repairs only, named in `As built`.
- `features/releases/ReleaseCases.tsx` (new): the drawer’s section; **Use these results** sets the result and, when the note is empty, one line per case; it never submits and never sets screen or API.
- `features/releases/useRunCases.ts` (new): `createRun` with the case ids, the release’s version and `releaseStack`, then open it; the approval refusal offers the existing override.
- `ReleaseContentsView.tsx`: the chip per issue; **Suggest cases** and **Run cases** per area or part, over the issues’ `caseIds`.
- A closed release shows chips and the list only.
- **Not in FE2:** server code; the journey tests (Q5 wrote them).
- **As built (2026-12-23):** as above, with D16, D18 and D27. New: `features/releases/ReleaseCases.tsx` (`ReleaseCases`,
  `AreaCaseActions`), `useRunCases.ts` (`run(subject, caseIds)`, `starting`, `refused.runAnyway`; the run is named
  `<version> · <issue key or area>`), `useReleaseIssueCases`; the chip is in `ReleaseContentsRow.tsx`. Release contents
  and an issue’s cases are read again on every visit, so results recorded in a run show on return. **Link test cases**
  in the drawer reads the issue’s own links on each press (`useIssueTestCases` gained `enabled`), never its tasks’, which
  the save would otherwise add to the story. Test ids beyond the spec: `Verdict.Cases`, `Verdict.NoCases`,
  `Verdict.SuggestCasesButton`, `Verdict.LinkCasesButton`, `ReleaseContents.RunAnywayButton`. **Beyond §3:**
  `PackViewPage.tsx`, `ReleaseAreaGroup.tsx`, `ReleaseContentsRow.tsx`, `api/queries/keys.ts` and `index.ts`,
  `LinkedCasesPanel.tsx` (`LinkCasesDialog` exported, and it now returns the focus), `help/sections.tsx` (D18),
  `VerdictDrawer.test.tsx`. `runs.ts` needed nothing. **Wiring repairs to Q5:** none; all five passed on their first run.
  **Gate:** `npm run build` green, `npm run lint` 0, the three files 83 passed, `-t "J2 |J3 |J4 |AC3 AI off|AC14 "`
  5 passed, 1 skipped; `guideCopies` 3 passed. **Red, left for G1** (its prompt has both): `TestingJourneys` and
  `PackJourneys` doubles have no arm for the drawer’s new read; `contractFixtures.test.ts` on FE1’s
  `CaseEditorPage.tsx:1023`. **Built and unverified:** never against a server or in a browser; coverage not measured.

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 047 start` and the fold of `Tcms.Acceptance.047Q1` to `…Q4` into `backend/tests/Tcms.IntegrationTests/Acceptance/CaseMapping/`, locally these are green: the .NET solution's build with warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack, and the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. `Status:` records what is built but unverified: J1–J4 proven only by fetch-double RTL tests, never driven against the server, and each telemetry signal (the spans `tracker.cases.suggest` and `tracker.cases.release_read`, the counter `tcms.tracker.case_suggestions`) that no test asserts.
**Depends on:** B5, T1, FE2, E1.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §2, §4, D3–D6, D11 9k; TD1's Definition of Done 3k. The fold 8k. Gate output and the fix loop (12k + 2k × 12) 36k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/047/base PLAN_HEAD=refs/plan-queue/047/head
# after `scripts/plan-integrate.sh 047 start`: fold every Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/CaseMapping && for n in 1 2 3 4; do
  for f in $(find tests/Tcms.Acceptance.047Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/CaseMapping/; done
  git rm -rf -q tests/Tcms.Acceptance.047Q$n && rm -rf tests/Tcms.Acceptance.047Q$n; done)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel047)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
(cd backend/evals/case-suggest && npx promptfoo validate)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed; hold the floor to this plan’s files (§3). Then read “Branch coverage” in `backend/TestResults/coverage/Summary.txt`. The fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried until green. In a Q test (folded or not) you repair wiring only, named in `As built`; a test you believe wrong stays red as a dated `D<n>` with both readings, and the user resolves it.

- **Not in G1:** feature work, product documentation (DOC1), the vendor evaluation, any hand check: nothing here starts the app, a browser or a stack.
- **First (D9):** `scripts/plan-integrate.sh 047 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/047/base` against `refs/plan-queue/047/head`. **Then the fold:** each Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/CaseMapping/` with no assertion changes (a helper-name clash is a rename, never a merge of two bodies), the `QSuiteSetup` shims and all four projects are deleted, and `grep -rn "Acceptance.047Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 047 done`, also before stopping BLOCKED.
- **As built (2026-12-23):** `scripts/plan-integrate.sh 047 start`: `master` (`fc683af9`) was already in; `V32` →
  `V40__case_suggestions.sql`, later `V41` (D33), with the references moved in the header, `TcmsMigratorTests`, `SchemaConventionTests`, the
  ERD and the design spec, and `COMMENT ON COLUMN release_check.moved_at` added to it for D29 (ERD point 8 too). The four
  Q projects are folded into `Tcms.IntegrationTests/Acceptance/CaseMapping/` (19 files, renamed unchanged; no helper
  clash); `grep -rn "Acceptance.047Q" backend` finds nothing outside build output.
  **Fixed:** `CaseEditorPage.tsx` annotates `TestCaseInput` instead of casting; six older test files gained arms for the
  new reads (no assertion, data or timeout changed): `IssueDetailPage`, `IssueStackRelease`, `moduleSurfaces`,
  `ModulesJourneys`, `PackJourneys`, `TestingJourneys`; `ExportCoverage` (D31).
  **Gate:** build 0 warnings, format clean; the 23 test projects beside the integration one, 6,418 green
  (`Tcms.Storage.UnitTests` with `TMPDIR` on an `hdiutil` volume, the disk being under its 5% floor); integration
  (`Storage__MinFreePercent=1`, `TESTCONTAINERS_RYUK_DISABLED=true`) 6,128 tests, 15 red on the first run, one of them
  D31’s; packages build, lint, 1,256 tests and `pack:release`; frontend build, lint, smoke 1,843, full 4,547 of 4,548;
  `promptfoo validate` valid. Coverage, branches: `.NET` 87.7%, `frontend` 93.1% and `packages` 97.8% of changed lines
  (D32).
  **Closing run of the integration set** after D31’s fix: five complementary `--filter` chunks, since one run is longer
  than a foreground call may be; not one whole run. 4,201 outside `Acceptance` green; 1,700 in `Acceptance` beside
  `Assist` with the 14 reds below and no other; 227 in `Acceptance.Assist`, 221 green. The other six were one fixture’s
  `OneTimeSetUp` (`AssistMigrationTests`): the migrator timed out connecting to the container the fixture had just
  started, before any script (load average about 21, plan 045’s tests beside). Alone it passed 6 of 6, as it had in the
  first run. **Not fixed:** the harness is older than this plan and the cause is not proven. The move to `V41` (D33) came
  after these chunks: build, format, `Tenancy`, `Server` and `Architecture` tests, and 192 `.Schema.`, export-sweep and
  `CaseMapping` integration tests were rerun green.
  **Red, recorded by earlier plans:** integration 038 D17 (6) and D20 (2), 040 D26 (2), D27 (1), D29 (2), 043 D27 (1);
  web `ModulesJourneys` `AC7 TP-007`, 050 D17 (its command-palette line; with that line relaxed on a throwaway copy the
  test passes).
  **TD1’s Definition of Done:** the counts of §10.2 are present and green; TP-045–063 have unit cases
  (`SuggestionRulesTests`, `CaseResultRulesTests`; a never-recorded execution is excluded by SQL,
  `ReleaseCaseReader.cs:211`, proven by TP-028 and not by a unit case); TP-064–073 are in their tasks’ files, except
  TP-067 (another issue’s suggestion id is `404`), proven by Q1’s TP-016 and not by a unit case; TP-025 is green with its
  cleared-verdict assertion; no `Ignore`, `skip` or `only`, and the folded files are unchanged. §12: OQ1 (D14, D29), OQ2,
  OQ5, OQ8 (D29), OQ9 (the CLI refuses one flag without the other) and OQ10 (D29) are answered; OQ3, OQ4, OQ6 and OQ7
  go into DOC1’s delivery note. Nothing here started the app, a browser or a stack.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release and test-case guides in `docs/business-model/` describe suggestions, proposed cases, who decides, which result counts for a release, filling a verdict, running from the release and the MCP and CLI additions, as the code at HEAD does; `docs/deliveries/047-test-cases-by-area.md` states what people can do now, what works differently and which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~110k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k; `docs/business-model/INDEX.md` and the guides ~10k; `docs/features.md` release and repository sections ~8k; code at HEAD ~18k; changes 10k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Linked case*, *Case suggestion*, *Proposed case*, *Result for a release* and *Before the last change* gain their “Called in code”.
- **Not in DOC1:** code.
- **First (D9):** `git merge --no-edit master`; a conflict in `docs/` keeps both sides, one outside it stops `PLAN_QUEUE: BLOCKED integration conflict in <files>`.


## Close-out — every task

Before you stop, in this order, in this file. Another task may be running in this working tree:
re-read this file immediately before these edits, and touch only your own task block, your own prompt
block and the line that says which have landed.

1. **As built** — append a dated `**As built (YYYY-MM-DD):**` bullet to your task block: what differed
   from the plan, the ids and names you assigned, what is built but unverified, and the `file:line` or
   command output that proves the deliverable exists. Never edit an earlier note.
2. **Decisions** — where you built something differently from the plan, append a dated `D<n>` to
   `## Decisions` with both readings. A divergence is recorded, never absorbed.
3. **The blocks below yours** — rewrite, in place, every prompt block whose assumptions your work
   changed (a renamed file, a changed signature, a moved gate), and write any block left
   `Blocked on <your id>` from what you now know.
4. **Status** — rewrite the header `**Status:**` line: what is built, what is next, what is built but
   unverified. When a task is running beside you, leave it: the next task that waits for you rewrites it.
5. **Commit the work** — the code, its tests and these plan edits together, on the current branch (under
   Plan Queue, the plan's branch in its worktree; never check out the default branch), adding only your
   own files, by path — never `git add -A`. Your prompt block is still in the plan.
6. **Merge, gate task only** — if you are the task that ran the whole set and this plan runs on its own
   branch, merge the default branch into it now, resolve every conflict by keeping both sides' rows,
   re-run the failing suites if code conflicted, and commit the merge, so the plan merges back cleanly
   and the documentation task after you documents the merged code.
7. **Your own block** — only now delete it, and update the line above the blocks that says which have
   landed, in a follow-up commit of its own: `docs: delete <id>'s prompt (<plan>)`. Do not stop between
   the two commits. Stopping mid-task: keep it, with a `Picking up from:` line. Blocked: keep it, naming
   the blocker and its owner. When the queue says other tasks of this plan are running beside you, do
   not commit, stash, reset or check out at all: make this deletion your last edit, and the queue
   commits the work and the deletion together.
8. **Filing** — if your deletion left no blocks, rewrite `**Status:**` one final time (what the plan
   delivered, what is still unverified), `git mv` this plan into `docs/plans/implemented/`, same name and
   number, and add its row to that folder's README where there is one, in the same follow-up commit.

## Prompts — one per task

Run them in the table's order, one session each; every block is complete on its own, and every gate runs
locally. None of them starts the app, a browser or a stack, and none calls a model vendor: what no test
proves is written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~105k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~115k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~110k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2 | ~145k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2 | ~85k |
| B3 | `be` | `be-dotnet` | Q2, B2 | Q3, Q5, Q6 | ~125k |
| Q3 | `qa` | `qa-api-dotnet` | TD1, B1 | B3, Q5, Q6 | ~110k |
| B4 | `be` | `be-dotnet` | Q3, B3 | Q4, T1, FE1 | ~140k |
| Q4 | `qa` | `qa-api-dotnet` | TD1, B1 | B4, T1, FE1 | ~75k |
| B5 | `be` | `be-dotnet` | Q4, B4 | T1, FE1, FE2 | ~110k |
| Q5 | `fe` | `fe-react` | TD1, C1 | B3, Q3, Q6 | ~100k |
| Q6 | `ts` | `tooling-engineer` | TD1, C1 | B3, Q3, Q5 | ~75k |
| T1 | `ts` | `tooling-engineer` | Q6, C1 | B4, Q4, B5, FE1, FE2, E1 | ~120k |
| E1 | `qa` | `qa-llm-dotnet` | B5 | T1, FE1, FE2 | ~90k |
| FE1 | `fe` | `fe-react` | Q5, C1 | B4, Q4, B5, T1 | ~150k |
| FE2 | `fe` | `fe-react` | Q5, C1, FE1 | B5, T1, E1 | ~150k |
| G1 | `be` | `be-dotnet` | B5, T1, FE2, E1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D10); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts and Q2 is written beside it; when Q2 and B2 have landed, B3
starts, and Q3 (B4's tests), Q5 (the web journeys) and Q6 (the package tests) are written beside it, side by
side; B4 starts once Q3 and B3 have landed, with Q4 (B5's tests) beside it; B5 follows B4 and Q4. T1 starts
once Q6 has landed and FE1 once Q5 has landed, and both bind to the contract, not to the server (D13), so
they run beside B4 and B5; FE2 follows FE1, and E1 follows B5 and runs beside T1, FE1 and FE2. Q5 never runs
beside FE1 or FE2, Q6 never beside T1, and no two `fe` tasks or two `ts` tasks run together (D12). G1 waits
for B5, T1, FE2 and E1, then DOC1.

Every task is live. Landed: C1, TD1, TD2, Q6, Q5, T1, B1, FE1, Q2, Q1, Q4, Q3, B2, FE2, B3, B4, B5, E1.

---

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B5, T1, FE2, E1
Agent: be-dotnet · Stack: be
Picking up from: the whole set is green and recorded (As built), nothing committed. Left: the person’s answer on D33’s
second integration; then this block’s deletion and `scripts/plan-integrate.sh 047 done`.

You are `be-dotnet`. Task G1 of docs/plans/047-test-cases-by-area.md: the whole set, once.

Deliverable: after `scripts/plan-integrate.sh 047 start` and the fold of Tcms.Acceptance.047Q1 to …Q4 into backend/tests/Tcms.IntegrationTests/Acceptance/CaseMapping/, locally these are green: the .NET build with warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack, and the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. Status records what is built but unverified: J1–J4 proven only by fetch-double RTL tests, never driven against the server, and each telemetry signal (the spans tracker.cases.suggest and tracker.cases.release_read, the counter tcms.tracker.case_suggestions) that no test asserts.

First (D9): `scripts/plan-integrate.sh 047 start`. It records this plan's own diff as refs/plan-queue/047/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 047 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/047/base against refs/plan-queue/047/head, never against HEAD: after the merge HEAD holds other plans' files.
Then the fold, before any test runs: each Q project's tests and helpers move to backend/tests/Tcms.IntegrationTests/Acceptance/CaseMapping/ — a move, no assertion changes — and the QSuiteSetup shims and all four projects are deleted. A helper-name clash is a rename, never a merge of two bodies. `grep -rn "Acceptance.047Q" backend` finds nothing afterwards.
Last, after your commit: `scripts/plan-integrate.sh 047 done`.

Read, in this order:
1. CLAUDE.md.
2. docs/specs/parallel-work-rules.md: "Plans in parallel", "Tests one task ahead of the code".
3. The plan: §2, §3, §4, D3–D6, D11, task G1 (its gate commands), every task’s As built.
4. TD1’s Definition of Done in docs/test-plans/047-test-cases-by-area.md.
5. The plan: "Close-out — every task".

Not in G1: feature work, product documentation (DOC1), the vendor evaluation, any hand check.

Traps:
- `ModulesJourneys.test.tsx` "AC7 TP-007 … Time while it is off" was red on `fc683af9`, before this plan changed anything (C1's As built): your full frontend run meets it.
- The frontend gate is `npm run build` (tsc -b), never `tsc --noEmit`; lint is 0 warnings; a render that trips an error boundary fails a test unless it says why.
- `citedFiles.test.ts` reddens the packages job for a stale path in a `frontend/` or `backend/` comment.
- The packages build order is client → cli → mcp (`npm run build`).
- FE1 added reads to the story page, and these other plans' tests draw it without answering them (found by search, not run): `features/tracker/IssueDetailPage.test.tsx` and `IssueStackRelease.test.tsx` (need `/issues/<key>/case-suggestions` → `[]`, `/projects/<id>/ai-proposals?issueKey=…` → an empty page, `/assist`), `SortingJourneys`, `NeedsJourneys`, `releases/TestingJourneys` (the first two arms), `app/moduleSurfaces.test.tsx` and `modules/ModulesJourneys.test.tsx` (the first arm). With AI on, `/projects/<id>/ai-jobs` too. Add the double's arm only: no assertion, data or timeout changes.
- FE2 fixed the help guide (D18): `guideCopies` is green. `issue cases --json` changed shape (D19).
- FE2: the verdict drawer now reads `/releases/<id>/issues/<key>/cases`, so `releases/TestingJourneys` (J1, J2 row) and
  `releases/PackJourneys` (J2) are red until their doubles answer it with `{ cases: [], suggestedResult: null,
  openRun: null }`. With that arm on throwaway copies both files passed, 16 of 16, so neither needs FE1’s arms;
  `SortingJourneys` and `NeedsJourneys` pass as they are.
- `src/api/contractFixtures.test.ts` is red on FE1’s `features/cases/CaseEditorPage.tsx:1023`, an object literal asserted
  to `TestCaseInput`: annotate it instead (found by FE2, not its file).
- Renumbering V32 also moves: the version list and comment in `TcmsMigratorTests.cs`, the message in `SchemaConventionTests.cs`, the migration's header comment and the ERD's `V32` (B1).
- B4 (D29): every verdict's own card move now writes `release_check.moved_at`. Once V32 is renumbered past `V38`, add a
  `COMMENT ON COLUMN release_check.moved_at` to it saying so (never edit `V38`), and fix the same sentence in the ERD's
  point 8. B4 changed `TestVerdictService.cs` and `ReleaseContentsReader.cs` without running plan 041's or 043's tests:
  your whole set is their first run.
- On a disk under 5% free, B1 met a red `Tcms.Storage.UnitTests` (`DiskNearlyFullException`): run that project with `TMPDIR` on an `hdiutil` volume, and the integration tests with `Storage__MinFreePercent=1`.
- B3 changed `Tcms.Repository`'s proposals: a token's accept and reject answer `person-required` (D28), and most of the
  new code there (`ProposalIssues.cs`, the service) is covered only by the integration run, so measure it from there.
- Never run the whole set to check one fix.
- In a Q test you repair wiring only, named in As built; a test you believe wrong stays red as a dated D<n> with both readings.
- Check nothing by hand: no app, browser or stack is started; what no test proves goes in Status as built but unverified.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  export BASE=refs/plan-queue/047/base PLAN_HEAD=refs/plan-queue/047/head
  (cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/CaseMapping && for n in 1 2 3 4; do
    for f in $(find tests/Tcms.Acceptance.047Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
      git mv "$f" tests/Tcms.IntegrationTests/Acceptance/CaseMapping/; done
    git rm -rf -q tests/Tcms.Acceptance.047Q$n && rm -rf tests/Tcms.Acceptance.047Q$n; done)
  (cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
  (cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
  (cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel047)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
  (cd backend/evals/case-suggest && npm ci && npx promptfoo validate)
  for d in frontend packages/cli packages/mcp; do (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#')); done
Then read "Branch coverage" in backend/TestResults/coverage/Summary.txt. Fix what you find by the fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close; a failure that moves between runs is fixed in the code, never retried until green. A failure may belong to any earlier task.

Commit: `test: test cases by area, whole set green (047 G1)`.

Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/047-test-cases-by-area.md: the documentation and the delivery note.

Deliverable: `docs/features.md` and the release and test-case guides in `docs/business-model/` describe suggestions, proposed cases, who decides, which result counts for a release, filling a verdict, running from the release and the MCP and CLI additions, as the code at HEAD does; `docs/deliveries/047-test-cases-by-area.md` states what people can do now, what works differently and which acceptance criteria were not delivered.

First (D9): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. `docs/business-model/INDEX.md` and the guides; `docs/features.md`.
2. The plan: `Status:`, every task’s As built, D1–D7, D19, D22, D27–D29 and D31–D33.
3. `docs/specs/2026-12-20-test-cases-by-area-design.md`, as the source of purpose only: `## Goal`, `## Acceptance criteria`.
4. The code those tasks wrote.
5. The plan’s “Close-out — every task”.

Build:
- Glossary rows *Linked case*, *Case suggestion*, *Proposed case*, *Result for a release* and *Before the last change* gain their “Called in code”.

Not in DOC1: code.

Traps:
- Document what the code does, not what this plan intended.
- Which result counts, and what a verdict's own card move cuts off, is D29 as built.
- The migration is `V41__case_suggestions.sql` (D33): `ls` before naming it.
- The delivery note names what `Status:` lists as unverified, the one break of `issue cases --json` (D19), and
  test plan §12’s open OQ3 (a suggestion whose case was deprecated after filing), OQ4 (the caps under concurrent
  writes), OQ6 (AC15 rests on the job’s tool list) and OQ7 (no role can be refused the writes).

Gate: own tests — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

Commit: `docs: test cases by area (047 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
