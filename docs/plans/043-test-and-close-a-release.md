# 043 — Test and close a cut release — plan (2026-12-20)

**Goal:** A tester records passed, failed or not tested on each issue of a cut release, with a note,
evidence and what was checked; a failure sends the issue back to Working; the release is marked in
production, smoke tested and closed, and closing carries what still fails to the next release. Spec:
`docs/specs/2026-12-20-test-and-close-a-release-design.md` (system plan 024, F10).

**Status:** C1, B1, TD1, TD2, Q1–Q5, T1, FE1, FE2 and B2 have landed (2026-12-22): verdicts, their files, must-test and Start testing work in the API, and Q1's 25 acceptance tests pass. Next: B3, then B4, G1, DOC1. Not built: testing on the other reads (counts, area states, the issue's verdicts, the card and agent marks), in production, the smoke test and closing. Built but unverified: Q2's and Q3's acceptance tests have not run; the web app, the CLI and the MCP server have met fetch doubles only, never the server; no test asserts the span `tracker.release.check` or the counter `tcms.tracker.releases.checks`; earlier plans' attachment, issue-write and release-area tests in `Tcms.IntegrationTests` have not run since B2 changed those paths. **Runs after plan 042** (D8), which has landed.

**Runs after:** 042

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC23. The API criteria are tests in the
temporary projects `Tcms.Acceptance.043Q1`, `…Q2` and `…Q3` (G1 folds them into `Tcms.IntegrationTests`),
AC21's CLI and MCP half is package tests (Q5), and the page's criteria AC8–AC11 and AC20 and the journeys
J1–J4 are Vitest + RTL journey tests written once, in Q4 (D12). There is no browser e2e suite, and no task
drives a journey by hand (D3, D11).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–042 were not on it: rows
that name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A cut release with a tester's page | Plan 041: `release.status` `CUT`, `release_area`, `getReleaseContents`, `ReleaseContentsView.tsx` | Verdicts, states, steps | C1, B1, B3, FE1 |
| A verdict or a smoke test a person recorded | — (`VerificationService` links test cases; `ReadinessService` computes readiness: `backend/src/Tcms.Tracker/Releases/`) | `release_check` and its operations | B1, B2, B4 |
| Evidence on it | `attachment` owners and the draft claim: `backend/src/Tcms.Storage/AttachmentOwner.cs`, `backend/src/Tcms.Tracker/Attachments/IssueFiles.cs:77` | Owner `RELEASE_CHECK`, serving and removing | B1, B2 |
| Moving a failed issue back | `ITransitionService` (`backend/src/Tcms.Tracker/ITransitionService.cs`); plan 037 status roles and release effect | Fail → Working, pass → Done, undo | B2 |
| Telling a person from a token | `ITokenContext.Token` (`backend/src/Tcms.Tenancy/ITokenContext.cs:8`) | Refusals on person-only writes | B2, B4 |
| Production, smoke test, closing | `CLOSED` and `closed_at` columns only (plan 036) | The mark, the test, the close and carry-over | B4 |
| Needs at production and closing | Plan 042: `Releases/NeedCheck.cs`, `IssueNeedReader.cs`, `NeedStage` | `PRODUCTION` stage, failed counts as behind, joint steps | B4, FE2 |
| Failed seen by developers | Board card (plan 037), issue detail `backend/src/Tcms.Tracker/Issues/IssueViews.cs:21`, agent context `backend/src/Tcms.Tracker/Agent/AgentContextService.cs:14` | Mark, testing section, failed verdict | B3, FE2 |
| Release list and readiness | Plan 036 list; `frontend/src/features/releases/ReadinessPanels.tsx` | Testing counts; readiness off cut and closed pages | B3, FE1, FE2 |
| Editor for note and evidence | `frontend/src/components/MarkdownEditor.tsx:49`, `MarkdownText.tsx` | Used in the drawer | FE1 |
| CLI and MCP | Plan 041 T1 `release show`, `set-area`; plan 036 `tcms_write_issue` | States, keys, must-test, start | T1 |

## 2. The rules the tasks implement

The spec's `## Data flow`, `## Data model`, `## API surface` and `## Error handling` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration | `V28__release_testing.sql` |
| Table, columns | `release_check`; `release.production_at`, `production_by`, `closed_by`; `release_area.testing_started_at`; `issue.must_test`; attachment owner `RELEASE_CHECK` (`AttachmentOwner.ReleaseCheck`) |
| Code, `Tcms.Tracker/Releases/` | `TestStateRules.cs` (pure), `TestVerdictService.cs`, `TestVerdictEndpoints.cs`, `ReleaseStepService.cs`, `ReleaseStepEndpoints.cs`; `Attachments/CheckFiles.cs` |
| Operations | `recordTestVerdict`, `clearTestVerdict`, `listTestVerdicts`, `listSmokeTests`, `recordSmokeTest`, `getSmokeTestFile`, `removeSmokeTestFile`, `markInProduction`, `unmarkInProduction`, `closeRelease` |
| Schemas | spec `## API surface`, "Shared schemas". None is named `Verdict` or `ReleaseVerdict` |
| Problem types | `person-required` (403); `check-changed`, `release-changed`, `release-needs-unmet` (409); `release-not-cut`, `release-frozen`, `not-a-release-issue`, `release-already-in-production`, `release-not-in-production`, `release-smoke-not-passed`, `release-must-test-unpassed` (422) |
| History and audit | issue history `issue.tested`, `issue.carried_over`, `issue.must_test_changed`; audit `release.verdict_recorded`, `release.marked_in_production`, `release.production_unmarked`, `release.smoke_test_recorded`, `release.closed` |
| Telemetry | spans `tracker.release.check`, `tracker.release.production`, `tracker.release.close`; counters `tcms.tracker.releases.checks` (tags `kind`, `result`), `tcms.tracker.releases.closed`, `tcms.tracker.releases.carried_over` |

**Test state** (`TestStateRules`), from the latest check of (release, issue), the issue's status kind and
`status_entered_at`:

| Latest check | Status | Entered vs the check | State |
|---|---|---|---|
| none or `CLEARED` | any | — | `TO_TEST` |
| `PASS` | any | — | `PASSED` |
| `NOT_TESTED` | any | — | `NOT_TESTED` |
| `FAIL` | not `DONE` kind | — | `FAILED` |
| `FAIL` | `DONE` kind | before | `FAILED` |
| `FAIL` | `DONE` kind | after | `RETEST` |

**Area state**, over a part's issues: `TESTED` when it has issues and none is `TO_TEST` or `RETEST`;
else `IN_TEST` when started or any issue has a check other than `CLEARED`; else `TO_DO`.

**Blockers to close**, in this order: not `CUT` → `release-not-cut`/`release-frozen`; no
`production_at` → `release-not-in-production`; the newest smoke check with `created_at >= production_at`
is absent or `FAIL` → `release-smoke-not-passed`; an issue that is must-test (itself or a listed task)
and not `PASSED` → `release-must-test-unpassed`.

**The status effect of a verdict** (through the status mover, the actor being the person):

| Recorded | Issue | Effect |
|---|---|---|
| `FAIL` | `DONE` kind | move to the `WORKING`-role status; store `moved_at` = its new `status_entered_at` |
| `PASS` | not `DONE` kind | move to the `DONE`-role status |
| `NOT_TESTED`, `CLEARED` | `status_entered_at` equals a `moved_at` of this (release, issue) | move to the `DONE`-role status |

A refused move (workflow, review-to-close) keeps the check and changes no status.

**Close, in one transaction:** lock the named releases `FOR UPDATE` in id order; check the blockers for
each; the keys not `PASSED` differ from `unpassedKeys` as a set → `release-changed`; unmet needs not all
in `acknowledgedNeeds` → `release-needs-unmet`; only then write: `CLOSED`, `closed_at`, `closed_by`; for
each `FAILED` or `RETEST` issue, move it and its tasks in the release to the stack's open release, read
`FOR SHARE` (plan 041 §2 "Membership lock"): `release_included_at` kept when its status is `DONE` kind,
cleared when not; `release_part` and `release_part_area_id` null; history, audit,
`tracker.issues_changed`. The open release always exists:
plan 036 refuses to archive a stack with a cut release.

**Carried** (read side): issues with a check in this release whose `release_id` is another release.

**Needs.** `NeedStage` order: `NOT_IN_RELEASE`, `OPEN`, `CUT`, `PRODUCTION` (`CUT` with `production_at`),
`CLOSED`. **Has failed:** the latest check in the issue's current release is `FAIL`. **Behind** (rows,
cut): failed, or `stage(needed) < max(stage(needing), OPEN)`. **Unmet at a step** to stage S
(`PRODUCTION` or `CLOSED`), for a need whose needing issue (tasks included) is in a release taking it:
the needed one failed, or it is not in the set and its stage is below S.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V28__release_testing.sql`; scaffolded `ReleaseCheck*.cs`, `Release*.cs`, `ReleaseArea*.cs`, `Issue*.cs`; `AttachmentOwner*.cs`, `Attachment.Behaviour.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where changed views are built; the ERD |
| TD1, TD2 | `docs/test-plans/043-test-and-close-a-release.md`, `docs/test-cases/043-test-and-close-a-release.md` |
| Q1 | `backend/tests/Tcms.Acceptance.043Q1/` (project file, `QSuiteSetup.cs`, `VerdictTests.cs`, `VerdictEvidenceTests.cs`, `FailedIssueTests.cs`, `MustTestAndStartTests.cs`, helpers named `Verdict…`); nothing outside it |
| B2 | `Releases/TestStateRules.cs`, `TestVerdictService.cs`, `TestVerdictEndpoints.cs`, `ReleaseContentsReader.cs` (per-issue fields); `Attachments/CheckFiles.cs`, `IssueAttachmentService.cs`; `Releases/ReleaseAreaService.cs` (`started`); `Issues/` (`mustTest` write and history); `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/TestStateRulesTests.cs` |
| Q2 | `backend/tests/Tcms.Acceptance.043Q2/` (project file, `QSuiteSetup.cs`, `TestingReadTests.cs`, `FailedMarkTests.cs`, helpers named `Read…`); nothing outside it |
| B3 | `Releases/ReleaseContentsReader.cs`, `ReleaseService.cs` (list and get); `Issues/IssueViews.cs`; `Boards/` card reading; `Agent/AgentContextService.cs`; `tests/Tcms.Tracker.UnitTests/Releases/TestingReadsTests.cs` |
| Q3 | `backend/tests/Tcms.Acceptance.043Q3/` (project file, `QSuiteSetup.cs`, `ProductionAndCloseTests.cs`, `NeedsAtStepTests.cs`, helpers named `Step…`); nothing outside it |
| B4 | `Releases/ReleaseStepService.cs`, `ReleaseStepEndpoints.cs`, `NeedCheck.cs`, `IssueNeedReader.cs`, `ReleaseCutService.cs` (failed at the cut); `tests/Tcms.Tracker.UnitTests/Releases/ReleaseStepRulesTests.cs`, `NeedStageTests.cs` |
| Q4 | `frontend/src/features/releases/TestingJourneys.test.tsx` (new; read-only to FE1 and FE2) |
| Q5 | `packages/cli/src/releaseTesting.acceptance.test.ts`, `packages/mcp/src/releaseTesting.acceptance.test.ts` (new; read-only to T1) |
| T1 | `packages/cli`, `packages/mcp` (its own tests in `releaseTesting.test.ts` beside each), `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/releases.ts`, `keys.ts`, `index.ts`; `features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `VerdictDrawer.tsx` (new), `testingSummary.ts` (new) and their tests, `ReleaseDetailPage.tsx`; `lib/labels.ts` |
| FE2 | `features/releases/ReleaseStepDialog.tsx` (new), `releaseSteps.ts` (new), `cutNeeds.ts`, `ReleaseListPage.tsx` and their tests; `features/tracker/IssueDetailPage.tsx`, `TestingSection.tsx` (new) and its test; `features/board/BoardCardFace.tsx`; `api/queries/issues.ts` |
| G1 | moves `backend/tests/Tcms.Acceptance.043Q1/`, `…Q2/` and `…Q3/` into `backend/tests/Tcms.IntegrationTests/Acceptance/Testing/`; fixes of what the whole set finds |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running for a task that
runs a backend Q project or `Tcms.IntegrationTests`. `packages/client` is built
(`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

