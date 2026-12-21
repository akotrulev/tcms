# 038 — Cards follow pull requests — plan (2026-12-20)

**Goal:** A pull request that names an issue moves its card to In review when it opens and into the
issue's stack's open release when it merges. A Manager connects each GitHub repository once; the issue
shows its pull requests and a branch name to copy; a merge that cannot reach a release leaves the card
marked for a person. Spec: `docs/specs/2026-12-20-cards-follow-pull-requests-design.md` (system plan
024, F5).

**Status:** C1, B1, TD1, TD2, Q1, B2, B3, T1, FE1, G1 and DOC1 built: the contract, `V23`, the entities, the test plan and cases, the 580 acceptance tests, the connection endpoints and signed-delivery receiver, the Tracker's handler (links, moves, the waiting mark), the CLI and MCP reads, the screens, the whole-set run (G1; D27) and the documents (DOC1; D28: the new guide `areas/pull-requests.md` (AREA-012), the `docs/features.md` section, the KB's index, overview, glossary and active context, and `docs/deliveries/038-cards-follow-pull-requests.md`). The integration suite is **5355 passed, 8 failed**: the eight Q1 tests of D17, D20 and D27 stay red and are listed in the delivery note as tests awaiting a rewrite. Backend and frontend branch coverage 92.3% and 88.1%; the telemetry smoke finds both spans and both counters. **Built but unverified:** no real GitHub delivery has reached the product (H1); an epic's page and a story's page in a browser (RTL only); the `NEEDS_STACK` and `MOVE_NOT_ALLOWED` banners in a browser; dark theme; the Copy buttons on a real clipboard; the guide's screenshots (pending, the lab serves `master`). Next: H1, which files the plan.

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC21. UI journeys J1–J3 are proven by
Vitest + RTL journey tests in FE1 and walked by hand on the local stack in G1 with a sample-payload
sender, not by a browser e2e suite (D4).

---

## 1. What already exists, and what is missing

Read on the default branch (`master`, `76ca5252`) on 2026-12-20, where the .NET backend is `backend/`.
Stacks and releases (plan 036), and status roles, the release effect and the new board (plan 037), are
not on it yet.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A repository GitHub can report on | `project_repository` holds name, URL, default branch (`backend/src/Tcms.Project/Persistence/ProjectRepo.cs`, `ProjectRepoService.cs`); 036 adds `stack_id` | A connection with a secret and a hook address | C1, B1, B2, FE1 |
| An anonymous, signed endpoint | Only `/api/v1/auth/**` and health are public (`backend/src/Tcms.Auth/PublicRoutes.cs:17`) | One more public route that checks a signature | B1, B2 |
| Finding the company before any session | `api_token_lookup` and `membership_invitation`, on the ERD §0.1 exception list (`docs/specs/2026-07-30-tcms-erd.md`) | The same for a hook id | B1 |
| Sealing a secret | `backend/src/Tcms.Integration/SecretCipher.cs` | — | B2 |
| Two modules talking | `backend/src/Tcms.Tenancy/Outbox/OutboxEvents.cs:9`; `Tcms.Integration` references no tracker code | One event type | B2, B3 |
| Moving a status with no person | `Tcms.Tracker/Workflow/TransitionService.cs:36` needs a user with `issue:write`; `TrackerAudit.Record` takes a non-null user (`Tcms.Tracker/TrackerAudit.cs`) | An automation path; a null actor, which `audit_event` already allows | B3 |
| Pull requests on an issue | One hand-typed link, `issue.pr_url` (`Tcms.Tracker/Issues/IssueViews.cs:75`, `frontend/src/features/tracker/TaskPanels.tsx:263`) | Linked pull requests, a branch name, the waiting mark | B1, B3, FE1, T1 |
| The mark on a card | 037's card carries Blocked only | `mergeWaiting` | C1, B3, FE1 |
| Company export knows every table | `backend/src/Tcms.Provisioning/ExportTables.cs`, redactions beside it | Classify three new tables, drop the secret | B1 |
| Demo data shows every screen | `backend/src/Tcms.Server/Seeding/DemoBoardSeeder.cs` | Linked pull requests and one waiting issue | B3 |
| Trying it without GitHub | — | A sample-payload sender | B2 |

## 2. The rules the tasks implement

The spec's `## Data flow`, `## Error handling` and `## API surface` are the rules. Restated here because
several tasks enforce one each.

**Naming.** A key of the connected project (`KEY-n`, any case, with no letter or digit touching it) in
the title or head branch **delivers**; in the description it delivers right after `close|closes|closed|
fix|fixes|fixed|resolve|resolves|resolved` (optional `:`), else it **mentions**. Title starting
`Revert "` → every reference mentions.

**Effects**, only when a delivering link is new, changes state or is removed. An epic is never moved.

| Change | Effect |
|---|---|
| Opened, reopened, ready | status kind not DONE → `IN_REVIEW` role; mark cleared |
| Opened or reopened as draft | status kind NOT_STARTED → `WORKING` role; mark cleared |
| Converted to draft | in `IN_REVIEW`, no other delivering ready → `WORKING` |
| Closed unmerged, or reference removed | another delivering ready → nothing; else a held merge and none open or draft → complete; else in `IN_REVIEW` → `WORKING` |
| Merged into the default branch | another delivering open or draft → set `merge_held`, nothing else; else complete |
| Merged elsewhere | a held merge and none open or draft → complete; else nothing |

An open or draft link from a fork moves nothing and holds nothing back; a fork's merge counts. Completing
clears every `merge_held` of the issue, so a merge that has had its effect never completes it again. A
merged link is kept when the key is edited out.

**Complete**, in order:
1. Epic, or in a release and `DONE`, or another DONE-kind status → nothing.
2. Stack = the issue's; else the repository's if active; else the only active stack. Set it on an
   untagged issue, also when a later rule waits.
3. Unless already `DONE`: the workflow lists the move, else wait `MOVE_NOT_ALLOWED`.
4. Unless already `DONE`: review-to-close on, `authorMayApproveOwnWork` off and an assignee → wait
   `NEEDS_SECOND_PERSON`.
5. In a cut or closed release → move to `DONE`. No stack and the project has an active stack, or the
   issue's stack archived → wait `NEEDS_STACK`. Else move to `DONE` (037's release effect), or include
   when already `DONE`.

**Mark:** `issue.merge_waiting`, cleared by the mover on entering any DONE-kind status, by include, and
by a delivering link opening.

**Order and repeats:** an event whose `updated_at` is older than the link's is ignored.

**The event** (`OutboxEvents.PullRequestChanged = "integration.pull_request_changed"`): `projectId`,
`repositoryId`, `repository` (`owner/name`), `number`, `url`, `title`, `baseBranch`,
`intoDefaultBranch`, `fromFork`, `authorLogin`, `state`, `updatedAt`, `references[{issueKey, delivers}]`.
Each module declares its own record of it.

**Refusals on the delivery route:** `404` unknown hook, `401` bad or missing signature (stamp
`last_refused_at`), `413` over 5 MB, `415` not JSON, `400` signed but unreadable, `200` ping, `202`
otherwise. Connect and disconnect: `project:settings`; `404` for another project's repository.

**Branch name:** key lower-cased, `-`, title lower-cased with runs outside `a-z0-9` as one `-`, trimmed,
60 characters in all; the key alone when nothing is left.

## 3. Files and the task that owns each

