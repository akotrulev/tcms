# 051 — Sprint and testing workspace — plan (2026-12-25)

**Goal:** Today (what do I do next), the Board with its story drawer, the Ship room with its proof map and
the focus runner replace Home, the Work board view and the project Overview, on a stack's open release.
Three computed reads are added: Today's ranked list, a release's proof, a release's changes since yesterday.
Spec: `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`.

**Status:** Built and on `master` since 2026-12-25 (`5a41b2ba`…`aa970d5c`, not pushed): the three reads,
Today and Activity, the Board with its sprint strip and story drawer, the Ship room with its proof map,
the focus runner, the new project tabs and the phone bottom bar; old addresses redirect. Every gate is
green locally but one Storage unit test that fails only while this machine's disk is under the
free-space floor (it predates the plan). Seen working in a browser on a seeded stack at 1440 px and
390 px: Today, the Board, the drawer, linking cases, a run started from the drawer, two results in the
focus runner, the story turning Proven, the Ship room turning Ready to cut, the proof map, the
redirects. **Built but unverified:** Today's Start testing in a browser (J1), a failed or blocked
result's path through the Ship room, a project with several stacks, the Activity page, the dark
palette, a screen reader. **Not done:** product documentation and the delivery note (DOC1 was not run),
so `docs/features.md` and `docs/business-model/` still describe Home, Overview and the Work board view.

**Re-cut lean on 2026-12-25, on the owner's word ("implement it directly with subagents"):** TD1, TD2, Q1,
Q2, Q3 and DOC1 are not run, and the owner opted out of the test-design documents. Each implementation
task writes the tests its block names itself, in the file its `Q` task would have written; B1 runs inside
B2's session; FE5 runs in a worktree of its own beside FE1–FE4. Tasks are started as Sonnet subagents by
the session that wrote this plan, on `master`, at most three at once (D1); the blocks below are what each
is pointed at, and its as-built notes come back in its report. G1 still runs the whole set once.

**Run as (2026-12-25):** a shared web task, FE0, was added (D11); seven tasks ran at once, each in a
worktree of its own, on the owner's word (D12); G1 ran as two closing sessions (D13). The session that
started the tasks wrote the notes below from their reports.

## Prompts — one per task

No prompt is live. C1, B1, B2, B3 and FE1–FE5 landed, with FE0 beside them (D11); G1's run was made by
two closing sessions (D13); TD1, TD2, Q1, Q2, Q3 and DOC1 were not run (the re-cut above). Each task
block in §5 carries its as-built note. Filed on 2026-12-25.

## 1. What already exists, and what is missing

| Need | Today | Gap |
|---|---|---|
| One thing to do next, ranked | `GET /home/needs-you`, oldest first, cap 200 (`backend/src/Tcms.Work/Home/NeedsYouService.cs:28`, `HomeRules.cs:130`) | no ranking, no next item, nothing about open releases |
| Testing work before the cut on that list | every testing kind reads `CUT` releases only (`NeedsYouFacts.cs`) | two kinds for open releases |
| A story's cases with results for its release | `GET /releases/{releaseId}/issues/{key}/cases` refuses an open release (`Releases/Cases/ReleaseCaseService.cs:57`) | a read for an open release, for every issue at once |
| Whether a story is proven | `CaseResultRules.SuggestedOf` (`Releases/Cases/CaseResultRules.cs:73`), per issue of a cut release | a proof state per counted issue and a verdict per release |
| Whether a release can be cut | `GET /releases/{releaseId}/readiness` (`ReadinessService.cs:26`): counts results from before a story's last change | a verdict from proof |
| What changed since yesterday | `GET /home/activity?since=1d` is today from 00:00 UTC, per project (`HomeRules.cs:34`) | a per-release feed from the previous working day |
| Start a run of a story's cases | `useRunCases` (`frontend/src/features/releases/useRunCases.ts:19`) lands on the run page, from a cut release only | used from Today, the drawer and the map; lands in the runner |
| Landing page | `HomePage` at `/` (`frontend/src/features/dashboard/HomePage.tsx`) | Today; Activity for the rest |
| The board | a view of Work (`features/tracker/WorkTablePage.tsx:114`, default `table`); a card links to `/issues/:key` and shows no test fact (`features/board/BoardCardFace.tsx`) | its own page, the strip, the mark, the chips, the drawer |
| Can we ship | `ProjectOverviewPage` tiles (`features/projects/ProjectOverviewPage.tsx:294`) | the Ship room and the proof map |
| Focused execution | `?mode=focus`, default `split`, with the top bar; a verdict returns to the run page (`features/runs/ExecutionPage.tsx:706`) | focus by default, no bar, next case, return to `from` |
| Project tabs | Work, Test cases, Test plans, Test runs, Releases, Documents (`app/nav.ts:229`); `'Work'` hardcoded as the tab that never folds (`app/ProjectTabs.tsx:36`); no bottom bar | the new order, the divider, the bottom bar |
| A side sheet | — (`components/ui` has none) | `components/ui/sheet.tsx` |

## 2. What the tasks implement

The spec decides the behaviour; this section holds what the tasks share beyond it.

