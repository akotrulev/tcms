# 032 — .NET port: clients, staffing, time and billing — plan (2026-12-16)

**Goal:** Port the Java modules `crm`, `staffing`, `time` and `billing`
(`backend/src/main/java/com/tcms/{crm,staffing,time,billing}/`, 6,466 lines of code, and their tests, 3,331) to
`backend-dotnet/src/Tcms.Crm`, `Tcms.Staffing`, `Tcms.Time` and `Tcms.Billing`. When it lands, the .NET backend
answers for real for clients and their contacts, a project's client, timesheets, time entries and their approval,
the time rollups, people's profiles, skills, absences, capacity and allocations, rate cards, budgets and their
burn, expenses, invoices from draft to issue, and the billing summaries. Every one of the 56 operations these
modules own is ported, and with it **the last operation on the `501` stub table**: after this plan the stub count
is zero.

**Status:** B1, Q1, Q2 and B2 landed (2026-12-19): the four module projects, their 17 scaffolded tables,
`TcmsDecimal`, four unit test projects, 132 acceptance tests proven on Java, and the `crm` module: its 10 operations
are served, `IClientDirectory` is real, and 46 operations are left on the stub table. Next: B3, then every task one
after another. Unverified: the `crm.client.create` span has not been seen in a telemetry stack (G1). **Red on
purpose**, beyond the acceptance tests waiting for their `B` tasks:
`ModuleStructureTests.Should_ReportTheModule_When_ItHasNoDeclaration` names `Tcms.Billing` as a module nobody declared
(D11), so `dotnet test tests/Tcms.ArchitectureTests`, which CI runs on each push, reports 1 failure until the user or
G1 resolves it. The Java backend at `1564e33d` and its tests are the specification. No task here edits it.

**Mode:** EXISTING — the Java backend is the behaviour authority (025 §2).

**Gates run locally** (CLAUDE.md "Run the gates locally"). Docker must be running. The integration suite boots
Postgres 17 through Testcontainers, the `BothBackends` runs start the Java stack in compose, and G1 starts the
local telemetry stack (`deploy/local/`, 026 O1).

**Test design:** no `TD` tasks. This plan ports existing behaviour with no feature spec. The acceptance tests are
the Java suite's intent, ported test class by test class (025 D10) and proven against the Java backend first
(025 D17).

**Documentation task: none** — nothing a user or an operator can see changes. The .NET backend serves no
traffic until the cutover plan (033), which owns every documentation change.

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `30f7a13c`. Sizes are lines of code from `backend-dotnet/port/java-inventory.tsv`
(comments, blanks and imports stripped). Operations are from `backend-dotnet/port/endpoint-map.tsv`, queries from
`backend-dotnet/port/queries.tsv`, tables from the modules' `@Table` names.

