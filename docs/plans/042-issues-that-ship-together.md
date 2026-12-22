# 042 — Issues that ship together — plan (2026-12-20)

**Goal:** A Member says that an issue needs an issue of another stack; both issues and their cards show
it; a cut warns when one would go to testers without the other, and cuts both releases in one
confirmation. Spec: `docs/specs/2026-12-20-issues-that-ship-together-design.md` (system plan 024, F9).

**Status:** Built and gated: C1 to FE2 and G1. Needs are added, removed and shown through the API, the web pages, the CLI and MCP; a cut refuses an unmet need nobody acknowledged, and `also` cuts several releases in one transaction. Next: DOC1. **Red, none of them this plan's (D23):** 13 tests of `Tcms.IntegrationTests` (plan 038 D17 and D20, plan 040 D26, D27 and D29) and web `AC7 TP-007` (plan 050 D17). **Coverage (D24):** .NET 90.7% and web 93.4% of the changed files' branches; packages 95.7% of the changed lines' branches, 72.9% over whole files. **Built but unverified:** J1–J3 are proven only by RTL tests over fetch doubles, and the web app, the CLI and MCP were never driven against the real server; no test asserts the counters `tcms.tracker.needs.changed` and `tcms.tracker.releases.cut_without_needs` or the `releases` tag of the span `tracker.release.cut`; no test races two cuts, a cut and an issue write, or two adds of one need, or asserts a joint cut's lock order (TP-052); `packages/gateway`'s own tests did not run here (no `NODE_AUTH_TOKEN`), so CI's `gateway` job is their first run. **Open for the user:** D22 (lock order), and D18's limit (`release cut --with` takes no next version or date for a further release). **Runs after plan 041** (D8).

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
| Migration, table | ~~`V27__issue_dependency.sql`~~ → `V37__issue_dependency.sql` (renumbered by G1, 2026-12-22); `issue_dependency` (`company_id`, `issue_id`, `needs_issue_id`, `created_at`, `created_by`) |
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
| B1 | ~~`backend/db/migrations/V27__issue_dependency.sql`~~ → `V37__issue_dependency.sql`; scaffolded `IssueDependency*.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where the changed views are built; the ERD |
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

**D14 — What the contract fixes beyond the spec's wording (C1, 2026-12-22).** (a) `NeedLink.releaseId` and
`version` are null exactly when `stage` is `NOT_IN_RELEASE`. The spec marks both optional and does not say
what an issue only targeting a release serves; the other reading is to name the targeted release. Chosen
because the stage rule says its work is in no release, and the page's offers for such an issue need no
release id. (b) `CutRef.nextVersion` and `nextTargetDate` are required and nullable, as on `CutInput`; the
spec writes them `?`. (c) `CutPreview.needs` is ordered by the needing issue's number, then the needed
one's; the spec's "the other issue's number" does not apply to a list of pairs. (d) `CutResult.also` is in
the order `CutInput.also` named the releases, not in lock order. Cost: B2 and B3 build to these four.

**D15 — C1 edited tests of plan 041 (2026-12-22).** `needs` is required on `BoardIssueCard` and on a release
issue's tasks, so four test files stopped compiling and the web build is C1's deliverable. In
`CutJourneys.test.tsx`, `CutReleasePage.test.tsx` and `ReleaseContentsView.test.tsx` only the local
`issue()` helper's parameter type changed, to the factory's; `cardMove.test.ts`'s hand-built card gained
`needs: []` and `neededBy: []`. No assertion, expected value or timeout changed. The other reading is that
no earlier plan's test is touched and the members are optional in the contract, which the spec's "every
inline object carries its `required` array" rules out. Cost: none.

**D16 — `V27` sorts before plan 041's migration, not after it (B1, 2026-12-22).** B1's deliverable says
`V27__issue_dependency.sql` applies after `V26`. There is no `V26`: plan 041's migration reached `master` as
`V36__release_cut.sql`, after `V35`. B1 kept D2's pre-assigned `V27`, so on a fresh database it applies before
`V35` and `V36`; it depends on neither (`company`, `issue` and `app_user` only), and G1's
`scripts/plan-integrate.sh` renumbers it past `V36` (D9). The other reading is to name it `V37` now. Cost: G1
also edits `TcmsMigratorTests`' version list, which the script's search for `V27__` does not find.

**D17 — `ReleaseIssue.needs` is optional in the contract (FE1, 2026-12-22).** `openapi.yaml`'s `ReleaseIssue`
declares `needs` in `properties` and leaves it out of `required`, so both TypeScript copies type it `needs?`;
`tasks[].needs` is required. The spec's `## API surface` says every schema carries its `required` array and the
description says "empty when none", which reads as an omission by C1; the other reading is that it is optional on
purpose. FE1 did not edit the contract (not its file, and a regeneration writes under `backend/`, where another task
was running): `ReleaseContentsRow.tsx` reads `issue.needs ?? []`. G1 resolves it: add `needs` to `required`,
regenerate the three copies, drop the `?? []` and fix any hand-built value that stops compiling. Cost: none on screen.