**Every task gates its own work** (plan format §5): it builds what it touched and runs the tests it wrote
itself, filtered, the acceptance tests bound to its deliverable (turned green) and the static checks over
its files. Never the tests of a task above it, a coverage measurement, the smoke suite, another plan's
tests or an unfiltered suite: those are G1's, once. No task starts the app, drives a browser or calls an
endpoint by hand.

```bash
# A backend Q task (Q1, Q2, Q3): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.043Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.043Q<n> --no-build --list-tests

# A backend implementation task (B2, B3, B4): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests --filter "<its own test classes>"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.043Q<n>                                 # needs Docker

# The web Q task (Q4): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/TestingJourneys.test.tsx)
# A web implementation task (FE1, FE2): build, lint, its own component tests, its Q4 tests by name
(cd frontend && npm run build && npm run lint && npx vitest run <its own test files> && npx vitest run src/features/releases/TestingJourneys.test.tsx -t "<its Q4 names>")

# The packages Q task (Q5) lists; T1 builds, lints and runs its own tests and Q5's files
(cd packages && npm ci && npm run build && npx vitest list --root cli src/releaseTesting.acceptance.test.ts && npx vitest list --root mcp src/releaseTesting.acceptance.test.ts)
```

**Coverage floor.** ≥ 80% of branches over the plan's code, measured once, in G1 (its commands are
there). A task designs its unit tests branch by branch against that floor and measures nothing.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green,
and nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance
tests beside the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web and the
CLI have met the contract's fetch doubles and never the server, and coverage has not been measured. After
B1 the schema is new, the new operations answer `501` and the new response members are empty. After B2
verdicts work through the API but no read shows the counts or area states. After B3 the reads show them,
and no release can reach production or close until B4. No screen changes until FE1.

## Decisions

**D1 — Plans 036–042 are prerequisites.** This feature writes on the cut page, the status mover, the
release effect and the need check they build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 042 is not
built` when `backend/db/migrations/V*__issue_dependency.sql` is missing. Cost: the queue runs them
first.

**D2 — Migration `V28`, additive.** `V27` is plan 042's. Cost: none.

**D3 — No browser e2e suite; ~~J1–J4 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.~~ → superseded 2026-12-22 by D11 and D12: J1–J4 are Q4's RTL journey tests, and nobody walks them.** The
repository has no Playwright harness. ~~Cost: none beyond the walk.~~ Cost: none.

**D4 — The gate task is `be-dotnet`'s.** The close's transaction is what can go worst wrong. Cost: a
front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** A task that finds no `backend/src/` is on the wrong base and stops.

**D6 — Test state, area state, blockers and unmet needs are written in C# for the API and again in
TypeScript for the dialogs' previews**, both against §2's tables. Cost: two copies; the server's decides.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 042 (2026-12-21).** D1 stands: closing writes on 041's cut and 042's need check. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 043 start`: it records this plan's own diff as `refs/plan-queue/043/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 043 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D11: no compose stack is used any more, so G1 never takes the stack lock; its test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 043 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D11: TD2 blocks nothing, and a Q task waits for TD1 and the contract and stubs only. Cost: none.

**D11 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stubs) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (B3's tests), then B3 beside Q3 (B4's tests), then B4 beside Q4 (the web journeys) and Q5 (the package tests); T1 after Q5, FE1 and FE2 after Q4. A Q task depends on TD1 and on the contract and stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Each backend Q task writes a compile unit of its own, `backend/tests/Tcms.Acceptance.043Q<n>/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.Testing`, keeps its helpers inside the project (`Verdict…`, `Read…`, `Step…`) and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2, B3 and B4 run their own Q project first and repair its wiring only, naming each repair in `As built`. G1 folds the three projects into `Tcms.IntegrationTests/Acceptance/Testing/` (a move, no assertion changes; shims and projects deleted) before the whole set. The old Q1 kept its id and is narrowed to B2's tests; every AC is bound to one Q, and one is split only by which task builds the behaviour: **Q1** holds AC1, AC2, AC3, AC6, AC11 (the API half: state and verdict per issue), AC12, and the verdict halves of AC4, AC5 (the move back to Working), AC10 (Start testing), AC21 (state, verdict, must-test, started), AC22 (verdicts, evidence, reads) and AC23 (issue history); **Q2** holds AC7, AC8's counts, and the read halves of AC5 (the card's `failedIn`), AC10 (area states), AC20 (counts) and AC21 (the agent context's failed verdict); **Q3** holds AC13–AC19, and the step halves of AC4, AC20 (In production), AC22 and AC23 (carry-over history and audit rows), with the verdict racing a close; **Q4** holds the page halves of AC5, AC7, AC8, AC9, AC10, AC11 and AC20 and J1–J4; **Q5** holds the CLI and MCP half of AC21. No task checks anything by hand: no walk of J1–J4, no local stack, no telemetry smoke, no endpoint called by hand. A telemetry signal is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests; coverage is measured once, in G1. Cost: a Q task writes against a stub it cannot run, so a wrong path or fixture is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; three Q projects mean a fold step and a possible helper-name clash in G1 (Q1's helpers are `Verdict…`, Q2's `Read…`, Q3's `Step…`); no journey is ever driven against the real server.

**D12 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q4 writes every `fe` task's journeys (J1–J4 and the page criteria AC8–AC11 and AC20) in one file, `TestingJourneys.test.tsx`, titled so each `fe` task selects its own by name prefix (FE1: "J1 ", "J2 row", "AC8 ", "AC9 ", "AC10 ", "AC11 "; FE2: "J2 card", "J3 ", "J4 ", "AC20 "), drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend and packages tasks only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 and FE2 no longer write journey tests: they turn Q4's green and write their own component tests. Q5 does the same for `packages/` and never runs beside T1. Cost: Q4 is written before either screen exists, so a test naming a control is wired to the spec's `## Experience`, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D13 — Client tasks bind to the contract, not to the server (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint; each shares no file and no build tree with B4. G1 waits for B4, T1 and FE2. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

**D14 — The migration is `V38`, not `V28` (2026-12-22, TD1).** D2 and the spec say `V28`, after plan 042's `V27`. On this branch 042's landed as `V37__issue_dependency.sql`, and `V36__release_cut.sql` creates `release_area`. DbUp runs in number order, so on a fresh database a `V28` would alter a table that does not exist yet. B1 takes the next number past the highest in `backend/db/migrations/` (`V38` on 2026-12-22); where §2, §3 or the B1 task block say `V28`, read that. D9's renumbering at G1 is unchanged. Cost: none.

**D15 — C1 edited five files §3 gives to nobody or to later tasks (2026-12-22, C1).** §3 lists C1's files as the contract, the two generated copies, the fixtures and `contractBodies.ts`. The new members do not compile or pass without: `frontend/src/api/types.ts` (aliases the web factories import), `frontend/src/lib/labels.ts` (FE1's; `needStageLabels.PRODUCTION: 'In production in'`), `packages/cli/src/needs.ts` (T1's; `STAGE_WORDS.PRODUCTION: 'in production in'`, without which `npm run build`, Q5's gate, fails), `frontend/src/features/board/cardMove.test.ts` (`failedIn: null` in a hand-built card) and `packages/client/src/test/shapesContract.test.ts` (one `UNOFFERED` line for `IssueInput.mustTest`, which T1 removes). Cost: none; FE1 and T1 may reword the two labels.

**D16 — Readings the contract fixes where the spec is silent (2026-12-22, C1).** (a) `ReleaseIssue.verdict` is the latest row, a `CLEARED` one included, so its `id` is what the next `replaces`; the other reading, null after a clear, would leave the next save nothing to name and so always `409 check-changed`. (b) `ReleaseIssue.mustTest` is the issue's own mark, and `tasks[].mustTest` makes a story must-test; the other reading, a derived value, would give a story a toggle that cannot be turned off. (c) `ReleaseAreaInput.started`: `true` starts once, `false` and absent change nothing; `true` with `ownerId: null` on an unowned area makes the caller its owner. (d) While a release is `OPEN`, `ReleaseContents.testing` is all zero and `Release` / `ReleaseSummary.testing` is null. (e) `replaces` on `clearTestVerdict` is an optional query parameter: absent, stale or naming a `CLEARED` row is `409 check-changed`, never `400`. (f) `listSmokeTests` keeps those discarded by undoing production. Cost: none.

**D17 — Readings Q5's tests fix where the plan and spec are silent (2026-12-22, Q5).** (a) `release show … --passed-keys` / `--failed-keys` prints the keys and nothing else on stdout, a space after a comma allowed (TD2's Q-6); the other reading, the list beside the page's usual output, is no use to a script. (b) `tcms_read_release` with `contents` gives the two key lists as arrays or comma-separated strings under property names holding `pass` and `fail`; the other reading, one list per state for the caller to join, loses the number order. (c) A state or a result is matched as the spec's word or the contract's code, so T1 picks the spelling. (d) `tcms_write_release` keeps exactly `update`, `set-area` and `move-part`. Cost: none.

