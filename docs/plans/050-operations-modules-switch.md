# 050 — Operations modules a company can switch off — plan (2026-12-20)

**Goal:** A company administrator switches Time, Staffing, Clients and Billing on or off for the company.
With one off, nobody there sees an entry, a panel or a field of it, its API, command line and MCP tools
refuse it, nothing is deleted, and switching it on shows everything again.
Spec: `docs/specs/2026-12-20-operations-modules-design.md` (system plan 024, F15).

**Status:** Nothing built; nothing is built but unverified. Re-planned 2026-12-22 to plan format v7 (D9).
**Runs after plan 039** (D6): Plan Queue starts it when that plan merges, beside plans 040–048, whichever
are running. Next after that: C1 and B1, with TD1 and TD2 beside them, then Q1. Every acceptance test is
unwritten.

**Runs after:** 039

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. The API criteria are tests in the
temporary project `Tcms.Acceptance.050Q1` (G1 folds it into `Tcms.IntegrationTests`), the screens'
criteria and the journeys J1–J3 are Vitest + RTL journey tests written once, in Q2 (D10), and AC14 and
AC15 are package tests (Q3). There is no browser e2e suite, and no task drives a journey by hand (D4, D9).

## Prompts — one per task

One session each; each block is complete on its own. Every gate runs locally, with Docker running, and is
a build, a filtered test run and static checks: no task starts the app, a browser or a stack, and none
measures coverage (G1 does, once).

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~100k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~110k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~80k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~120k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2, Q3 | ~140k |
| Q2 | `fe` | `fe-react` | TD1, C1 | B2, Q3, T1 | ~100k |
| Q3 | `ts` | `tooling-engineer` | TD1, C1 | B2, Q2, FE1 | ~70k |
| T1 | `ts` | `tooling-engineer` | Q3, C1 | B2, Q2, FE1, FE2 | ~105k |
| FE1 | `fe` | `fe-react` | Q2, C1 | B2, Q3, T1 | ~135k |
| FE2 | `fe` | `fe-react` | Q2, FE1 | B2, T1 | ~140k |
| G1 | `be` | `be-dotnet` | B2, T1, FE2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~80k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D8); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts, and Q2 (the web journeys) and Q3 (the package tests) are
written beside it, side by side. T1 starts once Q3 has landed and FE1 once Q2 has landed; both bind to the
contract, not to B2 (D11), so they run beside B2; FE2 follows FE1, and T1 runs beside FE1 and FE2. Q2
never runs beside FE1 or FE2, Q3 never beside T1, and no two `fe` tasks or two `ts` tasks run together
(D10). G1 waits for B2, T1 and FE2, then DOC1.

Every task is live.

---

### C1 — the contract: the switches, the new operation, the refusal (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/050-operations-modules-switch.md: the contract: the switches, the new operation, the refusal.

Deliverable: `docs/specs/openapi.yaml` carries the spec's `## API surface`: the `CompanyModules` schema, the required `modules` on `EffectivePermissions`, `PUT /company/modules`, and `403` with type `module-off` on every operation tagged `time`, `staffing`, `clients` or `billing` and on `POST /projects`. Both TypeScript copies are regenerated, both fixture factories build `modules` with all four on, and both builds pass.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `## API surface`, `## Error handling`.
3. The plan: §2, task C1.
4. `docs/specs/openapi.yaml`: `/me/permissions`, `EffectivePermissions`, `/company/`, the four tags.
5. `frontend/src/test/fixtures.ts`, `packages/client/src/test/fixtures.ts`, both `contractBodies.ts`.
6. The plan's "Close-out — every task".

Build:
- `CompanyModules` requires `time`, `staffing`, `clients`, `billing`; `EffectivePermissions.required` gains `modules`.
- An operation that already lists `403` keeps one response and names `module-off` in its description.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.

Not in C1: server code (B1, B2), tools and commands (T1), screens (FE1, FE2).

Traps:
- Without `backend/db/migrations/V*__assist.sql`, stop with `PLAN_QUEUE: BLOCKED plan 039 is not built`.
- `contractBodies.ts` has a marked region byte-identical in both copies: edit one, edit both.
- Fixtures default to all four on, so no existing test changes meaning.

