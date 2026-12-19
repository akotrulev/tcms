# 031 — .NET port: reporting — plan (2026-12-16)

**Goal:** Port the Java module `reporting` (`backend/src/main/java/com/tcms/reporting/`, 4,434 lines of code, and its
tests, 8,361) to `backend-dotnet/src/Tcms.Reporting`. When it lands, the .NET backend keeps the execution fact log
and the two rollups current, by a per-company job and on every `execution.results_changed` event. It computes the
three report types (aggregate execution, run summary, coverage matrix) and renders them as HTML, Markdown and JSON
through a queued report job. It saves report definitions and serves the three delivery analytics (burn-up, cycle
time, cumulative flow). Every one of the 12 operations the module owns is ported, and none is left on the `501`
stub.

**Status:** B1 landed (2026-12-19): `src/Tcms.Reporting` with its 3 scaffolded tables, and
`tests/Tcms.Reporting.UnitTests`; its gate was green. Next: Q1, then every task one after another. No behaviour is
built. Built and unverified: the .NET image was not rebuilt with the new project. 030's facts are applied (D9–D13). The
Java backend at `1564e33d` and its tests are the specification. No task here edits it.

**Mode:** EXISTING — the Java backend is the behaviour authority (025 §2).

**Gates run locally** (CLAUDE.md "Run the gates locally"). Docker must be running. The integration suite boots
Postgres 17 through Testcontainers, the `BothBackends` runs start the Java stack in compose, and G1 starts the
local telemetry stack (`deploy/local/`, 026 O1).

**Test design:** no `TD` tasks. This plan ports existing behaviour with no feature spec. The acceptance tests are
the Java suite's intent, ported test class by test class (025 D10). The HTTP ones are proven against the Java
backend first (025 D17); the service-driven ones carry the Java test's literals (D2).

**Documentation task: none** — nothing a user or an operator can see changes. The .NET backend serves no
traffic until the cutover plan (033), which owns every documentation change.

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `00c77aab`. Sizes are lines of code from `backend-dotnet/port/java-inventory.tsv`
(comments, blanks and imports stripped; the Java carries more comment than code, so a file reads longer than its
number). Operations are from `backend-dotnet/port/endpoint-map.tsv`, queries from `backend-dotnet/port/queries.tsv`.

