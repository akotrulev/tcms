# 037 — The three-column board — plan (2026-12-20)

**Goal:** A team follows all building work on one board — To do, In progress (Working, In review) and
In release, grouped by stack — and refines rough epics and stories on a second one. Six statuses replace
eleven, two seeded boards replace three, Blocked becomes a mark on a card, and moving a card into or out
of In release moves the issue into or out of its stack's open release. Spec:
`docs/specs/2026-12-20-three-column-board-design.md` (system plan 024, F4).

**Status:** C1, B1, TD1, TD2, Q1, B2, B3, B4, T1, FE1, FE2, G1 and DOC1 built (2026-12-21): the plan delivered the two seeded boards, the six statuses, the release effect of moving into and out of In release, Blocked as a mark, and the block, unblock and stack-on-move commands of the CLI and the MCP server, documented in `areas/boards.md`, `docs/features.md` and `docs/deliveries/037-three-column-board.md`. The whole set ran once and is green locally (G1: 9,920 .NET tests, 865 package tests, 3,677 frontend tests; branch coverage 89.3% backend, 84.8% frontend). **Built but unverified:** nothing was run by a human hand: the drags and key presses in G1's walk were dispatched pointer and keyboard events; J4, J3's issue-page half and the filter were walked as the Manager only; the Boards settings screen was not used; a project with exactly one active stack and a narrow viewport were not looked at; the V22 conversion has run on scratch databases only (D19); the disabled **Remove**'s reason is a `title` a mouse never shows; `BacklogView` and the composite `BoardPage` still collide by pointer only (D38); seven P1 test-plan rows are covered by tests that do not cite their `TP-` id; the screenshots of the new guide are pending (the lab serves `master`); **the in-app user guide (`help/sections.tsx:515`–`525`) and a comment in `packages/cli/src/reads.ts:1131` still describe the three boards and the Blocked column**; and the 22 test-plan assumptions of §12 are not answered or accepted by the owner (the Definition of Done line is unticked).

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC15. UI journeys J1–J4 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser
e2e suite (D4).

---

## 1. What already exists, and what is missing

Read on the default branch (`master`, `76ca5252`) on 2026-12-20, where the .NET backend is `backend/`.
Stacks, open releases and include/exclude are plan 036's and are not on it yet.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| Six statuses, all moves allowed, two boards | `tcms_seed_project_defaults` seeds eleven statuses, 21 moves and PM, Dev and QA boards: `backend/db/migrations/V13__three_boards_and_blocking.sql:116` | New seed; existing projects converted | B1 (columns), B2 |
| Automation finds "in review" whatever it is called | Statuses have a name, a kind and `blocking` | A status role | C1, B1, B3 |
| In release and the release agree | `Workflow/TransitionService.cs:36` moves a status and knows nothing of releases | The release effect in the mover; include and exclude go through it | B3 |
| Blocked as a mark | A `blocking` status, `issue.blocked_from_status_id`, `Persistence/Issue.Behaviour.cs:114` | Columns, block and unblock, filter | C1, B1, B3, FE2 |
| New work starts in the right place | `IssueWriteService.cs:144` takes the first status (`catalogue.Opening()`); no `statusId` on create | Start status by type; create in a column | B3, FE2 |
| Board lists what its kind says | `Boards/ProjectCards.cs:43` lists every issue in a claimed status | Kind filter, 14-day Done window, open releases, card fields | B4 |
| Drop onto a stack's group | `Boards/BoardMoveService.cs:28` takes a column | Optional `stackId` | B4, FE1 |
| Board screens | `frontend/src/features/board/ProjectBoardView.tsx`, `BoardCardFace.tsx` (estimate, linked cases, "also on") | Grouped headers, release groups, new card face, stack dialog | FE1 |
| Block screens | `BlockDialog.tsx` posts a comment and changes status; `AwaitingYou.tsx:106` reads `blockedFromStatus` | The mark | FE2 |
| Assistants move and block | MCP `tcms_write_issue` `move`, `move-card`; CLI `issue move`, `board move` | `block`, `unblock`, stack on a column move | T1 |
| Demo data | `backend/src/Tcms.Server/Seeding/DemoBoardSeeder.cs:72` walks issues to "Blocked", "In progress" | New names and the mark | B2 |

## 2. The rules the tasks implement

Seed, column by column: spec `## Data model` → `### Reference and seed data` (statuses, roles, moves,
types, boards). Upgrade of an existing project: spec `### Migrations`.

**Release effect**, applied by every status change:

| From → to | Effect |
|---|---|
| any → `DONE` role, issue has a stack | include in the stack's open release (targeting it first); already targeting or in a cut or closed release, or the stack is archived: nothing |
| any → `DONE` role, no stack, exactly one active stack, level not epic | set that stack, then include |
| any → `DONE` role, no stack, none or several active stacks | nothing |
| `DONE` role → any other, release open | clear `release_included_at`, keep the target |
| `DONE` role → any other, release cut or closed | nothing |

include: when the status is not the `DONE` role, move to it first, under the same transition rules and
close guard. exclude: when the status is the `DONE` role, move to the `WORKING`-role status. Entering any
DONE-kind status clears Blocked.

**Refusals:** `422 release-wrong-stack` (a `stackId` other than the issue's), `422 stack-archived`,
`422 issue-done` (block on a DONE-kind status), `400` (no reason, or over 500 characters),
`422 status-not-allowed` (create in a DONE-kind status), `422 status-has-role` (remove a status with a
role). Permissions: `issue:write` to work an issue, `project:settings` for boards and workflow. No new
key.

**Board listing:** `BUILDING` lists non-epic issues; `REFINEMENT` lists issues whose type has
`needs_refinement`. A card in a DONE-kind status is listed when it is in an open release, or has no
`release_included_at` and entered that status within 14 days. `openReleases` is each active stack's open
release in stack order, empty unless a column claims the `DONE`-role status.

**New issue:** `statusId` when given; otherwise the first status by position for a type that needs
refinement, else the `TO_DO`-role status.

## 3. Files and the task that owns each

| Tree | Files | Task |
|---|---|---|
| contract | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` | C1 |
| backend | `db/migrations/V21__board_marks.sql`; re-scaffolded `Tcms.Tracker/Persistence/`; `Tcms.Http/Contract/ContractModels.g.cs`; compile fixes where a removed or added field is built (`Tracker/Issues/IssueViews.cs`, `Boards/ProjectCards.cs`, `Boards/BoardViews.cs`, `Releases/ReadinessService.cs`, `ReadinessRules.cs`, `Workflow/WorkflowBody.cs`, `WorkflowStatusBody.cs`, `Tcms.Work/BoardFacts.cs`, the test projects); the stub table and `tests/Tcms.Server.UnitTests/ContractStubEndpointsTests.cs` | B1 |
| backend | `db/migrations/V22__board_seed.sql`; `Tcms.Server/Seeding/DemoBoardSeeder.cs`; blocking behaviour removed from `Workflow/TransitionRules.cs`, `TransitionService.cs`, `Persistence/Issue.Behaviour.cs`, `Workflow/WorkflowService.cs`, `WorkflowRules.cs`; existing tests the new seed breaks; `Tracker/BoardUpgradeTests.cs`; `docs/specs/2026-07-30-tcms-erd.md` | B2 |
| backend | `Tracker/Releases/ReleaseMembership.cs` (new), `Workflow/TransitionService.cs`, `TransitionRules.cs`, `WorkflowService.cs`, `WorkflowRules.cs`, `Issues/IssueService.cs`, `IssueWriteService.cs`, `IssueCatalogue.cs`, `IssueQueries.cs`, `IssueEndpoints.cs`, 036's include and exclude; `tests/Tcms.Tracker.UnitTests/Workflow/ReleaseEffectTests.cs` | B3 |
| backend | `Tracker/Boards/BoardCardService.cs`, `ProjectCards.cs`, `ProjectCardsReader.cs`, `ProjectRows.cs`, `BoardFilters.cs`, `BoardCardEndpoints.cs`, `BoardCardParameters.cs`, `BoardMoveService.cs`, `CardMoveBody.cs`, `BoardViews.cs`; `tests/Tcms.Tracker.UnitTests/Boards/` | B4 |
| packages | `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts`; `packages/mcp/src/reads.ts`, `writes.ts` | T1 |
| frontend | `src/features/board/ProjectBoardView.tsx`, `ColumnHeader.tsx`, `BoardCardFace.tsx`, `MoveToMenu.tsx`, `cardMove.ts`, `laneRows.ts`, `boardKeyboard.ts`, `PickStackDialog.tsx` (new), `src/api/queries/board.ts`, `projectBoards.ts`, `src/lib/labels.ts` | FE1 |
| frontend | `src/features/board/BlockDialog.tsx`, `AwaitingYou.tsx`, `useWorkFilter.ts`, `src/features/tracker/IssueDetailPage.tsx`, `TransitionMenu.tsx`, `IssueNewPage.tsx`, `src/features/settings/WorkflowSettingsPage.tsx`, `src/api/queries/issues.ts`, `tracker.ts` | FE2 |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running. One gate at
a time.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Board."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*ReleaseMembership.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**Telemetry.** Block and unblock take a span `IssueBlockSpan` in `TrackerTelemetry`; a move keeps
`BoardMoveSpan` and `IssueTransitionSpan`. G1 runs the telemetry smoke (`deploy/local/smoke.sh`).

**What a halfway stop leaves:** after C1 the backend, SPA and packages do not compile against the new
shapes. After B1 the backend builds; the API no longer reports blocking, and block and unblock answer
`501`. After B2 every project has the new statuses and boards, and nothing moves releases yet. After B3
moves do; boards still list by the old rule until B4. No screen is right until FE1 and FE2.

## Decisions

**D1 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D2 — Gates run locally.** `CLAUDE.md`'s standing directive since 2026-12-16. Cost: none.

**D3 — Q1 is written in `backend/tests/Tcms.IntegrationTests/Acceptance/Board/`** (NUnit,
Testcontainers, `TcmsAppFactory`), as plan 036 D3. Cost: none.

**D4 — No browser e2e suite; J1–J4 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.** The
repository has no Playwright harness (plan 034 D6). Cost: pointer drag onto a release group is proven on
jsdom events until G1's walk.

**D5 — The gate task is `fe-react`**, as plan 036 D5. Cost: a backend failure found in G1 is fixed by a
frontend-specialist session; G1's prompt carries the backend traps.

**D6 — Plan 036 lands first.** It takes `V19` and `V20`; this plan takes `V21` and `V22`. B1 stops with
`PLAN_QUEUE: BLOCKED plan 036 not landed` if `backend/db/migrations/V20__release_rebuild.sql` does not
exist. Cost: F4 is not built beside F3.

**D7 — Two migrations: `V21` adds, `V22` seeds, converts and drops.** The code builds between them.
`V22` restates the seed function from its latest definition. Cost: none.

**D8 — `IssueStatusRef.blocking`, `blockedFromStatus` and the workflow's `blocking` are removed
outright.** One deployable; the SPA, CLI and MCP ship with it and instances may be rebuilt (system plan
D5). Cost: an older CLI misreads a blocked issue as not blocked.

**D9 — Until the task that implements them, B1 answers `501 not-implemented`** for block, unblock, and
for `stackId` on a board move, `statusId` on create and `blocked` on a list when one is given. Never a
silent ignore. Cost: none.

**D10 — B2 updates the existing tests its seed breaks**, earlier plans' acceptance tests included: they
assert statuses this plan replaces. Each changed assertion is named in As built. Cost: B2 runs tests it
did not write.

**D11 — The release effect is one class, `Releases/ReleaseMembership.cs`**, called by
`TransitionService`; 036's include and exclude endpoints delegate to the mover. Cost: none.

**D12 — The tasks form one chain.** `CLAUDE.md`: work is sequential. Cost: wall-clock.

**D13 — C1's calls where the spec was silent (2026-12-20).** (a) `IssueStatusRef.role` is *required and
nullable*, and read-only: `putProjectWorkflow` refuses a body that changes or drops a status's role with
`400`; the spec only says roles are not editable. Alternative: ignore it silently, which D9 forbids. B3
implements the `400`. (b) `IssueSummary.blocked` is optional-nullable, as `IssueSummary.stack` and
`releaseState` are; `Issue.blocked` and the card's five fields are required-nullable. (c) `IssueInput.statusId`
has no adapter consumer, so `shapesContract.test.ts` carries a standing `UNOFFERED` line for it (`packages/
client/src/test/shapesContract.test.ts`), not a line T1 deletes. (d) `Board.kind` is read-only: `BoardInput`
has no `kind`, and `createBoard` makes a `BUILDING` board. (e) `status-has-role` is also a `422` on
`deleteWorkflowStatus`, not only on the PUT. Cost: B1–B3 build to these.

**D14 — B1 changed assertions where the contract property they read no longer exists (2026-12-20).** The
prompt said fix compile, not assertions; a removed `blocking` / `blockedFromStatus` cannot be read at all.
Reading A (the prompt): keep every assertion. Reading B (built): drop the single assertion line that read
the removed member, keep the test's other assertions; replace the body of the three tests whose whole point
was that member with `Assert.Ignore` carrying the reason; B2 deletes them with the behaviour. The list is in
B1's As built. Cost: three skipped tests until B2.

**D15 — The workflow PUT stops carrying `blocking`, and the contract tests learn two pending stubs
(2026-12-20).** `WorkflowStatusBody` now has `Role`, not `Blocking`, because `ContractConventionTests` pairs
the body type with the contract. Reading A (the prompt, "keep the blocking behaviour"): keep `Blocking` on
the body. Reading B (built): drop it, so a workflow PUT now writes `blocking = false` for every status; the
seeded blocking status loses its flag on the first workflow save before B2, and V22 must therefore not
depend on that flag surviving on an instance whose workflow was saved in between (find it by the flag, and
by the name `Blocked` where the flag is gone). Cost: that window, closed by B2. Separately,
`Tcms.ContractTests` carries `ContractRouteTableTests` (two stubs), `ContractParameterBindingTests`
(`StubbedUntilPlan037B3`) and three `DivergenceByDecision` rows for block/unblock; B3 deletes all three.

**D16 — Q1 moved TP-149 out of `ColumnConfigTests` (2026-12-20).** TD2's table puts TP-149 in
`ColumnConfigTests`, and B3's gate runs `ColumnConfig` once; but the row asserts `openReleases` and a card's
release group, which are B4's. Reading A (the table): keep it in `ColumnConfigTests`, where it would stay red through
B3. Reading B (built): it lives in `BoardListingTests`, which only B4's gate runs, as the prompt's trap says. Q1 also
kept B4's card fields (`stack`, `releaseState`, a card's `columnId` under the board's listing) out of `ReleaseMoveTests`
and read them only in `BoardListingTests`, `BoardMoveTests` and `AssistantBoardTests`; where a release arm needs the result
it reads the issue row (`BoardProbe.MarksAsync`) or `getIssue`. Cost: none beyond the move.

**D17 — Q1's post-seed arms have never run, and a later task cannot edit them (2026-12-20).** On the old seed 156 of the
171 tests stop at the status-by-role lookup, before they reach a request body. Reading A: Q1 waits for B2 to prove its own
wiring, which the plan's order forbids. Reading B (built): Q1 ends with the wiring checked by build, the URLs compared with
`openapi.yaml` (`/issues/{key}/block`, `/unblock`, `/boards/{boardId}/cards/{key}/move`), and the anonymous `401` arms
green. If B2, B3 or B4 meets a red caused by the test (a wrong body field, a wrong expectation), the rule that Q1's tests
are read-only stands: the later task records it as a dated `D<n>` with both readings and leaves the test red, and G1 fixes
it. Cost: a wiring defect found late.

**D18 — The demo's Blocked card gets its mark from `IDemoStore.MarkBlockedAsync`, not a block service (2026-12-21).** B2's
prompt says the demo issue "sets the mark's columns in Working". Reading A: call the block operation. B3 builds it, so B2 cannot.
Reading B (built): `DemoStore.MarkBlockedAsync(issueKey, reason, userId, now)` writes `blocked_at/blocked_reason/blocked_by` with
`ExecuteUpdateAsync`, and `DemoBoardSeeder` calls it after its walk. B3 replaces the call with its service (and deletes the store
method) when `Tcms.Server` can reach one. Cost: one seam that writes a mark no rule checks, for as long as B3 is not built.

**D19 — The V22 conversion's choices, where the spec says "by kind" or is silent (2026-12-21).** (a) A status of the new names that an
existing project already holds (New, Refining, In review, Done) keeps its id; its kind, position and role are forced to the seed's.
`To do` and `Working` are new rows, and `Ready to develop`, `In progress`, `Rework` map by name. (b) A status named `Blocked`, or flagged
`blocking`, becomes Working with the mark (`blocked_at = status_entered_at`, reason `Blocked before the upgrade`, `blocked_by` null); a
renamed one that kept the flag is found by the flag (OQ4). (c) Any other status maps by kind (OQ3): NOT_STARTED → To do, IN_PROGRESS →
Working, DONE → Done. (d) All 30 moves are re-added to an existing project where missing, not only the ones its old workflow allowed
(reading A: convert the old moves; reading B, built: the old graph has no image in six statuses, so the new one is the seed's).
(e) An issue converted into Done takes `done_at = coalesce(done_at, status_entered_at)`; `release_included_at` is never written (OQ5).
(f) A Manager's own boards are deleted with the seeded ones and the two seeded boards are created (reading A: keep a custom board and
drop its columns' dead statuses). Cost: a custom board is lost; a project's custom statuses fold into the six.

**D20 — B2 cuts `ReadyToDeploy` out of the test harness and adds three seams (2026-12-21).** Every walk that ended at "Ready to deploy"
now ends at "In review" (`WalkToInReviewAsync`, `InReviewAsync`), because the close guard's status is the DONE role's predecessor now.
The seed allows every move, so a test that needs a refusal removes the move (`Seed.RemoveIssueMoveAsync`) instead of relying on the
seeded workflow's gaps. `BoardFlow.IntakeBoardIdAsync` is the `Refinement` board. Cost: B4's listing rules hide epics on `Board` and
may change which board a harness helper should read (B4's prompt names the one test).

**D21 — Q1's `ColumnConfigTests.Should_SaveAndReadBackAnAddedColumn_When_AManagerAddsOne` (TP-150) stays red, and B3 did not cause it (2026-12-21).**
`Stage.AddWontDoAsync` saves a `Won't do` status through the workflow PUT, which makes `BoardConfigService.ClaimNewStatusAsync` put it on the column of
its neighbour (`In release`); the test then adds a column `Dropped` that claims the same status and the board refuses it, `422 One status, one column`.
Reading A (the test): a status added to a workflow is claimed by no column until a Manager does it, so the second claim is fine. Reading B (built, by
leaving it): `StatusClaimTests` and `BoardCoverageTests` (030) pin the claim, and B2 kept them, so the test's staging is what is wrong. The rule that
Q1's tests are read-only stands (D17): the test is left red for G1, which should stage the new column with a status the board does not claim (or take
`Won't do` off `In release` first). Cost: one red in the `ColumnConfig` run.

