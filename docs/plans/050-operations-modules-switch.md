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

C1, B1, B2, TD1, TD2, Q1, Q3, T1, Q2, FE1 and FE2 have landed; every other task is live.

---

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B2, T1, FE2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/050-operations-modules-switch.md: the whole set, once.

Deliverable: after `scripts/plan-integrate.sh 050 start` and the fold of `Tcms.Acceptance.050Q1` into `backend/tests/Tcms.IntegrationTests/Acceptance/Modules/`, locally these are green: the .NET build with warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. `Status:` records what is built but unverified: J1–J3 proven only by fetch-double RTL tests, never driven against the server, and each telemetry signal that no test asserts (B2's unit tests assert the counter `tcms.identity.module.refusals`, and the span `identity.company.set_modules` on its invalid path only).

Known red before you start: Q2's AC7 in `frontend/src/features/modules/ModulesJourneys.test.tsx`, on the command palette's search row only (D17): leave the test as it is, resolve it with the user, and every other frontend test is green.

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

**D12 — Where C1 differs from its text (2026-12-22).** (a) The plan says an operation that already lists `403` "keeps one response and names `module-off` in its description". Those operations referenced the shared `Forbidden` response, which has no per-operation description, so each still has one `403`, now a reference to a second shared response, `ForbiddenOrModuleOff`, which names `module-off`. (b) The plan and §3 name both `fixtures.ts` and both `contractBodies.ts`. The web's permissions builder is `frontend/src/test/permissions.ts`, and neither `contractBodies.ts` holds a permissions body, so those two and the web `fixtures.ts` are unchanged.

**D13 — The confirmation's company name has no source (Q2, 2026-12-22).** The spec's S1 and TC-MOD-011 say the confirmation names the company and the module; `openapi.yaml` gives the web no company name (`CurrentUser`, `EffectivePermissions`). Readings: add the name to the contract, or the dialog names no company. Q2 asserts the module and the sentences only. For FE1 and the user; nothing is blocked.

**D14 — Where B1 differs from its text (2026-12-22).** (a) The block puts B1's tests in `tests/Tcms.IntegrationTests/Modules/`. The demo seeder's test is in `Operator/SeedDemoDataTests.cs`: that fixture needs a database with no demo company, so a second seeding fixture would collide with it. (b) The block says the build is green; `Tcms.ContractTests`, outside B1's gate, holds three tests that require every contract operation to have a handler. C1 added `PUT /company/modules` and B1 is told to leave it a `501`, so they stay red until B2. Readings: give the route a handler now, or leave the tests red for one task. They are left as they are; B2 turns them green. Cost: the branch must not be released or merged between B1 and B2, which §4 already says of B2 to FE1.

**D15 — Where FE1 differs from its text (2026-12-22).** (a) D13: the confirmation names the module and no company; the contract carries no name and FE1 changes no contract. Adding it stays open to the user. (b) A refused save is shown on the page only, as the spec's notification surface says; the React rules also ask for a notification. (c) A `module-off` refusal raises the notification even for a `meta.handled` call, because re-reading the switches replaces the page that would have shown it. (d) `components/ConfirmDialog.tsx`, outside FE1's files in §3, gained `confirmTestId` (the spec's `Modules.Confirm.Button`) and `onCloseAutoFocus`.

**D16 — The shape of `company.modules_changed`'s `changes` (Q1, 2026-12-22).** The spec's AC5 asks for "what each switch was and became" and B2's text for "before and after"; neither names keys. Readings: `{"before": {four switches}, "after": {four switches}}`, or one `{"from","to"}` per changed switch as the single-field audit rows do. Q1 asserts the first: it says what every switch was and became, changed or not, in the contract's own `CompanyModules` shape. B2 writes it so.

**D17 — AC7's palette assertion cannot hold (FE2, 2026-12-22).** `ModulesJourneys.test.tsx` AC7 (TP-007) types "Timesheet" in the command palette and expects no `Palette.Row` whose text contains it. The palette always ends with a row `Search all test cases for “<query>”` (`app/CommandPalette.tsx`, so that Enter is never a dead key), which echoes the query and carries that test id. Readings: (a) the assertion is wrong: AC7 is about Time's entries, and the search row is not one; it should leave that row out. (b) the palette should offer no search row, or give it another test id, when the query names an off module. The test is unchanged and stays red, the rest of it passes, and no product code was bent to it. For G1 and the user.

**D18 — Where B2 differs from its text (2026-12-22).** (a) `tcms.identity.module.refusals` counts the route filter's refusals only. `POST /projects` with a client is refused in `Tcms.Project`, which cannot reach `IdentityTelemetry`; it shows as the `project.create` span's outcome `module_off`. Readings: that is enough, or the counter moves to a foundation module both can see. (b) The spec does not say what `PUT /company/modules` answers when the session has no company open and the caller holds `company:settings` instance-wide: it answers `403` "Open a company before changing its modules." and writes nothing, rather than failing on the missing company.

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
- **As built (2026-12-22):** nothing built; blocked. `git ls-files | grep __assist.sql` finds nothing on this branch (`2662f2e1`, same as `master`). `V24__assist.sql` is in `4e18e0bd`, on `plan-queue/039-connect-ai-1d39f3` only, which is not merged into `master`. The contract, both TypeScript copies and the fixtures are unchanged, and the gate was not run.
- **As built (2026-12-22):** built, after the user merged 039 into `master` and this branch was fast-forwarded to `7f3ad2c1` (`V24__assist.sql` present).
  - Contract (`docs/specs/openapi.yaml`): schema `CompanyModules`; `EffectivePermissions.required` has `modules`; `PUT /company/modules` (`setCompanyModules`, tag `admin`). 57 operations are in scope (the four tags and `POST /projects`): 55 point at the new response `ForbiddenOrModuleOff`, and `GET /time/rollup/issues` and `GET /staffing/capacity/me`, which had no `403`, at `ModuleOff`. Descriptions also say the null `approvedHours`/`utilisationPercent` and `client: null` (D12).
  - Both `schema.d.ts`/`schema.ts` regenerated with `npm run gen:api`.
  - Builders: `allModules(overrides)` and `modules` on `heldPermissions` in `frontend/src/test/permissions.ts`; the same on `permissions` in `packages/client/src/test/fixtures.ts`, re-exported by `packages/mcp/src/test/harness.ts`. Hand-built bodies fixed in `useCan.test.tsx`, `PermissionGate.test.tsx` and `packages/mcp/src/session.test.ts`.
  - Gate: both builds and both lints exit 0; client `contractPairing`, `shapesContract`, `citedFiles` 13/13; frontend `src/app src/features/account` plus `src/auth` and `PermissionGate` 334/334; `packages/mcp` `session.test.ts` 18/18. No other suite was run.
  - Red until B1, not run: `Tcms.ContractGen.Tests` (the C# models are B1's).
  - Committed by the queue inside `a8b02510` (`plan-queue: TD1 — the test plan`), which ran beside this task: the contract, TypeScript and test files of C1 are in that commit, not in one of their own.
  - Built but unverified: the .NET tests that read the contract (`Tcms.ContractTests`, the contract stub tests) against this change; `packages/gateway` (its stub serves no `modules`, see T1).

### B1 — V35, the module read, contract models, the 501 stub

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `V35__company_modules.sql` creates the spec's `## Data model`; `ICompanyModules` answers which are on; `GET /me/permissions` serves them; `PUT /company/modules` answers `501`; upgraded companies read all on, new ones all off, demo companies all on (B1's own tests); the build is green.
**Depends on:** C1 (the contract).
**Budget:** ~110k — CLAUDE.md 15k, spec and plan sections 14k, migration, entity and `/me/permissions` 20k, the seeder and harness seeds 25k, writes 18k, build and test output 18k.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Modules.|FullyQualifiedName~DemoData|FullyQualifiedName~Provisioning"`.

- Columns added with `true`, then defaulted to `false`; CHECK `ck_company_billing_needs`.
- Its own tests in `tests/Tcms.IntegrationTests/Modules/`: the migration's defaults, the read, the seeder, provisioning.
- **Not in B1:** enforcing or saving (B2); the acceptance tests (Q1).
- **As built (2026-12-22):** built.
  - `backend/db/migrations/V35__company_modules.sql`; `company` re-scaffolded; `Company.SwitchModules(ModuleSwitches, DateTimeOffset)` (bumps `UpdatedAt`, `LockVersion`); ERD row added.
  - `Tcms.Tenancy`: `CompanyModule`, `ModuleSwitches` (`AllOff`, `AllOn`, `IsOn`), `ICompanyModules` (`IsOnAsync`, `ReadAsync`), registered scoped by `AddTcmsTenancy`. With no company open it answers all off without a query. The row is read once per scope, so a save in the same scope is not seen by a later read.
  - `/me/permissions` serves `modules` (`Tcms.Auth/MeEndpoints.cs`). `PUT /company/modules` is the contract stub's `501`.
  - `IDemoStore.SwitchAllModulesOnAsync`, called by `DemoDataSeeder` before each company is filled, so a re-run switches a demo company back on.
  - Harness: `Seed.CompanyAsync` and `Seed.NamedCompanyAsync` write all four on; `Seed.BareCompanyAsync` and `provision-company` leave all off. `EffectivePermissionsDto.Modules`.
  - Tests: `tests/Tcms.IntegrationTests/Modules/` (migration, read, provisioning), the demo seeder's in `Operator/SeedDemoDataTests.cs` (D14), `Tcms.Tenancy.UnitTests/CompanyModulesTests.cs`. The two pinned migration lists (`TcmsMigratorTests`, `MigrateVerbTests`) now hold `V35`.
  - Gate exit 0: build 0 warnings, format clean, `ContractGen.Tests` 23, `ArchitectureTests` 153, the filtered integration run 222. Also run whole: `Server.UnitTests` 304, `Tenancy.UnitTests` 137, `Auth.UnitTests` 319.
  - Red, expected until B2: three `Tcms.ContractTests` (`Should_ServeTheOperation_…`, `Should_AccountForEveryOperation_…`, `Should_NameTheSameMembers_…`), all naming only `PUT /company/modules` (D14).
  - Built but unverified: the `501` from `PUT /company/modules` is asserted by no test of B1's own; no coverage was measured; the other integration suites were not run.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/050-operations-modules.md`: a `TP-` scenario for each of AC1–AC18 bound to its executor (Q1, Q2 or Q3, a criterion split between the API and the screens once for each half), the harness, Definition of Ready and Done.
**Depends on:** none (D8).
**Budget:** ~80k — CLAUDE.md 15k, spec 25k, harness and test folders 20k, writes 18k, review 2k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- **Not in TD1:** cases (TD2), tests (Q1, Q2, Q3 and the implementation tasks' own).
- **As built (2026-12-22):** `docs/test-plans/050-operations-modules.md`, 75 rows (`TP-001`–`TP-075`): TP-001–014 Q2, TP-015–025 Q1, TP-026–030 Q3, TP-031–050 the spec's table and what stays visible, TP-051–056 "nobody", TP-057–075 the implementation tasks' own; Ready, Done, OQ1–OQ8. Written beside C1 and B1; plan 039 merged (`7f3ad2c1`) during the task and the cited harness lines were re-read. Found: `GET /clients/{clientId}/billing` is tagged `clients` and served by `Tcms.Billing`; planned as Billing (OQ1), written into Q1's and B2's blocks. No file under test was run; no gate.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/050-operations-modules.md`: a journey case for J1–J3 and a case for each of AC1–AC18, with the switch decision table.
**Depends on:** TD1. Blocks nothing (D9).
**Budget:** ~90k — CLAUDE.md 15k, spec 25k, test plan 12k, writes 35k, review 3k.
**Gate: none** — a document; the agent's own review is the check.

- **Not in TD2:** automation.
- **As built (2026-12-22):** `docs/test-cases/050-operations-modules.md`, 49 cases `TC-MOD-001`–`049` (P1 28, P2 18, P3 3): journeys 001–006, the 16-row Billing decision table DT-1 with 007–011, the 56 operations in OP-1 (018), every AC1–AC18, J1–J3 and `TP-001`–`TP-056` traced by script (none missing). Also `050-operations-modules-basis.md` (rules BR-1–BR-8, connections, questions Q-1–Q-9), which the plan did not name. Open for the owner: Q-1–Q-9, and whether a re-run of `seed-demo-data` switches an existing demo company back on (TC-MOD-040). Q-8: with Time off and Staffing on, My work and the timesheet lose the capacity figure too. Nothing was run; no gate.

### Q1 — API acceptance tests for the switches

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.050Q1/` (a temporary project, D9) holds B2's acceptance tests in the namespace `Tcms.IntegrationTests.Acceptance.Modules`, each citing its `AC<k>` and `TP-` id: AC2, AC5, AC6, AC16 and AC18, and AC1, AC4, AC9, AC11, AC13 and AC17 as the API sees them, 11 methods (AC6's data-driven). They build and list; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~120k — CLAUDE.md 15k, spec, test plan and cases 25k, harness and module arrangers 40k, project and shim 3k, writes 30k, build and list output 7k.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.050Q1 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.050Q1 --no-build --list-tests`. It runs none.

- Helpers inside the project, named `Modules…`; one `QSuiteSetup` shim; not in `Tcms.slnx`.
- AC6 is data-driven with a literal row per method and path.
- **Not in Q1:** screens (Q2), tools (Q3), fixes, running anything.
- **As built (2026-12-22):** built. `backend/tests/Tcms.Acceptance.050Q1/`, outside `Tcms.slnx`, nothing under `Harness/`.
  - 11 methods: `ModulesSwitchTests` (TP-015, TP-017 with 6 rows, TP-018), `ModulesRefusalTests` (TP-019: 56 literal rows × `CompanyAdmin`, `InstanceAdmin`, `ApiToken`), `ModulesProvisioningTests` (TP-016), `ModulesEffectTests` (TP-020–024), `ModulesDemoSeedTests` (TP-025).
  - Gate: `dotnet build tests/Tcms.Acceptance.050Q1 --no-dependencies` 0 warnings, 0 errors; `--list-tests` lists 183 (168 + 6 + 9 single). `dotnet format whitespace --folder` exits 0. Nothing was run.
  - Choices the cases left open: D16; the API token carries Company Admin; TP-025 reads each company's timesheets as its Manager (`vertex`'s administrator logs no hours) and takes "holds data" for Staffing as a person with a skill; TP-025 has its own Postgres and host, so the fold does not collide with `SeedDemoDataTests`; TP-016 reads the upgraded company by SQL (no host runs over the scratch database).
  - For G1's fold: `[assembly: Parallelizable]` sits in `QSuiteSetup.cs` and goes with it; every other file and helper is named `Modules…`.
  - Built but unverified: every test (first run is B2's).


### B2 — saving the switches and enforcing them

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `PUT /company/modules` saves, validates and audits; every route of the four modules refuses when off and a test fails on one that does not; `client` and approved hours go null as the spec says; Q1's acceptance tests pass.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~140k — CLAUDE.md 15k, spec and plan sections 15k, filter, problem and audit code 15k, the thirteen route maps 30k, project, directory and capacity code 20k, Q1's classes 8k, writes 25k, build and test output 12k. Split if over: the `PUT` and audit first, enforcement second.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Identity.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Modules."`, `dotnet test tests/Tcms.Acceptance.050Q1`.

- Span `identity.company.set_modules`, counter `tcms.identity.module.refusals`.
- **Not in B2:** tools (T1), screens (FE1, FE2), the Time, Staffing, Crm and Billing suites (G1).
- **As built (2026-12-22):** built.
  - `PUT /company/modules`: `Tcms.Identity/{CompanyModuleEndpoints,CompanyModuleService,CompanyModulesBody,CompanyModulesSave}.cs`, mapped in `TcmsApp`. The row is locked (`FOR UPDATE`) for the comparison; row and `company.modules_changed` (target `company`) commit together.
  - Enforcement: `RequireModule` (`PermissionEndpoints.cs`), `ModuleEndpointFilter`, `ModuleMetadata`, `ProblemResults.ModuleOff`/`ModuleOffType`; the 13 route maps of the four modules register on a group. `POST /projects` with a `clientId`: `ProjectWrite.ClientsOff`, asked before the permission. `CrmClientDirectory.NamesOfAsync` answers none with Clients off; `StaffingService` serves null `approvedHours`/`utilisationPercent` with Time off.
  - Signals: span `identity.company.set_modules` (tags company, user, `outcome` = `saved`/`unchanged`/`invalid`), counter `tcms.identity.module.refusals{module}`, one information log per change. `ModuleEndpointFilterTests` asserts the counter and `CompanyModuleServiceTests` the span on the invalid path (D18).
  - Tests: `IntegrationTests/Modules/ModuleRouteTests.cs` (4 cases, one per assembly), `Identity.UnitTests/{ModuleEndpointFilterTests,CompanyModuleServiceTests}.cs`. No Q1 test needed a repair.
  - Gate exit 0: build 0 warnings, format clean, `Identity.UnitTests` 410, `ArchitectureTests` 153, `.Modules.` 12, `Tcms.Acceptance.050Q1` 183/183, `ContractTests` 47 (the three reds of D14 are green). Also run: `Server.UnitTests` 304, `Staffing`/`Project`/`Crm.UnitTests` 81/179/29.
  - Built but unverified: the Time, Staffing, Crm and Billing suites (G1); two saves at once (the row lock); no coverage measured.

### Q2 — web journey tests: the switches, the routes and the panels

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/modules/ModulesJourneys.test.tsx` holds 14 Vitest + RTL journey tests, each citing its `AC<k>` or `J<n>` and its `TP-` id: J1, J2, J3, and AC1, AC3, AC4, AC7, AC8, AC9, AC10, AC11, AC12, AC13 and AC17 as the screens show them. They compile (`tsc -b`, lint) and list, 14 of them; none is run and none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~100k — CLAUDE.md 15k, spec `## Experience` and criteria 15k, TD1's rows 5k, an existing page test, fixtures and the router-render helper as patterns 22k, fourteen tests 28k, build, lint and list output 10k, churn 5k.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/modules/ModulesJourneys.test.tsx)`; the list shows 14 tests. It runs none.

- It runs beside backend tasks and T1, never beside FE1 or FE2 (D10): `tsc -b` compiles the whole tree.
- It imports no file FE1 or FE2 creates; it drives the screens through the router and the contract's fixtures.
- **Not in Q2:** component tests (FE1, FE2), package tests (Q3), the server.
- **As built (2026-12-22):** `frontend/src/features/modules/ModulesJourneys.test.tsx`, 14 tests titled `J1 TP-001 …` to `AC17 TP-014 …`. One stateful fetch double serves every screen through `AppRouter` and refuses reads of an off module. Gate: `npm ci`, `tsc -b` exit 0, `npm run lint` exit 0, `vitest list` shows 14. None was run.
  - Built but unverified: every test; that the double covers each screen's reads (an `unmocked read:` failure is a missing arm, a wiring repair); and the wording matched by pattern (failed save, "nothing deleted").
  - Differs from the block: AC17 uses `createAppQueryClient` under `NotificationsProvider`, because re-reading permissions lives in the app's client and `createTestQueryClient` has no such handler. The company's name is not asserted (D13).


### Q3 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/modules.acceptance.test.ts` (2 tests) and `packages/mcp/src/modules.acceptance.test.ts` (3 tests), each citing `AC14` or `AC15` and its `TP-` id, through the contract's fetch doubles. They build and list, 5 of them; none is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~70k — CLAUDE.md 12k, spec and TD1's rows 8k, an existing CLI and MCP test and the client fixtures as patterns 18k, five tests 14k, build and list output 10k, churn 8k.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/modules.acceptance.test.ts && npx vitest list --root mcp src/modules.acceptance.test.ts)`; the lists show 2 and 3 tests. It runs none.

- It never runs beside T1 (D10) and builds in the root script's order, never `--workspaces`; it imports no file T1 creates.
- **Not in Q3:** the web (Q2), the server, T1's own unit tests.
- **As built (2026-12-22):** `packages/cli/src/modules.acceptance.test.ts` (TP-026, TP-027) and `packages/mcp/src/modules.acceptance.test.ts` (TP-028–TP-030). TP-026 loops TC-MOD-041's five commands (`time list`, `staffing directory`, `client list`, `billing summary`, `rate-card list`) and expects stderr to be the sentence alone, exit `4`; TP-028 loops TC-MOD-043's five switch rows with a credential holding every gate key; TP-029 calls the four read tools with no arguments. `npm ci`, `npm run build` and `npm run lint --workspaces` exit 0; `npx vitest list` shows 2 (`--root cli`) and 3 (`--root mcp`). Built and unverified: none has been run. TP-027 and TP-030 guard behaviour that exists today.

### T1 — the command line and the MCP tools

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** AC14 and AC15: the CLI prints the switched-off sentence; the MCP server lists no tool of an off module and answers a call to one with the sentence. Q3's 5 acceptance tests pass.
**Depends on:** Q3 (the tests it turns green), C1 (the types, the fixtures).
**Budget:** ~105k — CLAUDE.md 15k, spec and plan 10k, client refusal and MCP server files 35k, Q3's tests 6k, T1's own unit tests 15k, writes 14k, build and test output 10k.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run -w @tcms/client && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/modules.acceptance.test.ts && npx vitest run --root mcp)`.

- The surface spec records the module tag per tool.
- **Not in T1:** a command or tool that changes a switch; the acceptance tests (Q3, read-only).
- **As built (2026-12-22):** `describeRefusal` prints `detail` for `type: module-off` (`packages/client/src/core/refusal.ts`). `ToolDefinition.module`, `offModule`, `switchedOffMessage` and `isListed(tool, held, modules?)` in `packages/mcp/src/tool.ts`; `Reach.modules` in `session.ts`; 13 tools tagged. Beyond the prompt: a call by name to an off module's tool is answered without a request, whether or not the credential holds its key; the instructions do not list those tools as missing permissions; `tcms_whoami`'s `changed` counts a moved switch; an instance answering no `modules` hides nothing. Surface spec §3.15. `tools.generated.json` regenerated with no change; `gateway/src/test/stubTcms.ts` answers all four on. No acceptance test needed a wiring repair. Gate exit 0: client 233, cli 155 (2 files: the gate's `src/reads.test.ts` does not exist in `cli`), mcp 360; Q3's 5 pass; gateway build, lint and 164 tests (2 skipped) pass. Built and unverified: neither surface has been run against the real server (G1, D11).

### FE1 — the Modules page, navigation and routes

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** S1 and S2 of the spec; off modules leave navigation, menus, places and **Your access**; a convention test fails on an untagged module route or entry; Q2's J1–J3, AC1, AC3, AC4, AC12 and AC17 tests pass.
**Depends on:** Q2 (the tests it turns green), C1 (the types, the fixtures).
**Budget:** ~135k — CLAUDE.md 15k, spec and plan 18k, navigation, router, palette and access files 45k, admin page precedents 12k, Q2's tests 5k, writes 28k, build and test output 12k.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/app src/auth src/features/admin src/features/account src/lib && npx vitest run src/features/modules/ModulesJourneys.test.tsx -t '\b(J1|J2|J3|AC1|AC3|AC4|AC12|AC17)\b')`.

- `auth/useModules.ts`; `NavItem.module`; one route wrapper; `module-off` in `describeError` and `queryClient`.
- **Not in FE1:** panels inside other screens (FE2); the journey tests (Q2, read-only).
- **As built (2026-12-22):** built. `auth/useModules.ts` (`known`, `isOn(module)`; a failed read counts as on). `NavItem.module`, filtered by `useOffered` in `app/shellNav.ts`, which the launcher, project tabs, palette and **Your access** (its key list too) go through; `visibleEntries` now requires `offered` and filters folder items. `ModuleRoute` in `app/router.tsx`, `features/modules/ModuleOffPage.tsx`, `features/admin/ModulesPage.tsx`, `useSetCompanyModules`, `isModuleOff` in `lib/describeError.ts`, `moduleLabels`, a **Modules** entry under Administration. Tests: `app/moduleTagging.test.ts`, `auth/useModules.test.tsx`, `features/admin/ModulesPage.test.tsx`, two cases in `app/queryClient.test.ts`. No Q2 test needed a repair.
  - Gate: `npm ci`, `npm run build`, `npm run lint` clean; `vitest run src/app src/auth src/features/admin src/features/account src/lib` 66 files, 833 tests; Q2's J1–J3, AC1, AC3, AC4, AC12, AC17: 8 passed. One unfiltered `vitest run` beyond the gate: 3888 passed, 6 failed, all six FE2's (AC7–AC11, AC13).
  - Built but unverified: nothing driven against the server or in a browser; focus after **Switch off** (the switch is disabled while saving, so focus is not put back on it; Cancel does, tested); no coverage measured.

### FE2 — the panels and fields inside other screens

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** every panel, column and field of the spec's table is gated, with an RTL test each, and the sweep is recorded; Q2's AC7–AC11 and AC13 tests pass.
**Depends on:** Q2 (the tests it turns green), FE1 (`useModules`).
**Budget:** ~140k — CLAUDE.md 15k, spec and plan 15k, the dozen screens of §3 60k, their tests 22k, Q2's tests 5k, writes 15k, build and test output 8k. Split if over: Time first, the other three second.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/app src/auth src/lib src/features/admin src/features/account src/features/board src/features/tracker src/features/analytics src/features/settings src/features/projects src/features/clients src/features/staffing src/features/time && npx vitest run src/features/modules/ModulesJourneys.test.tsx)`.

- A gated read is not made when its module is off.
- **Not in FE2:** navigation and routes (FE1).
- **As built (2026-12-22):** built, one Q2 test red: AC7 (D17). Gated with `useModules()`: My work's **This period** panel, its capacity figure and meter (`features/board/MyWorkPage.tsx`) and the **Timesheet approvals** link (`AwaitingYou.tsx`); the timesheet's capacity tile; the issue's Time panel, epic table and **Logged** row; the work table's Logged column, picker entry, footer total and tracking footnote; **Estimate accuracy**; Settings → General Time panel, Client panel, Budget row and budget note; the overview's client and budget meter; the projects list's client filter and card client (a `?client=` in the address is ignored with Clients off); New project's **Client** field (sends `null`); the client page's billing panel, tiles and rate card; **Utilisation** on Capacity. `useMyCapacity` gained `enabled`; no gated read is made. `WorkTable.Row.Logged` is now on the dash cell too. RTL: `frontend/src/app/moduleSurfaces.test.tsx`, each surface on and off (51 tests). `MyWorkPage.test.tsx` and `TimesheetPage.test.tsx` gained a `/me/permissions` arm; two cases of `WorkTablePage.test.tsx` expect the dash cell. No Q2 test was repaired.
  - Sweep (`grep -rnE` of FE2's pattern plus `useProjectBudgetBurn|useProjectClientOptions|useProjectStaffing|useEpicTimeRollup|/time/rollup`, `*.tsx`, outside `features/{time,staffing,billing,clients}`): `EstimateAccuracyPanel` (mounted only with Time on), `MyWorkPage`, `ProjectCreateDialog`, `ProjectOverviewPage`, `ProjectsPage`, `GeneralSettingsPage`, `IssueDetailPage`, `TimePanels` (`enabled` from `IssueDetailPage`, returns nothing when off), `WorkTablePage`: all gated. `EpicPanels` and `StoryPanels`: comments only. Left as it is: the estimate help on New issue ("the same unit the budget and any invoice use"), part of an estimate field, which stays.
  - Gate: `npm ci`, `npm run build`, `npm run lint` clean; the directory run 126 files, 1711 tests passed; `ModulesJourneys.test.tsx` 13 passed, 1 failed (AC7). Unfiltered `vitest run`: 3944 passed, 1 failed (AC7). A throwaway copy of AC7 that leaves out the palette's search row passed (deleted afterwards).
  - Built but unverified: nothing driven against the server or in a browser; the layout with a module off (grid columns) is asserted by no test; no coverage measured.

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