Gate: own tests — `(cd packages && npm ci && npm run build && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/app src/features/account)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

Commit: `feat(contract): company modules and the module-off refusal (050 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V35, the module read, contract models, the 501 stub (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/050-operations-modules-switch.md: V35, the module read, contract models, the 501 stub.

Deliverable: `backend/db/migrations/V35__company_modules.sql` creates the spec's `## Data model`; `ICompanyModules` answers which of the four are on; `GET /me/permissions` serves them; `PUT /company/modules` answers `501`; a company from before the migration has all four on, a new one all off, and both `seed-demo-data` companies all on (tests of B1's own); the C# models are regenerated and the build is green.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `## Data model`, `## Components`, `## API surface`, AC2, AC18.
3. The plan: §1, §2, D1, task B1.
4. `backend/db/migrations/` (the last file), `Tcms.Tenancy/Persistence/Company.cs`, `Tcms.Auth/MeEndpoints.cs`, the contract stub table and its test, `Tcms.Server/Seeding/DemoDataSeeder.cs`, `tests/Tcms.IntegrationTests/Harness/Seed*.cs`.
5. The plan's "Close-out — every task".

Build:
- The migration adds the four columns `NOT NULL DEFAULT true`, then sets each default to `false`, then adds `ck_company_billing_needs`. Re-scaffold `company` with `tools/scaffold.sh`; add the columns to the ERD (`docs/specs/2026-07-30-tcms-erd.md`).
- `Tcms.Tenancy`: `CompanyModule { Time, Staffing, Clients, Billing }` and `ICompanyModules` (`Task<bool> IsOnAsync(CompanyModule, CancellationToken)` and one call answering all four), read once per request scope.
- `/me/permissions`: `modules` is the open company's, the same with or without `projectId`; all false with no company open.
- `seed-demo-data` switches all four on right after provisioning each demo company.
- Every `INSERT INTO company` in the test projects whose company then uses a route of the four modules sets all four `true` (`grep -rn "INSERT INTO company " backend/tests`).
- Write your own tests in `tests/Tcms.IntegrationTests/Modules/` (migration defaults, the read, the demo seeder, provisioning): they are B1's, apart from Q1's.

Not in B1: enforcing anything, saving a switch (B2); the acceptance tests (Q1).

Traps:
- Without `backend/db/migrations/V*__assist.sql`, stop with `PLAN_QUEUE: BLOCKED plan 039 is not built`.
- Entities are scaffolded, never edited by hand.
- `provision-company` gets no flag: the column default is what a new company gets.
- Measure no coverage here and start no stack: coverage is G1's, and what no test proves is Status's "built but unverified".

Gate: own tests — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Modules.|FullyQualifiedName~DemoData|FullyQualifiedName~Provisioning"`.

Commit: `feat(tenancy): company module switches, stored and read (050 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/050-operations-modules-switch.md: the test plan.

Deliverable: `docs/test-plans/050-operations-modules.md` has a `TP-` scenario for each of AC1–AC18, each bound to its executor: Q1 (the API acceptance tests of B2) for AC2, AC5, AC6, AC16 and AC18, and for AC1, AC4, AC9, AC11, AC13 and AC17 as the API sees them; Q2 (the web journey tests) for AC3, AC7, AC8, AC10, AC12 and J1–J3, and for AC1, AC4, AC9, AC11, AC13 and AC17 as the screens show them; Q3 (the package tests) for AC14 and AC15; B2's own route test for the computed "every route carries the filter" check; the unit tests of B1, B2, T1, FE1 and FE2 for their branches; the harness looked up from the repo; Definition of Ready and Done. No scenario is carried out by hand.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `## Architecture`, `## Error handling`, `## Testing`, `## Acceptance criteria`, `## API surface`.
3. The plan: §2, §4, D2–D5, D9, D10, task TD1.
4. `backend/tests/Tcms.IntegrationTests/Harness/` and its `Time/`, `Staffing/`, `Crm/`, `Billing/` folders.
5. The plan's "Close-out — every task".

Build:
- One scenario per criterion at least; the spec's "Where each module shows itself" table gets one row per module per surface kind (web, CLI, MCP, API).
- A negative row for each module: what stays visible when it is off.

Not in TD1: cases (TD2) and tests (Q1, Q2, Q3, B1, B2, T1, FE1, FE2).

Traps:
- "Nobody sees it" includes a company administrator, an instance administrator and an API token: each is a row.
- A criterion split between the API and the screens (AC1, AC4, AC9, AC11, AC13, AC17) has one scenario for each half, bound to Q1 and Q2 by which task builds the behaviour (D9).

Gate: none — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

Commit: `docs(test-plan): operations module switches (050 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/050-operations-modules-switch.md: the test cases.

Deliverable: `docs/test-cases/050-operations-modules.md` holds a journey case for J1–J3 and a case for each of AC1–AC18, with the decision table of the four switches against the Billing rule, each citing its `<spec> AC<k>` and `TP-` row.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `## Acceptance criteria`, `## Error handling`, `## Experience` (journeys and screens), `### Where each module shows itself`.
3. The plan: §2, task TD2.
4. `docs/test-plans/050-operations-modules.md`.
5. The plan's "Close-out — every task".

Build:
- All sixteen combinations of the four switches, each marked stored or refused.
- Sentences a person reads are literals in the case.

Not in TD2: automation.

Traps:
- Expected values are literals, never a formula a test copies.

Gate: none — a document; the agent's own review is the check.

Commit: `docs(test-cases): operations module switches (050 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests for the switches (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/050-operations-modules-switch.md (skills include `qa-dotnet:test-first`).

Deliverable: `backend/tests/Tcms.Acceptance.050Q1/`, a temporary project (D9), holds the acceptance tests of B2 in the namespace `Tcms.IntegrationTests.Acceptance.Modules`, each citing its `AC<k>` and `TP-` id: AC2, AC5, AC6, AC16 and AC18, and AC1, AC4, AC9, AC11, AC13 and AC17 as the API sees them: 11 test methods, AC6's data-driven, so the list shows its rows too. They build and list; none is run and none asserts `501` or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. `docs/specs/parallel-work-rules.md`: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D9, task Q1.
4. `docs/test-plans/050-operations-modules.md`, and `docs/test-cases/050-operations-modules.md` if it has landed.
5. `docs/specs/2026-12-20-operations-modules-design.md`: `## Error handling`, `## Acceptance criteria`, `## API surface`.
6. `backend/tests/Tcms.IntegrationTests/Harness/` and its `Time/`, `Staffing/`, `Crm/`, `Billing/` folders for arranging each module's data; `Acceptance/Stacks/` as a pattern.
7. The plan's "Close-out — every task".

Build:
- The project references `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, holds one `QSuiteSetup` (`[SetUpFixture]` calling `new SuiteSetup().StartAsync()` and `StopAsync()`), keeps its helpers inside the project named `Modules…`, is not in `Tcms.slnx`, and writes nothing under `Harness/`. If the harness has no build output yet, build `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- Switch through `PUT /company/modules`, never SQL, except to arrange a company that has not switched anything.
- AC6 is one data-driven test with a literal row per method and path of the four tags in `openapi.yaml`, run as a company administrator, an instance administrator and an API token; each row asserts `403`, type `module-off`, the sentence and no row written.
- AC13: record before, switch off, switch on, compare. AC18: after the demo seeder, both companies read all four on.

Not in Q1: screens (Q2), the CLI and MCP (Q3), fixing anything, running anything.

Traps:
- A second company is needed for AC16.
- Assert behaviour a stub cannot give: never `501`, never the not-implemented slug.
- You run none of them: B2 is the first run, and it repairs wiring only.
- Expected values are the literals of TD2's cases (the spec where TD2 has not landed), never computed.
- `GET /timesheets/periods/current` writes a row when on: with Time off assert that none appears.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.050Q1 --no-dependencies
  dotnet test tests/Tcms.Acceptance.050Q1 --no-build --list-tests
The list shows the 11 methods and AC6's rows. Run none of them.

Commit: `test(identity): module switch acceptance tests (050 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — saving the switches and enforcing them (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/050-operations-modules-switch.md: saving the switches and enforcing them.

Deliverable: `PUT /company/modules` saves, validates and audits; every route of `Tcms.Time`, `Tcms.Staffing`, `Tcms.Crm` and `Tcms.Billing` refuses with `403` `module-off` when its module is off, and a test fails on one that does not; `client` is null and project creation with a client refused with Clients off; approved hours and utilisation are null with Time off; Q1's acceptance tests in `Tcms.Acceptance.050Q1` pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `## Architecture`, `## Components`, `## Error handling`, `## API surface`.
3. The plan: §2, §3, §4, D2, D3, D5, D9, task B2.
4. `backend/tests/Tcms.Acceptance.050Q1/` (the tests you turn green; read-only).
5. `Tcms.Identity/PermissionEndpoints.cs` and `PermissionEndpointFilter.cs`, `Tcms.Http/ProblemResults.cs`, `Tcms.Identity/TeamWriteService.cs` (audit), the four modules' `*Endpoints.cs`, `Tcms.Project/{ProjectService,ProjectWriteService,IClientDirectory}.cs`, `Tcms.Crm/CrmClientDirectory.cs`, `Tcms.Staffing/StaffingViews.cs`.
6. The plan's "Close-out — every task".

Build:
- `Tcms.Identity`: `RequireModule(this RouteGroupBuilder, CompanyModule)` adding the filter and endpoint metadata that names the module; `CompanyModuleEndpoints` for `PUT /company/modules`, gated `company:settings`.
- `Tcms.Http`: `ProblemResults.ModuleOff(string module)` — title `Switched off`, type `module-off`, the spec's detail, no permission or scope.
- Each module's route map registers on a group carrying its module. The filter runs before the permission filter; unauthenticated stays `401`; with no company open it passes through.
- The PUT refuses Billing without Time and Clients (`400`, field `billing`), writes columns and the audit event `company.modules_changed` (before and after) in one transaction, and writes nothing when the body equals what is stored.
- `Tcms.IntegrationTests/Modules/ModuleRouteTests.cs`: reads the host's `EndpointDataSource`, takes each endpoint whose handler is declared in one of the four assemblies, and asserts the module metadata matches the assembly. It also asserts the set is not empty per assembly.
- Unit tests in `tests/Tcms.Identity.UnitTests` for the filter's on, off and no-company cases and the Billing rule, branch by branch.
- Telemetry: span `identity.company.set_modules`, counter `tcms.identity.module.refusals` tagged with the module; no id in a metric. Name them in `As built`; where a test of yours asserts one, say so, and the rest are Status's "built but unverified".

Not in B2: CLI and MCP (T1), screens (FE1, FE2), the acceptance tests (Q1), the Time, Staffing, Crm and Billing suites (G1 runs them).

Traps:
- `time:approve` also gates staffing allocations: change no permission and no role.
- `IClientDirectory.ExistsInCompanyAsync` is used when creating a project: refuse with `module-off` before it, not as "no such client".
- A route mapped outside the group (a new one, or `PUT /projects/{id}/client`) is what the route test is for.
- Modules may reference only what `ModuleRules.cs` allows; `ICompanyModules` lives in `Tcms.Tenancy` for that reason.
- Q2 and Q3 are written beside you in their own trees: leave `frontend/src/features/modules/` and the `*.acceptance.test.ts` files in `packages/` alone. Measure no coverage here.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Identity.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Modules."`, `dotnet test tests/Tcms.Acceptance.050Q1`. Do not run the unfiltered suites.

Commit: `feat(identity): save and enforce the company module switches (050 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — web journey tests: the switches, the routes and the panels (fe-react, fe)

````
Depends on: TD1, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task Q2 of docs/plans/050-operations-modules-switch.md.

Deliverable: `frontend/src/features/modules/ModulesJourneys.test.tsx` holds 14 Vitest + RTL journey tests, each citing its `AC<k>` or `J<n>` and its `TP-` id and titled with that id first: "J1 …" (switch Time off through the confirmation, the user menu drops Timesheets, a refused save shows what the server holds), "J2 …" (switch it back on, nothing asked), "J3 …" (an old module address shows "<Module> is switched off"), "AC1 …", "AC3 …", "AC4 …", "AC7 …", "AC8 …", "AC9 …", "AC10 …", "AC11 …", "AC12 …", "AC13 …" and "AC17 …", each as the screens show them. They compile (`tsc -b`, lint) and list, 14 of them; none is run and none asserts a placeholder.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules the suites enforce").
2. The plan: D9, D10, task Q2.
3. `docs/test-plans/050-operations-modules.md`, and `docs/test-cases/050-operations-modules.md` if it has landed.
4. `docs/specs/2026-12-20-operations-modules-design.md`: `## Experience` (S1, S2, J1–J3, "Changed screens"), `### Where each module shows itself`, AC1, AC3, AC4, AC7–AC13, AC17.
5. An existing page test, `frontend/src/test/fixtures.ts` and the router-render helper it uses, as patterns.
6. The plan's "Close-out — every task".

Traps:
- You run beside backend tasks and T1, never beside FE1 or FE2: `tsc -b` compiles the whole tree. Touch only this one file.
- Drive the screens through the app's router at their routes (`/admin/modules` and a module's own address) with the existing render helper; import no file FE1 or FE2 creates (`auth/useModules.ts`, `features/admin/ModulesPage.tsx`), so the file compiles before they exist. Reach the page by its test ids (`Modules.Page`, `Modules.Time.Switch`, `Modules.Confirm.Button`, `ModuleOff.Page`, `ModuleOff.Manage`).
- Fetch doubles come from `src/test/fixtures.ts` (C1 built `modules` with all four on); build a company with one off by overriding it, and anchor path-keyed arms (`/^\/me\/permissions$/`, `/^\/company\/modules$/`).
- Never build your own `QueryClient`; a render that trips an error boundary needs `renderingIntoAnErrorBoundary()` and says why.
- You run none of them: FE1 turns J1–J3, AC1, AC3, AC4, AC12 and AC17 green, FE2 AC7–AC11 and AC13. Expected values are literals of TD2's cases or the spec's sentences.
- Assert behaviour the app has no stub for: never a placeholder's text.