| Need | Today | Gap |
|---|---|---|
| The module's 3 tables mapped in house style | `report_definition`, `report_artifact`, `report_job` (`V1__initial_schema.sql:2476-2560`); the only `@Table`s in `reporting/`; none scaffolded. No `lock_version` column on any of them | B1 |
| `Tcms.Reporting` as a module project | No project. It may reference the foundation only (`Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`, `Tcms.Identity`, `Tcms.Project`; 025 D8, 026 D6). The Java imports only `api`, `project`, `storage`, `tenancy` (`grep -rhoE '^import com\.tcms\.[a-z]+' backend/src/main/java/com/tcms/reporting`) | B1 |
| The fact log and the two rollups, refreshed per company and on results | `ExecutionSource` (406; 11 native statements writing `execution_fact`, `case_health`, `case_flake`, `suite_run_summary`, `plan_snapshot`), `ExecutionFactRefreshService`, `RollupRefreshService`, `FactRefreshOnResultsChanged` (outbox handler for `execution.results_changed`), `ExecutionFactScheduler` (`@Scheduled` PT3M / PT15M, per company), `ReportingProperties` (`tcms.reporting.*`, four bounds with refusal sentences) | Q1, B2 |
| 028's `RollupAgreementTests` green | `[Category("Awaits-031")]`, DotnetOnly; drives the refresh through `Harness/ReportingRollupBinding`, whose `RefreshFactsAsync`/`RefreshRollupsAsync` throw `NotImplementedException("031")` (028 D7) | Q1 (category), B2 (binding) |
| Reads of other modules' documents for reports | `DocumentationSource` (3 native reads over `doc_page`, `doc_block`, `doc_link`) | Q1, B2 |
| The aggregate execution report | `AggregateExecutionReport` (731; 8 native queries over `execution_fact` and `repository`'s tables), `AggregateSelection`, `AggregationPolicy` (reporting's own copy; `execution` has another), `ReportParameters`, `ReportModel`, `ReportHeaders`, `ReportComputations`, `ReportTypes` | Q2, B3 |
| The run summary and coverage matrix reports | `RunSummaryReport` (323; 4 native queries), `CoverageMatrixReport` (279; 1 native query, reads `DocumentationSource`) | Q2, B4 |
| Saved report definitions | `ReportDefinitionService`, `ReportDefinition`, `ReportDefinitionController` (3 operations) | Q3, B5 |
| Delivery analytics | `analytics/DeliveryFacts` (4 native reads over 030's `issue_fact` and `release`), `BurnUpService`, `CycleTimeService`, `FlowService`, `AnalyticsController` (3 operations), `AnalyticsViews` (6 records already `generated` as contract models) | Q3, B5 |
| The rule that reporting writes no tracker table and names them in one file | `architecture/ReportingReadsAndNeverWritesTest` (source-text scan of `reporting/`; 026 §3 gives it to this plan) | B5 (D6) |
| Rendering: HTML, Markdown, JSON | `HtmlReportRenderer` (hand-built, CSS-bar charts, its own five-character escape), `MarkdownReportRenderer`, `JsonReportRenderer`, `ReportRenderers` (registry; `PDF`, `CSV`, `XLSX` have no renderer and are refused) | B6 (D4) |
| Report jobs: request, run, poll, model, download, capabilities | `ReportJobService` (`Idempotency-Key`, `MAX_IDEMPOTENCY_KEY = 200`), `ReportJobRunner` (claim, compute after a synchronous fact refresh, render, store through `storage.ReportStore`, complete; reaps stuck jobs), `ReportReadService`, `ReportController` (6 operations), `ReportJobScheduler` (`@Scheduled` PT1M / PT30S, per company), `ReportJob`, `ReportArtifact` | Q3, B6, B7 |
| Every Java type of the module accounted for | `ledger.tsv`: `reporting` 197 rows (191 `pending`, 6 `generated`); `com.tcms.architecture.ReportingReadsAndNeverWritesTest` (`pending`, or `dropped` naming 031 if 026 B1 wrote that) | every task; G1 `--strict` |

## 2. Where this plan sits

The rewrite's plans run strictly one after another: 025 (filed) foundation · 026 auth, identity, project,
provisioning · 027 repository · 028 execution · 029 documentation and integration · 030 tracker and work ·
**031 reporting** · 032 crm, staffing, time, billing · 033 seeding, contract tests, parity and cutover. Each starts
only after the one above it is filed, because all of them share one solution and one build tree.

**This plan follows 026's rules, by reference, not restated:**

- **The Awaits rule** (026 §2, 026 D3). A test whose subject a later plan ports carries
  `[Category("Awaits-0NN")]`, the plan that ports the subject. Gates here filter with `TestCategory!~Awaits`. The
  plan named in the category removes the category in its first `Q` task; that removal is the only edit a later plan
  makes to an earlier plan's acceptance test.
- **What this plan removes:** every `[Category("Awaits-031")]` in `backend-dotnet/tests/`, found by
  `grep -rln 'Awaits-031' backend-dotnet/tests` (computed, never listed by hand). 028 Q4 wrote it on
  `RollupAgreementTests`; 030 may have written more (029 wrote none: its §3 says so). Q1 removes them all.
- **What this plan creates:** no `Awaits-*` category. Nothing in `reporting` or its tests imports `crm`,
  `staffing`, `time` or `billing`, and no type there implements a `reporting` interface (§3, computed).
- **The earlier plans as dependencies:** this plan assumes 027 ported all of `repository` (including the case-health
  recompute and `case_health`/`case_flake` scaffolded), 028 all of `execution` (including `IPlanStatistics`,
  `ISuiteHistory` and `ReportingRollupBinding`), 029 all of `documentation` and `integration`, and 030 all of
  `tracker` and `work` (including the `issue_fact` and `release` tables' writers and a tracker test seed). Where a
  plan named a type differently, its `As built` wins and B1 records the difference (D1).

## 3. What this plan ports

| .NET project | Java | Main | Tests (Java) | Tables |
|---|---|---|---|---|
| `src/Tcms.Reporting` (module) | `reporting`, `reporting/analytics` | 4,434 | 7,623 integration (15 classes) + 738 unit (5 classes and the `AnalyticsFacts` fixture) | `report_definition`, `report_artifact`, `report_job` |
| `tests/Tcms.Reporting.UnitTests` | the 5 unit classes and `AnalyticsFacts` | — | 738 | — |
| `tests/Tcms.ArchitectureTests` | `architecture/ReportingReadsAndNeverWritesTest` | — | (the `architecture` module's) | — |

**The Java tests, classified** (integration = `extends IntegrationTestBase` or `TrackerEndpointTestBase`; HTTP = the
test calls the API; the code lines are the inventory's):

| Java class | Lines | Kind | .NET home | Task | Target |
|---|---|---|---|---|---|
| `ExecutionFactRefreshTest` | 573 | integration, drives `ExecutionFactRefreshService` | `Reporting/ExecutionFactRefreshTests` | Q1 → B2 | DotnetOnly |
| `FailingRepeatedlyTest` | 444 | integration, drives the refresh and 027's case-health recompute | `Reporting/FailingRepeatedlyTests` | Q1 → B2 | DotnetOnly |
| `FlakeScoreTest` | 548 | integration, drives the refresh | `Reporting/FlakeScoreTests` | Q1 → B2 | DotnetOnly |
| `PlanSnapshotRefreshTest` | 498 | integration, drives `RollupRefreshService` | `Reporting/PlanSnapshotRefreshTests` | Q1 → B2 | DotnetOnly |
| `SuiteRunSummaryRefreshTest` | 480 | integration, drives `RollupRefreshService` | `Reporting/SuiteRunSummaryRefreshTests` | Q1 → B2 | DotnetOnly |
| `SiblingProjectReadsTest` | 287 | integration, drives `ExecutionSource`, `DocumentationSource` | `Reporting/SiblingProjectReadsTests` | Q1 → B2 | DotnetOnly |
| `AggregateSelectionTest` | 538 | integration, drives `AggregateExecutionReport` | `Reporting/AggregateSelectionTests` | Q2 → B3 | DotnetOnly |
| `AggregateVariabilityTest` | 570 | integration, same | `Reporting/AggregateVariabilityTests` | Q2 → B3 | DotnetOnly |
| `AggregateVersionDivergenceTest` | 465 | integration, same | `Reporting/AggregateVersionDivergenceTests` | Q2 → B3 | DotnetOnly |
| `AggregateExecutionCrossCheckTest` | 401 | integration, the report against 028's plan statistics | `Reporting/AggregateExecutionCrossCheckTests` | Q2 → B3 | DotnetOnly |
| `CoverageMatrixReportTest` | 544 | integration, drives `CoverageMatrixReport` | `Reporting/CoverageMatrixReportTests` | Q2 → B4 | DotnetOnly |
| `RunSummaryReportTest` | 526 | integration, drives `RunSummaryReport` | `Reporting/RunSummaryReportTests` | Q2 → B4 | DotnetOnly |
| `ReportEndpointTest` | 1,008 | integration, HTTP, 8 nested classes | `Reporting/ReportEndpointTests` (nested fixtures keep the Java names) | Q3 → `Definitions` B5; `Generating`, `Polling`, `Model`, `Listing`, `Capabilities`, `Downloading`, `Regenerating` B7 | BothBackends |
| `ReportJobPipelineTest` | 569 | integration, drives the job service, runner, reads and store | `Reporting/ReportJobPipelineTests` | Q3 → B7 | DotnetOnly |
| `analytics/AnalyticsIsolationTest` | 172 | integration, HTTP | `Reporting/Analytics/AnalyticsIsolationTests` | Q3 → B5 | BothBackends |
| `ReportRenderingTest` | 373 | unit, 7 nested classes | `Tcms.Reporting.UnitTests` | B6 | — |
| `ReportCapabilitiesTest` | 33 | unit (reads the contract) | `Tcms.Reporting.UnitTests` | B6 | — |
| `analytics/BurnUpServiceTest` | 104 | unit | `Tcms.Reporting.UnitTests` | B5 | — |
| `analytics/CycleTimeServiceTest` | 89 | unit | `Tcms.Reporting.UnitTests` | B5 | — |
| `analytics/FlowServiceTest` | 98 | unit | `Tcms.Reporting.UnitTests` | B5 | — |
| `analytics/AnalyticsFacts` | 41 | test fixture (a hand-rolled `DeliveryFacts`) | `Tcms.Reporting.UnitTests` (`AnalyticsFacts : IDeliveryFacts`) | B5 | — |
| `architecture/ReportingReadsAndNeverWritesTest` | — | unit (source text) | `Tcms.ArchitectureTests/ReportingReadsAndNeverWritesTests` | B5 | — |

**The 12 operations, each owned by exactly one `B` task:**

| Task | Operations |
|---|---|
| B5 (6) | `GET /projects/{projectId}/reports` (`listReportDefinitions`), `POST /projects/{projectId}/reports` (`createReportDefinition`), `DELETE /projects/{projectId}/reports/{definitionId}` (`deleteReportDefinition`), `GET /projects/{projectId}/analytics/burn-up` (`getBurnUp`), `GET …/analytics/cycle-time` (`getCycleTime`), `GET …/analytics/flow` (`getCumulativeFlow`) |
| B7 (6) | `POST /projects/{projectId}/reports/generate` (`generateReport`), `GET …/reports/capabilities` (`getReportCapabilities`), `GET …/reports/jobs` (`listReportJobs`), `GET …/reports/jobs/{jobId}` (`readReportJob`), `GET …/reports/jobs/{jobId}/model` (`readReportModel`), `GET …/reports/artifacts/{artifactId}/content` (`downloadReportArtifact`) |

The endpoint map's `java_only` section has no `reporting` row. B2, B3, B4 and B6 own no operation: their subjects
are reached by the DotnetOnly tests and by B7's job.

**The ports this plan touches** (the 026 §3 shape: directories resolve as `IEnumerable<T>`; single-valued ones have
a `Pending<T>` that throws `NotImplementedException("<plan>")` until the porting plan replaces the registration):

| Interface | Declared in | Implementer | Plan | What 031 does |
|---|---|---|---|---|
| `IReportStore` | `Tcms.Storage` (025 B6, D37) | `Tcms.Storage` | 025 | B7 stores and opens artifacts through it; the `Storage:Reports:Root` harness root is 027 D8's |
| `IPeopleDirectory`, the project gate behind `project.ProjectService` (`GateResult`), the `Project`, `ClassificationValue` and `StatusKind` types | `Tcms.Project` / `Tcms.Identity` (026) | 026 | 026 | ~~Used as 026 left them; 026's `As built` names the .NET gate~~ → superseded 2026-12-19 (D10): 026's gate is internal, so reporting has its own `ProjectScope` over `IProjectAccess`. 404 before 403, as the Java answers |
| `IReportComputation` | `Tcms.Reporting` (Q2, B3) | `AggregateExecutionReport`, `RunSummaryReport`, `CoverageMatrixReport` | **031** | `IEnumerable<IReportComputation>` behind `ReportComputations` (B3, B4) |
| `IReportRenderer` | `Tcms.Reporting` (B6) | `HtmlReportRenderer`, `MarkdownReportRenderer`, `JsonReportRenderer` | **031** | `IEnumerable<IReportRenderer>` behind `ReportRenderers` (B6) |
| `IDeliveryFacts` | `Tcms.Reporting` (B5) | `DeliveryFacts` (SQL over `issue_fact`, `release`); the unit tests' `AnalyticsFacts` | **031** | B5 |
| `ReportingRollupBinding` | `tests/…/Harness` (028 D7) | — | 028 → **031** | B2 replaces its two bodies with calls to `IExecutionFactRefresh`/`IRollupRefresh` and edits no test file |

**Interfaces 032's modules implement, or that `reporting` needs from them: none.** Computed on 2026-12-16:
`grep -rlE "implements[^{]*\b(ReportComputation|ReportRenderer)\b" backend/src/main/java/com/tcms` names only files in
`reporting/`, and no file in `reporting/` (main or test) imports from `crm`, `staffing`, `time` or `billing`. The only
mention of `reporting` under those modules is a comment in `staffing/StaffingService.java:363`. So this plan
registers no `Pending*` for 032 and writes no `Awaits-032` test.

**The outbox events** (025 D36: the consumer reads the payload into its own type, and the JSON member names stay the
ones the Java writes):

| Event (wire name; .NET constant) | Direction | Java | .NET in this plan | Other side (plan) |
|---|---|---|---|---|
| `execution.results_changed` (`OutboxEvents.ResultsChanged`, coalesced) | consumed here | `FactRefreshOnResultsChanged` | outbox handler (B2), registered only when `Tcms:Reporting:Enabled` (D5) | produced by 028 (`ExecutionService`, `IngestionService`); also consumed by 027's `HealthRecomputeOnResultsChanged` (the dispatcher hands an event to every handler of its type, `OutboxDispatcher.cs:109`) |
| — | produced here | none: `reporting` records no event | — | — |

**The tables `reporting` reads by SQL and never maps** (D7): `test_case`, `test_case_version`, `case_status`,
`case_tag`, `case_classification`, `suite`, `suite_case`, `suite_tag_rule`, `suite_version` (027);
`test_execution`, `test_run`, `test_plan`, `plan_scope_item` (028); `doc_page`, `doc_block`, `doc_link` (029);
`issue_fact`, `release` (030); `classification_dimension` (026). **The read models it writes by statement** (D3):
`execution_fact`, `suite_run_summary`, `plan_snapshot` (no Java entity, no .NET mapping), and the
`failing_repeatedly` column of `case_health` and the rows of `case_flake` (027's mapped tables, written by the
Java's `INSERT … ON CONFLICT` at `ExecutionSource.java:578`, `:758`).

## 4. Telemetry

026 §4's scheme, unchanged: one `ActivitySource` and one `Meter` named `Tcms.Reporting` from
`TcmsTelemetry.For("Reporting")`; span names `reporting.<op>` in snake case; metric names `tcms.reporting.<thing>`
with a unit. Spans may carry `tcms.company.id`, `tcms.project.id`, `tcms.user.id`. **Metrics never carry an id**,
only the bounded attributes named below. No report name, definition name, parameter value, document text, issue
key or file name goes into any attribute or log message.

Signals named by this plan's tasks (G1's telemetry smoke checks each):

| Task | Spans | Metrics |
|---|---|---|
| B2 | `reporting.facts.refresh`, `reporting.rollups.refresh` (inside 026 O2's `job.company` or `outbox.dispatch`) | `tcms.reporting.facts.projected` (`{fact}`), `tcms.reporting.rollups.written` (`{row}`, `table` = `suite_run_summary`\|`plan_snapshot`) |
| B3 | `reporting.compute` (attribute `report_type`) | `tcms.reporting.compute.duration` (histogram, `s`, `report_type` = `aggregate_execution`\|`run_summary`\|`coverage_matrix`) |
| B4 | (B3's span and histogram, for its two types) | — |
| B5 | `reporting.analytics.burn_up`, `reporting.analytics.cycle_time`, `reporting.analytics.flow` | — |
| B6 | `reporting.render` (attribute `format`) | — |
| B7 | `reporting.job.request`, `reporting.job.run` | `tcms.reporting.jobs` (`{job}`, `outcome` = `accepted`\|`replayed`\|`completed`\|`failed`\|`abandoned`), `tcms.reporting.artifact.size` (histogram, `By`, `format` = `md`\|`html`\|`json`) |

## 5. How reporting is built

Every task follows 025 §3's method, as 026 §5 applies it: scaffold the tables, have `Q` tasks port the Java
integration tests, then `B` tasks port the code, add unit tests, take their operations off the stub table and move
their ledger rows.

- **Authentication and permissions are 026's** (026 §5). Every endpoint maps into `app.MapGroup(TcmsApp.ApiPrefix)`
  before `MapContractStubs`. The Java checks `report:view` and `report:export` inside its services, through
  `project.ProjectService`'s gate (`ReportJobService.java:70`, `ReportReadService.java:58-61`,
  `ReportDefinitionService.java:56`, `AnalyticsController`'s `GateResult` switch). The port checks them in the same
  place ~~through 026's port of that gate~~ → superseded 2026-12-19 (D10): through reporting's own `ProjectScope` over
  `IProjectAccess`, so the unreachable-project `404` comes before the `403`, as the Java answers.
  Code checks permissions, never role names.
- **One endpoint class per Java controller** (025 D9): `ReportDefinitionEndpoints`, `AnalyticsEndpoints` (B5),
  `ReportEndpoints` (B7).
- **Reads of other modules' tables are SQL in reporting's own query classes, never a project reference** (D7):
  `ExecutionSource`, `DocumentationSource`, `analytics/DeliveryFacts` and the three computations. 31 of the 32
  `queries.tsv` rows for `reporting` are native. Each ports as `Database.SqlQueryRaw<T>`/`ExecuteSqlRawAsync` with
  the SQL text kept and its Java `file:line` in a comment. The one JPQL row (`ReportJobRepository#findByArtifact`)
  ports as LINQ.
- **The read models are statements, not entities** (D3). The refresh services run the Java's set-based statements,
  each service's statements in one transaction (`BeginTransactionAsync`), in the Java's order. Every refresh first
  requires a company: an instance scope (`ICompanyContext.EnterInstance`) sets the GUC to `''`, and the statements then
  match zero rows and report success. That is the silent failure `CompanyContext.require()` exists for in the Java,
  so the port refuses such a scope explicitly.
- **Two hosted jobs on `CompanyJobScope.ForEachCompanyAsync`** (025 D36; D5): `ExecutionFactJob` (B2) and
  `ReportJobWorker` (B7), both switched by `Tcms:Reporting:Enabled` (default `true`). The integration host sets it
  `false`, as the Java's `IntegrationTestBase.java:160` does; Q1 adds it to `TcmsAppFactory`.
- **Options:** `ReportingOptions` ← `Tcms:Reporting` (`FailingRepeatedlyWindow` 3, `FlakeWindow` 90 days,
  `FlakeMinimumTransitions` 4, `StuckJobTimeout` 15 min, `Enabled` true; the Java's defaults in
  `application.yml:378-390`), validated on start with the Java's four refusal sentences (`ReportingProperties.java`),
  their option names in .NET spelling.
- **Rendering** is the Java's: hand-built HTML, Markdown and JSON, no template engine, no PDF library (D4).
- **Storage:** report bytes and the JSON model go through `IReportStore` (025 D37), the model written for every job
  beside the requested format (`report_artifact.format` comment, V27).
- **The `Idempotency-Key` cap** follows 028 D5: `ReportJobService` declares its own `const int MaxIdempotencyKey = 200`,
  which `IdempotencyKeyCapTests` checks (B7).
- **Each Java test class is one .NET class citing it** (025 D10). The DotnetOnly tests drive services through
  interfaces the `Q` task declares in `src/Tcms.Reporting`, each with a `Pending*` implementation throwing
  `NotImplementedException("B<n>")`, which the named `B` task replaces (028's pattern, D2).
- **A bound test that reaches an operation or service a later `B` task builds** is red on that `501` or
  `NotImplementedException`. The task names it in `As built`, and the task that builds the subject runs it green. Such
  a test is never edited.

**What a halfway stop leaves:** each landed task's tests and coverage are green over its own files. The whole
suite has not run, and the acceptance tests written by `Q` tasks have not run together until G1.

## Decisions

**D1 — 030's facts win over this plan's blocks (026 D1, applied).** All eight porting plans were written on
2026-12-16, before 027–030 ran. B1 reads 030's `Status:` starting facts and its `Decisions` first, and the
`As built` notes of 027–030 where a block below names their types (the case-health recompute, `IPlanStatistics`,
`ReportingRollupBinding`, the tracker seed). Where they contradict a block here, they win. The difference is recorded
as a dated `D<n>` in this plan, and the blocks below are rewritten in place.

**D2 — The service-driven Java tests port as DotnetOnly tests over interfaces the `Q` tasks declare, not as HTTP
tests.** 13 of the 15 integration classes call services directly (`ExecutionFactRefreshService`,
`RollupRefreshService`, the three computations, `ReportJobService`/`ReportJobRunner`/`ReportReadService`); only
`ReportEndpointTest` and `AnalyticsIsolationTest` call the API.

| Option | Verdict | Why |
|---|---|---|
| Rewrite each as HTTP over `generateReport` and `readReportModel`, so it runs on Java too | rejected | The fact refresh has no HTTP surface at all; every computation test would wait on B7's job, poll a worker, and assert through a JSON model, which changes what each test proves |
| DotnetOnly over interfaces declared in `src/Tcms.Reporting` with `Pending*` implementations (028 Q4's `IPlanStatistics` pattern) | **chosen** | One .NET class per Java class with the Java's literals. Each test turns green in the task that ports its subject. The Java test itself is the reference: it passes in the Java suite, and its literals are what the port asserts |

Q1 declares `IExecutionFactRefresh`, `IRollupRefresh`, `IExecutionSource` and `IDocumentationSource` (pending → B2).
Q2 declares `IReportComputation`, `IAggregateExecutionReport` (pending → B3), `IRunSummaryReport` and
`ICoverageMatrixReport` (pending → B4), plus the data the tests construct and read: the `ReportModel` record family
with the Java's member names (`Section`, `Table`, `Entry`, `Series`, `Point`), and `ReportParameters` (`Parse`, `None`,
bodies throwing `NotImplementedException("B3")`). Q3 declares `IReportJobService`, `IReportJobRunner` and
`IReportReadService` (pending → B7). Each interface carries only the members its tests call, named after the Java
methods (`caseLabels` → `CaseLabelsAsync`).

**D3 — The read models stay statement-written SQL; `execution_fact`, `suite_run_summary` and `plan_snapshot` are not
scaffolded.** The Java has no entity for them. It writes them with idempotent `INSERT … ON CONFLICT` / `UPDATE` /
`DELETE` statements keyed on the primary key (`ExecutionSource.java:202`, `:867`, `:939`, `:1035`, `:1117`), which
are their rebuild path (`RollupRefreshService`'s header). 028 reads two of them by SQL (`RollupFacts`).

| Option | Verdict | Why |
|---|---|---|
| Scaffold them and write through EF entities | rejected | Row-by-row tracking of a whole company's facts, and the `ON CONFLICT` set-lists (`ExecutionFactRefreshTest`'s "seven columns move and fifteen must not") have no EF spelling |
| Postgres materialized views | rejected | A schema change (025 D4 forbids one before cutover), and `FORCE ROW LEVEL SECURITY` does not apply to a materialized view |
| The Java statements verbatim through `ExecuteSqlRawAsync`, one transaction per service | **chosen** | The same rebuild-by-recompute property, the same SQL the tests' literals were taken against, and `SchemaModelTests` is unaffected (it checks mapped tables only) |

The writes to 027's `case_health` (`failing_repeatedly`) and `case_flake` stay statements too, as the Java has them,
although 027 maps both tables. If 033 needs every table mapped, it records that against this decision.

**D4 — Reports are rendered by hand as HTML, Markdown and JSON, with the Java's own escaping and CSS-bar charts; no
template engine and no PDF, CSV or XLSX library.** The Java ships exactly three renderers
(`ReportRenderingTest`: "MD, HTML and JSON are supported; the three with no renderer are not"). A `PDF` request is a
`400` naming the renderer as not installed, at request time (`ReportEndpointTest` `Generating`). `getReportCapabilities`
lists what is installed, not the enum.

| Option | Verdict | Why |
|---|---|---|
| Add PDF (QuestPDF, or a headless browser printing the HTML) | rejected | A behaviour change: capabilities and `generateReport`'s `400` would answer differently from the Java, which the contract and `ReportCapabilitiesTest` pin. PDF is a product decision for after cutover |
| A template engine (Razor, Scriban, Fluid) for the HTML | rejected | The Java chose hand-built output over Thymeleaf on purpose (`HtmlReportRenderer.java`'s header): one `text()` function is the only path a string takes into the page, and `everyFieldIsEscaped` checks it over a fully hostile model |
| `HtmlEncoder.Default` for escaping | rejected | It encodes non-ASCII as numeric references, so a client's own status name would not "appear verbatim" (`ReportRenderingTest` `The header`) |
| A `StringBuilder` renderer per format; HTML escapes exactly `&`, `<`, `>`, `"`, `'` (`HtmlReportRenderer.java:227-231`); charts are labelled `div` bars; `\n` line ends, `CultureInfo.InvariantCulture` numbers; JSON through `System.Text.Json` indented with `\n`, the Java record member names | **chosen** | Deterministic bytes, a self-contained file (no `<script>`, `<link>`, `<img>` or absolute URL; `HtmlIsSelfContained`), and the same escaping surface the Java tests attack |

**D5 — Both schedulers are `BackgroundService`s over `CompanyJobScope.ForEachCompanyAsync`, on `TimeProvider`, with
the Java's timing, sharing one switch.** `ExecutionFactJob`: first pass 3 minutes after start, then every 15 minutes;
per company, the fact refresh and then the rollup refresh, each in its own transaction
(`ExecutionFactScheduler.java`). `ReportJobWorker`: first pass 1 minute after start, then every 30 seconds; per
company, `RunPendingJobsAsync` (`ReportJobScheduler.java`). Both run for suspended companies too, as the Java does.
`Tcms:Reporting:Enabled` (default `true`, the Java's `matchIfMissing = true`) switches both jobs and the
`execution.results_changed` handler, because the Java's handler shares the scheduler's switch on purpose
(`FactRefreshOnResultsChanged.java`'s header).

| Option | Verdict | Why |
|---|---|---|
| Quartz.NET or Hangfire | rejected | A second scheduler and store; neither gets a company except through `CompanyJobScope`, the only way a job gets one (025 D36) |
| One job doing both refresh and report runs | rejected | The Java keeps two cadences (15 min vs 30 s) for stated reasons: the worker's interval is the whole latency of a report |
| Two `BackgroundService` + `PeriodicTimer` jobs on `TimeProvider`, per company through `ForEachCompanyAsync` | **chosen** | Inherits the per-company catch and 026 O2's `job.company` span (028 D4's shape) |

**D6 — `ReportingReadsAndNeverWritesTests` ports the Java rule as a computed scan of the .NET source text.** The Java
rule (`architecture/ReportingReadsAndNeverWritesTest`) has three parts: the corpus is the whole module and not empty
(more than 20 files, `DeliveryFacts` among them); no file writes `issue_fact` or `release` (an `INSERT INTO`,
`UPDATE`, `DELETE FROM`, `MERGE INTO` or `TRUNCATE` followed by either name, comments stripped); and only
`DeliveryFacts` names those tables. Its scope is the two tracker tables, not every other module's tables: the Java
module writes `case_health` and `case_flake` by design (D3).

| Option | Verdict | Why |
|---|---|---|
| A type-reference rule (`ModuleReferenceTests` style) | rejected | The crossing is SQL text; there is no type reference for a reference rule to see, and `ModuleReferenceTests` already refuses a project reference |
| The same three checks over `backend-dotnet/src/Tcms.Reporting/**/*.cs`, C# comments (`//`, `///`, `/* */`) stripped, the corpus check first | **chosen** | The Java's intent, computed (CLAUDE.md "a computed check, not a careful reading"); the vacuity check stops a moved folder from passing silently |

**D7 — `Tcms.Reporting` reads other modules' tables through SQL in its own query classes, never through a project
reference (028 D8, applied).** The Java `reporting` imports nothing from `repository`, `execution`, `documentation`
or `tracker`; it reads their tables with native SQL. `Tcms.Reporting.csproj` references foundation projects only.
The integration test project may reference `Tcms.Repository` and `Tcms.Execution` (`FailingRepeatedlyTests` drives
027's case-health recompute, `AggregateExecutionCrossCheckTests` 028's `IPlanStatistics`); `src/` may not. Reporting
ports its own `AggregationPolicy`, as the Java keeps two copies (`reporting/` and `execution/`).

**D8 — A `BothBackends` test that needs a finished report job reaches it through `Harness/ReportJobCompletion`.** On
.NET it runs `IReportJobRunner.RunPendingJobsAsync` in the project's company scope, as the Java test calls
`runner.runPendingJobs()`. On Java in compose the worker is on, so it polls `GET …/reports/jobs/{jobId}` until the
status is terminal.

| Option | Verdict | Why |
|---|---|---|
| Make every completion test DotnetOnly | rejected | The download bytes, the model URL and the regenerate-after-delete behaviour would never be proven against the Java (025 D17) |
| Shorten the Java worker's interval for the test run | rejected | The interval is a literal in `ReportJobScheduler.java` (`PT1M`, `PT30S`) with no property; changing it edits `backend/` |
| Poll on Java, bounded at 120 s (the first tick is 60 s after start, then every 30 s), and drive the runner on .NET | **chosen** | Both targets run the real pipeline; the bound fails loudly rather than waiting for ever. The Java run is slower, and Q3 records its time |

**D9 — The registration method is `AddTcmsReporting()` (B1, 2026-12-19; 028 D9, 029 D9, 030 D9).** Reading 1: task B1,
`AddReporting()`. Reading 2, **chosen**: every module's is `AddTcms<Module>()`.

**D10 — Reporting gates through its own internal `ProjectScope` over `IProjectAccess` (B1, 2026-12-19; 028 D10, 029 D10,
030 D10).** Reading 1: §3 and §5, 026's port of `ProjectService`'s gate. `Tcms.Project`'s `ProjectGate`/`GateResult` are
internal, and `RequirePermission`'s `403` names the key and answers an unreachable project with a `403`. Reading 2,
**chosen**: B5 creates `Tcms.Reporting/ProjectScope.cs`, shaped like `Tcms.Documentation/ProjectScope.cs`, and B7 reuses
it. The Java's `readGranted` and `writeGranted` make the same two checks, reach then key. `StatusKind` is
`Tcms.Http.Contract.StatusKind` (the column is a string).

**D11 — `Awaits-031` is one attribute, and its check is over attributes (B1, 2026-12-19; 030 D11, D18).** Reading 1: §2
and task Q1, `grep -rln 'Awaits-031' backend-dotnet/tests` prints nothing. It cannot: `Harness/ReportingRollupBinding.cs`
and `Execution/RollupAgreementTests.cs` name the category in doc comments that no task may edit. Reading 2, **chosen**:
`grep -rn 'Category("Awaits-031")' backend-dotnet/tests --include='*.cs'` prints nothing. Today it finds one attribute,
`RollupAgreementTests.RollupFixture` (12 tests, `DotnetOnly`), so Q1 takes no other class out and runs no Java for it.

**D12 — G1 expects 56 stubs, and its coverage base is the merge of 030, `c6ae2ca9` (B1, 2026-12-19; 027 D30, 030 D14).**
Reading 1: task G1, the base is the commit that added this plan file, `454d405c`, which predates 027–030 and so lists
their files too. Reading 2, **chosen**: `git diff --name-only --diff-filter=d c6ae2ca9 HEAD -- backend-dotnet/src`. 030
left 68 of 310 operations stubbed; this plan ports 12.

**D13 — B1 edits `TcmsModelTests` (B1, 2026-12-19).** Reading 1: task B1, whose gate names no `Server.UnitTests` run.
`TcmsModelTests` pins the host's exact table and company-filtered sets, so three new tables turn it red. Reading 2,
**chosen**: add the three to both sets and run `Tcms.Server.UnitTests` with the gate.

## Open questions

None.

## 6. Tasks

### B1 — `Tcms.Reporting`, its tables and its unit test project

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `src/Tcms.Reporting` exists with `AddReporting()` called by `TcmsApp`, registering its assembly as a
model module. Its `.csproj` references only foundation projects. `report_definition`, `report_artifact` and
`report_job` are scaffolded into `src/Tcms.Reporting/Persistence/` by `tools/scaffold.sh`.
`tests/Tcms.Reporting.UnitTests` exists in `Tcms.slnx` with a registration test. `SchemaModelTests` (025 Q2) and
`Tcms.ArchitectureTests` stay green.
**Depends on:** — (030 filed; D1).
**Budget:** ~80k — floor 25k, `be-dotnet` skills 8k, 030 Status and Decisions 6k, plan §1 §3 §5 D1 D3 D7 4k,
`be-dotnet.md` "Entities", `tools/scaffold.sh`, `TcmsPluralizer.cs` 6k, the 3 Java entities (~280 lines) 4k, scaffold
read-back 6k, project and test files 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, from the repo root `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- Read 030's `Status:` and `Decisions` first, and the 027–030 `As built` notes for the names §2 and §3 rely on (D1).
  Record every difference from this plan as a dated `D<n>`, and rewrite the affected blocks below in place.
- `tools/scaffold.sh Reporting report_artifact report_definition report_job`. Each table's singular is its Java
  name, so no `TcmsPluralizer.JavaNames` row. `report_job` has two foreign keys to `report_artifact` (`artifact_id`,
  `model_artifact_id`): two `HasOne<ReportArtifact>().WithMany()` relationships, no navigations (025 D27).
- `parameters` and `filter_snapshot` are `jsonb`. Keep whatever type the template maps them to (the Java holds them
  as JSON text), and say which in `As built`.
- Do not scaffold `execution_fact`, `suite_run_summary` or `plan_snapshot` (D3).
- Ledger: `ReportDefinition`, `ReportArtifact`, `ReportJob` → `scaffolded` with their `dotnet_type`.
- **Not in B1:** any behaviour on the entities, any endpoint (B2–B7).
- **As built (2026-12-19):** `src/Tcms.Reporting/ReportingServiceCollectionExtensions.cs` has `AddTcmsReporting()` (D9),
  called in `src/Tcms.Server/TcmsApp.cs` after `AddTcmsWork()`. The project references Http, Tenancy, Storage, Identity
  and Project, has the same row in `ModuleRules.Declarations` (not a leaf), and has
  `InternalsVisibleTo Tcms.Reporting.UnitTests`. `tools/scaffold.sh Reporting report_artifact report_definition
  report_job` wrote the three entities and configurations in `Persistence/` with no template or pluralizer change. All
  three are `ICompanyOwned`; `report_job` has two navigation-free relationships to `ReportArtifact`. `parameters` and
  `filter_snapshot` are `string` with `HasColumnType("jsonb")` (Postgres re-spaces `jsonb`, so compare parsed values).
  `format` and `status` are `string`, the `timestamptz` columns `DateTime`; no table has `lock_version`.
  `tests/Tcms.Reporting.UnitTests` holds `ReportingServices.Build()` and 5 tests, all seen red with `RegisterModule`
  removed. Ledger: the three → `scaffolded`. Gate: build with 0 warnings, format clean, architecture 52/52, reporting
  unit 5/5, Schema 100/100, `check.py` ok (reporting: 188 pending, 6 generated, 3 scaffolded); also `Server.UnitTests`
  66/66 (D13). No hand-written branch exists, so there is no coverage figure. **Unverified:** the Docker image was not
  rebuilt (its `Dockerfile` globs `src/`).

### Q1 — The fact log, the rollups and the sibling reads; the `Awaits-031` categories removed

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Reporting/`, the intent of `ExecutionFactRefreshTest`,
`FailingRepeatedlyTest`, `FlakeScoreTest`, `PlanSnapshotRefreshTest`, `SuiteRunSummaryRefreshTest` and
`SiblingProjectReadsTest` is ported, one DotnetOnly .NET class per Java class, each citing it. They drive
`IExecutionFactRefresh`, `IRollupRefresh`, `IExecutionSource` and `IDocumentationSource`, declared in
`src/Tcms.Reporting` with `Pending*` implementations (`NotImplementedException("B2")`, D2). Every new test is red on
`NotImplementedException` and nothing else. The one `[Category("Awaits-031")]` attribute, on
`RollupAgreementTests`, is removed (`grep -rn 'Category("Awaits-031")' backend-dotnet/tests --include='*.cs'` prints
nothing; D11), and that class is then red on `NotImplementedException("031")` from `ReportingRollupBinding`.
`TcmsAppFactory` sets `Tcms:Reporting:Enabled = false`.
**Depends on:** B1 (the project the interfaces live in; same solution).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 §5 D2 D3 4k, the 6 Java classes (2,830 lines) 32k,
the harness (`Seed.cs`, `DotnetOnlyTest.cs`, `TcmsAppFactory.cs`, `ReportingRollupBinding.cs`, 028's plan/run/execution
seeds) 6k, the `Awaits-031` tests read for their category 2k, ~11 files written 24k, runs 6k, churn ×1.2
**Gate: own tests** — in `backend-dotnet/`: `dotnet build Tcms.slnx`; `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads"`
(red only on `NotImplementedException`, counted from the TRX); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~RollupAgreement"` (12 red on `"031"`); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"` (green). No Java run: every class here is
`DotnetOnly`. Do not run the unfiltered suite.

- Results are seeded with 028's plan, run and execution seeds in `Harness/Seed.cs`; add fact-free seeds only where
  they are missing (as `tcms_owner`, the company set on each insert). Q2 and Q3 reuse them.
- `FailingRepeatedlyTests` drives 027's port of `repository.CaseHealthRecomputeService` (027's `As built` names it);
  the test project may reference `Tcms.Repository`, `src/Tcms.Reporting` may not (D7).
- `ExecutionFactRefreshTest`'s `ON CONFLICT` set-list nested class asserts which columns move. Keep its column lists
  as the Java test's literals.
- Ledger: each Java test class → `ported` to its .NET class.
- **Not in Q1:** making any test green (B2).

### Q2 — The three report computations

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Reporting/`, the intent of `AggregateSelectionTest`,
`AggregateVariabilityTest`, `AggregateVersionDivergenceTest`, `AggregateExecutionCrossCheckTest`,
`CoverageMatrixReportTest` and `RunSummaryReportTest` is ported, one DotnetOnly class each, citing it. They drive
`IAggregateExecutionReport` (pending → B3), `IRunSummaryReport` and `ICoverageMatrixReport` (pending → B4) through
`IReportComputation`, and build and read the `ReportModel` records and `ReportParameters` Q2 declares in
`src/Tcms.Reporting` (D2). Every test is red on `NotImplementedException` and nothing else (the Arrange step's fact
refresh, `"B2"`, is the right reason too).
**Depends on:** Q1 (the seeds; same test project).
**Budget:** ~135k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 D2 3k, the 6 Java classes (3,044 lines) 34k, the
Java `ReportModel` and `ReportParameters` for the declared shapes 3k, Q1's harness changes 3k, ~10 files written 24k,
runs 6k, churn ×1.2
**Gate: own tests** — in `backend-dotnet/`: `dotnet build Tcms.slnx`; `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~AggregateSelection|FullyQualifiedName~AggregateVariability|FullyQualifiedName~AggregateVersionDivergence|FullyQualifiedName~AggregateExecutionCrossCheck|FullyQualifiedName~CoverageMatrixReport|FullyQualifiedName~RunSummaryReport"`
(red for the right reason, counted from the TRX); Q1's filters (unchanged counts); the 025 filter
`FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops` (green). Do not run the unfiltered suite.

- Counts, percentages and orderings are the Java test's literals for its staged results; never a formula.
- `AggregateExecutionCrossCheckTests` compares the report with 028's `IPlanStatistics` (028 B7). Name the comparison
  exactly as the Java does: the report and the plan screen agree on recorded executions.
- `ReportModel` is data only: records with the Java member names, no logic. `ReportParameters.Parse`/`None` bodies
  throw `NotImplementedException("B3")`.
- Ledger: each Java test class → `ported`.
- **Not in Q2:** making any test green (B3, B4).

### Q3 — Report jobs, saved definitions and analytics, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Reporting/`, the intent of `ReportEndpointTest` (its 8 nested
classes as nested NUnit fixtures with the Java names: `Generating`, `Polling`, `Model`, `Listing`, `Capabilities`,
`Downloading`, `Definitions`, `Regenerating`), `ReportJobPipelineTest` (DotnetOnly over `IReportJobService`,
`IReportJobRunner`, `IReportReadService`, pending → B7) and `analytics/AnalyticsIsolationTest` (in
`Reporting/Analytics/`) is ported. `Harness/ReportJobCompletion` finishes a job on either target (D8). The
`BothBackends` tests pass against the Java backend in compose, and on .NET are red on `501`/`NotImplementedException`
and nothing else.
**Depends on:** Q2 (same test project).
**Budget:** ~125k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 D8 3k, the 3 Java classes (1,749 lines) 22k, the
contract's `/reports` and `/analytics` paths 5k, 030's tracker seed and 026's role-assignment seeds 3k, ~8 files
written 22k, two targets' runs 8k, churn ×1.2
**Gate: own tests** — from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in `backend-dotnet/`: `dotnet build Tcms.slnx`; `TCMS_TEST_TARGET=java
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory=BothBackends"` (all
pass); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~ReportEndpoint|FullyQualifiedName~ReportJobPipeline|FullyQualifiedName~AnalyticsIsolation"` (red
for the right reason, counted from the TRX); Q1's and Q2's filters (unchanged counts); `docker compose down` (`-v`
only if this session created `.env`). Do not run the unfiltered suite.

- The roles the Java test names (a lead holding `report:export`, the screen-only role holding `report:view`, a role
  holding neither, a member with no project grant) are seeded through 026's role-assignment seeds; the permission
  names are roles spec §A3's literals.
- `AnalyticsIsolationTests` seeds `issue_fact` and `release` rows with the seed 030 made of the Java
  `tracker/TrackerEndpointTestBase` (030's `As built` names it). If 030 left none reusable, seed them by SQL in `Seed`
  and record a `D<n>`.
- `ReportJobCompletion` on Java polls at most 120 s (D8); record the Java run's duration in `As built`.
- The `PDF` refusal, the capability list and the download's `Content-Disposition` and media type are the Java test's
  literals.
- Ledger: each Java test class → `ported`.
- **Not in Q3:** making any test green (B5, B7).

### B2 — The fact log, the rollups and the job that refreshes them

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's six classes pass on .NET, and so does 028's `RollupAgreementTests` (now that
`ReportingRollupBinding` calls `IExecutionFactRefresh` and `IRollupRefresh`). `ExecutionSource`,
`DocumentationSource`, `ExecutionFactRefreshService`, `RollupRefreshService`, `ReportingOptions` (validated on start),
the `execution.results_changed` handler and `ExecutionFactJob` (D5) are ported. The `Pending*` refresh and source
classes are deleted. `Tcms.Reporting.UnitTests` tests the job and the handler on `FakeTimeProvider` and the options'
four refusals. §4's B2 signals are emitted.
**Depends on:** Q3 (every `Q` test exists; same solution).
**Budget:** ~130k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §3 §4 §5 D3 D5 D7 5k, the Java
(~620 lines: `ExecutionSource` with 11 native statements, the two refresh services, `FactRefreshOnResultsChanged`,
`ExecutionFactScheduler`, `ReportingProperties`, `DocumentationSource`) 18k, the `queries.tsv` rows 3k, Q1's tests 6k,
`ReportingRollupBinding` and `RollupAgreementTests` 3k, ~14 files written 28k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(green), B1's gate tests, the coverage floor over the files B2 touched, from the repo root `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- The statements are the Java's text, kept with their `file:line` (D3): `projectRecordedExecutions`,
  `recomputeFailingRepeatedly`, `recomputeFlakeScores` in one transaction, in that order
  (`ExecutionFactRefreshService.refresh`); `insertNewSuiteRunSummaries`, `correctSuiteRunCounts`,
  `refreshPlanSnapshot`, `prunePlanSnapshot` in one transaction, in that order (`RollupRefreshService.refresh`).
- The handler calls the fact refresh, then the rollup refresh, and nothing else (`FactRefreshOnResultsChanged`). It is
  registered with `AddOutboxHandler<TEvent, THandler>(OutboxEvents.ResultsChanged)` (025 D36), into its own payload
  type, only when `Tcms:Reporting:Enabled`.
- Time comes from `TimeProvider` (`now` for `recomputeFailingRepeatedly` and the flake window), never a direct
  clock call (025 D11).
- `ReportingRollupBinding` is harness: replace its two bodies and change nothing else in `tests/`.
- Ledger: every type B2 ported → `ported`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** any computation (B3, B4); the report job (B7).

### B3 — The aggregate execution report and the computation seam

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `AggregateSelectionTests`, `AggregateVariabilityTests`, `AggregateVersionDivergenceTests` and
`AggregateExecutionCrossCheckTests` pass on .NET. `AggregateExecutionReport` (type `aggregate_execution`),
`AggregateSelection`, `AggregationPolicy`, `DataFreshness`, `ReportParameters`, `ReportHeaders`/`ReportHeader`,
`ReportComputations` and `ReportTypes` are ported, and `IAggregateExecutionReport`'s pending class is deleted. §4's B3
signals are emitted.
**Depends on:** B2 (the fact refresh the tests arrange with; same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 D2 D7 4k, the Java (~1,250 lines:
`AggregateExecutionReport` 731 with 8 native queries, `AggregateSelection`, `ReportParameters`, `ReportModel`,
`ReportComputation`, `ReportComputations`, `ReportTypes`, `ReportHeaders`, `ReportHeader`, `AggregationPolicy`,
`DataFreshness`) 26k, Q2's four aggregate classes 8k, ~16 files written 34k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~AggregateSelection|FullyQualifiedName~AggregateVariability|FullyQualifiedName~AggregateVersionDivergence|FullyQualifiedName~AggregateExecutionCrossCheck)&TestCategory!~Awaits"`
(green), B2's integration filter (green), the coverage floor over the files B2 and B3 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- The 8 native queries (`AggregateExecutionReport#totals`, `#statuses`, `#groups`, `#featureGroups`,
  `#inconsistentCases`, `#versionDivergence`, `#automationSplit`, `#retryOutcomes`) keep their SQL verbatim with
  their `file:line`.
- `AggregationPolicy` is reporting's own (D7); never reference `Tcms.Execution`.
- `ReportComputations` takes `IEnumerable<IReportComputation>` and refuses two computations claiming one type, with
  the Java's message; `ReportTypes`' refusal sentences list the supported types sorted, as the Java does.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B3:** the run summary and coverage matrix (B4); rendering (B6).

### B4 — The run summary and the coverage matrix

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `RunSummaryReportTests` and `CoverageMatrixReportTests` pass on .NET. `RunSummaryReport` (type
`run_summary`) and `CoverageMatrixReport` (type `coverage_matrix`) are ported as `IReportComputation`s, their pending
classes are deleted, and `ReportComputations` lists all three types. B3's span and histogram carry both types.
**Depends on:** B3 (the computation seam; same solution).
**Budget:** ~100k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 3k, the Java (~600 lines: `RunSummaryReport` 323
with 4 native queries, `CoverageMatrixReport` 279 with 1) 12k, B3's seam 4k, Q2's two classes 5k, ~8 files written 18k,
runs 6k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~RunSummaryReport|FullyQualifiedName~CoverageMatrixReport)&TestCategory!~Awaits"` (green), B2's
and B3's integration filters (green), the coverage floor over the files B2–B4 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `RunSummaryReport#totals`, `#statuses`, `#testers`, `#suites` and `CoverageMatrixReport#latestResults` keep their
  SQL verbatim with their `file:line`. Tester names come through 026's `IPeopleDirectory`, as the Java's
  `PeopleDirectory`.
- `CoverageMatrixReport` reads the documentation side through B2's `DocumentationSource`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** rendering (B6); the job (B7).

### B5 — Saved report definitions, the delivery analytics and the tracker-table rule

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `AnalyticsIsolationTests` and the `ReportEndpointTests` `Definitions` fixture pass on .NET.
`listReportDefinitions`, `createReportDefinition`, `deleteReportDefinition`, `getBurnUp`, `getCycleTime` and
`getCumulativeFlow` are ported in `ReportDefinitionEndpoints` and `AnalyticsEndpoints`, and their stubs are gone.
`Tcms.Reporting.UnitTests` ports `BurnUpServiceTest`, `CycleTimeServiceTest`, `FlowServiceTest` and the `AnalyticsFacts`
fixture. `Tcms.ArchitectureTests` holds `ReportingReadsAndNeverWritesTests` (D6), and its ledger row is `ported`. §4's
B5 spans are emitted.
**Depends on:** B4 (same solution).
**Budget:** ~125k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 D6 4k, the Java (~720 lines:
`ReportDefinitionService`, `ReportDefinition`, `ReportDefinitionController`, `ReportDefinitionView`; `DeliveryFacts`
with 4 native reads, `BurnUpService`, `CycleTimeService`, `FlowService`, `AnalyticsController`, `AnalyticsViews`) 14k,
the three unit tests and `AnalyticsFacts` 4k, `architecture/ReportingReadsAndNeverWritesTest` 2k, Q3's two bound
fixtures 5k, ~18 files written 34k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test
tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~AnalyticsIsolation|(FullyQualifiedName~ReportEndpoint&FullyQualifiedName~Definitions.))&TestCategory!~Awaits"`
(green), B2–B4's integration filters (green), the coverage floor over the files B2–B5 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `IDeliveryFacts` is the seam the unit tests fake (`AnalyticsFacts : IDeliveryFacts`, the Java's hand-rolled
  subclass). `DeliveryFacts#release`, `#releaseScope`, `#completedSince`, `#flowPopulation` keep their SQL verbatim
  with their `file:line`, and `DeliveryFacts.cs` is the only file in `src/Tcms.Reporting` naming `issue_fact` or
  `release` (D6).
- The analytics answers are the generated contract models (`Tcms.Http.Contract.BurnUpReport`, `CycleTimeReport`,
  `CumulativeFlowReport` and their point and band records, already `generated` in the ledger).
- A saved definition belongs to its owner: the list is the caller's, someone else's definition is `404`, and
  `report:view` is enough to save (`ReportEndpointTest` `Definitions`). `deleteReportDefinition` leaves the jobs and
  artifacts it produced (`ON DELETE SET NULL`).
- `ReportingReadsAndNeverWritesTests`: three checks over `backend-dotnet/src/Tcms.Reporting/**/*.cs`, C# comments
  stripped, the corpus check first (more than 20 files, `DeliveryFacts.cs` among them). Find the source tree the way
  `ProjectGraph` finds `src/`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B5:** regenerating from a definition (`ReportEndpointTests` `Regenerating`, B7), which needs
  `generateReport`.

### B6 — The renderers: HTML, Markdown and JSON

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `HtmlReportRenderer`, `MarkdownReportRenderer`, `JsonReportRenderer` (D4), the `IReportRenderer`
seam, `ReportRenderers` (the registry, refusing two renderers for one format), `ReportFormat`, `ReportDocument` and the
capabilities view are ported. `Tcms.Reporting.UnitTests` ports `ReportRenderingTest` (its 7 nested classes) and
`ReportCapabilitiesTest`, green. §4's B6 span is emitted.
**Depends on:** B5 (same solution).
**Budget:** ~95k — floor 25k, `be-dotnet` skills 8k, plan §4 D4 3k, the Java (~300 lines, comment-heavy:
`HtmlReportRenderer`, `MarkdownReportRenderer`, `JsonReportRenderer`, `ReportRenderers`, `ReportRenderer`,
`ReportFormat`, `ReportDocument`, `ReportCapabilitiesView`) 10k, the two unit tests (406 lines) 6k, the contract's
`generateReport` format enum and `ReportCapabilities` 3k, ~10 files written 22k, runs 4k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, B2–B5's integration filters (green), the coverage floor over the files
B2–B6 touched, `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- HTML escapes exactly `&`, `<`, `>`, `"`, `'` in one `Text` function that every string goes through
  (`HtmlReportRenderer.java:209-231`); a blank value renders `—`. No `<script>`, `<link>`, `<img>` or absolute URL; the
  CSS is the Java's inline block; charts are labelled `div` bars with the number beside each.
- Markdown escapes pipes and flattens newlines in cells (`MarkdownReportRenderer.java:127-133`); a series degrades to
  a table.
- Every renderer writes `\n` line ends and invariant-culture numbers, and takes no timestamp from a clock: every time
  on the page comes from the document. The HTML media type is `text/html; charset=utf-8`.
- `ReportCapabilitiesTests` reads `docs/specs/openapi.yaml` linked into the unit test output (the `RepositoryFiles`
  way, as 028 B8 linked `report.json`), never a copy.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B6:** storing, serving or queuing anything (B7).

### B7 — Report jobs: request, worker, poll, model, download and capabilities

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `ReportEndpointTests` (every nested fixture) and `ReportJobPipelineTests` pass on .NET.
`generateReport`, `getReportCapabilities`, `listReportJobs`, `readReportJob`, `readReportModel` and
`downloadReportArtifact` are ported in `ReportEndpoints`, and their stubs are gone. `ReportJobService`,
`ReportJobRunner`, `ReportReadService` and `ReportJobWorker` (D5) are ported, and the three pending classes are
deleted. Artifacts go through `IReportStore`. `ReportJobService` declares `MaxIdempotencyKey = 200` and
`IdempotencyKeyCapTests` stays green. §4's B7 signals are emitted. Every `reporting` ledger row is non-`pending`.
**Depends on:** B6 (the renderers; same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §3 §4 §5 D5 D8 5k, the Java (~950
lines: `ReportJobRunner`, `ReportJobService`, `ReportController`, `ReportReadService`, `ReportJob`, `ReportArtifact`,
`ReportJobScheduler`, `ReportJobView`, `ReportJobStatus`, the three repositories) 22k, Q3's two classes 10k, B2's
refresh seam and B6's registry 3k, ~16 files written 34k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap"`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ReportEndpoint|FullyQualifiedName~ReportJobPipeline)&TestCategory!~Awaits"` (green), `dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Reporting.|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(every reporting class green), the coverage floor over the files B2–B7 touched, `uv run scripts/dotnet-port/check.py
--module reporting --strict`. Do not run the unfiltered suite.

- The runner's steps keep the Java's boundaries (`ReportJobRunner.java`): reap jobs `RUNNING` longer than
  `StuckJobTimeout` to `FAILED` with the Java's message; claim one `PENDING` job (oldest first) in its own transaction;
  compute in a transaction that first runs the fact refresh synchronously, so the watermark is exact; render and
  store outside any transaction; complete in a last one. `artifact_id` is set last, after the bytes are stored.
- Every job also stores the JSON model beside the requested format; `readReportModel` is `404` when the job has no
  model, and `ReportJob.modelUrl` is null in exactly those cases.
- A refusal the parameters cause (`ReportParameters`' sentences) is the job's `error`; anything else is the Java's
  unexplained-failure message, never the exception text.
- A replayed `Idempotency-Key` answers `200` with the first job; a new one answers `202` with a `Location` that
  resolves (`ReportEndpointTest` `Generating`).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B7:** anything outside `reporting`.

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run, except `Awaits-*`. The `BothBackends` tests pass
against Java as well. The tests that left `Awaits-031` pass on .NET. Branch coverage is ≥ 80% over the plan's
hand-written `src/` files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting
--strict` passes, and the `com.tcms.architecture.ReportingReadsAndNeverWritesTest` ledger row is `ported`.
`ContractRouteTableTests` reports **56 of 310 stubbed** (030's 68 minus 12; D12). The telemetry smoke finds every §4 signal.
`Status:` names what is built, what is unverified, and plan 032's starting facts.
**Depends on:** B7 (and through it every task above).
**Budget:** ~115k — floor 25k, `be-dotnet` skills 8k, plan §4 4k, the whole set's read-back 14k + 2k × 10 tasks,
the fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting --strict
awk -F'\t' '$1=="com.tcms.architecture.ReportingReadsAndNeverWritesTest"' backend-dotnet/port/ledger.tsv   # → ported
cd backend-dotnet
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in ArchitectureTests Server.UnitTests Reporting.UnitTests; do dotnet test tests/Tcms.$p || break; done
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory!~Awaits"
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~RollupAgreement&TestCategory!~Awaits"   # the one class Q1 took out of Awaits-031
(cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory=BothBackends"
git diff --name-only --diff-filter=d c6ae2ca9 HEAD -- backend-dotnet/src   # D12
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f ../deploy/local/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory!~Awaits"
../deploy/local/smoke.sh <trace-id> tcms.reporting.facts.projected tcms.reporting.rollups.written tcms.reporting.compute.duration tcms.reporting.jobs tcms.reporting.artifact.size
docker compose -f ../deploy/local/docker-compose.yml down -v
```

- The smoke checks the spans `reporting.facts.refresh`, `reporting.rollups.refresh`, `reporting.compute`,
  `reporting.analytics.burn_up`, `reporting.analytics.cycle_time`, `reporting.analytics.flow`, `reporting.render`,
  `reporting.job.request`, `reporting.job.run` by name in Tempo, as well as the metrics above.
- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only what
  failed, then the whole set once to close. A failure that moves between runs is an isolation defect fixed in the
  harness, never retried until green.
- This gate runs this plan's tests and the tests this plan took out of `Awaits-031`. It runs no other plan's tests.
- Write plan 032's starting facts into `Status:`: the stub count, the `Awaits-*` counts per plan (`Awaits-032` and any
  left by 026–030), `Tcms:Reporting:Enabled` in `TcmsAppFactory`, `ReportJobCompletion`, and `check.py`'s per-module
  counts.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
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
stays exactly as it is; `Q` tasks and G1 only run it). This plan starts only after plan 030 is filed; plan 032
starts only after this one is filed.

What runs together: nothing. Every task shares one solution and one build tree, so each waits for the one above.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| B1 | `be` | `be-dotnet` | none | — | ~80k |
| Q1 | `qa` | `qa-api-dotnet` | B1 | — | ~140k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~135k |
| Q3 | `qa` | `qa-api-dotnet` | Q2 | — | ~125k |
| B2 | `be` | `be-dotnet` | Q3 | — | ~130k |
| B3 | `be` | `be-dotnet` | B2 | — | ~140k |
| B4 | `be` | `be-dotnet` | B3 | — | ~100k |
| B5 | `be` | `be-dotnet` | B4 | — | ~125k |
| B6 | `be` | `be-dotnet` | B5 | — | ~95k |
| B7 | `be` | `be-dotnet` | B6 | — | ~140k |
| G1 | `be` | `be-dotnet` | B7 | — | ~115k |

B1 has landed (2026-12-19); every prompt below is live.

---

### Q1 — The fact log, the rollups and the sibling reads; the Awaits-031 categories removed (qa-api-dotnet, qa)

````
Depends on: B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/031-dotnet-port-reporting.md: port the fact-log, rollup and
sibling-read tests as DotnetOnly tests over interfaces you declare, see them red for the right reason, and take every
Awaits-031 category off the earlier plans' tests.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/qa-api-dotnet.md.
2. The plan: §2 (the Awaits rule), §3 (the classified tests, the ports table, the tables reporting reads and
   writes), §5, D2, D3, D7, task Q1, and "Close-out — every task". B1's As built and any D<n> B1 added. Plan 026 §2
   and D3; plan 028 D7 (docs/plans/implemented/028-dotnet-port-execution.md).
3. backend-dotnet/tests/Tcms.IntegrationTests/Harness/: DotnetOnlyTest.cs, Seed.cs and its partials Seed.Plan.cs,
   Seed.Run.cs, Seed.Execution.cs (028's seeds), TcmsAppFactory.cs, ReportingRollupBinding.cs, CaseHealthBinding.cs.
4. Execution/RollupAgreementTests.cs, for its category and subject only: it holds the one Awaits-031 attribute (D11).
5. The Java classes, one at a time as you port each: backend/src/test/java/com/tcms/reporting/
   ExecutionFactRefreshTest, FailingRepeatedlyTest, FlakeScoreTest, PlanSnapshotRefreshTest,
   SuiteRunSummaryRefreshTest, SiblingProjectReadsTest.

Deliverable: in tests/Tcms.IntegrationTests/Reporting/, one DotnetOnly .NET class per Java class above, each citing
it, driving IExecutionFactRefresh, IRollupRefresh, IExecutionSource and IDocumentationSource, which you declare in
src/Tcms.Reporting (public: the integration project uses them) with Pending* implementations throwing
NotImplementedException("B2"), registered by AddTcmsReporting(). Every new test is red on NotImplementedException and
nothing else. The one Awaits-031 attribute, on RollupAgreementTests.RollupFixture, is removed
(`grep -rn 'Category("Awaits-031")' backend-dotnet/tests --include='*.cs'` prints nothing; doc comments still name the
category and stay); those 12 tests are then red on NotImplementedException("031") from ReportingRollupBinding.
TcmsAppFactory sets Tcms:Reporting:Enabled = false. Ledger: each Java class → `ported`.

Build:
- Each interface carries only the members its tests call, named after the Java methods (caseLabels →
  CaseLabelsAsync), returning the Java's shapes as records.
- Seed results with 028's seeds; add missing seeds as tcms_owner with the company set on each insert. Q2 and Q3
  reuse them.

Traps:
- FailingRepeatedlyTests drives 027's Tcms.Repository.Health.ICaseHealthRecompute (RecomputeAsync(HealthTrigger, ct);
  a one-argument extension exists). The test project may reference Tcms.Repository; src/Tcms.Reporting may not (D7).
- The ON CONFLICT nested class's column lists, and every count, are the Java test's literals; never derived.
- Removing a category is the only edit you make to another plan's test; never touch its body. ReportingRollupBinding
  stays as 028 left it: B2 binds it.

Gate (own tests): in backend-dotnet/: `dotnet build Tcms.slnx`; `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads"`
(red only on NotImplementedException — classify from the TRX); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~RollupAgreement"` (12 red on "031"); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"` (green). No Java run: every class here
is DotnetOnly. Do not run the unfiltered suite.

Not in Q1: making any test green (B2).

Commit: `test(dotnet): fact log and rollup tests; Awaits-031 removed (031 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — The three report computations (qa-api-dotnet, qa)

````
Depends on: Q1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/031-dotnet-port-reporting.md: port the aggregate, run-summary and
coverage-matrix tests as DotnetOnly tests over the computation seam you declare.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/qa-api-dotnet.md.
2. The plan: §3 (the classified tests, the ports table), §5, D2, D7, task Q2, and "Close-out — every task". Q1's As
   built (the seeds and interfaces it added).
3. The Java shapes you declare: backend/src/main/java/com/tcms/reporting/ReportModel, ReportParameters,
   ReportComputation (member names and signatures only).
4. The Java classes, one at a time as you port each: backend/src/test/java/com/tcms/reporting/AggregateSelectionTest,
   AggregateVariabilityTest, AggregateVersionDivergenceTest, AggregateExecutionCrossCheckTest,
   CoverageMatrixReportTest, RunSummaryReportTest.

Deliverable: the six classes' intent in tests/Tcms.IntegrationTests/Reporting/, DotnetOnly, each citing its Java
class. Declared in src/Tcms.Reporting: IReportComputation (Type, ComputeAsync(projectId, parameters, ct) →
ReportModel); IAggregateExecutionReport (PendingAggregateExecutionReport → NotImplementedException("B3")),
IRunSummaryReport and ICoverageMatrixReport (Pending* → NotImplementedException("B4")); the ReportModel record family
(Section, Table, Entry, Series, Point) with the Java member names, data only; ReportParameters with Parse and None
whose bodies throw NotImplementedException("B3"). Every test is red on NotImplementedException and nothing else (the
Arrange step's fact refresh, "B2", is the right reason too). Ledger: each → `ported`.

Traps:
- Counts, percentages and orderings are the Java test's literals for its staged results; never a formula.
- AggregateExecutionCrossCheckTests compares the report with 028's IPlanStatistics: the test project may reference
  Tcms.Execution; src/Tcms.Reporting may not (D7).
- ReportModel carries no logic; the refusals ReportRenderingTest pins ("the model refuses what a renderer cannot
  draw") are B6's, not yours.

Gate (own tests): in backend-dotnet/: `dotnet build Tcms.slnx`; `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~AggregateSelection|FullyQualifiedName~AggregateVariability|FullyQualifiedName~AggregateVersionDivergence|FullyQualifiedName~AggregateExecutionCrossCheck|FullyQualifiedName~CoverageMatrixReport|FullyQualifiedName~RunSummaryReport"`
(red for the right reason — classify from the TRX); Q1's filters (unchanged counts); `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
(green). Do not run the unfiltered suite.

Not in Q2: making any test green (B3, B4).

Commit: `test(dotnet): report computation tests (031 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q3 — Report jobs, saved definitions and analytics, proven against Java (qa-api-dotnet, qa)

````
Depends on: Q2
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q3 of docs/plans/031-dotnet-port-reporting.md: port the report endpoint, job pipeline
and analytics isolation tests, prove the HTTP ones on the Java backend, and see them red on .NET for the right
reason.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/qa-api-dotnet.md.
2. The plan: §3 (the classified tests, the 12 operations), §5, D2, D8, task Q3, and "Close-out — every task". Q1's and
   Q2's As built.
3. backend-dotnet/tests/Tcms.IntegrationTests/Harness/: Target.cs, ApiClient.cs, BothBackendsTest.cs,
   SessionTokenProvider.cs, Seed.cs and its partials (026's role-assignment seeds; 030's tracker seed is Seed.Issue.cs
   and Seed.Board.cs; Seed.Tracker.cs is 029's tracker bindings), Clients/ReleaseClient.cs, TrackerEventDelivery.cs.
4. docs/specs/openapi.yaml: the /projects/{projectId}/reports and /analytics paths only.
5. The Java classes, one at a time as you port each: backend/src/test/java/com/tcms/reporting/ReportEndpointTest,
   ReportJobPipelineTest, analytics/AnalyticsIsolationTest.

Deliverable: in tests/Tcms.IntegrationTests/Reporting/ (Analytics/ for the analytics class), ReportEndpointTests with
nested NUnit fixtures keeping the Java names (Generating, Polling, Model, Listing, Capabilities, Downloading,
Definitions, Regenerating), BothBackends; ReportJobPipelineTests, DotnetOnly over IReportJobService, IReportJobRunner
and IReportReadService, which you declare in src/Tcms.Reporting with Pending* implementations
(NotImplementedException("B7")); AnalyticsIsolationTests, BothBackends. Harness/ReportJobCompletion finishes a job:
on .NET it runs IReportJobRunner.RunPendingJobsAsync in the project's company scope, on Java it polls GET
…/reports/jobs/{jobId} until the status is terminal, at most 120 s (D8). BothBackends tests pass against Java in
compose; on .NET red on 501/NotImplementedException and nothing else. Ledger: each → `ported`.

Traps:
- Permission names, the PDF refusal sentence, the capability list, the Content-Disposition and the media types are
  the Java test's literals; never derived.
- B tasks filter on the nested names (`FullyQualifiedName~Definitions.`): keep them exactly.
- No Seed partial inserts issue_fact or release: 030 fills issue_fact from the outbox, on a frozen clock. If neither
  the API nor that delivery gives the rows the Java test stages, seed them by SQL in Seed and record a D<n>.
- Record the Java run's duration in As built: the Java worker's first tick is 60 s after start.

Gate (own tests): from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in backend-dotnet/: `dotnet build Tcms.slnx`; `TCMS_TEST_TARGET=java
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory=BothBackends"` (all
pass); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~ReportEndpoint|FullyQualifiedName~ReportJobPipeline|FullyQualifiedName~AnalyticsIsolation"` (red
for the right reason — classify from the TRX); Q1's and Q2's filters (unchanged counts); `docker compose down` (`-v`
only if you created .env, and then delete it). Do not run the unfiltered suite.

Not in Q3: making any test green (B5, B7).

Commit: `test(dotnet): report endpoint, job and analytics tests proven on Java (031 Q3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — The fact log, the rollups and the job that refreshes them (be-dotnet, be)

````
Depends on: Q3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/031-dotnet-port-reporting.md: the execution fact log, the two rollups,
their per-company job and their outbox handler; and binding 028's ReportingRollupBinding.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Tenancy B5": the outbox and CompanyJobScope; "Known unknowns":
   BackgroundService).
2. .claude/rules/be-dotnet/dotnet-jobs.md and dotnet-config.md.
3. The plan: §3 (the events table, the tables reporting writes), §4 (B2's signals), §5, D3, D5, D7, task B2, and
   "Close-out — every task". Plan 028 D4 (the job shape) and D7 (the binding).
4. Q1's tests and the interfaces it declared; tests/Tcms.IntegrationTests/Harness/ReportingRollupBinding.cs and
   Execution/RollupAgreementTests.cs.
5. backend-dotnet/port/queries.tsv rows for ExecutionSource and DocumentationSource.
6. The Java, as you port each: backend/src/main/java/com/tcms/reporting/ExecutionSource, ExecutionFactRefreshService,
   RollupRefreshService, FactRefreshOnResultsChanged, ExecutionFactScheduler, ReportingProperties,
   DocumentationSource; backend/src/main/resources/application.yml:378-390 (the defaults).

Deliverable: Q1's six classes pass on .NET, and so does RollupAgreementTests. ExecutionSource, DocumentationSource,
ExecutionFactRefreshService, RollupRefreshService, ReportingOptions (← Tcms:Reporting, validated on start with the
Java's four refusal sentences), the execution.results_changed handler and ExecutionFactJob are ported; the Pending*
classes Q1 declared are deleted. ReportingRollupBinding's two bodies call IExecutionFactRefresh and IRollupRefresh.
Tcms.Reporting.UnitTests tests the job and the handler on FakeTimeProvider and the options' refusals. Spans
reporting.facts.refresh, reporting.rollups.refresh; metrics tcms.reporting.facts.projected ({fact}),
tcms.reporting.rollups.written ({row}, table).

Build:
- Statements are the Java text with their file:line (D3). Fact refresh: projectRecordedExecutions,
  recomputeFailingRepeatedly, recomputeFlakeScores, one transaction, that order. Rollup refresh:
  insertNewSuiteRunSummaries, correctSuiteRunCounts, refreshPlanSnapshot, prunePlanSnapshot, one transaction, that
  order.
- ExecutionFactJob (D5): BackgroundService + PeriodicTimer on TimeProvider, first pass 3 min after start, then every
  15 min; per company through CompanyJobScope.ForEachCompanyAsync, facts then rollups, each its own transaction.
- The handler: AddOutboxHandler<TEvent, THandler>(OutboxEvents.ResultsChanged), its own payload type, facts then
  rollups. It and the job are registered only when Tcms:Reporting:Enabled (default true).

Traps:
- An instance scope (EnterInstance) sets the GUC to '' and every statement matches zero rows and
  "succeeds": refuse it explicitly, the port of CompanyContext.require().
- Time from TimeProvider, never a direct clock (025 D11). .NET 10's BackgroundService runs ExecuteAsync off-thread:
  tests await ExecuteTask.WaitAsync(timeout).
- ReportingRollupBinding is harness: replace its two bodies and nothing else in tests/.
- Enabled is read at registration: AddTcmsReporting(IConfiguration? = null), TcmsApp passing builder.Configuration, as
  AddTcmsRepository does (plan 027 D29(2)). A WebApplicationFactory UseSetting can arrive late for such a read (029 B3
  found it in time): check that the test host really runs neither the job nor the handler.
- The job's PeriodicTimer is created in StartAsync (027 D29(4)).
- tests/Tcms.Reporting.UnitTests: the host is ReportingServices.Build() (tenancy + reporting, ValidateOnBuild), so give
  it the configuration and a substitute for each foundation port a new service takes; FakeTimeProvider needs a
  Microsoft.Extensions.TimeProvider.Testing PackageReference.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(green), `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~Schema"`, the coverage floor over the files B2 touched, from the repo root `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

Not in B2: any computation (B3, B4); the report job (B7).

Commit: `feat(dotnet): execution fact log, rollups and their refresh job (031 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — The aggregate execution report and the computation seam (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/031-dotnet-port-reporting.md: the aggregate execution report, and the
seam every report computation plugs into.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (the ports table), §4 (B3's signals), §5, D2, D7, task B3, and "Close-out — every task".
3. Q2's four Aggregate* test classes and the seam Q2 declared (IReportComputation, IAggregateExecutionReport,
   ReportModel, ReportParameters).
4. backend-dotnet/port/queries.tsv rows for AggregateExecutionReport.
5. The Java, as you port each: backend/src/main/java/com/tcms/reporting/AggregateExecutionReport,
   AggregateSelection, AggregationPolicy, DataFreshness, ReportParameters, ReportModel, ReportComputation,
   ReportComputations, ReportTypes, ReportHeaders, ReportHeader.

Deliverable: Q2's AggregateSelectionTests, AggregateVariabilityTests, AggregateVersionDivergenceTests and
AggregateExecutionCrossCheckTests pass on .NET. AggregateExecutionReport (type aggregate_execution),
AggregateSelection, AggregationPolicy, DataFreshness, ReportParameters, ReportHeaders/ReportHeader,
ReportComputations and ReportTypes are ported; the aggregate pending class is deleted. Span reporting.compute
(report_type); histogram tcms.reporting.compute.duration (s, report_type).

Build:
- The 8 native queries (#totals, #statuses, #groups, #featureGroups, #inconsistentCases, #versionDivergence,
  #automationSplit, #retryOutcomes) keep their SQL verbatim with their file:line.
- ReportComputations takes IEnumerable<IReportComputation> and refuses two computations claiming one type with the
  Java's message; ReportTypes' refusals list the supported types sorted.

Traps:
- AggregationPolicy is reporting's own; never reference Tcms.Execution (D7).
- ReportingServices.Build() (unit tests) validates on build: a new service that takes a foundation port
  (IPeopleDirectory, IProjectAccess, IReportStore) needs a substitute there.
- ReportParameters' refusal sentences are shared by every bad request ("one wording"): keep the Java's text.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~AggregateSelection|FullyQualifiedName~AggregateVariability|FullyQualifiedName~AggregateVersionDivergence|FullyQualifiedName~AggregateExecutionCrossCheck)&TestCategory!~Awaits"`
(green), `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(green), the coverage floor over the files B2 and B3 touched, from the repo root `uv run scripts/dotnet-port/check.py`.
Do not run the unfiltered suite.

Not in B3: the run summary and coverage matrix (B4); rendering (B6).

Commit: `feat(dotnet): aggregate execution report and computation seam (031 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — The run summary and the coverage matrix (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/031-dotnet-port-reporting.md: the run summary and coverage matrix
reports.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3, §4 (B3's span and histogram, which B4 reuses), task B4, and "Close-out — every task". B3's As
   built (the seam's final shape).
3. Q2's RunSummaryReportTests and CoverageMatrixReportTests.
4. backend-dotnet/port/queries.tsv rows for RunSummaryReport and CoverageMatrixReport.
5. The Java, as you port each: backend/src/main/java/com/tcms/reporting/RunSummaryReport, CoverageMatrixReport.

Deliverable: Q2's RunSummaryReportTests and CoverageMatrixReportTests pass on .NET. RunSummaryReport (type
run_summary) and CoverageMatrixReport (type coverage_matrix) are IReportComputations; their pending classes are
deleted; ReportComputations lists all three types. reporting.compute and tcms.reporting.compute.duration carry both
types.

Traps:
- RunSummaryReport#totals, #statuses, #testers, #suites and CoverageMatrixReport#latestResults keep their SQL
  verbatim with their file:line. Tester names come through 026's IPeopleDirectory, as the Java's PeopleDirectory.
- CoverageMatrixReport reads the documentation side through B2's DocumentationSource, never a Tcms.Documentation
  reference (D7).
- ReportingServices.Build() (unit tests) validates on build: a new service that takes a foundation port
  (IPeopleDirectory, IProjectAccess, IReportStore) needs a substitute there.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~RunSummaryReport|FullyQualifiedName~CoverageMatrixReport|FullyQualifiedName~Aggregate|FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(green), the coverage floor over the files B2–B4 touched, from the repo root `uv run scripts/dotnet-port/check.py`.
Do not run the unfiltered suite.

Not in B4: rendering (B6); the job (B7).

Commit: `feat(dotnet): run summary and coverage matrix reports (031 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — Saved report definitions, the delivery analytics and the tracker-table rule (be-dotnet, be)

````
Depends on: B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/031-dotnet-port-reporting.md: saved report definitions, burn-up, cycle
time and cumulative flow, and the architecture rule that reporting writes no tracker table.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Seams and conventions": endpoints).
2. .claude/rules/be-dotnet/dotnet-api.md.
3. The plan: §3 (operations, the ports table), §4 (B5's spans), §5, D6, D7, task B5, and "Close-out — every task".
4. Q3's AnalyticsIsolationTests and the ReportEndpointTests Definitions fixture.
5. backend-dotnet/port/queries.tsv rows for DeliveryFacts; backend-dotnet/src/Tcms.Documentation/ProjectScope.cs.
6. The Java, as you port each: backend/src/main/java/com/tcms/reporting/ReportDefinitionService, ReportDefinition,
   ReportDefinitionController, ReportDefinitionView; reporting/analytics/DeliveryFacts, BurnUpService,
   CycleTimeService, FlowService, AnalyticsController, AnalyticsViews; the unit tests
   reporting/analytics/BurnUpServiceTest, CycleTimeServiceTest, FlowServiceTest, AnalyticsFacts; and
   backend/src/test/java/com/tcms/architecture/ReportingReadsAndNeverWritesTest.

Deliverable: Q3's AnalyticsIsolationTests and the ReportEndpointTests Definitions fixture pass on .NET.
listReportDefinitions, createReportDefinition, deleteReportDefinition (ReportDefinitionEndpoints), getBurnUp,
getCycleTime, getCumulativeFlow (AnalyticsEndpoints) are ported and off the stub table. Tcms.Reporting.UnitTests ports
the three analytics unit tests with AnalyticsFacts : IDeliveryFacts. Tcms.ArchitectureTests holds
ReportingReadsAndNeverWritesTests (D6); its ledger row is `ported`. Spans reporting.analytics.burn_up,
reporting.analytics.cycle_time, reporting.analytics.flow.

Build:
- IDeliveryFacts, with DeliveryFacts' four reads (#release, #releaseScope, #completedSince, #flowPopulation) as SQL
  verbatim with their file:line. The answers are the generated contract models (Tcms.Http.Contract.BurnUpReport,
  CycleTimeReport, CumulativeFlowReport and their records).
- ReportingReadsAndNeverWritesTests: over backend-dotnet/src/Tcms.Reporting/**/*.cs, C# comments stripped: the corpus
  is more than 20 files with DeliveryFacts.cs among them; no INSERT INTO / UPDATE / DELETE FROM / MERGE INTO /
  TRUNCATE of issue_fact or release; only DeliveryFacts.cs names those tables. Find src/ the way ProjectGraph does.

Traps:
- The gate is reporting's own internal ProjectScope over IProjectAccess (D10), which you create shaped like
  Tcms.Documentation's: GateAsync → Unreachable (bodiless 404), Denied (403), Allowed. Not RequirePermission, and
  Tcms.Project's ProjectGate is internal. The Java's readGranted and writeGranted are the same two checks. A bare
  `Project` collides with the namespace (`using ProjectEntity = Tcms.Project.Persistence.Project;`). Unit host:
  ReportingServices.Build() needs an IProjectAccess substitute. A saved definition is its owner's: the list is the caller's, someone else's is 404, report:view is enough to save.
- deleteReportDefinition leaves the jobs and artifacts it produced (ON DELETE SET NULL).
- The rule's scope is the two tracker tables only: reporting writes case_health and case_flake by design (D3, D6).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test
tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~AnalyticsIsolation|(FullyQualifiedName~ReportEndpoint&FullyQualifiedName~Definitions.))&TestCategory!~Awaits"`
(green), `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~RunSummaryReport|FullyQualifiedName~CoverageMatrixReport|FullyQualifiedName~Aggregate|FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(green), the coverage floor over the files B2–B5 touched, from the repo root `uv run scripts/dotnet-port/check.py`.
Do not run the unfiltered suite.

Not in B5: regenerating from a definition (Regenerating fixture, B7).

Commit: `feat(dotnet): report definitions and delivery analytics (031 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B6 — The renderers: HTML, Markdown and JSON (be-dotnet, be)

````
Depends on: B5
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B6 of docs/plans/031-dotnet-port-reporting.md: the three report renderers and their
registry, as pure code with their unit tests.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §4 (B6's span), §5, D4, task B6, and "Close-out — every task".
3. docs/specs/openapi.yaml: generateReport's format enum and the ReportCapabilities schema only.
4. The Java, as you port each: backend/src/main/java/com/tcms/reporting/HtmlReportRenderer (read its header: why no
   template engine, why CSS bars), MarkdownReportRenderer, JsonReportRenderer, ReportRenderers, ReportRenderer,
   ReportFormat, ReportDocument, ReportCapabilitiesView; the unit tests ReportRenderingTest, ReportCapabilitiesTest.

Deliverable: HtmlReportRenderer, MarkdownReportRenderer, JsonReportRenderer, IReportRenderer, ReportRenderers
(refusing two renderers for one format), ReportFormat, ReportDocument and the capabilities view are ported.
Tcms.Reporting.UnitTests ports ReportRenderingTest (its 7 nested classes) and ReportCapabilitiesTest, green. Span
reporting.render (format).

Build:
- HTML: one Text function every string goes through, escaping exactly & < > " ' (HtmlReportRenderer.java:209-231);
  a blank value renders —; the Java's inline CSS; charts as labelled div bars with the number beside each; media
  type text/html; charset=utf-8.
- Markdown: pipes escaped and newlines flattened in cells (MarkdownReportRenderer.java:127-133); a series becomes a
  table.
- JSON: System.Text.Json indented with \n line ends, the Java record member names.

Traps:
- Not HtmlEncoder.Default: it encodes non-ASCII and breaks "the value appears verbatim" (D4).
- No <script>, <link>, <img> or absolute URL anywhere (HtmlIsSelfContained); \n line ends, invariant-culture numbers,
  no clock: every time on the page comes from the document.
- ReportCapabilitiesTests reads docs/specs/openapi.yaml linked into the unit test output (the RepositoryFiles way,
  as 028 B8 linked report.json), never a copy.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test
tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~AnalyticsIsolation|(FullyQualifiedName~ReportEndpoint&FullyQualifiedName~Definitions.)|FullyQualifiedName~RunSummaryReport|FullyQualifiedName~CoverageMatrixReport|FullyQualifiedName~Aggregate|FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(green), the coverage floor over the files B2–B6 touched, from the repo root `uv run scripts/dotnet-port/check.py`.
Do not run the unfiltered suite.

Not in B6: storing, serving or queuing anything (B7).

Commit: `feat(dotnet): HTML, Markdown and JSON report renderers (031 B6)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B7 — Report jobs: request, worker, poll, model, download and capabilities (be-dotnet, be)

````
Depends on: B6
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B7 of docs/plans/031-dotnet-port-reporting.md: the report job end to end — request, the
per-company worker, poll, model, download and capabilities.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Tenancy B5": CompanyJobScope; src/Tcms.Storage: IReportStore).
2. .claude/rules/be-dotnet/dotnet-api.md and dotnet-jobs.md.
3. The plan: §3 (operations, the ports table), §4 (B7's signals), §5, D5, D8, task B7, and "Close-out — every task".
   Plan 028 D5 (the Idempotency-Key cap).
4. Q3's ReportEndpointTests, ReportJobPipelineTests and the interfaces Q3 declared; Harness/ReportJobCompletion.cs.
5. The Java, as you port each: backend/src/main/java/com/tcms/reporting/ReportJobRunner, ReportJobService,
   ReportReadService, ReportController, ReportJobScheduler, ReportJob, ReportArtifact, ReportJobView, ReportJobStatus,
   ReportJobRepository, ReportArtifactRepository, ReportDefinitionRepository.

Deliverable: Q3's ReportEndpointTests (every nested fixture) and ReportJobPipelineTests pass on .NET. generateReport,
getReportCapabilities, listReportJobs, readReportJob, readReportModel, downloadReportArtifact are ported in
ReportEndpoints and off the stub table. ReportJobService, ReportJobRunner, ReportReadService and ReportJobWorker
(BackgroundService over CompanyJobScope.ForEachCompanyAsync, first pass 1 min after start, then every 30 s, on
Tcms:Reporting:Enabled; D5) are ported; the three pending classes are deleted. Artifacts go through IReportStore.
ReportJobService declares MaxIdempotencyKey = 200. Spans reporting.job.request, reporting.job.run; metrics
tcms.reporting.jobs ({job}, outcome = accepted|replayed|completed|failed|abandoned), tcms.reporting.artifact.size
(By, format). Every reporting ledger row is non-pending.

Build:
- The runner's steps keep the Java's boundaries: reap jobs RUNNING longer than StuckJobTimeout to FAILED with the
  Java's message; claim the oldest PENDING job in its own transaction; compute in a transaction that first runs the
  fact refresh synchronously (exact watermark); render and store outside any transaction; complete in a last one,
  setting artifact_id after the bytes are stored.
- Every job also stores the JSON model; readReportModel is 404 when there is none, and ReportJob.modelUrl is null in
  exactly those cases.
- A replayed Idempotency-Key answers 200 with the first job; a new request answers 202 with a Location that resolves.

Traps:
- A parameter refusal (ReportParameters' sentences) is the job's error; anything else is the Java's unexplained-failure
  message, never the exception text.
- Gate through B5's ProjectScope (D10): report:export to request and to download, report:view for the other reads.
  ReportingServices.Build() (unit tests) needs a substitute for IReportStore and every other foundation port.
- PDF, CSV and XLSX are a 400 at request time naming the renderer as not installed; capabilities lists what
  ReportRenderers holds, not the enum (D4).
- IdempotencyKeyCapTests (028 D5) requires a MaxIdempotencyKey declaration in every src file that reads the header.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Reporting.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap"`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ReportEndpoint|FullyQualifiedName~ReportJobPipeline)&TestCategory!~Awaits"` (green), `dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Reporting.|FullyQualifiedName~RollupAgreement)&TestCategory!~Awaits"`
(every reporting class green), the coverage floor over the files B2–B7 touched, from the repo root `uv run
scripts/dotnet-port/check.py --module reporting --strict`. Do not run the unfiltered suite.

Not in B7: anything outside reporting.

Commit: `feat(dotnet): report jobs, worker, downloads and capabilities (031 B7)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B7
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/031-dotnet-port-reporting.md: run every test this plan wrote once, fix
what fails, prove the telemetry, and file the plan.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: Status, §2, §3, §4, task G1, every task's As built, Decisions from D9 on, and "Close-out — every task".
3. deploy/local/README.md (the stack and smoke.sh).

Deliverable: every test this plan wrote passes in one run, Awaits-* excepted, and the BothBackends tests pass against
Java as well; the tests that left Awaits-031 pass on .NET. Branch coverage ≥ 80% over the plan's hand-written src/
files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting
--strict` passes and the com.tcms.architecture.ReportingReadsAndNeverWritesTest ledger row is `ported`.
ContractRouteTableTests reports 56 of 310 stubbed (030's 68 minus 12; D12). The telemetry smoke finds every §4 signal. Status names
what is built, what is unverified, and plan 032's starting facts (stub count, Awaits-* counts per plan,
Tcms:Reporting:Enabled in TcmsAppFactory, ReportJobCompletion, check.py's per-module counts).

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work,reporting --strict
  awk -F'\t' '$1=="com.tcms.architecture.ReportingReadsAndNeverWritesTest"' backend-dotnet/port/ledger.tsv   (→ ported)
  cd backend-dotnet && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  one `dotnet test tests/Tcms.<P>` per project: ArchitectureTests Server.UnitTests Reporting.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory!~Awaits"
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~RollupAgreement&TestCategory!~Awaits"   (the one class Q1 took out of Awaits-031)
  (cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory=BothBackends"
  git diff --name-only --diff-filter=d c6ae2ca9 HEAD -- backend-dotnet/src   (D12)
    → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
  docker compose -f ../deploy/local/docker-compose.yml up -d
  OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Reporting.&TestCategory!~Awaits"
  ../deploy/local/smoke.sh <a trace id from that run> tcms.reporting.facts.projected tcms.reporting.rollups.written tcms.reporting.compute.duration tcms.reporting.jobs tcms.reporting.artifact.size
    and the spans reporting.facts.refresh, reporting.rollups.refresh, reporting.compute, reporting.analytics.burn_up,
    reporting.analytics.cycle_time, reporting.analytics.flow, reporting.render, reporting.job.request, reporting.job.run
  docker compose -f ../deploy/local/docker-compose.yml down -v
  docker compose down (with -v and the .env removed only if this run created them)

Traps:
- The fix loop: reproduce each failure with the narrowest filter, fix it, rerun only what failed, then the whole
  set once to close. A failure that moves between runs is an isolation defect fixed in the harness, never retried.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- `dotnet test` takes one project per call (MSB1008). Run no other plan's tests beyond those this plan took out of
  Awaits-031.

Filing duty: G1 is the last task (Documentation task: none). When its prompt block is deleted, it files the plan.

Commit: `chore(dotnet): 031 gated whole (031 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