**The rules** are the spec's `## The rules`: proof state, release verdict, changes since yesterday, the two
new kinds, the three tiers and the order. Each table is a pure class with a unit test per row.

**Auth and refusals.** `getToday`: any signed-in user or token; projects without `project:read` and
archived ones are left out; a `projectId` that is not a UUID is `400`, one the caller cannot read `404`.
`getReleaseProof`, `getReleaseChanges`: `project:read`; a release that does not exist or whose project the
caller cannot read is `404`. No operation records anything.

**Where the code goes.**

| Piece | Place |
|---|---|
| Proof rule, proof read, `IReleaseProofs` | `backend/src/Tcms.Tracker/Releases/Proof/` |
| Changes read, working days | `backend/src/Tcms.Tracker/Releases/Changes/` |
| Today | `backend/src/Tcms.Work/Home/Today*.cs` |
| The interface and its records | `backend/src/Tcms.Project/IReleaseProofs.cs` |
| Web queries | `frontend/src/api/queries/today.ts`, `releases.ts` |
| Screens | `frontend/src/features/today/`, `features/board/`, `features/shiproom/`, `features/runs/`, `features/dashboard/ActivityPage.tsx` |
| Shell | `frontend/src/app/{nav.ts,ProjectTabs.tsx,BottomTabs.tsx,router.tsx,routeMeta.ts}` |

**Routes.** `/` Today · `/activity` · `/projects/:projectId` → `/projects/:projectId/today` ·
`/projects/:projectId/board` (`?board`, `?stack`, `?show`, `?issue`) · `/projects/:projectId/work`
(`?view=board` → the Board) · `/projects/:projectId/ship-room` (`?stack`) ·
`/projects/:projectId/ship-room/proof` (`?stack`, `?case`, `?as=list`) · the execution route
(`?mode`, `?from`). All `csr`, as every route of this Vite app.

**The design reference** is `docs/prototypes/sprint-and-testing/combined/` (eight HTML files with inline
styles). It fixes layout, hierarchy and wording. The app's tokens, kit and components are used as they
are; where the reference and the spec differ, the spec wins (`## Defaults taken`).

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, `frontend/src/api/types.ts`, both `contractBodies.ts` if a shared region needs it |
| B1 | `backend/src/Tcms.Http/Contract/ContractModels.g.cs`, the stub exemptions in `backend/tests/Tcms.ContractTests`, `backend/src/Tcms.Project/IReleaseProofs.cs`, `Tcms.Tracker/Releases/Proof/ReleaseProofs.cs` (not implemented) and its registration |
| TD1, TD2 | `docs/test-plans/051-sprint-and-testing-workspace.md`, `docs/test-cases/051-sprint-and-testing-workspace.md` |
| Q1 | `backend/tests/Tcms.Acceptance.051Q1/` (project file, `QSuiteSetup.cs`, `ReleaseProofTests.cs`, `ReleaseChangesTests.cs`, helpers named `Proof…`); nothing outside it |
| B2 | `Tcms.Tracker/Releases/Proof/`, `Releases/Changes/`, their registration and telemetry; `tests/Tcms.Tracker.UnitTests/Releases/{ProofRulesTests,WorkingDaysTests}.cs`; the stub exemptions |
| Q2 | `backend/tests/Tcms.Acceptance.051Q2/` (project file, `QSuiteSetup.cs`, `TodayTests.cs`, helpers named `Today…`); nothing outside it |
| B3 | `Tcms.Work/Home/{TodayRules,TodayService}.cs`, `HomeEndpoints.cs`, `WorkTelemetry.cs`; `tests/Tcms.Work.UnitTests/Home/TodayRulesTests.cs`; the stub exemptions |
| Q3 | the five journey files (new; read-only to FE1–FE5) |
| FE1 | `api/queries/{today,releases,keys,index}.ts`, `lib/labels.ts`, `features/today/`, `features/dashboard/` (Activity; `HomePage` and `NeedsYouRegion` deleted), `app/{router,nav,routeMeta}`, the older tests D7 names |
| FE2 | `features/board/{SprintBoardPage,SprintStrip,ProofMark,boardChips,StoryDrawer,StoryTests,StoryDetails,StoryActivity}`, `BoardCardFace.tsx`, `components/ui/sheet.tsx`, `features/tracker/WorkTablePage.tsx`, `app/{router,nav,routeMeta}`, the older tests D7 names |
| FE3 | `api/queries/releases.ts`, `lib/labels.ts`, `features/shiproom/`, `features/analytics/` (the moved panels), `features/projects/ProjectOverviewPage.tsx` deleted, `app/{router,nav,routeMeta}`, the older tests D7 names |
| FE4 | `app/{nav.ts,ProjectTabs.tsx,BottomTabs.tsx,AppShell.tsx,shellNav.ts,routeMeta.ts}`, the Work screen's title, the older tests D7 names |
| FE5 | `features/runs/{FocusRunner,RunQueue,ExecutionPage,executionMode,queueOrder}`, the shell flag in `app/`, `features/runs/ExecutionPage.test.tsx` |
| G1 | moves `backend/tests/Tcms.Acceptance.051Q1/` and `…Q2/` into `backend/tests/Tcms.IntegrationTests/Acceptance/Workspace/`; fixes of what the whole set finds |
| DOC1 | `docs/features.md`, `docs/business-model/`, `docs/deliveries/051-sprint-and-testing-workspace.md` |