| Need | Today | Gap |
|---|---|---|
| The four modules' 17 tables mapped in house style | `client`, `client_contact` (`V11__crm_clients.sql`); `timesheet_period`, `time_entry`, `issue_time_rollup` (`V9__time.sql`); `person_profile`, `skill`, `person_skill`, `allocation`, `absence` (`V10__staffing.sql`); `rate_card`, `rate_card_entry`, `budget`, `expense`, `invoice`, `invoice_line`, `invoice_line_entry` (`V12__billing.sql`), all in `backend-dotnet/db/migrations/`; none scaffolded. Every table with a `lock_version` has a Java `@Version` (`Client`, `ClientContact`, `TimesheetPeriod`, `TimeEntry`, `PersonProfile`, `Allocation`, `Absence`, `RateCard`, `Budget`, `Invoice`); `invoice_line` has neither on purpose (`InvoiceLine.java:18`), so the template's token rule fits without an exception | B1 |
| `Tcms.Crm`, `Tcms.Time`, `Tcms.Staffing`, `Tcms.Billing` as module projects | No projects. Each may reference only the foundation (`Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`, `Tcms.Identity`, `Tcms.Project`; 025 D8, 026 D6). The Java imports agree: the four modules import only `api`, `tenancy`, `project` and (billing) `identity` | B1 |
| One way to round money and hours that matches `BigDecimal` `HALF_UP` | .NET `Math.Round`/`decimal.Round` default to `ToEven`; the contract types every amount and hour as `number`/`double` (`Tcms.Http/Contract/ContractModels.g.cs`: `Hours`, `HourlyRate`, `Amount`, `WeeklyHours`, `DayFraction` are `double`) | B1 (D2) |
| Clients, contacts, a project's client, the client picker | `crm/ClientService` (285), `ClientController`, `ProjectClientController`, `Client`, `ClientContact` | Q1, B2 |
| `IClientDirectory` answered for real | `crm/CrmClientDirectory` implements `project/ClientDirectory`; on .NET 026 B7 registered `PendingClientDirectory` (`NotImplementedException("032")`), and the tests that need a client are `Awaits-032` | Q1, B2 |
| Timesheets, entries, submission and approval, the rollups | `time/TimeEntryService` (274), `TimesheetService` (231), `RollupService` (153, maintains `issue_time_rollup` in the writer's transaction), `IssueFacts` (4 native queries over `tracker`'s `issue_fact`), `Periods`, three controllers | Q1, B3 |
| Profiles, skills, absences, capacity, allocations | `staffing/ProfileService` (242), `StaffingService` (207), `AllocationService` (202), `Capacity` (91), `CapacityReader`, `TimeFacts` (1 native query over `time`'s tables), two controllers | Q1, B4 |
| Rate cards, pricing, budgets and burn, expenses | `billing/RateCardService` (223), `PricingService`, `BudgetService` (285), `ExpenseService`, `ApprovedTimeFacts` (4 native queries over `time`'s tables), `IssueSubjectFacts` (1 over `issue_fact`), `PersonRoles`, `EntryLabels`, three controllers | Q2, B5 |
| Invoices (draft, issue, discard), the client and company billing summaries | `billing/InvoiceService` (520), `InvoiceNumbers`, `ClientBillingService`, `BillingSummaryService`, `Invoice`, `InvoiceLine`, `InvoiceLineEntry`, three controllers | Q2, B6 |
| The three source-text boundary rules | `architecture/BillingReadsAndNeverWritesTest`, `StaffingReadsNoTimeEntryTest`, `TimeWritesNoIssueFactTest` (026 §3 gives them to this plan); `ledger.tsv` rows `pending` | B3, B4, B5 (D6) |
| Every Java type of the four modules accounted for | `ledger.tsv`: `crm` 26 rows (26 `pending`), `staffing` 58 (50 `pending`, 8 `generated`), `time` 45 (43 `pending`, 2 `generated`), `billing` 84 (81 `pending`, 3 `generated`); the three `architecture` rows `pending` | every task; G1 `--strict` |
| The `501` stub table empty | `ContractRouteTableTests` reports 031's G1 count; the 56 operations of §3 are the last ones on it | B2–B6; G1 |

## 2. Where this plan sits

The rewrite's plans run strictly one after another: 025 (filed) foundation · 026 auth, identity, project,
provisioning · 027 repository · 028 execution · 029 documentation and integration · 030 tracker and work · 031
reporting · **032 crm, staffing, time, billing** · 033 seeding, contract tests, parity and cutover. Each starts only
after the one above it is filed, because all of them share one solution and one build tree.

**This plan follows 026's rules, by reference, not restated:**

- **The Awaits rule** (026 §2, 026 D3). Gates filter with `TestCategory!~Awaits`. The plan named in a category
  removes it in its first `Q` task; that removal is the only edit a later plan makes to an earlier plan's
  acceptance test.
- **What this plan removes:** every `[Category("Awaits-032")]` in `backend-dotnet/tests/`, found by
  `grep -rln 'Awaits-032' backend-dotnet/tests` (computed, never listed by hand). 026 Q5 wrote the project tests
  that need a CRM client with it; 027–031 may have written more. Q1 removes them all; B2 runs them green.
- **What this plan creates: no `Awaits-*` category.** No module plan follows this one (033 is the cutover), and
  everything these four modules reach outside themselves is already ported: `tracker`'s `issue_fact` projection
  (030), `project`'s settings, ports and `GateResult` (026), `identity`'s roles (026).
- **031 and 030 as dependencies:** this plan assumes 030 ported all of `tracker` (issues, epics, the `issue_fact`
  projection that `time` and `billing` read) and that the harness can create an issue on both targets, and that
  031 ported all of `reporting`. Nothing here reads `reporting`.

**The stub count closes at zero.** `endpoint-map.tsv` holds 310 operations, all in its `contract` section (no
`java_only` row), and every row's Java file sits in a module some plan ports:

| Plan | Modules | Operations |
|---|---|---|
| 026 | `auth` 18, `identity` 29, `project` 23 (`provisioning` has none) | 70 |
| 027 | `repository` | 38 |
| 028 | `execution` | 38 |
| 029 | `documentation` 29, `integration` 19 | 48 |
| 030 | `tracker` 46, `work` 2 | 48 |
| 031 | `reporting` | 12 |
| **032** | `crm` 10, `staffing` 15, `time` 12, `billing` 19 | **56** |
| | | **310** |

So 031's G1 should report 56 stubbed, and this plan's G1 reports **031's G1 count minus 56 = 0**. No operation
belongs to no plan. If 031's count is not 56, the difference is an operation some earlier plan left on the stub;
G1 names it in `Status:` for 033 rather than porting another plan's module.

## 3. What this plan ports

| .NET project | Java | Main | Tests (Java) | Tables |
|---|---|---|---|---|
| `src/Tcms.Crm` (module) | `crm` | 724 | 389 (2 integration) | `client`, `client_contact` |
| `src/Tcms.Time` (module) | `time` | 1,323 | 782 (4 integration + base, 1 unit) | `timesheet_period`, `time_entry`, `issue_time_rollup` |
| `src/Tcms.Staffing` (module) | `staffing` | 1,663 | 579 (4 integration + base, 1 unit) | `person_profile`, `skill`, `person_skill`, `allocation`, `absence` |
| `src/Tcms.Billing` (module) | `billing` | 2,756 | 1,581 (5 integration + base, 1 unit) | `rate_card`, `rate_card_entry`, `budget`, `expense`, `invoice`, `invoice_line`, `invoice_line_entry` |
| `tests/Tcms.ArchitectureTests` | `architecture/BillingReadsAndNeverWritesTest`, `StaffingReadsNoTimeEntryTest`, `TimeWritesNoIssueFactTest` | — | 523 lines | — |

**The Java tests, classified** (integration = `extends …TestBase`, which extends `tracker/TrackerEndpointTestBase`
and `IntegrationTestBase`; raw file lines):

| Java class | Lines | Kind | .NET home | Task | Target |
|---|---|---|---|---|---|
| `crm/ClientEndpointTest` | 261 | integration | `Crm/ClientEndpointTests` | Q1 → B2 | BothBackends |
| `crm/CrmCreatesNoLoginTest` | 384 | integration | `Crm/CrmCreatesNoLoginTests` | Q1 → B2 (its `/clients/{clientId}/billing` case → B6) | BothBackends |
| `time/TimesheetLifecycleTest` | 326 | integration | `Time/TimesheetLifecycleTests` | Q1 → B3 | BothBackends |
| `time/TimeRollupTest` | 303 | integration | `Time/TimeRollupTests` | Q1 → B3 | BothBackends |
| `time/TimeMoneyBoundaryTest` | 258 | integration | `Time/TimeMoneyBoundaryTests` | Q1 → B3 (any case on a billing path → B5/B6) | BothBackends |
| `time/TrackTimeSettingTest` | 150 | integration | `Time/TrackTimeSettingTests` | Q1 → B3 | BothBackends |
| `time/TimeTestBase` | 80 | test base | `Harness/Seed.cs` time seeds | Q1 | — |
| `staffing/AbsenceZeroesCapacityTest` | 171 | integration | `Staffing/AbsenceZeroesCapacityTests` | Q1 → B4 | BothBackends |
| `staffing/AllocationOverlapTest` | 173 | integration | `Staffing/AllocationOverlapTests` | Q1 → B4 | BothBackends |
| `staffing/DirectoryQueryTest` | 181 | integration | `Staffing/DirectoryQueryTests` | Q1 → B4 | BothBackends |
| `staffing/OverAllocationTest` | 170 | integration | `Staffing/OverAllocationTests` | Q1 → B4 | BothBackends |
| `staffing/StaffingTestBase` | 79 | test base | `Harness/Seed.cs` staffing seeds | Q1 | — |
| `billing/RateCardEndpointTest` | 242 | integration | `Billing/RateCardEndpointTests` | Q2 → B5 | BothBackends |
| `billing/BudgetBurnTest` | 306 | integration | `Billing/BudgetBurnTests` | Q2 → B5 | BothBackends |
| `billing/InvoiceLifecycleTest` | 480 | integration | `Billing/InvoiceLifecycleTests` | Q2 → B6 | BothBackends |
| `billing/ClientBillingSummaryTest` | 321 | integration | `Billing/ClientBillingSummaryTests` | Q2 → B6 | BothBackends |
| `billing/BillingMoneyBoundaryTest` | 455 | integration, reads the contract's billing-tagged paths | `Billing/BillingMoneyBoundaryTests` | Q2 → B6 (its rate-card and budget cases green at B5) | BothBackends |
| `billing/BillingTestBase` | 260 | test base (seeds clients, periods, entries, `issue_fact` by SQL) | `Harness/Seed.cs` billing seeds | Q2 | — |
| `time/PeriodsTest` | 64 | unit | `Tcms.Time.UnitTests` | B3 | — |
| `staffing/CapacityTest` | 162 | unit | `Tcms.Staffing.UnitTests` | B4 | — |
| `billing/PricingTest` | 215 | unit | `Tcms.Billing.UnitTests` | B5 | — |
| `architecture/TimeWritesNoIssueFactTest` | 125 | unit (source text) | `Tcms.ArchitectureTests/TimeWritesNoIssueFactTests` | B3 | — |
| `architecture/StaffingReadsNoTimeEntryTest` | 159 | unit (source text) | `Tcms.ArchitectureTests/StaffingReadsNoTimeEntryTests` | B4 | — |
| `architecture/BillingReadsAndNeverWritesTest` | 239 | unit (source text) | `Tcms.ArchitectureTests/BillingReadsAndNeverWritesTests` | B5 | — |

**The 56 operations, each owned by exactly one `B` task:**

| Task | Operations |
|---|---|
| B2 (10) | `GET /clients` (`listClients`), `POST /clients` (`createClient`), `GET /clients/{clientId}` (`getClient`), `PUT /clients/{clientId}` (`updateClient`), `DELETE /clients/{clientId}` (`deleteClient`), `POST /clients/{clientId}/contacts` (`addClientContact`), `PUT /clients/{clientId}/contacts/{contactId}` (`updateClientContact`), `DELETE /clients/{clientId}/contacts/{contactId}` (`deleteClientContact`), `PUT /projects/{projectId}/client` (`setProjectClient`), `GET /projects/{projectId}/settings/client-options` (`getProjectClientOptions`) |
| B3 (12) | `GET /timesheets/periods/current` (`getCurrentTimesheetPeriod`), `GET /timesheets/periods` (`listTimesheetPeriods`), `GET /timesheets/periods/{periodId}` (`getTimesheetPeriod`), `POST /timesheets/entries` (`logTime`), `PATCH /timesheets/entries/{entryId}` (`amendTimeEntry`), `DELETE /timesheets/entries/{entryId}` (`deleteTimeEntry`), `POST /timesheets/periods/{periodId}/submit` (`submitTimesheet`), `GET /timesheets/approvals` (`listTimesheetApprovals`), `POST /timesheets/periods/{periodId}/decision` (`decideTimesheet`), `GET /time/rollup/issues/{key}` (`getIssueTimeRollup`), `GET /time/rollup/issues` (`listIssueTimeRollups`), `GET /time/rollup/epics/{key}` (`getEpicTimeRollup`) |
| B4 (15) | `GET /staffing/people` (`listStaffingPeople`), `GET /staffing/people/{userId}` (`getStaffingPerson`), `PUT /staffing/people/{userId}/profile` (`putPersonProfile`), `PUT /staffing/people/{userId}/skills` (`putPersonSkills`), `GET /staffing/people/{userId}/absences` (`listAbsences`), `POST /staffing/people/{userId}/absences` (`createAbsence`), `DELETE /staffing/people/{userId}/absences/{absenceId}` (`deleteAbsence`), `GET /staffing/skills` (`listSkills`), `POST /staffing/skills` (`createSkill`), `GET /staffing/capacity` (`getStaffingCapacity`), `GET /staffing/capacity/me` (`getMyCapacity`), `GET /projects/{projectId}/staffing` (`getProjectStaffing`), `POST /projects/{projectId}/allocations` (`createAllocation`), `PATCH /projects/{projectId}/allocations/{allocationId}` (`updateAllocation`), `DELETE /projects/{projectId}/allocations/{allocationId}` (`deleteAllocation`) |
| B5 (12) | `GET /rate-cards` (`listRateCards`), `POST /rate-cards` (`createRateCard`), `GET /rate-cards/{rateCardId}` (`getRateCard`), `PUT /rate-cards/{rateCardId}` (`updateRateCard`), `DELETE /rate-cards/{rateCardId}` (`deleteRateCard`), `GET /budgets` (`listBudgets`), `PUT /projects/{projectId}/budget` (`setProjectBudget`), `DELETE /projects/{projectId}/budget` (`clearProjectBudget`), `GET /projects/{projectId}/budget-burn` (`getProjectBudgetBurn`), `GET /expenses` (`listExpenses`), `POST /expenses` (`recordExpense`), `DELETE /expenses/{expenseId}` (`deleteExpense`) |
| B6 (7) | `GET /invoices` (`listInvoices`), `POST /invoices` (`draftInvoice`), `GET /invoices/{invoiceId}` (`getInvoice`), `DELETE /invoices/{invoiceId}` (`discardInvoice`), `POST /invoices/{invoiceId}/issue` (`issueInvoice`), `GET /billing/summary` (`getBillingSummary`), `GET /clients/{clientId}/billing` (`getClientBilling`) |

**The ports and crossings this plan touches** (026 §3's shape):

| Interface or crossing | Declared in | Implementer / reader | What 032 does |
|---|---|---|---|
| `IClientDirectory` (`namesOf`, `existsInCompany`, `activeClients`, `contactsOf`) | `Tcms.Project` (026) | `crm/CrmClientDirectory` | B2 registers `CrmClientDirectory` from `AddCrm()` and deletes `PendingClientDirectory` and its registration from `Tcms.Project` |
| `IPeopleDirectory`, `IProjectAccess`, `GateResult`, project settings (`trackTime`) | `Tcms.Project` / `Tcms.Identity` (026) | 026 | Used as 026 left them |
| `billing` → `identity`'s roles (`PersonRoles`: `RoleRepository`, `RoleAssignmentRepository`, `Role`) | `Tcms.Identity` (026, foundation) | — | A project reference; allowed |
| `billing` → `crm` | — | `ClientBillingService`, `InvoiceService`, `BudgetService` call `ClientDirectory` | Through `IClientDirectory` only; `Tcms.Billing` never references `Tcms.Crm` |
| `time` reads `tracker`'s `issue_fact` | — | `time/IssueFacts` (4 native: `byKey`, `byIds`, `byKeys`, `epicChildren`) | SQL in `IssueFacts.cs`, text kept (D7) |
| `staffing` reads `time`'s `time_entry`, `timesheet_period` | — | `staffing/TimeFacts#approvedHoursBy` (native) | SQL in `TimeFacts.cs` (D7) |
| `billing` reads `time`'s tables and `issue_fact` | — | `billing/ApprovedTimeFacts` (4 native), `IssueSubjectFacts#byIds` (native) | SQL in those two files (D7); `issue_time_rollup` is read by nothing in `billing` |
| Outbox events | — | none | The four modules produce and consume no event and run no scheduled job: `grep -rnE 'Outbox\|EventListener\|@Scheduled' backend/src/main/java/com/tcms/{crm,staffing,time,billing}` prints nothing. `issue_time_rollup` is maintained in the writer's transaction by `RollupService` (`time/package-info.java:31-32`) |

No interface declared in these modules is implemented elsewhere. The only Java type outside them that imports
them is `DemoWorkspaceSeeder` (`root`), which 033 ports.

## 4. Telemetry

026 §4's scheme, unchanged: one `ActivitySource` and one `Meter` per module from `TcmsTelemetry.For("Crm")`,
`For("Time")`, `For("Staffing")`, `For("Billing")`; span names `<module>.<op>` in snake case; metric names
`tcms.<module>.<thing>` with a unit. Spans may carry `tcms.company.id`, `tcms.project.id`, `tcms.user.id`.
**Metrics never carry an id**, only the bounded attributes named below. **No amount, rate, currency, hour count,
client or contact name, email, phone or note** goes into any attribute or log message: these modules exist to keep
money words from people who may not see them (`TimeMoneyBoundaryTest`, `BillingMoneyBoundaryTest`), and a log line
is a surface too.

Signals named by this plan's tasks (G1's telemetry smoke checks each):

| Task | Spans | Metrics |
|---|---|---|
| B2 | `crm.client.create` | — |
| B3 | `time.entry.log`, `time.timesheet.decide` | `tcms.time.entries.logged` (`{entry}`, `subject_type` = `issue`\|`meeting`\|`leave`\|`training`\|`internal`), `tcms.time.timesheets.decided` (`{timesheet}`, `decision` = `approved`\|`rejected`) |
| B4 | `staffing.allocation.write`, `staffing.capacity.read` | `tcms.staffing.allocation.conflicts` (`{conflict}`) |
| B5 | `billing.budget.burn` | — |
| B6 | `billing.invoice.draft`, `billing.invoice.issue` | `tcms.billing.invoices.issued` (`{invoice}`) |

## 5. How the four modules are built

Every task follows 025 §3's method, as 026 §5 applies it: scaffold the tables, have `Q` tasks port the Java
integration tests, then `B` tasks port the code, add unit tests, take their operations off the stub table and move
their ledger rows. The order is `crm`, `time`, `staffing`, `billing`, because each later module reads an earlier one:
`billing` reaches clients through `IClientDirectory` and reads `time`'s tables, and `staffing` reads `time`'s.

- **Authentication and permissions are 026's** (026 §5). Every endpoint maps into `app.MapGroup(TcmsApp.ApiPrefix)`
  before `MapContractStubs`, and checks a permission with `RequirePermission("<permission>")` exactly as the Java
  controller checks it: `client:read|create|edit|delete`, `time:log|read|edit|approve`,
  `staffing:read|directory|profile|absence|allocate`, `ratecard:read|manage`,
  `billing:read|budget|expense|invoice|issue` (roles spec §A3). Code checks permissions, never role names. Where
  the Java answers a self-service request with no key (an absence of your own, 017 D-h; your own timesheet), the
  .NET does the same; read the Java service, not only the controller annotation.
- **One endpoint class per Java controller** (025 D9): `ClientEndpoints`, `ProjectClientEndpoints`,
  `TimesheetEndpoints`, `TimeEntryEndpoints`, `RollupEndpoints`, `StaffingEndpoints`, `AllocationEndpoints`,
  `RateCardEndpoints`, `BudgetEndpoints`, `ExpenseEndpoints`, `InvoiceEndpoints`, `BillingSummaryEndpoints`,
  `ClientBillingEndpoints`.
- **Money and hours are `decimal` end to end** (D2). Every `BigDecimal` becomes `decimal`, every
  `setScale(n, HALF_UP)` and `divide(x, n, HALF_UP)` goes through `TcmsDecimal`, every `Double` input becomes a
  `decimal` through `TcmsDecimal.FromDouble`, and the contract's `double` members are filled from the finished
  `decimal` at the response boundary only. Currency rules are D3, invoice numbering D4, the time and capacity
  arithmetic D5.
- **Reads of other modules' tables are SQL in the one owning file, never a project reference** (D7). The 11 native
  rows of `queries.tsv` for these modules port as `Database.SqlQueryRaw<T>`/`FromSql` with the SQL text kept and
  its Java `file:line` in a comment; the 7 JPQL rows (`InvoiceRepository#nextSeq`,
  `ClientRepository#countProjectsNaming`, `AllocationRepository#overlapping`, `PersonSkillRepository#holdingEveryOne`,
  `#deleteEveryChipOf`, `TimeEntryRepository#hoursOnIssueIn`, `#hoursOnIssueOutside`) port as LINQ.
- **The boundary rules are source-text rules** (D6), each written by the task that ports its subject, before the
  code it checks, so it is never vacuously green.
- **Optimistic locks are where the Java put them:** the ten tables with `lock_version` answer `409` on a stale
  `lockVersion` (the scaffold template's rule, 028 D6, needs no exception here); `invoice_line` and
  `invoice_line_entry` are written once at issue and never updated.
- **Each Java test class is one .NET class citing it** (025 D10). The Java test bases seed by SQL
  (`BillingTestBase.java:42-215` inserts clients, periods, entries, contacts and `issue_fact` rows); on .NET the seeds
  are `Harness/Seed.cs` methods run as `tcms_owner` with the company set on each insert, on both targets alike. An
  `issue_fact` row on Java is written by `tracker`'s projection; seed the issue through the tracker API where the
  Java test needs the projection to agree, and directly where the Java test inserted it directly.
- **Expected values are the Java tests' literals** — every hour, rate, amount, percentage, invoice number and
  refusal sentence — never a formula, a rate table or a copy of the pricing ladder in the test.
- **A bound test that reaches an operation a later `B` task builds** is red on that operation's `501`. The task
  names it in `As built`, and the task that builds the operation runs it green. Such a test is never edited.

**What a halfway stop leaves:** each landed task's tests and coverage are green over its own files. The whole
suite has not run, and the acceptance tests written by `Q` tasks have not run together until G1.

## Decisions

**D1 — 031's facts win over this plan's blocks (026 D1, applied).** All eight porting plans were written on
2026-12-16, before 026 ran. B1 reads 031's `Status:` starting facts and its `Decisions` first, and through them what
030 left (the tracker issue seeds, the `issue_fact` projection's writer). Where they contradict a block here — a
harness name, the stub count, a scaffold-template rule, the shape of `IClientDirectory`, how `TcmsTelemetry` is
called — they win. The difference is recorded as a dated `D<n>` in this plan, and the blocks below are rewritten in
place.

**D2 — Money and hours are `decimal`; `HALF_UP` is one helper, `TcmsDecimal` in `Tcms.Http`; the contract's
`double` is filled at the boundary only.** The Java computes every amount, rate, hour and percentage in `BigDecimal`
with `RoundingMode.HALF_UP` (`InvoiceService.java:85,555,616`, `BudgetService.java:80,83,362,394`,
`BillingSummaryService.java:59,191`, `TimeEntryService.java:348`, `Capacity.java:86,114,129-132`,
`StaffingService.java:319`). .NET's `Math.Round(decimal, int)` and `decimal.Round(decimal, int)` round to even, so
`0.125` hours would store `0.12` where the Java stores `0.13`. `decimal` keeps a value's scale, as `BigDecimal` does,
and `Math.Round` does not pad it: `setScale(2)` turns `40` into `40.00`, `Math.Round(40m, 2)` leaves `40`.

| Option | Verdict | Why |
|---|---|---|
| Compute in `double`, the contract models' type | rejected | Binary fractions: `0.1 + 0.2` hours and a rate × hours product drift by a cent, and the Java tests' amounts are exact |
| `decimal` with `Math.Round(x, n, MidpointRounding.AwayFromZero)` written at each call site | rejected | Twenty call sites, each one forgetting the third argument away from a silent banker's rounding; nothing checks it |
| Generate `decimal` for money members in the contract models | rejected | The contract and its generator are fixed points (025 D3, D15); a per-member override list would be a second authority over the contract, and 026–031 already ported against `double` |
| **`TcmsDecimal` in `Tcms.Http` (foundation)**: `HalfUp(decimal value, int scale)` (Java `setScale(scale, HALF_UP)`, result padded to exactly `scale`), `DivideHalfUp(decimal a, decimal b, int scale)` (Java `divide(b, scale, HALF_UP)`), `FromDouble(double)` (Java `BigDecimal.valueOf(double)`: parse of the shortest round-trip string, `"R"`, invariant culture); the banker's overloads banned in `BannedSymbols.txt` | **chosen** | One place says what rounding means, its unit tests pin `java.math.RoundingMode`'s documented `HALF_UP` table (5.5 → 6, 2.5 → 3, 1.6 → 2, 1.1 → 1, 1.0 → 1, −1.0 → −1, −1.1 → −1, −1.6 → −2, −2.5 → −3, −5.5 → −6), and the analyzer makes the wrong call a build error |

Banned in `backend-dotnet/BannedSymbols.txt` (B1): `M:System.Math.Round(System.Decimal)`,
`M:System.Math.Round(System.Decimal,System.Int32)`, `M:System.Decimal.Round(System.Decimal)`,
`M:System.Decimal.Round(System.Decimal,System.Int32)` and the `double`-to-`decimal` explicit conversion
`M:System.Decimal.op_Explicit(System.Double)~System.Decimal` (it rounds to 15 significant digits, where
`BigDecimal.valueOf` keeps the shortest round-trip string); `TcmsDecimal.cs` alone suppresses them. If the analyzer
cannot ban the operator, B1 adds a `Tcms.ArchitectureTests` source-text rule for `(decimal)` casts in the four
modules instead and records a dated `D<n>`.

Cost: `decimal` division keeps 28–29 significant digits before `DivideHalfUp` rounds it, where `BigDecimal` divides
exactly to the scale asked; the two differ only when a quotient's 29th digit carries it onto a `.5` midpoint, which
no Java test stages. The JSON text differs at the boundary — `40.00` from the Java, `40` from the .NET `double` — and
the number is the same: tests compare parsed numbers, never response text.

**D3 — A currency is three upper-case letters carried by the client's rate card; amounts in two currencies are
never added and never converted.** The Java checks `^[A-Z]{3}$` (`RateCardService.java:69`, `BudgetService.java:77`,
`ExpenseService.java:49`), and so does the schema (`ck_rate_card_currency`, `ck_budget_shape`, `ck_expense_currency`,
`ck_invoice_currency` in `V12__billing.sql`). An invoice's currency is a frozen copy of its card's (`V12` comment on
`invoice.currency`); a `MONEY` budget whose currency is not its card's has no burn percentage
(`BudgetService.java:383`); the summaries carry one `{amount, currency}` per currency (019 D-l,
`BillingSummaryService.java:31`).

| Option | Verdict | Why |
|---|---|---|
| An ISO 4217 list (`RegionInfo`, a currency package) | rejected | A behaviour change: the Java and the database accept any three upper-case letters, and a code the list lacks would be refused on .NET and stored on Java |
| A money library (`NodaMoney` or similar) | rejected | Its arithmetic and rounding are its own; the Java's are D2's, and the library adds a second notion of currency to the one the schema checks |
| **`record Money(decimal Amount, string Currency)` per module that needs it, the regex as the Java writes it, sums keyed by currency in a `SortedDictionary<string, decimal>` (the Java's `TreeMap`, so the order is the same)** | **chosen** | The Java's shape exactly; the order of the per-currency rows is pinned by the Java's `TreeMap` and the tests that read them |

**D4 — Invoice numbers are `INV-<UTC year of issue>-<seq, at least three digits>`, the sequence `MAX(seq) + 1` under
RLS in the issue transaction, with one retry in a new transaction on `uq_invoice_seq`.** `InvoiceNumbers.java`
renders `"INV-%d-%03d"` with the issue instant's UTC year; `InvoiceRepository#nextSeq` is
`SELECT COALESCE(MAX(i.seq), 0) + 1 FROM Invoice i`, which RLS scopes to the company; `uq_invoice_seq` is the arbiter
and `InvoiceService.java:269-284` retries once, in a new transaction, on the violation. Gap-free numbering is not
required (`V12` comment on `invoice.seq`). `%03d` pads to three and grows past it (`1000` renders `1000`); C#'s
`seq.ToString("000", CultureInfo.InvariantCulture)` does the same.

| Option | Verdict | Why |
|---|---|---|
| A Postgres sequence, or widening `key_sequence` | rejected | A schema change (025 D4), and 019 D-k refused widening `key_sequence` for this |
| An advisory lock around the allocation | rejected | A behaviour the Java does not have; under contention it serialises where the Java retries |
| **Port the Java: `MAX + 1` in the issue transaction, flushed before commit so the constraint fires inside the `try`, catch `DbUpdateException` whose inner `PostgresException` is `23505` on `uq_invoice_seq` or `uq_invoice_number`, retry once in a new scope and transaction** | **chosen** | The Java's semantics, including that a second collision is the caller's `409`/`500` exactly as the Java answers it; B6 reads `InvoiceService.java:260-350` for which |

**D5 — The time and capacity arithmetic is ported literally; there is no rounding of time beyond two places.** Not a
choice, recorded because each rule looks arbitrary without its source:

- **Hours** are `HALF_UP` to two places, the column's `NUMERIC(5,2)` (`TimeEntryService.java:341-348`), and must lie
  in `[0.25, 24]` (`:46-47`, `:332-334`, the Java's refusal sentence kept). There is no minute or quarter-hour
  rounding: `0.30` is stored as `0.30`.
- **Periods** are half-months: the 1st–15th and the 16th–last day (`Periods.java`), over `DateOnly`.
- **Capacity** (`Capacity.java:75-135`): daily = weekly hours ÷ 5 at four places `HALF_UP`; working days are Monday
  to Friday; a day's capacity is daily × (1 − the absent share, floored at 0); allocated capacity adds day capacity ×
  percent ÷ 100 at four places; capacity, lost and allocated capacity are reported at two places `HALF_UP`; the mean
  percent is integer division; the peak is the highest allocated percent on a day with capacity.
- **Utilisation** is approved hours × 100 ÷ allocated capacity at zero places `HALF_UP`, `null` when allocated
  capacity is zero (`StaffingService.java:310-320`).
- **Budget burn** is spent × 100 ÷ budget at one place `HALF_UP` (`BudgetService.java:393-394`); money totals at two.
- **Pricing** (`PricingService.java`): the entries effective on the day, then a `PERSON` entry for the person, else
  the highest-rate `ROLE` entry among the roles held on the project (ties broken by id), else `ALL_ROLES`; within a
  scope the most recent `effectiveFrom`, then the highest rate. `PricingTest`'s literals are the spec.
- **Invoice lines** group by project, scope, person, role and the rate at two places; the amount is rate × hours at
  two places `HALF_UP`; lines are ordered by project name, then rate descending, then scope name
  (`InvoiceService.java:540-625`).

**D6 — The three boundary rules port as source-text rules over `backend-dotnet/src/Tcms.<Module>/`, comments
stripped.** The Java reads its own module's source because the crossing is SQL, which neither ArchUnit nor
Modulith sees (`BillingReadsAndNeverWritesTest.java` header).

| Option | Verdict | Why |
|---|---|---|
| ArchUnitNET or NetArchTest type rules | rejected | The same blindness the Java test names: a table named in a SQL string is not a type dependency |
| A check over the EF model (which entities a module maps) | rejected | The reads are raw SQL; the model never sees them |
| **Read each module's `*.cs` (generated and scaffolded files included), strip `//` and `/* */` comments, match tables on word boundaries (`\btime_entry\b`, so `time_entry_id` does not match), refuse the Java's write verbs** | **chosen** | The Java's three rules, one for one, with the Java's owner files renamed `.java` → `.cs` |

The rules, as the Java states them: `time` — `issue_fact` is named only in `IssueFacts.cs` and never written
(`INSERT INTO|UPDATE|DELETE FROM|MERGE INTO|TRUNCATE ISSUE_FACT`), corpus floor > 15 files. `staffing` —
`time_entry` and `timesheet_period` are named only in `TimeFacts.cs` and never written, corpus floor > 20 files.
`billing` — `time_entry` and `timesheet_period` only in `ApprovedTimeFacts.cs`, `issue_fact` only in
`IssueSubjectFacts.cs`, `issue_time_rollup` by no file at all, none written; the vacuity guard requires that the
first three are each named by exactly their owner; corpus floor > 20 files, and it contains `ApprovedTimeFacts.cs`
and `IssueSubjectFacts.cs`. The .NET corpus has no `package-info.java`; the guard checks the owners only. The rules
find `backend-dotnet/src` the way `Tcms.Server.UnitTests/IdempotencyKeyCapTests` (028 D5) does.

**D7 — Each cross-module read lives in one owning query class, as SQL (028 D8, applied).** `time/IssueFacts`,
`staffing/TimeFacts`, `billing/ApprovedTimeFacts` and `billing/IssueSubjectFacts` keep their Java names and their
SQL text, each statement with its Java `file:line` in a comment. `Tcms.Time`, `Tcms.Staffing` and `Tcms.Billing`
reference no module project; `billing` reaches `crm` through `IClientDirectory` (§3) and `identity` through the
foundation reference. The test projects may reference any module.

**D8 — The registration methods are `AddTcmsCrm()`, `AddTcmsTime()`, `AddTcmsStaffing()`, `AddTcmsBilling()` (B1,
2026-12-19; 031 D9).** Reading 1: task B1, `AddCrm()` and so on. Reading 2, **chosen**: every module's is
`AddTcms<Module>()`, and D1 says 031's facts win.

**D9 — The `double` cast is held by a source rule, not a banned symbol (B1, 2026-12-19; D2's fallback).** (1) Reading
1: D2, five `BannedSymbols.txt` lines. The `op_Explicit(System.Double)` line compiles and never fires: a probe cast
built clean while the four rounding lines each failed the build. Reading 2, **chosen**: four lines, and
`Tcms.ArchitectureTests/DecimalCastTests` refuses a `(decimal)` cast or `Convert.ToDecimal(` in the four modules'
source, comments stripped. `Convert.ToDecimal(double)` is the same 15-digit conversion, so the rule names it too.
(2) Reading 1: `TcmsDecimal.cs` suppresses the banned members. Reading 2, **chosen**: it calls none of them
(`Math.Round` with a `MidpointRounding` is not banned, and `FromDouble` parses), so it carries no `#pragma`.

**D10 — 031's facts that change later blocks (B1, 2026-12-19; D1).** (1) Reading 1: §1, §2 and Q1, B2–B6, G1 expect
`Awaits-032` tests to remove and rerun. There are none: 026 wrote none, and `grep -rn 'Awaits-032'
backend-dotnet/tests` prints nothing. Reading 2, **chosen**: no task removes or filters for that category. (2)
Reading 1: §1, the three boundary-rule ledger rows are `pending`. They are `dropped` with a re-file note. Reading 2,
**chosen**: B3, B4 and B5 each re-file theirs as `ported`. (3) Reading 1: §3, `GateResult` is used as 026 left it.
`Tcms.Project`'s `ProjectGate`/`GateResult` are internal. Reading 2, **chosen** (028 D10 to 031 D10): a module that
gates a project route does so through its own internal `ProjectScope` over `IProjectAccess`, shaped like
`Tcms.Documentation/ProjectScope.cs`. §5's `RequirePermission` stays for the routes with no `{projectId}`. (4)
Reading 1: G1's coverage base is the commit that added this plan, which predates 027–031. Reading 2, **chosen** (031
D12): the merge of 031, `b026a6d0`. (5) Reading 1: each prompt's "Commit" line. Under Plan Queue the queue commits
(031 D25); B1 ran no `git commit`.

**D11 — `ModuleStructureTests.Should_ReportTheModule_When_ItHasNoDeclaration` stays red (B1, 2026-12-19).** The test
(026 B1) builds a `ProjectNode` named `Tcms.Billing` as its example of a module with no row in
`ModuleRules.Declarations`. Reading 1: the test's intent, "a module with no row is reported". Reading 2: task B1,
which creates `Tcms.Billing` and must declare it. No production code satisfies both, and the rule still works: only
the example name is taken. The test is left as it is, per the queue's rule for a test believed wrong. The fix is one
word in two places of that method (a name no plan will create, such as `Tcms.Unlisted`); the user or G1 decides.
Every other test of `Tcms.ArchitectureTests` passes.

**D12 — B1 edits `TcmsModelTests` and references no `Tcms.Storage` (B1, 2026-12-19; 031 D13).** (1) Reading 1: task
B1's gate names no `Server.UnitTests` run, but `TcmsModelTests` pins the host's exact table and company-filtered
sets. Reading 2, **chosen**: add the 17 tables to both and run the project. (2) Reading 1: the Java's
`package-info.java` allows `time` and `staffing` `storage` too. Reading 2, **chosen**: none of the four imports it, so
each references `Http`, `Tenancy`, `Identity`, `Project`, and `ModuleRules.Declarations` says the same.

**D13 — How Q1's seeds and assertions differ from its block (Q1, 2026-12-19).** (1) Reading 1: task Q1, "Issues come
from 030's issue seed or the tracker API, so `issue_fact` holds them on both targets". Reading 2, **chosen**: the Java
`TimeTestBase` inserts `issue_fact` directly and §5 allows that where it did, so `Seed.TimeIssueFactAsync` does too.
(2) Reading 1: task Q1 seeds clients and contacts, periods and entries in each state, profiles, skills, absences and
allocations. Reading 2, **chosen**: only the seeds a test uses exist (client, its attachment, `issue_fact`, profile,
allocation). The Java arranged contacts, periods, entries, skills and absences through its services, so the port
arranges them through the operations; a seed for them would have no caller. (3) Reading 1: each .NET test asserts
what its Java test asserts, over HTTP (permissions through `GET /me/permissions`). Some Java assertions never reach
the module under port (catalogue keys, role keys, contract paths, the settings round trip) and would pass on the
stub. Reading 2, **chosen**: each of those also calls an operation of the module, and the track-time cases assert
what `time` does with the switch (`201` while on, the Java's sentence under `issueKey` while off, hours kept across
off and on). No anonymous-`401` case was added: `Auth/EndpointAccessTests` sweeps every operation of the contract.

**D14 — How Q2's port differs from its block and from the Java's shape (Q2, 2026-12-19).** (1) Reading 1: task Q2,
`BillingTestBase` becomes `Seed` methods, one per insert. Reading 2, **chosen**: `client`, `attach` and `issueFact` are
Q1's `ClientAsync`, `AttachClientAsync` and `TimeIssueFactAsync` (the same columns), and `wipeBilling` has no port: a
company per test. (2) Reading 1: the Java calls services and asserts `GateResult`/`Outcome`. Reading 2, **chosen**: over
HTTP, the status each controller maps them to (403, 404, 400 with `errors`, 409, 201, 204). (3) Reading 1:
`BillingMoneyBoundaryTest` holds a literal list of 11 paths and two tests of refusals. Reading 2, **chosen** (the
block: never a hand list): the refused operations are read from the contract's `billing` tag, one case each, and
`BillingOperationRequests`' keys are compared with the same read, so an added operation fails until it has a request.
(4) Reading 1: task Q2, the issue year comes from the clock the Java test sets. Reading 2, **chosen**:
`InvoiceLifecycleTest` sets none and matches `INV-\d{4}-001`, and the port does the same, so no acceptance test pins
D4's year. `ClientBillingSummaryTest` works in `LocalDate.now()`'s month, ported as the target's clock. (5) The Test
Engineer's permission case also calls `GET /billing/summary`, so it cannot pass on the stub (D13's rule).

**D15 — A company-scope route is gated in its service with the Java's sentence, not by `RequirePermission` (B2,
2026-12-19).** Reading 1: §5 and D10 (3), `RequirePermission("<key>")` on the routes with no `{projectId}`; its 403
reads "This needs the client:read permission in this company, which you do not hold." and carries `permission` and
`scope`. Reading 2, **chosen**: `ClientService` asks `IProjectAccess.CanDoInCompanyAsync` and answers the Java
controller's own sentence with neither member, because the Java is the behaviour authority, and every module ported so
far gates this way (nothing under `src/` calls `RequirePermission`). The same evaluator answers both.

**D16 — A lost `lock_version` race is a 409; a duplicate client name stays the Java's 500 (B2, 2026-12-19).** (1)
Reading 1: the Java `crm` controllers handle no optimistic-lock failure, so a lost race is a 500. Reading 2,
**chosen**: §5, 409. `ClientQueries.TrySaveAsync` → `CrmOutcome.Stale` → `ProblemResults.Stale`. (2) Reading 1: a second
client of the same name breaks `uq_client_name` and answers 500 on both backends, where the be-dotnet rules ask for a
409 by constraint name. Reading 2, **chosen**: left as the Java answers it, since the contract declares no 409 on
`POST` or `PUT /clients`. A follow-up for the user or 033, to be fixed with the contract.

## Open questions

None.

## 6. Tasks

### B1 — The four projects, their tables, `TcmsDecimal` and the unit test projects

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `src/Tcms.Crm`, `src/Tcms.Time`, `src/Tcms.Staffing`, `src/Tcms.Billing` exist with `AddCrm()`,
`AddTime()`, `AddStaffing()`, `AddBilling()` called by `TcmsApp`, each registering its assembly as a model module,
each `.csproj` referencing only foundation projects. The 17 tables of §3 are scaffolded into each project's
`Persistence/` by `tools/scaffold.sh`. `Tcms.Http/TcmsDecimal.cs` exists with D2's three methods, and
`Tcms.Http.UnitTests/TcmsDecimalTests` pins the `HALF_UP` table of D2. `BannedSymbols.txt` bans D2's five members.
Four unit test projects (`Tcms.Crm.UnitTests`, `Tcms.Time.UnitTests`, `Tcms.Staffing.UnitTests`,
`Tcms.Billing.UnitTests`) exist in `Tcms.slnx`, each with a registration test. `SchemaModelTests` (025 Q2) and
`Tcms.ArchitectureTests` stay green.
**Depends on:** — (031 filed; D1).
**Budget:** ~115k — floor 25k, `be-dotnet` skills 8k, 031 Status and Decisions 6k, plan §1 §3 §5 D1 D2 6k,
`be-dotnet.md` "Entities" and `tools/scaffold.sh`, `TcmsPluralizer.cs`, `EntityTypeConfiguration.t4` 8k, the 17 Java
entities read for names and lock boundaries (~1,250 lines) 14k, scaffold output read-back 10k, `TcmsDecimal` and its
tests 6k, project and test files 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.Http.UnitTests`, the four new unit test projects
one per call, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, the coverage floor
over `TcmsDecimal.cs`, from the repo root `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- Read 031's `Status:` and `Decisions` first (D1). Record every difference from this plan as a dated `D<n>`, and
  rewrite the affected blocks below in place.
- `tools/scaffold.sh Crm client client_contact`; `tools/scaffold.sh Time timesheet_period time_entry
  issue_time_rollup`; `tools/scaffold.sh Staffing person_profile skill person_skill allocation absence`;
  `tools/scaffold.sh Billing rate_card rate_card_entry budget expense invoice invoice_line invoice_line_entry`.
- Every table's singular is its Java entity name (`Client`, `ClientContact`, `TimesheetPeriod`, `TimeEntry`,
  `IssueTimeRollup`, `PersonProfile`, `Skill`, `PersonSkill`, `Allocation`, `Absence`, `RateCard`, `RateCardEntry`,
  `Budget`, `Expense`, `Invoice`, `InvoiceLine`, `InvoiceLineEntry`). Where EF's singular differs, add a
  `TcmsPluralizer.JavaNames` row (025 D29), never a hand edit.
- `person_skill` has a composite key: it scaffolds as an EF composite key, and the Java `PersonSkillId` becomes a
  `dropped` ledger row saying so.
- Concurrency tokens: confirm by query that the ten `lock_version` tables of §1 are exactly the Java `@Version`
  entities, so the template's rule needs no exception list entry; pin `invoice_line` (no token) in
  `ScaffoldedMappingTests`.
- `TcmsDecimal` (D2): `HalfUp`, `DivideHalfUp`, `FromDouble`; `TcmsDecimalTests` asserts D2's table at scale 0, the
  padding (`HalfUp(40m, 2)` has scale 2 and prints `40.00`), and `FromDouble(0.1)` = `0.1m`. Add D2's five
  `BannedSymbols.txt` lines; `TcmsDecimal.cs` suppresses them with a `#pragma` naming D2.
- Ledger: every scaffolded entity row → `scaffolded` with its `dotnet_type`; `PersonSkillId` → `dropped`.
- **Not in B1:** any behaviour on the entities, any endpoint, the architecture rules (B3–B5).
- **As built (2026-12-19):**
  - `src/Tcms.{Crm,Time,Staffing,Billing}`, each with one `<Module>ServiceCollectionExtensions.cs`
    (`AddTcms<Module>()`, D8), called in `TcmsApp` after `AddTcmsReporting`; not in `ProvisioningVerb`. Entities and
    configurations in `Persistence/`, written by the four `tools/scaffold.sh` runs; all 17 names are the Java's, so no
    `TcmsPluralizer` row and no template change. All 17 are `ICompanyOwned`.
  - Exactly ten configurations carry `IsConcurrencyToken` (`grep` over the scaffold output), the ten Java `@Version`
    entities and the ten `lock_version` columns of V9–V12. `person_skill` keys `(company_id, user_id, skill_id)`, the
    Java `PersonSkillId`'s order. Each module's unit project has `<Module>Services.Build()`, a registration test and
    `ScaffoldedMappingTests` (tokens and company filter; `InvoiceLine` has no token).
  - `Tcms.Http/TcmsDecimal.cs` (`HalfUp`, `DivideHalfUp`, `FromDouble`). `FromDouble` throws `OverflowException` past
    `decimal`'s range (about 7.9e28) and `FormatException` on NaN or infinity, where `BigDecimal` has no range: check
    a request's `double` against its limits before converting it.
  - Ledger: 17 rows `scaffolded`, `PersonSkillId` `dropped`. `check.py`: ok, 227 `pending` (`billing` 74, `crm` 24,
    `staffing` 44, `time` 40).
  - Fourteen of the 17 entity names are also contract types (all but `IssueTimeRollup`, `PersonSkill`,
    `InvoiceLineEntry`): alias one where both are in scope.
  - Gate: build 0 warnings, 0 errors; `dotnet format --verify-no-changes` exit 0; `ArchitectureTests` 84 of 85 (the
    red is D11); `Http.UnitTests` 138, `Server.UnitTests` 66, `Crm` 3, `Time` 4, `Staffing` 7, `Billing` 8 unit;
    `IntegrationTests` `~Schema` 100. `TcmsDecimal.cs` 100% of lines; it has no branches.
  - No telemetry, configuration key or migration was added.

### Q1 — Clients, time and staffing, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Crm/`, `Time/` and `Staffing/`, the intent of
`ClientEndpointTest`, `CrmCreatesNoLoginTest`, `TimesheetLifecycleTest`, `TimeRollupTest`, `TimeMoneyBoundaryTest`,
`TrackTimeSettingTest`, `AbsenceZeroesCapacityTest`, `AllocationOverlapTest`, `DirectoryQueryTest` and
`OverAllocationTest` is ported, one .NET class per Java class, each citing it. `TimeTestBase` and
`StaffingTestBase` become `Harness/Seed.cs` methods. The `BothBackends` tests pass against the Java backend in
compose. Against .NET every new test is red on `501` or `NotImplementedException`, and nothing else. No
`Awaits-032` category exists to remove (D10).
**Depends on:** B1 (the entities the seeds use; same solution).
**Budget:** ~145k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 §5 4k, the 10 Java classes and 2 bases (2,536
lines) 30k, the harness (`Seed.cs`, `SessionTokenProvider.cs`, `ApiClient.cs`, `BothBackendsTest.cs`, 030's issue
seeds) 8k, ~14 files written 30k, two runs' read-back 8k,
churn ×1.2
**Gate: own tests** — from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in `backend-dotnet/`: `dotnet build Tcms.slnx`;
`TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.)&TestCategory=BothBackends"`
(all pass);
`dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing."` (red only for the recorded
reasons, counted from the TRX); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"` (green); `docker compose down` (`-v`
only if this session created `.env`). Do not run the unfiltered suite.

- Seeds: clients and contacts, timesheet periods and entries in each state, profiles, skills, absences and
  allocations, as `tcms_owner` with the company set on each insert, on both targets alike. Issues for time entries
  come from 030's issue seed or the tracker API, so `issue_fact` holds them on both targets.
- Typed clients for the operations on `ApiClient`, over the generated contract models (`Tcms.Http.Contract.*`).
- Hours, capacities, utilisation percentages and refusal sentences are the Java tests' literals, compared as parsed
  numbers and strings (D2's cost: the JSON text of `40.00` and `40` differs).
- `CrmCreatesNoLoginTest`'s case on `/clients/{clientId}/billing` is red on that operation's `501` until B6; a
  `TimeMoneyBoundaryTest` case on a billing path is red until B5 or B6. Name each in `As built`.
- Ledger: each Java test class → `ported` to its .NET class; `TimeTestBase`, `StaffingTestBase` → `ported` to
  `Harness/Seed.cs`.
- **Not in Q1:** making any test green (B2–B4); billing (Q2).
- **As built (2026-12-19):**
  - Ten classes, one per Java class, 71 tests: `Crm/` 16, `Time/` 36, `Staffing/` 19. The Java has 63 test methods:
    tests asserting two behaviours are split, and the hours bound is two cases. 12 ledger rows are `ported` (10 classes, 2 bases);
    `check.py` passes, total pending 227 → 215.
  - Gate: `dotnet build` 0 warnings, `dotnet format --verify-no-changes` clean; java
    `(~.Crm.|~.Time.|~.Staffing.)&TestCategory=BothBackends` **71 passed**; .NET the same three modules **71 failed,
    all 71 on `501` `not-implemented`** (read from the TRX; no `NotImplementedException` is reached, and all nine
    parts of the one multi-assert are `501`); `~Tenancy|~Schema|~Ops` 188 passed.
  - **Red until B6:**
    `CrmCreatesNoLoginTests.Should_ServeBillingOnItsOwnPathAlone_When_TheContractsClientPathsAreListed`
    (`GET /clients/{clientId}/billing`). `TimeMoneyBoundaryTests` has **no** case on a billing path.
  - Harness names: `RoleIds.AccountManager`; `Seed.ClientAsync`, `AttachClientAsync`, `TimeIssueFactAsync`
    (`TimeIssueRow`), `PersonProfileAsync`, `RemovePersonProfileAsync`, `AllocationAsync`; typed clients
    `Api.Crm|Timesheets|TimeRollups|Staffing|Allocations(token)`; `ProjectClient.SaveSettingsRawAsync`; `CrmProbe`
    (`BothBackendsTest.CrmRows`, superuser: identity row counts and the permission catalogue);
    `IntegrationSuite.SuperuserConnectionString`; `ContractSchemas.PathsTaggedAsync`; `CalendarDay`, `ClientBodies`,
    `TimeEntryBodies`, `TrackTimeBodies`.
  - **No acceptance test drives these successfully on either target**, so their `B` task covers them with its own
    tests: `updateClientContact`, `deleteClientContact` (B2: only the `403`); `listTimesheetPeriods`,
    `amendTimeEntry` (B3); `putPersonProfile` (seeded by SQL), `listSkills`, `listAbsences`, `deleteAbsence`,
    `deleteAllocation` (only the `404`) (B4).
  - `compose.yaml` names its project `tcms` in every checkout, so `tcms_pgdata` and `tcms_tcmsblobs` are shared with
    the main checkout and existed before this run: the stack was taken down **without** `-v`, `.env` removed. The
    java run leaves its freshly seeded companies in that database.

### Q2 — Billing, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Billing/`, the intent of `RateCardEndpointTest`, `BudgetBurnTest`,
`InvoiceLifecycleTest`, `ClientBillingSummaryTest` and `BillingMoneyBoundaryTest` is ported, each citing its Java
class. `BillingTestBase` becomes `Harness/Seed.cs` methods. The `BothBackends` tests pass against Java, and on .NET
are red on `501`/`NotImplementedException` and nothing else.
**Depends on:** Q1 (the seeds and clients; same test project).
**Budget:** ~135k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 D3 D4 D5 4k, the 5 Java classes and the base
(2,064 lines) 26k, Q1's harness changes 6k, ~8 files written 26k, runs 8k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands, with `FullyQualifiedName~.Billing.&TestCategory=BothBackends` on java
and `FullyQualifiedName~.Billing.` on dotnet (red for the right reason), plus Q1's dotnet filter (unchanged counts).
Do not run the unfiltered suite.

- `BillingTestBase.java:42-215` seeds clients, approved periods, entries, contacts and `issue_fact` rows by SQL;
  port each insert as a `Seed` method with the same columns, on both targets.
- Amounts, rates, burn percentages, per-currency rows and invoice numbers (`INV-<year>-<seq>`) are the Java tests'
  literals. The issue year comes from the clock the Java test sets, never from today's date.
- `BillingMoneyBoundaryTest` derives its paths from the contract's billing-tagged operations: keep it computed from
  `docs/specs/openapi.yaml`, never a hand list.
- Ledger: each Java test class → `ported`; `BillingTestBase` → `ported` to `Harness/Seed.cs`.
- **Not in Q2:** making any test green (B5, B6).
- **As built (2026-12-19):**
  - Five classes in `tests/Tcms.IntegrationTests/Billing/`, 61 tests: `RateCardEndpointTests` 8, `BudgetBurnTests` 8,
    `InvoiceLifecycleTests` 14, `ClientBillingSummaryTests` 8, `BillingMoneyBoundaryTests` 23 (17 of them one refusal
    case per contract operation). The Java has 40 test methods: tests asserting two behaviours are split (D14).
    6 ledger rows are `ported`; `check.py` passes, total pending 215 → 209.
  - Gate: `dotnet build` 0 warnings, `dotnet format --verify-no-changes` clean; java
    `~.Billing.&TestCategory=BothBackends` **61 passed**; .NET `~.Billing.` **61 failed, all on `501`** (read from the
    TRX; no `NotImplementedException` is reached, and no other assertion fails); Q1's three modules **71 failed, all on
    `501`**; `~Tenancy|~Schema|~Ops` 188 passed.
  - Harness names: `Seed.Billing.cs` (`TimesheetPeriodAsync`, `PeriodWithIssueHoursAsync`, `IssueEntryAsync`,
    `NonIssueEntryAsync`, `ClientContactAsync`), `BillingPeriodRow`, `BillingEntryRow`, `BillingBodies`,
    `BillingOperationRequests`, typed client `Api.Billing(token)`, `CrmClient.BillingAsync`,
    `ContractSchemas.OperationsTaggedAsync`, `RoleIds.Finance`.
  - **Green at B5:** `RateCardEndpointTests`, `BudgetBurnTests` and 12 boundary cases; the other 11 boundary cases,
    `InvoiceLifecycleTests` and `ClientBillingSummaryTests` at B6.
  - **Only the `403` is asserted** for `listExpenses`, `recordExpense`, `deleteExpense` and `clearProjectBudget` (the
    Java tests drive no success there); their `B` task covers them with its own tests.
  - `tcms_pgdata` and `tcms_tcmsblobs` existed before this run: the stack was taken down **without** `-v`, `.env`
    removed. The java run leaves its seeded companies in that database.

### B2 — Clients, contacts, a project's client, and `IClientDirectory`

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `ClientEndpointTests` and `CrmCreatesNoLoginTests` pass on .NET (its
`/clients/{clientId}/billing` case excepted, red on `501` until B6). B2's 10 operations of §3 are ported and off the stub table (`ClientEndpoints`,
`ProjectClientEndpoints`). `CrmClientDirectory : IClientDirectory` is registered by `AddTcmsCrm()`, and
`PendingClientDirectory` and its registration are gone from `Tcms.Project`. Span `crm.client.create`. Every `crm`
ledger row is non-`pending`.
**Depends on:** Q2 (every `Q` test exists; same solution).
**Budget:** ~105k — floor 25k, `be-dotnet` skills 8k, plan §3 §5 4k, the Java (724 lines: `ClientService`,
`ClientController`, `ProjectClientController`, `CrmClientDirectory`, `Client`, `ClientContact`, `ClientRepository`,
`ClientContactRepository`, records) 10k, `IClientDirectory` and `PendingClientDirectory` 2k, Q1's crm tests 6k, ~12 files written 22k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Crm.UnitTests`, `dotnet test tests/Tcms.Project.UnitTests`, `dotnet test
tests/Tcms.ArchitectureTests` (the one D11 red), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Crm."` (green but the one B6 case), the coverage floor over the files B2 touched, `uv run scripts/dotnet-port/check.py --module crm --strict`. Do not run the unfiltered suite.

- With `PendingClientDirectory` gone, `ProvisioningVerb` needs `AddTcmsCrm()` beside `AddTcmsProject()`, each unit
  host that calls `AddTcmsProject()` (Project, Repository, Provisioning) needs an `IClientDirectory` substitute, and
  `ProjectPortRegistrationTests`' "plan 032" test (026) goes with the class it tests.
- `namesOf` with an empty set returns an empty map without a query (`CrmClientDirectory.java`'s comment);
  `contactsOf` of a client this company cannot see is empty.
- A client with projects is refused, and the refusal names archiving (018 D-k, `ClientEndpointTest`); the count is
  `ClientRepository#countProjectsNaming` as LINQ.
- Adding a contact creates no user, membership or invitation (`CrmCreatesNoLoginTest`).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** a client's billing (B6).
- **As built (2026-12-19):**
  - `src/Tcms.Crm`: `ClientEndpoints` (8 routes) and `ProjectClientEndpoints` (2), over `ClientService`,
    `ProjectClientService` and an own `ProjectScope`; `CrmClientDirectory`; `CrmOutcome<T>` mapped once by
    `CrmResults`; `Client`/`ClientContact.Behaviour.cs`. Span `crm.client.create` (company id, user id, outcome). No
    log, metric, configuration key or migration.
  - `src/Tcms.Project`: `IClientDirectory` gained `ActiveClientsAsync` (`ClientRef`) and `ContactsOfAsync` (the
    contract's `ClientContact`, by name). New public port `IProjectViews.ViewOfChangedAsync`, answered by
    `ProjectService`, renders the project after an attach. `Project.MoveToClient` takes a `lock_version` only on a
    change. `PendingClientDirectory` and the empty `Pending/` folder are gone.
  - `ProvisioningVerb` calls `AddTcmsCrm()`; the Project, Repository and Provisioning unit hosts substitute
    `IClientDirectory`; `Should_NamePlan032_When_TheClientDirectoryIsAsked` went with the class.
  - Own tests: `Crm/ClientWriteTests` (10, `BothBackends`: contact update and delete, list filters, replacement,
    404s), `Crm/ClientDirectoryTests` (4) and `Crm/ClientStaleWriteTests` (1, both `DotnetOnly`), 29 in
    `Tcms.Crm.UnitTests`, one in `ProjectBehaviourTests`. `Tcms.Crm` shows its internals to `IntegrationTests`.
  - Gate: build 0 warnings, 0 errors; `dotnet format --verify-no-changes` exit 0; `Crm` 29 and `Project` 170 unit;
    `ArchitectureTests` 84 of 85 (D11); `~.Crm.` 30 of 31, the red being
    `Should_ServeBillingOnItsOwnPathAlone_…` on `501` (B6); `check.py --module crm --strict` ok, 0 `pending`;
    coverage over the 25 files touched 98.3% of lines, 90% of branches (153/170).
  - Beyond the gate: `Repository` 696, `Provisioning` 98, `Server` 66 unit (`stubbed 46 of 310`);
    `~.Crm.|~.Project.|~.Provisioning.` 341 of 343, the other red being 026 D47's `ExportTablesTests`. On Java,
    `~.Crm.&TestCategory=BothBackends` **26 passed** (16 from Q1, 10 new); the stack was taken down without `-v`
    (the volumes are shared), `.env` removed.
  - Not driven by a test: a lost race on a contact write, a delete or an attach (only the client update's).
    `ActiveClientsAsync` and `ContactsOfAsync` have no HTTP caller until B5 and B6.

### B3 — Timesheets, time entries, approval and the rollups

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `TimesheetLifecycleTests`, `TimeRollupTests`, `TimeMoneyBoundaryTests` (its billing-path cases
excepted, until B5/B6) and `TrackTimeSettingTests` pass on .NET. B3's 12 operations of §3 are ported and off the
stub table (`TimesheetEndpoints`, `TimeEntryEndpoints`, `RollupEndpoints`). `issue_time_rollup` is maintained in the
writer's transaction. `IssueFacts` reads `issue_fact` by SQL (D7). `Tcms.Time.UnitTests` ports `PeriodsTest`.
`Tcms.ArchitectureTests/TimeWritesNoIssueFactTests` holds D6's `time` rule. §4's B3 signals are emitted. Every
`time` ledger row and `TimeWritesNoIssueFactTest`'s are non-`pending`.
**Depends on:** B2 (same solution).
**Budget:** ~135k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §4 §5 D2 D5 D6 D7 5k,
the Java (1,323 lines: `TimeEntryService`, `TimesheetService`, `RollupService`, `IssueFacts`, `TimeAccess`,
`Periods`, `TimeEntry`, `TimesheetPeriod`, `IssueTimeRollup`, three controllers, repositories, records) 18k,
`queries.tsv` rows 2k, `TimeWritesNoIssueFactTest` and `PeriodsTest` 3k, Q1's time tests 6k, ~20 files written 34k,
runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Time.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Time."` (green but the recorded billing-path cases), B2's
integration filters (green), the coverage floor over the files B3 touched, `uv run scripts/dotnet-port/check.py
--module crm,time --strict`. Do not run the unfiltered suite.

- Write `TimeWritesNoIssueFactTests` first (D6), see it fail on an empty corpus, then port the module.
- Hours: `TcmsDecimal.FromDouble` then `HalfUp(…, 2)`, then the `[0.25, 24]` check with the Java's sentence (D5).
- Periods are half-months over `DateOnly` (D5). The current period is the one containing today in the
  `TimeProvider`'s date, exactly as the Java computes "today".
- The state machine is `OPEN → SUBMITTED → APPROVED | REJECTED` as `TimesheetService` enforces it; who may approve is
  `time:approve` (a Test Lead cannot, 016 D-f).
- `IssueFacts`' four native queries: SQL text kept, Java `file:line` in a comment; `TimeEntryRepository`'s two JPQL
  sums as LINQ.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B3:** staffing's read of approved hours (B4); billing's (B5).

### B4 — Profiles, skills, absences, capacity and allocations

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `AbsenceZeroesCapacityTests`, `AllocationOverlapTests`, `DirectoryQueryTests` and
`OverAllocationTests` pass on .NET. B4's 15 operations of §3 are ported and off the stub table (`StaffingEndpoints`,
`AllocationEndpoints`). `TimeFacts` reads approved hours by SQL (D7). `Tcms.Staffing.UnitTests` ports `CapacityTest`.
`Tcms.ArchitectureTests/StaffingReadsNoTimeEntryTests` holds D6's `staffing` rule. §4's B4 signals are emitted.
Every `staffing` ledger row and `StaffingReadsNoTimeEntryTest`'s are non-`pending`.
**Depends on:** B3 (`time`'s tables have a writer; same solution).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §4 §5 D2 D5 D6 D7 5k,
the Java (1,663 lines: `ProfileService`, `StaffingService`, `AllocationService`, `Capacity`, `CapacityReader`,
`TimeFacts`, `PersonProfile`, `Allocation`, `Absence`, `Skill`, `PersonSkill`, two controllers, repositories,
records) 22k, `StaffingReadsNoTimeEntryTest` and `CapacityTest` 4k, Q1's staffing tests 6k, ~22 files written 38k,
runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Staffing.UnitTests`, `dotnet test tests/Tcms.Time.UnitTests`, `dotnet test
tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Staffing."`,
B2's and B3's integration filters, the coverage floor over the files B4 touched, `uv run
scripts/dotnet-port/check.py --module crm,time,staffing --strict`. Do not run the unfiltered suite.

- Write `StaffingReadsNoTimeEntryTests` first (D6).
- `Capacity` is a pure function over `DateOnly`: D5's arithmetic through `TcmsDecimal`; `CapacityTest`'s literals
  (40 hours over Mon–Fri, a weekend adds nothing, a whole day off removes 8, a half day 4, 101% is the peak and the
  flag, consecutive 100% allocations are not summed).
- An overlapping allocation of the same person on the same project is a `409` naming the range it hit; a `PATCH`
  does not conflict with itself (`AllocationRepository#overlapping` as LINQ).
- Recording your own absence needs no staffing key; somebody else's needs `staffing:absence` (017 D-h).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** anything in `billing` (B5, B6).

### B5 — Rate cards, pricing, budgets and burn, and expenses

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `RateCardEndpointTests` and `BudgetBurnTests` pass on .NET, and so do
12 of `BillingMoneyBoundaryTests`' 23 (the 11 refusal cases under `/rate-cards`, `/budgets`,
`/projects/{projectId}/budget` and `/expenses`, and `Should_ServeTheBurnToATestEngineer_…`). B5's 12 operations of §3 are ported and off the
stub table (`RateCardEndpoints`, `BudgetEndpoints`, `ExpenseEndpoints`). `ApprovedTimeFacts` and `IssueSubjectFacts`
read by SQL (D7). `Tcms.Billing.UnitTests` ports `PricingTest`. `Tcms.ArchitectureTests/BillingReadsAndNeverWritesTests`
holds D6's `billing` rule. §4's B5 span is emitted.
**Depends on:** B4 (same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §4 §5 D2 D3 D5 D6 D7 5k,
the Java (~1,460 lines: `RateCardService`, `PricingService`, `BudgetService`, `ExpenseService`, `ApprovedTimeFacts`,
`IssueSubjectFacts`, `PersonRoles`, `RoleNames`, `EntryLabels`, `BillingResponses`, `Outcome`, `Money`, `RateCard`,
`RateCardEntry`, `Budget`, `Expense`, three controllers, records, enums) 20k, `BillingReadsAndNeverWritesTest` and
`PricingTest` 5k, Q2's tests 8k, `IClientDirectory` 1k, ~24 files written 40k, runs 8k, churn ×1.2 — at the edge; if
it runs over, expenses (`ExpenseService`, `ExpenseController`, `Expense`) are the split, as B5b before B6
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Billing.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests` (one red, D11), `dotnet test
tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~RateCardEndpoint|FullyQualifiedName~BudgetBurn|FullyQualifiedName~BillingMoneyBoundary"`
(11 `BillingMoneyBoundary` cases stay red on `501` until B6: the six refusal cases on `/billing/summary` and
`/invoices`, and `Should_SendARequestForEveryBillingOperation_…`, `Should_HoldTimeLogAndNoMoneyKey_…`,
`Should_RefuseEveryMoneyScreen_…`, `Should_HideEveryAmount_…`, `Should_RefuseTheClientsBilling_…`), B2–B4's integration filters, the coverage
floor over the files B5 touched, `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- Write `BillingReadsAndNeverWritesTests` first (D6); its vacuity guard goes green when `ApprovedTimeFacts.cs` and
  `IssueSubjectFacts.cs` exist.
- `PricingService.rateFor` is `internal`, visible to `Tcms.Billing.UnitTests`; the ladder is D5's and
  `PricingTest`'s literals are the spec.
- Currency is D3's regex, field error on `currency` with the Java's sentences; a `MONEY` budget needs a currency, an
  `HOURS` budget refuses one (`BudgetService.java:430-453`).
- `BudgetBurnView` has no amount and no currency member (019 D-h): budget burn is the one billing path a Test
  Engineer may call.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- No acceptance test drives these successfully on either target (only the `403`), so B5 covers them with its own
  tests: `listExpenses`, `recordExpense`, `deleteExpense`, `clearProjectBudget`, `listBudgets`' `clientId` filter (Q2).
- **Not in B5:** invoices and the summaries (B6).

### B6 — Invoices, the client billing summary and the company billing summary

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `InvoiceLifecycleTests`, `ClientBillingSummaryTests` and `BillingMoneyBoundaryTests` pass on
.NET, and so do the cases left red for B6 by Q1 (`CrmCreatesNoLoginTests`' `/clients/{clientId}/billing`, any
`TimeMoneyBoundaryTests` billing-path case). B6's 7 operations of §3 are ported and off the stub table
(`InvoiceEndpoints`, `BillingSummaryEndpoints`, `ClientBillingEndpoints`), so `ContractRouteTableTests` reports no
`crm`, `staffing`, `time` or `billing` operation stubbed. Invoice numbers follow D4. §4's B6 signals are emitted.
Every `billing` ledger row and `BillingReadsAndNeverWritesTest`'s are non-`pending`.
**Depends on:** B5 (same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §4 D2 D3 D4 D5 5k, B5's As
built 3k, the Java (~1,290 lines: `InvoiceService` 520, `InvoiceNumbers`, `ClientBillingService`,
`BillingSummaryService`, `Invoice`, `InvoiceLine`, `InvoiceLineEntry`, three controllers, repositories, records)
18k, Q2's tests 8k, ~18 files written 36k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Billing.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~ContractRouteTable"`, `dotnet test tests/Tcms.ArchitectureTests` (one red, D11), `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Billing."`, `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing."` (every Q1 case green
now), the coverage floor over the files B6 touched, `uv run scripts/dotnet-port/check.py --module
crm,time,staffing,billing --strict`. Do not run the unfiltered suite.

- A draft is computed on read and stored nowhere (`InvoiceService.java`'s "computed now, stored nowhere"): no
  `invoice_line` row exists until issue. At issue, lines and entries are written once, in one transaction, with the
  total; `ck_invoice_*` hold the shape.
- D4's retry: flush before commit inside the `try`; one retry in a new scope and transaction; read
  `InvoiceService.java:260-350` for what a second collision answers.
- Lines group, order and price as D5 states; amounts through `TcmsDecimal.HalfUp(…, 2)`; per-currency totals keyed
  as D3. Entries with no rate or not approved are the Java's `ExcludedReason` (`NOT_APPROVED`, `NO_RATE`) buckets.
- The client billing summary answers an Account Manager with no amounts (019 D-i), and refuses a caller without
  `client:read`.
- No acceptance test pins D4's year or the `clientId` filter of `GET /invoices` (D14): B6's own tests do.
  `ClientBillingSummaryTests` seed the month of the target's clock, so "today" comes from `TimeProvider`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B6:** demo data for these modules (033's `seed-demo-data`).

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run, except `Awaits-*` (of which this plan's own tests
carry none). The `BothBackends` tests pass against Java as well. D11's red is resolved with the user.
Branch coverage is ≥ 80% over the plan's hand-written `src/` files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting,crm,staffing,time,billing
--strict` passes, and the three `architecture` ledger rows of §3 are `ported`. `ContractRouteTableTests` reports
**031's G1 stub count minus 56, which is 0** (§2). `grep -rn 'Category("Awaits-' backend-dotnet/tests` is checked and
what it prints is named in `Status:`. The telemetry smoke finds every §4 signal. `Status:` names what is built, what
is unverified, and plan 033's starting facts.
**Depends on:** B6 (and through it every task above).
**Budget:** ~115k — floor 25k, `be-dotnet` skills 8k, plan §2 §4 4k, the whole set's read-back 14k + 2k × 9 tasks,
the fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting,crm,staffing,time,billing --strict
awk -F'\t' '$1 ~ /BillingReadsAndNeverWritesTest|StaffingReadsNoTimeEntryTest|TimeWritesNoIssueFactTest/' backend-dotnet/port/ledger.tsv   # → ported, ×3
grep -rn 'Category("Awaits-' backend-dotnet/tests   # → expected empty; anything printed goes into Status for 033
cd backend-dotnet
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in Http.UnitTests Server.UnitTests Crm.UnitTests Time.UnitTests Staffing.UnitTests Billing.UnitTests ArchitectureTests; do dotnet test tests/Tcms.$p || break; done
dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.|FullyQualifiedName~.Billing.)&TestCategory!~Awaits"
(cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.|FullyQualifiedName~.Billing.)&TestCategory=BothBackends"
git diff --name-only --diff-filter=d b026a6d0 HEAD -- backend-dotnet/src
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f ../deploy/local/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.|FullyQualifiedName~.Billing."
../deploy/local/smoke.sh <trace-id> tcms.time.entries.logged tcms.time.timesheets.decided tcms.staffing.allocation.conflicts tcms.billing.invoices.issued
docker compose -f ../deploy/local/docker-compose.yml down -v
```

- `ContractRouteTableTests` at zero is the first time the stub table is empty. If it is not zero, name each
  remaining operation and the plan whose module owns it in `Status:` for 033; G1 does not port another plan's
  module.
- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only what
  failed, then the whole set once to close. A failure that moves between runs is an isolation defect fixed in the
  harness, never retried until green.
- This gate runs this plan's tests. It runs no other plan's tests.
- Write plan 033's starting facts into `Status:`: the stub count (0), any `Awaits-*` left anywhere, the
  `Seed.cs` methods for clients, time, staffing and billing (033's `seed-demo-data` port reuses their shapes),
  `TcmsDecimal`, and `check.py`'s per-module counts.
- **Filing duty:** G1 is the last task (Documentation task: none — see the header). When its prompt block is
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

Run them one session each; each block is complete on its own. Every gate runs **locally** with Docker running;
no task uses shanks or `~/bin/tcms-remote`, and no task pushes. No task edits anything under `backend/` (the Java
stays exactly as it is; `Q` tasks and G1 only run it). This plan starts only after plan 031 is filed; plan 033
starts only after this one is filed.

What runs together: nothing. Every task shares one solution and one build tree, so each waits for the one above.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| B1 | `be` | `be-dotnet` | none | — | ~115k |
| Q1 | `qa` | `qa-api-dotnet` | B1 | — | ~145k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~135k |
| B2 | `be` | `be-dotnet` | Q2 | — | ~105k |
| B3 | `be` | `be-dotnet` | B2 | — | ~135k |
| B4 | `be` | `be-dotnet` | B3 | — | ~145k |
| B5 | `be` | `be-dotnet` | B4 | — | ~150k |
| B6 | `be` | `be-dotnet` | B5 | — | ~140k |
| G1 | `be` | `be-dotnet` | B6 | — | ~115k |

Landed: B1, Q1, Q2, B2. Every prompt below is live.

---

### B3 — Timesheets, time entries, approval and the rollups (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/032-dotnet-port-clients-staffing-time-billing.md: the time module, its
read of the tracker's issue projection, and the time boundary rule.

Read, in this order:
1. CLAUDE.md ("Tenancy"), then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-persistence.md.
3. The plan: §3 (operations, crossings), §4 (B3's signals), §5, D2, D5, D6, D7, D9, D10, D11, task B3, and
   "Close-out — every task". B1's (TcmsDecimal) and B2's As built.
4. Q1's tests in tests/Tcms.IntegrationTests/Time/.
5. backend-dotnet/port/queries.tsv rows for module `time`.
6. The Java, as you port each: backend/src/main/java/com/tcms/time/TimeEntryService, TimesheetService,
   RollupService, IssueFacts, TimeAccess, Periods, PeriodBounds, TimeEntry, TimesheetPeriod, IssueTimeRollup,
   TimesheetState, TimeSubjectType, TimesheetController, TimeEntryController, RollupController, the repositories and
   records, package-info.java; the unit test backend/src/test/java/com/tcms/time/PeriodsTest; the architecture test
   backend/src/test/java/com/tcms/architecture/TimeWritesNoIssueFactTest.

Deliverable: Q1's TimesheetLifecycleTests, TimeRollupTests, TimeMoneyBoundaryTests and TrackTimeSettingTests pass on
.NET (Q1 wrote no billing-path case in Time/). GET /timesheets/periods/current, GET /timesheets/periods, GET
/timesheets/periods/{periodId}, POST /timesheets/entries, PATCH|DELETE /timesheets/entries/{entryId}, POST
/timesheets/periods/{periodId}/submit, GET /timesheets/approvals, POST /timesheets/periods/{periodId}/decision, GET
/time/rollup/issues/{key}, GET /time/rollup/issues, GET /time/rollup/epics/{key} are ported and off the stub table
(TimesheetEndpoints, TimeEntryEndpoints, RollupEndpoints). issue_time_rollup is maintained in the writer's
transaction. Tcms.Time.UnitTests ports PeriodsTest. Tcms.ArchitectureTests/TimeWritesNoIssueFactTests holds D6's time
rule. Spans time.entry.log, time.timesheet.decide; metrics tcms.time.entries.logged (subject_type),
tcms.time.timesheets.decided (decision = approved|rejected). Every time ledger row and TimeWritesNoIssueFactTest's
are non-pending.

Traps:
- Write TimeWritesNoIssueFactTests first and see it fail on the empty corpus (D6): issue_fact named only in
  IssueFacts.cs, never written, comments stripped, word-boundary match, corpus floor > 15 files.
- Hours: TcmsDecimal.FromDouble, then HalfUp(…, 2), then the [0.25, 24] check with the Java's sentence
  (TimeEntryService.java:46-47, 332-348). No minute rounding exists (D5).
- FromDouble throws OverflowException past decimal's range: check the request's double against [0.25, 24] limits
  so an absurd value answers the Java's field error, not 500. A (decimal) cast is refused by DecimalCastTests (D9).
- Project routes gate through a module-owned ProjectScope over IProjectAccess (D10). Re-file the dropped
  TimeWritesNoIssueFactTest ledger row as ported.
- Periods are half-months over DateOnly; "today" is the TimeProvider's date as the Java computes it.
- IssueFacts' four native queries: SQL text kept, Java file:line in a comment; Tcms.Time references no module
  project (D7).
- A Test Lead cannot approve a timesheet (016 D-f): time:approve, never a role name.
- No acceptance test drives listTimesheetPeriods or amendTimeEntry: cover both with your own tests, from the Java.
- Gate a route with no {projectId} in its service (IProjectAccess.CanDoInCompanyAsync and the Java's 403 sentence), not
  RequirePermission (D15), as Tcms.Crm/ClientService does; a lost lock_version is ProblemResults.Stale, 409 (D16).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Time.UnitTests`, `dotnet test tests/Tcms.Crm.UnitTests`, `dotnet test
tests/Tcms.ArchitectureTests` (one red, D11), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Time."` (all green), `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~.Crm."` (green but the one B6 case), the coverage floor over the files B3 touched, from the repo root
`uv run scripts/dotnet-port/check.py --module crm,time --strict`. Do not run the unfiltered suite.

Not in B3: staffing's read of approved hours (B4); billing's (B5).

Commit: `feat(dotnet): timesheets, time entries, approval and rollups (032 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — Profiles, skills, absences, capacity and allocations (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/032-dotnet-port-clients-staffing-time-billing.md: the staffing module,
its read of approved time, and the staffing boundary rule.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-persistence.md.
3. The plan: §3 (operations, crossings), §4 (B4's signals), §5, D2, D5, D6, D7, D9, D10, D11, task B4, and
   "Close-out — every task". B1's and B3's As built.
4. Q1's tests in tests/Tcms.IntegrationTests/Staffing/.
5. backend-dotnet/port/queries.tsv rows for module `staffing`.
6. The Java, as you port each: backend/src/main/java/com/tcms/staffing/ProfileService, StaffingService,
   AllocationService, Capacity, CapacityReader, TimeFacts, PersonProfile, Allocation, Absence, Skill, PersonSkill,
   AbsenceKind, StaffingWindow, StaffingController, AllocationController, the repositories and records; the unit test
   backend/src/test/java/com/tcms/staffing/CapacityTest; backend/src/test/java/com/tcms/architecture/
   StaffingReadsNoTimeEntryTest.

Deliverable: Q1's AbsenceZeroesCapacityTests, AllocationOverlapTests, DirectoryQueryTests and OverAllocationTests
pass on .NET. GET /staffing/people, GET /staffing/people/{userId}, PUT …/profile, PUT …/skills, GET|POST
…/absences, DELETE …/absences/{absenceId}, GET|POST /staffing/skills, GET /staffing/capacity, GET
/staffing/capacity/me, GET /projects/{projectId}/staffing, POST /projects/{projectId}/allocations, PATCH|DELETE
/projects/{projectId}/allocations/{allocationId} are ported and off the stub table (StaffingEndpoints,
AllocationEndpoints). TimeFacts reads approved hours by SQL. Tcms.Staffing.UnitTests ports CapacityTest.
Tcms.ArchitectureTests/StaffingReadsNoTimeEntryTests holds D6's staffing rule. Spans staffing.allocation.write,
staffing.capacity.read; metric tcms.staffing.allocation.conflicts. Every staffing ledger row and
StaffingReadsNoTimeEntryTest's are non-pending.

Traps:
- Write StaffingReadsNoTimeEntryTests first (D6): time_entry and timesheet_period named only in TimeFacts.cs, never
  written, corpus floor > 20 files.
- Capacity is a pure function over DateOnly with D5's arithmetic through TcmsDecimal (daily = weekly ÷ 5 at four
  places, Mon–Fri, totals at two, utilisation at zero places HALF_UP, null on zero allocated capacity). CapacityTest's
  literals are the spec.
- An overlapping allocation of the same person on the same project is a 409 naming the range; a PATCH does not
  conflict with itself (AllocationRepository#overlapping as LINQ).
- person_skill keys (company_id, user_id, skill_id): FindAsync takes all three.
- Project routes gate through a staffing ProjectScope over IProjectAccess (D10). A (decimal) cast is refused by
  DecimalCastTests (D9); TcmsDecimal.FromDouble throws past decimal's range, so check a request's limits first.
  Re-file the dropped StaffingReadsNoTimeEntryTest ledger row as ported.
- Your own absence needs no staffing key; somebody else's needs staffing:absence (017 D-h).
- No acceptance test drives putPersonProfile (Q1 seeds profiles by SQL), listSkills, listAbsences, deleteAbsence or a
  successful deleteAllocation: cover each with your own tests, from the Java.
- Gate a route with no {projectId} in its service (IProjectAccess.CanDoInCompanyAsync and the Java's 403 sentence), not
  RequirePermission (D15), as Tcms.Crm/ClientService does; a lost lock_version is ProblemResults.Stale, 409 (D16).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Staffing.UnitTests`, `dotnet test tests/Tcms.Time.UnitTests`, `dotnet test
tests/Tcms.ArchitectureTests` (one red, D11), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Staffing."`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Crm.|FullyQualifiedName~.Time."` (red only for the one B6 case), the coverage floor over the files B4 touched, from the repo root
`uv run scripts/dotnet-port/check.py --module crm,time,staffing --strict`. Do not run the unfiltered suite.

Not in B4: anything in billing (B5, B6).

Commit: `feat(dotnet): staffing profiles, skills, absences, capacity, allocations (032 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — Rate cards, pricing, budgets and burn, and expenses (be-dotnet, be)

````
Depends on: B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/032-dotnet-port-clients-staffing-time-billing.md: the first half of
billing — rate cards, the pricing ladder, budgets and their burn, expenses — and the billing boundary rule.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-persistence.md.
3. The plan: §3 (operations, ports and crossings), §4 (B5's span), §5, D2, D3, D5, D6, D7, D9, D10, D11, task B5,
   and "Close-out — every task". B1's, B2's (IClientDirectory) and B4's As built.
4. Q2's RateCardEndpointTests, BudgetBurnTests, BillingMoneyBoundaryTests.
5. backend-dotnet/port/queries.tsv rows for module `billing`.
6. The Java, as you port each: backend/src/main/java/com/tcms/billing/RateCardService, PricingService,
   BudgetService, ExpenseService, ApprovedTimeFacts, IssueSubjectFacts, PersonRoles, RoleNames, EntryLabels,
   BillingResponses, Outcome, Money, RateCard, RateCardEntry, Budget, Expense, RateCardScope, BudgetBasis,
   RateCardController, BudgetController, ExpenseController, their repositories and records, package-info.java; the
   unit test backend/src/test/java/com/tcms/billing/PricingTest; backend/src/test/java/com/tcms/architecture/
   BillingReadsAndNeverWritesTest.

Deliverable: Q2's RateCardEndpointTests and BudgetBurnTests pass on .NET, and so do BillingMoneyBoundaryTests'
12 of BillingMoneyBoundaryTests' 23
cases (the 11 refusal cases under /rate-cards, /budgets, /projects/{projectId}/budget and /expenses, and
Should_ServeTheBurnToATestEngineer_…). GET|POST /rate-cards, GET|PUT|DELETE /rate-cards/{rateCardId}, GET /budgets,
PUT|DELETE /projects/{projectId}/budget, GET /projects/{projectId}/budget-burn, GET|POST /expenses, DELETE
/expenses/{expenseId} are ported and off the stub table (RateCardEndpoints, BudgetEndpoints, ExpenseEndpoints).
ApprovedTimeFacts and IssueSubjectFacts read by SQL. Tcms.Billing.UnitTests ports PricingTest.
Tcms.ArchitectureTests/BillingReadsAndNeverWritesTests holds D6's billing rule. Span billing.budget.burn.

Traps:
- Write BillingReadsAndNeverWritesTests first (D6): time_entry and timesheet_period only in ApprovedTimeFacts.cs,
  issue_fact only in IssueSubjectFacts.cs, issue_time_rollup in no file, none written; the guard requires the first
  three named by exactly their owner; word boundaries (time_entry_id is not time_entry); corpus floor > 20 files.
- PricingService.rateFor is internal, visible to Tcms.Billing.UnitTests; the ladder is D5's (person, else the
  highest held role with ties by id, else all roles; most recent effectiveFrom, then highest rate).
- Currency is D3's regex with the Java's field-error sentences; MONEY budgets need one, HOURS budgets refuse one
  (BudgetService.java:430-453). Burn percent at one place HALF_UP; a MONEY budget in another currency than its card
  has no percent (BudgetService.java:379-394).
- The /projects/{projectId}/budget* routes gate through a billing ProjectScope over IProjectAccess (D10). A
  (decimal) cast is refused by DecimalCastTests (D9); TcmsDecimal.FromDouble throws past decimal's range, so check a
  request's limits first. Re-file the dropped BillingReadsAndNeverWritesTest ledger row as ported.
- BudgetBurnView has no amount and no currency member (019 D-h). No amount, rate or currency in any log or span.
- Tcms.Billing references no module project: clients through IClientDirectory, roles through Tcms.Identity (D7).
- Over budget: split expenses (ExpenseService, ExpenseController, Expense) into B5b before B6, recorded in Decisions.
- No acceptance test drives listExpenses, recordExpense, deleteExpense, clearProjectBudget or listBudgets' clientId
  filter successfully (only the 403): cover them with your own tests.
- Gate a route with no {projectId} in its service (IProjectAccess.CanDoInCompanyAsync and the Java's 403 sentence), not
  RequirePermission (D15), as Tcms.Crm/ClientService does; a lost lock_version is ProblemResults.Stale, 409 (D16).
- IClientDirectory is real since B2 (ActiveClientsAsync, NamesOfAsync; Tcms.Crm answers it). A unit host that
  calls AddTcmsProject() substitutes it.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Billing.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests` (one red, D11), `dotnet test
tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~RateCardEndpoint|FullyQualifiedName~BudgetBurn|FullyQualifiedName~BillingMoneyBoundary"`
(11 BillingMoneyBoundary cases stay red on 501 until B6: the six refusal cases on /billing/summary and /invoices,
and Should_SendARequestForEveryBillingOperation_…, Should_HoldTimeLogAndNoMoneyKey_…,
Should_RefuseEveryMoneyScreen_…, Should_HideEveryAmount_…, Should_RefuseTheClientsBilling_…), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing."` (red only for the one B6 case),
the coverage floor over the
files B5 touched, from the repo root `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

Not in B5: invoices and the summaries (B6).

Commit: `feat(dotnet): rate cards, pricing, budgets, expenses (032 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B6 — Invoices, the client billing summary and the company billing summary (be-dotnet, be)

````
Depends on: B5
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B6 of docs/plans/032-dotnet-port-clients-staffing-time-billing.md: invoices from draft to
issue, and the two billing summaries — the last operations on the stub table.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-persistence.md.
3. The plan: §2 (the stub count), §3 (operations), §4 (B6's signals), D2, D3, D4, D5, D9, D10, D11, task B6, and
   "Close-out — every task". B5's As built (Money, ApprovedTimeFacts, PricingService, IssueSubjectFacts as built).
4. Q2's InvoiceLifecycleTests, ClientBillingSummaryTests, BillingMoneyBoundaryTests; Q1's As built for the cases left
   red for B6.
5. The Java, as you port each: backend/src/main/java/com/tcms/billing/InvoiceService, InvoiceNumbers,
   InvoiceRepository, ClientBillingService, BillingSummaryService, Invoice, InvoiceLine, InvoiceLineEntry,
   InvoiceStatus, ExcludedReason, InvoiceController, BillingSummaryController, ClientBillingController, the remaining
   repositories and records.

Deliverable: Q2's InvoiceLifecycleTests, ClientBillingSummaryTests and BillingMoneyBoundaryTests pass on .NET, and so
do the cases Q1 left red for B6. GET|POST /invoices, GET|DELETE /invoices/{invoiceId}, POST
/invoices/{invoiceId}/issue, GET /billing/summary and GET /clients/{clientId}/billing are ported and off the stub
table (InvoiceEndpoints, BillingSummaryEndpoints, ClientBillingEndpoints); ContractRouteTableTests reports no crm,
staffing, time or billing operation stubbed. Invoice numbers follow D4. Spans billing.invoice.draft,
billing.invoice.issue; metric tcms.billing.invoices.issued. Every billing ledger row and
BillingReadsAndNeverWritesTest's are non-pending.

Traps:
- A draft is computed on read and stored nowhere; lines and entries are written once, at issue, in one transaction
  with the total (the ck_invoice_* constraints hold the shape).
- D4: number INV-<UTC year of issuedAt>-<seq.ToString("000", InvariantCulture)>; seq = MAX(seq)+1 under RLS; flush
  before commit inside the try; on DbUpdateException whose inner PostgresException is 23505 on uq_invoice_seq or
  uq_invoice_number, one retry in a new scope and transaction; a second collision answers as
  InvoiceService.java:260-350 does.
- Lines group by project, scope, person, role and rate at two places; amount = rate × hours at two places HALF_UP;
  order by project name, rate descending, scope name (InvoiceService.java:540-625). Per-currency totals keyed as D3
  (SortedDictionary, the Java TreeMap's order). Unpriced and unapproved entries are the NOT_APPROVED/NO_RATE buckets.
- The client billing summary answers an Account Manager with no amounts (019 D-i) and refuses a caller without
  client:read.
- No acceptance test pins D4's year or GET /invoices' clientId filter (D14): cover both with your own tests.
  ClientBillingSummaryTests seed the month of the target's clock, so "today" comes from TimeProvider.
- Gate a route with no {projectId} in its service (IProjectAccess.CanDoInCompanyAsync and the Java's 403 sentence), not
  RequirePermission (D15), as Tcms.Crm/ClientService does; a lost lock_version is ProblemResults.Stale, 409 (D16).
- IClientDirectory.ContactsOfAsync (B2) answers the contract's ClientContact, by name.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Billing.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~ContractRouteTable"`, `dotnet test tests/Tcms.ArchitectureTests` (one red, D11), `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Billing."`, `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing."` (every Q1 case green
now), the coverage floor over the files B6 touched, from the repo root
`uv run scripts/dotnet-port/check.py --module crm,time,staffing,billing --strict`. Do not run the unfiltered suite.

Not in B6: demo data for these modules (033's seed-demo-data).

Commit: `feat(dotnet): invoices and billing summaries (032 B6)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B6
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/032-dotnet-port-clients-staffing-time-billing.md: run every test this
plan wrote once, fix what fails, prove the telemetry and the empty stub table, and file the plan.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: Status, §2 (the stub count table), §3, §4, task G1, every task's As built, Decisions from D8 on, and
   "Close-out — every task".
3. deploy/local/README.md (the stack and smoke.sh).

Deliverable: every test this plan wrote passes in one run, Awaits-* excepted, and the BothBackends tests pass against
Java as well; D11's red (ModuleStructureTests' Tcms.Billing fixture) is resolved with the user. Branch coverage ≥ 80% over the plan's hand-written src/
files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting,crm,staffing,time,billing
--strict` passes, and the BillingReadsAndNeverWritesTest, StaffingReadsNoTimeEntryTest and TimeWritesNoIssueFactTest
ledger rows are `ported`. ContractRouteTableTests reports 031's G1 stub count minus 56, which is 0. Whatever
`grep -rn 'Category("Awaits-' backend-dotnet/tests` prints is named in Status. The telemetry smoke finds every §4
signal. Status names what is built, what is unverified, and plan 033's starting facts (stub count, any Awaits-* left,
the Seed.cs methods for clients, time, staffing and billing, TcmsDecimal, check.py's per-module counts).

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting,crm,staffing,time,billing --strict
  awk -F'\t' '$1 ~ /BillingReadsAndNeverWritesTest|StaffingReadsNoTimeEntryTest|TimeWritesNoIssueFactTest/' backend-dotnet/port/ledger.tsv   (→ ported ×3)
  grep -rn 'Category("Awaits-' backend-dotnet/tests   (→ expected empty; anything printed goes into Status)
  cd backend-dotnet && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  one `dotnet test tests/Tcms.<P>` per project: ArchitectureTests Http.UnitTests Server.UnitTests Crm.UnitTests
    Time.UnitTests Staffing.UnitTests Billing.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.|FullyQualifiedName~.Billing.)&TestCategory!~Awaits"
  (cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.|FullyQualifiedName~.Billing.)&TestCategory=BothBackends"
  git diff --name-only --diff-filter=d b026a6d0 HEAD -- backend-dotnet/src
    → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
  docker compose -f ../deploy/local/docker-compose.yml up -d
  OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.|FullyQualifiedName~.Billing."
  ../deploy/local/smoke.sh <a trace id from that run> tcms.time.entries.logged tcms.time.timesheets.decided tcms.staffing.allocation.conflicts tcms.billing.invoices.issued
  docker compose -f ../deploy/local/docker-compose.yml down -v
  docker compose down (with -v and the .env removed only if this run created them)

Traps:
- If ContractRouteTableTests is not at 0, name each remaining operation and the plan whose module owns it in Status
  for 033; never port another plan's module here.
- The fix loop: reproduce each failure with the narrowest filter, fix it, rerun only what failed, then the whole
  set once to close. A failure that moves between runs is an isolation defect fixed in the harness, never retried.
- A Q test you believe wrong stays red as a dated D<n>; resolve it with the user, never by editing it.
- `dotnet test` takes one project per call (MSB1008). Run no other plan's tests.

Filing duty: G1 is the last task (Documentation task: none). When its prompt block is deleted, it files the plan.

Commit: `chore(dotnet): 032 gated whole (032 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