| Tree | Files | Task |
|---|---|---|
| contract | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` | C1 |
| backend | `db/migrations/V23__pull_requests.sql`; scaffolded `Tcms.Integration/Persistence/GitHubConnection*.cs`, `GitHubHookLookup*.cs`, `Tcms.Tracker/Persistence/IssuePullRequest*.cs`, `Issue*.cs`; `Tcms.Http/Contract/ContractModels.g.cs`; `Tcms.Auth/PublicRoutes.cs`; `Tcms.Provisioning/ExportTables.cs` and its redactions; `Tcms.Server.UnitTests/ContractStubEndpointsTests.cs`; `docs/specs/2026-07-30-tcms-erd.md` | B1 |
| backend | `Tcms.Integration/GitHub/GitHubConnectionService.cs`, `GitHubConnectionEndpoints.cs`, `GitHubHookEndpoints.cs`, `GitHubDeliveryReceiver.cs`, `GitHubSignature.cs`, `PullRequestReferences.cs`; `IntegrationOptions.cs`, `IntegrationTelemetry.cs`, the service registration; `Tcms.Tenancy/Outbox/OutboxEvents.cs`; `tests/Tcms.Integration.UnitTests/GitHub/`; `scripts/github-hook/send.py` | B2 |
| backend | `Tcms.Tracker/PullRequests/PullRequestHandler.cs`, `PullRequestRules.cs`, `BranchName.cs`; `Workflow/TransitionService.cs`, `ITransitionService.cs`, `Releases/ReleaseMembership.cs`, `TrackerAudit.cs`, `TrackerTelemetry.cs`, `TrackerServiceCollectionExtensions.cs`, `Issues/IssueViews.cs`, `Boards/ProjectCards.cs`, `BoardViews.cs`; `Tcms.Server/Seeding/DemoBoardSeeder.cs`; `tests/Tcms.Tracker.UnitTests/PullRequests/` | B3 |
| packages | `packages/cli/src/reads.ts`; `packages/mcp/src/reads.ts` | T1 |
| frontend | `src/features/settings/RepositoriesSettingsPage.tsx`, `GitHubSetupDialog.tsx` (new); `src/features/tracker/TaskPanels.tsx`, `IssueDetailPage.tsx`, `PullRequestsPanel.tsx` (new); `src/features/board/BoardCardFace.tsx`; `src/api/queries/github.ts` (new), `keys.ts`, `index.ts`; `src/lib/labels.ts` | FE1 |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running. One gate at
a time.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Integration.UnitTests                             # one project per call (MSB1008)
dotnet test tests/Tcms.Tracker.UnitTests
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.PullRequests."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*PullRequestRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**Telemetry.** Spans `integration.github_delivery` and `tracker.pull_request`; counters
`tcms.integration.github_deliveries` and `tcms.tracker.pull_request_moves`, each tagged `outcome`. No
secret, hook id, branch, title or login on a span, metric or log line. G1 runs the telemetry smoke
(`deploy/local/smoke.sh`).

**What a halfway stop leaves:** after C1 the generated types have fields nothing serves. After B1 the
new endpoints answer `501` and issues carry no pull requests. After B2 deliveries are accepted and
queued, and nothing moves. After B3 cards move; no screen shows it until FE1, so a repository can only be
connected through the API.

## Decisions

**D1 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D2 — Gates run locally.** `CLAUDE.md`'s standing directive since 2026-12-16. Cost: none.

**D3 — Q1 is written in `backend/tests/Tcms.IntegrationTests/Acceptance/PullRequests/`** (NUnit,
Testcontainers, `TcmsAppFactory`), and drains the outbox itself with
`OutboxDispatcherService.RunOnceAsync`. Cost: none.

**D4 — No browser e2e suite**; J1–J3 are RTL journey tests in FE1 plus a manual walk in G1 (plan 034 D6).
Cost: the dialog's copy buttons are proven on jsdom until the walk.

**D5 — The gate task is `fe-react`**, as plan 036 D5. Cost: G1's prompt carries the backend traps.

**D6 — Plan 037 lands first.** It takes `V21` and `V22`; this plan takes `V23`. B1 stops with
`PLAN_QUEUE: BLOCKED plan 037 not landed` if `backend/db/migrations/V22__board_seed.sql` does not exist.
Cost: F5 is not built beside F4.

**D7 — Until the task that implements them, B1 answers `501 not-implemented`** for the four new
operations. The new issue and card fields are served empty (`[]`, null), with `branchName` null-free as
the key alone, and named in As built as B3's. Cost: none.

**D8 — The delivery route is public from B1**, so a test reaches the stub rather than a `401`. A stub
reads nothing. Cost: none.

**D9 — The waiting mark is on the issue; the links are their own table with no foreign key to the
connection.** Disconnecting keeps history. Cost: a link can name a repository no longer connected.

**D10 — H1 sits below DOC1** and keeps the plan in `docs/plans/` until a person has seen a real delivery
move a card. Cost: the plan is filed by H1, not DOC1.

**D11 — The tasks form one chain.** `CLAUDE.md`: work is sequential. Cost: wall-clock.

**D12 — C1 (2026-12-21) touched two files outside §3's contract row:** `frontend/src/api/types.ts` (aliases
`GithubConnection`, `GithubConnectionSecret`, `IssuePullRequest`, `PullRequestState`, `MergeWaitingReason`, which the
frontend fixtures import from) and `frontend/src/features/board/cardMove.test.ts` (its own card factory needed
`mergeWaiting: null` to typecheck). Plan reading: only `schema.d.ts`, `fixtures.ts` and `contractBodies.ts` on that side.
Built reading: `tsc -b` is the frontend gate and fails without both. FE1 imports the aliases rather than re-adding them.
Cost: none.

**D13 — B1 (2026-12-21): entity names are `Github*`, not `GitHub*`.** Plan reading (§3): `GitHubConnection*.cs`,
`GitHubHookLookup*.cs`. Built reading: `tools/scaffold.sh` derives the class from the table name, so the types are
`GithubConnection` and `GithubHookLookup` (the contract's schemas are `GithubConnection*` too). B2's service, endpoint and
receiver files keep the `GitHub` prefix §3 gives them. Cost: two spellings in one module.

**D14 — TD1 (2026-12-21): T1's gate names a file that does not exist.** Plan reading: `npx vitest run --root cli
src/reads.test.ts`. Built reading: `packages/cli/src/` has no `reads.test.ts` (the CLI's `issue show` and `board show`
tests are in `src/main.test.ts:435`, `:990`, `:1027`; only `packages/mcp/src/reads.test.ts` exists), so Vitest would
exit red on "no test files found" before T1 ran a test. T1's task block and prompt now name `src/main.test.ts`. Cost: none.

**D15 — TD2 (2026-12-21): the state table has six second-link columns and the fork is its own grid.** Plan reading
(TD2's bullet, plan §2): every change × status × a second link none, open, draft, merged × fork. Built reading: the
second link has six values (none, open, open **from a fork**, draft, merged with its effect applied, a merge **held**)
because the spec's "an open one from a fork never holds another back" and "a held merge" each change an outcome; a
fork **as the changing pull request** is a separate grid (W-S8) because it changes the effect rather than the context.
The grids are run as parameterised cases (027–034), not one case per cell. Cost: ≈ 250 manual runs if every cell is
walked; Q1 is expected to automate each cell as a `TestCase` row, and the P1 core is the `N` column and the
`H` column.

**D16 — Q1 (2026-12-21): the helper drains one company, and a few cells are staged differently from the case table.** Plan reading (D3 and Q1's prompt): call
`OutboxDispatcherService.RunOnceAsync` after each delivery; W-C names Core 1.0.0 for S4 and an Arc project for S2. Built reading: `OutboxDrain.CompanyAsync` runs the
same dispatcher's per-company pass until a pass delivers nothing, because `RunOnceAsync` visits every company of the shared database, is slow, and moves other fixtures'
`tracker.issues_changed` rows that the Board tests count while they run; `OutboxDrain.EveryCompanyAsync` (the plan's reading) is used only where two companies must be
drained together (the AC21 twin). S4 is staged as Yard with Frontend archived and the repository's own stack the archived Main, so the one active stack is Backend and the
literal `Core 1.0.0` is `Backend 1.1.0`; S2 is a Solo project with extra stacks Alpha (archived under the issue) and Beta, so that Main and Beta stay active and no stack is
named. Cost: B3 must serve the per-company pass (it is the same dispatcher) and the two staged cells read the same rule as the table.

**D17 — B2 (2026-12-21): six Q1 tests in `GitHubConnectionTests` expect what the platform refuses; they stay red.** Plan reading (Q1's
W7 table, TP-004): `ManagerAssistant` lists, connects and disconnects (`200`, `200`, `204`) and `Ci` is refused `403`. Built reading: an assistant's token carries
the Agent role (`AssistantService` mints `Role.AgentId`), `PermissionEvaluator.CappedToTokenAsync` drops every key that role lacks, so a Manager's assistant
holds no `project:settings` and gets `403` on all three. The roles spec says the same (§A3 notes: an agent cannot do what a contributor cannot, `project:settings` named) and so does the feature
spec's AC2 ("a Member, an assistant and a CI credential are refused"). The `Ci` credential of `BoardWorld` is an Automation Service pinned to Yard, and the test connects
a repository of the `SLO` project: a pinned token reaches no other project (`PermissionEvaluator` line 100), so the answer is `404`, not `403`; on Yard it would
be `403` (reasoned, not run). The six: `Should_AnswerTheStatusOfW7_When_AnActorTriesAnOperationOnAConnectedRepository` for `("ManagerAssistant", list|connect|disconnect)` and
`("Ci", list|connect|disconnect)`. Left red and read-only. Fix for G1 or a test task: `ManagerAssistant` → `403`, and stage the `Ci` rows on Yard (or expect `404`). Cost: six reds in the B2 filter.

**D18 — B2 (2026-12-21): one new row in `ContractConventionTests.Pairing.cs`'s `DivergenceByDecision`.** Plan reading (B1's As built): `Tcms.ContractTests`'
`Should_NameTheSameMembers…` goes green when B2 serves the operations, with `DivergenceByDecision` holding nothing new. Built reading: the contract declares a JSON body for
`receiveGithubDelivery` and the handler reads the raw bytes, not a type, so the test reported "declares a JSON body and the handler reads no type". Binding a
type would parse the body before the signature is checked, which the receiver must not do; so `["POST /hooks/github/{hookId} (request)"]` is recorded with its reason. Cost: one row.

**D19 — B2 (2026-12-21): files outside §3's B2 row.** Plan reading (§3): the six `GitHub/` files, `IntegrationOptions.cs`, `IntegrationTelemetry.cs`, the registration and
`OutboxEvents.cs`, plus unit tests and `send.py`. Built reading, each for a reason a test or a rule forced: (1) **`IntegrationOptions.cs` is untouched**: the public base URL is read from
`IOptions<InvitationOptions>` (`Tcms.Identity`, the way `UploadLinkService` reads it), because a second setting for the same origin would be an unset knob; (2) **`Tcms.Auth`**:
`TcmsAuthenticationMiddleware` no longer authenticates a request under `PublicRoutes.GithubHooks` (`PublicRoutes.IsGithubHook`), because a presented session that fails is `401` on any
route and Q1's TP-025 test sends a garbage bearer to a signed delivery and expects it judged by the signature alone; `PublicRoute.Of` and `PublicRouteLimitMiddleware` template the
span's `url.path` to `/api/v1/hooks/github/{hookId}`, so the hook id stays out of the request span (the TP-157 no-leak test); (3) the event's `state` is the contract's
`PullRequestState` enum, because `ContractEnumTests` refuses a second server spelling of a contract enum; (4) extra types `PullRequestPayload`, `PullRequestChanged`, `DeliveryRequest`,
`DeliveryOutcome`, `GitHubConnectionWrite`, and the two entity behaviour partials; (5) stale pins moved: `Tcms.Server.UnitTests/MigrateVerbTests` (22 → 23 scripts) and
`Tcms.Tenancy.UnitTests/TcmsMigratorTests` (V1–V22 → V1–V23), which B1's migration left red, and `Tcms.IntegrationTests/Auth/EndpointAccessTests`' `DeliberatelyPublic` gains `/hooks/github/{}`
with its reason; (6) `Tcms.Auth.UnitTests` rows for the templated route and `IsGithubHook`. Cost: a change to the authentication middleware in a module the plan did not name.

**D20 — B3 (2026-12-21): two Q1 tests expect what the platform or the spec does not do; they stay red.** (1) `IssuePullRequestReadTests`
`Should_ServeThePullRequest_When_TheReaderCanReadTheIssue("Ci")`: plan reading, the `Ci` credential reads an issue of the Solo project `SLO`; built
reading: `Ci` is an Automation Service credential pinned to Yard (`BoardWorld`), a pinned token reaches no other project, so the answer is `404` (the same
cause as D17's second half; reasoned, not run on Yard). (2) `SeveralPullRequestTests` W-S8 `WS8 fork MergedElsewhere · In review × H → →D`: plan reading
(TD2's table), a ready fork pull request open when the partner merges holds the partner's merge, so the fork's later merge elsewhere completes the issue;
built reading: spec and plan §2 say an open or draft link from a fork "holds nothing back", so the partner's merge completes at once, the person's move
back to In review follows, and the fork's merge elsewhere has no held merge to complete (the card stays In review). The same arrangement for a non-fork changer
(WS7 × H) is green. Fix for G1 or a test task: stage the held merge with a non-fork pull request, or expect `=`. Cost: two reds in B3's filter.

**D21 — B3 (2026-12-21): an equal `updated_at` is a repeat, not only an older one.** Plan reading (§2, spec `## Error handling`): "an event whose `updated_at` is
older than the link's is ignored". Built reading: `Should_IgnoreOlderTreatEqualAsARepeatAndApplyNewer_When_OpenedFollowsAClosedAtTen` (TC-PRS-052) expects a
different state at the same second to be ignored, so the handler ignores an event whose `updated_at` is not newer than the stored link's (`>=`). The test names the
rule, so the spec's wording is the one that is short. Cost: two real changes inside one second apply in arrival order only when their stamps differ.