`frontend/src/app/{router,nav,routeMeta}` are written by FE1 to FE4 in turn, which is why they follow
one another.

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running for a task
that runs a backend Q project or `Tcms.IntegrationTests`.

**Every task gates its own work** (plan format §5): it builds what it touched and runs the tests it wrote
or changed itself, filtered, the acceptance tests bound to its deliverable (turned green) and the static
checks over its files. Never a coverage measurement, the smoke suite, another plan's tests or an
unfiltered suite: those are G1's, once. No task starts the app, drives a browser or calls an endpoint by hand.

```bash
# A backend Q task (Q1, Q2): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.051Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.051Q<n> --no-build --list-tests

# A backend implementation task (B2, B3): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.<Module>.UnitTests --filter "<its own test classes>"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.051Q<n>                                 # needs Docker
dotnet test tests/Tcms.ArchitectureTests                                  # static: module references

# The web Q task (Q3): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list <its five files>)
# A web implementation task (FE1–FE5): build, lint, the folders it touched (its journey file among them)
(cd frontend && npm run build && npm run lint && npx vitest run <its folders and the older tests it updated>)
```

**Coverage floor.** At least 80% of branches over the plan's code, measured once, in G1, from the commit
that added this plan (D5). A task designs its unit tests branch by branch against that floor and measures
nothing.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green,
and nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance tests
beside the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web has met the
contract's fetch doubles and never the server, and coverage has not been measured. After B1 the three
operations answer `501`. After B2 proof and changes answer; after B3 Today. After FE1 the landing page is
Today while the project tabs still read as before; each FE task after it leaves a working app with one
more screen replaced, and only FE4 gives the tab bar its final order.

## Decisions

