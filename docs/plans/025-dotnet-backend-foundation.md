# 025 — .NET backend rewrite: the foundation — plan (2026-12-16)

**Goal:** Start replacing the Java/Spring Boot backend with a .NET 10 backend built beside it in
`backend-dotnet/`. This plan lands the foundation every module port binds to: the solution and its
analyzers, the schema and its migrator, tenancy (the company context, row-level security and the
outbox), storage, the error envelope, a stub that answers every contract operation with `501`, the
test harness, the container and CI. The module ports and the cutover are the plans listed in §3.

**Status:** Nothing built. Next: B1. Done before this plan: .NET SDK 10.0.405 / runtime 10.0.16 on
the MacBook (2026-12-16), `be-dotnet` and `qa-dotnet` enabled with their rules in `.claude/rules/`,
`jdtls-lsp` and `csharp-lsp` enabled. Plan 024 is paused until the cutover plan lands.

**Mode:** EXISTING — the Java backend at `1564e33d` is the behaviour authority for the whole rewrite.

**Gates run locally** (user directive, 2026-12-16 — CLAUDE.md "Run the gates locally"). Docker must be
running: the integration suite boots Postgres 17 through Testcontainers.

**Test design:** no `TD` tasks. This plan ports infrastructure with no feature spec and no acceptance
criteria; the acceptance tests are the Java suite's intent, ported test class by test class (D10).