**D18 — Readings Q4's tests fix where the plan and spec are silent (2026-12-22, Q4).** (a) The step dialog's confirm is disabled while an unmet need is unacknowledged (`TC-CLOSE-009`; S3 says "disabled" of blockers only); the other reading, an enabled button the server refuses, asks a person to fail first. (b) "Left" is what is neither passed nor failed (TD2's Q-4, TD1's OQ8); no asserted "left" has a re-test or a not-tested in it. (c) The copied keys are comma separated and in number order (`TC-CLOSE-019`). (d) **Start testing** is on every area group header of a To do area, so an area under two audiences shows two, and pressing one removes both; the other reading, one button per area, has no header of its own to sit on. (e) A cut or closed row of the release list has no `Releases.Row.Readiness`. (f) A count reads as its number beside its words; the other reading, a table of bare numbers under column headings, cannot be told apart by a test that names no columns. Cost: FE1 or FE2 choosing otherwise on any of these is a failed assertion, not a wiring repair, and reopens this decision.

**D19 — Stubs exempted by name, and stored values served (2026-12-22, B1).** (a) Ten operations on the `501` stub and six unbound request members turn three `Tcms.ContractTests` red, and CI runs that project. As 040 D20 and 041: `StubbedUntilPlan043B2` and `…B4` rows in `ContractConventionTests.Pairing.cs` and `ContractParameterBindingTests.cs`, and a count of 10 in `ContractRouteTableTests.cs`; B2 and B4 remove theirs and add that project to their gates. Both readings: stay red until B4, or exempt by name (taken). (b) The deliverable says new response members serve empty values. `status`, `mergeWaiting`, `mustTest` and `ReleaseContents.closedAt` have a stored value and serve it: an empty one would be false (a closed release with no closing time, a done issue with no status). Cost: B2 and B3 find those four done.

**D20 — What the two adapters needed past T1's list (2026-12-22, T1).** (a) §3 gives T1 `packages/cli` and `packages/mcp`; the shared halves are in `packages/client` (`core/releaseContents.ts`, `shapes.ts`, `refusal.ts`, `files.ts`, `index.ts`), where both adapters already take them from. (b) A verdict's files are served on the issue's attachment path but are not in `Issue.attachments`, so `tcms issue file-get` and `tcms_issue_file_read` answered 404 for the ids the failed verdict lists; `fileOf` now looks in `verdicts[].attachments` too. The other reading, ids an assistant can see and cannot open. (c) A `403 person-required` read as a missing role; it now says that a person does it in the web app. (d) Past the deliverable: `tcms issue context` prints the failed verdict and `issue show` the must-test mark (the other reading, the agent context over MCP only, hides from a CLI assistant why the work came back), and `issue create` takes `--must-test`, which the field catalogue renders. (e) The key flags are refused on an open release, with each other and with `--json`: an empty line for an open release would read as "nothing passed". Cost: none.

**D21 — Readings Q1's tests fix where the plan and spec are silent (2026-12-22, Q1).** (a) A `400` from `recordTestVerdict` names the member at fault in `errors` (`note`, `checked`), as the house validation does; the other reading, a bare `400`, leaves the drawer nothing to mark. `result: CLEARED` is asserted by status only. (b) Two saves of one issue are serialized on the release row: TP-016 holds it `FOR UPDATE` and then expects one `200` and one `409`, so a record that locks only the issue, or takes a share lock that lets both read the same current check, fails it. Cost: none.

**D22 — Readings FE1 took where the spec is silent (2026-12-22, FE1).** (a) A closed release keeps **Copy passed** and **Copy failed**, and **Copy failed** includes the carried-over keys: AC17 moves every failed and ready-to-re-test issue out of the release, so without them AC11's list is empty once it is closed. The other reading, S1's "closed: … no actions", hides both, copying being one. (b) The header's **In production** (since, by) and "closed by" are FE1's: S1's header is not one of the three steps. The carried list stays FE2's.

**D23 — Readings Q3's tests fix where the plan and spec are silent (2026-12-22, Q3).** (a) Each step's audit row (`release.marked_in_production`, `…production_unmarked`, `…smoke_test_recorded`, `release.closed`) names the release in its targets and carries the project; the other reading, a row that targets something else, leaves the release's trail unfindable. How many rows a joint close writes is not fixed. (b) TP-057 holds the release row `FOR UPDATE` and sends the two writes in a fixed order: close first answers `200` then `422 release-frozen`, the verdict first `200` then `409 release-changed`. So a step must lock the release row, in a mode that conflicts with the verdict's `FOR NO KEY UPDATE`, before it reads anything it decides on. (c) A joint step's refusal names the release in `detail` by stack name and version. Cost: none.

**D24 — Readings FE2 took where the spec is silent (2026-12-22, FE2).** (a) In production, **Record smoke test**, **Close release** and **Undo production** are all drawn; the primary styling moves from the first to the second once the smoke test passes, and the close dialog says what stops it. The other reading, **Close release** only once it can succeed, hides AC15's "says which". (b) **Undo production** asks first: it discards the smoke test. (c) Another release is offered only when the needed issue's release is at the step's stage and nothing stops it; one that is not ready says so. An added release leaves the dialog only with **Cancel**. (d) The issue page has no **Testing** section until a verdict exists, and no **Remove** on a verdict's files there: it does not know whether that release is closed, and the drawer removes them. (e) On the release list a closed release with nothing counted (closed by import) shows a dash, a cut one its zeros; the column is **Readiness or testing**. Cost: none.

**D25 — What B2 took where the plan and spec are silent (2026-12-22, B2).** (a) A verdict write answers in this order: the release is reachable (`404`), the caller is a person (`403 person-required`), holds `project:contribute` (`403`), the body's shape (`400`), the release's state (`422`), the key (`404` unknown, `422` not for testing), `replaces` (`409`). (b) Removing a verdict's file of a closed release is `422 release-frozen` for anybody who sees the project, before the uploader-or-Manager rule, as the task words it; the other reading, `403` first. (c) Creating an issue with `mustTest: true` writes `issue.created` and no `issue.must_test_changed` row: D21 and Q1 fix the row for `PATCH` only. (d) `PATCH` with `mustTest: null` clears the mark, as `agentEligible: null` does, under the same person rule; sending `false` for an unmarked issue clears nothing and is allowed to a token. (e) The `detail` of `release-not-cut` and the title and `detail` of `not-a-release-issue` are reworded, since verdicts now answer them too. Cost: none.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering
calls` are for review.

## Open questions

None.

## 5. Tasks

### C1 — the contract: verdicts, the steps, testing on every read

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: the ten new operations, the shared schemas, and the changed members on `ReleaseContents`, `ReleaseArea`, `ReleaseIssue`, `ReleaseAreaInput`, `Release`, `ReleaseSummary`, the issue detail, create and update, board cards, the agent context, `NeedStage` and `NeedLink`. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~120k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`, `## Error handling` 7k; `openapi.yaml`'s release, issue, board-card, attachment and agent sections ~25k; fixtures ~12k; edits, regenerated copies, read-back 22k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/tracker src/features/board)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

- Every new schema and inline object has its `required` array; nullable response members are required and nullable; optional request members (`?` in the spec) are not required.
- Each person-only operation documents `403 person-required`; each operation lists its `409` and `422` types from §2.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code (B1–B4), CLI and MCP surface (T1), screens (FE1, FE2).
- **As built (2026-12-22):** `docs/specs/openapi.yaml` carries the ten operations (`recordTestVerdict` :12208, `clearTestVerdict` :12261, `listTestVerdicts` :12310, `listSmokeTests` :12333, `recordSmokeTest` :12351, `getSmokeTestFile` :12400, `removeSmokeTestFile` :12440, `markInProduction` :12465, `unmarkInProduction` :12526, `closeRelease` :12558), the spec's shared schemas (`TestVerdictResult` :24018 … `ReleaseStepResult` :24207; `ReleaseStepInput.also[]` is inline, as the spec writes it), the changed members, and one new response `ForbiddenOrPersonRequired` :14344 on the six person-only operations and `updateIssue`. `deleteIssueFile` / `downloadIssueFile` say they serve a verdict's files (`DELETE` gains `422 release-frozen`); `cutRelease` says a failed needed issue is unmet. Both TypeScript copies regenerated; factories `testVerdict`, `testVerdictSummary`, `testVerdictInput`, `smokeTest`, `smokeTestInput`, `releaseTesting`, `carriedIssue`, `failedIn`, `releaseStepInput`, `releaseStepResult` (web: `a…`) in both `fixtures.ts`, and every older factory builds the new members; `releaseIssue` defaults `tasks[].mustTest` to false. Gate: client 3 files / 13 tests, web build and 41 files / 710 tests, both green; also `oxlint` 0 warnings in both trees, `npm run build` in `packages/` (all three), and a throwaway walker check of 22 factory bodies (not kept). Red until B1, as planned: the C# models (`Tcms.ContractGen.Tests`; no `dotnet` command was run). `contractBodies.ts` needed no edit. Nothing was run against a server.

### B1 — V28, scaffolded entities, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V28__release_testing.sql` creates the spec's `## Data model` and applies after `V27`; `release_check` is forced-RLS, passes `SchemaConventionTests` and refuses a fail with no note and a smoke result `NOT_TESTED` (a test in `Schema/`); `AttachmentOwner.ReleaseCheck` equals the column check; the C# models are regenerated; the new operations answer `501`; new response members serve empty values (`testing` all zero); the build is green.
**Depends on:** C1 (the contract).
**Budget:** ~130k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Spec `## Data model`, plan §2 7k. `V26`'s and `V27`'s RLS blocks and grants, `ContractStubEndpointsTests.cs`, the owner-enum test, `SchemaConventionTests` ~16k; the view builders that gain members ~14k. Migration, scaffold, stubs, one test 12k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

