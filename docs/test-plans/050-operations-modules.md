# Test Plan — Operations modules a company can switch off (050)

**Covers:** `docs/specs/2026-12-20-operations-modules-design.md` AC1–AC18 and journeys J1–J3
**Plan version:** 1 · 2026-12-22 (task TD1 of `docs/plans/050-operations-modules-switch.md`)

## 1. Overview & references

A company administrator switches Time, Staffing, Clients and Billing on or off. With one off, its API routes
answer `403` `module-off`, no screen, MCP list or CLI command shows it, and nothing is deleted. The headline
risk is a surface that still shows or serves a module that is off: 56 operations in four assemblies, about a
dozen screens with module panels, 13 MCP tools and five CLI command families. The second is a switch that
changes or loses data, or reaches another company.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC18, J1–J3, S1–S2, "Where each module shows itself", error table, API surface, defaults taken | the spec above | documented |
| D2–D5, D9–D11, the task split and gates | plan 050 | documented |
| Harness, seams, existing coverage, routes and tool names | code at `7f3ad2c1`, cited in §7 | #observed |
| Readings where the spec is silent | §12 | #assumption |

No `docs/business-model/` cross-section was cut: the spec's table is the list of connections.
No scenario is carried out by hand: every row is a test, and what no row can prove is listed in §12.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/050-operations-modules-switch-3616ae`, planned against `7f3ad2c1` (plan 039 merged during TD1); G1 records the commit it ran | detected: `git log` |
| Contract | `docs/specs/openapi.yaml` as C1 leaves it | detected path; content `[TBD — C1]` |
| Database schema | `V35__company_modules.sql`, number provisional (D7); highest at `7f3ad2c1` `V24__assist.sql` | detected: `backend/db/migrations/` |
| Spec | 2026-12-20, sha256 `9d5597057a54` | detected |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Database | `postgres:17` through Testcontainers | detected: `Harness/PostgresFixture.cs`; RLS and the `CHECK` have no in-memory substitute |
| Component and journey tests | jsdom `^28.1.0` | detected: `frontend/package.json` |
| Package tests | Node v22.23.4 | detected: `node -v` |
| Browsers | none: the repository has no browser suite (D4); supported matrix `[TBD — product owner]` (OQ7) | #assumption |

**Tested with** — .NET SDK 10.0.405 (`backend/global.json`) · NUnit 4.6.1, RestSharp 114.1.0,
Testcontainers.PostgreSql 4.17.0, Mvc.Testing 10.0.16, TimeProvider.Testing 11.1.0
(`backend/Directory.Packages.props`) · Vitest `^4.1.11`, `@testing-library/react` `^16.3.2`
(`frontend/package.json`, `packages/*/package.json`). All detected.

## 3. Scope

| # | Item | Where | Why |
|---|---|---|---|
| S1–S18 | AC1–AC18, one item each | **in** | §10a |
| S19 | J1, J2, J3 | **in** | RTL journeys (TP-001–003) |
| S20 | "Where each module shows itself": 4 modules × web, CLI, MCP, API; what stays visible | **in** | §10b |
| S21 | "Nobody": company administrator, instance administrator, API token | **in** | §10c |
| S22 | Error table rows | **in** | §10a, §10d |
| S23 | Computed checks: every module route has the filter; every module entry and place names its module | **in** | TP-057, TP-058 |
| S24 | `V35` on new and upgraded companies, demo seeder, provisioning | **in** | TP-016, TP-025, TP-061–063 |
| S25 | The gateway's generated tool list | **in** | TP-074 |
| S26 | A CLI verb or provisioning flag that changes a switch; permissions, roles, role reference, audit trail's past entries, in-app guide, company export | out | spec `## Defaults taken`, "Unchanged and never hidden"; no behaviour changes |
| S27 | The contract file's shape | out | existing `Tcms.ContractTests`, `contractPairing`, `shapesContract` (C1's and G1's gates) |
| S28 | Two administrators saving at once | deferred | "later save wins, both audited" needs no code of its own; TP-018 proves each save is audited. Revisit if the write gains a version |
| S29 | A browser end-to-end run; J1–J3 against the real server | deferred | D4, D9: no harness. Recorded in Status as built but unverified |
| S30 | Performance, the responsiveness budget's timings | deferred | four booleans read by primary key; the budget's no-layout-shift line is TP-065 |
| S31 | A `qa-security` pass | deferred | no task in the plan runs one; isolation and authorisation are TP-015, TP-019, TP-023 |

## 4. Risks driving the plan

| # | Risk | L | I | Tilt | Rows |
|---|---|---|---|---|---|
| R1 | A route of one of the four modules answers while off, today or when added later | M | **H** | literal row per operation, plus a computed check | TP-019, TP-046, TP-057 |
| R2 | A screen, palette place, panel or tool still shows a module that is off | **H** | M | one test per surface and per panel, on and off | TP-007–012, TP-031–045, TP-068–070 |
| R3 | Switching changes or loses records, settings or a project's client | L | **H** | before and after comparison | TP-013, TP-022 |
| R4 | One company's switch changes another's | L | **H** | two companies | TP-023 |
| R5 | The upgrade switches a module off for an existing company | L | **H** | migrate from the previous version | TP-016, TP-061 |
| R6 | A refusal where there should be none: module on, no company open, unauthenticated, another module | M | **H** | filter branches, negative rows | TP-047–050, TP-059 |
| R7 | A module page or panel flashes, or says "switched off", before the switches are known | M | M | component | TP-064, TP-065 |
| R8 | The client tasks bind to the contract only (D11) and drift from the server | M | M | contract-checked doubles; G1's whole set | TP-026–030 |

## 5. Test approach

| Level | What it proves | Executor · task | Rows |
|---|---|---|---|
| API acceptance, real Postgres | the switch endpoint, refusals, audit, defaults, boundaries | `qa-api-dotnet` · Q1 | TP-015–025 |
| Web journey (RTL, fetch doubles) | J1–J3 and the criteria as screens show them | `fe-react` · Q2 | TP-001–014 |
| Package | CLI and MCP through their entry points | `tooling-engineer` · Q3 | TP-026–030 |
| Unit and component | branches of filter, rule, read, hooks, panels, refusal copy, tool listing | `be-dotnet` B1, B2 · `fe-react` FE1, FE2 · `tooling-engineer` T1 | TP-057–075 |

Skipped: exploratory (no running build in any task, D9), performance and security (S30, S31).
Techniques: journeys (J1–J3); decision table (four switches × Billing rule: 16 combinations, 10 stored,
6 refused); state (on → off → on; unknown → known); actor × surface; BVA and EP have no field to act on.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| Q1 API acceptance | NUnit + Testcontainers, `Harness/` | `backend/tests/Tcms.Acceptance.050Q1/` (temporary; G1 folds into `Tcms.IntegrationTests/Acceptance/Modules/`) | **proposed** by D9; harness detected |
| B1, B2 integration | NUnit | `backend/tests/Tcms.IntegrationTests/Modules/` | runner detected; folder new |
| B2 unit | NUnit | `backend/tests/Tcms.Identity.UnitTests/` | detected |
| Q2 journeys | Vitest + RTL | `frontend/src/features/modules/ModulesJourneys.test.tsx` | runner detected; file new |
| FE1, FE2 component | Vitest + RTL | beside the files they cover | detected |
| Q3, T1 | Vitest | `packages/{cli,mcp,client}/src/` | detected |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Host, clock, sessions | `Harness/TcmsAppFactory.cs:21` (`FakeTimeProvider` `:26`, `SessionFor` `:87`) | reuse |
| Typed clients | `Harness/Clients/{Timesheet,TimeRollup,Staffing,Allocation,Crm,Billing,Project,AuditEvent,ApiToken,Me}Client.cs` | reuse; a `PUT /company/modules` client is new, inside the Q project |
| Arranging module data | `Harness/Seed.{Time,Staffing,Crm,Billing}.cs`; `Time/`, `Staffing/`, `Crm/`, `Billing/` test classes as patterns | reuse |
| Instance administrator | `Harness/Seed.Identity.cs:177` (`InstanceAdminAsync`) | reuse |
| Operator verbs | `Harness/OperatorVerbFlow.cs` (provision, instance admin); `Operator/SeedDemoDataTests.cs` pattern | reuse |
| Upgrade path | `Harness/ScratchDatabase.cs:20`, `:34` (`MigrateTo`, `MigrateToLatest`) | reuse; find the version by the name `V*__company_modules.sql` |
| "Nothing written" | `Harness/DemoSeedProbe.cs:167` (`RowCountsAsync`, every table with `company_id`) | reuse |
| Acceptance layout | `Acceptance/Stacks/` (world per test) | pattern |
| Web | `frontend/src/test/{fixtures,permissions,contractDoubles,queryClient}.ts`, `TestProviders.tsx` | reuse; fixtures gain `modules` in C1 |
| Tagged navigation | `frontend/src/app/nav.ts`, `places.ts` (`needsAi`, plan 039): the same shape FE1's `module` tag needs | pattern |
| Packages | `packages/cli/src/test/harness.ts`, `packages/mcp/src/test/harness.ts`, `packages/client/src/test/fixtures.ts` | reuse |

**Already covered.** Nothing covers a switch: `module-off|ModuleOff|CompanyModule|useModules` has no hit in
`backend/tests`, `frontend/src` or `packages/*/src`. Partial only: the Time, Staffing, Crm and Billing
suites prove behaviour with the module on (they run in G1 and are the regression floor);
`Tcms.Identity.UnitTests/PermissionEndpointFilterTests.cs` is the filter pattern, not the module filter;
`Time/TrackTimeSettingTests.cs:34` covers the Track time default, not its survival over a switch.

## 8. Environments & test data

| Environment | Purpose | External deps |
|---|---|---|
| Development Mac, Docker running | every task gate and G1 | Postgres in Testcontainers; no other dependency |
| `tests.yml`, Linux | nightly whole suite after merge | same |

Data: a company per test through `Harness/Seed`; two companies for TP-023; web and package tests use
contract-checked fetch doubles with one switch overridden. Switches are set through `PUT /company/modules`,
never SQL, except to arrange a company that has switched nothing.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Test plan | `qa-test-planner` (TD1) | this file |
| Cases | `qa-test-case-designer` (TD2) | `docs/test-cases/050-operations-modules.md` |
| API acceptance tests | `qa-api-dotnet` (Q1) | §6 |
| Journey and package tests | `fe-react` (Q2), `tooling-engineer` (Q3) | §6 |
| Coverage report | `be-dotnet` (G1) | `backend/TestResults/coverage/` |

## 10. Scenarios

Coverage: **new** = the seam is built by this plan; **extend** = the seam exists, the scenario does not.
Each Q test method is one row, so Q1 holds 11 methods, Q2 14 and Q3 5. A test's title or categories carry
its `AC<k>` (or `J<n>`) and `TP-` id.

### 10a. Journeys and criteria (bound to Q1, Q2, Q3)

| ID | Scenario | Layer | Level | Technique | Pri | Coverage | Executor · task | Traces |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: the administrator switches Time off through the confirmation; the user menu drops Timesheets; a refused save shows what the server holds and says it did not save | journey | web | use case | P1 | new | `fe-react` · Q2 | J1, AC3, AC17 |
| TP-002 | J2: switches it back on with one press, nothing asked; the entries return | journey | web | use case | P1 | new | `fe-react` · Q2 | J2, AC3, AC13 |
| TP-003 | J3: an old module address shows "<Module> is switched off", with Manage modules for a holder of `company:settings`, else "Ask a company administrator." | journey | web | use case + actor | P1 | new | `fe-react` · Q2 | J3, AC7–AC10 |
| TP-004 | AC1 screen: Modules under Administration with four switches showing what is on; without company settings no entry | rule | web | actor table | P2 | new | `fe-react` · Q2 | AC1 |
| TP-005 | AC3: off asks, names company and module, says nothing is deleted (and Billing goes too); cancel changes nothing; on does not ask | rule | web | state | P2 | new | `fe-react` · Q2 | AC3 |
| TP-006 | AC4 screen: Billing disabled with its reason while Time or Clients is off; switching Time or Clients off says Billing goes too and sends it off | rule | web | decision table | P1 | new | `fe-react` · Q2 | AC4 |
| TP-007 | AC7: Time off, no Time entry, panel or field; `/timesheets` says switched off; estimates stay | rule | web | state | P1 | new | `fe-react` · Q2 | AC7 |
| TP-008 | AC8: Staffing off, no Capacity, Directory or Team; addresses say switched off; no capacity figure on My work or the timesheet | rule | web | state | P1 | new | `fe-react` · Q2 | AC8 |
| TP-009 | AC9 screen: Clients off, no entry, page, filter, name or field on a project screen, New project included | rule | web | state | P1 | new | `fe-react` · Q2 | AC9 |
| TP-010 | AC10: Billing off, no entry or page, no billing or rate card panel on a client, no budget on overview or settings | rule | web | state | P1 | new | `fe-react` · Q2 | AC10 |
| TP-011 | AC11 screen: Time off, Staffing on, capacity screens show no approved hours and no utilisation | rule | web | state | P2 | new | `fe-react` · Q2 | AC11 |
| TP-012 | AC12: Your access lists no hidden entry of an off module | rule | web | actor table | P2 | new | `fe-react` · Q2 | AC12 |
| TP-013 | AC13 screen: on again, the entries, panels, Track time and client are as before | state | web | state round trip | P2 | new | `fe-react` · Q2 | AC13 |
| TP-014 | AC17 screen: the administrator's screens change at once; an open screen whose call is refused `module-off` shows the server's sentence and re-reads permissions | temporal | web | state | P1 | new | `fe-react` · Q2 | AC17 |
| TP-015 | AC1 API: without `company:settings` the change is refused `403` naming the permission and nothing changes; a holder's change is stored and returned | rule | API | actor table | P1 | new | `qa-api-dotnet` · Q1 | AC1 |
| TP-016 | AC2: a provisioned company reads all four off; a company inserted before the migration reads all four on | data | API + schema | partition | P1 | extend | `qa-api-dotnet` · Q1 | AC2 |
| TP-017 | AC4 API: each of the 6 refused combinations answers `400` on field `billing`, "Billing needs Time and Clients switched on.", and nothing changes; all on is stored | rule | API | decision table | P1 | new | `qa-api-dotnet` · Q1 | AC4 |
| TP-018 | AC5: each change writes one `company.modules_changed` event with who, when, before and after; a body equal to what is stored writes none | data | API | state | P1 | extend | `qa-api-dotnet` · Q1 | AC5 |
| TP-019 | AC6, data-driven: a literal row per operation of the four tags (56), each as company administrator, instance administrator (that company open) and API token: `403`, `module-off`, title Switched off, the spec's sentence naming the module, no `permission` or `scope`, no row written | rule | API | actor × operation | P1 | new | `qa-api-dotnet` · Q1 | AC6, R1 |
| TP-020 | AC9 API: Clients off, every project read has `client: null`; `POST /projects` with a `clientId` answers `403` `module-off` and creates nothing; without one it succeeds | rule | API | partition | P1 | extend | `qa-api-dotnet` · Q1 | AC9 |
| TP-021 | AC11 API: Time off, Staffing on, `people`, `people/{userId}` and `capacity` serve `approvedHours` and `utilisationPercent` null | rule | API | state | P2 | extend | `qa-api-dotnet` · Q1 | AC11 |
| TP-022 | AC13 API: record, switch off, switch on, compare: module records, each project's Track time and client unchanged | state | API | state round trip | P1 | extend | `qa-api-dotnet` · Q1 | AC13 |
| TP-023 | AC16: company A's switches change neither company B's switches nor its answers | data | API | two tenants | P1 | extend | `qa-api-dotnet` · Q1 | AC16 |
| TP-024 | AC17 API: the next permissions read of another member carries the new switches, with and without `projectId`; a call with a session opened before the change is refused | temporal | API | state | P2 | new | `qa-api-dotnet` · Q1 | AC17 |
| TP-025 | AC18: after `seed-demo-data` both demo companies read all four on and each module's list holds data | data | API | state | P2 | extend | `qa-api-dotnet` · Q1 | AC18 |
| TP-026 | CLI, module off: a command prints "<Module> is switched off for this company. A company administrator can switch it on under Administration → Modules." and exits as a refusal | interaction | package | partition | P1 | extend | `tooling-engineer` · Q3 | AC14 |
| TP-027 | CLI, a command of a module that is on behaves as before | interaction | package | partition | P2 | extend | `tooling-engineer` · Q3 | AC14 |
| TP-028 | MCP list leaves out every tool of an off module | interaction | package | partition | P1 | extend | `tooling-engineer` · Q3 | AC15 |
| TP-029 | MCP call by name of an off tool: `isError`, code `forbidden`, the sentence, not "No tool named" | interaction | package | partition | P1 | extend | `tooling-engineer` · Q3 | AC15 |
| TP-030 | MCP: a tool of a module that is on is still listed | interaction | package | partition | P2 | extend | `tooling-engineer` · Q3 | AC15 |

### 10b. Where each module shows itself (one row per module per surface)

Every web item is asserted drawn with the module on and absent with it off. All **P1**, layer *interaction*.

| ID | Module · surface | Items | Level | Coverage | Executor · task | Traces |
|---|---|---|---|---|---|---|
| TP-031 | Time · web | user menu and palette Timesheets, Timesheet approvals; `/timesheets`, `/timesheets/approvals`; My work This period and approvals link; issue Time panel; epic Estimate vs actual; work table Logged column and total; Analytics Estimate accuracy; Settings General Track time | component | extend | `fe-react` · FE1 (entries, routes), FE2 (panels) | AC7 |
| TP-032 | Time · CLI | `tcms time …` prints the Time sentence | unit | extend | `tooling-engineer` · T1 | AC14 |
| TP-033 | Time · MCP | `tcms_read_timesheet`, `tcms_write_timesheet`, `tcms_approve_timesheet`, `tcms_read_time_rollup` | unit | extend | `tooling-engineer` · T1 | AC15 |
| TP-034 | Time · API | 12 operations (TP-019 rows); Staffing's two fields null (TP-021) | API | new | `qa-api-dotnet` · Q1 | AC6, AC11 |
| TP-035 | Staffing · web | Capacity, Directory, Team; `/staffing`, `/directory`, `/directory/:userId`, `/projects/:projectId/staffing`; capacity figure and meter on My work and the timesheet | component | extend | `fe-react` · FE1, FE2 | AC8 |
| TP-036 | Staffing · CLI | `tcms staffing …` | unit | extend | `tooling-engineer` · T1 | AC14 |
| TP-037 | Staffing · MCP | `tcms_read_staffing`, `tcms_write_allocation`, `tcms_write_absence` | unit | extend | `tooling-engineer` · T1 | AC15 |
| TP-038 | Staffing · API | 15 operations (TP-019 rows) | API | new | `qa-api-dotnet` · Q1 | AC6 |
| TP-039 | Clients · web | launcher Clients; `/clients`, `/clients/:clientId`; client filter and client on a project card; New project Client field; overview client; Settings General Client | component | extend | `fe-react` · FE1, FE2 | AC9 |
| TP-040 | Clients · CLI | `tcms client …` | unit | extend | `tooling-engineer` · T1 | AC14 |
| TP-041 | Clients · MCP | `tcms_read_client`, `tcms_write_client` | unit | extend | `tooling-engineer` · T1 | AC15 |
| TP-042 | Clients · API | the `clients` operations Tcms.Crm serves, `PUT /projects/{projectId}/client` and `client-options` included; `client: null`; `POST /projects` refusal | API | new | `qa-api-dotnet` · Q1 | AC6, AC9 |
| TP-043 | Billing · web | launcher Billing; `/billing`, `/billing/invoices/:invoiceId`; client billing and rate-card panels; overview budget meter; Settings General Budget row and note | component | extend | `fe-react` · FE1, FE2 | AC10 |
| TP-044 | Billing · CLI | `tcms billing …`, `tcms rate-card …` | unit | extend | `tooling-engineer` · T1 | AC14 |
| TP-045 | Billing · MCP | `tcms_read_billing`, `tcms_write_billing`, `tcms_read_rate_card`, `tcms_write_rate_card` | unit | extend | `tooling-engineer` · T1 | AC15 |
| TP-046 | Billing · API | the operations Tcms.Billing serves, `GET /clients/{clientId}/billing` included (OQ1) | API | new | `qa-api-dotnet` · Q1 | AC6 |

**What stays visible when a module is off** (negative rows; layer *interaction*, **P2**):

| ID | Off | Still there | Level | Coverage | Executor · task | Traces |
|---|---|---|---|---|---|---|
| TP-047 | Time | estimates in hours on issues, completion and readiness; a project's stored `trackTime` in its settings reads and writes; Staffing and Clients screens; with Staffing on, capacity without the two figures | component | extend | `fe-react` · FE2 | AC7, AC11 |
| TP-048 | Staffing | org chart, Teams & roles, people settings; My work This period with **Logged** alone and no gap; the Time panel on an issue and the project tabs other than Team | component | extend | `fe-react` · FE2 | AC8 |
| TP-049 | Clients | projects list and cards without a client and with no empty placeholder; New project creates without one; Time and Staffing screens | component | extend | `fe-react` · FE2 | AC9 |
| TP-050 | Billing | Clients pages and contacts, Time entries, the General settings Time panel with Track time | component | extend | `fe-react` · FE2 | AC10 |

The past audit entries, the in-app guide, the role reference and the company export also stay (S26, no
behaviour changes).

### 10c. "Nobody sees it"

| ID | Who | Scenario | Layer | Level | Pri | Coverage | Executor · task | Traces |
|---|---|---|---|---|---|---|---|---|
| TP-051 | company administrator, web | holding every company key, sees no entry, place or route of an off module (Manage modules only on S2) | rule | component | P1 | extend | `fe-react` · FE1 | AC7–AC10 |
| TP-052 | instance administrator, web | the same with every permission in the catalogue held | rule | component | P1 | extend | `fe-react` · FE1 | AC7–AC10 |
| TP-053 | company administrator, API | refused (a TP-019 actor) | rule | API | P1 | new | `qa-api-dotnet` · Q1 | AC6 |
| TP-054 | instance administrator, API | refused (a TP-019 actor) | rule | API | P1 | new | `qa-api-dotnet` · Q1 | AC6 |
| TP-055 | API token, API | refused (a TP-019 actor) | rule | API | P1 | new | `qa-api-dotnet` · Q1 | AC6 |
| TP-056 | API token, MCP and CLI | a token holding every module permission still gets no tool listed and the sentence | rule | unit | P2 | extend | `tooling-engineer` · T1 | AC14, AC15 |

### 10d. Implementation tasks' own tests

| ID | Scenario | Layer | Level | Pri | Coverage | Executor · task | Traces |
|---|---|---|---|---|---|---|---|
| TP-057 | Computed: every endpoint of the four assemblies in the host's `EndpointDataSource` carries the metadata of its module; no assembly's set is empty | rule | integration | P1 | new | `be-dotnet` · B2 | AC6, D5 |
| TP-058 | Computed: every navigation entry, palette place and route whose path is a module's names that module; `routeMeta` stays paired | rule | unit | P1 | extend | `fe-react` · FE1 | spec `## Testing` |
| TP-059 | Filter: on passes; off refuses before the permission filter; no company open passes to today's answer; unauthenticated stays `401` | rule | unit | P1 | extend | `be-dotnet` · B2 | AC6, D3 |
| TP-060 | Billing rule over all 16 combinations: 10 stored, 6 refused | rule | unit | P2 | new | `be-dotnet` · B2 | AC4 |
| TP-061 | `V35`: existing rows `true`, new rows `false`, `ck_company_billing_needs` refuses Billing without both | data | integration | P1 | extend | `be-dotnet` · B1 | AC2, AC4 |
| TP-062 | `/me/permissions` `modules`: the open company's, the same with and without `projectId`; all false with no company open | data | integration | P2 | extend | `be-dotnet` · B1 | AC16, AC17 |
| TP-063 | Seeder switches both demo companies on; provisioning leaves a company off | data | integration | P2 | extend | `be-dotnet` · B1 | AC2, AC18 |
| TP-064 | `useModules`: not known while loading; a failed read counts as on | state | component | P2 | new | `fe-react` · FE1 | spec error table |
| TP-065 | A module route shows loading, never its page or "switched off", until the switches are known; no module panel before then | temporal | component | P2 | new | `fe-react` · FE1 (routes), FE2 (panels) | AC17, rendering plan |
| TP-066 | `describeError` shows the server's detail for `module-off`; the query client invalidates permissions reads on seeing it | interaction | unit | P2 | extend | `fe-react` · FE1 | AC17 |
| TP-067 | Modules page: saving disables the switches; a failed save says so and shows the server's state | state | component | P2 | new | `fe-react` · FE1 | J1 |
| TP-068 | A gated read is not made when its module is off (no `/timesheets/periods/current`, which writes a row) | interaction | component | P1 | extend | `fe-react` · FE2 | AC7–AC10 |
| TP-069 | Sweep: every use of a module query or `trackTime` outside the module's pages is gated or explained, recorded under As built | interaction | static (review) | P2 | extend | `fe-react` · FE2 | AC7–AC10 |
| TP-070 | Work table Logged column is `modules.time && settings.trackTime` (four combinations) | rule | component | P2 | extend | `fe-react` · FE2 | AC7, AC13 |
| TP-071 | `describeRefusal`: `module-off` prints the detail ahead of the permission sentence; another `403` is unchanged | rule | unit | P1 | extend | `tooling-engineer` · T1 | AC14 |
| TP-072 | `isListed` with each module off; a tool with no module is unaffected; exactly the spec's 13 tools are tagged | rule | unit | P1 | extend | `tooling-engineer` · T1 | AC15 |
| TP-073 | `tcms_whoami` re-reads the switches; a call between connect and re-read is refused by the API and shows the sentence | temporal | unit | P2 | extend | `tooling-engineer` · T1 | AC15, AC17 |
| TP-074 | The gateway's generated tool list is regenerated and matches | interaction | unit | P3 | extend | `tooling-engineer` · T1 | spec `## Components` |
| TP-075 | Span `identity.company.set_modules` and counter `tcms.identity.module.refusals` (tag: module, no id), where a test asserts them; the rest is listed unverified | data | unit | P3 | new | `be-dotnet` · B2 | plan B2 |

