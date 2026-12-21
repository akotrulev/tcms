# Test Plan — The three-column board (037)

**Covers:** `docs/specs/2026-12-20-three-column-board-design.md` AC1–AC15 and journeys J1–J4
**Plan version:** 1 · 2026-12-20 (task TD1 of `docs/plans/037-three-column-board.md`)

## 1. Overview & references

A project gets two boards: **Board** (To do, Working, In review, In release; In progress is a heading over
the middle two) and **Refinement** (New, Refining, Ready). Six statuses replace eleven. Blocked becomes a
mark on a card, not a status. A status can hold a role, and the one status mover keeps the release in step:
entering the `DONE`-role status puts the issue in its stack's open release, leaving it takes it out. The
headline risk is a card and a release that disagree without anyone noticing: a card In release whose issue is
in no release, an issue counted twice, a card dropped on the wrong stack's group, a Done issue silently
retagged, or a release that is frozen (cut) and still changes. The second risk is the upgrade: eleven
statuses and three boards are rewritten on instances that hold data, under forced row-level security, where
a statement outside the per-company loop touches nothing and reports success.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC15, journeys J1–J4, screens S1–S6, endpoint map, error table, release-effect table, migrations | the spec above | documented |
| Rules, refusals, board listing, new-issue rule, D3–D15 | plan 037 §2, Decisions | documented |
| The contract as C1 and B1 left it (`toColumnId`, `stackId`, `openReleases`, `IssueBlock`, `role`, `kind`) | `docs/specs/openapi.yaml`, plan D13 | documented |
| What exists today: harness, seeds, stubs, the old-seed tests that will break | code at `60c4ad44`, cited in §7 | #observed |
| Defaults where the spec is silent, or the spec and the contract differ | §12 | #assumption |

No `docs/business-model/` area covers tracker issues, boards or releases, so cross-feature rows come from the
spec and the code. The spec's `## Testing` says "unit tests cover the mover's release effect and the board's
card selection"; the plan binds those to B3 (`ReleaseEffectTests`) and B4 (`Tcms.Tracker.UnitTests/Boards/`),
recorded here as TP-094 and TP-047.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/037-three-column-board-307f98`, planned against `60c4ad44` (C1 and B1 landed). G1 records the commit it ran | detected: `git log` |
| Contract | `docs/specs/openapi.yaml`, `info.version` `0.1.0-mock`, as C1 left it (plan D13 lists where it differs from the spec) | detected: `docs/specs/openapi.yaml` |
| Database schema | V21 (`V21__board_marks.sql`: columns and constraints only; V22 is B2's) | detected: `backend/db/migrations/` |
| Spec | 2026-12-20 | stated |
| Operations answering `501` today | block, unblock, and `stackId`, `statusId`, `blocked` where given | detected: plan B1 As built, D9 |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Database | `postgres:17` | detected: `Harness/PostgresFixture.cs`. RLS, `ltree`, the partial unique index on `role` and the CHECK pairs have no in-memory substitute |
| Component tests | jsdom `^28.1.0` | detected: `frontend/package.json:71` |
| Manual walk | one current desktop Chrome, local stack (`docker compose up --build`, `seed-demo-data`) | #assumption; the supported-browser matrix is `[TBD — product owner]` (OQ18) |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md`, "Run the gates locally" |

Mobile, other locales and screen sizes are not in the matrix: the plan changes no layout system.

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 | detected: `backend/global.json` (fingerprint `d0f5d4db736c`) |
| NUnit · RestSharp · Testcontainers.PostgreSql · Mvc.Testing · TimeProvider.Testing | 4.6.1 · 114.1.0 · 4.17.0 · 10.0.16 · 11.1.0 | detected: `backend/Directory.Packages.props` (fingerprint `70bbcec95f01`) |
| Node | v22.23.4 on the planning machine | detected: `node -v` |
| Vitest · RTL · coverage-v8 | ^4.1.11 · ^16.3.2 · ^4.1.11 | detected: `frontend/package.json:64,70,76`, `packages/package.json:22` |
| coverlet.collector · ReportGenerator | 10.1.1 · global tool in `backend/.config/dotnet-tools.json` | detected: `backend/Directory.Packages.props:50` |

## 3. Scope

**In scope**

| Item | Basis ref | Why it matters |
|---|---|---|
| Two seeded boards, six statuses with roles, 30 moves, type flags | AC1 | the starting point of every new project |
| The In progress heading, the board picker order | AC1 | what a person sees first |
| Upgrade of existing projects: every old status, Blocked included | AC2 | issues must survive a rewrite of their statuses |
| Start status by type; create in a column; nothing created as done | AC3 | refinement starts where rough work belongs |
| Board kind decides the levels listed | AC4 | no epics on the building board |
| Moving a card by drag, keyboard and **Move to** | AC5, J1 | the daily act |
| In release puts the issue in the stack's open release and out again | AC6 | the one invariant the feature adds |
| A group per active stack's open release; stack on a drop; the notice | AC7, J1 | a drop never retags |
| No stack: one stack, several, none; the dialog; assistants | AC8, J2 | nothing guessed for an assistant |
| The Done window, cut and closed releases, a cut release stays | AC9 | what the board shows and hides |
| Include and exclude move the card | AC10 | one mover, two entry points |
| Review-to-close on every path | AC11 | a gate that one path skips is no gate |
| Block, unblock, clear on Done, history, filters, My work tile | AC12, J3 | Blocked is a new write |
| Assistants: move, name a stack, block, unblock, CLI and MCP | AC13 | the assistant's path |
| The card face | AC14 | what every person reads all day |
| Renaming, adding, removing columns; role statuses; WIP limits | AC15 | Manager configuration must not break automation |
| Refinement board and the story's trip to To do | AC3, AC4, AC5, J4 | the second board |
| Isolation (another company), 401, 403 and 404 on the new operations | spec `## API surface` | the new write operations |
| Outbox event, `issue_fact`, history, spans | spec `## Components`, plan §4 | the record of who did what |

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Browser e2e suite | none exists (searched `playwright.config.*`, `e2e/`; plan D4) | the repository gets one |
| A pull request moving a card | F5 | F5 lands |
| The cut button and the cut and close transitions | F8; cut and closed rows are seeded past the API (`Seed.CutReleaseRowAsync`, `Harness/Seed.Stack.cs:37`) | F8 lands |
| The dependency mark | F9 | F9 lands |
| Proposals on the refinement board | F13 | F13 lands |
| Performance and load | no number is stated | one is |
| A separate security pass (`qa-security`) | no task runs it; authorization, isolation and credential rows (TP-065, TP-117, TP-118, TP-124, TP-129, TP-130, TP-155) are the cover | the owner asks |
| Accessibility audit | no criterion names it; keyboard parity and the text of the Blocked mark are functional rows (TP-066, TP-067, TP-144) | a criterion does |
| An editor for issue types | the spec adds none; the flag is seeded (spec, Engineering calls) | one is added |

**Deferred** (open questions in §12; each row is planned on a stated assumption and the assumption is the only thing it asserts)