Gate: own tests
  (cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/modules/ModulesJourneys.test.tsx)
The list shows 14 tests. Run none of them.

Commit: `test(web): journey tests for the module switches and what they hide (050 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q3 — package acceptance tests: the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: TD1, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task Q3 of docs/plans/050-operations-modules-switch.md.

Deliverable: `packages/cli/src/modules.acceptance.test.ts` (2 tests: a command of a module that is off prints the server's switched-off sentence and exits as a refusal; a command of a module that is on is unaffected) and `packages/mcp/src/modules.acceptance.test.ts` (3 tests: the tool list leaves out every tool of an off module; a call to one by name answers the switched-off sentence with code `forbidden`, not "No tool named"; a tool of a module that is on is still listed), each citing `AC14` or `AC15` and its `TP-` id, through the contract's fetch doubles. They build and list, 5 of them; none is run.

Read, in this order:
1. CLAUDE.md ("The TS client, the CLI and the MCP server").
2. The plan: D9, D10, task Q3.
3. `docs/test-plans/050-operations-modules.md`, and `docs/test-cases/050-operations-modules.md` if it has landed.
4. `docs/specs/2026-12-20-operations-modules-design.md`: `### Where each module shows itself`, `## Error handling`, AC14, AC15.
5. An existing CLI test and MCP test, and `packages/client/src/test/fixtures.ts`, as patterns.
6. The plan's "Close-out — every task".

