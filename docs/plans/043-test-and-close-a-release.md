# 043 — Test and close a cut release — plan (2026-12-20)

**Goal:** A tester records passed, failed or not tested on each issue of a cut release, with a note,
evidence and what was checked; a failure sends the issue back to Working; the release is marked in
production, smoke tested and closed, and closing carries what still fails to the next release. Spec:
`docs/specs/2026-12-20-test-and-close-a-release-design.md` (system plan 024, F10).

**Status:** Nothing built; nothing is built but unverified. Re-planned 2026-12-22 to plan format v7 (D11).
**Runs after plan 042** (D8): Plan Queue starts it when that plan merges, beside plan 050. Next after
that: C1 and B1, with TD1 and TD2 beside them, then Q1. Every acceptance test is unwritten.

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

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/043-test-and-close-a-release.md` has a `TP-` scenario for each of AC1–AC23, each bound to its executor (Q1, Q2 and Q3 for the API-observable ones, by the task that builds the behaviour; B2, B3 and B4 for the state, area-state, blocker and need tables as unit tests; Q4 for the page criteria AC8–AC11, AC20 and J1–J4; Q5 for AC21's CLI and MCP half), the harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k. Plan §2, §4 6k. `backend/tests/Tcms.IntegrationTests/Harness/` and `Acceptance/Cut/` ~8k. Plan created 4k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- One scenario per criterion at least; the state, area, blocker, carry-over and unmet tables of §2 get their own rows.
- **Not in TD1:** cases (TD2) and tests (Q1–Q5, B2–B4, T1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/043-test-and-close-a-release.md` holds a case for every one of AC1–AC23 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-test-and-close-a-release-design.md AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~95k. Floor 25k; skill 8k. TD1 ~7k; spec `## Data flow`, `## Error handling`, `## Acceptance criteria`, `## Experience` ~16k; suite 10k; read-back 7k; churn ×1.2.
**Gate: none** — a suite of documents.

- Worked examples: every row of the test-state and area-state tables; a story with a must-test task; a fail on a Done and on a Working issue; a clear after two fails; review-to-close refusing a pass; a close with one failed, one ready-to-re-test, one to-test and one not-tested issue, naming where each ends; a need left behind at production and at close; two releases closed together; a carried-over issue failed again in the next cut.
- **Not in TD2:** automation.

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

Every task is live.

---

### C1 — the contract: verdicts, the steps, testing on every read (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/043-test-and-close-a-release.md: the contract: verdicts, the steps, testing on every read.

Deliverable: `docs/specs/openapi.yaml` carries the spec's `## API surface`: the ten new operations, the shared schemas, and the changed members on `ReleaseContents`, `ReleaseArea`, `ReleaseIssue`, `ReleaseAreaInput`, `Release`, `ReleaseSummary`, the issue detail, create and update, board cards, the agent context, `NeedStage` and `NeedLink`. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## API surface`, `## Error handling`.
2. The plan: §2 (names), task C1.
3. `docs/specs/openapi.yaml`: the release, issue, board-card, issue-attachment and agent-context sections, and the `NeedStage` schema plan 042 added.
4. `frontend/src/test/fixtures.ts`, `packages/client/src/test/fixtures.ts`, both `contractBodies.ts`.
5. The plan's "Close-out — every task".

Build:
- Every new schema and inline object has its `required` array; nullable response members are required and nullable; optional request members (`?` in the spec) are not required.
- Each person-only operation documents `403 person-required`; each operation lists its `409` and `422` types from §2.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- Not in C1: server code (B1–B4), CLI and MCP surface (T1), screens (FE1, FE2).

Traps:
- Without `backend/db/migrations/V*__issue_dependency.sql`, stop with `PLAN_QUEUE: BLOCKED plan 042 is not built`.
- `contractBodies.ts` has a marked region byte-identical in both copies: edit one, edit both.
- A schema called `Verdict` or `ReleaseVerdict` collides with readiness and review schemas: use §2's names.

Gate: own tests — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/tracker src/features/board)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