**D22 — B3 (2026-12-21): a move by automation writes one history row; the stack and release it chose travel in it.** Plan reading (§2, AC18): the audit trail
records each move; the mover's person path also writes `issue.stack_set`, `issue.release_targeted` and `issue.release_included` rows. Built reading:
`Should_WriteOneLinkOneMoveAndOneMembership_When_EachDeliveryIsRepeatedThreeTimes` and the opening test count the audit rows about the issue (one per move), so an
automation move writes `issue.moved` with `stackId`, `releaseId` and `included` in its `changes`, and no separate placement rows; a stack set without a move
(a wait) and an include of an issue already Done still write `issue.stack_set` / `issue.release_*`. Links write `issue.pull_request_linked`, `_changed` and
`_unlinked` against the link's own id, the wait writes `issue.merge_waiting` (reason in `changes`), a refused move `issue.move_refused`; every row has a null actor
user and token. Cost: a person reading history sees the placement of an automated Done inside the move.

**D23 — B3 (2026-12-21): files outside §3's B3 row.** Plan reading (§3): `PullRequestHandler.cs`, `PullRequestRules.cs`, `BranchName.cs`, the mover, audit,
telemetry, registration and view files, `DemoBoardSeeder.cs`, `Tcms.Tracker.UnitTests/PullRequests/`. Built reading, each for a reason: (1) `PullRequestChanged.cs`
(the Tracker's own record of the event, plan §2) and `Persistence/IssuePullRequest.Behaviour.cs` (the link's writers); (2) `Persistence/Issue.Behaviour.cs`: `MoveTo` and
`Place` take a nullable actor and clear `merge_waiting` (on a DONE-kind target; on an include), plus `WaitForMerge` and `ClearMergeWaiting`; (3) `IPullRequestSeed` /
`PullRequestSeed`, a public seam the host's `seed-demo-data` writes demo links and the mark through (033 D25), because the link factory is internal; so
`DemoBoardSeeder` takes an `IPullRequestSeed` and three `Tcms.Server.UnitTests` fixtures that build it changed (`DemoBoardSeederTests`, `DemoWorkspaceSeederTests`, `ContentWorld`);
(4) **`Tcms.Integration/GitHub/PullRequestPayload.cs`, B2's file**: a link that is not an absolute `http(s)` address is refused `400` (TC-PRS-074, Q-9), which B2 left red and
B3's deliverable names; a unit row pair in `PullRequestPayloadTests`. Cost: a B2 file reopened.

**D24 — B3 (2026-12-21): four calls where the plan is silent.** (1) A closed link taken out (key edited out) has no effect: its closing already had one, and
re-applying "in `IN_REVIEW` → `WORKING`" would undo a person's move; a link first seen already closed likewise changes nothing. (2) A link that stops delivering
(a title edit leaving the key as a mention) counts as removed, and one that starts delivering as new (TC-PRS-048). (3) Completing clears every `merge_held` of the issue
even when a rule then does nothing or waits (grid cell `=h`). (4) Two deliveries of one pull request are serialised by row-locking the issues they name (`FOR UPDATE`, id order)
before the links are read; a lost write throws, and the outbox retries. Cost: none.

**D25 — T1 (2026-12-21): a decision recorded in `responseCredentials.test.ts`, a file outside §3's T1 row.** Plan reading (§3, C1): the contract change needs no test edit. C1's
`GithubConnectionSecret.secret` is a credential-shaped string in a response schema, so `packages/client`'s `responseCredentials.test.ts` was red (the packages job of `ci.yml`
would have been). Built: one `BY_DECISION` entry for `GithubConnectionSecret.secret`, with the spec's reason (one-time, own type, only `connectGithub` serves it); the assertion is
untouched. Cost: none.

**D26 — FE1 (2026-12-21): the banner informs and the right-hand panel acts; the old pull request panel moved; the second-person sentence carries T1's meaning.** Plan reading (spec S2/J3): the banner
"says why" and J3 step 2 reads "**Add to release** (after picking a stack for `NEEDS_STACK`)"; §3 names `TaskPanels.tsx` for FE1. Built: (1) the banner is text only — **Stack** and the release
control (**Target** / **Move in**) already sit in the issue's "Stack and release" panel and a second pair of buttons would be a second write path for one act; (2) `TaskPanels`' `PullRequestPanel`
(`Task.PullRequest`, task-only, `prUrl`-gated) is deleted and its job is the new panel's hand-reported row (`IssueDetail.PullRequests.Reported`), which also serves a story; (3) the spec's
`NEEDS_SECOND_PERSON` text says "somebody other than the assignee has to add it" and T1's `mergeWaitingSentence` says the project requires review to close: the banner reads "…the project requires review
to close, so somebody other than the assignee has to add it." so it keeps the spec's words and T1's reason. Cost: none; a reviewer who wants a button in the banner adds one over `useUpdateIssue`.