- First: without `backend/db/migrations/V*__issue_dependency.sql`, stop with D1's `BLOCKED` line.
- `release_check`'s three CHECKs (spec `## Data model`): result values by kind, `checked` set exactly for an issue's `PASS`/`FAIL`, note required for `FAIL` and `NOT_TESTED`; `release` CHECK `production_at IS NULL OR status <> 'OPEN'`.
- Entities through `tools/scaffold.sh`, never by hand; `AttachmentOwner` gains `ReleaseCheck` and a `ForDraft`-claimable column value `RELEASE_CHECK`.
- The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains `release_check` and the new columns.
- **Not in B1:** behaviour (B2–B4).
- **As built (2026-12-22):** the migration is `backend/db/migrations/V38__release_testing.sql` (D14): `release_check` with `ck_release_check_result`, `_checked`, `_note` (refuses a blank note too) and `_note_length`, `ix_release_check_current`, `ix_release_check_issue`, the forced policy; `release.production_at` / `production_by` / `closed_by` with `ck_release_production_after_cut`; `release_area.testing_started_at`; `issue.must_test`; `RELEASE_CHECK` on the attachment check. Entities re-scaffolded from all of `Tcms.Tracker`'s 24 tables; new `Persistence/ReleaseCheck.cs` and its configuration (no behaviour partial: B2 writes it). `AttachmentOwner.ReleaseCheck` added. Contract models regenerated. The ten operations are the automatic `501` stubs (no stub table to edit; `ContractStubEndpointsTests.cs` needed no change). New members serve empty values, except the four a stored column already answers: `ReleaseIssue.status`, `.mergeWaiting`, `.mustTest` (and `tasks[].mustTest`, `Issue.mustTest`) and `ReleaseContents.closedAt` (D19). `NeedStage.PRODUCTION` broke no `switch`; nothing produces it yet. Tests: new `Schema/ReleaseCheckSchemaTests.cs` (19 cases; 13 went red with the five constraints removed, 19 green restored); pinned counts and table lists moved (29 scripts, 118 policies); four Tracker unit tests' positional constructions updated; the "stubbed until" rows in `Tcms.ContractTests` (D19). ERD §6 (`attachment`) and §7c. Gate: ContractGen models unchanged on a second run, build 0 warnings, format clean, ContractGen 23, ContractStub/ContractDocument 4, Architecture 155, `.Schema.` 150; also every `*.UnitTests` project and `Tcms.ContractTests` 47, all green. Not run: the rest of `Tcms.IntegrationTests` (the export tests, which walk the new table, included). No telemetry: B1 adds no behaviour. Nothing was run against a server.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/043-test-and-close-a-release.md` has a `TP-` scenario for each of AC1–AC23, each bound to its executor (Q1, Q2 and Q3 for the API-observable ones, by the task that builds the behaviour; B2, B3 and B4 for the state, area-state, blocker and need tables as unit tests; Q4 for the page criteria AC8–AC11, AC20 and J1–J4; Q5 for AC21's CLI and MCP half), the harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k. Plan §2, §4 6k. `backend/tests/Tcms.IntegrationTests/Harness/` and `Acceptance/Cut/` ~8k. Plan created 4k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- One scenario per criterion at least; the state, area, blocker, carry-over and unmet tables of §2 get their own rows.
- **Not in TD1:** cases (TD2) and tests (Q1–Q5, B2–B4, T1, FE1, FE2).
- **As built (2026-12-22):** `docs/test-plans/043-test-and-close-a-release.md`: 85 rows, `TP-001`–`TP-085` (next free `TP-086`), Q1 25, Q2 6, Q3 20, Q4 10, Q5 9, the rest B1–B4, FE1, FE2, T1 and G1; AC1–AC23 and J1–J4 traced, checked both ways between §10.1 and §10.3; OQ1–OQ14 in §12, of which C1's contract settled OQ4, OQ10, OQ11 and OQ12. Found while looking up the harness: `V28` sorts before the `V36` that creates `release_area` (D14); the harness clock stands still, so a re-test needs the ageing step of §8; CI holds no `project:contribute` (OQ2); no response carries counts per audience or area, which Q2's deliverable words as API counts (OQ6). TP-020 has Q1 assert the verdict's audit row beside its history, and Q3 the steps' audit rows only. Nothing was built or run.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/043-test-and-close-a-release.md` holds a case for every one of AC1–AC23 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-test-and-close-a-release-design.md AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~95k. Floor 25k; skill 8k. TD1 ~7k; spec `## Data flow`, `## Error handling`, `## Acceptance criteria`, `## Experience` ~16k; suite 10k; read-back 7k; churn ×1.2.
**Gate: none** — a suite of documents.

