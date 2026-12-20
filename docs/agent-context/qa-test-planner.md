<!-- orientation-cache v1 -->
# qa-test-planner — orientation cache

**Last verified:** 2026-12-20 (037 TD1)
**Baseline commit:** `60c4ad44` (037 B1; TD1's files are uncommitted on top, the queue commits them)
**Fingerprints (sha256, first 12):** `backend/global.json` d0f5d4db736c · `backend/Directory.Packages.props` 70bbcec95f01 · `frontend/package.json` e51ca813e349 · `docs/specs/2026-12-20-three-column-board-design.md` f0d3e629a662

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
  `036-stacks-and-open-releases.md` (`TP-001`–`TP-105`), `037-three-column-board.md` (`TP-001`–`TP-157`).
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

## Known unknowns
- 034 test plan §12: nine open questions, product owner.
- 035 test plan §12: OQ1–OQ10 (first: "File removed" signal, AC6's reach, AC16's claim, blob playback).
- 036 test plan §12: OQ1–OQ18; for the owner: the import report has no field for unreleased versions (OQ1), Azure DevOps
  brings no versions (OQ2), unarchive with no release left (OQ3), delete after an issue let go (OQ4), a Cut release's
  description (OQ5), results naming an unknown stack (OQ7).
- 037 test plan §12: OQ1–OQ22; for the owner: AC7's toast against `422 release-wrong-stack` (OQ1), AC8's "says so" with no field (OQ2),
  the upgrade of a Manager's own statuses (OQ3, OQ4), the 14-day boundary (OQ7); for the plan owner: unowned files and B3's gate
  filter (OQ17, OQ22); the spec's `{columnId}` against the contract's `toColumnId` (OQ19).
- Supported-browser matrix is stated nowhere.

## Session log
- 2026-12-20 · BUILD · 037 three-column board test plan (TD1): 157 rows, 22 open questions.
- 2026-12-20 · BUILD · 036 stacks and open releases test plan (TD1).
- 2026-12-20 · BUILD · 035 media on issues and comments test plan (TD1).
- 2026-12-20 · BUILD · 034 two project roles test plan (TD1).
