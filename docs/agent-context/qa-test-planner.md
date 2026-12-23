<!-- orientation-cache v1 -->
# qa-test-planner — orientation cache

**Fingerprints (sha256, first 12):** `backend/global.json` d0f5d4db736c · `backend/Directory.Packages.props` 771abf07523b · `frontend/package.json` e51ca813e349 · `docs/specs/2026-12-20-cut-a-release-design.md` 4262cc4ab1ba · `docs/specs/2026-12-20-issues-that-ship-together-design.md` 4896b598de45 · `docs/specs/2026-12-20-test-and-close-a-release-design.md` ef646ab59463 · `docs/specs/2026-12-20-area-packs-design.md` e18457ed04a7 · `docs/specs/2026-12-20-test-cases-by-area-design.md` 5569cf92f67e
**Last verified:** 2026-12-23 (047 TD1)
**Baseline commit:** `fc683af9` (merge of plan 044; 047 C1 and TD1 files uncommitted on top, the queue commits them)
**Fingerprints (sha256, first 12):** `backend/global.json` d0f5d4db736c · `backend/Directory.Packages.props` 771abf07523b · `frontend/package.json` e51ca813e349 · `docs/specs/2026-12-20-cut-a-release-design.md` 4262cc4ab1ba · `docs/specs/2026-12-20-issues-that-ship-together-design.md` 4896b598de45 · `docs/specs/2026-12-20-test-and-close-a-release-design.md` ef646ab59463 · `docs/specs/2026-12-20-area-packs-design.md` e18457ed04a7 · `docs/specs/2026-12-20-story-refinement-design.md` acfd1313b4b1
**Last verified:** 2026-12-23 (048 TD1)
**Baseline commit:** `fc683af9` (merge of plan 044; 048 C1 and TD1 files uncommitted on top, the queue commits them)
**Fingerprints (sha256, first 12):** `backend/global.json` d0f5d4db736c · `backend/Directory.Packages.props` 771abf07523b · `frontend/package.json` e51ca813e349 · `docs/specs/2026-12-20-cut-a-release-design.md` 4262cc4ab1ba · `docs/specs/2026-12-20-issues-that-ship-together-design.md` 4896b598de45 · `docs/specs/2026-12-20-test-and-close-a-release-design.md` ef646ab59463 · `docs/specs/2026-12-20-area-packs-design.md` e18457ed04a7 · `docs/specs/2026-12-20-runbooks-and-runs-design.md` 44abd3c95ebe
**Last verified:** 2026-12-23 (046 TD1)
**Latest baseline:** `41f73439` (merge of plan 045; 046 C1 and TD1 files uncommitted on top) · `docs/specs/2026-12-20-findings-design.md` 046 TD1
**Baseline commit:** `fc683af9` (merge of plan 044; 045 C1 and TD1 files uncommitted on top, the queue commits them)
**Also fingerprints:** `backend/global.json` d0f5d4db736c · `backend/Directory.Packages.props` 771abf07523b · `frontend/package.json` e51ca813e349 · `docs/specs/2026-12-20-cut-a-release-design.md` 4262cc4ab1ba · `docs/specs/2026-12-20-issues-that-ship-together-design.md` 4896b598de45 · `docs/specs/2026-12-20-test-and-close-a-release-design.md` ef646ab59463 · `docs/specs/2026-12-20-area-packs-design.md` e18457ed04a7 · `docs/specs/2026-12-20-story-refinement-design.md` acfd1313b4b1
**Also verified:** 2026-12-23 (048 TD1)
**Also baseline:** `fc683af9` (merge of plan 044; 048 C1 and TD1 files uncommitted on top, the queue commits them)

A lead, not evidence. Coverage and harness claims are `#volatile`: re-read the cited file every run.

## Stacks and how suites run
- Backend: .NET 10, NUnit; `backend/tests/Tcms.IntegrationTests` (Testcontainers Postgres 17, Docker) and
  `Tcms.*.UnitTests`; one project per `dotnet test`. Commands: `CLAUDE.md` "Commands".