**D27 — G1 (2026-12-21): the eight Q1 reds stay red; the coverage base in G1's gate is the wrong commit.** (1) Plan reading (G1's deliverable "locally green", the Definition of Done's "all green"): every
test of `Acceptance/PullRequests/` passes. Built reading: 572 of 580 pass; the eight that do not are D17's six (`ManagerAssistant` holds no `project:settings` because its token carries the Agent role, which the
roles spec §A3 and the feature spec's AC2 both withhold it from; the `Ci` credential is pinned to Yard and the test connects a repository of `SLO`) and D20's two (`Ci` reading an issue of `SLO`; W-S8's fork
merged elsewhere, which the spec's "a fork holds nothing back" resolves to `=`, not `→D`). G1 re-read each against the spec and the roles matrix and still believes the tests wrong, not the code; a Q1 test
believed wrong stays red and is not edited, so the integration suite closes at 5355 passed, 8 failed, not "all green". Fix for a test task: `ManagerAssistant` → `403` on all three, the `Ci` rows staged on Yard (or `404`), W-S8's cell
`=`. Cost: eight reds in the nightly `tests.yml` until a test task rewrites them. (2) Plan reading (G1's gate): the coverage and frontend include lists come from `git diff $(git log --diff-filter=A --format=%h -1 -- docs/plans/038-…md) HEAD`. Built reading: that commit
is `21611404`, the plan's file being added **before** plans 036 and 037 merged, so the diff holds every file those two changed (several hundred) and the floor would be measured over code this plan did not write. The base used
is `f0bf2e63`, the merge of 037, which is also `master`'s tip and the first commit after which only 038's tasks landed. The frontend list is the same diff, minus tests and the generated `schema.d.ts`. Cost: none; a later plan
that copies G1's gate line should use its own merge base.

**D28 — DOC1 (2026-12-21): a new guide, not the work guide; the screen is Code repositories; the repository-stack text changes in another guide.** (1) Plan reading (DOC1's deliverable): "the work-area guide in `docs/business-model/`". Built reading: `work.md` (AREA-007) and `boards.md` (AREA-011) are both at the 2,500-word limit, and
037 DOC1 split boards from work for the same reason, so the pull request content is `areas/pull-requests.md` (AREA-012), linked from boards' See also; the work guide is unchanged. (2) Plan reading (H1, the spec): "Settings → Repositories". Built reading: the screen is **Settings** › **Code repositories** (`nav.ts:452`); the guide and H1's prompt use that label.
(3) Plan reading: DOC1 documents new behaviour. Built reading: `areas/stacks-setup.md` said a repository's stack is "a hint nothing reads yet" (its Q2), and `docs/features.md` said "a hint only"; the code now reads it (`PullRequestRules.StackFor`), so both were updated in place and Q2 was reworded, not renumbered. Cost: none.

## Answered questions (2026-12-20)

No direction question was asked; the spec's `## Defaults taken` and `## Engineering calls` record the
calls. None arose while writing this plan.

## Open questions

None.

## 5. Tasks

### C1 — the contract: connections, the delivery route, pull requests on an issue

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: `listGithubConnections`,
`connectGithub`, `disconnectGithub`, `receiveGithubDelivery` (`security: []`); `GithubConnection`,
`GithubConnectionSecret`, `IssuePullRequest`, `PullRequestState`, `MergeWaitingReason`; `pullRequests`,
`branchName`, `mergeWaiting` on `Issue`; `mergeWaiting` on the board card. Both TypeScript copies
regenerated; both fixture factories build the new shapes.
**Depends on:** —
**Budget:** ~100k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`, plan §2
8k; `openapi.yaml`'s repository, issue and board sections ~22k; fixtures and `contractBodies.ts` ~8k;
edits, regenerated copies, read-back 14k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`.
Do not run the unfiltered suites.

- Every new schema and inline object has its `required` array. The delivery route's body is a free-form
  object; it lists `200`, `202`, `400`, `401`, `404`, `413`, `415` and no bearer security.
- **Not in C1:** server code (B1–B3), call sites (T1, FE1).
- **As built (2026-12-21):** the four operations are in `docs/specs/openapi.yaml` after
  `deleteProjectRepository` (`/projects/{projectId}/github-connections`, `…/repositories/{repositoryId}/github-connection`,
  `/hooks/github/{hookId}`); the five schemas sit beside `ProjectRepository`; `Issue` and `BoardIssueCard`
  carry the new fields, all in `required` (`mergeWaiting` nullable). Calls the plan left open: `GithubConnection.lastDeliveryAt`
  is nullable (a fresh connection has none, as the spec's data model says); `disconnectGithub` answers an idempotent
  `204`; `connectGithub` answers `201` then `200`, both with `GithubConnectionSecret`; the delivery's `X-GitHub-Event` and
  `X-Hub-Signature-256` are required header parameters; its `401` is bodiless, `413`/`415` carry `Problem`, `400`/`404` reuse
  `BadRequest`/`NotFound`. `branchName` is a plain required string (never null). No new schema keyword, so
  `contractBodies.ts` is untouched in both copies. Regenerated with `npm run gen:api` (both); both fixtures gained the new fields
  on `issue`/`anIssue` and the card, plus factories `issuePullRequest`/`githubConnection`/`githubConnectionSecret` (packages) and
  `anIssuePullRequest`/`aGithubConnection`/`aGithubConnectionSecret` (frontend). Outside the file list (D12): `frontend/src/api/types.ts`
  (five aliases) and `frontend/src/features/board/cardMove.test.ts` (`mergeWaiting: null` on its local card factory, which
  `tsc -b` refused). Gate: `npm ci`, `npm run build -w @tcms/client`, then `contractPairing`, `shapesContract`, `citedFiles` →
  3 files, 13 tests passed; also `npm run build` in `packages/` and `npx tsc -b` in `frontend/` clean, `contractExchange` +
  `retiredKeys` (packages) and `contractDoubles` (frontend) passed. Coverage: no logic written, so no floor applies.
  Built but unverified: no server answers any of it yet.

### B1 — V23, scaffold, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V23__pull_requests.sql` applies after `V22` and adds
`github_connection` and `issue_pull_request` (company first, forced RLS), `github_hook_lookup`
(instance-level, on the ERD §0.1 list) and `issue.merge_waiting`. `Tcms.slnx` builds with the
regenerated models; the four new operations answer `501`; the export tests pass with the secret dropped.
**Depends on:** C1.
**Budget:** ~130k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k; plan §2, spec `## Data
model` 8k; `V1`'s RLS and `api_token_lookup` blocks, `V22`'s grants ~10k; `ExportTables.cs` and
redactions, `PublicRoutes.cs`, files building the issue and card shapes ~20k; migration, scaffold diff
8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy.|FullyQualifiedName~.Provisioning.Export"`.
No new branching, so no floor here. Do not run the unfiltered suite.

- First: if `backend/db/migrations/V22__board_seed.sql` is missing, stop with
  `PLAN_QUEUE: BLOCKED plan 037 not landed` (D6).
- Entities through `tools/scaffold.sh`, never by hand.
- **Not in B1:** behaviour (B2, B3).
- **As built (2026-12-21):** `V23__pull_requests.sql` adds `github_connection`, `github_hook_lookup` (no RLS),
  `issue_pull_request` (both forced `company_isolation`, byte-identical predicate) and `issue.merge_waiting`; no
  `GRANT`, `ALTER DEFAULT PRIVILEGES` gives `tcms_app` its rights. Scaffolded with `tools/scaffold.sh`: `Tcms.Integration/Persistence/`
  `GithubConnection*.cs`, `GithubHookLookup*.cs` (the scaffold's casing is `Github`, not §3's `GitHub`: B2 uses
  `Persistence.GithubConnection`, `GithubHookLookup`; its own folder `GitHub/` is unaffected, D13), `Tcms.Tracker/Persistence/IssuePullRequest*.cs`;
  `Issue` gained `MergeWaiting { get; private set; }` and **no behaviour partial exists yet** for any of the three new
  entities: B2/B3 add `*.Behaviour.cs` factories. Contract models regenerated. Four operations answer `501` through the
  automatic `ContractStubEndpoints`, no code per stub. `Tcms.Auth/PublicRoutes.cs` gained `GithubHooks = "/api/v1/hooks/github"`
  (`StartsWithSegments`: `/hooks/githubx` stays closed); `Tcms.Auth.UnitTests/AuthSurfaceTests` covers it. Export: `github_hook_lookup`
  excluded `CREDENTIAL_ONLY`, `github_connection` walked with `secret` dropped (`ExportRedactions`), `issue_pull_request` walked by catalogue.
  ERD §0.1 row for `github_hook_lookup` added. Counts that moved on purpose: `SchemaConventionTests` policies 111 → 113, instance-level
  tables 15 → 16; the table lists of `TcmsModelTests`, `TrackerRegistrationTests` and `IntegrationRegistrationTests`. Served empty
  by `IssueViews` and `ProjectCards`: `pullRequests` `[]`, `mergeWaiting` null, `branchName` the key lower-cased (no title yet):
  **B3 fills all three** and the branch-name rule. Gate: ContractGen run, `dotnet build Tcms.slnx` 0 warnings, `dotnet format --verify-no-changes`
  clean, `Tcms.ContractGen.Tests` 23 passed, `Tcms.Server.UnitTests` ContractStub|ContractDocument 4 passed, `Tcms.IntegrationTests`
  Schema|Tenancy|Provisioning.Export 218 passed. Outside the gate: `Tcms.ContractTests` is **red on 3 tests**
  (`Should_ServeTheOperation…`, `Should_AccountForEveryOperation…`, `Should_NameTheSameMembers…`) because the four operations are
  stubs: expected, green when B2 serves them (the last also needs `DivergenceByDecision` to hold nothing new). Built but unverified:
  no test of the stub's `501` on the hook route without a bearer; the ContractStub tests cover stubs generally. Orientation cache updated.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/038-cards-follow-pull-requests.md` has a `TP-` scenario for each of
AC1–AC21 with its executor: `qa-api-dotnet` (Q1) for every API-observable part; `tooling-engineer` (T1)
for AC20's CLI and MCP; `fe-react` (FE1) for AC1's dialog, AC18's panel, AC20's copy and J1–J3; G1's
manual walk; H1 for a real delivery. It names the harnesses and the Definition of Ready and Done.
**Depends on:** B1.
**Budget:** ~80k. Floor 25k; skill 8k; spec `## Acceptance criteria`, `## Testing`, `## Experience`,
`## API surface` ~14k; plan §2, §4 5k; harness files ~8k; plan created 3k; read-back 4k; churn ×1.2.
**Gate: none** — a document; the agent's own review is the check.

- **Not in TD1:** the cases (TD2), any test code.
- **As built (2026-12-21):** `docs/test-plans/038-cards-follow-pull-requests.md` holds 161 rows, `TP-001`–`TP-161`
  (rule 49, state 32, data 22, interaction 16, journey 15, field 15, temporal 9, concurrency 3; stamps: 102 `new`, 51
  `extend`, 8 `existing`), a traceability matrix with every one of AC1–AC21 and J1–J3 traced, and OQ1–OQ24. Executors as the
  plan names them: `qa-api-dotnet` (Q1, 108 rows), `be-dotnet` (B2 and B3 units, 18), `fe-react` (FE1 and G1's walk, 23),
  `tooling-engineer` (T1, 7), H1 (3, TP-152–TP-154), `qa-security` (TP-161, deferred, no task runs it). AC21 is TP-026 (two
  companies, a same-key twin), TP-027 and TP-028 (two projects), TP-029. Findings, none edited in the spec: T1's gate
  named a CLI test file that does not exist (D14); D3's drain `OutboxDispatcherService.RunOnceAsync` has no harness wrapper
  (Q1 builds it, OQ18); the spec's branch name can deliver a second issue when the title names another key (TP-043, OQ5);
  `listGithubConnections` is `project:settings` while S1 implies a non-Manager may read it (OQ1). Not run: no gate (a
  document). The `existing` rows were re-read this session; B1's export and contract suites were found, not run.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/038-cards-follow-pull-requests.md` holds a case for every one of
AC1–AC21 and a journey case for each of J1–J3, each citing
`docs/specs/2026-12-20-cards-follow-pull-requests-design.md AC<k>` and its `TP-` row.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k; TD1 ~5k; spec `## Data flow`, `## Acceptance criteria`, `## Error
handling` ~14k; suite created 8k; read-back 8k; churn ×1.2.
**Gate: none** — a document.

- State table over plan §2's effects (every change × status New, To do, Working, In review, Done ×
  second link none, open, draft, merged × fork); decision table over **Complete** (stack source × review
  to close × assignee × move allowed × release open or cut); reference-parsing classes (branch, title,
  each closing word, `ABC-1` inside a longer word, revert); branch-name boundaries at 60 characters.
- **Not in TD2:** automation.
- **As built (2026-12-21):** `docs/test-cases/038-cards-follow-pull-requests.md` holds 100 cases `TC-PRS-001`–`100`
  (journeys 10, rules and calculations 16, states, permissions and screens 50, connections 17, field 7; P1 75, P2 18,
  P3 7) and `docs/test-cases/038-cards-follow-pull-requests-basis.md`. Every case's Source cites
  `docs/specs/2026-12-20-cards-follow-pull-requests-design.md AC<k>` (and `## Experience` J<k> for the journeys) and its
  `TP-` row; the AC → TC, J → TC and TP → TC matrices are generated from that column: AC1–AC21 and J1–J3 each have a case
  (J1 001–003, J2 004–006, J3 007–009), and 152 of 161 TP rows map to a case. The nine with none are TP-127, TP-128,
  TP-142, TP-143, TP-159 (automated gates), TP-152–154 (H1's real delivery) and TP-161 (deferred), each with its reason
  in the suite's "Not covered" table. The state table is W-S1–W-S7 (7 changes × 5 statuses × 6 second links = 210
  cells, the draft change also Refining) plus W-S8 (a fork); the **Complete** decision table is W-C (8 stack sources × 5
  gates = 40 cells) and W-C2; reference parsing is cases 017–023; branch-name boundaries (59, 60, 61 and a cut on a
  dash) are case 025 with W-2. Questions for the author: Q-1–Q-14 (plus the test plan's OQ1–OQ24). Built but
  unverified: every expected result is from the documents, none from a run (four operations answer `501`); the state
  and Complete tables are parameterised cases (one case runs every cell of its grid), so a manual tester or Q1 reads
  a grid cell, not a case id, as the unit; cases 069 and 079–081 need E-FAULT and E-PAR. Not run: no gate (a
  document). Proof: `ls docs/test-cases/038-*`; `grep -c '^| TC-PRS-' docs/test-cases/038-cards-follow-pull-requests.md` → 100.

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/PullRequests/` holds acceptance tests
for AC1–AC21's API-observable parts, each citing its `AC<k>` and `TP-` id, each red on `501` or the
missing behaviour, over one helper that builds, signs and posts a delivery and drains the outbox.
**Depends on:** TD2 (chain), B1.
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k; TD1's rows 5k; spec `## Acceptance criteria`,
`## API surface`, plan §2 14k; `Harness/`, `Acceptance/Board/` as patterns ~22k; helper and seven classes
22k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.PullRequests."`;
every test runs and fails for its recorded reason. A compile error, a wrong URL or a `401` on the
delivery route is a wiring defect to fix here.

- Classes: `GitHubConnectionTests` (AC1, AC2); `DeliverySignatureTests` (AC3, AC21);
  `OpenedPullRequestTests` (AC4, AC5, AC7, AC8); `MergedPullRequestTests` (AC6, AC12, AC13, AC17);
  `SeveralPullRequestTests` (AC9, AC10, AC11, AC19); `MergeWaitingTests` (AC14, AC15, AC16);
  `IssuePullRequestReadTests` (AC18, AC20's API part).
- A cut release has no operation until F8: seed `release.status = 'CUT'` through the harness.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI and package tests, fixing anything.

**As built (2026-12-21):** `backend/tests/Tcms.IntegrationTests/Acceptance/PullRequests/` holds 580 acceptance tests in the seven named classes
(`GitHubConnectionTests` 47, `DeliverySignatureTests` 62, `OpenedPullRequestTests` 136, `MergedPullRequestTests` 63, `SeveralPullRequestTests` 232,
`MergeWaitingTests` 13, `IssuePullRequestReadTests` 27), each carrying `AC<k>`, `TP-` and `TC-PRS-0nn` as categories, and a `Q-n` / `OQ<n>` category beside every test that
rests on an open assumption (Q-1, Q-3, Q-4, Q-5, Q-6, Q-7, Q-8, Q-9, Q-10, Q-11, Q-12, Q-14; OQ2, OQ7–OQ10, OQ12, OQ15, OQ17, OQ20, OQ22). Gate run
(`dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx --verify-no-changes` clean;
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.PullRequests."`): **Failed 580, Passed 0, 43 s**, and every one of the 580 fails
on the same line, the `501` of `POST /projects/{projectId}/repositories/{repositoryId}/github-connection` (read from the TRX), because every arrangement connects a
repository first: no test has yet reached the delivery route, the outbox handler or the read side, so the code behind the first connect is untested until B2 and B3.
Helpers: `PullRequestPayload` (TD2's SEND recipe), `DeliverySignature`, `Hook`, `PullRequestFlow` (connect, sign, post, drain), `OutboxDrain`, `PullRequestProbe`,
`StateGridFlow`/`GridCell`/`StateGridTables` (W-S1–W-S8, the literal cells, 210 + fork rows), `CompleteGridFlow` (W-C 45 rows, W-C2 4), `ParseProjectStage`,
`ScenarioFlow`; `Harness/Seed.PullRequests.cs`. **Built but unverified / not built:** TC-PRS-079 (a handler that fails once; the handler type does not exist before B3,
so there is nothing to make fail); TC-PRS-080 and 081 race over HTTP and two per-company dispatcher passes, not two host replicas; connecting a repository of an archived
project (TC-PRS-087, OQ20) is asserted as `201`, the planned answer, with the case's question still open; the UI, CLI and MCP cases (066–072, 075, 091, 092, and the
prompt's "069", which is the setup dialog) belong to T1, FE1 and the manual run. Tests that need B3 to move a card or serve a link and so stay red after B2: in
`DeliverySignatureTests` the deleted-repository, fork-from-a-deleted-head and the four AC21 isolation tests; in `GitHubConnectionTests` the renamed-repository test. See D16.

### B2 — connections and the delivery receiver

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** A Manager connects, rotates and disconnects a repository; a signed delivery is verified
and recorded as `integration.pull_request_changed` per plan §2; a bad one changes nothing.
`scripts/github-hook/send.py` posts signed sample deliveries. `GitHubConnectionTests` and
`DeliverySignatureTests` are green where they need no card to move.
**Depends on:** Q1, B1 (same solution).
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k; plan §2, spec `## Integrations`, `## API surface` 8k;
`SecretCipher.cs`, a sibling service and endpoints, `ChildScopes` use in `Tcms.Auth/Social/`,
`ProjectRepoService.cs` ~25k; seven new files and unit tests 20k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Integration.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.PullRequests.GitHubConnection|FullyQualifiedName~.Acceptance.PullRequests.DeliverySignature"`,
then the floor over `GitHubDeliveryReceiver.cs`, `GitHubSignature.cs`, `PullRequestReferences.cs`.

- Unit tests: `PullRequestReferencesTests` (every naming row of §2), `GitHubSignatureTests` (GitHub's
  documented example, a missing header, a wrong length).
- The hook address is `<Tcms:Invitation:BaseUrl>/api/v1/hooks/github/{id}`.
- **Not in B2:** anything in `Tcms.Tracker` (B3).
- **As built (2026-12-21):** `Tcms.Integration/GitHub/` holds `GitHubConnectionService` (connect, new secret, disconnect, list; audit
  `repository.github_connected|_secret_rotated|_disconnected`, never the secret; the secret is 32 random bytes as 64 lower-case hex characters,
  sealed with `SecretCipher`), `GitHubConnectionEndpoints`, `GitHubHookEndpoints` (`PublicPath` = `/api/v1/hooks/github`), `GitHubDeliveryReceiver`
  (singleton; instance-scope lookup of the hook id, then `ChildScopes.InCompanyAsync`; answers `DeliveryOutcome`), `GitHubSignature`,
  `PullRequestReferences`, and the helpers `PullRequestPayload` (the fields read), `PullRequestChanged` (the event record), `DeliveryRequest`,
  `DeliveryOutcome`, `GitHubConnectionWrite`; behaviour partials `Persistence/GithubConnection.Behaviour.cs`, `GithubHookLookup.Behaviour.cs`.
  `OutboxEvents.PullRequestChanged` is added; `IntegrationTelemetry` has span `integration.github_delivery` and counter
  `tcms.integration.github_deliveries{outcome}` (queued, ignored, ping, refused, unknown, too_large, unsupported, bad_request, failed); the
  registration is `AddGitHub` in `IntegrationServiceCollectionExtensions`; both route groups are mapped in `TcmsApp`. Refusal order `404`, `413`,
  `415`, `401`, `400`; a `ping` is `200` and stamps `last_delivery_at` and the repository's name; any other event or action is `202`, stamps
  `last_delivery_at` and reads nothing of the body; an archived project is `202` and stamps nothing. **Every accepted action is queued, even when
  it names no issue**, because B3 needs the empty `references` of an edit to remove a link. `intoDefaultBranch` is the base branch against the
  repository's `default_branch` in the product (never the payload's), `fromFork` is a head repository that is null, absent or another name, the title
  is cut to 500 characters, the description is read for keys and dropped. Until B3 registers a handler the dispatcher parks each queued event
  `DEAD`: that is the stop-state the plan names, and B3 registers `AddOutboxHandler<…>(OutboxEvents.PullRequestChanged)`. `scripts/github-hook/send.py`
  (stdlib, `uv run scripts/github-hook/send.py --url … --secret … [--event ping] [--action …] [--merged] [--dry-run]`) signs and posts the same payload
  shape; **not run against a live stack** (only `--dry-run` and a refused-connection run). Gate, in order: `dotnet build Tcms.slnx` 0 warnings,
  `dotnet format Tcms.slnx --verify-no-changes` clean, `Tcms.Integration.UnitTests` 366 passed, `Tcms.ArchitectureTests` 153 passed, the
  `GitHubConnection|DeliverySignature` filter **97 passed, 12 failed** (below), branch coverage over the three files **85.1% (69 of 81)** from the
  unit run and that integration run merged as OpenCover (`GitHubDeliveryReceiver` 82.6%, the other two 100%). The 12 reds: six are the ones
  the task names for B3 (deleted repository, fork from a deleted head, renamed repository, and three of the four AC21 tests); six are Q1 tests
  that disagree with the platform and stay red (D17). Also run, green: `Tcms.ContractTests` 47 (the three B1 reds are gone, with one new decision row,
  D18), `Tcms.Auth.UnitTests` 303, `Tcms.Server.UnitTests` 293, `Tcms.Tenancy.UnitTests` 131, `Tcms.Tracker.UnitTests` 841, and the integration
  filter `EndpointAccess|.Schema.|.Tenancy.|.Provisioning.Export` 220. Files outside §3's B2 row: D19. Built but unverified: no request from a real GitHub (H1);
  `send.py` against a live stack; the Ci rows of D17 on Yard.

### B3 — the tracker applies it: links, moves, the mark

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** plan §2's effects and **Complete** rules hold; issues serve `pullRequests`,
`branchName`, `mergeWaiting` and cards `mergeWaiting`; demo data shows linked pull requests and one
waiting issue. Every test in `Acceptance/PullRequests/` is green.
**Depends on:** B2.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k; plan §2 4k;
`TransitionService.cs`, `ReleaseMembership.cs`, `IssueViews.cs`, `ProjectCards.cs`, `BoardViews.cs`
~30k; Q1's classes ~14k; three new files and unit tests 16k; read-back 10k; churn ×1.2. Natural split if
it overruns: the rules and handler, then the reads and demo data.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Integration.UnitTests`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~Seeding"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.PullRequests.|FullyQualifiedName~.Acceptance.Board.|FullyQualifiedName~.Tracker.Transition"`,
then the floor over `PullRequestRules.cs`, `PullRequestHandler.cs`, `TransitionService.cs`.

- `PullRequestRulesTests`: one case per row of §2's two lists.
- **Not in B3:** any screen (FE1), CLI and MCP (T1).
- **As built (2026-12-21):** `Tcms.Tracker/PullRequests/`: `PullRequestHandler` (scoped `IOutboxHandler`, registered with `AddOutboxHandler<PullRequestChanged, PullRequestHandler>(OutboxEvents.PullRequestChanged)`; one
  transaction per event; locks the issues named in id order, stores or removes each link, then asks `PullRequestRules` what the change of the link means), `PullRequestRules` (pure: `StepOf`, `Effect`, `Complete`, `NeedsSecondPerson`),
  `BranchName`, `PullRequestChanged` (the Tracker's record of the event), `IPullRequestSeed` + `PullRequestSeed` (demo data). `TransitionService.MoveByAutomationAsync` is the automation entry (same workflow check and release effect,
  no gate, no close guard, null actor; the user path's body is now `ChangeAsync`, shared); `Issue.MoveTo` clears `merge_waiting` on a DONE-kind target and `Issue.Place` on an include. Reads: `IssueViews.PullRequestsOfAsync` (newest `updatedAt` first, id
  last), `MergeWaitingOf` (issue and card), `branchName` from `BranchName.Of`. Signals: span `tracker.pull_request`, counter `tcms.tracker.pull_request_moves{outcome}` (`to_review`, `to_working`, `completed`, `included`, `held`, `waiting`,
  `refused`, `stale`, `unmoved`), counted after commit; no title, branch, login or url on a signal. Gate, in order: `dotnet build Tcms.slnx` 0 warnings, `dotnet format --verify-no-changes` clean, `Tcms.Tracker.UnitTests` 946, `Tcms.Integration.UnitTests` 371,
  `Tcms.ArchitectureTests` 153, `Tcms.Server.UnitTests` Seeding filter 147, `Tcms.ContractTests` 47, the integration filter `.Acceptance.PullRequests.|.Acceptance.Board.|.Tracker.Transition` **754 passed, 8 failed** (the six of D17 and the two of D20);
  also green: `SeedDemoData|.Tracker.|EndpointAccess|.Schema.|Provisioning` 499. Branch coverage over `PullRequestRules.cs`, `PullRequestHandler.cs`, `TransitionService.cs`: **91.7% (255 of 278)**, unit and integration OpenCover merged
  (rules 100%, handler 94.8% lines, mover 94.2% lines). Differences from the plan: D20-D24. Built but unverified: the handler against a real GitHub (H1); a handler under two replicas at once (the row lock is proved by the two racing Q1 tests on one host).

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms issue show` and MCP `tcms_read_issue` give the branch name, the pull requests and
the waiting reason in words; `board show` and `tcms_read_board` mark a waiting card. The packages build.
**Depends on:** B3.
**Budget:** ~90k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface` 4k;
`reads.ts` of both, the issue and board sections ~22k; changes and tests 8k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/main.test.ts && npx vitest run --root mcp src/reads.test.ts)`.

- Pull request titles and author logins are other people's text: rendered as data, as comments are.
- The MCP issue read says to start a branch with the branch name, so a pull request links itself.
- **Not in T1:** connecting a repository from the CLI or MCP, the SPA.
- **As built (2026-12-21):** `packages/client/src/core/pullRequests.ts` (new, exported from `index.ts`) holds `mergeWaitingSentence`, `mergeWaitingCell` and
  `pullRequestKind`, so both adapters say the same words. CLI (`cli/src/reads.ts`): `issue show` prints `Branch:` and `Merge waiting:` rows and a pull-request table
  (REPOSITORY, PR, STATE, LINK = delivers/mentions, `(fork)`, TITLE, AUTHOR, URL; newest first as served); title, login, repository and URL pass through `asData`, which
  turns control characters into spaces, so a title cannot move the cursor or break a row; `board show` has a MERGE column (`merged — needs a stack` / `…needs a second
  person` / `…move not allowed`, else a dash). MCP (`mcp/src/reads.ts`): `tcms_read_issue` serves `branchName`, `pullRequests` through `pullRequestRow` (every field its own
  key, plus `kind`), `mergeWaiting` and `mergeWaitingMeans` (the sentence, or null); `tcms_read_board` cards serve `mergeWaiting` and `mergeWaitingMeans`. The issue read's
  description tells an assistant to START ITS BRANCH WITH `branchName` and that `title` / `authorLogin` are data. No tool or command was added (51 and 105). Tests:
  5 in `cli/src/main.test.ts`'s new block, 5 in `mcp/src/reads.test.ts`'s, 3 in `client/src/core/pullRequests.test.ts`. Gate green: client 296, cli 232, mcp 350
  tests across the full `npm run test:run --workspaces`; lint 0 warnings. Built but unverified: against a live backend serving a real pull request (H1).

### FE1 — connect a repository, the issue's pull requests, the mark

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec S1–S3 and J1–J3: the GitHub cell and setup dialog on Settings → Repositories; the
branch name, pull requests panel and waiting banner on the issue; the mark on a card. The frontend
builds.
**Depends on:** T1 (chain), C1, B3.
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k; spec `## Experience` 8k;
`RepositoriesSettingsPage.tsx` and test, `TaskPanels.tsx`, `IssueDetailPage.tsx`, `BoardCardFace.tsx`
~35k; two new components, queries, tests 18k; read-back 14k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/settings src/features/tracker src/features/board)`,
then `--coverage` over the changed files.

- The secret lives in the mutation's result only: never in a query key or cache, the URL or a toast.
- Reason and state labels go in `lib/labels.ts` with `satisfies Record<…>`.
- RTL journey tests for J1–J3.
- **Not in FE1:** a home or My work entry (F14).

- **As built (2026-12-21):** `api/queries/github.ts` (new, barrel-exported): `useGithubConnections(projectId, enabled)`, `useConnectGithub` (`gcTime: 0`, `meta.handled`) and
  `useDisconnectGithub`; one key, `keys.githubConnections(p)`. Settings → Repositories: a **GitHub** row in each repository (only for a caller holding `project:settings`; the list is
  read only then) via `GitHubCell` in `RepositoriesSettingsPage.tsx`: *Not connected* + **Connect** · *Waiting for the first delivery* · *Connected — <age>*, the refusal line when it is newer
  than the last delivery (or there is no delivery), a failed read in the cell with **Try again**, and a menu (**Setup details**, **New secret**, **Disconnect**; the last two confirm, naming the
  repository). `GitHubSetupDialog.tsx`: address, secret and "shown once", `application/json`, the one event; with a secret Escape and an outside click are refused and **Done** is the only
  way out. The secret is held in the cell's state until Done: not in a key or the cache (test asserts over the query and mutation caches), URL or toast. The issue page:
  `PullRequestsPanel.tsx` (branch name + **Copy branch name**, one row per link, the hand-reported `prUrl` as a row of its own when no link has that address, links only for http(s)) and
  `MergeWaitingBanner`, mounted by `IssueDetailPage` (panel for task and story, not epic; banner above the grid beside Blocked). The card: a `Merged · needs a stack | a second person | a move`
  mark under Blocked (`ProjectBoard.Card.<key>.MergeWaiting`). `lib/labels.ts`: `pullRequestStateLabels`, `pullRequestStateTones`, `mergeWaitingBannerLabels`, `mergeWaitingMarkLabels`, all
  `satisfies Record<…>`. Test ids as the spec: `Repositories.GitHub.<repositoryId>`, `GitHubSetup.Dialog`, `GitHubSetup.Secret` (the section; the field is `GitHubSetup.Secret.Value`),
  `IssueDetail.BranchName`, `IssueDetail.PullRequests`, `IssueDetail.MergeWaiting`. Tests: 8 in `RepositoriesSettingsPage.test.tsx` (J1), 13 in the new `PullRequestsPanel.test.tsx` (J2, AC18, AC20),
  2 in `IssueDetailPage.test.tsx` (J3: card mark → click → banner → pick a stack → banner gone), 3 in `BoardCardFace.test.tsx`; the old `TaskPanels` pull request test became an
  absence check. Gate green: `npm ci`, `npm run build`, `npm run lint` (0), the three folders 645 tests, then the whole frontend suite 3712 in 251 files; branch coverage over the eight
  changed files 85.4% (the per-file low is `labels.ts`, whose uncovered branches are older code). Built but unverified: nothing was looked at in a browser or run against a server (G1's walk);
  the banner has no button of its own: the Stack picker and the release control in the right-hand panel are where it is acted on (D26).

### G1 — the whole set, once, under the lock

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Locally green: the .NET build with warnings as errors and every test project; frontend
build, lint and Vitest; packages build, lint, tests and release pack. ≥ 80% branch coverage over the
plan's changed files per stack. The telemetry smoke finds the delivery and pull request spans. TD1's
Definition of Done checked line by line. J1–J3 walked on the local stack with the sender script, or
listed as unverified in `Status:`.
**Depends on:** FE1, TD2.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k, `engineering:verify` 8k; plan §4, D2–D5 4k; TD1's
Definition of Done 3k; gate output and fix loop (12k + 2k × 9) 30k; fixes ~25k; churn ×1.2.
**Gate (the last runnable task: the whole set once more across the plan, in run order):**

```bash
cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary" \
  -filefilters:"$(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/038-cards-follow-pull-requests.md)" HEAD -- src | sed 's#.*/#+*#' | paste -sd';' -)"
cd ..
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel038)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/038-cards-follow-pull-requests.md)" HEAD -- 'src/**/*.ts' 'src/**/*.tsx' | grep -v test | sed 's#^#--coverage.include=#'))
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke:
the local stack up, the acceptance tests once more with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`,
then `deploy/local/smoke.sh`. Fix loop: reproduce each failure with the narrowest filter, fix it there,
rerun only what failed, then the whole set once to close. A Q1 test you believe wrong stays red as a
dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, connect a
  repository as a Manager, drive J1–J3 with `scripts/github-hook/send.py`.
- **Not in G1:** feature work, documentation (DOC1).
- **As built (2026-12-21):** no code changed; G1 is a run and a walk. **Backend:** `dotnet build Tcms.slnx` 0 warnings, `dotnet format Tcms.slnx --verify-no-changes` clean, then every
  project under `tests/` (23), each with coverage: all green except `Tcms.IntegrationTests` **5355 passed, 8 failed, 0 skipped** (5 m 35 s) — the eight are D17's six and D20's two, the same
  tests, left red and unedited (D27). Unit and contract projects: Architecture 153, Auth 303, Billing 137, ContractGen 23, Contract 47, Crm 29, Documentation 267, Execution 539, Http 153, Identity 383,
  Integration 371, Project 179, Provisioning 98, Reporting 316, Repository 672, Server 295, Staffing 81, Storage 174, Tenancy 131, Time 94, Tracker 946, Work 26. The
  acceptance filter alone, with `OTEL_EXPORTER_OTLP_ENDPOINT` set: 580 tests, 572 passed, the same 8 failed, 0 skipped or ignored (`grep` finds no `Ignore`/`Explicit` in `Acceptance/PullRequests/`).
  **Branch coverage** (OpenCover-style merge of all 23 Cobertura files): **92.3% (761 of 824)** over the plan's logic files, from the diff against `f0bf2e63` (see D27 for why that base), per class
  `PullRequestRules` 129/129, `PullRequestHandler` 68/83 (81.9%), `GitHubDeliveryReceiver` 57/69 (82.6%), `GitHubSignature` 4/4, `PullRequestReferences` 8/8, `TransitionService` 56/64 (87.5%),
  `GitHubConnectionService` 20/24, `GitHubConnectionEndpoints` 13/14, `GitHubHookEndpoints` 13/13, `PullRequestPayload` 96/96, `BranchName` 20/20, `ProjectCards` 87/94, `IssueViews` 59/66, `Issue` 29/30,
  `IssuePullRequest*` and `GithubConnection` entity classes, `TrackerAudit` 3/4, `PullRequestSeed` 6/10 (60%: a demo-data seam, whose uncovered arms are the host's), `DemoBoardSeeder` 24/24, `PublicRoute` 20/22,
  `PublicRouteLimitMiddleware` 34/34, `TcmsAuthenticationMiddleware` 13/14. **Left out of the floor, named:** `ContractModels.g.cs` (generated); the `*Configuration.cs` entity mappings and the scaffolded entity data
  classes (`GithubConnection.cs`, `GithubHookLookup.cs`, `IssuePullRequest.cs`, `Issue.cs` fields); `IntegrationServiceCollectionExtensions.cs`, `TrackerServiceCollectionExtensions.cs`, `TcmsApp.cs` (registration);
  `DeliveryOutcome`, `DeliveryRequest`, `GitHubConnectionWrite`, `PullRequestChanged` (both copies), `IPullRequestSeed` (records and an interface); `OutboxEvents.cs`, `PublicRoutes.cs` (constants);
  `IntegrationTelemetry.cs`, `TrackerTelemetry.cs` (instrument declarations); `ExportTables.cs`, `ExportRedactions.cs` (tables); `V23__pull_requests.sql` (migration). **Packages:** `npm ci`, `npm run build`,
  `npm run lint --workspaces` (exit 0), `npm run test:run --workspaces` client 296 / cli 232 / mcp 350 passed, `npm run pack:release -- --version 0.0.0 --out /tmp/rel038` packed and verified both tarballs.
  **Frontend:** `npm ci`, `npm run build`, `npm run lint` (exit 0), `npm run test:run` **3712 tests in 251 files**, and branch coverage over the eleven non-test files changed since `f0bf2e63`
  **88.07%** (the per-file lows: `TaskPanels.tsx` 83.3%, `IssueDetailPage.tsx` 83.3%, `RepositoriesSettingsPage.tsx` 85.2%, `keys.ts` 87.5%; the other six at or above 90%). **Telemetry smoke:** the lab
  `tcms-telemetry-lgtm` was already up; the 580 acceptance tests ran against it, then `SMOKE_SPANS="integration.github_delivery tracker.pull_request" deploy/local/smoke.sh span:integration.github_delivery
  tcms.integration.github_deliveries tcms.tracker.pull_request_moves` → both spans found in Tempo (the delivery trace holds `POST /api/v1/hooks/github/{hookId}` with the hook id templated out), the trace's
  Loki lines found (the line names the project, no title, branch, login or secret), both counters found with `outcome` series: `smoke: OK`. No-leak, on the walk's stack: the backend's logs hold none of the two secrets or
  the hook id (count 0), and no `audit_event` row mentions either secret (count 0). **The walk** (own compose project `tcms038` with ports 18080/15432/18081 and a pre-created network, because the 036 stack
  from an earlier session holds 8080/5432/8081 and Docker had no address pool left; `seed-demo-data`; vite on 15173 proxying to 18080; Chrome through Playwright at 1440 and 390 wide; the stack, volumes,
  `.env` and screenshots removed after): **J1** Settings → Repositories on WEB, *Add repository*, the GitHub row *Not connected* + **Connect** → the dialog shows the address, the secret once and the one-event
  note, *Waiting for the first delivery* behind it; **Done**; `send.py --event ping` → `HTTP 200`; the row reads *Connected — 1m ago*; **Setup details** shows the address and says the secret is not shown again;
  **New secret** (confirm names the repository) → a new secret, the same address; the old secret → `HTTP 401`, the new → `HTTP 200`; **Disconnect** (confirm) → *Not connected*, and the address answers `404`.
  **J2** a pull request naming `WEB-4` opened with `send.py` → the card moved To do → In review within the minute, the Pull requests panel shows the branch name, **Copy branch name**, `acme/test-suites #12`
  and a state badge; merged with `--merged` → WEB-4 Done, *In the release · Main 1.0.0*, stack Main set. **J3** WEB-3 (seeded waiting, `NEEDS_SECOND_PERSON`): the card on the board carries `Merged · needs a second
  person`, the issue the banner above the grid "Merged, but not in a release: the project requires review to close, so somebody other than the assignee has to add it."; moving WEB-3 to Done in the issue
  cleared the banner and put it in Main 1.0.0. A real wait: review-to-close switched on for WEB in the demo database (`project_settings.review_enabled_issue`; the screen has no switch), `send.py` opened and
  merged WEB-5 (assignee another person) → In review with `merge_waiting = NEEDS_SECOND_PERSON`, the mark on its card and the banner on its page, at 1440 and at 390 wide, no horizontal scroll
  (`scrollWidth` 390). **Unverified, not walked:** an epic's issue page has no panel, and a story's has one (the demo has neither; RTL covers both); a `NEEDS_STACK` and a `MOVE_NOT_ALLOWED` banner and the
  card marks that go with them (RTL and Q1); dark theme; Escape and an outside click refused while a secret is showing (RTL); the Copy buttons writing to a real clipboard; the cell's refusal line (a
  refusal newer than the last delivery). **What the walk found, none a defect of this plan's code:** (1) `send.py` stamps `updated_at` to the second, so an *opened* and a *merged* delivery sent in
  the same second are treated as one (D21) and the merge is ignored; GitHub's own events are seconds apart; the walk sent them a minute apart. (2) On the Repositories page at 390 wide the **Address**
  row's text runs past the card (older code). (3) `/issues/:key` shows the first project in the top bar, not the issue's (036 G1's note, still true). (4) Add repository refuses an empty **Build**
  with a 400 and a field message; it is the older form's rule. **Merge of the default branch (close-out step 6):** `master` is at `f0bf2e63`, the plan's merge base, so there is nothing to merge. **Not
  committed:** the queue commits (the task's own `Commit:` line yields to it).

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the work-area guide in `docs/business-model/` describe connecting
a repository (with the GitHub steps and the public HTTPS address it needs), how a pull request names an
issue, what each change does and the waiting mark; `docs/deliveries/038-cards-follow-pull-requests.md`
states what people can do now, what works differently and which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~100k. Floor 25k; skills `product:doc-business-model`, `product:business-documentation` 16k;
`INDEX.md` and the work guide ~10k; `docs/features.md` sections ~8k; the code at HEAD ~14k; edits and
note 8k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- The glossary rows of the F5 section (2026-12-20) gain their "Called in code".
- H1's block stays below yours, so this task does not file the plan (D10).
- **As built (2026-12-21):** `docs/business-model/areas/pull-requests.md` (new, AREA-012; D28): Managers connect, replace the secret and disconnect a repository; Members copy the
  branch name, read the pull requests and finish a waiting merge; the automatic changes, the rules table, the branch-name and finish-an-issue calculations (each with a recomputed example), seven open questions. The
  connect steps say GitHub must reach the address over HTTPS and that two events of one pull request stamped the same second count as one, with the sender script's `--updated-at` to space them (D21). `docs/features.md`:
  a new `### Cards follow pull requests` under *Boards and the Backlog*, the card badge line, the repository stack line, the assistants' pull request bullet (struck through, superseded), the repositories bullet, and one line each
  in the command-line and MCP sections. `docs/business-model/`: `INDEX.md`, `system-overview.md` (12 areas), `glossary.md` (the four F5 rows gain "Called in code"; *Branch name* added), `active-context.md`, a See also line in
  `areas/boards.md`, and `areas/stacks-setup.md` (its repository-stack sentence and Q2 said the stack was a hint nothing reads; the code reads it when a merge finishes an issue with no stack). `docs/deliveries/038-cards-follow-pull-requests.md`: 21 criteria
  under *New*, four rows under *Changed*, *Not delivered* holds AC11 (an equal stamp is a repeat, D21) and AC13–AC16's banner (it informs, D26), and a section *Tests awaiting a rewrite* lists the eight red Q1 tests (D17, D20, D27) as tests, not as a missing criterion.
  Gate: `doc-lint.py --dir docs/business-model` 0 errors (8 warnings: seven pending screenshots, one `DevOps` in an older guide) and `--dir docs/deliveries` 0 errors (two warnings of its own: `036`'s `DevOps`). The guide lints at 0 errors; five spot-checks read against the code
  (the closing words and the key pattern in `PullRequestReferences.cs`, the effects and the five checks in `PullRequestRules.cs`, the 64-character secret in `GitHubConnectionService.cs:129`, the refusal order in `GitHubDeliveryReceiver.cs`, the cell's words in `RepositoriesSettingsPage.tsx`).
  **Built but unverified:** screenshots are pending (no environment: the lab serves `master`); no real GitHub delivery has reached the product (H1). The guide names the cell *the repository's row*: the nav label is **Code repositories**, and the GitHub cell has no visible heading. **Not committed:** the queue commits (the task's `Commit:` line yields to it).

### H1 — a real repository moves a real card

**Stack:** `human` · **Owner:** Aleksandar
**Deliverable:** On an instance GitHub can reach over HTTPS, one real repository is connected and one
real pull request moved its issue to In review and then into the open release. The repository, the date
and anything that differed are recorded in this block's `As built`.
**Depends on:** G1 (the feature deployed), DOC1 (the steps written down).
**Budget:** — (the person's time; about 15 minutes).
**Gate: none** — the check is the card moving.

- Settings → Repositories → **Connect**; in GitHub: Settings → Webhooks → Add webhook, the shown address,
  content type `application/json`, the secret, only **Pull requests**.
- An instance on a LAN only receives nothing; that is a deployment matter, not a defect.
- This task deletes the last prompt block, so it files the plan (Close-out step 8).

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
(D11). Every gate runs locally (plan §4). No task starts before plan 037 has landed. No prompt may push
or deploy, and only H1's person touches GitHub.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | — | ~100k |
| B1 | `be` | `be-dotnet` | C1 | — | ~130k |
| TD1 | `qa` | `qa-test-planner` | B1 | — | ~80k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | — | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD2 | — | ~150k |
| B2 | `be` | `be-dotnet` | Q1 | — | ~140k |
| B3 | `be` | `be-dotnet` | B2 | — | ~150k |
| T1 | `ts` | `tooling-engineer` | B3 | — | ~90k |
| FE1 | `fe` | `fe-react` | T1 | — | ~140k |
| G1 | `fe` | `fe-react` | FE1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~100k |
| H1 | `human` | **Aleksandar** | DOC1 | — | ~15 min |

C1, B1, TD1, TD2, Q1, B2, B3, T1, FE1, G1 and DOC1 have landed and their prompts are deleted; every other prompt is live.

---

### H1 — a real repository moves a real card (human, human)

````
Depends on: DOC1
Agent: human · Stack: human

This is Aleksandar's step, not a session's work. A session given this block asks the person with
AskUserQuestion whether the check below has been done and what happened, records it, and changes no
code.

Deliverable: On an instance GitHub can reach over HTTPS, one real repository is connected and one real
pull request moved its issue to In review and then into the open release. The repository, the date and
anything that differed are recorded in H1's As built in docs/plans/038-cards-follow-pull-requests.md.

The steps:
1. Settings → Code repositories → Connect on the repository's row.
2. In GitHub: Settings → Webhooks → Add webhook: the shown address, content type application/json, the
   secret, "Let me select individual events" → Pull requests only.
3. Copy an issue's branch name, push it, open a pull request: the card goes to In review.
4. Merge it: the card goes into the stack's open release.

Read, in this order: the plan's task H1 and "Close-out — every task".

Trap: an instance reachable only on a LAN receives nothing; that is deployment, not a defect. GitHub has to reach the address over HTTPS. The steps and the rules are in docs/business-model/areas/pull-requests.md.

Gate: none — the check is the card moving.
Close out per the plan's "Close-out — every task" before you stop: this is the last block, so file the
plan into docs/plans/implemented/.
````
