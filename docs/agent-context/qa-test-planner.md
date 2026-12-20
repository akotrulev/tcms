<!-- orientation-cache v1 -->
# qa-test-planner — orientation cache

**Last verified:** 2026-12-20 (035 TD1)
**Baseline commit:** `7304665a` (035 B1; TD1's files are uncommitted on top, the queue commits them)
**Fingerprints (sha256, first 12):** `backend/global.json` d0f5d4db736c · `backend/Directory.Packages.props` 70bbcec95f01 · `frontend/package.json` 02494b230cb1 · `docs/specs/2026-12-12-media-on-issues-and-comments-design.md` 7ea3c9847361

A lead, not evidence. Coverage and harness claims are `#volatile`: re-read the cited file every run.

## Stacks and how suites run
- Backend: .NET 10, NUnit; `backend/tests/Tcms.IntegrationTests` (Testcontainers Postgres 17, Docker) and
  `Tcms.*.UnitTests`; one project per `dotnet test`. Commands: `CLAUDE.md` "Commands".
- Web: Vitest + RTL in `frontend/`; `test:smoke` (CI per push) excludes `features/**`.
- Packages: Vitest under `packages/`.
- CI: `ci.yml` runs no integration test; `tests.yml` nightly runs everything.
- No browser e2e harness (searched `playwright.config.*`, `e2e/`).

## Where things live
- Test plans `docs/test-plans/`; cases `docs/test-cases/`; specs `docs/specs/YYYY-MM-DD-*-design.md`;
  plans `docs/plans/`; business model `docs/business-model/` (no area for tracker issues or comments).
- Test plans are numbered after their implementation plan, `TP-` ids restart at 001 in each:
  `034-two-project-roles.md` (`TP-001`–`TP-066`), `035-media-on-issues-and-comments.md` (`TP-001`–`TP-068`).
- Gate skills and `qa/` skills: the `qa-dotnet` plugin cache.

## Seams to reuse
- API: `Harness/` — `TcmsAppFactory` (temp storage roots `:104`, `WithSettings` `:65`, `SessionFor` `:85`,
  shared `FakeTimeProvider`), `ApiClient` typed clients (`Harness/Clients/`), `ApiTest`, `Seed.*.cs`,
  `IssueFlow`, `RoleIds`, probes. The fuller map is `docs/agent-context/qa-api-dotnet.md`.
- Files: `Repository/CaseAttachmentEndpointTests.cs` is the upload pattern.
- Web: `frontend/src/test/` — `fixtures.ts`, `permissions.ts`, `contractDoubles.ts`, `TestProviders.tsx`,
  `queryClient.ts`. Bytes: `api/client.ts` `fetchArtifact` (bearer token, no cookie), `lib/download.ts`.
- Packages: `packages/client/src/test/fixtures.ts`; `{cli,mcp}/src/*.test.ts`.
- Shape of a plan that works here: rows by `Q` class, each class green in the task whose gate runs it
  (035 D27).

## Known unknowns
- 034 test plan §12: nine open questions, product owner.
- 035 test plan §12: OQ1–OQ10 (first: "File removed" signal, AC6's reach, AC16's claim, blob playback).
- Supported-browser matrix is stated nowhere.

## Session log
- 2026-12-20 · BUILD · 035 media on issues and comments test plan (TD1).
- 2026-12-20 · BUILD · 034 two project roles test plan (TD1).
