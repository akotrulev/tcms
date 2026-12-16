# 025 — .NET backend rewrite: the foundation — plan (2026-12-16)

**Goal:** Start replacing the Java/Spring Boot backend with a .NET 10 backend built beside it in
`backend-dotnet/`. This plan lands the foundation every module port binds to, plus the tools that make
the port mechanical where it can be:

- the solution and its analyzers;
- contract models generated from `openapi.yaml`;
- the error envelope and a stub answering every contract operation with `501`;
- the schema and its migrator;
- house-style entity scaffolding;
- tenancy (the company context, row-level security and the outbox), and storage;
- an integration harness that runs the same HTTP tests against the Java or the .NET backend;
- a port inventory that tracks every Java type to its .NET counterpart;
- the container and CI.

The module ports and the cutover are the plans listed in §3.

**Status:** Built: B1 (the solution, its analyzers and the generated contract models) and T1 (the port
inventory, endpoint map, query list, ledger and `check.py`; 310/310 operations mapped, 96 rows
pre-filled `generated`), B2 (the error envelope, JSON settings, UUIDv7 ids, `/actuator/health`, the
operator-verb dispatch, and all 310 contract operations answered `501`; the `api` module's ledger rows
all `ported` or `generated`), and B3 (the 15 SQL files copied verbatim and applied by `Tcms.Server
migrate` through DbUp in numeric order, journaled in `schema_versions`; `Tcms.Tenancy` with the scoped
set-once company context, `TcmsDbContext` and its `company` query-filter convention, the connection
interceptor that sets `app.current_company` or throws `CompanyContextMissingException`, and `IOutbox` /
`IDisplayKeys` stubs throwing `NotImplementedException("B5")`; `/actuator/health` checks the database as
`tcms_app`), I1 (the .NET image and its compose `dotnet` profile, and CI's `backend-dotnet` job), and B4
(`tools/scaffold.sh` + `tools/Tcms.Scaffold`'s house-style templates; `company`, `audit_event`,
`instance_audit_event` and `outbox` scaffolded into `Tcms.Tenancy`, `attachment` into the new
`Tcms.Storage`; re-scaffolding is byte-identical), and Q1 (`tests/Tcms.IntegrationTests`: the dual-target
harness — Testcontainers Postgres 17 with the role script and the migrator, `WebApplicationFactory<Program>`
as `tcms_app` with a fake clock, RestSharp `ApiClient`, SQL seeding as `tcms_owner` — and 40 tenancy
isolation tests ported from the six Java classes, green on .NET, which proves B3's migration and per-connection
GUC on Postgres 17), and Q2 (the outbox, display-key and options tests, 38 cases red on
`NotImplementedException("B5")` and nothing else; the schema suites — the catalogue-computed convention
check, `SchemaModelTests` over every mapped column, one class per Java `schema` test — and the ops tests,
green; health and the unknown-path `Problem` proven against the Java in compose and against .NET; the .NET
clock truncated to microseconds, D35), and B5 (the outbox — `IOutbox` writing into the caller's unit of work,
the claim/settle ledger, `OutboxDispatcher` with three transactions per event, `OutboxDispatcherService` on the
injected clock, `OutboxOptions` validated on start — `CompanyJobScope`, the one way a job gets a company, and
`DisplayKeys`; Q2's 38 cases green, the tenancy ledger 0 pending; D36), and B6 (`Tcms.Storage`: the attachment,
report and raw-report stores and the blob inventory over `Storage:{Evidence,RawReports,Reports}:Root`, `BlobRoot`
refusing any key that resolves outside its root, the `Attachment` factories and typed owner reads, the 10/12 MiB
upload limits as options; 94 unit tests, the storage ledger 0 pending; D37). Next: G1. Built but unverified: a
storage root is probed when its store is first built, not at host start, and no upload endpoint applies
`WithUploadLimits` yet (D37); the
outbox's crossed-company and unreadable-payload `DEAD` paths end to end, and its hosted loop on a real clock
(B5 As built); `outbox` is the only scaffolded entity written and materialised through EF so far; T1's inventory was checked by hand
against grep counts, but no module plan has used it to plan work yet; B2's unreadable-body `400`/`415`
path is unit-tested only (no endpoint binds a body yet); a connection opened past EF carries no company
(Q1 As built). Done before this plan: .NET SDK
10.0.405 / runtime 10.0.16 on the MacBook (2026-12-16); `be-dotnet` and `qa-dotnet` enabled, with their
rules in `.claude/rules/`; `be-java` and `qa-java` removed; `jdtls-lsp` and `csharp-lsp` enabled.
Plan 024 is paused until the cutover plan lands.

**Mode:** EXISTING — the Java backend at `1564e33d` is the behaviour authority for the whole rewrite.

**Gates run locally** (user directive, 2026-12-16 — CLAUDE.md "Run the gates locally"). Docker must be
running: the integration suite boots Postgres 17 through Testcontainers, and the Java target runs the
compose stack.

**Test design:** no `TD` tasks. This plan ports infrastructure with no feature spec and no acceptance
criteria; the acceptance tests are the Java suite's intent, ported test class by test class (D10) and
proven against the Java backend first (D17).

**Documentation task: none** — nothing a user or an operator can see changes: the .NET backend serves
no traffic until the cutover plan, which owns every documentation change (`docs/specs/tenancy-invariants.md`,
`CLAUDE.md`'s architecture section, `docs/features.md` where behaviour moves).

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `1564e33d`. Inventory counts are from `backend/src/main/java`:
579 records, 113 `@Entity` classes over 124 tables, 112 Spring Data repositories with 308
`@Query`/native queries, 86 `@RestController`s; 376 schemas in `openapi.yaml`; 125 of 265 Java test
classes drive the API over HTTP.

| Need | Today | Gap |
|---|---|---|
| A list of every Java type, its .NET target and its state, checked by a script | — | T1 |
| Each contract operation tied to the Java method that implements it, and every query listed | 86 controllers under `@RequestMapping("/api/v1…")`; queries in repository interfaces and services | T1 |
| A .NET solution with the house analyzers as errors | No C# in the repo. Rules installed: `.claude/rules/be-dotnet/dotnet-lint.md` "Enforced by the build", `.claude/rules/qa-dotnet/suite-config.md` | B1 |
| Request and response types that match the contract exactly | 579 Java records, written by hand; 376 contract schemas in `docs/specs/openapi.yaml` `components.schemas`; the TS copies are generated (`frontend` `npm run gen:api`, `packages/client` `npm run gen:api`) | B1 |
| One error envelope on every refusal | `backend/src/main/java/com/tcms/api/Problem.java`, `ProblemEnvelope.java`, `ProblemWriter.java`; contract schema `docs/specs/openapi.yaml:12070` (`Problem`) | B2 |
| The shared API types that are not contract schemas | `backend/src/main/java/com/tcms/api/` (11 files, ~230 lines of code) | B2 |
| Every contract operation answered, real or `501` | 310 operations on 226 paths under `servers: /api/v1` (`docs/specs/openapi.yaml:43`) | B2 |
| Health at `/actuator/health` | Spring actuator; Caddy blocks it from outside (`deploy/shanks/Caddyfile:239`); `backend/src/test/java/com/tcms/ops/HealthReportTest.java` | B2 (endpoint), B3 (database check) |
| The schema, migrated as the owner role, never by the app | Flyway at app start as `tcms_owner` (`application.yml` `spring.flyway`); 15 files `V1__initial_schema.sql`…`V15__project_color.sql`; roles in `deploy/postgres/initdb/10-tcms-roles.sql` | B3 |
| The company context and RLS on every connection | `tenancy/CompanyContext.java`, `CompanyAwareTransactionManager.java:53` (`set_config('app.current_company', ?, true)` in `doBegin`), `CompanyFilter.java`; policy form at `V1__initial_schema.sql:442`; `docs/specs/tenancy-invariants.md` | B3 |
| Entities that map the tables exactly, in house style | 113 hand-written `@Entity` classes; Hibernate `ddl-auto: validate` checks them at boot | B4 (templates, plus the foundation's five tables: `company`, `audit_event`, `instance_audit_event`, `outbox`, `attachment`) |
| Cross-module events, delivered per company | DB outbox: `tenancy/Outbox.java`, `OutboxDispatcher.java`, `OutboxLedger.java`, `OutboxScheduler.java` | B5 |
| Scheduled work that runs inside a company | `tenancy/CompanyContextTaskDecorator.java`, `AsyncTenancyConfiguration.java` | B5 (the per-company job scope; each module plan ports its own jobs) |
| Display keys | `tenancy/DisplayKeys.java` | B5 |
| Evidence, report and raw-report blobs on disk | `storage/` (16 files, ~415 lines of code); roots `tcms.storage.*` in `application.yml` | B6 |
| Integration tests on Postgres 17 with the two-role split, runnable against either backend | `backend/src/test/java/com/tcms/IntegrationTestBase.java`; `tenancy/` (11 test classes), `schema/` (8), `ops/` (2) | Q1, Q2 |
| Module boundaries enforced by the build | ArchUnit: `backend/src/test/java/com/tcms/architecture/ArchitectureRules.java` (`FOUNDATION_MODULES`) | B1 |
| A container and a compose service | `backend/Dockerfile` (Temurin 21), `compose.yaml` service `backend` on :8080 | I1 |
| CI builds and tests it | `.github/workflows/ci.yml` job `backend` (compile only), `tests.yml` job `backend` (nightly); both `runs-on: [self-hosted, tcms-lab]` | I1 |

## 2. What the rewrite keeps fixed, and what it is free to change

**Fixed** — the other two stacks and the schema design must not notice the rewrite:

- **The REST contract.** `docs/specs/openapi.yaml` is unchanged by this plan and by every module
  plan. So are its two TypeScript copies; the C# models become its third generated copy (B1). Same
  paths under `/api/v1`, same JSON member names, the same status codes, the same `Problem` body. A
  contract change during the rewrite needs the user, and lands in both backends.
- **The schema.** The 15 SQL files are copied verbatim into `backend-dotnet/db/migrations/` (D5). The
  tables, the RLS policies, the `tcms_owner`/`tcms_app` split and `FORCE ROW LEVEL SECURITY` stay as
  designed. No schema change lands anywhere until the cutover (D4).
- **The sign-in authority.** HS256 bearer tokens the backend issues itself
  (`components.securitySchemes.bearerAuth`). Keycloak and `deploy/keycloak/tcms-realm.json` are untouched.
- **What each operation does.** The Java code at `1564e33d` and its tests are the specification, and
  the Java backend running in compose is the reference every HTTP test is proven against (D17). A Java
  behaviour the port decides not to keep is a dated `D<n>` in the module plan with both readings, and a
  `dropped` row in the ledger (D18), never a silent difference.

**Free** — there is no real data on any instance, and the user approved a clean wipe at cutover
(2026-12-16):

- No data migration and no compatibility with anything Java wrote: password hashes, encrypted
  provider secrets, session tokens, case-version hashes and the Flyway history table all start fresh.
- Ids, time, JSON, migrations and the persistence layer are chosen for .NET (D5–D12), not copied.

## 3. The rewrite, plan by plan

Sequential — one plan at a time, one session at a time (CLAUDE.md "Running work in parallel — don't").
Each module plan is written when the plan above it lands, from the foundation as built and from T1's
inventory; its number is taken then. Sizes are lines of **code** (comments, blanks and imports
stripped) in the Java at `1564e33d`; the Java carries roughly 1.4 lines of comment per line of code.
Sessions are estimated at ~1.75k lines of Java code per backend task and ~3k lines of Java test code
per `Q` task, plus one gate per plan. The contract models and the scaffolded entities (D15, D16) take
part of the backend work off those numbers; T1's inventory measures how much once it runs.

| Order | Plan | Java modules | Main code | Test code | ≈ Sessions |
|---|---|---|---|---|---|
| 1 | **025 — this plan: the foundation and the tools** | `api`, `tenancy`, `storage` | 1,553 | 2,201 | 11 |
| 2 | Who you are and what you may do | `project`, `identity`, `auth`, `provisioning` | 13,702 | 17,258 | 15 |
| 3 | The test repository | `repository` | 12,096 | 21,480 | 15 |
| 4 | Execution | `execution` | 10,239 | 14,782 | 12 |
| 5 | Documentation and integrations | `documentation`, `integration` | 8,676 | 9,065 | 9 |
| 6 | The tracker and work | `tracker`, `work` | 9,750 | 9,547 | 10 |
| 7 | Reporting | `reporting` | 4,436 | 8,361 | 7 |
| 8 | Clients, staffing, time and billing | `crm`, `staffing`, `time`, `billing` | 6,474 | 3,330 | 6 |
| 9 | Seeding, parity and cutover | the root `com.tcms` files (demo seeder, `migrate-gherkin-source`), then delete `backend/`, rename `backend-dotnet/` → `backend/`, CI, deploy, docs (`be-java`/`qa-java` already removed, 2026-12-16) | ~1,600 | ~600 | ~8 |
| | **Total** | | ~67k | ~86k | **~93** |

**The method every module plan follows** (this plan proves each step on `tenancy` and `storage`):

1. **Plan from the inventory.** The module plan's tasks are cut from T1's `java-inventory.tsv` (sizes per
   type), `endpoint-map.tsv` (the operations and the Java methods behind them) and `queries.tsv`.
2. **Scaffold the module's tables** with B4's script, into `src/Tcms.<Module>/Persistence/`.
3. **A `Q` task (`qa-api-dotnet`)** ports the module's Java integration tests to
   `backend-dotnet/tests/Tcms.IntegrationTests/<Module>/`, each citing the Java class it ports. HTTP tests
   are written black-box and run twice. **Against the Java backend in compose they must pass** — that
   proves the port of the test. **Against .NET they must fail on `501`** — that proves the stub is
   what they hit (D17).
4. **`B` tasks (`be-dotnet`)** port the module: entity behaviour, services, `*Endpoints.cs` over the
   generated contract models, with unit tests in `backend-dotnet/tests/Tcms.<Module>.UnitTests/`. Each
   removes its operations from the stub table, updates its rows in the ledger, and turns the `Q` tests
   green.
5. **The module plan's gate** runs every test that plan wrote, against .NET and the HTTP ones against
   Java too. `check.py --module <module> --strict` passes (no `pending` row), and the stub count goes
   down and never up.

**Cutover is plan 9.** Its precondition is zero stubbed operations, and `check.py --strict` over every
module.

## 4. The solution and the tools

```
backend-dotnet/
  Tcms.slnx                         # .NET 10's solution format (`dotnet new sln` writes .slnx)
  global.json                       # sdk 10.0.405, rollForward latestFeature
  Directory.Build.props             # net10.0, Nullable, TreatWarningsAsErrors, analyzers (PrivateAssets=all)
  Directory.Packages.props          # central package versions — ManagePackageVersionsCentrally
  .editorconfig                     # the analyzer severities of both lint tables
  BannedSymbols.txt                 # production projects
  BannedSymbols.Tests.txt           # test projects, in addition
  .config/dotnet-tools.json         # reportgenerator, dotnet-ef
  db/migrations/V1__initial_schema.sql … V15__project_color.sql   # copied verbatim (D5)
  port/
    java-inventory.tsv              # generated by T1: every Java type
    endpoint-map.tsv                # generated by T1: operation → Java controller method
    queries.tsv                     # generated by T1: every @Query / native query
    ledger.tsv                      # hand-kept: Java type → disposition → .NET type (D18)
  src/
    Tcms.Server/                    # Microsoft.NET.Sdk.Web — Program.cs, composition root, operator verbs, contract stubs
    Tcms.Http/                      # Java `api`: Problem helpers, JSON settings, ids; Contract/ContractModels.g.cs (generated)
    Tcms.Tenancy/                   # company context, TcmsDbContext, GUC interceptor, migrator, entities, outbox, display keys, job scope
    Tcms.Storage/                   # Java `storage`
    Tcms.<Module>/                  # one class library per later Java module
  tools/
    Tcms.ContractGen/               # console: openapi.yaml → src/Tcms.Http/Contract/ContractModels.g.cs (D15)
    Tcms.Scaffold/                  # EF Core design-time project + house-style templates (D16); never referenced by src/
    scaffold.sh                     # throwaway Postgres 17 → migrate → dotnet ef dbcontext scaffold → module folder
  tests/
    Tcms.Http.UnitTests/  Tcms.Server.UnitTests/  Tcms.Tenancy.UnitTests/  Tcms.Storage.UnitTests/
    Tcms.ContractGen.Tests/         # the generated file is current
    Tcms.ArchitectureTests/         # project-reference rules (D8)
    Tcms.IntegrationTests/          # Testcontainers Postgres 17 + WebApplicationFactory, or the Java backend (D17)
scripts/dotnet-port/                # T1: Python run by `uv run` (inline-pinned deps); inventory, endpoint map, check
```

**Packages** (versions pinned in `Directory.Packages.props` at the latest stable for .NET 10, read from
nuget.org, never guessed): `Npgsql.EntityFrameworkCore.PostgreSQL` 10.x,
`Microsoft.EntityFrameworkCore.Design` (only in `tools/Tcms.Scaffold`), `NSwag.Core.Yaml` +
`NJsonSchema.CodeGeneration.CSharp` (only in `tools/Tcms.ContractGen`), `dbup-postgresql`,
`Microsoft.OpenApi` (+ its YAML reader), `NUnit` 4.x, `NUnit3TestAdapter`, `NUnit.Analyzers`,
`NSubstitute`, `Microsoft.Extensions.TimeProvider.Testing`, `Testcontainers.PostgreSql`,
`Microsoft.AspNetCore.Mvc.Testing`, `RestSharp`, `Microsoft.CodeAnalysis.BannedApiAnalyzers`,
`Microsoft.VisualStudio.Threading.Analyzers`, `coverlet.collector`.

**Commands** (run from `backend-dotnet/` unless they say otherwise):

```bash
dotnet build Tcms.slnx                                   # warnings are errors (Directory.Build.props)
dotnet test tests/Tcms.Tenancy.UnitTests                 # one project
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy"   # needs Docker
TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends"
#   ↑ against the Java stack from `docker compose up` at the repo root (D17)
dotnet run --project src/Tcms.Server -- migrate          # the migrator, as tcms_owner (D5)
dotnet run --project tools/Tcms.ContractGen              # regenerate the contract models (D15)
tools/scaffold.sh Tenancy company audit_event instance_audit_event outbox   # D16
# from the repo root:
uv run scripts/dotnet-port/inventory.py                  # regenerate java-inventory, endpoint-map, queries
uv run scripts/dotnet-port/check.py --module tenancy --strict   # D18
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
| `CompanyContext` — a non-inheritable `ThreadLocal` behind a scope guard | `ICompanyContext`, **a property of the DI scope**: set once by the authentication middleware (plan 2) or by `CompanyJobScope` (B5), immutable afterwards. No `AsyncLocal` — it flows into child tasks, which is the leak the Java comment refuses | B3 |
| `CompanyAwareTransactionManager.doBegin` sets `app.current_company` per transaction (`is_local = true`) | `CompanyConnectionInterceptor : DbConnectionInterceptor` runs `SELECT set_config('app.current_company', @company, false)` on **every connection open**, to the scope's company or to `''` for an instance-scoped context. Npgsql's pool reset (`DISCARD ALL` on return) clears it as well | B3 |
| Hibernate `@Filter` on `company_id` (`CompanyFilter`) | An EF Core global query filter on every entity implementing `ICompanyOwned`, applied by convention in `TcmsDbContext.OnModelCreating`; B4's templates mark every scaffolded table with a `company_id` column | B3, B4 |
| RLS + `FORCE ROW LEVEL SECURITY`, app connects as `tcms_app` | Unchanged — the same SQL, the same roles | B3 |

**The trap closed:** in Java, a repository method outside a transaction ran with no company, and
every RLS read returned **zero rows**, silently (CLAUDE.md "A repository interface must carry
`@Transactional(readOnly = true)`"). Here the GUC is set at connection open, so no transaction is needed
to see your own rows. And a company-owned query issued in a scope with **no** company throws
`CompanyContextMissingException` from the interceptor, rather than returning nothing. Fail-closed stays
in the database; the app fails loudly first.

**Instance scope** (`company` and `instance_role_assignment`, the RLS exception list in
`docs/specs/2026-07-30-tcms-erd.md` §0.1) is an explicit `ICompanyContext.Instance` value, asked for only
by the code that legitimately reads before a company exists (sign-in, the per-company job loop, the
operator verbs).

## 6. The error envelope and JSON

- `Problem` is generated from the contract (B1). `ProblemResults` (B2) builds it. Its four optional
  members — `errors`, `permission`, `scope`, `line` — are omitted when null. Every other response writes
  nulls, which is Jackson's default and what the Java does (`repository/BulkResultView.java:47` is an
  `ALWAYS` on one type, not a change of default).
- Instants serialize as UTC ISO-8601 ending in `Z`, as Jackson's `Instant` does. System.Text.Json
  writes a UTC `DateTimeOffset` as `+00:00`, so `Tcms.Http` registers `UtcInstantJsonConverter`.
- Member names are camelCase (`JsonSerializerDefaults.Web`). Enums serialize as the contract's exact
  strings, never as numbers.
- One global exception handler turns an unhandled exception into a `500` `Problem` with a stable code
  and the trace id — never `ex.Message` (`.claude/rules/be-dotnet/dotnet-api.md`).
- A path with no operation answers `404` with the container's `Problem`, as the Java `PreHandlerRefusal`
  does (`openapi.yaml`'s `Problem` comment). A path with an operation that is not ported yet answers
  `501` with `Problem { type: …/not-implemented, title: "Not implemented", status: 501, code: "not-implemented" }`.

## 7. The port tools

**T1's inventory** (`scripts/dotnet-port/`, Python run with `uv run`, dependencies pinned in each
script's inline metadata — `tree-sitter`, `tree-sitter-java`, `pyyaml`):

| File | One row per | Columns |
|---|---|---|
| `java-inventory.tsv` | Java type in `backend/src/main/java` and `backend/src/test/java` (nested types included) | `java_type` (fqn), `kind` (`controller`, `record`, `entity`, `repository`, `service`, `config`, `enum`, `interface`, `test`, `other` — from annotations, supertypes and declaration), `module`, `file`, `line`, `code_lines`, `contract_schema` (the `components.schemas` name when a record's simple name matches one) |
| `endpoint-map.tsv` | contract operation | `method`, `path`, `operation_id`, `java_method` (`Class#method`), `file:line`; plus a `java_only` section for any Java mapping not in the contract |
| `queries.tsv` | `@Query`, `createNativeQuery`, `JdbcTemplate`/`NamedParameterJdbcTemplate` call | `java_method`, `module`, `native` (y/n), `file:line`, `sql` (one line, whitespace collapsed) |

**The ledger** (`backend-dotnet/port/ledger.tsv`, D18) has one row per `java_type`: `disposition` is
`pending`, `ported`, `generated` (a contract model, B1), `scaffolded` (an entity, B4) or `dropped`;
`dotnet_type` is a fully qualified .NET name; `note` is required for `dropped` and says why
(`dropped — Spring Data interface; queries ported into TodoService`). T1 seeds every row as `pending` and
pre-fills `generated` wherever `contract_schema` is set.

**`check.py`** compares the inventory, the ledger and the C# under `backend-dotnet/`. It fails when:

- a Java type has no ledger row;
- a `ported`, `generated` or `scaffolded` row names a .NET type that is not declared under
  `backend-dotnet/src/` or `backend-dotnet/tests/`;
- a `dropped` row has no note;
- (with `--strict`) a row of the named modules is still `pending`.

It prints per-module counts. A module plan's gate runs it with `--strict`; every other task runs it
without.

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
| DbUp (`dbup-postgresql`) | **chosen** | Runs ordered SQL files and journals them; a library, so tests, `scaffold.sh` and the operator verb share it. DbUp sorts names lexically and `V10` would run before `V2`, so the script provider sorts by the numeric `V<n>` prefix |

The app never migrates (`Database.Migrate()`/`EnsureCreated()` are banned symbols). Compose runs
`Tcms.Server migrate` as a one-shot service before the backend (I1). The journal table is
`schema_versions`.

**D6 — One `TcmsDbContext`, owned by `Tcms.Tenancy`, extended by modules.** Each module registers its
assembly; `OnModelCreating` applies that assembly's `IEntityTypeConfiguration<T>`s; module code uses
`db.Set<T>()`. The rule "one DbContext per bounded context" (`dotnet-persistence.md`) is set aside here:
a module's write and its outbox row must commit in one transaction (B5), and 18 contexts would share one
connection and one GUC anyway. The cost is that the model is only whole at runtime, so
`SchemaModelTests` (Q2) checks every mapped table and column against the migrated database — the job
Hibernate's `ddl-auto: validate` did at boot.

**D7 — Company context per DI scope, GUC on connection open, loud failure without a company (§5).**
This replaces a per-transaction GUC whose failure mode was silent. The cost is one `set_config` round
trip per connection checkout, which the Java paid per transaction.

**D8 — One project per module; boundaries enforced by `ProjectReference` and an architecture test.** A
module references only the foundation projects (`Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`, and from
plan 2 `Tcms.Project`, `Tcms.Identity`). The compiler refuses any other import, and
`ModuleReferenceTests` (B1) refuses a `.csproj` that adds one. `tools/` projects are outside the rule
and are never referenced by `src/`. Everything else crosses through the outbox (B5), as in Java.

**D9 — Minimal API endpoint classes, one per Java controller, plus a contract-stub table.** Each module
maps a `RouteGroupBuilder` in `<Resource>Endpoints.cs` with `TypedResults` over the generated contract
models. `ContractStubEndpoints` reads `openapi.yaml` (embedded in `Tcms.Server` at build time) and maps
every operation that no real endpoint has mapped to the `501` handler. `ContractRouteTableTests` asserts
every operation is mapped exactly once (real or stub), that no real endpoint is missing from the
contract, and prints the stub count.

**D10 — Tests: NUnit everywhere; unit tests in the `be-dotnet` lane, integration tests in the
`qa-api-dotnet` lane.** Unit tests construct the class under test (NUnit, NSubstitute,
`FakeTimeProvider`) and never touch Docker. Integration tests run against a target (D17), through
RestSharp. The Java tests are ported by **intent** (the behaviour each asserts), each .NET test class
citing the Java class it replaces.

**D11 — Ids are UUIDv7 from an injected `IIdGenerator`; time comes from an injected `TimeProvider`.**
`Guid.NewGuid()` and `DateTime(Offset).(Utc)Now` are banned symbols. Version 7 orders by creation time,
which keeps the B-tree inserts at the right edge.

**D12 — JSON and errors as §6.**

**D13 — Gates run locally** (user, 2026-12-16). No task runs anything on shanks or through
`~/bin/tcms-remote`.

**D14 — This plan is the foundation and the tools; the modules are plans 2–9 of §3, written one at a
time.** About 93 sessions in one file would be a file no session can read. Each module plan is written
against the foundation as built and cut from T1's inventory, rather than guessed now.

**D15 — Contract models are generated from `openapi.yaml`, never translated from the Java records**
(user, 2026-12-16).

| Option | Verdict | Why |
|---|---|---|
| Translate the 579 Java records by hand | rejected | ~376 of them restate a contract schema that already exists in machine-readable form; every hand copy is a place for a member name, nullability or enum value to drift |
| A Java-to-C# converter (JavaToCSharp, Tangible's Java to C# Converter) | rejected | They convert syntax, not Jackson annotations, Spring or `Optional`; the output needs hand repair at every record |
| Kiota / openapi-generator | rejected | Kiota emits client models bound to its own runtime abstractions; openapi-generator's `aspnetcore` target generates controllers and a model style this plan does not use |
| NSwag/NJsonSchema C# generator in a small `tools/Tcms.ContractGen` console | **chosen** | Records with System.Text.Json attributes, nullable reference types, string enums; the same run-a-command shape as the two TS copies |

The output is `src/Tcms.Http/Contract/ContractModels.g.cs`, namespace `Tcms.Http.Contract`, committed.
`ContractModelsFreshnessTests` regenerates in memory and fails on any difference. Records that are not
contract schemas (~200) are still ported by hand.

**D16 — Entities are scaffolded from the migrated database through house-style templates.**
`dotnet ef dbcontext scaffold`, run by `tools/scaffold.sh` against a throwaway Postgres 17 migrated by
DbUp, uses EF Core's customizable T4 templates (`dotnet new ef-templates`, kept in
`tools/Tcms.Scaffold/CodeTemplates/EFCore/`). They emit one entity class and one
`IEntityTypeConfiguration<T>` per table, with explicit table and column names, a private parameterless
constructor, `{ get; private set; }` properties and `ICompanyOwned` on every table with `company_id`.
Each run names one module's tables, so EF creates navigations only within the module. Column mappings
are right by construction; the Java entities' behaviour (methods, invariants) is ported by hand onto the
scaffolded classes. Design-time packages live only in `tools/Tcms.Scaffold`.

**D17 — HTTP integration tests run against either backend; Java is the reference.** `TCMS_TEST_TARGET`
selects the target:

- `dotnet` (default): in-process `WebApplicationFactory<Program>` over a Testcontainers Postgres 17.
- `java`: the stack from `docker compose up` at the repo root — the API at `TCMS_TEST_BASE_URL`
  (default `http://localhost:8080`), the database at `TCMS_TEST_OWNER_CONNECTION` for seeding as
  `tcms_owner`.

The schema is identical, so SQL seeding works on both. Tests that exercise the API are
`[Category("BothBackends")]`; tests that reach into .NET internals (`TcmsDbContext`, the interceptor) are
`[Category("DotnetOnly")]`. A ported HTTP test is proven against Java before it is trusted against
.NET. Its expected first .NET result is red on `501`.

**D18 — Every Java type is accounted for by a computed check.** The ledger and `check.py` (§7). A Java
class that nobody ported and nobody dropped is a failure, not an oversight found at cutover (CLAUDE.md:
"A schema-wide or catalogue-wide invariant needs a computed check, not a careful reading").

**D19 — The contract generator is `GenerateAsync(string yaml, CancellationToken) → Task<string>`, not
`Generate(string yaml) → string` (B1, 2026-12-16).** Plan reading: a synchronous pure function.
As built: NSwag's only YAML reader, `OpenApiYamlDocument.FromYamlAsync`, is asynchronous (it resolves
`$ref`s through an async resolver), and blocking on it is `VSTHRD002`, an error here. The function is
still pure — no I/O, the same YAML always gives the same text — so the freshness test awaits it.

**D20 — A contract schema that lists its properties is generated closed (B1, 2026-12-16).** JSON Schema
reading: `additionalProperties` unset means open, and NJsonSchema then gives 348 of the records a
mutable `[JsonExtensionData] AdditionalProperties` bag that captures undeclared members on read and
re-emits them on write (`Problem` among them, which would echo a client's stray keys in a refusal).
The contract's reading, chosen: it writes `additionalProperties: true` only on its free-form maps
(`grounding`, `parameters`, `config`, `filter` — no listed properties; these generate as `object`) and
never on a schema that lists properties, so an unset value there means "these and no others".
`ContractModelGenerator.ClosePropertySchemas` sets `AllowAdditionalProperties = false` on every schema
with properties and no `additionalProperties` schema before generating; a schema with an explicit
`additionalProperties` schema keeps its bag (`ContractModelGeneratorTests`). Generated file: 0 bags.

**D21 — The port files as T1 built them, where they differ from §7 (T1, 2026-12-16).** Each item gives
§7's reading, then the one chosen.

- *Ledger columns.* §7: `java_type`, `disposition`, `dotnet_type`, `note`. Built: a `module` column
  after `java_type`, so `--module` and a grep work on the ledger alone, and a row whose Java type has
  left the inventory keeps a module.
- *The `generated` pre-fill.* §7 says the disposition only. Built: also `dotnet_type`
  `Tcms.Http.Contract.<Schema>`, because B1 had landed and all 96 resolve in `ContractModels.g.cs`, so
  `check.py` proves each one instead of letting an empty type pass.
- *Which names pre-fill.* §7: a record whose simple name matches a schema. Kept exactly. The 166
  records named `<Schema>View` and the 41 enums named like a schema are only printed, because a rule
  based on near-matches would be a guess and a wrong `generated` row would pass the check. Each module
  plan confirms its own rows. D15's ~376 was an estimate; 96 is the measured number.
- *`check.py` failures.* §7 lists four. Built: those four, plus three more. With `--strict`, a
  `ported`/`generated`/`scaffolded` row with no `dotnet_type` fails, because otherwise it would pass
  forever. Always, a disposition outside the five fails (a typo is not a disposition), and so does a
  second row for one `java_type`.
- *`java_only`.* §7: "a `java_only` section". Built: a first column `section` (`contract` | `java_only`)
  in the same TSV. The file stays one table; a reader filters with `awk -F'\t' '$1=="java_only"'`.
  The `java_only` path is the Java path as written, `/api/v1` included.
- *`queries.tsv` scope.* §7 names `@Query`, `createNativeQuery` and `JdbcTemplate` calls. The Java has
  no `JdbcTemplate`. Built: those, plus `createQuery` with a string (14 JPQL calls; §1's 308 counted
  them) and JDBC `prepareStatement`/`execute*` with SQL (`CompanyAwareTransactionManager`'s
  `set_config` is one). Criteria-API `createQuery(criteria)` calls are not SQL and are skipped. Main
  code only: test SQL is seeding, which goes across with its test class.
- *`code_lines`.* Each line counts once, toward the innermost type that contains it, so a module's
  total is the sum of its rows. An outer type's count does not include its nested types.
- *The test gate.* `uv run --with pytest` gives pytest alone, so `tests/conftest.py` installs the pins
  from `_java.py`'s PEP 723 block with `uv pip install --target` into a temp directory and adds it to
  `sys.path`. The gate command stays as written. It needs `uv` on PATH, which I1's CI job has.

**D22 — The `501`'s stable code is its `type`, and the `500` names its trace id in `detail` (B2,
2026-12-16).** Plan reading (§6, and `dotnet-api.md`'s "a stable error code and the trace id"): a `501`
`Problem` with `code: "not-implemented"`, and a `500` carrying a code and the trace id as members. Built:
the contract's `Problem` has neither member and is closed (D20), and adding one is a contract change
(D3, D4). So the code travels the way the contract's four gherkin refusals carry theirs — as `type`:
`not-implemented`. The `500` keeps the Java container's `about:blank` and title, and its `detail` says
"quote trace id <id>: the server log has the detail under it" — the only member a client already prints
verbatim. Every other container refusal (400, 404, 405, 406, 415) is the Java `ProblemErrorAttributes`
body word for word, which Q2's `UnknownPathTests` compares across both backends.

**D23 — The stub table reads the contract with YamlDotNet, not Microsoft.OpenApi (B2, 2026-12-16).** Plan
reading (§4, D9, B2): `Microsoft.OpenApi` and its YAML reader. Built: `Microsoft.OpenApi.YamlReader` 3.11.1
(SharpYaml) refuses `openapi.yaml` at line 8255, `schema: { type: string, example: token:issue }` — a plain
scalar holding `:` inside a flow mapping, which YAML 1.2, PyYAML, NSwag and both TypeScript generators
accept — and the contract does not change (D4). YamlDotNet 18.1.1, the parser NSwag reads the same file
with in B1, loads it; the table needs only each path and its methods. Second difference: 205 of the 310
operations declare no `operationId`, so `ContractOperation` is `(Method, Path)` and the `501`'s detail names
the contract template (`GET /projects/{projectId}`), never the request's own path.

**D24 — The web host requires `ConnectionStrings:App` only; `:Owner` is required by `migrate` only (B3,
2026-12-16).** Plan reading (B3): `ConnectionStrings:App` and `:Owner` bound to options with
`ValidateOnStart()`. Built: both keys bind to one `TcmsConnectionStrings`, but the host validates `App`
and the verb validates `Owner`. Requiring `Owner` at host start would make every deployment hand the
`tcms_owner` password to the process that serves traffic — the privilege split
`deploy/postgres/initdb/10-tcms-roles.sql` exists to keep, and the reason the Java gave Flyway its own
`DB_MIGRATION_USER`. The .NET host never migrates, so it never needs the owner.

**D25 — B3's tenancy seams take .NET shapes where the plan named Java ones (B3, 2026-12-16).** Each item
gives the plan's reading, then the one built.
- *`ICompanyContext.Instance`* (§5: "an explicit `ICompanyContext.Instance` value"). Built: a state of the
  scope — `CompanyContext.EnterInstance()`, read as `ICompanyContext.IsInstance` — because the context is
  a scoped object set once, not a value passed around; a third state, "nobody set it", is what the
  interceptor refuses.
- *"IOutbox and IDisplayKeys with the Java signatures."* Built: `IOutbox.Record<TPayload>(aggregateType,
  Guid? aggregateId, eventType, payload)` stays synchronous (it adds a row to the caller's unit of work)
  and is generic rather than `object`, so System.Text.Json serializes the declared type;
  `RecordCoalescedAsync(eventType, ct)` and `IDisplayKeys.AllocateAsync(type, count, ct)` are
  asynchronous because each queries the database first. `allocate` returns `DisplayKeyAllocation` (the
  Java nested `Allocation`, with `SeqAt`/`KeyAt` ported and tested), and the nested `EntityType` is
  `DisplayKeyEntityType` (one type per file). B5 may reshape these before any caller exists; it records
  that as its own `D<n>`.

**D26 — `backend-dotnet` publishes on host port 8082, not 8081 (I1, 2026-12-16).** Plan reading (I1, G1):
host port 8081. Built: `127.0.0.1:${DOTNET_BACKEND_PORT:-8082}:8080`. `docker compose --profile dotnet up`
starts every un-profiled service as well, and `keycloak` already publishes `${KEYCLOAK_PORT:-8081}` — on
the same number inside and out, because the port is part of its issuer URL, so it cannot be the one to
move. With 8081 the dotnet backend would fail to bind on the plan's own command, and a `curl :8081` would
reach Keycloak. `postgres-dotnet` keeps 5433 as planned (`DOTNET_DB_PORT`). Lane B shifts both by 1000
(6433, 9082). G1's prompt is rewritten to curl 8082; its task block still says 8081 and this entry
overrides it.

**D27 — Scaffolded entities carry no navigation properties (B4, 2026-12-16).** Plan reading (D16): "Each
run names one module's tables, so EF creates navigations only within the module" — navigations exist,
bounded by the run. Built: none at all. A foreign key between two tables of one run is a relationship
without navigations in the configuration (`builder.HasOne<Company>().WithMany().HasForeignKey(…)`, with
its constraint name and delete behaviour); one to a table outside the run stays a scalar id, as before.
Why: the Java entities these five port hold scalar ids, not associations; the first navigations EF made
were `Company.AuditEvents`, `Company.Outboxes` and `Company.InstanceAuditEvents` — collections nobody
should load — and dropping them also drops the `= null!` a required reference navigation needs under
nullable. A later module that ports a Java `@OneToMany` aggregate (`TestCase` → `TestStep`) adds a
template rule for it and records it as its own `D<n>`.

**D28 — `ICompanyOwned` marks a NOT NULL uuid `company_id`, not any `company_id` (B4, 2026-12-16).** Plan
reading (D16, the B4 prompt): "`ICompanyOwned` on every table with a `company_id` column". Built: only
where that column is `uuid NOT NULL` — ERD §0.1's rule for a company-owned table. `instance_audit_event`
has a nullable `company_id` naming the company an operator acted on; it is on the RLS exception list, and
the company filter on it would hide every row from the operator (the instance scope folds the filter to
`WHERE FALSE`). `company` has no such column. `ScaffoldedMappingTests` and `TcmsModelTests` pin both.

**D29 — Entity names keep the Java name, through a design-time pluralizer; behaviour goes in
`<Entity>.Behaviour.cs` (B4, 2026-12-16).** Plan reading (D16, B5): the scaffolded class is whatever EF
names it, and B5 builds "`Outbox : IOutbox`" beside "the scaffolded Outbox entity". EF names a class by
singularising its table, so `outbox` became `Outbox` — the name of the Java *service* B5 ports, while the
Java row is `OutboxEntry`. Built: `tools/Tcms.Scaffold` registers `TcmsPluralizer` through
`IDesignTimeServices` — Humanizer, as EF's default, plus a map from EF's candidate name to the Java name
(`Outbox` → `OutboxEntry`, the only entry). EF then names the class *and its files* `OutboxEntry`; a rename
inside the templates could not have renamed the files EF writes. The `Outbox` name stays free for B5's
`IOutbox` implementation. A later module whose Java entity name differs from its table's singular adds a
row to the map. The scaffolded files are `<Entity>.cs` and `<Entity>Configuration.cs`; a hand-written
partial is `<Entity>.Behaviour.cs` in the same folder and namespace (`Tcms.<Module>.Persistence`), which
`scaffold.sh` never writes.

**D30 — The Java target's owner connection defaults to what compose reads, at run time (Q1, 2026-12-16).**
Plan reading: `TCMS_TEST_OWNER_CONNECTION` defaults to `.env.example`'s values on `localhost:5432`, which
would put `local-owner` in the suite's source. Built: with the variable unset, `Target.JavaOwnerConnectionString`
reads `DB_PORT` and `DB_MIGRATION_PASSWORD` from the repo root's `.env` — what `docker compose up` actually
used — falling back to `.env.example`, on `localhost`, database `tcms`, user `tcms_owner`. Same default on
an untouched checkout, no credential in code, and right when someone changed `.env`.

**D31 — `CompanyFilterTests` boots a second host as the superuser (Q1, 2026-12-16).** Plan reading: the
harness runs the host as `tcms_app` only. Built: one fixture also starts a `TcmsAppFactory` over the
superuser connection, so "the filter alone" is observable — RLS polices every other role, the owner
included. It is ground truth, like the Java's `superuserConnection()`, and the same test asserts that host
sees both companies with the filter lifted, so it cannot silently become a policed connection.

**D32 — The outbox tests reach B5's unbuilt types through `Harness/OutboxBinding`, which B5 binds (Q2,
2026-12-16).** Plan reading: the tests are "written against `IOutbox`/`IDisplayKeys` as B3 declared them", and
fail on `NotImplementedException("B5")` only. But B3 declared no dispatcher, ledger claim, handler interface or
options, and a test naming a type that does not exist does not compile. Built: the tests call `IOutbox` and
`IDisplayKeys` directly, and everything else through `OutboxBinding` — `DispatchDueAsync(scope)`,
`ClaimAsync(scope, id, now)`, `Validate(OutboxSettings)` (the failures, empty when valid), `BackoffAfter(settings,
attempt)` throw `NotImplementedException("B5")`; `AddHandlers(services, handlers)` registers nothing yet;
`HostSettings` is the fixture host's configuration, section `Tcms:Outbox` (`Enabled`, `Interval`, `Lease`,
`MaxAttempts`, `Backoff:<n>`; `BatchSize` too). B5 replaces those bodies with calls to its own types and edits no
test file; the binding is harness, the tests are the spec. A refusal names the option in its .NET spelling
(`Interval`, `BatchSize`, `MaxAttempts`) and the lease rule says "delivered twice", as the Java's did. The Java's
"recording outside a transaction is refused" has no .NET subject under D25 (`Record` adds to the caller's unit of
work, so nothing reaches the table until that work commits); its intent is the two tests "a producer that never
commits / rolls back leaves no event".

**D33 — The unknown-path test signs in on Java and is anonymous on .NET (Q2, 2026-12-16).** Plan reading: an
unknown `/api/v1/…` path answers `404` with the contract's `Problem` on both backends. Measured: the Java refuses
an *anonymous* request to any non-public path with a bodiless `401` before routing; the .NET has no
authentication until plan 2 and answers `404` `Problem`. Built: `SessionTokenProvider` seeds an active account
with a `{bcrypt}` hash (`BCrypt.Net-Next`, cost 4 — the Java accepts bcrypt only) and signs in through the real
`POST /auth/login` on Java; on .NET it returns `string.Empty`. Both then answer the identical `404` body. The
divergence is real and left visible rather than tested: **an anonymous unknown `/api/v1` path is `401` on Java and
`404` on .NET.** A test of it would be red on .NET for a plan-2 reason, outside this gate; plan 2 adds it as
BothBackends and deletes the provider's .NET branch.

**D34 — The health body differs; the test asserts what both must hold (Q2, 2026-12-16).** Java:
`{"status":"UP","groups":["liveness","readiness"]}` as `application/vnd.spring-boot.actuator.v3+json`. .NET:
`{"status":"UP"}` as `application/json`. The contract does not describe `/actuator/health`, and the only consumer
in this repository curls it with `-f`. `HealthTests` asserts `200` and `UP`; `HealthReportDto` declares `groups`
so the Java body reads under the refuse-unmapped rule. Whether the .NET serves Spring's probe groups (and
`/actuator/health/liveness|readiness`) is the cutover plan's decision, with whatever deployment probes them.