**D22 — A move that loses a race is retried, not answered 409 (2026-12-21).** Q1's TP-115 expects two people moving one card into In release at once to
both get `200` ("last write wins"); the spec says "today's concurrency behaviour", which was `409` for the loser. Reading A: keep `409` and let Q1 stay
red (D17). Reading B (built): `TransitionService.MoveAsync` reads the issue again and moves it from where it now is, at most twice, when its own
transaction lost on `lock_version`; a move to the status the card has just reached answers as the retry it is. A move inside a caller's transaction (include,
exclude) is not retried: `TransitionOutcome.Stale` still answers `409` there. Cost: a loser's move can be applied over a stranger's, under the workflow's rules
from the new status.

**D23 — A status that holds a role is asked about before the document's other refusals (2026-12-21).** Omitting `Done` from a PUT is both "no status
means done" (409) and "that status holds a role" (422). Reading A: keep the 409 (the old `WorkflowEndpointTests` expectation). Reading B (built, Q1 TP-146
demands it): `WorkflowRules.Refusal(submitted, stored)` asks the role first, except for a document with no status at all (400, the plainer answer). The 409
stays reachable by making the done status `NOT_STARTED`. Cost: two earlier assertions changed (As built).

**D24 — A refused move names where the card can go (2026-12-21).** Q1's TP-055 (`BoardMoveTests`) expects the `409` for a move the workflow has
removed to contain the legal targets' names ("To do", "Done" from Working); today's sentence names only the two statuses of the refused move, and the spec
says "today's transition refusal". Reading A: keep the sentence and leave the test red (D17). Reading B (built): `TransitionOutcome.NotAllowed` and
`BoardMoveOutcome.NotAllowed` carry an optional `Legal` (names in workflow order, from `TransitionRules.LegalNames`) and `TransitionRefusals.NotAllowed` appends
" From {from} it can go to {a}, {b}." when there is any; the old sentence is the prefix, so nothing that matched it breaks. It reaches the issue page's
transition and include/exclude's refusals too. Cost: a longer detail on every refused move.

**D25 — Q1's TP-044 stays red, and the server is not the cause (2026-12-21).** `BoardListingTests.Should_CarryTheCardFields_When_AStagedStoryIsListed` stages its
story with `"dueDate": "2026-12-01T00:00:00Z"`; the contract's `dueDate` is `format: date`, so `POST /issues` answers `400` ("a field holds a value of the wrong
type") before the card is read. Reading A: accept a date-time there so the test passes. Reading B (built, by leaving it, D17): the contract is `date` and every
other test sends one; G1 fixes the test's body. Proved once with a throwaway copy sending `"2026-12-01"`: every assertion holds, including `blocked`, `stack`,
`epicTitle` and the sub-task counts, but `dueDate` compares `2026-12-01T00:00+00:00` with the test client's local-midnight parse of the wire's `2026-12-01`, so it also
needs a UTC clock (`TZ=UTC`, as CI has) or an offset-free comparison. Cost: one red in the `BoardListing` run, which with D21 is the whole of B4's red.

