# 042 — Issues that ship together — plan (2026-12-20)

**Goal:** A Member says that an issue needs an issue of another stack; both issues and their cards show
it; a cut warns when one would go to testers without the other, and cuts both releases in one
confirmation. Spec: `docs/specs/2026-12-20-issues-that-ship-together-design.md` (system plan 024, F9).

**Status:** Nothing built; nothing is built but unverified. Re-planned 2026-12-22 to plan format v7 (D11). **Runs after plan 041** (D8): Plan Queue starts it when that plan merges, beside plan 050. Next after that: C1 and B1, with TD1 and TD2 beside them, then Q1. Every acceptance test is unwritten.

**Runs after:** 041

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC16. The API criteria are tests in the
temporary projects `Tcms.Acceptance.042Q1` and `Tcms.Acceptance.042Q2` (G1 folds them into
`Tcms.IntegrationTests`), the CLI and MCP halves of AC2 and AC15 are package tests (Q4), and the pages'
criteria and the journeys J1–J3 are Vitest + RTL journey tests written once, in Q3 (D12). There is no
browser e2e suite, and no task drives a journey by hand (D3, D11).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–041 were not on it: rows
that name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A link from one issue to another | `issue_link` points from an issue at test cases, with no foreign key (`backend/db/migrations/V3__tracker_core.sql:236`, `backend/src/Tcms.Tracker/Releases/VerificationService.cs:21`) | `issue_dependency`, add and remove | C1, B1, B2 |
| Where an issue's work stands | Plan 036 `release_included_at` and release status; plan 038 `issue.merge_waiting` | One stage rule, behind and unmet | B2 |
| The issue read | `backend/src/Tcms.Tracker/Issues/IssueViews.cs:21` | `needs`, `neededBy` | B2 |
| The board card | `backend/src/Tcms.Tracker/Boards/ProjectCardsReader.cs:16`; plan 037's card face | Card needs and marks | B2, FE1 |
| The assistant's task context | `backend/src/Tcms.Tracker/Agent/AgentContextService.cs:14` | `needs` | B2 |
| The issue page | `frontend/src/features/tracker/IssueDetailPage.tsx:48` | Needs section | FE1 |
| The cut | Plan 041 B2: `Releases/ReleaseCutService.cs` cuts one release against `seenKeys`; `getCutPreview`; `getReleaseContents` | Needs on preview and contents; `also`; acknowledgment | B2, B3 |
| The cut page and the cut release page | Plan 041 FE1, FE2: `CutReleasePage.tsx`, `ReleaseContentsView.tsx` | Warnings, joint cut, row marks | FE1, FE2 |
| CLI and MCP | Plan 041 T1: `release cut`, grouped reads | `issue need`/`unneed`, `--with`, needs shown | T1 |

## 2. The rules the tasks implement

The spec's `## Data flow`, `## Data model`, `## API surface` and `## Error handling` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration, table | `V27__issue_dependency.sql`; `issue_dependency` (`company_id`, `issue_id`, `needs_issue_id`, `created_at`, `created_by`) |
| Operations | `addIssueNeed` (`PUT /issues/{key}/needs/{needsKey}`), `removeIssueNeed` (`DELETE`, same path) |
| Schemas | `NeedStage`, `NeedLink`, `CardNeed`, `IssueNeed`, `CutRef`, `NeedPair` (spec `## API surface`) |
| Problem types | `need-same-issue`, `need-without-stack`, `need-same-stack` (422); `release-needs-unmet` (409) |
| History and audit | issue history `issue.need_added`, `issue.need_removed`, on both issues; `release.cut` audit detail gains `cutWithoutNeeds` |
| Telemetry | counters `tcms.tracker.needs.changed` (tag `action`), `tcms.tracker.releases.cut_without_needs`; span `tracker.release.cut` gains `releases` |

**Stage** (`NeedStage`, in this order): `NOT_IN_RELEASE` when the issue has no release or
`release_included_at` is null; otherwise its release's status, `OPEN`, `CUT` or `CLOSED`.

**Behind:** `stage(needed) < max(stage(needing), OPEN)`. `NeedLink.behind` answers it for the link, on
both ends' lists.

| needing | needed | behind |
|---|---|---|
| `NOT_IN_RELEASE` | `NOT_IN_RELEASE` | yes |
| `NOT_IN_RELEASE` | `OPEN` | no |
| `OPEN` | `OPEN` | no |
| `CUT` | `OPEN` | yes |
| `OPEN` | `CUT` or `CLOSED` | no |
| `CLOSED` | `CUT` | yes |

