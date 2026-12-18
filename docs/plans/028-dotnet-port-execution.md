# 028 — .NET port: execution — plan (2026-12-16)

**Goal:** Port the Java module `execution` (`backend/src/main/java/com/tcms/execution/`, 10,237 lines of code, and
its tests, 14,782) to `backend-dotnet/src/Tcms.Execution`. When it lands, the .NET backend answers for real for test
plans, runs, recorded results, evidence, defect links, plan statistics, case and suite history, CI result
ingestion with its report parsers and automation mappings, and run schedules fired by a per-company job. Every one
of the 38 operations the module owns is ported, and none is left on the `501` stub.

**Status:** B1 and Q1–Q5 landed (2026-12-18). B1: `Tcms.Execution`, its 12 scaffolded tables and its unit test
project exist and are wired into the host. Q1: the five plan test classes. Q2: the run, run-clone and bulk-assignment
test classes (108 tests). Q3: the recording, evidence and defect-link classes (137 tests, 3 of them `Awaits-029`).
Q4: statistics, case and suite history (97 tests), the sort-key schema test (9, green on .NET), the suite-scope
agreement (4) and the rollup agreement (12, `Awaits-031`), with `IPlanStatistics`, `ISuiteHistory` and `ICaseFacts`
declared as throwing stubs. Q5: ingestion (57), run-schedule CRUD (31) and firing (15) tests, with
`IRunScheduleFiring` declared as a throwing stub; on .NET they are red on `501`, only the 12 anonymous `401`s green.
Java `.Execution.&BothBackends` is 566/566. No behaviour and no operation is ported yet: all 38 are still on the `501`
stub. Built and unverified: the firing tests' due read has never run on either backend. Next: B2, then every task one
after another. 027's facts that change this plan are D9–D17 (read them before a block's older wording), D20 moves one
Q3 test from B5 to B7, D23 says how Q4's timelines are written and D24 how Q5 posts and fires. The Java backend at `1564e33d` and its tests are the specification. No task here edits it.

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

Read in the code on 2026-12-16 at `4c1a4924`. Sizes are lines of code from `backend-dotnet/port/java-inventory.tsv`
(comments, blanks and imports stripped). Operations are from `backend-dotnet/port/endpoint-map.tsv`, queries from
`backend-dotnet/port/queries.tsv`.