**D18 — On the command line `--next-version` and `--next-date` name the first stack's next release only
(T1, 2026-12-22).** The spec gives each release of a joint cut its own next version and target date, and
the plan's command is `release cut STACK --with STACK… --accept-unmet` with no spelling for a second
one's. So a `--with` stack is sent `null` for both: it takes its proposed version and no date. The other
reading is a value per stack (`--next-version Backend=2.6`), which the two flags' plan 041 syntax does not
have. Cost: a Manager who wants to choose them cuts from the web page, or edits the new release with
`release edit`.

**D19 — A needed issue with no stack is offered nothing, even when it is done (FE2, 2026-12-22).** The spec's
unmet table puts "Done or merged, but in no release" → **Add to release** above "Anything else in no release" →
"not merged yet" or "has no stack". The other reading is that row order: a done issue whose stack was cleared
reads "done, not in a release" with the button. The page says "has no stack" and offers nothing, because the
include is refused with `release-needs-stack` for such an issue (TD2's basis Q-4 left it open). Cost: a Manager
gives it a stack on its own page, or from the waiting list when it is there.

**D20 — A joint cut's counts are lines in the one bar, not a footer per section (FE2, 2026-12-22).** The spec's S3
says "each footer keeps its counts". The bar with the confirm button shows one line per release, named by stack
and version, so all counts are read where the cut is confirmed. The other reading is a footer under each release's
section. Cost: none on the journeys; a section's counts are not beside its list.

**D21 — Every refusal of a cut names its release, a single cut's too (B3, 2026-12-22).** Plan §2 says a refusal
from any release names its stack and version, in the joint cut's paragraph. Built: each `cutRelease` refusal that is one
release's opens its `detail` with `<stack> <version>: `, with or without `also`; the preview's `release-not-open` does
not, and `release-needs-unmet` names its pairs. The other reading is that only a cut with `also` names it and a single
cut keeps plan 041's sentences. Cost: a single cut's `detail` gained a prefix.

**D22 — A joint cut locks release rows in an order the other writers do not use (B3, 2026-12-22; open, G1 puts it to the
user).** Built as §2 says: release rows `FOR UPDATE` in release id order. `HoldMembershipAsync` (plan 041's one
membership lock) share-locks open releases in **stack** id order; `PullRequestHandler` takes every active stack's, and an
issue moving between stacks takes two. The two orders differ once an older stack has been cut, since its next release
has the newer id. A joint cut and such a write can then each hold one release and wait for the other; Postgres aborts
one of the two, which fails, and nothing is half-written. The other reading is to lock the cut's releases in stack id
order: each stack has one open release, so it orders two cuts just as fully and matches every writer; it is one line in
`ReleaseCutService.LockAsync` (`named.OrderBy(release => release.StackId)`). Not made, because the spec, §2 and the task
all say release id order. Cost until decided: a rare failed request under concurrency; no test races it.
G1 (2026-12-22) put the question to the user in its session and got no answer, so the code is as built and this stays open.

**D23 — The older reds stay red (2026-12-22, G1).** The deliverable says every test project and the full Vitest run are
green. One reading: G1 makes them green, editing whatever test or code that takes. The other, taken as plan 041 D26 took
it: a red that an earlier plan recorded as a test it believes wrong is read-only here and the user's to resolve. The 13 in
`Tcms.IntegrationTests` are 038's D17 (six `GitHubConnectionTests` rows) and D20 (`IssuePullRequestReadTests` for `Ci`,
`WS8`), and 040's D26 (two frozen-release rows), D27 (one bodiless `404`) and D29 (two AI-off rows); they are the same 13
tests 041's gate left, and each still fails the way its decision says. The web one is 050's D17 (`AC7 TP-007`). Cost:
`tests.yml` stays red nightly, and two lines of the Definition of Done are not met as written.

