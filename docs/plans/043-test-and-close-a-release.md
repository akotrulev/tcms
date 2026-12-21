# 043 — Test and close a cut release — plan (2026-12-20)

**Goal:** A tester records passed, failed or not tested on each issue of a cut release, with a note,
evidence and what was checked; a failure sends the issue back to Working; the release is marked in
production, smoke tested and closed, and closing carries what still fails to the next release. Spec:
`docs/specs/2026-12-20-test-and-close-a-release-design.md` (system plan 024, F10).

**Status:** Nothing built. **Runs after plan 042** (D8): Plan Queue starts it when that plan merges, beside plan 050. Next after that: C1. Every acceptance test is
unwritten.

**Runs after:** 042

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC23. UI journeys J1–J4 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser
e2e suite (D3).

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
| B2 | `Releases/TestStateRules.cs`, `TestVerdictService.cs`, `TestVerdictEndpoints.cs`, `ReleaseContentsReader.cs` (per-issue fields); `Attachments/CheckFiles.cs`, `IssueAttachmentService.cs`; `Releases/ReleaseAreaService.cs` (`started`); `Issues/` (`mustTest` write and history); `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/` |
| B3 | `Releases/ReleaseContentsReader.cs`, `ReleaseService.cs` (list and get); `Issues/IssueViews.cs`; `Boards/` card reading; `Agent/AgentContextService.cs` |
| B4 | `Releases/ReleaseStepService.cs`, `ReleaseStepEndpoints.cs`, `NeedCheck.cs`, `IssueNeedReader.cs`, `ReleaseCutService.cs` (failed at the cut); `tests/Tcms.Tracker.UnitTests/Releases/` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/releases.ts`, `keys.ts`, `index.ts`; `features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `VerdictDrawer.tsx` (new), `testingSummary.ts` (new), `ReleaseDetailPage.tsx`; `lib/labels.ts` |
| FE2 | `features/releases/ReleaseStepDialog.tsx` (new), `releaseSteps.ts` (new), `cutNeeds.ts`, `ReleaseListPage.tsx`; `features/tracker/IssueDetailPage.tsx`, `TestingSection.tsx` (new); `features/board/BoardCardFace.tsx`; `api/queries/issues.ts` |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*TestStateRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the schema is new, the new operations answer `501` and the new
response members are empty. After B2 verdicts work through the API but no screen or read shows them.
After B3 they show in the API's reads, and no release can reach production or close until B4. No screen
changes until FE1.

## Decisions