- Web: Vitest + RTL in `frontend/` (jsdom ^28.1.0); `test:smoke` (CI per push) excludes `features/**`.
- Packages: Vitest under `packages/` (`client`, `cli`, `mcp`); Node 22.
- CI: `ci.yml` runs no integration test; `tests.yml` nightly runs everything.
- No browser e2e harness (searched `playwright.config.*`, `e2e/`).

## Where things live
- Test plans `docs/test-plans/`; cases `docs/test-cases/`; specs `docs/specs/YYYY-MM-DD-*-design.md`;
  plans `docs/plans/`; business model `docs/business-model/` (no area for tracker issues, comments or releases).
- Test plans are numbered after their implementation plan, `TP-` ids restart at 001 in each:
  `034-two-project-roles.md` (`TP-001`–`TP-066`), `035-media-on-issues-and-comments.md` (`TP-001`–`TP-068`),
  `036-stacks-and-open-releases.md` (`TP-001`–`TP-105`), `037-three-column-board.md` (`TP-001`–`TP-157`),
  `038-cards-follow-pull-requests.md` (`TP-001`–`TP-161`), `039-connect-ai.md` (`TP-001`–`TP-238`),
  `040-issue-sorting.md` (`TP-001`–`TP-103`, 085–096 unused), `041-cut-a-release.md` (`TP-001`–`TP-062`),
  `042-issues-that-ship-together.md` (`TP-001`–`TP-064`),
  `043-test-and-close-a-release.md` (`TP-001`–`TP-085`), `044-area-packs.md` (`TP-001`–`TP-099`), `047-test-cases-by-area.md` (`TP-001`–`TP-078`). 050's is `050-operations-modules.md`.
  `043-test-and-close-a-release.md` (`TP-001`–`TP-085`), `044-area-packs.md` (`TP-001`–`TP-099`),
  `045-runbooks-and-runs.md` (`TP-001`–`TP-102`), `046-findings.md` (`TP-001`–`TP-091`).
  `048-story-refinement-proposals.md` (`TP-001`–`TP-101`). 050's is `050-operations-modules.md`.
- Gate skills and `qa/` skills: the `qa-dotnet` plugin cache.

## Seams to reuse
- API: `Harness/` — `TcmsAppFactory` (shared `FakeTimeProvider` `:24`, `WithSettings` `:65`, `SessionFor` `:85`),
  `ApiClient` typed clients (`Harness/Clients/`), `ApiTest`, `Seed.*.cs`, `IssueFlow`, `RoleIds`, probes. The fuller map is
  `docs/agent-context/qa-api-dotnet.md`.
- Personas: `Seed.TrackerCompanyAsync/TrackerProjectAsync/TrackerMemberAsync` (as `Tracker/ReleaseEndpointTests.cs:25`);
  assistant `Seed.ProjectApiTokenAsync(…, RoleIds.Agent, …)` / `Api.Assistants(s).ConnectAsync`
  (`Acceptance/TwoRoles/CredentialReachTests.cs:277`, `:36`); CI `ApiTokens.IssueForCiAsync` (`Harness/Clients/ApiTokenClient.cs:31`).
- Releases and stacks (036, landed): `Harness/Clients/ReleaseClient.cs`, `StackClient.cs` (seven operations), `Harness/ReleaseFlow.cs`,
  `IssueClient.IncludeRawAsync/ExcludeRawAsync` (`:109`, `:120`), `Harness/Seed.Stack.cs` (`StackRowAsync`, `OpenReleaseRowAsync`,
  `CutReleaseRowAsync` `:37`, `ClosedReleaseRowAsync` `:42`, `PlaceIssueRowAsync` `:53`), `Harness/StackProbe.cs` (placement, `issue_fact`),
  `Acceptance/Stacks/StacksSeeder.cs` + `StacksTest.cs` (the world-per-test pattern, assistant and CI persona `:26`, `:33`),
  `Schema/StackReleaseSchemaTests.cs`, `Schema/ReleaseRebuildMigrationTests.cs`. `Seed.StackedReleaseAsync` (`Harness/Seed.Delivery.cs:19`) is OPEN only.