**D35 — Q2 fixed the .NET clock: `MicrosecondTimeProvider` (Q2, 2026-12-16).** Plan reading: Q tasks write tests,
B tasks write `src/`. Found: `AddTcmsHttp` registered `TimeProvider.System` — 100 ns ticks against a
microsecond `timestamptz` — the Java defect `ClockResolutionTest` exists for (handoff §58; the Java bean is
`Clock.tick(systemUTC(), 1µs)`). Per plan-format §5 a failure in a task's way is its to fix, so Q2 added
`src/Tcms.Http/MicrosecondTimeProvider.cs` (truncates `GetUtcNow`; timestamps and timers pass through) and its
registration, with `MicrosecondTimeProviderTests` (a 100 ns base clock, red on every platform). `ClockTests` is
DotnetOnly, not BothBackends as the deliverable grouped it: its subject is the host's in-process registration,
and the Java exposes no anonymous HTTP surface that stamps time.

**D36 — B5's outbox and job scope take these shapes (B5, 2026-12-16).** Each item gives the plan's reading,
then the one built.
- *The per-company `catch` sits on `OutboxDispatcherService`.* Built: on `CompanyJobScope`, the loop every job
  runs, so every module's scheduler inherits the isolation instead of re-writing it; the service keeps one catch
  around a whole run (the company list unreadable). `ForEachCompanyAsync(work, cancellationToken)` returns
  `CompanyJobRun(Companies, Failed)`; `RunInCompanyAsync(companyId, work, ct)` is the one-company form, which the
  dispatcher uses for a handler's scope.