Traps:
- You never run beside T1: it waits for you. Build in the root script's order (`npm run build`), never `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures (C1 built `modules`); import no file T1 creates. A `403` with type `module-off` comes from the contract's problem shape.
- The expected sentence is the literal of the case or the spec: "<Module> is switched off for this company. A company administrator can switch it on under Administration → Modules."
- You run none of them: T1 is their first run and repairs wiring only.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/modules.acceptance.test.ts && npx vitest list --root mcp src/modules.acceptance.test.ts)
The lists show 2 and 3 tests. Run none of them.

Commit: `test(packages): CLI and MCP acceptance tests for switched-off modules (050 Q3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the command line and the MCP tools (tooling-engineer, ts)

````
Depends on: Q3, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/050-operations-modules-switch.md: the command line and the MCP tools.

Deliverable: with a module off, a `tcms` command of it prints the server's switched-off sentence and exits as a refusal, the MCP server lists none of its tools, and a call to one by name answers that sentence. Q3's 5 acceptance tests (AC14, AC15) pass; the surface spec records it.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `### Where each module shows itself`, `## Error handling`.
3. The plan: §2, D9, D11, task T1.
4. `packages/cli/src/modules.acceptance.test.ts` and `packages/mcp/src/modules.acceptance.test.ts` (read-only).
5. `packages/client/src/{errors.ts,core/refusal.ts,core/outcome.ts}`, `packages/mcp/src/{tool.ts,server.ts,session.ts,whoami.ts}`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`.
6. The plan's "Close-out — every task".

Build:
- `describeRefusal`: a `403` whose `type` is `module-off` prints `error.detail`, ahead of the permission sentence.
- MCP: the session's reach keeps `modules` from `/me/permissions`; a tool definition may name one `module`; `isListed` leaves an off module's tool out; a call by name answers `<Module> is switched off for this company. A company administrator can switch it on under Administration → Modules.` with code `forbidden`, not "No tool named"; `tcms_whoami` re-reads the switches.
- Tag exactly the tools in the spec's table (`tcms_read_time_rollup` included, though its gate is `project:read`).
- Where `packages/gateway/src/tools.generated.json` exists, regenerate it (`npm run gen:tool-scopes -w @tcms/mcp`).
- Unit tests of your own for the refusal copy and `isListed` with a module off.

Not in T1: a command or tool that changes a switch; the acceptance tests (Q3); the server (B2: you bind to the contract, not to it).

Traps:
- Use the root `npm run build`, not `--workspaces`: the order is client → cli → mcp.
- The CLI's help text stays static and lists every command.
- Measure no coverage here: it is G1's.

Gate: own tests — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run -w @tcms/client && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/modules.acceptance.test.ts && npx vitest run --root mcp)`. Do not run the unfiltered suites of another stack.

Commit: `feat(packages): module switches in the CLI and MCP tools (050 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the Modules page, navigation and routes (fe-react, fe)

````
Depends on: Q2, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/050-operations-modules-switch.md: the Modules page, navigation and routes.

Deliverable: `/admin/modules` switches the four; with one off its navigation entries, user-menu links, command-palette places and **Your access** lines are gone and its routes show "switched off"; a test fails on a module route or entry that names no module. Q2's J1–J3, AC1, AC3, AC4, AC12 and AC17 tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `## Experience`, `## Error handling`, AC1, AC3, AC4, AC12, AC17.
3. The plan: §2, D2, D10, D11, task FE1.
4. `frontend/src/features/modules/ModulesJourneys.test.tsx` (read-only).
5. `frontend/src/app/{nav.ts,places.ts,UserMenu.tsx,router.tsx,routeMeta.ts,queryClient.ts}`, `features/account/AccessPage.tsx`, `auth/useCan.ts`, `api/queries/{identity.ts,keys.ts}`, `lib/describeError.ts`.
6. The plan's "Close-out — every task".

Build:
- `auth/useModules.ts`: the four switches from the company permissions read, and "not known yet". A failed read counts as on: the API still refuses.
- `NavItem.module`; every consumer of the navigation honours it. Modules of the routes: `/timesheets*` time; `/staffing`, `/directory*`, `/projects/:projectId/staffing` staffing; `/clients*` clients; `/billing*` billing.
- One route wrapper draws S2 (`ModuleOff.Page`, `ModuleOff.Manage`) and a loading state while unknown.
- `features/admin/ModulesPage.tsx` (S1) with the spec's test ids, the four descriptions, the confirmation on switching off, Billing disabled with its reason, and Billing sent off with Time or Clients; on save, invalidate the permissions reads.
- `describeError` shows the server's detail for `module-off`; `queryClient.ts` invalidates the permissions reads when it sees one.
- Component and convention tests of your own (`routeMeta`, the navigation tagging, `useModules` while loading).

Not in FE1: panels and fields inside other screens (FE2); the journey tests (Q2); server code (B2: you bind to the contract, not to it).

Traps:
- An off entry is absent, not shown as missing a permission, on **Your access** too.
- `routeMeta.test.ts` compares the router's paths with the route titles both ways.
- Never build your own `QueryClient` in a test. Measure no coverage here: it is G1's.
- Q2's file also holds FE2's tests, red until FE2 lands: run it with the title filter below.