- Board (037 reads): `Harness/BoardFlow.cs` moves through the in-process `IBoardMoveService` (`:148`), no HTTP move client and no `blocked`
  filter yet; `Harness/CloseGuardFlow.cs` (`SetAsync` `:13`, finds the old `Ready to deploy` `:33`); `Seed.BackdateIssueInstantsAsync`
  (`Harness/Seed.Issue.cs:109`); `ScratchDatabase.MigrateTo` / `MigrateToLatest` (`Harness/ScratchDatabase.cs:20`, `:34`).
- Pull requests (038 TD1, planned not built): none of `Acceptance/PullRequests/`, `GithubConnectionClient`, the delivery helper
  or `scripts/github-hook/send.py` exists yet. Reuse: `Acceptance/Board/BoardStage.cs` (`ProjectAsync(prefix, Yard|Solo|Bare|Cold)` `:61`,
  `CardAsync` `:167`, `FrozenCardAsync` `:191`, `RemoveMoveAsync` `:236`, `AddWontDoAsync` `:244`, `ReviewToCloseAsync` `:263`),
  `Acceptance/Board/ReleaseMoveTests.cs` (the person's-move oracle; race `:516`), `CloseGuardBoardTests.cs`, `Harness/BoardProbe.cs`
  (`MarksAsync`, `ActionsAboutAsync`, `PendingIssuesChangedAsync`), `AuditEventClient.ProjectTrailAsync` + `AuditRow.ActorUserId/ActorTokenId`,
  `Seed.RepositoryRowAsync` (`Harness/Seed.Stack.cs:77`, default branch `main`). Outbox drain: only per-company `OutboxBinding.DispatchDueAsync`;
  plan D3's `OutboxDispatcherService.RunOnceAsync` (`Tcms.Tenancy/Outbox/OutboxDispatcherService.cs:29`) has no harness caller.
  `TcmsAppFactory` sets `Tcms:Integration:SecretKey` (`:101`) and `Tcms:Invitation:BaseUrl` (`:103`). `BoardWorld` has an Umbra company but no same-key twin of an Acme project.
- Connect AI (039 TD1, planned, B1 and T1 landed): `Tcms.Assist` (`backend/src/Tcms.Assist/`: `AssistSurface` 404-when-off filter, options and
  validator, three scaffolded entities; every operation a `501` stub) with units in `backend/tests/Tcms.Assist.UnitTests/`
  (`AssistOptionsValidatorTests`, `AssistSurfaceTests:13`, `AssistRegistrationTests:27`) and `Tcms.Server.UnitTests/AssistSwitchTests.cs:19`
  (real host, 404 off / 501 on, six operations); none of `Acceptance/Assist/`, `ServerAgentClient`, `AiJobClient`, the gateway helper or a
  capturing logger exists. Reuse: `TcmsAppFactory.WithSettings` `:65` for `Tcms:Assist:*`, `Time` `:24`, `Seed.ProjectApiTokenAsync`
  (`Harness/Seed.Ingestion.cs:38`, no `purpose` argument), `AssistantClient` (no `current`), `AuditRow.ActorTokenId`, the export harness,
  `ReleaseMoveTests.cs:516` race, `ScratchDatabase.MigrateTo`. Gateway: `packages/gateway/` is T1's alone (`src/stub.ts:92` `startStub`,
  `live-check.ts`, `installed.test.ts`; Vitest 4.1.12 node, `include src/**/*.test.ts`, lint `src scripts`); T2's plan names `test/`.
  `packages/mcp/src/server.test.ts:339/:365/:409/:457` (consent before delete), `http.test.ts:103–:327`; no `toolScopes.test.ts` yet.
  Web: no `features/assistant/`; `AppShell.test.tsx:107–:243` and `AssistantsPage.test.tsx`/`ConnectAssistantPage.test.tsx` are the seams.
- AI jobs (039 merged; supersedes the "planned" line above): `Acceptance/Assist/AssistTest.cs` (`:40`, AI host `:74`/`:100`,
  `SaveAgentAsync` `:213`, `ClaimAsync` `:247`, `ReportAsync` `:267`), `Harness/AssistProbe.cs`, `Harness/Clients/AssistClient.cs`,
  `frontend/src/features/assistant/AiWorkPage.tsx`. Pull requests and drain: `Acceptance/PullRequests/{PullRequestFlow,OutboxDrain}.cs`.