**Unmet at a cut.** *Going* = every non-epic issue included in one of the releases being cut and not held
back, tasks under a story included (not only F8's counted set). A link is unmet when the needing issue is
going, the needed one is not, and the needed one's stage is below `CUT`.

| Releases cut | Held back | Link API-7 (Backend, open) needed by WEB-12 (Frontend, open) | Unmet |
|---|---|---|---|
| Frontend | — | | yes |
| Frontend, Backend | — | | no |
| Frontend, Backend | API-7 | | yes |
| Frontend, Backend | WEB-12 | | no |
| Backend | — | | no (a note: WEB-12 is in Frontend's open release) |

**Which links exist to readers.** Both ends live (not deleted) and not epics. Every read goes through one
reader, `IssueNeedReader`, so the rule is written once. Ordered by the other issue's number.

**Adding.** Both keys are live issues of one project the caller may see, else `404`; then same issue,
either without a stack (an epic has none), same stack. An existing pair answers `200` and records nothing;
two adds racing on the primary key answer `200` too.

**A joint cut, in one transaction.** `releaseId` and `also[].releaseId` are distinct (`400`) releases of
one project (`404`). Lock every release row `FOR UPDATE` in id order; run plan 041 §2's steps 1–4 for
each; read the links and refuse with `409 release-needs-unmet` when an unmet pair is not in
`acknowledgedNeeds` (extra pairs are ignored); only then run steps 5–8 for each. A refusal from any
release names its stack and version and nothing is written.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V27__issue_dependency.sql`; scaffolded `IssueDependency*.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where the changed views are built; the ERD |
| Q1 | `backend/tests/Tcms.Acceptance.042Q1/` (temporary: project, `QSuiteSetup.cs`, `NeedLinkTests.cs`, `NeedReadTests.cs`, `Need…` helpers) |
| Q2 | `backend/tests/Tcms.Acceptance.042Q2/` (temporary: project, `QSuiteSetup.cs`, `CutNeedsTests.cs`, `JointCutTests.cs`, `Joint…` helpers) |
| Q3 | `frontend/src/features/tracker/NeedsJourneys.test.tsx` |
| Q4 | `packages/cli/src/issueNeeds.acceptance.test.ts`, `packages/mcp/src/issueNeeds.acceptance.test.ts` |
| B2 | `Tcms.Tracker/Releases/NeedCheck.cs`; `Issues/IssueNeedReader.cs`, `IssueNeedService.cs`, `IssueNeedEndpoints.cs`, `IssueViews.cs`; `Boards/` card reading; `Releases/ReleaseContentsReader.cs`, the preview in `ReleaseCutService.cs`; `Agent/AgentContextService.cs`; `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/NeedCheckTests.cs` |
| B3 | `Releases/ReleaseCutService.cs`, `CutBody.cs`, `ReleaseCutEndpoints.cs`, `CutRules.cs`; `tests/Tcms.Tracker.UnitTests/Releases/JointCutRulesTests.cs` |
| T1 | `packages/cli`, `packages/mcp` (sources and their own `issueNeeds.test.ts`), `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/issues.ts`, `keys.ts`, `index.ts`; `features/tracker/NeedsPanel.tsx` (new) and its test, `IssueDetailPage.tsx`; `features/board/BoardCardFace.tsx`; `features/releases/ReleaseContentsView.tsx`; `lib/labels.ts` |
| FE2 | `api/queries/releases.ts`; `features/releases/CutReleasePage.tsx`, `cutNeeds.ts` (new) and its test |
| G1 | the fold: Q1's and Q2's `.cs` files move to `backend/tests/Tcms.IntegrationTests/Acceptance/Needs/`; the two projects are deleted |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet build tests/Tcms.Acceptance.042Q1 --no-dependencies                       # a Q task: build and list, run none
dotnet test tests/Tcms.Acceptance.042Q1 --no-build --list-tests
dotnet test tests/Tcms.Acceptance.042Q1                                          # B2's first run of its own Q project
```

**Coverage floor.** ≥ 80% of branches over the plan's changed files, measured once, in G1 (D11):

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*NeedCheck.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the table exists, the two operations answer `501`, every new
list is empty (truthfully: nothing can add a need yet) and a cut with `also` answers `501`. After Q1 to Q4
all the acceptance tests are written and none has run. After B2 needs work and show everywhere through the
API, but a cut ignores them until B3. No screen shows or adds a need until FE1, and the cut page does not
warn until FE2; T1 is the CLI and MCP half. Until G1 the whole suite has not run together and coverage has
not been measured.

## Decisions

**D1 — Plan 041 is a prerequisite, and through it 036, 037, 038 and 040.** The cut, its preview and its
page are what this feature extends. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 041 is not built` when
`backend/db/migrations/V*__release_cut.sql` is missing. Cost: the queue must run it first.

**D2 — Migration `V27`, additive.** `V26` is plan 041's. Cost: none.

**D3 — No browser e2e suite; ~~J1–J3 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.~~ → superseded 2026-12-22 by D11 and D12: J1–J3 are Q3's RTL journey tests, and nobody walks them.** The
repository has no Playwright harness. ~~Cost: none beyond the walk.~~ Cost: none.

**D4 — The gate task is `be-dotnet`'s.** What can go wrong worst here is a joint cut's transaction. Cost:
a front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the
frontend traps.

**D5 — Cited paths are `master`'s.** This plan was written on a branch behind it; a task that finds no
`backend/src/` is on the wrong base and stops.

**D6 — The unmet rule is written twice, in C# for the cut and in TypeScript for the cut page**, both
against §2's tables, so ticks cost no round trip. Cost: two copies to keep in step; the server's decides.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 041 (2026-12-21).** D1 stands: needs extend 041's cut. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 042 start`: it records this plan's own diff as `refs/plan-queue/042/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 042 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D11: no compose stack is used and nothing takes the lock; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. After the merge G1 folds the Q projects in (D11). G1 ends with `scripts/plan-integrate.sh 042 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D11: TD2 blocks nothing, and a Q task waits for TD1 and the contract and stubs only. Cost: none.

**D11 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stubs) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (B3's tests), then B3 beside Q3 (the web journeys) and Q4 (the package tests); T1 after Q4, FE1 and FE2 after Q3. A Q task depends on TD1 and on the contract and stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Each backend Q task writes a compile unit of its own, `backend/tests/Tcms.Acceptance.042Q<n>/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.Needs`, keeps its helpers inside the project (Q1's are `Need…`, Q2's `Joint…`) and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2 and B3 run their own Q project first and repair its wiring only, naming each repair in `As built`. G1 folds both projects into `Tcms.IntegrationTests/Acceptance/Needs/` (a move, no assertion changes; shims and projects deleted) before the whole set. The old Q1 kept its id and is narrowed to B2's tests. Every AC is bound to one Q, split only by which task builds the behaviour: **Q1** (16 tests) holds AC1, AC2 (a CI token adds and removes; a person with no grant is refused), AC3, AC4, AC5 and AC13 as the API reads show them, AC6 and AC16; **Q2** (12 tests) holds AC7, AC8, AC9, AC10 (the unmet read follows hold-backs and the added release), AC11, AC12 (the preview offers the add), AC14 and AC15's server half; **Q3** (8 tests) holds the pages' halves of AC1, AC5 and AC7–AC13 and J1–J3; **Q4** (7 tests) holds AC2's CLI and MCP half and AC15's CLI half. No task checks anything by hand: no walk of J1–J3, no local stack, no telemetry smoke, no endpoint called by hand. A telemetry signal (the counters `tcms.tracker.needs.changed` and `tcms.tracker.releases.cut_without_needs`, the span `tracker.release.cut` with `releases`) is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests; coverage is measured once, in G1. Cost: a Q task writes against a stub it cannot run, so a wrong path or fixture is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; two Q projects mean a fold step and a possible helper-name clash in G1; no journey is ever driven against the real server.

**D12 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q3 writes every `fe` task's journeys (J1–J3 and the pages' criteria) in one file, `NeedsJourneys.test.tsx`, drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend tasks only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 and FE2 write no journey tests: they turn Q3's green (FE1 "J1", "AC5", "AC13"; FE2 "J2", "J3", "AC10", "AC11", "AC12") and write their own component and unit tests. Q4 does the same for `packages/` and never runs beside T1. Cost: Q3 is written before either screen exists, so a test naming a control is wired to the spec's `## Experience`, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D13 — Client tasks bind to the contract, not to B3 (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint; each shares no file and no build tree with B2 or B3. G1 waits for B3, T1 and FE2. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering
calls` are for review.

## Open questions

None.

## 5. Tasks

### C1 — the contract: needs, and the joint cut

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: `addIssueNeed`,
`removeIssueNeed`, the six schemas, `needs`/`neededBy` on the issue detail and board cards, `needs` on
`ReleaseIssue`, its tasks, `CutPreview` and the agent context, `also` and `acknowledgedNeeds` on
`CutInput`, `also` on `CutResult`, and `409` `release-needs-unmet` on `cutRelease`. Both TypeScript copies
are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~100k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`,
`## Error handling` 5k; `openapi.yaml`'s issue, board-card, cut and agent sections ~20k; fixtures ~10k;
edits, regenerated copies, read-back 15k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`,
`(cd frontend && npm ci && npm run build && npx vitest run src/features/tracker src/features/board src/features/releases)`.
Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1
until B1; record that under As built.

- Every new schema and inline object has its `required` array; nullable members are required and
  nullable. `CutInput.also` and `acknowledgedNeeds` are optional.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code, CLI and MCP surface (T1), screens (FE1, FE2).

### B1 — V27, scaffolded entity, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V27__issue_dependency.sql` creates the spec's `## Data model` and
applies after `V26`; `issue_dependency` is forced-RLS, passes `SchemaConventionTests` and refuses a row on
itself (a test in `Schema/`); the C# models are regenerated; the two new operations answer `501`;
`cutRelease` with a non-empty `also` answers `501`; the changed responses serve empty lists; the build is
green.
**Depends on:** C1.
**Budget:** ~110k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Spec `## Data model`,
plan §2 6k. `V26`'s RLS block and grants as the pattern, `ContractStubEndpointsTests.cs`,
`SchemaConventionTests` ~12k; the view builders that gain members ~12k. Migration, scaffold, stubs, one
test 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."`.

- First: without `backend/db/migrations/V*__release_cut.sql`, stop with D1's `BLOCKED` line.
- Entities through `tools/scaffold.sh`, never by hand.
- The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains `issue_dependency`.
- **Not in B1:** behaviour (B2, B3).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/042-issues-that-ship-together.md` has a `TP-` scenario for each of
AC1–AC16, each bound to its executor (Q1 for the API-read criteria AC1–AC6, AC13 and AC16; Q2 for AC7–AC12,
AC14 and AC15's server half; B2 and B3 for the stage, behind and unmet tables; Q3 for the pages' halves of
AC1, AC5 and AC7–AC13 and J1–J3; Q4 for AC2's and AC15's CLI and MCP half), the harness looked up from the
repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~80k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 10k.
Plan §2, §4 5k. `backend/tests/Tcms.IntegrationTests/Harness/` and `Acceptance/Cut/` ~8k. Plan created
3k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- **Not in TD1:** cases (TD2) and tests (Q1–Q4, B2, B3, T1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/042-issues-that-ship-together.md` holds a case for every one of AC1–AC16
and a journey case for J1–J3, each citing
`docs/specs/2026-12-20-issues-that-ship-together-design.md AC<k>` and its `TP-` row, with worked examples
as literals.
**Depends on:** TD1.
**Budget:** ~85k. Floor 25k; skill 8k. TD1 ~6k; spec `## Acceptance criteria`, `## Data flow`, `## Error
handling`, `## Experience` ~12k; suite 8k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Tables: every stage pair of needing and needed; needed held back, needing held back, both; a task under
  a story needing a task of another stack; a chain of three stacks; a mutual pair; a need added between
  preview and confirm; an acknowledged pair that stopped being unmet; one release of a joint cut empty,
  changed or with a taken version.
- **Not in TD2:** automation.

### Q1 — API acceptance tests: needs and the reads that show them

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.042Q1/` (a temporary project, D11) holds 16 acceptance
tests in the namespace `Tcms.IntegrationTests.Acceptance.Needs`, each citing its `AC<k>` and `TP-` id:
AC1, AC2 (a CI token adds and removes a need; a person with no grant on the project is refused), AC3,
AC4, AC5 and AC13 as the issue, card and release reads show them, AC6 and AC16. They build and list, 16 of
them; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~110k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 6k (TD2's
examples 6k more if landed); spec `## Acceptance criteria`, `## API surface` 10k; plan §2 4k. Harness and
`Acceptance/Cut/` as patterns ~14k. Project and shim 3k; two classes and helpers 12k; read-back 6k; churn
×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.042Q1 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.042Q1 --no-build --list-tests`; the list shows 16 tests. It runs none.

- The project is as `docs/specs/parallel-work-rules.md` says: references
  `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, one `QSuiteSetup` (`[SetUpFixture]` calling
  `new SuiteSetup().StartAsync()` and `StopAsync()`), helpers inside the project named `Need…`, not in
  `Tcms.slnx`, nothing written under `Harness/`. If the harness has no build output yet, build
  `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- Classes: `NeedLinkTests` (12: AC1 two, AC2 two, AC3 five, AC4 two, AC16 one), `NeedReadTests` (4: AC5,
  AC6 behind and not behind, AC13).
- Expected values are the literals of TD2's cases, or of the spec and plan §2's tables where TD2 has not
  landed; never computed by a copy of the rule.
- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** the cut's behaviour (Q2), UI (Q3), CLI and MCP (Q4), the rule's unit tables (B2), running
  anything.

### B2 — needs, and every read that shows them

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `addIssueNeed` and `removeIssueNeed` work per plan §2; the issue detail, board cards,
`getReleaseContents`, `getCutPreview` and the agent context carry their needs; `NeedCheck` passes plan
§2's two tables in `tests/Tcms.Tracker.UnitTests/Releases/NeedCheckTests.cs`, its branches covered by
that class; the counter `tcms.tracker.needs.changed` counts (named in `As built`). Q1's 16 acceptance tests
pass.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 4k; spec
`## Data flow`, `## API surface`, `## Error handling` 7k. `IssueViews.cs`, the card readers,
`ReleaseContentsReader.cs`, `ReleaseCutService.cs`'s preview, `AgentContextService.cs`,
`IssueWriteService.cs`'s history ~32k; Q1's classes ~8k. Four files created 10k, changes 8k, a test 3k;
read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~NeedCheck"`,
`dotnet test tests/Tcms.Acceptance.042Q1`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q1's tests: a compile error, a fixture that does not start or a path the
  contract does not have is a wiring repair, named in `As built`; never an assertion, data or timeout.
- A board page reads its needs in one query over its issue ids, never one per card.
- Repository reads need a transaction, or RLS returns no rows.
- Design the `NeedCheck` tests branch by branch against the floor G1 measures; measure nothing.
- **Not in B2:** `also`, the acknowledgment, the refusal (B3).

### Q2 — API acceptance tests: the cut and the joint cut

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.042Q2/` (a temporary project, D11) holds 12 acceptance
tests in the namespace `Tcms.IntegrationTests.Acceptance.Needs`, each citing its `AC<k>` and `TP-` id:
AC7 (three: needed in another stack's open release, held back, in no release), AC8 (two: refused until
acknowledged; a need added since the preview is refused and nothing is cut), AC11, AC12 (the preview
offers the add), AC14, AC9 (two: all cut; one refusing release refuses all), AC10 (the unmet read follows
hold-backs and the added release) and AC15's server half (the `409` names the same unmet pairs). They
build and list, 12 of them; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~95k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 5k (TD2's
examples 5k more if landed); spec `## Acceptance criteria`, `## API surface`, `## Error handling` 10k; plan
§2 4k. Harness and `Acceptance/Cut/` as patterns ~12k. Project and shim 3k; two classes and helpers 10k;
read-back 5k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.042Q2 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.042Q2 --no-build --list-tests`; the list shows 12 tests. It runs none.

- Same project shape as Q1, helpers named `Joint…`.
- Classes: `CutNeedsTests` (8: AC7, AC8, AC11, AC12, AC14), `JointCutTests` (4: AC9, AC10, AC15).
- A refused joint cut is asserted on every release: each still `OPEN`, no next release made.
- Expected values are the literals of TD2's cases (spec and plan §2's tables where TD2 has not landed),
  never computed by a copy of the unmet rule.
- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** needs and their reads (Q1), UI (Q3), CLI and MCP (Q4), running anything.

### B3 — the cut refuses an unmet need, and cuts several releases

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `cutRelease` follows plan §2's joint cut: unacknowledged unmet needs answer
`409 release-needs-unmet`; `also` cuts several releases in one transaction; the audit names what was cut
without; the counter `tcms.tracker.releases.cut_without_needs` counts (named in `As built`). Q2's 12
acceptance tests pass, and `JointCutRulesTests.cs` covers the branches of what it changed.
**Depends on:** Q2 (the tests it turns green), B2 (same solution; the reader and the check).
**Budget:** ~120k. Floor 25k; skill `be-dotnet` 8k. Plan §2 and plan 041 §2's cut 6k; spec `## Data
flow`, `## Error handling` 5k. `ReleaseCutService.cs`, `CutRules.cs`, `CutBody.cs`,
`ReleaseCutEndpoints.cs` ~24k; Q2's two classes ~10k. Changes 12k, a test class 5k; read-back 10k; churn
×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~JointCutRules|FullyQualifiedName~NeedCheck"`,
`dotnet test tests/Tcms.Acceptance.042Q2`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites; plan 041's cut tests are G1's.

- Yours is the first run of Q2's tests: wiring repairs only, named in `As built`.
- Every release's old row is saved as `CUT` before its next is inserted (`uq_release_open_per_stack`).
- Lock in release id order, never in the order the request names them.
- Design the `JointCutRules` tests branch by branch against the floor G1 measures; measure nothing.
- **Not in B3:** the screens, CLI, MCP.

### Q3 — web journey tests: needs on the pages, and the cut page

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/tracker/NeedsJourneys.test.tsx` holds 8 Vitest + RTL journey
tests, each citing its `AC<k>` or `J<n>` and its `TP-` id, titled "J1 …" (a Member adds and removes a need
from either issue and both pages show it), "AC5 …" (the board card names what it needs and what needs it
and marks a behind need in words), "AC13 …" (a cut release's rows show needs, a story's tasks' included,
and the mark goes when the other release catches up), "J2 …" (the cut page lists unmet needs and the
needed side's notes, and confirm needs **Cut without them**), "J3 …" (**Cut … too** adds a release, one
confirmation cuts both), "AC10 …" (adding the release clears warnings, holding back a needed issue brings
one back), "AC11 …" and "AC12 …" (the needing issue's note offers to cut that too; **Add to release**
brings in a done or waiting issue). They compile (`tsc -b`, lint) and list, 8 of them; none is run and none
asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~100k. Floor 25k; skill `fe-react` 8k. TD1's rows 4k; spec `## Experience`, `## Acceptance
criteria` 11k. An existing page test, `src/test/fixtures.ts`, `renderingIntoAnErrorBoundary` and the
router-render helper as patterns ~20k. Eight tests 18k; read-back 6k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/tracker/NeedsJourneys.test.tsx)`;
the list shows 8 tests. It runs none.

- It runs beside backend tasks, never beside FE1 or FE2 (D12): `tsc -b` compiles the whole tree.
- Drive the screens through the app's router at their routes (the issue page, the board, the release's
  page and its cut page) and the existing render helper; import no file FE1 or FE2 creates, so the file
  compiles before they exist. Fetch doubles come from `src/test/fixtures.ts` (C1 built the new shapes) and
  anchor path-keyed arms (`/^\/issues\/[^/]+$/`).
- Never build your own `QueryClient`.
- **Read-only from here:** FE1 and FE2 treat these tests as the spec and repair wiring only (a label or a
  role name they chose differently from `## Experience`).
- **Not in Q3:** component and unit tests (FE1, FE2), package tests (Q4), the server.

### Q4 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/issueNeeds.acceptance.test.ts` (4 tests: `issue need` and `issue unneed`
send the two operations and `issue show` prints both lists; `release cut STACK --with STACK` prints the
unmet needs and cuts nothing without `--accept-unmet`, `--yes` or not; with `--accept-unmet` it sends
`also` and the acknowledged pairs) and `packages/mcp/src/issueNeeds.acceptance.test.ts` (3 tests:
`tcms_write_issue` `need` and `unneed` send the operations, `tcms_read_issue` shows both lists, and no cut
action is offered), each citing `AC2`, `AC15` or the surface spec and its `TP-` id, through the contract's
fetch doubles. They build and list, 7 of them; none is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~75k. Floor 25k; skill `tooling:tool-capability-contract` 8k. TD1's rows 3k; spec `## API
surface` 5k. An existing CLI and MCP issue test and `packages/client/src/test/fixtures.ts` as patterns
~14k. Seven tests 8k; read-back 5k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/issueNeeds.acceptance.test.ts && npx vitest list --root mcp src/issueNeeds.acceptance.test.ts)`;
the lists show 4 and 3 tests. It runs none.

