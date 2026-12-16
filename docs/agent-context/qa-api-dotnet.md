<!-- orientation-cache v1 -->
# qa-api-dotnet — orientation cache

**Last verified:** 2026-12-16
**Baseline commit:** `812d023a` (025 Q1's work sits uncommitted on top; the queue commits it)
**Fingerprints (sha256, first 12):** `backend-dotnet/global.json` d0f5d4db736c ·
`backend-dotnet/Directory.Build.props` dcd495929003 · `backend-dotnet/Directory.Packages.props` 25071f152e0c ·
`backend-dotnet/tests/Tcms.IntegrationTests/Tcms.IntegrationTests.csproj` e769dd1f3ffc

Trust this as a lead, not evidence. `CLAUDE.md` and `docs/plans/025-dotnet-backend-foundation.md`
(§5, D10, D17, Q1's As built) outrank it. `backend/` is the Java backend — read it, never edit it.

## Version lane
- `net10.0`, SDK 10.0.405 (`backend-dotnet/global.json`); central package management, warnings are errors,
  `var` is the house style (the codebase wins over api.md's "explicit types").
- NUnit 4.6.1 (no Allure anywhere in the solution), RestSharp 114.1.0, Testcontainers.PostgreSql 4.17.0
  (`new PostgreSqlBuilder("postgres:17")`, `WithResourceMapping(bytes, FilePath.Of(path))`),
  Microsoft.AspNetCore.Mvc.Testing 10.0.16 (stay on 10.x for net10), Microsoft.Extensions.TimeProvider.Testing 11.1.0.
- Analyzers: `VSTHRD103` flags `Assert.Multiple(async …)` — await first, assert after. `Guid.NewGuid`,
  `DateTime*.Now`, `Task.Delay` are banned (`BannedSymbols*.txt`): ids from `UuidV7IdGenerator`.

## Run (from `backend-dotnet/`)
- `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy"` — Docker; ~8 s incl. the container.
- `TCMS_TEST_TARGET=java` → DotnetOnly fixtures are ignored, no container starts; Java owner connection from
  `TCMS_TEST_OWNER_CONNECTION` or the repo root `.env` / `.env.example`.

## Seams (tests/Tcms.IntegrationTests)
- `SuiteSetup` (`[SetUpFixture]`, assembly `Parallelizable(Fixtures)`) → `IntegrationSuite`: `Target`,
  `PostgresFixture?`, `TcmsAppFactory?` (shared host as `tcms_app`, pooled), `OwnerConnectionString`.
- `PostgresFixture`: role script via the image's initdb hook as superuser `postgres`, then `TcmsMigrator`
  as `tcms_owner`; connection strings per role (`AppSinglePooledConnectionString` = pool of one).
- `DotnetOnlyTest` base: `Seed`, `Connections` (`DbConnectionFactory`, unpooled), `Probe` (`TenancyProbe`,
  superuser ground truth), `Scopes` (`TenancyScopes`: company / instance / unset DI scopes), `ScopesOf(factory)`.
- `AuditEventReader` (markers through `TcmsDbContext`, with or without the company filter), `CompanyFilterAudit`,
  `SqlStatement`, `ApiClient` (RestSharp; `ForDotnet(factory.CreateClient())` / `ForJava(baseUrl)`; one
  `traceparent` trace id per instance; `Deserialize<T>` disallows unmapped members). No BothBackends base yet (Q2).
- Seeded table: `audit_event` (project is plan 2); companies via `company`; SYSTEM grant via `app_user` +
  `instance_role_assignment` (role `10000000-…-0001`).

## Facts the next run needs
- The owner is policed by FORCE RLS: seeding a company-owned row needs `set_config('app.current_company', …, true)` in its transaction.
- DbUp's journal (`schema_versions`) has no installer column; the owner of the table is the proof.
- Npgsql's pool reset clears `app.current_company` to `''` (verified with `No Reset On Close=true` → red).
- EF interceptors fire only on EF's own opens; `GetDbConnection().OpenAsync()` bypasses the company GUC (not tested).