- Plans 040–050 (format v7): backend Q tasks write `tests/Tcms.Acceptance.<NNN>Q<n>/`
  (`docs/specs/parallel-work-rules.md`, "Tests one task ahead of the code"). No walks, no local stack.
- Test tracing convention: `[Test, Category("AC11"), Category("TP-009"), Category("TC-…")]` (`Acceptance/TwoRoles/CredentialReachTests.cs:30`).
- Telemetry: spans are consts in `backend/src/Tcms.Tracker/TrackerTelemetry.cs` (`tracker.board.move`, `tracker.issue.transition`);
  `deploy/local/smoke.sh span:<name>` or `SMOKE_SPANS`.
- Files: `Repository/CaseAttachmentEndpointTests.cs` is the upload pattern.
- Web: `frontend/src/test/` — `fixtures.ts`, `permissions.ts`, `contractDoubles.ts`, `TestProviders.tsx`,
  `queryClient.ts`. Release screens: `frontend/src/features/releases/`, settings `frontend/src/features/settings/`.
- Packages: `packages/client/src/test/fixtures.ts`, `shapesContract.test.ts` (`UNOFFERED` list `:87`); `{cli,mcp}/src/*.test.ts`,
  `writeConformance.test.ts`.
- Shape of a plan that works here: rows by `Q` class, each class green in the task whose gate runs it
  (035 D27); a traceability matrix AC → rows; `OQ` table with the assumption planned on.
- Operations modules (050 TD1, planned not built): operator verbs `Harness/OperatorVerbFlow.cs`; instance admin `Seed.InstanceAdminAsync`
  (`Harness/Seed.Identity.cs:177`); upgrade path `Harness/ScratchDatabase.cs:20`; "nothing written" `Harness/DemoSeedProbe.cs:167`
  (`RowCountsAsync`); arranging `Harness/Seed.{Time,Staffing,Crm,Billing}.cs`. The four modules hold 56 contract operations
  (time 12, staffing 15, clients 11, billing 18) and 13 MCP tools. `GET /clients/{clientId}/billing` is `clients` in the contract,
  `Tcms.Billing` in code. Web precedent for a tagged entry: `needsAi` in `frontend/src/app/nav.ts`.

- Cut a release (041 TD1, contract landed, server planned): no `release_area` seed helper, no client for the five
  operations. Reuse: `Acceptance/Stacks/{StacksTest,StackFlow}.cs`, `Harness/Seed.Stack.cs` (`CutReleaseRowAsync`),
  `Harness/RunRowLock.cs` (holds any `@run` row; recursive waiter count, so it races a second request behind the
  first), `Acceptance/PullRequests/{PullRequestTest,PullRequestFlow,OutboxDrain}.cs`, `Acceptance/Sorting/ApplyClient.cs`.
  Counted set: `Tcms.Tracker/Releases/CountedSet.cs` holds targeting and in; 041 D14 lists `IN` only.

- Cut and needs (041 merged; supersedes "server planned" above): `Acceptance/Cut/{CutTest,CutShop,CutClient,CutBodies}.cs`,
  `AreaClient.cs`, `FrozenListTests.cs`; `frontend/src/features/releases/CutJourneys.test.tsx`,
  `packages/{cli,mcp}/src/releaseCut.acceptance.test.ts`; `Acceptance/Sorting/ApplyProbe.cs:56` (issue history),
  `AuditEventClient.ProjectTrailAsync` `:27`, `IssueClient.AgentContextAsync` `:274`, `BoardClient` `:18`, `:25`.
  Traps: no operation changes an issue's type or a type's level (an epic is arranged by SQL); every role that sees a
  project holds `issue:write`, so "may not edit" reads as `404`; Umbra's test project shares Acme's prefix `STK`.
  No needs client exists yet (042 Q tasks write their own).