Gate: own tests — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/app src/auth src/features/admin src/features/account src/lib && npx vitest run src/features/modules/ModulesJourneys.test.tsx -t '\b(J1|J2|J3|AC1|AC3|AC4|AC12|AC17)\b')`.

Commit: `feat(web): company modules page, navigation and routes (050 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — the panels and fields inside other screens (fe-react, fe)

````
Depends on: Q2, FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/050-operations-modules-switch.md: the panels and fields inside other screens.

Deliverable: every panel, column and field named in the spec's "Where each module shows itself" is drawn with its module on and absent with it off, proven by an RTL test for each, and a sweep recorded under As built shows no other use of a module's query outside its own pages. Q2's AC7–AC11 and AC13 tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md`: `### Where each module shows itself`, `#### Changed screens`, AC7–AC11, AC13.
3. The plan: §2, §3, D10, task FE2, FE1's As built.
4. `frontend/src/features/modules/ModulesJourneys.test.tsx` (read-only).
5. The files of task FE2 in §3.
6. The plan's "Close-out — every task".

Build:
- Gate each panel with `useModules()`; where its data hook takes `enabled`, switch the read off too, so no refused call is made.
- The work table's Logged column is `modules.time && settings.trackTime`.
- Project settings → General: no Time panel with Time off; no Budget row or note with Billing off.
- Sweep after the named ones: `grep -rnE "useTimesheet|useCurrentTimesheetPeriod|TimeRollup|useMyCapacity|useCapacity|useStaffing|useClient|useBilling|useBudget|useRateCard|useInvoice|trackTime" frontend/src --include='*.tsx'`; every hit outside the module's own pages is gated or explained.
- One RTL test of your own per panel, field or column.

Not in FE2: navigation, routes, the Modules page (FE1); estimate fields (they stay); the journey tests (Q2).

Traps:
- While the switches are unknown draw neither the panel nor a gap that shifts later.
- My work and the project overview may have moved since this plan was written: find each surface by the sweep, not by the file name alone. Plan 049 moves them again after this plan lands and keeps your gates (D6, 049 D10).
- Measure no coverage here: it is G1's.

Gate: own tests — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/app src/auth src/lib src/features/admin src/features/account src/features/board src/features/tracker src/features/analytics src/features/settings src/features/projects src/features/clients src/features/staffing src/features/time && npx vitest run src/features/modules/ModulesJourneys.test.tsx)`.

Commit: `feat(web): hide switched-off modules inside every screen (050 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B2, T1, FE2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/050-operations-modules-switch.md: the whole set, once.

Deliverable: after `scripts/plan-integrate.sh 050 start` and the fold of `Tcms.Acceptance.050Q1` into `backend/tests/Tcms.IntegrationTests/Acceptance/Modules/`, locally these are green: the .NET build with warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. `Status:` records what is built but unverified: J1–J3 proven only by fetch-double RTL tests, never driven against the server, and each telemetry signal (the span `identity.company.set_modules`, the counter `tcms.identity.module.refusals`) that no test asserts.

First (D7): `scripts/plan-integrate.sh 050 start`. It records this plan's own diff as refs/plan-queue/050/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 050 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/050/base against refs/plan-queue/050/head, never against HEAD: after the merge HEAD holds other plans' files.
Then the fold, before any test runs: the Q project's tests and helpers move to backend/tests/Tcms.IntegrationTests/Acceptance/Modules/ — a move, no assertion changes — and the `QSuiteSetup` shim and the project are deleted. A helper-name clash is a rename, never a merge of two bodies. `grep -rn "Acceptance.050Q" backend` finds nothing afterwards.
Last, after your commit: `scripts/plan-integrate.sh 050 done`.

Read, in this order:
1. CLAUDE.md.
2. docs/specs/parallel-work-rules.md: "Plans in parallel", "Tests one task ahead of the code".
3. The plan: §2, §4, D1–D5, D9, every task's As built, task G1 (its gate commands).
4. docs/test-plans/050-operations-modules.md (Definition of Done).
5. The plan's "Close-out — every task".

Traps:
- The frontend gate is `npm run build`, never `tsc --noEmit`; lint is 0 warnings.
- A render that trips an error boundary fails a Vitest test unless it says why; never build a QueryClient.
- The packages build order is client → cli → mcp (`npm run build`).
- `tierClaims` and `citedFiles` tests live in packages and read frontend and backend comments.
- The smoke tests sign in to a company of their own: one that expects a module needs it switched on.
- The Time, Staffing, Crm and Billing suites run here for the first time since B2: a failure may belong to B2.
- Never run the whole set to check one fix. In a Q test you repair wiring only, named in As built; a test you believe wrong stays red as a dated D<n> with both readings.
- Check nothing by hand: no app, browser, stack or endpoint; what no test proves goes in Status as built but unverified.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
run the commands in task G1's block, then the coverage figures it names. Fix what you find by the fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close; a failure that moves between runs is fixed in the code, never retried until green. A failure may belong to any earlier task.

Commit: `test: operations module switches, whole set (050 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/050-operations-modules-switch.md: the documentation and the delivery note.

Deliverable: `docs/features.md` and the guides in `docs/business-model/` describe the four switches, their defaults, the Billing rule and what each hides, as the code at HEAD does; `docs/deliveries/050-operations-modules-switch.md` states what people can do now, what works differently and which acceptance criteria were not delivered.

First (D7): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. CLAUDE.md.
2. `docs/specs/2026-12-20-operations-modules-design.md` for purpose, never as evidence of what was built.
3. The plan: §1, D1–D5, every task's As built, task DOC1.
4. The code the tasks landed: `CompanyModuleEndpoints`, the module filter, `auth/useModules.ts`, `features/admin/ModulesPage.tsx`.
5. The plan's "Close-out — every task".

Build:
- The guides of the four areas each say the area needs its switch on.
- Glossary rows *Operations module* and *Switched off* gain their "Called in code".
- Say what works differently: a new company has all four off.

Not in DOC1: code, the in-app guide.

Traps:
- What the plan intended and did not build goes in the delivery note's *Not delivered* table.

Gate: own tests — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

Commit: `docs: operations modules a company can switch off (050 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

---

## 1. What already exists, and what is missing

Read on `master` at `9f1985d2` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–049 were not
on it: a surface they add is found by FE2's sweep and B2's route test.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| Four switches per company | `company` has a free `settings` jsonb and no switch (`backend/db/migrations/V1__initial_schema.sql:53`, `Tcms.Tenancy/Persistence/Company.cs`) | Columns, a read, a write | B1, B2 |
| Telling the client which are on | `GET /me/permissions` (`Tcms.Auth/MeEndpoints.cs:24`, schema `EffectivePermissions`) | `modules` | C1, B1 |
| Refusing an off module | Permission filter only (`Tcms.Identity/PermissionEndpointFilter.cs`); the four maps are chained at `Tcms.Server/TcmsApp.cs:191` | A module filter on every route | B2 |
| Client name on projects | `Tcms.Project/ProjectService.cs:60` reads names through `IClientDirectory`; absent ids draw no client | No names when off; no `clientId` on create | B2 |
| Approved hours in capacity | `Tcms.Staffing/StaffingViews.cs:41` reads approved time | Null when Time is off | B2 |
| Demo data | `Tcms.Server/Seeding/DemoDataSeeder.cs:21` provisions, then fills every module | Switch demo companies on | B1 |
| Command line refusal | `describeRefusal` words every `403` as a missing permission (`packages/client/src/core/refusal.ts:94`) | Print the server's sentence | T1 |
| MCP tool list | `isListed` gates on permissions (`packages/mcp/src/tool.ts:186`) | Gate on the module too | T1 |
| Navigation | `frontend/src/app/nav.ts` gates entries by permission; `places.ts:58` and `UserMenu.tsx:64` link timesheets with no gate | A module tag, a switched-off page | FE1 |
| Switching them | — | The Modules page | FE1 |
| Module panels elsewhere | Time panel and Client panel in project settings (`features/settings/GeneralSettingsPage.tsx:121,138`), work table, issue, analytics, My work, overview, projects list, client page | Each hidden when off | FE2 |

## 2. The rules the tasks implement

The spec's `### Where each module shows itself`, `## Error handling`, `## Data model`, `## Experience` and
`## API surface` are the rules; nothing here restates them. In short:

- **A switch is not a permission** (D2). No permission, role or grant changes.
- **Off means refused and not drawn, never deleted.** No record, setting or role changes when a switch does.
- **Billing needs Time and Clients.**
- **New companies: all four off. Companies that exist at upgrade: all four on.**

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V35__company_modules.sql`; re-scaffolded `Company*.cs`; `Tcms.Tenancy/CompanyModules.cs`; `Tcms.Auth/MeEndpoints.cs`; `ContractModels.g.cs`; the stub table and its test; `Tcms.Server/Seeding/`; the test harness seeds; the ERD |
| Q1 | `backend/tests/Tcms.Acceptance.050Q1/` (temporary; G1 folds it into `tests/Tcms.IntegrationTests/Acceptance/Modules/`) |
| B2 | `Tcms.Identity/{CompanyModuleEndpoints,ModuleEndpointFilter,PermissionEndpoints,IdentityTelemetry}.cs`; `Tcms.Http/ProblemResults.cs`; the `*Endpoints.cs` of `Tcms.Time`, `Tcms.Staffing`, `Tcms.Crm`, `Tcms.Billing`; `Tcms.Project/ProjectWriteService.cs`; `Tcms.Crm/CrmClientDirectory.cs`; `Tcms.Staffing/StaffingViews.cs`; `tests/Tcms.IntegrationTests/Modules/`, `tests/Tcms.Identity.UnitTests/` |
| Q2 | `frontend/src/features/modules/ModulesJourneys.test.tsx` |
| Q3 | `packages/cli/src/modules.acceptance.test.ts`, `packages/mcp/src/modules.acceptance.test.ts` |
| T1 | `packages/client/src/core/refusal.ts`, `packages/mcp/src/`, the gateway's generated tool list, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `frontend/src/auth/useModules.ts`, `app/{nav,places,routeMeta,router,UserMenu,queryClient}`, `features/admin/ModulesPage.tsx`, `features/account/AccessPage.tsx`, `api/queries/{identity,keys}.ts`, `lib/describeError.ts` |
| FE2 | `features/board/MyWorkPage.tsx` and its timesheet-approvals link, `features/tracker/{TimePanels,IssueDetailPage,WorkTablePage}.tsx`, `features/analytics/AnalyticsPage.tsx`, `features/settings/GeneralSettingsPage.tsx`, `features/projects/{ProjectOverviewPage,ProjectsPage,ProjectCreateDialog}.tsx`, `features/clients/ClientPage.tsx`, `features/staffing/StaffingPage.tsx`, `features/time/TimesheetPage.tsx` |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.
A task gates only its own tests, its own Q project or file, and the static checks (build, format, lint);
coverage and every other task's tests are G1's, once.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Identity.UnitTests                                # one project per call (MSB1008)
# Q1, builds and lists (runs none):
dotnet build tests/Tcms.Acceptance.050Q1 --no-dependencies
dotnet test tests/Tcms.Acceptance.050Q1 --no-build --list-tests
# B2, runs Q1's tests first:
dotnet test tests/Tcms.Acceptance.050Q1
```

**Coverage floor.** ≥ 80% of branches over the plan's changed files, measured once, in G1, over
`refs/plan-queue/050/base..head` (the command is G1's gate block); no other task measures it.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green and nothing has run them together until G1: the whole suite, the smoke tests and coverage have not run. After B1 the columns exist, `/me/permissions` reports them and nothing
enforces them; a company provisioned then reads all four off and can still use them. After B2 the API
enforces and a new company is refused the four with no screen to switch them on until FE1, so B2 to FE1 is
not a state to release. Entries disappear from screens after FE1, panels after FE2.

## Decisions

~~**D1 — Plans 036–049 are prerequisites.** The system plan builds F15 last: it takes migration `V35` after
049's `V34`, and it hides what those plans put on screens. C1 and B1 stop with
`PLAN_QUEUE: BLOCKED plan 049 is not built` when `backend/db/migrations/V*__home.sql` is missing. Cost: the
queue runs them first.~~ → superseded 2026-12-21 by D6.

**D2 — A switch is a company fact, not a permission.** Rejected: removing the modules' permission keys when
off, which would mangle `time:approve` (timesheet approval and staffing allocation) and tell people they
lack a permission they hold. Cost: a second check beside the permission one, on both sides.

**D3 — The module check answers before the permission check.** A person without the permission is told the
module is off. Cost: the answer does not say whether they could use it were it on.

**D4 — The journeys are proven in Vitest ~~and by hand~~ → superseded 2026-12-22 by D9, with no browser e2e suite.** The repository has none.
Cost: a browser-only fault is found ~~by G1's walk or~~ → superseded 2026-12-22 by D9: nobody walks them; it is found by the nightly run or not at all.

**D5 — Route coverage is computed.** A test reads the running host's endpoints, so a route added to one of
the four modules without the filter fails it. Cost: a module route declared outside those four assemblies
is not seen.

**D6 — Runs after 039 (2026-12-21).** Nothing in 040–048 shows Time, Staffing, Clients or Billing: none of their plans names those modules' trees (checked 2026-12-21). Plan 049 moves My work, the overview and the projects list, so it now runs after this plan and keeps its gates (049 D10). It waits for 039 only because 039 has no integration step: a 039 merging after this plan would land `V24` below this plan's migration. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plans 040–048, whichever are running, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D7). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D7 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 050 start`: it records this plan's own diff as `refs/plan-queue/050/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 050 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D9: no task brings the compose stack up, so `scripts/plan-integrate.sh 050 lock` is unused. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 050 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D8 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D9: TD2 blocks nothing, and a Q task waits for TD1 and the contract and stubs only. Cost: none.

**D9 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stub) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (the web journeys) and Q3 (the package tests); T1 after Q3, FE1 after Q2, FE2 after FE1. A Q task depends on TD1 and on the contract and stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Q1 writes a compile unit of its own, `backend/tests/Tcms.Acceptance.050Q1/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.Modules`, keeps its helpers inside the project (`Modules…`) and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`; `tsc -b` and `vitest list` on the web; `vitest list` on the packages), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2 runs Q1's project first and repairs its wiring only, naming each repair in `As built`; G1 folds it into `Tcms.IntegrationTests/Acceptance/Modules/` (a move, no assertion changes; shim and project deleted) before the whole set. AC binding, each AC bound to one Q, and split only by which task builds the behaviour: **Q1** holds AC2, AC5, AC6, AC16 and AC18, and AC1, AC4, AC9, AC11, AC13 and AC17 as the API sees them (B2 and B1 build them); **Q2** holds J1–J3, AC3, AC7, AC8, AC10 and AC12, and AC1, AC4, AC9, AC11, AC13 and AC17 as the screens show them (FE1 and FE2 build them); **Q3** holds AC14 and AC15 (T1). The computed route check (D5) is B2's own test, and B1 keeps its own tests of the migration, the read and the demo seeder beside Q1's AC2 and AC18. No task checks anything by hand: no walk of J1–J3, no local stack, no telemetry smoke, no `lock`, no endpoint called by hand. A telemetry signal is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests, its Q project or file and the static checks; coverage is measured once, in G1, and the Time, Staffing, Crm and Billing suites run once there too. Cost: a Q task writes against a stub it cannot run, so a wrong path, test id or label is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; the AC6 route table is written before the routes carry their filter; no journey is ever driven against the real server.

**D10 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q2 writes every `fe` task's journeys in one file, `features/modules/ModulesJourneys.test.tsx` (outside `features/admin`, so FE1's and FE2's directory runs do not pick up the other's red tests), drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend tasks and T1 only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 and FE2 write component tests of their own and run Q2's file by title filter: FE1 turns J1–J3, AC1, AC3, AC4, AC12 and AC17 green, FE2 AC7–AC11 and AC13. Q3 does the same for `packages/` and never runs beside T1. Cost: Q2 is written before either screen exists, so a test naming a control is wired to the spec's `## Experience` test ids, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D11 — Client tasks bind to the contract, not to B2 (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint; each shares no file and no build tree with B2. G1 waits for B2, T1 and FE2. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering calls`
were approved with it on 2026-12-20.

## Open questions

None.

## 5. Tasks

### C1 — the contract: the switches, the new operation, the refusal

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`; both TypeScript copies are regenerated, both fixture factories build `modules` with all four on, and both builds pass.
**Depends on:** —.
**Budget:** ~100k — CLAUDE.md 15k, spec and plan sections 12k, the four tags of the contract 35k, fixtures and contractBodies 18k, writes 10k, build and test output 10k.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/app src/features/account)`.

- `CompanyModules` requires all four; `EffectivePermissions` requires `modules`.
- `PUT /company/modules`, and `403` `module-off` on the four tags and `POST /projects`.
- **Not in C1:** server code (B1, B2), tools (T1), screens (FE1, FE2).

### B1 — V35, the module read, contract models, the 501 stub

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `V35__company_modules.sql` creates the spec's `## Data model`; `ICompanyModules` answers which are on; `GET /me/permissions` serves them; `PUT /company/modules` answers `501`; upgraded companies read all on, new ones all off, demo companies all on (B1's own tests); the build is green.
**Depends on:** C1 (the contract).
**Budget:** ~110k — CLAUDE.md 15k, spec and plan sections 14k, migration, entity and `/me/permissions` 20k, the seeder and harness seeds 25k, writes 18k, build and test output 18k.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Modules.|FullyQualifiedName~DemoData|FullyQualifiedName~Provisioning"`.