- It never runs beside T1 (D12), and builds in the root script's order (`npm run build`), never
  `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates.
- **Read-only from here:** T1 treats these tests as the spec and repairs wiring only.
- **Not in Q4:** the web (Q3), the server, T1's own unit tests.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms issue need KEY ON_KEY` and `tcms issue unneed KEY ON_KEY` work and `issue show`
prints both lists; `tcms release cut STACK --with STACK… --accept-unmet` prints the unmet needs and cuts
all or none; `release show` marks a behind need; `tcms_write_issue` gains `need` and `unneed` (a delete
arm), `tcms_read_issue` and `tcms_read_release` show needs. Q4's 7 acceptance tests pass (AC2 and AC15
through the contract fixtures), `issueNeeds.test.ts` beside each package's sources covers the branches,
and the surface spec lists the change.
**Depends on:** Q4 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~110k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 4k;
`packages/cli/src/commands.ts`, `reads.ts`, `writes.ts` issue and release-cut parts ~22k;
`packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts` ~18k; Q4's two files ~4k. Changes 14k; tests 6k;
read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/issueNeeds && npx vitest run --root mcp src/issueNeeds && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`.
Do not run the unfiltered suites.

- Yours is the first run of Q4's tests: wiring repairs only, named in `As built`.
- With unmet needs and no `--accept-unmet` the command cuts nothing, `--yes` or not.
- MCP gets no cut.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- **Not in T1:** the web app; the server (it binds to the contract).

### FE1 — the issue's needs, the card marks, the release rows

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screens S1, S2 and S4 work: a Member adds and removes a need from either issue, the
board card names what it needs and what needs it, and a cut release's rows show needs with behind ones
marked. Q3's "J1 …", "AC5 …" and "AC13 …" tests pass, and component tests of its own cover the needs
panel, the card face and the release rows.
**Depends on:** Q3 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~130k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 7k; `IssueDetailPage.tsx`,
`BoardCardFace.tsx`, `ReleaseContentsView.tsx`, `api/queries/issues.ts`, `keys.ts`, `lib/labels.ts` ~36k;
fixtures 6k; Q3's file ~4k. One component and queries 14k; changes 8k; component tests 8k; read-back 10k;
churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/tracker/NeedsPanel src/features/board/BoardCardFace src/features/releases/ReleaseContentsView && npx vitest run src/features/tracker/NeedsJourneys.test.tsx -t "J1 |AC5 |AC13 ")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q3 tests: wiring repairs only, named in `As built`.
- `NeedStage`'s labels go in `lib/labels.ts` with `satisfies Record<…>`.
- "behind" is text and icon, never colour alone.
- A change invalidates both issues' queries and the board.
- **Not in FE1:** the cut page (FE2), the journey tests (Q3 wrote them).

### FE2 — the cut page warns and cuts both

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screen S3 works: unmet needs and the needed side's notes are listed, **Cut … too**
adds a release as a section, warnings follow sections and ticks, **Add to release** brings in a done or
waiting issue, and confirm needs **Cut without them** while anything is unmet. Q3's "J2 …", "J3 …",
"AC10 …", "AC11 …" and "AC12 …" tests pass, and `cutNeeds.test.ts` and component tests of its own cover
its branches.
**Depends on:** Q3 (the tests it turns green), FE1 (queries; same tree).
**Budget:** ~125k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Data flow` 8k; plan §2's
tables 2k; `CutReleasePage.tsx`, `api/queries/releases.ts`, its tests ~32k; fixtures 6k; Q3's file ~4k.
`cutNeeds.ts` and its test 5k; page changes 12k; component tests 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/cutNeeds src/features/releases/CutReleasePage && npx vitest run src/features/tracker/NeedsJourneys.test.tsx -t "J2 |J3 |AC10 |AC11 |AC12 ")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q3 tests: wiring repairs only, named in `As built`.
- `cutNeeds.ts` is pure and tested against plan §2's unmet table (D6).
- Ticks and added sections survive a `release-changed` or `release-needs-unmet` reload; the
  acknowledgment is unticked again.