**D24 — Which branches the 80% floor counts in `packages/` (2026-12-22, G1).** G1 says "the plan's changed files"; §4 and
the plan rules say "the plan's code". Over whole files the changed packages sources hold 72.9% (1,492 of 2,046: CLI 66.4%,
MCP 82.8%), the shortfall being older code in the CLI's `reads.ts`, `context.ts` and `main.ts`. On the lines this plan
added or changed they hold 95.7% (111 of 116). G1 took the lines, as 040 D32 and 041 D27 did, and added no test for code
this plan did not write. .NET and web pass over whole files. Cost: the CLI's whole files stay under the floor.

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
- **As built (2026-12-22):** `docs/specs/openapi.yaml` carries `addIssueNeed` (`:9465`, with the three
  `422` types) and `removeIssueNeed` (`:9500`), both "Requires `issue:write`" and answering `Issue`;
  `CutRef`, `NeedStage`, `NeedLink`, `CardNeed`, `IssueNeed`, `NeedPair` (from `:23300`);
  `409 release-needs-unmet` on `cutRelease`. Newly required: `needs`, `neededBy` on `Issue` and
  `BoardIssueCard` (not `work`'s `BoardCard`); `needs` on `ReleaseIssue`, on its `tasks[]`, on `CutPreview`
  and on `AgentTaskContext`; `CutResult.also`. Both TypeScript copies regenerated. Factories: `needLink`,
  `cardNeed`, `issueNeed`, `needPair`, `cutRef` (`packages/client/src/test/fixtures.ts`); `aNeedLink`,
  `aCardNeed`, `anIssueNeed`, `aNeedPair`, `aCutRef` (`frontend/src/test/fixtures.ts`). `releaseIssue` /
  `aReleaseIssue` serve a task given without `needs` with an empty list. `frontend/src/api/types.ts` gained
  the six aliases. Readings and test edits: D14, D15. Gate green: `packages/client` 3 files, 13 tests; web
  build and 38 files, 649 tests (the same counts as before the edit). Also run: the whole packages build,
  lint at 0 in the three packages and the web app, filtered `client` / `cli` / `mcp` tests (12, 241, 293),
  and a temporary test, since deleted, that walked the factories' bodies against the contract.
  **`Tcms.ContractGen.Tests` is red until B1**: 2 of 23 fail
  (`Should_DeclareOneTypePerComponentSchema_When_TheModelsAreCompiled`,
  `Should_MatchTheCommittedFile_When_RegeneratedFromTheContract`). No server serves any of this yet.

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
- **As built (2026-12-22):** `backend/db/migrations/V27__issue_dependency.sql` (D16): the table, the
  `ck_issue_dependency_not_itself` check, `ix_issue_dependency_needs`, forced RLS. `IssueDependency.cs` and
  its configuration came from `tools/scaffold.sh` over the whole Tracker module (no other file changed).
  `ContractModels.g.cs` regenerated. There is no stub table to edit: `MapContractStubs` answers `501` for
  `addIssueNeed` and `removeIssueNeed` by itself, so `ContractStubEndpointsTests.cs` is unchanged.
  `cutRelease` with a non-empty `also` answers `501` before the service is called
  (`Releases/ReleaseCutEndpoints.cs:33`; `CutBody` now binds `Also` and `AcknowledgedNeeds`). Empty lists:
  `Issues/IssueViews.cs:89`, `Boards/ProjectCards.cs:68`, `Releases/ReleaseContentsReader.cs:112` and `:120`,
  `Releases/ReleaseCutService.cs:122` (preview) and `:190` (`CutResult.also`),
  `Agent/AgentContextService.cs:29`. Tests: `Schema/IssueDependencySchemaTests.cs` (3), one `also` case in
  `ReleaseCutAnswerTests`, and the pinned counts and table lists a new table moves. ERD §7a has the table.
  Gate green: build with 0 warnings, format clean, `ContractGen` 23, stub and document 4, architecture 155,
  integration `Schema` and `Tenancy` 213. Also run: the other pinned tests edited here (server 5, tenancy 5,
  tracker 80) and `Tcms.ContractTests`, **44 of 47: 3 red until B2**, each naming only the `PUT` and `DELETE`
  `/issues/{key}/needs/{needsKey}` stubs. No test asserts the empty lists (built, unverified). No signal added.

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
- **As built (2026-12-22):** `docs/test-plans/042-issues-that-ship-together.md`: 64 rows, `TP-001`–`TP-064`
  (next free `TP-065`), AC1–AC16 and J1–J3 traced in §10.1; §10.2 gives each Q class its rows at the counts
  this plan states (Q1 16, Q2 12, Q3 8, Q4 7). TP-034–039 are the arms of one Q2 method. What the Q tasks
  need from it (§8, §12): a person with no grant gets `404`, never `403` (OQ1); a held-back needed issue
  exists only in a joint cut; no operation turns an issue into an epic, so AC16 arranges it by SQL; a joint
  cut's refusal is staged on the lowest and the highest release id; Q3's "J2 …" covers the spec's J3 and
  "J3 …" its J2 (OQ5). For the plan owner: the CLI needs a third copy of the unmet rule (OQ6), T1's gate
  runs no MCP write conformance (OQ7), the overlapping-cut and double-add races have no test (OQ8, OQ9).
  No divergence from the plan, so no new `D<n>`. Nothing was built or run (gate: none); harness claims were
  read at `5c58242a` while C1 was editing the contract in this tree.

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
- **As built (2026-12-22):** `docs/test-cases/042-issues-that-ship-together.md`: 56 cases,
  `TC-NEED-001`–`056` (P1 44, P2 10, P3 2), its Coverage Summary tracing AC1–AC16 and J1–J3 and
  `TP-001`–`059` and `061`; its basis is `042-issues-that-ship-together-basis.md`. Data set R-NEEDS (stacks
  Backend, Frontend, Mobile; `SHP-1`–`SHP-11`), with R-STAGES for the 16 stage pairs, gives the literals Q1
  and Q2 read. Journey cases follow the spec's J2 and J3, not Q3's titles (OQ5). For the plan owner, from the
  basis: `release cut --with` has no next version or target date for a further release, though AC9 gives
  each its own (Q-7, T1); unsaid: the "why" of a needed issue both done and without a stack (Q-4), a note
  for a needing issue held back in an added section (Q-5), whether **Cut without them** survives a change
  of sections (Q-6), and "behind" on the **Needed by** card mark (Q-13; FE1, Q3). No case asserts Q-4, Q-5,
  Q-6 or Q-13. No divergence from the plan, so no new `D<n>`. Nothing was built or run (gate: none).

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
- **As built (2026-12-22):** `backend/tests/Tcms.Acceptance.042Q1/` (outside `Tcms.slnx`): `NeedLinkTests` 12
  (`TP-009`–`020`), `NeedReadTests` 4 (`TP-021`–`024`), with `NeedTest`, `NeedClient`, `NeedShop` (`R-NEEDS`; the
  project is the harness's `STK`, so `SHP-n` is `STK-n`), `NeedStages` (`R-STAGES`, its cut and closed releases
  written as rows) and `QSuiteSetup`. Gate green: `dotnet build tests/Tcms.Acceptance.042Q1 --no-dependencies`
  with 0 warnings; `dotnet test … --no-build --list-tests` lists 16; format clean. **None was run.** What the
  tests pin beyond §2's words: a `need-without-stack` `detail` holds the key of the issue without a stack (spec:
  "naming which"); `DELETE` answers `404` for the same unreachable keys as `PUT` (`TC-NEED-033`); each change is
  one history entry on each issue, by the caller; `TP-012` also refuses another company's user. `TP-024` cuts
  through the API and adds its needs after Frontend's cut, and `TP-020`'s cut has no unmet need, so both stay
  valid once B3 refuses. No divergence, so no new `D<n>`.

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
- **As built (2026-12-22):** `addIssueNeed` and `removeIssueNeed` are served (`Issues/IssueNeedEndpoints.cs`,
  `IssueNeedService.cs:34`, `:40`; mapped at `Tcms.Server/TcmsApp.cs:175`). `Releases/NeedCheck.cs` holds `StageOf`,
  `Behind` and `Unmet` (`:36`) over `NeedSide`. `Issues/IssueNeedReader.cs:20` is the one read, answering
  `IssueNeeds` (new, `Issues/IssueNeeds.cs`); it fills `IssueViews.cs:91`, `ProjectCards.cs:68`,
  `ReleaseContentsReader.cs:121` (tasks too), `ReleaseCutService.cs:123` (preview) and `AgentContextService.cs:29`.
  Also touched, outside §3's row: `TcmsApp.cs`, `Tcms.Http/ProblemResults.cs` (`NeedRefused`, the three 422 types),
  `Persistence/IssueDependency.Behaviour.cs`. History: `issue.need_added` / `issue.need_removed` on both issues, the
  changes `{key, needsKey}` on the needing one and `{key, neededByKey}` on the needed one. **Signal:** counter
  `tcms.tracker.needs.changed` (`TrackerTelemetry.cs:151`), tag `action` = `add` | `remove`, counted only for a change
  that changed something. **Built but unverified:** no test asserts the counter, and no test races two adds or two
  removes. Gate green: build 0 warnings, format clean, `NeedCheck` 33, `Tcms.Acceptance.042Q1` 16 of 16 on their first
  run with **no wiring repair**, architecture 155. Also run: `Tcms.ContractTests` 47 of 47, 608 Tracker unit tests
  (Boards, Releases, Agent, Issues, registration, mappings), 11 server route and contract tests. New tests:
  `Releases/NeedCheckTests.cs`, `Issues/IssueNeedsTests.cs`; `Boards/CardWorld.cs` gained `Needs` (a helper, no
  assertion changed). Coverage not measured (G1). The prompt's "a read needs a transaction" did not apply: the company
  is set per connection (CLAUDE.md, "Tenancy"), and the reader opens none. No divergence, so no new `D<n>`.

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
- **As built (2026-12-22):** `backend/tests/Tcms.Acceptance.042Q2/`: `CutNeedsTests.cs` (8: TP-025–032) and
  `JointCutTests.cs` (4: TP-033; TP-034–038 in one test, `Should_CutNothing_When_OneReleaseOfTheSetRefuses`;
  TP-040; TP-041), over `JointTest.cs` (on plan 041's `CutTest`; stacks Backend `2.5.0`, Frontend `3.1.0`, Mobile
  `1.4.0`), `JointBodies.cs`, `JointNeedClient.cs` and `QSuiteSetup.cs`. Gate: build 0 warnings, 0 errors;
  `--list-tests` names 12; `dotnet format whitespace … --folder --verify-no-changes` exits 0. None was run, so
  their wiring is built but unverified. What the tests pin beyond the spec's wording: the cut's audit
  `cutWithoutNeeds` holds issue keys (any JSON shape) and is empty or absent when nothing was cut without;
  `CutResult.also` follows the request (Mobile, then Backend, against id order). Not asserted: which release's
  audit row holds which pair of a joint cut (TC-NEED-029, assumption Q-3).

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
- **As built (2026-12-22):** `cutRelease` cuts one release or several (`Releases/ReleaseCutService.cs:153`): every
  release's checks and then the unmet needs run before the first write (`:298`), locks at `:245` (stacks shared, then
  release rows by release id, then their issues). Pure rules in `CutRules.cs`: `ChoicesOf` (`:51`), `Under`,
  `Unacknowledged` (`:82`); `CutDecision.NeedsUnmet`; `409 release-needs-unmet` is
  `ProblemResults.ReleaseNeedsUnmet` (`Tcms.Http/ProblemResults.cs:192`). `also` binds the new `CutRefBody`, not the
  contract's `CutRef`, whose date would be read in the server's local zone; a missing list is a field error filed as
  `also[n].<field>`, and an entry with no release or one named twice is a `400` on `also[n].releaseId`. The
  `release.cut` audit row of each release always holds `cutWithoutNeeds`, an array of `{key, needsKey}` for the pairs
  whose needing issue is in that release, empty when none. **Signals:** counter
  `tcms.tracker.releases.cut_without_needs` (`TrackerTelemetry.cs:86`), one per release cut with such a pair; the span
  `tracker.release.cut` has tag `releases`; `tcms.tracker.releases.cut` and the log line now count each release. Also
  touched, outside §3's row: `CutOutcome.cs` (`Refused` carries the release's name), `CutRefBody.cs`,
  `Tcms.Http/ProblemResult.cs` (`About`), `ProblemResults.cs`, `TrackerTelemetry.cs`; B1's
  `Should_AnswerNotImplemented_When_TheCutNamesFurtherReleases` is deleted with the `501`. Gate green: build 0 warnings,
  format clean, `JointCutRules|NeedCheck` 49 (16 new), `Tcms.Acceptance.042Q2` 12 of 12 on their first run with **no
  wiring repair**, architecture 155. Also run: `Tcms.ContractTests` 47 of 47, `Tcms.Tracker.UnitTests` 1220.
  **Built but unverified:** no test asserts the counter or the tag, covers the `404` for a release of another project,
  or races two cuts; plan 041's cut tests were not run (G1's). Coverage not measured (G1). Divergences: D21; open: D22.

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
- **As built (2026-12-22):** `frontend/src/features/tracker/NeedsJourneys.test.tsx`, 8 tests: `J1 TP-001
  AC1 AC3`, `AC5 TP-004`, `AC13 TP-008`, `J2 TP-002 AC7 AC8`, `J3 TP-003 AC9`, `AC10 TP-005`, `AC11
  TP-006`, `AC12 TP-007`. Gate green: `tsc -b` (exit 0, the file in `tsconfig.app.json`), lint exit 0,
  `vitest list` shows the 8; FE1's `-t` filter selects 3 and FE2's 5. **Unverified: no test has run.** No
  file of FE1's or FE2's is imported. Where the spec names no control the tests assume (also in the file's
  header): a need search result is an option, button or menu item named by its key, and one activation adds
  it; `Needs.RemoveButton` removes at once, with no confirmation; `ReleaseContents.NeedMark` is the whole
  "Needs …" line, behind or not; a release row's tasks stay behind a disclosure saying "task"; each release
  of a joint cut, the first included, is a `CutRelease.ReleaseSection` with its own version and date
  fields; a section's checkbox keeps the name "Hold back <key>"; **Cut without them** is a checkbox; **Add
  to release** posts `release/include` and nothing else; the need search reads `GET /issues`, as the spec's
  matrix says, and no double answers `/issues/search`. The exact copy asserted is the spec's.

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
- **As built (2026-12-22):** `packages/cli/src/issueNeeds.acceptance.test.ts` (4: TP-042–045) and
  `packages/mcp/src/issueNeeds.acceptance.test.ts` (3: TP-046–048). Gate green: `npm ci`, `npm run build`
  (which type-checks the two files), lint exit 0 in the three packages, `vitest list` shows 4 and 3.
  **Unverified: no test has run**, so the fixtures have not crossed the contract checker. No file of T1's is
  imported. What the tests fix beyond the spec: MCP takes `{action: 'need' | 'unneed', issue, needs}`,
  `needs` being the needed issue's key; `issue show` heads the lists `Needs` and then `Needed by`, each
  entry with key, title, stack name and status name; an unmet pair has both keys on one output line;
  `acknowledgedNeeds` holds the unmet pairs and no met one, in any order; `tcms_read_issue` answers `needs`
  and `neededBy` with `key`, `title`, `stage`, `version`, `behind`. `issue unneed` is run with `--yes`, so
  whether it asks first is T1's call. The cut doubles answer `GET` of projects, stacks, releases (one list
  for every stack), `rl-1`, `rl-3` and their cut previews; any other read answers `500`.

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
- **As built (2026-12-22):** CLI `issue need` / `issue unneed` (`packages/cli/src/writes.ts:1927`, `:1952`)
  and `release cut --with STACK… --accept-unmet` (`:2511`): one request, all or none. The unmet rule,
  the why-lines and the need tables are `packages/cli/src/needs.ts` (new). `issue show`, `issue context` and
  `release show` of a cut release print needs. MCP: `tcms_write_issue` `need` (state) and `unneed` (delete,
  `targets: issue, needs`); `tcms_read_issue` (and its `context`) and `tcms_read_release` `contents` answer
  needs as `{key, title, stack, status, stage, version, mergeWaiting, behind}`. Still 52 tools; surface spec
  §3.18; `tools.generated.json` regenerated (`tcms_write_issue` now `deletes: true`).
  Calls made: `issue unneed` asks first, as `doc unlink` does; unmet needs without `--accept-unmet` exit
  **6** (the server's `409`), `--yes` or not; with `--with`, `--hold` takes a key of any release in the cut
  (D18 for the next version and date); both surfaces refuse a need key that is not `ABC-1` before any
  request, since it is a path segment; `issue context` prints needs although the spec's consumer table lists
  the agent context for MCP only. A refusal of consent for `unneed` says "removed" (`mcp/src/server.ts`).
  Two pins moved, neither an acceptance test: `mcp/src/server.test.ts` (nine tools marked destructive) and
  both `writeConformance.test.ts` tables. Q4's 7 tests passed with **no wiring repair**. Gate green
  (exit 0): build, lint, cli 256, mcp 12, client 10. The gate line's `src/reads.test.ts` does not exist for
  the CLI, so it matched nothing; also run green: `cli` `main.test.ts` and `releaseCut*`, `mcp` `writes`,
  `server`, `reads`, `writeConformance`, `toolScopes`, `releaseCut*`, `sorting*`, `guideCopies`, and
  `client` `citedFiles` and `tierClaims`. **Built and unverified:** nothing has called the real server (D13);
  `packages/gateway`'s own tests were not run (not installed here).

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
- **As built (2026-12-22):** S1 is `features/tracker/NeedsPanel.tsx` (two panels, **Needs** and **Needed by**, on
  every non-epic issue); `useAddIssueNeed` and `useRemoveIssueNeed` in `api/queries/issues.ts` sweep every issue,
  board and release read. S2 is `NeedsMark` in `features/board/BoardCardFace.tsx:357`; "behind" is drawn on **Needs**
  only, as the spec's S2 sentence reads. S4 is `NeedMarks` in `features/releases/ReleaseContentsRow.tsx` (not
  `ReleaseContentsView.tsx`, which holds no row), one line per need, on rows and task lines. New beside §3's list:
  `components/BehindMark.tsx`; `needStageLabels` and `needWhere` are in `lib/labels.ts`; `keys.ts` needed no new
  key. `ReleaseIssue.needs` is read with `?? []` (D17). Q3's `J1 TP-001 AC1 AC3`, `AC5 TP-004` and `AC13 TP-008`
  pass on the file as written: **no wiring repair**. Gate green: `npm ci`, `npm run build`, `npm run lint` (oxlint,
  0), `NeedsPanel` + `BoardCardFace` + `ReleaseContentsView` 59 passed, the journeys 3 passed (5 skipped).
  **Built but unverified:** nothing ran against the real server; the older issue-page tests
  (`IssueDetailPage`, `IssueStackRelease`, `SortingJourneys`, the whole-app files) were not run, only read for
  colliding queries; branch coverage is G1's to measure.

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
- **As built (2026-12-22):** S3 is `features/releases/CutReleasePage.tsx` (`CutForm` `:93`, the request `:201`) with,
  beside §3's list, `CutReleaseSection.tsx` (`ReleaseFrame` and one release's body), `CutNeedsLists.tsx` (unmet and
  notes) and `cutChoice.ts`; the rule is `cutNeeds.ts:47`. `api/queries/releases.ts:251` `useAddedCutPreviews`;
  `useAddWaitingIssue(projectId)` lost its `releaseId` and sweeps every preview (`keys.cutPreviewRoot`, new in
  `keys.ts`), so `CutWaitingList` lost that prop. New test ids: `CutRelease.AddNeededButton`, `NeedIssueLink`,
  `NeedsError`, `AddedRelease.{Loading,Error,Stale}`; `CutRelease.ReleaseSection` wraps a single release too.
  Calls made: **Cut without them** covers the pairs on screen when ticked, so a new pair unticks it and it survives
  other changes of sections or ticks; `?look=` narrows every release's list; a needing issue held back in an added
  section gets no note; in a joint cut a taken version or a refused field shows beside the button, not on a field;
  D19, D20. Q3's `J2 TP-002`, `J3 TP-003`, `AC10 TP-005`, `AC11 TP-006`, `AC12 TP-007` pass on the file as written:
  **no wiring repair**. Gate green: `npm run build`, `npm run lint` (oxlint, 0), `cutNeeds` + `CutReleasePage` 52
  passed, the journeys 5 passed (3 skipped). **Built but unverified:** nothing ran against the real server (the joint
  cut there is B3's); `CutJourneys.test.tsx` was not run, only read for colliding queries; branch coverage is G1's to
  measure.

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

- **As built (2026-12-22):** `scripts/plan-integrate.sh 042 start`: `master` (`5c58242a`) was already merged in, no
  conflict; `V27__issue_dependency.sql` → `V37__issue_dependency.sql`, with `TcmsMigratorTests`, the message in
  `SchemaConventionTests`, the ERD, the spec's migration row and §2 and §3 here following. Fold: 11 files to
  `backend/tests/Tcms.IntegrationTests/Acceptance/Needs/` as exact renames, no helper renamed, shims and projects deleted,
  `grep -rn "Acceptance.042Q" backend` empty. D17 done: `needs` is in `ReleaseIssue.required`, the three copies are
  regenerated and the three `?? []` are gone. Found by the whole set and fixed: the shipped user guide did not list
  `issue need` and `issue unneed` (`cli/src/guideCopies.test.ts`), so `frontend/src/features/help/sections.tsx` has them
  and `release cut --with`. One test added for TP-039, which no Q class held:
  `Acceptance/Needs/JointCutScopeTests.cs` (a release named twice is `400`; one of another project or company is `404`;
  nothing is cut). No product behaviour changed.
  Gate: build 0 warnings, format clean; 23 .NET test projects 5,929 passed; `Tcms.IntegrationTests` 5,976 of 5,989 in
  57 min (D23), then the new test with the 28 folded ones, 29 of 29; packages build, lint, cli 387, client 258, mcp 463,
  `pack:release`; web build, lint, smoke 1,789, Vitest 4,176 of 4,177 (D23); coverage D24. The integration suite was not
  run a second time: after its run only that test and the guide's lines changed. `@vitest/coverage-v8` installed
  `--no-save` in `packages/`. Not committed by this task: the queue commits.
  **Definition of Done:** P1 rows — each with a task executor ran green, except TP-052's lock-order clause, named in
  `Status:`. AC1–AC16 — each has a passing acceptance test; Q1 16, Q2 12, Q3 8, Q4 7. No acceptance test skipped or
  re-asserted. TP-034–038 green. Build and format met; "every test project green" not met (D23). Coverage met (D24).
  `grep` met. `Status:` names the unverified. No blocker or major defect of this plan's is open; D22 is open. §12: OQ1–OQ4,
  OQ5 and OQ7 answered (OQ7: the whole `mcp` suite ran green); OQ6, OQ8, OQ9 and OQ10 stand, for DOC1's delivery note.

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

Landed: TD1, C1, TD2, Q3, Q4, B1, FE1, T1, Q2, Q1, FE2, B2, B3, G1 (2026-12-22). Every other prompt is live.

---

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
- The delivery note carries what G1 left open: D18's CLI limit; D22; the unverified list in `Status:`; the test plan's
  §12 rows OQ6 (the unmet rule exists three times), OQ8 and OQ9 (races untested) and OQ10 (the assistant can add a need
  and not remove one); and the test cases' basis questions Q-4, Q-5, Q-6 and Q-13, which no case asserts. The migration
  is `V37`. D23's reds belong to plans 038, 040 and 050, not to this delivery.
- The glossary rows Needs / Needed by, Behind and Joint cut gain "Called in code".

Gate: own tests — the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: issues that ship together (042 DOC1)`.
This task deletes the last prompt block: file the plan (Close-out step 8).
Close out per the plan's "Close-out — every task" before you stop.
````