- Columns added with `true`, then defaulted to `false`; CHECK `ck_company_billing_needs`.
- Its own tests in `tests/Tcms.IntegrationTests/Modules/`: the migration's defaults, the read, the seeder, provisioning.
- **Not in B1:** enforcing or saving (B2); the acceptance tests (Q1).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/050-operations-modules.md`: a `TP-` scenario for each of AC1–AC18 bound to its executor (Q1, Q2 or Q3, a criterion split between the API and the screens once for each half), the harness, Definition of Ready and Done.
**Depends on:** none (D8).
**Budget:** ~80k — CLAUDE.md 15k, spec 25k, harness and test folders 20k, writes 18k, review 2k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- **Not in TD1:** cases (TD2), tests (Q1, Q2, Q3 and the implementation tasks' own).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/050-operations-modules.md`: a journey case for J1–J3 and a case for each of AC1–AC18, with the switch decision table.
**Depends on:** TD1. Blocks nothing (D9).
**Budget:** ~90k — CLAUDE.md 15k, spec 25k, test plan 12k, writes 35k, review 3k.
**Gate: none** — a document; the agent's own review is the check.

- **Not in TD2:** automation.

### Q1 — API acceptance tests for the switches

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.050Q1/` (a temporary project, D9) holds B2's acceptance tests in the namespace `Tcms.IntegrationTests.Acceptance.Modules`, each citing its `AC<k>` and `TP-` id: AC2, AC5, AC6, AC16 and AC18, and AC1, AC4, AC9, AC11, AC13 and AC17 as the API sees them, 11 methods (AC6's data-driven). They build and list; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~120k — CLAUDE.md 15k, spec, test plan and cases 25k, harness and module arrangers 40k, project and shim 3k, writes 30k, build and list output 7k.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.050Q1 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.050Q1 --no-build --list-tests`. It runs none.

