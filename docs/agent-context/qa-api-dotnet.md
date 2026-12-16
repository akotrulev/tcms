<!-- orientation-cache v1 -->
# qa-api-dotnet — orientation cache

**Last verified:** 2026-12-16
**Baseline commit:** `8a971d03` (025 Q2's work sits uncommitted on top; the queue commits it)
**Fingerprints (sha256, first 12):** `backend-dotnet/global.json` d0f5d4db736c ·
`backend-dotnet/Directory.Build.props` dcd495929003 · `backend-dotnet/Directory.Packages.props` ad29fc54d856 ·
`backend-dotnet/tests/Tcms.IntegrationTests/Tcms.IntegrationTests.csproj` 535483284fb6

Trust this as a lead, not evidence. `CLAUDE.md` and `docs/plans/implemented/025-dotnet-backend-foundation.md`
(§5, D10, D17, D30–D35, Q1's and Q2's As built) outrank it. `backend/` is the Java backend — read it, never edit it.

## Version lane
- `net10.0`, SDK 10.0.405 (`backend-dotnet/global.json`); central package management, warnings are errors,
  `var` is the house style (the codebase wins over api.md's "explicit types").
- NUnit 4.6.1 (no Allure anywhere in the solution), RestSharp 114.1.0, Testcontainers.PostgreSql 4.17.0
  (`new PostgreSqlBuilder("postgres:17")`, `WithResourceMapping(bytes, FilePath.Of(path))`),
  Microsoft.AspNetCore.Mvc.Testing 10.0.16 (stay on 10.x for net10), Microsoft.Extensions.TimeProvider.Testing 11.1.0,
  BCrypt.Net-Next 4.2.1 (test-only: the Java signs in `{bcrypt}` hashes only).
- Analyzers: `VSTHRD103` flags sync `IsDBNull`/`GetFieldValue`/`TestContext.Out.WriteLine` and
  `Assert.Multiple(async …)` — await first, assert after. `Guid.NewGuid`, `DateTime*.Now`, `Task.Delay` are
  banned (`BannedSymbols*.txt`): ids from `UuidV7IdGenerator`. NUnit1032: dispose a field host in OneTimeTearDown.
- Expected exceptions: `Assert.ThrowsAsync<T>` (exact) / `Assert.CatchAsync<T>` (derived), outside `Assert.Multiple`
  (inside it a failed one returns null).

## Run (from `backend-dotnet/`)
- `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
  — Docker; 168 tests in ~1 s after the container. Until B5: 38 red, all `NotImplementedException: B5`.
- `TCMS_TEST_TARGET=java … --filter "TestCategory=BothBackends"` — needs `docker compose up -d --build` at the
  repo root (`.env` from `.env.example`); DotnetOnly fixtures are ignored, no container starts; Java owner
  connection from `TCMS_TEST_OWNER_CONNECTION` or the repo root `.env` / `.env.example`.
- Classify reds from a TRX (`--logger "trx;LogFileName=/tmp/x.trx"`), not the console tail.

## Seams (tests/Tcms.IntegrationTests)
- `SuiteSetup` (`[SetUpFixture]`, assembly `Parallelizable(Fixtures)`) → `IntegrationSuite`: `Target`,
  `PostgresFixture?`, `TcmsAppFactory?` (shared host as `tcms_app`, pooled, fake clock), `OwnerConnectionString`.
- `TcmsAppFactory(conn, customize?, productionClock?)` — a fixture's own host (settings, `ConfigureTestServices`).
- `PostgresFixture`: role script, `TcmsMigrator` as `tcms_owner`; per-role connection strings;
  `CreateScratchDatabaseAsync(name)` → `ScratchDatabase` (`MigrateTo(n)`, `MigrateToLatest`, dropped on dispose).
- `DotnetOnlyTest` base: `Seed`, `Connections`, `Probe`, `Scopes`, `ScopesOf(factory)`.
- `BothBackendsTest` base: `Api` per test (`ForDotnet(App.CreateClient())` / `ForJava(BaseUrl)`), `NewClient()`,
  `Seed` over the target's owner connection. Typed clients on `ApiClient`: `Health`, `Auth`, `UnmappedPaths(token)`;
  DTOs in `Harness/Dtos/`; contract models `Tcms.Http.Contract.*` (`Problem`, `AuthResult`).
- `SessionTokenProvider.SignInAsync(target, seed, api)` — Java: bcrypt account + real login; .NET: `string.Empty` until plan 2 (D33).
- `Seed`: company, project, suite, case, company/project defaults, user, `SignInUserAsync(password)`; each
  company-owned insert sets the GUC in its own transaction.
- Schema: `CatalogProbe` (superuser catalogue reads), `SqlSession` (per-role session with params), `MappedModel`
  (EF model columns), `ErdExceptionList` (ERD §0.1 parsed), `PermissionDocuments`, `ReferenceDataProbe`,
  `SchemaCommentScan`, `RepositoryFiles` (docs linked into the output under `repo/`).
- Outbox / keys: `OutboxBinding` (B5 binds it, D32; config section `Tcms:Outbox`), `OutboxFlow`, `OutboxProbe`,
  `DisplayKeyFlow`, `KeySequenceProbe`. `TimestampRoundTrip` for clock checks.

## Facts the next run needs
- The owner is policed by FORCE RLS: seeding a company-owned row needs `set_config('app.current_company', …, true)` in its transaction.
- Java answers an anonymous `/api/v1/**` request with a bodiless 401 before routing; .NET has no auth until plan 2 (D33).
- Java health body carries `groups`; .NET's does not (D34). Unknown-path Problem bodies are identical.
- `doc_page.path` is `ltree`: bind with `CAST(@p AS ltree)`.
- The app clock is `MicrosecondTimeProvider` (D35); the harness host replaces it with a fake.
- DbUp's journal (`schema_versions`) has no installer column; the owner of the table is the proof.
- Npgsql's pool reset clears `app.current_company` to `''`.
- EF interceptors fire only on EF's own opens; a transaction begun in an unset scope fails at the interceptor first.