- Worked examples: every row of the test-state and area-state tables; a story with a must-test task; a fail on a Done and on a Working issue; a clear after two fails; review-to-close refusing a pass; a close with one failed, one ready-to-re-test, one to-test and one not-tested issue, naming where each ends; a need left behind at production and at close; two releases closed together; a carried-over issue failed again in the next cut.
- **Not in TD2:** automation.
- **As built (2026-12-22):** `docs/test-cases/043-test-and-close-a-release.md`: 60 cases `TC-CLOSE-001`–`060` (journeys 11, J1–J4 among them; rules 21; states 10; data and concurrency 15; field 3), worked literals W-1–W-9, matrices showing AC1–AC23 and J1–J4 covered and every `TP-001`–`TP-080` but `TP-079` (T1's units) cited. Basis beside it, `docs/test-cases/043-test-and-close-a-release-basis.md`, with §8 and Q-1–Q-12. Two majors for the spec owner, neither decided here: **Q-12** (`TC-CLOSE-060`) the steps compare only the keys not passed, so a To test issue failed after the dialog was read leaves the set as it was and the close carries an issue shown as "stays, unverified", against AC16; `TP-049` holds only for a verdict that changes the set. **Q-5** (`TC-CLOSE-031`) after carry-over a closed release counts `failed` 0, against AC20's "how many failed". Written before the behaviour; nothing was run.

### Q1 — API acceptance tests: verdicts, evidence, must-test, Start testing

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.043Q1/` (a temporary project, D11) holds acceptance tests
in the namespace `Tcms.IntegrationTests.Acceptance.Testing` for what B2 builds, each citing its `AC<k>`
and `TP-` id: AC1, AC2, AC3, AC4 (verdicts, clearing and must-test), AC5 (the move back to Working), AC6,
AC10 (Start testing makes the person the owner), AC11 (the contents carry each issue's state and verdict),
AC12, AC21 (the API half: state and verdict per issue, must-test, started), AC22 (verdicts, evidence and
the release reads) and AC23 (the issue history rows). They build and list; none is run and none asserts
`501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~120k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 6k (TD2's
examples 6k more if landed); spec `## Acceptance criteria`, `## API surface` 12k; plan §2 6k. Harness and
`Acceptance/Cut/`, `Acceptance/Media/` as patterns ~20k. Project and shim 3k; four classes and helpers
18k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.043Q1 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.043Q1 --no-build --list-tests`; the list shows every test the classes
below name. It runs none.

- The project is as `docs/specs/parallel-work-rules.md` says: references
  `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, one `QSuiteSetup` (`[SetUpFixture]` calling
  `new SuiteSetup().StartAsync()` and `StopAsync()`), helpers inside the project named `Verdict…`, not in
  `Tcms.slnx`, nothing written under `Harness/`. If the harness has no build output yet, build
  `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- Classes: `VerdictTests` (AC1, AC3, AC4, AC22, AC23), `VerdictEvidenceTests` (AC2), `FailedIssueTests`
  (AC5's move back to Working, AC6, AC11), `MustTestAndStartTests` (AC10's Start testing, AC12, AC21's API
  half).
- Every person-only write B2 builds is refused with an assistant token and a CI token, and allowed for a
  Member's session.
- Expected values are the literals of TD2's cases, or of the spec and plan §2's tables where TD2 has not
  landed; never computed by a copy of `TestStateRules`.
- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** AC5's card, AC7, AC8, AC10's area states, AC20's counts, AC21's agent context (Q2); the
  steps and their ACs (Q3); UI (Q4); packages (Q5); the rule's unit tables; running anything.
- **As built (2026-12-22):** `backend/tests/Tcms.Acceptance.043Q1/`, outside `Tcms.slnx`: `QSuiteSetup.cs`; `VerdictTests.cs` (TP-011–TP-020, 10), `VerdictEvidenceTests.cs` (TP-021–TP-024, 4), `FailedIssueTests.cs` (TP-025–TP-031, 7), `MustTestAndStartTests.cs` (TP-032–TP-035, 4); `VerdictTest` (a base on `Acceptance/Cut/CutTest`), `VerdictClient`, `VerdictBodies`. Verdicts, moves, must-test, **Start testing**, the cut and draft uploads go through their operations. SQL is used for: issue placement and Done before the cut; ageing checks and `status_entered_at` by a minute (test plan §8); TP-023's closed release (`status` and `closed_at`, `closeRelease` is B4's); TP-030's `merge_waiting`. TP-016 holds the release row `FOR UPDATE` and waits for both saves. TP-022 grants the Member on the second project before uploading there. Gate: build `0 Warning(s), 0 Error(s)`; `--list-tests` lists the 25; `dotnet format tests/Tcms.Acceptance.043Q1 --verify-no-changes` clean. Built and unverified: no test has run.

### B2 — verdicts, their files, must-test and Start testing

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `recordTestVerdict`, `clearTestVerdict` and `listTestVerdicts` work per plan §2, move the issue's status as its table says, claim and serve their files through the issue attachment paths; `mustTest` is written with history and the person rule; `setReleaseArea` takes `started`; each `ReleaseIssue` in the contents and in the verdict's answer carries `status`, `mustTest`, `testState` and the latest `verdict`; `TestStateRules` passes §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/TestStateRulesTests.cs`; the counter `tcms.tracker.releases.checks` counts (named in As built). Q1's acceptance tests pass.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec `## Data flow`, `## API surface`, `## Error handling` 10k. `IssueFiles.cs`, `IssueAttachmentService.cs`, `TransitionService`, `ReleaseAreaService.cs`, `IssueWriteService.cs`'s update and history, `ReleaseContentsReader.cs`'s counted set ~36k; Q1's four classes ~14k. Four files created 12k, changes 9k, a test 4k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~TestStateRules"`, `dotnet test tests/Tcms.Acceptance.043Q1`, `dotnet test tests/Tcms.ArchitectureTests`. Do not run the unfiltered suites.

- Yours is the first run of Q1's tests: wiring repairs only, named in `As built`.
- The record transaction: release row locked (`CUT` else `release-not-cut`/`release-frozen`), issue in the counted set, latest check id equals `replaces`, add, claim drafts named in the note, move the status, history `issue.tested`, audit.
- `CheckFiles`: the issue attachment `GET …/content` and `DELETE` also resolve files of that issue's checks (not listed among its files); `DELETE` refused `release-frozen` once closed, else F2's uploader-or-Manager rule.
- `mustTest`: any `issue:write` sets it; clearing it on an issue of a cut release with an API token is `403 person-required`.
- The per-issue fields are added to `ReleaseContentsReader` here, the latest checks in one query; area states, counts, smoke test and carried stay empty for B3.
- **Not in B2:** the reads (B3), production, smoke test, close (B4).
- **As built (2026-12-22):** `TestVerdictService.cs` / `TestVerdictEndpoints.cs` map the three verdict operations (`TestVerdictEndpoints.cs` `MapTestVerdictEndpoints`, added in `TcmsApp`); `TestStateRules.cs` (`StateOf`, `MoveOf`, `LatestCheck`), `Persistence/ReleaseCheck.Behaviour.cs` (the `Verdict` factory), `Attachments/CheckFiles.cs`. Past §3's list: `TestVerdictRules.cs` (the input's shape), `TestVerdictBody.cs`, `TestVerdictOutcome.cs`, `ReleaseCheckQueries.cs` (`CurrentVerdictsAsync`, one query), `ProblemResults.PersonRequired()` / `CheckChanged()` in `Tcms.Http`, `IssueWrite.PersonRequired`, `FileRemoval.Frozen`. The record transaction takes the release `FOR NO KEY UPDATE`; a removal of a verdict's file takes it `FOR SHARE`. Telemetry: span `tracker.release.check` (`tcms.release.id`), counter `tcms.tracker.releases.checks` with `kind=verdict` and `result=pass|fail|not_tested|cleared`, counted on commit, and a log per verdict and per refused status move; no test asserts them, so built but unverified. `mustTest` writes `issue.must_test_changed` on a `PATCH` that changes it. The `StubbedUntilPlan043B2` rows are gone from `Tcms.ContractTests` and the stubbed count is 7. Q1's tests: one wiring repair, in `VerdictEvidenceTests.Should_LeaveThemAsDrafts_When_ANoteNamesSomebodyElsesDraftOrAnotherProjects`: the `Seed.ProjectGrantAsync` of the Member on the second project is removed, because `StacksSeeder` already grants it and the insert failed on `uq_role_assignment_user` before any request. No assertion or data changed. Gate on the final code: build 0 warnings, format clean, `TestStateRules` 23, `Tcms.Acceptance.043Q1` 25 of 25, Architecture 155, `Tcms.ContractTests` 47; also 214 filtered Tracker unit tests (`TestVerdictRules`, registration, release area and route, attachment, issue refusal and route, cut answer). The new rule tests failed against a deliberately broken rule first. Not run: the attachment, issue-write and release-area tests of earlier plans in `Tcms.IntegrationTests` (their code paths changed; G1's). Nothing was run by hand.

### Q2 — API acceptance tests: the testing reads

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.043Q2/` (a temporary project, D11) holds acceptance tests
in the namespace `Tcms.IntegrationTests.Acceptance.Testing` for what B3 builds, each citing its `AC<k>`
and `TP-` id: AC5 (the board card's `failedIn`), AC7 (the issue detail's `verdicts`, and the agent
context's `failedVerdict`), AC8 (the counts, in total and per audience and area), AC10 (the area states
To do, In test and Tested), AC20 (the passed, failed and left counts on `listReleases` and `getRelease`)
and AC21 (the agent context's failed verdict). They build and list; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~85k. Floor 25k; `qa-dotnet` skills 10k. TD1's rows 4k; spec `## Acceptance criteria`,
`## API surface` 9k; plan §2 5k. Q1's classes as the pattern ~6k. Project and shim 3k; two classes and
helpers 10k; read-back 5k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.043Q2 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.043Q2 --no-build --list-tests`; the list shows every test the classes
below name. It runs none.

- Same project shape as Q1, helpers named `Read…`; it never touches `tests/Tcms.Acceptance.043Q1`.
- Classes: `TestingReadTests` (AC8, AC10, AC20's counts), `FailedMarkTests` (AC5's card, AC7, AC21's agent
  context). A verdict is set up through the HTTP operation B2 builds, never by seeding rows.
- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** the production mark on the list (Q3), UI (Q4), the by-person summary (client side, Q4),
  running anything.
- **As built (2026-12-22):** `backend/tests/Tcms.Acceptance.043Q2/`, outside `Tcms.slnx`: `QSuiteSetup.cs`; `TestingReadTests.cs` (TP-036, TP-037, TP-038); `FailedMarkTests.cs` (TP-039, TP-040, TP-041); `ReadTest` (a base on `Acceptance/Cut/CutTest`) with `ReadShop`, `ReadBodies`, `ReadVerdictClient`, `ReadVerdictFlow`, `ReadCounts`. Verdicts, moves, must-test, **Start testing** and part moves go through their operations. SQL is used for: issue placement and Done before the cut; ageing an issue's checks and `status_entered_at` by a minute (test plan §8); TP-040's second release, which needs `2.4.0` closed (`closeRelease` is B4's) and STK-1 placed in `2.5.0`, then cut and tested through the operations; TP-039's workflow with no move from Done to Working. TC-CLOSE-051 (a corrected area) is an arm of TP-036. A done issue of a cut release is on no board (plan 037), so "no mark" there is asserted over whatever cards are listed; the clear and the first failures are also asserted on a listed card. Gate: build `0 Warning(s), 0 Error(s)`; `--list-tests` lists the 6; `dotnet format tests/Tcms.Acceptance.043Q2 --verify-no-changes` clean. Built and unverified: no test has run.

### B3 — testing on the reads

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseContents` carries the areas' states, the counts, the smoke test and the carried list beside B2's per-issue fields; `listReleases` and `getRelease` carry production and counts; the issue detail carries `mustTest` and `verdicts`; board cards carry `failedIn`; the agent context carries `failedVerdict`. `TestingReadsTests.cs` in `tests/Tcms.Tracker.UnitTests/Releases/` covers the area-state rule, the counts and the failed mark branch by branch. Q2's acceptance tests pass.
**Depends on:** Q2 (the tests it turns green), B2 (the writes it reads; same files).
**Budget:** ~130k. Floor 25k; skill `be-dotnet` 8k. Plan §2 5k; spec `## API surface` 7k. `ReleaseContentsReader.cs`, `ReleaseService.cs`, `IssueViews.cs`, the card readers, `AgentContextService.cs` ~40k; Q2's two classes ~6k. Changes 16k, a test 4k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~TestingReads"`, `dotnet test tests/Tcms.Acceptance.043Q2`. Do not run the unfiltered suites.

- Yours is the first run of Q2's tests: wiring repairs only, named in `As built`.
- One query for the latest check per issue of a release, never one per issue; the same for the board's page of cards.
- `failedIn` and `failedVerdict`: the issue's newest check is `FAIL` and the issue is not `DONE` kind.
- Board: a failed Working card of a cut release is already listed (plan 037 lists non-done cards whatever their release).
- **Not in B3:** writes, the steps (B4), screens.

### Q3 — API acceptance tests: production, the smoke test, closing, needs

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.043Q3/` (a temporary project, D11) holds acceptance tests
in the namespace `Tcms.IntegrationTests.Acceptance.Testing` for what B4 builds, each citing its `AC<k>`
and `TP-` id: AC4 (the steps are person-only), AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20 (In
production on the list), AC22 (the steps refuse another company's release) and AC23 (the carry-over
history and the audit rows), plus a verdict racing a close. They build and list; none is run and none
asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~110k. Floor 25k; `qa-dotnet` skills 10k. TD1's rows 6k (TD2's examples 6k more if landed);
spec `## Acceptance criteria`, `## API surface`, `## Error handling` 12k; plan §2 6k. Q1's classes as the
pattern ~8k. Project and shim 3k; two classes and helpers 16k; read-back 7k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.043Q3 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.043Q3 --no-build --list-tests`; the list shows every test the classes
below name. It runs none.

- Same project shape as Q1, helpers named `Step…`; it never touches the other Q projects.
- Classes: `ProductionAndCloseTests` (AC4, AC13–AC18, AC20's In production, AC22, AC23, and the race),
  `NeedsAtStepTests` (AC19).
- Every step is refused with an assistant token and a CI token, and allowed for a Member's session.
- A verdict racing a close: the verdict gets `422 release-frozen` or lands before it, never after.
- A cut release is made through `cutRelease`, and a verdict through the operation B2 builds, never by
  seeding rows.
- **Read-only from here:** B4 treats these tests as the spec and repairs wiring only.
- **Not in Q3:** the verdict and read tests (Q1, Q2), UI (Q4), packages (Q5), the rule's unit tables, running
  anything.
- **As built (2026-12-22):** `backend/tests/Tcms.Acceptance.043Q3/`, outside `Tcms.slnx`: `QSuiteSetup.cs`; `ProductionAndCloseTests.cs` (TP-042–TP-057, 16), `NeedsAtStepTests.cs` (TP-058–TP-061, 4); `StepTest` (a base on `Acceptance/Cut/CutTest`), `StepClient`, `StepVerdictClient`, `StepVerdictFlow`, `StepBodies`, `StepAnswers`, `StepProbe`, `StepShop`. Cuts, verdicts, moves, must-test, needs, part moves, draft uploads and the steps go through their operations. SQL is used for: issue placement and Done before the cut; a task in no release (TP-058, TP-059); letting time pass by moving `release_check`, `release.production_at` and the issues' `status_entered_at` / `done_at` back a minute (test plan §8); TP-057's row lock; reading rows for "nothing changed". Not covered, being P2 cases in no Q3 row: `TC-CLOSE-052`, `-055`, `-056`. TP-049 asserts only verdicts that change the set (Q-12). The readings the tests fix are D23. Gate: build `0 Warning(s), 0 Error(s)`; `--list-tests` lists the 20; `dotnet format tests/Tcms.Acceptance.043Q3 --verify-no-changes` clean. Built and unverified: no test has run.

### B4 — in production, the smoke test, closing

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `markInProduction`, `unmarkInProduction`, `recordSmokeTest`, `listSmokeTests`, the smoke-test file routes and `closeRelease` work per plan §2, joint steps included; closing carries failed and ready-to-re-test issues to the open release; `NeedCheck` has the `PRODUCTION` stage and failed-is-behind, also at the cut; the counters `tcms.tracker.releases.closed` and `carried_over` count (named in As built); `ReleaseStepRulesTests.cs` and `NeedStageTests.cs` in `tests/Tcms.Tracker.UnitTests/Releases/` cover the blocker order, the unmet-needs rule and the stage rule branch by branch. Q3's acceptance tests pass.
**Depends on:** Q3 (the tests it turns green), B3 (the counts and states it checks against; same files).
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec `## Data flow`, `## Error handling` 8k. `NeedCheck.cs`, `IssueNeedReader.cs`, `ReleaseCutService.cs`, `ReleaseMembership.cs`, `TestStateRules.cs` ~30k; Q3's two classes ~10k. Two files created 8k, changes 8k, two tests 6k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~ReleaseStepRules|FullyQualifiedName~NeedStage"`, `dotnet test tests/Tcms.Acceptance.043Q3`. Do not run the unfiltered suites.

- Yours is the first run of Q3's tests: wiring repairs only, named in `As built`.
- Every step is person-only and locks its releases `FOR UPDATE` in id order.
- Close writes nothing until every release passed every check (§2); carried issues are moved through plan 041's membership write, with `issue.carried_over` history.
- The smoke test current row is the newest one with `created_at >= production_at`; `replaces` names it.
- **Not in B4:** screens, CLI, MCP.

### Q4 — web journey tests: J1–J4 and the page criteria

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/releases/TestingJourneys.test.tsx` holds Vitest + RTL journey
tests, each citing its `AC<k>` or `J<n>` and its `TP-` id, titled "J1 …" (a tester records a verdict with a
note and evidence, clears it, and meets `check-changed`), "J2 row …" (a failed issue reads Failed, its
merged fix reads Ready to re-test, a pass reads Passed), "J2 card and issue …" (the board card says Failed
in the release, the issue page shows its verdicts and the must-test switch), "J3 …" (mark in production,
record the smoke test, close with the unpassed list), "J4 …" (a need left behind, the joint step, and
`release-changed` and `release-needs-unmet` reloading the dialog), "AC8 …" (counts and the by-person
summary), "AC9 …" (filters in the address), "AC10 …" (area states and Start testing), "AC11 …" (copy
passed and failed keys) and "AC20 …" (the list shows In production and the counts). They compile (`tsc -b`,
lint) and list; none is run and none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~105k. Floor 25k; skill `fe-react` 8k. TD1's rows 5k; spec `## Experience`, `## Acceptance
criteria` 12k. An existing page test, `src/test/fixtures.ts`, `renderingIntoAnErrorBoundary` and the
router-render helper as patterns ~20k. Ten tests 22k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/TestingJourneys.test.tsx)`;
the list shows every test named above. It runs none.

- It runs beside backend tasks and packages tasks, never beside FE1 or FE2 (D12): `tsc -b` compiles the
  whole tree, and it lands before FE1 starts.
- Drive the screens through the app's router at their routes (the release's page, the board, the list and
  the issue page) and the existing render helper; import no file FE1 or FE2 creates, so the file compiles
  before they exist. Fetch doubles come from `src/test/fixtures.ts` (C1 built the new shapes) and anchor
  path-keyed arms (`/^\/releases\/[^/]+$/`).