- *`IOutboxHandler<TEvent>` mirrors the Java `OutboxHandler` (`eventType()` + `handle(message)`).* Built: the event
  type is given at registration — `services.AddOutboxHandler<TEvent, THandler>(eventType)` — and the handler gets
  `HandleAsync(OutboxMessage, TEvent payload, ct)`, the payload read with `TcmsJson.Options` into the consumer's
  own type (a module may not reference the producer's, D8). A payload that does not read parks the row `DEAD`,
  the case the Java's `dead()` comment names and its code never reached.
- *`src/Tcms.Tenancy/Outbox/` is a namespace.* Built: its types are in `Tcms.Tenancy` — `Tcms.Tenancy.Outbox`
  would collide with the class `Outbox` the plan names — and `Jobs/` is `Tcms.Tenancy.Jobs`.
- *`OutboxStatus` constants "in the partial".* Built: `Persistence/OutboxStatus.cs` and `CompanyStatus.cs`, static
  classes of string constants beside the partials — same intent (no template rule, no scaffolded file edited), one
  type per file.
- *`Tcms.Tenancy` references nothing (B3).* Built: it references `Tcms.Http` (`IIdGenerator` for row ids,
  `TcmsJson.Options` as the outbox's one serializer configuration) and the ASP.NET Core shared framework (hosting,
  options binding, logging). Both are foundation; `Tcms.Http` must therefore never reference `Tcms.Tenancy`.
- *`OutboxOptions.Backoff` defaults to the Java ladder.* Built: empty means `OutboxOptions.DefaultBackoff`
  (1m, 5m, 15m, 1h, 6h), because the configuration binder appends to a list it finds filled — `Backoff:0 = 0`
  would have become a six-rung ladder starting at one minute, and Q2's exhaustion test would have waited.
- *The Java settles success inside the handler's `try`.* Built: after it, so a failed settle is the company's
  failure, not recorded as the handler's; the row stays leased and is redelivered after the lease — the same
  at-least-once the lease already implies. The dispatcher also refuses an ambient `System.Transactions` scope.
- *"Every com.tcms.tenancy row ported or dropped."* Three rows are not B5's subject: `TokenContext`,
  `TokenContext.ApiTokenPrincipal` (the API-token principal — authentication, plan 2) and
  `ProjectKeySequenceSchemaTest` (project creation — plan 2's project module; B3 already called it plan 2's). They
  are `dropped` with notes naming plan 2, which re-files them `ported`. The alternative — leaving them `pending` —
  fails this task's `--strict` gate and G1's.

**D37 — Storage's names, and when a root is checked (B6, 2026-12-16).** Each item gives the plan's reading,
then what was built.
- *"`BlobRoot` (refuses a path that resolves outside its root)."* The Java has a `BlobRoot` too, and it is the
  enum naming the three roots, while the class that refuses an escaping key is `FilesystemBlobStore`. Built: the
  plan's name wins. `Tcms.Storage.BlobRoot` is the directory class (the Java `FilesystemBlobStore`, internal, held by
  each store), and the Java enum is `Tcms.Storage.StorageRoot` (`Evidence`, `Reports`, `RawReports`; `Label()` gives
  `evidence` / `reports` / `raw-reports`). The ledger rows say so.
- *The Java refuses to start when a root cannot be created or written (`FilesystemBlobStore`'s constructor, run
  when Spring builds the beans).* Built: the same check, in `BlobRoot`'s constructor, so a .NET store refuses when
  DI first builds it, which is not at host start. The stores are lazy singletons. Checking at start, through a
  validator, a hosted service or a health check, would stop the in-process test host on a developer machine:
  `TcmsAppFactory` (Q1, read-only to B6) sets no `Storage:*` keys, and the defaults (`/var/lib/tcms/*`, the image's
  directories) cannot be created there. `StorageOptionsValidator` checks only the shape on start (roots named, file
  limit ≥ 1, request limit greater than the file limit). Reversal: the first plan that maps an upload endpoint has its
  qa task set the three roots in the harness, then moves the probe to start-up and records it here.
- *"The size limits as options."* Built: `Storage:MaxFileBytes` (10 MiB) and `Storage:MaxRequestBytes` (12 MiB),
  applied per endpoint by `WithUploadLimits(options)`: `IFormOptionsMetadata.MultipartBodyLengthLimit` and
  `IRequestSizeLimitMetadata`. They are not applied globally, because Kestrel's request limit would hold every JSON
  body to a file's limit, and Spring's `max-request-size` applies to multipart requests only.

## Open questions