- Helpers inside the project, named `Modules…`; one `QSuiteSetup` shim; not in `Tcms.slnx`.
- AC6 is data-driven with a literal row per method and path.
- **Not in Q1:** screens (Q2), tools (Q3), fixes, running anything.

### B2 — saving the switches and enforcing them

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `PUT /company/modules` saves, validates and audits; every route of the four modules refuses when off and a test fails on one that does not; `client` and approved hours go null as the spec says; Q1's acceptance tests pass.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~140k — CLAUDE.md 15k, spec and plan sections 15k, filter, problem and audit code 15k, the thirteen route maps 30k, project, directory and capacity code 20k, Q1's classes 8k, writes 25k, build and test output 12k. Split if over: the `PUT` and audit first, enforcement second.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Identity.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Modules."`, `dotnet test tests/Tcms.Acceptance.050Q1`.

- Span `identity.company.set_modules`, counter `tcms.identity.module.refusals`.
- **Not in B2:** tools (T1), screens (FE1, FE2), the Time, Staffing, Crm and Billing suites (G1).

### Q2 — web journey tests: the switches, the routes and the panels

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/modules/ModulesJourneys.test.tsx` holds 14 Vitest + RTL journey tests, each citing its `AC<k>` or `J<n>` and its `TP-` id: J1, J2, J3, and AC1, AC3, AC4, AC7, AC8, AC9, AC10, AC11, AC12, AC13 and AC17 as the screens show them. They compile (`tsc -b`, lint) and list, 14 of them; none is run and none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~100k — CLAUDE.md 15k, spec `## Experience` and criteria 15k, TD1's rows 5k, an existing page test, fixtures and the router-render helper as patterns 22k, fourteen tests 28k, build, lint and list output 10k, churn 5k.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/modules/ModulesJourneys.test.tsx)`; the list shows 14 tests. It runs none.

