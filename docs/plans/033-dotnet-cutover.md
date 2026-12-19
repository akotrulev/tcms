# 033 — .NET port: seeding, contract parity and cutover — plan (2026-12-16)

**Goal:** Port the last of the Java backend: the demo seeder, the `migrate-gherkin-source` verb and the contract
tests. Then prove that the .NET backend behaves like the Java one, and make it THE backend. That means
deleting `backend/`, renaming `backend-dotnet/` to `backend/`, and moving compose, CI, deploy, the public-mirror
scrub and every document onto it. When it lands, `docker compose up --build` runs the .NET backend on 8080, CI
tests and ships it, and an operator cuts an instance over with a clean wipe (025 D2).

**Status:** Every task before H1 is built, and G1 gated the whole set on the renamed tree (2026-12-19). **The .NET
backend is `backend/`, the Java is deleted, compose runs .NET on 8080, and CI, the public mirror and the production
deploy files name it.** G1 results (its As built): 4,668 Docker-free tests and 4,123 of 4,124 integration tests pass;
frontend 3,222 and packages 650 tests pass; 86.3% of branches over the plan's code; the telemetry smoke passes. G1
fixed one defect of the port: invitation tokens and OAuth codes reached the logs and spans (D59). **One test stays red
for the user to decide (D47, D60, `ExportTablesTests`)**; it reddens `tests.yml` and the public copy's CI. Next: DOC1,
and H1 (the user's).
Built and unverified: no workflow or deploy path has run on a runner or a box; export from a deployed backend;
forwarded headers behind the real proxy (D44); mail to a real relay; what W1 left unwalked.

**H1 starts from here.**

1. **Commits to push.** `origin/master` is `90fe2792`. Local `master` (`a06e64b7`, 025–032) is 138 commits ahead of
   it, and this plan's branch `plan-queue/033-dotnet-cutover-6ee401` adds 14 more plus G1's own. Merge the branch into
   `master`; the push is `origin/master..master`, a fast-forward. **Push nothing before step 2.**
2. **Wipe the lab first** (D11): §1 of `deploy/README.md`, "Cutting an instance over to the .NET backend". `ci.yml`
   delivers every push of `master` to the lab, and `migrate` cannot run over a database the Java built.
3. **`/etc/tcms/tcms.env`**, as `deploy/README.md` has it:
   - delete `TCMS_JAVA_OPTS`, `SPRING_PROFILES_ACTIVE`;
   - rename `SPRING_MAIL_HOST`/`PORT`/`USERNAME`/`PASSWORD` to `SMTP_HOST`/`PORT`/`USERNAME`/`PASSWORD` (nothing reads
     the last two yet, D52);
   - add `TCMS_ENVIRONMENT=lab` on shanks (unset means `production`);
   - optional `OTEL_EXPORTER_OTLP_ENDPOINT`, `_PROTOCOL`, `_HEADERS` (unset means no export);
   - `TCMS_IDENTITY_SECRET_KEY`, `TCMS_INTEGRATION_SECRET_KEY` are required: keep them, or add `openssl rand -base64 32`;
   - `TCMS_API_BASE_URL` is now passed (unset means `TCMS_BASE_URL`); everything else is unchanged, and no database
     password may hold `;` or a quote.
4. **A runner.** On 2026-12-19 the repository has **no registered self-hosted runner** (`gh api
   repos/akotrulev/tcms/actions/runners` → `total_count: 0`; I2 had found both offline), and one scheduled
   `tests` run sits queued. No push would build or deliver until a `tcms-lab` runner is registered again.
5. **Before production mail:** .NET cannot send through an authenticated SMTP relay, and production uses one (D52, open
   question 5). No task of this plan builds it.

**For the user: no demo project has review turned on, in Java or .NET (D28, open question 3).** The Java seed defects
of D20 went with the Java. R1 landed on 2026-12-16, outside this plan's queue (D19).
Precondition met: plan 032 is filed, and all 310 contract operations are ported (026 70, 027 38, 028 38, 029 48,
030 48, 031 12, 032 56). Plan 024 stays paused until DOC1 lifts the pause (D12). Nothing here is metered; H1, the
production dispatch, is the user's.

**Mode:** EXISTING — the Java backend at `1564e33d` and its tests are the behaviour authority (025 §2) until
P1 has run. P1 is the last task that runs the Java. I1 deletes it.

**Gates run locally** (CLAUDE.md "Run the gates locally"). Docker must be running. The integration suite boots
Postgres 17 through Testcontainers. Q1 and P1 start the Java stack in compose. W1, P1, I1, I3 and G1 start the
.NET stack in compose, and G1 starts the local telemetry stack (`deploy/local/`, 026 O1).

**Test design:** no `TD` tasks. This plan ports existing behaviour and moves infrastructure; it has no feature
spec. Q1's acceptance tests are the Java tests' intent, plus three new classes the Java never had (§3). Each is
proven against the Java backend first (025 D17).

**Documentation:** DOC1 and DOC2, run by the documenter. Unlike 025–032, this plan changes what operators see:
the backend's runtime, its configuration names, its health probes and the way an instance is upgraded.

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `0e63f7eb`. Sizes are lines of code from `backend-dotnet/port/java-inventory.tsv`.

| Need | Today | Gap |
|---|---|---|
| `seed-demo-data` on .NET | Java: `SeedDemoDataCommand` (65), `DemoDataSeeder` (267), `DemoWorkspaceSeeder` (686), `DemoProjectSeeder` (361), `DemoExecutionSeeder` (356), `DemoContent` (252), `DemoSeedPlan` (63), `DemoSeedReport` (41), `DemoCast` (22); the verb is registered in `provisioning/OperatorCommands.java:45`. .NET: `Program.cs` holds `migrate` and 026's four verbs | Q1, B2, B3 |
| `migrate-gherkin-source` on .NET | Java `MigrateGherkinSourceCommand` (190) over `repository/GherkinBackfill`, which 027 B7 ports. 027 B7: "the verb is 033's" | Q1, B1 |
| The root tests | `MigrateGherkinSourceTest` (577, integration), `MigrateGherkinSourceCommandTest` (89, unit), `DemoSeedReportTest` (26, unit), `IntegrationTestBase` (69, a base class) | Q1, B1, B2 |
| The contract checked against itself and against the server | Java `contract/`: `OpenApiContract` (311), `ContractConventionTest` (1,097), `ContractEnumTest` (279), `ContractParameterBindingTest` (348), `ErrorBodyPolicyTest` (660). .NET: only `tests/Tcms.Server.UnitTests/ContractRouteTableTests.cs` (every operation mapped once) | C1, C2 |
| Health that Docker and a deployment can probe | Java image: `HEALTHCHECK … wget …/actuator/health/readiness` (`backend/Dockerfile:153`). .NET: `/actuator/health` only (`src/Tcms.Server/HealthEndpoint.cs`). No `HEALTHCHECK`, because `aspnet:10.0-noble` has neither wget nor curl (025 Status). 025 D34 left the probe groups to this plan | Q1, B4, I1 |
| Telemetry from a deployed backend | 026 §4: OTLP export only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set; 026 O2 "Not in": "production exporter configuration (033)". `deploy/compose.prod.yaml` passes no OTel variable | O1, I3 |
| Proof that the two backends agree, while Java still exists | Each module plan proved its own classes (025 D17); nobody has run the whole set at once, or walked the app against .NET | W1, P1 |
| One harness, one target | `Harness/Target.cs` switches on `TCMS_TEST_TARGET=dotnet\|java`; `[Category("BothBackends")]` / `[Category("DotnetOnly")]` on every integration class | Q2 |
| `backend/` is the .NET solution | `backend/` = Gradle + Spring Boot; `backend-dotnet/` = the .NET solution. 36 files outside `docs/plans/` name `backend-dotnet` (`grep -rln backend-dotnet`) | I1 |
| Compose runs .NET by default on 8080 | `compose.yaml`: `backend` (Java, 8080), and under `profiles: [dotnet]` `postgres-dotnet` (5433), `migrate-dotnet`, `backend-dotnet` (8082, 025 D26) | I1 |
| CI tests and ships .NET | `ci.yml`: `backend` = Java compile only, and it gates `lab` and `public`; `backend-dotnet` gates nothing. `tests.yml`: Java nightly + `backend-dotnet` nightly. `deploy.yml` `image`: `context: ./backend` | I2, I3 |
| The public copy builds | `scripts/publish-public/public.patch` has three hunks: `CLAUDE.md`, `backend/src/test/java/com/tcms/config/ConfigConventionTest.java` (two `@Disabled`, because they read `deploy/compose.prod.yaml`), and `packages/client/src/test/citedFiles.test.ts`. `overlay/.github/workflows/ci.yml` runs `./gradlew build` | I2 |
| Production runs .NET | `deploy/compose.prod.yaml`: one `backend` service, Spring and JVM variables, Flyway migrating at boot. `deploy.sh` and `deploy.yml` wait on `tcms-backend-1`'s Docker health | I3, H1 |
| Comments cite files that exist | `citedFiles.test.ts` scans `backend/src` for `.java` (`packages/client/src/test/corpus.ts:108`). After I1 that root holds `.cs` only, so "contributed no files" fails. Four names in `packages/` and `frontend/src` stop resolving (computed, §7) | S1, S2 |
| Port tools that still make sense | `scripts/dotnet-port/inventory.py` reads `backend/src/main/java` (`inventory.py:50`), which I1 deletes. `check.py` runs in `ci.yml` | P1 (last run), I1 (retire), D6 |
| Plan 024 resumes | 024 Status: "Paused 2026-12-16 until plan 025 … cuts over"; its §1, §3, §5 "are re-based on the .NET tree and its agents when 025's cutover lands" | R1, DOC1 |
| Documents describe the backend that runs | `CLAUDE.md` (What this is, Commands, CI, harness rules, Tenancy, Backend, Working agreement, plugin skills), `docs/specs/tenancy-invariants.md`, `parallel-work-rules.md`, `deploy/README.md`, the agent-context files, `docs/features.md`, `README.md` | DOC1, DOC2 |
| Every Java type accounted for | `ledger.tsv`: `root` 36 rows, `contract` 8, all `pending` | Q1, B1–B3, C1, C2; P1 `--strict` |

## 2. Where this plan sits

The rewrite's plans run strictly one after another: 025 (filed) foundation · 026 auth, identity, project,
provisioning · 027 repository · 028 execution · 029 documentation and integration · 030 tracker and work · 031
reporting · 032 crm, staffing, time, billing · **033 seeding, contract tests, parity and cutover**. 033 starts only
after 032 is filed, because all of them share one solution and one build tree.

**This plan follows 026's rules, by reference:** the Awaits rule (026 §2, D3; this plan creates no `Awaits-*`
category, and P1 requires that none is left), the telemetry scheme (026 §4), the read-only acceptance tests
(plan-format §4).

**The starting facts Q1 reads from 032's `Status:`:** the stub count (expected 0), any `Awaits-*` left, the
`Seed.cs` methods for clients, time, staffing and billing (B2 reuses their shapes), `TcmsDecimal`, and
`check.py`'s per-module counts. When a fact contradicts a block here, the fact wins, and the difference is a dated
`D<n>` (026 D1).

**What a halfway stop leaves:** each landed task's tests and coverage green over its own files. Before P1, the
whole set has not run together. Between I1 and S1, the `packages` suite is red on `citedFiles.test.ts`, by
decision (D16). Between I1 and DOC1, `CLAUDE.md` still describes the Java backend.

## 3. What this plan ports

| Java (module) | Main | Tests | .NET home | Task |
|---|---|---|---|---|
| `MigrateGherkinSourceCommand` (`root`) | 190 | `MigrateGherkinSourceTest` 577, `MigrateGherkinSourceCommandTest` 89 | `src/Tcms.Server/Verbs/MigrateGherkinSourceVerb.cs`; tests in `tests/Tcms.IntegrationTests/Operator/`, unit half in `tests/Tcms.Server.UnitTests` | Q1, B1 |
| `SeedDemoDataCommand`, `DemoDataSeeder`, `DemoSeedPlan`, `DemoSeedReport`, `DemoCast`, `DemoWorkspaceSeeder` (`root`) | 1,144 | `DemoSeedReportTest` 26 | `src/Tcms.Server/Seeding/` | Q1, B2 |
| `DemoProjectSeeder`, `DemoExecutionSeeder`, `DemoContent` (`root`) | 969 | — | `src/Tcms.Server/Seeding/` | Q1, B3 |
| `TcmsApplication`, `IntegrationTestBase` (`root`) | 16 | 69 | `dropped`: the host is `Program.cs` + `TcmsApp`; the base is the harness (025 Q1) | B2 (ledger) |
| `OpenApiContract`, `ContractConventionTest` (`contract`) | — | 1,408 | `tests/Tcms.ContractTests/` (D2) | C1 |
| `ContractEnumTest`, `ContractParameterBindingTest`, `ErrorBodyPolicyTest` (`contract`) | — | 1,287 | `tests/Tcms.ContractTests/` | C2 |
| **Total** | **2,319** | **3,456** | | |

**New acceptance tests the Java never had** (Q1), each proven against the Java backend first:

- `SeedDemoDataTests`: the verb end to end. On Java, it runs the image's own verb (`docker compose run --rm
  backend seed-demo-data`) through `Harness/OperatorVerbRunner`'s new Java branch. On .NET, it runs in process.
  The Java has only `DemoSeedReportTest`, and the seeder is 2,113 lines that drive every module's write paths.
- `MigrateGherkinSourceVerbTests`: the verb's usage refusals and a `--dry-run`, run through the runner on both
  targets. `MigrateGherkinSourceTest` drives services, so its port is `DotnetOnly`.
- `HealthGroupTests`: `GET`/`HEAD /actuator/health/liveness` and `/readiness` answer `200` with `"status":"UP"`
  on both backends (D3).

**Where the seeding code lives:** in `Tcms.Server`, the composition root (`ModuleRules.CompositionRoot`), as the
Java lives in the root package (D14). It may reference every module, and it seeds through each module's own
services, never by `INSERT` (`SeedDemoDataCommand.java`'s header: "It seeds through the real write paths, and that
is the point").

## 4. The cutover: what moves where

| Thing | Before | After | Task |
|---|---|---|---|
| Java backend | `backend/` (Gradle, Spring Boot) | deleted (`git rm -r backend`) | I1 |
| .NET backend | `backend-dotnet/` | `backend/` (`git mv`) | I1 |
| Port record | `backend-dotnet/port/*.tsv` | `docs/dotnet-port/*.tsv`, frozen (D6) | I1 |
| Port tools | `scripts/dotnet-port/` | deleted after P1's last run (D6) | I1 |
| In-tree paths | `backend-dotnet` in `Dockerfile`, `Dockerfile.dockerignore`, `tools/Tcms.ContractGen/BackendRoot.cs`, `ContractPaths.cs`, `tools/Tcms.Scaffold/Program.cs`, `tools/scaffold.sh`, `tests/Tcms.ArchitectureTests/ProjectNode.cs`, `tests/Tcms.ContractGen.Tests/BackendRootTests.cs`, `ContractModelsFreshnessTests.cs` | `backend`; `grep -rn backend-dotnet backend --exclude-dir=bin --exclude-dir=obj` prints nothing | I1 |
| Linked repo files | `../../../docs/specs/…`, `../../../frontend/src/lib/permissions.ts`, `../../../deploy/postgres/initdb/…` in the `.csproj`s | unchanged: the depth is the same | — |
| Image | `backend-dotnet/Dockerfile`, no `HEALTHCHECK` | `backend/Dockerfile` with `HEALTHCHECK CMD ["dotnet", "Tcms.Server.dll", "health"]` (D4) | I1 |
| Local stack | `backend` (Java) on 8080; `dotnet` profile with `postgres-dotnet`, `migrate-dotnet`, `backend-dotnet` on 8082 | `postgres`, `migrate` (one shot), `backend` (.NET) on `${BACKEND_PORT:-8080}`, `keycloak`; no profile; volumes `pgdata`, `tcmsblobs` (D7) | I1 |
| Env templates | `.env.example`, `.env.lane-b.example` carry `DOTNET_DB_PORT`, `DOTNET_BACKEND_PORT` | dropped; every setting the .NET host requires is present | I1 |
| Agent rules | `.claude/rules/be-dotnet/*.md`, `qa-dotnet/*.md` `paths:` on `backend-dotnet/…` | `backend/…` | I1 |
| Plugins | `.claude/settings.json` enables `jdtls-lsp` | removed (no Java left) | I1 |
| `docs/agent-context/be-java.md` | the Java orientation cache | deleted | I1 |
| Harness target | `TCMS_TEST_TARGET`, `BothBackends`/`DotnetOnly` | one target; plain tests (D5) | Q2 |
| `ci.yml` | `backend` (Java compile only, gates `lab`/`public`) + `backend-dotnet` (gates nothing) | `backend` = the .NET build + unit, architecture and contract tests, gating `lab` and `public`; no `check.py` step (D8) | I2 |
| `tests.yml` | Java `backend` + `backend-dotnet` nightly | `backend` = the whole .NET solution, Testcontainers included, nightly (D8) | I2 |
| Public mirror | overlay `ci.yml` runs `./gradlew build`; `public.patch` disables two Java tests | overlay runs `dotnet build` + every test on `ubuntu-latest`; `public.patch` ignores each .NET test that reads `deploy/` (computed) | I2 |
| Production compose | one `backend`, Flyway at boot, `SPRING_*`, `JDK_JAVA_OPTIONS` | `migrate` (one shot, owner credentials only) then `backend` (app credentials only); the env mapping of D9; OTel pass-through (D10) | I3 |
| `deploy.yml`, `deploy.sh` | `context: ./backend`; health wait on `tcms-backend-1` | `context: .`, `file: backend/Dockerfile`; the same health wait, now backed by the image's `HEALTHCHECK`; `logs migrate` on failure | I3 |
| Caddy | `handle /actuator/* { respond 404 }` (`deploy/shanks/Caddyfile:239`) | unchanged route; comment names the two group paths | I3 |
| Host provisioning | `deploy/shanks/provision-host.sh` writes `TCMS_JAVA_OPTS` and `SPRING_MAIL_*` into `/etc/tcms/tcms.env` | the D9 names | I3 |
| A deployed instance | Java-written database and blobs | wiped, migrated by .NET, re-provisioned (025 D2) | H1 |

## 5. Health

**Decided here (025 D34): the .NET backend serves Spring's two probe groups (D3).**

| Path | Checks | Body | Used by |
|---|---|---|---|
| `GET`/`HEAD /actuator/health` | every registered check (the database, `DatabaseHealthCheck`) | `{"status":"UP","groups":["liveness","readiness"]}`, `200`; `DOWN`, `503` | `HealthTests` (025 Q2), operators over SSH |
| `GET`/`HEAD /actuator/health/liveness` | none: the process answers | `{"status":"UP"}`, `200` | a future restart policy; nothing in this repo yet |
| `GET`/`HEAD /actuator/health/readiness` | the database | `{"status":"UP"}`, `200`; `DOWN`, `503` | the image's `HEALTHCHECK`, through the `health` verb |

The media type stays `application/json`. Nothing in the repository reads Spring's vendor type, and the contract
does not describe these paths. Caddy keeps refusing `/actuator/*` from outside (`deploy/shanks/Caddyfile:239`).

**The `health` verb (D4):** `dotnet Tcms.Server.dll health [--url=<url>]`. It builds no host. It sends one
`GET` with a 3-second timeout to `--url`, which defaults to `http://127.0.0.1:<port>/actuator/health/readiness`,
where `<port>` is the first port in `ASPNETCORE_HTTP_PORTS` (the `aspnet` image sets it to `8080`). It exits `0` on
`200` with `"status":"UP"`, `1` on anything else (a refused connection, a timeout, `503`, an unreadable body), and
`2` on a usage error. It prints one line to stderr on failure and nothing on success. It emits no telemetry: it runs
every 30 seconds. The image's probe copies the Java's numbers: `--interval=30s --timeout=5s --start-period=90s
--retries=3`.

## 6. Telemetry in production

026 §4 stands: one resource (`service.name` = `tcms-backend`), OTLP gRPC, **export only when
`OTEL_EXPORTER_OTLP_ENDPOINT` is set**. This plan adds the deployed side (D10):

| Variable (on the box, `/etc/tcms/tcms.env`) | Passed by `compose.prod.yaml` as | Default | Meaning |
|---|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | the same name | empty = export off | the collector's OTLP endpoint |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | the same name | empty = the SDK default (`grpc`) | `grpc` or `http/protobuf` |
| `OTEL_EXPORTER_OTLP_HEADERS` | the same name | empty | the collector's credential; a secret, never logged |
| `TCMS_ENVIRONMENT` | `Tcms__Environment` | `production` | `deployment.environment` (`lab` on shanks) |

- **An empty variable is "unset".** Compose's `${VAR:-}` passes an empty string, so the host must treat empty or
  whitespace as off (O1).
- **No collector ships with this plan.** Where production telemetry goes is the user's call (open question 1).
  Until then, export is off and the console logs stay what `docker logs` shows.
- **The signals this plan's tasks name** (G1's telemetry smoke checks each):

| Task | Spans | Metrics |
|---|---|---|
| B1 | `operator.migrate_gherkin_source` | — |
| B3 | `operator.seed_demo_data` | `tcms.operator.seed.refusals` (`{refusal}`, attribute `element` from `DemoSeedReport`'s refusal kinds) |
| O1 | — | — (one start-up log line: `telemetry export on` / `off`, never the endpoint's headers) |

`TcmsTelemetry.For("Operator")` gives the `Tcms.Operator` source and meter. A verb is a short process: it must
flush the tracer and meter providers before it returns its exit code, or nothing reaches the collector.

## 7. The citation sweep, computed

`packages/client/src/test/citedFiles.test.ts` resolves a cited name when any path in the repository equals it or
ends with `/<name>`. Its corpora are in `packages/client/src/test/corpus.ts`. `tierClaims.test.ts` reads the same
corpora through `proseOf`, which handles `.ts|.tsx|.java` only (`corpus.ts:165`).

**What breaks, computed on 2026-12-16** (the test's own backtick pattern run over `packages/**/*.ts`,
`frontend/src/**/*.{ts,tsx}` and `docs/specs/*.yaml`, against a simulated tree with `backend/` deleted and
`backend-dotnet/` renamed):

| Name | Cited by |
|---|---|
| `DisplayKeys.java` | `packages/client/src/core/identifiers.ts` |
| `build.gradle.kts` | `packages/client/src/test/corpus.ts`, `frontend/src/app/noVelocity.test.ts` |
| `HealthTileOrderTest.java` | `frontend/src/features/dashboard/DashboardPage.tsx` |
| `application.yml` | `frontend/src/lib/attachments.ts` |

Not backticked but stale, by grep: `frontend/src/lib/reportDocument.ts:12` (`backend/…/reporting/ReportDocument.java`),
`frontend/src/features/runs/ExecutionPage.test.tsx:39` (`backend/src`).

**What also breaks:** the `backend/src` corpus (`.java`, three javadoc patterns) contributes no files after I1, and
the per-corpus guard fails. The .NET tree has three roots (`backend/src`, `backend/tests`, `backend/tools`), and
its comments cite Java files as the record of what they port (025 D10). By 033 there are hundreds of such
citations, and none of them resolves once `backend/` holds no Java. That number cannot be computed until the code
exists.

**The rule S1 builds (D6):** a `.java` name resolves when the frozen `docs/dotnet-port/java-inventory.tsv` has a
`file` equal to it or ending in `/<name>`. Everything else resolves against the tree, as today. A comment that
names a Java file **as the current authority** is repointed to the .NET file that ported it. The `dotnet_type`
column of `docs/dotnet-port/ledger.tsv` names that file. A comment that names a Java file as history stays as it
is. The check is the test itself, green, with each corpus non-vacuous.

## 8. The production cutover, step by step (H1)

The user's steps, in order. I3 writes the commands into `deploy/README.md` ("Cutting an instance over to the .NET
backend"), computed from `deploy/shanks/provision-host.sh` and `deploy/postgres/initdb/10-tcms-roles.sql`. This
section is the order, not the commands.

1. **Lab first, before any push.** On shanks: stop the stack. Drop and re-create the `tcms` database the way
   `provision-host.sh` creates it, so the roles and grants come back. Empty the three blob directories, keeping
   them owned by `10001`. Apply D9's renames and deletions to `/etc/tcms/tcms.env`.
2. **Push `master`.** `ci.yml` runs `backend`, `frontend`, `packages`; `lab` delivers. On the box, the `migrate`
   one shot exits `0` and `tcms-backend-1` reports `healthy`. `public` publishes the scrubbed copy. Then
   `gh workflow run tests.yml` and watch it: the first run of the .NET integration suite on the runner (025 I1:
   never run there).
3. **Re-provision the lab:** `provision-company` per client company (and `seed-demo-data` if the lab should show
   demo content). Sign in through the printed `/accept-invitation` link.
4. **Production:** steps 1 and 3 on the Hetzner box, with `gh workflow run deploy.yml -f version=<semver> -f
   target=production` between them. Nothing written by Java is read by .NET (025 D2).
5. **Record** in this plan's H1 row: the semver, the two dates, and anything that differed from `deploy/README.md`.
   DOC2 reads it.

## Decisions

**D1 — P1 is the last run of the Java, and it runs the whole set mid-plan.** Plan-format §5
forbids an intermediate task from running the unfiltered suite. This plan asks for a parity run of
everything: the .NET suite, every `BothBackends` test against Java, the frontend and packages suites, and a walk of
the app. It must run while the Java exists, and I1 deletes the Java. So P1 runs it, fixes what it finds by the §5
fix loop, and G1 runs the whole set again on the renamed tree.

**D2 — The contract tests live in a new `tests/Tcms.ContractTests`, written by `be-dotnet`.**

| Option | Verdict | Why |
|---|---|---|
| Add them to `Tcms.Server.UnitTests` beside `ContractRouteTableTests` | rejected | That project tests the host's own seams. 2,695 Java lines of contract rules would bury them, and a CI step for "the contract against the server" could not be filtered by project |
| `tests/Tcms.IntegrationTests`, `qa-api-dotnet` | rejected | Every rule is a property of `openapi.yaml`, the generated models or the endpoint table. None needs a database or HTTP, so Docker would gate a millisecond check (`ContractConventionTest`'s header) |
| A new Docker-free `tests/Tcms.ContractTests` referencing `Tcms.Server`, with `openapi.yaml` linked into its output; `ContractRouteTableTests` moves into it; `be-dotnet` writes it | **chosen** | One home for "the contract against itself and the server". It runs per push (D8). The rules read the server's own types and endpoint metadata, white-box like `Tcms.ArchitectureTests`, which is the `be-dotnet` lane (025 D10) |

The pairing rules (`everyNameMatchedRecordIsPairedOrExplained` and its three siblings) compared hand-written Java
records with schemas. In .NET the contract models are generated (025 D15), so pairing holds by construction for
those. The .NET intent is "every response a handler declares is a `Tcms.Http.Contract` type or a paired,
explained hand-written type". It is computed from the endpoint metadata. C1 records each rule's .NET reading as a
dated `D<n>`.

**D3 — Health serves `liveness` and `readiness` groups (§5), answering 025 D34.**

| Option | Verdict | Why |
|---|---|---|
| `/actuator/health` only, the image probes it | rejected | Every Java deployment probed `readiness` (`backend/Dockerfile:154`); keeping the paths keeps every runbook and probe valid |
| Liveness (no checks) and readiness (the database), as Spring defines them; `groups` in the root body | **chosen** | A deployment that restarts on liveness must not restart on a database outage. `HealthGroupTests` proves both backends answer alike |

**D4 — The image's `HEALTHCHECK` runs a `health` verb, not curl.**

| Option | Verdict | Why |
|---|---|---|
| Install curl or wget in `aspnet:10.0-noble` | rejected | An apt layer and a network tool in the runtime image, only for a probe |
| No `HEALTHCHECK`; compose orders on `migrate` | rejected | `deploy.yml` and `deploy.sh` wait on `tcms-backend-1`'s Docker health (`deploy.yml:723`, `:897`); without one, they time out |
| `CMD ["dotnet", "Tcms.Server.dll", "health"]`, exec form (§5) | **chosen** | No new package. The verb is unit-tested. Its cost is one short `dotnet` process every 30 seconds |

**D5 — `BothBackends` and `DotnetOnly` retire to plain tests once P1 has run.** There is no second target after
I1. Q2 deletes the Java branch (`TCMS_TEST_TARGET`, `ApiClient.ForJava`, `SessionTokenProvider`'s Java path,
`OperatorVerbRunner`'s Java branch, `ComposeEnvironment`'s Java parts). It removes both category attributes, and
renames the bases `BothBackendsTest` → `ApiTest` and `DotnetOnlyTest` → `InProcessTest`. This edits acceptance
tests other plans wrote. The read-only rule protects assertions, data and timeouts, and Q2 touches none of them:
the per-class pass counts before and after must be equal.

| Option | Verdict | Why |
|---|---|---|
| Keep the categories as labels ("HTTP" vs "in-process") | rejected | `BothBackends` would name a second backend that no longer exists, and every filter written with it would read as a parity claim |
| Remove the categories and the Java target, rename the two bases | **chosen** | The names say what the test is. `grep -rnE 'BothBackends\|DotnetOnly\|TCMS_TEST_TARGET\|ForJava' backend/tests` → empty is the check |

**D6 — The port tools retire; the four TSVs are kept frozen at `docs/dotnet-port/`.**

| Option | Verdict | Why |
|---|---|---|
| Keep `scripts/dotnet-port/` and `check.py` in CI | rejected | `inventory.py` reads `backend/src/main/java`, which no longer exists. `check.py` against a frozen inventory would fail every future rename of a ported type |
| Delete the tools and the TSVs | rejected | 025–033 cite the ledger in hundreds of places, and S1's citation rule (§7) needs the inventory |
| Delete `scripts/dotnet-port/` after P1's last `--strict` run; `git mv backend-dotnet/port docs/dotnet-port` before the rename | **chosen** | The record stays readable and out of the build tree. P1's final counts go into its `As built` |

**D7 — The .NET backend takes 8080; the `dotnet` profile and port 8082 go.** `BACKEND_PORT` keeps its default of
8080. Frontend's `VITE_API_PROXY_TARGET`, the CLI and the MCP container (`TCMS_URL: http://backend:8080`) need no
change. The one-shot is named `migrate`, and the volumes `pgdata`/`tcmsblobs`, so a developer's `docker compose down
-v` resets everything again (025 I1: the profile's volumes needed `--profile dotnet down -v`).

**D8 — CI: Docker-free tests per push, Testcontainers nightly, on the self-hosted runner.**

| Option | Verdict | Why |
|---|---|---|
| Every test per push in `ci.yml` | rejected | The integration suite boots Postgres per fixture. CLAUDE.md's trade is a fast push pipeline with the full backend suite nightly (`ci.yml` header), and nothing measured yet says the .NET suite is fast enough to change it |
| `ci.yml` `backend`: build, `dotnet format --verify-no-changes`, every `*.UnitTests`, `Tcms.ArchitectureTests`, `Tcms.ContractGen.Tests`, `Tcms.ContractTests`, one project per `dotnet test` (MSB1008), gating `lab` and `public`. `tests.yml` `backend`: the whole solution with Testcontainers, nightly and on `gh workflow run tests.yml`. The public overlay runs both on `ubuntu-latest` | **chosen** | The Java gated nothing per push but a compile. The .NET gates the delivery on real tests, Docker-free. Testcontainers on the runner uses the runner user's Docker socket, as `tests.yml`'s `backend-dotnet` job already does (025 I1, unverified on the runner until H1 step 2) |

P1 records the integration suite's wall time. A later plan can move it per push on that number.

**D9 — The box's env file keeps every name that still means the same thing; compose maps names to .NET keys.**

| Option | Verdict | Why |
|---|---|---|
| Rename every variable to its .NET key (`ConnectionStrings__App`, `Tcms__Auth__Jwt__Secret`) | rejected | It puts a connection string, with a password, in the env file as one value, and it turns a wipe into a rewrite of every secret line |
| Keep `DB_USER`, `DB_PASSWORD`, `DB_MIGRATION_USER`, `DB_MIGRATION_PASSWORD`, `TCMS_JWT_SECRET`, `TCMS_IDENTITY_SECRET_KEY`, `TCMS_INTEGRATION_SECRET_KEY`, `TCMS_BASE_URL`, `TCMS_API_BASE_URL`, `TCMS_MAIL_FROM`, `TCMS_SOCIAL_*`, `TCMS_VERSION`, `TCMS_MEM_LIMIT`, `TCMS_CPUS`, `TCMS_PIDS_LIMIT`. Rename `SPRING_MAIL_HOST\|PORT\|USERNAME\|PASSWORD` → `SMTP_HOST\|PORT\|USERNAME\|PASSWORD` (the local compose already says `SMTP_*`). Delete `SPRING_PROFILES_ACTIVE` and `TCMS_JAVA_OPTS`. `compose.prod.yaml` builds each .NET key from them | **chosen** | The secrets on the box do not change. Only names that say "Spring" or "Java" go. `deploy.yml`'s `docker compose config` step catches a missing variable before anything restarts |

The exact .NET keys come from the code, never from this table. I3 computes them: every options class bound with
`ValidateOnStart` and every `ConnectionStrings:*` key under `backend/src`.

**D10 — Production telemetry is environment-only and off by default (§6).** No collector joins
`compose.prod.yaml` in this plan. The SDK reads the standard `OTEL_*` variables itself, so the backend needs only
"empty is unset" and `Tcms:Environment` (O1). Where it exports to is open question 1.

**D11 — The clean wipe is the user's (025 D2), and the lab is wiped before the push.** No task touches a deployed
instance, runs `ssh`, or pushes. The lab deploys on every push of `master`. Pushing I1's commits over a
Java-migrated database would run DbUp's `V1` against existing tables, `migrate` would exit `1`, and the backend
would never start.

**D12 — Plan 024 resumes when G1 is green (025 D4, user 2026-12-16).** 024's pause note says "Do not start F1
before 025's cutover task lands", and that its §1, §3, §5 are re-based on the .NET tree first. R1 does the
re-base (any time; it edits only 024's file), and DOC1 replaces 024's pause line once G1 is green. Production
running .NET is not a condition of the pause, so DOC1 does not wait for H1.

**D13 — Hand-offs that 033 deliberately does not build.** They are listed in the delivery note's follow-ups:

- 031 D3: "If 033 needs every table mapped, it records that against this decision." 033 does not. `SchemaModelTests`
  checks mapped tables only, and the statement-written read models are the Java's design.
- 029 D3 and 030 D5: closing the check-to-connect gap, or merging the two URL guards, is "a change for after
  cutover".
- 031 D4: PDF reports are "a product decision for after cutover".

**D14 — The seeder and the gherkin verb live in `Tcms.Server` (§3).** The Java put them in the root package
because they wire nine modules together. `Tcms.Server` is .NET's composition root, the one project allowed to
reference every module (`ModuleRules.CompositionRoot`). Where a module service the seeder needs is `internal`, B2
or B3 makes the service's interface public in its module and records it as a dated `D<n>`. They never use
`InternalsVisibleTo Tcms.Server`.

**D15 — The `501` stub machinery stays after the count reaches 0.** `ContractStubEndpoints` maps nothing once
every operation is ported. It is still how a contract-first change answers `501 not-implemented` before its
endpoint lands (plan-format §4). P1 asserts the count is 0 from the test's output. No permanent test pins 0.

**D16 — `packages` is red on `citedFiles.test.ts` from I1 until S1.** The corpus can only point at `.cs` once
`backend/` holds C#, and the rename has to land before that. The alternative, a corpus that accepts both trees,
would be code written for one session's gap. S1 runs directly after I1, and nothing is pushed in between (D11).

**D17 — The seed acceptance tests assert the Java's literals and are proven by the Java's own verb.** The counts
come from `DemoSeedPlan.java` and `DemoContent.java` as literals in the test: companies, people per company,
projects, suites and cases per project, runs and results, doc pages, test plans. The Java run in a fresh compose
project confirms them. They are never computed from the C# port.

**D18 — Q1's health tests are red on `404` on .NET, not on `501`.** The stub table covers `/api/v1` only, so an
unported path outside it answers the container's `404`. That `404` is the recorded red reason for
`HealthGroupTests`, and nothing else is.

**D19 (2026-12-16) — R1 was done early, in 024's branch, and went further than R1's block says.** Plan reading
(R1): re-base only 024's §1, §3, §5 and Status, after I1, with the gate's grep printing nothing in them. Built
(user, in session): the re-base was made on 2026-12-16 in 024's plan-queue branch and merged at `1f124cfa`,
before any task of this plan ran. Three differences:
- **More than §1, §3, §5.** 024 gained D25 (every feature is planned and built on .NET), D26 (F1's and F2's
  plans are 034 and 035, re-based on .NET the same day) and D27 (the gateway is `tooling-engineer`'s), and each
  remaining feature's brief and prompt says its plan is written for .NET. The user asked for this.
- **The grep still prints lines.** 024 §1's `Today` column keeps its Java `file:line` evidence, under a note that
  the port keeps each class's name; §3 keeps superseded choices struck through (`~~Java 21, Gradle~~`). Both are
  deliberate: the evidence was read in the Java, and CLAUDE.md asks for a superseded decision to stay visible.
- **The tree was named before it existed.** 024 writes `backend/…` for the .NET tree and says so; no feature is
  built before I1. `Tcms.Tracker`'s sub-folders are the Java package names until 030 has built them.

DOC1 still lifts the pause (D12): 024's Status now reads "Building is paused until plan 033's G1 is green".

**D20 (2026-12-19) — The shipped Java `seed-demo-data` exits 1 on a fresh database, so `SeedDemoDataTests` is red
on it (Q1).** Two Java defects, neither covered by a Java test:
- `tracker/IssueService.validateAndCreate` saves the issue, then calls `setAgentEligible`. The dirty entity flushes
  an `UPDATE` with `rank = NULL` over the trigger's value. Over the API: `POST /api/v1/issues` answers `201` with
  `agentEligible:false` and **`500`** with `true`. The seeder's first board card dies on it.
- `DemoWorkspaceSeeder.ensureClients` creates all three clients for every project. `ClientService.create` throws on
  `uq_client_name` (032 D16(2)), so the run dies at the second project.

A repeat does not repair it: three runs exit `1`, the fourth exits `0` over an instance with no clients, rate cards,
budgets, expenses, invoices, issues, profiles, allocations, absences, time entries, artifacts, report jobs, channels
or API tokens. Reading 1 (the task): every `BothBackends` test passes against Java. Reading 2, **chosen**: the tests
assert the seed the Java describes, `backend/` is not edited, and nothing is relaxed. The literals are proven on a
throwaway copy of `backend/` with two changes, kept out of the repository: set `agentEligible` on the entity before
`issues.save`, and skip a client whose name `clients.list` already returns. .NET's tracker sets the flag at
construction and does not have the first defect.

**D21 (2026-12-19) — What the Java does that the task did not say (Q1).**
- `--force` exits **3**, not 0: results on a closed run, a replayed ingestion, document page and artifact, and
  duplicate token names are refusals. The test asserts 3, `condition` 3→6 and `run_schedule` 1→2.
- "A second run adds no row" leaves out `notification_delivery` (the server delivers on its own schedule) and
  `instance_audit_event` (provisioning records every call).
- The literals come from `DemoSeedPlan`, `DemoContent` **and** the seeder classes; D17 names only the first two.

**D22 (2026-12-19) — `HealthGroupTests` has a second .NET red reason, and Q1's `.Ops.` filter is not green (Q1).**
D18 says `404` "and nothing else is". `Should_NameBothGroups…` reads `/actuator/health`, which exists, and is red on
an empty `groups`. The class lives in `Ops/`, so the gate's `.Ops.|.Provisioning.` run, written as "unchanged:
green", is red on its five cases until B4, and on 026 D47's `ExportTablesTests`.

**D23 (2026-12-19) — Test shape (Q1).**
- "The five nested groups" are four groups and one private record (`Version`). They are one flat class.
- `MigrateGherkinSourceVerbTests` also runs the verb for real (exit 3, steps written), beyond the dry run.
- `SeedDemoDataTests`' setup stops only on `Unknown verb`; exit 0 is its own test. A run that fails part-way then
  leaves B2's company and people tests able to pass.
- `OperatorVerbRunner` now passes `ConnectionStrings:App` and the three secrets to `seed-demo-data` and
  `migrate-gherkin-source` only, as the `backend-dotnet` compose service does. 026 Q7's runner passed the owner
  connection alone, under which neither verb could use a module service.

**D24 (2026-12-19) — What B1 widened, and how the verb connects (B1).**
- D14 names B2 and B3 for making an `internal` service public; B1 needed it too. `IGherkinBackfill` and
  `GherkinBackfillReport` are public in `Tcms.Repository`; `OperatorOptions` and `OperatorUsageException` are public in
  `Tcms.Provisioning`, so the host's verbs read arguments as 026's do.
- The verb runs on `ConnectionStrings:App` and needs no owner string. 026's verbs run on the owner's; this one writes
  case content, which the Java wrote as `tcms_app`, and the compose service gives its verbs that string.
- The Java registers the verb in `OperatorCommands`; .NET registers it in `Program.cs` alone, because
  `OperatorCommands.All` is the list `Tcms.Provisioning`'s runner answers and that module may not reference
  `repository`. The ported registration test goes through the entry point.

**D25 (2026-12-19) — The seams B2 opened (B2, under D14).**
- Public interfaces, each holding only the methods the seeder calls, in the owning module: `Identity`
  (`IMembershipInviteService`, `IRoleGrantService`, `ITeamWriteService`, `IApiTokenService`), `Project`
  (`IProjectWriteService`), `Crm` (`IClientService`, `IProjectClientService`), `Staffing` (`IProfileService`,
  `IAbsenceService`, `IAllocationService`), `Time` (`ITimeEntryService`, `ITimesheetService`), `Billing`
  (`IRateCardService`, `IBudgetService`, `IExpenseService`, `IInvoiceService`), `Documentation`
  (`IDocPageWriteService`, `IArtifactWriteService`), `Integration` (`INotificationChannelService`), `Tracker`
  (`IIssueWriteService`). Their request bodies and outcome types are public with them.
- D14 says a public interface. Two seams needed more. `Provisioning` gained `ICompanyProvisioning`, a facade that
  looks the slug up and runs the service in the company's scope, which `ProvisionCompanyCommand` now calls too.
  `IInvitationService` gained `ReissueAsync`, the Java's reissue, which `IssueInvitationService` now calls instead of
  its own delete and issue. Reading 1, copy both into the host: rejected, two copies of an invitation rule.

**D26 (2026-12-19) — `seed-demo-data` runs on `ConnectionStrings:App` alone, provisioning included (B2).** B2 says
"the way 026 B9's `provision-company` runs (owner where the Java used the owner)". Reading 1, provisioning on
`ConnectionStrings:Owner` as 026 D48 has `provision-company`: rejected. The Java seed used no owner connection, the
compose `backend-dotnet` service holds only the app's string, and §4, P1, I1 and G1 all run the verb in that service
expecting `0`. Reading 2, **chosen**: the app's string, as D24 did for B1. A plain
`docker compose --profile dotnet run --rm backend-dotnet seed-demo-data` reaches the `B3` stop from the built image.

**D27 (2026-12-19) — What the .NET seed does that the Java's did not have to (B2).**
- Until B3, `DemoCompanySeeder` carries on past the `NotImplementedException` of `PendingDemoProjectSeeder`, finishes
  both companies and the archive, and the run then fails with it (exit `1`). Stopping at the first project left
  `vertex` unseeded. B3 removes the deferral.
- The company's scope forgets its tracked rows before each project's content. The Java ran each service call in its own
  persistence context; `PutSkillsAsync`, called for the same person by a second project, threw on the rows the first
  left tracked. Over HTTP a request never does that, so the service is unchanged.
- Grants name the built-in roles by `Role.*Id` rather than looking a name up.

**D28 (2026-12-19) — The demo projects keep default settings, as the Java's code leaves them (B3).**
`DemoProjectSeeder.applySettings` (`DemoProjectSeeder.java:157-169`) sends `editAfterApproval`
`"REQUIRES_REREVIEW"` or `"ALLOWED"`. Only `RETAIN` and `RE_REVIEW` are accepted
(`ProjectSettingsService.java:215-219,311`; `SettingsEdit.ParseMode`), so the whole write is refused and the Java
ignores the answer. No demo project has review on: the two cases left `IN_REVIEW` open no review, so there is no
assignment, comment or endorsement, and the `"ENDORSED"` verdict the Java would record is not one either backend
accepts. Seen on .NET; read, not run, on Java. Reading 1, send a valid mode in .NET: rejected here. With review on
and one peer review required, the lead's approvals would be refused and the run gate would hold, which moves counts
Q1 asserts (reasoned, not run). Reading 2, **chosen**: port it as it is, and log
`Demo seed: Settings of project '<key>' was refused: Invalid` at warning. It is not counted as a refusal, so the
exit code stays `0`.

**D29 (2026-12-19) — The seams B3 opened (B3, under D14 and D25).**
- Public interfaces holding only the methods the seeder calls: `Project` (`IProjectSettingsService`,
  `IClassificationValueWriteService`, `IReviewWriteService`), `Repository` (`IConditionService`,
  `ISuiteWriteService`, `ISuiteStatusService`, `ICaseCreateService`, `ICaseStatusService`, `IAiProposalService`),
  `Execution` (`IConfigurationService`, `IPlanCreateService`, `IPlanStatusService`, `IRunCreateService`,
  `IRunService`, `IRunStatusService`, `IRunScheduleService`, `IExecutionService`, `IEvidenceService`,
  `IDefectLinkService`, `IIngestionService`). Their request bodies and outcome types are public with them.
- `IRunCreateService.CreateAsync` has no `clonedFrom`; `RunCreateService` implements it explicitly.
- No `Documentation` seam was added: B2's cover it.

**D30 (2026-12-19) — How the .NET content seed differs from the Java's (B3).**
- The tracker is cleared (`IDemoStore.Forget`) between service calls, not only per project (D27).
- No hosted worker runs, so the seeder refreshes the rollups, execution facts and case health itself, as the Java
  seeder did, and leaves the outbox rows for the running server.
- `element` on `tcms.operator.seed.refusals` is one of `DemoElement`'s values: `project`, `doc_page`, `artifact`,
  `notification_channel`, `api_token`, `plan`, `run`, `result`, `ingestion`.

**D31 (2026-12-19) — The start-up line has a third form, for an endpoint that is not an `http` or `https` URL (O1).**
§6 and O1 name two lines, `telemetry export on (<scheme>://<host>:<port>)` and `telemetry export off`. A value such as
`collector:4317` is not blank, so the OTLP exporter is registered, yet it has no scheme, host and port to print, and
echoing it could print a credential. The host writes, at `Warning`, `telemetry export on
(OTEL_EXPORTER_OTLP_ENDPOINT is not an http or https URL)`. The other reading, to treat it as `off` or to refuse the
start, would change what is exported or whether an instance starts. Where the SDK sends for such a value was not
checked.

**D32 (2026-12-19) — The pairing rules read compiled code, not endpoint metadata (C1).** D2 and C1 say the rules are
computed from the endpoint metadata (`IProducesResponseTypeMetadata`, `TypedResults`). No handler declares a response:
all answer `Task<IResult>` through `Results.*`. Reading 1, add `.Produces<T>()` to 310 operations: rejected, a
declaration nothing checks against what the handler returns. Reading 2, **chosen**: the endpoint table gives each
operation its handler, and the handler's IL gives the `T` of every generic `Results` call and of every body read
(`PatchBody.As<T>`, `JsonSerializer.Deserialize<T>`); a bound request body still comes from the metadata
(`IAcceptsMetadata`). The walk follows the handler's own class and every method answering an `IResult`, and a test
fails if a call writing or reading a body, anywhere in `src/`, was not reached. A helper shared by several operations
credits each with all its types, so responses are asked both ways: each type written matches a body of an operation
writing it, and each 2xx body with members is matched by a type its operation writes. Requests are exact.

**D33 (2026-12-19) — `everyNameMatchedRecordIsPairedOrExplained` in .NET (C1).** Nothing is matched by name: the
population is what handlers actually write. Every type with members that a handler writes is a generated model or one
of the listed hand-written types, and every listed one is still written. A hand-written request body needs no row: it
is paired with its operation's body.

**D34 (2026-12-19) — `everyObjectSchemaIsPairedOrExempt` in .NET (C1).** Every component object schema has a type of
the same name in `Tcms.Http.Contract`. No exemption.

**D35 (2026-12-19) — `pairedSchemasAndRecordsNameTheSameMembers` in .NET (C1).** Each model against its schema, and
each body a handler reads or writes against the operation's, member for member both ways, by the names
`TcmsJson.Options` puts on the wire, all the way down. Stricter than the Java: a shape the contract declares and a
type carries as `JsonNode`, `object` or a map is a divergence.

**D36 (2026-12-19) — `inlineShapesAndTheirRecordsNameTheSameMembers` and `everyInlineShapeIsPairedOrExempt` in .NET
(C1).** Every inline object shape in the contract is one the D35 walk compared members at, or one of the four multipart
forms.

**D37 (2026-12-19) — Fourteen member divergences are recorded, none fixed (C1).** Each is what the Java does:
`AiProposal.testCase` and `CaseDraft.content` are served as stored; `PUT …/workflow` declares `ProjectWorkflow` as its
body, and both backends take the project from the path and a status's position from the list order; the plan document's
two 409s add `pageId` or `planId` to `Problem` (029 D16), and, as records of their own, lack its four optional members,
which `Problem` leaves off the wire when null. Seen and outside these rules: `TrackerIssueCreated.bindingId` is
required and not nullable in the contract, and a replay whose binding is gone sends null on both backends. No change to
`openapi.yaml` (025 D4).

**D38 (2026-12-19) — "Both envelopes" in .NET is one rule over every refusal path (C2).**
`bothEnvelopesWriteProblemJson` and `bothEnvelopesSerializeTheSameKeys` compared Spring's record and `ProblemDetail`
writers. .NET has one writer, so the port drives every public `ProblemResults` factory, the container's body, an unknown
path, a wrong method, a wrong content type, an unreadable body and an unhandled exception over a `TestServer`: each
answers `application/problem+json` with `type`, `title`, `status`, `detail` and only the optional members that refusal
is about. So a test can compose the same pipeline, the exception handler and status pages moved out of `TcmsApp` into
`TcmsRefusals`, which `TcmsApp` calls.

**D39 (2026-12-19) — Binding is read from metadata and from code; requiredness is asked (C2).** C2 offered
`IParameterBindingMetadata` or the `MethodInfo` parameters. Neither sees the four forms or `Request.Query["key"]`,
which handlers read by hand. **Chosen:** the pinned framework's `IParameterBindingMetadata` for bound parameters, plus
the literal keys each handler's IL hands to the query, form and files. A form part's `required` has no declaration to
read, so the handler is invoked with a form and no service: without a required part it refuses, naming it; otherwise
it reaches the service. The Java skipped multipart operations in the undeclared-query rule; here they are included.

**D40 (2026-12-19) — Enum owners in .NET (C2).** Every named enum is served by its generated model, so the Java's
`NO_SERVER_ENUM` list has no successor and its owner map is the 17 places the server spells a set again.
`IngestionStatuses` holds only the two states this server writes (the Java enum declares all four), so it is compared
one way: a value the contract lacks fails, a contract value it lacks does not.

**D41 (2026-12-19) — The source rules read .NET spellings (C2).** Bodied statuses can only be written through
`ProblemResults` and `ContainerProblems`: the other framework spellings are banned, and the five files that name an
error status by hand are listed with why. The Java's three bodiless-403 files and four blocker-keyed `errors` files are
two and three here, because the artifact file upload answers through `ArtifactEndpoints`' mapping.

**D42 (2026-12-19) — How W1 compared, and what it could not decide (W1).**
- The Java. Reading 1, the shipped Java alone, as W1's prompt says: clients, billing, staffing, time, board,
  artifacts, report jobs, channels and tokens stay empty, so those screens compare against nothing. Reading 2,
  **chosen**: the shipped Java (admin walk) **and** a throwaway copy of `backend/` outside the repo with D20's two
  fixes on port 8084, used for every full comparison. `backend/` is unchanged and open question 2 stays open.
- The method. The task says network panel and screenshot. **Chosen:** a scripted Playwright walk of every route plus
  a differential HTTP client for the calls behind it. A difference no screen shows has responses and no screenshot.
- W1-02 is not P1's to fix alone: D24 keeps the owner string off the serving container, the Java runs every verb
  there, and the fix may be in `compose.yaml`, which P1 does not edit. Open question 4; I1 builds the answer.

**D43 (2026-12-19) — What P1 fixed of W1's findings, and what it kept (P1).**
- Fixed in `backend-dotnet/`: W1-01 (`Tcms.Storage/DownloadHeaders`; `Tcms.Documentation/Downloads` and
  `Tcms.Execution/Attachments/EvidenceEndpoints` keep their own, already safe, copies), W1-03
  (`Tcms.Server/TcmsResponseHeaders`, the six headers Java sends; no HSTS, which Java adds only to a request it sees as
  secure and the lab's Caddy adds itself), W1-05 (`/auth/login`), W1-06's first row (the sentence, also on automation
  mappings, which shared Java's), W1-07 (`Tcms.Storage/UploadFormFeature`, all four upload endpoints), and W1-09's
  `Server` header.
- W1-05, the rest. LDAP sign-in and SSO discovery declare 400 in `openapi.yaml`: .NET answers it, Java 401 (its error
  dispatch). Java was the defect; unchanged.
- W1-04. Reading 1, Java's 400 and its "wrong address" screen: rejected, these operations declare 404. Reading 2,
  **chosen**: .NET kept; no test and no SPA copy asks for the change.
- W1-06 rows 2–4 (bad enum or missing file, unknown ingestion `format`, non-numeric `If-Match`). Reading 1, answer
  "The request could not be read" as Java does, which the SPA renders as a wrong address: not taken, it drops the field
  name, and C2's `Should_RefuseTheForm_When_ExactlyARequiredPartIsMissing` requires a missing part to be named.
  Reading 2, **chosen**: kept. **This differs from the task's "fix W1-06"; say so if the Java wording is wanted.**
- W1-08 (Java orders ties at random), W1-09's JSON charset, `WWW-Authenticate` text, whole decimals and `Allow` order,
  and W1-10 (`lockVersion` is opaque): kept.
- W1-11 to W1-16: Java was the defect. .NET kept.
- W1-02: not P1's. The compose side is I1's (open question 4); I1's prompt carries it.
- S1 to S6, shared with Java, none fixed: S1 parallel creates of one name answer 500; S2 a taken identity-provider key
  answers 500; S3 the toast count climbs under `tcmsFaults.status(503, 30)`; S4 a sign-in lockout reads "Check your
  connection"; S5 a Slack channel accepts `http://127.0.0.1` as its webhook; S6 releases ignore `Idempotency-Key`.

**D44 (2026-12-19) — The client's address behind the production proxy (P1; W1 had no proxy and could not see it).**
Java's `prod` profile sets `server.forward-headers-strategy: framework`; .NET's `ClientAddress` reads
`Connection.RemoteIpAddress`. Behind Caddy that is a private hop for every caller, so `client_ip` logs `unknown` and
the per-address limits stand aside. Reading 1, call `UseForwardedHeaders` in code: rejected, the local stack has no
proxy and would trust a header any caller can send. Reading 2, **chosen**: production sets
`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, the framework's own switch, which takes the last `X-Forwarded-For` entry,
the one Caddy appends. Checked on the image: without it `client_ip=unknown`, with it `client_ip=203.0.113.9`. I3 sets
it; no code changed.

**D45 (2026-12-19) — The one Java rule `check.py --strict` still held open (P1).**
`ConfigConventionTest.StorageRoot` was `pending` (026 B3 left it). Ported as
`Tcms.Server.UnitTests/StorageRootConventionTests`: each default blob root is created by the Dockerfile, sits under the
local stack's volume and is bind-mounted in `deploy/compose.prod.yaml`. Java asked for a variable per root; .NET's
defaults are the paths, so the rule asks for the path. The production case reads `deploy/`, which the public copy does
not have, so I2 ignores it there.

**D46 (2026-12-19) — `grep 'Category("Awaits-'` prints two lines, both comments (P1).**
`Repository/AiProposalEndpointTests.cs:16` and `Identity/ProjectMemberEndpointTests.cs:18` still describe a category
in their class docs. No attribute carries one. Reading 1, edit them: not taken, the files are Q tests. Reading 2,
**chosen**: left; Q2 rewrites those class headers anyway.

**D47 (2026-12-19) — "Every .NET test passes" is met but for one assertion nobody can satisfy (P1).**
`Provisioning/ExportTablesTests.Should_WalkOrExcludeEveryTableAndNeverBoth_When_ACompanyIsExported` is still red, as
026 D47 and 029 D38 record: its `Is.SubsetOf` compares as a multiset, and the manifest repeats reasons. Reading 1, add
`.Distinct()` now: not taken, a Q test is read-only and the question is the user's. Reading 2, **chosen**: unchanged
and red; G1 asks. The nightly `tests.yml` fails on it until it is answered.

**D48 (2026-12-19) — One code hunk in a `Q` test, and a `Target` type that stays (Q2).** The task allows an
attribute, a base name or a using in a test file, beside D46's header comments.

- `Execution/RunScheduleFiringTests.cs`, the `Firing` setup, lost `if (!Suite.Target.IsDotnet) Assert.Ignore("DotnetOnly:
  …")`. Reading 1, keep it: the grep fails on its message, and `IsDotnet` outlives the second target. Reading 2,
  **chosen**: removed. It never fired on .NET, and no assertion, data or timeout moved.
- `Harness/Target.cs`. Reading 1, delete the type: five `Q` test files pass `Suite.Target` to a double, a session
  provider or a setting name, one inside an assertion (`ImportSourceProjectsEndpointTests.cs:105`). Reading 2,
  **chosen**: kept, holding only the loopback address of the in-process host.

**D49 (2026-12-19) — Open question 4 answered (a): the owner verbs run on an `operator` service (I1).** The question
was unanswered when I1 ran, and I1's prompt says to take (a). Reading (b), `-e ConnectionStrings__Owner=…` on `run`:
rejected, it puts the owner's password on a command line. Reading (c), give `backend` the owner string: rejected, it
reverses D24. Reading (a), **chosen**: `operator`, under `profiles: [operator]`, holding the owner connection, the
invitation and mail settings and the blob volume. `docker compose run --rm operator <verb>` for `provision-company`,
`issue-invitation`, `grant-instance-admin` and `export-company`; every other verb stays on `backend`. **For I3, DOC1,
DOC2 and H1:** `deploy/` calls these verbs on `backend` (`compose.prod.yaml:81`,
`deploy/shanks/provision-host.sh:514,616`), which fails on .NET; the production compose needs the same service.

**D50 (2026-12-19) — One Java test fixture moved into the .NET tree (I1).** §4 and I1 delete `backend/` whole, but
`Tcms.Execution.UnitTests` linked `backend/src/test/resources/gherkin/import/report.json`, which
`AutomationKeysTests` reads. Reading 1, delete as written: rejected, the project loses its input. Reading 2,
**chosen**: `git mv` to `backend/tests/Tcms.Execution.UnitTests/Ingestion/report.json`, content unchanged.

**D51 (2026-12-19) — Two path literals in a `Q` test (I1).** `Tracker/IssueFactProjectionTests.cs:44,51` names
`backend-dotnet/src`, the folder I1 renames. Reading 1, leave the test as it is: not taken, I1's deliverable requires
the grep for `backend-dotnet` to print nothing under `backend/`, and the test would depend on the csproj keeping the
old name for its copied sources. Reading 2, **chosen**: both literals and the csproj `Link` now say `backend/src`. No
assertion's meaning, data or timeout moved; the class passes.

**D52 (2026-12-19) — .NET cannot use an authenticated SMTP relay, and D9 assumes it can (I1).** 026 D37 left
STARTTLS, AUTH and the timeouts to "the cutover plan"; no task here builds them. `Tcms:Mail` binds `Host` and `Port`
only, and `SmtpInvitationMailer` and `EmailNotificationAdapter` never authenticate. `deploy/compose.prod.yaml:87-99`
runs Java with AUTH and required STARTTLS on 587, so D9's `SMTP_USERNAME`/`SMTP_PASSWORD` have no .NET key, and after
H1 production could send no invitation or email notification. Reading 1, build it in I1: rejected, product code and
its tests are a `be` task. Reading 2, **chosen**: recorded, not built. Open question 5.

**D53 (2026-12-19) — The citation rule needed more than §7's `.java` lookup, and it no longer measures S2 (S1).**
§7 resolves `.java` names against the inventory and everything else against the tree. Three things did not fit.
(1) The .NET comments name Java test classes without an extension (`<c>CaseSearchTest</c>`). Reading 1, retire the
javadoc test-class pattern with the other two: rejected, a renamed `*Tests` class would then go unreported. Reading 2,
**chosen**: `<c>XTest</c>` and `<c>XTests</c>` resolve to `X.cs`, or to `X.java` in the inventory. (2) Comments cite
Java packages as directories. **Chosen**: the inventory's source directories resolve too. (3) `application.yml`,
`build.gradle.kts` and `package-info.java` are history but not inventory rows. Reading 1, strike them in each
comment: not taken, the sentences are still right. Reading 2, **chosen**: excused entries. The cost: `frontend/src`'s
two old citations are excused with them, and `HealthTileOrderTest.java` resolves through the inventory, so S1's checks
pass before S2 and do not measure it. S2's prompt now carries a `grep` for that.

**D54 (2026-12-19) — `tierClaims.test.ts`'s sentence floor is 10 for `backend/tools` (S1).** Its guard wants more
than 100 sentences from each corpus, and `backend/tools` holds 15. Reading 1, one corpus for the three .NET roots
under one floor: rejected, S1's deliverable wants each root guarded. Reading 2, **chosen**: 10 for that root, 100
unchanged for the others.

**D55 (2026-12-19) — Two production settings beyond D9's mapping (I3).** (1) `Tcms:Auth:Oidc:ApiBaseUrl` is
`${TCMS_API_BASE_URL:-${TCMS_BASE_URL}}`. D9 keeps the name, but the old production compose never passed it, so
Java used its `http://localhost:8080` default and an OIDC or social callback pointed there. Reading 1, keep that:
rejected, it is wrong on every deployed box. Reading 2, **chosen**: the SPA's origin, which is the API's behind
Caddy. (2) The app connection string carries `Maximum Pool Size=20`, the Java's Hikari size. Reading 1, the Npgsql
default of 100: rejected, it is every connection a default Postgres has. Reading 2, **chosen**: 20. The integration
suite runs with the default, so no test has run the server at 20.

**D56 (2026-12-19) — `migrate`'s logs are printed when `up -d` fails too, and a failed `migrate` is an outage (I3).**
I3 asks for the logs when the health wait fails. A failed `migrate` never reaches that wait: `up -d` exits 1 and
`set -e` ends the script. Reading 1, the health wait only: rejected, the case the logs are for would print nothing.
Reading 2, **chosen**: both paths print `logs migrate backend`, in `deploy.yml`'s two jobs and in `deploy.sh`.
Seen in the rehearsal: on a version change compose had already replaced the old `backend` container when `migrate`
failed, and the new one stayed `created`, so nothing served. §8 and D11 hold: wipe the lab before the push.

**D57 (2026-12-19) — Two of S2's sentences could not be repointed, because they are no longer true (S2).** S2 asks
for the .NET file in place of the Java one. (1) `DashboardPage.tsx` said `HealthTileOrderTest.java` cites that file;
the port, `HealthTileOrderTests.cs`, does not. Reading 1, swap the name: rejected, it would state a citation that
does not exist. Reading 2, **chosen**: strike the clause through and name the port as not citing it. (2)
`attachments.ts` said only the artifact register refuses an empty file and that the case and page endpoints store
it; all four .NET upload endpoints answer `400`. Reading 1, keep it and rename the Java class: rejected. Reading 2,
**chosen**: struck through with the .NET behaviour. No behaviour changed in either.

**D58 (2026-12-19) — `publish.sh` builds local `master`, which on a plan branch is not the committed tree (I2).**
The task's gate says "over the committed tree", but the script clones `--branch master`, and `master` has no 033
commit until the plan merges. Reading 1, run it in the worktree: rejected, it publishes the Java tree and the new
`public.patch` cannot apply to it. Reading 2, **chosen**: clone the branch into scratch, commit the task's files
there, point that clone's `master` at them and run its `publish.sh`. The repository's own refs and tree are untouched.
`publish.sh` is unchanged: in CI it runs on `master`.

**D59 (2026-12-19) — The port logged URLs that are credentials; G1 fixed it, outside "run the checks" (G1).** The
running image wrote `Request starting … GET /api/v1/auth/invitations/<token>` and `…/social/callback?code=…&state=…` at
`Information`: the .NET tree had no logging configuration, so ASP.NET Core's request lines were on. The server span's
`url.path` carried the token too. The abuse log already templates it (`PublicRoute`), and the Java wrote no request
line. Reading 1, record it for a later task: rejected, H1 would ship it, and with OTLP on, the token reaches the log
store. Reading 2, **chosen**: fixed. `TcmsApp` holds `Microsoft.AspNetCore` at `Warning` (in code, so it does not
depend on an `appsettings.json` being found), and `PublicRouteLimitMiddleware` sets the span's `url.path` to the
templated route. Query values in spans were already redacted by the instrumentation. The cost: no per-request log line;
requests are in the traces and metrics. A narrower category in configuration
(`Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics=Information`) turns the lines on again, token included.
No box has run the .NET backend, so nothing leaked from a deployment.

**D60 (2026-12-19) — D47 was to be settled with the user in G1, and was not (G1).** G1 ran in the queue with no way to
ask. The test is unedited and red. The fix on offer is still 026 D47's: `.Distinct()` on the reasons in the last
assertion of `ExportTablesTests.Should_WalkOrExcludeEveryTableAndNeverBoth_When_ACompanyIsExported`. Until then
`tests.yml` and the public copy's `backend` job are red.

## Open questions

| # | Question | Options | Blocks | Owner |
|---|---|---|---|---|
| 5 | Who adds SMTP AUTH and required STARTTLS to .NET (D52)? | (a) a new `be-dotnet` task before G1; (b) cut over without authenticated mail and deliver invitations by the printed link | H1 step 4 (production mail), I3's `SMTP_*` lines | Aleksandar |
| 4 | ~~How do the four owner verbs run in compose (W1-02)?~~ → answered (a) by I1, D49 | (a) a one-shot service under a profile that holds the owner string; (b) document `-e ConnectionStrings__Owner=…` on `run`; (c) give `backend` the owner string (reverses D24) | I1's compose, H1 step 3, DOC2 | Aleksandar |
| 3 | Should the demo projects have review on (D28)? | (a) leave it: the fixture stays as the Java's code leaves it; (b) fix after the cutover: send `RE_REVIEW`/`RETAIN` and change the seed so approvals pass the peer-review rule, which changes what Q1's cases count | nothing in this plan | Aleksandar |
| 2 | May the two Java seed defects (D20) be fixed in `backend/` before W1? | (a) yes: two small changes in a tree I1 deletes, and the lab's Java stops answering `500`; (b) no: W1 compares the workspace screens against an unseeded Java, and P1 records `SeedDemoDataTests` red on Java with Q1's patched-copy run as its proof | W1's comparison, P1's "every `BothBackends` test passes against Java" | Aleksandar |
| 1 | Where does production telemetry go? | (a) nowhere for now: export off (D10's default); (b) the `grafana/otel-lgtm` image of 026 O1 on shanks, under a compose profile; (c) a hosted OTLP endpoint with a header credential | nothing in this plan. Only H1's optional `OTEL_*` lines in `/etc/tcms/tcms.env` | Aleksandar |

## 9. Tasks

### Q1 — The root verbs and the health groups, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `backend-dotnet/tests/Tcms.IntegrationTests/Operator/`, `MigrateGherkinSourceTests` ports
`MigrateGherkinSourceTest`'s intent (its five nested groups, `DotnetOnly`). `MigrateGherkinSourceVerbTests`,
`SeedDemoDataTests` (D17) and, in `Ops/`, `HealthGroupTests` (D3) are `BothBackends`. `Harness/OperatorVerbRunner`
gains a Java branch (`docker compose run --rm backend <verb> <args>`). Every `BothBackends` test passes against
Java. On .NET every test is red only on the verb being unknown (exit `2`), on `NotImplementedException("B1")`, or,
for health, on `404` (D18). The `root` test rows of the ledger are `ported` or `dropped` with notes.
**Depends on:** — (032 filed).
**Budget:** ~145k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 D14 D17 D18 4k, 032's Status and Decisions 6k,
the Java `MigrateGherkinSourceTest` (577) and `SeedDemoDataCommand`, `DemoSeedPlan`, `DemoContent` read for literals
(~400) 26k, the harness (`OperatorVerbRunner`, `ComposeEnvironment`, `Target`, `Seed`) 8k, 8 files written 26k, two
Java runs and one .NET run read back 12k, churn ×1.2
**Gate: own tests** — from the repo root `cp -n .env.example .env`, then `COMPOSE_PROJECT_NAME=tcms-q1 docker compose
up -d --build` (a fresh project, so the Java seed starts from empty), wait for `curl -fsS
localhost:8080/actuator/health`. In `backend-dotnet/`: `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java
COMPOSE_PROJECT_NAME=tcms-q1 dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~.Operator.|FullyQualifiedName~HealthGroup)&TestCategory=BothBackends"` (all pass), `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Operator.|FullyQualifiedName~HealthGroup"` (red only for
the recorded reasons, classified from the TRX), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Ops.|FullyQualifiedName~.Provisioning."` (unchanged: green); `COMPOSE_PROJECT_NAME=tcms-q1
docker compose down -v`. Do not run the unfiltered suite.

- Read 032's `Status:` starting facts and `Decisions`, and 026 Q7's As built for `OperatorVerbRunner`'s shape,
  before writing anything.
- The Java branch runs the verb as a child process with the compose project's name and `.env`, and returns the
  exit code, stdout and stderr exactly as the .NET branch does. The .NET branch is unchanged.
- `MigrateGherkinSourceTest` drives `resolve` and `GherkinBackfill`. 027 B7 ported `GherkinBackfill`. Declare
  `IGherkinSourceMigration` (the `resolve` half) in `src/Tcms.Server` with `PendingGherkinSourceMigration` throwing
  `NotImplementedException("B1")`, the way 026 Q1 declared its `Pending*` services.
- `SeedDemoDataTests`: exit `0` and a report with no refusals; the D17 counts per company; a second run exits `0`
  and adds no row (idempotent); `--force` adds content; an unknown flag exits `2` and writes nothing. Read the
  counts from the database as the superuser, never through the API.
- `HealthGroupTests`: `GET` and `HEAD` on both group paths, `200` and `"status":"UP"`; the root body holds
  `groups` `["liveness","readiness"]` (025 D34 measured it on Java).
- Ledger: `MigrateGherkinSourceTest` and its nested classes → `ported`; `IntegrationTestBase` → `dropped`, note
  "the harness, 025 Q1".
- **Not in Q1:** making any test green (B1–B4). The unit halves (`MigrateGherkinSourceCommandTest`,
  `DemoSeedReportTest`) are unit tests, the `be-dotnet` lane (B1, B2).
- **As built (2026-12-19):** the four classes are in place, with `IGherkinSourceMigration`, `GherkinSourceResolution`
  (`NoSuchActor` 2, `NoSuchCompany` 1, `NotAMember` 2, `Ready(CompanyId, ActorUserId)`; `Message`, `ExitCode`) and
  `PendingGherkinSourceMigration` in `src/Tcms.Server`. `OperatorVerbRunner` has the Java branch and takes the
  suite's Postgres, null on Java. New harness files: `GherkinMigrationSeeder`/`World`/`Flow`/`Probe`,
  `DemoSeedProbe`, `DemoCompanyCensus`, and `HealthClient.ProbeRawAsync`. Ledger: seven `root` rows moved
  (`root`: 29 pending, 6 ported, 1 dropped; `check.py --module root` ok). Gate results:
  - `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` clean; `Server.UnitTests` 66,
    `ArchitectureTests` 134.
  - Java, `BothBackends` filter, fresh `tcms-q1` project: **shipped image 21 green, 32 red**, all on the seed
    defect of D20; with D20's two fixes in a throwaway copy, **53 of 53 green**.
  - .NET, 73 run: 72 red, 1 green (`CaseListEndpointTests`, which `~.Operator.` also matches). 37 seed and 10 verb
    tests on `exit 2 Unknown verb`, 20 on `NotImplementedException("B1")`, 4 health on `404`, 1 on an empty
    `groups` (D22). With a throwaway faithful `resolve` the 20 `MigrateGherkinSourceTests` were all green; the
    `Pending*` stub is restored.
  - `.Ops.|.Provisioning.`: 63 green, 6 red (5 `HealthGroupTests`, D22; `ExportTablesTests`, 026 D47, not Q1's).
  - Not verified: the .NET side of `SeedDemoDataTests` and the verb tests past the unknown verb.
    The runner's in-process module settings (D23) were added after the Java runs; they do not touch the Java branch,
    and the .NET run of `.Operator.|HealthGroup|.Provisioning.` was repeated afterwards: 73 red (72 + D47), 58 green.

### B1 — `migrate-gherkin-source`

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `MigrateGherkinSourceTests` and `MigrateGherkinSourceVerbTests` pass on .NET.
`migrate-gherkin-source --slug=<slug> --actor=<email> [--dry-run]` is a verb in `Program.cs`'s dictionary, with the
Java's usage text, output lines and exit codes (`MigrateGherkinSourceCommand.java`). `Tcms.Server.UnitTests` ports
`MigrateGherkinSourceCommandTest` (parse, flag refusals, `exitCodeOf`, the verb registered). The verb emits span
`operator.migrate_gherkin_source` and flushes before exit. The verb's ledger rows are `ported`.
**Depends on:** Q1 (its tests; same solution).
**Budget:** ~95k — floor 25k, `be-dotnet` skills 8k, plan §3 §6 D14 3k, the Java command (190) and its unit test
(89) 6k, `MigrateVerb.cs` and 026 B9's verbs as the pattern 5k, 027 B7's `GherkinBackfill` signature 3k, 6 files
written 14k, runs 6k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Server.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~MigrateGherkinSource"`, the coverage floor (025 §4) over the files B1 touched, from the repo root
`uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `src/Tcms.Server/Verbs/MigrateGherkinSourceVerb.cs` implements `IGherkinSourceMigration` and replaces Q1's
  `Pending*` registration. Configuration goes through `Host.CreateApplicationBuilder`, like `MigrateVerb`.
- The actor must be an active member of the slug's company who can see every project migrated. A refusal names
  both `--actor` and the slug, and exits as `exitCodeOf` maps it (`NoSuchActor`/`NotAMember` → 2,
  `NoSuchCompany` → 1).
- Output goes to stdout, as the Java's `System.out` does, never through the logger.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B1:** `seed-demo-data` (B2, B3).
- **As built (2026-12-19):** `src/Tcms.Server/Verbs/` holds `MigrateGherkinSourceVerb` (verb and
  `IGherkinSourceMigration`), `MigrateGherkinSourceArguments` and `OperatorTelemetry` (`Tcms.Operator`; span
  `operator.migrate_gherkin_source` with company id, user id and `process.exit.code`). The verb is registered at
  `Program.cs:8` and, for the web host, in `TcmsApp`; `PendingGherkinSourceMigration` is deleted. It composes Tenancy,
  Storage, Project, Identity, Repository and Crm on `ConnectionStrings:App` alone (D24); `VerbHost.AppConnectionAsync`
  is new. Its own flags are kept from the configuration command line, which would otherwise read the argument after a
  bare `--dry-run` as its value. Unit tests: `Tcms.Server.UnitTests/MigrateGherkinSourceVerbTests` (22 cases). Ledger:
  eight rows `ported` (`root`: 21 pending, 14 ported, 1 dropped). Gate results:
  - `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` clean; `Server.UnitTests` 88;
    `ArchitectureTests` 134, `Repository.UnitTests` 696, `Provisioning.UnitTests` 98; `check.py` ok.
  - `~MigrateGherkinSource` integration: 30 of 30, on five runs. One further run, straight after a rebuild, failed all
    30; its output was not kept, so the cause is unknown. It did not recur in the three runs after it.
  - Branch coverage over the touched files (`Server.UnitTests` + that filter): 86.1% (81 of 94).
  - A real verb process posted `operator.migrate_gherkin_source` to a local OTLP listener before it exited.
  - Not verified: the verb through `docker compose --profile dotnet run`.

### B2 — `seed-demo-data`: the command, the plan, the report and the workspace

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `seed-demo-data [--force]` is a verb with the Java's usage, exit codes (0, 1, 2, 3) and printed
report. `src/Tcms.Server/Seeding/` ports `SeedDemoDataCommand`, `DemoDataSeeder`, `DemoSeedPlan`, `DemoSeedReport`,
`DemoCast` and `DemoWorkspaceSeeder`: the two companies, their people, teams, clients, staffing, time and billing,
through each module's services. `Tcms.Server.UnitTests` ports `DemoSeedReportTest`. Q1's `SeedDemoDataTests` for
companies and people pass. The project-content assertions stay red on `NotImplementedException("B3")` from
`IDemoProjectSeeder`'s `Pending` registration.
**Depends on:** B1 (same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k, plan §3 D14 D17 3k, the Java (1,144 lines;
`DemoWorkspaceSeeder` 686 the densest) 30k, the module service interfaces it calls (identity, crm, staffing, time,
billing, work) 14k, 032's `Seed.cs` shapes 4k, ~12 files written 34k, runs 8k, churn ×1.2 — at the edge; if over,
`DemoWorkspaceSeeder`'s staffing, time and billing half is the split, as B2b
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Server.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~SeedDemoData|FullyQualifiedName~MigrateGherkinSource"` (B1's green, B2's companies and
people green, project content red on `NotImplementedException("B3")` only), the coverage floor over the files B2
touched, `check.py`. Do not run the unfiltered suite.

- No `--reset`, deliberately (the Java's header). Idempotence is per element: provisioning is idempotent, and a
  project's content is skipped when the project already holds cases unless `--force` is given.
- Exit `3` when the run completed but at least one documented fixture element was refused. The printed report
  names each refusal, and a note is not a refusal (`DemoSeedReportTest`).
- Run the provisioning step the way 026 B9's `provision-company` runs (owner where the Java used the owner), and
  every other step through module services in a company scope entered once per company.
- A service the seeder needs that is `internal` gets a public interface in its own module, recorded as a dated
  `D<n>` (D14).
- Ledger: the six types and their nested records → `ported`; `TcmsApplication` → `dropped`, note "the host is
  `Program.cs` + `TcmsApp`".
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** projects, suites, cases, runs, documents (B3).
- **As built (2026-12-19):** `src/Tcms.Server/Seeding/` holds `SeedDemoDataCommand` and `SeedDemoDataArguments`,
  `DemoDataSeeder` and `DemoCompanySeeder`, `DemoSeedPlan`, `DemoSeedReport`, `DemoCast`, and `DemoWorkspaceSeeder`,
  split by area into `Demo{Document,Board,Staffing,Billing,Time,Integration}Seeder`. Beside them:
  `IDemoProjectSeeder` with `PendingDemoProjectSeeder`, `IDemoStore`, `DemoIdempotency`, `DemoRoles`, `DemoRefusals`
  and `AddSeeding` (the composition). The verb is registered in `Program.cs`. D25 to D27. B2b was not needed. The verb
  has no span or metric of its own yet: B3 adds both. Ledger: `root` 7 pending, 27 ported, 2 dropped. Results:
  - `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` clean; `Server.UnitTests` 177,
    `Identity.UnitTests` 313, `Provisioning.UnitTests` 98, `ArchitectureTests` 134; `check.py` ok. Every other
    `*.UnitTests` project and `ContractGen.Tests` passed on the seam changes, before D26.
  - `~SeedDemoData|~MigrateGherkinSource`: 41 green, 26 red, every red on `NotImplementedException("B3")`.
    `~Invitation|~Provision`: 125 green, 1 red (`ExportTablesTests`, 026 D47, not B2's).
  - Branch coverage: 93.4% over `Seeding/`, 89.9% with the provisioning and invitation files B2 changed.
  - With a temporary project seeder that called only `DemoWorkspaceSeeder` (then removed), 27 of the 37 seed cases
    passed, the second run adding no row; the 10 reds assert cases, plans, runs and their content.
  - Not verified: the printed report and exit `0` from a complete seed, and exit `3` under the real project seeder
    (B3); both exit codes are unit-tested.

### B3 — `seed-demo-data`: projects, content and execution

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `SeedDemoDataTests` pass on .NET, every one. `src/Tcms.Server/Seeding/` ports
`DemoProjectSeeder`, `DemoContent` and `DemoExecutionSeeder`: projects, suites, cases with real keys, versions and
hashes, test plans, doc pages, runs and results through `CaseCreateService`'s and `ExecutionService`'s ports, so the
rollups move as in production. The verb emits span `operator.seed_demo_data` and metric
`tcms.operator.seed.refusals`, and flushes before exit. Every `root` ledger row is non-`pending`.
**Depends on:** B2 (same solution).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k, plan §3 §6 3k, the Java (969 lines) 24k, the repository,
execution and documentation service interfaces (027–029) 14k, ~10 files written 32k, runs 10k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Server.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~SeedDemoData|FullyQualifiedName~MigrateGherkinSource"` (all green), the coverage floor over the
files B2 and B3 touched, `check.py --module root --strict`. Do not run the unfiltered suite.

- `DemoContent`'s cases, steps, suites and conditions are data. Port them as C# records with the Java's exact
  strings. Q1 asserts the counts as literals.
- A result goes through the execution service, never by `INSERT`. The reporting rollups (031) recompute from the
  `execution.results_changed` event, so the seeded dashboards read what the app would show.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B3:** health (B4).
- **As built (2026-12-19):** `src/Tcms.Server/Seeding/` gained `DemoProjectSeeder`, `DemoRepositorySeeder` (with
  `DemoRepository`), `DemoLifecycleSeeder`, `DemoExecutionSeeder`, `DemoPlanSeeder`, `DemoRunSeeder`,
  `DemoAutomationSeeder`, `DemoContent` and `DemoElement`; `PendingDemoProjectSeeder` and the deferral are gone.
  `OperatorTelemetry` has the span and the counter. D28 to D30, open question 3. Ledger: `root` 0 pending, 34 ported,
  2 dropped (`port/ledger.tsv`). No integration test was edited. Results:
  - `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` clean; `Server.UnitTests` 223,
    `ArchitectureTests` 134, `Project.UnitTests` 170, `Repository.UnitTests` 696, `Execution.UnitTests` 547,
    `Identity.UnitTests` 313, `Provisioning.UnitTests` 98; `check.py --module root --strict` ok.
  - `~SeedDemoData|~MigrateGherkinSource`: 67 of 67. `~Invitation|~Provision`: 125 green, 1 red
    (`ExportTablesTests`, 026 D47).
  - Branch coverage: 95.8% over `Seeding/` and `Verbs/`; 92.5% with B2's provisioning and invitation files. The
    `Project`, `Repository` and `Execution` files B3 touched changed visibility and interfaces only (D29) and are not
    in either figure.
  - From the built image on a fresh compose database: `seed-demo-data` exit `0`, `--force` exit `3`. With OTLP sent
    to a local HTTP sink, the span `operator.seed_demo_data` left the process on both runs and
    `tcms.operator.seed.refusals` on the forced one. The counter has no point without a refusal, so a clean first
    seed exports none.
  - Not verified: either signal in Tempo or Prometheus (O1), and the screens over the seeded data (W1).

### B4 — The health groups and the `health` verb

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `HealthGroupTests` pass on .NET. `/actuator/health/liveness` and `/readiness` answer as §5's
table, and `/actuator/health`'s body carries `groups`. `dotnet Tcms.Server.dll health [--url=…]` exits 0/1/2 as §5
says. `Tcms.Server.UnitTests` covers the verb with a stub `HttpMessageHandler` (UP, DOWN `503`, refused, timeout,
unreadable body, bad `--url`) and the port read from `ASPNETCORE_HTTP_PORTS`. `ContractRouteTableTests`'
"outside the API prefix" test expects the six health keys (`GET`/`HEAD` × three paths).
**Depends on:** B3 (same solution).
**Budget:** ~85k — floor 25k, `be-dotnet` skills 8k, plan §5 D3 D4 3k, `HealthEndpoint.cs`,
`DatabaseHealthCheck.cs`, `OperatorVerbs.cs`, `ContractRouteTableTests.cs` 5k, 5 files written 12k, runs 5k, churn
×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Server.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Ops.|FullyQualifiedName~SeedDemoData|FullyQualifiedName~MigrateGherkinSource"`, the coverage
floor over the files B4 touched. Do not run the unfiltered suite.

- Health checks are tagged: the database check carries `readiness`. Liveness maps with a predicate that selects no
  check. Use `MapHealthChecks` with `Predicate` per path and the existing `HealthEndpoint.WriteAsync` writer.
- The verb is dispatched before the host is built and builds none. It must answer within the probe's 5-second
  timeout, so its own HTTP timeout is 3 seconds.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** the image's `HEALTHCHECK` line (I1, after the rename).
- **As built (2026-12-19):** `HealthEndpoint.MapTcmsHealth()` maps the three paths; the root has its own writer
  (`WriteRootAsync`, `ActuatorRootHealth`), the groups keep `WriteAsync`; the database check is tagged
  `HealthEndpoint.ReadinessTag` (`TcmsApp.cs`). `src/Tcms.Server/Verbs/HealthVerb.cs`, registered in `Program.cs`, so it
  is now listed among the known verbs. Choices §5 did not fix: the verb uses no proxy and follows no redirect (a `3xx`
  is exit `1`); any argument other than one `--url=<http|https url>`, a repeated one included, is exit `2`; the failure
  line leaves out URL credentials. It builds no host, so it sends through an `HttpMessageInvoker`, not
  `IHttpClientFactory`. `Tcms.Server.UnitTests` gained `HealthVerbTests`, the liveness/readiness split against a closed
  database port (`HealthEndpointTests`), and the `Microsoft.Extensions.TimeProvider.Testing` reference. Proof: build 0
  warnings, format clean, 260/260 unit, 78/78 of the gate's integration filter, 100% of branches (44/44) and 98.3% of
  lines over the five `src/` files touched. Run by hand against the built server with no database: root and readiness
  `503 DOWN`, liveness `200 UP`; `health` exit `1`, `health --url=…/liveness` `0`, a bad argument `2`, server stopped
  `1`. Unverified: the verb inside the container (I1).

### O1 — Production telemetry: the backend side

**Stack:** `be` · **Agent:** `observability-engineer-dotnet`
**Deliverable:** With `OTEL_EXPORTER_OTLP_ENDPOINT` empty or whitespace, the host and every verb export nothing,
as with it unset. `Tcms:Environment` (from `Tcms__Environment`) sets `deployment.environment`. The host writes one
start-up log line, `telemetry export on (<scheme>://<host>:<port>)` or `telemetry export off`, which never contains
`OTEL_EXPORTER_OTLP_HEADERS`. `Tcms.Http.UnitTests` proves the three exporter states (unset, empty, set) and the
log line with an in-memory logger. `ConfigConventionTests` refuses a committed `OTEL_EXPORTER_OTLP_HEADERS` value
in any `appsettings*.json`.
**Depends on:** B4 (same solution).
**Budget:** ~70k — floor 25k, `be-dotnet` skills 8k + observability skill 8k, plan §6 D10 3k, 026 §4 and O2's As
built 3k, `src/Tcms.Http/Telemetry/*` 4k, 3 files written 8k, runs 4k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Http.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, the coverage floor over the files O1 touched;
the telemetry smoke: `docker compose -f ../deploy/local/docker-compose.yml up -d`,
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~SeedDemoData"`, `../deploy/local/smoke.sh <trace-id> tcms.operator.seed.refusals` (it finds
`operator.seed_demo_data`), `down -v`. Do not run the unfiltered suite.

- Read 026 O2's As built first: if it already treats empty as unset, O1 adds only the test and records that.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in O1:** `deploy/compose.prod.yaml` and the box's env (I3, D10); choosing a collector (open question 1).
- **As built (2026-12-19):** O2 already treated an empty or whitespace endpoint as unset
  (`TelemetryServiceCollectionExtensions.IsExportConfigured`, `:75`) and `Tcms:Environment` already set
  `deployment.environment`, so neither changed; O1 added their tests. New:
  `src/Tcms.Http/Telemetry/TelemetryExportAnnouncement.cs`, a hosted service that `AddTcmsTelemetry` registers (`:69`),
  category `Tcms.Http.Telemetry.TelemetryExportAnnouncement`, `Information`. A verb never starts its host, so it writes
  no line; neither does a host whose settings fail `ValidateOnStart`, which runs before hosted services. D31.
  `CommittedSettings` counts `OTEL_EXPORTER_OTLP_HEADERS` and its per-signal forms as secrets (no `appsettings*.json`
  is committed today, so the file scan finds nothing to read). `ServiceVersion` became `VersionOf(assembly)` (`:85`)
  so that its fallback has a test. Proof:
  - `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` clean; `Http.UnitTests` 150,
    `Server.UnitTests` 263, `ArchitectureTests` 134.
  - Coverage over the two `src/` files touched: 100% of lines, 90% of branches (18/20).
  - `~SeedDemoData` with export on: 37 of 37. `smoke.sh span:operator.seed_demo_data tcms.operator.seed.refusals`
    passed: the span in Tempo (trace `52409a0de7b9210276101c8b7d59793e`), 4 log lines with its id in Loki, 5 counter
    series in Prometheus, each with `deployment_environment="o1-smoke"` from `Tcms__Environment`. The stack was then
    removed with `down -v`.
  - The built server with no database, started three times: endpoint unset, and endpoint, protocol and headers all
    empty, both wrote `telemetry export off`; endpoint and a header set wrote
    `telemetry export on (http://127.0.0.1:4317)`, and the header's value was nowhere in the output.
  - Not verified: export from a deployed backend or through compose's `${VAR:-}` (I3), and `http/protobuf`.

### C1 — The contract checked against itself: conventions

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `tests/Tcms.ContractTests` exists (NUnit, Docker-free, references `Tcms.Server`, `openapi.yaml`
linked into its output, in `Tcms.slnx`). It holds `OpenApiContract` (the YAML parsed as written, never through an
OpenAPI object model) and `ContractConventionTests`, which port every rule of `ContractConventionTest`: a client error
response on every operation, `required` on every object schema, every exemption still exempting something, nullable
references wrapped, path items declaring only path parameters, and the pairing rules in their .NET reading (D2).
`ContractRouteTableTests` has moved in from `Tcms.Server.UnitTests` (`git mv`). Every test passes. A rule the .NET
server breaks is fixed in `src/`, never by an exemption without a reason. The ledger rows `OpenApiContract*` and
`ContractConventionTest` are `ported`.
**Depends on:** O1 (same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k, plan D2 D15 3k, the Java (`OpenApiContract` 311,
`ContractConventionTest` 1,097 — read rule by rule) 34k, `ContractDocument.cs` and the route table 4k, ~6 files
written 34k, runs and fixes 14k, churn ×1.2 — at the edge; if over, the four pairing rules are the split, as C1b
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.ContractTests`, `dotnet test tests/Tcms.Server.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`,
the coverage floor over any `src/` file C1 changed, `check.py`. Do not run the unfiltered suite.

- Parse with YamlDotNet, as `ContractDocument` does: `Microsoft.OpenApi`'s reader refuses the file (025 D23).
- Each exemption list is ported with its reasons, and each entry is re-proven by its "still exempts something"
  rule. An entry that exempts nothing on .NET is deleted and named in As built.
- The pairing rules read endpoint metadata (`IProducesResponseTypeMetadata`, the `TypedResults` return types) from
  `TcmsApp.BuildAsync`'s endpoint table, as `ContractRouteTableTests` does. Each .NET reading is a dated `D<n>`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in C1:** enums, parameter binding, error bodies (C2). Any change to `openapi.yaml` (025 D4: none before the
  cutover; this plan makes none).
- **As built (2026-12-19):** `tests/Tcms.ContractTests`, 17 tests, green: `ContractConventionTests` (the six rules of
  the source text in `ContractConventionTests.cs`, six pairing tests in `ContractConventionTests.Pairing.cs`), the
  five `ContractRouteTableTests` (`git mv`), and the helpers `OpenApiContract`, `HandlerBodies`, `CompiledCalls`,
  `ShapeComparison`. `RouteTable.cs` is compiled into both projects (a link); `Tcms.Server.UnitTests` keeps its
  `openapi.yaml` link for `IdempotencyKeyCapTests`. D32–D37.
  - **Nothing in `src/` changed:** no rule found a defect to fix there, so there is no coverage figure.
  - Kept, each still exempting something: the six operations with no 4xx, the three schemas with no `required`, the
    four multipart forms with no type. Deleted, exempting nothing on .NET: `BRANCH_ONLY_SCHEMAS` (`PageMeta`,
    `TestPlanSummary`: both have models), `PAIRED_ELSEWHERE` (`Problem`: compared like any model), `HOMONYMS` (all five
    entries: nothing is matched by name). `RESPONSE_RECORDS`, `INLINE_RECORDS` and the two package-private maps have no
    successor: the pairing is computed (D32).
  - New: ten hand-written response types, each with its reason, and fourteen member divergences (D37). The Java's
    `MEMBER_DIVERGENCE_BY_DECISION` was empty.
  - `OpenApiContract` holds only what these rules use. C2 adds the query-parameter, form-part, enum and `required`
    accessors. Ledger: the four `OpenApiContract*` and `ContractConventionTest` rows are `ported`.
  - Proof: `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` clean; `ContractTests` 17,
    `Server.UnitTests` 258, `ArchitectureTests` 134; `check.py` ok (contract 4 ported, 4 pending). Against a broken
    copy of `openapi.yaml` in the test output, each text rule, both exemption rules and the member, inline-shape,
    model and closed-divergence rules failed.
  - **Not run per push until I2:** `ci.yml`'s loop names `*.UnitTests`, `ContractGen.Tests` and `ArchitectureTests`,
    so these, the moved route-table tests included, run only in the nightly `tests.yml` (not edited: outside the
    backend tree).

### C2 — The contract against the server: enums, parameter binding and error bodies

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `tests/Tcms.ContractTests` holds `ContractEnumTests`, `ContractParameterBindingTests` and
`ErrorBodyPolicyTests`, porting every rule of the three Java classes. Every contract enum has an owner and agrees
with its server type; project colours are the contract's members. Every declared query parameter and form part is
bound, and no handler binds an undeclared one; form-part `required` agrees; every declared operation has a handler.
Bodiless statuses declare no content, and bodied ones do. Every error body is `application/problem+json`, `Problem`
echoes no request member, and every `errors` value is a sentence. The server half is asserted over a `TestServer`
host with no database. Every test passes, and what they find is fixed in `src/`. Every `contract` ledger row is
`ported`.
**Depends on:** C1 (same project).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k, plan D2 2k, the Java (1,287 lines) 30k, the endpoint
parameter metadata API and `ProblemResults` 6k, ~6 files written 32k, runs and fixes 16k, churn ×1.2 — at the
edge; if over, `ErrorBodyPolicyTests`' server half is the split, as C2b
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.ContractTests`, `dotnet test tests/Tcms.Server.UnitTests`, the coverage floor over any `src/` file C2
changed, `check.py --module contract,root --strict`. Do not run the unfiltered suite.

- Parameter binding comes from `RouteEndpoint.Metadata` (`IParameterBindingMetadata` in .NET 10, or the
  `MethodInfo` parameters with `[FromQuery]`/`[FromForm]`). Read which one the pinned framework exposes, and say
  which in As built.
- `bothEnvelopesWriteProblemJson` and `bothEnvelopesSerializeTheSameKeys` compared Spring's two envelopes. .NET
  has one writer (`ProblemResults`, no `AddProblemDetails()`, be-dotnet.md "Errors"). Port the intent as "every
  refusal path — endpoint, container page, exception handler — writes the same keys", and record it as a `D<n>`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in C2:** any contract change.
- **As built (2026-12-19):** `ContractEnumTests`, `ContractParameterBindingTests` and `ErrorBodyPolicyTests`
  (`ErrorBodyPolicyTests{,.Server,.Source}.cs`) in `tests/Tcms.ContractTests`, with `ServerCode` and `RequestReads`;
  the server half fitted, so there is no C2b. D38–D41.
  - Binding: the pinned .NET 10 exposes `IParameterBindingMetadata`. Its `Name` is the member name, so a
    `[FromQuery(Name = …)]` alias is read from `ParameterInfo`.
  - `src/`: `Tcms.Server/TcmsRefusals.cs` is new and `TcmsApp.cs` calls it (D38), so a test can compose it. **No rule
    found a defect.** New test package: `Microsoft.AspNetCore.TestHost` 10.0.16.
  - Exemptions: `DeliberatelyUnbound` is empty; one hand read with no handler (`PublicRoute.Of`, `state`); one enum
    homonym (`Tcms.Reporting.ReportFormat`); one enum divergence (`PermissionQualifier.NONE`).
  - Added beyond the Java: every literal `errors` value written in `src/` has words; the three blocker-keyed mappings
    are also invoked and their values read.
  - Ledger: the four pending `contract` rows are `ported`.
  - Proof: `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` clean; `ContractTests` 47,
    `Server.UnitTests` 258, `ArchitectureTests` 134; `check.py --module contract,root --strict` ok. Coverage over
    `TcmsApp.cs` and `TcmsRefusals.cs`: 98.5% of lines, no branches; the two lines not run are the fallback exception
    handler, which `TcmsExceptionHandler` leaves nothing to.
  - Every new rule was seen failing on a temporary break of `openapi.yaml` (the copy in `bin/`) or of `src/`, except
    the exemption rule over the empty `DeliberatelyUnbound`.
  - Coverlet adds a tracker class to each instrumented assembly; a rule that reads every server type must filter by
    name before it reads members.

### W1 — The app walked against both backends, side by side

**Stack:** `qa` · **Agent:** `qa-explorer`
**Deliverable:** `docs/audits/033-dotnet-parity-walk.md` records a walk of every screen of the SPA against the .NET
backend, compared with the same screen against the Java backend, both seeded by their own `seed-demo-data`. Every
difference is a finding with the screen, the steps, both backends' responses (network panel) and a screenshot. The
walk covers the six areas of `docs/business-model/areas/`, plus the tracker and board, time, staffing, clients,
billing, reporting and administration screens. Nothing is fixed.
**Depends on:** C2 (everything built; the image is built from this tree).
**Budget:** ~130k — floor 25k, explorer skills 10k, plan §3 2k, `docs/business-model/INDEX.md` and the areas'
headings 8k, two stacks started and seeded 6k, ~40 screens × ~1.5k snapshots 60k, the report 10k, churn ×1.1
**Gate: none** — an exploratory walk writes a report and no code. Its check is the report: every area named in the
deliverable has a section, and each section has its findings or "no difference".

- Java: `docker compose up -d --build` then `docker compose run --rm backend seed-demo-data`. .NET: `docker compose
  --profile dotnet up -d --build backend-dotnet` then `docker compose --profile dotnet run --rm backend-dotnet
  seed-demo-data`. The verb prints the sign-in addresses and the shared password.
- One frontend per backend: `npm run dev` with `VITE_API_PROXY_TARGET=http://localhost:8080`, and a second dev
  server on another port with `http://localhost:8082`. After changing `frontend/.env.local`, kill vite and `rm -rf
  node_modules/.vite` (CLAUDE.md).
- Drive the resilience switches once per backend (`tcmsFaults.expire()`, `tcmsFaults.status(503, 30)`): the
  session recovery and retry paths must behave alike.
- **Not in W1:** fixing anything (P1).
- **As built (2026-12-19):** `docs/audits/033-dotnet-parity-walk.md`. 16 findings: W1-01 Critical (.NET answers `500`
  downloading a case attachment with a non-ASCII name), W1-02 Major (`provision-company`, `issue-invitation`,
  `grant-instance-admin` and `export-company` fail in the .NET serving container: no owner string), W1-03 Major
  (.NET drops the security and no-cache headers), W1-04 to W1-07 Minor, W1-08 to W1-10 Cosmetic, W1-11 to W1-16
  where .NET is the better side; S1 to S6 are defects both backends share. Compared: 213 screens per side as five
  accounts (203, 206, 204, 204 and 212 identical), 2,756 read calls per side, 511 write steps. Each area of the
  deliverable has a section. Not verified: write dialogs clicked one by one (writes went through the API), SSO against
  Keycloak, e-mail, an external tracker, PDF, the CLI and MCP. Evidence is git-ignored under
  `evidence/2026-12-19-parity-walk/`, in the plan's worktree only. See D42.

### P1 — Parity, gated once while the Java still exists

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** In one run: every .NET test project passes, the integration suite included. Every `BothBackends`
test passes against Java. `ContractRouteTableTests` prints `stubbed 0 of 310`. `uv run scripts/dotnet-port/check.py
--strict` (every module) passes. `grep -rn 'Category("Awaits-' backend-dotnet/tests` prints nothing. The frontend
(`npm run build`, `npm run test:run`) and packages (`npm run build`, `npm run test:run --workspaces`) suites pass.
The CLI answers `help` and one read command from its `help` output against the seeded .NET backend. Every W1
finding is fixed in `backend-dotnet/`, or recorded as a dated `D<n>` with both readings where the Java was the
defect. As built records `check.py`'s final per-module counts and the integration suite's wall time (D8).
**Depends on:** W1 (its findings; same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k, plan D1 D15 3k, W1's report 8k, the whole set's read-back
24k, the fix loop ~45k, churn ×1.2
**Gate (D1 — the whole set, once, while the Java exists):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --strict
grep -rn 'Category("Awaits-' backend-dotnet/tests          # → nothing
cd backend-dotnet && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do case "$p" in *IntegrationTests*) ;; *) dotnet test "$p" || break ;; esac; done
dotnet test tests/Tcms.ContractTests --filter "FullyQualifiedName~ContractRouteTable" --logger "console;verbosity=detailed"   # → "stubbed 0 of 310"
time dotnet test tests/Tcms.IntegrationTests
(cd .. && cp -n .env.example .env && COMPOSE_PROJECT_NAME=tcms-p1 docker compose up -d --build) && TCMS_TEST_TARGET=java COMPOSE_PROJECT_NAME=tcms-p1 dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends"
(cd ../frontend && npm install && npm run build && npm run test:run)
(cd ../packages && npm install && npm run build && npm run test:run --workspaces)
(cd .. && COMPOSE_PROJECT_NAME=tcms-p1 docker compose --profile dotnet up -d --build backend-dotnet && COMPOSE_PROJECT_NAME=tcms-p1 docker compose --profile dotnet run --rm backend-dotnet seed-demo-data)
#   then TCMS_URL=http://localhost:8082 TCMS_TOKEN=<an API token minted on .NET> node ../packages/cli/dist/main.js help, and one read command from it
#   the coverage floor over the src/ files P1 changed
COMPOSE_PROJECT_NAME=tcms-p1 docker compose --profile dotnet down -v
```

- The frontend and packages suites run against fetch doubles checked against `openapi.yaml`. They prove the
  contract held, not the .NET backend. W1's walk and the CLI call are the end-to-end evidence, and As built says so.
- The fix loop of plan-format §5. A failure that moves between runs is an isolation defect, fixed in the harness.
- A `Q` test a module plan wrote and P1 believes wrong stays red as a dated `D<n>`. G1 resolves it with the user.
- **This is the last task that runs the Java.** Q2 removes the Java target, and I1 deletes `backend/`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in P1:** any file outside `backend-dotnet/` and this plan.
- **As built (2026-12-19):**
  - **.NET:** `dotnet build Tcms.slnx` 0 warnings, `format --verify-no-changes` exit 0; the 22 other projects pass,
    4,661 tests; `ContractRouteTable` prints `stubbed 0 of 310; ported 310`.
  - **Integration suite:** 4,123 of 4,124 passed; test run **5 m 24 s**, 5 m 41 s wall with `--no-build`. The one red
    is `ExportTablesTests` (D47).
  - **Java:** `TestCategory=BothBackends` 3,083 of 3,115 passed in 20 m 31 s. All 32 red are `SeedDemoDataTests`
    (D20, open question 2). It ran from a copy of the test build while `src/` was being edited; no integration test
    changed in this task.
  - **TRX for Q2:** `backend-dotnet/TestResults/p1/p1-net.trx` and `p1-java.trx` (git-ignored, this worktree only).
  - **`check.py --strict`:** `ok (strict)`, endpoint map 310/310. Final counts:
    ```
    module               rows    pending     ported  generated scaffolded    dropped
    api                    13          0          8          5          0          0
    architecture            8          0          8          0          0          0
    auth                  156          0        125          6          2         23
    billing                84          0         48         21          7          8
    config                  4          0          4          0          0          0
    contract                8          0          8          0          0          0
    crm                    26          0         17          5          2          2
    documentation         204          0        166         22          6         10
    execution             444          0        368         40         12         24
    identity              297          0        234         26         10         27
    integration           165          0        125         24          6         10
    ops                     2          0          2          0          0          0
    project               189          0        151         16         10         12
    provisioning           54          0         49          0          0          5
    reporting             197          0        174         11          3          9
    repository            547          0        431         56         19         41
    root                   36          0         34          0          0          2
    schema                  8          0          8          0          0          0
    staffing               58          0         30         17          5          6
    storage                19          0         18          0          1          0
    tenancy                57          0         34          0          4         19
    time                   45          0         27         12          3          3
    tracker               322          0        195         88         16         23
    work                   29          0         20          5          1          3
    total                2972          0       2284        354        107        227
    ```
  - **SPA and packages:** `npm run build` passes in both; frontend 225 files / 3,222 tests, packages 649. They run
    against fetch doubles checked against `openapi.yaml`, so they prove the contract, not the .NET backend.
  - **End to end on .NET:** the compose image was healthy and `seed-demo-data` exited `0`. CLI `help`, `whoami`,
    `project list` and `case list` (10 of 10) answered with a token minted there. On Kestrel: a Cyrillic-named
    attachment downloads with `filename*`, the headers of D43 are present and `Server` is gone, blank sign-in is 401,
    a quoted filename uploads, over 10 MiB is 413.
  - **Coverage** over the 13 `src/` files changed: 82% of branches (164 of 200), 93.2% of lines.
  - **Also fixed:** `OutboxDispatcherServiceTests.Should_WaitForTheInitialDelay_When_Started` failed once in the
    closing run. .NET 10 queues `ExecuteAsync` under the stopping token, so an early stop cancels a loop that never
    ran. It and `CaseHealthJobTests.Should_EndQuietly_When_StoppedBetweenPasses` reproduced under a starved thread
    pool; both now wait for the loop before stopping. Neither is a Q test.
  - **Unverified:** what W1 left unwalked (write dialogs, SSO against Keycloak, e-mail, an external tracker, PDF, MCP);
    D44's switch under `compose.prod.yaml` (I3). `docs/agent-context/be-dotnet.md` was not updated: this task edits
    nothing outside `backend-dotnet/` and this plan.
  - Decisions D43–D47. The `tcms-p1` stack and volumes are removed; `.env` existed before the run and stays.

### Q2 — One target: `BothBackends` and `DotnetOnly` retired

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend-dotnet/tests/Tcms.IntegrationTests` has one target. `grep -rnE
'BothBackends|DotnetOnly|TCMS_TEST_TARGET|ForJava|TargetBackend' backend-dotnet/tests` prints nothing. The bases are
`ApiTest` and `InProcessTest` (D5). `dotnet test tests/Tcms.IntegrationTests` passes with the same per-class pass
counts as P1's run (compared from the two TRX files).
**Depends on:** P1 (the last Java run; same solution).
**Budget:** ~115k — floor 25k, `qa-dotnet` skills 16k, plan D5 2k, the harness files (`Target`, `TargetBackend`,
`ComposeEnvironment`, `ApiClient`, `SessionTokenProvider`, `OperatorVerbRunner`, the two bases, `SuiteSetup`) 12k,
the mechanical edit across every test class by script and its diff read-back 20k, two runs and the TRX comparison
12k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.IntegrationTests --logger "trx;LogFileName=q2.trx"` and the per-class comparison against P1's TRX, the
grep above. The whole integration project is this task's own subject. Do not run the unit projects.

- Do the renames with a script (`sed` over `*.cs`, then `git mv` of the two base files) and read back the diff.
  Assertions, data and timeouts must not move: any hunk touching more than the attribute line, the base class name
  or a `using` is a defect.
- `SessionTokenProvider` keeps the real `POST /auth/login` path (026 Q1). Only the target switch goes.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in Q2:** CI's `TCMS_TEST_TARGET` line (I2); the rename of the tree (I1).
- **As built (2026-12-19):**
  - **One target.** `Harness/TargetBackend.cs` and `Harness/ComposeEnvironment.cs` are deleted; the bases are
    `Harness/ApiTest.cs` and `Harness/InProcessTest.cs`. A script removed 228 category attribute lines (125
    `BothBackends`, 103 `DotnetOnly`) and renamed the bases across 223 files. `IntegrationSuite.Postgres` and `App`
    are no longer nullable, and `OperatorVerbRunner` takes a `PostgresFixture`.
  - **Java branches D5 did not name, also removed:** the Java polling in `OutboxDelivery`, `TrackerEventDelivery` and
    `ReportJobCompletion`; `LdapDirectoryFixture`'s plain `ldap://` URL and port; the test certificate's
    `host.docker.internal` name. `ReportRequestFlow.AwaitWorkerQuietAsync` is now a no-op, kept because
    `ReportEndpointTests.cs:241` calls it.
  - **Test files:** attribute lines, base names and header comments, plus the one code hunk of D48.
  - **Gate:** `dotnet build` 0 warnings, 0 errors; `format --verify-no-changes` exit 0; the grep prints nothing; the
    integration project ran 4,124 tests, **4,123 passed, 1 failed** (`ExportTablesTests`, D47) in 5 m 12 s.
  - **Against P1:** `tests/Tcms.IntegrationTests/TestResults/q2.trx` (git-ignored, this worktree only) against
    `TestResults/p1/p1-net.trx`: 378 classes each, no per-class outcome count differs, no test name is on one side only.
  - `uv run scripts/dotnet-port/check.py` prints `ok` after the renames.
  - **Stale outside this task:** `CLAUDE.md:104` still gives the `TCMS_TEST_TARGET=java` command with
    `--filter "TestCategory=BothBackends"`, which now selects nothing (DOC1); `tests.yml:173` still sets the variable,
    which nothing reads (I2). Some test-file comments still say "both backends" or "compose's Java", and
    `SeedDemoDataTests.cs:35`'s failure message still says to reset "the Java stack": left, they are `Q` files.

### I1 — The tree: Java deleted, .NET renamed, compose and the image

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `backend/` is the .NET solution and holds no Java. `docs/dotnet-port/` holds the four frozen TSVs,
and `scripts/dotnet-port/` is gone. `grep -rn backend-dotnet backend .claude compose.yaml .env.example
.env.lane-b.example --exclude-dir=bin --exclude-dir=obj` prints nothing. `backend/Dockerfile` carries §5's
`HEALTHCHECK`. `docker compose up -d --build` starts `postgres`, `migrate` (exits `0`) and `backend` on 8080, which
Docker reports `healthy`. `docker compose run --rm backend seed-demo-data` exits `0`. `docker compose config
--services` prints `postgres migrate backend keycloak` in some order. `.claude/settings.json` no longer enables
`jdtls-lsp`. `docs/agent-context/be-java.md` is deleted.
**Depends on:** Q2 (same tree; the last edit inside `backend-dotnet/`), B4 (the `health` verb).
**Budget:** ~140k — floor 25k, `devops` skills 16k, plan §4 §5 D4 D6 D7 5k, `compose.yaml`, `backend-dotnet/Dockerfile`,
`Dockerfile.dockerignore`, `.env.example`, `.env.lane-b.example`, `.gitignore`, the eight in-tree files of §4 24k, the
options classes for D9's computation 8k, ~16 files written 24k, image build and compose read-back 12k, churn ×1.2
**Gate: own tests** — from the repo root: the grep above; `cd backend && dotnet build Tcms.slnx && dotnet format
Tcms.slnx --verify-no-changes`, one `dotnet test` per project under `tests/` except `Tcms.IntegrationTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Ops.|FullyQualifiedName~.Schema."`; `docker
build -f backend/Dockerfile .`; `COMPOSE_PROJECT_NAME=tcms-i1 docker compose up -d --build`, poll `docker inspect -f
'{{.State.Health.Status}}' tcms-i1-backend-1` until `healthy` (90 s budget), `curl -fsS
localhost:8080/actuator/health/readiness`, `COMPOSE_PROJECT_NAME=tcms-i1 docker compose run --rm backend
seed-demo-data` (0), `docker compose config --services`, `COMPOSE_PROJECT_NAME=tcms-i1 docker compose down -v`. Do
not run the unfiltered suite.

- Order: `git mv backend-dotnet/port docs/dotnet-port`, `git rm -r backend scripts/dotnet-port`, `git mv
  backend-dotnet backend`, then the in-tree paths of §4 (the `Dockerfile`'s `COPY` lines and the
  `.dockerignore`'s admitted paths included).
- `compose.yaml`: one `postgres` (the old one, unchanged), `migrate` (the old `migrate-dotnet` body, `context: .`,
  `dockerfile: backend/Dockerfile`, owner connection only, 025 D24), `backend` (depends on `migrate` completing,
  app connection only, `tcmsblobs:/var/lib/tcms`, `127.0.0.1:${BACKEND_PORT:-8080}:8080`), `keycloak` unchanged.
  The backend's environment carries every setting the .NET host requires, built from the existing `.env` names
  (D9). Compute the list from every options class bound with `ValidateOnStart` and every `ConnectionStrings:*` key
  under `backend/src`. Never take it from this plan. Comments that explain Flyway, Spring or the profile are
  rewritten or struck through with "→ superseded".
- `.env.example` and `.env.lane-b.example`: `DOTNET_DB_PORT` and `DOTNET_BACKEND_PORT` go. A variable the .NET
  host requires and the templates lack is added with the comment style of its neighbours.
- `.gitignore`: the Gradle/Java block goes; `backend/.gitignore` (`bin/`, `obj/`, `TestResults/`) stays.
- `.claude/rules/be-dotnet/*.md` and `.claude/rules/qa-dotnet/*.md`: only the `paths:` lines change, from
  `backend-dotnet/` to `backend/`. That is what `<plugin>:rules` does when it fits paths.
- `packages/client/src/test/citedFiles.test.ts` goes red with this commit (D16). Do not touch `packages/`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in I1:** CI (I2); deploy (I3); citations (S1, S2); `CLAUDE.md` and the other documents (DOC1). No push (D11).
- **As built (2026-12-19):**
  - **The tree.** Moved and deleted in the stated order; `find backend -name '*.java' -o -name '*.kts'` prints nothing
    and `docs/dotnet-port/` holds the four TSVs. Also: D50 (a fixture), D51 (two path literals), one dead
    `backend/gradlew` mention in `.gitattributes`, and `be-java.md` deleted.
  - **`.gitignore`.** The Java template rules above the Gradle block (`*.class`, `*.jar`, …) went with it. A checkout
    that built either tree keeps ignored output (`backend/build/`, `backend/.gradle/`, `backend-dotnet/`) that now
    shows as untracked: delete it by hand, never `git add -A` there.
  - **Settings, computed (I3 reads this).** Refused at start without a value: `ConnectionStrings:App`,
    `ConnectionStrings:Owner` (`migrate`, owner verbs), `Tcms:Auth:Jwt:Secret` ← `TCMS_JWT_SECRET`,
    `Tcms:Auth:ProviderSecretKey` ← `TCMS_IDENTITY_SECRET_KEY`, `Tcms:Integration:SecretKey` ←
    `TCMS_INTEGRATION_SECRET_KEY`. Mapped with a default: `Tcms:Invitation:BaseUrl` ← `TCMS_BASE_URL` (the OIDC SPA
    origin reads it too), `Tcms:Invitation:FromAddress` ← `TCMS_MAIL_FROM`, `Tcms:Mail:Host`/`Port` ← `SMTP_HOST`/
    `SMTP_PORT`, `Tcms:Auth:Oidc:ApiBaseUrl` ← `TCMS_API_BASE_URL`,
    `Tcms:Auth:Social:{Github,Gitlab,Google}:ClientId`/`ClientSecret` and `…:Gitlab:BaseUrl` ← `TCMS_SOCIAL_*`.
    **An empty `Gitlab:BaseUrl` is refused at start** (seen in the container), so compose defaults it to
    `https://gitlab.com`. No template gained a variable.
  - **Compose.** `migrate`, `backend` and `operator` (D49) share the tag `<project>-backend`, so `up --build` refreshes
    the verbs' image too. A `pgdata` volume Java created needs `docker compose down -v` first.
  - **Gate:** the grep prints nothing; `dotnet build` 0 warnings; `format --verify-no-changes` exit 0; 22 non-integration
    projects pass (4,661 tests); `.Ops.|.Schema.` 95 passed, and `IssueFactProjectionTests` run besides (D51);
    `docker build` exit 0, the image carries §5's `HEALTHCHECK`, user 10001; under `tcms-i1`, `backend` `healthy` after
    7 s, `migrate` exit 0, readiness `{"status":"UP"}`, `seed-demo-data` exit 0, `config --services` the four.
  - **Also run:** the four owner verbs on `operator` (exit 0), and `provision-company` from empty volumes.
    `export-company` refuses a company with no project (empty `case_status`; the Java's sentinel list, so shared) and
    exports `northwind`. Owner verbs print `Cannot load library libgssapi_krb5.so.2` and an `Error:` line for it on a
    successful run: Npgsql's GSS probe, harmless.
  - **Not verified:** lane B's `.env`; SSO or LDAP sign-in against the stack; any mail relay (D52).
  - **`packages` is red as D16 expects, and by one test more than it names:** `packages/client` 173 passed, 4 failed —
    three in `citedFiles.test.ts` and `tierClaims.test.ts`'s "reads every corpus". S1's deliverable covers both.
  - No commit by this task: Plan Queue commits (the `feat!:` message in the prompt is the intended one).

### S1 — The citation check reads the .NET tree (packages)

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `npx vitest run src/test/citedFiles.test.ts src/test/tierClaims.test.ts` passes in
`packages/client`. `corpus.ts` scans `backend/src`, `backend/tests` and `backend/tools` for `.cs` and skips `*.g.cs`.
Each new root contributes files and citations (the per-corpus guard). `citedFiles.test.ts` finds C# citations
(backticks, `<c>…</c>`) and resolves a `.java` name against `docs/dotnet-port/java-inventory.tsv`'s `file` column
(§7, D6). `proseOf` reads `.cs` comments. `packages/client/src/core/identifiers.ts` and `corpus.ts` cite files that
exist. A live-authority citation names the .NET file, and a history citation stays as it is (§7).
**Depends on:** I1 (the renamed tree).
**Budget:** ~110k — floor 25k, `tooling` skills 8k, plan §7 D6 3k, `corpus.ts`, `citedFiles.test.ts`,
`tierClaims.test.ts` (~1,100 lines) 16k, the test's first red output over the C# tree (a few hundred names) 15k, 4
files written 14k, runs 8k, churn ×1.2
**Gate: own tests** — in `packages/`: `npm run build`, `npm run lint --workspaces`, `cd client && npx vitest run
src/test/citedFiles.test.ts src/test/tierClaims.test.ts src/core`. No product code changes, so no coverage floor
applies; As built says so. Do not run the unfiltered suite.

- C# notation: `//` and `///` comments, XML doc `<c>path</c>` and backticks. Add `cs|csproj|slnx|props` to
  `EXTENSIONS`. The three javadoc patterns retire with the Java. Strike them through with "→ superseded" in the
  file's header prose; never delete the history.
- An unresolved name in the C# tree is fixed at the comment (`backend/**`) only when it is a live-authority
  citation, and those edits are in this task. A name that is history resolves through the inventory rule.
- `CITED_BUT_ABSENT_BY_DECISION`'s "excuses nothing that has stopped needing it" may now fire on entries only the
  Java cited. Take those entries out.
- **Not in S1:** `frontend/src` (S2); `scripts/publish-public/public.patch`'s hunk over this file (I2).
- **As built (2026-12-19):**
  - **Corpus.** `corpus.ts` reads `backend/{src,tests,tools}` for `.cs`, skips `*.g.cs`, and `proseOf` steps over C#
    string literals before it looks for a comment (a test in `tierClaims.test.ts` pins it). `bin`, `obj` and
    `TestResults` are now pruned: the integration tests copy the repository under `bin/`, so a deleted file would
    have resolved on any machine that had built.
  - **Citations.** Backticks, `<c>path</c>`, and `<c>XTest</c>` / `<c>XTests</c>` (D53). A `.java` name or Java package
    directory resolves against `docs/dotnet-port/java-inventory.tsv`. The first run over C# had 123 of 725 names
    unresolved; almost all were Java test classes in port comments.
  - **Comments.** `identifiers.ts` now names `DisplayKeys.cs` (live authority). `corpus.ts`'s `build.gradle.kts`
    sentence is past tense (history). No comment under `backend/**` changed: no unresolved name there was a live one.
  - **Excuse list.** Out, cited by nothing but the list itself: `allure-results/`, `UnmatchedTest.java`,
    `data-model.md`, `integrations.md`, `docs/handoff/`, `docs/handoff/35-…`, and the four dated plans and audits only
    the Java cited. In: `application.yml`, `build.gradle.kts`, `package-info.java`, `manifest.json`,
    `repo/docs/specs/openapi.yaml`.
  - **Gate:** `npm run build` exit 0; `npm run lint --workspaces` exit 0; the two checks and `src/core` 6 files, 101
    tests passed. A throwaway `.cs` file naming four absent files reported those four, and no real name beside them.
    No product code changed, so no coverage floor applies.
  - **Not verified:** history citations that now resolve were not read one by one for a comment that still treats a
    Java file as today's authority.
  - No commit by this task (I3 was running beside it): Plan Queue commits, with the prompt's intended message
    `test(packages): cited files and tier claims read the C# backend (033 S1)`.

### S2 — The frontend's citations of the Java

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/lib/attachments.ts`, `features/dashboard/DashboardPage.tsx`, `app/noVelocity.test.ts`,
`lib/reportDocument.ts` and `features/runs/ExecutionPage.test.tsx` cite the .NET files that hold today's rule:
`application.yml`'s limits → the storage options, `HealthTileOrderTest.java` → its .NET port,
`build.gradle.kts`'s declared inputs → `Tcms.ArchitectureTests`' `NoVelocityAnywhereTests`,
`ReportDocument.java` → its .NET port. Where a sentence's argument was Gradle-specific (the declared inputs), it is
rewritten or struck through with "→ superseded". S1's `citedFiles.test.ts` and `tierClaims.test.ts` pass.
**Depends on:** S1 (the check it is measured by).
**Budget:** ~70k — floor 25k, `fe-react` skills 10k, plan §7 2k, the five files 6k, `docs/dotnet-port/ledger.tsv`
lookups 3k, edits 6k, runs 5k, churn ×1.2
**Gate: own tests** — in `frontend/`: `npm run build`, `npm run lint`, `npx vitest run src/app/noVelocity.test.ts
src/features/dashboard src/features/runs/ExecutionPage.test.tsx`; in `packages/client`: `npx vitest run
src/test/citedFiles.test.ts src/test/tierClaims.test.ts` (read-only run). Comments only, so no coverage floor
applies. Do not run the unfiltered suite.

- Look each .NET file up in `docs/dotnet-port/ledger.tsv` (`dotnet_type`) and confirm it exists on disk. Never
  guess a name.
- **Not in S2:** any behaviour change in the SPA.
- **As built (2026-12-19):**
  - **Repointed, comments only, in the five files.** `attachments.ts`: the limits are `StorageOptions.MaxFileBytes`
    and `MaxRequestBytes` (`backend/src/Tcms.Storage/StorageOptions.cs:44,51`), applied by `WithUploadLimits`
    (`UploadLimits.cs`); the empty-file sentence is D57. `DashboardPage.tsx`: D57. `noVelocity.test.ts`:
    `NoVelocityAnywhereTests.cs`, and the Gradle declared-inputs argument struck through. `reportDocument.ts`:
    `ReportDocument.cs`, `ReportModel.cs`, and `JsonReportRenderer`'s own serializer options where it named
    `ObjectMapper`. `ExecutionPage.test.tsx`: "the backend's sources and tests", since `backend/src` holds no tests.
  - **Gate:** `npm run build` and `npm run lint` exit 0; vitest 4 files, 45 tests passed; `citedFiles.test.ts` and
    `tierClaims.test.ts` 10 passed. The grep prints one line, struck through:
    `features/dashboard/DashboardPage.tsx:34`.
  - **Found, not fixed** (backend, not S2's): the four upload endpoints' `413` details say "10 MB" as text, and the
    SPA's `MAX_UPLOAD_BYTES` is a constant, so neither follows a changed `Storage:MaxFileBytes`.
  - `Status:` left as it is (I3 may still be running beside this task). No commit by this task: Plan Queue commits,
    with the prompt's message `docs(frontend): cite the .NET backend (033 S2)`.

### I2 — CI and the public mirror run the .NET backend

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `ci.yml`'s `backend` job is D8's per-push job and gates `lab` and `public`. The Java job and the
`backend-dotnet` job are gone, with no `uv`, pytest or `check.py` step left. `tests.yml`'s `backend` runs the whole
.NET solution nightly with no `TCMS_TEST_TARGET`. `scripts/publish-public/overlay/.github/workflows/ci.yml`'s
`backend` builds and runs every .NET test on `ubuntu-latest`. `public.patch` applies, and it carries an `[Ignore]`
hunk for each .NET test that reads `deploy/` (computed) and no Java hunk. `actionlint` passes, and
`scripts/publish-public/publish.sh --out <scratch>` exits `0` over the committed tree.
**Depends on:** S2 (`publish.sh` clones committed `master`, and `public.patch` patches S1's `citedFiles.test.ts`).
**Budget:** ~120k — floor 25k, `devops` skills 16k, plan §4 D8 3k, `ci.yml` (~420 lines) and `tests.yml` 14k, the
publish kit (`publish.sh`, `public.patch`, overlay `ci.yml`, `strip-paths.txt`, `forbidden.txt`) 10k, edits 18k,
`publish.sh` run and the patch regeneration 12k, churn ×1.2
**Gate: own tests** — `actionlint .github/workflows/*.yml scripts/publish-public/overlay/.github/workflows/ci.yml`;
the job's own steps run locally in a `git archive HEAD` copy (`dotnet build`, one `dotnet test` per Docker-free
project); after committing (close-out step 5), `scripts/publish-public/publish.sh --out
"$SCRATCH/tcms-public"` exits `0`, then in that copy `cd backend && dotnet build Tcms.slnx` and `dotnet test` on each
project holding an `[Ignore]` hunk (those tests reported skipped). Do not run the unfiltered suite.

- Compute the `[Ignore]` set: `grep -rlnE 'deploy/(compose\.prod|deploy\.sh|README|shanks)' backend/tests`. Each
  hit gets `[Ignore("deploy/… is not part of the public copy of this repository")]`, the Java hunk's wording. This
  is the existing practice for the public copy only. The private tree's tests are not edited.
- `public.patch` is regenerated against a fresh copy (`publish.sh`'s own error says so). Its `CLAUDE.md` hunk is
  re-anchored on today's text. DOC1 re-anchors it again after it rewrites `CLAUDE.md`.
- `publish.sh` builds from committed `master`, never the working tree. So the gate's last two commands run after
  the work commit, and a failure is fixed in a follow-up commit before the prompt is deleted.
- Keep every existing comment's reasoning that still holds. Strike through the compile-only argument with
  "→ superseded" (D8).
- **Not in I2:** `deploy.yml` (I3). No push, no `gh workflow run` (H1).
- **As built (2026-12-19):**
  - **`ci.yml`.** `backend` (`backend — build + format + tests (NO integration tests)`): build, `dotnet format
    --verify-no-changes`, one `dotnet test` per Docker-free project, artifact `backend-unit-test-results`. `lab` and
    `public` already name `backend` in `needs`. The Java job and `backend-dotnet` are gone, with `uv`, pytest and
    `check.py`.
  - **`tests.yml`.** One `backend` job: `dotnet test Tcms.slnx`, no `TCMS_TEST_TARGET`, artifact
    `backend-test-results`, 60 min timeout.
  - **Public copy.** The overlay's `backend` builds, format-checks and runs the whole solution on `ubuntu-latest`.
    `public.patch` was regenerated: the `CLAUDE.md` hunk (the shanks row, the struck shanks paragraph, "What CI does
    and does not run", "Push after each lane"), one `[Ignore]` on `StorageRootConventionTests.
    Should_BeBindMountedInProduction_When_ItIsADefaultRoot` (the only test the grep leads to, three cases), and
    `citedFiles.test.ts` without the `deploy/README.md` entry. No Java hunk.
  - **Gate (how it ran: D58).** `actionlint` exit 0 on all workflows and the overlay. The `backend` job's three `run:`
    scripts, read out of the YAML, in a `git archive HEAD` copy: exit 0, 22 test projects, no failure. `publish.sh
    --out` exit 0 (1161 commits). In that copy: `dotnet build` 0 warnings, `format --verify-no-changes` exit 0, the 22
    Docker-free projects pass with those 3 cases skipped; `packages` build, then `citedFiles` and `tierClaims` 10/10.
  - **gitleaks** in `publish.sh` reports 16 findings, above the "8 known" its message names. The eight added are .NET
    test files (`SocialOptionsTests`, `CredentialProtectionTests`, `IdentityProviderBodies`,
    `TestCertificateAuthority`, `ConfigConventionTests`); one flagged line of each was read and is a fixture. The
    message's number was not changed.
  - **Found, not fixed: both `tcms-lab` runners (`shanks`, `shanks-2`) are offline** (`gh api
    repos/{owner}/{repo}/actions/runners`, 2026-12-19), and `gh run list` shows the recent scheduled `tests` runs
    cancelled after 31–37 h and one still queued. H1 step 2 needs a runner back.
  - **Built and unverified:** no workflow has run on a runner, private or public. Testcontainers on
    `ubuntu-latest` and on the runner, and `setup-dotnet` there, are unobserved. `Tcms.IntegrationTests` was not run
    by this task; `ExportTablesTests` (D47) keeps `tests.yml` and the public `backend` job red until it is decided.
  - No commit by this task: Plan Queue commits, with the prompt's message `ci: build, test and publish the .NET
    backend (033 I2)`.

### I3 — Production deploys the .NET backend

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `deploy/compose.prod.yaml` runs `migrate` (one shot, owner credentials only) and then `backend`
(app credentials only, D9's mapping computed from the code, §6's OTel pass-through, no `SPRING_*` or JVM variable).
`docker compose -f deploy/compose.prod.yaml --env-file <a scratch env with D9's names> config -q` passes. A local
rehearsal of the image under `compose.prod.yaml` reaches `healthy`. `deploy.yml` builds the image with `context:
.`/`file: backend/Dockerfile` and prints `migrate`'s logs when the health wait fails, and so does `deploy.sh`.
`provision-host.sh` writes D9's names. The Caddyfile keeps `/actuator/*` refused. `deploy/README.md` holds "Cutting
an instance over to the .NET backend": the env-file diff, the wipe and re-create commands derived from
`provision-host.sh` and `10-tcms-roles.sql`, the blob directories, and the re-provision commands, in §8's order.
**Depends on:** I1 (the image and its `HEALTHCHECK`).
**Budget:** ~140k — floor 25k, `devops` skills 16k, plan §4 §6 §8 D9 D10 D11 6k, `compose.prod.yaml` (~370 lines),
`deploy.sh`, `deploy.yml`'s `image`/`deploy`/`lab` jobs, `provision-host.sh`'s env and database sections 30k, the
options classes (shared with I1's computation) 4k, edits 22k, rehearsal read-back 10k, churn ×1.2
**Gate: own tests** — `docker compose -f deploy/compose.prod.yaml --env-file "$SCRATCH/tcms.env" config -q`;
`actionlint .github/workflows/deploy.yml`; `bash -n deploy/deploy.sh deploy/shanks/provision-host.sh`, and
`shellcheck` on both when installed (else say so); the rehearsal: `COMPOSE_PROJECT_NAME=tcms-i3 docker compose up -d
postgres` (5432) from the repo root, `docker build -f backend/Dockerfile -t ghcr.io/akotrulev/tcms-backend:0.0.0-rehearsal
.`, then `TCMS_VERSION=0.0.0-rehearsal docker compose -p tcms-i3-prod -f deploy/compose.prod.yaml -f
"$SCRATCH/rehearsal.override.yaml" --env-file "$SCRATCH/tcms.env" up -d`; `migrate` exits `0`; the backend reports
`healthy` within 90 s; `down -v` for both projects. No test suite: this task writes no code under test.

- The rehearsal override lives in the scratch directory and is never committed. It points the bind-mounted blob
  directories at scratch paths and moves the pinned network's subnet if it collides on the Mac. The scratch
  `tcms.env` uses the local compose's passwords.
- The `mem_limit` comments couple it to `JDK_JAVA_OPTIONS`. Rewrite them for .NET's container-aware GC, and keep
  the three bounds and their reasons.
- The LDAPS/OIDC private-CA note ("mount the truststore and name it to the JVM", `deploy/README.md`) becomes the
  .NET form: mount the CA bundle and set `SSL_CERT_FILE` or `SSL_CERT_DIR`.
- **Not in I3:** touching any deployed box, `ssh`, a push or a dispatch (D11, H1).

- **As built (2026-12-19):**
  - **Compose** (`deploy/compose.prod.yaml`). `migrate` (owner string only) → `backend` (app string only) and
    `operator` (profile, owner string, invitation and mail settings, the blob mounts). All three keep the memory, CPU,
    PID and log bounds. `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (D44); D55's two settings. `OTEL_*` and
    `Tcms__Environment` go to `backend` and `operator`. No `SPRING_*`, JVM or storage-root variable: the three roots
    are the code's defaults.
  - **Mail** (D52, open question 5). `Tcms__Mail__Host`/`Port` ← `SMTP_HOST`/`SMTP_PORT` (587 as before).
    `SMTP_USERNAME`/`PASSWORD` are not passed: no key exists. The compose file and the runbook say so.
  - **Deploy.** `deploy.yml`: `context: .`, `file: backend/Dockerfile`, D56's exit paths. `deploy.sh`: the same, and
    its health-wait log read now passes `--env-file`, without which compose could not interpolate the file.
  - **`provision-host.sh`** writes D9's names and `TCMS_ENVIRONMENT=lab`. It also lacked
    `TCMS_IDENTITY_SECRET_KEY`, `TCMS_INTEGRATION_SECRET_KEY` (both required by compose) and the `raw-reports`
    directory; all three added. The `TCMS_JAVA_OPTS` repair `sed` is gone.
  - **Lint.** `shellcheck` 4 findings in `provision-host.sh` and `actionlint` 1 in `deploy.yml`'s `preflight` were
    there before; fixed. The version check is now `[[ =~ ]]`, which also refuses a value with a newline.
  - **Docs.** Caddyfile comment (`deploy/shanks/Caddyfile:237`). `deploy/README.md`: the cutover runbook in §8's
    order, with a backup and a way back that §8 does not have; the CA note is `SSL_CERT_FILE`/`SSL_CERT_DIR`.
  - **Gate:** `config -q` exit 0, also with the env file `provision-host.sh`'s template writes; `actionlint` and
    `shellcheck` exit 0; `bash -n` exit 0; `StorageRootConventionTests` 10 passed. Rehearsal from empty volumes:
    `migrate` exit 0, `backend` `healthy` 11 s after `up -d` started, 20 PIDs at rest; a failed sign-in with
    `X-Forwarded-For: 203.0.113.9` logged `client_ip=203.0.113.9`; `telemetry export off`, and `on` with an
    endpoint; both projects `down -v`. The scratch env used random passwords; the override moved the subnet (172.28
    was taken here) and used `host-gateway`.
  - **Also run** on the scratch stack: the runbook's drop and re-create, then `migrate`; its `sed` rename; its
    `pg_dump` and `pg_restore`; `provision-company`, `grant-instance-admin` and `seed-demo-data`; the private-CA
    variables against a local TLS server (both trust it, public roots stay).
  - **Built and unverified:** no deploy path has run on a box or a runner. `deploy.yml`'s image build (amd64), the
    `ssh`, `sudo` and `provision-host.sh` steps, the blob wipe and the tar archives have not run.
  - **Found, not fixed** (`backend/Dockerfile` is not I3's): the image takes `VERSION` for its label only, so
    telemetry's `service.version` does not follow the release.
  - `Status:` left as it is (the close-out's rule for a task running beside another). No commit by this task: Plan
    Queue commits, with the prompt's message `deploy: production runs the .NET backend, with a cutover runbook
    (033 I3)`.

### R1 — Plan 024 re-based on the .NET tree

**Stack:** `docs` · **Agent:** `solution-planner`
**Deliverable:** `docs/plans/024-ai-first-workspace-system.md` §1, §3 and §5 name the .NET tree as it is after I1
(`backend/src/Tcms.<Module>`, `backend/tests/…`) and the agents `be-dotnet`, `qa-api-dotnet`, `qa-ui-dotnet`. No
Java path, `be-java` or `qa-*-java` is left in them. 024's Status still says paused, and now names 033 G1 as the
condition (DOC1 lifts it, D12).
**Depends on:** — (it edits one file no other task touches).
**Budget:** ~60k — floor 25k, 024's header, §1, §3, §5 (~400 lines) 14k, 032's §3 tables for the module projects
4k, edits 10k, churn ×1.2
**Gate: none** — a plan edit; the check is `grep -nE 'backend/src/main/java|be-java|qa-[a-z]+-java|gradle'
docs/plans/024-ai-first-workspace-system.md` printing nothing inside §1, §3, §5.

- Change only §1, §3, §5 and the Status line, as 024's pause note says. Do not edit its features, decisions or
  answered questions.
- **Not in R1:** lifting the pause (DOC1).
- **As built (2026-12-16):** done outside this plan's queue, in 024's own branch, merged into `master` at
  `1f124cfa` (D19). 024's §3 and §5 name `backend/src/Tcms.<Module>`, `backend/db/migrations` and the agents
  `be-dotnet`, `qa-api-dotnet`, `qa-ui-dotnet`, `qa-llm-dotnet`; its Status names this plan's G1 as the condition.
  The gate's grep is not empty, and D19 says which lines it still prints and why. Built but unverified: the
  folders `Board/`, `Release/` and `Agent/` under `Tcms.Tracker`, which 030 had not built; 024 says so itself.

### G1 — The whole plan, gated once on the renamed tree

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test of the .NET solution passes in one run from `backend/`. The frontend and packages
suites, lint and builds pass. The image builds, and the compose stack is `healthy` and seeds. `actionlint` passes,
and `publish.sh --out` succeeds. Branch coverage is ≥ 80% over the code this plan wrote. The telemetry smoke finds
§6's signals. `Status:` names what is built, what is unverified, and the exact state H1 starts from.
**Depends on:** I2, I3 (and through them every task above).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k, plan §5 §6 4k, the whole set's read-back 30k + 2k × 18 tasks,
the fix loop ~25k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do case "$p" in *IntegrationTests*) ;; *) dotnet test "$p" || break ;; esac; done
dotnet test tests/Tcms.IntegrationTests
cd .. && docker build -f backend/Dockerfile .
cp -n .env.example .env && COMPOSE_PROJECT_NAME=tcms-g1 docker compose up -d --build   # poll docker inspect tcms-g1-backend-1 → healthy
COMPOSE_PROJECT_NAME=tcms-g1 docker compose run --rm backend seed-demo-data            # → 0
(cd frontend && npm install && npm run build && npm run lint && npm run test:run)
(cd packages && npm install && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out "$SCRATCH/rel")
actionlint .github/workflows/*.yml && scripts/publish-public/publish.sh --out "$SCRATCH/tcms-public"
base=$(git log --diff-filter=A --format=%h -1 -- docs/plans/033-dotnet-cutover.md)
git diff -M --name-status "$base" HEAD -- backend/src | awk '$1=="A"||$1=="M"||($1 ~ /^R/ && $1!="R100"){print $NF}'
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f deploy/local/docker-compose.yml up -d
(cd backend && OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Operator.")
deploy/local/smoke.sh <trace-id> tcms.operator.seed.refusals          # + span operator.migrate_gherkin_source
docker compose -f deploy/local/docker-compose.yml down -v
COMPOSE_PROJECT_NAME=tcms-g1 docker compose down -v                    # and remove .env if this run created it
```

- The diff uses rename detection: without `-M`, every file I1 renamed would count as written by this plan.
- The fix loop of plan-format §5. A `Q` test believed wrong (D-entries from P1 onwards) is resolved with the user
  here.
- Write H1's starting state into `Status:`: the commits to push, the exact `/etc/tcms/tcms.env` diff from
  `deploy/README.md`, and that the lab must be wiped first (D11).
- **Writes no documentation.** DOC1 and DOC2 do.
- **As built (2026-12-19):**
  - **.NET:** `dotnet build Tcms.slnx` 0 warnings; `format --verify-no-changes` exit 0; the 22 Docker-free projects,
    one at a time, 4,668 tests passed; the integration project 4,123 of 4,124 in 5 m 54 s, the red one
    `ExportTablesTests` (D47, D60). Stub table empty (310 of 310 ported, P1).
  - **SPA and packages:** `build`, `lint`, `test:run` pass in both: frontend 225 files / 3,222 tests, packages 31
    files / 650. `pack:release` wrote the CLI and MCP tarballs. Under npm 10.9.9 `npm install` strips `libc` fields
    from both lockfiles; they were put back, unchanged.
  - **Image and stack:** `docker build` exit 0; under `tcms-g1`, from empty volumes, `migrate` exit 0, `backend`
    `healthy`, readiness `{"status":"UP"}`, `seed-demo-data` exit 0; `down -v`. `.env` existed before the run and
    stays.
  - **CI files and the public copy:** `actionlint` exit 0, the overlay included. `publish.sh --out` run from a scratch
    clone whose `master` holds this task's files (D58): exit 0.
  - **Coverage** over the 234 files of the diff (187 with code): 86.3% of branches (2,577 of 2,985), 96.1% of lines,
    unit and integration merged.
  - **Telemetry:** `.Operator.` with OTLP on, 67/67; `smoke.sh` found the spans `operator.seed_demo_data` and
    `operator.migrate_gherkin_source`, a log line on the seed's trace and `tcms.operator.seed.refusals`. From the
    image: `telemetry export on`/`off`.
  - **Fixed (D59):** request URLs in logs and spans. `TcmsApp.cs` (framework at `Warning`),
    `PublicRouteLimitMiddleware.cs` (templated `url.path`, 100% of branches), with `RequestLoggingTests` and
    `Should_KeepTheTokenOutOfTheRequestSpan…`, seen red before the fix. Against the image with export on, probe tokens
    appear in no log line, in Loki or in any span.
  - **One run that was not a result:** an integration run started beside this task's own image rebuild and stack
    restart, with another project's containers busy on the same daemon, failed all 4,124 in `OneTimeSetUp`
    (`ResourceReaperException: Initialization has been cancelled`) with no test executed. Run again alone: the result
    above.
  - **Seen, not fixed:** each backend start prints a `libgssapi_krb5.so.2` load error (harmless, known since 026) and
    ASP.NET Core's ephemeral data-protection key warnings. gitleaks' count in `publish.sh` still exceeds the "8 known"
    its message names (I2). I3's two: the upload `413` texts say "10 MB", and telemetry's `service.version` does not
    follow the release.
  - **Runners:** none registered (`total_count: 0`), one `tests` run queued. See Status, H1 step 4.
  - **No merge:** `master` holds nothing this branch lacks. No commit by this task: Plan Queue commits, with the
    prompt's message `chore: 033 gated whole on the .NET backend (033 G1)`.

### DOC1 — The repository's own documents describe the .NET backend

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `CLAUDE.md` describes the .NET backend from the code at HEAD:

- What this is: ASP.NET Core + React.
- Authoritative documents: the three generated contract copies, the third at `backend/src/Tcms.Http/Contract/`.
- Commands: the `backend/` block, with `dotnet`, the `migrate` and `health` verbs and the six verbs the Java
  registered in `OperatorCommands.java` (`provision-company`, `issue-invitation`, `grant-instance-admin`,
  `export-company`, `migrate-gherkin-source`, `seed-demo-data`).
- CI: D8.
- Test-harness rules: the `Out-of-source inputs` rule retired with Gradle's cache, and the cited-files corpus now
  `backend/{src,tests,tools}`.
- Tenancy: the DI-scoped company context, `CompanyConnectionInterceptor`, and the `@Transactional(readOnly = true)`
  trap replaced by "a company-owned query with no company throws `CompanyContextMissingException`".
- Backend: projects per module, `Tcms.ArchitectureTests`' `ModuleRules`, DbUp migrations as `tcms_owner` with the
  real `V` count, `SchemaModelTests` in place of `ddl-auto: validate`, warnings as errors.
- Working agreement: the Spring `${VAR:?}` trap restated for .NET configuration.
- Plugin skills: the Java backend gone.
- Lane B: the ports.

Each superseded statement is struck through with "→ superseded". `docs/specs/tenancy-invariants.md`,
`docs/specs/parallel-work-rules.md`, `docs/agent-context/be-dotnet.md`, `qa-api-dotnet.md`, `devops-engineer.md`,
`tooling-engineer.md`, `be-planner.md` and `data-architect.md` say the same. `README.md`'s backend lines agree.
024's pause line is replaced by "Resumed (033 G1, <date>)" (D12). `publish.sh --out` still applies `public.patch`.
**Depends on:** G1, R1.
**Budget:** ~140k — floor 25k, documenter skills 10k, plan §4 §5 D-list 6k, `CLAUDE.md` (~340 lines) 14k, the
.NET code read for each claim (`TcmsApp`, `CompanyConnectionInterceptor`, `ModuleRules`, `MigrateVerb`,
`OperatorVerbs`, `HealthEndpoint`) 16k, the two specs and six agent-context files 22k, edits 26k, churn ×1.2
**Gate: own tests** — the documenter's doc lint over the documents it touched; `cd packages/client && npx vitest
run src/test/matrixCopies.test.ts src/test/citedFiles.test.ts` (README and specs are read by them); after the
commit, `scripts/publish-public/publish.sh --out "$SCRATCH/tcms-public"` exits `0`.

- Every claim comes from the code at HEAD, never from this plan. The plans' `As built` notes are leads.
- `public.patch` carries a `CLAUDE.md` hunk (the public CI wording). If `publish.sh` reports that the patch no
  longer applies, re-anchor that hunk on the new text with the same public edits, in a follow-up commit.
- **Not in DOC1:** `docs/features.md`, `deploy/README.md`, `docs/business-model/`, the delivery note (DOC2, after
  H1).

### H1 — The production cutover

**Stack:** `human` · **Owner:** Aleksandar
**Deliverable:** The lab and production run the .NET backend at a released semver over wiped databases and blob
directories, with their companies re-provisioned. The first `tests.yml` run of the .NET suite on the runner is
green. The semver and dates are recorded in this block's `As built`.
**Depends on:** G1 (the commits to push and `deploy/README.md`'s runbook).
**Budget:** — (the user's time; no session)
**Gate: none** — the user's checks are §8's: `migrate` exit `0`, `tcms-backend-1` `healthy`, a sign-in through a
fresh invitation.

- §8, in order. Wipe the lab before the first push (D11).
- Nothing in this plan performs any of it.

### DOC2 — Operators' documents and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `deploy/README.md` matches what H1 actually did. `docs/features.md` describes the health
probes, the operator verbs and the upgrade-by-wipe where they moved. `docs/business-model/` is re-traced where a
dated `D<n>` in 026–033 changed observable behaviour (each such decision listed, with the area it touched or
"none"). `docs/deliveries/033-dotnet-cutover.md` states what operators can do now, what works differently (env
names, `migrate` one-shot, health groups, `HEALTHCHECK`, telemetry variables, the wipe), the *Not delivered* table
and D13's follow-ups. The plan is filed.
**Depends on:** H1, DOC1.
**Budget:** ~120k — floor 25k, documenter skills 10k, plan §8 D9–D13 and H1's As built 6k, `deploy/README.md`,
`docs/features.md` 10k, the D-entries of 026–033 that changed behaviour (a grep of "Plan reading" / "Built:") 20k,
edits and the delivery note 24k, churn ×1.2
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries`.

- The delivery note's *Not delivered* rows come from `As built` notes and open `D<n>`s, never from intent.
- **Filing duty:** DOC2 is the last task. When its prompt block is deleted, it files the plan (close-out step 8).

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

Run them one session each; each block is complete on its own. Every gate runs **locally** with Docker running. No
task uses shanks or `~/bin/tcms-remote`, runs `ssh`, pushes, or dispatches a workflow: H1 is the user's. Until P1
has run, no task edits anything under `backend/` (the Java), and only Q1 and P1 run it. Plan 033 starts only after
plan 032 is filed.

What runs together: by default nothing (CLAUDE.md "Running work in parallel — don't"; ask before a second session).
Where the user agrees, these pairs have disjoint files and build different trees. ~~R1 can run beside any
task~~ → R1 has landed (D19). Q1 and B1 landed on 2026-12-19. After I1, I3 can run beside S1, S2 and I2: I3 edits
only `deploy/` and `.github/workflows/deploy.yml`, and builds the image from `backend/`, which those three do not
touch. Every other task shares the .NET solution or a file with the task above it.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| Q1 | `qa` | `qa-api-dotnet` | none | — | ~145k |
| B1 | `be` | `be-dotnet` | Q1 | — | ~95k |
| B2 | `be` | `be-dotnet` | B1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~145k |
| B4 | `be` | `be-dotnet` | B3 | — | ~85k |
| O1 | `be` | `observability-engineer-dotnet` | B4 | — | ~70k |
| C1 | `be` | `be-dotnet` | O1 | — | ~150k |
| C2 | `be` | `be-dotnet` | C1 | — | ~150k |
| W1 | `qa` | `qa-explorer` | C2 | — | ~130k |
| P1 | `be` | `be-dotnet` | W1 | — | ~150k |
| Q2 | `qa` | `qa-api-dotnet` | P1 | — | ~115k |
| I1 | `infra` | `devops-engineer` | Q2, B4 | — | ~140k |
| S1 | `ts` | `tooling-engineer` | I1 | I3 | ~110k |
| S2 | `fe` | `fe-react` | S1 | I3 | ~70k |
| I2 | `infra` | `devops-engineer` | S2 | I3 | ~120k |
| I3 | `infra` | `devops-engineer` | I1 | S1, S2, I2 | ~140k |
| G1 | `be` | `be-dotnet` | I2, I3 | — | ~140k |
| DOC1 | `docs` | `documenter` | G1, R1 | H1 | ~140k |
| — (H1) | the production cutover (§8) | **Aleksandar** | G1 | DOC1 | the user's time |
| DOC2 | `docs` | `documenter` | H1, DOC1 | — | ~120k |

R1 (2026-12-16, D19), Q1, B1, B2, B3, B4, O1, C1, C2, W1, P1, Q2, I1, S1, I3, S2, I2 and G1 (2026-12-19) have landed and their prompts are deleted; every prompt below is live. H1 is the user's and has no prompt.

---

### DOC1 — The repository's own documents describe the .NET backend (documenter, docs)

````
Depends on: G1, R1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/033-dotnet-cutover.md: make CLAUDE.md, the specs and the
agent-context files describe the .NET backend that now runs, from the code at HEAD, and lift plan 024's pause.

Read, in this order:
1. CLAUDE.md (whole: it is the main subject).
2. Plan 033: §4, §5, §6, D3–D10, D12, task DOC1, every As built (leads, not evidence), and
   "Close-out — every task".
3. The code each claim rests on: backend/src/Tcms.Server/TcmsApp.cs, Program.cs, OperatorVerbs.cs,
   HealthEndpoint.cs, MigrateVerb.cs; backend/src/Tcms.Tenancy/Persistence/CompanyConnectionInterceptor.cs,
   TcmsDbContext.cs; backend/tests/Tcms.ArchitectureTests/ModuleRules.cs; `ls backend/db/migrations`;
   compose.yaml; .github/workflows/ci.yml, tests.yml.
4. docs/specs/tenancy-invariants.md, docs/specs/parallel-work-rules.md, docs/agent-context/be-dotnet.md,
   qa-api-dotnet.md, devops-engineer.md, tooling-engineer.md, be-planner.md, data-architect.md; README.md.

Deliverable: CLAUDE.md describes the .NET backend:
- What this is: ASP.NET Core + React.
- Authoritative documents: three generated contract copies, the third at backend/src/Tcms.Http/Contract/.
- Commands: the backend/ block with dotnet, migrate, health and the six verbs of the Java's OperatorCommands.java
  (provision-company, issue-invitation, grant-instance-admin, export-company, migrate-gherkin-source,
  seed-demo-data).
- CI: D8.
- Harness rules: Out-of-source inputs retired with Gradle's cache; the cited-files corpus is backend/{src,tests,tools}.
- Tenancy: the DI-scoped context, CompanyConnectionInterceptor, and the @Transactional trap replaced by
  CompanyContextMissingException.
- Backend: projects per module, ModuleRules, DbUp as tcms_owner with the real V count, SchemaModelTests,
  warnings as errors.
- Working agreement: the ${VAR:?} trap for .NET configuration.
- Plugin skills: the Java gone.
- Lane B ports.
Every superseded statement is struck through with "→ superseded". The two specs, the six agent-context files and
README.md agree. 024's pause line becomes "Resumed (033 G1, <date>)".

Traps:
- Every claim from the code at HEAD; "There is exactly one migration" is stale (count the files).
- public.patch carries a CLAUDE.md hunk, covering the `shanks-runner-details.md` row, the struck shanks paragraph
  under "Run the gates locally", "What CI does and does not run" and "Push after each lane". `publish.sh` builds
  local `master` (D58): after your commit, `git clone -q --no-local --branch "$(git rev-parse --abbrev-ref HEAD)" .
  "$SCRATCH/src" && git -C "$SCRATCH/src" branch -f master HEAD`, then run that clone's
  `scripts/publish-public/publish.sh --out "$SCRATCH/tcms-public"` (on `master`, run it in place). If the patch no
  longer applies, re-anchor the hunk with the same public edits in a follow-up commit.
- CI as built (I2): `ci.yml`'s `backend` is build, `dotnet format --verify-no-changes` and every Docker-free test
  project, gating `lab` and `public`; `tests.yml`'s `backend` is the whole solution nightly.
- README.md is compared with the roles spec by packages' matrixCopies test: keep the matrix untouched.
- From I1: the four owner verbs run as `docker compose run --rm operator <verb>`, the rest on `backend` (D49). A
  `pgdata` volume Java created needs `docker compose down -v`. The other agent-context files still say
  `backend-dotnet/`.
- From G1: ASP.NET Core logs at `Warning`, so there is no per-request log line, and a public route's secret is templated
  in the server span (D59; `TcmsApp.cs`, `PublicRouteLimitMiddleware.cs`). `be-dotnet.md`'s header says `backend/`
  since G1, and most of its body still says `backend-dotnet/`. `ExportTablesTests` is still red (D60).

Gate (own tests): the documenter's doc lint over the documents you touched; `cd packages/client && npx vitest run
src/test/matrixCopies.test.ts src/test/citedFiles.test.ts`; after the commit, publish.sh --out exits 0.

Not in DOC1: docs/features.md, deploy/README.md, docs/business-model/, the delivery note (DOC2, after H1).

Commit: `docs: CLAUDE.md, specs and agent context describe the .NET backend (033 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC2 — Operators' documents and the delivery note (documenter, docs)

````
Depends on: H1, DOC1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC2 of docs/plans/033-dotnet-cutover.md: bring the operator documents in line with the
cutover as H1 actually ran it, re-trace business behaviour where the port changed it, write the delivery note, and
file the plan.

Read, in this order:
1. CLAUDE.md.
2. Plan 033: §8, D9–D13, H1's As built (what the user did and what differed), task DOC2, and
   "Close-out — every task".
3. deploy/README.md, docs/features.md, docs/business-model/INDEX.md.
4. The behaviour-changing decisions of 026–033: `grep -n "Plan reading\|Built:" docs/plans/implemented/02[6-9]*.md
   docs/plans/implemented/03[0-3]*.md`, then each hit's decision.

Deliverable: deploy/README.md matches what H1 did; docs/features.md describes the health probes, the operator verbs
and the upgrade-by-wipe; docs/business-model/ re-traced where a 026–033 decision changed observable behaviour (each
listed with its area or "none"); docs/deliveries/033-dotnet-cutover.md states what operators can do now, what works
differently (env names, the migrate one-shot, health groups, HEALTHCHECK, telemetry variables, the wipe), the Not
delivered table, and D13's follow-ups.

Traps:
- Not delivered rows come from As built notes and open D<n>s, never from intent.
- From I1: document the owner verbs on the `operator` service (D49). `export-company` refuses a company with no
  project, as the Java did. Say what became of authenticated mail (D52).
- From G1: what works differently includes the logs: no per-request line, and requests are read from traces (D59).
- Screenshots, if any, come from the lab, never production; without them write `**Screenshots:** pending`.

Gate (own tests): the documenter's doc lint over the documents you touched and over docs/deliveries.

Filing duty: DOC2 is the last task. When your prompt block is deleted, file the plan (close-out step 8).

Commit: `docs: operators' documents and the 033 delivery note (033 DOC2)`.
Close out per the plan's "Close-out — every task" before you stop.
````