Commit: `feat(contract): verdicts, production, smoke test and close (043 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V28, scaffolded entities, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/043-test-and-close-a-release.md: V28, scaffolded entities, contract models, 501 stubs.

Deliverable: `backend/db/migrations/V28__release_testing.sql` creates the spec's `## Data model` and applies after `V27`; `release_check` is forced-RLS, passes `SchemaConventionTests` and refuses a fail with no note and a smoke result `NOT_TESTED` (a test in `Schema/`); `AttachmentOwner.ReleaseCheck` equals the column check; the C# models are regenerated; the new operations answer `501`; new response members serve empty values (`testing` all zero); the build is green.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` and `.claude/rules/data/` if present.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Data model`.
3. The plan: §2, D1, D2, task B1.
4. `backend/db/migrations/V17__issue_media.sql`, `V*__release_cut.sql`, `V*__issue_dependency.sql`.
5. `backend/src/Tcms.Storage/AttachmentOwner.cs` and its extension and test.
6. The plan's "Close-out — every task".

Build:
- First: without `backend/db/migrations/V*__issue_dependency.sql`, stop with D1's `BLOCKED` line.
- `release_check`'s three CHECKs (spec `## Data model`): result values by kind, `checked` set exactly for an issue's `PASS`/`FAIL`, note required for `FAIL` and `NOT_TESTED`; `release` CHECK `production_at IS NULL OR status <> 'OPEN'`.
- Entities through `tools/scaffold.sh`, never by hand; `AttachmentOwner` gains `ReleaseCheck` and a `ForDraft`-claimable column value `RELEASE_CHECK`.
- The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains `release_check` and the new columns.
- Not in B1: behaviour (B2–B4).

Traps:
- A `CHECK` widening must drop and re-add the existing `attachment_owner_type_check`, as `V17` did.
- `release_check.issue_id` null is the smoke test: index and policy must cover null rows.

Gate: own tests — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