**Documentation task: none** — nothing a user or an operator can see changes: the .NET backend serves
no traffic until the cutover plan, which owns every documentation change (`docs/specs/tenancy-invariants.md`,
`CLAUDE.md`'s architecture section, `docs/features.md` where behaviour moves).

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `1564e33d`.

| Need | Today | Gap |
|---|---|---|
| A .NET solution with the house analyzers as errors | No C# in the repo. Rules installed: `.claude/rules/be-dotnet/dotnet-lint.md` "Enforced by the build", `.claude/rules/qa-dotnet/suite-config.md` | B1 |
| One error envelope on every refusal | `backend/src/main/java/com/tcms/api/Problem.java`, `ProblemEnvelope.java`, `ProblemWriter.java`; contract schema `docs/specs/openapi.yaml:12070` (`Problem`) | B1 |
| The shared API types modules bind to | `backend/src/main/java/com/tcms/api/` (11 files, ~230 lines of code: `ClientRef`, `TeamRef`, `UserRef`, `PatchBody`, `AutomationKeys`, `ReleaseSortKey`) | B1 |
| Every contract operation answered, real or `501` | 310 operations on 226 paths under `servers: /api/v1` (`docs/specs/openapi.yaml:43`), served by 86 Java controllers | B1 |
| Health at `/actuator/health` | Spring actuator; Caddy blocks it from outside (`deploy/shanks/Caddyfile:239`); `backend/src/test/java/com/tcms/ops/HealthReportTest.java` | B1 (endpoint), B2 (database check) |
| The schema, migrated as the owner role, never by the app | Flyway at app start as `tcms_owner`: `backend/src/main/resources/application.yml` (`spring.flyway`); 15 files `V1__initial_schema.sql`…`V15__project_color.sql`; roles in `deploy/postgres/initdb/10-tcms-roles.sql` | B2 |
| The company context and RLS on every connection | `tenancy/CompanyContext.java`, `CompanyAwareTransactionManager.java:53` (`set_config('app.current_company', ?, true)` in `doBegin`), `CompanyFilter.java`; policy form at `V1__initial_schema.sql:442`; `docs/specs/tenancy-invariants.md` | B2 |
| Companies, audit events, display keys | `tenancy/Company.java`, `AuditEvent.java`, `InstanceAuditEvent.java`, `DisplayKeys.java` | B2 (entities), B3 (display-key allocation) |
| Cross-module events, delivered per company | DB outbox: `tenancy/Outbox.java`, `OutboxDispatcher.java`, `OutboxLedger.java`, `OutboxScheduler.java` (one loop per company — the comment at its head states why) | B3 |
| Scheduled work that runs inside a company | `tenancy/CompanyContextTaskDecorator.java`, `AsyncTenancyConfiguration.java`; schedulers in reporting, repository, execution, auth, tracker | B3 (the per-company job scope; each module plan ports its own jobs) |
| Evidence, report and raw-report blobs on disk | `storage/` (16 files, ~415 lines of code): `FilesystemAttachmentStore.java`, `FilesystemBlobStore.java`, `FilesystemReportStore.java`, `FilesystemRawReportStore.java`, `FilesystemBlobInventory.java`; roots `tcms.storage.*` in `application.yml` | B4 |
| Integration tests on a real Postgres 17 with the two-role split | `backend/src/test/java/com/tcms/IntegrationTestBase.java`; tenancy tests in `backend/src/test/java/com/tcms/tenancy/` (11 classes); schema tests in `backend/src/test/java/com/tcms/schema/` (8); ops in `backend/src/test/java/com/tcms/ops/` (2) | Q1, Q2 |
| Module boundaries enforced by the build | ArchUnit: `backend/src/test/java/com/tcms/architecture/ArchitectureRules.java` (`FOUNDATION_MODULES`) | B1 (project references + architecture test) |
| A container and a compose service | `backend/Dockerfile` (Temurin 21), `compose.yaml` service `backend` on :8080 | I1 |
| CI builds and tests it | `.github/workflows/ci.yml` job `backend` (compile only), `tests.yml` job `backend` (nightly full suite); both `runs-on: [self-hosted, tcms-lab]` | I1 |

## 2. What the rewrite keeps fixed, and what it is free to change

**Fixed** — the other two stacks and the schema design must not notice the rewrite:

- **The REST contract.** `docs/specs/openapi.yaml` is unchanged by this plan and by every module
  plan, and so are its two generated copies (`frontend/src/api/schema.d.ts`,
  `packages/client/src/schema.ts`). Same paths under `/api/v1`, same JSON member names, the same
  status codes, the same `Problem` body. A contract change during the rewrite needs the user, and lands
  in both backends.
- **The schema.** The 15 SQL files are copied verbatim into `backend-dotnet/db/migrations/` (D5); the
  tables, the RLS policies, the `tcms_owner`/`tcms_app` split and `FORCE ROW LEVEL SECURITY` stay as
  designed. No schema change lands anywhere until the cutover (D4).
- **The sign-in authority.** HS256 bearer tokens the backend issues itself, as `components.securitySchemes.bearerAuth`
  says; Keycloak and `deploy/keycloak/tcms-realm.json` are untouched.
- **What each operation does.** The Java code at `1564e33d` and its tests are the specification. A
  Java behaviour the port decides not to keep is a dated `D<n>` in the module plan with both readings,
  never a silent difference.

**Free** — there is no real data on any instance, and the user approved a clean wipe at cutover
(2026-12-16):

- No data migration and no compatibility with anything Java wrote: password hashes, encrypted
  provider secrets, session tokens, case-version hashes and the Flyway history table all start fresh.
- Ids, time, JSON, migrations and the persistence layer are chosen for .NET (D5–D12), not copied.

## 3. The rewrite, plan by plan

Sequential — one plan at a time, one session at a time (CLAUDE.md "Running work in parallel — don't").
Each module plan is written when the plan above it lands, from the foundation as built; its number is
taken then. Sizes are lines of **code** (comments, blanks and imports stripped) in the Java at
`1564e33d`; the Java carries roughly 1.4 lines of comment per line of code.

| Order | Plan | Java modules | Main code | Test code | Depends on |
|---|---|---|---|---|---|
| 1 | **025 — this plan: the foundation** | `api`, `tenancy`, `storage` | 1,553 | 2,201 | — |
| 2 | Who you are and what you may do | `project`, `identity`, `auth`, `provisioning` | 13,702 | 17,258 | 025 |
| 3 | The test repository | `repository` | 12,096 | 21,480 | 2 |
| 4 | Execution | `execution` | 10,239 | 14,782 | 3 |
| 5 | Documentation and integrations | `documentation`, `integration` | 8,676 | 9,065 | 2 |
| 6 | The tracker and work | `tracker`, `work` | 9,750 | 9,547 | 2 |
| 7 | Reporting | `reporting` | 4,436 | 8,361 | 4 |
| 8 | Clients, staffing, time and billing | `crm`, `staffing`, `time`, `billing` | 6,474 | 3,330 | 6 |
| 9 | Seeding, parity and cutover | the root `com.tcms` files (demo seeder, `migrate-gherkin-source`), then delete `backend/`, rename `backend-dotnet/` → `backend/`, CI, deploy, docs (`be-java`/`qa-java` already removed, 2026-12-16) | ~1,600 | ~600 | 1–8 |

**Total:** ~67k lines of main code and ~86k of test code. Measured against this plan's own task
budgets, a backend session ports about 1.5–2k lines of Java code with its unit tests, and a `qa`
session ports about 3k lines of Java test code — roughly **70 sessions** after this plan.

**The method every module plan follows** (this plan proves it on `tenancy` and `storage`):

1. A `Q` task (`qa-api-dotnet`) ports the module's Java integration tests to
   `backend-dotnet/tests/Tcms.IntegrationTests/<Module>/`, each citing the Java class it ports. They run
   against the contract stubs and fail on `501` (B1).
2. `B` tasks (`be-dotnet`) port the module: entities and their configurations, services, `*Endpoints.cs`,
   with unit tests in `backend-dotnet/tests/Tcms.<Module>.UnitTests/`. Each removes its operations from
   the stub table, and the `Q` tests turn green.
3. The module plan's gate runs every test that plan wrote; its `ContractRouteTableTests` count of
   stubbed operations goes down and never up.

**Cutover is plan 9, and its precondition is `ContractRouteTableTests` reporting zero stubbed
operations.**

## 4. The solution

```
backend-dotnet/
  Tcms.slnx                         # .NET 10's solution format (`dotnet new sln` writes .slnx)
  global.json                       # sdk 10.0.405, rollForward latestFeature
  Directory.Build.props             # net10.0, Nullable, TreatWarningsAsErrors, analyzers (PrivateAssets=all)
  Directory.Packages.props          # central package versions — one place, ManagePackageVersionsCentrally
  .editorconfig                     # the analyzer severities of both lint tables
  BannedSymbols.txt                 # production projects
  BannedSymbols.Tests.txt           # test projects, in addition
  .config/dotnet-tools.json         # reportgenerator (the coverage floor)
  db/migrations/V1__initial_schema.sql … V15__project_color.sql   # copied verbatim (D5)
  src/
    Tcms.Server/                    # Microsoft.NET.Sdk.Web — Program.cs, composition root, operator verbs, contract stubs
    Tcms.Http/                      # Java `api`: Problem, refs, PatchBody, JSON settings
    Tcms.Tenancy/                   # company context, TcmsDbContext, GUC interceptor, Company, audit, outbox, display keys, job scope
    Tcms.Storage/                   # Java `storage`
    Tcms.<Module>/                  # one class library per later Java module (Project, Identity, Auth, …)
  tests/
    Tcms.Http.UnitTests/  Tcms.Server.UnitTests/  Tcms.Tenancy.UnitTests/  Tcms.Storage.UnitTests/
    Tcms.ArchitectureTests/         # project-reference rules (D8)
    Tcms.IntegrationTests/          # Testcontainers Postgres 17 + WebApplicationFactory (Q1)
```

**Packages** (versions pinned in `Directory.Packages.props` by B1/B2 at the latest stable for .NET 10,
read from nuget.org, never guessed): `Npgsql.EntityFrameworkCore.PostgreSQL` 10.x,
`dbup-postgresql`, `NUnit` 4.x, `NUnit3TestAdapter`, `NUnit.Analyzers`, `NSubstitute`,
`Microsoft.Extensions.TimeProvider.Testing`, `Testcontainers.PostgreSql`,
`Microsoft.AspNetCore.Mvc.Testing`, `RestSharp`, `Microsoft.OpenApi` (+ its YAML reader),
`Microsoft.CodeAnalysis.BannedApiAnalyzers`, `Microsoft.VisualStudio.Threading.Analyzers`,
`coverlet.collector`.

**Commands** (run from `backend-dotnet/`):

```bash
dotnet build Tcms.slnx                                   # warnings are errors (Directory.Build.props)
dotnet test tests/Tcms.Tenancy.UnitTests                 # one project
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy"   # one area; needs Docker
dotnet run --project src/Tcms.Server -- migrate          # the migrator, as tcms_owner (D5)
# coverage floor over named files
dotnet test tests/Tcms.Tenancy.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*Tcms.Tenancy*"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

## 5. Tenancy in .NET

The three Java layers have one .NET counterpart each, and one trap is closed rather than repeated.

| Java | .NET | Where |
|---|---|---|
| `CompanyContext` — a non-inheritable `ThreadLocal` behind a scope guard | `ICompanyContext`, **a property of the DI scope**: set once by the authentication middleware (plan 2) or by `CompanyJobScope` (B3), immutable afterwards. No `AsyncLocal` — it flows into child tasks, which is the leak the Java comment refuses | B2 |
| `CompanyAwareTransactionManager.doBegin` sets `app.current_company` per transaction (`is_local = true`) | `CompanyConnectionInterceptor : DbConnectionInterceptor` runs `SELECT set_config('app.current_company', @company, false)` on **every connection open**, to the scope's company or to `''` for an instance-scoped context. Npgsql's pool reset (`DISCARD ALL` on return) clears it as well | B2 |
| Hibernate `@Filter` on `company_id` (`CompanyFilter`) | An EF Core global query filter on every entity implementing `ICompanyOwned`, applied by convention in `TcmsDbContext.OnModelCreating` | B2 |
| RLS + `FORCE ROW LEVEL SECURITY`, app connects as `tcms_app` | Unchanged — the same SQL, the same roles | B2 |

**The trap closed:** in Java, a repository method outside a transaction ran with no company and every
RLS read returned **zero rows**, silently (CLAUDE.md "A repository interface must carry
`@Transactional(readOnly = true)`"). Here the GUC is set at connection open, so no transaction is needed
to see your own rows. And a company-owned query issued in a scope with **no** company throws
`CompanyContextMissingException` from the interceptor, rather than returning nothing. Fail-closed stays
in the database; the app fails loudly first.

**Instance scope** (`company` and `instance_role_assignment`, the RLS exception list in
`docs/specs/2026-07-30-tcms-erd.md` §0.1) is an explicit `ICompanyContext.Instance` value. Only the
code that legitimately reads before a company exists asks for it (sign-in, the per-company job loop,
the operator verbs).

## 6. The error envelope and JSON

- `Problem` (B1) is the contract's `Problem` schema member for member. Its four optional members —
  `errors`, `permission`, `scope`, `line` — are omitted when null
  (`[JsonIgnore(Condition = WhenWritingNull)]`); every other response writes nulls, which is Jackson's
  default and what the Java does (`repository/BulkResultView.java:47` is an `ALWAYS` on a type, not a
  change of default).
- Instants serialize as UTC ISO-8601 ending in `Z`, as Jackson's `Instant` does. System.Text.Json
  writes a UTC `DateTimeOffset` as `+00:00`, so `Tcms.Http` registers `UtcInstantJsonConverter` for
  `DateTimeOffset`.
- Member names are camelCase (`JsonSerializerDefaults.Web`). Enums serialize as the contract's exact
  strings, never as numbers.
- One global exception handler turns an unhandled exception into a `500` `Problem` with a stable code
  and the trace id — never `ex.Message` (`.claude/rules/be-dotnet/dotnet-api.md`).
- A path with no operation answers `404` with the container's `Problem`, as the Java `PreHandlerRefusal`
  does (`openapi.yaml`'s `Problem` comment). A path with an operation that is not ported yet answers
  `501` with `Problem { type: …/not-implemented, title: "Not implemented", status: 501, code: "not-implemented" }`.

## Decisions

**D1 — Big-bang parallel build in `backend-dotnet/`; Java ships until the cutover plan.** The user's
choice (2026-12-16), over a strangler that routes endpoint families one by one. It costs a long stretch
in which `master` ships Java while the .NET backend grows unseen by users. The cutover plan deletes
`backend/` and renames `backend-dotnet/` to `backend/`, so the end state's paths match `CLAUDE.md`, CI
and compose.

**D2 — Clean wipe at cutover; nothing written by Java is read by .NET.** The user's statement
(2026-12-16): no instance holds real data. This removes every wire-compatibility task (the bcrypt
`{bcrypt}` prefix, the AES-GCM byte layout, the SHA-256 case-version canonical form, the JWT claims, the
Flyway history).

**D3 — The contract, the schema and the sign-in authority are fixed points (§2).** The frontend and
`packages/` must need no change. That is the test of the rewrite.

**D4 — No schema or contract change lands until the cutover.** Plan 024 is paused for this reason
(user, 2026-12-16). A security fix in Java during the rewrite is ported in the same week, and the module
plan that owns it records it.

**D5 — Migrations: the SQL files verbatim, applied by DbUp through an operator verb, as `tcms_owner`.**

| Option | Verdict | Why |
|---|---|---|
| EF Core migrations | rejected | The schema is hand-written SQL with RLS policies, triggers, `ltree` and `citext`; EF would own a model it cannot express and wrap the SQL in `migrationBuilder.Sql` |
| Flyway CLI container | rejected | A second runtime (a JRE) kept alive in a .NET product only to run SQL files in order |
| DbUp (`dbup-postgresql`) | **chosen** | Runs ordered SQL files and journals them; a library, so tests and the operator verb share it. DbUp sorts names lexically and `V10` would run before `V2`, so the script provider sorts by the numeric `V<n>` prefix |

The app never migrates (`Database.Migrate()`/`EnsureCreated()` are banned symbols). Compose runs
`Tcms.Server migrate` as a one-shot service before the backend (I1). The journal table is
`schema_versions`.

**D6 — One `TcmsDbContext`, owned by `Tcms.Tenancy`, extended by modules.** Each module registers its
assembly, and `OnModelCreating` applies that assembly's `IEntityTypeConfiguration<T>`s; module code uses
`db.Set<T>()`. The rule "one DbContext per bounded context" (`dotnet-persistence.md`) is set aside here:
a module's write and its outbox row must commit in one transaction (D7, B3), and 18 contexts would share
one connection and one GUC anyway. The cost is that the model is only whole at runtime, so
`SchemaModelTests` (Q2) checks every mapped table and column against the migrated database — the job
Hibernate's `ddl-auto: validate` did at boot.

**D7 — Company context per DI scope, GUC on connection open, loud failure without a company (§5).**
This replaces a per-transaction GUC whose failure mode was silent. The cost is one `set_config` round
trip per connection checkout, which the Java paid per transaction.

**D8 — One project per module; boundaries enforced by `ProjectReference` and an architecture test.** A
module references only the foundation projects (`Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`, and from
plan 2 `Tcms.Project`, `Tcms.Identity`). The compiler refuses any other import, and
`ModuleReferenceTests` (B1) refuses a `.csproj` that adds one. Everything else crosses through the
outbox (B3), as in Java.

**D9 — Minimal API endpoint classes, one per Java controller, plus a contract-stub table.** Each
module maps a `RouteGroupBuilder` in `<Resource>Endpoints.cs` with `TypedResults`.
`ContractStubEndpoints` reads `openapi.yaml` (embedded in `Tcms.Server` at build time) and maps every
operation that no real endpoint has mapped to the `501` handler. `ContractRouteTableTests` asserts every
operation is mapped exactly once (real or stub), that no real endpoint is missing from the contract, and
prints the stub count.

**D10 — Tests: NUnit everywhere; unit tests in the `be-dotnet` lane, integration tests in the
`qa-api-dotnet` lane.** Unit tests construct the class under test (NUnit, NSubstitute,
`FakeTimeProvider`) and never touch Docker. Integration tests boot Postgres 17 with the role script and
the migrator, host the app in `WebApplicationFactory<Program>` as `tcms_app`, and call it through
RestSharp over the factory's `HttpClient`. The Java tests are ported by **intent** (the behaviour each
asserts), each .NET test class citing the Java class it replaces.

**D11 — Ids are UUIDv7 from an injected `IIdGenerator`; time comes from an injected `TimeProvider`.**
`Guid.NewGuid()` and `DateTime(Offset).(Utc)Now` are banned symbols. Version 7 orders by creation time,
which keeps the B-tree inserts at the right edge.

**D12 — JSON and errors as §6.**

**D13 — Gates run locally** (user, 2026-12-16). No task runs anything on shanks or through
`~/bin/tcms-remote`.

**D14 — This plan is the foundation only; the modules are plans 2–9 of §3, written one at a time.**
Seventy-odd sessions in one file would be a file no session can read. Each module plan is written
against the foundation as built, rather than guessed now.

## Open questions

| # | Question | Options | Blocks | Owner |
|---|---|---|---|---|
| 1 | Does the .NET backend get a telemetry base (OpenTelemetry traces, metrics and logs) now, or keep the Java's level (health only, no OTel)? | (a) health only now, OTel as its own plan after cutover; (b) OTel in plan 2, so every module plan instruments as it ports | nothing in 025 (G1 records the telemetry smoke as not applicable); plan 2's scope | Aleksandar |

## 7. Tasks

### B1 — The .NET solution boots and answers every contract operation

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `dotnet build backend-dotnet/Tcms.slnx` is clean with warnings as errors.
`Tcms.Server` maps all 310 operations of `docs/specs/openapi.yaml`, each to the `501` `Problem`, plus
`/actuator/health`. `ContractRouteTableTests` proves 310 mapped, 0 unmapped, 310 stubbed.
**Depends on:** —
**Budget:** ~143k — CLAUDE.md and the floor 25k, `be-dotnet` skills 16k, plan §2 §4 §6 D8 D9 D11 D12 8k,
`backend/src/main/java/com/tcms/api/` (1,134 lines with comments) 15k, the `Problem` schema and
`components` of `openapi.yaml` 5k, 18 files created 36k, rule-glob edits 4k, commit, diff and gate
read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.Http.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`,
`dotnet test tests/Tcms.ArchitectureTests`, then the coverage floor (§4) over `src/Tcms.Http/**` and
`src/Tcms.Server/**`. Do not run the unfiltered suite.

- The solution files of §4: `Tcms.slnx`, `global.json`, `Directory.Build.props`,
  `Directory.Packages.props`, `.editorconfig` (every `error` row of both lint tables, plus
  `VSTHRD200 = suggestion`), `BannedSymbols.txt` and `BannedSymbols.Tests.txt` as the two rule files
  give them. Add `IIdGenerator` (UUIDv7, D11) to `Tcms.Http`, and `.config/dotnet-tools.json` with
  `reportgenerator`.
- `Tcms.Http`: port `backend/src/main/java/com/tcms/api/` — `Problem` (§6), `ProblemResults`
  (the factories the Java call sites use: `badRequest`, `conflict`, `forbidden` with `permission`/`scope`,
  `notImplemented`), `ClientRef`, `TeamRef`, `UserRef`, `PatchBody`, `AutomationKeys`, `ReleaseSortKey`,
  `UtcInstantJsonConverter`, `TcmsJson.Options`.
- `Tcms.Server`: `Program.cs` (`public partial class Program` for the test host), the global exception
  handler, the unknown-path `404` `Problem`, `MapGroup("/api/v1")`, `ContractStubEndpoints` (D9; embed
  `../docs/specs/openapi.yaml` as an `EmbeddedResource` linked from the repo, never copied), and
  `/actuator/health` answering `{"status":"UP"}` (B2 adds the database check). `OperatorVerbs` dispatches
  `args[0]` to a verb before the web host starts; B1 registers none, and an unknown verb exits `2`
  naming the known ones.
- Tests: `Tcms.Http.UnitTests` (Problem serialization with and without the optional members, the `Z`
  instant, enum strings); `Tcms.Server.UnitTests` → `ContractRouteTableTests` (builds the endpoint
  table from `WebApplication.CreateBuilder` without starting Kestrel and compares it to the contract);
  `Tcms.ArchitectureTests` → `ModuleReferenceTests` (parses every `src/**/*.csproj`; a module may
  reference only the foundation list of D8, kept as one constant).
- Fit the rule globs, as `be-dotnet:rules` and `qa-dotnet:rules` step 5 describe: add
  `"backend-dotnet/src/**/*.cs"` to `.claude/rules/be-dotnet/dotnet.md`,
  `"backend-dotnet/src/Tcms.Server/appsettings*.json"` to `dotnet-config.md`,
  `"backend-dotnet/tests/Tcms.ArchitectureTests/**/*.cs"` to `dotnet-tests.md`,
  `"backend-dotnet/tests/Tcms.IntegrationTests/**/*.cs"` to `.claude/rules/qa-dotnet/automation.md` and
  `api.md`, and `"backend-dotnet/tests/Tcms.IntegrationTests/**/*.csproj"` to `suite-config.md`.
- **Not in B1:** the database (B2), authentication (plan 2 — every stub answers `501` before any auth
  check, which plan 2 reorders), the container and CI (I1).

### B2 — The schema migrates and every connection carries its company

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `dotnet run --project src/Tcms.Server -- migrate` builds the full schema (V1–V15) on an
empty Postgres 17 as `tcms_owner`, and journals it in `schema_versions`. A `TcmsDbContext` resolved in
a company scope as `tcms_app` sets `app.current_company` on every connection it opens, and throws
`CompanyContextMissingException` on a company-owned query with no company. `IOutbox` and
`IDisplayKeys` are registered as stubs that throw `NotImplementedException`.
**Depends on:** B1 (the solution, `Tcms.Http`, `OperatorVerbs`).
**Budget:** ~143k — floor 25k, `be-dotnet` + `be-dotnet-database-code` skills 16k, plan §2 §5 D5–D7 D11
8k, `backend/src/main/java/com/tcms/tenancy/` without the outbox (~1,800 lines) 23k,
`docs/specs/tenancy-invariants.md` + `deploy/postgres/initdb/10-tcms-roles.sql` + the RLS block of
`V1__initial_schema.sql` around `:442` and `:3011`–`:3062` 9k, 15 SQL files copied 2k, 14 files
created 28k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.Tenancy.UnitTests`, B1's three test projects, then the coverage floor over
`src/Tcms.Tenancy/**` and the files B1 touched. Do not run the unfiltered suite. (The database-backed
proof of this deliverable is Q1's.)

- `cp backend/src/main/resources/db/migration/V*.sql backend-dotnet/db/migrations/` — byte for byte;
  `cmp` each file.
- `Tcms.Tenancy/Persistence/`: `TcmsMigrator` (DbUp, numeric `V<n>` ordering, journal
  `schema_versions`, one transaction per script), the `migrate` operator verb (connects with
  `ConnectionStrings:Owner`), `TcmsDbContext` (D6: `RegisterModule(Assembly)`, the `ICompanyOwned`
  filter convention, the `ltree`/`citext` mappings Npgsql needs), `CompanyConnectionInterceptor` (§5).
- `Tcms.Tenancy`: `ICompanyContext`/`CompanyContext` (scoped, set-once, `Instance`), `Company`,
  `CompanyStatus`, `AuditEvent`, `InstanceAuditEvent` and their configurations, mapping the existing
  tables and columns exactly. `IOutbox` and `IDisplayKeys` with the method signatures the Java `Outbox`
  and `DisplayKeys` expose, each registered with a stub that throws `NotImplementedException("B3")`.
- Configuration: `ConnectionStrings:App` (as `tcms_app`) and `ConnectionStrings:Owner` (as
  `tcms_owner`), bound to options with `ValidateOnStart()`. Neither has a default in
  `appsettings.json`: a missing one stops the host (the CLAUDE.md `${VAR:?msg}` lesson, in .NET form).
  `/actuator/health` gains a database check (`SELECT 1` as `tcms_app`), and reports `DOWN` with `503`
  when it fails.
- Unit tests in `Tcms.Tenancy.UnitTests`: migration ordering (`V2` before `V10`), the set-once context,
  the interceptor's SQL and parameter for a company, for `Instance` and for none (over an
  NSubstitute `DbConnection`), options validation.
- **Not in B2:** the outbox and display keys (B3), the integration tests that prove RLS (Q1), project
  keys (`ProjectKeySequenceSchemaTest` is plan 2's).

### Q1 — The integration harness, and tenancy isolation proved on Postgres 17

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend-dotnet/tests/Tcms.IntegrationTests` boots Postgres 17 (Testcontainers) with
`deploy/postgres/initdb/10-tcms-roles.sql` and `TcmsMigrator`, and hosts `Tcms.Server` in
`WebApplicationFactory<Program>` as `tcms_app`. The ported isolation tests pass against B2, each
citing its Java class: `RlsIsolationTest`, `PrivilegeSplitTest`, `CompanyFilterTest`,
`PooledAsyncContextTest`, `AsyncCompanyContextTest`, `RepositoryTransactionTest` (as its .NET
counterpart: a query without a company throws, and a query with one needs no transaction).
**Depends on:** B2 (the migrator, `TcmsDbContext`, the interceptor; same solution).
**Budget:** ~124k — floor 25k, `qa-dotnet` skills (`api-tests-design`, `test-data`) 16k, plan §5 D7 D10
6k, `IntegrationTestBase.java` and the six Java classes (~2,000 lines) 26k, 10 files created 20k,
commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy"`, plus the unit test
projects B1 and B2 wrote. Testcontainers picks its own port, so nothing collides. Do not run the
unfiltered suite.

- `Harness/PostgresFixture.cs` (one container per test run, `postgres:17`; the role script run as the
  superuser; `TcmsMigrator` run as `tcms_owner`), `Harness/TcmsAppFactory.cs`
  (`WebApplicationFactory<Program>`; connection strings through configuration; `FakeTimeProvider`
  replacing `TimeProvider`), `Harness/CompanyData.cs` (seeds two
  companies directly as `tcms_owner`, for isolation tests), `Harness/ApiClient.cs` (RestSharp over
  `factory.CreateClient()`).
- `Tenancy/*Tests.cs`, one class per Java class above. Port what each asserts: company A never reads B's
  rows through `tcms_app`, `tcms_app` cannot `ALTER`/`DROP POLICY` or `SET ROLE`, the filter and RLS
  agree, a pooled connection never carries the previous scope's company, a child task does not inherit
  a company.
- A test red because B2 is wrong is fixed here (plan-format §5: a failure in a task's way is its to fix),
  and `As built` names it.
- **Not in Q1:** the outbox, display-key, schema and ops tests (Q2).

### Q2 — Outbox, display-key, schema and health tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `backend-dotnet/tests/Tcms.IntegrationTests`, the outbox and display-key tests
(ported from `OutboxDispatchTest`, `OutboxPropertiesTest`, `DisplayKeyAllocationTest`) fail on B2's
`NotImplementedException("B3")`. The schema tests pass: `SchemaConventionTest` and the eight classes of
`backend/src/test/java/com/tcms/schema/`, plus the new `SchemaModelTests` (D6), which checks every
mapped table and column against `information_schema`. So do the health and clock tests (from
`ops/HealthReportTest`, `ops/ClockResolutionTest`).
**Depends on:** Q1 (the harness; same solution).
**Budget:** ~136k — floor 25k, `qa-dotnet` skills 16k, plan §5 D5 D6 6k, the Java classes named
(~2,500 of the 3,326 lines in `schema/` + `ops/`, plus the three tenancy classes) 32k, 12 files created
24k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
(the outbox and display-key tests are expected red, on `NotImplementedException("B3")` and nothing else),
plus the unit test projects above. Do not run the unfiltered suite.

- `Tenancy/OutboxDispatchTests.cs`, `Tenancy/OutboxOptionsTests.cs`, `Tenancy/DisplayKeyAllocationTests.cs`:
  written against `IOutbox`/`IDisplayKeys` as B2 declared them.
- `Schema/*Tests.cs`: one per Java class in `schema/`, plus `SchemaConventionTests` (every company-owned
  table has `company_id UUID NOT NULL`, leading its indexes and unique constraints; RLS forced; the
  exception list of ERD §0.1). Compute these from the catalog, never from a hand-written list (CLAUDE.md:
  "A schema-wide invariant needs a computed check"). Also `SchemaModelTests` (D6).
- `Ops/HealthTests.cs`: `UP` with the database, `DOWN`/`503` when the app connection string points
  nowhere. `Ops/ClockTests.cs`: the Java test's intent against `TimeProvider`.
- **Not in Q2:** making the outbox tests green (B3).

### B3 — The outbox delivers per company, and jobs run inside a company

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's outbox and display-key tests pass. `IOutbox` records an event in the caller's
transaction. `OutboxDispatcherService` (a `BackgroundService`) delivers due events company by company,
with the retry ledger. `CompanyJobScope` runs a delegate in a fresh DI scope per company. `IDisplayKeys`
allocates keys.
**Depends on:** Q2 (its tests; same solution).
**Budget:** ~112k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §5 D6 D7 6k, the Java
outbox files (`Outbox`, `OutboxDispatcher`, `OutboxEntry`, `OutboxEvents`, `OutboxHandler`,
`OutboxLedger`, `OutboxMessage`, `OutboxProperties`, `OutboxRepository`, `OutboxScheduler`,
`OutboxStatus`, `CompanyContextTaskDecorator`, `DisplayKeys`, ~1,300 lines) 17k, Q2's test files 6k,
10 files created 20k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet test tests/Tcms.Tenancy.UnitTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`,
the B1 test projects, then the coverage floor over `src/Tcms.Tenancy/**`. Do not run the unfiltered suite.

- `Tcms.Tenancy/Outbox/`: the entities over the existing `outbox` table, `Outbox : IOutbox`
  (writes through the same `TcmsDbContext` the caller's transaction uses — D6), `IOutboxHandler<TEvent>`
  registered by modules, `OutboxDispatcher` (one company, three transactions per event, as the Java
  head comment explains), `OutboxDispatcherService` (the company loop over `company`, which is not under
  RLS; one `catch` per company with a `[SuppressMessage]` justification; suspended companies included),
  `OutboxOptions`.
- `Tcms.Tenancy/Jobs/CompanyJobScope.cs`: `ForEachCompanyAsync(Func<IServiceProvider, CancellationToken, Task>)`
  creates a scope, sets its company, runs the delegate, disposes. It is the only way a job gets a
  company; module plans port their schedulers onto it.
- `DisplayKeys : IDisplayKeys` replaces B2's stub.
- Unit tests for the dispatcher's retry and backoff arithmetic, with `FakeTimeProvider`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task
  except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A
  test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task
  resolves it with the user.
- **Not in B3:** any module's handler or scheduler (their plans).

### B4 — Storage keeps evidence, reports and raw reports on disk

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `Tcms.Storage` ports `backend/src/main/java/com/tcms/storage/`: attachment, blob,
report and raw-report stores and the blob inventory, over the roots `Storage:Evidence:Root`,
`Storage:Reports:Root` and `Storage:RawReports:Root`. `Tcms.Storage.UnitTests` covers each store's
write, read, missing and path-escape branches.
**Depends on:** B3 (same solution).
**Budget:** ~109k — floor 25k, `be-dotnet` skills 8k, plan §2 §4 5k, `storage/` (1,395 lines) 18k and its
two tests (412) 5k, 10 files created 20k, commit, diff and gate read-back 10k, churn ×1.2. Under ~130k
and checked against the next `be` task: there is none in this plan.
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet test tests/Tcms.Storage.UnitTests`,
the unit and integration commands B3 ran, then the coverage floor over `src/Tcms.Storage/**`. Do not run
the unfiltered suite.

- The `Attachment` entity and configuration (company-owned), `AttachmentOwner`, the store interfaces
  and their filesystem implementations, `BlobRoot` (refuses a path that resolves outside its root), the
  size limits (10 MB file, 12 MB request, from `application.yml`'s `spring.servlet.multipart` and its
  comment) as `Storage:*` options with those defaults.
- Register `Tcms.Storage`'s assembly with `TcmsDbContext` (D6).
- **Not in B4:** the upload endpoints (each owning module's plan).

### I1 — The .NET backend runs in compose and CI builds it

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `docker compose --profile dotnet up --build` starts `postgres-dotnet` (its own volume,
host port 5433), runs `migrate-dotnet` to completion, then `backend-dotnet` on host port 8081, whose
`/actuator/health` answers `UP`. The default `docker compose up` is unchanged. `ci.yml` builds
`backend-dotnet` and runs its unit tests on every push. `tests.yml` runs its integration tests nightly.
**Depends on:** B2 (the `migrate` verb and the connection-string names).
**Budget:** ~119k — floor 25k, `devops` skills 16k, plan §4 D5 D13 5k, `backend/Dockerfile`,
`compose.yaml`, `.github/workflows/ci.yml`, `tests.yml` and the `.env.example` 30k, 2 files created and
5 modified 12k, the image build and gate read-back 10k, churn ×1.2
**Gate: own tests** — `docker build -f backend-dotnet/Dockerfile .`,
`docker compose --profile dotnet up -d --build && curl -fsS localhost:8081/actuator/health`,
`docker compose --profile dotnet down -v`, `actionlint .github/workflows/ci.yml .github/workflows/tests.yml`
when installed (else say so). No test suite: this task writes no code under test.

- `backend-dotnet/Dockerfile`: `mcr.microsoft.com/dotnet/sdk:10.0` build stage, `aspnet:10.0` runtime,
  non-root user `10001` (as `backend/Dockerfile`), the three storage directories, entrypoint
  `dotnet Tcms.Server.dll` so `docker compose run --rm backend-dotnet <verb>` works like the Java image.
  The build context is the **repo root**: `Tcms.Server` embeds `docs/specs/openapi.yaml` (B1), which a
  `backend-dotnet/` context cannot see. `backend-dotnet/Dockerfile.dockerignore` (BuildKit reads
  `<Dockerfile>.dockerignore`) admits only `backend-dotnet/` (without `bin/`, `obj/`, `TestResults/`)
  and `docs/specs/openapi.yaml`.
- `compose.yaml`: the three services under `profiles: [dotnet]`, reusing the role script mount and the
  `.env` variables, with `depends_on: migrate-dotnet: condition: service_completed_successfully`.
- `ci.yml`: a `backend-dotnet` job (`actions/setup-dotnet` with `global-json-file`, `dotnet build`,
  `dotnet test` over the `*.UnitTests` and `Tcms.ArchitectureTests` projects). `tests.yml`: a nightly
  `backend-dotnet` job adding `Tcms.IntegrationTests`. Neither gates the other jobs.
- `CLAUDE.md` "Commands": a `backend-dotnet/` block with §4's commands, marked "the .NET rewrite
  (plan 025 onward); Java stays the shipped backend until the cutover plan".
- `scripts/publish-public/`: confirm `strip-paths.txt` and `forbidden.txt` need nothing for
  `backend-dotnet/` (no hostnames, secrets or private paths in it), and record the check in `As built`.
- **Not in I1:** `deploy.yml`, `deploy/`, Caddy (the cutover plan).

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run. Branch coverage is ≥ 80% over the plan's
`src/` files. `ContractRouteTableTests` reports 310 stubbed. `Status:` names what is built and what is
unverified.
**Depends on:** B4, I1 (and through them every task above).
**Budget:** ~100k — floor 25k, `be-dotnet` skills 8k, plan §4 6k, the whole set's read-back 12k + 2k × 7
tasks, the fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
cd backend-dotnet
dotnet build Tcms.slnx
dotnet test tests/Tcms.Http.UnitTests tests/Tcms.Server.UnitTests tests/Tcms.Tenancy.UnitTests \
            tests/Tcms.Storage.UnitTests tests/Tcms.ArchitectureTests
dotnet test tests/Tcms.IntegrationTests
git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/025-dotnet-backend-foundation.md)" HEAD -- 'backend-dotnet/src'
#   → the coverage floor (§4) over exactly those files, ≥ 80% branches
docker compose --profile dotnet up -d --build && curl -fsS localhost:8081/actuator/health && docker compose --profile dotnet down -v
```

- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only
  what failed, then the whole set once to close. A failure that moves between runs is an isolation
  defect fixed in the harness, never retried until green.
- No smoke suite applies: this plan changes nothing the frontend's or packages' smoke sets exercise.
  The telemetry smoke is not applicable (open question 1); say so in `Status:`.
- Write the next plan's starting facts into `Status:`: the stub count, the harness's entry points,
  and anything plan 2 must know.
- **Filing duty:** G1 is the last task (Documentation task: none — header). When its prompt block is
  deleted, it files the plan (close-out step 8).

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

Run them in order, one session each; each block is complete on its own. Every gate runs **locally**
(D13) with Docker running; no task uses shanks or `~/bin/tcms-remote`. No task pushes, and no task
touches `backend/` (the Java stays exactly as it is until the cutover plan).

After B2, I1 runs beside Q1, Q2, B3 or B4: its files (`backend-dotnet/Dockerfile`, `Dockerfile.dockerignore`,
`compose.yaml`, the two workflows, `CLAUDE.md`) are disjoint from theirs, and its image builds in a
container with its own output. Everything else is sequential: one solution, one build tree.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| B1 | `be` | `be-dotnet` | none | — | ~143k |
| B2 | `be` | `be-dotnet` | B1 | — | ~143k |
| Q1 | `qa` | `qa-api-dotnet` | B2 | I1 | ~124k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | I1 | ~136k |
| B3 | `be` | `be-dotnet` | Q2 | I1 | ~112k |
| B4 | `be` | `be-dotnet` | B3 | I1 | ~109k |
| I1 | `infra` | `devops-engineer` | B2 | Q1, Q2, B3, B4 | ~119k |
| G1 | `be` | `be-dotnet` | B4, I1 | — | ~100k |

No task has landed; every prompt below is live.

---

### B1 — The .NET solution boots and answers every contract operation (be-dotnet, be)

````
Depends on: none
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/025-dotnet-backend-foundation.md: create the .NET 10
solution in backend-dotnet/ and make Tcms.Server answer every operation of docs/specs/openapi.yaml with
a 501 Problem.

Deliverable: `dotnet build backend-dotnet/Tcms.slnx` is clean with warnings as errors. Tcms.Server maps
all 310 operations, each to the 501 Problem, plus /actuator/health. ContractRouteTableTests proves
310 mapped, 0 unmapped, 310 stubbed.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4, §6, D8, D9, D11, D12, task B1, and "Close-out — every task".
3. .claude/rules/be-dotnet/dotnet-lint.md "Enforced by the build" and
   .claude/rules/qa-dotnet/suite-config.md "Enforced by the build" — the .editorconfig rows and both
   BannedSymbols files come from these, verbatim.
4. backend/src/main/java/com/tcms/api/ — all 11 files (the module you port into Tcms.Http).
5. docs/specs/openapi.yaml: `servers` (line 43), `components.schemas.Problem` (line 12070) and its
   comment, `components.securitySchemes`. Do not read the paths section; the stub table reads it for you.

Build:
- The solution files of §4: Tcms.slnx, global.json (sdk 10.0.405, rollForward latestFeature),
  Directory.Build.props (net10.0, Nullable enable, TreatWarningsAsErrors, the analyzer packages with
  PrivateAssets=all, AdditionalFiles BannedSymbols.txt — plus BannedSymbols.Tests.txt in test
  projects), Directory.Packages.props (central versions, the latest stable on nuget.org for .NET 10),
  .editorconfig, .config/dotnet-tools.json with reportgenerator.
- src/Tcms.Http: Problem (§6; the four optional members omitted when null), ProblemResults,
  ClientRef, TeamRef, UserRef, PatchBody, AutomationKeys, ReleaseSortKey, UtcInstantJsonConverter,
  TcmsJson.Options (JsonSerializerDefaults.Web, enums as strings, the converter), IIdGenerator with a
  UUIDv7 implementation (Guid.CreateVersion7 takes a DateTimeOffset from the injected TimeProvider).
- src/Tcms.Server (Microsoft.NET.Sdk.Web): Program.cs with `public partial class Program`, the global
  exception handler (500 Problem, stable code, trace id, never ex.Message), the unknown-path 404
  Problem, MapGroup("/api/v1"), ContractStubEndpoints (openapi.yaml embedded as a linked
  EmbeddedResource, parsed with Microsoft.OpenApi; maps every operation not already mapped to the 501
  Problem), /actuator/health → {"status":"UP"}, OperatorVerbs (args[0] dispatch before the web host
  starts; none registered yet; an unknown verb exits 2 listing the known ones).
- Tests: tests/Tcms.Http.UnitTests (Problem with and without optional members, a UTC instant ends in
  Z, enums as strings); tests/Tcms.Server.UnitTests/ContractRouteTableTests (build the endpoint table
  from the app's EndpointDataSource without starting Kestrel; every contract operation mapped exactly
  once; no real endpoint outside the contract; print the stub count); tests/Tcms.ArchitectureTests/
  ModuleReferenceTests (parse every src/**/*.csproj; a module references only the D8 foundation list,
  one constant).