| # | Question | Options | Blocks | Owner |
|---|---|---|---|---|
| 1 | Does the .NET backend get a telemetry base (OpenTelemetry traces, metrics and logs) now, or keep the Java's level (health only, no OTel)? | (a) health only now, OTel as its own plan after cutover; (b) OTel in plan 2, so every module plan instruments as it ports | nothing in 025 (G1 records the telemetry smoke as not applicable); plan 2's scope | Aleksandar |

## 8. Tasks

### T1 — The port inventory, endpoint map, query list, ledger and check

**Stack:** `infra` · **Agent:** `tooling-engineer`
**Deliverable:** `uv run scripts/dotnet-port/inventory.py` writes `backend-dotnet/port/java-inventory.tsv`
(one row per Java type in `backend/src`, main and test), `endpoint-map.tsv` (all 310 contract operations
mapped to a Java method, and any `java_only` mappings listed) and `queries.tsv`. `ledger.tsv` holds a row
for every inventory type, pre-filled `generated` where a contract schema matches and `pending`
otherwise. `uv run scripts/dotnet-port/check.py` runs, and its unit tests pass.
**Depends on:** —
**Budget:** ~118k — floor 25k, `tooling` skills (`cli-builder`, Python lane) 16k, plan §3 §7 D15 D18 6k,
a sample of Java controllers, records, entities and repositories as parser fixtures ~12k, the
`openapi.yaml` `paths` keys and `components.schemas` names (read by the script, sampled by you) 4k,
8 files created 16k, the generated TSVs sampled, not read whole 4k, commit, diff and gate read-back 10k,
churn ×1.2
**Gate: own tests** — `uv run --with pytest pytest scripts/dotnet-port/tests -q`,
`uv run scripts/dotnet-port/inventory.py`, `uv run scripts/dotnet-port/check.py` (exits 0; `pending`
rows are allowed without `--strict`). Do not run any other suite.

- `scripts/dotnet-port/inventory.py`, `check.py`, `_java.py` (tree-sitter parsing: type declarations
  with nesting, annotations, supertypes, code lines without comments/blanks/imports, class- and
  method-level `@RequestMapping`/`@GetMapping`/`@PostMapping`/`@PutMapping`/`@PatchMapping`/`@DeleteMapping`
  paths and methods, `@Query` values and native-query string literals), `_contract.py` (operations and
  schema names from `docs/specs/openapi.yaml`), `README.md` (what each file holds, the ledger's
  dispositions, the commands).
- Each script carries PEP 723 inline metadata pinning its dependencies and `requires-python = ">=3.12"`,
  so `uv run` needs no project setup (the system Python is 3.9).
- Path matching for the endpoint map: the class mapping's `/api/v1` prefix is stripped, and path
  variables compare by position, not name.
- `inventory.py` regenerates the three generated TSVs and **adds** ledger rows for new Java types. It
  never rewrites an existing ledger row.
- `scripts/dotnet-port/tests/` with small Java fixtures: a nested record, an annotated entity, a
  controller with class and method mappings, a repository with `@Query` and a native query, a comment
  that looks like an annotation.
- **Not in T1:** any .NET code (B1 onward), and filling ledger rows other than the `generated`
  pre-fill.