Commit: `feat(db): release_check, production mark, must-test (043 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/043-test-and-close-a-release.md: the test plan.

Deliverable: `docs/test-plans/043-test-and-close-a-release.md` has a `TP-` scenario for each of AC1–AC23, each bound to its executor (Q1, Q2 and Q3 for the API-observable ones, by the task that builds the behaviour; B2, B3 and B4 for the state, area-state, blocker and need tables as unit tests; Q4 for the page criteria AC8–AC11, AC20 and J1–J4; Q5 for AC21's CLI and MCP half), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Acceptance criteria`, `## Testing`, `## API surface`.
2. The plan: §2, §4, task TD1.
3. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`.
4. The plan's "Close-out — every task".

Build:
- One scenario per criterion at least; the state, area, blocker, carry-over and unmet tables of §2 get their own rows.
- Not in TD1: cases (TD2) and tests (Q1–Q5, B2–B4, T1, FE1, FE2).

Traps:
- Evidence up to 100 MB is F2's, already tested there: test that a verdict claims and serves a file, not the limit again.

Gate: none — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

Commit: `docs(test-plan): test and close a release (043 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/043-test-and-close-a-release.md: the test cases.

Deliverable: `docs/test-cases/043-test-and-close-a-release.md` holds a case for every one of AC1–AC23 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-test-and-close-a-release-design.md AC<k>` and its `TP-` row, with worked examples as literals.

Read, in this order:
1. `docs/test-plans/043-test-and-close-a-release.md`.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Data flow`, `## Error handling`, `## Acceptance criteria`, `## Experience`.
3. The plan: §2, task TD2.
4. The plan's "Close-out — every task".

Build:
- Worked examples: every row of the test-state and area-state tables; a story with a must-test task; a fail on a Done and on a Working issue; a clear after two fails; review-to-close refusing a pass; a close with one failed, one ready-to-re-test, one to-test and one not-tested issue, naming where each ends; a need left behind at production and at close; two releases closed together; a carried-over issue failed again in the next cut.
- Not in TD2: automation.

Traps:
- Expected values are literals in the cases, never a formula the test recomputes.

Gate: none — a suite of documents.

Commit: `docs(test-cases): test and close a release (043 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests: verdicts, evidence, must-test, Start testing (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/043-test-and-close-a-release.md (skills include
`qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.043Q1/, a temporary project, holds acceptance tests in the
namespace Tcms.IntegrationTests.Acceptance.Testing for what B2 builds, each citing its AC<k> and TP- id:
AC1, AC2, AC3, AC4 (verdicts, clearing and must-test), AC5 (the move back to Working), AC6, AC10 (Start
testing makes the person the owner), AC11 (the contents carry each issue's state and verdict), AC12, AC21
(the API half: state and verdict per issue, must-test, started), AC22 (verdicts, evidence and the release
reads) and AC23 (the issue history rows). They build and list; none is run and none asserts 501 or the
not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D11, task Q1.
4. docs/test-plans/043-test-and-close-a-release.md, and docs/test-cases/043-test-and-close-a-release.md if it has landed.
5. The spec: `## Acceptance criteria`, `## API surface`, `## Error handling`.
6. backend/tests/Tcms.IntegrationTests/Harness/, Acceptance/Cut/ and Acceptance/Media/ as patterns.
7. The plan: "Close-out — every task".

Classes: VerdictTests (AC1, AC3, AC4, AC22, AC23), VerdictEvidenceTests (AC2), FailedIssueTests (AC5's
move back to Working, AC6, AC11), MustTestAndStartTests (AC10's Start testing, AC12, AC21's API half).

Traps:
- The project references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, holds one QSuiteSetup
  ([SetUpFixture] calling new SuiteSetup().StartAsync() and StopAsync()), keeps its helpers inside the
  project named Verdict…, is not in Tcms.slnx, and writes nothing under Harness/.
- If the harness has no build output, build tests/Tcms.IntegrationTests once; never Tcms.slnx.
- Expected values are the literals of TD2's cases (spec and plan §2's tables where TD2 has not landed),
  never computed by a copy of TestStateRules.
- A cut release is made through cutRelease, never by seeding rows.
- A session and an API token are different fixtures: check which one each client uses. Every person-only
  write B2 builds is refused for an assistant token and a CI token and allowed for a Member's session.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B2 is the first run. AC5's card, AC7, AC8, AC10's area states, AC20's counts and
  AC21's agent context are Q2's; the steps are Q3's; UI is Q4's; packages are Q5's.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.043Q1 --no-dependencies
  dotnet test tests/Tcms.Acceptance.043Q1 --no-build --list-tests
The list shows every test the classes above name. Run none of them.

Commit: `test(releases): acceptance tests for verdicts, evidence, must-test and Start testing (043 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — verdicts, their files, must-test and Start testing (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/043-test-and-close-a-release.md: verdicts, their files, must-test and Start testing.

Deliverable: `recordTestVerdict`, `clearTestVerdict` and `listTestVerdicts` work per plan §2, move the issue's status as its table says, claim and serve their files through the issue attachment paths; `mustTest` is written with history and the person rule; `setReleaseArea` takes `started`; each `ReleaseIssue` in the contents and in the verdict's answer carries `status`, `mustTest`, `testState` and the latest `verdict`; `TestStateRules` passes §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/TestStateRulesTests.cs`; the counter `tcms.tracker.releases.checks` counts (name it in As built). Q1's acceptance tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` if present.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Data flow`, `## Error handling`, `## API surface`.
3. The plan: §2, D11, task B2.
4. `backend/src/Tcms.Tracker/Attachments/IssueFiles.cs`, `IssueAttachmentService.cs`; `Workflow/`; `Releases/`; `Issues/IssueWriteService.cs`.
5. `backend/tests/Tcms.Acceptance.043Q1/` (the tests you turn green; read-only).
6. The plan's "Close-out — every task".

Build:
- The record transaction: release row locked (`CUT` else `release-not-cut`/`release-frozen`), issue in the counted set, latest check id equals `replaces`, add, claim drafts named in the note, move the status, history `issue.tested`, audit.
- `CheckFiles`: the issue attachment `GET …/content` and `DELETE` also resolve files of that issue's checks (not listed among its files); `DELETE` refused `release-frozen` once closed, else F2's uploader-or-Manager rule.
- `mustTest`: any `issue:write` sets it; clearing it on an issue of a cut release with an API token is `403 person-required`.
- The per-issue fields are added to `ReleaseContentsReader` here, the latest checks in one query; area states, counts, smoke test and carried stay empty for B3.
- Not in B2: the reads (B3), production, smoke test, close (B4).

Traps:
- Repository reads need a transaction, or RLS returns no rows.
- `release_included_at` must survive a fail: the mover keeps a cut release's membership (F4, D31); do not call exclude.
- Claim with F2's one conditional `UPDATE`; a note naming someone else's draft is left alone.
- Design the `TestStateRules` unit tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q2 is written beside you in its own project, outside Tcms.slnx: leave tests/Tcms.Acceptance.043Q2 alone.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~TestStateRules"
  dotnet test tests/Tcms.Acceptance.043Q1
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(releases): verdicts, evidence, must-test and area start (043 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — API acceptance tests: the testing reads (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/043-test-and-close-a-release.md (skills include
`qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.043Q2/, a temporary project, holds acceptance tests in the
namespace Tcms.IntegrationTests.Acceptance.Testing for what B3 builds, each citing its AC<k> and TP- id:
AC5 (the board card's failedIn), AC7 (the issue detail's verdicts, and the agent context's failedVerdict),
AC8 (the counts, in total and per audience and area), AC10 (the area states To do, In test and Tested),
AC20 (the passed, failed and left counts on listReleases and getRelease) and AC21 (the agent context's
failed verdict). They build and list; none is run and none asserts 501 or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D11, task Q2.
4. docs/test-plans/043-test-and-close-a-release.md, and docs/test-cases/043-test-and-close-a-release.md if it has landed.
5. The spec: `## Acceptance criteria` AC5, AC7, AC8, AC10, AC20, AC21; `## API surface`.
6. backend/tests/Tcms.Acceptance.043Q1/ (if it has landed) and backend/tests/Tcms.IntegrationTests/Harness/ as patterns.
7. The plan: "Close-out — every task".

Classes: TestingReadTests (AC8, AC10, AC20's counts), FailedMarkTests (AC5's card, AC7, AC21's agent
context).

Traps:
- Same project shape as Q1; helpers named Read…; never touch tests/Tcms.Acceptance.043Q1.
- A verdict is set up through the HTTP operation B2 builds, never by seeding rows; a cut release through
  cutRelease.
- Expected values are the literals of TD2's cases (spec and plan §2's tables where TD2 has not landed).
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B3 is the first run. The production mark on the list is Q3's; UI is Q4's.
- B2 is written beside you: leave every file outside tests/Tcms.Acceptance.043Q2 alone.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.043Q2 --no-dependencies
  dotnet test tests/Tcms.Acceptance.043Q2 --no-build --list-tests
The list shows every test the classes above name. Run none of them.

Commit: `test(releases): acceptance tests for the testing reads (043 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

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
- Design the `TestingReadsTests` branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q3 is written beside you in its own project, outside Tcms.slnx: leave tests/Tcms.Acceptance.043Q3 alone.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~TestingReads"
  dotnet test tests/Tcms.Acceptance.043Q2
Do not run the unfiltered suites.

Commit: `feat(releases): testing on the release, issue, board and agent reads (043 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q3 — API acceptance tests: production, the smoke test, closing, needs (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q3 of docs/plans/043-test-and-close-a-release.md (skills include
`qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.043Q3/, a temporary project, holds acceptance tests in the
namespace Tcms.IntegrationTests.Acceptance.Testing for what B4 builds, each citing its AC<k> and TP- id:
AC4 (the steps are person-only), AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20 (In production on the
list), AC22 (the steps refuse another company's release) and AC23 (the carry-over history and the audit
rows), plus a verdict racing a close. They build and list; none is run and none asserts 501 or the
not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D11, task Q3.
4. docs/test-plans/043-test-and-close-a-release.md, and docs/test-cases/043-test-and-close-a-release.md if it has landed.
5. The spec: `## Acceptance criteria`, `## API surface`, `## Error handling`.
6. backend/tests/Tcms.IntegrationTests/Harness/, Acceptance/Cut/ (and Acceptance/Needs/ if plan 042 has built it) as patterns.
7. The plan: "Close-out — every task".

Classes: ProductionAndCloseTests (AC4, AC13–AC18, AC20's In production, AC22, AC23, and the race),
NeedsAtStepTests (AC19).

Traps:
- Same project shape as Q1; helpers named Step…; never touch the other Q projects.
- Every step is refused for an assistant token and a CI token and allowed for a Member's session.
- A verdict racing a close: the verdict gets 422 release-frozen or lands before it, never after.
- A cut release is made through cutRelease and a verdict through the operation B2 builds, never by
  seeding rows.
- Expected values are the literals of TD2's cases (spec and plan §2's tables where TD2 has not landed).
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B4 is the first run. Verdicts and reads are Q1's and Q2's; UI is Q4's; packages
  are Q5's.
- B3 is written beside you: leave every file outside tests/Tcms.Acceptance.043Q3 alone.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.043Q3 --no-dependencies
  dotnet test tests/Tcms.Acceptance.043Q3 --no-build --list-tests
The list shows every test the classes above name. Run none of them.

Commit: `test(releases): acceptance tests for production, the smoke test and closing (043 Q3)`.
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
- Plan 041's `Cut/` and 042's `Needs/` tests are regressions this change can cause; G1 runs them, so change no behaviour they pin beyond failed-is-behind.
- A carried `FAILED` issue has its `release_included_at` cleared; a carried `RETEST` keeps it.
- The cut's failed rule needs the reader plan 042 built to load latest checks.
- `uq_release_open_per_stack` is untouched: closing opens no release.
- Design the step-rule and stage tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q4 and Q5 are written beside you in their own trees (frontend and packages): touch nothing there.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~ReleaseStepRules|FullyQualifiedName~NeedStage"
  dotnet test tests/Tcms.Acceptance.043Q3
Do not run the unfiltered suites.

Commit: `feat(releases): in production, smoke test, close and carry-over (043 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q4 — web journey tests: J1–J4 and the page criteria (fe-react, fe)

````
Depends on: TD1, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task Q4 of docs/plans/043-test-and-close-a-release.md.

Deliverable: frontend/src/features/releases/TestingJourneys.test.tsx holds Vitest + RTL journey tests, each
citing its AC<k> or J<n> and its TP- id, titled "J1 …" (a tester records a verdict with a note and
evidence, clears it, and meets check-changed), "J2 row …" (a failed issue reads Failed, its merged fix
reads Ready to re-test, a pass reads Passed), "J2 card and issue …" (the board card says Failed in the
release, the issue page shows its verdicts and the must-test switch), "J3 …" (mark in production, record
the smoke test, close with the unpassed list), "J4 …" (a need left behind, the joint step, and
release-changed and release-needs-unmet reloading the dialog), "AC8 …" (counts and the by-person
summary), "AC9 …" (filters in the address), "AC10 …" (area states and Start testing), "AC11 …" (copy
passed and failed keys) and "AC20 …" (the list shows In production and the counts). They compile and
list; none is run and none asserts a placeholder.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules the suites enforce").
2. The plan: D11, D12, task Q4.
3. docs/test-plans/043-test-and-close-a-release.md, and docs/test-cases/043-test-and-close-a-release.md if it has landed.
4. The spec: `## Experience` (S1–S6, J1–J4), `## Acceptance criteria` AC8–AC11, AC20.
5. An existing page test (frontend/src/features/releases/ReleaseDetailPage.test.tsx), src/test/fixtures.ts
   and the router-render helper it uses, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You run beside backend and packages tasks only, never beside FE1 or FE2: tsc -b compiles the whole tree.
- Drive the screens through the app's router at their routes (the release's page, the board, the release
  list and the issue page) with the existing render helper; import no file FE1 or FE2 creates, so the file
  compiles before they exist.
- Fetch doubles come from src/test/fixtures.ts (C1 built the new shapes); anchor path-keyed arms
  (/^\/releases\/[^/]+$/) so a sub-resource is not caught by a prefix.
- Never build your own QueryClient; a render into an error boundary needs renderingIntoAnErrorBoundary().
- Titles start with "J1 ", "J2 row", "J2 card", "J3 ", "J4 ", "AC8 ", "AC9 ", "AC10 ", "AC11 ", "AC20 ":
  FE1 and FE2 select their tests by those prefixes.
- You run none of them: FE1 turns J1, J2 row, AC8–AC11 green, FE2 the rest.
- Touch only this one file.

Gate: own tests
  (cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/TestingJourneys.test.tsx)
The list shows every test named above. Run none of them.

Commit: `test(web): journey tests for testing and closing a release (043 Q4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q5 — package acceptance tests: the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: TD1, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task Q5 of docs/plans/043-test-and-close-a-release.md.

Deliverable: packages/cli/src/releaseTesting.acceptance.test.ts (4 tests: release show prints each issue's
state and verdict; --passed-keys and --failed-keys print the keys in number order; release area … --start;
issue edit --must-test and --no-must-test) and packages/mcp/src/releaseTesting.acceptance.test.ts (5
tests: tcms_read_release shows states, verdicts and keys, set-area takes started, tcms_write_issue takes
mustTest, the agent context shows a failed verdict, and no tool records a verdict, marks production,
records a smoke test or closes), each citing AC21 or the surface spec and its TP- id, through the
contract's fetch doubles. They build and list, 9 of them; none is run.

Read, in this order:
1. CLAUDE.md ("Commands", the packages lines).
2. The plan: D11, D12, task Q5.
3. docs/test-plans/043-test-and-close-a-release.md, and docs/test-cases/043-test-and-close-a-release.md if it has landed.
4. The spec: `## API surface` (Consumers), `## Acceptance criteria` AC21.
5. An existing CLI and MCP release test and packages/client/src/test/fixtures.ts, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You never run beside T1; build with `npm run build` in packages/, never `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates, so the files compile before it exists.
- You run none of them: T1 is the first run.
- Touch only these two files.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/releaseTesting.acceptance.test.ts && npx vitest list --root mcp src/releaseTesting.acceptance.test.ts)
The lists show 4 and 5 tests. Run none of them.

Commit: `test(cli,mcp): acceptance tests for release testing states, keys and must-test (043 Q5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: Q5, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/043-test-and-close-a-release.md: the CLI and the MCP server.

Deliverable: `tcms release show STACK [VERSION]` prints each issue's state and verdict and takes `--passed-keys` / `--failed-keys`; `tcms release area … --start`; `tcms issue edit KEY --must-test|--no-must-test`; `tcms_read_release` shows states, verdicts and keys, `set-area` takes `started`, `tcms_write_issue` takes `mustTest`, the agent context shows a failed verdict. Q5's 9 acceptance tests pass (AC21 through the contract fixtures), `releaseTesting.test.ts` beside each package's sources covers the branches, and the surface spec lists the change.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## API surface` (Consumers).
2. The plan: §2, D11, D13, task T1.
3. `packages/cli/src/reads.ts`, `writes.ts`; `packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts`.
4. `packages/cli/src/releaseTesting.acceptance.test.ts`, `packages/mcp/src/releaseTesting.acceptance.test.ts` (the tests you turn green; read-only).
5. The plan's "Close-out — every task".

Build:
- `--passed-keys` prints `PASSED` keys, `--failed-keys` `FAILED` and `RETEST`, comma-separated, in number order.
- No command or tool records a verdict, marks production, records a smoke test or closes; the help says these are done in the web app.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- Not in T1: the web app; the server (you bind to the contract, B4 may still be running); verdicts over MCP (F16).

Traps:
- `npm run build`, never `--workspaces`: it builds cli against a stale client.
- Design your own `releaseTesting.test.ts` files branch by branch (the 80% floor is G1's to measure);
  measure no coverage here.
- Another task may be running in frontend/ or backend/: touch only packages/ and the surface spec.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/releaseTesting && npx vitest run --root mcp src/releaseTesting && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)
Do not run the unfiltered suites.

Commit: `feat(cli,mcp): release testing states, keys and must-test (043 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the release page: verdicts, states, filters, keys (fe-react, fe)

````
Depends on: Q4, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/043-test-and-close-a-release.md: the release page: verdicts, states, filters, keys.

Deliverable: Spec screens S1 (without the three steps) and S2 work: a tester records and clears a verdict with note and evidence, sees states, counts, the by-person summary and area states, starts an area, filters by person, area state, result and must-test in the address, toggles must-test and copies passed or failed keys. Q4's "J1 …", "J2 row …", "AC8 …", "AC9 …", "AC10 …" and "AC11 …" tests pass, and component tests of your own cover `testingSummary.ts` and the verdict drawer.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. `CLAUDE.md` (Frontend), `.claude/rules/fe-react/` if present.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Experience`, `## Data flow`.
3. The plan: §2, D11, D12, D13, task FE1.
4. `frontend/src/features/releases/TestingJourneys.test.tsx` (the tests you turn green; read-only).
5. `frontend/src/features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `ReleaseDetailPage.tsx`; `components/MarkdownEditor.tsx`, `MarkdownText.tsx`.
6. The plan's "Close-out — every task".

Build:
- State, result and area-state labels go in `lib/labels.ts` with `satisfies Record<…>`; results are icon and words, never colour alone.
- `testingSummary.ts` is pure: counts per audience, area and owner from the contents (D6).
- A saved verdict updates the row optimistically and rolls back on refusal; `check-changed` keeps what was typed and shows the other verdict.
- Readiness panels are removed from cut and closed releases.
- Not in FE1: the production, smoke and close dialogs, the list, issue page and card (FE2); journey tests (Q4).

Traps:
- You bind to the contract, not to the server: B4 may still be running; touch nothing under backend/.
- Filter state lives in the URL (`useSearchParams`).
- Never build a `QueryClient` in a test: `createTestQueryClient`.
- Save is disabled while an upload runs (the editor already does this).
- You write no journey test: Q4 wrote them. A label or role Q4 names differently from what you built is a
  wiring repair to name in As built, never a change of its assertion.
- Another task may be running in packages/: touch only frontend/.

Gate: own tests
  (cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/testingSummary src/features/releases/VerdictDrawer && npx vitest run src/features/releases/TestingJourneys.test.tsx -t "J1 |J2 row|AC8 |AC9 |AC10 |AC11 ")
Do not run the unfiltered suites.

Commit: `feat(web): record verdicts on a cut release (043 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — production, smoke test, close; list, issue page and card (fe-react, fe)

````
Depends on: Q4, FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/043-test-and-close-a-release.md: production, smoke test, close; list, issue page and card.

Deliverable: Spec screens S3–S6 and S1's steps work: mark and undo production, record the smoke test, close with blockers, the unpassed list, needs and joint steps; a closed release is read-only with its carried list; the list shows In production and counts; the issue page shows testing and the must-test switch; the card shows Failed. Q4's "J2 card and issue …", "J3 …", "J4 …" and "AC20 …" tests pass, and component tests of your own cover `releaseSteps.ts` and the step dialog.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run for these names, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Experience`, `## Data flow`, `## Error handling`.
2. The plan: §2, D11, D12, D13, task FE2.
3. `frontend/src/features/releases/TestingJourneys.test.tsx` (the tests you turn green; read-only).
4. `frontend/src/features/releases/`, `features/tracker/IssueDetailPage.tsx`, `features/board/BoardCardFace.tsx`.
5. The plan's "Close-out — every task".

Build:
- `releaseSteps.ts` is pure: blockers and unmet needs for the chosen releases, against §2 (D6); `cutNeeds.ts` gains failed and `PRODUCTION`.
- The dialog sends the unpassed keys it showed and the unmet pairs shown, never a bare yes; on `release-changed` or `release-needs-unmet` it reloads and unticks **Go on without them**.
- Every label goes in `lib/labels.ts`; the smoke test reuses the drawer.
- Not in FE2: server code; journey tests (Q4).

Traps:
- A joint step needs the other release's contents to know it is ready: fetch it, show loading per section.
- `describeError` is the one place a refusal becomes copy.
- You bind to the contract, not to the server: B4 may still be running; touch nothing under backend/.
- You write no journey test: a label or role Q4 names differently from what you built is a wiring repair
  to name in As built, never a change of its assertion.
- Another task may be running in packages/: touch only frontend/.

Gate: own tests
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/releaseSteps src/features/releases/ReleaseStepDialog src/features/tracker/TestingSection && npx vitest run src/features/releases/TestingJourneys.test.tsx -t "J2 card|J3 |J4 |AC20 ")
Do not run the unfiltered suites.

Commit: `feat(web): production, smoke test, close and failed marks (043 FE2)`.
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