**D1 — The plan runs on `master`, in the one working tree, started task by task from the session that
wrote it.** The owner asked for Sonnet subagents now, and `CLAUDE.md` says to work on the current branch.
It costs the isolation Plan Queue's worktree gives: a task that has another beside it does not commit,
stash, reset or check out, and the starting session commits its files by path when it reports, as the
queue would. At most three tasks at once (the owner's standing rule).

**D2 — One web `Q` task, five files.** `docs/specs/parallel-work-rules.md`: `tsc -b` compiles everything
under `frontend/src/`, so a web test task never runs beside an `fe` task. Q3 writes one file per FE task,
so each FE task turns its own file green. It costs a large Q3 (~145k).

**D3 — B2 holds both Tracker reads.** They share the counted set, the release lookup and the endpoint
file, and one deliverable names both. Splitting them would add two sessions that reload the same files.

**D4 — No migration.** All three reads are computed. An index a read turns out to need is added by the
task that finds it, with the next free number, as a dated decision.

**D5 — Coverage is measured from the commit that added this plan**, not through `scripts/plan-integrate.sh`:
that script integrates a plan branch, and this plan has none (D1).

**D6 — Layout is not tested.** There is no browser e2e suite, and jsdom has no layout: AC26's 390 px
half and the likeness to the design reference are built but unverified until a person looks. The
keyboard half and every region's states are tested.

**D7 — An older plan's test that pins what this plan changes is updated by the FE task that changes it.**
It is rewritten to the spec's new fact and keeps what else it proves; it is deleted only with the screen
it tests, when the spec drops that screen's content. Each is named in the task's `As built`. This is not
the read-only rule: that rule protects this plan's `Q` tests.

**D8 — No CLI or MCP task.** The spec leaves `needs-you` as it is and adds no tool; `packages/client`'s
schema is regenerated by C1 because the contract changed.

**D9 — TD2 blocks only G1.** A `Q` task reads TD2's cases if they have landed, and the spec's tables otherwise.

**D10 — `IReleaseProofs` is a new interface in `Tcms.Project`, not a sixth foundation project.**
`ModuleRules` already lets Work and Tracker reference `Tcms.Project`; no row changes.

**D11 (2026-12-25) — A task the plan did not have, FE0, built the web tree's shared pieces first.** Plan:
FE1 to FE5 follow one another, each adding the hooks and routes it needs. Built: one short task
(`aaaa2ca3`) added the three read hooks and their keys, the label maps, the five routes with their header
test ids, `useStartTesting`, `useSprint` and `SprintStackPicker`, so that five screen tasks running at
once would not each invent them. It costs a task whose code no screen used on the day it landed.

**D12 (2026-12-25) — Seven tasks at once, each in a git worktree of its own; D1's "one working tree, at
most three" is superseded for this run.** The owner's word: "ok, start 7". B2, B3 and FE1–FE5 ran side by
side from `master` after C1, B1 and FE0; the starting session merged each branch with `--no-ff`, resolved
the conflicts by hand (`AppShell.tsx`, `HomeJourneys.test.tsx`, `WorkTablePage.test.tsx`) and added the
`/home/today` arm the tab bar's count needs to four journey files. It supersedes D2's "no two `fe` tasks
run together": that rule is about one tree, and each task had its own.

**D13 (2026-12-25) — G1 ran as two closing sessions, and there was nothing to fold.** Plan: one `be-dotnet`
session folds the `Q1` and `Q2` projects in and runs the whole set. Built: those projects never existed
(the re-cut), so B2 and B3 wrote their acceptance tests straight into
`backend/tests/Tcms.IntegrationTests/Acceptance/Workspace/`; a `be-dotnet` session ran the .NET set and a
`fe-react` session ran the web and packages set and wrote `app/WorkspaceCrossJourneys.test.tsx`.

**D14 (2026-12-25) — A story's open run is the one that holds what is left to run.** As first built (B2):
`ProofIssue.openRun` was the newest unfinished run of the release's version and stack holding *every*
linked case. The drawer starts a run of only the cases still to run, so that run was never found and the
drawer offered to start another. Now (`50370316`): the newest unfinished run holding every case not yet
passed, and with none left, every linked case; `ProofRules.OpenRunOf` serves both `ProofIssue.openRun` and
`IssueProof.OpenRunId`. The contract's sentence and one assertion in `ReleaseProofTests` changed with it.

**D15 (2026-12-25) — One reading of "waits for a result".** The runner's "next case" skipped only cases
with no status, while Start testing treated Untested, Retest and In progress as waiting too. Both now ask
`waitsForResult` in `frontend/src/features/runs/queueOrder.ts` (`aa970d5c`): no status, or a status of
kind UNTESTED, RETEST or WIP.

**D16 (2026-12-25) — A reopened story's `doneAt` is not the spec's.** Spec: the instant it last became
done. Built: the last move to done while it is done; for a story reopened since, the first instant it was
done. The spec's reading can be had from `audit_event` (`issue.moved`) with no migration. Left as built:
`doneAt` only orders the "since yesterday" feed.

**D17 (2026-12-25) — Calls the screen tasks took where the spec was silent, kept as built.** Today: the
third list is "Open to anyone"; the pulse shows every stack until one is picked; Start testing needs
`result:submit`; a run already begun reads "Continue testing"; no greeting and no "Not now". Board:
picking a stack hides cards that have none, epics included; the drawer shows results and starts the
runner, and records none in place; a line says when "Ready to test" hides stories still to test. Ship
room: the verdict is stricter than the release page's readiness (it also wants every done story proven),
and "biggest first" is AC19's fixed order, not a count. Runner: split mode moves on to the next case
after a result, as focus mode does.

**D18 (2026-12-25) — The Board carries two test figures that can disagree.** The column header's
"n/m passing" is the older one: the newest result of each linked case anywhere, read from the
`case_health` projection the outbox fills. The sprint strip and a card's proof mark read executions of
this release's version and stack directly. Seen in a browser: for a few seconds after two passes the
header said "0/2 passing" under a strip saying "2 passed". Left as built; one of the two should go or be
scoped to the release, and that is the owner's call.

## Answered questions (2026-12-25)

**O1 — What is the sprint: the stack's open release.**
**O2 — Where does Today live: it takes over the landing page; Home's other regions move to Activity.**
**O3 — How far does the build go where data is missing: add the backend it needs.**
**O4 — How do the screens arrive: replace in place, old addresses redirect.**
**O5 — Which tab bar: Today · Board · Ship room, then Test cases · Releases · More.**
**O6 — Where do Overview's panels go: Analytics.**
**O7 — What happens to Work's other views: one Plan entry under More.**
**O8 — How much process: the full plan format.**
**O9 — How does testing inside the sprint work: linked cases are run against the open release before the cut; verdicts stay after it.**

## Open questions

None.

## 5. Tasks

### C1 — the contract: the three reads

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: the operations `getToday`, `getReleaseProof` and `getReleaseChanges` and their schemas. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —.
**Budget:** ~105k — floor 25k, spec and plan sections 12k, the contract's home, release-case and readiness blocks 22k, fixtures and types 16k, writes 18k, build and test output 12k.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/api)`. Do not run the unfiltered suites.

- Three paths and twelve schemas, each with its `required` array; `?` members required and nullable.
- `ProofCase.outcome` reuses `ReleaseCase`'s outcome enum; `NeedsYouKind` and `getNeedsYou` do not change.
- Both `gen:api` runs; fixtures in both `fixtures.ts`; aliases in `frontend/src/api/types.ts`.
- **Not in C1:** server code (B1–B3), screens (FE1–FE5), any CLI or MCP tool (D8).
- **As built (2026-12-25):** `5a41b2ba`. Thirteen schemas, not twelve: `ReleaseCaseOutcome` was lifted out so `ProofCase.outcome` and `ReleaseCase` share it. Gate: packages' three files 13/13, `vitest run src/api` 916/916, web build and lint green.

### B1 — contract models, the stubs and the proof interface

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `ContractModels.g.cs` is regenerated from the contract; `getToday`, `getReleaseProof` and `getReleaseChanges` answer `501 not-implemented`; `Tcms.Project/IReleaseProofs.cs` is declared and registered to a class that throws not-implemented; the solution builds with no warning.
**Depends on:** C1 (the contract).
**Budget:** ~85k — floor 25k, plan sections 8k, the stub table, `IProjectStacks` and `ModuleRules` 18k, writes 10k, generator, build and test output 24k.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.ArchitectureTests`.

- `IReleaseProofs.ForOpenReleasesAsync(projectIds, cancellationToken)` returning `OpenReleaseProof` records with their `IssueProof` rows and the enum `ProofStateOf`.
- `Tcms.Tracker`'s `ReleaseProofs` throws `NotImplementedException` naming plan 051 B2.
- **Not in B1:** behaviour (B2, B3); any migration (D4).
- **As built (2026-12-25):** `0f2a9bf0`, run as a task of its own before B2. Gate: build with no warning, format clean, ContractGen 23, the Server filter 4, Contract 47, Architecture 160.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/051-sprint-and-testing-workspace.md` has a `TP-` scenario for each of AC1–AC27, each bound to its executor (the proof and changes criteria to Q1, Today's API criteria to Q2, the screens and journeys J1–J5 to Q3, the three rule tables to the unit tests of B2 and B3), the harness looked up from the repo, and a Definition of Ready and of Done.
**Depends on:** none.
**Budget:** ~90k — floor 25k, spec 22k, harness survey 18k, writes 18k, review 7k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- Every row of the three rule tables and each change kind gets its own scenario.
- AC26's 390 px half is listed as not automatable here (D6).
- **Not in TD1:** cases (TD2) and tests.
- **As built (2026-12-25):** not run. The owner's re-cut ("implement it directly with subagents") took it out; no test plan document exists.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/051-sprint-and-testing-workspace.md` holds a journey case for J1–J5 and a case for each of AC1–AC27, with worked examples for the proof states, the release verdict, the three figures sharing one total, the tier order with target dates, and the previous working day on each day of the week, each citing its `<spec> AC<k>` and its `TP-` row.
**Depends on:** TD1 (the scenarios). Only G1 depends on TD2 (D9).
**Budget:** ~100k — floor 25k, spec and test plan 28k, writes 38k, review 9k.
**Gate: none** — a document; the agent's own review is the check.

- **Not in TD2:** automation.
- **As built (2026-12-25):** not run. The owner's re-cut ("implement it directly with subagents") took it out; no test-case document exists.

### Q1 — API acceptance tests: proof and changes

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.051Q1/` (a temporary project) holds `ReleaseProofTests.cs` and `ReleaseChangesTests.cs` in the namespace `Tcms.IntegrationTests.Acceptance.Workspace`: the four proof states, the three verdicts, the totals, the ordering, an open, a cut and a closed release, and the seven change kinds with the window's start on a Monday and a midweek day, covering AC8, AC9, AC17–AC20, AC22 and AC27 for these two reads, each test citing its `AC<k>` and `TP-` id. They build and list; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the models).
**Budget:** ~110k — floor 25k, TD1's rows 6k, spec sections 12k, harness and the CaseMapping and Home arrangers 32k, project and shim 3k, writes 24k, read-back 8k.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.051Q1 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.051Q1 --no-build --list-tests`. It runs none.

- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** Today (Q2), rule-table unit tests (B2), running anything.
- **As built (2026-12-25):** not run. The owner's re-cut ("implement it directly with subagents") took it out; B2 wrote `Acceptance/Workspace/ReleaseProofTests.cs` and `ReleaseChangesTests.cs` itself.

### B2 — the release's proof and its changes

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `GET /releases/{releaseId}/proof` and `GET /releases/{releaseId}/changes` answer as the spec's `## The rules` and `## API surface` say, for open, cut and closed releases; `ReleaseProofs` implements `IReleaseProofs`; Q1's tests in `Tcms.Acceptance.051Q1` pass, and `ProofRulesTests` and `WorkingDaysTests` cover every row of the proof-state and verdict tables and every day of the week.
**Depends on:** Q1 (its tests), B1 (same solution).
**Budget:** ~150k — floor 25k, spec and plan sections 14k, `CaseResultRules`, `ReleaseCaseReader`, `ReleaseCaseService`, `CountedSet`, `ReadinessService` 30k, `ActivityFacts` and `ActorRules` 10k, Q1's tests 12k, 9 files written 22k, build and test output 14k, churn. One deliverable (D3); over budget, the changes read is the split.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~ProofRules|FullyQualifiedName~WorkingDays"`, `dotnet test tests/Tcms.Acceptance.051Q1`, `dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.ArchitectureTests`. Do not run the unfiltered suite.

- `ProofRules` and `WorkingDays` are pure, each with a unit test per table row and per weekday.
- The case reader of plan 047 serves an open release here; `getReleaseIssueCases` keeps its refusal.
- **Not in B2:** Today (B3), screens.
- **As built (2026-12-25):** `677bf96d`, merged `dc020c89`. `Tcms.Tracker/Releases/Proof/` and `Releases/Changes/`, spans `tracker.release.proof` and `tracker.release.changes`. A story is built when it has `release_included_at`; `casesToRun` is the linked cases not passed; `estimatedSec` is null when any case to run has no estimate; the changes window opens at the previous working day. Unit tests `ProofRulesTests`, `WorkingDaysTests`, `ChangeRulesTests`. `openRun` was corrected after landing (D14); `doneAt` differs from the spec (D16).

### Q2 — API acceptance tests: Today

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.051Q2/` (a temporary project) holds `TodayTests.cs` in the namespace `Tcms.IntegrationTests.Acceptance.Workspace`: the two new kinds with whom each waits on, next up and its fallback, the order by tier, target date and age, the two lists and their totals, an item gone once its cause is, the project filter, and what a caller without `project:read` gets, covering AC2–AC6 and AC27 for `getToday`, each test citing its `AC<k>` and `TP-` id. They build and list; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the models).
**Budget:** ~100k — floor 25k, TD1's rows 5k, spec sections 10k, `NeedsYouReleaseTests` and the CaseMapping arrangers 30k, project and shim 3k, writes 20k, read-back 7k.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.051Q2 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.051Q2 --no-build --list-tests`. It runs none.

- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** proof and changes (Q1), the tier table's unit tests (B3), running anything.
- **As built (2026-12-25):** not run. The owner's re-cut ("implement it directly with subagents") took it out; B3 wrote `Acceptance/Workspace/TodayTests.cs` itself.

### B3 — Today's read

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `GET /home/today` answers as the spec's `## The rules → Today` and `## API surface` say; Q2's tests in `Tcms.Acceptance.051Q2` pass, and `TodayRulesTests` covers every kind's tier, the order and next up.
**Depends on:** Q2 (its tests), B2 (`IReleaseProofs` implemented; same solution).
**Budget:** ~125k — floor 25k, spec and plan sections 10k, `NeedsYouService`, `HomeRules`, `NeedsYouRows`, `HomeEndpoints`, `ProjectScope` 28k, Q2's tests 10k, 4 files written 12k, build and test output 14k, churn.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Work.UnitTests --filter "FullyQualifiedName~TodayRules"`, `dotnet test tests/Tcms.Acceptance.051Q2`, `dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.ArchitectureTests`. Do not run the unfiltered suite.

- `TodayRules` is pure: the tier table over twenty kinds, the comparison, next up, the caps.
- `getNeedsYou` is not changed.
- **Not in B3:** screens.
- **As built (2026-12-25):** `7023a82a`, merged `87e93b8d` after it took B2's real proof read (`1d728252`). `Tcms.Work/Home/Today{Rules,Service,Facts}.cs`, span `work.home.today`. `CASES_TO_RUN` for a built story still to test, waiting on whoever ran its cases last, else anyone; `CASES_FAILED` for a failing one, waiting on its assignee, else anyone. Gate: `Acceptance.Workspace` 41/41, `Acceptance.Home` 160/160, Work unit 221.

### Q3 — web journey tests: the five screens

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** five Vitest + RTL test files, one per frontend task, each test citing its `AC<k>` or `J<n>` and its `TP-` id, driving the app through its router with contract-checked fetch doubles: `frontend/src/features/today/TodayJourneys.test.tsx` (AC1–AC7, J4), `frontend/src/features/board/SprintBoardJourneys.test.tsx` (AC8–AC13, J2 up to the run being started), `frontend/src/features/shiproom/ShipRoomJourneys.test.tsx` (AC17–AC22, AC25, J3), `frontend/src/app/WorkspaceNavJourneys.test.tsx` (AC23, AC24, J5) and `frontend/src/features/runs/RunnerJourneys.test.tsx` (AC14–AC16, J1 and J2 to their end). Each file also holds, for its screens, AC26's loading, failed and empty states and keyboard reach. They compile (`tsc -b`, lint) and list; none is run and none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~145k — floor 25k, TD1's rows 6k, spec `## Experience` and criteria 16k, `HomeJourneys.test.tsx`, `fixtures.ts` and `renderFailures.ts` as patterns 24k, five files 36k, read-back and build output 14k, churn. Over budget, the split is by file: `RunnerJourneys` and `WorkspaceNavJourneys` become Q3b, still before FE1.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/today/TodayJourneys.test.tsx src/features/board/SprintBoardJourneys.test.tsx src/features/shiproom/ShipRoomJourneys.test.tsx src/app/WorkspaceNavJourneys.test.tsx src/features/runs/RunnerJourneys.test.tsx)`. It runs none.

- It runs beside backend tasks, never beside an `fe` task (D2).
- **Read-only from here:** FE1–FE5 treat these tests as the spec and repair wiring only.
- **Not in Q3:** component tests (FE1–FE5), the server, running anything.
- **As built (2026-12-25):** not run. The owner's re-cut ("implement it directly with subagents") took it out; each FE task wrote its own journey file: `TodayJourneys`, `SprintBoardJourneys`, `ShipRoomJourneys`, `app/WorkspaceNavJourneys`, `RunnerJourneys`.

### FE1 — Today and Activity

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `/` and `/projects/:projectId/today` show Today (spec S1) from `GET /home/today`, with the sprint pulse on the project route; `/activity` shows Home's Digest, In progress, Done and AI share (S2); `HomePage` is gone; the launcher's You group reads Today, Activity, My work, Projects; the tests of `src/features/today/TodayJourneys.test.tsx` pass, and FE1's component tests cover each region's four states.
**Depends on:** Q3 (its tests; same tree), C1 (the contract).
**Budget:** ~140k — floor 25k, 2 skills 16k, spec and plan sections 12k, the two reference files 11k, `features/dashboard` and `home.ts` 18k, shell files 14k, the journey file 8k, 12 files written 30k, build and test output 12k, churn.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/today src/features/dashboard src/api/queries src/app/AppShell.test.tsx src/app/routeMeta.test.ts src/app/moduleTagging.test.ts)`. Do not run the unfiltered suite.

- `useToday`, `useReleaseProof`; Today's four regions and its link to Activity; start testing from next up.
- `ActivityPage` holds the four regions unchanged; `HomePage` and `NeedsYouRegion` are deleted.
- **Not in FE1:** the Today tab and its count (FE4), the Board (FE2), the Ship room (FE3), the runner's look (FE5).
- **As built (2026-12-25):** `330ad12d`, merged `29316b62`. `features/today/`, `features/dashboard/ActivityPage.tsx`; `HomePage` and `NeedsYouRegion` deleted. Its calls where the spec was silent are in D17.

### FE2 — the Board and the story drawer

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `/projects/:projectId/board` shows the Board (spec S3) with the stack picker, the sprint strip, the five chips and a proof mark on each story card; opening a card opens the story drawer (S4) from `?issue=`; `/projects/:projectId/work?view=board` redirects there; Work no longer offers a Board view; the tests of `src/features/board/SprintBoardJourneys.test.tsx` pass, and FE2's component tests cover the strip, the mark, the chips and each drawer tab's states.
**Depends on:** FE1 (same tree; `useReleaseProof`).
**Budget:** ~150k — floor 25k, 2 skills 16k, spec and plan sections 12k, the two reference files 16k (read by section), `ProjectBoardView`, `BoardCardFace`, `WorkTablePage` 26k, the issue panels and `useRunCases` 10k, the journey file 8k, 12 files written 30k, the five older test files touched 8k, output 12k. Over budget, the drawer's Details and Activity tabs are the split (FE2b).
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/board src/components/ui src/features/tracker/WorkTablePage.test.tsx src/features/releases/CutJourneys.test.tsx src/features/releases/TestingJourneys.test.tsx src/features/tracker/RefinementJourneys.test.tsx src/features/tracker/NeedsJourneys.test.tsx src/app/routeMeta.test.ts)`. Do not run the unfiltered suite.

- The page mounts the existing board view: moves, keyboard, blocking and the cut button are not rewritten.
- `components/ui/sheet.tsx` is the drawer's primitive.
- **Not in FE2:** the final tab order and Work's rename (FE4), the Ship room (FE3), the runner (FE5).
- **As built (2026-12-25):** `80d5a8c5`, merged `6c9fd891`. `features/board/` (sprint strip, proof mark, chips, `StoryDrawer` with Tests, Details and Activity) and `components/ui/sheet.tsx`; the drawer's address is `?issue=<key>`. Work's other views are one "Plan" page. D17, D18.

### FE3 — the Ship room, the proof map and Overview's move

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `/projects/:projectId/ship-room` shows the Ship room (spec S6) and `…/ship-room/proof` the proof map (S7) with its list view; `/projects/:projectId` redirects to the project's Today; Analytics shows Epics, Unscheduled backlog, Budget burn, Test health and Test repository; `ProjectOverviewPage` is gone; the tests of `src/features/shiproom/ShipRoomJourneys.test.tsx` pass, and FE3's component tests cover each region's states and the obstacle order.
**Depends on:** FE2 (same tree).
**Budget:** ~145k — floor 25k, 2 skills 16k, spec and plan sections 12k, the two reference files 14k (read by section), `ProjectOverviewPage` and `AnalyticsPage` 22k, the journey file 8k, 14 files written 32k, the four older test files touched 8k, output 12k. Over budget, Overview's move to Analytics is the split (FE3b).
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/shiproom src/features/analytics src/features/projects src/features/dashboard src/app/moduleSurfaces.test.tsx src/features/modules/ModulesJourneys.test.tsx src/app/routeMeta.test.ts)`. Do not run the unfiltered suite.