**D26 — `stackId` travels through the mover, in the move's own transaction (2026-12-21).** B3's prompt suggested handing the mover a `StackChoice`. Reading A: set
the stack with a write of its own, then let the move run (a refused move would leave the stack set). Reading B (built): `ITransitionService.MoveAsync` takes an
optional `stackId`, and `TransitionService` folds it into the placement before the release effect (`Boards/StackDrop`), so a refusal at any step writes nothing.
The interface gained an overload, not a changed signature. Cost: `TransitionService` (B3's file) changed.

**D27 — two lines of the user guide, in `frontend/`, by T1 (2026-12-21).** T1 says "Not in T1: the SPA". Reading A: leave `frontend/src/features/help/sections.tsx` to FE2. Reading B
(built): add `issue block | issue unblock` and a `board move … --stack` line to its terminal block, because `packages/cli/src/guideCopies.test.ts` fails — in T1's own gate's package and in
CI's `packages` job — when a command is registered and the guide does not list it. Cost: T1 touched one SPA file, by three added lines in a template literal; the `frontend/` suite was not
run (no `node_modules` for it in this worktree), the CLI's `guideCopies.test.ts` passes.

**D28 — `issue unblock` reads before it writes (2026-12-21).** Reading A: POST only. The server's answer for an issue that is not blocked is the same `200` issue, so the command could not say
"nothing changed" (TP-140). Reading B (built): `GET /issues/{key}` first, then the POST regardless, so the word (*Unblocked* or *Unchanged*) is the command's and the rule stays the
server's. Cost: one extra read per unblock. The MCP `unblock` does not read first: its answer's `blocked: null` is what a model reads.

**D29 — The `Done` strip and its Show/Hide toggle are removed (2026-12-21).** The prompt did not mention them. Reading A: keep a `DONE`-kind column collapsed to `n done` and draw the groups inside
it when it is open. Reading B (built): delete `DoneStrip`, `doneOpen`, `ColumnHeader`'s toggle and `ServerColumn.done`. AC7 says In release *shows* one group per active stack's open release, empty ones
included, and J1 is one drag onto the group: a collapsed column hides every drop target, and the 14-day window (AC9) is what now ages finished cards out. A `DONE`-kind column that does not claim the
`DONE` role (a Manager's "Won't do") is now an ordinary column. Cost: two tests replaced; a board with a very full release column no longer has a way to shut it.

**D30 — The board has no Block or Unblock entry until FE2 (2026-12-21).** The prompt says the block dialog's new behaviour is FE2's. Reading A: leave `MoveToMenu`'s `Block…` / `Unblock → <status>` and
`BlockDialog` as they were. They read `blocking` and `blockedFromStatus`, which the contract no longer has, so they cannot compile or mean anything. Reading B (built): the entries, `blockingTargetOf`,
`unblockTargetOf`, the board's `blocking` state, `useTransitionIssue` and `unblock` are removed from `MoveToMenu`, `cardMove` and `ProjectBoardView`; `BlockDialog.tsx` is **untouched and unused** (it
still compiles: it takes a status). Cost: between FE1 and FE2 the board shows the Blocked mark and offers no way to set or clear one from the card; FE2's prompt says it adds both entries back.

**D31 — A drop that changes nothing, and what "No release" can promise (2026-12-21).** A card already in the release column dropped on another group is `NONE` (`resolveColumnMove`: its status is claimed by
the target), so an untagged Done card in **No release** cannot be dragged onto a stack to tag it: the server ignores a `stackId` on a move to the status the card already holds (B4, OQ9) and the client
sends nothing. A drop on **No release**, or **In release — No release** in the menu, is a drop on the column: with one stack the server still tags the card, with several the dialog asks. Reading A:
send a retag through another operation (the issue's stack field, which exists on the issue page). Not built: it is not in the spec's journeys. Cost: a person who wants to tag finished work uses the issue page.

**D32 — Test ids where the spec's literal id would collide (2026-12-21).** `ProjectBoard.Group.<stackId>` is the id on a board with no swimlane; with swimlanes it is `ProjectBoard.Lane.<lane>.Group.<stackId>`,
because every lane draws every group. `ProjectBoard.Card.<key>.Blocked` is the spec's literal on the mark in every cell (a key is on a board once), while the card itself keeps its cell-scoped id
(`ProjectBoard.Lane.none.Cell.<column>.Card.<key>`); the drag overlay's copy uses its own prefix so the id stays unique mid-drag. The In progress heading is `ProjectBoard.InProgress` (a second run, rare,
gets the first column's name appended). Cost: none.

**D33 — Left alone because the spec is silent (2026-12-21).** The column header's linked-case health row (`ColumnHeader`, from the cards' `linkedCases`) stays: AC14 removes test results from the *card*;
the header is not named. The stack count behind the chip is a second read, `useStacks(projectId)` (active stacks only), rather than `openReleases.length`, because the Refinement board serves no
`openReleases` and its cards carry stacks too (OQ16). A failed stacks read costs the chip and nothing else. Cost: an extra read per board, and every test that mounts the board answers `/stacks`.

**D34 — The card's Block entries reach the menu through a context, not props (2026-12-21).** FE2's prompt says `MoveToMenu` takes `onBlock` / `onUnblock` and `ProjectBoardView` wires them. Reading A:
thread a pair of props through `Swimlane` → three row components → `BoardCardFace`, seven places that never read them. Reading B (built): `MoveToMenu` has the props as asked; `BoardCardFace` and `Swimlane`'s story row
fill them from `useBlockActions()`, and `ProjectBoardView` provides `BlockActionsContext` (the dialog, the `blocking` state and the unblock write stay in the view). Without a provider — the drag overlay's copy, the
composite board — the menu has neither entry. Cost: one small context file; the wiring is no longer visible in `Swimlane`'s props.

**D35 — The `+` is on every column that can hold new work, not on the first-status column (2026-12-21).** AC3 and the prompt: "+ on a column creating in that column". Reading A: keep 023 D10's one `+` and add the
status to its link. Reading B (built): every column except the one that claims `DONE` and one whose default status is `DONE` gets a `+` (OQ15), carrying `?statusId=<the column's default status>`. The old
`doorColumnId` (a `useProjectWorkflow` read on the board) is gone. `IssueNewPage` trusts the id only when it is a status of the project that is not `DONE`-kind, so a hand-edited link starts the issue where the server
would have put it. Cost: a board has several `+`; 023's three door tests were replaced (named in As built).

**D36 — Block… stays on the issue page of a blocked issue; the filter is `true` or nothing (2026-12-21).** The spec's S5 says "the status menu offers **Block…**" and TC-BRD-062 opens that menu on a blocked issue. Reading A:
hide it while blocked, as the board's menu does (it offers Unblock instead). Reading B (built): the issue page's button is always there for a non-epic, non-`DONE` issue, and the dialog starts from the current reason
and replaces it (the endpoint's documented behaviour); the banner carries Unblock. The board's menu keeps one entry, whichever applies. `blocked=false` is a valid answer of the endpoints and has no control, so
`?blocked=false` reads as no filter. Cost: two surfaces say it differently.

**D37 — G1 fixed the two Q1 tests the plan named, and nothing else in Q1 (2026-12-21).** (a) `ColumnConfigTests` TP-150 (`Should_SaveAndReadBackAnAddedColumn_When_AManagerAddsOne`): reading A (D21): the server should leave a status added through the workflow PUT unclaimed; reading B (built): the test takes `Won't do` off the column the PUT put it on, then adds the `Dropped` column that claims it, because `StatusClaimTests` and `BoardCoverageTests` pin the claim. (b) `BoardListingTests` TP-044: reading A (D25): accept a date-time for `dueDate`; reading B (built): the body sends `"2026-12-01"` and the assertion compares the calendar day (`card.DueDate?.DateTime` with `new DateTime(2026, 12, 1)`), so it holds in any zone. Both were green in the 171-test `.Acceptance.Board.` run and again with `OTEL_EXPORTER_OTLP_ENDPOINT` set. Cost: none; D21 and D25 stand as the record of why the server was not changed.

**D38 — G1 changed the board's collision rule so a keyboard drag lands (2026-12-21).** G1 is "no feature work". Reading A: list "AC5's keyboard move does not move a card" in Status and leave it. Reading B (built): on the walk, Space + arrows + Space on a card's drag handle ended `dropped.` over nothing, between plain columns as well, because the board used `pointerWithin` and a drag lifted from a key has no pointer coordinates; a card never moved by keyboard (the rule predates 037: `pointerWithin` is on `af3bb6cc`'s `ProjectBoardView.tsx`, and no jsdom test can see it). The rule is now `features/board/boardCollision.ts::groupFirst`: `pointerWithin` for a pointer, `rectIntersection` without one, a release group still ranked ahead of its cell; `ProjectBoardView.tsx` imports it; `boardCollision.test.ts` has three tests. Re-walked in Chromium: WEB-9 To do → Working with one arrow, WEB-4 To do → the Main 1.0.0 group with three. Cost: one new file in `frontend/`, outside the plan's file list. `BacklogView.tsx` and `BoardPage.tsx` (the composite board) keep `pointerWithin` and are probably the same: listed, not touched.

**D39 — the gate's coverage base commit is wrong, and G1 used `af3bb6cc` (2026-12-21).** The gate finds the base with `git log --diff-filter=A -1 -- docs/plans/037-three-column-board.md`, which is `90a7e84c` (the plan was written on `master` before plan 036 landed), so `git diff` named 3,353 files, plan 036's included. Reading A: run it as written (a floor over 036's code). Reading B (built): the base is `af3bb6cc` (the merge of 036, the commit before C1), which names the 62 non-generated `.cs` files this plan changed under `backend/src` (51 without the scaffolded `Persistence/`; the filter matches by file name, so the report counted 72 and 54 files), the 24 changed non-test frontend `.ts`/`.tsx` files and the changed lines of `packages/{cli,mcp}/src/{reads,writes}.ts` and `packages/client/src/core/boardMove.ts`. Cost: none; DOC1 and later plans that copy this gate should copy the base too.

**D40 — the board's guide is a new guide beside the work guide, not a section of it (2026-12-21).** DOC1's deliverable says "the work-area guide in `docs/business-model/`" describes the boards. Reading A: add the boards to `areas/work.md`. It is already near the guide length limit (2,500 words) and the boards need seven tasks, so the lint would fail it. Reading B (built): `areas/boards.md` (AREA-011), split from `work.md` as 036 split releases from stacks; `work.md` states its scope as "Boards are in Boards" and links it. Cost: a reader of the work guide follows one link for boards. The delivery note's links point at `boards.md`.

## Answered questions (2026-12-20)

No direction question was asked; the spec's `## Defaults taken` and `## Engineering calls` record the
calls. None arose while writing this plan.

## Open questions

None.

## 5. Tasks

### C1 — the contract: roles, board kind, Blocked, stack on a move

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: `blockIssue` and
`unblockIssue`; `IssueBlock`, `BlockInput`, `BoardOpenRelease`, `IssueStatusRole`, `BoardKind`;
`role` on `IssueStatusRef`; `kind` on the board; `openReleases` on board contents; `stack`,
`releaseState`, `releaseVersion`, `epicTitle`, `blocked` on the board card; `blocked` on issue reads;
`stackId` on the card move; `statusId` on issue create; the `blocked` filter on the issue list and board
cards; `blocking` and `blockedFromStatus` removed. Both TypeScript copies regenerated; both fixture
factories build the new shapes.
**Depends on:** —
**Budget:** ~110k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`, plan §2
8k; `openapi.yaml`'s board, workflow and issue paths and schemas ~25k; fixtures and `contractBodies.ts`
~8k; edits, regenerated copies, read-back 18k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`.
Do not run the unfiltered suites.

- Every new schema and inline object has its `required` array; each new operation names `issue:write` and
  its refusals with their `type`.
- **Not in C1:** server code (B1–B4), call sites (T1, FE1, FE2).
- **As built (2026-12-20):** `docs/specs/openapi.yaml` carries the spec's `## API surface`: `blockIssue`,
  `unblockIssue`; `IssueBlock`, `BlockInput`, `BoardOpenRelease`, `IssueStatusRole`, `BoardKind`;
  `IssueStatusRef.role`; `kind` on `Board` and `BoardSummary`; `BoardContents.openReleases`;
  `BoardIssueCard` `blocked`, `stack`, `releaseState`, `releaseVersion`, `epicTitle`; `Issue.blocked`,
  `IssueSummary.blocked`; `CardMoveInput.stackId`; `IssueInput.statusId`; `blocked` on `listIssues` and
  `getBoardCards`; `blocking` and `blockedFromStatus` removed. Names differ from the spec's endpoint map
  where the contract already had others: the card is `BoardIssueCard` (`BoardCard` is `work`'s composite),
  the workflow operations are `getProjectWorkflow` / `putProjectWorkflow` / `deleteWorkflowStatus`, the
  board read is `getBoardConfig`. The release effect table is on `transitionIssue` and `moveBoardCard`;
  include and exclude say they move the status too and gained a `409`. Both TypeScript copies regenerated
  (`openapi-typescript` 7.13.0), both `fixtures.ts` build the new shapes (`role: null`, `blocked: null`, the
  card's five nulls, `kind: 'BUILDING'`, `openReleases: []`); neither `contractBodies.ts` was touched.
  Gate green: `packages` `npm ci`, `npm run build -w @tcms/client`, then `contractPairing`,
  `shapesContract`, `citedFiles` — 3 files, 13 tests. **Red until later tasks, not run:** the backend until
  B1, `frontend/` (no `node_modules` in this worktree) until FE1/FE2, `packages/cli` and `packages/mcp`
  until T1. Nothing was run against a server. Calls recorded in D13.

### B1 — V21, scaffold, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V21__board_marks.sql` applies after `V20` and adds
`issue_status.role` (checked, unique per project), `issue.blocked_at`, `blocked_reason`, `blocked_by`
(checked), `issue_type.needs_refinement` and `board.kind`; it drops nothing. `Tcms.slnx` builds with the
regenerated contract models; `blockIssue` and `unblockIssue` answer `501`, as do `stackId`, `statusId`
and `blocked` when given (D9).
**Depends on:** C1.
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k; plan §2, spec `## Data
model` 8k; `V13`, `V5`, `V19` ~15k; the files that build the changed shapes ~30k; migration and scaffold
diff 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."`.
No new branching, so no floor here; G1 measures. Do not run the unfiltered suite.

- First: if `backend/db/migrations/V20__release_rebuild.sql` is missing, stop with
  `PLAN_QUEUE: BLOCKED plan 036 not landed` (D6).
- Entities through `tools/scaffold.sh Tracker <every Tracker table>`, never by hand.
- Return `role`, `kind` from their columns, `blocked` null and `openReleases` empty; name the last two in
  As built as B3's and B4's.
- **Not in B1:** the seed (B2), behaviour (B3, B4).
- **As built (2026-12-20):** `backend/db/migrations/V21__board_marks.sql` adds `issue_status.role`
  (`ck_issue_status_role`, `uq_issue_status_role` partial unique), `issue.blocked_at`/`blocked_reason`/
  `blocked_by` (`ck_issue_blocked_pair`, `ck_issue_blocked_reason_length`), `issue_type.needs_refinement`,
  `board.kind` (`ck_board_kind`); drops nothing. `tools/scaffold.sh Tracker` over all 19 Tracker tables
  changed only `Board`, `Issue`, `IssueStatus`, `IssueType` and their configurations;
  `ContractModels.g.cs` regenerated. `dotnet build Tcms.slnx`: 0 warnings, 0 errors; `dotnet format
  --verify-no-changes` clean. Gate: `Tcms.ContractGen.Tests` 23, `Tcms.Server.UnitTests` 291 (the
  `ContractStub|ContractDocument` filter: 4), `Tcms.IntegrationTests --filter .Schema.|.Tenancy.` 184, all
  green. Also green: `Tcms.Tracker.UnitTests` 742, `Tcms.Http.UnitTests` 153, `Tcms.Work.UnitTests` 26,
  `Tcms.ContractTests` 47, `Tcms.ArchitectureTests` 153, and `Tcms.IntegrationTests --filter .Tracker.`
  284 passed / 3 skipped (those below). Integration runs needed `TESTCONTAINERS_RYUK_DISABLED=true` on this
  machine: the Testcontainers resource reaper would not start (`ResourceReaperException`, 61 s), not a code
  fault.
  - **Returned from columns:** `IssueStatusRef.role` (`IssueCatalogue.Ref`, `ScopeRow`, `LegalMove`, through
    `ContractEnum.ParseOrNull`, new in `Tcms.Http`), `Board.kind` and `BoardSummary.kind`
    (`BoardViews.KindOf`; `Board.Create` sets `BUILDING`). **B3's:** `Issue.blocked` and
    `IssueSummary.blocked` and the card's `blocked` are `null`. **B4's:** `openReleases` is `[]`
    (`BoardCardService.ContentsAsync`) and the card's `stack`, `releaseState`, `releaseVersion`, `epicTitle`
    are `null` (`ProjectCards.CardOf`). `needs_refinement` is mapped and read nowhere.
  - **501s.** `blockIssue` and `unblockIssue` are on the stub table by being mapped by no module (no
    stub-table edit was needed; `ContractStubEndpointsTests` is untouched). `stackId` on a card move
    (`BoardCardEndpoints.MoveAsync`), `statusId` on create (`IssueEndpoints.CreateAsync`) and `blocked` on
    `GET /issues` and `GET /boards/{id}/cards` answer `501 not-implemented` when present, before any service
    call; `CardMoveBody`, `IssueBody`, `IssueListParameters` and `BoardCardParameters` gained the member.
    New unit tests: `CardRouteTests` (stack, blocked), `IssueRefusalTests` (blocked, statusId),
    `ContractEnumTests` (`ParseOrNull`).
  - **Tests changed to compile (D14):** constructor arities in `AgentContextTests`, `BoardAnswerTests`,
    `CardRouteTests`, `ReadinessRulesTests`, `BoardCardsTests`, `IssueEditTests`, `IssueRefusalTests`,
    `WorkflowBodyTests`, `MigrateVerbTests` and `TcmsMigratorTests` (migration count 20 → 21; `Tcms.Tenancy.UnitTests` 131 green), `DemoBoardSeeder` (one more `null`).
    **Assertions removed because the property is gone from the contract:** `CardFaceTests` (`card.BlockedFromStatus`),
    `IssueEndpointTests` (`Status.Blocking`), `TransitionEndpointTests` (`read.BlockedFromStatus`,
    `Status.Blocking` + `BlockedFromStatus` in `Should_RecordTheOriginAndOfferOnlyIt…`, `back.BlockedFromStatus`,
    `blocked.BlockedFromStatus`), `WorkflowBodyTests` (a body's `blocking: true` now reads as `false`).
    **Bodies replaced by `Assert.Ignore`** (3 skipped): `WorkflowEndpointTests`
    `Should_Answer422NamingBothAndStoreNothing_When_TwoStatusesAreBlocking`, `Should_MoveTheBlockingFlag_When_TheDocumentSaysSo`,
    `Should_RewriteTheRememberedOrigin_When_TheRememberedStatusIsRemoved`; `WorkflowEdits.WithBlocking` deleted.
    `BoardFlow.InsertStatusAsync` keeps the blocking flag by the seeded name `"Blocked"` (`BlockingStatusName`);
    `TrackerProbe.StatusesAsync` reads `role`. `ContractTests` gained a pending-stub list for B3 (D15).
  - **Not verified:** nothing was run against a deployed server; `needs_refinement` and `role` hold the column
    default / NULL until B2 seeds them.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/037-three-column-board.md` has a `TP-` scenario for each of AC1–AC15
with its executor: `qa-api-dotnet` (Q1) for AC1, AC3–AC15's API-observable parts; `be-dotnet` (B2) for
AC2's upgrade; `tooling-engineer` (T1) for AC13's CLI and MCP; `fe-react` (FE1, FE2) for AC5's keyboard
and menu, AC7's notice, AC8's dialog, AC14's card face and J1–J4; G1's manual walk. It names the
harnesses and the Definition of Ready and Done.
**Depends on:** B1.
**Budget:** ~80k. Floor 25k; skill 8k; spec `## Acceptance criteria`, `## Testing`, `## Experience`,
`## API surface` ~14k; plan §2, §4 5k; harness files ~8k; plan created 3k; read-back 4k; churn ×1.2.
**Gate: none** — a document; the agent's own review is the check.

- **Not in TD1:** the cases (TD2), any test code.
- **As built (2026-12-20):** `docs/test-plans/037-three-column-board.md` holds 157 `TP-` rows (120 `new`, 28
  `extend`, 9 `existing`), every one of AC1–AC15 and J1–J4 traced (§10 matrix), the Definition of Ready and
  Done (§11) and 22 open questions (§12), each planned on a stated assumption. Nothing differed from this
  block's bindings. Four findings the plan owner should read: (1) the move body's field is `toColumnId`, not
  the spec's `{columnId}` (OQ19); (2) AC7's "told where it went" against the contract's
  `422 release-wrong-stack` (OQ1), and AC8's "says so" with no field to say it in (OQ2); (3) files no task
  owns — the board picker, `issues.ts`'s board invalidation, a schema test for TP-012, and the stale
  old-seed web and package tests (OQ17); (4) B3's gate filter omits `ColumnConfig`, which holds B3's role
  refusals (OQ22). No Decision was needed. Built but unverified: no row was run; every `existing` and
  `detected` claim was read on 2026-12-20 at `60c4ad44`. Proof: `grep -c '^| TP-'
  docs/test-plans/037-three-column-board.md` → `157`.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/037-three-column-board.md` holds a case for every one of AC1–AC15 and a
journey case for each of J1–J4, each citing
`docs/specs/2026-12-20-three-column-board-design.md AC<k>` and its `TP-` row.
**Depends on:** TD1.
**Budget:** ~80k. Floor 25k; skill 8k; TD1 ~5k; spec `## Acceptance criteria`, `## Experience`, `## API
surface` ~14k; suite created 6k; read-back 6k; churn ×1.2.
**Gate: none** — a document.

- Decision table over (to or from the `DONE` role × stack set × active stacks 0, 1, 2 × release open or
  cut × level epic or not); reasons of 0, 1, 500 and 501 characters; the Done window at 13, 14 and 15
  days; the upgrade table, one row per old status.
- **Not in TD2:** automation.
- **As built (2026-12-20):** `docs/test-cases/037-three-column-board.md` holds 92 cases `TC-BRD-001`–`092`
  (journeys 12, rules and calculations 67, states and permissions 3, connections 8, field 2; P1 64, P2 21,
  P3 7) and its basis `docs/test-cases/037-three-column-board-basis.md` (conditions, D-1 table, §8 rows
  X-1–X-11). AC1–AC15 each have at least one case, J1–J4 are `001`–`009` with the walk steps (TP-005–007)
  inside them and `011`; the decision table over to or from the `DONE` role × stack held or not × 0, 1, 2
  active stacks × release open, cut or closed × epic or not is cases `030`–`033` (19 rows: A1–A6, B1–B6,
  C1–C6, the no-role DONE-kind status); reasons 0, 1, 500, 501 are `091` (REST) and `092` (MCP); the Done
  window at 13, 14, 15 days is `043`; the upgrade table, one row per old status with Blocked, is `016`–`017`
  across two companies. Differences from the plan block: a basis file was also written (the agent's
  contract); 8 of the 157 rows have no manual case (TP-012, 013, 047, 050, 103, 138, 156, 157) and are
  listed with their reason under *Not covered*. Designed against the test plan's assumptions OQ1–OQ22; the
  suite adds Q-1–Q-12 for the author (notably Q-2, the 14-day count as whole elapsed days; Q-5, an epic moved
  to Done with one active stack; Q-10 and Q-12, the clear-Blocked and stamp-clear rules for a DONE-kind
  status with no role). Recipes the cases need that Q1/G1 may reuse: `R-CUT(stack, cutAt, nextVersion)`,
  `R-CLOSED`, `R-PLACE`, `R-AGE(issue, N)`, and a V21 database copy for the upgrade. Built but unverified:
  written before the behaviour, so every expected result is from the spec, plan §2 and the test plan and
  none from a run; no case was executed. Proof: `grep -c '^| TC-BRD' docs/test-cases/037-three-column-board.md`
  → `92`; the AC → TC table in the suite shows AC1–AC15 all ✅.

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Board/` holds acceptance tests for AC1
and AC3–AC15, each citing its `AC<k>` and `TP-` id, each red for its recorded reason (`501`, the old
seed, or the missing behaviour).
**Depends on:** TD2 (chain), B1.
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k; TD1's rows 5k; spec `## Acceptance criteria`,
`## API surface`, plan §2 14k; `Harness/`, `Tracker/BoardMoveServiceTests.cs`,
`Acceptance/Stacks/` as patterns ~22k; nine classes 20k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Board."`;
every test runs and fails for its recorded reason. A compile error, a wrong URL or a wrong-path `404` is
a wiring defect to fix here.

- Classes: `BoardSeedTests` (AC1); `NewIssueStatusTests` (AC3); `ReleaseMoveTests` (AC6, AC8, AC9's cut
  release, AC10, through transitions, include and exclude); `CloseGuardBoardTests` (AC11);
  `BlockTests` (AC12, the list filter included); `BoardListingTests` (AC4, AC9's window, AC12's board
  filter, AC14's card fields); `BoardMoveTests` (AC5, AC7); `AssistantBoardTests` (AC13, an assistant
  token); `ColumnConfigTests` (AC15).
- A cut release has no operation until F8: seed `release.status = 'CUT'` through the harness.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** AC2 (B2), UI and package tests, fixing anything.
- **As built (2026-12-20):** `backend/tests/Tcms.IntegrationTests/Acceptance/Board/` holds 171 tests in nine classes
  (`BlockTests` 33, `BoardListingTests` 31, `ReleaseMoveTests` 30, `BoardMoveTests` 23, `ColumnConfigTests` 20,
  `NewIssueStatusTests` 14, `AssistantBoardTests` 7, `BoardSeedTests` 7, `CloseGuardBoardTests` 6), each carrying its
  `AC<k>` and `TP-nnn` (and a `TC-BRD-nnn` where TD2 mapped one). Every row of §10 owned by Q1 maps to a test; none deferred.
  Beside them: `BoardTest`, `BoardSeeder`, `BoardWorld`, `BoardStage`, `BoardMoves`, `BoardEdits`, `BoardWorkflowEdits`, and in
  `Harness/` `BoardProbe`, `Seed.BoardMarks.cs`, additions to `BoardClient` (`MoveRawAsync` with `toColumnId`/`stackId`,
  `CardsAsync(…, BoardQuery)`), `IssueClient` (`BlockRawAsync`, `UnblockRawAsync`), `WorkflowClient` (`PutJsonRawAsync`) and
  `BoardQuery.Blocked`; the existing members are unchanged. Gate: `dotnet build Tcms.slnx` 0 warnings, 0 errors;
  `dotnet format Tcms.slnx --verify-no-changes` clean; `dotnet test tests/Tcms.IntegrationTests --filter
  "FullyQualifiedName~.Acceptance.Board."` → 171 run, 166 red, 5 green in ~10 s. Red by reason: 156 `old seed`
  (`BoardStage.StatusAsync`/`RefinementAsync` fail "it still has the old seed (plan 037 B2)"), 8 `BoardSeedTests` assertions on the
  old seed's content, 2 `501 not-implemented` (`POST /issues` with `statusId`). The five green are guards that hold on the old
  seed: `401` on block and on unblock, `404` on an unknown board, and Epic and Story starting in the first status (TP-025).
  Choices a later task needs: arrangement is by SQL (status, stack, release, `status_entered_at`, `blocked_*`), so the mover,
  block and listing are never arranged by themselves; `[SetUp]` uses no new-seed lookup, so the anonymous `401` arms stay
  green. **TP-062 records:** an unknown, another project's or another company's `stackId` is asserted as `400` naming
  `stackId`, with no Umbra data in the body. **TP-038:** a card is aged to `TargetNow` minus N days and an hour, listed at 13
  and 14, not at 15 (W-8); this assumes the listing reads the app's `TimeProvider`, and 14 days plus an hour only lists if day 14
  is inclusive (OQ7). **TP-115 and TP-120** assert both concurrent calls answer `200`, one membership or one mark, and (TP-120)
  the stored reason is one of the two. **TP-093** asserts the stamp is set again and the membership count is 1, not a later
  instant (the host clock is frozen). **TP-127** asserts `by` is the owner (OQ11). TP-149 (`openReleases` after a rename) is in
  `BoardListingTests`, not `ColumnConfigTests`, because it reads `openReleases` and a card's group and B3 runs
  `ColumnConfig` (D16). Built but unverified: no arm that needs the new seed has run, so a wiring defect in one is possible
  (D17).

### B2 — V22: the new seed, existing projects converted, blocking removed

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `V22__board_seed.sql` per spec `### Migrations`: a new project gets the spec's statuses,
moves, type flags and two boards; an existing one is converted; `blocking` and `blocked_from_status_id`
are gone, with their behaviour. `Tracker/BoardUpgradeTests.cs` proves AC2; `BoardSeedTests` is green.
**Depends on:** Q1, B1 (same solution).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k; plan §2, spec `###
Reference and seed data`, `### Migrations` 6k; the latest seed function and `V15`'s loop ~12k;
`DemoBoardSeeder.cs`, the blocking code ~20k; broken tests ~30k; migration and upgrade test 8k; read-back
10k; churn ×1.2. Natural split if it overruns: the migration and upgrade test, then the broken tests.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Work.UnitTests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~Seeding"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Board.BoardSeed|FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.|FullyQualifiedName~.Project.ProjectCreate|FullyQualifiedName~.Provisioning.|FullyQualifiedName~.Schema."`.

- Forced RLS: every data statement inside the per-company loop, or it touches nothing and reports
  success. Assert per company that no issue is left in a status about to be deleted.
- `BoardUpgradeTests`: `ScratchDatabase.MigrateTo(21)`, seed a project with issues in each old status,
  `MigrateToLatest`, assert the table.
- `DemoBoardSeeder`: the new status names; the "Blocked" demo issue sets the mark's columns in Working.
- Name every changed assertion of an earlier plan's test in As built (D10).
- **Not in B2:** the release effect, block endpoints (B3), board listing (B4).
- **As built (2026-12-21):** `backend/db/migrations/V22__board_seed.sql` (22 migrations): `tcms_seed_project_defaults` restated from
  V19's body with six statuses and four roles, all 30 moves, `needs_refinement` on Epic and Story, and boards `Board` (BUILDING: To do,
  Working, In review, "In release" → the DONE role) and `Refinement` (REFINEMENT: New, Refining, "Ready" → To do); then one per-company loop
  (V15's `set_config('app.current_company', …, true)`) that, per project, deletes its boards, calls the restated function, converts the
  issues, updates `issue_fact`, deletes the statuses outside the six, and asserts (6 statuses, 2 boards, 30 moves per project; the GUC
  took, the issue count is unchanged and no issue is stranded, per company); then drops `uq_issue_status_one_blocking`,
  `issue_status.blocking` and `issue.blocked_from_status_id`. Re-scaffolded with `tools/scaffold.sh Tracker …` (four files changed:
  `Issue`, `IssueConfiguration`, `IssueStatus`, `IssueStatusConfiguration`). Behaviour removed: `IssueStatusRow.Create(…, position)` /
  `Redefine(name, kind, position)`, `Issue.MoveTo(targetStatusId, targetIsDone, actorId, now)`, `TransitionRules.Refusal(current, target,
  allowedTargets)` (`NotAllowed` only), `BlockingFromDone` (service, endpoint, refusal, board move outcome and its `blocking_from_done`
  name), `IssueQueries.ReassignBlockedOriginAsync`, `IssueViews.BlockedOrigin`, `TwoBlockingStatuses`, the `ClearBlocking` loop,
  `SubmittedStatus(Id, Name, Kind, Position)`. `DemoBoardSeeder`: the Blocked card goes to Working and `IDemoStore.MarkBlockedAsync` writes
  the mark (D18). Proof: `Tracker/BoardUpgradeTests` 10 tests (TP-016–TP-024: a literal row per old status in two companies, a
  company with no project, a Manager's own statuses, `issue_fact`, ids kept, the dropped columns and index); `Schema/BoardMarksSchemaTests`
  12 cases (TP-012); `DemoBoardSeederTests` two new tests (TP-013). Gate: `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format
  Tcms.slnx --verify-no-changes` clean; `Tcms.Tracker.UnitTests` 730, `Tcms.Work.UnitTests` 26, `Tcms.Server.UnitTests --filter Seeding`
  145, `Tcms.ArchitectureTests` 153, `Tcms.ContractTests` 47,
  `Tcms.Tenancy.UnitTests` 131, all green; the integration gate filter 573 green; `BoardSeedTests` 7 green. Also run, because the new seed
  reaches them, everything outside `.Acceptance.`/`.Tracker.`/`.Work.`/`.Provisioning.`/`.Schema.`: 3,612 tests, two red until fixed
  (below), then green. `.Acceptance.` as a whole: 643 run, 99 red, all Q1's arms for B3 (`501` on block and unblock, the start status,
  the release effect, the close guard) and B4 (listing, move, column config, assistant board), none a B2 defect.
  **Earlier tests changed (D10), by file.** *Deleted* because the behaviour is gone: `WorkflowEndpointTests` the three `Assert.Ignore`
  tests (`…TwoStatusesAreBlocking`, `…MoveTheBlockingFlag…`, `…RewriteTheRememberedOrigin…`); `TransitionEndpointTests`
  `Should_RefuseBlocked_When_TheIssueIsDoneEvenWithAPairForIt`, `Should_RecordTheOriginAndOfferOnlyIt_When_AnIssueIsBlocked`,
  `Should_ReturnToTheOriginAndForgetIt_When_AnIssueIsUnblocked`, `Should_RefuseAnyOtherTarget_When_TheIssueIsBlocked`,
  `Should_RememberWhicheverStatusItLeft_When_AnIssueIsBlockedFromAnotherOne`; `WorkflowSeedTests`
  `Should_MakeBlockedTheOneBlockingStatus…` (replaced by `Should_GiveFourStatusesARole…`) and `Should_ReachDoneOnlyFromReadyToDeploy…`
  (replaced by the same intent in `WorkflowEndpointTests.Should_LetEveryOtherStatusReachDone…`); Tracker unit tests
  `TransitionRulesTests` (rewritten to two), `IssueMoveTests` (two blocking tests), `CardFaceTests.Should_OfferTheRememberedOrigin…`,
  `WorkflowAnswerTests.Should_Answer422NamingBoth_When_TwoStatusesAreBlocking`, `WorkflowWriterTests.Should_AllowTheMoveIntoBlocked…`,
  `WorkflowRulesTests` (`Should_NameBoth_When_TwoStatusesAreBlocking`, `Should_Accept_When_TheDocumentHasOneBlockingStatusAndADone`),
  and the `BlockingFromDone` row of `BoardMoveMappingTests` and `CardRouteTests`. *Assertions changed*: `AgentCloseRefusalTests` (walks to
  "In review"; `Does.Contain("Rework")` → `"Working"`; the three `Does.Contain("Blocked")` lines dropped); `WorkflowSeedTests` (eleven
  statuses → six, kinds, 21 moves → 30 with five from each status, three boards → two with `kind`, claims by `To do`/`Done`/`Refining`);
  `WorkflowEndpointTests` (seeded statuses, "only Ready to deploy reaches Done" → every other status does, the reorder expectation and
  positions 0–5, the removal tests use `Refining` and `To do`); `TransitionEndpointTests` (an epic is offered `To do`; the two refusal
  tests now remove the move first with `Seed.RemoveIssueMoveAsync`, because the seed allows every move; the done-at test walks to "In
  review"); `BoardSchemaTests` (`issue_status` 11 → 6, `board` 3 → 2, `issue_transition` 21 → 30, board `Board` has 4 columns, the retire tests
  use `Working`); `BoardCoverageTests` (six rows, claims by `To do`, "In review" column removed, one board deleted not two, uncovered `New`
  and `Refining`); `BoardConfigServiceTests` (partial board omits `Refining`, 5 columns, 6 statuses, counts 4 and 3, two boards, strip
  order `Board, Refinement, Coarse`); `BoardConfigEndpointTests` (two boards, 4 columns named To do / Working / In review / In release,
  swimlane `NONE`, a third board is the new one, `Statuses` 2 on the second column, coverage on `To do`); `BoardCardServiceTests` (epic
  parked at `To do`; the "elsewhere" test counts tasks on `Refinement`; `FirstBoardIdAsync` → `IntakeBoardIdAsync`, see below);
  `BoardMoveServiceTests` (walk to `To do`, default `Working`; the refusal test removes New → Done and drops into "In release"; the
  other-board test walks to `Working`); `StatusClaimTests` (two boards; a status after `To do` lands on `To do` and `Ready`);
  `IssueFactProjectionTests` (`Working`, "In review"); `Work/BoardCompositionTests` (an In-review issue is offered New, Refining, To do,
  Working, Done); `Operator/SeedDemoDataTests` (the Blocked card and the "In progress" card read `Working`);
  `Project/ProjectKeyCounterTests` (`issue_status` 11 → 6); `MigrateVerbTests` and `TcmsMigratorTests` (21 → 22);
  `DemoBoardSeederTests` (status line, `Received(6)` moves, the new constructor argument); `DemoWorkspaceSeederTests` registers an
  `IDemoStore` substitute. Harness: `IssueFlow.ToReadyToDeploy` → `ToInReview`, `WalkToReadyToDeployAsync` → `WalkToInReviewAsync`;
  `BoardIssueFlow`, `CloseGuardFlow.ReadyToDeployAsync` → `InReviewAsync`; `BoardFlow.Line`, `BoardFlow.FirstBoardIdAsync` →
  `IntakeBoardIdAsync` (the `Refinement` board: `Board` claims no New status, so a fresh card is not on it); `BoardFlow.BlockingStatusName`
  removed; `BoardInputs.Coarse` folds six statuses; new `Seed.RemoveIssueMoveAsync`. Built but unverified: the upgrade has run on a
  scratch database with the test's data, never on a copy of a deployed database (D19).

### B3 — the mover: release effect, Blocked, start status, role protection

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** plan §2's release effect, refusals and new-issue rule hold on every path; block and
unblock work with history; the issue list filters by `blocked`; a status with a role cannot be removed.
Q1's `NewIssueStatusTests`, `ReleaseMoveTests`, `CloseGuardBoardTests` and `BlockTests` are green.
**Depends on:** B2.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k; plan §2, spec `## API
surface` 8k; `TransitionService.cs`, `TransitionRules.cs`, `WorkflowService.cs`, 036's include and
exclude, `IssueWriteService.cs` ~35k; Q1's classes ~10k; new class and tests 8k; read-back 10k; churn
×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Board.BoardSeed|FullyQualifiedName~.Acceptance.Board.NewIssueStatus|FullyQualifiedName~.Acceptance.Board.ReleaseMove|FullyQualifiedName~.Acceptance.Board.CloseGuardBoard|FullyQualifiedName~.Acceptance.Board.Block|FullyQualifiedName~.Tracker.Transition|FullyQualifiedName~.Tracker.Workflow|FullyQualifiedName~.Tracker.IssueEndpoint|FullyQualifiedName~.Tracker.BoardUpgrade|FullyQualifiedName~.Acceptance.Stacks.TargetAndInclude|FullyQualifiedName~.Acceptance.Stacks.IssueStack"`,
then the floor over `ReleaseMembership.cs`, `TransitionService.cs`, `TransitionRules.cs`.

- `ReleaseEffectTests`: one case per row of plan §2's table, and `DONE`-kind without the role.
- Block and unblock: one transaction, history `issue.blocked` / `issue.unblocked`, the `IssuesChanged`
  outbox event, span `IssueBlockSpan`.
- A 036 acceptance test that asserts include leaves the status alone is changed here and named in As
  built (D10).
- **Not in B3:** board listing, `stackId` on a move (B4).
- **As built (2026-12-21):** **The release effect** is `Releases/ReleaseMembership.cs`, pure (`Enters`, `Leaves`, `StackToRead`, `Effect` over
  `IssuePlacement`, `ReleaseSlot`, `StackFacts`), with its reads in `Releases/ReleaseMembershipQueries.cs` (`ActiveStackIdsAsync`,
  `StackForEntryAsync`: the stack share-locked first, 036 TP-019). `TransitionService.ApplyAsync` asks it for the new placement and hands it to
  `Issue.MoveTo(targetStatusId, targetIsDone, placement, actorId, now)`, which also clears the Blocked mark on any DONE-kind target; history is
  `issue.moved`, the placement rows (`Issues/PlacementHistory.cs`, now shared with `IssueWriteService`) and `issue.unblocked` with `cause: done`
  (OQ12: yes). A DONE-kind status without the role ships nothing and a cut or closed release is never touched. **Include and exclude** call
  `TransitionService.MoveGatedAsync` inside their own transaction (`IssueWriteService.MoveWorkAsync`): the placement refusal first (422, nothing
  written), then the status move under the transition rules and close guard (a refusal answers 409 as a transition does, `IssueWrite.NotMoved`; the
  close guard's history row is committed), then the placement decided again over what the mover left. Exclude on an issue in a cut release is 422
  `release-frozen` and changes nothing (OQ13). **Block and unblock**: `Issues/IssueBlockService.cs` (+ public `IIssueBlockService`, which
  `DemoBoardSeeder` now calls; `IDemoStore.MarkBlockedAsync`, its `DemoStore` body and its two `DemoBoardSeederTests` are replaced by the same
  assertions on the service). One transaction; the mark is one conditional `ExecuteUpdate` held to the status it judged, not `lock_version`, so
  two people blocking at once both answer 200 and history keeps both; `by` is the caller's user id, a CI credential included (OQ11); a reason is
  trimmed, 1–500 (400 `reason`); 422 `issue-done` on any DONE-kind status; history `issue.blocked` / `issue.unblocked`, one coalesced
  `IssuesChanged`, span `tracker.issue.block` (`IssueBlockSpan`), counter `tcms.tracker.issues.blocked{change}`; an unblock of an unblocked issue
  writes nothing. `Issue` and `IssueSummary` now carry `blocked` (`IssueViews.Blocked`); the board card's is B4's. **List and create**: `GET /issues`
  filters `blocked` (`IssueFilter.Blocked`); `POST /issues` takes `statusId` (400 `statusId` for a status not of the project, 422 `status-not-allowed`
  for a DONE-kind one, before the key is allocated) and otherwise starts a type that needs refinement in the first status by position and any other in
  the `TO_DO`-role status (`IssueCatalogue.Start`, `StatusIn`, `RoleOf`). **Roles**: `SubmittedStatus` carries `Role`; `WorkflowRules.Refusal(submitted,
  stored)` asks the role first: a changed, dropped or claimed role is 400 on `statuses`, a status with a role left out of the PUT or deleted is 422
  `status-has-role` (`WorkflowOutcome.StatusHasRole`, `StatusRoleFact`). B1's pending stubs are gone: `ContractRouteTableTests` expects an empty
  stub table, `StubbedUntilPlan037B3` and the three `DivergenceByDecision` rows are deleted, and the `blocked`/`statusId` 501 guards on `GET
  /issues` and `POST /issues` with their unit tests (TP-156). Not removed, B4's: the same two guards on the board's cards and move. Tests:
  `Workflow/ReleaseEffectTests` (33 cases, TP-094), `Issues/PlacementHistoryTests`, `Issues/IssueBlockReasonTests`, `WorkflowRulesTests` (role rules),
  `WorkflowBodyTests` (role parsing), `IssueMoveTests` (placement on a move). **Gate (2026-12-21):** `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet
  format Tcms.slnx --verify-no-changes` clean; `Tcms.Tracker.UnitTests` 790 green; `Tcms.ContractTests` 47, `Tcms.ArchitectureTests` 153,
  `Tcms.Server.UnitTests` 293, `Tcms.Work.UnitTests` 26 green; the integration gate filter plus `.Acceptance.Board.ColumnConfig`: 239 run, 1 red
  (D21); Q1's `NewIssueStatusTests`, `ReleaseMoveTests`, `CloseGuardBoardTests`, `BlockTests` and `BoardSeedTests` are all green, so are TP-146 and
  TP-147; `.Operator.` 67 green. Branch coverage over `ReleaseMembership.cs`, `TransitionService.cs`, `TransitionRules.cs`: 91.2% (73 of 80) from the
  Tracker unit project and the gate's integration classes (OpenCover, merged); `ReleaseMembership.cs` and `TransitionRules.cs` are 100% from the
  unit project alone, `TransitionService.cs` is reachable only through the database. The wider run (`.Acceptance.|.Tracker.|.Work.|.Operator.|.Provisioning.|.Schema.|.Reporting.|.Project.`, 1,757 tests) left 31 red: 2 in `SeedDemoDataTests` (fixed below), the `ColumnConfig` case (D21) and 28 in `BoardListingTests`, `BoardMoveTests` and `AssistantBoardTests` (B4's listing, card fields and `stackId`). **Earlier tests changed (D10), by file:** `WorkflowEndpointTests`
  `Should_Refuse_When_TheLastDoneStatusIsRemoved` (now 422: the last done status holds the DONE role, TP-146) and
  `Should_Refuse_When_ThePutWouldLeaveNoDoneStatus` (now makes Done `NOT_STARTED` instead of omitting it, so the 409 is still proved; omitting it is TP-146's
  422); `Operator/SeedDemoDataTests` (the demo tasks start in `To do`, not `New`); `IssueRefusalTests` (the two 501 tests removed, three refusal
  mappings added); `IssueMoveTests` (the `placement` argument); `DemoBoardSeederTests`, `ContentWorld` and `DemoWorkspaceSeederTests` (the block
  service); `Tcms.ContractTests` (above); harness `BoardFlow` (the status's role travels with a submitted workflow), `WorkflowEdits.WithStatusKind`. No
  036 acceptance test asserted that include leaves the status alone. Built but unverified: nothing ran against a deployed server; the concurrent
  moves are proved on one in-process host (TP-115, TP-120).

### B4 — boards: kind, the Done window, open releases, card fields

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** plan §2's board listing holds; cards carry `stack`, `releaseState`, `releaseVersion`,
`epicTitle`, `blocked`; the card move takes `stackId`; the board filters by `blocked`. Every test in
`Acceptance/Board/` is green.
**Depends on:** B3.
**Budget:** ~130k. Floor 25k; skill `be-dotnet` 8k; plan §2, spec `## API surface` 6k; the `Boards/` files
~35k; Q1's classes ~10k; changes and unit tests 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Board.|FullyQualifiedName~.Tracker.Board"`,
then the floor over `ProjectCards.cs`, `BoardMoveService.cs`.

- The Done window reads `status_entered_at`, not `done_at` (first time only, never cleared).
- A `stackId` on an issue with no stack is set only when the column's default status is the `DONE` role.
- **Not in B4:** any screen (FE1, FE2).
- **As built (2026-12-21):** **Listing**: pure `Boards/BoardListing.cs` (`Lists(kind, level, needsRefinement, statusKind, release, enteredOn, today)`,
  `OpenReleases(claimsDoneRole, active)`) under `ProjectCards.IsListedOn(issue, kind)` and `OpenReleasesFor(claimedStatusIds)`; `BoardCardService` filters
  by the board's `BoardViews.KindOf` before the user's filters and serves `openReleases`. **OQ7 (the 14th day): the window is whole UTC calendar days,
  `status_entered_at`'s date `>= today − 14`**, so 13 and 14 days listed and 15 not at any hour of the day (the test clock reads 09:00; the hour-based
  reading would hide a 14-day-and-an-hour card read at 00:30). A DONE-kind card in a release is listed iff the release is open (plan §2's "not in any
  release", not the spec's "no `release_included_at`": a card targeting a cut release is not listed either way in Q1's cases). **A column's WIP count
  now counts only what the board lists** (`ProjectCards.BreachOf(column, claims, kind)`): an epic or an old Done card that `Board` hides no longer counts
  against the limit; nothing in Q1 pins this. **Card fields**: `ProjectRows` gained `Stacks` (every stack of the project, archived too) and `OpenReleases`
  (each active stack's open release by position, then id; built by `ProjectCardsReader`, which now also resolves `BlockedBy`); `CardOf` fills `stack`,
  `releaseState` (`IssueViews.ReleaseStateOf`), `releaseVersion`, `epicTitle` (the epic's title) and `blocked` (`IssueViews.Blocked`, made `internal`).
  `BoardCardFilter.Blocked` (`bool?`, last member, default null) is read by `ProjectCards.Matches`; the endpoint sets it from `blocked`, the backlog never
  does. **`stackId`**: `IBoardMoveService.MoveAsync(…, toColumnId, stackId, ct)` → `ITransitionService.MoveAsync(userId, key, statusId, stackId, ct)` (a new
  overload; the four-argument one is kept for the transitions endpoint and the demo seed) → `TransitionService.ReleaseEffectAsync`, which looks at it only
  when the move enters the `DONE` role (OQ9: on any other column it is ignored, not refused, and so it is on a card dropped on the column that already holds
  its status, where nothing is written). The pure `Boards/StackDrop.Decide(isEpic, placement, requestedFacts)` answers `Ignored` (an epic, or the issue's own
  stack), `Unknown`, `Refused` (`release-wrong-stack` for another stack than the issue's, `stack-archived` for an archived one on an unstacked issue) or `Use`
  (the placement with the stack set, handed to `ReleaseMembership.Effect`, so the stack, the release target and the include are one write with the status; a
  refused move leaves the stack unset). OQ8: a `stackId` that is not the project's (unknown, another project's, another company's: RLS hides the latter's
  rows) is `400` on `stackId` (`TransitionOutcome.UnknownStack`, `BoardMoveOutcome.UnknownStack`), the status unchanged; the new outcomes are
  `PlacementRefused(Type, Detail)` → `ProblemResults.PlacementRefused` (422) on both. Counters `unknown_stack` and `placement_refused`. **501 guards removed**:
  `stackId` in `BoardCardEndpoints.MoveAsync` and `blocked` in `CardsAsync`, with their two unit tests replaced by pass-through tests (TP-156 closes with them);
  `501` is no longer answered anywhere by a hand-written guard. **The 409 names the legal targets (D24).** **Earlier tests changed, by file:**
  `Tracker/BoardCardServiceTests` `Should_NotNudgeTheEpic_When_ItIsAlreadyDone` (reads the epic's card from the answer of a drop onto the column that already
  claims its status, because `Board` lists no epic), `Should_CarryTheImmediateParentsKey_When_CardsNest` and `Should_BorrowTheStorysCasesAndUnionTheSubtree_When_CardsSummariseLinkedCases`
  (the story, task and sub-task are moved to `To do` and read from `Board`, the epic from `Refinement`; each was reading a Task or Epic from the other board);
  harness `BoardFlow.MoveAsync` passes `stackId: null`; unit `CardWorld` (`stack`, `included`, `enteredStatus`, `Stack`, `Offer`, a release's status),
  `CardRouteTests`, `CardListTests`, `BoardMoveMappingTests`. New unit tests: `BoardListingTests`, `StackDropTests`, card-field, listing, WIP and blocked-filter
  cases in `CardFaceTests`/`CardListTests`, the legal-targets cases in `TransitionRulesTests` (TP-047). **Gate (2026-12-21):** `dotnet build Tcms.slnx` 0
  warnings, 0 errors; `dotnet format Tcms.slnx --verify-no-changes` clean; `Tcms.Tracker.UnitTests` 841, `Tcms.ContractTests` 47, `Tcms.ArchitectureTests` 153,
  `Tcms.Server.UnitTests` 293, `Tcms.Work.UnitTests` 26 green; the integration gate filter: 260 run (258 with the scratch test below), **2 red, both Q1's tests
  and neither the server's (D21, D25)**; the other 258, `BoardListingTests` (except TP-044), `BoardMoveTests` and `AssistantBoardTests` included, are green;
  the wider `.Tracker.` integration run (outside `.Acceptance.`): 288 green. Branch coverage over `ProjectCards.cs`, `BoardMoveService.cs`, `BoardListing.cs`,
  `StackDrop.cs`: 91.7% (156 of 170) from the Tracker unit project and the gate's integration classes (OpenCover, merged); `BoardListing.cs`, `StackDrop.cs`
  and `ProjectCards.cs` are 100%, `BoardMoveService.cs` 94.1%. The card's `blocked` and TP-044's other assertions were proved once by a throwaway copy of
  TP-044 with a date-only `dueDate` (deleted; green under `TZ=UTC`). Built but unverified: nothing ran against a deployed server; `TransitionService`'s stack path
  is reached only through the database.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms issue block <key> --reason`, `issue unblock`, `issue list --blocked`,
`board move … --stack <name>`, `board show` and `issue queue` showing blocked and release; MCP
`tcms_write_issue` actions `block` and `unblock`, `move-card` with `stack`; `tcms_read_board` and
`tcms_read_issue` showing blocked and release. A move to the done status with no stack in a several-stack
project says it is in no release. The packages build.
**Depends on:** B4.
**Budget:** ~140k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface` 6k;
`writes.ts` and `reads.ts` of both, the board and issue sections ~45k; changes and tests 12k; read-back
10k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/writes.test.ts && npx vitest run --root mcp src/writes.test.ts src/reads.test.ts)`.

- Register the new MCP actions with their permission, as `move-card` is (`packages/mcp/src/writes.ts`).
- **Not in T1:** the SPA.
- **As built (2026-12-21):** **Core** `packages/client/src/core/boardMove.ts` (+ `boardMove.test.ts`, 17 tests), exported from `index.ts`: `isReleaseColumn` (the
  column whose *default* status has role `DONE`), `stackForMove`, `movedDoneWithoutRelease` (done role, `stack` null, `releaseVersion` null — read off the answer, the
  server's rule is not copied), `noReleaseSentence`, `blockReasonOf` (trimmed, 1–500), `blockedSentence`. **CLI**: `issue block <key> --reason` and `issue unblock <key>`
  (`writes.ts`, now 105 commands — `COMMANDS.length` printed 105), `issue list --blocked`, `board move … --stack` (`writes.ts` `boardMove`); reads: `issue show` has a
  `Blocked:` row, `issue list` a BLOCKED column, `issue queue` BLOCKED and RELEASE, `board list` KIND, `board show` the kind, an `Open releases:` line, `--blocked`, and
  BLOCKED / STACK / RELEASE columns. **MCP**: `tcms_write_issue` arms `block` and `unblock` (`issue:write`, kind `state`) and `move-card` with `stack`; `reason` is declared
  `minLength 1 / maxLength 500`; `stack`'s description gains a move-card sentence (`withMoveCardStack`), the catalogue's text kept for create and update. `tcms_read_issue`
  rows carry `blocked`, `stack`, `release`, `releaseState` and take `blocked`; `tcms_read_board` carries `kind`, `openReleases`, and per card `blocked`, `stack`, `release`,
  `releaseState`, `epicTitle`, and takes `blocked` (refused with `backlog`, which has no such filter). Tool count unchanged (51).
  **OQ2 as built:** the CLI prints `ACME-124 is done but in no release: it has no stack, and the project has none or several active ones, so nothing was guessed. To put it in
  a release, name a stack: tcms issue edit ACME-124 --stack NAME --release in` on **stderr**, exit 0 (stdout stays JSON); the MCP adds the same sentence as `notice` beside
  `card` on a successful answer. **OQ20 as built:** `--stack` / `stack` on a column that is not the done one, an unknown or archived stack, `none` and null are refused before
  any request. **TP rows:** TP-104, TP-131–TP-137, TP-139, TP-140 are new tests (`cli/src/writes.test.ts` describe "Blocked, and the stack on a column move (037)",
  `cli/src/main.test.ts` "Blocked and the release on the reads (037)", `mcp/src/writes.test.ts` and `reads.test.ts` likewise); TP-138 needed no change — `shapesContract.test.ts` is
  green with its `IssueInput.statusId` line and `BlockInput` is not in the catalogue. Conformance tables gained `issue block`, `issue unblock`, `tcms_write_issue.block|unblock`.
  `mcp/src/reads.test.ts` "lists the project's boards" now expects `kind` (it was red on arrival: C1 added `kind` to the summary). **Gate** (own tests): `npm ci`, `npm run build`,
  `npm run lint --workspaces` (0 warnings), `cli writes.test.ts` 153 passed, `mcp writes.test.ts reads.test.ts` 185 passed; whole `test:run --workspaces` cli 291, client 229, mcp 345 passed;
  `pack:release -- --version 0.0.0 --out /tmp/rel-037-t1` verified. **Unverified:** nothing was run against a server — the stub `fetch` checks every exchange against `openapi.yaml`,
  not a deployed API; the `frontend/` suite was not run (D27). The packages **did compile** against the new contract before T1 (the Status line said they would not); T1 changed no
  line to make them compile.

### FE1 — the board: headings, release groups, card face, moves

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec S1–S3 and J1, J2: the In progress heading, one group per open release and **No
release**, the new card face, drag, keyboard and **Move to** onto groups, the stack dialog, the notice
when a card goes to its own stack's group. The frontend builds.
**Depends on:** T1 (chain), C1, B4.
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k; spec `## Experience` 8k; `ProjectBoardView.tsx` and its
test ~30k, `BoardCardFace`, `MoveToMenu`, `cardMove`, `laneRows` ~18k; new dialog and tests 10k; read-back
18k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/board)`,
then `--coverage` over the changed board files.

- The build also needs the mechanical fixes outside the board: `AwaitingYou.tsx` reads `blocked`,
  `WorkflowSettingsPage.tsx` drops the blocking switch.
- RTL journey tests for J1 and J2.
- **Not in FE1:** the block dialog's new behaviour, issue page, settings badges (FE2).
- **As built (2026-12-21):** **Contract-driven shape.** `ServerColumn` (`features/board/cardMove.ts`) lost `done` and gained `release` (the column claims a `DONE`-role status:
  draws the groups), `intoRelease` (its default status is the `DONE` role: the drop that takes a `stackId`) and `inProgress` (default status kind `IN_PROGRESS`); `inProgressRuns(columns)`
  finds the adjacent runs of two or more, which the **In progress** heading (`ProjectBoard.InProgress`, a row above the column headers in the one grid) spans. New pure
  `planMove(card, drop, columns, openReleases)` → `NONE | REFUSED | ASK | MOVE{stackId?, notice?}` wraps `resolveColumnMove`: a card **with a stack sends no `stackId`** (OQ1) and a drop on
  another group carries the toast sentence `<key> belongs to <stack>, so it went to <stack> <version>.`; an unstacked card dropped on a stack's group sends that stack; dropped on the
  column or on No release it is `ASK` when `openReleases.length > 1` (several active stacks), else a plain move (the server takes the one stack, or finishes it with none). `releaseGroupsOf`
  (`laneRows.ts`) divides the release column: one group per `openReleases` entry in served order (empty ones kept), then **No release** only when it holds a card; a card is in its stack's
  group only when `releaseState === 'IN'`. **Screens.** `Swimlane.tsx` (not in the prompt's file list, but it owns the cells): the release column is one `ReleaseCell` per lane spanning every
  row, with one droppable `GroupBox` per group (`ProjectBoard.Group.<stackId>` / `.none`; `ProjectBoard.Lane.<lane>.Group.<id>` when the board has swimlanes, so two lanes never share an
  id); `DoneStrip`, `doneOpen` and the header's Show/Hide toggle are gone (D29). Group droppable ids are `<cell id>@<stackId|none>` (`@`, because the catch-all lane's cell id already holds a
  second `|`); `dropOf` parses them and `groupFirst` ranks a group ahead of the cell around it. `BoardCardFace` drops estimate, "not in %", the linked-cases row, result bar, Run linked cases,
  "also on", "Blocked from" and gains the epic title, the stack chip (`stackChip`, from `useStacks(projectId)` having two or more active stacks and the card not in its own group, OQ16), `→ <version>`
  while `releaseState === 'TARGETING'`, and the Blocked mark (`ProjectBoard.Card.<key>.Blocked`: the word, the reason cut to one line by CSS, whole in `title` and in the text). `MoveToMenu` lists one
  `In release — <stack> <version>` entry per open release (`.To.<column>.<stack>`), a `.None` entry for an unstacked card with several stacks, and the plain column entry when there is no stack.
  `PickStackDialog.tsx` (new: `PickStack.Dialog`, `PickStack.ConfirmButton`, `.CancelButton`, `.Option.<stack>`, `.Option.Without`): native radios, nothing preselected, **Put in release** disabled
  until a choice; *Done without a release* sends the move with no `stackId`. `useMoveCard` takes an optional `stackId` and also invalidates `keys.releaseRoot`. `types.ts` exports `BoardOpenRelease`,
  `IssueStatusRole`. **Mechanical fixes outside the board:** `AwaitingYou.tsx` reads `blocked`; `WorkflowSettingsPage.tsx` loses the blocking radio and carries each status's `role` back in the
  PUT (a new row has none). **Stale tests, each named (OQ17):** `ProjectBoardView.test.tsx` — "marks a card that is out of the percentage" (now asserts "not in %" is gone), "carries B3's whole face"
  (the estimate is now asserted absent; "draws none of the four things" stayed and passes), the whole "a claimed Done column (021 D-l, 023 D12)" describe (2 tests, replaced by "the release column", 17
  tests), the "Blocked (021 §2.7)" describe (3 tests: "from <status>", Unblock, comment-then-transition; replaced by one test for the mark), "chips a board that also claims this card's status" (deleted with
  the chip), the `BLOCKED` fixture and every status literal (`blocking` → `role`), and `renderView` answers `/stacks`; `BoardCardFace.test.tsx` — "The linked-cases line" (4 tests) and "The three
  linked-case zeroes and the edge bar" (4 tests) replaced by "What the face shows" and "The Blocked mark"; `MoveToMenu.test.tsx` (the `onMove` argument is a drop, + 5 release-entry tests);
  `cardMove.test.ts` (`done` → the three flags, `blockedFromStatus`, + `serverColumnsOf` flags, `inProgressRuns`, `planMove`); `laneRows.test.ts` (+ `releaseGroupsOf`); `WorkTablePage.test.tsx` — the
  board picker's two tests (PM/Dev names → **Board** then **Refinement**, in the order served; its mock answers `/stacks` instead of the coverage read the board no longer makes); `BoardPage.test.tsx`,
  `ProjectOverviewPage.test.tsx` (status literals); `MyWorkPage.test.tsx:694,701` (`blockedFromStatus` → `blocked`, so the blocked tile still counts); `WorkflowSettingsPage.test.tsx:207` ("marks one
  status blocking…" → "sends every status its stored role back, and no blocking switch is drawn"). TP rows covered: TP-001, TP-002 (J1, J2 as RTL journeys over the board's own `onDragEnd` and menu),
  TP-014 (heading), TP-015 (picker order), TP-048/TP-049/TP-050 (groups, readiness on grooming boards only, failed read keeps the controls — existing test), TP-066–TP-071, TP-141–TP-144, TP-154.
  **Gate (2026-12-21):** `npm ci`, `npm run build` (`tsc -b` + vite) clean, `npm run lint` 0 warnings, `npx vitest run src/features/board` 259 passed in 12 files, the whole `npm run test:run` 3628 passed in
  248 files; `packages/client` `citedFiles` and `tierClaims` pass; branch coverage over the changed board files and `projectBoards.ts` 89.1% (`ProjectBoardView` 87.4, `Swimlane` 84.3, `BoardCardFace` 91.7,
  `MoveToMenu` 96.2, `cardMove` 96.3, `laneRows` 89.3, `PickStackDialog` 75 before the Escape test, which closed its last branch). **Built but unverified:** nothing was looked at in a browser and nothing ran
  against a server. A pointer drag onto a group was proved only by calling the board's own `onDragEnd` with the droppable ids the screen registered (D4), and the collision ranking by calling `groupFirst`
  with two overlapping rects; whether `pointerWithin` over a group inside a cell, the keyboard drag into the release column, the header grid with the heading row, and a lane with two stacks' groups draw
  and behave as meant is G1's walk.

### FE2 — Blocked, the issue page, new issue, workflow settings

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec S4–S6 and J3, J4: block and unblock from the card and the issue page, the Blocked
filter and My work tile, **+** creating in its column, role badges and the disabled remove.
**Depends on:** FE1.
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k; spec `## Experience` 6k; `BlockDialog`,
`IssueDetailPage`, `TransitionMenu`, `IssueNewPage`, `WorkflowSettingsPage` ~40k; changes and tests 14k;
read-back 14k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/board src/features/tracker src/features/settings)`,
then `--coverage` over the changed files.

- The blocked filter lives in the URL (`useSearchParams`), like the other filters.
- RTL journey tests for J3 and J4.
- **Not in FE2:** the release pages (036), the cut button (F8).
- **As built (2026-12-21):** **S4 block.** `BlockDialog` (`features/board/BlockDialog.tsx`) is rewritten: props `issueKey`, `currentReason?`, `onClose`; `BlockDialog.ReasonInput` (a textarea), `.ConfirmButton`,
  `.CancelButton`, `.Hint`, `.Refused`; empty or over `BLOCK_REASON_LIMIT` (500) disables **Block**, says why in `.Hint` and sends nothing; **Block** is `useBlockIssue` → `POST /issues/{key}/block {reason}`, no
  comment, no transition; a refusal is `describeError`'s, in the dialog. `useBlockIssue` / `useUnblockIssue` are in `api/queries/issues.ts` (`settleBlock` sets the issue and sweeps `issueRoot`, `issuesRoot`, `workItemRoot`,
  `boardCardsRoot`, `backlogRoot`). **Board:** `MoveToMenu` gained `onBlock` / `onUnblock` and one entry under a separator — **Unblock** when `card.blocked`, else **Block…**, none in a `DONE`-kind status or without a
  handler (`Card.Move.Block`, `.Unblock`); the board reaches them through `BlockActionsContext` (`features/board/blockActions.ts`, D34), provided by `ProjectBoardView`, which owns the one dialog (`blocking` state)
  and the unblock write (a failure lands in `ProjectBoard.RejectedMove`). **S5:** `tracker/BlockedBanner` (`Issue.Blocked`, `.Reason`, `.Meta`, `.Unblock`, `.Refused`) above the grid of `IssueDetailPage`; `TransitionMenu`
  has a **Block…** button (`Issue.Transitions.Block`), also on a blocked issue (the dialog then starts from the reason and replaces it), absent on an epic and on a `DONE`-kind issue. **Filter:** `blocked` is on
  `BoardFilters` and `IssueFilters` (not the backlog: `BacklogFilters extends Omit<BoardFilters, 'blocked'>`, because `contractParameters.test.ts` reads the type); `useWorkFilter` reads `?blocked=true` (only `true`);
  both chip hooks draw a **Blocked** chip that removes it; the board's and the table's strips have a **Blocked** `Chip` (`ProjectBoard.Filter.Blocked`, `WorkTable.Filter.Blocked`, `aria-pressed`). **My work's Blocked
  tile** already counted `card.blocked !== null` (FE1): unchanged, TP-123 is the existing `MyWorkPage.test.tsx` case. **+ on a column (AC3, TP-031):** `ColumnHeader`'s `door` prop is now `create`, set on every column
  that is not `release` or `intoRelease` (OQ15: In release offers none), linking `/projects/:p/work/new?statusId=<defaultStatusId>`; `IssueNewPage` reads `?statusId=`, accepts it only when it is one of the project's
  statuses and not `DONE`-kind, shows `IssueNew.StartStatus` ("Starts in New") and sends `statusId` on the quick add and the full form. **S6:** `lib/labels.ts::issueStatusRoleLabels`
  (`TO_DO` New work, `WORKING` Working, `IN_REVIEW` Review, `DONE` In release); `WorkflowSettings.Row.Role` badge, and **Remove** disabled for any status with a role, its `title` naming the role and saying it cannot be
  removed. **TP-095:** `useIncludeInRelease` / `useExcludeFromRelease` already swept `keys.boardCardsRoot` (`settleMembership`); FE2 adds the test that pins it. **Stale tests (OQ17), each named:**
  `ProjectBoardView.test.tsx` — the three cases of `describe('the door + (023 D10)')` (a `+` on the first-status column only, on the first-status column when drawn second, absent when no column claims it) are replaced by
  `describe('the + on a column (037, …)')`: the `href` carries `?statusId=`, In release has none, a caller without `issue:write` gets a disabled one. No other test of a file I changed was stale. **New tests:**
  `BlockDialog.test.tsx` (TP-121, 6), `MoveToMenu.test.tsx` (+5), `ProjectBoardView.test.tsx` (+9: J3, the Blocked filter TP-051, the `+`), `IssueDetailPage.test.tsx` (+5: TP-122), `IssueNewPage.test.tsx` (+6: J4's
  form half, TP-004), `WorkflowSettingsPage.test.tsx` (+5: TP-153), `useWorkFilter.test.tsx` (+5: TP-051), `WorkTablePage.test.tsx` (+1), `IssueStackRelease.test.tsx` (+2: TP-095). **J4's drag half** (New → Refining →
  Ready) is FE1's `planMove` and drop tests; FE2 proves the `+` → form → `POST /issues` half, and no single test chains the two (G1 walks it). **Proof:** `cd frontend && npm run build && npm run lint` clean;
  `npx vitest run src/features/board src/features/tracker src/features/settings` → 37 files, 613 tests green; the whole frontend suite → 249 files, 3674 tests green; branch coverage over the changed files 81.7%
  (`ProjectBoardView.tsx` 86%, `MoveToMenu.tsx` 95%, `BlockDialog.tsx` 85%, `BlockedBanner.tsx` 82%, `TransitionMenu.tsx` 83%, `useWorkFilter.ts` 88%, `IssueNewPage.tsx` 75%, `WorkflowSettingsPage.tsx` 69%
  — the last two are mostly code FE2 did not write). **Built but unverified:** nothing was looked at in a browser or run against a server — the **Blocked** chip's layout in the filter popover, the `+` on every column, the banner
  and the Block… button in the issue's side panel, and the disabled Remove's `title` (a disabled button gets no hover, so the reason is on the attribute and in the badge beside it, not a visible caption) are G1's walk.

### G1 — the whole set, once, under the lock

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Locally green: the .NET build with warnings as errors and every test project; frontend
build, lint and Vitest; packages build, lint, tests and release pack. ≥ 80% branch coverage over the
plan's changed files per stack. The telemetry smoke finds the move and block spans. TD1's Definition of
Done checked line by line. J1–J4 walked on the local stack, or listed as unverified in `Status:`.
**Depends on:** FE2, TD2.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k, `engineering:verify` 8k; plan §4, D2–D5 4k; TD1's
Definition of Done 3k; gate output and fix loop (12k + 2k × 11) 34k; fixes ~25k; churn ×1.2.
**Gate (the last runnable task: the whole set once more across the plan, in run order):**

```bash
cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary" \
  -filefilters:"$(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/037-three-column-board.md)" HEAD -- src | sed 's#.*/#+*#' | paste -sd';' -)"
cd ..
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel037)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/037-three-column-board.md)" HEAD -- 'src/**/*.ts' 'src/**/*.tsx' | grep -v test | sed 's#^#--coverage.include=#'))
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke:
the local stack up, the acceptance tests once more with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`,
then `deploy/local/smoke.sh`. Fix loop: reproduce each failure with the narrowest filter, fix it there,
rerun only what failed, then the whole set once to close. A Q1 test you believe wrong stays red as a
dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, J1–J4 as a
  Manager and as a Member.
- **Not in G1:** feature work, documentation (DOC1).
- **As built (2026-12-21):** **Gate, in the plan's order.** `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format Tcms.slnx --verify-no-changes` clean; the 23 projects of `tests/*/`, one `dotnet test` each, **9,920 tests, 0 failed, 0 skipped**
  (`Tcms.IntegrationTests` 4,783 in 4 m 26 s, `Tracker.UnitTests` 841, `Repository.UnitTests` 672, `Execution.UnitTests` 539, `Identity.UnitTests` 383, `Reporting.UnitTests` 316, `Server.UnitTests` 293, `Auth.UnitTests` 292,
  `Documentation.UnitTests` 267, `Integration.UnitTests` 209, `Architecture` 153, `Http` 153, …, `Work` 26). Packages: `npm ci`, build, `lint --workspaces` 0 warnings, `test:run --workspaces` cli 291 + client 229 + mcp 345,
  `pack:release -- --version 0.0.0 --out /tmp/rel037` "verified" for both tarballs. Frontend: `npm ci`, `npm run build`, `npm run lint` 0 warnings, `npm run test:run` **3,677 tests in 250 files** (the 3,674 in 249 plus D38's three), run
  twice (before and after D38). **Branch coverage over the plan's changed files** (base `af3bb6cc`, D39): backend **89.3% (927 of 1,037)** over the 62 changed files (89.1%, 903 of 1,013, without the scaffolded `Persistence/`); frontend
  **84.8% (901 of 1,063)** over the 24 changed files (`WorkflowSettingsPage` 68.7% and `IssueNewPage` 74.7% are the two below 80, mostly code FE2 did not write; `boardCollision.ts` has three tests of its own); packages: the **added lines** of
  `cli/{reads,writes}.ts` and `mcp/{reads,writes}.ts` 96.0% (48 of 50 branches; whole-file figures are 48–93% because the files are 3,000 lines of earlier plans), `client/core/boardMove.ts` 100% (19 of 19), measured with the frontend's
  `@vitest/coverage-v8` (same 4.1.12) symlinked into `packages/node_modules` for the run and removed. **Telemetry smoke:** the local telemetry stack was already up; `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests
  --filter "FullyQualifiedName~.Acceptance.Board."` 171 passed, then `SMOKE_SPANS="tracker.board.move tracker.issue.transition tracker.issue.block" deploy/local/smoke.sh span:tracker.issue.block tcms.tracker.issues.blocked` →
  PASS for the three spans (`tracker.issue.block` trace `6b06adf5…`, `tracker.board.move` and `tracker.issue.transition` trace `4ea597d8…`), 5 Loki lines for the block trace, `tcms_tracker_issues_blocked_total = 11`, `smoke: OK` (TP-157).
  **What failed and was fixed:** only the two Q1 tests (D37) and the keyboard drag (D38). Nothing moved between runs. **Walk** (TP-005–TP-007): the root stack's ports were held by another session's `tcms036` stack, so the walk ran as a second stack on the
  lane-b ports (project `tcms037`, backend 9080, SPA 6173; docker's address pools were exhausted, so its network took the subnet `10.250.37.0/24` from an override file outside the repo), seeded with `seed-demo-data`, plus two stacks (Main, Mobile)
  and ten staged issues on `WEB`; all of it torn down afterwards (the 036 and telemetry containers were not touched). In Chromium through Playwright, which has no drag tool: drags and key presses were **dispatched `PointerEvent`s and `KeyboardEvent`s**
  that `@dnd-kit` accepts (real pointer geometry, real droppable rects), not a hand. **J1** as Manager: pointer drag of a stacked card onto the *other* stack's group → "WEB-7 belongs to Main, so it went to Main 1.0.0." and the card is in that group;
  **Move to → In release — No release** on a stackless card with two stacks → **Pick a release stack** (nothing preselected, **Put in release** disabled until a choice) → Mobile 2.0.0 → the card is in the Mobile group; keyboard (after D38) To do → Working, and To do → the
  Main group (an unstacked card takes that stack). **J2** as Member: pointer drop on the empty part of the release column → the dialog → **Done without a release** → the card sits in **No release**. **J3** as Manager: card menu **Block…** → reason → **Block**, the
  mark with the reason on the card (`ProjectBoard.Card.WEB-10.Blocked`), the menu then offers **Unblock**; the issue page's banner (reason, who, when, **Unblock**) and **Block…** (opens on the current reason); `?blocked=true` on the board (two cards, the **Blocked** chip
  in the filter popover pressed, the strip chip's × clears the URL) and the table (two rows); My work's Blocked tile once the card was assigned to the Manager; as Member **Unblock** from the card menu cleared the mark. **J4** as Manager: **+** on **New** (Refinement board) →
  `/work/new?statusId=…`, "Starts in New, the column you pressed + on.", quick add → a Story `WEB-11` in New, then pointer drags New → Refining → Ready (status read back from the API: To do). The `+` is on every column of both boards except In release (and
  the column renamed **Shipped**: found by the role, not the name). **TP-007** as Manager: Settings → Workflow shows the role badges (New work, Working, Review, In release) and **Remove** disabled on those four rows; renaming `Done` to `Shipped` and **Save workflow** worked
  and the board's release column stayed a release column with its groups; the column rename, the WIP limit (`Working` 3 / 2, drawn as a breach) and the epic swimlane were set through `PATCH /boards/{id}`, not the Boards settings screen, and the groups still showed inside the lane.
  **Disabled Remove's reason is not readable:** its `title` is set, but the button has `pointer-events: none` (the kit's `disabled:pointer-events-none`), so no hover tooltip is ever shown; only assistive technology and the role badge beside it say anything (FE2's As built said so;
  not changed). **TD1's Definition of Done, line by line:** AC1–AC15 and J1–J4 each have a passing row — ticked; every P1 row executed — 90 of 97 are cited by id in a passing test, TP-123, TP-141–TP-144, TP-154 and TP-156 are covered by tests named for their AC and not
  cited by `TP-` id (FE1's and FE2's As built name them; unticked as a citation gap, not a missing test); no Q1 test red — ticked (D37); `BoardUpgradeTests` on a database with each old status in two companies — ticked (10 tests, in the 4,783); G1's gate green — ticked; branch coverage ≥ 80% in each stack
  — ticked; TP-157's spans found — ticked; TP-005–TP-007 walked — ticked with the gaps below; no earlier test asserts the old seed — `grep -rnE "Ready to deploy|Ready to develop|In flight|blockedFromStatus|blocking"` over `backend/tests`, `frontend/src` and `packages/*/src` still finds 77 lines: `BoardUpgradeTests`
  (old status names on purpose), `In flight` as a Manager-built coarse column in fixtures and CLI/MCP tests, `blocking` as English ("a blocking modal") or as the `BlockDialog` open state, struck-through notes, `pg_blocking_pids`, and **`frontend/src/features/help/sections.tsx:525`, in-app guide copy that still describes Ready to deploy and the PM board — stale, for DOC1**
  — ticked except that line; the three skipped `WorkflowEndpointTests` are deleted (B2) — ticked; every Q1 test cites its `AC<k>` and `TP-` id — ticked (134 methods, scripted check); 0 open blocker or major — ticked; minors: the unreadable Remove reason, the seven uncited rows, the stale guide paragraph; every §12 question answered or accepted by the owner
  — **not ticked**: DOC1's delivery note carries them. **Unverified, so, in Status:** a human hand on the pointer and the keyboard (events were dispatched, D38 says what that found); **J4 and J3's issue-page half as a Member** (J3's menu and J2's drop were walked as a Member; the issue page, the filter and J4 as the Manager only); the Boards settings screen itself; a single active stack
  (the server tags an unstacked card with it, or the dialog is skipped) and a project with no stack; a narrow viewport; V22 on a copy of a deployed database (D19). **Seen, not 037's, not touched:** with a direct load the header's project switcher names **Legacy Portal** on `/issues/WEB-10` and on **My work**; a new issue's page logs a 404 from
  `/time/rollup/issues/WEB-11` and a client error report for it; `BacklogView` and the composite `BoardPage` still use `pointerWithin` (D38). **Files:** `backend/tests/Tcms.IntegrationTests/Acceptance/Board/ColumnConfigTests.cs`, `BoardListingTests.cs`; `frontend/src/features/board/boardCollision.ts`, `boardCollision.test.ts` (new), `ProjectBoardView.tsx`.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the work-area guide in `docs/business-model/` describe the two
boards, the six statuses, the release effect, Blocked and the CLI and MCP commands;
`docs/deliveries/037-three-column-board.md` states what people can do now, what works differently and
which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~100k. Floor 25k; skills `product:doc-business-model`, `product:business-documentation` 16k;
`INDEX.md` and the work guide ~10k; `docs/features.md` board sections ~8k; the code at HEAD ~14k; edits
and note 8k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- The glossary rows of 2026-12-20's F4 section gain their "Called in code".
- This task deletes the last prompt block, so it files the plan (Close-out step 8).
- **As built (2026-12-21):** **Mode:** DOC1 of plan 037, AREA for the new guide and REFRESH for `work.md`, `glossary.md`, `features.md` (no earlier guide held a boards statement; the reconcile verdicts are all *New*, plus the *Gone* of `features.md`'s *Three boards over one workflow*, which is struck through and replaced). **Written:** `docs/business-model/areas/boards.md` (new, AREA-011, inside the 2,500-word limit by the lint, 7 open questions, screenshots pending, D40); `areas/work.md` (scope line, See also, stamp); `glossary.md` (the five F4 rows: *Building board*, *Refinement board*, *In release*, *Blocked*, *Status role*, each with its code name and `file:line`, `#observed`; "Not built yet" struck through); `docs/features.md` (*Two boards over six statuses*, the command-line count 103 → 105, `issue block` / `issue unblock`, the MCP `block` and `unblock` actions and `move-card`'s `stack`, and the *Not built* line of *Stacks and releases*); `INDEX.md`, `system-overview.md`, `active-context.md`; `docs/deliveries/037-three-column-board.md`; `docs/agent-context/documenter.md`. **Lint:** `doc-lint.py --dir docs/business-model` 0 errors (7 warnings: six `screenshots-pending` and the earlier `DevOps` one in stacks-setup), `--dir docs/deliveries` 0 errors (two earlier `DevOps` warnings in the 036 note). **Not delivered (delivery note):** AC7's notice reaches the web app only (the command line, an assistant and a script are refused a different stack), AC8's "says so" reaches the command line and the assistant only, AC9's cut-release rules cannot be seen because nothing can cut a release. **The stale in-app guide:** `frontend/src/features/help/sections.tsx:515`–`525` (four paragraphs: the three boards, the Blocked column, Done as the PM board's, and, below them, readiness signals and linked cases on the card face) and the comment at `packages/cli/src/reads.ts:1131` are stale. Neither was corrected: the documenter writes no source, and the gate's lint reads guides and delivery notes only. The delivery note says the in-app guide is out of date. **§12:** the Definition of Done line "every §12 question answered or accepted by the owner" is **not ticked**: all 22 assumptions still wait; the delivery note says so under *Not verified*, and the seven that need a business answer are in the guide's open questions. **Not verified by DOC1:** no screenshot (the lab runs `master`), no running product; five statements spot-checked against the code (the 14-day window `BoardListing.cs:17`, the one-active-stack rule `ReleaseMembership.cs:37`, the block refusals `IssueBlockService.cs:36`–`:47`, Add to release / Exclude `IssueWriteService.cs:325`–`:343`, finishing clears the mark `Issue.Behaviour.cs:140`). **Defects for `code-auditor`:** none found; the disabled **Remove**'s unreadable reason (G1) is the guide's Q7.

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

Run them in order, one session each; each block is complete on its own. Nothing runs beside anything
(D12). Every gate runs locally (plan §4). No task starts before plan 036 has landed. No prompt may push
or deploy.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | — | ~110k (landed) |
| B1 | `be` | `be-dotnet` | C1 | — | ~140k (landed) |
| TD1 | `qa` | `qa-test-planner` | B1 | — | ~80k (landed) |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | — | ~80k (landed) |
| Q1 | `qa` | `qa-api-dotnet` | TD2 | — | ~150k (landed) |
| B2 | `be` | `be-dotnet` | Q1 | — | ~150k (landed) |
| B3 | `be` | `be-dotnet` | B2 | — | ~150k (landed) |
| B4 | `be` | `be-dotnet` | B3 | — | ~130k (landed) |
| T1 | `ts` | `tooling-engineer` | B4 | — | ~140k |
| FE1 | `fe` | `fe-react` | T1 | — | ~150k (landed) |
| FE2 | `fe` | `fe-react` | FE1 | — | ~140k (landed) |
| G1 | `fe` | `fe-react` | FE2 | — | ~150k (landed) |
| DOC1 | `docs` | `documenter` | G1 | — | ~100k (landed) |

All prompts have landed (their prompts are deleted).