- Never build your own `QueryClient`.
- **Read-only from here:** FE1 and FE2 treat these tests as the spec and repair wiring only (a label or a
  role name they chose differently from `## Experience`).
- **Not in Q4:** component tests (FE1, FE2), package tests (Q5), the server.
- **As built (2026-12-22):** `frontend/src/features/releases/TestingJourneys.test.tsx`, 10 tests (`TP-001`–`TP-010`), one per prefix named above; `J2 row` also cites AC5. FE1's `-t` selects six (J1, J2 row, AC8–AC11), FE2's four (J2 card and issue, J3, J4, AC20). AC8–AC11 and AC20 stage the cases' data and assert their worked figures (W-2–W-6, `TC-CLOSE-019`, `TC-CLOSE-031`; TD2 had landed); J1–J4 stage their own. AC8 opens the page twice: V-STATES for the totals, V-PLAIN for By person. `npx tsc -b` and `npm run lint` exit 0; `npx vitest list` on the file prints the 10. **Built and unverified:** none has run, so every path, double and control name in it is untried. The file's header lists the wiring it assumes; the behaviours it fixes are D18. Also edited `docs/agent-context/fe-react.md` (the role's orientation cache), outside this task's one file.

### Q5 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/releaseTesting.acceptance.test.ts` (4 tests: `release show` prints each
issue's state and verdict; `--passed-keys` and `--failed-keys` print the keys in number order;
`release area … --start`; `issue edit --must-test` and `--no-must-test`) and
`packages/mcp/src/releaseTesting.acceptance.test.ts` (5 tests: `tcms_read_release` shows states, verdicts
and keys, `set-area` takes `started`, `tcms_write_issue` takes `mustTest`, the agent context shows a
failed verdict, and no tool records a verdict, marks production, records a smoke test or closes), each
citing `AC21` or the surface spec and its `TP-` id, through the contract's fetch doubles. They build and
list, 9 of them; none is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~65k. Floor 25k; skill `tooling:tool-capability-contract` 8k. TD1's rows 3k; spec `## API
surface` 4k. An existing CLI and MCP release test and `packages/client/src/test/fixtures.ts` as patterns
~12k. Nine tests 8k; read-back 4k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/releaseTesting.acceptance.test.ts && npx vitest list --root mcp src/releaseTesting.acceptance.test.ts)`;
the lists show 4 and 5 tests. It runs none.

- It never runs beside T1 (D12), and builds in the root script's order (`npm run build`), never
  `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates.
- **Read-only from here:** T1 treats these tests as the spec and repairs wiring only.
- **Not in Q5:** the web (Q4), the server, T1's own unit tests.
- **As built (2026-12-22):** `packages/cli/src/releaseTesting.acceptance.test.ts` (4: TP-062 :104, TP-063 :174, TP-064 :229, TP-065 :286) and `packages/mcp/src/releaseTesting.acceptance.test.ts` (5: TP-066 :179, TP-067 :206, TP-068 :239, TP-069 :256, TP-070 :289). Gate green: `npm ci`, `npm run build`, `npm run lint --workspaces`, `vitest list` shows 4 and 5. None was run. Read from the code, not run: TP-069 and TP-070 should pass before T1 (the agent context is passed through, and no such tool exists), as should TP-065's third call (`--summary` alone); the rest need T1. The readings the tests fix are D17.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms release show STACK [VERSION]` prints each issue's state and verdict and takes `--passed-keys` / `--failed-keys`; `tcms release area … --start`; `tcms issue edit KEY --must-test|--no-must-test`; `tcms_read_release` shows states, verdicts and keys, `set-area` takes `started`, `tcms_write_issue` takes `mustTest`, the agent context shows a failed verdict. Q5's 9 acceptance tests pass (AC21 through the contract fixtures), `releaseTesting.test.ts` beside each package's sources covers the branches, and the surface spec lists the change.
**Depends on:** Q5 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~110k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 5k; `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release and issue parts ~22k; `packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts` ~18k; Q5's two files ~4k. Changes 12k; tests 7k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/releaseTesting && npx vitest run --root mcp src/releaseTesting && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`. Do not run the unfiltered suites.

- Yours is the first run of Q5's tests: wiring repairs only, named in `As built`.
- `--passed-keys` prints `PASSED` keys, `--failed-keys` `FAILED` and `RETEST`, comma-separated, in number order.
- No command or tool records a verdict, marks production, records a smoke test or closes; the help says these are done in the web app.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- **Not in T1:** the web app; the server (it binds to the contract); verdicts over MCP (F16).
- **As built (2026-12-22):** Q5's 9 tests passed on their first run, with no wiring repair. CLI: `release show` (test line, note, area state, counts, `--passed-keys` / `--failed-keys`) `packages/cli/src/reads.ts` `releaseShow` and `releaseContents.ts` `printTesting`; `release area … --start` and `issue edit --must-test|--no-must-test` in `writes.ts`. MCP: `contentsAnswer`, `verdictRow`, `verdictDetail`, `needRow.failed` in `packages/mcp/src/reads.ts`; `started` and `mustTest` in `writes.ts`. Shared: `currentVerdict`, `testKeys`, `releaseAreaBody {started}` in `client/src/core/releaseContents.ts`; `mustTest` in the catalogue (`shapes.ts`), its `UNOFFERED` line removed. Surface spec §3.19. Own tests: `releaseTesting.test.ts` beside each package (CLI 17, MCP 6). Gate green: `npm ci`, `npm run build`, lint 0; CLI 4 files / 238 tests (there is no `cli/src/reads.test.ts`, so that filter matches nothing), MCP 2 / 11, client 2 / 10. Also run, because one row of it was edited: `mcp/src/issueNeeds.test.ts`, 9. `gen:tool-scopes` rewrote `gateway/src/tools.generated.json` unchanged. **Built and unverified:** nothing has met a server (B2–B4), the `person-required` refusal among it; the other plans' CLI, MCP and client tests were not run; coverage is G1's. **For G1 and the web:** after a close, `--failed-keys` and `failedKeys` of the closed release name none of the carried issues (they are under `carried`, which `release show` does not print).

### FE1 — the release page: verdicts, states, filters, keys

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1 (without the three steps) and S2 work: a tester records and clears a verdict with note and evidence, sees states, counts, the by-person summary and area states, starts an area, filters by person, area state, result and must-test in the address, toggles must-test and copies passed or failed keys. Q4's "J1 …", "J2 row …", "AC8 …", "AC9 …", "AC10 …" and "AC11 …" tests pass, and component tests of your own cover `testingSummary.ts` and the verdict drawer.
**Depends on:** Q4 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~135k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Data flow` 9k; `ReleaseContentsView.tsx`, `releaseFilters.ts`, `ReleaseDetailPage.tsx`, `api/queries/releases.ts`, `keys.ts`, `MarkdownEditor.tsx`'s props, `lib/labels.ts` ~40k; fixtures 7k; Q4's file ~5k. Drawer and summary 14k; changes 10k; component tests 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/testingSummary src/features/releases/VerdictDrawer && npx vitest run src/features/releases/TestingJourneys.test.tsx -t "J1 |J2 row|AC8 |AC9 |AC10 |AC11 ")`. Do not run the unfiltered suites.