| Need | Today | Gap |
|---|---|---|
| The module's 12 tables mapped in house style | `automation_key_mapping`, `configuration`, `defect_link`, `evidence`, `ingestion_job`, `plan_scope_item`, `run_schedule`, `step_result`, `test_execution`, `test_plan`, `test_plan_version`, `test_run` exist in `db/migrations/`; none is scaffolded. The template makes every `lock_version` a concurrency token (`tools/Tcms.Scaffold/CodeTemplates/EFCore/EntityTypeConfiguration.t4:107`). The Java maps `@Version` on `TestPlan`, `TestExecution` and `RunSchedule` only, and leaves it off `TestRun` (`TestRun.java:59`) and `StepOutcome` (`StepOutcome.java:24`) on purpose | B1 (D6) |
| `Tcms.Execution` as a module project | No project; it may reference the foundation only (`Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`, `Tcms.Identity`, `Tcms.Project`, 025 D8, 026 D6) | B1 |
| Plans: create, read, scope, versions; the shared case reads | `PlanCreateService`, `PlanService`, `PlanEdit`, `PlanScope`, `PlanCriteria`, `TestPlan`, `TestPlanVersion`, `PlanVersions`; `CaseFacts` (558, 18 native queries over `repository`'s tables) | Q1, B2 |
| Plans in review: the subject directory and the run-gate impact | `PlanReviewSubjects` (implements `project.ReviewSubjectDirectory`), `PlanRunGateImpact` (implements `project.ReviewImpactSource`); on .NET both resolve as `IEnumerable<T>` with no execution member (026 B8), and 026's plan-subject review tests are `Awaits-028` | Q1, B2 |
| Plan edit, status, clone, archive, delete | `PlanUpdateService`, `PlanStatusService` (calls `project.ReviewService`), `PlanCloneService`, `PlanArchiveService`, `PlanDeleteService`, `PlanController` | Q1, B3 |
| Runs: create (approval gate), clone, status, configurations | `RunCreateService` (231), `RunCloneService`, `RunStatusService` (records `execution.run_completed`), `RunService`, `TestRun`, `RunEdit`, `ApprovalGating`, `ConfigurationService` | Q2, B4 |
| Recording results, steps, assignment, bulk assignment | `ExecutionService` (records the coalesced `execution.results_changed`), `ExecutionAssignmentService`, `ExecutionBulkAssignService`, `TestExecution`, `StepOutcome`, `ExecutionPeople` | Q2, Q3, B5 |
| Evidence uploads and defect links | `EvidenceService`/`EvidenceController` (multipart, `storage.AttachmentStore`), `DefectLinkService` (asks `project.TrackerBindingDirectory`), `TrackerDefectLinkBackstop` (an outbox handler for `integration.tracker_issue_created`) | Q3, B6 |
| Plan statistics, case history, suite history | `PlanStatisticsService` (429), `CaseHistoryService` (310), `SuiteHistoryService`, `PlanListStatistics`, `RollupFacts` (reads `reporting`'s `execution_fact` and `suite_run_summary`) | Q4, B7 |
| CI ingestion, report parsers, automation mappings | `IngestionService` (387, raw report into `storage.RawReportStore`), `IngestionReadService`, four parsers over `ReportXml`/`ReportJson` (JUnit, TestNG, Allure, Cucumber), `AutomationMappingService`, `AutomationMatcher` | Q5, B8 |
| Run schedules and the job that fires them | `RunScheduleService`, `RunScheduleFiringService`, `CronSchedule` (Spring's six-field `CronExpression`), `RunScheduleScheduler` (`@Scheduled`, initial delay 3 min, every 1 min, per company) | Q5, B9 |
| One `Idempotency-Key` cap that agrees with the contract | `config/IdempotencyKeyCapTest` (source-text check; 026 §3 gives it to this plan); `PlanCreateService:61`, `RunCreateService:116`, `IngestionEdit:38` each declare `MAX_IDEMPOTENCY_KEY = 200`; `openapi.yaml` `IdempotencyKey` `maxLength` | B2 (D5) |
| Every Java type of the module accounted for | `ledger.tsv`: `execution` 444 rows (440 `pending`, 4 `generated`); `com.tcms.config.IdempotencyKeyCapTest` `pending` | every task; G1 `--strict` |

## 2. Where this plan sits

The rewrite's plans run strictly one after another: 025 (filed) foundation · 026 auth, identity, project,
provisioning · 027 repository · **028 execution** · 029 documentation and integration · 030 tracker and work · 031
reporting · 032 crm, staffing, time, billing · 033 seeding, contract tests, parity and cutover. Each starts only
after the one above it is filed, because all of them share one solution and one build tree.

**This plan follows 026's rules, by reference, not restated:**

- **The Awaits rule** (026 §2, 026 D3). A test whose subject a later plan ports carries
  `[Category("Awaits-0NN")]`, the plan that ports the subject. Gates here filter with `TestCategory!~Awaits`. The
  plan named in the category removes the category in its first `Q` task; that removal is the only edit a later plan
  makes to an earlier plan's acceptance test.
- **What this plan removes:** every `[Category("Awaits-028")]` in `backend-dotnet/tests/`, found by
  ~~`grep -rln 'Awaits-028' backend-dotnet/tests`~~ → superseded by D15:
  `grep -rnE 'Awaits-028|Awaits028' backend-dotnet/tests` (computed, never listed by hand). 026 Q6 wrote the
  plan-subject review tests with it, most through a `const Awaits028`. Q1 removes them all.
- **What this plan creates:** `Awaits-029` (a defect link naming a tracker binding needs
  `integration/tracker/TrackerBindings`) and `Awaits-031` (the rollup agreement needs `reporting`'s refresh
  services). §3 lists them.
- **027 as a dependency:** this plan assumes 027 ported all of `repository` (cases, suites, attachments, the
  suite-membership resolution) and moved the storage-root probe to start-up with the three `Storage:*` roots set in
  the harness (025 D37). It depends on nothing else inside 027.

## 3. What this plan ports

| .NET project | Java | Main | Tests (Java) | Tables |
|---|---|---|---|---|
| `src/Tcms.Execution` (module) | `execution` | 10,237 | 14,125 integration (19 classes) + 657 unit (8 classes) | the 12 of §1 |
| `tests/Tcms.Execution.UnitTests` | the 8 unit classes | — | 657 | — |
| `tests/Tcms.Server.UnitTests` | `config/IdempotencyKeyCapTest` | — | 192 lines | — |

**The Java tests, classified** (integration = `extends IntegrationTestBase`; the code lines are the inventory's):

| Java class | Lines | Kind | .NET home | Task | Target |
|---|---|---|---|---|---|
| `PlanCreateEndpointTest` | 758 | integration | `Execution/PlanCreateEndpointTests` | Q1 → B2 | BothBackends |
| `PlanUpdateEndpointTest` | 991 | integration | `Execution/PlanUpdateEndpointTests` | Q1 → B3 | BothBackends |
| `PlanLifecycleEndpointTest` | 655 | integration | `Execution/PlanLifecycleEndpointTests` | Q1 → B3 | BothBackends |
| `PlanCloneEndpointTest` | 604 | integration | `Execution/PlanCloneEndpointTests` | Q1 → B3 | BothBackends |
| `PlanScopeConstraintTest` | 168 | integration (schema only) | `Execution/PlanScopeConstraintTests` | Q1 | DotnetOnly, green at Q1 |
| `RunCreateEndpointTest` | 1,327 | integration | `Execution/RunCreateEndpointTests` | Q2 → B4 | BothBackends |
| `RunCloneEndpointTest` | 901 | integration | `Execution/RunCloneEndpointTests` | Q2 → B4 | BothBackends |
| `ExecutionBulkAssignTest` | 659 | integration | `Execution/ExecutionBulkAssignTests` | Q2 → B5 | BothBackends |
| `ExecutionEndpointTest` | 2,167 | integration, 14 nested classes | `Execution/ExecutionEndpointTests` (nested fixtures keep the Java names) | Q3 → B5; `EvidenceAttachment`, `DefectLinks` → B6 | BothBackends; defect links naming a binding `Awaits-029` |
| `ExecutionDurationTest` | 351 | integration | `Execution/ExecutionDurationTests` | Q3 → B5 | BothBackends |
| `PlanStatisticsEndpointTest` | 974 | integration | `Execution/PlanStatisticsEndpointTests` | Q4 → B7 | BothBackends |
| `CaseHistoryEndpointTest` | 733 | integration | `Execution/CaseHistoryEndpointTests` | Q4 → B7 | BothBackends |
| `SuiteHistoryEndpointTest` | 674 | integration | `Execution/SuiteHistoryEndpointTests` | Q4 → B7 | BothBackends |
| `RollupAgreementTest` | 483 | integration, drives `reporting` services | `Execution/RollupAgreementTests` | Q4 → G1 of 031 | DotnetOnly, `Awaits-031` |
| `SuiteScopeAgreementTest` | 175 | integration, `CaseFacts` vs `repository.SuiteMembership` | `Execution/SuiteScopeAgreementTests` | Q4 → B2 | DotnetOnly |
| `ReleaseSortKeyOrderingTest` | 170 | integration (schema only) | `Execution/ReleaseSortKeyOrderingTests` | Q4 | DotnetOnly, green at Q4 |
| `IngestionEndpointTest` | 983 | integration (API-token caller) | `Execution/IngestionEndpointTests` | Q5 → B8 | BothBackends |
| `RunScheduleEndpointTest` | 712 | integration | `Execution/RunScheduleEndpointTests` | Q5 → B9 | BothBackends |
| `RunScheduleFiringTest` | 640 | integration, drives `RunScheduleFiringService` | `Execution/RunScheduleFiringTests` | Q5 → B9 | HTTP parts BothBackends; firing DotnetOnly |
| `PlanScopeTest` | 116 | unit | `Tcms.Execution.UnitTests` | B2 | — |
| `ApprovalGatingTest` | 31 | unit | `Tcms.Execution.UnitTests` | B4 | — |
| `RunCompletedPayloadTest` | 52 | unit | `Tcms.Execution.UnitTests` | B4 | — |
| `PeopleResolutionNullKeyTest` | 20 | unit | `Tcms.Execution.UnitTests` | B5 | — |
| `TrackerIssueCreatedPayloadTest` | 66 | unit | `Tcms.Execution.UnitTests` | B6 | — |
| `ReportParserTest` | 238 | unit | `Tcms.Execution.UnitTests` | B8 | — |
| `AutomationKeysTest` | 44 | unit (subject `api/AutomationKeys`, ported 025 as `Tcms.Http.AutomationKeys`; fixture `backend/src/test/resources/gherkin/import/report.json`) | `Tcms.Execution.UnitTests` | B8 | — |
| `CronScheduleTest` | 90 | unit | `Tcms.Execution.UnitTests` | B9 | — |
| `config/IdempotencyKeyCapTest` | 192 | unit (source text) | `Tcms.Server.UnitTests/IdempotencyKeyCapTests` | B2 | — |

**The 38 operations, each owned by exactly one `B` task:**

| Task | Operations |
|---|---|
| B2 (3) | `GET /projects/{projectId}/plans`, `POST /projects/{projectId}/plans`, `GET /projects/{projectId}/plans/{planId}` |
| B3 (5) | `PATCH /projects/{projectId}/plans/{planId}` (`updatePlan`), `DELETE …/plans/{planId}` (`deletePlan`), `POST …/plans/{planId}/clone`, `PUT …/plans/{planId}/status` (`setPlanStatus`), `PUT …/plans/{planId}/archive` (`setPlanArchived`) |
| B4 (6) | `GET /projects/{projectId}/runs`, `POST …/runs`, `GET …/runs/{runId}`, `POST …/runs/{runId}/clone`, `PUT …/runs/{runId}/status` (`setRunStatus`), `GET /projects/{projectId}/configurations` |
| B5 (4) | `GET …/runs/{runId}/executions/{executionId}`, `PATCH …/runs/{runId}/executions/{executionId}`, `PUT …/executions/{executionId}/assignee`, `POST …/runs/{runId}/executions/bulk` (`bulkAssignExecutions`) |
| B6 (5) | `POST …/executions/{executionId}/evidence` (`attachEvidence`), `DELETE …/evidence/{evidenceId}` (`deleteEvidence`), `GET …/evidence/{evidenceId}/content` (`downloadEvidence`), `POST …/executions/{executionId}/defects` (`linkDefect`), `DELETE …/defects/{linkId}` (`unlinkDefect`) |
| B7 (3) | `GET /projects/{projectId}/plans/{planId}/statistics`, `GET /projects/{projectId}/cases/{caseId}/history`, `GET /projects/{projectId}/suites/{suiteId}/history` |
| B8 (7) | `GET /projects/{projectId}/ingestions` (`listIngestions`), `POST …/ingestions` (`ingestResults`), `GET …/ingestions/{jobId}` (`getIngestion`), `GET …/ingestions/{jobId}/report` (`downloadIngestionReport`), `GET /projects/{projectId}/automation-mappings` (`listAutomationMappings`), `POST …/automation-mappings` (`confirmAutomationMapping`), `DELETE …/automation-mappings/{mappingId}` (`deleteAutomationMapping`) |
| B9 (5) | `GET /projects/{projectId}/run-schedules` (`listRunSchedules`), `POST …/run-schedules` (`createRunSchedule`), `GET …/run-schedules/{scheduleId}` (`getRunSchedule`), `PUT …/run-schedules/{scheduleId}` (`updateRunSchedule`), `DELETE …/run-schedules/{scheduleId}` (`deleteRunSchedule`) |

The endpoint map's `java_only` section has no `execution` row.

**The ports this plan touches** (the 026 §3 shape: directories resolve as `IEnumerable<T>`; single-valued ones have
a `Pending<T>` that throws `NotImplementedException("<plan>")` until the porting plan replaces the registration):

| Interface | Declared in | Implementer | Plan | What 028 does |
|---|---|---|---|---|
| `IReviewSubjectDirectory` | `Tcms.Project` (026) | `execution/PlanReviewSubjects` | **028** | B2 registers `PlanReviewSubjects` in the enumerable |
| `IReviewImpactSource` | `Tcms.Project` (026) | `execution/PlanRunGateImpact` | **028** | B2 registers `PlanRunGateImpact` in the enumerable |
| `ITrackerBindingDirectory` | `Tcms.Project` (026) | `integration/tracker/TrackerBindings` | 029 | Stays `PendingTrackerBindingDirectory` (026 B8). `DefectLinkService` calls it only when a link names a `bindingId` (`DefectLinkService.java:198-202`); those tests are `Awaits-029` |
| `IPeopleDirectory`, `IProjectAccess`, the authorship gate behind `ProjectService#writeGrantedByAuthorship` | `Tcms.Project` / `Tcms.Identity` (026) | 026 | 026 | Used as 026 left them |
| `IReportParser` | `Tcms.Execution` (B8) | `JUnitReportParser`, `TestNgReportParser`, `AllureReportParser`, `CucumberReportParser` | **028** | B8 resolves `IEnumerable<IReportParser>`, one per `ReportFormat` |
| Outbox handler for `integration.tracker_issue_created` | `Tcms.Execution` | `TrackerDefectLinkBackstop` | **028** (producer `integration/tracker/TrackerIssueService`, 029) | B6 registers it with `AddOutboxHandler<TEvent, THandler>(OutboxEvents.TrackerIssueCreated)` (025 D36). Its tests record the event directly (DotnetOnly), so they await nothing |
| Events produced: `execution.results_changed` (coalesced), `execution.run_completed` | `Tcms.Tenancy.OutboxEvents` | consumers `repository/HealthRecomputeOnResultsChanged` (027), `reporting/FactRefreshOnResultsChanged` (031), `integration/RunCompletedNotifier` (029) | 027/029/031 | Recorded as the Java records them. Until 029 a `run_completed` row is parked `DEAD` by the dispatcher ("No handler claims the event type", `OutboxDispatcher.cs:137-140`), as the Java does; a test asserts the recorded row, never its delivery |
| `reporting`'s refresh of `execution_fact` and `suite_run_summary` | — (Java `reporting/ExecutionFactRefreshService`, `RollupRefreshService`) | 031 | 031 | `RollupFacts` reads the two tables, and a cold rollup falls back to the live path. `RollupAgreementTests` drives the refresh through `Harness/ReportingRollupBinding` (D7), `Awaits-031` |

No interface declared in `execution` is implemented by a later module: the only non-repository interface in the
package is `ReportParser`, and its four implementers are all in `execution`
(`grep -rlE "implements[^{]*\bReportParser\b" backend/src/main/java/com/tcms`).

## 4. Telemetry

026 §4's scheme, unchanged: one `ActivitySource` and one `Meter` named `Tcms.Execution` from
`TcmsTelemetry.For("Execution")`; span names `execution.<op>` in snake case; metric names `tcms.execution.<thing>`
with a unit. Spans may carry `tcms.company.id`, `tcms.project.id`, `tcms.user.id`. **Metrics never carry an id**,
only the bounded attributes named below. No case title, comment, report body, file name, external defect key or
URL goes into any attribute or log message.

Signals named by this plan's tasks (G1's telemetry smoke checks each):

| Task | Spans | Metrics |
|---|---|---|
| B2 | `execution.plan.create` | — |
| B4 | `execution.run.create`, `execution.run.status` | `tcms.execution.runs.created` (`{run}`, `source` = `manual`\|`ingested`\|`scheduled`), `tcms.execution.runs.closed` (`{run}`, `status` = `completed`\|`aborted`) |
| B5 | `execution.result.record` | `tcms.execution.results.recorded` (`{result}`, `source` = `manual`\|`ingested`) |
| B6 | `execution.evidence.attach` | `tcms.execution.evidence.size` (histogram, `By`) |
| B7 | `execution.plan.statistics` | — |
| B8 | `execution.ingestion.ingest`, `execution.report.parse` | `tcms.execution.ingestion.jobs` (`{job}`, `format` = `junit`\|`testng`\|`allure`\|`cucumber`, `outcome` = `completed`\|`failed`\|`replayed`), `tcms.execution.ingestion.unmatched` (`{test}`) |
| B9 | `execution.schedule.fire` (one per schedule, inside 026 O2's `job.company`) | `tcms.execution.schedule.fired` (`{run}`, `outcome` = `fired`\|`failed`) |

## 5. How execution is built

Every task follows 025 §3's method, as 026 §5 applies it: scaffold the tables, have `Q` tasks port the Java
integration tests, then `B` tasks port the code, add unit tests, take their operations off the stub table and move
their ledger rows.

- **Authentication and permissions are 026's** (026 §5). Every endpoint maps into `app.MapGroup(TcmsApp.ApiPrefix)`
  before `MapContractStubs`, ~~and checks a permission with `RequirePermission("<permission>")` as B3 of 026 built
  it~~ → superseded by D10: the services gate through a module-owned scope over `IProjectAccess`, the permission names
  exactly as the Java's `ProjectService` calls (roles spec §A3). Code checks permissions, never role names. The
  ingestion endpoint takes an API-token caller (026 B3's `ApiTokenHandler`).
- **One endpoint class per Java controller** (025 D9): `PlanEndpoints`, `RunEndpoints`, `EvidenceEndpoints`,
  `DefectLinkEndpoints`, `ConfigurationEndpoints`, `CaseHistoryEndpoints`, `SuiteHistoryEndpoints`,
  `IngestionEndpoints`, `AutomationMappingEndpoints`, `RunScheduleEndpoints`. Where two tasks build one Java
  controller's operations (`PlanController` B2/B3/B7, `RunController` B4/B5), the later task adds to the class the
  earlier one created.
- **Reads of other modules' tables are SQL, never a project reference** (D8). `CaseFacts`, `RollupFacts` and
  `PlanListStatistics` read `repository`'s and `reporting`'s tables through native SQL in the Java. They port as
  `Database.SqlQueryRaw<T>`/`FromSql` with the SQL text kept and its Java `file:line` in a comment
  (`queries.tsv` module `execution`: 25 native rows). The 30 JPQL repository queries port as LINQ.
- **Uploads** (`EvidenceEndpoints` attach) take multipart with `.WithUploadLimits(options)` (025 D37), the
  `StorageOptions` the host already binds, and the storage roots as 027 left them. Evidence bytes go through
  `IAttachmentStore` (the Java `AttachmentStore`) under `BlobUpload.Key(company, executionId, ids)`. The raw CI
  report goes through `IRawReportStore`. `execution` uses no `IReportStore`: the Java `ReportStore` callers are
  `reporting` and `provisioning`.
- **Optimistic locks are where the Java put them** (D6): `TestPlan`, `TestExecution`, `RunSchedule` answer `409` on
  a stale `lockVersion`; `TestRun` and `StepOutcome` have the column and no token.
- **Events** are recorded on the caller's unit of work with `IOutbox.Record` and `RecordCoalescedAsync`
  (025 D25, D36), with the Java payload member names kept, because the consumer reads them into its own type.
- **The run-schedule job** is a hosted service over `CompanyJobScope.ForEachCompanyAsync` (D4); cron parsing is
  Cronos (D3); `CronScheduleTest`'s literals are the spec.
- **Report parsing** is `System.Xml` hardened as the Java's `ReportXml`, and `System.Text.Json` (D2).
- **Each Java test class is one .NET class citing it** (025 D10). `DotnetOnly` tests that drive a service are
  written against an interface declared in `src/Tcms.Execution` with a `Pending*` implementation throwing
  `NotImplementedException("B<n>")`, which the named `B` task replaces (the 026 Q1 pattern).
- **A bound test that reaches an operation a later `B` task builds** is red on that operation's `501`. The task
  names it in `As built`, and the task that builds the operation runs it green. Such a test is never edited.

**What a halfway stop leaves:** each landed task's tests and coverage are green over its own files. The whole
suite has not run, and the acceptance tests written by `Q` tasks have not run together until G1.

## Decisions

**D1 — 027's facts win over this plan's blocks (026 D1, applied).** All eight porting plans were written on
2026-12-16, before 027 ran. B1 reads 027's `Status:` starting facts and its `Decisions` first. Where they contradict a
block here — a harness name, the stub count, the storage-root probe, a scaffold-template rule, how 027 spelled its
idempotency cap — they win. The difference is recorded as a dated `D<n>` in this plan, and the blocks below are
rewritten in place.

**D2 — The four report parsers port onto `System.Xml` and `System.Text.Json`, hardened as the Java's `ReportXml`.**

| Option | Verdict | Why |
|---|---|---|
| A NuGet test-report library (a JUnit/TRX reader) | rejected | None covers the four formats the contract names (`ReportFormat`: JUNIT, TESTNG, ALLURE, CUCUMBER); each would read its dialect its own way, and `ReportParserTest`'s literals pin the Java's reading (class/name joining, skipped vs. failed, durations) |
| `XmlDocument`/`XDocument` with default settings | rejected | DTDs on and a resolver set is the XXE surface `ReportXml` closes |
| `XmlReader` with `DtdProcessing.Prohibit`, `XmlResolver = null`, into `XDocument`; `JsonDocument` for Allure and Cucumber | **chosen** | The framework's own parsers, no dependency, the same refusals as `ReportXml.parse`: a DOCTYPE is a malformed report (`400`, the Java's message), never an empty one that ingests zero tests |

A report that is not well-formed is the Java's `MalformedReportException` path, answered as the Java answers it. A
parser misconfiguration is a `500`, never "malformed" (`ReportXml.java`'s `ParserConfigurationException` branch).

**D3 — Cron expressions are parsed by Cronos, six fields with seconds, pinned in `Directory.Packages.props`.** The
Java parses with Spring's `CronExpression`: six fields, seconds first, and `0 7 * * MON-FRI` (five fields) is
refused. `CronScheduleTest` is the spec, ported literal for literal.

| Option | Verdict | Why |
|---|---|---|
| Port Spring's `CronExpression` by hand | rejected | Several hundred lines of field parsing and calendar arithmetic, re-derived and maintained here to read one column |
| NCrontab | rejected | Five or six fields, but no `L`, `W` or `#`, which Spring accepts; an expression the Java stored would be refused |
| Quartz.NET `CronExpression` | rejected | A seventh (year) field, and `?` is required in day-of-month or day-of-week: `0 0 7 * * MON-FRI`, the Java test's own fixture, does not parse. It also brings a scheduler nobody uses |
| Cronos with `CronFormat.IncludeSeconds` | **chosen** | Seconds-first six fields, `L`/`W`/`#`/`?`, occurrences computed in a `TimeZoneInfo` (the zone arithmetic `CronSchedule.nextAfter` exists for), and `null` for an expression that never fires (`0 0 3 30 2 *`), which is the Java's empty answer |

What B9 must check, not assume: Cronos's reading of a daylight-saving gap and overlap, and of a day-of-month and a
day-of-week both restricted, against `CronScheduleTest` and Spring's documented reading. A difference is a dated
`D<n>` with both readings and a unit test pinning the one kept. Zone ids are resolved with
`TimeZoneInfo.FindSystemTimeZoneById` (IANA ids on every platform since .NET 6). `ZoneId.of` also accepts forms such
as `+02:00`; where `CronScheduleTest` asserts such a form, the port keeps it, else it is a `D<n>`.
`MAX_EXPRESSION = 100` is checked before the parse, as in the Java.

**D4 — The run-schedule poller is a `BackgroundService` over `CompanyJobScope.ForEachCompanyAsync`.** It runs on
`TimeProvider` with the Java's timing: first pass 3 minutes after start, then every minute
(`RunScheduleScheduler.java`'s `initialDelayString = "PT3M"`, `fixedDelayString = "PT1M"`). It is switched by
`Tcms:RunSchedule:Enabled`, default `true` (the Java's `tcms.run-schedule.enabled`, `matchIfMissing = true`). The
integration host sets it `false`, and `RunScheduleFiringTests` drives the firing directly.

| Option | Verdict | Why |
|---|---|---|
| Quartz.NET or Hangfire | rejected | A second scheduler and store, and neither gets a company except through `CompanyJobScope`, the only way a job gets one (025 D36) |
| `BackgroundService` + `PeriodicTimer` on `TimeProvider`, per company through `ForEachCompanyAsync` | **chosen** | Inherits the per-company catch and the `job.company` span (026 O2); the due schedules are read inside the company, and each fires by id in its own unit of work, as the Java re-reads by id |

**D5 — The `Idempotency-Key` cap stays one copy per service, and `IdempotencyKeyCapTests` checks every copy against
the contract.** The Java test pins 12 declarations of `MAX_IDEMPOTENCY_KEY = 200` across four modules, and refuses a
shared constant because no foundation module should carry it (its header).

| Option | Verdict | Why |
|---|---|---|
| Port as is, with the count pinned | rejected | At 028 only the `repository` and `execution` copies exist. The count would be edited by 029, 030 and 031 in turn, and a number every plan edits pins nothing |
| One shared constant in `Tcms.Http` | rejected | Edits 027's landed services to save three declarations, and reverses the Java's recorded trade without a new reason |
| Per-service `const int MaxIdempotencyKey`, checked from the source text | **chosen** | Three checks, all computed. (1) Every `MaxIdempotencyKey` declaration under `backend-dotnet/src/` is 200. (2) 200 is `openapi.yaml`'s `IdempotencyKey` `maxLength`. (3) Every `src/` file that reads the `Idempotency-Key` header declares one. Check (3) replaces the pinned count and stays true as 029–031 add theirs. The pinned count returns in 033, when every module is present |

If 027 spelled its constant differently, B2 renames 027's declarations to `MaxIdempotencyKey`. That is a rename the
compiler checks, recorded in B2's `As built`.

**D6 — `test_run` and `step_result` scaffold without a concurrency token, through a template exception list.** The
template maps every `lock_version` column to `.IsConcurrencyToken()`. The Java maps `@Version` on `TestPlan`,
`TestExecution` and `RunSchedule`, and leaves it off `TestRun` (`TestRun.java:59-95`: a version would turn the
most-used write into a `409`) and `StepOutcome` (`StepOutcome.java:24`).

| Option | Verdict | Why |
|---|---|---|
| Keep the token on all five | rejected | A behaviour change: a concurrent result on one run would answer `409` where the Java succeeds |
| Hand-edit the two scaffolded configurations | rejected | `scaffold.sh` overwrites them, and the files say they must not be edited (025 D16) |
| Clear the token in a module model customization after scaffolding | rejected | A second place that says what a column means, which the next scaffold run does not see |
| A table list in `tools/Tcms.Scaffold` (beside `TcmsPluralizer.JavaNames`) whose `lock_version` is not a token | **chosen** | One rule, applied by the template, pinned by a `ScaffoldedMappingTests` case per table. If 027 already added such a list, B1 adds the two tables to it |

**D7 — `RollupAgreementTests` reaches `reporting`'s unbuilt refresh through `Harness/ReportingRollupBinding`, which
031 binds (025 D32's pattern).** The Java test calls `ExecutionFactRefreshService` and `RollupRefreshService`.
Neither type exists on .NET until 031, and a test naming a type that does not exist does not compile.
`ReportingRollupBinding.RefreshFactsAsync(scope, ct)` and `RefreshRollupsAsync(scope, ct)` throw
`NotImplementedException("031")`. The class is `Awaits-031`. 031 replaces the bodies and removes the category; the
test file is not edited.

**D8 — `execution` reads `repository`'s tables through `CaseFacts`' SQL, never through a `Tcms.Repository`
reference.** The Java `execution` imports nothing from `repository` (one test import, `SuiteMembership`, in
`SuiteScopeAgreementTest`). It reads cases, versions, statuses and suite membership with native SQL in `CaseFacts`.
`Tcms.Repository` is not a foundation project (025 D8), so the .NET keeps that shape. `SuiteScopeAgreementTests`
is the check that the two resolutions agree. The test project may reference `Tcms.Repository`; `src/` may not.

**D9 — The registration method is `AddTcmsExecution()`, not `AddExecution()` (B1, 2026-12-18; 027 D11).** Reading 1: the
name this plan wrote. Reading 2, **chosen**: every module's is `AddTcms<Module>()`, and the codebase wins where it is
consistent.

**D10 — `execution` gates through its own scope over `IProjectAccess`, not `RequirePermission` (B1, 2026-12-18; 027
D23 (2), D24 (3), D25 (5)).** Reading 1: §5 as written, each endpoint declares `RequirePermission`. Its 403 names the
permission key, which the Java never did and 027's tests forbid, and it turns the Java's bodiless `404` on an
unreachable project into a `403`. Reading 2, **chosen**: the Java controllers carry no `@PreAuthorize`; the services
ask `ProjectService` (`readVisible` 15 calls, `writeGranted` 19, `holds` 2, `readGranted`, `writeGrantedByAuthorship`,
`writeGrantedOnTarget` 1 each). The .NET port is one internal `ProjectScope` in `Tcms.Execution` over `IProjectAccess`
(`CanViewAsync`, `CanDoAsync`, `CanDoOnAuthoredAsync`, `CanDoOnScopeAsync`), shaped like
`Tcms.Repository/Suites/ProjectScope.cs`, which is internal to a module `execution` may not reference. A read on an
unreachable project is a bodiless `404`; a `403` names the action (`ProblemResults.Forbidden`), never the key. B2
creates it; B3–B9 reuse it.

**D11 — D5's third check counts per project, not per file (B1, 2026-12-18).** Reading 1: every `src/` file that reads
the `Idempotency-Key` header declares a cap. It fails on 027's landed code, where the endpoint file reads the header
(`SuiteEndpoints`, `CaseEndpoints.Write`, `AiProposalEndpoints`) and the service declares the cap
(`SuiteWriteService.cs:57`, `CaseCreateService.cs:57`, `ProposalFiling.cs:11`). Reading 2, **chosen**: in every `src/`
project, the `MaxIdempotencyKey` declarations number at least as many as the `*Endpoints*.cs` files that name
`"Idempotency-Key"`. It holds today (3 and 3) and matches `execution`'s Java (3 controllers, 3 caps). 027 already
spells the constant `public const int MaxIdempotencyKey = 200;`, so D5's rename does not happen.

**D12 — G1's coverage base is the merge of 027, `b53dc0cd` (B1, 2026-12-18; 027 D30).** Reading 1: the commit that added
this plan file (`00c77aab`), which predates the plans before this one, so it lists their files too. Reading 2,
**chosen**: `git diff --name-only b53dc0cd HEAD -- backend-dotnet/src`, minus `*.g.cs` and the scaffolded mappings.

**D13 — Two harness facts for every `Q` task (B1, 2026-12-18; 027 D13, D15, D16, D19).** (1) A test of an anonymous
caller's `401` passes on the .NET stub, because deny-by-default answers before the `501`. "Red on `501` and nothing
else" is read with that: keep the test, count it apart. (2) Seeds open through `Harness/Seed` (a partial class, one
`Seed.<Area>.cs` per area), which pools; a `new NpgsqlConnection(Suite.OwnerConnectionString)` per statement runs the
macOS ephemeral ports out.

**D14 — Q4 opens `SuiteMembership` to the integration tests with one `InternalsVisibleTo` (B1, 2026-12-18).** D8 says
the test project may reference `Tcms.Repository`. 027's port, `Tcms.Repository.Suites.SuiteMembership`, is `internal`
and no `src/` project names `Tcms.IntegrationTests`. Reading 1: compare through the suite endpoints, which is not the
Java's comparison (two resolutions of one union). Reading 2, **chosen**: Q4 adds
`<InternalsVisibleTo Include="Tcms.IntegrationTests" />` to `Tcms.Repository.csproj`.

**D15 — The plan-subject review tests are named by a constant, and they turn green at B3, not B2 (B1, 2026-12-18; the
reading of 027 D10).** (1) `grep -rln 'Awaits-028'` finds two files; the category is also `[Category(Awaits028)]` in
the other parts of `ReviewEndpointTests`. Q1 greps `Awaits-028|Awaits028` and removes the attributes and the constant.
(2) Those tests create a plan (B2) and then move or rename it (`ReviewFlow.MovePlanAsync`, `RenamePlanAsync`: B3).
Reading 1: B2's gate expects them green, which it cannot. Reading 2, **chosen**: at B2 the `ReviewSubjectRows` plan
rows pass, and a `ReviewEndpointTests` plan test may stay red on a B3 operation's `501`, named in B2's `As built`; B3's
gate runs `Review` green.

**D16 — The run-schedule job follows 027's case-health job (B1, 2026-12-18; 027 D29 (2), (4), (5)).**
`Tcms:RunSchedule:Enabled` is read when the job starts, not when services are registered: a factory host's `UseSetting`
may arrive too late for registration, and D4 has the integration host set it `false`. The `PeriodicTimer` is created in
`StartAsync`, because .NET 10 runs `ExecuteAsync` off the starting thread. `CompanyJobScope` is sealed and reads the
company list from a database, so the job calls it through a small internal interface that a `FakeTimeProvider` unit
test can fake.

**D17 — The evidence upload reads its form by hand, and the harness already sets the storage roots (B1, 2026-12-18; 027
D8, D26 (3)).** `IFormFile` binding runs antiforgery inference and answers an over-limit body with the framework's
envelope. B6 calls `Request.ReadFormAsync` inside the handler, maps `InvalidDataException` to
`ProblemResults.PayloadTooLarge`, and still applies `.WithUploadLimits(options)`, as
`CaseAttachmentEndpoints` does. `TcmsAppFactory` sets the three `Storage:*:Root` keys, so Q3 sets none.

**D18 — D6's table list lives in the template, not in a C# file beside `JavaNames` (B1, 2026-12-18).** Reading 1: a
class in `tools/Tcms.Scaffold`, which the T4 template would have to load by assembly reference. Reading 2, **chosen**:
`unversionedTables` in `tools/Tcms.Scaffold/CodeTemplates/EFCore/EntityTypeConfiguration.t4`, its one reader.

**D19 — Two Java tests of `RunCreateEndpointTest` change shape (Q2, 2026-12-18).** (1)
`blockedPlansAreNamedWhileTheGateIsOn` calls `PlanRunGateImpact` with hand-built `ReviewSettings`. Reading 1: a
`DotnetOnly` test of the .NET source, which would never be proven on Java. Reading 2, **chosen**: the same three
answers (gate off, gate on, cases approved) from `GET …/settings/review-impact` after `PUT …/settings`, proven on
Java. (2) `paymentsFilesNothing` reads the database alone and calls no operation, so it is green on the stub. Reading
1: keep it as a test and count it apart. Reading 2, **chosen**: it is a guard at the top of the suite-arm test, the
one test its fact protects.

**D20 — Three Q3 tests outside the two named fixtures cannot turn green at B5 (Q3, 2026-12-18).** B5's block reads
"`ExecutionEndpointTests` pass except `EvidenceAttachment` and `DefectLinks`". (1) Two `Lifecycle` tests attach
evidence to a closed run (`Should_Answer409_When_EvidenceIsAttachedToAClosedRun`,
`…_AndKeepTheFile_When_TheAuthorDeletesFromAClosedRun`): B6's operations. (2)
`Plans.Should_MeasurePassRateAndCoverageOverTheScope_…` reads `passRate` and `coverage` from the plan read, which
`PlanListStatistics` computes: B7's deliverable. Reading 1: B5 builds what they need, out of its cut. Reading 2,
**chosen**: B5's filter excludes all three, B6's excludes the `Plans` one, and B7's (which already runs
`ExecutionEndpoint` whole) turns it green. B2 serves both fields null until B7.

**D21 — Q3 seeds by SQL where the Java did, and the three repository-level races run over HTTP (Q3, 2026-12-18).**
(1) Reading 1: build each run through `POST /runs`, so every `ExecutionEndpointTests` red names B4's operation first.
Reading 2, **chosen**: `ExecutionSeeder` inserts the Java fixture's rows, so a test reaches only the operation it
asserts. `ExecutionDurationTests` creates its run through `POST /runs`, as the Java did. (2)
`aCloseIsNotErasedByALateStart`, `theStartAnswersOnce` and `closingDoesNotEraseAStartItNeverSaw` call the Java run
repository. Reading 1: `DotnetOnly` tests of the .NET source, never proven on Java. Reading 2, **chosen**: `RunRowLock`
holds the run's row from a second connection, the requests are sent, the test waits until they block on it and then
commits. Proven on Java (with a temporary throw for "answered without waiting", the three still passed).

**D22 — The backstop tests are `BothBackends`, not `DotnetOnly` (Q3, 2026-12-18; §3 said "record the event
directly").** Reading 1: call the .NET handler. Reading 2, **chosen**: `TrackerEventDelivery` writes the outbox row
and lets the target deliver it (the .NET dispatcher is driven once; Java's own poller is awaited), so the Java handler
proves the expectation. A test naming a binding only in the event payload carries no `Awaits-029`, because the handler
never asks the directory.

**D23 — Q4 writes its timelines through the real endpoints, not Q3's `ExecutionSeeder` (Q4, 2026-12-18).** Q4's
block named `ExecutionSeeder` for reuse. Reading 1: seed the runs and verdicts by SQL, as D21 did. Reading 2,
**chosen**: create plans, runs, results and the suite claim over HTTP and move their instants by SQL, as the Java did.
The reads under test render what the writers wrote (pinned versions, suite version marks, the recorder), and
`ExecutionSeeder`'s sheet is Q3's fixture, not these timelines. B7 runs after B2–B5, so every writer exists by then;
until then a .NET red may name a writer's `501` rather than the read's. `RollupAgreementTests` seeds by SQL
(`RollupSeeder`), as the Java did.

**D24 — Q5 posts reports with an API token, and fires schedules through a two-method seam (Q5, 2026-12-18).** (1)
Q5's block says "Ingestion posts as an API-token caller, as the Java does"; the Java posts with a session for the CI
account everywhere except its four attribution tests. Reading 1: a session, as the Java's code does. Reading 2,
**chosen**: every CI post carries the token's secret, the shape the deliverable names and a real CI job has;
`aSessionWriteNamesNoCredential` keeps the session post. Proven on Java. (2) Added over the Java: the 1 MiB report
cap from both sides (1,048,576 bytes accepted, one more refused), two-byte characters so a cap counted in characters
fails; and an anonymous `401` per operation (12). (3) The Java's nested `Tenancy` is `CrossCompany`: `Tenancy` in a
test name joins 025's `~Tenancy` filter. (4) `IRunScheduleFiring` carries the Java's `findDue` as well as `fire`, so
the due-read test has a subject. The Java's "no company context reads nothing" is the .NET instance scope: a scope
with no company at all throws before it reads (`CompanyContextMissingException`).

## Open questions

None.

## 6. Tasks

### B1 — `Tcms.Execution`, its tables and its unit test project

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `src/Tcms.Execution` exists with ~~`AddExecution()`~~ → `AddTcmsExecution()` (D9) called by `TcmsApp`, registering its assembly as
a model module. Its `.csproj` references only foundation projects. The 12 tables of §1 are scaffolded into
`src/Tcms.Execution/Persistence/` by `tools/scaffold.sh`. `test_run` and `step_result` carry no concurrency token
(D6), and `ScaffoldedMappingTests` pins both. `tests/Tcms.Execution.UnitTests` exists in `Tcms.slnx` with a
registration test. `SchemaModelTests` (025 Q2) and `Tcms.ArchitectureTests` stay green.
**Depends on:** — (027 filed; D1).
**Budget:** ~110k — floor 25k, `be-dotnet` skills 8k, 027 Status and Decisions 6k, plan §1 §3 §5 D1 D6 5k,
`be-dotnet.md` "Entities" and `tools/scaffold.sh`, `TcmsPluralizer.cs`, `EntityTypeConfiguration.t4` 8k, the 12 Java
entities read for names and lock boundaries (~1,200 lines) 14k, scaffold output read-back 10k, project and test
files 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, `tools/scaffold.sh` re-run leaves `git status`
clean for 027's and 026's modules, from the repo root `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

- Read 027's `Status:` and `Decisions` first (D1). Record every difference from this plan as a dated `D<n>`, and
  rewrite the affected blocks below in place.
- `tools/scaffold.sh Execution automation_key_mapping configuration defect_link evidence ingestion_job
  plan_scope_item run_schedule step_result test_execution test_plan test_plan_version test_run`.
- `step_result` → Java `StepOutcome`: a `TcmsPluralizer.JavaNames` row (025 D29). Every other table's singular is
  its Java name. `configuration` scaffolds `ConfigurationConfiguration.cs`, which is correct.
- D6: the no-token table list in `tools/Tcms.Scaffold`, read by `EntityTypeConfiguration.t4`; re-run every module's
  `scaffold.sh` line so the whole tree is regenerated by the same template.
- Ledger: the 12 entity rows → `scaffolded` with their `dotnet_type`.
- **Not in B1:** any behaviour on the entities, any endpoint (B2–B9).
- **As built (2026-12-18):** `backend-dotnet/src/Tcms.Execution` (references `Http`, `Tenancy`, `Storage`, `Identity`,
  `Project`; `ModuleRules.cs` row added) with `AddTcmsExecution()` (D9), called in `TcmsApp.cs` after
  `AddTcmsRepository`; `ProvisioningVerb` does not register it, as it does not register `Repository`. 12 entities and
  configurations scaffolded, all `ICompanyOwned`, no navigations; `step_result` → `StepOutcome`; no token on
  `test_run`/`step_result` (D18), token on `test_plan`, `test_execution`, `run_schedule`. `test_run.release_id` (V6) is
  mapped as `TestRun.ReleaseId`. Contract records `TestPlan`, `TestRun`, `TestExecution`, `Evidence`, `DefectLink`,
  `Configuration`, `IngestionJob`, `RunSchedule` share the entities' names: a file that uses both aliases one.
  Every other module's `scaffold.sh` line re-run with no diff. `tests/Tcms.Execution.UnitTests` (22 tests; breaking the
  token or the registration reddens them); `TcmsModelTests` lists the 12 tables. Gate: build 0 warnings, `format`
  clean, ArchitectureTests 37/37, Execution.UnitTests 22/22, `Schema` 85/85, `check.py` ok (`execution`: 428 pending,
  4 generated, 12 scaffolded); also Server.UnitTests 56/56. Coverage floor: B1 wrote no branch in `src/`.

### Q1 — Plans, proven against Java; the `Awaits-028` categories removed

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Execution/`, the intent of `PlanCreateEndpointTest`,
`PlanUpdateEndpointTest`, `PlanLifecycleEndpointTest`, `PlanCloneEndpointTest` and `PlanScopeConstraintTest` is
ported, one .NET class per Java class, each citing it. The `BothBackends` tests pass against the Java backend in
compose. Against .NET every new test is red on `501` or `NotImplementedException`, and nothing else (the anonymous
`401` tests excepted, D13), except
`PlanScopeConstraintTests` (a schema test, green on .NET). Every `[Category("Awaits-028")]` under
`backend-dotnet/tests/` is removed (`grep -rnE 'Awaits-028|Awaits028' backend-dotnet/tests` prints nothing, D15). Those tests pass
against Java, and on .NET are red for the reason recorded in `As built` (the plan subject is not yet registered).
**Depends on:** B1 (the entities the seeds use; same solution).
**Budget:** ~145k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 §5 4k, the 5 Java classes (3,176 lines) 36k,
the harness (`Seed.cs`, `SessionTokenProvider.cs`, `ApiClient.cs`, `BothBackendsTest.cs`) 8k, the `Awaits-028`
tests read for their category only 3k, ~9 files written 24k, two runs' read-back 8k, churn ×1.2
**Gate: own tests** — from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in `backend-dotnet/`: `dotnet build Tcms.slnx`;
`TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~.Execution.|FullyQualifiedName~Review)&TestCategory=BothBackends"` (all pass); `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~PlanUpdateEndpoint|FullyQualifiedName~PlanLifecycleEndpoint|FullyQualifiedName~PlanCloneEndpoint|FullyQualifiedName~PlanScopeConstraint"`
(red only for the recorded reasons, counted from the TRX); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"` (green); `docker compose down` (`-v`
only if this session created `.env`). Do not run the unfiltered suite.

- Extend `Harness/Seed.cs` with plan, plan-scope, run and execution seeds where 026 Q6 and 027 have not, as
  `tcms_owner` with the company set on each insert. Other Q tasks reuse them.
- Typed clients for the plan operations on `ApiClient`, over the generated contract models (`Tcms.Http.Contract.*`).
- Ledger: each Java test class → `ported` to its .NET class.
- **Not in Q1:** making any test green (B2, B3).
- **As built (2026-12-18):** `tests/Tcms.IntegrationTests/Execution/` holds `PlanCreateEndpointTests` (42),
  `PlanUpdateEndpointTests` (48), `PlanLifecycleEndpointTests` (32), `PlanCloneEndpointTests` (13) and
  `PlanScopeConstraintTests` (8, `DotnetOnly`; its raw SQL runs as `tcms_owner`, where the Java used the application
  role). Every Java test maps to one or more .NET tests. Added: 8 anonymous-`401` tests, one per plan operation
  (counted apart, D13). Changed in shape: the clone's catalogue check clones first (it passed on the stub otherwise);
  audit assertions mark and read forward instead of deleting `audit_event`; fresh companies replace the per-test
  resets.
  Harness: `Seed.Plan.cs` (`PlanAsync`, `PlanScopeItemAsync`, `PlanStatusAsync`, `RunAsync`, `ExecutionAsync`,
  `SoftDeleteCaseAsync`), `PlanProbe` (`BothBackendsTest.PlanRows`), `PlanBodies`, `PlanSeeder`, `PlanFlow`;
  `PlanClient` gained list, create, update, delete, clone, status and archive over `CaseBody`. `ExecutionAsync` pins the
  newest case version, so a seeded case needs `CaseVersionAsync` first; it was proven once by a temporary test that
  was not kept, and no committed test calls it yet.
  `Awaits-028`: removed from the six parts of `ReviewEndpointTests` (68 methods, 69 results), with the constant and the
  `ReviewSubjectRows` `Plan` row; the grep prints nothing. The 69 pass on Java and are red on .NET on the `501` of
  `POST /plans`, so they never reach a subject directory. The 2 `ReviewSubjectDirectoryTests` `Plan` rows are red
  because no directory claims `Plan` (B2).
  For B3: none of the three classes it turns green calls a run endpoint (runs are seeded), so no B4 `501` is expected.
  Gate: build 0 warnings, `format` clean; Java 242/242; .NET plan filter 143 = 127 red on `501` + 16 green (8 anonymous
  `401`, 8 schema), none red otherwise (TRX); `Tenancy|Schema|Ops` 173/173 (175 listed); also ArchitectureTests 37/37;
  `check.py` ok, 27 ledger rows `ported`. `~Review` on .NET: 117 = 43 green, 74 red (the 69, the 2 `Plan` rows, 3
  `Awaits-029`). Q1 wrote no `src/` code, so it has no coverage floor.

### Q2 — Runs, run clones and bulk assignment, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Execution/`, the intent of `RunCreateEndpointTest`,
`RunCloneEndpointTest` and `ExecutionBulkAssignTest` is ported, each citing its Java class. The `BothBackends` tests
pass against Java, and on .NET are red on `501` and nothing else.
**Depends on:** Q1 (the seeds and clients; same test project).
**Budget:** ~135k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 3k, the 3 Java classes (2,887 lines) 34k, Q1's
harness changes 4k, ~6 files written 22k, runs 8k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands, with `FullyQualifiedName~.Execution.&TestCategory=BothBackends` on
java and `FullyQualifiedName~RunCreateEndpoint|FullyQualifiedName~RunCloneEndpoint|FullyQualifiedName~ExecutionBulkAssign`
on dotnet (red for the right reason), plus Q1's dotnet filter (unchanged counts). Do not run the unfiltered suite.

- The approval gate (`requireApprovedCaseForRun`) is a project setting 026 ported: set it through the settings
  endpoint or the seed, on both targets alike.
- Assert the Java test's literal refusal sentences and status codes; never derive them.
- **Not in Q2:** making any test green (B4, B5).
- **As built (2026-12-18):** `tests/Tcms.IntegrationTests/Execution/` holds `RunCreateEndpointTests` (72: 68 from the
  Java's 66, two of which are split, one folded away (D19), and 4 anonymous `401`: create, list, read, status),
  `RunCloneEndpointTests` (21: 20 + the anonymous clone) and `ExecutionBulkAssignTests` (15: 14 + the anonymous bulk).
  All `BothBackends`. Also changed in shape: plans and runs are created by the test that needs them, not in `[SetUp]`,
  so the anonymous tests reach no `501` on the way; audit rows are marked and read forward, never deleted; the
  distribute splits are written out as literals.
  Harness: `RunClient` (`Api.Runs(token)`), `RunBodies`, `RunFlow`, `RunSeeder` (`RunWorld`: `PlanSeeder`'s people plus a
  robot, suites, default configurations), `BulkAssignSeeder`, `RunProbe` (`BothBackendsTest.RunRows`), `Seed.Run.cs`
  (`ClearRunScopeAsync`).
  When they turn green: `Gating_Should_NameTheBlockedPlan_…` at B2 (it calls no run operation). Three
  `RunCreateEndpointTests` read one execution, so they stay red on B5's `501` after B4:
  `Materialization_Should_PinTheCurrentVersion_…`, `…_HoldThePin_…`, `…_PutTheAssigneeOnEveryExecution_…`. No B3 test
  waits on a run operation (Q1's As built), so B4's "B3's tests that were red on a run operation" is empty.
  Gate: build 0 warnings, `format` clean; Java `.Execution.&BothBackends` 243/243; .NET Q2 filter 108 = 102 red on `501` +
  6 green (the anonymous `401`s), none red otherwise (TRX); Q1's filter unchanged, 143 = 127 red + 16 green;
  `Tenancy|Schema|Ops` 173/173; ArchitectureTests 37/37; `check.py` ok, 16 ledger rows `ported`. Q2 wrote no `src/`
  code, so it has no coverage floor. Unverified until B2, B4 and B5: nothing has run these assertions against .NET
  behaviour.

### Q3 — Recording results, evidence and defect links, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Execution/`, the intent of `ExecutionEndpointTest` (its 14 nested
classes as nested NUnit fixtures with the Java names: `Gates`, `ThePin`, `Plans`, `Runs`, `ResultsChangedEvent`,
`Recording`, `Preconditions`, `Steps`, `EvidenceAttachment`, `Lifecycle`, `Assignment`, `Configurations`,
`QuarantineBadge`, `DefectLinks`) and `ExecutionDurationTest` is ported. Evidence is uploaded as multipart through
`ApiClient`. Every defect-link test that names a `bindingId` carries `[Category("Awaits-029")]`. The `BothBackends`
tests pass against Java, and on .NET are red on `501`/`NotImplementedException` and nothing else.
**Depends on:** Q2 (same test project).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 §5 3k, the 2 Java classes (2,518 lines) 30k, the
storage harness keys as 027 left them 3k, ~5 files written 28k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands, with `FullyQualifiedName~.Execution.&TestCategory=BothBackends` on
java and `(FullyQualifiedName~ExecutionEndpoint|FullyQualifiedName~ExecutionDuration)&TestCategory!~Awaits` on
dotnet (red for the right reason), plus Q1's and Q2's dotnet filters (unchanged counts). Do not run the unfiltered
suite.

- `ResultsChangedEvent` asserts the recorded outbox row (`OutboxProbe`), never its delivery (§3).
- The storage roots are set in the harness as 027 left them (025 D37). If 027 did not set them, set the three
  `Storage:*` roots in `TcmsAppFactory` to a temp directory per run and record a `D<n>`.
- **Not in Q3:** making any test green (B5, B6).
- **As built (2026-12-18):** `tests/Tcms.IntegrationTests/Execution/` holds `ExecutionEndpointTests` (133 tests in the 14
  nested fixtures, over `ExecutionEndpointTests*.cs`, on the base `ExecutionEndpointFixture`) and
  `ExecutionDurationTests` (4). All `BothBackends`: the Java's 121 + 4, plus 9 anonymous `401` and 3 from splitting
  Java tests that made two or three calls (`Runs` +2, `ResultsChangedEvent` +1). Changed
  in shape: D21 (seeding and the three race tests), D22 (the backstop tests); runs, plans and executions are seeded by
  the test that needs them, never in `[SetUp]`; audit and outbox rows are marked and read forward, never deleted.
  `Awaits-029`: `Should_NameTheResolvedTracker_…`, `Should_FallBackToExternal_…`,
  `Should_HoldOneRow_When_TheBackstopFollowsALinkThatNamedTheBinding`.
  Harness: `RunClient` (+ execution read, record, evidence, defect links, filtered list, configurations),
  `ExecutionSeeder` (`ExecutionSheet`: the Java fixture's plans, runs and executions, by SQL), `ExecutionFlow`
  (Gherkin case, step ids), `ResultBodies`, `DefectBodies`, `EvidenceUpload`, `RunRowLock`, `TrackerIssueEvents`,
  `TrackerEventDelivery`, `Seed.Execution.cs`, `RunProbe` (+ lifecycle, verdict, step count, ids, outbox rows).
  Which B task turns what green: D20.
  Gate: build 0 warnings, `format` clean; Java `.Execution.&BothBackends` 380/380; .NET Q3 filter 134 = 125 red on
  `501` + 9 green (the anonymous `401`s), none red otherwise (TRX); Q1's filter unchanged, 143 = 127 red + 16 green;
  Q2's unchanged, 108 = 102 red + 6 green; `Tenancy|Schema|Ops` 173/173 (175 listed); ArchitectureTests 37/37;
  `check.py` ok, 17 ledger rows `ported`. Q3 wrote no `src/` code, so it has no coverage floor. Unverified until B2,
  B5, B6 and B7: nothing has run these assertions against .NET behaviour.

### Q4 — Plan statistics, case and suite history and the rollups, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Execution/`, the intent of `PlanStatisticsEndpointTest`,
`CaseHistoryEndpointTest`, `SuiteHistoryEndpointTest`, `RollupAgreementTest`, `SuiteScopeAgreementTest` and
`ReleaseSortKeyOrderingTest` is ported. `RollupAgreementTests` is `DotnetOnly` and `Awaits-031`. It drives the
refresh through `Harness/ReportingRollupBinding` (D7) and the reads through `IPlanStatistics` and `ISuiteHistory`,
declared in `src/Tcms.Execution` with `Pending*` implementations (`NotImplementedException("B7")`).
`SuiteScopeAgreementTests` is `DotnetOnly` and compares `ICaseFacts` (declared, `PendingCaseFacts`,
`NotImplementedException("B2")`) with 027's suite-membership port (`SuiteMembership`, opened by D14). `ReleaseSortKeyOrderingTests` is a schema test,
green on .NET. The `BothBackends` tests pass against Java, and on .NET are red on `501`/`NotImplementedException`
and nothing else.
**Depends on:** Q3 (same test project).
**Budget:** ~145k — floor 25k, `qa-dotnet` skills 16k, plan §3 D7 D8 4k, the 6 Java classes (3,209 lines) 36k,
027's suite-membership type and `OutboxBinding.cs` as the binding pattern 4k, ~10 files written 26k, runs 8k,
churn ×1.2
**Gate: own tests** — the Q1 gate's commands, with `FullyQualifiedName~.Execution.&TestCategory=BothBackends` on
java and `(FullyQualifiedName~PlanStatisticsEndpoint|FullyQualifiedName~CaseHistoryEndpoint|FullyQualifiedName~SuiteHistoryEndpoint|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~ReleaseSortKeyOrdering)&TestCategory!~Awaits`
on dotnet (red for the right reason; `ReleaseSortKeyOrdering` green), plus Q1–Q3's dotnet filters (unchanged
counts). Do not run the unfiltered suite.

- Statistics and history assert the Java test's literal counts and percentages for its staged results; never a
  formula.
- `ReportingRollupBinding` is harness, not a test; 031 binds it (D7).
- **Not in Q4:** making any test green (B2, B7).
- **As built (2026-12-18):** `tests/Tcms.IntegrationTests/Execution/` holds `PlanStatisticsEndpointTests` (48),
  `CaseHistoryEndpointTests` (26) and `SuiteHistoryEndpointTests` (23), all `BothBackends`, the Java's nested classes
  under their names; `RollupAgreementTests` (12, `DotnetOnly`, `Awaits-031`), `SuiteScopeAgreementTests` (4) and
  `ReleaseSortKeyOrderingTests` (9). Added over the Java: an anonymous `401` for statistics. The timelines are written
  through the real endpoints, not `ExecutionSeeder` (D23).
  Declared in `src/Tcms.Execution`, registered with `TryAddScoped`: `IPlanStatistics.StatisticsAsync(userId,
  projectId, planId, AggregationPolicy, ct) → PlanStatistics?` and `ISuiteHistory.HistoryAsync(userId, projectId,
  suiteId, ct) → SuiteHistoryResponse?` (`Pending/`, `"B7"`; null is unreachable);
  `ICaseFacts.CaseIdsInSuiteAsync(projectId, suiteId, ct)` (`PendingCaseFacts`, `"B2"`). `Tcms.Repository.csproj`
  opens to the integration tests (D14).
  Harness: `ResultFlow` (run, then record, over HTTP), `PlanStatisticsFlow`, `CaseHistoryFlow`, `SuiteHistoryFlow`,
  `RollupSeeder`, `RollupFlow`, `RollupProbe`, `ReportingRollupBinding`, `SuiteScopeFlow`, `HostUnitOfWork` (a host
  scope in a company and a transaction), `ReleaseKeyProbe`, `CountVector`, `Seed.History.cs`,
  `Dtos/CaseHistoryDto` (the contract declares that body inline, so nothing is generated), and `StatisticsAsync` on
  `PlanClient`, `HistoryAsync` on `CaseClient` and `SuiteClient`.
  Gate: build 0 warnings, `format` clean; Java `.Execution.&BothBackends` 477/477 (380 + 97); .NET Q4 filter 110 =
  94 red on `501` + 4 red on `NotImplementedException("B2")` + 12 green (9 sort-key, 3 anonymous `401`), none red
  otherwise (TRX); `RollupAgreement` 12 red, 6 on `"B7"` and 6 on `"031"`; Q1's filter unchanged, 143 = 127 + 16;
  Q2's, 108 = 102 + 6; Q3's, 134 = 125 + 9; `Tenancy|Schema|Ops` 173/173 (175 listed); every unit project green;
  ArchitectureTests 37/37; `check.py` ok, 29 ledger rows `ported`. The new `src/` code is interfaces and throwing
  stubs, with no branch to cover. With `repository`'s union temporarily standing in for `ICaseFacts`, 3 of the 4
  suite-scope tests passed and only the soft-deleted-case one stayed red, then the file was restored. Unverified until
  B2, B7 and 031: the statistics, history and rollup assertions have never run against .NET behaviour, and
  `RollupUpdatedAtAsync`/`RowCountAsync` have never run at all (they sit behind the refresh).

### Q5 — Ingestion and run schedules, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Execution/`, the intent of `IngestionEndpointTest`,
`RunScheduleEndpointTest` and `RunScheduleFiringTest` is ported. Ingestion posts as an API-token caller, as the
Java does. The firing half of `RunScheduleFiringTests` is `DotnetOnly` over `IRunScheduleFiring`, declared with
`PendingRunScheduleFiring` (`NotImplementedException("B9")`). The `BothBackends` tests pass against Java, and on
.NET are red on `501`/`NotImplementedException` and nothing else.
**Depends on:** Q4 (same test project).
**Budget:** ~130k — floor 25k, `qa-dotnet` skills 16k, plan §3 D3 D4 4k, the 3 Java classes (2,335 lines) 28k,
026's API-token seed and `SessionTokenProvider` 3k, ~7 files written 24k, runs 8k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands, with `FullyQualifiedName~.Execution.&TestCategory=BothBackends` on
java and `FullyQualifiedName~IngestionEndpoint|FullyQualifiedName~RunScheduleEndpoint|FullyQualifiedName~RunScheduleFiring`
on dotnet (red for the right reason), plus Q1–Q4's dotnet filters (unchanged counts). Do not run the unfiltered
suite.

- The Java poller is off in the tests; firing is driven directly. The .NET host sets `Tcms:RunSchedule:Enabled =
  false` in `TcmsAppFactory` (D4).
- A report fixture over 1 MiB (the Java `IngestionEdit.MAX_REPORT_BYTES`) is generated in the test, never
  committed.
- **Not in Q5:** making any test green (B8, B9).
- **As built (2026-12-18):** `tests/Tcms.IntegrationTests/Execution/` holds `IngestionEndpointTests` (57, two partial
  files and `IngestionFixture`), `RunScheduleEndpointTests` (31) and `RunScheduleFiringTests` (15: the hand-made run
  `BothBackends`, 14 `DotnetOnly`). The Java's 46, 26 and 15 methods are all there (two of ingestion's split in two);
  D24 lists what differs. Declared in `src/Tcms.Execution`, registered with `TryAddScoped`:
  `IRunScheduleFiring.DueAsync(now, ct) → IReadOnlyList<Guid>` and `FireAsync(scheduleId, now, ct)`
  (`Pending/PendingRunScheduleFiring`, `"B9"`). `TcmsAppFactory` sets `Tcms:RunSchedule:Enabled = false`.
  Harness: `Clients/IngestionClient`, `AutomationMappingClient`, `RunScheduleClient` (`ApiClient.Ingestions`,
  `AutomationMappings`, `RunSchedules`), `IngestionBodies`, `ScheduleBodies`, `JUnitReportBuilder`,
  `IngestionSeeder`, `ScheduleSeeder`, `IngestionProbe`, `ScheduleProbe`, `ScheduleFiringFlow`,
  `Seed.Ingestion.cs` (`ProjectApiTokenAsync`: a project-bound token with its lookup row), `Seed.Schedule.cs`.
  Gate: build 0 warnings, `format` clean; Java `.Execution.&BothBackends` 566/566 (477 + 89); .NET Q5 filter 103 =
  91 red on `501` + 12 anonymous `401` green, none red otherwise (TRX); Q1's filter unchanged, 143 = 127 + 16; Q2's,
  108 = 102 + 6; Q3's, 134 = 125 + 9; Q4's, 110 = 98 + 12; `Tenancy|Schema|Ops` 173/173 (175 listed); every unit
  project and `ContractGen.Tests` green; ArchitectureTests 37/37; `check.py` ok, 18 ledger rows `ported`. The new
  `src/` code is an interface and a throwing stub, with no branch to cover. No .NET red reaches `"B9"` yet (each
  firing test first creates its schedule over HTTP); a throwaway test confirmed all three flow calls throw it. With
  `ScheduleFiringFlow` temporarily waiting for the compose poller instead, 13 of the 14 firing tests passed against
  Java (`DueAsync` stubbed empty in that run), then the files were restored. Unverified: the due read
  (`Should_FindTheDueScheduleOnlyInItsCompany…` and the due assertion of the disabled test) on either backend.

### B2 — Plan core: the case reads, plan create and read, the review ports, the idempotency cap

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `PlanCreateEndpointTests` and Q4's `SuiteScopeAgreementTests` pass on .NET, and so do the
tests Q1 took out of `Awaits-028`, those that move or rename a plan excepted (D15: B3). `GET|POST /projects/{projectId}/plans` and `GET …/plans/{planId}` are ported and
off the stub table. `CaseFacts : ICaseFacts` holds the 18 `CaseFacts` queries. `PlanReviewSubjects` and
`PlanRunGateImpact` are registered in the `IReviewSubjectDirectory` and `IReviewImpactSource` enumerables.
Q2's `Gating_Should_NameTheBlockedPlan_…` passes (D19).
`Tcms.Execution.UnitTests` ports `PlanScopeTest`. `Tcms.Server.UnitTests/IdempotencyKeyCapTests` holds D5's three
checks (the third as D11 restates it). The module's `ProjectScope` exists (D10). The B2 span is emitted.
**Depends on:** Q5 (every `Q` test exists; same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §5 D5 D8 5k, the Java
(~1,870 lines: `CaseFacts` 558, `TestPlan`, `PlanService`, `PlanCreateService`, `PlanEdit`, `PlanScope`,
`PlanScopeItem`, `PlanCriteria`, `TestPlanVersion`, `PlanVersions`, the views and requests, the three
repositories, `PlanReviewSubjects`, `PlanRunGateImpact`) 26k, `config/IdempotencyKeyCapTest` 2k, Q1/Q4's bound tests
6k, ~20 files written 38k, runs 8k, churn ×1.2 — at the edge; if it runs over, `CaseFacts` and
`SuiteScopeAgreementTests` move to a B2b before B3, recorded in Decisions
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap|FullyQualifiedName~ContractRouteTable"`, `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~PlanScopeConstraint|FullyQualifiedName~Review|FullyQualifiedName~NameTheBlockedPlan)&TestCategory!~Awaits"`,
B1's gate projects, the coverage floor over the files B2 touched, `uv run scripts/dotnet-port/check.py`. Do not run
the unfiltered suite.

- `CaseFacts`' native queries (`queries.tsv`, `CaseFacts.java:297`–`:1134`) keep their SQL text verbatim with the
  Java `file:line` in a comment (D8).
- The `Idempotency-Key` refusal is the Java's: over 200 characters → `400` field error "Send a key of at most 200
  characters." (`PlanCreateService.java:231-233`); a replay of a completed key → `200` with the plan it created.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** plan edit, status, clone, archive, delete (B3); statistics (B7).

### B3 — Plan edit, status, clone, archive and delete

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `PlanUpdateEndpointTests`, `PlanLifecycleEndpointTests` and `PlanCloneEndpointTests` pass on
.NET, except tests red on a B4–B9 operation's `501` (each named in `As built`). `PATCH|DELETE
/projects/{projectId}/plans/{planId}`, `POST …/clone`, `PUT …/status`, `PUT …/archive` are ported and off the stub
table. A plan moving into or out of review goes through 026's `ReviewService` port as `PlanStatusService` does.
`TestPlan.LockVersion` answers `409` on a stale write. The `Review` tests are green (D15).
**Depends on:** B2 (`PlanEndpoints`, `CaseFacts`; same solution).
**Budget:** ~120k — floor 25k, `be-dotnet` skills 8k, plan §3 §5 3k, the Java (~930 lines: `PlanController`,
`PlanUpdateService`, `PlanCloneService`, `PlanStatusService`, `PlanArchiveService`, `PlanDeleteService`,
`PlanLifecycle`, the requests) 14k, 026's review service surface 4k, Q1's three test classes 8k, ~12 files written
26k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanUpdateEndpoint|FullyQualifiedName~PlanLifecycleEndpoint|FullyQualifiedName~PlanCloneEndpoint)&TestCategory!~Awaits"`,
B2's integration filter (green), the coverage floor over the files B3 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- The review policy binds only on a move to `APPROVED` (`PlanStatusService.java:164`); the version pinned is the
  plan's current one.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B3:** runs (B4); plan statistics (B7).

### B4 — Runs: create, the approval gate, clone, status, configurations

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `RunCreateEndpointTests` and `RunCloneEndpointTests` pass on .NET, ~~and B3's tests that were
red on a run operation are green~~ → none is (Q1's As built), except three create tests that read one execution and
wait for B5 (Q2's As built). `GET|POST /projects/{projectId}/runs`, `GET …/runs/{runId}`, `POST …/clone`,
`PUT …/status`, `GET /projects/{projectId}/configurations` are ported and off the stub table. A run closing records
`execution.run_completed` on the outbox with the Java payload. `Tcms.Execution.UnitTests` ports `ApprovalGatingTest`
and `RunCompletedPayloadTest`. The B4 signals are emitted.
**Depends on:** B3 (same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 4k, the Java (~1,570 lines: `RunController`'s
run half, `RunCreateService` 231, `TestRun`, `RunEdit`, `RunService`, `RunCloneService`, `RunStatusService`,
`RunLifecycle`, `ApprovalGating`, `RunCompletedEvent`, the views, `TestRunRepository` with `startIfNotStarted`,
`Configuration`, `ConfigurationService`, `ConfigurationController`) 22k, 026's `ProjectSettingsService` port 3k,
Q2's two classes 8k, ~22 files written 40k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~RunCreateEndpoint|FullyQualifiedName~RunCloneEndpoint)&TestCategory!~Awaits"`, B2's and B3's
integration filters (green), the coverage floor over the files B4 touched, `uv run scripts/dotnet-port/check.py`.
Do not run the unfiltered suite.

- `TestRun` has no concurrency token (D6). `TestRunRepository#startIfNotStarted` (`TestRunRepository.java:118`) is a
  conditional `UPDATE`; port it as `ExecuteUpdateAsync` with the same predicate, never read-then-write.
- `release_sort_key` is derived from `release_version` through `Tcms.Http.ReleaseSortKey` on create, never set
  independently (`TestRun.java:30-35`).
- The override is audited only when the gate fired (`ApprovalGating.Verdict.overridden`).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** recording results and assignment (B5).

### B5 — Executions: recording results and steps, assignment, bulk assignment

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `ExecutionEndpointTests` pass on .NET except the `EvidenceAttachment` and `DefectLinks`
fixtures, and so do `ExecutionDurationTests`, Q2's `ExecutionBulkAssignTests` and the three `RunCreateEndpointTests`
that read one execution (Q2's As built). `GET|PATCH
…/runs/{runId}/executions/{executionId}`, `PUT …/assignee` and `POST …/executions/bulk` are ported and off the stub
table. A recorded result records the coalesced `execution.results_changed`. `Tcms.Execution.UnitTests` ports
`PeopleResolutionNullKeyTest`. The B5 signals are emitted.
**Depends on:** B4 (same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 4k, the Java (~1,150 lines: `ExecutionService`,
`TestExecution`, `ExecutionViews`, `ExecutionAssignmentService`, `ExecutionBulkAssignService`, `StepOutcome`,
`TestExecutionRepository` with its 11 queries, `ExecutionAssignmentAudit`, `ExecutionTargets`, `ExecutionTokens`,
`ExecutionPeople`, `ResultStatuses`, the views) 18k, Q2/Q3's bound classes (2,500 lines of the Java) 12k, ~18 files
written 36k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"((FullyQualifiedName~ExecutionEndpoint&FullyQualifiedName!~EvidenceAttachment&FullyQualifiedName!~DefectLinks)|FullyQualifiedName~ExecutionDuration|FullyQualifiedName~ExecutionBulkAssign)&TestCategory!~Awaits"`,
B2–B4's integration filters (green), the coverage floor over the files B5 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `TestExecution` answers `409` on a stale `lockVersion`, and the response carries the bumped version (the Java
  `saveAndFlush`, `ExecutionService.java:326`): read it back after `SaveChangesAsync`.
- `ExecutionPeople` resolves a null key without throwing (`PeopleResolutionNullKeyTest`, and the comment at
  `ExecutionPeople.java:76-83`).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- Q3 (D20): the filter above also excludes two `Lifecycle` evidence tests and one `Plans` statistics test; the prompt
  block has the exact filter.
- **Not in B5:** evidence and defect links (B6).

### B6 — Evidence and defect links

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `EvidenceAttachment` and `DefectLinks` fixtures pass on .NET, `Awaits-029` excepted. The
three evidence operations and the two defect-link operations are ported and off the stub table. The attach endpoint
calls `.WithUploadLimits(options)` and reads its form by hand (D17). Evidence bytes go through `IAttachmentStore`. `TrackerDefectLinkBackstop` is
registered as the outbox handler for `integration.tracker_issue_created`. `Tcms.Execution.UnitTests` ports
`TrackerIssueCreatedPayloadTest`. The B6 signals are emitted.
**Depends on:** B5 (same solution).
**Budget:** ~125k — floor 25k, `be-dotnet` skills 8k + `dotnet-api.md` 2k, plan §3 §5 3k, the Java (~840 lines:
`EvidenceService`, `EvidenceController`, `EvidenceViews`, `Evidence`, `DefectLinkService`, `DefectLinkController`,
`DefectLink`, `TrackerDefectLinkBackstop`, `TrackerIssueCreatedPayload`) 12k, `Tcms.Storage`'s `IAttachmentStore`,
`BlobUpload`, `UploadLimits`, `Attachment.Behaviour.cs` 5k, the two fixtures 6k, ~14 files written 30k, runs 6k,
churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~ExecutionEndpoint&TestCategory!~Awaits"` (every fixture now green), B2–B5's integration filters
(green), the coverage floor over the files B6 touched, `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

- The download streams the `StoredBlob` without holding a transaction (`EvidenceService.java:201`); the response
  disposes it.
- An `OWN`-qualified delete is decided by 026's authorship gate over the row's `created_by`
  (`EvidenceService.java:309`); a row with no author is not the caller's own.
- A link naming no binding, or a binding the project does not have, is `EXTERNAL` (`DefectLinkService.java:195-202`).
  Only a link naming a binding reaches `PendingTrackerBindingDirectory`, and those tests are `Awaits-029`.
- The handler reads its payload into its own type (025 D36); the payload's member names are 029's producer's.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- Q3 (D20): the `ExecutionEndpoint` filter above excludes `Plans.Should_MeasurePassRateAndCoverage…` until B7.
- **Not in B6:** the tracker binding directory (029).

### B7 — Plan statistics, case history and suite history

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q4's `PlanStatisticsEndpointTests`, `CaseHistoryEndpointTests`, `SuiteHistoryEndpointTests` and
`ReleaseSortKeyOrderingTests` pass on .NET. `RollupAgreementTests` stays `Awaits-031` and compiles against the real
`IPlanStatistics`/`ISuiteHistory`. `GET …/plans/{planId}/statistics`, `GET …/cases/{caseId}/history` and
`GET …/suites/{suiteId}/history` are ported and off the stub table. `RollupFacts` reads `execution_fact` and
`suite_run_summary` and falls back to the live path when they are cold, as the Java does. The B7 span is emitted.
**Depends on:** B6 (same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k, plan §3 D7 D8 3k, the Java (~1,300 lines:
`PlanStatisticsService` 429, `CaseHistoryService` 310, `SuiteHistoryService`, `RollupFacts`, `PlanListStatistics`,
the two controllers, the views, `AggregationPolicy`) 20k, Q4's bound classes (2,550 lines of the Java) 12k, ~14 files
written 32k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanStatisticsEndpoint|FullyQualifiedName~CaseHistoryEndpoint|FullyQualifiedName~SuiteHistoryEndpoint|FullyQualifiedName~ReleaseSortKeyOrdering)&TestCategory!~Awaits"`,
B2–B6's integration filters (green), the coverage floor over the files B7 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `RollupFacts#suiteRunSummaries`, `#runsWithoutSummary`, `#planSnapshot`, `#planTrend` and
  `PlanListStatistics#latestResults` are native SQL: kept verbatim with their `file:line` (D8).
- `WORST` and `ALL` stay live and answer a null `computedAt`; the freshness line reports the stalest row
  (`RollupAgreementTest`'s names, which the Java code implements and the live tests also observe).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B7:** the rollup refresh (031).

### B8 — Ingestion, the report parsers and automation mappings

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q5's `IngestionEndpointTests` pass on .NET. The four ingestion operations and the three
automation-mapping operations are ported and off the stub table. A report is parsed by one of four `IReportParser`s
(D2). The raw report is stored through `IRawReportStore` and served back by `downloadIngestionReport`. A replay of a
completed `Idempotency-Key` answers `200` with the first job. `Tcms.Execution.UnitTests` ports `ReportParserTest` and
`AutomationKeysTest`. The B8 signals are emitted.
**Depends on:** B7 (same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 D2 D5 4k, the Java (~1,740 lines:
`IngestionService` 387, `IngestionReadService`, `IngestionController`, `IngestionJob`, `IngestionEdit`, the four
parsers, `ReportXml`, `ReportJson`, `ReportParsers`, `AutomationMappingService`, `AutomationMatcher`,
`AutomationMappingController`, `AutomationKeyMapping`, `UnmatchedTests`, the views) 24k, the two unit tests 4k,
Q5's ingestion class 5k, ~24 files written 42k, runs 8k, churn ×1.2 — at the edge; if it runs over, automation
mappings (`AutomationMappingService`, `AutomationMatcher`, the controller, three operations) move to a B8b before
B9, recorded in Decisions
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap"`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~IngestionEndpoint&TestCategory!~Awaits"`, B2–B7's integration filters (green), the coverage
floor over the files B8 touched, `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `IngestionService` commits in steps with a `TransactionTemplate` (`IngestionService.java:115-125`) and writes
  the raw report outside them (`:611`). Keep the same boundaries: an explicit `BeginTransactionAsync` per step, the
  blob written where the Java writes it.
- The report size cap is 1 MiB of UTF-8 (`IngestionEdit.MAX_REPORT_BYTES`), checked in code with the Java's
  message. The body is JSON, so no upload limit applies.
- `AutomationKeysTest` reads `backend/src/test/resources/gherkin/import/report.json`: link it into the unit test
  output (the `RepositoryFiles` way), never copy it.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B8:** run schedules (B9).

### B9 — Run schedules and the job that fires them

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q5's `RunScheduleEndpointTests` and `RunScheduleFiringTests` pass on .NET. The five run-schedule
operations are ported and off the stub table. `CronSchedule` parses with Cronos (D3). `RunScheduleJob` (a
`BackgroundService`, D4) fires due schedules per company through `CompanyJobScope.ForEachCompanyAsync`.
`Tcms.Execution.UnitTests` ports `CronScheduleTest` and tests the job on `FakeTimeProvider` (built as D16 says).
The B9 signals are
emitted. Every `execution` ledger row is non-`pending`.
**Depends on:** B8 (same solution).
**Budget:** ~125k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §3 §4 D3 D4 4k, the Java (~840
lines: `RunScheduleService`, `RunSchedule`, `RunScheduleFiringService`, `RunScheduleEdit`, `RunScheduleController`,
`CronSchedule`, `RunScheduleScheduler`, the views) 12k, `CronScheduleTest` 2k, Cronos's docs on nuget.org and its
README 4k, Q5's two classes 6k, ~14 files written 28k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~RunScheduleEndpoint|FullyQualifiedName~RunScheduleFiring)&TestCategory!~Awaits"`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Execution.&TestCategory!~Awaits"` (every execution class
green), the coverage floor over the files B9 touched, `uv run scripts/dotnet-port/check.py --module execution
--strict`. Do not run the unfiltered suite.

- Pin Cronos at the latest stable read from nuget.org, never guessed.
- `nextAfter` is exclusive of its argument, so a fire at exactly the due instant advances to the next slot
  (`CronSchedule.java`'s `nextAfter` comment); a `null` next fire is stored as `null` and served as "will not fire
  again".
- Firing reads the schedule by id inside its own unit of work, never a row read outside it
  (`RunScheduleScheduler.java`'s comment); `RunSchedule` answers `409` on a stale `lockVersion`.
- .NET 10's `BackgroundService` runs `ExecuteAsync` off-thread: tests await `ExecuteTask.WaitAsync(timeout)`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B9:** anything outside `execution`.

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run, except `Awaits-*`. The `BothBackends` tests pass
against Java as well. The tests that left `Awaits-028` pass on .NET. Branch coverage is ≥ 80% over the plan's
hand-written `src/` files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning,repository,execution --strict` passes, and the
`com.tcms.config.IdempotencyKeyCapTest` ledger row is `ported`. `ContractRouteTableTests` reports **027's G1 stub count
minus 38** (202 − 38 = 164 stubbed, 146 ported). The telemetry smoke finds every §4 signal. `Status:` names what is built, what is unverified, and plan
029's starting facts.
**Depends on:** B9 (and through it every task above).
**Budget:** ~120k — floor 25k, `be-dotnet` skills 8k, plan §4 4k, the whole set's read-back 14k + 2k × 14 tasks,
the fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution --strict
awk -F'\t' '$1=="com.tcms.config.IdempotencyKeyCapTest"' backend-dotnet/port/ledger.tsv   # → ported
cd backend-dotnet
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in ArchitectureTests Server.UnitTests Execution.UnitTests; do dotnet test tests/Tcms.$p || break; done
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Execution.&TestCategory!~Awaits"
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Review&TestCategory!~Awaits"
(cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Execution.|FullyQualifiedName~Review)&TestCategory=BothBackends"
git diff --name-only b53dc0cd HEAD -- backend-dotnet/src     # D12: the merge of 027
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f ../deploy/local/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Execution.&TestCategory!~Awaits"
../deploy/local/smoke.sh <trace-id> tcms.execution.runs.created tcms.execution.runs.closed tcms.execution.results.recorded tcms.execution.evidence.size tcms.execution.ingestion.jobs tcms.execution.ingestion.unmatched tcms.execution.schedule.fired
docker compose -f ../deploy/local/docker-compose.yml down -v
```

- 026 B8's two signals are first emitted here (026 D46, D54): widen the smoke's test filter with
  `|FullyQualifiedName~ReviewEndpointTests` and check the span `review.transition` (`SMOKE_SPANS`) and the metric
  `tcms.review.transitions` as well.
- `tcms.execution.schedule.fired` needs one real firing pass: drive `RunScheduleJob` once in the smoke run (the
  `RunScheduleFiringTests` path), never by lowering the 3-minute initial delay in committed configuration.
- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only what
  failed, then the whole set once to close. A failure that moves between runs is an isolation defect fixed in the
  harness, never retried until green.
- This gate runs this plan's tests and the `Review` tests this plan took out of `Awaits-028`. It runs no other
  plan's tests.
- Write plan 029's starting facts into `Status:`: the stub count, the `Awaits-*` counts per plan (`Awaits-029`,
  `Awaits-031` from this plan, plus those 026 and 027 left), the run/plan/execution seeds in `Harness/Seed.cs`,
  `ReportingRollupBinding` for 031, and `check.py`'s per-module counts.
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
stays exactly as it is; `Q` tasks and G1 only run it). This plan starts only after plan 027 is filed; plan 029
starts only after this one is filed.

What runs together: nothing. Every task shares one solution and one build tree, so each waits for the one above.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| B1 | `be` | `be-dotnet` | none | — | ~110k |
| Q1 | `qa` | `qa-api-dotnet` | B1 | — | ~145k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~135k |
| Q3 | `qa` | `qa-api-dotnet` | Q2 | — | ~140k |
| Q4 | `qa` | `qa-api-dotnet` | Q3 | — | ~145k |
| Q5 | `qa` | `qa-api-dotnet` | Q4 | — | ~130k |
| B2 | `be` | `be-dotnet` | Q5 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~120k |
| B4 | `be` | `be-dotnet` | B3 | — | ~150k |
| B5 | `be` | `be-dotnet` | B4 | — | ~140k |
| B6 | `be` | `be-dotnet` | B5 | — | ~125k |
| B7 | `be` | `be-dotnet` | B6 | — | ~140k |
| B8 | `be` | `be-dotnet` | B7 | — | ~150k |
| B9 | `be` | `be-dotnet` | B8 | — | ~125k |
| G1 | `be` | `be-dotnet` | B9 | — | ~120k |

Landed: B1, Q1, Q2, Q3, Q4, Q5. Every prompt below is live.

---

### B2 — Plan core: the case reads, plan create and read, the review ports, the idempotency cap (be-dotnet, be)

````
Depends on: Q5
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/028-dotnet-port-execution.md: CaseFacts, plan create and read, the two
review ports, and the Idempotency-Key cap check.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Working agreement"), then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-persistence.md.
3. The plan: §3 (operations, ports table), §4 (B2's span), §5, D5, D8, task B2, and "Close-out — every task". B1's
   and the Q tasks' As built.
4. Q1's PlanCreateEndpointTests, Q4's SuiteScopeAgreementTests and the PendingCaseFacts it declared; the tests
   Q1 took out of Awaits-028.
5. backend-dotnet/port/queries.tsv rows for CaseFacts.
6. The Java, as you port each: backend/src/main/java/com/tcms/execution/CaseFacts, TestPlan, PlanService,
   PlanCreateService, PlanEdit, PlanScope, PlanScopeItem, PlanCriteria, TestPlanVersion, PlanVersions,
   TestPlanView, PlanSnapshot, PlanWriteRequest, PlanSectionView, PlanCaseRefView, CriterionView, ConditionRefView,
   PlanStatus, TestPlanRepository, TestPlanVersionRepository, PlanScopeItemRepository, PlanReviewSubjects,
   PlanRunGateImpact; PlanController (list, create, detail only); the unit test PlanScopeTest;
   backend/src/test/java/com/tcms/config/IdempotencyKeyCapTest.

Deliverable: Q1's PlanCreateEndpointTests and Q4's SuiteScopeAgreementTests pass on .NET, and so do the tests Q1
took out of Awaits-028, except those that move or rename a plan (PUT …/status, PATCH: B3's, D15), named in As
built. Q2's RunCreateEndpointTests.Gating_Should_NameTheBlockedPlan_… passes too: it needs only plan create and
PlanRunGateImpact (D19). GET|POST /projects/{projectId}/plans and GET …/plans/{planId} are ported and off the stub
table (PlanEndpoints). CaseFacts : ICaseFacts replaces PendingCaseFacts. PlanReviewSubjects and PlanRunGateImpact
are registered in the IReviewSubjectDirectory and IReviewImpactSource enumerables. Tcms.Execution.UnitTests ports
PlanScopeTest. Tcms.Server.UnitTests/IdempotencyKeyCapTests holds D5's three checks, the third as D11 restates it.
An internal ProjectScope over IProjectAccess is the module's gate (D10). Span execution.plan.create.

Traps:
- CaseFacts' native SQL stays verbatim with its Java file:line in a comment (D8); src/ never references
  Tcms.Repository.
- Idempotency-Key: over 200 characters → 400 field error "Send a key of at most 200 characters."
  (PlanCreateService.java:231-233); a replay → 200 with the plan it created. The constant is `public const int
  MaxIdempotencyKey = 200;` in the service, as 027 spells its three. D5's third check counts per src/ project:
  declarations ≥ `*Endpoints*.cs` files naming "Idempotency-Key" (D11).
- The gate is NOT RequirePermission (D10): copy the shape of src/Tcms.Repository/Suites/ProjectScope.cs. An
  unreachable project is a bodiless 404; a 403 names the action, never the permission key.
- Register the subject directory with `services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory,
  PlanReviewSubjects>())`.
- Contract TestPlan, TestRun, Configuration and others share the entities' names: alias one.
- Q4 declared ICaseFacts with one method, CaseIdsInSuiteAsync(projectId, suiteId, ct): keep its signature and add the
  other reads. SuiteScopeAgreementTests calls it in a host scope with a company and a transaction but no signed-in
  user, and expects soft-deleted cases to be included.
- Over budget: move CaseFacts and SuiteScopeAgreementTests to a B2b before B3, recorded in Decisions.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap|FullyQualifiedName~ContractRouteTable"`, `dotnet test
tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~PlanScopeConstraint|FullyQualifiedName~Review|FullyQualifiedName~NameTheBlockedPlan)&TestCategory!~Awaits"`
(the only reds allowed: ReviewEndpointTests plan tests on a B3 operation's 501, D15),
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, the coverage floor over the files
B2 touched (plan 025 §4's reportgenerator command), from the repo root `uv run scripts/dotnet-port/check.py`. Do
not run the unfiltered suite.

Not in B2: plan edit, status, clone, archive, delete (B3); statistics (B7).

Commit: `feat(dotnet): plan core, case reads, review ports, idempotency cap check (028 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — Plan edit, status, clone, archive and delete (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/028-dotnet-port-execution.md: the rest of the plan lifecycle.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations), §5 (a bound test red on a later operation's 501), task B3, and "Close-out — every
   task". B2's As built (PlanEndpoints, ICaseFacts).
3. Q1's PlanUpdateEndpointTests, PlanLifecycleEndpointTests, PlanCloneEndpointTests.
4. 026's review service port in src/Tcms.Project (what PlanStatusService calls).
5. The Java, as you port each: backend/src/main/java/com/tcms/execution/PlanController (update, delete, clone,
   status, archive), PlanUpdateService, PlanCloneService, PlanStatusService, PlanArchiveService, PlanDeleteService,
   PlanLifecycle, PlanUpdateRequest, PlanStatusRequest, PlanCloneRequest, PlanArchiveRequest.

Deliverable: Q1's three classes pass on .NET, except tests red on a B4–B9 operation's 501 (each named in As built).
PATCH|DELETE /projects/{projectId}/plans/{planId}, POST …/clone, PUT …/status, PUT …/archive are ported and off the
stub table. A move into or out of review goes through 026's review service as PlanStatusService does.
TestPlan.LockVersion answers 409 on a stale write. The Review tests are green, the plan-subject ones included (D15).

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10). A lost write race is `ProblemResults.Stale("plan")`.
- The review policy binds only on a move to APPROVED (PlanStatusService.java:164); the version pinned is the plan's
  current one.
- A test red only because it reaches a run endpoint's 501 stays red and is named in As built; B4 turns it green.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanUpdateEndpoint|FullyQualifiedName~PlanLifecycleEndpoint|FullyQualifiedName~PlanCloneEndpoint)&TestCategory!~Awaits"`,
`dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~Review)&TestCategory!~Awaits"`
(green), the coverage floor over the files B3 touched, `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

Not in B3: runs (B4); plan statistics (B7).

Commit: `feat(dotnet): plan edit, status, clone, archive, delete (028 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — Runs: create, the approval gate, clone, status, configurations (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/028-dotnet-port-execution.md: runs.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Tenancy B5": the outbox).
2. The plan: §3 (operations, produced events), §4 (B4's signals), §5, D6, task B4, and "Close-out — every task".
   B2's and B3's As built (which B3 tests wait on a run operation).
3. Q2's RunCreateEndpointTests, RunCloneEndpointTests.
4. The Java, as you port each: backend/src/main/java/com/tcms/execution/RunController (list, create, detail,
   clone, status), RunCreateService, TestRun, RunEdit, RunService, RunCloneService, RunStatusService, RunLifecycle,
   ApprovalGating, RunCompletedEvent, TestRunDetailView, RunScopeRequestView, TestRunView, RunScopeDocument,
   RunWriteRequest, RunCloneRequest, RunStatusRequest, RunStatus, RunSource, TestRunRepository, Configuration,
   ConfigurationService, ConfigurationController, ConfigurationView, ConfigurationRepository; the unit tests
   ApprovalGatingTest, RunCompletedPayloadTest.

Deliverable: Q2's two run classes pass on .NET, except three RunCreateEndpointTests that read one execution and
stay red on B5's 501 (Materialization_Should_PinTheCurrentVersion_…, …_HoldThePin_…,
…_PutTheAssigneeOnEveryExecution_…): name them in As built.
GET|POST /projects/{projectId}/runs, GET …/runs/{runId}, POST …/clone, PUT …/status, GET
/projects/{projectId}/configurations are ported and off the stub table (RunEndpoints, ConfigurationEndpoints). A
run closing records execution.run_completed with the Java payload. Tcms.Execution.UnitTests ports ApprovalGatingTest
and RunCompletedPayloadTest. Spans execution.run.create, execution.run.status; metrics tcms.execution.runs.created
(source), tcms.execution.runs.closed (status).

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10).
- TestRun has no concurrency token (D6). TestRunRepository#startIfNotStarted (:118) is a conditional UPDATE: port
  it as ExecuteUpdateAsync with the same predicate, never read-then-write.
- release_sort_key comes from release_version through Tcms.Http.ReleaseSortKey on create (TestRun.java:30-35).
- The override is audited only when the gate fired (ApprovalGating.Verdict.overridden).
- Until 029, a run_completed row is parked DEAD after dispatch (no handler); that is expected (§3).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~RunCreateEndpoint|FullyQualifiedName~RunCloneEndpoint)&TestCategory!~Awaits"`, `dotnet test
tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~PlanUpdateEndpoint|FullyQualifiedName~PlanLifecycleEndpoint|FullyQualifiedName~PlanCloneEndpoint|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~Review)&TestCategory!~Awaits"`
(green), the coverage floor over the files B4 touched, `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

Not in B4: recording results and assignment (B5).

Commit: `feat(dotnet): runs, approval gate, clone, status, configurations (028 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — Executions: recording results and steps, assignment, bulk assignment (be-dotnet, be)

````
Depends on: B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/028-dotnet-port-execution.md: recording results.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations, produced events), §4 (B5's signals), §5, task B5, and "Close-out — every task". B4's
   As built (RunEndpoints).
3. Q3's ExecutionEndpointTests (every fixture but EvidenceAttachment and DefectLinks), ExecutionDurationTests; Q2's
   ExecutionBulkAssignTests.
4. backend-dotnet/port/queries.tsv rows for TestExecutionRepository and StepOutcomeRepository.
5. The Java, as you port each: backend/src/main/java/com/tcms/execution/RunController (execution, record, assign,
   bulkAssign), ExecutionService, TestExecution, ExecutionViews, ExecutionAssignmentService,
   ExecutionBulkAssignService, StepOutcome, TestExecutionRepository, StepOutcomeRepository, ExecutionAssignmentAudit,
   ExecutionTargets, ExecutionTokens, ExecutionPeople, ResultStatuses, TestExecutionView, StepResultView,
   TestExecutionSummaryView, StepFormat, ExecutionResultRequest, ExecutionAssigneeRequest,
   ExecutionBulkAssignRequest, ExecutionBulkAssignResult, ExecutionBulkAssignPayload; the unit test
   PeopleResolutionNullKeyTest.

Deliverable: Q3's ExecutionEndpointTests pass on .NET except the EvidenceAttachment and DefectLinks fixtures and
the three tests D20 names (two Lifecycle evidence tests: B6; Plans.Should_MeasurePassRateAndCoverage…: B7), and
so do ExecutionDurationTests, Q2's ExecutionBulkAssignTests and the three RunCreateEndpointTests that B4 left red on
the execution read. GET|PATCH …/runs/{runId}/executions/{executionId},
PUT …/assignee and POST …/executions/bulk are ported and off the stub table. A recorded result records the
coalesced execution.results_changed. Tcms.Execution.UnitTests ports PeopleResolutionNullKeyTest. Span
execution.result.record; metric tcms.execution.results.recorded (source).

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10).
- Three Lifecycle tests hold the run's row from a second connection while a request is in flight
  (Harness/RunRowLock.cs, D21). The first result starts the run with a conditional UPDATE … WHERE status =
  'NOT_STARTED' (TestRunRepository.java:116-127), never a load-and-save; PUT status (B4) must write only the columns
  it changes, so a start it never read survives (the Java TestRun is @DynamicUpdate).
- TestExecution answers 409 on a stale lockVersion and the response carries the bumped version (the Java
  saveAndFlush, ExecutionService.java:326): read it back after SaveChangesAsync. StepOutcome has no token (D6).
- ExecutionPeople resolves a null key without throwing (ExecutionPeople.java:76-83).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"((FullyQualifiedName~ExecutionEndpoint&FullyQualifiedName!~EvidenceAttachment&FullyQualifiedName!~DefectLinks&Name!~MeasurePassRateAndCoverage&Name!~EvidenceIsAttachedToAClosedRun&Name!~TheAuthorDeletesFromAClosedRun)|FullyQualifiedName~ExecutionDuration|FullyQualifiedName~ExecutionBulkAssign)&TestCategory!~Awaits"`,
`dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~PlanUpdateEndpoint|FullyQualifiedName~PlanLifecycleEndpoint|FullyQualifiedName~PlanCloneEndpoint|FullyQualifiedName~RunCreateEndpoint|FullyQualifiedName~RunCloneEndpoint|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~Review)&TestCategory!~Awaits"`
(green), the coverage floor over the files B5 touched, `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

Not in B5: evidence and defect links (B6).

Commit: `feat(dotnet): recording results, assignment, bulk assignment (028 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B6 — Evidence and defect links (be-dotnet, be)

````
Depends on: B5
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B6 of docs/plans/028-dotnet-port-execution.md: evidence uploads and defect links.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md (Tcms.Storage, the outbox).
2. .claude/rules/be-dotnet/dotnet-api.md.
3. The plan: §3 (operations, ports table: ITrackerBindingDirectory, the tracker_issue_created handler), §4 (B6's
   signals), §5 (uploads), task B6, and "Close-out — every task". Plan 025 D36, D37.
4. backend-dotnet/src/Tcms.Storage/IAttachmentStore.cs, BlobUpload.cs, UploadLimits.cs,
   Persistence/Attachment.Behaviour.cs.
5. Q3's ExecutionEndpointTests fixtures EvidenceAttachment and DefectLinks.
6. The Java, as you port each: backend/src/main/java/com/tcms/execution/EvidenceService, EvidenceController,
   EvidenceViews, Evidence, EvidenceView, EvidenceUpload, EvidenceRepository, DefectLinkService,
   DefectLinkController, DefectLink, DefectLinkView, DefectLinkRepository, TrackerDefectLinkBackstop,
   TrackerIssueCreatedPayload; the unit test TrackerIssueCreatedPayloadTest.

Deliverable: the EvidenceAttachment and DefectLinks fixtures pass on .NET, Awaits-029 excepted. So do the two Lifecycle evidence tests B5 left red (D20). attachEvidence,
deleteEvidence, downloadEvidence, linkDefect, unlinkDefect are ported and off the stub table. The attach endpoint
calls .WithUploadLimits(options) and reads its form by hand; bytes go through IAttachmentStore. TrackerDefectLinkBackstop is registered with
AddOutboxHandler for OutboxEvents.TrackerIssueCreated. Tcms.Execution.UnitTests ports
TrackerIssueCreatedPayloadTest. Span execution.evidence.attach; metric tcms.execution.evidence.size (By).

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10).
- No IFormFile binding: `Request.ReadFormAsync` in the handler, InvalidDataException →
  ProblemResults.PayloadTooLarge, as src/Tcms.Repository/Attachments/CaseAttachmentEndpoints.cs does (D17).
- Tcms.Execution.UnitTests' ExecutionServices needs an IAttachmentStore substitute once a service takes one.
- The backstop tests (D22) write the outbox row and drive OutboxBinding.DispatchDueAsync; the handler must be
  registered in the host, and the event's payload members are those in Harness/TrackerIssueEvents.cs.
- The download streams the StoredBlob outside any transaction (EvidenceService.java:201); the response disposes it.
- OWN-qualified delete: 026's authorship gate over the row's created_by (EvidenceService.java:309); no author is
  not the caller's own.
- A link naming no binding, or one the project lacks, is EXTERNAL (DefectLinkService.java:195-202); only a named
  binding reaches PendingTrackerBindingDirectory (those tests are Awaits-029).
- No file name, defect key or URL in any span attribute or log message.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~ExecutionEndpoint&Name!~MeasurePassRateAndCoverage&TestCategory!~Awaits"` (every fixture green;
the excluded test is B7's, D20), `dotnet test
tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~PlanUpdateEndpoint|FullyQualifiedName~PlanLifecycleEndpoint|FullyQualifiedName~PlanCloneEndpoint|FullyQualifiedName~RunCreateEndpoint|FullyQualifiedName~RunCloneEndpoint|FullyQualifiedName~ExecutionDuration|FullyQualifiedName~ExecutionBulkAssign|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~Review)&TestCategory!~Awaits"`
(green), the coverage floor over the files B6 touched, `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

Not in B6: the tracker binding directory (029).

Commit: `feat(dotnet): evidence and defect links (028 B6)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B7 — Plan statistics, case history and suite history (be-dotnet, be)

````
Depends on: B6
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B7 of docs/plans/028-dotnet-port-execution.md: statistics and history.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations, the reporting row of the ports table), §4 (B7's span), D7, D8, task B7, and
   "Close-out — every task".
3. Q4's PlanStatisticsEndpointTests, CaseHistoryEndpointTests, SuiteHistoryEndpointTests,
   ReleaseSortKeyOrderingTests, and RollupAgreementTests with the IPlanStatistics/ISuiteHistory stubs it declared.
4. backend-dotnet/port/queries.tsv rows for RollupFacts and PlanListStatistics.
5. The Java, as you port each: backend/src/main/java/com/tcms/execution/PlanStatisticsService, CaseHistoryService,
   SuiteHistoryService, RollupFacts, PlanListStatistics, PlanController (statistics), CaseHistoryController,
   SuiteHistoryController, CaseHistoryView, SuiteHistoryView, PlanStatisticsView, ResultCountsView,
   AggregationPolicy.

Deliverable: Q4's four bound classes pass on .NET; RollupAgreementTests stays Awaits-031 and compiles against the
real IPlanStatistics/ISuiteHistory. GET …/plans/{planId}/statistics, GET …/cases/{caseId}/history, GET
…/suites/{suiteId}/history are ported and off the stub table. RollupFacts reads execution_fact and
suite_run_summary and falls back to the live path when cold. Span execution.plan.statistics.

Also: the plan read's passRate and coverage (PlanListStatistics, B2 left them null) turn
ExecutionEndpointTests.Plans.Should_MeasurePassRateAndCoverage… green (D20).

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10): an unreachable read is a bodiless 404.
- Keep Q4's signatures: IPlanStatistics.StatisticsAsync(userId, projectId, planId, policy, ct) and
  ISuiteHistory.HistoryAsync(userId, projectId, suiteId, ct), null when unreachable. RollupAgreementTests calls them
  with no HTTP request, so neither may read the current user. Case history has no generated response record (the
  contract declares it inline): write one with summary, entries and versionMarkers.
- After B7, `--filter "FullyQualifiedName~RollupAgreement"` (excluded from the gate) is 2 green and 10 red on
  NotImplementedException("031"); any other red is B7's defect.
- RollupFacts#suiteRunSummaries, #runsWithoutSummary, #planSnapshot, #planTrend and
  PlanListStatistics#latestResults keep their SQL verbatim with their file:line (D8).
- WORST and ALL stay live with a null computedAt; the freshness line reports the stalest row.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanStatisticsEndpoint|FullyQualifiedName~CaseHistoryEndpoint|FullyQualifiedName~SuiteHistoryEndpoint|FullyQualifiedName~ReleaseSortKeyOrdering)&TestCategory!~Awaits"`,
`dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~PlanCreateEndpoint|FullyQualifiedName~PlanUpdateEndpoint|FullyQualifiedName~PlanLifecycleEndpoint|FullyQualifiedName~PlanCloneEndpoint|FullyQualifiedName~RunCreateEndpoint|FullyQualifiedName~RunCloneEndpoint|FullyQualifiedName~ExecutionEndpoint|FullyQualifiedName~ExecutionDuration|FullyQualifiedName~ExecutionBulkAssign|FullyQualifiedName~SuiteScopeAgreement|FullyQualifiedName~Review)&TestCategory!~Awaits"`
(green), the coverage floor over the files B7 touched, `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

Not in B7: the rollup refresh (031).

Commit: `feat(dotnet): plan statistics, case and suite history (028 B7)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B8 — Ingestion, the report parsers and automation mappings (be-dotnet, be)

````
Depends on: B7
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B8 of docs/plans/028-dotnet-port-execution.md: CI result ingestion.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations, IReportParser), §4 (B8's signals), §5, D2, D5, task B8, and "Close-out — every task".
3. Q5's IngestionEndpointTests.
4. backend-dotnet/src/Tcms.Storage/IRawReportStore.cs; backend-dotnet/port/queries.tsv rows for
   IngestionJobRepository.
5. The Java, as you port each: backend/src/main/java/com/tcms/execution/IngestionService, IngestionReadService,
   IngestionController, IngestionJob, IngestionEdit, IngestionJobView, IngestionJobRow, IngestionRequest,
   IngestedResult, IngestedOutcome, IngestionStatus, IngestionJobRepository, ReportFormat, ReportParser,
   ReportParsers, ReportXml, ReportJson, JUnitReportParser, TestNgReportParser, AllureReportParser,
   CucumberReportParser, AutomationMappingService, AutomationMatcher, AutomationMappingController,
   AutomationKeyMapping, AutomationKeyMappingRepository, UnmatchedTests, AutomationMappingView,
   AutomationMappingRequest, UnmatchedTestView; the unit tests ReportParserTest, AutomationKeysTest.

Deliverable: Q5's IngestionEndpointTests pass on .NET. listIngestions, ingestResults, getIngestion,
downloadIngestionReport, listAutomationMappings, confirmAutomationMapping, deleteAutomationMapping are ported and
off the stub table. Four IReportParsers (D2), resolved as IEnumerable<IReportParser>. The raw report is stored
through IRawReportStore and served back. A replay of a completed Idempotency-Key answers 200 with the first job.
Tcms.Execution.UnitTests ports ReportParserTest and AutomationKeysTest. Spans execution.ingestion.ingest,
execution.report.parse; metrics tcms.execution.ingestion.jobs (format, outcome), tcms.execution.ingestion.unmatched.

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10). IngestionEndpoints reads Idempotency-Key, so
  IngestionEdit's cap is what D11's count needs.
- XML: XmlReader with DtdProcessing.Prohibit and XmlResolver = null; a DOCTYPE is a malformed report (400, the
  Java's message), never an empty one. A parser misconfiguration is a 500 (D2).
- IngestionService commits in steps (TransactionTemplate, :115-125) and writes the raw report where the Java does
  (:611): keep those boundaries with an explicit BeginTransactionAsync per step.
- The 1 MiB cap (IngestionEdit.MAX_REPORT_BYTES) is checked in code with the Java's message; the body is JSON, so
  no upload limit applies. IngestionEdit's Idempotency-Key cap is a `MaxIdempotencyKey` (D5).
- Q5's tests post with an API token (D24). They expect: a Viewer's malformed report is `400` with no job row, not
  `403`; a replay answers `200` with no `Location`; the download's header is exactly
  `inline; filename="ingestion-<jobId>-junit.xml"` with the quotes (.NET's ContentDispositionHeaderValue drops them
  for such a name) and `Content-Type: application/xml`.
- AutomationKeysTest reads backend/src/test/resources/gherkin/import/report.json: link it into the test output,
  never copy it.
- Over budget: automation mappings move to a B8b before B9, recorded in Decisions.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap"`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~IngestionEndpoint&TestCategory!~Awaits"`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~.Execution.&FullyQualifiedName!~RunSchedule|FullyQualifiedName~Review)&TestCategory!~Awaits"`
(green but for the run-schedule classes, which B9 builds), the coverage floor over the files B8 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

Not in B8: run schedules (B9).

Commit: `feat(dotnet): ingestion, report parsers, automation mappings (028 B8)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B9 — Run schedules and the job that fires them (be-dotnet, be)

````
Depends on: B8
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B9 of docs/plans/028-dotnet-port-execution.md: run schedules, Cronos, and the
per-company firing job.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Tenancy B5": CompanyJobScope; "Known unknowns":
   BackgroundService).
2. .claude/rules/be-dotnet/dotnet-jobs.md.
3. The plan: §3 (operations), §4 (B9's signals), D3, D4, task B9, and "Close-out — every task".
4. backend-dotnet/src/Tcms.Tenancy/Jobs/CompanyJobScope.cs.
5. Q5's RunScheduleEndpointTests, RunScheduleFiringTests, Harness/ScheduleFiringFlow.cs, and
   src/Tcms.Execution/IRunScheduleFiring.cs with the PendingRunScheduleFiring you replace (D24).
6. The Java, as you port each: backend/src/main/java/com/tcms/execution/RunScheduleService, RunSchedule,
   RunScheduleFiringService, RunScheduleEdit, RunScheduleController, CronSchedule, RunScheduleScheduler,
   RunScheduleView, RunScheduleWriteRequest, RunScheduleRepository; the unit test CronScheduleTest.

Deliverable: Q5's two run-schedule classes pass on .NET. listRunSchedules, createRunSchedule, getRunSchedule,
updateRunSchedule, deleteRunSchedule are ported and off the stub table. CronSchedule parses with Cronos
(CronFormat.IncludeSeconds, pinned at the latest stable read from nuget.org). RunScheduleJob (a BackgroundService on
TimeProvider: first pass after 3 min, then every 1 min; Tcms:RunSchedule:Enabled, default true) fires due schedules
through CompanyJobScope.ForEachCompanyAsync. Tcms.Execution.UnitTests ports CronScheduleTest and tests the job on
FakeTimeProvider. Span execution.schedule.fire; metric tcms.execution.schedule.fired (outcome). Every execution
ledger row is non-pending.

Traps:
- D3's checks, not assumptions: Cronos's DST gap/overlap reading and a restricted day-of-month with a restricted
  day-of-week, against CronScheduleTest and Spring's documented reading. A difference is a dated D<n> and a unit
  test. Zone ids through TimeZoneInfo.FindSystemTimeZoneById; MAX_EXPRESSION (100) checked before the parse.
- Gate through B2's ProjectScope, never RequirePermission (D10).
- D16: read Tcms:RunSchedule:Enabled when the job starts, not at registration; create the PeriodicTimer in
  StartAsync; reach CompanyJobScope (sealed, database-backed) through a small internal interface the test fakes.
  src/Tcms.Repository/Health/CaseHealthJob.cs is the shape.
- nextAfter is exclusive; a null next fire is stored null ("will not fire again").
- IRunScheduleFiring is called in a scope with the company entered and no transaction open: DueAsync and FireAsync
  each own their unit of work. DueAsync in the instance scope returns empty, it does not throw. TcmsAppFactory already
  sets Tcms:RunSchedule:Enabled = false.
- Firing re-reads the schedule by id in its own unit of work; RunSchedule answers 409 on a stale lockVersion.
- Await ExecuteTask.WaitAsync(timeout) in job tests; never assume ExecuteAsync ran synchronously.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Execution.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~RunScheduleEndpoint|FullyQualifiedName~RunScheduleFiring)&TestCategory!~Awaits"`, `dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Execution.|FullyQualifiedName~Review)&TestCategory!~Awaits"`
(every class green), the coverage floor over the files B9 touched, `uv run scripts/dotnet-port/check.py --module
execution --strict`. Do not run the unfiltered suite.

Not in B9: anything outside execution.

Commit: `feat(dotnet): run schedules and the firing job (028 B9)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B9
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/028-dotnet-port-execution.md: run every test this plan wrote once, fix
what fails, prove the telemetry, and file the plan.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: Status, §2, §3, §4, task G1, every task's As built, Decisions from D9 on, and "Close-out — every task".
3. deploy/local/README.md (the stack and smoke.sh).

Deliverable: every test this plan wrote passes in one run, Awaits-* excepted, and the BothBackends tests pass
against Java as well; the tests that left Awaits-028 pass on .NET. Branch coverage ≥ 80% over the plan's
hand-written src/ files. `check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution
--strict` passes and the com.tcms.config.IdempotencyKeyCapTest ledger row is `ported`. ContractRouteTableTests
reports 027's G1 stub count minus 38 (164 stubbed, 146 ported). The telemetry smoke finds every §4 signal. Status names what is built, what is
unverified, and plan 029's starting facts (stub count, Awaits-* counts per plan, the run/plan/execution seeds,
ReportingRollupBinding for 031, check.py's per-module counts).

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution --strict
  awk -F'\t' '$1=="com.tcms.config.IdempotencyKeyCapTest"' backend-dotnet/port/ledger.tsv   (→ ported)
  cd backend-dotnet && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  one `dotnet test tests/Tcms.<P>` per project: ArchitectureTests Server.UnitTests Execution.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Execution.&TestCategory!~Awaits"
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Review&TestCategory!~Awaits"
  (cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Execution.|FullyQualifiedName~Review)&TestCategory=BothBackends"
  git diff --name-only b53dc0cd HEAD -- backend-dotnet/src     (D12: the merge of 027)
    → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
  docker compose -f ../deploy/local/docker-compose.yml up -d
  OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Execution.&TestCategory!~Awaits"
  ../deploy/local/smoke.sh <a trace id from that run> tcms.execution.runs.created tcms.execution.runs.closed tcms.execution.results.recorded tcms.execution.evidence.size tcms.execution.ingestion.jobs tcms.execution.ingestion.unmatched tcms.execution.schedule.fired
  docker compose -f ../deploy/local/docker-compose.yml down -v
  docker compose down (with -v and the .env removed only if this run created them)

Traps:
- 026 B8's two signals are first emitted here (026 D46, D54): widen the smoke's test filter with
  `|FullyQualifiedName~ReviewEndpointTests` and check the span `review.transition` (SMOKE_SPANS) and the metric
  tcms.review.transitions as well.
- tcms.execution.schedule.fired needs one real firing pass: drive RunScheduleJob once in the smoke run, never by
  lowering the committed 3-minute initial delay.
- The fix loop: reproduce each failure with the narrowest filter, fix it, rerun only what failed, then the whole
  set once to close. A failure that moves between runs is an isolation defect fixed in the harness, never retried.
- A Q test you believe wrong stays red as a dated D<n>; resolve it with the user, never by editing it.
- `dotnet test` takes one project per call (MSB1008). Run no other plan's tests beyond the Review tests this plan
  took out of Awaits-028.

Filing duty: G1 is the last task (Documentation task: none). When its prompt block is deleted, it files the plan.

Commit: `chore(dotnet): 028 gated whole (028 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