- **As built (2026-12-16):** `scripts/dotnet-port/` — `_java.py`, `_contract.py`, `_tsv.py` (TSV I/O,
  the ledger's columns and its append-only merge; a ninth file the plan did not name), `inventory.py`,
  `check.py`, `README.md`, `.gitignore`, and `tests/` (`conftest.py`, `test_java.py`, `test_inventory.py`,
  `test_check.py`, fixtures under `tests/fixtures/`: 6 main Java files, 1 test Java file, a small
  contract). Pins: `tree-sitter==0.27.0`, `tree-sitter-java==0.23.5`, `pyyaml==6.0.5`. Gate, run
  locally: pytest `29 passed`; branch coverage 87–100% per script (`_contract` 100, `_java` 90, `_tsv`
  87, `check` 94, `inventory` 95, measured with `pytest-cov`). `inventory.py` prints: **2,972 Java
  types** (main 2,108 · test 864) — config 24, controller 87 (86 `@RestController` + 1
  `@ControllerAdvice`), entity 112, enum 101, interface 142, other 84, record 1,129, repository 112,
  service 317, test 864; code lines main 69,261 · test 93,650 (`api` + `tenancy` + `storage` = 1,544 main
  / 2,201 test, against §3's 1,553 / 2,201); **310/310 operations mapped**, each to exactly one Java
  method, **0 `java_only`**; **292 queries** (native 145, JPQL 147); ledger 2,972 rows, **96 `generated`**,
  2,876 `pending`. `check.py` exits 0. Two counts differ from §1: records are 1,129, not 579 (nested
  records counted; a grep of `record X(` gives 1,145), and `@Entity` classes are 112, not 113. **D15's
  "~376 records restate a contract schema" does not hold by name**: 96 match exactly, 166 more are
  `<Schema>View`, and 41 enums share a schema's name; the last two are printed, not pre-filled (D21).
  Divergences from §7: D21.

### B1 — The solution, its analyzers, and contract models generated from the contract

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `dotnet build backend-dotnet/Tcms.slnx` is clean with warnings as errors.
`dotnet run --project tools/Tcms.ContractGen` writes `src/Tcms.Http/Contract/ContractModels.g.cs`, one
type per `components.schemas` entry (376). `ContractModelsFreshnessTests` and `ModuleReferenceTests`
pass.
**Depends on:** —
**Budget:** ~118k — floor 25k, `be-dotnet` skills 16k, plan §2 §4 D8 D15 8k, NJsonSchema/NSwag
generator settings (official docs) 5k, the `Problem` and three other schemas of `openapi.yaml` as
spot checks 4k, 12 files created 24k, rule-glob edits 4k, the generated file sampled by grep, never
read whole 2k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.ArchitectureTests`, then the coverage
floor (§4) over `tools/Tcms.ContractGen/**`. Do not run the unfiltered suite.

- The solution files of §4: `Tcms.slnx`, `global.json`, `Directory.Build.props`,
  `Directory.Packages.props`, `.editorconfig` (every `error` row of both lint tables, plus
  `VSTHRD200 = suggestion`), `BannedSymbols.txt` and `BannedSymbols.Tests.txt` as the two rule files
  give them, and `.config/dotnet-tools.json` with `reportgenerator` and `dotnet-ef` (10.x).
- `tools/Tcms.ContractGen`: reads `../docs/specs/openapi.yaml` (`NSwag.Core.Yaml`), generates with
  `NJsonSchema.CodeGeneration.CSharp` (records, System.Text.Json, nullable reference types, string
  enums, namespace `Tcms.Http.Contract`), writes `src/Tcms.Http/Contract/ContractModels.g.cs` with an
  `<auto-generated>` header. Its core is a pure function `Generate(string yaml) → string` so the
  freshness test can call it.
- `src/Tcms.Http` (an empty library apart from the generated file), `src/Tcms.Server` (a minimal
  `Program.cs` that builds and returns; B2 fills it).
- `tests/Tcms.ContractGen.Tests` → `ContractModelsFreshnessTests` (regenerate in memory, compare to the
  committed file) and `RequiredMembersTests` (a schema's `required` member is non-nullable in C#; an
  optional one is nullable — sampled across five schemas, `Problem` among them).
- `tests/Tcms.ArchitectureTests` → `ModuleReferenceTests` (parses every `src/**/*.csproj`; a module may
  reference only the D8 foundation list, kept as one constant; nothing in `src/` references `tools/`).
- Fit the rule globs, as `be-dotnet:rules` and `qa-dotnet:rules` step 5 describe: add
  `"backend-dotnet/src/**/*.cs"` and `"backend-dotnet/tools/**/*.cs"` to `.claude/rules/be-dotnet/dotnet.md`,
  `"backend-dotnet/src/Tcms.Server/appsettings*.json"` to `dotnet-config.md`,
  `"backend-dotnet/tests/Tcms.ArchitectureTests/**/*.cs"` and `"backend-dotnet/tests/Tcms.ContractGen.Tests/**/*.cs"`
  to `dotnet-tests.md`, `"backend-dotnet/tests/Tcms.IntegrationTests/**/*.cs"` to
  `.claude/rules/qa-dotnet/automation.md` and `api.md`, and `"backend-dotnet/tests/Tcms.IntegrationTests/**/*.csproj"`
  to `suite-config.md`.
- `CLAUDE.md` "Working agreement", the `openapi.yaml` bullet: "regenerate **both** copies" becomes the
  three copies, naming `dotnet run --project backend-dotnet/tools/Tcms.ContractGen`.
- **Not in B1:** the envelope, the stubs and health (B2); the database (B3).
- **As built (2026-12-16):**
  - `dotnet build Tcms.slnx`: 0 warnings, 0 errors (`TreatWarningsAsErrors`); `dotnet format
    --verify-no-changes` clean. Gate: `Tcms.ContractGen.Tests` 23 passed, `Tcms.ArchitectureTests` 6
    passed; branch coverage over `tools/Tcms.ContractGen/**` **100% (10 of 10)**, line 88.8% (only the
    top-level `Program.cs` is unexecuted by tests; it was run by hand from `backend-dotnet/` and from
    the repo root, and wrote a byte-identical file).
  - Pins (nuget.org, 2026-12-16): NSwag.Core.Yaml 14.8.0, NJsonSchema.CodeGeneration.CSharp 11.6.2,
    BannedApiAnalyzers 5.6.0, Threading.Analyzers 18.13.4, NUnit **4.6.1** (5.0.0 exists; §4 says 4.x),
    NUnit3TestAdapter 6.4.0, NUnit.Analyzers 4.16.0, Microsoft.NET.Test.Sdk 18.13.0, coverlet.collector
    10.1.1; tools reportgenerator 5.6.3, dotnet-ef 10.0.16. `Microsoft.Extensions.TimeProvider.Testing`
    and the rest of §4's list are not pinned yet: each lands with the task that first uses it.
  - Generator: `tools/Tcms.ContractGen/ContractModelGenerator.cs` — `ClassStyle = Record` +
    `GenerateNativeRecords` (real C# `record`s with a `[JsonConstructor]` and `init` properties — no
    template override was needed), `JsonLibrary = SystemTextJson`, `JsonLibraryVersion = 10.0` (emits
    `[JsonStringEnumMemberName]`, which STJ honours; `[EnumMember]` alone it ignores),
    `GenerateNullableReferenceTypes` + `GenerateOptionalPropertiesAsNullable`, no data annotations,
    `IReadOnlyList`/`IReadOnlyDictionary` collections. `GeneratorBase.GenerateFile()` casts its root to
    one `JsonSchema`, so a private `CSharpGenerator` subclass renders the registered component schemas.
    Divergences: D19 (async signature), D20 (closed schemas).
  - Output: `ContractModels.g.cs`, ~23.5k lines, **468 public types: all 376 component schemas**
    (`ContractModelsFreshnessTests.Should_DeclareOneTypePerComponentSchema…` checks every name) **plus
    92 named from inline enums and objects** (e.g. `ProblemScope`, `BulkOperationAction`). `format:
    date` members are `DateTimeOffset` with a generated `DateFormatConverter` (`yyyy-MM-dd`). Optional
    members carry no `[JsonIgnore]`: they serialize as `null` until B2's JSON options say otherwise.
  - Also built: `BackendRoot.Find(start, fileExists)` (finds `backend-dotnet/` from inside, below or the
    repo root), `ContractPaths`, `ContractModelGeneratorTests`, `BackendRootTests`;
    `tests/Tcms.ArchitectureTests/{ModuleRules,ProjectGraph,ProjectNode}.cs` — `ModuleRules.FoundationModules`
    is the one D8 constant, `Tcms.Server` the one exempt composition root, and a `src/` project may
    reference nothing outside `src/`. Synthetic graphs prove each rule reports a violation.
  - `BannedSymbols.Tests.txt` is the union of be-dotnet's test list and qa-dotnet's suite list
    (`suite-config.md`), deduplicated — one test-project file serves both lanes, and a repeated symbol
    would raise RS0031. `Directory.Build.props` marks any project named `*Tests` a test project, which
    adds that file and `NUnit.Analyzers`. Every row was probed: a scratch file raised RS0030, CA1031,
    VSTHRD002, VSTHRD100, NUnit1012, then was deleted.
  - `Tcms.Server/Program.cs` is two lines: `WebApplication.CreateBuilder(args)` and
    `await using var app = builder.Build();` — it builds and returns.
  - CLAUDE.md: the "Authoritative documents" row for `openapi.yaml` says three copies too, beside the
    "Working agreement" bullet the task named.
  - `docs/agent-context/be-dotnet.md` created.

### B2 — The error envelope, and every contract operation answered

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `Tcms.Server` maps all 310 operations of `docs/specs/openapi.yaml`, each to the `501`
`Problem`, plus `/actuator/health`. An unknown path answers the container's `404` `Problem`.
`ContractRouteTableTests` proves 310 mapped, 0 unmapped, 310 stubbed. The non-contract types of the Java
`api` module are ported, and their ledger rows say so.
**Depends on:** B1 (the solution, the generated `Problem`).
**Budget:** ~121k — floor 25k, `be-dotnet` skills 16k, plan §6 D9 D11 D12 D18 6k,
`backend/src/main/java/com/tcms/api/` (1,134 lines with comments) 15k, the `Problem` schema and its
comment 3k, 12 files created 24k, ledger rows 1k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.Http.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, B1's two test
projects, `uv run scripts/dotnet-port/check.py` from the repo root, then the coverage floor over
`src/Tcms.Http/**` (the generated file excluded — generated code is outside the floor, §5 of the plan
format) and `src/Tcms.Server/**`. Do not run the unfiltered suite.

- `Tcms.Http`: `ProblemResults` (the factories the Java call sites use: `badRequest`, `conflict`,
  `forbidden` with `permission`/`scope`, `notImplemented`), `UtcInstantJsonConverter`, `TcmsJson.Options`,
  `IIdGenerator` with a UUIDv7 implementation (`Guid.CreateVersion7` from the injected `TimeProvider`),
  and each type of `backend/src/main/java/com/tcms/api/` that the ledger does not already mark
  `generated`.
- `Tcms.Server`: `Program.cs` (`public partial class Program` for the test host), the global exception
  handler, the unknown-path `404` `Problem`, `MapGroup("/api/v1")`, `ContractStubEndpoints` (D9; embed
  `../docs/specs/openapi.yaml` as a linked `EmbeddedResource`, never a copy), and `/actuator/health`
  answering `{"status":"UP"}` (B3 adds the database check). `OperatorVerbs` dispatches `args[0]` to a
  verb before the web host starts. B2 registers none, and an unknown verb exits `2` naming the known ones.
- Tests: `Tcms.Http.UnitTests` (a `Problem` with and without the optional members, a UTC instant ends in
  `Z`, enums as strings, ids are version 7 and ordered by the fake clock); `Tcms.Server.UnitTests` →
  `ContractRouteTableTests` (builds the endpoint table from the app's `EndpointDataSource` without
  starting Kestrel and compares it to the contract).
- The ledger: every `com.tcms.api.*` row becomes `ported` or `generated` with its .NET type, or
  `dropped` with a note.
- **Not in B2:** the database (B3), authentication (plan 2 — every stub answers `501` before any auth
  check, which plan 2 reorders).
- **As built (2026-12-16):**
  - Gate, run locally: `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format --verify-no-changes`
    clean; `Tcms.Http.UnitTests` 74 passed, `Tcms.Server.UnitTests` 29 passed, `Tcms.ContractGen.Tests` 23,
    `Tcms.ArchitectureTests` 6; `check.py` ok (`--module api --strict` ok: 13 rows, 8 `ported`, 5
    `generated`, 0 `pending`). Branch coverage over `src/Tcms.Http/**` + `src/Tcms.Server/**` (minus
    `*.g.cs`) **86.9% (73 of 84)**, line 95.9%. `ContractRouteTableTests` prints
    `contract operations 310, mapped 310, unmapped 0` and `stubbed 310 of 310; ported 0`.
  - Run by hand (`dotnet run --project src/Tcms.Server -- --urls …`): `GET /actuator/health` → 200
    `{"status":"UP"}`; `GET /api/v1/projects/not-a-guid` → 501 `application/problem+json`
    `{"type":"not-implemented",…,"detail":"GET /projects/{projectId} is in the API contract and is not
    implemented on this server yet."}`; `GET /api/v1/nope` and `GET /nope` → 404 with Java's
    `ProblemErrorAttributes` body (`about:blank`, "No such endpoint"); `DELETE /api/v1/auth/login` → 405
    Problem; `Tcms.Server frobnicate` → `Unknown verb 'frobnicate'. Known verbs: none.`, exit 2. Every
    guarded behaviour was mutated once and its test went red (the `Problem` modifier, the `Z` converter,
    the enum converter, the pre-release flag, the route-endpoint guard, the "already mapped" skip, a
    `:guid` constraint, `DOWN`, the trace id).
  - `src/Tcms.Http` (now `<FrameworkReference Include="Microsoft.AspNetCore.App" />`): `ProblemResult`
    (`IResult`, writes `application/problem+json` with `TcmsJson.Options`, no other header — the
    `ProblemWriter` and `ProblemEnvelope` port), `ProblemResults` (`BadRequest`, `Stale`, `Conflict`,
    `Forbidden` ×2, `TooManyRequests`, `Unprocessable`, `NotImplemented(operation)`,
    `InternalError(traceId)`; Java's no-argument `conflict()` is `Stale("case")`, `forbiddenDetail` has no
    second envelope to serve), `ContainerProblems.For(status)` (Java's per-status table; reason phrase
    otherwise), `TcmsJson` (`Options`, read-only; `Apply(options)` for the framework's `JsonOptions`;
    `Problem`'s optional members are found by nullability on the generated record, not by a name list),
    `UtcInstantJsonConverter` (fraction as `ISO_INSTANT`: none, 3, 6 or 9 digits), `IIdGenerator` +
    `UuidV7IdGenerator` (public, so the unit test constructs it), `AddTcmsHttp()` (`TimeProvider.System`
    and the generator with `TryAddSingleton`, `ConfigureHttpJsonOptions`), `AutomationKeys`,
    `ReleaseSortKey` (`[GeneratedRegex]` with `[0-9]` and `\z`, since .NET's `\d` and `$` are wider than
    Java's), `PatchBody` (over `JsonElement`; `Has`, `Members`, `As<T>()`), `MalformedBodyException`.
  - `src/Tcms.Server`: `Program.cs` (verbs, then `TcmsApp.BuildAsync`, `public partial class Program`);
    `TcmsApp.BuildAsync(args, ct)` is the composition root and returns the built, unstarted app — the
    route-table test reads `IEndpointRouteBuilder.DataSources` from it. `UseExceptionHandler` with
    `TcmsExceptionHandler : IExceptionHandler` (a `BadHttpRequestException` → the container Problem for
    its status, with `RouteHandlerOptions.ThrowOnBadRequest = true`; anything else → 500 naming
    `Activity.Current`'s trace id, else `TraceIdentifier`) and the container 500 as the options fallback,
    so no `AddProblemDetails()` second writer. `UseStatusCodePages(ContainerProblemPages.WriteAsync)`
    gives a body only when no `RouteEndpoint` ran (unknown path, 405/415 rejection endpoints); a module's
    deliberate empty 404 stays empty. `MapTcmsHealth()` = `MapHealthChecks("/actuator/health")`
    restricted to GET/HEAD (Spring's actuator refuses other methods), `Unhealthy` → `DOWN`/503,
    `Healthy`/`Degraded` → `UP`/200; B3's database check is an `AddHealthChecks().AddCheck…` away.
    `MapGroup("/api/v1").MapContractStubs(ops)`: `ContractDocument` reads the linked embedded
    `openapi.yaml` (`LogicalName` `Tcms.Server.openapi.yaml`); `RouteKey` compares method + path with
    every parameter `{}`, so a module's `{id:guid}` still counts as the contract's `{projectId}`;
    `ContractStub(ContractOperation)` metadata marks a stub. `OperatorVerbs` + the `OperatorVerb`
    delegate `(IReadOnlyList<string> arguments, CancellationToken) → Task<int>`; a verb is a first
    argument starting with a lower-case letter and holding no `=`, so `--urls …` and `key=value` start
    the host.
  - Signals: two `LoggerMessage` logs in `TcmsExceptionHandler` — Error "Unhandled exception, answered
    500 under trace id {TraceId}" (.NET 10 no longer logs an exception an `IExceptionHandler` handled)
    and Information "Request refused before its endpoint ran: {StatusCode}". No spans or metrics (open
    question 1).
  - Pins (nuget.org, 2026-12-16): YamlDotNet 18.1.1, Microsoft.Extensions.TimeProvider.Testing 11.1.0.
    Divergences: D22 (the stable code is `type`; the trace id is in `detail`), D23 (YamlDotNet, not
    Microsoft.OpenApi; operations keyed by method + path because 205 of 310 have no `operationId`).
  - Built but unverified: the unreadable-body path end to end (no endpoint binds a body yet; the
    handler is unit-tested); `WebApplicationFactory<Program>` over this `Program` (Q1 is its first user —
    its `--environment=…` style arguments start with `--`, so they are not a verb); `Program.cs` itself is
    0% covered by tests and was run by hand.

### B3 — The schema migrates and every connection carries its company

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `dotnet run --project src/Tcms.Server -- migrate` builds the full schema (V1–V15) on an
empty Postgres 17 as `tcms_owner`, and journals it in `schema_versions`. A `TcmsDbContext` resolved in
a company scope as `tcms_app` sets `app.current_company` on every connection it opens, and throws
`CompanyContextMissingException` on a company-owned query with no company. `IOutbox` and
`IDisplayKeys` are registered as stubs that throw `NotImplementedException("B5")`.
**Depends on:** B2 (the host, `OperatorVerbs`, health; same solution).
**Budget:** ~132k — floor 25k, `be-dotnet` + `be-dotnet-database-code` skills 16k, plan §2 §5 D5–D7 6k,
`tenancy/` `CompanyContext`, `CompanyAwareTransactionManager`, `CompanyFilter`, `TenancyConfiguration`,
`TokenContext` and the `Outbox`/`DisplayKeys` signatures (~1,200 lines) 16k,
`docs/specs/tenancy-invariants.md`, `deploy/postgres/initdb/10-tcms-roles.sql` and the RLS block of
`V1__initial_schema.sql` around `:442` and `:3011`–`:3062` 9k, 15 SQL files copied 2k, 10 files created
20k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.Tenancy.UnitTests`, the four test projects B1 and B2 wrote,
`uv run scripts/dotnet-port/check.py`, then the coverage floor over `src/Tcms.Tenancy/**` and the files
B2 touched. Do not run the unfiltered suite. (The database-backed proof of this deliverable is Q1's.)

- `cp backend/src/main/resources/db/migration/V*.sql backend-dotnet/db/migrations/` — byte for byte;
  `cmp` each file — and include them in the `Tcms.Server` output.
- `Tcms.Tenancy/Persistence/`: `TcmsMigrator` (DbUp, numeric `V<n>` ordering, journal `schema_versions`,
  one transaction per script), `TcmsDbContext` (D6: `RegisterModule(Assembly)`, the `ICompanyOwned`
  filter convention, the `ltree`/`citext` mappings Npgsql needs), `CompanyConnectionInterceptor` (§5).
- `Tcms.Tenancy`: `ICompanyOwned`, `ICompanyContext`/`CompanyContext` (scoped, set-once, `Instance`),
  `CompanyContextMissingException`. `IOutbox` and `IDisplayKeys` take the Java `Outbox` and `DisplayKeys`
  signatures, each registered with a stub that throws `NotImplementedException("B5")`.
- `Tcms.Server`: the `migrate` verb (connects with `ConnectionStrings:Owner`), and
  `ConnectionStrings:App` and `:Owner` bound to options with `ValidateOnStart()` and no default in
  `appsettings.json` (the CLAUDE.md `${VAR:?msg}` lesson, in .NET form). `/actuator/health` gains a
  database check (`SELECT 1` as `tcms_app`) and reports `DOWN` with `503` when it fails.
- Unit tests in `Tcms.Tenancy.UnitTests`: migration ordering (`V2` before `V10`), the set-once context,
  the interceptor's SQL and parameter for a company, for `Instance` and for none (over an NSubstitute
  `DbConnection`), and options validation.
- Ledger rows for the tenancy types it ports.
- **Not in B3:** the entities (B4), the outbox and display keys (B5), the RLS proof (Q1), project keys
  (`ProjectKeySequenceSchemaTest` is plan 2's).
- **As built (2026-12-16):**
  - Gate, run locally: `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format --verify-no-changes`
    clean; `Tcms.Tenancy.UnitTests` 48 passed, `Tcms.Http.UnitTests` 74, `Tcms.Server.UnitTests` 33,
    `Tcms.ContractGen.Tests` 23, `Tcms.ArchitectureTests` 6; `check.py` ok (and `--module tenancy` ok).
    Branch coverage over `src/Tcms.Tenancy/**` + `src/Tcms.Http/**` + `src/Tcms.Server/**` (minus `*.g.cs`)
    **88.5% (108 of 122)**, line 96.8%. Mutated once each, and each went red: the instance GUC value, the
    model-cache key, text ordering of scripts, the set-once guard, the filter convention.
  - Run by hand on a throwaway `postgres:17` with `deploy/postgres/initdb/10-tcms-roles.sql`:
    `ConnectionStrings__Owner=… dotnet run --project src/Tcms.Server -- migrate` → exit 0, "Upgrade
    successful"; `schema_versions` holds `V1__initial_schema.sql` … `V15__project_color.sql` in numeric
    order; 123 tables, 109 with `FORCE ROW LEVEL SECURITY`, 109 policies, every table owned by
    `tcms_owner`. A second run: "No new scripts need to be executed", exit 0. No owner string → exit 2,
    "ConnectionStrings:Owner is required…". The host with `ConnectionStrings__App` as `tcms_app`:
    `/actuator/health` → 200 `{"status":"UP"}`; with `tcms_app` set `NOLOGIN` → 503 `{"status":"DOWN"}`;
    back → UP. The host with no `ConnectionStrings__App` refuses to start (`OptionsValidationException`).
    A throwaway console over `AddTcmsTenancy()` as `tcms_app`: a company scope reads
    `current_setting('app.current_company')` = its id, the instance scope reads `''`, a scope nobody set
    throws `CompanyContextMissingException`, and the next company scope on the pooled connection reads
    its own id. That is evidence, not the proof — the proof is Q1's.
  - `backend-dotnet/db/migrations/V1…V15` copied from `backend/src/main/resources/db/migration/`, `cmp`
    clean for all 15; `Tcms.Server.csproj` links them to `db/migrations/` in the build and publish output
    (`MigrateVerb.ScriptsDirectory`).
  - `src/Tcms.Tenancy` (new; `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4, `dbup-postgresql` 7.0.1):
    `ICompanyOwned` (`Guid CompanyId`); `ICompanyContext` (`Guid? CompanyId`, `bool IsInstance`) and
    `CompanyContext` (scoped; `EnterCompany(Guid)`, `EnterInstance()`, either once — a second call throws
    `InvalidOperationException`, `Guid.Empty` is refused); `CompanyContextMissingException :
    InvalidOperationException`; `IOutbox`, `IDisplayKeys`, `DisplayKeyEntityType`, `DisplayKeyAllocation`
    and the two `NotImplementedException("B5")` stubs (D25); `TenancyServiceCollectionExtensions` —
    `AddTcmsTenancy()` (the context pair, the interceptor, one `NpgsqlDataSource` singleton from
    `ConnectionStrings:App` also registered as `DbDataSource`, `TcmsDbContext`, the stubs, and Tenancy's own
    assembly as a module) and `services.RegisterModule(Assembly)`.
  - `src/Tcms.Tenancy/Persistence`: `TcmsMigrator(ownerConnectionString, scriptsDirectory, ILoggerFactory)`
    with `Run(CancellationToken) → DatabaseUpgradeResult` and static `LoadScripts(directory)` (refuses a
    `.sql` not named `V<n>__*.sql` and two scripts sharing a version); DbUp with
    `WithScriptNameComparer(MigrationScriptOrder.Instance)` — DbUp re-sorts every provider's scripts by
    name, so a pre-sorted list alone would not hold — `JournalToPostgresqlTable("public",
    "schema_versions")`, `WithTransactionPerScript()`, `WithVariablesDisabled()` (DbUp would otherwise
    rewrite `$name$` tokens; the scripts' `$$` bodies run as written). `TcmsDbContext(options,
    ICompanyContext, IEnumerable<TcmsModelModule>)`: applies each module assembly's configurations, then
    the named query filter `TcmsDbContext.CompanyFilterName` (`"company"`, EF Core 10 named filters) on
    every `ICompanyOwned` entity — `company_id = <scope's company>`; for the instance scope EF folds it to
    `WHERE FALSE` — and declares the `ltree`, `pg_trgm` and `citext` extensions. Npgsql maps `LTree`
    natively, and a `citext` column needs `HasColumnType("citext")` on its property, which B4's scaffold
    writes. `TcmsModelCacheKeyFactory` keys the model on the module set, so two hosts with different
    modules never share a model. `CompanyConnectionInterceptor` exactly as §5; it throws from
    `ConnectionOpened`, after the physical open, so the connection is closed by the context's disposal,
    never used. `TcmsConnectionStrings` (`App`, `Owner`, both `""` unbound) and `ConnectionStringValidator`
    (`App` and `Owner` instances; refuses blank, unparsable, and a missing Host/Database/Username, all at
    once, never echoing the value).
  - `src/Tcms.Server`: `MigrateVerb(TextWriter error)` registered as `migrate` in `Program.cs`; the
    `OperatorVerb` delegate is unchanged. It reads configuration through `Host.CreateApplicationBuilder`
    (appsettings, `appsettings.{Environment}.json`, environment, the verb's arguments), validates
    `ConnectionStrings:Owner` only, logs DbUp through `ILogger`, and exits 0, 1 (a script failed) or 2
    (configuration refused). `TcmsApp` binds `TcmsConnectionStrings` with `ValidateOnStart()` and the `App`
    validator only (D24), calls `AddTcmsTenancy()`, and adds `DatabaseHealthCheck` (`SELECT 1` over the
    `DbDataSource`; a `DbException` → Unhealthy). No `appsettings.json` was created: nothing needed one.
  - Ledger: `CompanyContext`, `CompanyAwareTransactionManager`, `CompanyFilter`, `TenancyConfiguration`,
    `DisplayKeys.EntityType` `ported`; `CompanyContext.Scope` `dropped`; `DisplayKeys.Allocation` corrected
    from T1's `generated` → `Tcms.Http.Contract.Allocation` (a name match with staffing's person
    allocation, a different thing) to `ported` → `Tcms.Tenancy.DisplayKeyAllocation`; `Outbox` and
    `DisplayKeys` stay `pending` with a note naming the B3 interface. `TokenContext` stays `pending`
    (plan 2: it is the API-token half of authentication).
  - Signals: DbUp's per-script Information lines and its Error on failure, through `ILogger`. No spans or
    metrics (open question 1).
  - Built but unverified: everything database-backed is evidence by hand above, not a test (Q1); the
    `ConnectionOpened` sync path runs only if something opens a connection synchronously.

### B4 — House-style scaffolding, and the foundation's five tables mapped

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `tools/scaffold.sh <Module> <table…>` starts a throwaway Postgres 17, applies the role
script and `TcmsMigrator`, runs `dotnet ef dbcontext scaffold` through `tools/Tcms.Scaffold`'s
house-style templates, and writes entity and configuration files into `src/Tcms.<Module>/Persistence/`.
`company`, `audit_event`, `instance_audit_event` and `outbox` are mapped in `Tcms.Tenancy`, and
`attachment` in `Tcms.Storage` (a new project), all scaffolded. Their ledger rows are `scaffolded`.
**Depends on:** B3 (`TcmsMigrator`, `ICompanyOwned`, `TcmsDbContext.RegisterModule`; same solution).
**Budget:** ~115k — floor 25k, `be-dotnet` + `be-dotnet-database-code` skills 16k, plan §4 §5 D6 D16 5k,
the EF Core template docs (official) 5k, `dotnet new ef-templates` output 6k, the five Java entities
(`Company`, `AuditEvent`, `InstanceAuditEvent`, `OutboxEntry`, `Attachment`, ~700 lines) 9k, templates
and script written 12k, scaffolded files spot-read 4k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && tools/scaffold.sh Tenancy company audit_event instance_audit_event outbox`
and `tools/scaffold.sh Storage attachment` (re-running each on a clean tree produces no diff),
`dotnet build Tcms.slnx`, the unit test projects of B1–B3, `uv run scripts/dotnet-port/check.py`. Do not
run the unfiltered suite.

- `tools/Tcms.Scaffold`: a console project referencing `Microsoft.EntityFrameworkCore.Design` and
  `Npgsql.EntityFrameworkCore.PostgreSQL`, with `dotnet new ef-templates` output under
  `CodeTemplates/EFCore/`, edited to D16's house style (`EntityType.t4`, `EntityTypeConfiguration.t4`;
  `DbContext.t4` emits nothing the project keeps — `TcmsDbContext` is hand-written).
- `tools/scaffold.sh`: `docker run` a `postgres:17` on a free port; the role script as the superuser; the
  migrator as `tcms_owner`; `dotnet ef dbcontext scaffold … --project tools/Tcms.Scaffold --table … --no-onconfiguring`
  into `tools/Tcms.Scaffold/obj/scaffold/<Module>`; then move the entity and configuration files into
  `src/Tcms.<Module>/Persistence/` with the module's namespace; stop the container on exit, even on
  failure.
- `src/Tcms.Storage` (a new class library, referencing `Tcms.Http` and `Tcms.Tenancy`), registered with
  `TcmsDbContext`.
- Hand edits after scaffolding are behaviour only (methods, factories); a mapping that needs changing is
  a template change and a re-run, so the files stay regenerable. Record each template rule in As built.
- **Not in B4:** the outbox's behaviour (B5), storage's behaviour (B6), any module's tables (their plans).
- **As built (2026-12-16):**
  - Gate, run locally: `tools/scaffold.sh Tenancy company audit_event instance_audit_event outbox` and
    `tools/scaffold.sh Storage attachment`, each ~10 s; re-run, the ten files' `shasum` identical before
    and after, and no `tcms-scaffold-*` container left. `dotnet build Tcms.slnx` 0 warnings, 0 errors;
    `dotnet format Tcms.slnx --verify-no-changes` clean; `Tcms.Tenancy.UnitTests` 58 passed,
    `Tcms.Http.UnitTests` 74, `Tcms.Server.UnitTests` 35, `Tcms.ContractGen.Tests` 23,
    `Tcms.ArchitectureTests` 8; `uv run scripts/dotnet-port/check.py` ok (tenancy 4 scaffolded, storage 1).
    A failing run (`scaffold.sh Storage no_such_table`) exits 1 and removes its container; an unknown
    module exits 2 before Docker starts.
  - `tools/Tcms.Scaffold` (console; `Microsoft.EntityFrameworkCore.Design` 10.0.16, matching the `dotnet-ef`
    tool, + `Npgsql.EntityFrameworkCore.PostgreSQL`); `Program.cs` only points at `scaffold.sh` and exits 2;
    `TcmsDesignTimeServices` + `TcmsPluralizer` (D29) — exercised by every scaffold run, not unit-tested.
    `CodeTemplates/EFCore/` from `dotnet new ef-templates` (Microsoft.EntityFrameworkCore.Templates
    10.0.16). That package ships `DbContext.t4` and `EntityType.t4` only: `EntityTypeConfiguration.t4` is
    written here from `DbContext.t4`'s per-entity block.
  - Template rules (each also a comment at the top of its template): `EntityType.t4` — every table, simple
    join tables included; `public sealed partial class`; a private parameterless constructor under one
    `#pragma warning disable CS8618` with its reason, so no property carries `= null!`; `{ get; private set; }`
    everywhere; no navigation properties (D27); `: ICompanyOwned` where `company_id` is `uuid NOT NULL`
    (D28), with `using Tcms.Tenancy;` outside that namespace; a Postgres array (EF's `List<T>`) exposed as
    `IReadOnlyList<T>`; the table and column comments as XML docs; no `<auto-generated>` marker, so every
    analyzer runs on the files — a header comment names the template instead. `EntityTypeConfiguration.t4` —
    `internal sealed class <Entity>Configuration : IEntityTypeConfiguration<T>`; `ToTable("<table>")` and
    `HasColumnName("<column>")` always; key, index (method, filter, sort order) and default-value calls as
    EF reads them; no `HasComment`; one fluent call per line; `lock_version` → `.IsConcurrencyToken()` (the
    Java `@Version`; incrementing it is behaviour); foreign keys within the run as
    `HasOne<T>().WithMany()` (D27). `DbContext.t4` renders nothing (`TcmsDbContext` is hand-written);
    `scaffold.sh` skips the empty `ScaffoldContext.cs`.
  - `tools/scaffold.sh <Module> <table…>`: `postgres:17` on `127.0.0.1::5432` (Docker picks the port);
    `deploy/postgres/initdb/10-tcms-roles.sql` mounted into `/docker-entrypoint-initdb.d`, run by the
    image's initdb as the superuser, with random passwords per run that are never printed; ready when a TCP
    login as `tcms_owner` succeeds (initdb's temporary server has no TCP); `ConnectionStrings__Owner=… dotnet
    run --project src/Tcms.Server -- migrate`; `dotnet ef dbcontext scaffold … --namespace
    Tcms.<Module>.Persistence --no-onconfiguring --force` into `tools/Tcms.Scaffold/obj/scaffold/<Module>`
    (wiped first); copies the entity and configuration files into `src/Tcms.<Module>/Persistence/`,
    overwriting only those names; `dotnet format whitespace` over them; prints what it wrote. `trap … EXIT
    INT TERM` removes the container. The namespace is set by `--namespace`, so no file is rewritten.
  - Scaffolded: `src/Tcms.Tenancy/Persistence/{Company,AuditEvent,InstanceAuditEvent,OutboxEntry}.cs` + their
    `*Configuration.cs`; `src/Tcms.Storage/Persistence/Attachment.cs` + `AttachmentConfiguration.cs`.
    `AuditEvent`, `OutboxEntry`, `Attachment` are `ICompanyOwned`; `Company`, `InstanceAuditEvent` are not.
    Compared with the Java: the same columns, plus the ones the Java left unmapped (`company.logo_storage_key`
    … `updated_by`, `audit_event.ip`/`user_agent`/`request_id`, the same three on `instance_audit_event`,
    which also gains `target_ids`); `status` columns are `string` (the Java enums `CompanyStatus` and
    `OutboxStatus` stay `pending` for the behaviour tasks); `timestamptz` is `DateTime` (Npgsql's default,
    UTC-only on write); `jsonb` is `string` with `HasColumnType("jsonb")`, which Npgsql's string-over-jsonb mapping
    should bind as jsonb — the trap the Java comments describe; unproven until a row is written (Q2); `inet` is `IPAddress`; `uuid[]` is
    `IReadOnlyList<Guid>`. `outbox` maps to `OutboxEntry`, the Java name (D29).
  - Probed, then deleted (not kept): scaffolding `app_user` and `classification_value` gave `citext` →
    `string` + `HasColumnType("citext")` and `ltree` → Npgsql's `LTree` with no column type, as B3 mapped.
    EF cannot scaffold an expression index (`classification_value_sibling_name_idx`): it prints a warning
    and leaves it out of the model, which matters to nobody while the migrator owns the DDL.
  - `src/Tcms.Storage` (new; references `Tcms.Http` and `Tcms.Tenancy`): `AddTcmsStorage()` =
    `services.RegisterModule(<its assembly>)`; `TcmsApp` calls it after `AddTcmsTenancy()`, and
    `Tcms.Server` references the project. Tenancy's four tables need no call of their own (B3).
  - Tests: `Tcms.Tenancy.UnitTests/ScaffoldedMappingTests.cs` (each entity's table; the company filter
    exactly on the NOT NULL `company_id` tables; `lock_version` the concurrency token; `TargetIds` is
    `uuid[]` and translates `Contains`); `Tcms.Server.UnitTests/TcmsModelTests.cs` (the host's model holds
    exactly the five tables, filtered on `audit_event`, `outbox`, `attachment`);
    `Tcms.ArchitectureTests/DesignTimePackageTests.cs` (no `src/` project references
    `Microsoft.EntityFrameworkCore.Design`; the scaffolder does). Coverage was not measured: the scaffolded
    files hold no branches and `AddTcmsStorage` is one expression, covered by `TcmsModelTests`.
  - `Directory.Packages.props` gains `Microsoft.EntityFrameworkCore.Design` 10.0.16; `Tcms.slnx` gains
    `src/Tcms.Storage` and `tools/Tcms.Scaffold`. The ledger: the five Java entities `scaffolded`, with the
    .NET type and a note naming the behaviour still to port.
  - Machine state: `dotnet new install Microsoft.EntityFrameworkCore.Templates::10.0.16` was run once to get
    the templates; `scaffold.sh` does not need it.
  - Built but unverified: no scaffolded entity has been written or read against a database — the mappings
    are checked against the model, not the schema (Q2's `SchemaModelTests`); `IReadOnlyList<Guid>` on
    `uuid[]` translates to SQL in a test but has not materialised a row.

### Q1 — The dual-target harness, and tenancy isolation proved on Postgres 17

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend-dotnet/tests/Tcms.IntegrationTests` runs against `TCMS_TEST_TARGET=dotnet`
(Testcontainers Postgres 17 with the role script and `TcmsMigrator`, `WebApplicationFactory<Program>` as
`tcms_app`) or `java` (the compose stack, D17). The ported isolation tests pass on .NET, each citing its
Java class: `RlsIsolationTest`, `PrivilegeSplitTest`, `CompanyFilterTest`, `PooledAsyncContextTest`,
`AsyncCompanyContextTest`, and `RepositoryTransactionTest` in its .NET form (a query without a company
throws; a query with one needs no transaction).
**Depends on:** B4 (the scaffolded `company` and `audit_event`; same solution).
**Budget:** ~132k — floor 25k, `qa-dotnet` skills (`api-tests-design`, `test-data`) 16k, plan §5 D7 D10
D17 6k, `IntegrationTestBase.java` and the six Java classes (~2,000 lines) 26k, 12 files created 24k,
commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy"`, plus the unit test
projects of B1–B3. Testcontainers picks its own port. Do not run the unfiltered suite.

- `Harness/Target.cs` (reads `TCMS_TEST_TARGET`, `TCMS_TEST_BASE_URL`, `TCMS_TEST_OWNER_CONNECTION`),
  `Harness/PostgresFixture.cs` (one `postgres:17` container per run; role script as the superuser;
  `TcmsMigrator` as `tcms_owner`; skipped for `java`), `Harness/TcmsAppFactory.cs`
  (`WebApplicationFactory<Program>`; connection strings through configuration; `FakeTimeProvider`
  replacing `TimeProvider`), `Harness/ApiClient.cs` (RestSharp over the factory's `HttpClient`, or over
  the base URL for `java`), `Harness/Seed.cs` (seeds companies and rows by SQL as `tcms_owner` — the same
  SQL for both targets).
- `Tenancy/<Name>Tests.cs`, one per Java class above, `[Category("DotnetOnly")]` — they reach the
  interceptor and `TcmsDbContext`. Port what each asserts: A never reads B's rows through `tcms_app`;
  `tcms_app` cannot `ALTER`/`DROP POLICY` or `SET ROLE`; the filter and RLS agree; a pooled connection
  never carries the previous scope's company; a child task does not inherit a company; no transaction is
  needed to read your own rows.
- A test red because B3 or B4 is wrong is fixed here (plan-format §5: a failure in a task's way is its
  to fix), and `As built` names it.
- **Not in Q1:** the `BothBackends` tests and the Java run (Q2), the outbox, display-key and schema tests
  (Q2).
- **As built (2026-12-16):**
  - Gate, run locally: `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format Tcms.slnx
    --verify-no-changes` clean; `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy"`
    **40 passed** (~8 s wall, the container included); `Tcms.Tenancy.UnitTests` 58, `Tcms.Http.UnitTests` 74,
    `Tcms.Server.UnitTests` 35, `Tcms.ContractGen.Tests` 23, `Tcms.ArchitectureTests` 8; `check.py` ok.
    Mutated twice, each went red for the reason named: the shared host connected as the superuser → 3 red
    (the write refusal, policy-alone agreement, instance agreement); `No Reset On Close=true` on the pool of
    one → the raw data-source test red. `TCMS_TEST_TARGET=java` → every DotnetOnly test ignored with its
    reason and no container started; `TCMS_TEST_TARGET=jvm` → the setup fixture refuses it by name.
    `ApiClient.ForDotnet(App.CreateClient())` → `/actuator/health` `{"status":"UP"}` (a scratch test, not kept).
  - **No B3 or B4 defect found**: every isolation property held on the first run.
  - New project `tests/Tcms.IntegrationTests` (in `Tcms.slnx`; references `Tcms.Server`; links
    `deploy/postgres/initdb/10-tcms-roles.sql` into its output; the migrations come from `Tcms.Server`'s
    output, `MigrateVerb.ScriptsDirectory`). `Directory.Packages.props` gains
    `Microsoft.AspNetCore.Mvc.Testing` 10.0.16, `RestSharp` 114.1.0, `Testcontainers.PostgreSql` 4.17.0.
  - `Harness/`: `Target` (+ `TargetBackend`, `ComposeEnvironment`; D30), `PostgresFixture` (the role script
    mounted into `/docker-entrypoint-initdb.d` and run by the image's initdb as superuser `postgres`, random
    passwords per run, then `TcmsMigrator` as `tcms_owner`; connection strings per role, unpooled, plus
    `AppConnectionStringPooled` and `AppSinglePooledConnectionString`), `TcmsAppFactory(appConnectionString)`
    (`UseSetting("ConnectionStrings:App", …)`; `RemoveAll<TimeProvider>` + its `FakeTimeProvider` at
    2026-12-16T09:00Z; `Start()`), `ApiClient`, `Seed` (`CompanyAsync`, `AuditEventAsync(company, marker)`,
    `InstanceGrantAsync`; the owner is FORCE-policed, so a company-owned row is written in a transaction that
    sets `app.current_company` to its own company), and beyond the five the plan named: `IntegrationSuite` +
    `SuiteSetup` (one `[SetUpFixture]`; the assembly is `Parallelizable(ParallelScope.Fixtures)`, safe because
    every test seeds fresh UUIDv7 companies and reads only its own ids), `DotnetOnlyTest` (the base; ignores
    itself under `java`), `DbConnectionFactory`, `TenancyProbe` + `RoleAttributes`, `ConnectionSession`,
    `JournalState`, `TenancyScopes` (a DI scope set once to a company, the instance, or nothing),
    `AuditEventReader`, `CompanyFilterAudit`, `SqlStatement`.
  - `Tenancy/`, each `[Category("DotnetOnly")]` and citing its Java class: `RlsIsolationTests` (7),
    `PrivilegeSplitTests` (12 cases), `CompanyFilterTests` (5), `PooledAsyncContextTests` (4),
    `AsyncCompanyContextTests` (5), `RepositoryTransactionTests` (6). Translations by intent: rows are
    `audit_event`, not `project` (plan 2's table); Flyway's `installed_by` → the journal table's owner and
    script count; `CompanyContext.require()` → `CompanyContextMissingException` from an unset scope; nested
    `open()` scopes → nested DI scopes; the pooled-*thread* guard → the pooled *connection* (`pg_backend_pid()`
    equal across scopes, pool of one); "every repository is `@Transactional`" → the host's context carries
    exactly one `CompanyConnectionInterceptor`; added refusals of `SET ROLE` and `ALTER POLICY`.
    `CompanyFilterTests` starts a second host as the superuser (D31).
  - Ledger: the six Java classes `ported` → `Tcms.IntegrationTests.Tenancy.<Name>Tests`; their nested
    fixtures (`AsyncCompanyContextTest.*`, `PrivilegeSplitTest.ConnectionSupplier`) `dropped` with notes.
    `docs/agent-context/qa-api-dotnet.md` created.
  - Built but unverified: the `java` target's seeding (`Target.JavaOwnerConnectionString`) and
    `ApiClient.ForJava` — no test uses them until Q2. The Java's token-context cases have no .NET subject
    yet (plan 2). A connection opened past EF (`GetDbConnection().OpenAsync()` or the `NpgsqlDataSource`) is
    not intercepted and carries no company — RLS answers zero rows, silently: the Java trap's shape for raw
    ADO. Shown only for the data source (by design, the health check's path); no module code does it yet.

### Q2 — Outbox, display-key, schema and HTTP tests, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `backend-dotnet/tests/Tcms.IntegrationTests`:

- the outbox and display-key tests (ported from `OutboxDispatchTest`, `OutboxPropertiesTest`,
  `DisplayKeyAllocationTest`) fail on `NotImplementedException("B5")` and nothing else;
- the schema tests pass on .NET: `SchemaConventionTests`, one class per Java class in
  `backend/src/test/java/com/tcms/schema/`, and `SchemaModelTests` (every mapped table and column
  against `information_schema`);
- the `BothBackends` HTTP tests (health, the unknown-path `404` `Problem`, the clock) **pass against
  the Java backend in compose** (`TCMS_TEST_TARGET=java`) and against .NET.

**Depends on:** Q1 (the harness; same solution), I1 (Q2 starts the compose stack I1 edits).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §5 D5 D6 D17 6k, the Java classes named
(~2,500 lines of `schema/`, `ops/` and the three tenancy classes) 32k, 12 files created 24k, the compose
stack's start-up and the two runs' read-back 4k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — from the repo root, `cp -n .env.example .env && docker compose up -d --build`,
wait for `curl -fsS localhost:8080/actuator/health`, then in `backend-dotnet/`:
`TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
(expected: the outbox and display-key tests red on `NotImplementedException("B5")`, everything else
green), the unit test projects of B1–B3; then `docker compose down` (no `-v` unless you created
`.env` here). Do not run the unfiltered suite.

- `Tenancy/OutboxDispatchTests.cs`, `Tenancy/OutboxOptionsTests.cs`, `Tenancy/DisplayKeyAllocationTests.cs`
  (`DotnetOnly`), written against `IOutbox`/`IDisplayKeys` as B3 declared them.
- `Schema/SchemaConventionTests.cs` (`DotnetOnly`), computed from `pg_catalog`/`information_schema`,
  never from a hand-written list: every company-owned table has `company_id uuid NOT NULL`, leading its
  indexes and unique constraints, with RLS enabled and forced; the ERD §0.1 exceptions are the only
  tables without it. `Schema/<Name>Tests.cs`, one per Java class in `schema/`.
  `Schema/SchemaModelTests.cs` (D6).
- `Ops/HealthTests.cs` and `Ops/UnknownPathTests.cs` (`BothBackends`: `UP` with `200`; an unknown
  `/api/v1/…` path answers `404` with the `Problem` body the contract describes). `Ops/ClockTests.cs`
  (the Java test's intent against `TimeProvider`; `DotnetOnly` if it needs the fake clock).
- **Not in Q2:** making the outbox tests green (B5).
- **As built (2026-12-16):**
  - Gate, run locally with the compose stack up (`.env` created by this session, so torn down with
    `docker compose down -v` and the `.env` removed): `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format
    Tcms.slnx --verify-no-changes` clean; `TCMS_TEST_TARGET=java … --filter "TestCategory=BothBackends"` **3 passed**
    against the Java at `localhost:8080`; `dotnet test tests/Tcms.IntegrationTests --filter
    "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"` **168: 130 passed, 38 failed,
    every failure `System.NotImplementedException: B5`** (classified from the TRX: `OutboxDispatchTests` 13,
    `OutboxOptionsTests` 9, `DisplayKeyAllocationTests` 16; Q1's 40 still green); `Tcms.Tenancy.UnitTests` 58,
    `Tcms.Http.UnitTests` 77 (+3), `Tcms.Server.UnitTests` 35, `Tcms.ContractGen.Tests` 23, `Tcms.ArchitectureTests` 8;
    `uv run scripts/dotnet-port/check.py` ok.
  - **First proof of the Java target**: `ApiClient.ForJava`, `Target.JavaOwnerConnectionString` (the `.env`
    default, D30) and `Seed` on the Java database all ran — `UnknownPathTests` seeds a bcrypt account into the
    compose Postgres as `tcms_owner`, signs in through the Java's `POST /api/v1/auth/login`, and reads the
    contract's closed `AuthResult` and `Problem` with unmapped members refused. Both backends answer the unknown
    path with the identical body `{"type":"about:blank","title":"No such endpoint","status":404,"detail":"There is
    no operation at this path. Check the method and the path against the API contract."}`.
  - Red for the right reason, checked: `DisplayKeyAllocationTests.Should_Refuse_When_NoCompanyIsSet` first passed
    on .NET — the flow's own `BeginTransaction` in an unset scope hit the interceptor before the allocator ran.
    The flow now asks the allocator directly, and it is red on B5. `SchemaModelTests` mutated once (a suffix on
    every mapped store type) → red listing every column, then restored.
  - Files (`tests/Tcms.IntegrationTests`): `Tenancy/OutboxDispatchTests` (13), `OutboxOptionsTests` (9 cases),
    `DisplayKeyAllocationTests` (16 cases); `Schema/SchemaConventionTests` (6), `SchemaModelTests` (4) and one
    per Java class — `CompanyVocabularySeedTests` (10), `IntegrityTriggerTests` (6), `LdapSchemaTests` (5),
    `ProjectColorMigrationTests` (3), `RoleScopeShapeTests` (5), `SchemaCommentTests` (4), `SearchVectorTests` (7),
    `SeedDataTests` (34 cases); `Ops/HealthTests` (1, BothBackends), `UnknownPathTests` (2, BothBackends),
    `ClockTests` (3, DotnetOnly). Harness: `BothBackendsTest` (a client per test over `SuiteSetup.Current`),
    `Clients/{Health,Auth,UnmappedPath}Client` on `ApiClient`, `Dtos/{HealthReport,LoginRequest}Dto`,
    `SessionTokenProvider` (D33), `OutboxBinding` (D32), `OutboxFlow`, `OutboxProbe`, `DisplayKeyFlow`,
    `KeySequenceProbe`, `CatalogProbe`, `SqlSession`, `ScratchDatabase`, `MappedModel`, `ErdExceptionList`,
    `PermissionDocuments`, `ReferenceDataProbe`, `SchemaCommentScan`, `RepositoryFiles`, `TimestampRoundTrip`.
    Extended: `Seed` (project, suite, case, company and project defaults, user, sign-in user — each company-owned
    insert in a transaction carrying its company), `TcmsAppFactory(conn, customize, productionClock)`,
    `PostgresFixture.CreateScratchDatabaseAsync`. The csproj links the ERD, `openapi.yaml`, the roles spec and
    `frontend/src/lib/permissions.ts` into the output under `repo/`; `Directory.Packages.props` gains
    `BCrypt.Net-Next` 4.2.1 (test-only).
  - Product change, D35: `src/Tcms.Http/MicrosecondTimeProvider.cs`, registered by `AddTcmsHttp`.
  - Translations by intent: Flyway → DbUp twice — the ERD's `flyway_schema_history` exception is
    `schema_versions` (`ErdExceptionList`), and `ProjectColorMigrationTest`'s `Flyway.target("14")` is a scratch
    database of the run's container migrated by `TcmsMigrator` over the scripts up to V14, seeded, then to the
    latest (one database per fixture, not a container per test). The exception list is parsed from ERD §0.1's
    table rather than copied (the Java kept a second hand-written list). The policy count stays the Java's literal
    109. `SchemaConventionTests` adds `company_id` is a `uuid`. Java exception types: `IllegalStateException` →
    `InvalidOperationException`, `IllegalArgumentException` → `ArgumentException`, `IndexOutOfBounds` →
    `ArgumentOutOfRangeException`, a missing company → `CompanyContextMissingException`. `HealthReportTest`'s two
    Spring mail-bean assertions and `ClockResolutionTest`'s one-nanosecond `Clock.tick` case have no .NET subject.
    Fixed Java ids became fresh UUIDv7 companies per test (the assembly runs fixtures in parallel).
  - Built but unverified: B4's `jsonb`-as-`string` binding is still unwritten — the outbox write is B5's, so
    `OutboxDispatchTests` is its first proof. `OutboxBinding`'s configuration keys and validation wording are a
    spec B5 has not built against yet (D32).
  - Ledger: the 14 Java classes `ported`; `OutboxDispatchTest.{Payload,RecordingHandler,CountingHandler}` `ported`
    to harness types, `RecordingHandlerConfiguration` `dropped` with its note.

### B5 — The outbox delivers per company, and jobs run inside a company

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's outbox and display-key tests pass. `IOutbox` records an event in the caller's
transaction. `OutboxDispatcherService` (a `BackgroundService`) delivers due events company by company,
with the retry ledger. `CompanyJobScope` runs a delegate in a fresh DI scope per company. `IDisplayKeys`
allocates keys. The tenancy module's ledger rows are all non-`pending`.
**Depends on:** Q2 (its tests; same solution).
**Budget:** ~114k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §5 D6 D7 6k, the Java
outbox files (`Outbox`, `OutboxDispatcher`, `OutboxEvents`, `OutboxHandler`, `OutboxLedger`,
`OutboxMessage`, `OutboxProperties`, `OutboxRepository`, `OutboxScheduler`, `OutboxStatus`,
`CompanyContextTaskDecorator`, `AsyncTenancyConfiguration`, `DisplayKeys`, ~1,300 lines) 17k, Q2's test
files 6k, 10 files created 20k, ledger rows 1k, commit, diff and gate read-back 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet test tests/Tcms.Tenancy.UnitTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`,
the unit test projects of B1–B2, `uv run scripts/dotnet-port/check.py --module tenancy --strict`, then the
coverage floor over `src/Tcms.Tenancy/**`. Do not run the unfiltered suite.

- `Tcms.Tenancy/Outbox/`: behaviour on the scaffolded `Outbox` entity; `Outbox : IOutbox` (writes through
  the caller's `TcmsDbContext`, so the event commits with the caller's write — D6);
  `IOutboxHandler<TEvent>` registered by modules; `OutboxDispatcher` (one company, three transactions per
  event, as the Java head comment explains); `OutboxDispatcherService` (the company loop over `company`,
  which is not under RLS; one `catch` per company with a `[SuppressMessage]` justification; suspended
  companies included); `OutboxOptions`.
- `Tcms.Tenancy/Jobs/CompanyJobScope.cs`: `ForEachCompanyAsync(Func<IServiceProvider, CancellationToken, Task>)`
  creates a scope, sets its company, runs the delegate and disposes it. It is the only way a job gets a
  company; module plans port their schedulers onto it.
- `DisplayKeys : IDisplayKeys` replaces B3's stub; remove both stubs.
- Unit tests for the dispatcher's retry and backoff arithmetic with `FakeTimeProvider`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task
  except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A
  test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task
  resolves it with the user.
- **Not in B5:** any module's handler or scheduler (their plans).
- **As built (2026-12-16):**
  - Gate, run locally with Docker: `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format
    --verify-no-changes` clean; `Tcms.Tenancy.UnitTests` **111 passed** (was 58); `dotnet test
    tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
    **168 passed, 0 failed** — Q2's 38 outbox, options and display-key cases green on the first run, no test file
    edited; `Tcms.Http.UnitTests` 77, `Tcms.Server.UnitTests` 35, `Tcms.ContractGen.Tests` 23,
    `Tcms.ArchitectureTests` 8; `check.py --module tenancy --strict` ok — tenancy 57 rows: 0 pending, 31 ported,
    4 scaffolded, 22 dropped. Branch coverage over `src/Tcms.Tenancy/**` minus the eight scaffolded files and the
    `[GeneratedRegex]` source-generated class, merged from the unit run and the filtered integration run (the
    dispatcher and ledger are proven against Postgres only): **83.3% (110 of 132)**, line 90.4%.
  - Built: `Persistence/OutboxEntry.Behaviour.cs` (`Pending` factory setting every column, `TryClaim`, `Succeeded`,
    `Failed` — the retry/ceiling decision —, `RetryAt`, `Stopped`, `ToMessage`; `last_error` cut at 2000);
    `Persistence/OutboxStatus.cs` and `Persistence/CompanyStatus.cs` (string constants); `ICompanyScopedEvent`;
    `Outbox/`: `Outbox : IOutbox`, `OutboxMessage`, `IOutboxHandler<TEvent>`, `OutboxHandlerRegistration`,
    `OutboxLedger`, `OutboxDispatcher`, `OutboxDispatcherService`, `OutboxRun`, `OutboxOptions`,
    `OutboxOptionsValidator`, `OutboxEvents`; `Jobs/CompanyJobScope.cs` + `CompanyJobRun`; `DisplayKeys`.
    `AddTcmsTenancy()` binds `OutboxOptions` to `Tcms:Outbox` with `ValidateOnStart`, and adds
    `AddOutboxHandler<TEvent, THandler>(eventType)` (+ a factory overload). `PendingOutbox`, `PendingDisplayKeys`
    and B3's `PendingSeamsTests` deleted. `Tcms.Tenancy` now references `Tcms.Http` and the ASP.NET Core shared
    framework (D36). Harness: `OutboxBinding` bound to these types; the `HostSettings` keys are unchanged.
    Unit tests: `OutboxEntryTests` (lease, backoff ladder, ceiling, truncation on a `FakeTimeProvider`),
    `OutboxOptionsTests`, `OutboxProducerTests`, `CompanyJobScopeTests`, `OutboxDispatcherServiceTests`,
    `DisplayKeysTests`, `TenancyRegistrationTests`; `TenancyServices.Build` gains the `AddTcmsHttp` seams, an
    empty configuration and a `Refused` connection string.
  - Verified once by hand and not kept (an integration test is the qa lane's): a throwaway `DotnetOnly` test over
    the run's host called `OutboxDispatcherService.RunOnceAsync` with an unhandled event in two companies →
    `OutboxRun { Companies = 3, FailedCompanies = 0 }`, both rows `DEAD` with "No handler claims the event type" —
    so the instance-scope read of `company` and the per-company scopes work on Postgres 17. File deleted.
  - Built but unverified: the crossed-company `DEAD` path (unreachable under RLS, kept as the Java's assertion);
    the unreadable-payload `DEAD` settle end to end (the `JsonException` refusal is unit-tested, the settle is the
    no-handler path's call); the hosted loop on a real clock past its first minute (its disabled, waiting,
    stopping and failed-run branches are unit-tested). No metric is emitted — the telemetry base is open
    question 1; every decision point logs.
  - Ledger: 22 tenancy rows moved off `pending`. Ported: `Outbox`, `OutboxDispatcher`, `OutboxLedger`,
    `OutboxHandler`, `OutboxMessage`, `OutboxProperties`, `OutboxScheduler`, `OutboxStatus`, `OutboxEvents`,
    `DisplayKeys`, `CompanyScopedEvent`, `CompanyStatus`. Dropped with notes: the three Spring Data repositories
    and `OutboxRepository` (their queries live in their callers), `AsyncTenancyConfiguration`,
    `CompanyContextTaskDecorator`, `TokenContext.Scope`, and — handed to plan 2 to re-file, D36 —
    `TokenContext`, `TokenContext.ApiTokenPrincipal` and `ProjectKeySequenceSchemaTest`.

### B6 — Storage keeps evidence, reports and raw reports on disk

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `Tcms.Storage` ports `backend/src/main/java/com/tcms/storage/`: the attachment, blob,
report and raw-report stores and the blob inventory, over the roots `Storage:Evidence:Root`,
`Storage:Reports:Root` and `Storage:RawReports:Root`. `Tcms.Storage.UnitTests` covers each store's
write, read, missing and path-escape branches. The storage module's ledger rows are all non-`pending`.
**Depends on:** B5 (same solution).
**Budget:** ~109k — floor 25k, `be-dotnet` skills 8k, plan §2 §4 5k, `storage/` (1,395 lines) 18k and its
two tests (412) 5k, 10 files created 20k, commit, diff and gate read-back 10k, churn ×1.2. Under ~130k
and checked against the next `be` task: there is none before the gate.
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet test tests/Tcms.Storage.UnitTests`,
the unit and integration commands B5 ran, `uv run scripts/dotnet-port/check.py --module storage --strict`,
then the coverage floor over `src/Tcms.Storage/**`. Do not run the unfiltered suite.

- Behaviour on the scaffolded `Attachment` entity, `AttachmentOwner`, the store interfaces and their
  filesystem implementations, `BlobRoot` (refuses a path that resolves outside its root), `BlobInventory`,
  and the size limits as `Storage:*` options (10 MB file, 12 MB request, from `application.yml`'s
  `spring.servlet.multipart` and its comment).
- **Not in B6:** the upload endpoints (each owning module's plan).
- **As built (2026-12-16):**
  - Gate, run locally with Docker: `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format Tcms.slnx
    --verify-no-changes` clean; `Tcms.Storage.UnitTests` **94 passed** (new); `Tcms.Tenancy.UnitTests` 111,
    `Tcms.Http.UnitTests` 77, `Tcms.Server.UnitTests` 35, `Tcms.ContractGen.Tests` 23, `Tcms.ArchitectureTests` 8;
    `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
    **168 passed**, so the host still starts with `AddTcmsStorage()`'s options; `check.py --module storage --strict` ok,
    storage 19 rows: 0 pending, 18 ported, 1 scaffolded. Branch coverage over `src/Tcms.Storage/**` minus the two
    scaffolded files, unit run only: **93.7% (45 of 48)**, line 98.6%. Uncovered: `StoredBlob.Dispose` (the tests
    use `await using`); in `BlobRoot`, a root that is the filesystem root `/`, `ParentOf`'s null fallback, the
    write probe's `IOException` arm (macOS refuses with `UnauthorizedAccessException`), and one branch in `List`.
  - Built (`src/Tcms.Storage/`): `IAttachmentStore` (Put/Open/Delete/Exists/Copy), `IReportStore` (+ `Size`),
    `IRawReportStore`, `IBlobInventory` (`KeysUnder(StorageRoot, prefix)`); internal `FilesystemAttachmentStore`,
    `FilesystemReportStore`, `FilesystemRawReportStore`, `FilesystemBlobInventory`, each building its own `BlobRoot`
    from `IOptions<StorageOptions>` with the kind `evidence` / `report` / `raw report`; `BlobRoot` (D37):
    `Resolve` is `Path.GetFullPath(Path.Combine(root, key))`, then a prefix test against the root plus a separator,
    so `..`, an absolute key and a sibling such as `<root>-sibling` are all judged after resolution; the usable-root
    probe creates the directory and then a `DeleteOnClose` file `.tcms-write-probe`. `StoredBlob` (stream + size from
    the open handle; `IDisposable`, `IAsyncDisposable`), `BlobUpload` (`Checksum()` lowercase SHA-256; `Key(company,
    owner, IIdGenerator)`; `SanitizeFilename`; `HeaderSafeFilename`), `AttachmentOwner` + `ColumnValue()`,
    `StorageRoot` + `Label()`, `StorageOptions` / `StorageRootOptions` / `StorageOptionsValidator` (section `Storage`,
    `ValidateOnStart`), `UploadLimits.WithUploadLimits` + `RequestSizeLimit`. `Persistence/Attachment.Behaviour.cs`:
    `ForExecution`, `ForStepResult`, `ForCase`, `ForDocPage`, `ForArtifact`, `CopyForCase`, each taking the row id
    and `DateTimeOffset now` (as `OutboxEntry.Pending` does) and setting all eleven columns; `Persistence/AttachmentQueries.cs`:
    `OwnedBy(owner, ownerIds)` (oldest first) and `OwnedById(owner, ownerId, id)` over `IQueryable<Attachment>`.
    `AddTcmsStorage()` now also binds the options and registers the four singletons. `Tcms.Storage.csproj` gains the
    ASP.NET Core framework reference and `InternalsVisibleTo Tcms.Storage.UnitTests` (Tenancy's convention). No
    scaffolded file and no template changed.
  - Tests (`tests/Tcms.Storage.UnitTests`, a temporary directory per test from `TempRoot`): `BlobRootTests` (write,
    read, replace, delete, missing, directory-as-key, five escaping keys including `../../etc/passwd` and
    `/etc/passwd`, the sibling-prefix case, every operation refusing, kind in the message, copy both ways, list
    sorted with `/`, wrapped I/O failures, the three construction outcomes), `FilesystemStoreTests`,
    `FilesystemBlobInventoryTests`, `BlobUploadTests`, `StorageOptionsTests`, `StorageRegistrationTests`,
    `AttachmentOwnerTests` (the set held equal to `V1`'s `CHECK`, read from the linked migration file),
    `AttachmentTests`, `AttachmentQueriesTests` (objects, plus `ToQueryString` over the real model with the company
    filter), `UploadLimitsTests`. Seen red: replacing the resolved-path test with `key.Contains("..")` fails 2
    (`/etc/passwd`, `a/../b`); removing it fails 12. The permission cases are `Assume`d inconclusive under root, and
    the assembly is `[UnsupportedOSPlatform("windows")]` (`File.SetUnixFileMode`).
  - Built but unverified: the start-up refusal (D37: a store refuses on first use); `WithUploadLimits` is proven as
    endpoint metadata only, and no endpoint uses it yet; no store has run against the compose volume
    `tcmsblobs-dotnet`. No new configuration is needed: the defaults are the directories the image creates.
    Override with `Storage__Evidence__Root`, `Storage__Reports__Root` and `Storage__RawReports__Root` (the Java used
    `TCMS_*_ROOT`). No telemetry is emitted (open question 1). A failure is an exception that names the root's kind.
  - Ledger: every `com.tcms.storage` row moved off `pending`. The two renames are in D37, and
    `AttachmentRepository` maps to `AttachmentQueries`.

### I1 — The .NET backend runs in compose and CI builds it

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `docker compose --profile dotnet up --build` starts `postgres-dotnet` (its own volume,
host port 5433), runs `migrate-dotnet` to completion, then `backend-dotnet` on host port 8081, whose
`/actuator/health` answers `UP`. The default `docker compose up` is unchanged. `ci.yml` builds
`backend-dotnet`, runs its unit tests and `check.py` on every push. `tests.yml` runs its integration
tests nightly.
**Depends on:** B3 (the `migrate` verb and the connection-string names), T1 (`check.py`).
**Budget:** ~119k — floor 25k, `devops` skills 16k, plan §4 D5 D13 5k, `backend/Dockerfile`,
`compose.yaml`, `.github/workflows/ci.yml`, `tests.yml` and `.env.example` 30k, 3 files created and
4 modified 12k, the image build and gate read-back 10k, churn ×1.2
**Gate: own tests** — from the repo root: `docker build -f backend-dotnet/Dockerfile .`,
`docker compose --profile dotnet up -d --build && curl -fsS localhost:8081/actuator/health`,
`docker compose --profile dotnet down -v`, `docker compose config --services` (no dotnet service without
the profile), `actionlint .github/workflows/ci.yml .github/workflows/tests.yml` when installed (else say
so). No test suite: this task writes no code under test.

- `backend-dotnet/Dockerfile`: `mcr.microsoft.com/dotnet/sdk:10.0` build stage, `aspnet:10.0` runtime,
  non-root user `10001` (as `backend/Dockerfile`), the three storage directories, entrypoint
  `dotnet Tcms.Server.dll` so `docker compose run --rm backend-dotnet <verb>` works like the Java image.
  The build context is the **repo root**: `Tcms.Server` embeds `docs/specs/openapi.yaml` (B2), which a
  `backend-dotnet/` context cannot see. `backend-dotnet/Dockerfile.dockerignore` (BuildKit reads
  `<Dockerfile>.dockerignore`) admits only `backend-dotnet/` (without `bin/`, `obj/`, `TestResults/`,
  `tools/`, `tests/`) and `docs/specs/openapi.yaml`.
- `compose.yaml`: the three services under `profiles: [dotnet]`, reusing the role-script mount and the
  `.env` variables, with `depends_on: migrate-dotnet: condition: service_completed_successfully`.
- `ci.yml`: a `backend-dotnet` job (`actions/setup-dotnet` with `global-json-file`, `dotnet build`,
  `dotnet test` over the `*.UnitTests`, `Tcms.ContractGen.Tests` and `Tcms.ArchitectureTests` projects,
  `astral-sh/setup-uv` + `uv run scripts/dotnet-port/check.py`). `tests.yml`: a nightly `backend-dotnet`
  job adding `Tcms.IntegrationTests` on the `dotnet` target. Neither gates the existing jobs.
- `CLAUDE.md` "Commands": a `backend-dotnet/` block with §4's commands, marked "the .NET rewrite (plan
  025 onward); Java stays the shipped backend until the cutover plan".
- `scripts/publish-public/`: confirm `strip-paths.txt` and `forbidden.txt` need nothing for
  `backend-dotnet/` and `scripts/dotnet-port/` (no hostnames, secrets or private paths), and record the
  check in `As built`.
- **Not in I1:** `deploy.yml`, `deploy/`, Caddy (the cutover plan).
- **As built (2026-12-16):**
  - Gate, run locally (Docker 29.6.2), under `COMPOSE_PROJECT_NAME=tcms-i1` from a throwaway `.env`
    copied from `.env.example`, so no other checkout's `tcms` volumes could be touched:
    `docker build -f backend-dotnet/Dockerfile .` → built, 385 MB, runs as `uid=10001`, the three
    `/var/lib/tcms/*` roots `10001:10001`, 15 scripts under `/app/db/migrations`; rebuilt after B4 added
    `src/Tcms.Storage` with no Dockerfile change. `docker compose --profile dotnet up -d --build` →
    `migrate-dotnet` `Exited (0)` after "Upgrade successful", `schema_versions` 15 rows,
    `curl -fsS localhost:8082/actuator/health` → `{"status":"UP"}`, `GET /api/v1/projects` → 501; the
    Java `postgres`'s `tcms` has no `schema_versions` (the two journals never meet).
    `docker compose --profile dotnet run --rm backend-dotnet migrate` → exit 2 (no Owner string: D24
    holds in compose); `run --rm migrate-dotnet` again → "No new scripts", exit 0; the blob volume is
    writable by 10001. `docker compose --profile dotnet down -v` → every container and all four volumes
    gone. `docker compose config --services` → `postgres backend keycloak`; with `--profile dotnet` it
    adds `postgres-dotnet migrate-dotnet backend-dotnet`. `actionlint .github/workflows/ci.yml
    .github/workflows/tests.yml` → exit 0. The CI job's own steps, run in a `git archive HEAD` copy:
    build clean, 5 projects green (184 tests), pytest 29 passed, `check.py` ok; `dotnet test Tcms.slnx
    --no-build` (the nightly step) green. Neither workflow has run on the runner yet: built, unverified
    in CI.
  - Host port **8082**, not 8081 (D26). Variables `DOTNET_DB_PORT` (5433) and `DOTNET_BACKEND_PORT`
    (8082) added to `.env.example`, and 6433/9082 to `.env.lane-b.example`.
  - `backend-dotnet/Dockerfile`: `sdk:10.0-noble` / `aspnet:10.0-noble` (the distro pinned like
    `backend/Dockerfile`'s `21-jre-noble`; the image's SDK, 10.0.405, satisfies `global.json`). A
    `manifests` stage keeps only `src/**/*.csproj`, so restore is cached and a new module needs no edit.
    `dotnet publish src/Tcms.Server -p:UseAppHost=false`, asserting `db/migrations/V1…` is in the output.
    User `tcms` 10001. **No `HEALTHCHECK`**: `aspnet:10.0-noble` ships neither wget nor curl (measured),
    and compose orders on `migrate-dotnet` completing instead. The cutover plan needs an exec-form probe
    (a `health` verb) before Docker's healthcheck can watch this image as it watches the Java one.
    No `--locked-mode` restore: the solution commits no `packages.lock.json` (be-dotnet's call).
  - `Dockerfile.dockerignore` also leaves out `port/`, `.config/`, `*.md` and `Dockerfile*` beside the
    five the task named: none is read by the build, and each would bust the cache.
  - `compose.yaml`: `postgres-dotnet` (`pgdata-dotnet`), `migrate-dotnet` (`command: ["migrate"]`,
    `ConnectionStrings__Owner` only), `backend-dotnet` (`ConnectionStrings__App` only,
    `tcmsblobs-dotnet:/var/lib/tcms`), all `profiles: [dotnet]`; the two .NET services share one build
    block by YAML anchor. A plain `docker compose down -v` leaves a profile's containers and volumes
    (measured), so the reset is `--profile dotnet down -v`, written into CLAUDE.md.
  - `ci.yml` job `backend-dotnet` (no `needs:` edge either way): `actions/setup-dotnet@v6` with
    `global-json-file` and `DOTNET_INSTALL_DIR=${{ runner.tool_cache }}/dotnet` (its Linux default
    `/usr/share/dotnet` needs sudo), `dotnet build Tcms.slnx`, then **one `dotnet test` per project** over
    `tests/*.UnitTests`, `Tcms.ContractGen.Tests`, `Tcms.ArchitectureTests` — the VSTest CLI refuses two
    project arguments (`MSB1008: Only one project can be specified`), so G1's task-block command
    `dotnet test tests/A tests/B …` cannot run as written; G1's prompt now loops. TRX uploaded
    `if: always()`. `astral-sh/setup-uv` pinned to `36300bab…` (v10.4.2), uv 0.13.16, then the pytest and
    `check.py` steps. `tests.yml` job `backend-dotnet`: `dotnet test Tcms.slnx` with
    `TCMS_TEST_TARGET=dotnet`, which picks up `Tcms.IntegrationTests` once Q1 adds it to the solution.
  - `scripts/publish-public/`: nothing to add. `forbidden.txt`'s patterns and `shanks|hetzner|tailscale`
    match no tracked file under `backend-dotnet/` or `scripts/dotnet-port/`, nor the new compose lines.
    `.github/` is already stripped, so both workflow jobs stay private.

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run, the `BothBackends` tests against Java as
well. Branch coverage is ≥ 80% over the plan's hand-written `src/` and `tools/` files.
`check.py --module api,tenancy,storage --strict` passes. `ContractRouteTableTests` reports 310 stubbed.
`Status:` names what is built and what is unverified.
**Depends on:** B6, I1 (and through them every task above, T1 included).
**Budget:** ~105k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §7 6k, the whole set's read-back 12k +
2k × 10 tasks, the fix loop ~16k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run --with pytest pytest scripts/dotnet-port/tests -q
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage --strict
cd backend-dotnet
dotnet build Tcms.slnx
dotnet test tests/Tcms.ContractGen.Tests tests/Tcms.ArchitectureTests tests/Tcms.Http.UnitTests \
            tests/Tcms.Server.UnitTests tests/Tcms.Tenancy.UnitTests tests/Tcms.Storage.UnitTests
dotnet test tests/Tcms.IntegrationTests
(cd .. && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends"
git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/025-dotnet-backend-foundation.md)" HEAD -- 'backend-dotnet/src' 'backend-dotnet/tools'
#   → the coverage floor (§4) over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
(cd .. && docker compose down && docker compose --profile dotnet up -d --build) && curl -fsS localhost:8081/actuator/health && (cd .. && docker compose --profile dotnet down -v)
```

- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only
  what failed, then the whole set once to close. A failure that moves between runs is an isolation
  defect fixed in the harness, never retried until green.
- No smoke suite applies: this plan changes nothing the frontend's or the packages' smoke sets
  exercise. The telemetry smoke is not applicable (open question 1); say so in `Status:`.
- Write the next plan's starting facts into `Status:`: the stub count, the harness's entry points,
  `check.py`'s per-module counts, and anything plan 2 must know.
- **Filing duty:** G1 is the last task (Documentation task: none — see the header). When its prompt
  block is deleted, it files the plan (close-out step 8).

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

Run them one session each; each block is complete on its own. Every gate runs **locally** (D13) with
Docker running; no task uses shanks or `~/bin/tcms-remote`. No task pushes, and no task edits anything
under `backend/` (the Java stays exactly as it is; Q2 and G1 only run it).

What runs together: T1 runs beside B1 (Python under `scripts/dotnet-port/` and `backend-dotnet/port/`,
disjoint from the solution); B2 waits for both, since it writes ledger rows. After B3, I1 runs beside B4
and Q1; Q2 waits for I1, because it starts the compose stack I1 edits. Everything else is sequential:
one solution, one build tree.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| T1 | `infra` | `tooling-engineer` | none | B1 | ~118k |
| B1 | `be` | `be-dotnet` | none | T1 | ~118k |
| B2 | `be` | `be-dotnet` | B1, T1 | — | ~121k |
| B3 | `be` | `be-dotnet` | B2 | — | ~132k |
| B4 | `be` | `be-dotnet` | B3 | I1 | ~115k |
| Q1 | `qa` | `qa-api-dotnet` | B4 | I1 | ~132k |
| Q2 | `qa` | `qa-api-dotnet` | Q1, I1 | — | ~140k |
| B5 | `be` | `be-dotnet` | Q2 | — | ~114k |
| B6 | `be` | `be-dotnet` | B5 | — | ~109k |
| I1 | `infra` | `devops-engineer` | B3, T1 | B4, Q1 | ~119k |
| G1 | `be` | `be-dotnet` | B6, I1 | — | ~105k |

Landed: B1, T1, B2, B3, I1, B4, Q1, Q2, B5, B6 (2026-12-16). Every prompt below is live.

---

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B6, I1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/025-dotnet-backend-foundation.md: run every test this plan
wrote in one pass (the BothBackends ones against Java as well), hold the coverage floor and the ledger,
fix what fails, and file the plan.

Deliverable: every test this plan wrote passes in one run, the BothBackends tests against Java as well.
Branch coverage is ≥ 80% over the plan's hand-written src/ and tools/ files.
`check.py --module api,tenancy,storage --strict` passes. ContractRouteTableTests reports 310 stubbed.
Status names what is built and what is unverified.

Read, in this order:
1. CLAUDE.md.
2. The plan: §3, §4, §7, every task's As built notes, ## Decisions (anything dated after 2026-12-16),
   task G1, and "Close-out — every task".

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  uv run --with pytest pytest scripts/dotnet-port/tests -q
  uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage --strict
  cd backend-dotnet && dotnet build Tcms.slnx
  for p in tests/Tcms.ContractGen.Tests tests/Tcms.ArchitectureTests tests/Tcms.Http.UnitTests tests/Tcms.Server.UnitTests tests/Tcms.Tenancy.UnitTests tests/Tcms.Storage.UnitTests; do dotnet test "$p" || echo "RED: $p"; done
    (one project per `dotnet test`: the VSTest CLI refuses two with MSB1008 — I1's As built)
  dotnet test tests/Tcms.IntegrationTests
  (repo root) docker compose up -d --build, wait for :8080 health; then
  TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends"
  git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/025-dotnet-backend-foundation.md)" HEAD -- backend-dotnet/src backend-dotnet/tools
    → the coverage floor (plan §4) over exactly those files, minus *.g.cs and the scaffolded mappings
      (`grep -rl "Scaffolded by tools/scaffold.sh" src/` — B4's header; they are not *.g.cs), ≥ 80% branches; write the missing tests, never exclude a file that has logic
      (also exclude the `[GeneratedRegex]` source-generated class, `-classfilters:"-System.Text.RegularExpressions.Generated*"`;
      collect coverage from the integration run as well as the unit runs and merge them — B5's dispatcher and
      ledger are proven against Postgres only, 83.3% merged at B5)
  (repo root) docker compose down; docker compose --profile dotnet up -d --build && curl -fsS localhost:8082/actuator/health; docker compose --profile dotnet down -v
    (8082, not 8081: Keycloak holds 8081 — D26)

Fix loop: reproduce each failure with the narrowest --filter, fix it, rerun only what failed, then the
whole set once to close. A failure that moves between runs is an isolation defect, fixed in the
harness, never retried until green. A failure inside a Q test or fixture is read-only: record it as a
dated D<n> with both readings, and bring it to the user.

Then:
- Status: what the plan delivered; that a storage root is probed on a store's first use, not at host start
  (D37 — unverified until an upload endpoint lands); the stub count (310); the harness entry points (Target,
  PostgresFixture, TcmsAppFactory, ApiClient, Seed); check.py's per-module counts; the telemetry smoke
  as not applicable (open question 1); and what plan 2 ("Who you are and what you may do", §3) must
  know first — including the three tenancy ledger rows B5 dropped for plan 2 to re-file (D36).
- You are the last task (Documentation task: none — see the header). Deleting your block files the
  plan: `git mv` it to docs/plans/implemented/ in the same follow-up commit.

Commit: `test(dotnet): foundation gate (025 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