- Built, Proven and Unblocked divide by `totals.issues`; the verdict is the proof read's.
- The five panels move with their test ids; the tiles and the open-releases panel are dropped.
- **Not in FE3:** the final tab order (FE4), the runner (FE5).
- **As built (2026-12-25):** `bca7bf76`, merged `7c395a7c`. `features/shiproom/`; Overview's panels are `features/analytics/{Epics,Backlog,BudgetBurn,TestHealth,TestRepository}Panel.tsx` and `ProjectOverviewPage` is deleted. D17.

### FE4 — the project tab bar

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** a project's tabs read Today (with the count of what waits on the reader there), Board, Ship room, a divider, Test cases, Releases and More; More holds Plan, Test plans, Test runs, Documents, AI work, Analytics, Test reports, Team and Settings; below 600 px the three main tabs and More are a bar fixed at the bottom; Work is titled Plan; the tests of `src/app/WorkspaceNavJourneys.test.tsx` pass.
**Depends on:** FE3 (same tree; every destination exists).
**Budget:** ~115k — floor 25k, 2 skills 16k, spec and plan sections 8k, the shell files 20k, the journey file 6k, 4 files written and 6 modified 17k, the four older test files touched 10k, output 12k.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/app src/features/modules/ModulesJourneys.test.tsx src/features/tracker/WorkTablePage.test.tsx)`. Do not run the unfiltered suite.

- A `primary` mark in `nav.ts` replaces the hardcoded `'Work'` of `ProjectTabs.tsx`.
- `BottomTabs.tsx` below `sm`; the palette still finds every moved place by name.
- **Not in FE4:** any screen's content.
- **As built (2026-12-25):** `965e88bb`, merged `456a6eea`. `app/{nav,ProjectTabs,BottomTabs,shellNav,routeMeta,router}`; the Today tab carries a count, so every project page reads `/home/today?projectId=…` and a strict fetch double needs an arm for it.

### FE5 — the focus runner

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** the execution route opens in focus mode by default, with no top bar (spec S5): the back link, the position, the case, its steps, the four results and This run; recording a result opens the next case without one, and after the last returns to `?from=`, or to the run page without it; below 600 px the results are fixed at the bottom; split and grid stay on the mode switch; the tests of `src/features/runs/RunnerJourneys.test.tsx` pass.
**Depends on:** FE4 (same tree; the shell it hides).
**Budget:** ~130k — floor 25k, 2 skills 16k, spec and plan sections 8k, the two reference files 9k, `ExecutionPage.tsx` 20k (read by region), the smaller run files 8k, the journey file 8k, 3 files written and 5 modified 14k, output 12k.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/runs src/app/AppShell.test.tsx)`. Do not run the unfiltered suite.