- The request sends the unmet pairs shown, never a bare yes.
- **Not in FE2:** closing (F10), the journey tests (Q3 wrote them).

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 042 start` and the fold of `Tcms.Acceptance.042Q1` and
`…Q2` into `backend/tests/Tcms.IntegrationTests/Acceptance/Needs/`, locally these are green: the .NET
solution's build with warnings as errors and every test project (the folded acceptance tests included),
the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release
pack. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is
checked line by line. `Status:` records what is built but unverified: J1–J3 proven only by fetch-double
RTL tests, never driven against the server, and each telemetry signal (the counters
`tcms.tracker.needs.changed` and `tcms.tracker.releases.cut_without_needs`, the span `tracker.release.cut`
with `releases`) that no test asserts.
**Depends on:** B3, T1, FE2.
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §4, D3–D6, D11 5k; TD1's
Definition of Done 3k. The fold 8k. Gate output and the fix loop (12k + 2k × 11) 34k; fixes ~22k; churn
×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/042/base PLAN_HEAD=refs/plan-queue/042/head
# after `scripts/plan-integrate.sh 042 start`: fold every Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Needs && for n in 1 2; do
  for f in $(find tests/Tcms.Acceptance.042Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Needs/; done
  git rm -rf -q tests/Tcms.Acceptance.042Q$n && rm -rf tests/Tcms.Acceptance.042Q$n; done)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel042)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`. The fix loop: reproduce each
failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close.
A failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried
until green. In a Q test (folded or not) you repair wiring only, named in `As built`; a test you believe
wrong stays red as a dated `D<n>` with both readings, and the user resolves it.

- **Not in G1:** feature work, product documentation (DOC1), any hand check: nothing here starts the app,
  a browser or a stack.
- **First (D9):** `scripts/plan-integrate.sh 042 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/042/base` against `refs/plan-queue/042/head`. **Then the fold:** each Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/Needs/` with no assertion changes (a helper-name clash is a rename, never a merge of two bodies), the `QSuiteSetup` shims and both projects are deleted, and `grep -rn "Acceptance.042Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 042 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release guide in `docs/business-model/` describe the need link,
the card and row marks, the cut's warning and the joint cut, and the CLI and MCP commands, as the code at
HEAD does; `docs/deliveries/042-issues-that-ship-together.md` states what people can do now, what works
differently (a cut with unmet needs must be acknowledged) and which acceptance criteria were not
delivered.
**Depends on:** G1.
**Budget:** ~100k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k;
`docs/business-model/INDEX.md` and the guide ~10k; `docs/features.md` release and issue sections ~8k; code
at HEAD ~14k; changes 8k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Needs / Needed by*, *Behind* and *Joint cut* (2026-12-20) gain their "Called in code".
- Closing's warning is F10's: listed as not delivered here.
- This task deletes the last prompt block, so it files the plan (Close-out step 8).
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
locally. Nothing here starts until plan 041 is built. None of them starts the app, a browser or a stack:
what no test proves is written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~100k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~110k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~80k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~85k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~110k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2 | ~140k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2 | ~95k |
| B3 | `be` | `be-dotnet` | Q2, B2 | Q3, Q4, T1, FE1, FE2 | ~120k |
| Q3 | `fe` | `fe-react` | TD1, C1 | B3, Q4, T1 | ~100k |
| Q4 | `ts` | `tooling-engineer` | TD1, C1 | B3, Q3, FE1, FE2 | ~75k |
| T1 | `ts` | `tooling-engineer` | Q4, C1 | B3, FE1, FE2 | ~110k |
| FE1 | `fe` | `fe-react` | Q3, C1 | B3, T1 | ~130k |
| FE2 | `fe` | `fe-react` | Q3, FE1 | B3, T1 | ~125k |
| G1 | `be` | `be-dotnet` | B3, T1, FE2 | — | ~145k |
| DOC1 | `docs` | `documenter` | G1 | — | ~100k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D10); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts and Q2 is written beside it; when Q2 and B2 have landed, B3
starts, and Q3 (the web journeys) and Q4 (the package tests) are written beside it, side by side. T1 starts
once Q4 has landed, FE1 once Q3 has landed, and both bind to the contract, not to B3 (D13), so they run
beside B3; FE2 follows FE1, and T1 runs beside FE1 and FE2. Q3 never runs beside FE1 or FE2, Q4 never
beside T1, and no two `fe` tasks or two `ts` tasks run together (D12). G1 waits for B3, T1 and FE2, then
DOC1.

All fifteen prompts are live.

---

### C1 — the contract: needs, and the joint cut (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/specs/openapi.yaml carries the spec's `## API surface`: addIssueNeed, removeIssueNeed,
the six schemas, needs/neededBy on the issue detail and board cards, needs on ReleaseIssue, its tasks,
CutPreview and the agent context, also and acknowledgedNeeds on CutInput, also on CutResult, and 409
release-needs-unmet on cutRelease. Both TypeScript copies are regenerated, both fixture factories build
the new shapes, and the web app builds.

Read, in this order:
1. CLAUDE.md ("Working agreement").
2. The plan: §2 (names, problem types), D1, task C1.
3. docs/specs/2026-12-20-issues-that-ship-together-design.md: `## API surface`, `## Error handling`.
4. docs/specs/openapi.yaml: the issue detail, board card, cut and agent context paths and schemas.
5. The plan: "Close-out — every task".

Traps:
- With no `cutRelease` operation in openapi.yaml, stop with "PLAN_QUEUE: BLOCKED plan 041 is not built".
- Every schema and inline object needs `required`; nullable members are required and nullable.
  CutInput.also and acknowledgedNeeds are optional.
- Regenerate both copies (frontend and packages/client). The C# models are B1's.

Gate: own tests
  (cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)
  (cd frontend && npm ci && npm run build && npx vitest run src/features/tracker src/features/board src/features/releases)
Do not run the unfiltered suites.

Commit: `feat(contract): issue needs and the joint cut (042 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V27, scaffolded entity, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: backend/db/migrations/V27__issue_dependency.sql creates the spec's `## Data model` and applies
after V26; issue_dependency is forced-RLS, passes SchemaConventionTests and refuses a row on itself (a
test in Schema/); the C# models are regenerated; the two new operations answer 501; cutRelease with a
non-empty `also` answers 501; the changed responses serve empty lists; the build is green.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4 (halfway stop), D1, D2, task B1.
3. The spec: `## Data model`.
4. backend/db/migrations/V*__release_cut.sql (the RLS block and grants to copy),
   backend/tests/Tcms.Server.UnitTests/ContractStubEndpointsTests.cs.
5. The plan: "Close-out — every task".

Traps:
- Without backend/db/migrations/V*__release_cut.sql, stop with
  "PLAN_QUEUE: BLOCKED plan 041 is not built".
- The primary key starts with company_id.
- A cut must never accept `also` and ignore it: 501 until B3.
- Entities through tools/scaffold.sh, never by hand.
- Update the ERD (docs/specs/2026-07-30-tcms-erd.md).

Gate: own tests
  cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.ContractGen.Tests
  dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"
  dotnet test tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."