- Test and close (043 TD1; contract landed, server planned): 042's seams exist: `Acceptance/Needs/{NeedTest,JointTest,JointNeedClient}.cs`,
  `frontend/src/features/releases/CutJourneys.test.tsx`; files `Acceptance/Media/MediaFlow.cs:34`, `Harness/Clients/{UploadClient,IssueFileClient}.cs`;
  row-lock races `Harness/RunRowLock.cs:37`. No client or seed helper for `release_check`.
  Traps: the harness `FakeTimeProvider` stands still and is shared (`Harness/TcmsAppFactory.cs:26`), so "changed after" needs stored
  instants moved back by SQL; `UuidV7IdGenerator` is monotonic within a millisecond; the release reads and lists are `project:contribute`,
  which CI does not hold; DbUp runs in number order, so a plan's pre-assigned migration number must be checked against `ls backend/db/migrations`.

- Test and close (043 merged; supersedes "server planned" above): `Acceptance/Testing/{VerdictTest,VerdictClient,StepClient}.cs`;
  `VerdictTest` (public, over `CutTest`/`StacksTest`) is the base for cut-release tests with personas and tokens.
- Area packs (044 merged): `Acceptance/Packs/`, `Releases/Packs/`, `backend/evals/pack-write/` exist. AI-host base `Acceptance/Assist/AssistTest.cs`
  (no shared base with `CutTest`); `DrainAsync` in `Acceptance/Sorting/JobSortingTest.cs` is `protected`. A job's tool list is the only
  limit on what it writes (`packages/gateway/src/jobs/run.ts:98`); its credential has Member reach. `updateStack` is `project:settings`,
  which assistant tokens lack. Excerpt arrangement `Tracker/IssueDocLinkTests.cs:46`. Public origin in Tracker: `IOptions<InvitationOptions>`.
- Test cases by area (047 TD1; contract in flight, server planned): no suggestion client or `Releases/Cases/`. Links:
  `Tcms.Tracker/Releases/VerificationService.cs`, `IssueClient.cs:160`, `ReleaseFlow.cs:55`. Run gate `Harness/RunFlow.cs:66`;
  `releaseStack` on a hand-made run exists since 036 (`Stacks/ReleaseReadersTests.cs:228`). Default-host drain
  `Acceptance/PullRequests/OutboxDrain.cs`. An in-app job credential is project-bound (`Tcms.Identity/AiTokens.cs:18`).
  `release_check.moved_at` is written by a FAIL's move only (`TestVerdictService.cs:248`).
  `LinkedCasesPanel.tsx` has no component test.
- Runbooks and runs (045 TD1; contract in flight, server planned): 044 landed (`Acceptance/Packs/{PackEntryTest,PackPromptTest,PackWriteTest}.cs`,
  `frontend/src/features/releases/PackJourneys.test.tsx`, `packages/{cli,mcp}/src/releasePack.acceptance.test.ts`, `evals/pack-write/`). No runbook or run
  client. `PackWriteTest` is the one base with both the AI host and a cut release. `ApiTokenPrincipal` carries no purpose (045 B3 adds it;
  `Identity/Persistence/ApiTokenPurpose.cs`). Upload links: `Harness/Clients/UploadLinkClient.cs`, limits in `Media/UploadLinkAcceptanceTests.cs:150`–`:217`.
  Traps: a verdict recorded on the still clock is not "newer than" a run's `finished_at`; `VerdictLetTimePassAsync` moves no run row.
  Migrations jump `V25` → `V35`: a feature spec's low number can sort before the tables it alters.

- Story refinement (048 TD1; C1 landed, server planned): no refinement client; no `Tcms.Tracker/Refinement/`. Job seams:
  a job that is not unattended is claimed only by `claimAiJob` (`Harness/Clients/AssistClient.cs:108`), never the gateway claim
  (`Tcms.Assist/ServerAgentClaim.cs:79`), and reads `WAITING`/`NEEDS_A_PERSON` (`Tcms.Assist/AiJobStates.cs:40`). No per-issue
  history read: audit events only (`project:audit`). `issue:write` is held by every role, CI too. `packages/gateway` reads
  `tools.generated.json` and only `ci.yml`'s `gateway` job runs its tests. `Acceptance/CaseMapping/` is 047's, not on this base.