- Yours is the first run of Q4's tests: wiring repairs only, named in `As built`.
- State, result and area-state labels go in `lib/labels.ts` with `satisfies Record<…>`; results are icon and words, never colour alone.
- `testingSummary.ts` is pure: counts per audience, area and owner from the contents (D6).
- A saved verdict updates the row optimistically and rolls back on refusal; `check-changed` keeps what was typed and shows the other verdict.
- Readiness panels are removed from cut and closed releases.
- **Not in FE1:** the production, smoke and close dialogs, the list, issue page and card (FE2); journey tests (Q4); the server.
- **As built (2026-12-22):** S1 (without the three steps) and S2 work on the cut page. Queries `frontend/src/api/queries/releases.ts`: `useTestVerdicts` :358, `useRecordVerdict` :376 and `useClearVerdict` :392 (optimistic row, rolled back on refusal), `useSetMustTest` :411; `keys.testVerdicts` sits under `keys.issue`. In `frontend/src/features/releases/`: `VerdictDrawer.tsx` :46, `ReleaseTestingPanel.tsx` (`CountList` :30, `TestingSummary` :41: counts, areas tested, copy, smoke-test line, blockers, By person), `ReleaseRowTesting.tsx` (result chip, must-test checkbox, Record), pure `testingSummary.ts` (`countStates` :30, `leftOf` :39). The panel is not named `TestingSummary.tsx`: it differs from `testingSummary.ts` only in case. Changed: `ReleaseContentsView.tsx`, `ReleaseContentsRow.tsx`, `ReleaseAreaGroup.tsx`, `releaseFilters.ts` (`state`, `result`, `mustTest` in the address), `ReleaseDetailPage.tsx` (readiness read and drawn for an `OPEN` release only; **In production** and "closed by" in the header), `lib/labels.ts` (`testStateLabels`, `areaTestStateLabels`, `verdictResultLabels`, `checkedSurfaceLabels`, `testMergeWaitingLabels`, `inProductionLabel`). New ids: `ReleaseContents.Counts`, `.SmokeTest`, `.Blocking`, `.BlockingLink`, `.ByPerson`, `.ByPersonButton`, `.ResultChip`, `.RecordButton`, `.AreaStateChip`, `.StartTestingButton`, `.StateFilter`, `.ResultFilter`, `.MustTestFilter`, and `Verdict.*`. Q4's six tests passed on their first run, **no wiring repair**. Three tests of `ReleaseDetailPage.test.tsx` (not a Q file) waited for `Release.Tile.Stories` on a cut or closed release, which no longer has it: they now wait for the header. `releaseFilters.test.ts`'s helper gained the three new filters. Gate: `npm ci`, build and lint clean; `testingSummary` + `VerdictDrawer` 37 passed; `TestingJourneys -t "J1 |J2 row|AC8 |AC9 |AC10 |AC11 "` 6 passed, 4 skipped. Also run: the release, needs-journey, token and query tests (397 passed; the 4 red are FE2's `J2 card and issue`, `J3`, `J4`, `AC20`), `test:smoke` 1798 passed, the packages' `citedFiles` + `tierClaims` 10 passed; branch coverage 95% over the release files this task changed. **Built but unverified:** no server has answered these calls, and the drawer and page have not been seen in a browser. Readings: D22.

### FE2 — production, smoke test, close; list, issue page and card

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S3–S6 and S1's steps work: mark and undo production, record the smoke test, close with blockers, the unpassed list, needs and joint steps; a closed release is read-only with its carried list; the list shows In production and counts; the issue page shows testing and the must-test switch; the card shows Failed. Q4's "J2 card and issue …", "J3 …", "J4 …" and "AC20 …" tests pass, and component tests of your own cover `releaseSteps.ts` and the step dialog.
**Depends on:** Q4 (the tests it turns green), FE1 (queries and the drawer; same tree).
**Budget:** ~135k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Data flow` 9k; plan §2 4k; `ReleaseContentsView.tsx`, `ReleaseListPage.tsx`, `IssueDetailPage.tsx`, `BoardCardFace.tsx`, `cutNeeds.ts`, queries ~40k; fixtures 7k; Q4's file ~5k. Dialog and section 14k; changes 10k; component tests 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/releaseSteps src/features/releases/ReleaseStepDialog src/features/tracker/TestingSection && npx vitest run src/features/releases/TestingJourneys.test.tsx -t "J2 card|J3 |J4 |AC20 ")`. Do not run the unfiltered suites.

- Yours is the first run of Q4's tests for these names: wiring repairs only, named in `As built`.
- `releaseSteps.ts` is pure: blockers and unmet needs for the chosen releases, against §2 (D6); `cutNeeds.ts` gains failed and `PRODUCTION`.
- The dialog sends the unpassed keys it showed and the unmet pairs shown, never a bare yes; on `release-changed` or `release-needs-unmet` it reloads and unticks **Go on without them**.
- Every label goes in `lib/labels.ts`; the smoke test reuses the drawer.
- **Not in FE2:** server code; journey tests (Q4).
- **As built (2026-12-22):** S3–S6 and S1's steps work against the contract's fetch doubles. Pure `frontend/src/features/releases/releaseSteps.ts` (`stepBlockers` :27, `unmetAtStep` :65, `releasesToOffer` :95, `stepInput` :111); `cutNeeds.ts` counts a failed needed issue and treats `PRODUCTION` as past the cut (`isStageBelow`, the one stage order). Components: `ReleaseStepDialog.tsx` :45, `ReleaseStepButtons.tsx` :19 (in `TestingSummary`'s new `steps` slot), `SmokeTestDrawer.tsx` :28, `checkDrawerParts.tsx` (the frame, radios, note and history `VerdictDrawer` now shares), `CarriedList.tsx` :10, `features/tracker/TestingSection.tsx` (`TestingSection` :17, `MustTestSwitch` :96). Queries in `api/queries/releases.ts`: `useStepContents` :337, `useReleaseStep` :352, `useUndoProduction` :378, `useSmokeTests` :394, `useRecordSmokeTest` :410, `useRemoveSmokeTestFile` :429; `keys.smokeTests`. The list's `TestingCounts` `ReleaseListPage.tsx` :419; the card's mark `BoardCardFace.tsx` :246. New ids beside S3's and S4's: `ReleaseStep.Dialog`, `.CancelButton`, `.Refusal`, `.IssueLink`, `.Undo`, `ReleaseContents.CarriedIssueLink`, `.CarriedReleaseLink`, `IssueDetail.TestingHistoryButton`, `Releases.Row.NoTesting`. Files past §3's FE2 row: `releases.ts`, `keys.ts`, `index.ts`, `ReleaseContentsView.tsx`, `ReleaseTestingPanel.tsx`, `VerdictDrawer.tsx`, `CutNeedsLists.tsx`, `lib/labels.ts` (`stepBlockerLabels`), `tracker/RemoveFileButton.tsx` (split, so a smoke-test file uses the same confirmation). `issues.ts`: `useUpdateIssue` rereads releases on `mustTest`. One older test, not a Q one, expected the readiness dash on a closed row (D18(e) removes it): `ReleaseListPage.test.tsx` now asserts its absence. Q4's four tests needed **no wiring repair**. Gate: build and lint clean; `releaseSteps` + `ReleaseStepDialog` + `TestingSection` and the four `TestingJourneys` passed. `J2 card and issue` failed once in the first run, at load average 97, outrunning the 5 s `waitFor` on a cold start; it passed every run after, nothing changed. Also run: all 10 `TestingJourneys` passed, `features/releases|tracker|board`, `api`, `lib`, `app` 2315 passed (before the last focus fix and its test), the packages' `citedFiles` + `tierClaims` 10 passed. **Built but unverified:** no server has answered these calls; no screen has been seen in a browser; coverage is G1's. Readings: D24.

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 043 start` and the fold of `Tcms.Acceptance.043Q1`, `…Q2` and `…Q3` into `backend/tests/Tcms.IntegrationTests/Acceptance/Testing/`, locally these are green: the .NET solution's build with warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. `Status:` records what is built but unverified: J1–J4 proven only by fetch-double RTL tests, never driven against the server, and each telemetry signal (the spans `tracker.release.check`, `tracker.release.production`, `tracker.release.close` and the counters `tcms.tracker.releases.checks`, `closed`, `carried_over`) that no test asserts.
**Depends on:** B4, T1, FE2.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §2, §4, D3–D6, D11 8k; TD1's Definition of Done 3k. The fold 8k. Gate output and the fix loop (12k + 2k × 12) 36k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/043/base PLAN_HEAD=refs/plan-queue/043/head
# after `scripts/plan-integrate.sh 043 start`: fold every Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Testing && for n in 1 2 3; do
  for f in $(find tests/Tcms.Acceptance.043Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Testing/; done
  git rm -rf -q tests/Tcms.Acceptance.043Q$n && rm -rf tests/Tcms.Acceptance.043Q$n; done)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel043)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`. `BASE` is the commit that added
this plan, so the diff also lists files that plans run since then changed; hold the floor to this plan's
files (§3). The fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what
failed, then the whole set once to close. A failure that moves between runs is an isolation or scheduling
defect fixed in the code, never retried until green. In a Q test (folded or not) you repair wiring only,
named in `As built`; a test you believe wrong stays red as a dated `D<n>` with both readings, and the user
resolves it.

- **Not in G1:** feature work, product documentation (DOC1), any hand check: nothing here starts the app,
  a browser or a stack.
- **First (D9):** `scripts/plan-integrate.sh 043 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/043/base` against `refs/plan-queue/043/head`. **Then the fold:** each Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/Testing/` with no assertion changes (a helper-name clash is a rename, never a merge of two bodies), the `QSuiteSetup` shims and the three projects are deleted, and `grep -rn "Acceptance.043Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 043 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release guide in `docs/business-model/` describe verdicts, must-test, area states, production, the smoke test, closing and carry-over, and the CLI and MCP commands, as the code at HEAD does; `docs/deliveries/043-test-and-close-a-release.md` states what people can do now, what works differently (readiness leaves cut and closed releases; failed issues carry over) and which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~110k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k; `docs/business-model/INDEX.md` and the guide ~10k; `docs/features.md` release sections ~8k; code at HEAD ~18k; changes 10k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Verdict*, *Ready to re-test*, *Must-test*, *In production*, *Smoke test* and *Carried over* (2026-12-20) gain their "Called in code".
- Verdicts over MCP and by an assistant are F16's: listed as not delivered here.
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
locally. Nothing here starts until plan 042 is built. None of them starts the app, a browser or a stack:
what no test proves is written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~120k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~130k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~95k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~120k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2 | ~150k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2 | ~85k |
| B3 | `be` | `be-dotnet` | Q2, B2 | Q3 | ~130k |
| Q3 | `qa` | `qa-api-dotnet` | TD1, B1 | B3 | ~110k |
| B4 | `be` | `be-dotnet` | Q3, B3 | Q4, Q5, T1, FE1, FE2 | ~145k |
| Q4 | `fe` | `fe-react` | TD1, C1 | B3, B4, Q5, T1 | ~105k |
| Q5 | `ts` | `tooling-engineer` | TD1, C1 | B3, B4, Q4, FE1, FE2 | ~65k |
| T1 | `ts` | `tooling-engineer` | Q5, C1 | B4, FE1, FE2 | ~110k |
| FE1 | `fe` | `fe-react` | Q4, C1 | B4, T1 | ~135k |
| FE2 | `fe` | `fe-react` | Q4, FE1 | B4, T1 | ~135k |
| G1 | `be` | `be-dotnet` | B4, T1, FE2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D10); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts and Q2 is written beside it; when Q2 and B2 have landed, B3
starts beside Q3. When Q3 and B3 have landed, B4 starts; Q4 (the web journeys) and Q5 (the package tests)
only need TD1 and the contract, so they are written beside B3 and B4, side by side. T1 starts once Q5 has
landed, FE1 once Q4 has landed, and both bind to the contract, not to the server (D13), so they run beside
B4; FE2 follows FE1, and T1 runs beside FE1 and FE2. Q4 never runs beside FE1 or FE2, Q5 never beside T1,
and no two `fe` tasks or two `ts` tasks run together (D12). G1 waits for B4, T1 and FE2, then DOC1.

C1, B1, TD1, TD2, Q1, B2, Q2, Q3, Q4, Q5, T1, FE1 and FE2 have landed; every other task is live.

---

### B3 — testing on the reads (be-dotnet, be)

````
Depends on: Q2, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/043-test-and-close-a-release.md: testing on the reads.

Deliverable: `getReleaseContents` carries the areas' states, the counts, the smoke test and the carried list beside B2's per-issue fields; `listReleases` and `getRelease` carry production and counts; the issue detail carries `mustTest` and `verdicts`; board cards carry `failedIn`; the agent context carries `failedVerdict`. `TestingReadsTests.cs` in `tests/Tcms.Tracker.UnitTests/Releases/` covers the area-state rule, the counts and the failed mark branch by branch. Q2's acceptance tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## API surface`, `## Data flow`.
2. The plan: §2, D11, task B3.
3. `backend/src/Tcms.Tracker/Releases/ReleaseContentsReader.cs`, `ReleaseService.cs`; `Issues/IssueViews.cs`; `Boards/`; `Agent/AgentContextService.cs`.
4. `backend/tests/Tcms.Acceptance.043Q2/` (the tests you turn green; read-only).
5. The plan's "Close-out — every task".

Build:
- One query for the latest check per issue of a release, never one per issue; the same for the board's page of cards.
- `failedIn` and `failedVerdict`: the issue's newest check is `FAIL` and the issue is not `DONE` kind.
- Board: a failed Working card of a cut release is already listed (plan 037 lists non-done cards whatever their release).
- Not in B3: writes, the steps (B4), screens.

Traps:
- Areas with no `release_area` row (a corrected area) still get a `ReleaseArea` entry with a state.
- The smoke test and the carried list are read here and produced by B4: Q3 tests them, not Q2.
- Q2's 6 tests arrange through B2's operations (verdicts, must-test, `started`, part moves), so a refusal while
  arranging is behaviour, not wiring. The harness clock stands still and several checks share one `created_at`:
  the latest check is the one with the highest id. TP-040 reads `verdicts` with a CI and an assistant token.
- Design the `TestingReadsTests` branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q3 is written beside you in its own project, outside Tcms.slnx: leave tests/Tcms.Acceptance.043Q3 alone.
- C1's contract (D16 d): on an `OPEN` release `ReleaseContents.testing` is all zero, `releaseAreas` empty and
  `Release` / `ReleaseSummary.testing` null; `smokeTest` is null whenever the release is not in production.
- B1 left constants for you to replace: `carried`, `smokeTest`, `productionAt`, `productionBy`, `closedBy`,
  `testing` and the area `testState` (`ReleaseContentsReader`, `ReleaseAreaService`, `ReleaseService.ViewOf`
  and `SummaryOf`), `verdicts` (`IssueViews`), `failedIn` (`Boards/ProjectCards.cs`), `failedVerdict`
  (`AgentContextService`). `mustTest`, `status`, `mergeWaiting` and `closedAt` already serve the stored
  value (D19). `NeedLink.failed` is B4's.
- B2 landed (D25, its `As built`): reuse `ReleaseCheckQueries` (`CurrentVerdictsAsync`, `VerdictsOf`),
  `TestStateRules.StateOf` with `LatestCheck`, and `ReleaseCheck.Outcome` / `.Surface`. `ReleaseContentsReader`
  already serves each issue's `testState` and `verdict` and the area's `startedAt`; the area `testState` is still
  `TO_DO` there and in `ReleaseAreaService`. The full `TestVerdict` with files is assembled in
  `TestVerdictService.HistoryAsync` (private): `IssueViews` needs the same shape across releases, so move it
  where both can call it, with `CheckFiles.OfChecksAsync` and the now public `IssueFiles.ViewsAsync`.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~TestingReads"
  dotnet test tests/Tcms.Acceptance.043Q2
Do not run the unfiltered suites.

Commit: `feat(releases): testing on the release, issue, board and agent reads (043 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — in production, the smoke test, closing (be-dotnet, be)

````
Depends on: Q3, B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/043-test-and-close-a-release.md: in production, the smoke test, closing.

Deliverable: `markInProduction`, `unmarkInProduction`, `recordSmokeTest`, `listSmokeTests`, the smoke-test file routes and `closeRelease` work per plan §2, joint steps included; closing carries failed and ready-to-re-test issues to the open release; `NeedCheck` has the `PRODUCTION` stage and failed-is-behind, also at the cut; the counters `tcms.tracker.releases.closed` and `carried_over` count (name them in As built); `ReleaseStepRulesTests.cs` and `NeedStageTests.cs` in `tests/Tcms.Tracker.UnitTests/Releases/` cover the blocker order, the unmet-needs rule and the stage rule branch by branch. Q3's acceptance tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Data flow`, `## Error handling`, `## API surface`.
2. The plan: §2, D11, task B4.
3. `backend/src/Tcms.Tracker/Releases/NeedCheck.cs`, `ReleaseCutService.cs`, `ReleaseMembership.cs`, `TestStateRules.cs`.
4. `backend/tests/Tcms.Acceptance.043Q3/` (the tests you turn green; read-only).
5. The plan's "Close-out — every task".

Build:
- Every step is person-only and locks its releases `FOR UPDATE` in id order.
- Close writes nothing until every release passed every check (§2); carried issues are moved through plan 041's membership write, with `issue.carried_over` history.
- The smoke test current row is the newest one with `created_at >= production_at`; `replaces` names it.
- Not in B4: screens, CLI, MCP.

Traps:
- `release_check.created_at` comes from `TimeProvider`, never the column default: a re-test is told by comparing it with `status_entered_at`, and the harness clock is not the database's.
- CI holds no `project:contribute` and the spec still answers it `403 person-required`: check for a person before the permission (test plan OQ2).
- Plan 041's `Cut/` and 042's `Needs/` tests are regressions this change can cause; G1 runs them, so change no behaviour they pin beyond failed-is-behind.
- A carried `FAILED` issue has its `release_included_at` cleared; a carried `RETEST` keeps it.
- The cut's failed rule needs the reader plan 042 built to load latest checks.
- `uq_release_open_per_stack` is untouched: closing opens no release.
- Design the step-rule and stage tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q4 and Q5 are written beside you in their own trees (frontend and packages): touch nothing there.
- Q3 landed (D23, its `As built`): each step locks the release row, against a verdict's `FOR NO KEY UPDATE`,
  before it reads anything it decides on (TP-057 queues both writes behind a held lock); each step's audit row
  targets the release and carries the project; a joint refusal's `detail` names stack and version.
- From B1: `NeedLink.failed` is the constant `false` in `Issues/IssueNeeds.cs`; `NeedStage.PRODUCTION` is in
  the contract and `NeedCheck.StageOf` does not produce it.
- Remove your "stubbed until" rows in `tests/Tcms.ContractTests` (D19): the `StubbedUntilPlan043B4` array
  (`ContractParameterBindingTests.cs`), the constant and its eight rows
  (`ContractConventionTests.Pairing.cs`, pinned both ways), and the stubbed set is empty again
  (`ContractRouteTableTests.cs`).
- B2 landed (D25, its `As built`): `ProblemResults.PersonRequired()` and `CheckChanged()` exist;
  `TestVerdictService.OnReleaseAsync` is the reach, person, permission order. `TrackerTelemetry.ReleaseChecks`
  counts with `KindTag` / `ResultTag`; add `smoke` beside `VerdictKind`. `ReleaseCheck.Behaviour.cs` has only
  the `Verdict` factory. `CheckFiles.RowsOf` reaches verdict files only (it filters on the issue), so the smoke
  test's file routes need their own query; a smoke file must stay off the issue paths. The stubbed count in
  `ContractRouteTableTests.cs` is 7 now.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~ReleaseStepRules|FullyQualifiedName~NeedStage"
  dotnet test tests/Tcms.Acceptance.043Q3
  dotnet test tests/Tcms.ContractTests
Do not run the unfiltered suites.

Commit: `feat(releases): in production, smoke test, close and carry-over (043 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B4, T1, FE2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/043-test-and-close-a-release.md: the whole set, once.

Deliverable: after `scripts/plan-integrate.sh 043 start` and the fold of Tcms.Acceptance.043Q1, …Q2 and …Q3
into backend/tests/Tcms.IntegrationTests/Acceptance/Testing/, locally these are green: the .NET build with
warnings as errors and every test project (the folded acceptance tests included), the frontend build,
lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack. Branch coverage
≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line by line.
Status records what is built but unverified: J1–J4 proven only by fetch-double RTL tests, never driven
against the server, and each telemetry signal (the spans tracker.release.check, tracker.release.production
and tracker.release.close, the counters tcms.tracker.releases.checks, closed and carried_over) that no
test asserts.

First (D9): `scripts/plan-integrate.sh 043 start`. It records this plan's own diff as refs/plan-queue/043/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 043 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/043/base against refs/plan-queue/043/head, never against HEAD: after the merge HEAD holds other plans' files.
Then the fold, before any test runs: each Q project's tests and helpers move to
backend/tests/Tcms.IntegrationTests/Acceptance/Testing/ — a move, no assertion changes — and the
QSuiteSetup shims and the three projects are deleted. A helper-name clash is a rename, never a merge of
two bodies. `grep -rn "Acceptance.043Q" backend` finds nothing afterwards.
Last, after your commit: `scripts/plan-integrate.sh 043 done`.

Read, in this order:
1. CLAUDE.md (Commands).
2. docs/specs/parallel-work-rules.md: "Plans in parallel", "Tests one task ahead of the code".
3. The plan: §2, §4, D3–D6, D11, task G1 (its gate commands).
4. TD1's Definition of Done in docs/test-plans/043-test-and-close-a-release.md.
5. The plan: "Close-out — every task".

Traps:
- The frontend gate is `npm run build`, never `tsc --noEmit`; lint is 0 warnings.
- A render that trips an error boundary fails a Vitest test unless it says why; never build a QueryClient.
- The packages build order is client → cli → mcp (`npm run build`).
- A change to openapi.yaml regenerates all three copies.
- Never run the whole set to check one fix.
- `TestingJourneys.test.tsx` passed 10 of 10 after FE2. Its `J2 card and issue` failed once at load average 97,
  the first test of a cold run outrunning the 5 s `waitFor`: if it moves like that in the whole set, it is a
  cold-start scheduling defect to fix in the code or the harness, never to retry until green.
- In a Q test you repair wiring only, named in As built; a test you believe wrong stays red as a dated
  D<n> with both readings.
- Check nothing by hand: no app, browser or stack is started; what no test proves goes in Status as built
  but unverified.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
run the commands in task G1's block, then the coverage figures it names. Fix what you find by the fix
loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the
whole set once to close; a failure that moves between runs is fixed in the code, never retried until
green. A failure may belong to any earlier task.

Commit: `test: whole set for testing and closing a release (043 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/043-test-and-close-a-release.md: the documentation and the delivery note.

Deliverable: `docs/features.md` and the release guide in `docs/business-model/` describe verdicts, must-test, area states, production, the smoke test, closing and carry-over, and the CLI and MCP commands, as the code at HEAD does; `docs/deliveries/043-test-and-close-a-release.md` states what people can do now, what works differently (readiness leaves cut and closed releases; failed issues carry over) and which acceptance criteria were not delivered.

First (D9): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. `docs/business-model/INDEX.md`, the release guide, `docs/features.md`.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md` (purpose only, never evidence).
3. The plan: every `As built` note, task DOC1.
4. The plan's "Close-out — every task".

Build:
- Glossary rows *Verdict*, *Ready to re-test*, *Must-test*, *In production*, *Smoke test* and *Carried over* (2026-12-20) gain their "Called in code".
- Verdicts over MCP and by an assistant are F16's: listed as not delivered here.
- Not in DOC1: code.

Traps:
- Document what landed, from the code, not the plan.

Gate: own tests — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

Commit: `docs: test and close a release (043 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