**D1 — Plans 036–042 are prerequisites.** This feature writes on the cut page, the status mover, the
release effect and the need check they build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 042 is not
built` when `backend/db/migrations/V*__issue_dependency.sql` is missing. Cost: the queue runs them
first.

**D2 — Migration `V28`, additive.** `V27` is plan 042's. Cost: none.

**D3 — No browser e2e suite; J1–J4 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.** The
repository has no Playwright harness. Cost: none beyond the walk.

**D4 — The gate task is `be-dotnet`'s.** The close's transaction is what can go worst wrong. Cost: a
front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** A task that finds no `backend/src/` is on the wrong base and stops.

**D6 — Test state, area state, blockers and unmet needs are written in C# for the API and again in
TypeScript for the dialogs' previews**, both against §2's tables. Cost: two copies; the server's decides.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 042 (2026-12-21).** D1 stands: closing writes on 041's cut and 042's need check. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 043 start`: it records this plan's own diff as `refs/plan-queue/043/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 043 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 043 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove. Cost: none.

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
**Deliverable:** `docs/test-plans/043-test-and-close-a-release.md` has a `TP-` scenario for each of AC1–AC23, each bound to its executor (Q1 for the API-observable ones; B2 and B4 for the state and need tables; T1 for AC21; FE1, FE2 and G1's walk for AC8–AC11, AC20 and J1–J4), the harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k. Plan §2, §4 6k. `backend/tests/Tcms.IntegrationTests/Harness/` and `Acceptance/Cut/` ~8k. Plan created 4k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- One scenario per criterion at least; the state, area, blocker, carry-over and unmet tables of §2 get their own rows.
- **Not in TD1:** cases (TD2) and tests (Q1, B2, B4, T1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/043-test-and-close-a-release.md` holds a case for every one of AC1–AC23 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-test-and-close-a-release-design.md AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~95k. Floor 25k; skill 8k. TD1 ~7k; spec `## Data flow`, `## Error handling`, `## Acceptance criteria`, `## Experience` ~16k; suite 10k; read-back 7k; churn ×1.2.
**Gate: none** — a suite of documents.

- Worked examples: every row of the test-state and area-state tables; a story with a must-test task; a fail on a Done and on a Working issue; a clear after two fails; review-to-close refusing a pass; a close with one failed, one ready-to-re-test, one to-test and one not-tested issue, naming where each ends; a need left behind at production and at close; two releases closed together; a carried-over issue failed again in the next cut.
- **Not in TD2:** automation.

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Testing/` holds acceptance tests for AC1–AC7, AC10, AC12–AC19, AC22 and AC23, and the API half of AC8, AC11, AC20 and AC21, each citing its `AC<k>` and `TP-` id, each red for its recorded reason (`501`, an empty value, or a refusal not yet made).
**Depends on:** TD2 (the worked examples), B1 (the stubs, the schema).
**Budget:** ~170k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows and TD2's examples 14k; spec `## Acceptance criteria`, `## API surface` 12k; plan §2 6k. Harness and `Acceptance/Cut/` and `Media/` as patterns ~25k. Six classes and a fixture 26k; read-back 14k; churn ×1.2. Split at the verdict / step seam if it runs over.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing."`; every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a wrong path is a wiring defect to fix here.

- Classes: `VerdictTests` (AC1, AC3, AC4, AC22), `VerdictEvidenceTests` (AC2), `FailedIssueTests` (AC5–AC7, AC10, AC12), `ProductionAndCloseTests` (AC13–AC18, AC23), `NeedsAtStepTests` (AC19), `TestingReadTests` (the API half of AC8, AC11, AC20 and AC21, reachable without any step).
- Every person-only write is refused with an assistant token and a CI token, and allowed for a Member's session.
- A verdict racing a close: the verdict gets `422 release-frozen` or lands before it, never after.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), the rule's unit tables (B2, B4), fixing anything.

### B2 — verdicts, their files, must-test and Start testing

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `recordTestVerdict`, `clearTestVerdict` and `listTestVerdicts` work per plan §2, move the issue's status as its table says, claim and serve their files through the issue attachment paths; `mustTest` is written with history and the person rule; `setReleaseArea` takes `started`; each `ReleaseIssue` in the contents and in the verdict's answer carries `status`, `mustTest`, `testState` and the latest `verdict`; `TestStateRules` passes §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/TestStateRulesTests.cs`; the counter `tcms.tracker.releases.checks` counts. Q1's `VerdictTests` and `VerdictEvidenceTests` are green.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec `## Data flow`, `## API surface`, `## Error handling` 10k. `IssueFiles.cs`, `IssueAttachmentService.cs`, `TransitionService`, `ReleaseAreaService.cs`, `IssueWriteService.cs`'s update and history, `ReleaseContentsReader.cs`'s counted set ~36k; Q1's two classes ~10k. Four files created 12k, changes 9k, a test 4k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~TestStateRules"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing.Verdict"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `TestStateRules.cs`, `TestVerdictService.cs`, `CheckFiles.cs`.

- The record transaction: release row locked (`CUT` else `release-not-cut`/`release-frozen`), issue in the counted set, latest check id equals `replaces`, add, claim drafts named in the note, move the status, history `issue.tested`, audit.
- `CheckFiles`: the issue attachment `GET …/content` and `DELETE` also resolve files of that issue's checks (not listed among its files); `DELETE` refused `release-frozen` once closed, else F2's uploader-or-Manager rule.
- `mustTest`: any `issue:write` sets it; clearing it on an issue of a cut release with an API token is `403 person-required`.
- The per-issue fields are added to `ReleaseContentsReader` here, the latest checks in one query; area states, counts, smoke test and carried stay empty for B3.
- **Not in B2:** the reads (B3), production, smoke test, close (B4).

### B3 — testing on the reads

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseContents` carries the areas' states, the counts, the smoke test and the carried list beside B2's per-issue fields; `listReleases` and `getRelease` carry production and counts; the issue detail carries `mustTest` and `verdicts`; board cards carry `failedIn`; the agent context carries `failedVerdict`. Q1's `FailedIssueTests` and `TestingReadTests` are green.
**Depends on:** B2 (the writes it reads; same files), B1 (same solution).
**Budget:** ~130k. Floor 25k; skill `be-dotnet` 8k. Plan §2 5k; spec `## API surface` 7k. `ReleaseContentsReader.cs`, `ReleaseService.cs`, `IssueViews.cs`, the card readers, `AgentContextService.cs` ~40k; Q1's class ~7k. Changes 16k, a test 3k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing.Failed|FullyQualifiedName~.Acceptance.Testing.TestingRead|FullyQualifiedName~.Acceptance.Testing.Verdict"`, then the floor over the files it changed.

- One query for the latest check per issue of a release, never one per issue; the same for the board's page of cards.
- `failedIn` and `failedVerdict`: the issue's newest check is `FAIL` and the issue is not `DONE` kind.
- Board: a failed Working card of a cut release is already listed (plan 037 lists non-done cards whatever their release).
- **Not in B3:** writes, the steps (B4), screens.

### B4 — in production, the smoke test, closing

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `markInProduction`, `unmarkInProduction`, `recordSmokeTest`, `listSmokeTests`, the smoke-test file routes and `closeRelease` work per plan §2, joint steps included; closing carries failed and ready-to-re-test issues to the open release; `NeedCheck` has the `PRODUCTION` stage and failed-is-behind, also at the cut; the counters `tcms.tracker.releases.closed` and `carried_over` count. All of Q1's tests are green.
**Depends on:** B3 (the counts and states it checks against), B2 (its rules and services), B1 (same solution).
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec `## Data flow`, `## Error handling` 8k. `NeedCheck.cs`, `IssueNeedReader.cs`, `ReleaseCutService.cs`, `ReleaseMembership.cs`, `TestStateRules.cs` ~30k; Q1's two classes ~14k. Two files created 8k, changes 8k, a test 4k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing."`, then the floor over the files it changed.

- Every step is person-only and locks its releases `FOR UPDATE` in id order.
- Close writes nothing until every release passed every check (§2); carried issues are moved through plan 041's membership write, with `issue.carried_over` history.
- The smoke test current row is the newest one with `created_at >= production_at`; `replaces` names it.
- **Not in B4:** screens, CLI, MCP.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms release show STACK [VERSION]` prints each issue's state and verdict and takes `--passed-keys` / `--failed-keys`; `tcms release area … --start`; `tcms issue edit KEY --must-test|--no-must-test`; `tcms_read_release` shows states, verdicts and keys, `set-area` takes `started`, `tcms_write_issue` takes `mustTest`, the agent context shows a failed verdict. Package tests cover AC21 through the contract fixtures; the surface spec lists the change.
**Depends on:** B4 (the server the surface describes), C1 (same `packages` tree).
**Budget:** ~115k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 5k; `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release and issue parts ~22k; `packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts` ~18k. Changes 12k; tests 9k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`, then the floor over the files it changed.

- `--passed-keys` prints `PASSED` keys, `--failed-keys` `FAILED` and `RETEST`, comma-separated, in number order.
- No command or tool records a verdict, marks production, records a smoke test or closes; the help says these are done in the web app.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- **Not in T1:** the web app; verdicts over MCP (F16).

### FE1 — the release page: verdicts, states, filters, keys

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1 (without the three steps) and S2 work: a tester records and clears a verdict with note and evidence, sees states, counts, the by-person summary and area states, starts an area, filters by person, area state, result and must-test in the address, toggles must-test and copies passed or failed keys. RTL journey tests prove J1 and J2's row half.
**Depends on:** B4 (the server it reads), C1 (the contract; same tree).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Data flow` 9k; `ReleaseContentsView.tsx`, `releaseFilters.ts`, `ReleaseDetailPage.tsx`, `api/queries/releases.ts`, `keys.ts`, `MarkdownEditor.tsx`'s props, `lib/labels.ts` ~40k; fixtures 7k. Drawer and summary 14k; changes 10k; tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)`, then the floor over the files it changed.

- State, result and area-state labels go in `lib/labels.ts` with `satisfies Record<…>`; results are icon and words, never colour alone.
- `testingSummary.ts` is pure: counts per audience, area and owner from the contents (D6).
- A saved verdict updates the row optimistically and rolls back on refusal; `check-changed` keeps what was typed and shows the other verdict.
- Readiness panels are removed from cut and closed releases.
- **Not in FE1:** the production, smoke and close dialogs, the list, issue page and card (FE2).

### FE2 — production, smoke test, close; list, issue page and card

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S3–S6 and S1's steps work: mark and undo production, record the smoke test, close with blockers, the unpassed list, needs and joint steps; a closed release is read-only with its carried list; the list shows In production and counts; the issue page shows testing and the must-test switch; the card shows Failed. RTL journey tests prove J3, J4 and J2's card and issue half.
**Depends on:** FE1 (queries and the drawer; same tree), C1 (same tree).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Data flow` 9k; plan §2 4k; `ReleaseContentsView.tsx`, `ReleaseListPage.tsx`, `IssueDetailPage.tsx`, `BoardCardFace.tsx`, `cutNeeds.ts`, queries ~40k; fixtures 7k. Dialog and section 14k; changes 10k; tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/tracker src/features/board)`, then the floor over the files it and FE1 changed.

- `releaseSteps.ts` is pure: blockers and unmet needs for the chosen releases, against §2 (D6); `cutNeeds.ts` gains failed and `PRODUCTION`.
- The dialog sends the unpassed keys it showed and the unmet pairs shown, never a bare yes; on `release-changed` or `release-needs-unmet` it reloads and unticks **Go on without them**.
- Every label goes in `lib/labels.ts`; the smoke test reuses the drawer.
- **Not in FE2:** server code.

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally these are green: the .NET solution's build with warnings as errors and every test project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds the three spans and three counters. TD1's Definition of Done is checked line by line. J1–J4 are walked on the local stack, or listed as unverified in `Status:`.
**Depends on:** FE2, T1.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §2, §4, D3–D6 8k; TD1's Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12) 36k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/043/base PLAN_HEAD=refs/plan-queue/043/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel043)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed;
hold the floor to this plan's files (§3). Then read "Branch coverage" in
`backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the local stack up,
`tests/Tcms.IntegrationTests` filtered to `.Acceptance.Testing.` with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`, and confirm the spans
`tracker.release.check`, `tracker.release.production`, `tracker.release.close` and the counters
`tcms.tracker.releases.checks`, `closed`, `carried_over`. The fix loop: reproduce each failure with the
narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A Q1 test you
believe wrong stays red as a dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, add a second stack, cut a release, then J1–J4 as a Manager and as a Member.
- **Not in G1:** feature work, product documentation (DOC1).
- **First (D9):** `scripts/plan-integrate.sh 043 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/043/base` against `refs/plan-queue/043/head`. `scripts/plan-integrate.sh 043 lock` before the walk and the telemetry smoke, the only steps on fixed ports. **Last:** `scripts/plan-integrate.sh 043 done`, also before stopping BLOCKED.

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

Run them in order, one session each; each block is complete on its own. TD1 and TD2 run beside C1 and B1 (D10); every other task waits for the one above it. Every gate runs locally.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~120k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~130k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1 | ~95k |
| Q1 | `qa` | `qa-api-dotnet` | TD2, B1 | — | ~170k |
| B2 | `be` | `be-dotnet` | Q1, B1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B1, B2 | — | ~130k |
| B4 | `be` | `be-dotnet` | B1, B2, B3 | — | ~145k |
| T1 | `ts` | `tooling-engineer` | C1, B4 | — | ~115k |
| FE1 | `fe` | `fe-react` | C1, B4 | — | ~150k |
| FE2 | `fe` | `fe-react` | C1, FE1 | — | ~150k |
| G1 | `be` | `be-dotnet` | FE2, T1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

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

Deliverable: `docs/test-plans/043-test-and-close-a-release.md` has a `TP-` scenario for each of AC1–AC23, each bound to its executor (Q1 for the API-observable ones; B2 and B4 for the state and need tables; T1 for AC21; FE1, FE2 and G1's walk for AC8–AC11, AC20 and J1–J4), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Acceptance criteria`, `## Testing`, `## API surface`.
2. The plan: §2, §4, task TD1.
3. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`.
4. The plan's "Close-out — every task".

Build:
- One scenario per criterion at least; the state, area, blocker, carry-over and unmet tables of §2 get their own rows.
- Not in TD1: cases (TD2) and tests (Q1, B2, B4, T1, FE1, FE2).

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

### Q1 — API acceptance tests (qa-api-dotnet, qa)

````
Depends on: TD2, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/043-test-and-close-a-release.md: API acceptance tests.

Deliverable: `backend/tests/Tcms.IntegrationTests/Acceptance/Testing/` holds acceptance tests for AC1–AC7, AC10, AC12–AC19, AC22 and AC23, and the API half of AC8, AC11, AC20 and AC21, each citing its `AC<k>` and `TP-` id, each red for its recorded reason (`501`, an empty value, or a refusal not yet made).

Read, in this order:
1. `docs/test-plans/043-test-and-close-a-release.md`, `docs/test-cases/043-test-and-close-a-release.md`.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Acceptance criteria`, `## API surface`.
3. The plan: §2, task Q1.
4. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Media/`.
5. The plan's "Close-out — every task".

Build:
- Classes: `VerdictTests` (AC1, AC3, AC4, AC22), `VerdictEvidenceTests` (AC2), `FailedIssueTests` (AC5–AC7, AC10, AC12), `ProductionAndCloseTests` (AC13–AC18, AC23), `NeedsAtStepTests` (AC19), `TestingReadTests` (the API half of AC8, AC11, AC20 and AC21, reachable without any step).
- Every person-only write is refused with an assistant token and a CI token, and allowed for a Member's session.
- A verdict racing a close: the verdict gets `422 release-frozen` or lands before it, never after.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- Not in Q1: UI tests (FE1, FE2), package tests (T1), the rule's unit tables (B2, B4), fixing anything.

Traps:
- A cut release is made through `cutRelease`, never by seeding rows.
- A session and an API token are different fixtures: check which one each client uses.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing."`; every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a wrong path is a wiring defect to fix here.

Commit: `test: API acceptance for testing and closing a release (043 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — verdicts, their files, must-test and Start testing (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/043-test-and-close-a-release.md: verdicts, their files, must-test and Start testing.

Deliverable: `recordTestVerdict`, `clearTestVerdict` and `listTestVerdicts` work per plan §2, move the issue's status as its table says, claim and serve their files through the issue attachment paths; `mustTest` is written with history and the person rule; `setReleaseArea` takes `started`; each `ReleaseIssue` in the contents and in the verdict's answer carries `status`, `mustTest`, `testState` and the latest `verdict`; `TestStateRules` passes §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/TestStateRulesTests.cs`; the counter `tcms.tracker.releases.checks` counts. Q1's `VerdictTests` and `VerdictEvidenceTests` are green.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` if present.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Data flow`, `## Error handling`, `## API surface`.
3. The plan: §2, task B2.
4. `backend/src/Tcms.Tracker/Attachments/IssueFiles.cs`, `IssueAttachmentService.cs`; `Workflow/`; `Releases/`; `Issues/IssueWriteService.cs`.
5. Q1's `VerdictTests`, `VerdictEvidenceTests`.
6. The plan's "Close-out — every task".

Build:
- The record transaction: release row locked (`CUT` else `release-not-cut`/`release-frozen`), issue in the counted set, latest check id equals `replaces`, add, claim drafts named in the note, move the status, history `issue.tested`, audit.
- `CheckFiles`: the issue attachment `GET …/content` and `DELETE` also resolve files of that issue's checks (not listed among its files); `DELETE` refused `release-frozen` once closed, else F2's uploader-or-Manager rule.
- `mustTest`: any `issue:write` sets it; clearing it on an issue of a cut release with an API token is `403 person-required`.
- The per-issue fields are added to `ReleaseContentsReader` here, the latest checks in one query; area states, counts, smoke test and carried stay empty for B3.
- Not in B2: the reads (B3), production, smoke test, close (B4).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Repository reads need a transaction, or RLS returns no rows.
- `release_included_at` must survive a fail: the mover keeps a cut release's membership (F4, D31); do not call exclude.
- Claim with F2's one conditional `UPDATE`; a note naming someone else's draft is left alone.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~TestStateRules"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing.Verdict"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `TestStateRules.cs`, `TestVerdictService.cs`, `CheckFiles.cs`.

Commit: `feat(releases): verdicts, evidence, must-test and area start (043 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — testing on the reads (be-dotnet, be)

````
Depends on: B1, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/043-test-and-close-a-release.md: testing on the reads.

Deliverable: `getReleaseContents` carries the areas' states, the counts, the smoke test and the carried list beside B2's per-issue fields; `listReleases` and `getRelease` carry production and counts; the issue detail carries `mustTest` and `verdicts`; board cards carry `failedIn`; the agent context carries `failedVerdict`. Q1's `FailedIssueTests` and `TestingReadTests` are green.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## API surface`, `## Data flow`.
2. The plan: §2, task B3.
3. `backend/src/Tcms.Tracker/Releases/ReleaseContentsReader.cs`, `ReleaseService.cs`; `Issues/IssueViews.cs`; `Boards/`; `Agent/AgentContextService.cs`.
4. Q1's `FailedIssueTests`, `TestingReadTests`.
5. The plan's "Close-out — every task".

Build:
- One query for the latest check per issue of a release, never one per issue; the same for the board's page of cards.
- `failedIn` and `failedVerdict`: the issue's newest check is `FAIL` and the issue is not `DONE` kind.
- Board: a failed Working card of a cut release is already listed (plan 037 lists non-done cards whatever their release).
- Not in B3: writes, the steps (B4), screens.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Areas with no `release_area` row (a corrected area) still get a `ReleaseArea` entry with a state.
- Counts over a smoke test or a carry-over are B4's to produce: read them, and leave their tests to B4's classes.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing.Failed|FullyQualifiedName~.Acceptance.Testing.TestingRead|FullyQualifiedName~.Acceptance.Testing.Verdict"`, then the floor over the files it changed.

Commit: `feat(releases): testing on the release, issue, board and agent reads (043 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — in production, the smoke test, closing (be-dotnet, be)

````
Depends on: B1, B2, B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/043-test-and-close-a-release.md: in production, the smoke test, closing.

Deliverable: `markInProduction`, `unmarkInProduction`, `recordSmokeTest`, `listSmokeTests`, the smoke-test file routes and `closeRelease` work per plan §2, joint steps included; closing carries failed and ready-to-re-test issues to the open release; `NeedCheck` has the `PRODUCTION` stage and failed-is-behind, also at the cut; the counters `tcms.tracker.releases.closed` and `carried_over` count. All of Q1's tests are green.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Data flow`, `## Error handling`, `## API surface`.
2. The plan: §2, task B4.
3. `backend/src/Tcms.Tracker/Releases/NeedCheck.cs`, `ReleaseCutService.cs`, `ReleaseMembership.cs`, `TestStateRules.cs`.
4. Q1's `ProductionAndCloseTests`, `NeedsAtStepTests`.
5. The plan's "Close-out — every task".

Build:
- Every step is person-only and locks its releases `FOR UPDATE` in id order.
- Close writes nothing until every release passed every check (§2); carried issues are moved through plan 041's membership write, with `issue.carried_over` history.
- The smoke test current row is the newest one with `created_at >= production_at`; `replaces` names it.
- Not in B4: screens, CLI, MCP.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Plan 041's `Cut/` and 042's `Needs/` tests are regressions this change can cause; G1 runs them, so change no behaviour they pin beyond failed-is-behind.
- A carried `FAILED` issue has its `release_included_at` cleared; a carried `RETEST` keeps it.
- The cut's failed rule needs the reader plan 042 built to load latest checks.
- `uq_release_open_per_stack` is untouched: closing opens no release.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Testing."`, then the floor over the files it changed.

Commit: `feat(releases): in production, smoke test, close and carry-over (043 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: C1, B4
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/043-test-and-close-a-release.md: the CLI and the MCP server.

Deliverable: `tcms release show STACK [VERSION]` prints each issue's state and verdict and takes `--passed-keys` / `--failed-keys`; `tcms release area … --start`; `tcms issue edit KEY --must-test|--no-must-test`; `tcms_read_release` shows states, verdicts and keys, `set-area` takes `started`, `tcms_write_issue` takes `mustTest`, the agent context shows a failed verdict. Package tests cover AC21 through the contract fixtures; the surface spec lists the change.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## API surface` (Consumers).
2. The plan: §2, task T1.
3. `packages/cli/src/reads.ts`, `writes.ts`; `packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts`.
4. The plan's "Close-out — every task".

Build:
- `--passed-keys` prints `PASSED` keys, `--failed-keys` `FAILED` and `RETEST`, comma-separated, in number order.
- No command or tool records a verdict, marks production, records a smoke test or closes; the help says these are done in the web app.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- Not in T1: the web app; verdicts over MCP (F16).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `npm run build`, never `--workspaces`: it builds cli against a stale client.

Gate: own tests — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`, then the floor over the files it changed.

Commit: `feat(cli,mcp): release testing states, keys and must-test (043 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the release page: verdicts, states, filters, keys (fe-react, fe)

````
Depends on: C1, B4
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/043-test-and-close-a-release.md: the release page: verdicts, states, filters, keys.

Deliverable: Spec screens S1 (without the three steps) and S2 work: a tester records and clears a verdict with note and evidence, sees states, counts, the by-person summary and area states, starts an area, filters by person, area state, result and must-test in the address, toggles must-test and copies passed or failed keys. RTL journey tests prove J1 and J2's row half.

Read, in this order:
1. `CLAUDE.md` (Frontend), `.claude/rules/fe-react/` if present.
2. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Experience`, `## Data flow`.
3. The plan: §2, task FE1.
4. `frontend/src/features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `ReleaseDetailPage.tsx`; `components/MarkdownEditor.tsx`, `MarkdownText.tsx`.
5. The plan's "Close-out — every task".

Build:
- State, result and area-state labels go in `lib/labels.ts` with `satisfies Record<…>`; results are icon and words, never colour alone.
- `testingSummary.ts` is pure: counts per audience, area and owner from the contents (D6).
- A saved verdict updates the row optimistically and rolls back on refusal; `check-changed` keeps what was typed and shows the other verdict.
- Readiness panels are removed from cut and closed releases.
- Not in FE1: the production, smoke and close dialogs, the list, issue page and card (FE2).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Filter state lives in the URL (`useSearchParams`).
- Never build a `QueryClient` in a test: `createTestQueryClient`.
- Save is disabled while an upload runs (the editor already does this).

Gate: own tests — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)`, then the floor over the files it changed.

Commit: `feat(web): record verdicts on a cut release (043 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — production, smoke test, close; list, issue page and card (fe-react, fe)

````
Depends on: C1, FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/043-test-and-close-a-release.md: production, smoke test, close; list, issue page and card.

Deliverable: Spec screens S3–S6 and S1's steps work: mark and undo production, record the smoke test, close with blockers, the unpassed list, needs and joint steps; a closed release is read-only with its carried list; the list shows In production and counts; the issue page shows testing and the must-test switch; the card shows Failed. RTL journey tests prove J3, J4 and J2's card and issue half.

Read, in this order:
1. `docs/specs/2026-12-20-test-and-close-a-release-design.md`: `## Experience`, `## Data flow`, `## Error handling`.
2. The plan: §2, task FE2.
3. `frontend/src/features/releases/`, `features/tracker/IssueDetailPage.tsx`, `features/board/BoardCardFace.tsx`.
4. The plan's "Close-out — every task".

Build:
- `releaseSteps.ts` is pure: blockers and unmet needs for the chosen releases, against §2 (D6); `cutNeeds.ts` gains failed and `PRODUCTION`.
- The dialog sends the unpassed keys it showed and the unmet pairs shown, never a bare yes; on `release-changed` or `release-needs-unmet` it reloads and unticks **Go on without them**.
- Every label goes in `lib/labels.ts`; the smoke test reuses the drawer.
- Not in FE2: server code.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- A joint step needs the other release's contents to know it is ready: fetch it, show loading per section.
- `describeError` is the one place a refusal becomes copy.

Gate: own tests — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/tracker src/features/board)`, then the floor over the files it and FE1 changed.

Commit: `feat(web): production, smoke test, close and failed marks (043 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (be-dotnet, be)

````
Depends on: FE2, T1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/043-test-and-close-a-release.md: the whole set, once, under the lock.

Deliverable: Locally these are green: the .NET solution's build with warnings as errors and every test project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds the three spans and three counters. TD1's Definition of Done is checked line by line. J1–J4 are walked on the local stack, or listed as unverified in `Status:`.

First (D9): `scripts/plan-integrate.sh 043 start`. It records this plan's own diff as refs/plan-queue/043/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 043 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/043/base against refs/plan-queue/043/head, never against HEAD: after the merge HEAD holds other plans' files.
Before the walk and the telemetry smoke — the only steps that bring the compose stack up on fixed ports — `scripts/plan-integrate.sh 043 lock` (it may wait for another plan's G1). The test runs need no lock.
Last, after your commit: `scripts/plan-integrate.sh 043 done`, which releases the lock.

Read, in this order:
1. `CLAUDE.md` (Commands).
2. The plan: §2, §4, D3–D6, task G1.
3. `docs/test-plans/043-test-and-close-a-release.md` (Definition of Done).
4. The plan's "Close-out — every task".

Build:
- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, add a second stack, cut a release, then J1–J4 as a Manager and as a Member.
- Not in G1: feature work, product documentation (DOC1).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- A frontend failure here follows `CLAUDE.md`'s frontend rules: filter state in the URL, labels in `lib/labels.ts`, no `sx`.
- A change to `openapi.yaml` regenerates all three copies.

Gate (this is the last runnable task: the whole set once more across the plan, in run order):

```bash
export BASE=refs/plan-queue/043/base PLAN_HEAD=refs/plan-queue/043/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel043)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed;
hold the floor to this plan's files (§3). Then read "Branch coverage" in
`backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the local stack up,
`tests/Tcms.IntegrationTests` filtered to `.Acceptance.Testing.` with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`, and confirm the spans
`tracker.release.check`, `tracker.release.production`, `tracker.release.close` and the counters
`tcms.tracker.releases.checks`, `closed`, `carried_over`. The fix loop: reproduce each failure with the
narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A Q1 test you
believe wrong stays red as a dated `D<n>`.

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