- Runbooks and runs (045 merged; supersedes "server planned" above): `Acceptance/Runbooks/{RunStartTest,RunStartAiTest,RunRdAcceptanceTest}.cs`
  and the `RunStart…`/`RunFin…`/`RunRd…` clients; migrations end at `V41__runbooks.sql`, so a feature spec's low number
  (046 said `V31`) sorts before the tables it alters. `ApiTokenPrincipal.Purpose` exists (`Tcms.Tenancy/ApiTokenPrincipal.cs`).
  Issue delete is soft. `frontend/src/features/settings/defaultTestProcedure.ts` copies `Releases/Packs/DefaultTestProcedure.md`
  and nothing compares them; `PackPromptLiterals.cs:39`, `RunRdPrompt.cs:42`, `PackPromptBuilderRunbookTests.cs:156` pin its step 9.
- Findings (046 TD1; contract in flight, server planned): no finding client. A Q task's tests may call only the operations
  its own implementation task builds, or its gate meets `501`.

## Known unknowns
- 046 test plan §12: OQ1–OQ11; for the spec owner: the loser of two logs reads `finding-not-open` (OQ1), the unreachable
  `403` (OQ3), who ruled a not-a-bug (OQ5), adding a file after the close (OQ7), a token removing its own upload (OQ11).
- 047 test plan §12: OQ1–OQ10; first: plan §2's cut-off exception never fires, so a cleared FAIL would stale earlier results (plan D14);
  for the spec owner: OQ3, OQ6, OQ7, OQ8.
- 045 test plan §12: OQ1–OQ13 (7 and 9 settled by the contract); for the spec owner: evidence-only with no result given (OQ3), a given
  "not tested" over passed results (OQ4), unreported carrying tests (OQ5), the pack's count and filter (OQ8), retired tests in the
  writing job's runbook (OQ10), the product's own AI may write runbooks (OQ11); for the plan owner: the unowned read members (OQ13).
- 048 test plan §12: OQ1–OQ11; for the spec owner: the issue's history has no reader a Member can use (OQ1), the waiting reasons
  a person-run job cannot read (OQ2), AC17 rests on the job's tool list (OQ3), the unreachable permission `403` (OQ4); for the
  plan owner: no test of the chat filing a proposal (OQ5), gateway tests in no gate (OQ9, plan D16).
- 044 test plan §12: OQ1–OQ8; for the spec owner: AC19 rests on the job's tool list (OQ2), Redraft with AI off (OQ3), the 10-entry cap has
  no check (OQ5), the evidence switch holds the entry (OQ7); for the plan owner: the re-queue has no acceptance test (OQ8).
- 043 test plan §12: OQ1–OQ14; for the spec owner: CI's `person-required` against the missing key (OQ2), the unreachable `403` (OQ3),
  CI reads no release read (OQ5), a refused pass carries no reason (OQ7), list "failed"/"left" with re-tests (OQ8); for the plan owner:
  no counts per audience or area in any response (OQ6), no slot for two closes at once (OQ13).
- 042 test plan §12: OQ1–OQ10; for the spec owner: the unreachable `403` (OQ1); for the plan owner: a third copy of
  the unmet rule in the CLI (OQ6), T1's gate skips MCP write conformance (OQ7), two races with no test (OQ8, OQ9).
- 041 test plan §12: for the spec owner OQ4 (no credential a plain Manager can mint holds `release:cut`;
  `ApiTokenService.ValidateAsync` accepts any non-system role on `POST /api-tokens`), OQ5 (cut racing a stack archive);
  for B2 OQ3 (history action of a targeting issue moved on).
- 050 test plan §12: OQ1–OQ8 (first: which module the client billing route names; OQ5 logged hours outside the four modules).
- 034 test plan §12: nine open questions, product owner.
- 035 test plan §12: OQ1–OQ10 (first: "File removed" signal, AC6's reach, AC16's claim, blob playback).
- 036 test plan §12: OQ1–OQ18; for the owner: the import report has no field for unreleased versions (OQ1), Azure DevOps
  brings no versions (OQ2), unarchive with no release left (OQ3), delete after an issue let go (OQ4), a Cut release's
  description (OQ5), results naming an unknown stack (OQ7).