Commit: `feat(tracker): V27 issue needs, 501 stubs (042 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/test-plans/042-issues-that-ship-together.md has a TP- scenario for each of AC1–AC16,
each bound to its executor (Q1 for the API-read criteria AC1–AC6, AC13 and AC16; Q2 for AC7–AC12, AC14 and
AC15's server half; B2 and B3 for the stage, behind and unmet tables; Q3 for the pages' halves of AC1, AC5
and AC7–AC13 and J1–J3; Q4 for AC2's and AC15's CLI and MCP half), the harness looked up from the repo,
Definition of Ready and Done.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4, D3, D6, D11, D12, task TD1.
3. docs/specs/2026-12-20-issues-that-ship-together-design.md: `## Acceptance criteria`, `## Testing`,
   `## API surface`.
4. backend/tests/Tcms.IntegrationTests/Harness/ and Acceptance/Cut/.
5. The plan: "Close-out — every task".

Traps:
- There is no browser e2e project: UI criteria are Vitest + RTL journey tests (Q3); nobody walks them.
- The joint cut's all-or-nothing needs a scenario per refusing release.
- Every criterion has exactly one executor Q; where a criterion has a server half and a page or CLI half,
  one scenario per half, each bound to the Q that holds it.

Gate: none — a document; your own review is the check.

Commit: `docs(qa): test plan for issues that ship together (042 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/test-cases/042-issues-that-ship-together.md holds a case for every one of AC1–AC16 and a
journey case for J1–J3, each citing docs/specs/2026-12-20-issues-that-ship-together-design.md AC<k> and
its TP- row, with worked examples as literals.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (the behind and unmet tables), task TD2.
3. docs/test-plans/042-issues-that-ship-together.md.
4. The spec: `## Acceptance criteria`, `## Data flow`, `## Error handling`, `## Experience`.
5. The plan: "Close-out — every task".

Include: every stage pair of needing and needed; needed held back, needing held back, both; a task under a
story needing a task of another stack; a chain of three stacks; a mutual pair; a need added between
preview and confirm; an acknowledged pair that stopped being unmet; one release of a joint cut empty,
changed or with a taken version.

Gate: none — a suite of documents.

Commit: `docs(qa): test cases for issues that ship together (042 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests: needs and the reads that show them (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/042-issues-that-ship-together.md (skills include
`qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.042Q1/, a temporary project, holds 16 acceptance tests in the
namespace Tcms.IntegrationTests.Acceptance.Needs, each citing its AC<k> and TP- id: AC1, AC2 (a CI token
adds and removes a need; a person with no grant on the project is refused), AC3, AC4, AC5 and AC13 as the
issue, card and release reads show them, AC6 and AC16. They build and list, 16 of them; none is run and
none asserts 501 or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D11, task Q1.
4. docs/test-plans/042-issues-that-ship-together.md, and docs/test-cases/042-issues-that-ship-together.md
   if it has landed.
5. The spec: `## Acceptance criteria`, `## API surface`, `## Error handling`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and Acceptance/Cut/ as patterns.
7. The plan: "Close-out — every task".

Classes: NeedLinkTests (12: AC1 two, AC2 two, AC3 five, AC4 two, AC16 one), NeedReadTests (4: AC5, AC6
behind and not behind, AC13).

Traps:
- The project references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, holds one QSuiteSetup
  ([SetUpFixture] calling new SuiteSetup().StartAsync() and StopAsync()), keeps its helpers inside the
  project named Need…, is not in Tcms.slnx, and writes nothing under Harness/.
- If the harness has no build output, build tests/Tcms.IntegrationTests once; never Tcms.slnx.
- Expected values are the literals of TD2's cases (the spec and plan §2's tables where TD2 has not
  landed), never computed by a copy of the rule.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B2 is the first run. The cut's behaviour is Q2's; UI is Q3's; CLI and MCP are Q4's.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.042Q1 --no-dependencies
  dotnet test tests/Tcms.Acceptance.042Q1 --no-build --list-tests
The list shows 16 tests. Run none of them.

Commit: `test(needs): acceptance tests for needs and the reads that show them (042 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — needs, and every read that shows them (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/042-issues-that-ship-together.md.

Deliverable: addIssueNeed and removeIssueNeed work per plan §2; the issue detail, board cards,
getReleaseContents, getCutPreview and the agent context carry their needs; NeedCheck passes plan §2's two
tables in tests/Tcms.Tracker.UnitTests/Releases/NeedCheckTests.cs, its branches covered by that class; the
counter tcms.tracker.needs.changed counts (name it in As built). Q1's 16 acceptance tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (stage, behind, unmet, the one reader, adding), D11, task B2.
3. The spec: `## Data flow`, `## API surface`, `## Error handling`.
4. backend/tests/Tcms.Acceptance.042Q1/ (the tests you turn green; read-only).
5. In backend/src/Tcms.Tracker: Issues/IssueViews.cs, Issues/IssueWriteService.cs (history),
   Boards/ProjectCardsReader.cs and BoardCardService.cs, Releases/ReleaseContentsReader.cs and
   ReleaseCutService.cs, Agent/AgentContextService.cs.
6. The plan: "Close-out — every task".