- `FocusRunner` reuses the execution page's reads, writes, evidence, defect and blocked flows.
- `from` is accepted only as an address inside the app.
- **Not in FE5:** anything outside `features/runs` and the shell flag.
- **As built (2026-12-25):** `1bd12f39`, merged `16d4c395`. `features/runs/{FocusRunner,RunQueue,RunnerHeader,useExecutionForm,…}`; `app/shellChrome.ts` hides the top bar and the bottom bar in focus mode; the address carries `?mode=focus&from=<where to return>`. D15, D17. An older defect is left as found: Failed, a description, then Passed records the case Passed with that step Failed (`useExecutionForm.ts`, `record`).

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `Tcms.Acceptance.051Q1` and `…Q2` are folded into `backend/tests/Tcms.IntegrationTests/Acceptance/Workspace/`; locally these are green: the .NET solution's build with warnings as errors and every test project, the frontend build, lint, smoke suite and full Vitest run, the packages build, lint and tests; branch coverage is at least 80% over the plan's changed files in .NET and in the web app; TD1's Definition of Done is checked line by line; `Status:` records what is built but unverified.
**Depends on:** B3, FE5, TD2.
**Budget:** ~150k — floor 25k, plan and As built notes 30k, test plan 8k, the fold 6k, gate output and the fix loop 50k, fixes 30k. One run of the whole set; nothing to split.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):** the commands of its prompt block: the fold, the generator's no-diff check, the solution build and format, every test project with coverage, the packages build, lint and tests, the web build, lint, smoke and full run, then coverage over the files changed since the commit that added this plan (D5).