- Fit the rule globs: add "backend-dotnet/src/**/*.cs" to .claude/rules/be-dotnet/dotnet.md,
  "backend-dotnet/src/Tcms.Server/appsettings*.json" to dotnet-config.md,
  "backend-dotnet/tests/Tcms.ArchitectureTests/**/*.cs" to dotnet-tests.md,
  "backend-dotnet/tests/Tcms.IntegrationTests/**/*.cs" to .claude/rules/qa-dotnet/automation.md and
  api.md, "backend-dotnet/tests/Tcms.IntegrationTests/**/*.csproj" to suite-config.md.

Traps:
- Path templates: the contract's `{projectId}` is ASP.NET's syntax too, but a route constraint you add
  (`{projectId:guid}`) makes a non-GUID path a 404 instead of the contract's 400. Add no constraints in
  the stub table.
- The contract's servers url is /api/v1; the paths in it do not repeat that prefix.
- `dotnet new sln` on SDK 10 writes Tcms.slnx. Keep it; every command in the plan names it.
- DateTimeOffset in UTC serializes as +00:00 by default. The converter is what makes it Z.
- Do not touch backend/ or docs/specs/openapi.yaml.

Not in B1: the database (B2), authentication (plan 2), the container and CI (I1).

Gate (local, Docker not needed yet):
  cd backend-dotnet && dotnet build Tcms.slnx
  dotnet test tests/Tcms.Http.UnitTests && dotnet test tests/Tcms.Server.UnitTests && dotnet test tests/Tcms.ArchitectureTests
  then the coverage floor over src/Tcms.Http/** and src/Tcms.Server/** with the plan §4 commands (≥ 80% branches).
Do not run the unfiltered suite.

Commit: `feat(dotnet): solution, error envelope and contract stubs (025 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — The schema migrates and every connection carries its company (be-dotnet, be)

````
Depends on: B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/025-dotnet-backend-foundation.md: the migrator, the
TcmsDbContext and the company context, so every connection the app opens carries its company.

Deliverable: `dotnet run --project src/Tcms.Server -- migrate` builds the full schema (V1–V15) on an
empty Postgres 17 as tcms_owner and journals it in schema_versions. A TcmsDbContext resolved in a
company scope as tcms_app sets app.current_company on every connection it opens, and throws
CompanyContextMissingException on a company-owned query with no company. IOutbox and IDisplayKeys are
registered as stubs that throw NotImplementedException("B3").

Read, in this order:
1. CLAUDE.md ("Tenancy — the invariant everything else rests on").
2. The plan: §2, §4, §5, D5, D6, D7, D11, task B2, and "Close-out — every task".
3. docs/specs/tenancy-invariants.md (whole; 56 lines).
4. deploy/postgres/initdb/10-tcms-roles.sql.
5. backend/src/main/resources/db/migration/V1__initial_schema.sql around :442 (the policy form) and
   :3011–:3062 (the GUC comments) — not the whole file.
6. backend/src/main/java/com/tcms/tenancy/: CompanyContext, CompanyAwareTransactionManager,
   CompanyFilter, TenancyConfiguration, TokenContext, Company, CompanyStatus, AuditEvent,
   InstanceAuditEvent, and the public method signatures (only) of Outbox and DisplayKeys.
7. B1's As built notes in the plan, and backend-dotnet/src/Tcms.Server/Program.cs and OperatorVerbs.

Build:
- Copy backend/src/main/resources/db/migration/V*.sql to backend-dotnet/db/migrations/ byte for byte
  (`cmp` each), and include them in the Tcms.Server output.
- src/Tcms.Tenancy/Persistence: TcmsMigrator (DbUp, scripts ordered by the numeric V<n> prefix,
  journal table schema_versions, one transaction per script), TcmsDbContext (RegisterModule(Assembly);
  ApplyConfigurationsFromAssembly per registered module; the ICompanyOwned query-filter convention;
  Npgsql ltree and citext mappings), CompanyConnectionInterceptor (on every ConnectionOpened/Async:
  `SELECT set_config('app.current_company', @company, false)` with the scope's company, or '' for
  ICompanyContext.Instance; throws CompanyContextMissingException when the scope has no company at all).
- src/Tcms.Tenancy: ICompanyContext/CompanyContext (scoped, set once, Instance), Company, CompanyStatus,
  AuditEvent, InstanceAuditEvent with configurations naming the existing tables and columns exactly;
  IOutbox and IDisplayKeys with the Java signatures, each with a stub that throws
  NotImplementedException("B3").
- Tcms.Server: the `migrate` verb (ConnectionStrings:Owner), ConnectionStrings:App and :Owner bound to
  options with ValidateOnStart and no defaults in appsettings.json, and the database check on
  /actuator/health (SELECT 1 as tcms_app; DOWN with 503 on failure).
- tests/Tcms.Tenancy.UnitTests: V2 sorts before V10; the context is set-once; the interceptor's SQL and
  parameter for a company, for Instance and for none (NSubstitute DbConnection/DbCommand); options
  validation refuses a missing connection string.

Traps:
- DbUp's default ordering is by name, and V10__staffing.sql sorts before V2__pm_foundation.sql. Write
  the ordering, and test it.
- Never `Database.Migrate()` or `EnsureCreated()` — both are banned symbols. The app never migrates.
- `company` and `instance_role_assignment` are not under RLS (ERD §0.1); they are not ICompanyOwned.
- Map columns to what V1–V15 actually define (types, nullability, citext). Q2's SchemaModelTests will
  compare every mapped column to information_schema.
- Do not touch backend/.

Not in B2: the outbox and display keys (B3), the database-backed RLS proof (Q1), project keys (plan 2).

Gate (local):
  cd backend-dotnet && dotnet build Tcms.slnx
  dotnet test tests/Tcms.Tenancy.UnitTests
  dotnet test tests/Tcms.Http.UnitTests && dotnet test tests/Tcms.Server.UnitTests && dotnet test tests/Tcms.ArchitectureTests
  then the coverage floor over src/Tcms.Tenancy/** and the files B1 touched (≥ 80% branches).
Do not run the unfiltered suite.

Commit: `feat(dotnet): schema migrator, TcmsDbContext and the company context (025 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — The integration harness, and tenancy isolation proved on Postgres 17 (qa-api-dotnet, qa)

````
Depends on: B2
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/025-dotnet-backend-foundation.md: build the
integration harness on a real Postgres 17, and prove tenancy isolation against B2's code.

Deliverable: backend-dotnet/tests/Tcms.IntegrationTests boots Postgres 17 (Testcontainers) with
deploy/postgres/initdb/10-tcms-roles.sql and TcmsMigrator, and hosts Tcms.Server in
WebApplicationFactory<Program> as tcms_app. The ported isolation tests pass, each citing its Java
class: RlsIsolationTest, PrivilegeSplitTest, CompanyFilterTest, PooledAsyncContextTest,
AsyncCompanyContextTest, and RepositoryTransactionTest in its .NET form (a query without a company
throws; a query with one needs no transaction).

Read, in this order:
1. CLAUDE.md ("Tenancy", "Test-harness rules").
2. The plan: §5, D7, D10, task Q1, and "Close-out — every task".
3. backend/src/test/java/com/tcms/IntegrationTestBase.java.
4. The six Java classes in backend/src/test/java/com/tcms/tenancy/ named above.
5. B2's As built notes, and backend-dotnet/src/Tcms.Tenancy (ICompanyContext, TcmsDbContext,
   CompanyConnectionInterceptor, TcmsMigrator) and src/Tcms.Server/Program.cs.

Build:
- Harness/PostgresFixture.cs: one postgres:17 container per run; the role script as the superuser;
  TcmsMigrator as tcms_owner.
- Harness/TcmsAppFactory.cs: WebApplicationFactory<Program>; ConnectionStrings:App and :Owner from the
  fixture; FakeTimeProvider replacing TimeProvider.
- Harness/CompanyData.cs: seeds two companies directly as tcms_owner.
- Harness/ApiClient.cs: RestSharp over factory.CreateClient().
- Tenancy/<Name>Tests.cs, one per Java class, porting what each asserts: A never reads B's rows
  through tcms_app; tcms_app cannot ALTER/DROP POLICY or SET ROLE; the query filter and RLS agree; a
  pooled connection never carries the previous scope's company; a child task does not inherit a
  company; no transaction is needed to read your own rows.

Traps:
- Run the role script as the container's superuser, before the migrator. tcms_owner owns the schema
  and tcms_app owns nothing; connecting the app as tcms_owner would make every isolation test pass
  for the wrong reason.
- Prove the pooled-connection case with Pooling=true and Maximum Pool Size=1, so the second scope
  is guaranteed to receive the first scope's physical connection.
- A test red because B2 is wrong is yours to fix (plan-format §5). Name the fix in As built.
- One container per run, but each test seeds its own companies (fresh UUIDv7 ids): no test reads
  another test's rows, so the suite passes in any order and in parallel.

Not in Q1: the outbox, display-key, schema and ops tests (Q2).

Gate (local, Docker running):
  cd backend-dotnet && dotnet build Tcms.slnx
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy"
  dotnet test tests/Tcms.Tenancy.UnitTests && dotnet test tests/Tcms.Http.UnitTests && dotnet test tests/Tcms.Server.UnitTests && dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suite.

Commit: `test(dotnet): integration harness and tenancy isolation suite (025 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — Outbox, display-key, schema and health tests (qa-api-dotnet, qa)

````
Depends on: Q1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/025-dotnet-backend-foundation.md: port the outbox,
display-key, schema and ops tests. The outbox and display-key ones stay red on B2's stubs until B3.

Deliverable: in backend-dotnet/tests/Tcms.IntegrationTests, the outbox and display-key tests (from
OutboxDispatchTest, OutboxPropertiesTest, DisplayKeyAllocationTest) fail on NotImplementedException("B3")
and nothing else. SchemaConventionTests, one test class per Java class in backend/src/test/java/com/tcms/schema/,
SchemaModelTests (every mapped table and column against information_schema), HealthTests and
ClockTests pass.

Read, in this order:
1. CLAUDE.md ("Tenancy", "A schema-wide or catalogue-wide invariant needs a computed check").
2. The plan: §5, D5, D6, task Q2, and "Close-out — every task".
3. backend/src/test/java/com/tcms/tenancy/: OutboxDispatchTest, OutboxPropertiesTest,
   DisplayKeyAllocationTest, SchemaConventionTest.
4. backend/src/test/java/com/tcms/schema/ (8 classes) and backend/src/test/java/com/tcms/ops/ (2).
5. docs/specs/2026-07-30-tcms-erd.md §0.1 (the RLS exception list) only.
6. Q1's harness (backend-dotnet/tests/Tcms.IntegrationTests/Harness/) and B2's IOutbox/IDisplayKeys.

Build:
- Tenancy/OutboxDispatchTests.cs, Tenancy/OutboxOptionsTests.cs, Tenancy/DisplayKeyAllocationTests.cs,
  written against IOutbox/IDisplayKeys as B2 declared them.
- Schema/SchemaConventionTests.cs: computed from pg_catalog/information_schema, never from a
  hand-written table list. Every company-owned table has company_id uuid NOT NULL, leading its
  indexes and unique constraints, with RLS enabled and forced; the ERD §0.1 exceptions are the only
  tables without it.
- Schema/<Name>Tests.cs, one per Java class in schema/; Schema/SchemaModelTests.cs (D6).
- Ops/HealthTests.cs (UP with the database; DOWN and 503 when ConnectionStrings:App points at a closed
  port); Ops/ClockTests.cs (the Java test's intent, against TimeProvider).

Traps:
- Red for the right reason: run the outbox and display-key tests, and confirm every failure is
  NotImplementedException("B3"). A failure on a missing table, a compile error or a wrong connection is
  a wiring defect, which you fix before you stop.
- Some Java schema tests assert on Flyway behaviour (flyway_schema_history). The .NET journal is
  schema_versions (D5): port the intent, and record each such translation in As built.
- LdapSchemaTest and SeedDataTest assert on rows V1 seeds; those rows exist in .NET too, since the
  SQL is the same.

Not in Q2: making the outbox and display-key tests green (B3).

Gate (local, Docker running):
  cd backend-dotnet && dotnet build Tcms.slnx
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"
    (expected: the outbox and display-key tests red on NotImplementedException("B3"); everything else green)
  dotnet test tests/Tcms.Tenancy.UnitTests && dotnet test tests/Tcms.Http.UnitTests && dotnet test tests/Tcms.Server.UnitTests && dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suite.

Commit: `test(dotnet): outbox, display-key, schema and ops suites (025 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — The outbox delivers per company, and jobs run inside a company (be-dotnet, be)

````
Depends on: Q2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/025-dotnet-backend-foundation.md: implement the outbox,
the per-company job scope and display keys, turning Q2's red tests green.

Deliverable: Q2's outbox and display-key tests pass. IOutbox records an event in the caller's
transaction. OutboxDispatcherService (a BackgroundService) delivers due events company by company, with
the retry ledger. CompanyJobScope runs a delegate in a fresh DI scope per company. IDisplayKeys
allocates keys.

Read, in this order:
1. CLAUDE.md ("Tenancy").
2. The plan: §5, D6, D7, task B3, and "Close-out — every task".
3. .claude/rules/be-dotnet/dotnet-jobs.md.
4. backend/src/main/java/com/tcms/tenancy/: Outbox, OutboxDispatcher, OutboxEntry, OutboxEvents,
   OutboxHandler, OutboxLedger, OutboxMessage, OutboxProperties, OutboxRepository, OutboxScheduler (its
   head comment is the design), OutboxStatus, CompanyContextTaskDecorator, DisplayKeys.
5. Q2's Tenancy/OutboxDispatchTests.cs, OutboxOptionsTests.cs and DisplayKeyAllocationTests.cs, plus
   B2's src/Tcms.Tenancy.

Build:
- src/Tcms.Tenancy/Outbox: the entities over the existing outbox table; Outbox : IOutbox (writes through
  the caller's TcmsDbContext, so the event commits with the caller's write); IOutboxHandler<TEvent>
  for modules to register; OutboxDispatcher (one company; three transactions per event, as the Java
  head comment explains); OutboxDispatcherService (loops over company, which is not under RLS; one
  catch per company with a [SuppressMessage] justification; suspended companies included);
  OutboxOptions.
- src/Tcms.Tenancy/Jobs/CompanyJobScope.cs: ForEachCompanyAsync(Func<IServiceProvider, CancellationToken, Task>)
  creates a scope, sets its company, runs the delegate and disposes it.
- DisplayKeys : IDisplayKeys, replacing B2's stub; remove both stubs.
- tests/Tcms.Tenancy.UnitTests: the dispatcher's retry and backoff arithmetic with FakeTimeProvider.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task
except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A
test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task
resolves it with the user.

Traps:
- One query for every due row in the instance returns zero rows under RLS: outbox is company-owned.
  Loop over companies, as OutboxScheduler's head comment says.
- A transaction spanning the company loop would change the company mid-transaction. Use one scope per
  company, through CompanyJobScope.
- Never Task.Delay in a test; advance the FakeTimeProvider (banned symbol in test projects).

Not in B3: any module's handler or scheduler (their plans).

Gate (local, Docker running):
  cd backend-dotnet && dotnet build Tcms.slnx
  dotnet test tests/Tcms.Tenancy.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"
  dotnet test tests/Tcms.Http.UnitTests && dotnet test tests/Tcms.Server.UnitTests && dotnet test tests/Tcms.ArchitectureTests
  then the coverage floor over src/Tcms.Tenancy/** (≥ 80% branches).
Do not run the unfiltered suite.

Commit: `feat(dotnet): outbox, company job scope and display keys (025 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — Storage keeps evidence, reports and raw reports on disk (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/025-dotnet-backend-foundation.md: port the storage module.

Deliverable: Tcms.Storage ports backend/src/main/java/com/tcms/storage/ — attachment, blob, report and
raw-report stores and the blob inventory — over the roots Storage:Evidence:Root,
Storage:Reports:Root and Storage:RawReports:Root. Tcms.Storage.UnitTests covers each store's write,
read, missing and path-escape branches.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4, D6, D8, task B4, and "Close-out — every task".
3. backend/src/main/java/com/tcms/storage/ (16 files) and its two tests in
   backend/src/test/java/com/tcms/storage/.
4. backend/src/main/resources/application.yml: `spring.servlet.multipart` with its comment, and
   `tcms.storage`.
5. B3's As built notes, and how B2/B3 register an assembly with TcmsDbContext.

Build:
- src/Tcms.Storage: Attachment (company-owned) with its configuration, AttachmentOwner, the store
  interfaces and their filesystem implementations, BlobRoot (refuses a path that resolves outside its
  root), BlobInventory, and the size limits as options (10 MB file, 12 MB request).
- Register the assembly with TcmsDbContext; reference only Tcms.Http and Tcms.Tenancy (D8).
- tests/Tcms.Storage.UnitTests over a temp directory per test.

Traps:
- A filename such as "../../etc/passwd" or an absolute path must be refused by BlobRoot after the path
  is resolved, not by string matching beforehand.
- The 12 MB request limit is deliberately larger than the 10 MB file limit; the comment in
  application.yml says why. Keep both.

Not in B4: the upload endpoints (each owning module's plan).

Gate (local, Docker running):
  cd backend-dotnet && dotnet build Tcms.slnx
  dotnet test tests/Tcms.Storage.UnitTests && dotnet test tests/Tcms.Tenancy.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"
  dotnet test tests/Tcms.Http.UnitTests && dotnet test tests/Tcms.Server.UnitTests && dotnet test tests/Tcms.ArchitectureTests
  then the coverage floor over src/Tcms.Storage/** (≥ 80% branches).
Do not run the unfiltered suite.

Commit: `feat(dotnet): storage module (025 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### I1 — The .NET backend runs in compose and CI builds it (devops-engineer, infra)

````
Depends on: B2
Agent: devops-engineer · Stack: infra

You are `devops-engineer`. Task I1 of docs/plans/025-dotnet-backend-foundation.md: containerize the
.NET backend, add it to compose behind a profile, and build it in CI.

Deliverable: `docker compose --profile dotnet up --build` starts postgres-dotnet (its own volume, host
port 5433), runs migrate-dotnet to completion, then backend-dotnet on host port 8081, whose
/actuator/health answers UP. The default `docker compose up` is unchanged. ci.yml builds
backend-dotnet and runs its unit tests on every push. tests.yml runs its integration tests nightly.

Read, in this order:
1. CLAUDE.md ("Commands", "What CI does and does not run").
2. The plan: §4, D5, D13, task I1, and "Close-out — every task".
3. backend/Dockerfile, compose.yaml, .env.example.
4. .github/workflows/ci.yml (the backend job) and tests.yml (the backend job).
5. B2's As built notes: the migrate verb and the connection-string names.
6. scripts/publish-public/strip-paths.txt and forbidden.txt.

Build:
- backend-dotnet/Dockerfile: sdk:10.0 build stage, aspnet:10.0 runtime, non-root user 10001 as in
  backend/Dockerfile, the three storage directories, entrypoint `dotnet Tcms.Server.dll` so
  `docker compose run --rm backend-dotnet <verb>` works like the Java image. The build context is the
  repo root (compose: `context: .`, `dockerfile: backend-dotnet/Dockerfile`), because Tcms.Server
  embeds docs/specs/openapi.yaml. backend-dotnet/Dockerfile.dockerignore admits only backend-dotnet/
  (minus bin/, obj/, TestResults/) and docs/specs/openapi.yaml.
- compose.yaml: postgres-dotnet, migrate-dotnet and backend-dotnet under profiles: [dotnet], reusing
  the role-script mount and .env; backend-dotnet depends_on migrate-dotnet with condition
  service_completed_successfully.
- ci.yml: a backend-dotnet job (actions/setup-dotnet with global-json-file, dotnet build, dotnet test
  over the *.UnitTests and Tcms.ArchitectureTests projects). tests.yml: a nightly backend-dotnet job
  adding Tcms.IntegrationTests. Neither gates the existing jobs.
- CLAUDE.md "Commands": a backend-dotnet/ block with plan §4's commands, marked "the .NET rewrite (plan
  025 onward); Java stays the shipped backend until the cutover plan".
- Confirm that publish-public needs no new entries for backend-dotnet/, and record it in As built.

Traps:
- The default compose project must not start any dotnet service. Profiles are what guarantee that;
  check `docker compose config --services` with and without the profile.
- postgres-dotnet gets its own named volume. Sharing pgdata with the Java stack would put Flyway's and
  DbUp's journals over one schema.
- Runners are self-hosted ([self-hosted, tcms-lab]); setup-dotnet installs per job, with no sudo.

Not in I1: deploy.yml, deploy/, Caddy (the cutover plan).

Gate (local, Docker running):
  docker build -f backend-dotnet/Dockerfile .
  docker compose --profile dotnet up -d --build && curl -fsS localhost:8081/actuator/health
  docker compose --profile dotnet down -v
  actionlint .github/workflows/ci.yml .github/workflows/tests.yml   (if installed; otherwise say so)

Commit: `build(dotnet): container, compose profile and CI jobs (025 I1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B4, I1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/025-dotnet-backend-foundation.md: run every test this plan
wrote in one pass, hold the coverage floor, fix what fails, and file the plan.

Deliverable: every test this plan wrote passes in one run; branch coverage is ≥ 80% over the plan's
src/ files; ContractRouteTableTests reports 310 stubbed; Status names what is built and what is
unverified.

Read, in this order:
1. CLAUDE.md.
2. The plan: §3, §4, every task's As built notes, ## Decisions (anything dated after 2026-12-16),
   task G1, and "Close-out — every task".

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  cd backend-dotnet
  dotnet build Tcms.slnx
  dotnet test tests/Tcms.Http.UnitTests tests/Tcms.Server.UnitTests tests/Tcms.Tenancy.UnitTests tests/Tcms.Storage.UnitTests tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests
  git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/025-dotnet-backend-foundation.md)" HEAD -- 'backend-dotnet/src'
    → the coverage floor (plan §4) over exactly those files, ≥ 80% branches; write the missing tests,
      never exclude a file that has logic
  docker compose --profile dotnet up -d --build && curl -fsS localhost:8081/actuator/health && docker compose --profile dotnet down -v

Fix loop: reproduce each failure with the narrowest --filter, fix it, rerun only what failed, then the
whole set once to close. A failure that moves between runs is an isolation defect, fixed in the
harness, never retried until green. A failure inside a Q test or fixture is read-only: record it as a
dated D<n> with both readings, and bring it to the user.

Then:
- Status: what the plan delivered, the stub count (310), the harness entry points
  (PostgresFixture, TcmsAppFactory, ApiClient, CompanyData), the telemetry smoke as not applicable
  (open question 1), and what plan 2 ("Who you are and what you may do", §3) must know first.
- You are the last task (Documentation task: none — see the header). Deleting your block files the
  plan: `git mv` it to docs/plans/implemented/ in the same follow-up commit.

Commit: `test(dotnet): foundation gate (025 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