- It runs beside backend tasks and T1, never beside FE1 or FE2 (D10): `tsc -b` compiles the whole tree.
- It imports no file FE1 or FE2 creates; it drives the screens through the router and the contract's fixtures.
- **Not in Q2:** component tests (FE1, FE2), package tests (Q3), the server.

### Q3 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/modules.acceptance.test.ts` (2 tests) and `packages/mcp/src/modules.acceptance.test.ts` (3 tests), each citing `AC14` or `AC15` and its `TP-` id, through the contract's fetch doubles. They build and list, 5 of them; none is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~70k — CLAUDE.md 12k, spec and TD1's rows 8k, an existing CLI and MCP test and the client fixtures as patterns 18k, five tests 14k, build and list output 10k, churn 8k.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/modules.acceptance.test.ts && npx vitest list --root mcp src/modules.acceptance.test.ts)`; the lists show 2 and 3 tests. It runs none.

- It never runs beside T1 (D10) and builds in the root script's order, never `--workspaces`; it imports no file T1 creates.
- **Not in Q3:** the web (Q2), the server, T1's own unit tests.

### T1 — the command line and the MCP tools

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** AC14 and AC15: the CLI prints the switched-off sentence; the MCP server lists no tool of an off module and answers a call to one with the sentence. Q3's 5 acceptance tests pass.
**Depends on:** Q3 (the tests it turns green), C1 (the types, the fixtures).
**Budget:** ~105k — CLAUDE.md 15k, spec and plan 10k, client refusal and MCP server files 35k, Q3's tests 6k, T1's own unit tests 15k, writes 14k, build and test output 10k.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run -w @tcms/client && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/modules.acceptance.test.ts && npx vitest run --root mcp)`.

- The surface spec records the module tag per tool.
- **Not in T1:** a command or tool that changes a switch; the acceptance tests (Q3, read-only).

### FE1 — the Modules page, navigation and routes

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** S1 and S2 of the spec; off modules leave navigation, menus, places and **Your access**; a convention test fails on an untagged module route or entry; Q2's J1–J3, AC1, AC3, AC4, AC12 and AC17 tests pass.
**Depends on:** Q2 (the tests it turns green), C1 (the types, the fixtures).
**Budget:** ~135k — CLAUDE.md 15k, spec and plan 18k, navigation, router, palette and access files 45k, admin page precedents 12k, Q2's tests 5k, writes 28k, build and test output 12k.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/app src/auth src/features/admin src/features/account src/lib && npx vitest run src/features/modules/ModulesJourneys.test.tsx -t '\b(J1|J2|J3|AC1|AC3|AC4|AC12|AC17)\b')`.

- `auth/useModules.ts`; `NavItem.module`; one route wrapper; `module-off` in `describeError` and `queryClient`.
- **Not in FE1:** panels inside other screens (FE2); the journey tests (Q2, read-only).

### FE2 — the panels and fields inside other screens

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** every panel, column and field of the spec's table is gated, with an RTL test each, and the sweep is recorded; Q2's AC7–AC11 and AC13 tests pass.
**Depends on:** Q2 (the tests it turns green), FE1 (`useModules`).
**Budget:** ~140k — CLAUDE.md 15k, spec and plan 15k, the dozen screens of §3 60k, their tests 22k, Q2's tests 5k, writes 15k, build and test output 8k. Split if over: Time first, the other three second.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/app src/auth src/lib src/features/admin src/features/account src/features/board src/features/tracker src/features/analytics src/features/settings src/features/projects src/features/clients src/features/staffing src/features/time && npx vitest run src/features/modules/ModulesJourneys.test.tsx)`.

- A gated read is not made when its module is off.
- **Not in FE2:** navigation and routes (FE1).

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 050 start` and the fold of `Tcms.Acceptance.050Q1` into `backend/tests/Tcms.IntegrationTests/Acceptance/Modules/`, every suite of the three stacks green, ≥ 80% branch coverage over the plan's files per stack, TD1's Definition of Done; `Status:` lists J1–J3 and each unasserted telemetry signal as built but unverified.
**Depends on:** B2, T1, FE2.
**Budget:** ~150k — CLAUDE.md 15k, plan and test plan 20k, the fold 6k, suite output 60k, fix loop 45k, churn 4k.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/050/base PLAN_HEAD=refs/plan-queue/050/head
# after `scripts/plan-integrate.sh 050 start`: fold the Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Modules && for n in 1; do
  for f in $(find tests/Tcms.Acceptance.050Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Modules/; done
  git rm -rf -q tests/Tcms.Acceptance.050Q$n && rm -rf tests/Tcms.Acceptance.050Q$n; done)
(cd backend && dotnet run --project tools/Tcms.ContractGen && git diff --exit-code src/Tcms.Http/Contract)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel-050)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`. The fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried until green. In a Q test (folded or not) you repair wiring only, named in `As built`; a test you believe wrong stays red as a dated `D<n>` with both readings, and the user resolves it.

- **Not in G1:** feature work, product documentation (DOC1), any hand check: nothing here starts the app, a browser or a stack.
- **First (D7):** `scripts/plan-integrate.sh 050 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/050/base` against `refs/plan-queue/050/head`. **Then the fold:** the Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/Modules/` with no assertion changes (a helper-name clash is a rename), the `QSuiteSetup` shim and the project are deleted, and `grep -rn "Acceptance.050Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 050 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the guides describe the switches as built; `docs/deliveries/050-operations-modules-switch.md` exists.
**Depends on:** G1.
**Budget:** ~80k — CLAUDE.md 15k, plan and As built 15k, the landed code 25k, writes 20k, lint 5k.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- **Not in DOC1:** code, the in-app guide.
- **First (D7):** `git merge --no-edit master`; a conflict in `docs/` keeps both sides, one outside it stops `PLAN_QUEUE: BLOCKED integration conflict in <files>`.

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
