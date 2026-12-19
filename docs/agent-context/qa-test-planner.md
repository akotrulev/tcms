<!-- orientation-cache v1 -->
# qa-test-planner — orientation cache

**Last verified:** 2026-12-20 (034 TD1)
**Baseline commit:** `83399594` (034 B1; TD1's files are uncommitted on top, the queue commits them)
**Fingerprints (sha256, first 12):** `backend/global.json` d0f5d4db736c · `backend/Directory.Packages.props` 70bbcec95f01 · `frontend/package.json` 02494b230cb1 · `docs/specs/2026-12-12-two-project-roles-design.md` cbe68ce42809

A lead, not evidence. Coverage and harness claims are `#volatile`: re-read the cited file every run.

## Stacks and how suites run
- Backend: .NET 10, NUnit; `backend/tests/Tcms.IntegrationTests` (Testcontainers Postgres 17, Docker) and
  `Tcms.*.UnitTests`; one project per `dotnet test`. Commands: `CLAUDE.md` "Commands".
- Web: Vitest + RTL in `frontend/`; `test:smoke` (CI per push) excludes `features/**`.
- Packages: Vitest under `packages/`.
- CI: `ci.yml` runs no integration test; `tests.yml` nightly runs everything.
- No browser e2e harness (searched `playwright.config.*`).

## Where things live
- Test plans `docs/test-plans/`; cases `docs/test-cases/` (none yet); specs `docs/specs/YYYY-MM-DD-*-design.md`;
  plans `docs/plans/`; business model `docs/business-model/`.
- Test plans are numbered after their implementation plan. Written so far: `034-two-project-roles.md`,
  `TP-001`–`TP-066`.
- Gate skills and `qa/` skills: the `qa-dotnet` plugin cache.

## Seams to reuse
- API: `Harness/` — `TcmsAppFactory`, `ApiClient` typed clients, `ApiTest`, `Seed.*.cs`, `RoleIds`,
  probes. The fuller map is `docs/agent-context/qa-api-dotnet.md`.
- Web: `frontend/src/test/` — `fixtures.ts`, `permissions.ts`, `contractDoubles.ts`, `TestProviders.tsx`,
  `queryClient.ts`.
- Shape of a plan that works here: rows by class for the `Q` task, ordered against the later `B` tasks' gates.

## Known unknowns
- 034 test plan §12: nine open questions, product owner.
- Supported-browser matrix is stated nowhere.

## Session log
- 2026-12-20 · BUILD · 034 two project roles test plan (TD1).
