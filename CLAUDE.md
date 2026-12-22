# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A self-hosted test case management system serving **multiple client companies from one
instance**. One deployable: an ASP.NET Core REST API (.NET 10) + React SPA. Not a test runner (it
ingests results), not a defect tracker (it links out), not public multi-tenant SaaS (companies are
provisioned by an operator command).

~~A Java system: Spring Boot REST API + React SPA.~~ → superseded 2026-12-19 (plan 033): the backend
was ported to .NET, the Java is deleted, and `backend/` is the .NET solution. A comment or plan that
names a Java file names history; `docs/dotnet-port/ledger.tsv` says which .NET type ported it.

**The hierarchy is load-bearing:** Instance → **Company** (a separate client organisation; the
isolation boundary) → **Project** (a whole client product, *not* a feature area) → suites.
"Payments" is a Feature or a suite, never a project. A suite is **flat** — a named collection whose
members are three arms (filed ∪ added ∪ tagged), not a folder in a tree.

## Authoritative documents

Precedence order where they overlap. Read the relevant one before coding against a shape — don't
guess, and don't let code and spec drift: several of these are compared against the code by tests.

| Document | Authority over |
|---|---|
| `docs/specs/openapi.yaml` | The REST contract. Source of **three** generated copies: `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts` and `backend/src/Tcms.Http/Contract/ContractModels.g.cs` (~~under `backend-dotnet/`~~ → superseded 2026-12-19). |
| `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` | The permission catalogue, the six roles (Manager, Member, Company Admin, Account Manager, Finance, Instance Admin) and two credential kinds, grants, naming. §A3 is the matrix; the ERD defers to it. |
| `docs/specs/2026-07-30-tcms-erd.md` | Entity design. **§0.1 is the `company_id` rule and the RLS exception list.** |
| `docs/specs/tenancy-invariants.md` | How isolation is actually enforced, in three layers, and the two silent RLS traps. |
| `docs/specs/permission-matrix-summary.md` | Convenience copy of §A3 (so is `README.md`); both are compared to the spec by `packages/client/src/test/matrixCopies.test.ts`. |
| `docs/specs/parallel-work-rules.md` | What may run concurrently and what may not. Read before any second lane. |
| `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` | The CLI/MCP capability surface. |
| `docs/specs/client-distribution.md` | How `@tcms/cli` and `@tcms/mcp` reach users (tarballs from the instance's `/downloads`, no registry). |
| `docs/specs/shanks-runner-details.md` | ~~The remote gate runner~~ → superseded 2026-12-16: gates run locally. Kept as the record. |
| `docs/features.md` | The product's feature inventory, written for a reader deciding what it does. |
| `docs/business-model/INDEX.md` | Reverse-engineered business model: 6 areas, entity lifecycles, flows, decisions. |

Design decisions state *the decision and its reason*. Several look arbitrary until you read the
failure mode they prevent — read the relevant section before changing behaviour it covers.

## Commands

**Three stacks, and no stack builds from the repo root.** The .NET solution in `backend/`
(~~Gradle in `backend/`~~ → superseded 2026-12-19), npm in `frontend/`, npm again in `packages/`
(`@tcms/client`, `@tcms/cli`, `@tcms/mcp` under their own workspace root). The only thing the root
runs is `docker compose`, which orchestrates the *system*.

```bash
# Local stack — Postgres 17 with the real two-role privilege split, a one-shot `migrate`, Keycloak
# and the backend image. Build context is the repo root: the image embeds openapi.yaml.
cp .env.example .env         # required: compose fails fast rather than defaulting a password
docker compose up --build    # curl http://localhost:8080/actuator/health/readiness
docker compose down -v       # -v also drops pgdata + tcmsblobs, so initdb re-runs the role script

# Operator verbs are the same image. The four that connect as the schema's owner run on `operator`:
# provision-company, issue-invitation, grant-instance-admin, export-company.
docker compose run --rm operator provision-company --slug=acme --name="Acme" \
  --admin-email=ops@acme.test --admin-name="A. Admin"

# The other verbs run on `backend` (migrate-gherkin-source, seed-demo-data).
# seed-demo-data fills an instance with two demo companies and everything under them, so every screen
# can be looked at against real data. Safe to re-run; no --reset, because this ships in the
# production image. Prints the sign-in addresses and the one shared password on the way out.
docker compose run --rm backend seed-demo-data          # lab: same command on the lab host
```

```bash
# AI is compose profile `assist` (`mcp` + `gateway`), off by default. In `.env` set COMPOSE_PROFILES=assist AND
# TCMS_ASSIST_ENABLED=true; building the gateway needs NODE_AUTH_TOKEN (read:packages) in the shell.
# A real installation: deploy/README.md, "Switching AI on".
docker compose --profile assist up --build             # curl http://127.0.0.1:8787/healthz
# packages/gateway is its own npm project (not in the packages/ workspace); build packages/ first.
cd packages/gateway && npm ci && npm run build && npm run lint && npm test
```

A `pgdata` volume the Java backend created cannot be migrated: run `docker compose down -v` once.

```bash
# Backend — .NET 10 SDK from backend/global.json. Run from backend/. Only Tcms.IntegrationTests
# needs Docker: it boots a real Postgres 17 via Testcontainers. There is no in-memory lane: RLS,
# ltree and citext have no equivalent.
cd backend
dotnet build Tcms.slnx                                 # warnings are errors (Directory.Build.props)
dotnet format Tcms.slnx --verify-no-changes            # CI runs this
dotnet test tests/Tcms.Tenancy.UnitTests               # ONE project per `dotnet test` (MSB1008 on two)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Tenancy."         # needs Docker
dotnet test Tcms.slnx                                  # everything, as tests.yml runs it nightly
dotnet run --project src/Tcms.Server -- migrate        # DbUp as tcms_owner (ConnectionStrings__Owner)
dotnet run --project src/Tcms.Server -- health         # asks a running backend's readiness; exit 0 = UP
dotnet run --project tools/Tcms.ContractGen            # regenerate the contract models
tools/scaffold.sh Tenancy company audit_event          # house-style EF mappings (plan 025 D16)
# coverage: --collect:"XPlat Code Coverage", then `dotnet tool run reportgenerator` (plan 025 §4)
```

The image takes eight verbs: `migrate`, `health`, `provision-company`, `issue-invitation`,
`grant-instance-admin`, `export-company`, `migrate-gherkin-source` and `seed-demo-data`
(`backend/src/Tcms.Server/Program.cs`). An unknown one exits `2`. ~~One integration test
(`ExportTablesTests`) has been red since before the cutover, waiting for the user's decision
(plan 033 D47, D60; 2026-12-19).~~ → resolved 2026-12-20 (026 D47: `.Distinct()`); `QuarantineRuleTests`, the other
allowed red, was deleted with AC12's quarantine clause (034 D20). The integration suite has no allowed reds.

- ~~`./gradlew build` is the backend gate; `./gradlew test --tests '…'` runs one class~~ → superseded
  2026-12-19 (plan 033): the `dotnet` commands above.
- ~~Six operator verbs, all `docker compose run --rm backend <verb>`
  (`provisioning/OperatorCommands.java`)~~ → superseded 2026-12-19: eight, and the four owner verbs
  moved to the `operator` service (033 D49).

```bash
# Frontend — REQUIRES the backend running; there is NO mock API lane
cd frontend
npm install
npm run dev          # http://localhost:5173, proxies /api to localhost:8080 (VITE_API_PROXY_TARGET)
npm run build        # THE gate: tsc -b + vite build. NOT `tsc --noEmit` — it has reported 0 errors
                     # while the build failed with nine, because `tsc -b` uses the stricter config.
npm run lint         # oxlint at 0 warnings — a gate, not advisory
npm run test:run     # Vitest + RTL (full suite); `npm run test:smoke` is what CI runs per push
npm run gen:api      # regenerate src/api/schema.d.ts after ANY openapi.yaml change
```

```bash
# The TS client, the CLI and the MCP server — pure Node, no Docker, no backend
cd packages
npm install                       # one workspace root; `npm ci` in CI
npm run build                     # THE gate. NOT `--workspaces`: that runs them ALPHABETICALLY, so
                                  # cli would typecheck against a stale client dist/. The root
                                  # script names the order client → cli → mcp.
npm run lint --workspaces         # oxlint, 0 warnings
npm run test:run --workspaces
npm run pack:release -- --version 0.0.0 --out /tmp/rel   # the tarballs users install; CI runs this
cd client && npm run gen:api      # THE SECOND COPY of the contract — regenerate BOTH
node cli/dist/main.js help        # TCMS_URL + TCMS_TOKEN drive it
node mcp/dist/main.js --help      # stdio by default (TCMS_TOKEN); --http is the deployment shape,
                                  # where the credential is each request's Authorization header
```

- ~~`backend-dotnet/` is the rewrite; Java stays the shipped backend until the cutover plan~~ →
  superseded 2026-12-19: it is `backend/`, and it is the backend.
- ~~`TCMS_TEST_TARGET=java` runs the `BothBackends` tests against a Java stack~~ → superseded
  2026-12-19 (033 Q2): one target, no such categories.
- ~~`scripts/dotnet-port/` (`inventory.py`, `check.py`)~~ → retired 2026-12-19 (033 D6); their tables
  are frozen in `docs/dotnet-port/`.
- ~~The .NET stack runs under `--profile dotnet`, on 8082 with its own Postgres on 5433~~ →
  superseded 2026-12-19 (033 D7): it is the default stack, on 8080.

Sign in by redeeming the `/accept-invitation` link `provision-company` prints — there is no
"any password of 4+ chars". After changing `frontend/.env.local`, kill vite and
`rm -rf node_modules/.vite`: an in-place restart leaves a stale optimize-deps hash and renders a
blank page with an empty console.

### Run the gates locally

**Standing user directive (2026-12-16).** Gates run locally, on the development machine, with the
commands under "Commands" above. Docker must be running: `Tcms.IntegrationTests` boots Postgres
through Testcontainers. The backend needs the .NET 10 SDK.

~~Run the gates on `shanks` through `~/bin/tcms-remote`, never locally~~ → superseded 2026-12-16:
shanks is no longer used for running tests. It was chosen as a Linux observer shaped like
`tests.yml`; that role is now the nightly `tests.yml` run alone. `docs/specs/shanks-runner-details.md`
stays as the record. ~~Its fd-limit false red (`Could not write XML test results`, zero assertion
failures) can recur on any Linux box~~ → superseded 2026-12-19: the symptom was Gradle's.

### What CI does and does not run

- `ci.yml` (push/PR to master, self-hosted `[self-hosted, tcms-lab]`): `backend` = build,
  `dotnet format --verify-no-changes` and every test project that needs no Docker (the `*.UnitTests`,
  `Tcms.ArchitectureTests`, `Tcms.ContractGen.Tests`, `Tcms.ContractTests`); frontend build + lint +
  **smoke** tests; packages build + lint + full tests + the release-pack gate. A push to master then
  continuously delivers to the **lab** and publishes the public copy, both gated on those three jobs.
  A fourth job, `gateway` (build + lint + test of `packages/gateway`, private repository only), gates both too.
- `tests.yml` (nightly 01:17 UTC): the whole .NET solution, `Tcms.IntegrationTests` included, and the
  full frontend suite, on Linux. `gh workflow run tests.yml` for on demand. This is the only
  machine-run of the integration tests.
- `deploy.yml`: builds and ships both halves. Production is dispatch-only with a real semver.

So `Tcms.IntegrationTests` gates nothing before master. Run it before you push.

~~`ci.yml` only compiles the backend (`./gradlew build -x test`), so the backend suite gates nothing
before master~~ → superseded 2026-12-19 (033 D8).

### Test-harness rules the suites enforce

- **Contract conformance**: every exchange crossing a `fetch` double is compared against
  `openapi.yaml` — the body served, the payload sent, and the status. Use `frontend/src/test/fixtures.ts`
  (or `packages/client/src/test/fixtures.ts`), and anchor path-keyed mock arms (`/^\/projects\/[^/]+$/`)
  so a sub-resource isn't caught by a prefix. `contractBodies.ts` has a marked region that is
  byte-identical across both copies and pinned by `contractPairing.test.ts` — edit one, edit both.
- **Error-boundary failures**: a test whose render trips an error boundary FAILS unless it calls
  `renderingIntoAnErrorBoundary()` and says why; likewise `drivingAFailedRead()` / `drivingAFailedWrite()`.
  **Never build your own `QueryClient` in a test** — only `createTestQueryClient`'s has the caches.
- **Cited files**: `packages/client/src/test/citedFiles.test.ts` fails if a path named in a comment
  anywhere (`packages/**`, `frontend/src/**`, `docs/specs/*.yaml`, `backend/{src,tests,tools}/**/*.cs`;
  ~~`backend/src/**` Java~~ → superseded 2026-12-19) is not on disk. A `.java` name resolves against the
  frozen `docs/dotnet-port/java-inventory.tsv`. A stale citation in `frontend/` or `backend/` reddens
  the **packages** job.
- **Tier claims**: `tierClaims.test.ts` fails if a comment claims somebody LACKS a permission the
  roles spec §A3 says they hold. Comments only; past tense and strikethrough are not claims.
- ~~**Out-of-source inputs**: `backend/build.gradle.kts` declares `Dockerfile`, `compose.yaml`,
  `deploy/`, `docs/specs/` and `frontend/src/lib/permissions.ts` as test inputs, because several
  backend tests assert over source *text*. A new such read must add its own line, or the rule is
  green by cache.~~ → superseded 2026-12-19 (plan 033): Gradle's cache went with the Java, and
  `dotnet test` caches no result. A .NET test that reads a repository file from its output folder
  links it in its `.csproj`.

### Driving resilience behaviour (dev only, browser console)

None of the error/retry/session machinery can be triggered by using the app normally:

```js
tcmsFaults.status(503, 30)  // every request 503s with Retry-After
tcmsFaults.hang()           // requests never answer — proves the timeout budget
tcmsFaults.expire()         // next request 401s once — proves in-place session recovery
tcmsFaults.drift()          // 200 with the wrong shape — must read as FAILED, not empty
tcmsFaults.only('/cases')   // scope to one endpoint family
tcmsFaults.off()
```

These fault the **real** backend: the seam sits in front of `fetch` in `src/api/client.ts`, fed by
`src/lib/devFaults.ts`. Both guards are a literal `import.meta.env.DEV` so Rollup drops the module
from a production build — route that check through an imported constant and it ships. Faults live in
module state, so a reload clears them. Caught client errors are at `window.__tcmsErrors` in dev.

## Architecture

### Tenancy — the invariant everything else rests on

`company_id UUID NOT NULL` on every company-owned table, leading every composite index and every
previously-global uniqueness constraint. Three enforcement layers: `SchemaConventionTests`,
`CompanyContext` (a DI-scoped service, set **once** per scope by `EnterCompany` or `EnterInstance`,
deliberately not an `AsyncLocal`), and `CompanyConnectionInterceptor` (sets the
`app.current_company` GUC on *every* connection the `TcmsDbContext` opens; every `ICompanyOwned`
entity also carries the `company` query filter). Postgres RLS with `FORCE ROW LEVEL SECURITY` is the
backstop; the app connects as `tcms_app`, which owns nothing and holds no `BYPASSRLS`, while the
migrator connects as `tcms_owner`.

**A `TcmsDbContext` query from a scope with no company throws `CompanyContextMissingException`**
before any SQL runs, and a read needs no transaction. Company context is populated from the
authenticated session, **never** from a parameter, header or path segment. A job visits companies
through `CompanyJobScope` (a fresh scope each), and the outbox dispatcher enters each message's
company the same way. Full detail — including the two spellings of "unset GUC" — in
`docs/specs/tenancy-invariants.md`.

- ~~`SchemaConventionTest`, a `ThreadLocal` `CompanyContext` and `CompanyAwareTransactionManager`
  (`doBegin`, Hibernate filter), with Flyway as `tcms_owner`~~ → superseded 2026-12-19 (plan 033):
  the three layers above, and DbUp.
- ~~A repository interface must carry `@Transactional(readOnly = true)`, or every RLS-protected read
  silently returns zero rows~~ → superseded 2026-12-19: the company is set per connection, and a
  missing one throws.
- ~~Async work re-establishes it from a `CompanyScopedEvent` only~~ → superseded 2026-12-19: see
  above.

Access is two independent gates: company membership (authentication + zero project visibility), then
an explicit project grant. Code checks **permissions, never role names**; there is no wildcard
permission. SYSTEM-scope grants live in `instance_role_assignment`, a separate instance-level table,
because a nullable `company_id` under RLS is permanently unreachable.

### Backend

ASP.NET Core minimal APIs on .NET 10 with EF Core 10, rooted in `backend/` (`Tcms.slnx`). A
**modular monolith** with one class library per module under `backend/src/`: the foundation
`Tcms.Http · Tenancy · Identity · Project · Storage`, then `Auth · Billing · Crm · Documentation ·
Execution · Integration · Provisioning · Reporting · Repository · Staffing · Time · Tracker · Work`.
`Tcms.Server` is the host and composition root.

**A module may reference only the five foundation projects**; everything else crosses through the
outbox (or an interface a foundation module declares, such as `Tcms.Project`'s directories).
`ModuleRules` in `Tcms.ArchitectureTests` enforces it: each module has a row declaring what it may
reference, so a new module is a new row, and a sixth foundation entry is a decision that needs a
paragraph in a plan. `Tcms.Server` alone references everything.

**DbUp owns all DDL.** `Tcms.Server migrate` applies `backend/db/migrations/V<n>__*.sql` as
`tcms_owner`, in number order, one transaction per script, journaled in `schema_versions`; the web
host never migrates. There are **15 migrations, `V1`–`V15`** (2026-12-19; `ls` the directory before
naming the next). The journal holds **names, not checksums**: a script it does not hold runs whatever
its number, so never edit or rename an applied one. Two files with one number fail the run.
`V1__initial_schema.sql` is 87 tables / 74 forced RLS policies / the reference data, and its comments
carry the *why*. A `Vnn` inside *its* comments names a migration absorbed into it on 2026-08-29,
findable in git history before that commit, not today's file of that number.

`SchemaModelTests` compares the EF model with the migrated database (columns, types, nullability). It
runs in the integration suite, so drift is **not** caught at start-up. Warnings are errors
(`Directory.Build.props`), and `BannedSymbols.txt` bans APIs outright. An operation in the contract
with no endpoint answers `501 not-implemented`; `Tcms.ContractTests` checks the contract against the
server. Telemetry is exported only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. ASP.NET Core logs at
`Warning`, so there is **no per-request log line**: a URL here can carry a credential. Read requests
from traces.

- ~~Spring Boot 3.5.6 + Java 21 + Gradle; a Spring Modulith monolith of Java packages under
  `com.tcms`, enforced by ArchUnit (`ArchitectureRules.FOUNDATION_MODULES`)~~ → superseded
  2026-12-19 (plan 033).
- ~~Flyway owns all DDL (`ddl-auto: validate`, `baseline-on-migrate: false`); there is exactly one
  migration and the next is `V2`; `validate` catches entity drift at start-up~~ → superseded
  2026-12-19: DbUp, 15 files and `SchemaModelTests`.
- ~~Java compiles with `-Werror`~~ → superseded 2026-12-19.

### Frontend

Vite 8 + React 19 + TypeScript strict + **Tailwind v4 + shadcn/ui** (Radix primitives skinned to
the render kit, in `src/components/ui/`; the nine-component kit above them in `src/components/kit/`).
~~MUI v9 (X DataGrid / TreeView / date-pickers)~~ — **removed in plan 007 T16**; `@mui/*`,
`@emotion/*` and `notistack` are in no import and no `package.json`. TanStack Table replaced the
DataGrid, `sonner` the snackbar, and each MUI X package is named here only so a reader who finds one
in the git history knows where it went.
**No Next.js, no RSC** — no `'use client'` boundary exists, so the skills' RSC lane does not apply.
React Router 7; project-scoped routes under `/projects/:projectId/*`.

- **TanStack Query owns all server state.** No server data in any client store.
  `src/api/queries/` is the single data module — one file per domain behind a barrel, every
  read/write hook, **one** `keys` factory in `keys.ts` (never add a second), `enabled` gates, and a
  per-endpoint-class timeout budget threaded through every call.
- **Client state:** session in Context; **filter state lives in the URL** (`useSearchParams`).
- **Styling:** Tailwind utilities as the single authority — ~~MUI `theme` + `sx`. No Tailwind.~~
  reversed by 007, which ported all 42 screens onto the render kit. Tokens are CSS custom properties
  in `index.css`, bridged into utility names by `@theme inline` (*inline* is load-bearing: it emits
  `var(--…)` rather than copying the value, so the palette swap on `[data-color-scheme]` moves every
  utility with it). Preflight is on and is the only baseline, so a component sets its own type scale
  rather than inheriting one. `app/colorScheme.tsx` owns the light/dark/system choice and is the one
  thing that writes that attribute; `app/tokenSystem.test.ts` checks the token system against
  itself. **No `sx`, no CSS-in-JS, and no second stylesheet** — component styles live in the class
  list, and `index.css` holds tokens plus four global rules and nothing else.
- **`src/app/Providers.tsx` nesting order is load-bearing** and documented in the file: the query
  client is constructed *innermost* because its global error handlers consume the notification and
  session-recovery providers.
- **Errors are centralized:** `lib/describeError.ts` is the one place an error becomes user-facing
  copy (and owns `isTransient()`); `app/queryClient.ts` is the one place a failure raises a
  notification; `components/ErrorBoundaries.tsx` provides the root/route/region tiers.
- **New display logic goes in the shared layer, not the page**: `lib/labels.ts` for enums (each
  `satisfies Record<Union, string>`, so a new member is a compile error until labeled),
  `lib/format.ts`, `lib/results.ts`, `lib/permissions.ts`, `DataRegion` for the
  loading/loaded/failed/empty/stale matrix, `Identifier` for anything monospace.

## Working agreement

- **`openapi.yaml` is the contract.** Change it there, regenerate **all three** copies — the two
  TypeScript ones (`npm run gen:api` in `frontend/` and in `packages/client/`) and the C# models
  (`dotnet run --project backend/tools/Tcms.ContractGen`, plan 025) — then adapt every side
  in one commit. **If you add a schema, add its `required` array**, including on inline nested
  objects — `required` does not descend, and without it every generated property is optional.
- **A schema-wide or catalogue-wide invariant needs a computed check, not a careful reading.**
  Reading V1 top to bottom missed five join tables without `company_id`; scripting the comparison
  found them. Derive "holds every permission" from the catalogue rather than storing a `'*'` sentinel.
- **`${VAR:?msg}` and `${VAR:-x}` mean nothing to .NET configuration.** They are shell/Compose
  forms — correct in `compose*.yaml`; .NET expands no placeholder, so in an `appsettings*.json` the
  text would *be* the value. **A required setting has no committed default at all**: it comes from the
  environment (`Tcms__Auth__Jwt__Secret`, `ConnectionStrings__App`) and the host refuses to start
  without it. `ConfigConventionTests` fails on a secret with a value in any `appsettings*.json`, and
  the JWT validator refuses a secret starting `?` or `-`. Compose's `${VAR:-}` passes an **empty
  string**, so the host must read empty as unset, or compose must supply the default
  (`Tcms__Auth__Social__Gitlab__BaseUrl`).
- ~~They mean nothing to Spring, which splits `${VAR:-x}` on the first `:`; a required property is
  `${VAR}` with no colon, and `ConfigConventionTest` reads the text~~ → superseded 2026-12-19. The
  defect it records (production sessions signed with a string from this repo for a year, past a
  thousand green tests that checked only resolved values) is why the .NET rules above exist.
- **Build the fault switch before the feature it proves.** A resilience behaviour you cannot trigger
  is one you have not tested.
- **Measure bundle changes before believing them.** Splitting DataGrid into its own chunk looked
  obviously right and made total JS ~40% worse by defeating tree-shaking.
- The gates prove it compiles, not that it works: a no-op theme toggle, two contradictory
  percentages on one screen, and a provider-ordering bug that rendered nothing but the error page all
  typechecked and linted clean. Say "built and unverified" when that is what it is.
- **Write superseded decisions *and* their reversal into the docs**, struck through with
  "→ superseded", so the next reader doesn't think the old reasoning was never considered.
- Save generated `.md` artifacts into this project under `docs/specs/` etc. — never to a global
  directory.
- **There are two repositories.** The private source repository holds deployment and its
  environments; `akotrulev/tcms` is a public copy derived from it by `scripts/publish-public/publish.sh`,
  which `ci.yml`'s `public` job runs on every push to master. Never push a private checkout to the
  public repository — that skips the scrub.

## Git workflow

- **Work on the current branch. Do not create a new one.** Feature work continues on whatever is
  checked out, including `master`. Check with `git rev-parse --abbrev-ref HEAD` rather than assuming.
- **Commit at the end of each phase**, after its gate passes — so each commit is a state whose
  automated gates were actually run.
- **Stage only the files your phase touched** (`git add <paths>`, never `git add -A`): concurrent
  sessions happen in this repo, and re-read a shared doc before editing it.
- **Push after each lane.** Know what it buys: `ci.yml` triggers on push to `master` and on PRs
  targeting it, and `tests.yml` runs on the default branch only — so a pushed lane branch is
  *backed up*, not *observed*.

## Running work in parallel — don't

**Work is sequential.** Parallel lanes were tried four times and reversed; two agents in one tree
produced three silent losses of committed work with no conflict, no error and a clean `git status`.
**One subagent at a time — ask before a second**, and say why it is safe (disjoint files, no shared
build directory, no shared contract or migration numbering). A second checkout is the one exception
to "do not branch per task"; read `docs/specs/parallel-work-rules.md` first — contract ownership,
migration number pre-assignment (DbUp applies a late, lower number without complaint, and
Testcontainers cannot see the difference in order), and the lane-b stack (`.env.lane-b`: Postgres
6432, backend 9080, Keycloak 9081, SPA 6173 through `npm run dev:lane-b`).

~~Flyway version pre-assignment (`out-of-order` is unset) and a fixture UUID prefix space~~ →
superseded 2026-12-19: DbUp, and .NET fixtures mint their ids from a generator.

## Plugin skills are mandatory, not decorative

This project is built through the `fe-react`, `be-dotnet`, `data`, `qa-dotnet`, `devops`, `tooling`,
`design`, `engineering` and `product` plugin skills (see `.claude/settings.json`). Frontend work →
**`/fe-react`**; backend work (`backend/`) → **`/be-dotnet`**, plus `be-dotnet-database-code` for EF
Core and `data-postgresql` / `data-migrations` for schema and migrations; QA has no self-named command —
its entries are per-lane (`/qa-api-dotnet`, `/qa-ui-dotnet`, …). ~~`be-java` and `qa-java` removed
2026-12-16, and work on the Java `backend/` gets no stack rules until the cutover~~ → superseded
2026-12-19: there is no Java backend. The orchestrator entry point is a **command**, not a skill:
`Skill(fe-react:fe-react)` returns "Unknown skill" even when the plugins are loaded correctly, and
reading that as "the plugins aren't registered" sends you after the wrong defect. Never improvise a
pattern a skill owns; if a listed skill is missing on disk, say so and proceed with general rules.

**If none of the plugin skills are visible, check the install path first.** `.claude/settings.json`'s
`enabledPlugins` is committed, but `~/.claude/plugins/installed_plugins.json` keys every installation
on an absolute `projectPath` and does not — so moving the checkout silently unregisters all of them.
`claude plugin list` prints every row across every project as `✔ enabled` and will not show you this;
use `claude plugin list --json` and check `projectPath` against `pwd`.