- 037 test plan §12: OQ1–OQ22; for the owner: AC7's toast against `422 release-wrong-stack` (OQ1), AC8's "says so" with no field (OQ2),
  the upgrade of a Manager's own statuses (OQ3, OQ4), the 14-day boundary (OQ7); for the plan owner: unowned files and B3's gate
  filter (OQ17, OQ22); the spec's `{columnId}` against the contract's `toColumnId` (OQ19).
- 038 test plan §12: OQ1–OQ24; for the spec owner: the connection list's reach (OQ1), a title naming another key making the branch
  name deliver a second issue (OQ5), `Fixes A-1, A-2` (OQ7), delivers-to-mention edits (OQ8), a stale mark on a card moved back (OQ10);
  for the plan owner: no `qa-security` task (OQ16), no home for the no-leak telemetry check (OQ17), T1's gate named a missing CLI file
  (OQ19, fixed as plan D14: CLI issue/board tests live in `packages/cli/src/main.test.ts`, there is no `reads.test.ts` there).
- 039 test plan §12: OQ1–OQ27; for the spec owner: a Member's view of the server agent (OQ1), a retry reading QUEUED (OQ6), the check's
  dedupe answer (OQ7), lease expiry against the three attempts (OQ8), the month a late report counts in (OQ10), AC25 against the stored job
  `summary` (OQ18), AC5's "told apart" with no reader-facing field (OQ19), read-only being a gateway property (OQ22); for the plan owner:
  Q1's list omits AC22's revoke and has no home for the spans and two `V24` rows (OQ5, OQ26), the edge rules asserted by no task before G1
  (OQ17), T1's Vitest `include` skips `test/` where T2 and T3 put tests (OQ27). Gateway rows are unobservable until T2 (OQ24).
- 040 test plan §12: OQ1–OQ10; for the spec owner: nested areas (OQ4), `byFeature` (OQ5), edits on a frozen issue (OQ6),
  what counts as missing (OQ7).
- Supported-browser matrix is stated nowhere.

## Session log
- 2026-12-23 · BUILD · 046 findings test plan (TD1): 91 rows, AC1–AC18 and J1–J4 traced; C1 ran beside it. Found `V31` sorting before `V38`/`V41` (plan D13).
- 2026-12-23 · BUILD · 047 test cases by area test plan (TD1): 78 rows, 10 open questions, AC1–AC18 and J1–J4 traced; C1 ran beside it.
- 2026-12-23 · BUILD · 045 runbooks and runs test plan (TD1): 102 rows, AC1–AC23 and J1–J4 traced; C1 ran beside it. Found `V30` sorting before `V36`/`V38`/`V39` (plan D13).
- 2026-12-23 · BUILD · 048 story refinement test plan (TD1): 101 rows, 11 open questions, AC1–AC23 and J1–J3 traced; C1 landed while it ran (D14). Found Q3's claim path wrong and the gateway tests in no gate (D16).
- 2026-12-22 · BUILD · 044 area packs test plan (TD1): 99 rows, 8 open questions, AC1–AC20 and J1–J5 traced; C1 ran beside it. Found `V29` sorting before `V36`/`V38` (plan D14).
- 2026-12-22 · BUILD · 043 test and close a release test plan (TD1): 85 rows, 14 open questions, AC1–AC23 and J1–J4 traced; C1 ran beside it. Found `V28` sorting before `V36` (plan D14).
- 2026-12-22 · BUILD · 042 issues that ship together test plan (TD1): 64 rows, 10 open questions, AC1–AC16 and J1–J3 traced; C1 ran beside it.
- 2026-12-22 · BUILD · 041 cut a release test plan (TD1): 62 rows, AC1–AC18 and J1–J3 traced; C1 landed while it ran (D13, D14).
- 2026-12-22 · BUILD · 040 issue sorting test plan (TD1): 91 rows, 10 open questions, AC1–AC21 and J1–J3 traced. 039 merged while it ran.
- 2026-12-22 · BUILD · 050 operations modules test plan (TD1): 75 rows, 8 open questions, AC1–AC18 and J1–J3 traced.
- 2026-12-21 · BUILD · 039 connect AI test plan (TD1): 238 rows, 27 open questions, AC1–AC25 and J1–J4 traced; generated from one row list so the matrix and risk table cannot drift. T1 and H1 landed while it ran and the harness sections were re-read after.