**Traceability.** AC1: 004, 015 · AC2: 016, 061, 063 · AC3: 001, 002, 005 · AC4: 006, 017, 060, 061 ·
AC5: 018 · AC6: 019, 057, 059 · AC7: 007, 031 · AC8: 008, 035 · AC9: 009, 020, 039 · AC10: 010, 043 ·
AC11: 011, 021 · AC12: 012 · AC13: 002, 013, 022 · AC14: 026, 027, 071 · AC15: 028–030, 072 ·
AC16: 023 · AC17: 001, 014, 024 · AC18: 025 · J1–J3: 001–003.

## 11. Definition of Ready and Definition of Done

**Ready — testing may start when**

- [ ] The spec holds no `[TBD]` in AC1–AC18 (true on 2026-12-22).
- [ ] Plan 039 is built: `backend/db/migrations/V*__assist.sql` exists (true at `7f3ad2c1`).
- [ ] For Q1: B1 has landed (`V*__company_modules.sql`, `PUT /company/modules` answers, `tests/Tcms.IntegrationTests` builds).
- [ ] For Q2 and Q3: C1 has landed (`modules` in both fixture factories).
- [ ] Docker is running and the .NET 10 SDK, Node 22 are present.

**Done — testing is finished when** (G1 checks each line)

- [ ] 11 Q1 methods (folded), 14 Q2 tests and 5 Q3 tests pass, and no assertion, data or timeout of theirs was changed.
- [ ] TP-019 has a row for each of the 56 operations of the four tags in `openapi.yaml`.
- [ ] TP-057 and TP-058 pass.
- [ ] The whole set of the three stacks is green, the Time, Staffing, Crm and Billing suites included.
- [ ] Branch coverage of the plan's changed files is ≥ 80% in each stack.
- [ ] Every row of §10 names a test that exists, or (TP-069) a record under As built.
- [ ] `grep -rn "Acceptance.050Q" backend` finds nothing.
- [ ] `Status:` lists J1–J3 as never driven against the server and each unasserted telemetry signal.
- [ ] No test believed wrong is left without a dated `D<n>`; each §12 question is answered or accepted.