Traps:
- Leave issue_link alone: it is the test-case link and is replaced wholesale on write.
- Deleted or epic ends are hidden by the reader, nowhere else.
- One query per page of cards, never one per card.
- Repository reads need a transaction, or RLS returns no rows.
- Design the NeedCheck tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q2 is written beside you in its own project, outside Tcms.slnx: leave tests/Tcms.Acceptance.042Q2 alone.
- `also`, the acknowledgment and the cut's refusal are B3's.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~NeedCheck"
  dotnet test tests/Tcms.Acceptance.042Q1
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(tracker): issue needs, shown on issues, cards and releases (042 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — API acceptance tests: the cut and the joint cut (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/042-issues-that-ship-together.md (skills include
`qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.042Q2/, a temporary project, holds 12 acceptance tests in the
namespace Tcms.IntegrationTests.Acceptance.Needs, each citing its AC<k> and TP- id: AC7 (three: needed in
another stack's open release, held back, in no release), AC8 (two: refused until acknowledged; a need added
since the preview is refused and nothing is cut), AC11, AC12 (the preview offers the add), AC14, AC9 (two:
all cut; one refusing release refuses all), AC10 (the unmet read follows hold-backs and the added release)
and AC15's server half (the 409 names the same unmet pairs). They build and list, 12 of them; none is run
and none asserts 501 or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2 (unmet, the joint cut), D11, task Q2.
4. docs/test-plans/042-issues-that-ship-together.md, and docs/test-cases/042-issues-that-ship-together.md
   if it has landed.
5. The spec: `## Acceptance criteria`, `## API surface`, `## Error handling`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and Acceptance/Cut/ as patterns.
7. The plan: "Close-out — every task".

Classes: CutNeedsTests (8: AC7, AC8, AC11, AC12, AC14), JointCutTests (4: AC9, AC10, AC15).

Traps:
- Same project shape as Q1 (reference ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, one
  QSuiteSetup, not in Tcms.slnx, nothing under Harness/); your helpers are named Joint….
- A refused joint cut is asserted on every release: each still OPEN, no next release made.
- Expected values are the literals of TD2's cases (the spec and plan §2's tables where TD2 has not
  landed), never computed by a copy of the unmet rule.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B3 is the first run. Needs and their reads are Q1's; leave tests/Tcms.Acceptance.042Q1
  alone (B2 is running it).

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.042Q2 --no-dependencies
  dotnet test tests/Tcms.Acceptance.042Q2 --no-build --list-tests
The list shows 12 tests. Run none of them.

Commit: `test(needs): acceptance tests for the cut and the joint cut (042 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — the cut refuses an unmet need, and cuts several releases (be-dotnet, be)

````
Depends on: Q2, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/042-issues-that-ship-together.md.

Deliverable: cutRelease follows plan §2's joint cut: unacknowledged unmet needs answer 409
release-needs-unmet; `also` cuts several releases in one transaction; the audit names what was cut
without; the counter tcms.tracker.releases.cut_without_needs counts (name it in As built). Q2's 12
acceptance tests pass, and tests/Tcms.Tracker.UnitTests/Releases/JointCutRulesTests.cs covers the branches
of what you changed.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (unmet, the joint cut), D11, task B3; docs/plans/implemented/041-cut-a-release.md (or
   docs/plans/041-cut-a-release.md) §2, the cut's order.
3. The spec: `## Data flow`, `## Error handling`.
4. backend/tests/Tcms.Acceptance.042Q2/ (the tests you turn green; read-only).
5. backend/src/Tcms.Tracker/Releases/: ReleaseCutService.cs, CutRules.cs, CutBody.cs,
   ReleaseCutEndpoints.cs, NeedCheck.cs.
6. The plan: "Close-out — every task".

Traps:
- Lock in release id order, never in the order the request names them.
- Every release's checks run before any write.
- Save each old release as CUT before inserting its next (uq_release_open_per_stack).
- Extra acknowledged pairs are ignored; a missing one refuses.
- Design the JointCutRules tests branch by branch (the 80% floor is G1's to measure); measure no coverage
  here. Plan 041's cut tests are G1's, not yours.
- Other tasks run beside you in frontend/ and packages/: touch only backend/.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~JointCutRules|FullyQualifiedName~NeedCheck"
  dotnet test tests/Tcms.Acceptance.042Q2
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(tracker): a cut checks needs and cuts several releases at once (042 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q3 — web journey tests: needs on the pages, and the cut page (fe-react, fe)

````
Depends on: TD1, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task Q3 of docs/plans/042-issues-that-ship-together.md.

Deliverable: frontend/src/features/tracker/NeedsJourneys.test.tsx holds 8 Vitest + RTL journey tests, each
citing its AC<k> or J<n> and its TP- id, titled "J1 …" (a Member adds and removes a need from either issue
and both pages show it), "AC5 …" (the board card names what it needs and what needs it and marks a behind
need in words), "AC13 …" (a cut release's rows show needs, a story's tasks' included, and the mark goes
when the other release catches up), "J2 …" (the cut page lists unmet needs and the needed side's notes, and
confirm needs Cut without them), "J3 …" (Cut … too adds a release, one confirmation cuts both), "AC10 …"
(adding the release clears warnings, holding back a needed issue brings one back), "AC11 …" and "AC12 …"
(the needing issue's note offers to cut that too; Add to release brings in a done or waiting issue). They
compile and list, 8 of them; none is run and none asserts a placeholder.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules the suites enforce").
2. The plan: D11, D12, task Q3.
3. docs/test-plans/042-issues-that-ship-together.md, and docs/test-cases/042-issues-that-ship-together.md
   if it has landed.
4. The spec: `## Experience` (S1–S4, J1–J3), `## Acceptance criteria` AC1, AC5, AC7–AC13.
5. An existing page test (frontend/src/features/releases/ReleaseDetailPage.test.tsx), src/test/fixtures.ts
   and the router-render helper it uses, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You run beside backend tasks only, never beside FE1 or FE2: tsc -b compiles the whole tree.
- Drive the screens through the app's router at their routes (the issue page, the board, the release's page
  and its cut page) with the existing render helper; import no file FE1 or FE2 creates, so the file
  compiles before they exist.
- Fetch doubles come from src/test/fixtures.ts (C1 built the new shapes); anchor path-keyed arms
  (/^\/issues\/[^/]+$/) so a sub-resource is not caught by a prefix.
- Never build your own QueryClient; a render into an error boundary needs renderingIntoAnErrorBoundary().
- You run none of them: FE1 turns "J1", "AC5" and "AC13" green, FE2 the other five.
- Touch only this one file.

Gate: own tests
  (cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/tracker/NeedsJourneys.test.tsx)
The list shows 8 tests. Run none of them.

Commit: `test(web): journey tests for needs and the cut page (042 Q3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q4 — package acceptance tests: the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: TD1, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task Q4 of docs/plans/042-issues-that-ship-together.md.

Deliverable: packages/cli/src/issueNeeds.acceptance.test.ts (4 tests: issue need and issue unneed send the
two operations and issue show prints both lists; release cut STACK --with STACK prints the unmet needs and
cuts nothing without --accept-unmet, --yes or not; with --accept-unmet it sends also and the acknowledged
pairs) and packages/mcp/src/issueNeeds.acceptance.test.ts (3 tests: tcms_write_issue need and unneed send
the operations, tcms_read_issue shows both lists, and no cut action is offered), each citing AC2, AC15 or
the surface spec and its TP- id, through the contract's fetch doubles. They build and list, 7 of them; none
is run.

Read, in this order:
1. CLAUDE.md ("The TS client, the CLI and the MCP server").
2. The plan: D11, D12, task Q4.
3. docs/test-plans/042-issues-that-ship-together.md, and docs/test-cases/042-issues-that-ship-together.md
   if it has landed.
4. The spec: `## API surface`, AC2, AC15; docs/specs/2026-08-08-mcp-tool-and-command-surface.md.
5. An existing CLI and MCP issue test, and packages/client/src/test/fixtures.ts, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You never run beside T1: build in the root script's order (npm run build), never --workspaces.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates, so the files compile before it exists.
- Expected bodies are literals checked against openapi.yaml, never built by copying the CLI's own code.
- MCP gets no cut: assert the cut action is not offered.
- You run none of them: T1 is the first run. Touch only these two files.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/issueNeeds.acceptance.test.ts && npx vitest list --root mcp src/issueNeeds.acceptance.test.ts)
The lists show 4 and 3 tests. Run none of them.

Commit: `test(cli,mcp): acceptance tests for issue needs and the joint cut (042 Q4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: Q4, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: `tcms issue need KEY ON_KEY` and `tcms issue unneed KEY ON_KEY` work and `issue show` prints
both lists; `tcms release cut STACK --with STACK… --accept-unmet` prints the unmet needs and cuts all or
none; `release show` marks a behind need; tcms_write_issue gains `need` and `unneed` (a delete arm),
tcms_read_issue and tcms_read_release show needs. Q4's 7 acceptance tests pass (AC2 and AC15 through the
contract fixtures), issueNeeds.test.ts beside each package's sources covers the branches, and the surface
spec lists the change.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, D12, D13, task T1.
3. The spec: `## API surface`, AC2, AC15.
4. packages/cli/src/issueNeeds.acceptance.test.ts and packages/mcp/src/issueNeeds.acceptance.test.ts (the
   tests you turn green; read-only).
5. packages/cli/src/commands.ts, reads.ts, writes.ts (issue and release cut); packages/mcp/src/tool.ts,
   reads.ts, writes.ts (the issue tool, and the `unlink` arm as the delete pattern);
   docs/specs/2026-08-08-mcp-tool-and-command-surface.md.
6. The plan: "Close-out — every task".

Traps:
- You bind to the contract, not to the server: B3 may still be running; touch nothing under backend/ or
  frontend/.
- With unmet needs and no --accept-unmet the command cuts nothing, --yes or not.
- MCP gets no cut.
- The packages build order is client → cli → mcp (`npm run build`).
- packages/gateway/src/tools.generated.json, when it exists, is regenerated the way plan 040 T1 did.
- Design your own issueNeeds.test.ts branch by branch (the 80% floor is G1's to measure); measure no
  coverage here.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/issueNeeds && npx vitest run --root mcp src/issueNeeds && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)
Do not run the unfiltered suites.

Commit: `feat(cli,mcp): issue needs and the joint cut (042 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the issue's needs, the card marks, the release rows (fe-react, fe)

````
Depends on: Q3, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: spec screens S1, S2 and S4 work: a Member adds and removes a need from either issue, the board
card names what it needs and what needs it, and a cut release's rows show needs with behind ones marked.
Q3's "J1 …", "AC5 …" and "AC13 …" tests pass, and component tests of your own cover the needs panel, the
card face and the release rows.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules").
2. The plan: D12, D13, task FE1.
3. The spec: `## Experience` (S1, S2, S4, J1), `## Error handling`.
4. frontend/src/features/tracker/NeedsJourneys.test.tsx (the tests you turn green; read-only).
5. frontend/src: features/tracker/IssueDetailPage.tsx, features/board/BoardCardFace.tsx,
   features/releases/ReleaseContentsView.tsx, api/queries/ (issues, keys), lib/labels.ts.
6. The plan: "Close-out — every task".

Traps:
- You bind to the contract, not to the server: B3 may still be running; touch nothing under backend/.
- One `keys` factory in keys.ts; a change invalidates both issues and the board.
- NeedStage labels in lib/labels.ts with `satisfies Record<…>`.
- "behind" is text and icon, never colour alone.
- A search result of the same stack, an epic or the issue itself is not offered.
- You write no journey test: Q3 wrote them. A label or role Q3 names differently from what you built is a
  wiring repair to name in As built, never a change of its assertion.
- Never build your own QueryClient in a test. The build is the gate (`npm run build`), never
  `tsc --noEmit`; lint is 0 warnings.
- Another task may be running in packages/: touch only frontend/.

Gate: own tests
  (cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/tracker/NeedsPanel src/features/board/BoardCardFace src/features/releases/ReleaseContentsView && npx vitest run src/features/tracker/NeedsJourneys.test.tsx -t "J1 |AC5 |AC13 ")
Do not run the unfiltered suites.

Commit: `feat(web): issue needs on the issue, the card and the release (042 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — the cut page warns and cuts both (fe-react, fe)

````
Depends on: Q3, FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/042-issues-that-ship-together.md.

Deliverable: spec screen S3 works: unmet needs and the needed side's notes are listed, "Cut … too" adds a
release as a section, warnings follow sections and ticks, "Add to release" brings in a done or waiting
issue, and confirm needs "Cut without them" while anything is unmet. Q3's "J2 …", "J3 …", "AC10 …",
"AC11 …" and "AC12 …" tests pass, and cutNeeds.test.ts and component tests of your own cover its branches.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules").
2. The plan: §2 (unmet and its table), D6, D12, D13, task FE2.
3. The spec: `## Data flow`, `## Experience` (S3, J2, J3).
4. frontend/src/features/tracker/NeedsJourneys.test.tsx (the tests you turn green; read-only).
5. frontend/src/features/releases/CutReleasePage.tsx and its tests, api/queries/releases.ts.
6. The plan: "Close-out — every task".

Traps:
- You bind to the contract, not to the server: B3 may still be running; touch nothing under backend/.
- cutNeeds.ts is pure and tested against the plan's unmet table; the server's answer decides.
- Ticks and added sections survive a release-changed or release-needs-unmet reload; the acknowledgment is
  unticked again.
- The request sends the unmet pairs shown, never a bare yes.
- You write no journey test: Q3 wrote them; a label mismatch is a wiring repair named in As built.
- A render that trips an error boundary fails a Vitest test unless it says why.
- Another task may be running in packages/: touch only frontend/.

Gate: own tests
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/cutNeeds src/features/releases/CutReleasePage && npx vitest run src/features/tracker/NeedsJourneys.test.tsx -t "J2 |J3 |AC10 |AC11 |AC12 ")
Do not run the unfiltered suites.

Commit: `feat(web): the cut warns about needs and cuts both releases (042 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B3, T1, FE2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: after `scripts/plan-integrate.sh 042 start` and the fold of Tcms.Acceptance.042Q1 and …Q2 into
backend/tests/Tcms.IntegrationTests/Acceptance/Needs/, locally these are green: the .NET build with
warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint,
smoke suite and full Vitest run, the packages build, lint, tests and release pack. Branch coverage ≥ 80%
over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. Status
records what is built but unverified: J1–J3 proven only by fetch-double RTL tests, never driven against
the server, and each telemetry signal (the counters tcms.tracker.needs.changed and
tcms.tracker.releases.cut_without_needs, the span tracker.release.cut with releases) that no test asserts.

First (D9): `scripts/plan-integrate.sh 042 start`. It records this plan's own diff as refs/plan-queue/042/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 042 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/042/base against refs/plan-queue/042/head, never against HEAD: after the merge HEAD holds other plans' files.
Then the fold, before any test runs: each Q project's tests and helpers move to
backend/tests/Tcms.IntegrationTests/Acceptance/Needs/ — a move, no assertion changes — and the QSuiteSetup
shims and both projects are deleted. A helper-name clash is a rename, never a merge of two bodies.
`grep -rn "Acceptance.042Q" backend` finds nothing afterwards.
Last, after your commit: `scripts/plan-integrate.sh 042 done`.

Read, in this order:
1. CLAUDE.md.
2. docs/specs/parallel-work-rules.md: "Plans in parallel", "Tests one task ahead of the code".
3. The plan: §3, §4, D3–D6, D11, task G1 (its gate commands).
4. TD1's Definition of Done in docs/test-plans/042-issues-that-ship-together.md.
5. The plan: "Close-out — every task".

Traps:
- The frontend gate is `npm run build`, never `tsc --noEmit`; lint is 0 warnings.
- A render that trips an error boundary fails a Vitest test unless it says why; never build a QueryClient.
- The packages build order is client → cli → mcp (`npm run build`).
- Never run the whole set to check one fix.
- In a Q test you repair wiring only, named in As built; a test you believe wrong stays red as a dated D<n>
  with both readings.
- Check nothing by hand: no app, browser or stack is started; what no test proves goes in Status as built
  but unverified.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
run the commands in task G1's block, then the coverage figures it names. Fix what you find by the fix loop:
reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set
once to close; a failure that moves between runs is fixed in the code, never retried until green. A failure
may belong to any earlier task.

Commit: `chore: issues that ship together, gated whole (042 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/features.md and the release guide in docs/business-model/ describe the need link, the
card and row marks, the cut's warning and the joint cut, and the CLI and MCP commands, as the code at HEAD
does; docs/deliveries/042-issues-that-ship-together.md states what people can do now, what works
differently (a cut with unmet needs must be acknowledged) and which acceptance criteria were not
delivered.

First (D9): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. CLAUDE.md.
2. The plan: every As built note, task DOC1.
3. The spec: `## Goal`, `## Acceptance criteria` — for purpose, never as proof of what was built.
4. docs/business-model/INDEX.md, the release guide, docs/features.md's release and issue sections, then
   the code.
5. The plan: "Close-out — every task".

Traps:
- What was not built is listed under Not delivered, never described as built; closing's warning is F10's.
- The glossary rows Needs / Needed by, Behind and Joint cut gain "Called in code".

Gate: own tests — the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: issues that ship together (042 DOC1)`.
This task deletes the last prompt block: file the plan (Close-out step 8).
Close out per the plan's "Close-out — every task" before you stop.
````