- The fix loop of plan format §5: the narrowest reproduction, fix, rerun what failed, the whole set once to close.
- **Not in G1:** feature work, product documentation (DOC1), any hand check.
- **As built (2026-12-25):** two closing sessions (D13); `50370316`, `c08ff83e`, `bc1243b5`, `d680e7ed`, then `aa970d5c` from the starting session. .NET: build with no warning, format clean, `Tcms.IntegrationTests` 6662 passed and 0 failed in 979 s (run with `Storage__MinFreePercent=1` in the environment, because this disk is under the free floor), every unit project green except Storage's `Should_ResolveEveryStoreOverItsOwnRoot_When_TheModuleIsRegistered`, red for the same disk reason and older than this plan. Branch coverage: Proof 92.0%, Changes 90.0%, Today 85.7%. Web: build and lint green, 359 files and 5370 tests green, branch coverage 85.1% over the plan's files (today 96.9, board 86.6, shiproom 98.5, runs 80.6, analytics 82.8); packages 1565 tests green. The web suite once more at `aa970d5c`: 359 files and 5376 tests green. No test plan existed, so no Definition of Done was checked. The browser pass in `Status:` was the starting session's, on a stack of its own, and is not part of this gate (D6).

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the guides in `docs/business-model/` describe Today, Activity, the Board with its story drawer, the Ship room with its proof map, the focus runner and the new project tabs as the code at HEAD does (`areas/home.md` and `areas/boards.md` updated, a new guide for the Ship room, `areas/test-execution.md` for the runner); `docs/deliveries/051-sprint-and-testing-workspace.md` states what people can do now, what works differently and which acceptance criteria were not delivered.
**Depends on:** G1 (the code it documents).
**Budget:** ~110k — floor 25k, the guides 28k, the code as landed 28k, writes 22k, lint 4k.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- The glossary rows settled on 2026-12-25 gain their "Called in code".
- Guides land with `**Screenshots:** pending`; no environment is driven here.
- **It files the plan:** its block is the last, so its deletion moves this file to `docs/plans/implemented/`.
- **Not in DOC1:** code.
- **As built (2026-12-25):** not run. The owner's re-cut ("implement it directly with subagents") took it out; no guide was updated and no delivery note exists. The in-app help page was updated by the closing web session. This note files the plan in DOC1's place.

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