| Item | Reason | Target |
|---|---|---|
| What an API or assistant move says when no stack is named and several exist | `CardMoveResult` has no notice field (OQ2) | owner |
| Upgrade of a Manager's own statuses, by kind (OQ3, OQ4) | the spec says "any other status by kind" without the table | owner |
| `stackId` that is unknown, foreign or sent to a column that is not In release (OQ8, OQ9) | the spec names only two refusals | B4 |
| Reason of spaces only; `by` for an assistant; a CI key blocking (OQ6, OQ11) | the spec gives 1–500 characters and `by` as "who marked it" | B3 |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation |
|---|---|---|---|
| R-01 | A card and its release disagree: In release with no membership, membership with a card in Working, an issue included twice, two paths with two answers | M × H | TP-072–TP-093, TP-094, TP-095, TP-115 |
| R-02 | The upgrade loses or misplaces issues: a statement outside the per-company loop does nothing and reports success; Blocked work is not marked; Done work gains a release | M × H | TP-016–TP-024 |
| R-03 | A frozen release changes: a move out of Done from a cut or closed release clears the stamp, or an include re-enters it | M × H | TP-076, TP-077, TP-090 |
| R-04 | A drop retags an issue or lands it in the wrong group; a guess for an assistant | M × H | TP-059–TP-064, TP-068, TP-080, TP-126 |
| R-05 | The close guard is skipped on one path (board, transition, include, assistant) | M × H | TP-096–TP-105 |
| R-06 | Blocked is wrong: lost on a move, kept on Done, replaced silently, set on finished work, or a reason of 501 characters stored | M × M | TP-106–TP-119 |
| R-07 | A Manager rename or removal breaks automation or the In release groups; a role status removed | M × H | TP-145–TP-149, TP-154 |
| R-08 | The board lists the wrong things: an epic on the building board, a Done card forever, a cut release's issues, a card on a board whose kind should not list it | M × M | TP-033–TP-047, TP-054 |
| R-09 | Old tests assert the old seed and go red or, worse, pass for the wrong reason; a deleted behaviour stays covered by a skipped test | H × M | §7 "Stale on arrival", OQ17, D10 |
| R-10 | The screens drift from the server: a dialog opened for a card that has a stack, a toast that names the wrong group, a drag with no keyboard equivalent, a removed field still drawn | M × M | TP-014, TP-048–TP-051, TP-066–TP-071, TP-141–TP-144, TP-153 |
| R-11 | An assistant or CLI moves a card under rules its owner does not have | L × H | TP-124–TP-140 |
| R-12 | The spec and the contract disagree where a test needs a literal (the move body's field, the message for "done without a release") | certain × M | §12; OQ2, OQ19 |

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API acceptance | every API-observable criterion, permissions, isolation, concurrency, the listing | yes, written before the behaviour (red until B2–B4) | `qa-api-dotnet` (Q1) |
| Upgrade (migration) | AC2: `ScratchDatabase.MigrateTo(21)`, seed, `MigrateToLatest`, assert | yes | `be-dotnet` (B2) |
| Backend unit | the release effect as a decision table; board card selection; seeder | yes | `be-dotnet` (B2, B3, B4) |
| Component and journey (RTL) | S1–S6, the dialogs, the card face, J1–J4 | yes | `fe-react` (FE1, FE2) |
| Package tests | CLI and MCP verbs under contract conformance | yes | `tooling-engineer` (T1) |
| Manual walk | real pointer drag onto a group, the screens against the real server, J1–J4 as Manager and as Member | no | `fe-react` (G1) |
| Telemetry smoke | spans of the move, the transition and block | yes | `fe-react` (G1) |
| Case design | steps for every row | document | `qa-test-case-designer` (TD2) |

The weight is on API acceptance: the risks are an invariant (card and release agree), forced RLS and four
permissions on real rows, and a close guard that every path must honour, none of which a component test can
show. A journey is automated at component level only (D4), so the walk is the one check that the screens and
the server agree, and the only proof of a pointer drag onto a release group.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit + Testcontainers Postgres 17: `TcmsAppFactory`, `ApiClient`, `ApiTest`, `Seed` | `backend/tests/Tcms.IntegrationTests/Acceptance/Board/` (new folder, plan D3) | detected: `backend/tests/Tcms.IntegrationTests/Harness/` |
| Upgrade | NUnit over `ScratchDatabase` (`MigrateTo`, `MigrateToLatest`) | `backend/tests/Tcms.IntegrationTests/Tracker/BoardUpgradeTests.cs` (new, B2) | detected: `Harness/ScratchDatabase.cs:20`, `:34` |
| Schema | NUnit over `ScratchDatabase` or the shared database | `backend/tests/Tcms.IntegrationTests/Schema/` | detected folder; the file for TP-012 is new (OQ17) |
| Backend unit | NUnit | `backend/tests/Tcms.Tracker.UnitTests/Workflow/ReleaseEffectTests.cs` (new), `…/Boards/` (new), `Tcms.Server.UnitTests/Seeding/DemoBoardSeederTests.cs` | detected projects; two files new |
| Component and journey | Vitest + RTL over `fetch` doubles checked against `openapi.yaml` | beside each component under `frontend/src/features/{board,tracker,settings}/` | detected: `frontend/src/test/` (`fixtures.ts`, `contractDoubles.ts`, `TestProviders.tsx`) |
| Package | Vitest | `packages/{client,cli,mcp}/src/*.test.ts` | detected |
| Telemetry smoke | shell | `deploy/local/smoke.sh` (`span:<name>`, `SMOKE_SPANS`) | detected |
| Manual walk | a browser | — | stated: plan D4 |

The suite's convention for tracing a test is `[Test, Category("AC11"), Category("TP-009"), Category("TC-…")]`
(`Acceptance/TwoRoles/CredentialReachTests.cs:30`); Q1 follows it with this plan's `TP-` ids.

Every gate runs locally, with Docker running (plan §4). Q1's gate is
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Board."`.

What the API harness already does, and Q1 builds on:

- A host per fixture, a shared `FakeTimeProvider` (`Harness/TcmsAppFactory.cs:24`; `WithSettings` `:65`,
  `SessionFor` `:85`). Moving the shared clock also ages sessions, so a test that needs a dated row sets it by
  SQL (the Done window is `issue.status_entered_at`, set by SQL as `Seed.BackdateIssueInstantsAsync`,
  `Harness/Seed.Issue.cs:109`, does one day).
- Personas as 036's `StacksSeeder` does: `Seed.TrackerCompanyAsync`, `TrackerProjectAsync`,
  `TrackerMemberAsync(…, RoleIds.Manager | Member, …)`; an assistant by
  `Api.Assistants(session).ConnectAsync(new AssistantInput(name, project), HttpStatusCode.Created, …)`
  (`Acceptance/Stacks/StacksSeeder.cs:26`); a CI credential `Seed.ProjectApiTokenAsync(…, RoleIds.AutomationService, …)`
  (`:33`).
- Stacks and releases past the API: `Seed.StackRowAsync` (name, position, archived), `OpenReleaseRowAsync`,
  `CutReleaseRowAsync`, `ClosedReleaseRowAsync`, `PlaceIssueRowAsync` (`Harness/Seed.Stack.cs:11`–`:53`);
  `StackProbe` for placement and `issue_fact` (`Harness/StackProbe.cs:102`, `:114`).
- `IssueClient` already has `TransitionRawAsync`, `IncludeRawAsync`, `ExcludeRawAsync`, `ListRawAsync` with
  free filters, `CreateRawAsync(CaseBody …)` (`Harness/Clients/IssueClient.cs:109`, `:120`, `:62`, `:162`);
  `StackClient`, `WorkflowClient.PutRawAsync`/`RemoveStatusRawAsync`; `CloseGuardFlow.SetAsync` switches the
  review-to-close policy (`Harness/CloseGuardFlow.cs:13`).

To build in Q1 (each is a `new` seam in the rows below): HTTP `moveBoardCard` on `BoardClient` (the only
move seam today is `BoardFlow.MoveAsync`, an in-process service call, `Harness/BoardFlow.cs:148`, which cannot
carry `stackId` or show the HTTP status); `blockIssue` and `unblockIssue` on `IssueClient`; a `blocked` filter
on `BoardQuery` (`Harness/BoardQuery.cs`); a `BoardWorld` seeder (two stacks, a Manager, a Member and its
assistant, a CI credential, a person with no grant, an Outsider from another company); a probe for a status
id by role and for the `blocked_*`, `release_included_at` and `status_entered_at` columns; an outbox delivery
step so `issue_fact` is filled before it is read (`Harness/TrackerEventDelivery.cs`, `OutboxProbe.cs`).

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Board clients and flow | `Harness/Clients/BoardClient.cs`, `Harness/BoardFlow.cs`, `BoardInputs.cs`, `BoardCards.cs` | reusable for boards, cards, config; no HTTP move, no `blocked` filter |
| Issue client and rows | `Harness/Clients/IssueClient.cs`, `IssueFlow.cs`, `IssueRows.cs`, `IssueBodies.cs` | include, exclude, transition, list reusable; no block, unblock, `statusId` helper |
| Stack and release rows | `Harness/Seed.Stack.cs`, `StackProbe.cs`, `Clients/StackClient.cs`, `Acceptance/Stacks/StacksSeeder.cs` | reusable; cut and closed releases exist as seeds |
| Workflow | `Harness/Clients/WorkflowClient.cs`, `WorkflowEdits.cs` | reusable; `PutRawAsync` carries `blocking` today until B2 (plan D15) |
| Close guard | `Harness/CloseGuardFlow.cs`, `Tracker/AgentCloseRefusalTests.cs` | reusable; flow looks a status up by the old name `Ready to deploy` (`:33`) |
| Personas | `Acceptance/TwoRoles/TwoRolesTest.cs`, `Acceptance/Stacks/StacksTest.cs` | the pattern for a world per test |
| Migration harness | `Harness/ScratchDatabase.cs`, `Schema/ReleaseRebuildMigrationTests.cs` | the pattern for `BoardUpgradeTests` |
| Outbox and facts | `Harness/OutboxProbe.cs`, `TrackerEventDelivery.cs`, `Tracker/IssueFactProjectionTests.cs` | reusable |
| Web doubles and factories | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient,permissions}.ts*` | reusable; C1 added the board shapes (plan C1 As built) |
| Package fixtures and conformance | `packages/client/src/test/fixtures.ts`, `shapesContract.test.ts`, `cli/src/writeConformance.test.ts`, `mcp/src/writeConformance.test.ts` | reusable |
| CI lane | `.github/workflows/ci.yml`, `tests.yml` | integration tests only nightly; the web CI runs the smoke set, which leaves out `src/features/**` |

Already covered (read this session; status is against the new model):

| Feature surface | Existing test | Evidence (file:line) |
|---|---|---|
| A drop takes the column's default status; keeps a claimed status | `BoardMoveServiceTests` | `backend/tests/Tcms.IntegrationTests/Tracker/BoardMoveServiceTests.cs:36`, `:53` (partial: statuses `In progress`, `Ready to develop` and an `In flight` column the new seed lacks) |
| A WIP limit is reported, not enforced; exactly at the limit is no breach | `BoardMoveServiceTests` | `…/Tracker/BoardMoveServiceTests.cs:72`, `:92` (partial: column `Refining`, which survives) |
| A move the workflow forbids is refused and leaves the status | `BoardMoveServiceTests` | `…/Tracker/BoardMoveServiceTests.cs:111` (partial: drops a `New` story on `Done`, which the new workflow allows) |
| One status lands the card in the matching column of every board | `BoardMoveServiceTests` | `…/Tracker/BoardMoveServiceTests.cs:129` |
| Three boards in strip order; a Member reads and cannot configure; a fourth is last; delete rules | `BoardConfigEndpointTests` | `…/Tracker/BoardConfigEndpointTests.cs:41` (old: three), `:76`, `:92`, `:144`, `:194` |
| Card fields: labels, sub-task counts, legal moves; the WIP breach counts the project | `BoardCardServiceTests` | `…/Tracker/BoardCardServiceTests.cs:109`, `:207` (partial: no stack, release, blocked, epic title) |
| The review-to-close guard refuses the assignee, their assistant; lets a second person and a guard-off assignee; drops Done from the card for the assignee only | `AgentCloseRefusalTests` | `…/Tracker/AgentCloseRefusalTests.cs:42`, `:60`, `:72`, `:87`, `:98`, `:109`, `:159` (partial: moves to `Ready to deploy` → `Done`, the old path; none for the board move, include, or In release) |
| A move the workflow forbids answers with the reason; the seeded workflow lets only `Ready to deploy` reach `Done` | `TransitionEndpointTests`, `WorkflowEndpointTests` | `…/Tracker/TransitionEndpointTests.cs:55`, `…/Tracker/WorkflowEndpointTests.cs:56` (the second is old) |
| Blocked as a status: origin remembered, other targets refused | `TransitionEndpointTests` | `…/Tracker/TransitionEndpointTests.cs:190`, `:205`, `:219`, `:236` (old behaviour: replaced) |
| Rename keeps id and issues; a status with work cannot be dropped; the last Done cannot go | `WorkflowEndpointTests` | `…/Tracker/WorkflowEndpointTests.cs:103`, `:120`, `:135`, `:145`, `:159`, `:190` |
| First status by position on create | `IssueEndpointTests` | `…/Tracker/IssueEndpointTests.cs:57` (old rule: B3 replaces it, D10) |
| The old seed: eleven statuses, 21 moves, three boards | `WorkflowSeedTests` | `…/Tracker/WorkflowSeedTests.cs:48`, `:77`, `:103`, `:130` (old: B2 replaces them, D10) |
| Three skipped tests naming `blocking` | `WorkflowEndpointTests` | `…/Tracker/WorkflowEndpointTests.cs:178`, `:182`, `:186` (`Assert.Ignore`, plan D14; B2 deletes) |
| A Member's assistant does Member work, not Manager work; loses the project when its owner does | `CredentialReachTests` | `…/Acceptance/TwoRoles/CredentialReachTests.cs:30`, `:56`, `:89` |
| Release membership, targeting, include, exclude (stack model) | `TargetAndIncludeTests`, `IssueStackTests`, `OpenReleaseInvariantTests` | `backend/tests/Tcms.IntegrationTests/Acceptance/Stacks/` (036; include leaves the status alone, which B3 changes and names) |
| A Cut or Closed release row, and a placed issue | `Seed` | `…/Harness/Seed.Stack.cs:37`, `:42`, `:53` |
| Demo data walks an issue to `Blocked`, `In progress` | `DemoBoardSeederTests` | `backend/tests/Tcms.Server.UnitTests/Seeding/DemoBoardSeederTests.cs:33`, `:58` (old names) |
| Web board: WIP limit, swimlanes, keyboard move, the card face with estimate and linked cases, the Done column | `ProjectBoardView.test.tsx`, `BoardCardFace.test.tsx`, `MoveToMenu.test.tsx`, `boardKeyboard.test.ts`, `cardMove.test.ts` | `frontend/src/features/board/ProjectBoardView.test.tsx:128`, `:347`, `:374`, `:414`, `:442`, `:847`; `BoardCardFace.test.tsx:60`; `MoveToMenu.test.tsx:72`; `boardKeyboard.test.ts:18`; `cardMove.test.ts:321` (partial; `:374`, `:414` and `BoardCardFace.test.tsx:60`–`:158` assert the face this plan removes) |
| My work's Blocked tile is read off the board's cards | `MyWorkPage.test.tsx` | `frontend/src/features/board/MyWorkPage.test.tsx:681` (reads `blockedFromStatus`; FE2 changes it) |
| Workflow screen: reorder, blocking switch, remove | `WorkflowSettingsPage.test.tsx` | `frontend/src/features/settings/WorkflowSettingsPage.test.tsx:103`, `:150`, `:207` (the switch: old), `:255` |
| Board settings: columns, coverage, delete, create | `BoardSettingsPage.test.tsx` | `frontend/src/features/settings/BoardSettingsPage.test.tsx:174`, `:221`, `:366`, `:404` |
| CLI moves by status name and prints a breach; MCP moves by status and refuses an unknown column | `writes.test.ts` | `packages/cli/src/writes.test.ts:1095`, `:1195`; `packages/mcp/src/writes.test.ts:897`, `:996` |

**Stale on arrival** (the old seed or the removed `blocking` field): the rows above marked old or partial. B2
owns the backend ones (D10: each named in its As built); FE1 and FE2 own the web ones in the files they
change; T1 the package fixtures. §12 OQ17 asks that the plan's FE1 and FE2 blocks say so.

Uncovered (searched `backend/tests/Tcms.IntegrationTests/**` for `blockIssue`, `/block`, `unblock`,
`openReleases`, `needs_refinement`, `status-has-role`, `stackId`, `kind` on a board, `role` on a status):
block and unblock, `openReleases`, the board's kind and the Done window, every release effect through a
move, a status role, `statusId` on create, `stackId` on a move, the upgrade. Searched `frontend/src/**` and
`packages/**` for `PickStack`, `In release`, `openReleases`: none.

## 8. Environments & test data

| Environment | Purpose | Access / accounts | External deps |
|---|---|---|---|
| Testcontainers, in-process host | API, upgrade and schema tests | personas seeded per fixture | none |
| jsdom | RTL | `fetch` doubles | none |
| Node | package tests | stubbed `fetch` | none |
| Local stack | G1's walk and the telemetry smoke | `seed-demo-data` accounts (the script prints the sign-in addresses and the shared password) | Docker, Postgres, Keycloak |

Test data: each fixture seeds its own company and project (a second company for isolation, a project the
caller holds no grant on). Stacks are literals chosen for the boundary they prove: `Backend` 1.1.0 and
`Frontend` 2.0.0 (two active stacks), `Main` 1.0.0 alone (one), `Main` archived (none). Reasons are 0, 1, 500
and 501 characters. The Done window is 13, 14 and 15 days. The upgrade table is one old status per row (New,
Refining, Ready to develop, In progress, Rework, In review, Ready for test, In test, Ready to deploy, Done,
Blocked). Counts are asserted as the literals of the staged issues. Cut and Closed releases are inserted by
SQL with fixed `cut_at` and `closed_at`; the Done window by setting `status_entered_at` in SQL.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Test cases | `qa-test-case-designer` (TD2) | `docs/test-cases/037-three-column-board.md` |
| API acceptance tests | `qa-api-dotnet` (Q1) | `backend/tests/Tcms.IntegrationTests/Acceptance/Board/` |
| Upgrade and schema tests | `be-dotnet` (B2) | `backend/tests/Tcms.IntegrationTests/Tracker/BoardUpgradeTests.cs`, `…/Schema/` |
| Unit tests | `be-dotnet` (B2, B3, B4) | `backend/tests/Tcms.{Tracker,Server}.UnitTests/` |
| CLI and MCP tests | `tooling-engineer` (T1) | `packages/{cli,mcp}/src/` |
| RTL tests | `fe-react` (FE1, FE2) | `frontend/src/features/{board,tracker,settings}/` |
| Walk record, unverified list, coverage figures | `fe-react` (G1) | the plan's As built and `Status:` |

## 10. Scenarios

**Coverage** is against what exists on 2026-12-20: `existing` = already automated (§7), `extend` = the client,
component or test file exists and the scenario does not, `new` = the seam is built first. **Level:** API =
acceptance over HTTP, upgrade, schema, unit, RTL = component or journey, pkg = CLI or MCP, walk. **Q1 classes
and the task that turns each green** (plan B2, B3, B4 gates): `BoardSeedTests` (B2), `NewIssueStatusTests`,
`ReleaseMoveTests`, `CloseGuardBoardTests`, `BlockTests` (B3), `BoardListingTests`, `BoardMoveTests`,
`AssistantBoardTests`, `ColumnConfigTests` (B4; `ColumnConfigTests` can pass earlier and says so). An arm that
needs `stackId` on a move, `openReleases` or a card field sits in a B4 class, so each task's gate goes green:
`ReleaseMoveTests` and `CloseGuardBoardTests` move cards without `stackId`. A row's class is in its Executor
column.

**Journeys and the walk**

| ID | Scenario (behavior, not steps) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: a Member drags a stacked card onto its stack's group, then uses **Move to → In release — Backend 1.1.0**; each is one move call and the card shows under the group; a refusal returns the card to its column with the reason | journey | RTL | use-case | P1 | new | `fe-react` FE1 | AC5, AC6, AC7, AC11 |
| TP-002 | J2: a card with no stack dropped on In release, two active stacks: the dialog opens, **Put in release** moves it with the chosen stack, **Done without a release** moves it with none | journey | RTL | use-case | P1 | new | `fe-react` FE1 | AC8 |
| TP-003 | J3: **Block…** on the card, a reason, **Block**; the card shows the mark; **Unblock** in the same menu clears it | journey | RTL | use-case | P1 | new | `fe-react` FE2 | AC12 |
| TP-004 | J4: **+** on New opens the new-issue form with the status set; the story is created in New; drag New → Refining → Ready; it is in the building board's To do | journey | RTL | use-case | P1 | new | `fe-react` FE2 | AC3, AC4, AC5 |
| TP-005 | Walk of J1 and J2 as a Member on the local stack: a real pointer drag onto a group, the keyboard, the dialog, the toast | journey | walk | use-case | P1 | new | `fe-react` G1 | AC5–AC8, AC11 |
| TP-006 | Walk of J3 and J4 as a Member, and the Blocked filter and My work tile | journey | walk | use-case | P1 | new | `fe-react` G1 | AC3, AC4, AC12 |
| TP-007 | Walk as a Manager: rename a status, rename the In release column, try to remove a role status, set a WIP limit, add a swimlane; the groups still show | journey | walk | use-case | P2 | new | `fe-react` G1 | AC15 |

**AC1 — the new project's boards and statuses** (`BoardSeedTests`, B2)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-008 | A new project lists two boards in order: Board (BUILDING, columns To do, Working, In review, In release claiming To do, Working, In review, Done) then Refinement (REFINEMENT, columns New, Refining, Ready claiming New, Refining, To do) | rule | API | table | P1 | new | `qa-api-dotnet` Q1 `BoardSeedTests` | AC1 |
| TP-009 | The workflow has exactly six statuses in order with kinds and roles (New, Refining NOT_STARTED no role; To do `TO_DO`; Working `WORKING`; In review `IN_REVIEW`; Done DONE `DONE`); none of Ready to develop, Ready for test, In test, Ready to deploy, Rework, Blocked; no PM, Dev or QA board | rule | API | table | P1 | new | `qa-api-dotnet` Q1 `BoardSeedTests` | AC1 |
| TP-010 | Every move between two different statuses is allowed: 30 pairs, no self-pair | data | API | exhaustive | P1 | new | `qa-api-dotnet` Q1 `BoardSeedTests` | AC1 |
| TP-011 | `needs_refinement` is true for Epic and Story only (the seeded types, read by a probe) | data | API | table | P2 | new | `qa-api-dotnet` Q1 `BoardSeedTests` | AC1, AC3 |
| TP-012 | The schema holds the rules the spec states: one status per role per project, the role CHECK, `blocked_at`/`blocked_reason` set together, a reason of 1–500, the board kind CHECK | rule | schema | table | P2 | new | `be-dotnet` B2 (OQ17) | AC1, AC12 |
| TP-013 | The demo seed uses the new names and the "Blocked" demo issue sits in Working with the mark's columns set | data | unit | example | P3 | extend | `be-dotnet` B2 `DemoBoardSeederTests.cs:33`, `:58` | AC2, AC12 |
| TP-014 | **In progress** is one heading over two or more adjacent columns whose default status is in progress; none over a single such column or on Refinement | interaction | RTL | table | P1 | new | `fe-react` FE1 | AC1 |
| TP-015 | The work page's picker lists Board first, then Refinement, in the order served; Board is the default | interaction | RTL | example | P2 | extend | `fe-react` FE1 `WorkTablePage.test.tsx`, `BoardPicker.tsx` (OQ17) | AC1 |

**AC2 — the upgrade** (`BoardUpgradeTests`, B2: `MigrateTo(21)`, seed, `MigrateToLatest`)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-016 | One issue per old status lands: New→New, Refining→Refining, Ready to develop→To do, In progress→Working, Rework→Working, In review→In review, Ready for test→Done, In test→Done, Ready to deploy→Done, Done→Done (11 rows with Blocked in TP-017) | data | upgrade | table, 1 row per status | P1 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC2 |
| TP-017 | An issue in Blocked is in Working with `blocked_at` = its `status_entered_at`, reason `Blocked before the upgrade`, `blocked_by` null | data | upgrade | example | P1 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC2, AC12 |
| TP-018 | A Manager's own status maps by kind: NOT_STARTED→To do, IN_PROGRESS→Working, DONE→Done (#assumption, OQ3); a renamed status the migration cannot match by name is treated the same (OQ4) | data | upgrade | table | P2 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC2 |
| TP-019 | Two companies, each with a project: both converted; no issue in either company is left in a status that is about to be deleted; the issue count per company is the same before and after (forced RLS: a statement outside the loop does nothing) | data | upgrade | invariant | P1 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC2 |
| TP-020 | Per project: the old boards are gone and the two new ones exist; New, Refining, In review and Done keep their ids (so history and links survive); To do and Working are new | data | upgrade | example | P1 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC1, AC2 |
| TP-021 | `issue_fact`'s status snapshot reads the new status for a converted issue | data | upgrade | example | P2 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC2 |
| TP-022 | Epic and Story types are flagged; `blocking` and `blocked_from_status_id` no longer exist; the 30 moves exist per project | data | upgrade | example | P2 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC1, AC2 |
| TP-023 | An issue moved to Done by the upgrade has no `release_included_at`; one already included keeps it (#assumption, OQ5) | data | upgrade | example | P2 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC2, AC6 |
| TP-024 | An instance with no project migrates cleanly; a project with no issues gets the six statuses and two boards | data | upgrade | boundary | P3 | new | `be-dotnet` B2 `BoardUpgradeTests` | AC2 |

**AC3 — where new work starts** (`NewIssueStatusTests`, B3)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-025 | An epic and a story created with no `statusId` start in New (2 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `NewIssueStatusTests` | AC3 |
| TP-026 | A task, a bug, a spike and a sub-task start in To do (4 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `NewIssueStatusTests` | AC3 |
| TP-027 | The start status is found by role and position, not by name: rename To do, a new task still starts there; rename New, a new story still starts there | rule | API | example | P1 | extend (replaces `IssueEndpointTests.cs:57`) | `qa-api-dotnet` Q1 `NewIssueStatusTests` | AC3 |
| TP-028 | `statusId` of Working is accepted and the issue starts there; of To do on a story likewise | rule | API | example | P2 | new | `qa-api-dotnet` Q1 `NewIssueStatusTests` | AC3 |
| TP-029 | `statusId` of a DONE-kind status (Done; a Manager's "Won't do") → `422 status-not-allowed`, nothing is created (issue count and key counter unchanged) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `NewIssueStatusTests` | AC3 |
| TP-030 | `statusId` of a status in another project or company, or unknown → refused, nothing created (#assumption, OQ10) | rule | API | partition | P2 | new | `qa-api-dotnet` Q1 `NewIssueStatusTests` | AC3 |
| TP-031 | The **+** on a column opens the new-issue form with that column's default status; the In release column offers none | interaction | RTL | example | P1 | new | `fe-react` FE2 | AC3 |

**AC4, AC9, AC12, AC14 — what the board lists** (`BoardListingTests`, B4)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-032 | `listBoards` and `getBoard` serve each board's `kind` (BUILDING, REFINEMENT) in position order; an unknown board is `404` | data | API | example | P2 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC1, AC4 |
| TP-033 | The building board lists a story, a task, a bug, a spike and a sub-task and no epic | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC4 |
| TP-034 | The Refinement board lists an epic and a story and no task; a story in To do is on both boards; a story in New only on Refinement; an epic in To do only on Refinement | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC4, J4 |
| TP-035 | The listing follows the type flag, not the type's name: set `needs_refinement` on Task by SQL and tasks appear on Refinement | rule | API | example | P3 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC4 |
| TP-036 | `openReleases` holds each active stack's open release in stack order, an empty stack included, an archived stack's excluded | rule | API | table | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC7 |
| TP-037 | `openReleases` is empty on Refinement and on a board where no column claims the `DONE`-role status | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC7, AC15 |
| TP-038 | A Done issue in no release is listed when it entered Done 13 or 14 days ago and not at 15 (3 cases, `status_entered_at` by SQL; #assumption on 14, OQ7) | temporal | API | BVA 3-value | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC9 |
| TP-039 | The window reads `status_entered_at`, not `done_at`: an issue first done 40 days ago and re-entered Done 2 days ago is listed | temporal | API | example | P2 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC9 |
| TP-040 | A Done issue in an open release is listed however old (30 days) | temporal | API | example | P2 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC9 |
| TP-041 | A Done issue in no release has `releaseState` and `releaseVersion` null: the client files it under **No release** | state | API | example | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC9, AC7 |
| TP-042 | Issues in a CUT release and in a CLOSED release in a DONE-kind status are not listed (2 cases); one in a cut release and in Working **is** listed in Working (#assumption, OQ21) | state | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC9 |
| TP-043 | `blocked=true` on the board lists only blocked cards, `false` only the others, absent all | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC12 |
| TP-044 | A card carries, as literals of a staged issue: type, key, title, priority, assignee, stack `{id,name}`, labels, `subtaskTotal`/`subtaskDone`, `dueDate`, `overdue`, `agentEligible`, `blocked` | data | API | example | P1 | extend (`BoardCardServiceTests.cs:109`) | `qa-api-dotnet` Q1 `BoardListingTests` | AC14 |
| TP-045 | `releaseState` and `releaseVersion` read TARGETING and the version, IN and the version, or null and null (3 cases) | state | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC14, AC6 |
| TP-046 | `epicTitle` carries the parent epic's title and is null with no epic; `stack` is null for an issue with none | data | API | example | P2 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC14 |
| TP-047 | Cards sort by rank within a column and within a group; unit: the board's card selection (levels by kind, window, open releases) | rule | API, unit | example | P2 | new | `qa-api-dotnet` Q1 `BoardListingTests`; `be-dotnet` B4 `Tcms.Tracker.UnitTests/Boards/` | AC4, AC9 |
| TP-048 | **In release** draws one group per `openReleases` entry headed `<stack> <version>` with its count, an empty one reading "Nothing yet", then **No release** only when it has cards, also inside a swimlane cell; test ids `ProjectBoard.Group.<stackId>`, `.none` | state | RTL | table | P1 | new | `fe-react` FE1 | AC7, AC9 |
| TP-049 | The Refinement board shows readiness signals (two or more not-started columns); the building board no longer does | state | RTL | example | P2 | extend | `fe-react` FE1 `ProjectBoardView.test.tsx` | AC4 |
| TP-050 | The loaded, loading, failed and stale states keep working with groups: a failed cards read keeps the filter strip and the grouping control | state | RTL | example | P2 | extend (`ProjectBoardView.test.tsx:654`) | `fe-react` FE1 | AC7 |
| TP-051 | The Blocked filter sits in the filter strip and in the URL (`?blocked=true`), and offers its own removal | interaction | RTL | example | P2 | extend (`useWorkFilter.test.tsx`) | `fe-react` FE2 | AC12 |


**AC5, AC7 — moving a card** (`BoardMoveTests`, B4; the RTL rows are FE1)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-052 | A Member moves a card to each column; it takes the column's default status by role (4 cases: To do, Working, In review, In release); the body field is `toColumnId` | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC5 |
| TP-053 | Every move is allowed by default: In review → To do, In release → To do, To do → In release | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC5 |
| TP-054 | On Refinement a story moves New → Refining → Ready; Ready's status is To do; the story is then in the building board's To do | journey | API | example | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC4, AC5, J4 |
| TP-055 | A move a Manager's workflow has removed → `409` naming the legal targets; status and release unchanged | rule | API | example | P1 | extend (`BoardMoveServiceTests.cs:111`) | `qa-api-dotnet` Q1 `BoardMoveTests` | AC5 |
| TP-056 | A column claiming several statuses uses its default; a card in a claimed status keeps it | rule | API | example | P2 | existing | `Tcms.IntegrationTests` `BoardMoveServiceTests.cs:36`, `:53` (re-seeded by B2, D10) | AC5 |
| TP-057 | A WIP limit is reported on the 200 and not enforced; exactly at the limit is no breach | rule | API | BVA | P2 | existing | `Tcms.IntegrationTests` `BoardMoveServiceTests.cs:72`, `:92` | AC15 |
| TP-058 | One status puts the card in the matching column of every board | rule | API | example | P3 | existing | `Tcms.IntegrationTests` `BoardMoveServiceTests.cs:129` (re-seeded by B2) | AC5 |
| TP-059 | An unstacked issue dropped on In release with `stackId` = Frontend (two active stacks) takes that stack and is included in its open release | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC7, AC8 |
| TP-060 | A stacked issue with a different `stackId` → `422 release-wrong-stack`, nothing changes; with its own `stackId` → 200 (2 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC7 |
| TP-061 | An archived `stackId` → `422 stack-archived`; status, stack and release unchanged | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC7, AC8 |
| TP-062 | A `stackId` that is unknown, another project's, or another company's → refused, nothing changes, no data of the other company disclosed; Q1 records the status seen (#assumption, OQ8) | rule | API | partition | P2 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC7 |
| TP-063 | `stackId` sent with a column whose default status is not the `DONE` role is not used: the status moves, the stack stays unset (#assumption, OQ9) | rule | API | example | P2 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC7 |
| TP-064 | A stacked card dropped on In release with no `stackId` lands in its own stack's group: the card read afterwards carries that stack | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC7 |
| TP-065 | A move without a token → `401`; by a person with no grant on the project, and for another company's key → `404` | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC5 |
| TP-066 | Keyboard alone moves a card across To do, Working, In review and the In release groups, one move call per drop; never the only way | interaction | RTL | example | P1 | extend (`ProjectBoardView.test.tsx:442`, `boardKeyboard.test.ts:18`) | `fe-react` FE1 | AC5 |
| TP-067 | **Move to** lists the columns and one **In release — `<stack> <version>`** entry per group, disables an entry with its reason (workflow, review-to-close), says "already here" for the current column | interaction | RTL | table | P1 | extend (`MoveToMenu.test.tsx:72`) | `fe-react` FE1 | AC5, AC11 |
| TP-068 | A stacked card dropped on another stack's group goes to its own group and a toast names the group it went to; the request carries no `stackId` (#assumption, OQ1) | interaction | RTL | example | P1 | new | `fe-react` FE1 | AC7 |
| TP-069 | A drop on a plain column sends only `toColumnId`; a refusal returns the card to its column with the reason shown in place | interaction | RTL | example | P1 | extend | `fe-react` FE1 | AC5 |
| TP-070 | The pick-a-stack dialog (`PickStack.Dialog`): one radio per active stack with its open version, then **Done without a release**; **Put in release** sends the stack, **Done without a release** none, **Cancel** no request and the card returns | interaction | RTL | table | P1 | new | `fe-react` FE1 | AC8 |
| TP-071 | No dialog for a card with a stack, with exactly one active stack, or with none (3 cases) | interaction | RTL | partition | P1 | new | `fe-react` FE1 | AC8 |

**AC6, AC8, AC9, AC10 — the release effect** (`ReleaseMoveTests`, B3; unit by B3)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-072 | A stacked issue moved to In release by a board move is included in its stack's open release: `releaseState` IN, `release_included_at` set, release id the stack's open release | rule | API | decision table | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |
| TP-073 | The same through `POST /issues/{key}/transitions` to the `DONE`-role status gives the same issue | rule | API | decision table | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |
| TP-074 | An issue that only has a stack is targeted first and then included in one move; an issue already targeting keeps its release (2 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |
| TP-075 | Out of In release to Working, In review or To do clears `release_included_at`, keeps the target (`releaseState` TARGETING) and leaves the card in the column chosen (3 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |
| TP-076 | An issue in a CUT release moved out of Done stays IN that release, in the column chosen (Working) | state | API | example | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC9 |
| TP-077 | The same for a CLOSED release; and moving such an issue back into Done changes nothing and answers 200 (2 cases) | state | API | partition | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC9, AC6 |
| TP-078 | No stack, exactly one active stack, not an epic: that stack is set and the issue included, by board move and by transition (2 cases) | rule | API | decision table | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC8 |
| TP-079 | No stack and no active stack (Main archived): the issue is Done with no release, `200` | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC8 |
| TP-080 | No stack, two active stacks, no `stackId`: Done without a release, `200`; the card's `stack` and `releaseState` are null (what the API "says", OQ2) | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC8 |
| TP-081 | An epic moved to Done through a transition with one active stack gets no stack and no release, and is not refused | rule | API | example | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC8 |
| TP-082 | An issue whose stack has been archived moves into Done and is not included (the table's "stack is archived: nothing"; reachable only if archive allows it, OQ14) | rule | API | example | P3 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |
| TP-083 | A DONE-kind status that holds no role (a "Won't do") ships nothing: no inclusion; moving from Done (in an open release) to it clears the stamp, as any move out of the role | rule | API | example | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |
| TP-084 | Include on an issue not in the `DONE`-role status moves it there and includes it; its card is under In release | rule | API | example | P1 | extend (`Acceptance/Stacks/TargetAndIncludeTests.cs`, which asserts the status unchanged) | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC10 |
| TP-085 | Include on an issue already Done with no release leaves the status and stamps the release | rule | API | example | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC10 |
| TP-086 | Include a workflow forbids → the transition's `409`; status and release unchanged | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC10 |
| TP-087 | Include with no stack → `release-needs-stack`, an epic → `epic-has-no-stack`, in a cut release → `release-frozen`; the status is unchanged in each (3 cases) | rule | API | partition | P1 | extend | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC10 |
| TP-088 | Exclude on an issue in Done moves it to Working and clears the stamp, target kept | rule | API | example | P1 | extend | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC10 |
| TP-089 | Exclude on an issue that only targets leaves its status | rule | API | example | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC10 |
| TP-090 | Exclude on an issue in a cut release is refused and changes nothing (#assumption, OQ13) | state | API | example | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC9, AC10 |
| TP-091 | After the outbox delivers, `issue_fact` carries the new status, the stack and `release_included_at` for a move in, and none after a move out; the issue's history records each status change | data | API | example | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6, AC10 |
| TP-092 | A card in each group of In release is the issue whose stack and open release that group names (two stacks, two issues) | state | API | example | P2 | new | `qa-api-dotnet` Q1 `BoardListingTests` | AC6, AC7 |
| TP-093 | An issue moved In release → Working → In release is included again, once: one membership, the stamp is the second entry | state | API | example | P2 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |
| TP-094 | Release effect as a decision table: each row of the spec's table, each of 0, 1 and 2 active stacks, an open or cut release, epic or not, and a DONE-kind status without a role | rule | unit | decision table | P1 | new | `be-dotnet` B3 `Tcms.Tracker.UnitTests/Workflow/ReleaseEffectTests.cs` | AC6, AC8, AC9 |
| TP-095 | Adding an issue to the release from its page or the release page, and taking it out, refreshes the board's cards (the board's query is invalidated) | interaction | RTL | example | P1 | new | `fe-react` FE2 (`issues.ts`, OQ17) | AC10 |
| TP-115 | Two people move one stacked card into In release at once: it is included once, no `500`, one stamp, last write wins | concurrency | API | example | P1 | new | `qa-api-dotnet` Q1 `ReleaseMoveTests` | AC6 |

**AC11 — review-to-close on every path** (`CloseGuardBoardTests`, B3)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-096 | For the assignee the board card's `allowedTransitions` leave out the `DONE`-role status and a second person's keep it (the Move to menu disables its entry on the same fact) | rule | API | example | P2 | existing | `Tcms.IntegrationTests` `AgentCloseRefusalTests.cs:141`, `:159` (re-seeded by B2) | AC11 |
| TP-097 | With the guard on, the assignee's board move into In release → `409`; status and release unchanged | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `CloseGuardBoardTests` | AC11 |
| TP-098 | The assignee's transition to the `DONE`-role status → `409` | rule | API | example | P1 | extend (`AgentCloseRefusalTests.cs:42`, on the old status) | `qa-api-dotnet` Q1 `CloseGuardBoardTests` | AC11 |
| TP-099 | The assignee's include → `409`; status and release unchanged | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `CloseGuardBoardTests` | AC11 |
| TP-100 | The assignee's assistant is refused as its owner is, on the board move | rule | API | example | P1 | extend (`AgentCloseRefusalTests.cs:72`) | `qa-api-dotnet` Q1 `CloseGuardBoardTests` | AC11, AC13 |
| TP-101 | A second person may move the same issue into In release, and it is included | rule | API | example | P1 | extend (`AgentCloseRefusalTests.cs:87`) | `qa-api-dotnet` Q1 `CloseGuardBoardTests` | AC11 |
| TP-102 | With the guard off the assignee may; an unassigned issue is not guarded (2 cases) | rule | API | partition | P2 | existing | `Tcms.IntegrationTests` `AgentCloseRefusalTests.cs:98`, `:109` (re-seeded by B2) | AC11 |
| TP-103 | The refusal is recorded on the issue's history | state | API | example | P3 | existing | `Tcms.IntegrationTests` `AgentCloseRefusalTests.cs:60` (re-seeded by B2) | AC11 |

| TP-104 | The assignee's CLI or MCP move into In release shows the server's `409` reason and exits non-zero; nothing is retried | rule | pkg | example | P2 | new | `tooling-engineer` T1 | AC11, AC13 |
| TP-105 | The guard also binds the assignee's move into a DONE-kind status that holds no role (a "Won't do"), as it binds any DONE-kind target today | rule | API | example | P3 | new | `qa-api-dotnet` Q1 `CloseGuardBoardTests` | AC11 |

**AC12 — Blocked** (`BlockTests`, B3; the card's `blocked` and the board filter in `BoardListingTests`, B4)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-106 | A Member blocks an issue in Working with a reason: `200` issue detail with `blocked` `{reason, since, by}`; the status is unchanged; the card shows the mark in the same column | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `BlockTests`; card in `BoardListingTests` | AC12 |
| TP-107 | The reason's length: 0 → `400` naming `reason`; 1 → `200`; 500 → `200`; 501 → `400`; nothing stored on a `400` (4 cases) | field | API | BVA | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-108 | Blocking an issue already blocked replaces the reason and restamps `since`; one mark | state | API | example | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-109 | Unblock clears the mark; the status is unchanged | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-110 | Unblock on an issue that is not blocked → `200` unchanged, no history entry, no outbox event | state | API | example | P2 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-111 | Block on an issue in a DONE-kind status → `422 issue-done`, mark not set (Done; a "Won't do": 2 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-112 | Entering In release clears the mark, by board move, by transition and by include (3 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-113 | A move to Working, In review or To do keeps the mark (3 cases) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-114 | History holds `issue.blocked` with the reason on a block, `issue.unblocked` on an unblock; clearing by Done is recorded (#assumption, OQ12) | data | API | example | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-116 | `GET /issues?blocked=true` lists only blocked issues, `false` only the others, absent all | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-117 | Block and unblock without a token → `401`; a person with no grant and another company's key → `404` | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-118 | A CI credential (Automation Service holds `issue:write`) may block and unblock (#assumption, OQ11) | rule | API | example | P3 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-119 | A block writes the `IssuesChanged` outbox event in the same transaction as the mark | data | API | example | P2 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-120 | Two people block one issue at once with different reasons: one mark, no `500`, last write wins | concurrency | API | example | P3 | new | `qa-api-dotnet` Q1 `BlockTests` | AC12 |
| TP-121 | The block dialog (`BlockDialog.ReasonInput`, `.ConfirmButton`): the reason is required and held to 500 characters, **Block** calls the block endpoint, no comment is posted, no status changes, a refusal is shown in place | interaction | RTL | example | P1 | new | `fe-react` FE2 | AC12 |
| TP-122 | The issue page shows a banner with the reason, who and when, and **Unblock**; the status menu offers **Block…** | interaction | RTL | example | P2 | new | `fe-react` FE2 | AC12 |
| TP-123 | My work's Blocked tile counts the caller's blocked cards (read off the card's `blocked`) | state | RTL | example | P1 | extend (`MyWorkPage.test.tsx:681`) | `fe-react` FE2 | AC12 |

**AC13 — an assistant, the CLI and the MCP server** (`AssistantBoardTests`, B4; T1)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-124 | A Member's assistant moves a card by column, with the same result as its owner | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `AssistantBoardTests` | AC13 |
| TP-125 | An assistant moving into In release naming `stackId` with several stacks includes the issue in that stack's release | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `AssistantBoardTests` | AC13, AC8 |
| TP-126 | An assistant moving an unstacked issue into In release with several stacks and no `stackId` → Done without a release, `200`; nothing is guessed | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `AssistantBoardTests` | AC13, AC8 |
| TP-127 | An assistant blocks with a reason, then unblocks; history records both; `by` is as for its owner's other writes (#assumption, OQ11) | rule | API | example | P1 | new | `qa-api-dotnet` Q1 `AssistantBoardTests` | AC13, AC12 |
| TP-128 | An assistant is bound by review-to-close like its owner on the board move | rule | API | example | P1 | extend (`AgentCloseRefusalTests.cs:72`; with TP-100) | `qa-api-dotnet` Q1 `AssistantBoardTests` | AC13, AC11 |
| TP-129 | An assistant's reach is its owner's: it loses the project when its owner does; it cannot replace the workflow | rule | API | example | P2 | existing | `Tcms.IntegrationTests` `CredentialReachTests.cs:56`, `:89` | AC13 |
| TP-130 | An assistant of a person with no grant on the project → `404` on a move and a block | rule | API | partition | P2 | new | `qa-api-dotnet` Q1 `AssistantBoardTests` | AC13 |
| TP-131 | `tcms issue block <key> --reason "…"` posts the reason; no `--reason` is a usage error with no request; `tcms issue unblock <key>` posts none | rule | pkg | example | P1 | new | `tooling-engineer` T1 `cli/src/writes.test.ts` | AC13 |
| TP-132 | `tcms issue list --blocked` sends `blocked=true` | rule | pkg | example | P2 | new | `tooling-engineer` T1 | AC13, AC12 |
| TP-133 | `tcms board move <key> --column "In release" --stack Backend` resolves the stack name and sends its `stackId`; an unknown stack name is refused with no request; the by-name moves (`issue move --status`, `--column`) still work with the new names | rule | pkg | example | P1 | extend (`cli/src/writes.test.ts:1095`, `:1195`) | `tooling-engineer` T1 | AC13 |
| TP-134 | A CLI or MCP move into the done status with no stack, in a project with several stacks, prints that it is in no release and exits 0 | rule | pkg | example | P1 | new | `tooling-engineer` T1 | AC13, AC8 |
| TP-135 | `board show` and `issue queue` show blocked and the release | rule | pkg | example | P2 | new | `tooling-engineer` T1 | AC13, AC14 |
| TP-136 | MCP `tcms_write_issue` registers actions `block` and `unblock` at `issue:write` (reason required, at most 500) and `move-card` takes `stack`; an unknown stack or column is refused with no request; conformance against the contract holds | rule | pkg | example | P1 | extend (`mcp/src/writes.test.ts:996`, `writeConformance.test.ts`) | `tooling-engineer` T1 | AC13 |
| TP-137 | MCP `tcms_read_board` and `tcms_read_issue` show blocked, the stack and the release state | rule | pkg | example | P2 | new | `tooling-engineer` T1 `mcp/src/reads.test.ts` | AC13, AC14 |

| TP-138 | `IssueInput.statusId` has no CLI or MCP verb by decision (plan D13c): the standing `UNOFFERED` line stays and no other contract field becomes unoffered | rule | pkg | example | P3 | extend (`packages/client/src/test/shapesContract.test.ts:87`) | `tooling-engineer` T1 | AC13 |
| TP-139 | MCP `block` with no reason, and with 501 characters, is refused before any request; 1 and 500 are sent (4 cases) | field | pkg | BVA | P2 | new | `tooling-engineer` T1 `mcp/src/writes.test.ts` | AC13, AC12 |
| TP-140 | CLI `issue unblock` on an issue that is not blocked prints that nothing changed and exits 0 (the server's no-op) | state | pkg | example | P3 | new | `tooling-engineer` T1 | AC13, AC12 |

**AC14 — the card face** (`fe-react` FE1; the API fields are TP-044–TP-046)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-141 | A card shows type, key, title, assignee, epic title, labels, sub-task progress `n/m`, due or overdue, AI eligible | data | RTL | example | P1 | extend (`ProjectBoardView.test.tsx:374`) | `fe-react` FE1 | AC14 |
| TP-142 | Conditional parts: priority only for critical and high (4 cases); the stack chip only when the project has two or more stacks and not inside the card's own group; `→ <version>` only while TARGETING | rule | RTL | partition | P1 | new | `fe-react` FE1 | AC14 |
| TP-143 | No estimate, no "not in %", no linked-cases row, no result bar, no **Run linked cases**, no "also on" badge, no "Blocked from" | rule | RTL | example | P1 | extend (`ProjectBoardView.test.tsx:414`; `BoardCardFace.test.tsx:60`–`:158` replaced) | `fe-react` FE1 | AC14 |
| TP-144 | The Blocked mark is text with the reason on one line, the full reason on hover and to a screen reader, test id `ProjectBoard.Card.<key>.Blocked`; never colour alone | interaction | RTL | example | P1 | new | `fe-react` FE1 | AC14, AC12 |

**AC15 — what a Manager changes** (`ColumnConfigTests`, B4 class that may pass earlier)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-145 | A Manager renames To do, Working, In review and Done: id, issues and role are kept (4 cases) | rule | API | partition | P1 | extend (`WorkflowEndpointTests.cs:103`) | `qa-api-dotnet` Q1 `ColumnConfigTests` | AC15 |
| TP-146 | Removing a status with a role → `422 status-has-role`, by `DELETE` and by a `PUT` that omits it; nothing removed (4 roles × 2 ways) | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `ColumnConfigTests` | AC15 |
| TP-147 | A `PUT` that changes or drops a status's `role` → `400`; the role stays | rule | API | example | P2 | new | `qa-api-dotnet` Q1 `ColumnConfigTests` | AC15 |
| TP-148 | A status without a role (New, Refining) is removed under today's rules: refused while it holds issues, removed when empty | rule | API | example | P2 | existing | `Tcms.IntegrationTests` `WorkflowEndpointTests.cs:120`, `:135`, `:159` | AC15 |
| TP-149 | Rename the Done status to "Shipped", and rename the In release column: `openReleases` is still served and the groups still draw | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `ColumnConfigTests` | AC15 |
| TP-150 | A Manager adds, removes and reorders columns and sets a WIP limit and swimlanes on the Board; saved and read back | rule | API | example | P2 | extend (`BoardConfigEndpointTests.cs:92`, `:109`) | `qa-api-dotnet` Q1 `ColumnConfigTests` | AC15 |
| TP-151 | A Member reads the boards and cannot configure them (`403`) | rule | API | example | P2 | existing | `Tcms.IntegrationTests` `BoardConfigEndpointTests.cs:76` | AC15 |
| TP-152 | A board's kind is read-only: a board a Manager creates is BUILDING; an update cannot change it | rule | API | example | P3 | new | `qa-api-dotnet` Q1 `ColumnConfigTests` | AC15, AC4 |
| TP-153 | Workflow settings: no blocking switch; a status with a role shows its badge ("New work", "Working", "Review", "In release") and its remove button is disabled with the reason | interaction | RTL | table | P1 | extend (`WorkflowSettingsPage.test.tsx:207`, the switch, replaced) | `fe-react` FE2 | AC15 |
| TP-154 | The column that claims Done shows the release groups whatever it is called | rule | RTL | example | P1 | new | `fe-react` FE1 | AC15, AC7 |

**Cross-cutting**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-155 | Another company's issue key on move, block, unblock, include and exclude → `404`, nothing changes | rule | API | partition | P1 | new | `qa-api-dotnet` Q1 `BoardMoveTests` | AC5, AC12 |
| TP-156 | No operation of this plan still answers `501` once B4 lands: the pending stubs in `Tcms.ContractTests` and `ContractStubEndpointsTests` are gone (D15) | rule | unit | example | P1 | extend (`backend/tests/Tcms.ContractTests/ContractRouteTableTests.cs`) | `be-dotnet` B3, B4 | AC12 |
| TP-157 | The telemetry smoke finds `tracker.board.move`, `tracker.issue.transition` and the block span (`IssueBlockSpan`, the name read from `TrackerTelemetry.cs`) | rule | smoke | example | P2 | new | `fe-react` G1 (`deploy/local/smoke.sh`) | AC6, AC12 |

Row count: 157 scenarios: 120 `new`, 28 `extend`, 9 `existing`; the two field rows are TP-107 and TP-139. No
field partition stands alone: each is a boundary of a rule row.

### Traceability

| AC | Rows | AC | Rows |
|---|---|---|---|
| AC1 | TP-008–TP-015, 020, 022, 032 | AC9 | TP-038–TP-042, 048, 076, 077, 090, 094, 005 |
| AC2 | TP-013, 016–024 | AC10 | TP-084–TP-091, 095 |
| AC3 | TP-004, 011, 025–031, 006 | AC11 | TP-001, 005, 067, 0096–105, 128 |
| AC4 | TP-004, 032–035, 047, 049, 054, 152, 006 | AC12 | TP-003, 006, 012, 013, 017, 043, 051, 106–123, 127, 144, 155–157 |
| AC5 | TP-001, 004, 005, 052–058, 065–067, 069, 155 | AC13 | TP-100, 104, 124–140 |
| AC6 | TP-001, 023, 045, 072–075, 082, 083, 091–094, 115, 157 | AC14 | TP-044–TP-046, 135, 137, 141–144 |
| AC7 | TP-001, 005, 036, 037, 041, 048, 050, 059–064, 068, 092, 154 | AC15 | TP-007, 037, 057, 145–154 |
| AC8 | TP-002, 005, 059, 061, 070, 071, 078–081, 094, 125, 126, 134 | J1–J4 | TP-001–TP-007 |

Binding of the task block (plan TD1) to this plan: **Q1 owns every row whose Executor reads `qa-api-dotnet`**
(AC1 and the API-observable parts of AC3–AC15), each in the class it names; **B2** owns AC2's upgrade
(TP-016–TP-024) with TP-012 and TP-013; **B3 and B4** own the unit rows (TP-094, TP-047, TP-156); **T1** owns
AC13's CLI and MCP (TP-131–TP-140); **FE1** owns AC5's keyboard and menu, AC7's notice, AC8's dialog, AC14's face
and J1, J2 (TP-001, 002, 014, 015, 048–050, 066–071, 141–144, 154); **FE2** owns J3, J4, TP-031, TP-051, TP-095,
TP-121–TP-123, TP-153; **G1** owns the walk and the spans (TP-005–TP-007, TP-157). Every Q1 row names a class
listed in plan task Q1. Rows left to existing tests (TP-056–TP-058, TP-096, TP-102, TP-103, TP-129, TP-148,
TP-151) are the regression floor; B2 re-seeds those that name an old status.

## 11. Definition of Ready and Definition of Done

**Ready — testing may start when**

- [ ] C1 and B1 are on the branch: `V21__board_marks.sql` exists, and `git log` shows both; `dotnet build Tcms.slnx`
      is clean (`cd backend && dotnet build Tcms.slnx`)
- [ ] Block, unblock, `stackId` on a move, `statusId` on create and `blocked` on a list answer `501` today
      (`Tcms.Server.UnitTests/ContractStubEndpointsTests.cs` is green), so Q1's reds have a recorded reason
- [ ] Docker is running and `Tcms.IntegrationTests`' existing suites pass, the three skipped
      `WorkflowEndpointTests` apart (`:178`–`:186`, plan D14)
- [ ] The Q1 harness gaps in §6 ("To build in Q1") are accepted as part of Q1's scope
- [ ] OQ1–OQ9 in §12 are answered, or their assumptions stand
- [ ] For the walk only: the local stack runs this branch and is seeded with `seed-demo-data`

**Done — testing is finished when**

- [ ] Every AC1–AC15 and J1–J4 has at least one passing row
- [ ] Every P1 row is executed and passing; every `new` and `extend` P1 row outside the walk is automated
- [ ] No Q1 test is red. One believed wrong stays red as a dated `D<n>`, and this line stays unticked until
      the user decides
- [ ] `BoardUpgradeTests` has run on a database that held an issue in each of the eleven old statuses in two
      companies (TP-016, TP-019)
- [ ] G1's gate is green: every .NET test project (`for p in tests/*/`), the frontend build, lint and full
      suite, the packages build, lint, tests and release pack
- [ ] Branch coverage of the changed files is at least 80% in each of the three stacks
- [ ] TP-157's spans are found by `deploy/local/smoke.sh`
- [ ] TP-005, TP-006 and TP-007 are walked, or each is listed as unverified in `Status:`
- [ ] No test of an earlier plan still asserts the old seed: `grep -rn "Ready to deploy\|Ready to develop\|In flight\|blockedFromStatus\|blocking"`
      over `backend/tests`, `frontend/src` and `packages/*/src` finds only a line a plan note explains
- [ ] The three skipped `WorkflowEndpointTests` are deleted, not skipped
- [ ] Every Q1 test cites its `AC<k>` and `TP-` id in the class or the test
- [ ] 0 open blocker or major defects; each minor accepted by name
- [ ] Every §12 question is answered, or accepted by the owner in the delivery note

## 12. Assumptions & open questions

| # | Question, and the assumption planned on | Who answers |
|---|---|---|
| OQ1 | AC7 says a card with another stack "goes to its own group and the person is told", yet the contract refuses a different `stackId` with `422 release-wrong-stack`. #assumption: the web client sends no `stackId` for a card that has a stack, and a toast names the group it went to (TP-068); the API refusal stays for a client that sends one (TP-060) | owner, FE1 |
| OQ2 | AC8: an assistant or API move into In release naming no stack, several active, is "done without a release and says so". `CardMoveResult` has `card` and `breach` and no notice field. #assumption: the API says it by the card (`stack` null, `releaseState` null; TP-080); the CLI and MCP print the sentence (TP-134) | owner, C1 |
| OQ3 | AC2: "any other status by kind" for a Manager's own statuses. #assumption: NOT_STARTED → To do, IN_PROGRESS → Working, DONE → Done (TP-018) | owner |
| OQ4 | The migration reuses a status by name (New, Refining, In review, Done). A project whose Manager renamed one does not match. #assumption: the renamed status is converted by kind like any other and its issues are not lost (TP-018, TP-019) | B2 |
| OQ5 | An issue in an old DONE-kind status that already holds `release_included_at`. #assumption: it keeps it; one moved to Done by the upgrade has none (TP-023) | B2 |
| OQ6 | A reason of spaces only: 1–500 characters or empty? #assumption: trimmed first, so it is `400`; no row asserts it until answered | B3 |
| OQ7 | "Done issues in no release show for 14 days": inclusive of the 14th day? #assumption: 13 and 14 days listed, 15 not (TP-038) | owner |
| OQ8 | `stackId` unknown, another project's or another company's. The spec names two refusals only. #assumption: refused, nothing changes, nothing of another company disclosed; Q1 records the status (TP-062) | B4 |
| OQ9 | `stackId` with a column that is not In release. The contract says "used only when…". #assumption: ignored, not refused (TP-063) | B4 |
| OQ10 | `statusId` of another project's status on create. #assumption: `400` naming `statusId`, as a transition to an unknown status answers (`TransitionEndpointTests.cs:162`); TP-030 | B3 |
| OQ11 | Who `IssueBlock.by` names when an assistant blocks, and whether a CI credential may block. #assumption: an assistant's write is recorded as its other writes are; Automation Service holds `issue:write` so it may (TP-118, TP-127) | B3 |
| OQ12 | "History records each change": does entering Done record `issue.unblocked`? #assumption: yes (TP-114) | B3 |
| OQ13 | Exclude on an issue in a cut or closed release. #assumption: refused (`release-frozen`) and unchanged (TP-090) | B3 |
| OQ14 | An issue whose stack is archived. 036 may forbid archiving a stack that holds live issues, so the table's "stack is archived: nothing" may be unreachable. #assumption: TP-082 asserts only that no 5xx and no inclusion happen if it is reached | B3 |
| OQ15 | The **+** on In release. #assumption: none is offered (nothing is created as done; TP-031) | FE2 |
| OQ16 | The stack chip shows "when the project has two or more stacks": active only, or archived too? #assumption: active (TP-142) | FE1 |
| OQ17 | Files with no owner in the plan: the picker (`BoardPicker.tsx`, `WorkTablePage.tsx`) for TP-015; the board query invalidation in `issues.ts` for TP-095 (FE2 owns `issues.ts`); the schema test file for TP-012; and who updates the stale web and package tests (§7). #assumption: FE1 and FE2 and T1 own the stale tests in the files they change; B2 adds `Schema/BoardMarksSchemaTests.cs`. The plan's FE1, FE2 and B2 blocks should say so | plan owner |
| OQ18 | Supported browsers, `[TBD]`; the walk uses one desktop Chrome | product owner |
| OQ19 | The spec's `## Data flow` writes the move body as `{columnId}`; the contract field is `toColumnId`. #assumption: the contract is right and every row uses `toColumnId`; the spec text is a slip for its owner | spec owner |
| OQ20 | A CLI `--stack` with a column that is not In release. #assumption: refused before any request, saying why | T1 |
| OQ21 | AC9 says issues in a cut release "are not on the board", and that one moved back to Working stays in the release. The listing rule hides DONE-kind cards only. #assumption: the Working card is listed in Working with `releaseState` IN (TP-042, TP-076) | owner |
| OQ22 | B3's gate filter (plan B3) runs `BoardSeed`, `NewIssueStatus`, `ReleaseMove`, `CloseGuardBoard` and `Block`, not `ColumnConfig` or `BoardMove`; TP-146 and TP-147 (the role refusals) are B3's behaviour. #assumption: B4's run of the whole folder proves them; the plan's B3 gate may add `.Acceptance.Board.ColumnConfig` | plan owner |

Cross-feature note: F5 (pull request moves a card) and F8 (the cut button) bind to the `IN_REVIEW` and `DONE`
roles and to the group head. No row here asserts what they will do. A later feature that adds a path moving a
status must add a row to TP-097–TP-101 and TP-105, because the guard must bind it too.

## 13. Review

| Check | Result |
|---|---|
| Scope closed: every AC1–AC15 in exactly one of in / out / deferred | pass: all in scope; deferred items (§3) are sub-questions of AC2, AC7, AC8, AC12 planned on an assumption |
| Every AC and every journey traced | pass: the matrix; AC1–AC15 each have at least one row, J1–J4 are TP-001–TP-004 with a walk in TP-005–TP-007 |
| Every `existing` / `detected` claim cites a path read this session | pass: §6, §7 and the rows cite files read on 2026-12-20; line numbers from `grep -n` and reading |
| Every executor resolves | pass: `qa-api-dotnet`, `be-dotnet`, `fe-react`, `tooling-engineer`, `qa-test-case-designer`, as the plan's own task blocks name them; suite names `Tcms.IntegrationTests`, `Tcms.ContractTests` |
| Every Q1 row names a class listed in plan task Q1 | pass: `BoardSeedTests`, `NewIssueStatusTests`, `ReleaseMoveTests`, `CloseGuardBoardTests`, `BlockTests`, `BoardListingTests`, `BoardMoveTests`, `AssistantBoardTests`, `ColumnConfigTests` |
| Every `#assumption` is an open question | pass: OQ1–OQ22 |
| Ready and Done are checkable by looking | pass |
| Gaps found in the basis | OQ1, OQ2, OQ19 (spec against contract); OQ17, OQ22 (plan against its own file list and gate filters); R-09 (stale old-seed tests) |