## 12. Assumptions & open questions

| # | Question | Planned on | Who |
|---|---|---|---|
| OQ1 | `GET /clients/{clientId}/billing` is tagged `clients` in the contract but served by `Tcms.Billing` (`ClientBillingEndpoints.cs:9`, `:17`). Which module does the refusal name, and is it refused with Billing off and Clients on? | Billing, both times: the filter is per assembly (D5). TP-019's row expects **Billing** with any switch combination that puts Billing off; with Clients off, Billing is off too | plan owner |
| OQ2 | An endpoint filter runs after binding, so a malformed body could answer `400` before `module-off` | TP-019 sends a well-formed minimal body and random ids | `be-dotnet` B2 |
| OQ3 | AC6 "an instance administrator": with no company open the filter passes through | the instance administrator has the company open | spec owner |
| OQ4 | A route that refuses an API token's credential kind before any filter would answer something else than `module-off` | every operation answers `module-off` to a token, as AC6 says; a different answer is a finding, not a test change | B2 |
| OQ5 | With Time off, may an API outside the four modules still serve logged or approved hours (web Analytics Estimate accuracy is web-only in the spec)? | yes: AC6 covers the modules' own endpoints and only Staffing is listed "Elsewhere in the API" | spec owner |
| OQ6 | The CLI sentence per module is the server's; only one module is driven end to end (Q3) | TP-019 asserts the sentence per module, TP-071 that the CLI prints it | — |
| OQ7 | Supported-browser matrix is stated nowhere | none tested | product owner |
| OQ8 | Nothing drives the web app or CLI against the real server (D11) | contract-checked doubles; recorded as unverified in `Status:` | accepted by D9 |
