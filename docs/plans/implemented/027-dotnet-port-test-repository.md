# 027 — .NET port: the test repository — plan (2026-12-16)

**Goal:** Port the Java module `repository` to `backend-dotnet/src/Tcms.Repository`: suites, test cases and their
steps, versions, drafts, quarantine, clone, attachments, conditions, bulk edits, Gherkin parsing, rendering and
`.feature` import, AI proposals, case health and the project dashboard. When it lands, every one of the 38
operations this module owns answers for real on .NET, the case and suite review subjects are registered with
`Tcms.Project`, and none of the 38 is left on the `501` stub.

**Status:** Delivered (2026-12-17) — every task landed and G1 ran the whole set (G1 As built). The plan delivered: `Tcms.Repository`
and its 19 tables, the case and suite review subjects registered with `Tcms.Project` (B1); the Java tests ported and proven on Java first
(Q1–Q7); the six suite operations (B2); the case reads (B3) and writes (B4); quarantine, clone, drafts, case attachments and AI proposals (B5);
conditions and bulk edits (B6); Gherkin parse, render, `.feature` view and import (B7); case health with its job and handlers, and the dashboard
(B8). All 38 operations answer for real. Gate: 1,150 unit tests green (seven projects); 1,016/1,016 non-`Awaits` `.Repository.` integration
tests and 31/31 of 026's review tests (its `Awaits-027` tests included); 910/910 `BothBackends` tests green on Java; branch coverage **86.4%**
(2,104 of 2,435) over the plan's 160 hand-written files (D30); `check.py` over the eight ported modules `ok (strict)`; the telemetry smoke found
all nine §4 spans and all seven §4 metrics. Built but unverified: the hourly `CaseHealthJob` against a real company list; `Tcms:CaseHealth:Enabled=false`
through a factory host (D29 (2)); `GherkinBackfill`'s orchestration (2 of 24 branches, 033's verb owns it); `AiProposalDecisionService`'s and
`ProposalClaims`' claim paths (the eight `Awaits-029` tests, 029); the library's own Gherkin syntax-error wording against Java 42's (D28 (1));
`GET /projects`' `caseCount` against the list's total (Q2); a failed second commit of a clone (D26 (1)).

**Starting facts for plan 028.**
- **Stub count:** 202 of 310 stubbed, 108 ported (`ContractRouteTableTests`: `stubbed 202 of 310; ported 108`).
- **`Awaits-*` tests, 86 in all:** `Awaits-027` 0, `Awaits-028` 71 (all 026's `ReviewEndpointTests` and the plan rows of `ReviewSubjectRows`), `Awaits-029` 11 (8 are this
  plan's `AiProposalEndpointTests.Verifies_*`, which need 029's doc-page endpoints; 3 are 026's: two `ReviewSubjectDirectoryTests` for `DOC`, one `ReviewImpactEndpointTests`),
  `Awaits-030` 4 (026's, `Identity/MeAssistantsTests`, `ProjectMemberEndpointTests`). Run one with `--filter "TestCategory=Awaits-0NN"`.
- **Review-subject registrations 028 extends:** `Tcms.Project.IReviewSubjectDirectory`, resolved as `IEnumerable<>` by `ReviewService`. `AddTcmsRepository()` registers
  `CaseReviewSubjects` and `SuiteReviewSubjects` with `services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, …>())`
  (`RepositoryServiceCollectionExtensions.cs:35-36`); 028 adds a plan directory the same way for `ReviewSubjectType.Plan`. A ladder calls the public `IReviewLadder`
  (`MovedAsync`/`RefusesAsync`/`RefusesEachAsync`/`ReReviewOnEditAsync`); the case and suite ladders are `LifecycleLadder` (module root) over `CaseStatusService`/`SuiteStatusService`.
- **Handlers waiting on 028's producer:** `HealthRecomputeOnResultsChanged`, registered by `AddOutboxHandler<RecomputeRequest, …>(OutboxEvents.ResultsChanged)`
  (`RepositoryServiceCollectionExtensions.cs:93`); `RecomputeRequest` is an empty module-owned record, so any payload 028's `ExecutionService`/`IngestionService` records through
  `IOutbox` is accepted, and one whole-company recompute runs per coalesced event. Q7's `CaseHealthRecomputeEventTests` drive it by recording the event themselves.
  `HealthRecomputeOnLinksChanged` (`OutboxEvents.DocLinksChanged`) waits on 029. Both vanish when `Tcms:CaseHealth:Enabled` is false (read at registration).
  028's tests that read case health seed `test_run`/`test_execution` with SQL, as Q7 does (§2).
- **Seams 028 reuses:** `ProjectScope` (gate over `IProjectAccess`, not `RequirePermission`), `WriteTransaction.BeginAsync` (join-or-begin), `CaseSpecifications.Matching` and `CaseSearch`,
  `SuiteVersions.HoldersBeforeAsync`/`ReconcileAfterCaseWriteAsync`, `CaseEdit.AsRequest`, `CaseHealth.Behaviour.cs` (`Signals()`, `LastResult()`), `CaseHealthRecomputeExtensions`.
  `execution.results_changed` is `OutboxEvents.ResultsChanged`. 028's `CaseFacts` (558 lines, 18 native queries over `repository`'s tables) reads this module's tables by SQL, not its entities (D5).
- **`check.py --strict` per module (rows / pending, 0 pending in each):** api 13 (8 ported, 5 generated), auth 156 (125 ported, 6 generated, 2 scaffolded, 23 dropped), identity 297 (234, 26, 10, 27),
  project 189 (151, 16, 10, 12), provisioning 54 (49, 0, 0, 5), repository 547 (431, 56, 19, 41), storage 19 (18, 0, 1, 0), tenancy 57 (34, 0, 4, 19); total 1,332, 0 pending.
  028's module is `execution`; its rows are still `pending` and `--module execution --strict` is its B-task's gate.
- **Harness:** `Seed` pools its connections (D16); `Seed.CaseHealthResultAsync` writes the last-result columns only; a test host needs `Tcms:Auth:Jwt:Secret`, `Tcms:Auth:ProviderSecretKey`
  and the three `Storage:*:Root` keys (the factory sets them); the host's clock is fake, so a job on a `PeriodicTimer` never fires in a gate test.

**Mode:** EXISTING — the Java backend is the behaviour authority (025 §2).

**Gates run locally** (CLAUDE.md "Run the gates locally"). Docker must be running: the integration suite boots
Postgres 17 through Testcontainers, the `BothBackends` runs start the Java stack in compose, and G1 starts the local
telemetry stack (`deploy/local/`, 026 O1).

**Test design:** no `TD` tasks. This plan ports existing behaviour with no feature spec; the acceptance tests are
the Java suite's intent, ported test class by test class (025 D10) and proven against the Java backend first
(025 D17).

**Documentation task: none** — nothing a user or an operator can see changes. The .NET backend serves no
traffic until the cutover plan (033), which owns every documentation change.

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `4c1a4924`. Sizes are lines of code from `backend-dotnet/port/java-inventory.tsv`
(comments, blanks and imports stripped): `repository` is 12,096 lines of main code and 21,491 of test code
(20,447 in 24 integration classes, 1,044 in 7 unit classes).

| Need | Today | Gap |
|---|---|---|
| The module's 19 tables mapped in house style | `ai_proposal`, `case_automation_tag`, `case_classification`, `case_condition`, `case_condition_optout`, `case_doc_link`, `case_flake`, `case_health`, `case_tag`, `condition`, `suite`, `suite_case`, `suite_condition`, `suite_tag_rule`, `suite_version`, `test_case`, `test_case_draft`, `test_case_version`, `test_step` in `db/migrations/V1…`; none scaffolded. `attachment` is already `Tcms.Storage`'s (025 B4) | B1 |
| `Tcms.Repository` as an ordinary module and its unit test project | `src/` holds Http, Server, Storage, Tenancy, plus 026's Identity, Project, Auth, Provisioning | B1 |
| Case and suite review subjects | `repository/CaseReviewSubjects.java`, `SuiteReviewSubjects.java` implement `project/ReviewSubjectDirectory`; 026 B8 resolves `IEnumerable<IReviewSubjectDirectory>` empty, and its case/suite review tests are `Awaits-027` (026 §2, D3) | B1 (registration), Q1 (category removed) |
| Suites: the flat three-arm suite (filed ∪ added ∪ tagged), its versions and status | `SuiteController.java`, `SuiteWriteService.java` (220), `SuiteEdit.java`, `SuiteService.java`, `SuiteMembership.java` (4 native queries), `SuiteMembershipWriter.java`, `SuiteVersions.java`, `SuiteStatusService.java`, `SuiteConditions.java` | Q1, B2 |
| Case list, cross-project search, detail, versions, tags, step suggestions | `CaseSearch.java` (Criteria), `CaseSpecifications.java`, `CaseSort.java`, `CaseService.java`, `CaseSummaries.java`, `CrossProjectSearchService.java`, `CaseDetailService.java`, `TestCaseDetailView.java`, `CaseVersions.java`, `TagController.java`, `StepSuggestionService.java` | Q2, Q4, B3 |
| Case create, update (with `If-Match`), delete, status ladder | `CaseCreateService.java`, `CaseUpdateService.java`, `CaseEdit.java` (493), `CaseDeleteService.java`, `CaseStatusService.java`, `LifecycleLadder.java`, `TestCase.java` (232), `TestStep.java` | Q3, Q4, B4 |
| Drafts, quarantine, clone | `CaseDraftService.java`, `CaseQuarantineService.java`, `CaseCloneService.java` | Q4, B5 |
| Case attachments — the rewrite's first upload endpoint | `CaseAttachmentController.java` (multipart), `CaseAttachmentService.java`; on .NET a storage root is probed on a store's first resolution and `TcmsAppFactory` sets no `Storage:*` keys (025 D37) | Q6 (harness keys), B5 (probe at start-up) |
| AI proposals: file, queue, accept, reject | `AiProposalController.java`, `AiProposalService.java` (302), `AiProposalDecisionService.java` (records `repository.proposal_accepted`), `AiProposal.java` | Q6, B5 |
| Conditions library and case/suite conditions; bulk edits | `ConditionController.java`, `ConditionService.java`, `CaseConditions.java` (302); `CaseBulkService.java` (542), `BulkOperations.java`, `BulkCommand.java`, `BulkVerdict.java` | Q6, Q5, B6 |
| Gherkin: parse, render, a case as a `.feature`, `.feature` import | `GherkinScenarios.java` (606) over `io.cucumber:gherkin` 42.0.1 (`backend/gradle/libs.versions.toml:10`), `CaseRenderer.java`, `FeatureImportService.java` (752), `GherkinBackfill.java` | Q5, B7 |
| Case health: signals, recompute on schedule and on two events, the dashboard | `CaseHealthRecomputeService.java`, `ExecutionFacts`, `ApprovalFacts`, `ConditionDrift`, `SpecLinkage`, `OwnerStanding`, `CaseCompleteness`, `DocumentationFacts` (11 native queries); `CaseHealthScheduler.java` (`@Scheduled` PT2M / PT1H); `HealthRecomputeOnResultsChanged`, `HealthRecomputeOnLinksChanged`; `DashboardService.java` (246), `DashboardTallies.java` | Q7, B8 |
| Every Java type of `repository` accounted for | `ledger.tsv`: 547 `repository` rows, 534 `pending`, 13 `generated` | every task; B8 and G1 `--strict` |

## 2. Where this plan sits

026 §2 holds the whole port, plan by plan, and its rule for a test whose subject a later plan ports
(`[Category("Awaits-0NN")]`, 026 D3). This plan applies that rule unchanged. It is the third of nine: 025 and 026
are filed before it starts, and 028 starts only after this plan is filed.

| Plan | Java module | Main code | Test code | Operations | Stubbed after |
|---|---|---|---|---|---|
| 026 | `auth`, `identity`, `project`, `provisioning` | 13,745 | 18,712 | 70 | 240 |
| **027 — this plan** | `repository` | 12,096 | 21,491 | **38** | **202** |

**Category edits this plan makes:**

- **Removes** `[Category("Awaits-027")]` from every test 026 marked with it (026's review tests over a case or a
  suite subject). Q1 does it, the one edit a later plan makes to an earlier plan's acceptance test (026 D3). B1 has
  already registered both subjects (D1), so those tests are green from Q1 on, and G1 runs them.
- **Creates** `Awaits-029` on the `AiProposalEndpointTests` cases that need the documentation module: the ones that
  build a page through `POST /projects/{projectId}/doc-pages`, read its links back through
  `GET /projects/{projectId}/doc-pages/{pageId}`, or deliver `repository.proposal_accepted` to its consumer
  (`documentation/LinkAcceptedProposal.java`). In the Java these are the tests that call the `page(…)`,
  `linksOn(…)` and `deliver(…)` helpers (`AiProposalEndpointTest.java:1122-1170`), 8 test methods by a grep at plan
  time. Plan 029 removes the category in its first `Q` task.
- No `Awaits-028`. The tests that read execution facts seed `test_run`/`test_execution` with SQL, and the
  `execution.results_changed` handler is driven by recording the event through `IOutbox`, so nothing waits on 028.

## 3. What this plan ports

| .NET project | Java | Main | Tests (Java) | Tables |
|---|---|---|---|---|
| `src/Tcms.Repository` (module) | `repository` | 12,096 | 21,491 (31 classes) | the 19 of §1 |
| `tests/Tcms.Repository.UnitTests` | the 7 unit classes | — | 1,044 | — |
| `tests/Tcms.IntegrationTests/Repository/` | the 24 integration classes | — | 20,447 | — |

`Tcms.Repository` references only the foundation (`Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`, `Tcms.Identity`,
`Tcms.Project`; 025 D8, 026 D6). The Java imports nothing else (`import com.tcms.*` in `repository/` names only
`api`, `tenancy`, `project`, `storage` and `identity`).

**The ports across modules:**

| Port | Direction | Java | .NET in this plan | Other side |
|---|---|---|---|---|
| `IReviewSubjectDirectory` (`Tcms.Project`) | implemented here | `CaseReviewSubjects`, `SuiteReviewSubjects` | `CaseReviewSubjects`, `SuiteReviewSubjects`, registered with `TryAddEnumerable` in `AddRepository()` (B1) | declared and resolved as `IEnumerable<T>` by 026 B8 |
| `execution.results_changed` (`OutboxEvents.ResultsChanged`) | consumed here | `HealthRecomputeOnResultsChanged` | outbox handler (B8) | produced by 028 (`ExecutionService`, `IngestionService`) |
| `documentation.links_changed` (`OutboxEvents.DocLinksChanged`) | consumed here | `HealthRecomputeOnLinksChanged` | outbox handler (B8) | produced by 029 (`DocPageWriteService`, `BlockLinkService`, …) |
| `repository.proposal_accepted` (`OutboxEvents.ProposalAccepted`) | produced here | `AiProposalDecisionService.java:292` | recorded by B5 with the Java payload's member names (`ProposalAcceptedEvent`) | consumed by 029 (`LinkAcceptedProposal`) |

**No interface declared in `repository` is implemented by a later module.** `grep -rlE "implements[^{]*\b<Name>\b"`
over `backend/src/main/java/com/tcms` finds no implementer outside `repository/` for any of its interfaces (the only
standalone ones, `BulkCommand` and `BulkVerdict`, are sealed and module-internal; the rest are Spring Data
repositories). **No interface from a later module is needed here** either: everything a later module provides
arrives as an outbox event or as rows the tests seed with SQL. So this plan registers no `Pending*` port.
The root-package callers of `repository` services (`DemoWorkspaceSeeder`, `DemoProjectSeeder`, `DemoContent`,
`DemoExecutionSeeder`, `MigrateGherkinSourceCommand`) are 033's.

**The operations, by the task that ports them** (`backend-dotnet/port/endpoint-map.tsv`, the 38 rows whose Java
file is under `repository/`):

| Task | Operations | Count |
|---|---|---|
| B2 | `GET\|POST /projects/{projectId}/suites`; `GET\|PATCH\|DELETE /projects/{projectId}/suites/{suiteId}`; `PUT /projects/{projectId}/suites/{suiteId}/status` | 6 |
| B3 | `GET /projects/{projectId}/cases`; `GET /projects/{projectId}/cases/{caseId}`; `GET /projects/{projectId}/cases/{caseId}/versions`; `GET /cases/search`; `GET /projects/{projectId}/step-suggestions`; `GET /projects/{projectId}/tags` | 6 |
| B4 | `POST /projects/{projectId}/cases`; `PATCH\|DELETE /projects/{projectId}/cases/{caseId}`; `PUT /projects/{projectId}/cases/{caseId}/status` | 4 |
| B5 | `PUT /projects/{projectId}/cases/{caseId}/quarantine`; `POST /projects/{projectId}/cases/{caseId}/clone`; `GET\|PUT\|DELETE /projects/{projectId}/cases/{caseId}/draft`; `POST /projects/{projectId}/cases/{caseId}/attachments`; `DELETE /projects/{projectId}/cases/{caseId}/attachments/{attachmentId}`; `GET /projects/{projectId}/cases/{caseId}/attachments/{attachmentId}/content`; `GET\|POST /projects/{projectId}/ai-proposals`; `GET /projects/{projectId}/ai-proposals/{proposalId}`; `POST …/ai-proposals/{proposalId}/accept`; `POST …/ai-proposals/{proposalId}/reject` | 13 |
| B6 | `POST /projects/{projectId}/cases/bulk`; `GET\|POST /projects/{projectId}/conditions`; `PUT /projects/{projectId}/conditions/{conditionId}` | 4 |
| B7 | `POST /projects/{projectId}/cases/parse-gherkin`; `POST /projects/{projectId}/cases/render-gherkin`; `GET /projects/{projectId}/cases/{caseId}/feature`; `POST /projects/{projectId}/feature-imports` | 4 |
| B8 | `GET /projects/{projectId}/dashboard` | 1 |
| | **Total** | **38** |

**The Java tests, by the task that ports them:**

| Java class | Lines | Kind | Ported by | .NET target |
|---|---|---|---|---|
| `SuiteWriteEndpointTest`, `SuiteEndpointTest`, `SuiteCompositionVersionTest` | 1,437 + 750 + 560 | integration | Q1 | BothBackends |
| `CaseListEndpointTest`, `CaseSearchTest`, `CaseDetailEndpointTest`, `TagEndpointTest` | 1,099 + 503 + 1,136 + 310 | integration | Q2 | BothBackends |
| `CaseCreateEndpointTest`, `CaseUpdateEndpointTest` | 1,001 + 1,771 | integration | Q3 | BothBackends |
| `CaseDeleteEndpointTest`, `CaseQuarantineEndpointTest`, `CaseCloneEndpointTest`, `CaseDraftEndpointTest`, `CaseVersionEndpointTest`, `StepSuggestionEndpointTest` | 501 + 452 + 688 + 622 + 481 + 419 | integration | Q4 | BothBackends |
| `CaseGherkinEndpointTest`, `FeatureImportTest`, `CaseBulkEndpointTest` | 702 + 900 + 1,101 | integration | Q5 | BothBackends |
| `ConditionWriteEndpointTest`, `ConditionLibraryEndpointTest`, `AiProposalEndpointTest`, `CaseAttachmentEndpointTest` | 816 + 617 + 1,079 + 545 | integration | Q6 | BothBackends (`Awaits-029` per §2) |
| `CaseHealthRecomputeTest`, `DashboardEndpointTest` | 2,130 + 827 | integration | Q7 | `CaseHealthRecompute` DotnetOnly (it drives services), `Dashboard` BothBackends |
| `CaseOwnersNullKeyTest` | 20 | unit | B3 | `Tcms.Repository.UnitTests` |
| `CaseHealthAttributesTest` | 34 | unit | B3 | `Tcms.Repository.UnitTests` |
| `CaseEditTest`, `LifecycleLadderTest` | 297 + 77 | unit | B4 | `Tcms.Repository.UnitTests` |
| `GherkinScenariosTest` | 397 | unit | B7 | `Tcms.Repository.UnitTests` |
| `HealthTileOrderTest`, `RaisedSignalTest` | 97 + 122 | unit | B8 | `Tcms.Repository.UnitTests` |

A .NET integration class is the Java name with a trailing `s` (`SuiteWriteEndpointTests`), in namespace
`Tcms.IntegrationTests.Repository`, each citing its Java class. **Integration filters per task** (each `B` gate
runs its own row plus every row above it):

| Task | `--filter` fragment |
|---|---|
| B2 | `FullyQualifiedName~.Repository.Suite` |
| B3 | `FullyQualifiedName~.Repository.CaseListEndpoint\|FullyQualifiedName~.Repository.CaseSearch\|FullyQualifiedName~.Repository.CaseDetailEndpoint\|FullyQualifiedName~.Repository.TagEndpoint\|FullyQualifiedName~.Repository.CaseVersionEndpoint\|FullyQualifiedName~.Repository.StepSuggestionEndpoint` |
| B4 | `FullyQualifiedName~.Repository.CaseCreateEndpoint\|FullyQualifiedName~.Repository.CaseUpdateEndpoint\|FullyQualifiedName~.Repository.CaseDeleteEndpoint` |
| B5 | `FullyQualifiedName~.Repository.CaseQuarantineEndpoint\|FullyQualifiedName~.Repository.CaseCloneEndpoint\|FullyQualifiedName~.Repository.CaseDraftEndpoint\|FullyQualifiedName~.Repository.CaseAttachmentEndpoint\|FullyQualifiedName~.Repository.AiProposalEndpoint` |
| B6 | `FullyQualifiedName~.Repository.ConditionWriteEndpoint\|FullyQualifiedName~.Repository.ConditionLibraryEndpoint\|FullyQualifiedName~.Repository.CaseBulkEndpoint` |
| B7 | `FullyQualifiedName~.Repository.CaseGherkinEndpoint\|FullyQualifiedName~.Repository.FeatureImport` |
| B8 | `FullyQualifiedName~.Repository.CaseHealthRecompute\|FullyQualifiedName~.Repository.DashboardEndpoint` |

B2's fragment is narrower than the table says, and B3–B5's `Suite` fragment with it: D14.

A test whose Arrange reaches an operation a later `B` task owns (a list test that creates its case through
`POST /cases`, for instance) stays red on `501` until that task lands. The earlier task's `As built` names it and
the owning task's gate turns it green. Every `B` gate adds `&TestCategory!~Awaits` to its filter.

## 4. Telemetry

026 §4 is the scheme: one `ActivitySource` and one `Meter` per module from `TcmsTelemetry.For("Repository")`
(named `Tcms.Repository`), spans `<module>.<operation>` in snake case, metrics `tcms.<module>.<thing>` with a unit,
ids only on spans (`tcms.company.id`, `tcms.project.id`, `tcms.user.id`), **never on metrics**, and no title,
step text, Gherkin source, file name or body in any attribute or log message. G1 runs the telemetry smoke with
`deploy/local/` (026 O1).

| Task | Spans | Metrics |
|---|---|---|
| B2 | `repository.suite.write` (`operation` = `create`\|`rename`\|`delete`\|`status`) | — |
| B3 | `repository.case.search` | — |
| B4 | `repository.case.write` (`operation` = `create`\|`update`\|`delete`\|`status`) | `tcms.repository.cases.written` (`{case}`, `operation`) |
| B5 | `repository.attachment.upload`, `repository.proposal.decide` | `tcms.repository.attachment.size` (`By`, histogram), `tcms.repository.proposals.decided` (`{proposal}`, `verdict` = `accepted`\|`rejected`) |
| B6 | `repository.bulk.apply` | `tcms.repository.bulk.items` (`{case}`, `action` = the Java `BulkAction` names, `verdict` = the Java `BulkVerdict` variant names) |
| B7 | `repository.gherkin.parse`, `repository.feature_import.run` | `tcms.repository.feature_import.files` (`{file}`, `outcome`) |
| B8 | `repository.health.recompute` | `tcms.repository.health.recomputes` (`{run}`, `trigger` = `schedule`\|`results_changed`\|`links_changed`), `tcms.repository.health.recompute.duration` (`s`, histogram) |

## 5. How the module is built

025 §3's method, as 026 §5 applied it: B1 scaffolds the tables, `Q` tasks port the Java integration tests and prove
them on Java, then `B` tasks port the code with unit tests, take their operations off the stub table and move their
ledger rows. What 026 decided is reused, not re-decided:

- **Authentication and permissions** are 026's (026 §5, B3): every endpoint is behind the session or API-token
  principal, the company is already entered, and each endpoint declares `RequirePermission("<permission>")` with
  the permission the Java method checks (read from the controller or service, never invented; roles spec §A3).
  Code checks permissions, never role names. `Q` tasks sign in with the helper 026 G1 names in its Status.
- **The Awaits rule** is 026 §2 and D3; this plan's edits to it are §2's list.
- **Telemetry** is 026 §4; this plan's names are §4's table.
- **Endpoints** are Minimal API classes, one per Java controller (025 D9): `SuiteEndpoints`, `CaseEndpoints`,
  `CaseAttachmentEndpoints`, `AiProposalEndpoints`, `FeatureImportEndpoints`, `ConditionEndpoints`,
  `StepSuggestionEndpoints`, `TagEndpoints`, `CrossProjectSearchEndpoints`, `DashboardEndpoints`. `CaseController`'s
  operations belong to five tasks, so `CaseEndpoints` is a `static partial class` with one file per task (D7).
- **Native queries** (`queries.tsv`, module `repository`: 66 rows, 18 native) port as LINQ where EF can say them,
  otherwise as `FromSql`/`SqlQuery`/`ExecuteSql` with the SQL text kept and its Java `file:line` in a comment. The
  18 native ones (`SuiteMembership`'s four and the health facts' fourteen) stay SQL (D5).
- **Search** keeps the Java's `LOWER(…) LIKE … ESCAPE '\'` over the title, never the `search_vector` (D3).
- **Optimistic concurrency** is the scaffolded `lock_version` concurrency token (025 D16 template rule). `If-Match`
  on case `PATCH`, and the suite and condition writes, answer the statuses the Java tests assert.
- **Idempotency-Key** on case create, suite create and proposal filing replays as the Java does
  (`findByIdempotencyKey`); the cap test is 028's (`config/IdempotencyKeyCapTest`, 026 §3).
- **Ledger:** every scaffolded entity → `scaffolded`; each composite-id class (`CaseTagId`, `CaseClassificationId`,
  `CaseConditionOptoutId`, `SuiteCaseId`, `SuiteTagRuleId`, `TestCaseDraftId`) → `dropped` ("EF composite key");
  each Spring Data repository → `dropped` naming the .NET class its queries went into; a `*View` record that is a
  contract schema → `generated` with `Tcms.Http.Contract.<Schema>` (025 D21: each module plan confirms its own
  rows); every other type → `ported` or `dropped` with a note. B8 runs `check.py --module repository --strict`.

**What a halfway stop leaves:** each landed task's tests and coverage are green over its own files. The whole
suite has not run, and the acceptance tests written by `Q` tasks have not run together until G1.

## Decisions

**D1 — B1 ports and registers the two review subjects, so Q1's removal of `Awaits-027` turns 026's tests green at
once.** `CaseReviewSubjects` and `SuiteReviewSubjects` are 17 lines each: a live-in-project lookup returning the key
and the title (`CaseReviewSubjects.java`, `TestCaseRepository.java:51` `findLiveInProject`). They need only the
scaffolded `TestCase` and `Suite`.

| Option | Verdict | Why |
|---|---|---|
| Port them with the case reads (B3) | rejected | Q1 would remove the category while the directory is still empty, and 026's review tests would be red on an unknown subject — not `501`, so red for the wrong reason (plan-format §4), from Q1 until B3 |
| Port them in B1, beside the scaffold | **chosen** | The tests go from `Awaits-027` to green in one step, B1's gate proves the registration with `TestCategory=Awaits-027` before Q1 removes it, and no gate ever sees an off-reason red |

**D2 — Gherkin is parsed by Cucumber's own .NET parser, the NuGet package `Gherkin`.** The Java uses
`io.cucumber:gherkin` 42.0.1, the standalone parser (text in, AST out), deliberately not the Cucumber-JVM runtime
(`backend/gradle/libs.versions.toml:50-66`). `Gherkin` on nuget.org is the same cucumber/gherkin project's .NET
build.

| Option | Verdict | Why |
|---|---|---|
| A hand-written parser | rejected | `GherkinScenarios` (606 lines) is a mapping over the parser's AST; re-deriving dialects, data tables, doc strings, backgrounds and rules is the parser's job, and every syntax error's line and column would drift from the Java's |
| Reqnroll's parser | rejected | A test-runner's fork with its own extensions; the Java chose the standalone parser for this reason |
| `Gherkin` (cucumber/gherkin for .NET) | **chosen** | Same grammar, same dialect file, same AST shape (`GherkinDocument`, `Feature`, `Scenario`, `Step`, `DataTable`, `Location`) |

B7 pins the latest stable read from nuget.org. If its major differs from the Java's 42, B7 compares the parse of
every `GherkinScenariosTest` fixture and records any difference that changes an assertion as a dated `D<n>`; the
`CaseGherkin` and `FeatureImport` tests are the judge.

**D3 — Case search ports the Java's `LIKE`, composed as `IQueryable`, never the `search_vector`.** The Java builds
up to eleven optional filters (three `EXISTS` subqueries), a scalar-subquery sort and grouped facets over one
predicate with Criteria (`CaseSearch.java`, `CaseSpecifications.java`), and uses `LOWER(title) LIKE '%…%' ESCAPE`
because full-text matches lexemes and a type-ahead needs prefixes (`CaseSpecifications.java:250-275`).

| Option | Verdict | Why |
|---|---|---|
| `search_vector @@ to_tsquery` | rejected | Changes behaviour: `refun` would stop finding "refunds" |
| A SQL string assembled per request | rejected | Loses the EF company filter, leaving RLS alone — the Java chose Criteria over native SQL for this reason |
| One `IQueryable<TestCase>` composed per filter, `EF.Functions.Like` with the escape character, `OrderBy` over a correlated subquery, facets as `GroupBy` over the same predicate | **chosen** | One predicate shared by page, total and facets, as the Java; the company filter stays on |

**D4 — No navigation and no template rule for aggregates: `repository` has none.** 025 D27 says a module porting a
Java `@OneToMany` aggregate (it gave `TestCase` → `TestStep` as the example) adds a template rule. The Java has no
association anywhere in `repository`: `TestStep.caseId` is a plain `UUID` (`TestStep.java:66`), and `TestCase`'s
header is "Plain UUID foreign keys, no associations" (`TestCase.java:36`), because a mapped edge made a page of 200
rows an N+1. So 025 D27 stands as built. Steps, tags, classifications and conditions load by query and group in
memory, as the Java's repositories do (`findForCase`, `findForCases`).

**D5 — The health facts and `SuiteMembership` stay SQL, run through EF's raw-SQL API with the text kept.** The 18
native queries read tables other modules own (`test_execution`, `test_run`, `doc_block`, `doc_link`, `review`, …)
or union the suite's three arms. No entity for those tables exists in `Tcms.Repository`, and D8 of 025 forbids
referencing the modules that will map them.

| Option | Verdict | Why |
|---|---|---|
| Map the foreign tables as keyless entities in `Tcms.Repository` | rejected | A second mapping of another module's table, which drifts from the owner's and which `SchemaModelTests` would count twice |
| LINQ over the owning modules' entities | rejected | Not referenceable (025 D8), and four of them are not ported yet |
| The Java SQL verbatim, `company_id = @company` kept beside RLS as the Java spells it, through `Database.SqlQuery<T>`/`ExecuteSqlAsync` | **chosen** | Same statement, same plan, one place to compare against `queries.tsv` |

**D6 — The case-health job is a hosted service on `CompanyJobScope.ForEachCompanyAsync` (025 D36).** The Java
`CaseHealthScheduler` loops `companies.findAll()` with its own try/catch, every hour after two minutes, and it and
the two outbox handlers are all off when `tcms.case-health.enabled` is false. Built: `CaseHealthJob : BackgroundService`
with a `PeriodicTimer` on the injected `TimeProvider` (initial delay 2 min, period 1 h), calling
`ForEachCompanyAsync`, whose per-company catch replaces the Java's (025 D36: every job inherits it, none re-writes
it). `Tcms:CaseHealth:Enabled` (default `true`) gates the job and both handler registrations; the thresholds of
`CaseHealthProperties` bind to `CaseHealthOptions` under the same section, validated on start.

**D7 — `CaseEndpoints` is one `static partial class`, one file per task.** 025 D9 maps one endpoints class per Java
controller; `CaseController`'s 19 operations belong to B3, B4, B5, B6 and B7.

| Option | Verdict | Why |
|---|---|---|
| One `CaseEndpoints.cs` that each task edits | rejected | Five tasks rewrite one file, and each `As built` cannot say which lines are its |
| One class per task (`CaseReadEndpoints`, …) | rejected | Breaks 025 D9's one-to-one citation with the Java controller |
| `CaseEndpoints` partial: `CaseEndpoints.Read.cs` (B3), `.Write.cs` (B4), `.Lifecycle.cs` (B5), `.Bulk.cs` (B6), `.Gherkin.cs` (B7), each with its own `Map…` method called from `MapCaseEndpoints` | **chosen** | One class per Java controller, one file per owner |

**D8 — The storage-root probe moves to host start-up, now that an upload endpoint exists (025 D37's reversal).**
025 D37 left a root probed on a store's first resolution because no test host set `Storage:*` keys, and said the
first plan that maps an upload endpoint has its `qa` task set the three roots in the harness, then moves the probe
to start-up. 025 is filed and never edited, so the reversal is recorded here. Q6 sets `Storage:Evidence:Root`,
`Storage:Reports:Root` and `Storage:RawReports:Root` in `TcmsAppFactory` to per-run temporary directories. B5 adds
`StorageRootProbe : IHostedService` in `Tcms.Storage`, whose `StartAsync` resolves `IAttachmentStore`,
`IReportStore` and `IRawReportStore`, so `BlobRoot`'s create-and-write probe refuses at start, as the Java's
`FilesystemBlobStore` constructor did when Spring built the beans. The upload endpoint applies
`.WithUploadLimits(options)` (025 D37).

| Option | Verdict | Why |
|---|---|---|
| Keep the probe lazy | rejected | The first upload, not the deploy, would find an unwritable root |
| A health check | rejected | A health check reports and keeps serving; the Java refused to start |
| A hosted service that resolves the three stores in `StartAsync` | **chosen** | Fails host start, needs no new probe code (`BlobRoot`'s constructor is the probe), and every test host now has writable roots |

**D9 — Generated columns are mapped as computed, never written and never ignored.** `test_case.search_vector` and
`condition.search_vector` are `TSVECTOR GENERATED ALWAYS AS (…)` (`V1__initial_schema.sql:899`, `:970`); an insert
that names them fails. Ignoring them in the model would break `SchemaModelTests`, which compares every column. B1
checks that the scaffold emits `HasComputedColumnSql(…, stored: true)` for both; if it does not, B1 adds the rule
to `tools/Tcms.Scaffold/CodeTemplates/EFCore/EntityTypeConfiguration.t4` for every `GENERATED ALWAYS` column and
re-runs `tools/scaffold.sh`, never hand-editing a scaffolded file (025 D29).

**D10 — B1's `Awaits-027` gate is 4 green, 3 red on `501` (B1, 2026-12-17).** B1's gate says the 7 `Awaits-027` tests
are green. Reading 1, all seven green at B1: impossible, because three Arrange through operations later tasks port
(`PUT /suites/{id}/status`, B2; `POST /cases/bulk`, B6; plan creation, 028), and a ladder cannot be driven without them.
Reading 2, **chosen**: the four `ReviewSubjectDirectoryTests` rows (`Case` and `Suite`, each "exactly one directory" and
"answers nothing when it does not resolve") are the ones B1's registration can turn green, and they are; the other three
fail `Expected: OK / Created, But was: NotImplemented` from their Arrange, the right reason. They stay red until B2 and B6
(`Ladders_Should_WriteTheSameRecord_When_ASuiteIsSubmittedOnItsOwnLadder`, B2;
`Ladders_Should_OpenOneReviewPerCaseAndCloseExactlyThose_When_CasesMoveInBulk`, B6), and
`OptIn_Should_RecordOnlyTheEnabledType_When_OnlyPlansAreReviewed` carries `Awaits-028` too, so Q1 removes only
`Awaits-027` from it. Q1's task and prompt are rewritten to say so, and B2's gate filter excludes the bulk test
(`&FullyQualifiedName!~MoveInBulk`) until B6; G1's "026's review tests pass" holds in full from B6 on, and for the plan
test from 028.

**D11 — The registration method is `AddTcmsRepository()`, not `AddRepository()` (B1, 2026-12-17).** The task text says
`AddRepository()`. Every module's is `AddTcms<Module>()` (`AddTcmsStorage`, `AddTcmsProject`, `AddTcmsIdentity`,
`AddTcmsAuth`, `AddTcmsProvisioning`), and the codebase wins where it is consistent; B8's prompt is rewritten to the new
name.

**D12 — B1 declares `Tcms.Repository`'s module row, and D9 needed no template rule (B1, 2026-12-17).**
`ModuleRules.Declarations` gains `Tcms.Repository` → `Http`, `Tenancy`, `Storage`, `Identity`, `Project` (§3), and
`Tcms.Server` references it; `TcmsModelTests` lists the 19 tables. EF's own scaffold already emits
`HasComputedColumnSql(…, stored: true)` for both `search_vector` columns, so `EntityTypeConfiguration.t4` is unchanged
(`ScaffoldedMappingTests` pins it). Every Java name equals EF's singular, so `TcmsPluralizer.JavaNames` gains no row.

**D13 — Three anonymous-401 tests are green on .NET already (Q1, 2026-12-17).** Q1's deliverable says every suite test is red on
`501`. Reading 1: make the anonymous tests red on the stub too, which is contrived, since the right answer is 401 on both targets.
Reading 2, **chosen**: since 026 B3 the whole API is behind a deny-by-default policy, so an unmapped route answers an anonymous
caller `401` before the stub's `501`, and `Gates_Should_AnswerUnauthorized_When_TheCallerIsAnonymous`, `Detail_Should_AnswerUnauthorized…`
and `Gates_Should_AnswerUnauthorizedOnEveryVerb…` pass on the stub. They are not vacuous: they fail the moment B2 maps a suite route
outside the policy. The other 138 are red on `NotImplemented`, counted from the TRX.

**D14 — B2–B5's gates run the composition tests in part (Q1, 2026-12-17).** B2's gate says `…Repository.Suite&TestCategory!~Awaits`
(everything green) and B3–B5 repeat that fragment. Reading 1: keep it, which makes B2's gate unpassable, because
`SuiteCompositionVersionTests` arranges every case through operations B3, B4 and B6 own (`POST|PATCH|DELETE /cases`, `GET /cases/{id}`,
`POST /cases/bulk`), the same wording D10 corrected for the review ladders. Reading 2, **chosen**: B2 and B3 run
`SuiteEndpoint`, `SuiteWriteEndpoint` and the one composition test that arranges through suites alone
(`Creation_Should_RecordVersionOneOfNothing`); B4 and B5 run all of `SuiteCompositionVersion` but its two `Bulk_` tests; B6 on runs it
whole (its gate is already `.Repository.`). The B2–B5 task blocks and prompts are rewritten; §3's filter table says `Suite` for B2 and
is read with this note.

**D15 — Four more anonymous-401 tests are green on .NET already (Q2, 2026-12-17).** Q2's deliverable says every test is red on
`501`/`NotImplementedException` and nothing else; D13's reading applies again. Reading 1: make the anonymous tests red on the stub, which is
contrived. Reading 2, **chosen**: the `Gates_…Anonymous` tests of `CaseListEndpointTests` and `CaseSearchTests` (ported from the Java), and
`CaseDetailEndpointTests.Access_Should_AnswerUnauthorized…` and `TagEndpointTests.Gates_Should_AnswerUnauthorized…` (added: the Java detail
and tag classes have none, and the qa-dotnet api rule wants a `401` test for every endpoint) pass on the stub, and fail the moment B3 maps a
route outside the policy. `.Repository.` is now 311 tests: 304 red on `NotImplemented`, 7 green (Q1's 3 and these 4). Gates from B3 on read
"red only for the recorded reason" as that count.

**D16 — The harness's `Seed` opens pooled connections (Q3, 2026-12-17).** Q3's gate runs `.Repository.` on .NET, which now holds 466 tests. The first run
answered `Npgsql.NpgsqlException : Failed to connect to 127.0.0.1:<port>` / `SocketException 49 Can't assign requested address` for 149 of them, twice, the
same 149, and the Postgres container was up throughout: the macOS ephemeral port range had run out. `Seed` opened a connection per statement through an
unpooled string (`OwnerConnectionString` is built with `Pooling = false`), so a case-write fixture of ~50 statements per test, times 466 tests inside one
TIME_WAIT window, passed the ~16,000 ports; Q2's 311 tests had stayed just under. Reading 1: leave `Seed` and shrink the fixtures, which only moves the
limit to the next `Q` task (Q4–Q7 add four hundred more tests). Reading 2, **chosen**: `Seed` builds one pooled string (`Pooling = true`, `MaxPoolSize = 20`)
from the owner string it was given and opens through that. Every `Seed` statement sets the company with a transaction-local `set_config`, so no state a pooled
session keeps can reach the next statement; `OwnerConnectionString` itself and the probes are unchanged. After it `.Repository.` takes 14 s instead of 24 s and
the 149 are red on `NotImplemented` like the rest; the Java filter and `.Project.Review&TestCategory!~Awaits` (29 green, 2 red on 501) are as recorded.
A later `Q` task that adds a seed-heavy class need not budget ports; one that opens `new NpgsqlConnection(Suite.OwnerConnectionString)` per statement outside `Seed` still does.

**D17 — Q4's Arrange avoids later endpoints, its greens are the anonymous 401s, and the Files group reads through the API (Q4, 2026-12-17).** Q4's deliverable says every test is
red on `501` on .NET. Three readings of what the Java did differ from it. (1) *The clone fixture.* The Java built its source case through `POST /cases` and `POST /conditions`. Reading 1: keep it,
so the clone tests turn green at B5 only if B4 (cases) and B6 (conditions) have landed, which B6 has not when B5's gate runs (D14's rule). Reading 2, **chosen**: write the source as rows
(`CaseCloneSeeder`), which is the same case the product makes, and count one `case.created` audit row (the clone's) where the Java counted two. (2) *The anonymous 401.* Six tests, one per class,
answer `401` on .NET already because the deny-by-default policy answers before the stub; D13's and D15's reading 2 stands (they are the 401 the real endpoint owes). 582 are red on `501`, 15 green.
(3) *The Files group.* The Java's `AttachmentStore` is in the test's process; compose's blob volume is not reachable from the harness. Reading 1: skip the two tests that touch it. Reading 2, **chosen**:
assert what the API shows (the clone's content endpoint serves the source's bytes, its row has another key and the same checksum, deleting the clone's file leaves the source's readable) and seed
the orphan as a row over a key nothing stored. What is lost: the assertion that the clone's key exists in the store is the content endpoint answering `200` with the bytes.

**D18 — B4's gate carries the `PUT …/status` tests of the bulk class (Q5, 2026-12-17).** `PUT /projects/{projectId}/cases/{caseId}/status` is B4's operation (§3), but the Java's only tests
for it are the `SingleCaseStatus` group of `CaseBulkEndpointTest`, which Q5 ported into `CaseBulkEndpointTests` (`Single_`), and B6's gate is the first that runs that class. Reading 1: leave
B4's gate as it is, so the status endpoint ships with no passing proof until B6, and a ladder defect in `CaseStatusService` reads as a B6 failure. Reading 2, **chosen**: B4's gate adds
`(FullyQualifiedName~.Repository.CaseBulkEndpoint&FullyQualifiedName~.Single_&FullyQualifiedName!~WhereTheBulkPathSkips)` — 12 tests that seed by SQL and drive nothing but the status endpoint; the
thirteenth drives the bulk endpoint as well and waits for B6. B4's task block and prompt are rewritten; B6's gate (`.Repository.` whole) is unchanged.

**D19 — Six more anonymous-401 tests are green on .NET already, and the feature GET names its `Accept` (Q5, 2026-12-17).** Q5's deliverable says every test is red on `501`. D13 and D15's reading 2
applies a third time: the Java had one anonymous test (the import's); the api rule wants one per endpoint, so the three Gherkin endpoints, the bulk endpoint and the status endpoint gain one each, and
all six answer `401` on the stub because the deny-by-default policy answers first (they fail the moment a route is mapped outside it). `.Repository.` is 719 tests: 698 red on `NotImplemented`, 21 green.
Separately, `GET …/cases/{caseId}/feature` answers `406 "This API answers application/json"` to RestSharp's default `Accept`, which the Java's MockMvc never sent: reading 1 would let the client's
default stand and so test the Java's negotiation, not the operation; reading 2, **chosen**: the client asks for `text/plain`, which is what a browser saving the file sends. B7 must answer `200` to it.

**D20 — Four Java groups are not ported, and the oversize upload is added (Q6, 2026-12-17).** `CaseAttachmentEndpointTest.OwnerTypes` reads `attachment_owner_type_check` out of Postgres and compares it with the Java `AttachmentOwner` enum, a type that has no .NET counterpart; `ConditionLibraryEndpointTest.Predicate`
tests a Java repository-level predicate with no HTTP surface. Reading 1: port both as schema tests. They would pass on .NET today (V1 is the same SQL), so `.Repository.` would hold green tests that prove nothing about an endpoint, against the plan's "red on 501 only" and D19's reasoning; reading 2, **chosen**: `dropped` in the ledger with the reason, and
the CHECK stays guarded by 025's schema tests. The Java has no oversize upload test, but the plan asks for one: it answers `413` on Java and the .NET test asserts that (the body is not pinned: the status is the contract B5 must meet). The Java `AiProposalEndpointTest` runs the outbox dispatcher in-process; here `OutboxDelivery` waits for the
target's own, so the eight `Awaits-029` delivery/page tests cost up to a minute each against Java and take as long as 029 makes the consumer on .NET.

**D21 — One more anonymous-`401` test is green on .NET, and the health seam is two seams (Q7, 2026-12-17).** Q7's deliverable says `DashboardEndpointTests` are red on `501` on .NET. The Java class had no anonymous test; the api rule wants one per endpoint, and D13, D15 and D19's reading 2 applies a fourth time: `Shape_Should_AnswerUnauthorized_When_TheCallerIsAnonymous` answers `401` on the stub because the deny-by-default policy answers first, and fails the moment the route is mapped outside it. Reading 1: leave it out, so the dashboard is the one endpoint of the plan without it; reading 2, **chosen**. `.Repository.&TestCategory!~Awaits` is 1,016 tests: 989 red, 27 green (26 + this one). Separately, the deliverable offers *interfaces with `Pending*`* or *a `Harness/CaseHealthBinding`*: Q7 used the interfaces for the service and the six fact sources (they are real seams, each Java class is one) and the binding only for the two thresholds, because `CaseHealthOptions` does not exist until B8 and an interface for a value would invent a shape early (025 D32).

**D22 — The recompute tests make their own companies and run each fact statement in a transaction of the flow's (Q7, 2026-12-17).** `CaseHealthRecomputeTest` reuses two fixed companies and deletes their rows before each test. Reading 1: do the same, with fixed ids in a `Seed` that tolerates `ON CONFLICT`; it makes a test that withdraws a link or re-invites a colleague leave a world for the next, and every other class in this plan seeds fresh companies; reading 2, **chosen**: `CaseHealthSeeder` writes two new companies (about seventy cases, one transaction each as `tcms_owner` with the company set), so no test cleans up and none depends on another. The cost is a few hundred milliseconds of seeding per test, and one rule for B8: the Java's `Boundaries` group calls each fact statement inside `inTransaction`, so `CaseHealthFlow.RunAsync` opens `TcmsDbContext.Database.BeginTransactionAsync` and calls the statement on the same scope; B8's fact sources must therefore write through the scope's `TcmsDbContext` connection and transaction, and `ICaseHealthRecompute.RecomputeAsync` must own its own transaction, because the whole-recompute tests open none.

**D23 — B2 ports `LifecycleLadder`, answers the 403 without `RequirePermission`, and words the write-race 409 for a suite (B2, 2026-12-17).** Three differences from the task text.
(1) *`LifecycleLadder` and its unit test.* §3 and B4 give `LifecycleLadder` and `LifecycleLadderTest` to B4, but `SuiteStatusService` cannot decide a move without it and B2's gate
carries the ladder tests. Reading 1: stub a suite-only ladder in B2 and let B4 replace it, which is two implementations of one rule and the drift the Java header warns of. Reading 2,
**chosen**: B2 ports the whole class and the sixteen-pair table, and B4 ports `CaseEditTest` only; B4's block and prompt are rewritten. (2) *The gate.* §5 says each endpoint declares
`RequirePermission`. Reading 1: use it on create, rename and delete; its 403 reads "This needs the suite:manage permission on this project", which Q1's `Gates_Should_NamePermissionButNoKey_When_AViewerIsRefused`
forbids ("naming a key publishes the catalogue to a caller who cannot grant it") and which the Java 403 never did. Reading 2, **chosen**: the services gate through `ProjectScope` over `IProjectAccess`, as
026 B7 did through `ProjectGate` (026 D41), and the 403 is `ProblemResults.Forbidden("You do not have permission to create suites in this project.")`; the status ladder needs the row's status before it can name a key, so
it could not be a filter anyway. (3) *The write race.* The Java controller answers a lost optimistic-lock race with `Problem.conflict()`, whose copy says "Reload the **case**" on a suite. Reading 1: keep the
word, a defect in a copy that nothing asserts; reading 2, **chosen**: `ProblemResults.Stale("suite")` for both the `If-Match` check and the race, so the advice names the screen the reader is on. Status 409 either way.

**D24 — B3 ports the read halves and leaves the write halves, and adds two small public seams (B3, 2026-12-17).** Three differences from the task text.
(1) *`CaseVersions`, `CaseSteps`, `CaseTags` and the reconcile halves of `CaseClassifications` and `CaseConditions`.* §3 gives B3 all of them. Reading 1: port them now. `CaseVersions` hashes a
`CaseEdit` (the Java serializes the record with Jackson and SHA-256s the bytes) and the three reconciles take `CaseEdit.StepEdit` and the vocabulary a write validated, none of which exists until B4, so B3 would
invent the shape B4 owns and have no test that reaches it. Reading 2, **chosen**: B3 ports what the reads call (`CaseClassifications.LiveValueIdsOfAsync`, `CaseConditions.ForCaseAsync`, the steps and tags
queries inside `CaseRenderer`/`CaseSummaries`) and B4 ports `CaseVersions`, `CaseSteps`, `CaseTags` and `CaseClassifications.reconcile` beside `CaseEdit`; `CaseConditions`' opt-out and reconcile halves are B6's, whose
block already names it. B4's deliverable and prompt are rewritten. `CaseDetailService.parseGherkin`/`renderGherkin` are B7's.
(2) *Two seams the Java did not need.* The Java read the classification vocabulary through `ProjectConfigurationService`, which is `internal` here (and takes the internal `ProjectGate`), and answered the cross-project
search's 400s with `ProblemDetail`. Reading 1: reach into `Tcms.Project.Persistence`'s dimension and value entities from `Tcms.Repository`, which is a second reading of another module's tables (the thing 025 D8 and
D5 here refuse). Reading 2, **chosen**: `Tcms.Project` gains the public `IProjectClassification` (ungated, since the caller has passed the project gate) and `Tcms.Http` gains `ProblemResults.BadRequest(title, detail)`
beside its siblings.
(3) *No `RequirePermission`.* §5 says each endpoint declares the permission the Java method checks. The six reads check none: the Java gate is `ProjectService.readVisible` (project visible, then a bodiless 404), so
they gate through `ProjectScope.IsVisibleAsync` as B2's suites do, and a filter naming `project:read` would turn a 404 into a 403 on an unreachable project.

**D25 — B4 ports the case-condition write half, and four smaller differences (B4, 2026-12-17).**
(1) *`CaseConditions`' reconcile and opt-outs.* D24 left them to B6. The Java `CaseCreateService` and `CaseUpdateService` call `CaseConditions.reconcile`, `reconcileOptouts`, `reachingAt` and
`liveAttachedIdsOf`, and `CaseEdit` validates `preconditions`, `postconditions` and `declinedConditionIds` on every save. Reading 1: leave them to B6, so a B4 save either drops the lists silently (a save that
lies) or refuses them (a regression against Q3's own `Partial_` and the update tests, which send them). Reading 2, **chosen**: B4 ports `CaseConditions.ReachingAtAsync`, `StoredDeclinedIdsAsync`, `LiveAttachedIdsOfAsync`,
`ReconcileAsync`, `ReconcileOptoutsAsync` and the entity behaviours of `CaseCondition` and `CaseConditionOptout`. B6 keeps `ConditionService`, `ConditionEdit`, the library endpoints and bulk; its deliverable no
longer lists `CaseConditions`, and Q6's `ConditionWriteEndpointTests` `Attaching_` and `Declining_` arms already pass.
(2) *The hash.* `CaseVersions.Hash` is SHA-256 over camelCase JSON of `CaseEdit` in declaration order, nulls written, relaxed escaping, which is what Jackson writes for the Java record. A stored Java hash is not promised
byte-equal (number and escape corners); the worst case after the cutover is one extra empty-diff version per case whose next save compares against a Java-written hash. Reading 1: pin a golden Java hash per field type;
reading 2, **chosen**: record it. Cutover (a later plan) owns a one-time rehash if it matters.
(3) *`CaseEditContext`.* The Java passes twelve arguments and an automation-key predicate; the port takes a record and the set of keys already taken among the keys the request names, so `Validate` stays pure and the
unit tests build a context with `with`.
(4) *A malformed body.* A `PATCH` or `POST` whose enum member does not exist (`"priority": "URGENTISSIMO"`) or whose shape is not a case answers 400 with `errors.body`, as Q3 asserts; Spring answered it with its own
`HttpMessageNotReadableException` envelope. Same status, this API's envelope.
(5) *The gate is `ProjectScope`, not `RequirePermission`* (D23's reading, the 403 names the action and never the key); `CaseRenderer` and `ProjectScope` each gained one overload or method for the write path (see As built).

**D26 — B5's clone and accept are two commits, the upload reads its form by hand, and the clone does not version suites itself (B5, 2026-12-17).** Five differences from the task text.
(1) *Two commits.* The Java `CaseCloneService` and `AiProposalDecisionService` ran the create, the copy and the decision in one `@Transactional` method. `CaseCreateService` owns its transaction and answers a `CaseWrite` (B4), so on .NET a clone is the create, then a second transaction
that adds the copied `attachment` rows and the `case.cloned` audit row, then the byte copies; an accept is the create, then a second transaction that records the decision, its audit row and the outbox event. Reading 1: widen `CaseCreateService` to join an ambient
transaction, which changes B4's shape for two callers; reading 2, **chosen**: two commits. What it costs: a failure between them leaves a clone with no files and no `case.cloned` row, or a proposal still `PENDING` whose case exists. The accept heals itself, because the create key is
`ai-proposal:<proposalId>`: the next press is a `Replayed` create and records the decision. A clone has no such key unless the caller sends one, so a failed second commit is an orphan clone the caller sees as a `5xx` and retries into a second clone; recorded, not fixed.
(2) *Bytes after the commit.* The Java copied the bytes before it saved the rows, so a failed save left orphan blobs; here a row whose bytes were gone is skipped when the rows are written (the Java's orphan rule), and `store.Copy` runs after the commit, so a failed copy leaves a row whose content answers `404`
until a later repair. Either order leaves a window; this one never leaves a blob no row names.
(3) *The upload reads the form by hand.* `IFormFile` binding runs antiforgery inference and answers an over-limit body with the framework's `BadHttpRequestException`; the Java answered `413` with the body Q6 asserts. `Request.ReadFormAsync` is called inside the handler, `InvalidDataException` becomes
`ProblemResults.PayloadTooLarge` (new, in `Tcms.Http`), and `.WithUploadLimits(options)` is still applied, so the request-size ceiling is the framework's and the per-file one is the service's.
(4) *`SuiteVersions` and clone.* Its header names clone among the callers that reconcile; `CaseCloneService.java` never calls it. Reading 1: reconcile in the clone; reading 2, **chosen** (the prompt's trap): port the code, not the header. A clone's suite is therefore reconciled once, by the
create the clone delegates to, exactly as the Java's create did, and nothing in `CaseCloneService` calls `SuiteVersions`. The header's claim is left for B6 or the gate to correct.
(5) *`StorageRootProbe` resolves through `IServiceProvider`.* D8 said it resolves the three stores at host start. Constructor-injecting them would let the container build them before `StartAsync` runs and make the unit test unable to say what `StartAsync` itself does; the probe takes `IServiceProvider` and
calls `GetRequiredService` three times in `StartAsync`, which is what the test calls. This reverses 025 D37 (a root probed when its store is first resolved): an unwritable root now fails host start.

**D27 — B6's closed families, its counter, and two smaller differences (B6, 2026-12-17).**
(1) *"Exhaustive `switch` expressions, so a new variant is a compile error."* B6's text asks for `BulkCommand` and `BulkVerdict` as abstract records with sealed subtypes and exhaustive switches. C# 14 has no closed hierarchies and no exhaustiveness over an abstract record's nested types, so a `switch` over one compiles with a throwing default and a variant added later is not a compile error there.
Reading 1: keep the switches as the plan wrote them and accept that a ninth variant is a runtime `InvalidOperationException`. Reading 2, **chosen**: the facts a command can answer about itself (`ChangesAuthoredContent`, `Permission`, `AuditAction`, `AuditDetail`) are **abstract members** of `BulkCommand`, so a variant that forgets one does not compile; the three switches that need the context
(`BulkVerdicts.Evaluate`, `CaseBulkService.CheckArgumentAsync` and `MutateAsync`) keep a throwing default, and `BulkCommandTests` reflects over `BulkCommand`'s nested types so a variant with no row there fails the unit gate, and `BulkVerdictsTests` fails on a variant with no verdict rule. The private constructor makes the family closed to other assemblies.
(2) *`tcms.repository.bulk.items` counts committed runs only.* §4 names the instrument and its two attributes and not when it counts. Reading 1: count every evaluated case, preview and commit alike. The SPA previews before every commit, so each selection would be counted twice and the `Changed` series would report cases that never changed. Reading 2, **chosen**: the counter is added once the commit has landed, for the verdicts that run reached, the same rule `tcms.repository.cases.written` follows. The preview
is still visible on the span (`dry_run`).
(3) *An unknown condition `type`.* The Java bound `type` as an enum, so an unparseable value was Spring's 400 before the service ran, with Spring's envelope. `ConditionBody.Type` is a string here (so `{}` can be told from `{"type":"PRE"}`), and an unknown value is the `type` field error beside `title` and `body`; `GET …/conditions?type=NOPE` is a 400 with `errors.type`, as Q6 asserts. Same status, this API's envelope (D25 (4)'s rule).
(4) *A bulk write race.* The Java answered `OptimisticLockingFailureException` through `CaseController.onWriteRace` as a 409 `Problem.conflict()`. `BulkOutcome.Stale` answers `ProblemResults.Stale("case")`, the wording every other .NET write race uses.

**D28 — B7's Gherkin package, a join-or-begin transaction, and five smaller differences (B7, 2026-12-17).**
(1) *`Gherkin` 43.1.1 is not the Java's 42.0.1, and its parser is not the same shape.* D2 says to pin the latest stable from nuget.org: that is 43.1.1 (Cucumber.Messages 35.0.0, netstandard2.0), a major above the Java's 42.0.1. The Java reads an envelope stream and reports errors as `ParseError` messages beside a possibly present document; 43.x is the classic parser: `new Parser().Parse(TextReader)` returns
a document or throws `CompositeParserException` whose `Errors[]` carry `(line:column): message` and a nullable `Location`. (`Parse(string)` takes a **file path**; every call here wraps the text in a `StringReader`.) So "no document" and "syntax error" arrive together, which matches the only way the Java code used the result (a null `Feature` meant refused). The refusal sentence is rebuilt from the first error:
`Line L, column C: <message>` with the library's own `(L:C): ` prefix stripped. The library's *message text* is the library's, and can differ between 42 and 43 for the same bad line; Q5 asserts `type`, `line` and the `Line L, column C:` shape and not the message, and passes. Reading 1: pin 42.0.1 to keep every message byte-identical. Reading 2, **chosen** (D2's rule, and a downgrade would be a decision to keep an old parser for the length of the port): 43.1.1,
with `GherkinScenariosTests` over the Java's own `everything.feature` as the contract with the library, so a later major that moves a construct fails there. The fixture round-trips, and every refusal the Java test names (outline with its line, two scenarios at the second's line, empty with no line, syntax with line and column) holds. Not compared: the wording of the library's own sentence for each malformed line.
(2) *`WriteTransaction` joins an open transaction.* The Java `FeatureImportService` was one `@Transactional` that called the case, suite and condition services, each `@Transactional` and so joining it; a raced automation key rolled the whole folder back and answered `409`. The .NET write services each `BeginTransactionAsync`, which EF refuses on an open transaction. Reading 1: give the import a second code path that skips the services' transactions.
Reading 2, **chosen**: `Tcms.Repository.WriteTransaction.BeginAsync` begins when none is open and otherwise joins it (commit and dispose are then the owner's, and a joined rollback throws). `CaseCreateService`, `CaseUpdateService`, `SuiteWriteService` (create) and `ConditionService` now open through it; their own `RollbackAsync` stays on the idempotency-race path, which an import never reaches (it sends no key). B8's recompute should use it too if it ever runs inside a caller's transaction.
(3) *The 409 types.* The Java answered a raced key as `409` with the `duplicate-*` problem types; `ProblemResults.Conflict` is `about:blank` (025 D22). The titles are the Java's (`That key was taken`, `A Background step was created by somebody else`). Only the two constraints `test_case_automation_key_idx` and `condition_imported_key_idx` map to `409`; any other violation is a defect and reaches the 500 path with its cause.
(4) *An absent or unknown `mode` / `onExisting`.* The Java bound the enums: an unknown value was Spring's `400`, an absent one the controller's. Both are one `400` here (title `That request could not be read`, `errors.mode` and `errors.onExisting`), checked before the project is looked up, so a caller with no grant who sends no mode hears about the mode first.
(5) *`tcms.repository.feature_import.files` counts committed applies only*, once per file, `outcome` = `imported` (a row was created or updated), `refused` (every row refused) or `skipped`; a preview counts nothing (D27 (2)'s rule). `repository.gherkin.parse` is on the paste endpoint, not on each imported file (the import has `repository.feature_import.run`); neither carries step text, Gherkin source, a path or a file name.
(6) *`GherkinBackfill` is a service with no caller.* The verb is 033's. Its decisions (`GherkinBackfillPlan`: live, already migrated, parse refusal, validation, the Background note) and the report are unit-tested; the orchestration (the candidate query, the per-project context, one transaction per case) is database-bound and runs in no gate until 033's verb is tested, so its 24 branches are 2 covered. Reading 1: a `Tcms.IntegrationTests` class for it, which is `qa-api-dotnet`'s and has no endpoint to drive; reading 2, **chosen**: leave it to 033's acceptance test and say so here.

**D29 — B8's recompute: four differences (B8, 2026-12-17).**
(1) *The fact SQL carries no `company_id = @company`.* B8's prompt and D5 say the predicate is "kept"; D5's own words are "as the Java spells it", and none of the seven statements nor the mirror's DELETE and INSERT spells it: the Java relied on the transaction's company and row-level security alone (`queries.tsv`). Reading 1: add `AND c.company_id = @company` to each, a second guard the Java never had and one parameter more per statement. Reading 2, **chosen**: the text verbatim, so each statement stays comparable with `queries.tsv` line for line; the scope's company is the RLS policy's (`CompanyConnectionInterceptor`), as for every other raw statement of the module.
(2) *The `Enabled` switch is read when services are registered.* The Java beans were `@ConditionalOnProperty`, so with it off neither the scheduler nor the handlers exist and an event of either type is parked. `AddTcmsRepository(IConfiguration? = null)` reads `Tcms:CaseHealth:Enabled` once, now (null reads as on), and `TcmsApp` passes `builder.Configuration`. Reading 1: register always and have the job and handlers no-op when off, which keeps `UseSetting` in a factory host working but delivers the events and silently discards them, where the Java parked them. Reading 2, **chosen**. The cost: `WebApplicationFactory` settings may reach `builder.Configuration` after `AddTcmsRepository` has read it, so a test host cannot be trusted to switch it off; no test does, and `CaseHealthRegistrationTests` proves both states over an `IConfiguration`. The thresholds are options, read at run time.
(3) *The recompute's interface takes its trigger.* Q7 declared `RecomputeAsync(ct)`; the metric's `trigger` tag needs the caller. The interface is now `RecomputeAsync(HealthTrigger, ct)` and the one-argument call is an extension that runs as `Schedule`, so no test changed. Reading 1: a second member on the interface; reading 2, **chosen**: one member, one default in one place.
(4) *The job's period is fixed-rate, and its first interval starts in `StartAsync`.* The Java was `fixedDelay` (an hour after each pass ended); a `PeriodicTimer` ticks every hour from the first tick and drops a tick that falls during a pass, and the period is set before the pass runs so a slow pass does not move the schedule. The timer is created in `StartAsync`, not in `ExecuteAsync`: since .NET 10 `ExecuteAsync` runs off the starting thread, and a test that advanced the fake clock before the loop had started saw "two minutes" mean four.
(5) *The hourly company loop is `CaseHealthPass`, behind an internal `ICaseHealthPass`.* `CompanyJobScope` is sealed and reads the company list from a database, so the job's timing could not be unit-tested without one (the rule: the loop is never tested through the base class with a real store). The pass is four lines over `ForEachCompanyAsync`; its success path is untested, its failure path (company list unreadable) is.

**D30 — G1's coverage set is the files this plan changed, not the files changed since the plan was written (G1, 2026-12-17).** G1's gate says `git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/027-…md)" HEAD -- backend-dotnet/src`. That commit (`72f2c33d`) is the plan's own, which was written the same day as 026 and *before* 026's code: the command lists 537 hand-written files, 376 of them Identity, Auth, Provisioning and 026's Project. Reading 1: measure that set. Over the nine cobertura files this gate collects it is 46.7% (2,573 of 5,506 branches), because 026's four unit projects are not in this plan's gate and their files are covered only by them (026 G1 measured them at 83.2% with those projects); a number nobody can act on, and one that would fail a plan whose own code is at 86.4%. Reading 2, **chosen**: the same command with the base at the merge of 026 (`68c1c70c`), which is the plan's actual change set: 169 hand-written files (161 under `Tcms.Repository`, plus `Http` 1, `Project` 4, `Server` 1, `Storage` 2), 160 of them with a branch to count, still minus `*.g.cs` and the scaffolded mappings. 86.4% over it (2,104 of 2,435). The plan text is not edited; a later plan that writes this gate line should name the merge of the plan before it, not its own file's first commit.

## Open questions

None.

## 6. Tasks

### B1 — The repository project, its tables and the review subjects

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `src/Tcms.Repository` exists with `AddRepository()` called by `TcmsApp`, registering its assembly
as a model module. The 19 tables of §1 are scaffolded into `src/Tcms.Repository/Persistence/` by
`tools/scaffold.sh`. `CaseReviewSubjects` and `SuiteReviewSubjects` implement `IReviewSubjectDirectory` and are
registered, and 026's `Awaits-027` tests pass when run by category (D1). `tests/Tcms.Repository.UnitTests` exists,
in `Tcms.slnx`, with a registration test. `SchemaModelTests` (025 Q2) stays green over the new mappings.
**Depends on:** — (plan 026 filed; same solution).
**Budget:** ~110k — floor 25k, `be-dotnet` skills 8k, plan §1 §3 §5 D1 D4 D9 4k, 026 Status starting facts and
Decisions 5k, `be-dotnet.md` "Entities" and `tools/scaffold.sh` 6k, the Java entities of 19 tables (~1,600 lines)
18k, `Tcms.Project`'s `IReviewSubjectDirectory` and the two Java subjects 3k, scaffold output read-back 10k, project
and test files 12k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, `dotnet test tests/Tcms.IntegrationTests --filter
"TestCategory=Awaits-027"` (green), the coverage floor over the two subject files, from the repo root `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- First, read 026's `Status:` starting facts and `## Decisions`. Where they contradict this plan, they win: record
  each difference as a dated `D<n>` here and rewrite the affected prompt blocks below (026 D1).
- `tools/scaffold.sh Repository ai_proposal case_automation_tag case_classification case_condition
  case_condition_optout case_doc_link case_flake case_health case_tag condition suite suite_case suite_condition
  suite_tag_rule suite_version test_case test_case_draft test_case_version test_step`.
- Compare each scaffolded class name to the Java entity (`TestCase`, `TestStep`, `TestCaseVersion`,
  `TestCaseDraft`, `Suite`, `SuiteVersion`, `SuiteCase`, `SuiteTagRule`, `SuiteCondition`, `Condition`,
  `CaseCondition`, `CaseConditionOptout`, `CaseClassification`, `CaseTag`, `CaseAutomationTag`, `CaseDocLink`,
  `CaseFlake`, `CaseHealth`, `AiProposal`). A difference is a row in `TcmsPluralizer.JavaNames` (025 D29).
- D9: the two `search_vector` columns are computed and stored in the scaffolded configuration.
- No navigations (025 D27, D4 here); `lock_version` on `test_case`, `suite`, `condition` is the concurrency token.
- `CaseReviewSubjects`/`SuiteReviewSubjects` (namespace `Tcms.Repository`): the live-in-project lookup
  (`deleted_at IS NULL`, same project) returning the key and title, registered with
  `services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, …>())`.
- Ledger: entities → `scaffolded`; composite-id classes → `dropped` (§5); the two subjects → `ported`.
- **Not in B1:** any endpoint, any behaviour on the entities beyond the two subjects (B2–B8); removing the
  `Awaits-027` category (Q1).

**As built (2026-12-17):**
- `src/Tcms.Repository/`: `Tcms.Repository.csproj`; `RepositoryServiceCollectionExtensions.AddTcmsRepository()`, called in
  `TcmsApp` after `AddTcmsAuth` (D11); `Persistence/` holds the 19 scaffolded entities and configurations from
  `tools/scaffold.sh Repository …` (idempotent). `test_step_action_trgm_idx` is an expression index, which EF cannot
  scaffold; `SchemaModelTests` does not compare it. All 19 are `ICompanyOwned`, none has a navigation, `lock_version` is the
  concurrency token on `test_case`, `suite` and `condition`, and the two `search_vector` columns are computed and stored (D12).
- `CaseReviewSubjects`, `SuiteReviewSubjects` (internal, scoped; each has an internal `Live(projectId, subjectId)` query
  that the unit tests read back as SQL), registered with `TryAddEnumerable`.
- `tests/Tcms.Repository.UnitTests` (in `Tcms.slnx`): `RepositoryServices`, `RepositoryRegistrationTests`,
  `ScaffoldedMappingTests`, `ReviewSubjectsTests`; 39 tests green. Coverage over the three module files: 100% lines; no
  branches exist (each lookup is one LINQ expression; behaviour against rows is 026's tests, run by category).
- Also edited: `ModuleRules.Declarations` (D12), `TcmsModelTests` (19 tables), `Tcms.Server.csproj`, `ledger.tsv` (19
  `scaffolded`, 6 composite ids `dropped` "EF composite key", 2 subjects `ported`; `check.py` ok; repository row 547 = 507
  pending + 2 ported + 13 generated + 19 scaffolded + 6 dropped).
- Gate: build clean; `dotnet format --verify-no-changes` clean; `Tcms.ArchitectureTests` 37/37; `Tcms.Server.UnitTests` 56/56;
  `~Schema` 85/85; `TestCategory=Awaits-027` 4/7 green, 3 red on `NotImplemented` (D10).
- Plan 026's starting facts held (stubbed count 240, `SessionTokenProvider.SignInAsync`, `IReviewLadder` for B2/B4/B6's
  ladders); nothing in 026's Decisions contradicted this plan beyond D10.

### Q1 — Suites, proven against Java; 026's `Awaits-027` removed

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Repository/`, the intent of `SuiteWriteEndpointTest`,
`SuiteEndpointTest` and `SuiteCompositionVersionTest` is ported, one .NET class per Java class, each citing it.
The `BothBackends` tests **pass against the Java backend** in compose; against .NET every test is red on `501` or
`NotImplementedException`, and nothing else. `[Category("Awaits-027")]` is gone from every test 026 wrote; of
those, the four subject-directory tests are green on .NET and the two whose Arrange reaches an operation B2 or B6
ports stay red on `501` until then (D10).
**Depends on:** B1 (the entities the seeds use, the registered subjects; same solution).
**Budget:** ~130k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 §5 3k, 026 Status (sign-in helper, grant
seeding) 3k, the 3 Java classes (~2,750 lines) 30k, the harness (`Seed.cs`, `ApiClient.cs`, `BothBackendsTest.cs`)
6k, 5 files written 18k, two runs' read-back 8k, churn ×1.2
**Gate: own tests** — from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in `backend-dotnet/`: `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.Suite&TestCategory=BothBackends"`
(all pass), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository."` (red only on
`501`/`NotImplementedException`, counted from the TRX), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Project.Review&TestCategory!~Awaits"` (green but the two de-awaited tests D10 names, red on
`501`); `docker compose down` (`-v` only if this session created `.env`). Do not run the unfiltered suite.

- `grep -rn 'Awaits-027' backend-dotnet/tests` finds every marked test; delete the attribute only (026 D3), never
  the test's body. The `As built` note lists the classes and the count.
- Suites are flat: membership is filed ∪ added ∪ tagged (CLAUDE.md "The hierarchy"). Seed cases and tags with
  `Seed` so all three arms are exercised on both targets.
- Ledger: each Java test class → `ported` to its .NET class.
- **Not in Q1:** making any suite test green (B2).

**As built (2026-12-17):**
- `tests/Tcms.IntegrationTests/Repository/`: `SuiteEndpointTests` (35; Java `SuiteEndpointTest`), `SuiteWriteEndpointTests`
  (90; `SuiteWriteEndpointTest`; a partial class, one file per nested group: `.Create`, `.Conditions`, `.Idempotency`,
  `.Membership` (+ Validation), `.Rename` (+ Delete), `.Ladder`), `SuiteCompositionVersionTests` (16;
  `SuiteCompositionVersionTest`): 141 tests, each class citing its Java class. Test names carry the Java group as their
  prefix (`Tree_`, `CaseCount_`, `Membership_`, `Conditions_`, `Gates_`, `Detail_`, `Create_`, `Idempotency_`, `Validation_`,
  `Rename_`, `Delete_`, `Ladder_`, `Creation_`, `Advancing_`, `Unchanged_`, `ThePin_`, `Bulk_`).
- Harness added: `Seed.Suite.cs` + `SuiteRow` (suites in a status, the three arms, library conditions and attachments, opt-out,
  key counter, suite review on), `SuiteProbe` (`BothBackendsTest.SuiteRows`), `SuiteInputs` (bodies sent with absent members left
  out, so absent = "leave alone" and `[]` = "clear"), `CaseInputs`, `CompositionFlow`; `SuiteClient` now has list/get/create/update/
  delete (raw + typed, raw string bodies, `Idempotency-Key`, `If-Match`) and a string-status `SetStatusRawAsync`; `CaseClient` has
  create/get/update/delete beside bulk; `ApiClient.Header`.
- **Awaits-027 removed** from every test 026 wrote, attribute only: `ReviewEndpointTests.cs` (2: suite ladder, bulk ladder) and
  `ReviewEndpointTests.Policy.cs` (1: `OptIn_Should_RecordOnlyTheEnabledType…`, which keeps `Awaits-028`), plus the two rows of
  `ReviewSubjectRows` (Case, Suite) that carried it. 3 test methods and 2 case rows = the seven of D10. `grep -rn 'Awaits-027'
  backend-dotnet/tests` finds nothing. The now-unused `Awaits027` constant is gone and the two comments naming it are reworded.
- Proof, against Java (compose, `TCMS_TEST_TARGET=java`): `.Repository.Suite&BothBackends` **141/141**; with
  `.Project.Review&BothBackends` **238/238** (141 + Q6's 97, so the de-awaited review tests pass on Java too).
- On .NET (`.Repository.`, classified from the TRX): **138 red, every one `But was: NotImplemented` (501)**, 3 green (D13). The four
  tests that deserialized a list before asserting its status were corrected to assert the status first. `.Project.Review&
  TestCategory!~Awaits`: 31 tests, 29 green (the four case/suite `ReviewSubjectDirectoryTests` rows among them) and 2 red on 501
  (`Ladders_Should_WriteTheSameRecord_When_ASuiteIsSubmittedOnItsOwnLadder` until B2, `Ladders_Should_OpenOneReviewPerCaseAnd…
  MoveInBulk` until B6); `OptIn_Should_RecordOnlyTheEnabledType…` stays out under `Awaits-028`.
- Not ported: `SuiteEndpointTest.Conditions.theExclusionLivesInThePredicate` asserts a Java repository query (`findForSuites`)
  with no HTTP shape: its observable (an inline row is not served) is `Conditions_Should_LeaveOutAnInlineAttachment_When_It…`, and
  the query itself is B2's unit test. `SuiteWriteEndpointTest`'s unused `NEST_PARENT`/`NEST_CHILD` fixtures are not seeded.
- Facts for B2: `SuiteCompositionVersionTests` arranges through `POST|PATCH|DELETE /cases`, `GET /cases/{id}` and bulk, so only its
  `Creation_Should_RecordVersionOneOfNothing…` can be green at B2 (D14). Java's 403 for a viewer's suite write names `permission`
  and no key (`Gates_Should_NamePermissionButNoKey…`). A suite's lock version starts at 0 and moves on every write
  (`Rename_Should_AcceptTheMatchingIfMatchQuotedOrBare…`). `PATCH` reads an absent `tagRules`/`caseIds`/condition list as "leave it" and
  `[]` as "clear it". Ledger: the three Java classes and their 22 nested groups are `ported`; `check.py --module repository` ok.
- Gate: build clean (0 warnings), `dotnet format Tcms.slnx --verify-no-changes` clean, the four filters above, `docker compose down -v`
  (this session created `.env`, deleted).

### Q2 — Case list, cross-project search, detail and tags, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Repository/`, the intent of `CaseListEndpointTest`,
`CaseSearchTest`, `CaseDetailEndpointTest` and `TagEndpointTest` is ported. The `BothBackends` tests pass against
Java and are red on `501`/`NotImplementedException` on .NET, and nothing else.
**Depends on:** Q1 (same test project).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §3 D3 3k, the 4 Java classes (~3,050 lines) 34k, the
list/detail part of the contract (`TestCaseSummary`, `TestCaseDetail`, facets) 5k, 6 files written 22k, runs 8k,
churn ×1.2
**Gate: own tests** — the Q1 gate's compose start, then `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Repository.CaseListEndpoint|FullyQualifiedName~.Repository.CaseSearch|FullyQualifiedName~.Repository.CaseDetailEndpoint|FullyQualifiedName~.Repository.TagEndpoint)&TestCategory=BothBackends"`
(all pass), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository."` (red only for the
recorded reason; Q1's 141 suite tests unchanged: 138 red on 501, 3 anonymous-401 green, D13), `docker compose down`. Do not run the unfiltered suite.

- `CaseSearchTest` drives `GET /cases/search` across projects: seed two projects with grants on one only, so the
  gate's intersection (`CrossProjectSearchService`) is observable.
- Sort and facet assertions take the Java test's literals (key order by `key_seq`, never text), never a computed
  expectation.
- **Not in Q2:** making any test green (B3).

**As built (2026-12-17):**
- `tests/Tcms.IntegrationTests/Repository/`: `CaseListEndpointTests` (84; Java `CaseListEndpointTest`; a partial class, files `.cs`,
  `.Ordering`, `.Filters`, `.Facets`), `CaseSearchTests` (23; `CaseSearchTest`), `CaseDetailEndpointTests` (51; `CaseDetailEndpointTest`;
  files `.cs`, `.Conditions`, `.Access` holding `Access_` and `Flake_`) and `TagEndpointTests` (12; `TagEndpointTest`): 170 tests, each class
  citing its Java class. A test name carries the Java nested group as its prefix (list: `Page_`, `ByIds_`, `Ordering_`, `Filters_`, `Facets_`,
  `Owners_`, `Authorship_`, `Classification_`, `Gates_`; detail: `TheCase_`, `Steps_`, `Conditions_`, `Automation_`, `Access_`, `Flake_`;
  search: `Count_`, `Personas_`, `ProjectFilter_`, `KeyLookup_`, `Scope_`, `Hit_`, `Paging_`, `Refusals_`, `OwnerFilter_`, `Gates_`; tags:
  `Membership_`, `Ordering_`, `Isolation_`, `Gates_`). None contains `Tenancy`, `Schema`, `Ops` or `Review` (`--list-tests` on those filters
  finds no test of these four classes).
- Harness added: `Seed.Case.cs` with `CaseRow`, `StepRow`, `FlakeRow` (`CaseAsync`, `CaseClassifiedAsync`, `CaseClassifiedByNameAsync`,
  `CaseAutomationTagAsync`, `CaseStepAsync`, `CaseConditionAsync`, `CaseFlakeAsync`); one seeder and world per Java fixture
  (`CaseListSeeder`/`CaseListWorld`, `CaseSearchSeeder`/`CaseSearchWorld`, `CaseDetailSeeder`/`CaseDetailWorld`, `TagSeeder`/`TagWorld`) —
  each test seeds its own companies, so the Java's fixed UUIDs and per-test table resets are gone, and an account's email carries its company
  id because `app_user.email` is instance-wide; `CaseQuery` (parameters as typed, encoded by the client); `CaseClient.ListRawAsync`/`ListAsync`
  (adds `size=200` when the query names none, as the Java helper did), `CaseSearchClient` (`Api.CaseSearch`), `TagClient` (`Api.Tags`);
  `Dtos/CasePageDto` and `CaseSearchPageDto` (the inline `allOf` pages are not generated); `CaseProbe` (`BothBackendsTest.CaseRows`);
  `FacetCounts`; `DeprecatedFields.GherkinSourceOf` (the one read of `[Obsolete] gherkinSource`, a `#pragma` with its reason);
  `ApiClient.Body`; nine more readers on `ServedJson` for keys present or null inside an item, a nested object or a step. Typed reads wherever
  the contract has a type (so an undeclared member fails, `Disallow`), `ServedJson` where the Java asserted `has(field)`.
- Proof, against Java (compose, `TCMS_TEST_TARGET=java`, the GitHub env pair set): the four classes **170/170** (84 + 23 + 51 + 12).
- On .NET (`.Repository.`, 311 tests = Q1's 141 + 170, classified from the TRX): **304 red, every one `But was: NotImplemented` (501)** — 166
  of them Q2's, Q1's 138 unchanged — and **7 green**: Q1's 3 and Q2's 4 anonymous-401 (D15).
- Differences from the Java, none in what is asserted: `CaseDetailEndpointTest.Conditions.theExclusionLivesInThePredicate` is not ported — it
  asserts `CaseConditionRepository.findForCase`, a repository query with no HTTP shape; its observable is
  `Conditions_Should_LeaveOutAnInlineAttachment_When_ItHasNoTitleToServe`, and the query is B3's unit test (Q1's precedent).
  `CaseSearchTest.rlsIsNotTheBoundary` read the container superuser; the harness holds the owner only, so `CaseProbe` counts as `tcms_owner`
  with `app.current_company` set — the RLS-bounded view a company's session has. Added, not in the Java: the anonymous `401` for the detail and
  the tags, and `Filters_Should_TreatAnUnderscoreAsLiteral_When_ItIsTyped` (`CaseSpecifications.escapeLike` escapes `_` as well as `%`; the
  Java test exercised only `%`).
- For B3: every Q2 Arrange is SQL, so none reaches a later task's operation and all 166 can go green at B3. One test reads another module:
  `Page_Should_AgreeWithThePickersCaseCount_When_TheProjectHoldsALiveCaseInADeletedSuite` calls `GET /projects` (026 B7's `caseCount`). It has
  not been run against the .NET `caseCount`; if it disagrees it is a 026 defect surfacing here: a dated `D`, the test left red.
- Ledger: the four Java classes and their 18 nested groups are `ported` (22 rows); `check.py --module repository` ok.
- Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx --verify-no-changes` clean; the Java filter 170/170; `.Repository.` as
  above; `docker compose down -v` (this session created `.env`, deleted).

### Q3 — Case create and update, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Repository/`, the intent of `CaseCreateEndpointTest` and
`CaseUpdateEndpointTest` is ported. The `BothBackends` tests pass against Java and are red on `501` on .NET.
**Depends on:** Q2 (same test project).
**Budget:** ~130k — floor 25k, `qa-dotnet` skills 16k, plan §5 2k, the 2 Java classes (~2,770 lines) 30k, the
create/patch request schemas 4k, 4 files written 20k, runs 8k, churn ×1.2
**Gate: own tests** — the Q1 gate's compose start, then `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Repository.CaseCreateEndpoint|FullyQualifiedName~.Repository.CaseUpdateEndpoint)&TestCategory=BothBackends"`
(all pass), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository."` (red only for the
recorded reason; earlier counts unchanged), `docker compose down`. Do not run the unfiltered suite.

- `If-Match` carries the `lockVersion` the client read (`CaseController.java:548-591`); assert the Java's statuses
  and `Problem` bodies for missing, stale and malformed values.
- `Idempotency-Key` replays: assert the Java's replay status and body literally.
- **Not in Q3:** making any test green (B4).

**As built (2026-12-17):**
- `tests/Tcms.IntegrationTests/Repository/`: `CaseCreateEndpointTests` (55; Java `CaseCreateEndpointTest`; a partial class, files `.cs` (`Gate_`, `Keys_`,
  `VersionOne_`), `.Idempotency`, `.Assigned` (Java `ServerAssigned`), `.Validation` (`Validation_` and `Deferred_`, Java `TheProcedureMayBeDeferred`)) and
  `CaseUpdateEndpointTests` (100; `CaseUpdateEndpointTest`; files `.cs` (`Gate_`, `Versioning_`, `Steps_`, `Concurrency_`), `.Validation`, `.Partial`
  (`Partial_` = Java `PartialEdits`, `Refused_`, `Tags_`, `Unfiled_`), `.Classification`, `.Audit`): 155 tests, each class citing its Java class. None
  of the names contains `Tenancy`, `Schema`, `Ops` or `Review`.
- Harness added: `CaseBody` (a request body written member by member: absent, explicit `null` and the order are the test's, which the typed
  `TestCaseInput` cannot say — the delta tests are about exactly that; `NewCase`, `Edit`, `Delta`, `Step`, `GherkinStep`, `With`, `Without`, `Names`),
  `CaseCreateSeeder`/`CaseCreateWorld` and `CaseUpdateSeeder`/`CaseUpdateWorld` (two fresh companies per test; the update world's `full` is APPROVED at
  version 7, lock version 3, with three steps written out of position order and `@smoke`/`@regression`), `CaseWriteProbe` (`BothBackendsTest.CaseWrites`:
  cases by `key_seq`, versions with their snapshot as a `VersionSnapshot`, steps, audit rows with `Change(name)`, the lock version, any column as text, tags,
  classification, a company value's id, all as `tcms_owner` with the company set), `ContractSchemas.RequiredOfAsync` (the `required` array of a schema,
  YamlDotNet over `docs/specs/openapi.yaml`), and on `CaseClient` `CreateJsonRawAsync`/`CreateJsonAsync` (`Idempotency-Key`) and
  `UpdateJsonRawAsync`/`UpdateJsonAsync` (`If-Match` as the header's own text — quoted, weak or not a number).
- Proof, against Java (compose, `TCMS_TEST_TARGET=java`, the GitHub env pair set): the two classes **155/155** (55 + 100), on the first run and again after
  the `Seed` change below. The two computed `required` checks have a vacuity guard (`enforced` is non-empty) and compare both directions.
- On .NET (`.Repository.`, 466 tests = Q1's 141 + Q2's 170 + 155, classified from the TRX): **457 red, every one `But was: NotImplemented` (501)** — 153 of them
  Q3's, Q1's 138 and Q2's 166 unchanged — and **9 green**: Q1's 3 and Q2's 4 and the two anonymous-`401` tests of this task (D15's reading). `.Project.Review&
  TestCategory!~Awaits` unchanged: 31 tests, 29 green, 2 red on 501.
- The Java's literals, kept: the first key is `TC-1` and the second, in another project of the company, `TC-2` (a fresh company's counter starts at 1 and
  the fixture's two seeded cases are keyed 900 and 901); a replay answers `200` with the same case, `201` with `Location` `/api/v1/projects/{p}/cases/{id}` on
  the first; `If-Match` missing is last-write-wins (`200`), stale `409` `Problem` "Someone else saved first" / "Reload the case to see the newer version, then
  reapply your change." with no `errors`, quoted `"3"` accepted, `not-a-number` and `W/"3"` `400` "Validation failed" / "Check the highlighted fields." with
  `errors.If-Match` = "Send the case's lockVersion as the If-Match header, or omit the header."; an unreadable body is `400` on `body` "The request body could not
  be read as a test case."; `403`'s detail names "permission to create test cases" / "permission to edit test cases" and never the key. Asserted literally (the
  Java asserted only `contains("Reload")` and the status of the malformed and weak cases), and green on Java.
- Differences from the Java, none in what is asserted beyond the above: the create tests that send a refused or replayed request assert its status first (a
  `400` that never happened could not otherwise read as a counter that did not move); `aRetryWritesNothing` counts the audit rows before the next create, as the
  Java did, instead of after; the update class's helper `assign` writes a retired value directly with `Seed.CaseClassifiedAsync`, as the Java's `assignDirectly`.
  The computed `required` checks accept `201`/`400` (create) and `200`/`400` (update) for each dropped field, so a `501` is a named failure and not an empty `enforced`.
- Ledger: the two Java classes and their 18 nested groups are `ported` (20 rows) and the seven test-local records (the create class's `CaseRow`, `VersionRow`, `StepRow`, `AuditRow`
  and the update class's `VersionRow`, `StepRow`, `AuditRow`) are `dropped` as harness records (`StoredCase`, `StoredVersion`, `StoredStep`,
  `StoredAudit`); `check.py --module repository` ok.
- Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx --verify-no-changes` clean; the Java filter 155/155; `.Repository.` as above;
  `docker compose down -v` (this session created `.env`, deleted).

### Q4 — Delete, quarantine, clone, drafts, versions and step suggestions, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Repository/`, the intent of `CaseDeleteEndpointTest`,
`CaseQuarantineEndpointTest`, `CaseCloneEndpointTest`, `CaseDraftEndpointTest`, `CaseVersionEndpointTest` and
`StepSuggestionEndpointTest` is ported. The `BothBackends` tests pass against Java and are red on `501` on .NET.
**Depends on:** Q3 (same test project).
**Budget:** ~145k — floor 25k, `qa-dotnet` skills 16k, the 6 Java classes (~3,160 lines) 34k, their contract
schemas 4k, 8 files written 26k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's compose start, then `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Repository.CaseDeleteEndpoint|FullyQualifiedName~.Repository.CaseQuarantineEndpoint|FullyQualifiedName~.Repository.CaseCloneEndpoint|FullyQualifiedName~.Repository.CaseDraftEndpoint|FullyQualifiedName~.Repository.CaseVersionEndpoint|FullyQualifiedName~.Repository.StepSuggestionEndpoint)&TestCategory=BothBackends"`
(all pass), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository."` (red only for the
recorded reason; earlier counts unchanged), `docker compose down`. Do not run the unfiltered suite.

- A draft is per user and per case: two signed-in users are needed to observe the isolation the Java asserts.
- **Not in Q4:** making any test green (B3, B4, B5).

**As built (2026-12-17):**
- `tests/Tcms.IntegrationTests/Repository/`: `CaseDeleteEndpointTests` (24; Java `CaseDeleteEndpointTest`; prefixes `Gate_`, `Authorship_`, `Effect_`), `CaseQuarantineEndpointTests`
  (19; `Gate_`, `Body_`, `State_`), `CaseCloneEndpointTests` (24; `Gate_`, `Copying_`, `Stripping_`, `Files_`, `Replay_`), `CaseDraftEndpointTests` (28; `Gate_`,
  `Writing_`, `Reading_`, `Staleness_`, `Promotion_`), `CaseVersionEndpointTests` (23; `Listing_`, `Authors_`, `Gate_`, `CrossCompany_` for the Java's `Tenancy` group, so no name joins
  the 025 filter) and `StepSuggestionEndpointTests` (13; `Ranking_`, `Membership_`, `Isolation_`, `Query_`): 131 tests, each class citing its Java class and a
  group per Java nested class. Where the Java had a nested `Gates` group the .NET prefix is `Gate_`, as Q3's.
- Harness added: `CaseLifecycleSeeder`/`CaseLifecycleWorld` (two fresh companies per test; Banking granted to lead, engineer, colleague, viewer, robot (Automation Service) and admin
  (Company Admin plus Test Engineer on the project); Locked granted to nobody; Umbra's outsider is a Test Lead; the no-grant member holds nothing; suites Payments, Refunds,
  Locked, Umbra) with one content seeder per class (`CaseDeleteSeeder`, `CaseQuarantineSeeder`, `CaseCloneSeeder`, `CaseDraftSeeder`, `CaseVersionSeeder`,
  `StepSuggestionSeeder`, whose literals are the Java's), `Seed.Lifecycle.cs` (`CaseVersionAsync` + `VersionRow`, `CaseAutomationAsync`, `CaseApprovedAsync`,
  `OrphanAttachmentAsync`, `NewId`), `CaseWriteProbe` + `QuarantinedAsync` (bool?, null = no `case_flake` row), `DraftUsersAsync`, `DraftRowCountAsync`, `VersionRowCountAsync`,
  `AttachmentsOfAsync` → `StoredAttachment`, `StoredAudit.ChangeString`; `CaseClient` + quarantine, clone (`Idempotency-Key`), versions, draft get/put/discard (a body as text),
  and the attachment upload (multipart `file`), content and delete the clone tests need (Q6 extends them); `StepSuggestionClient` (`Api.StepSuggestions(token)`);
  `Dtos/CaseDraftDto` (the generated `CaseDraft` carries a whole `TestCaseInput`, whose required enums cannot read the fragment a draft may be; the content DTO names
  title, objective and steps and skips the rest); `DraftBodies`, `CloneBodies`.
- Proof, against Java (compose, `TCMS_TEST_TARGET=java`, the GitHub env pair set): the six classes **131/131**, on the first run and after the two edits below.
- On .NET (`.Repository.`, 597 tests = 466 + 131, classified from the TRX): **582 red, every one `But was: NotImplemented` (501)** — 125 of them Q4's, the earlier 466's 457 unchanged —
  and **15 green**: the 9 of Q1–Q3 and Q4's six anonymous-`401` tests (one per class; D13/D15's reading, D17). `.Project.Review&TestCategory!~Awaits` unchanged: 31 tests, 29 green, 2 red on 501.
- Two edits after the first .NET run, so no test other than the anonymous ones is green on the stub: the step-suggestion class's separate fixture-guard test (the triple is written
  three times in one case, read as `tcms_owner`) is folded into the ranking test, whose first assertion it is; and `CrossCompany_Should_NeverEchoTheOtherClientsComments…` (green on
  501 because no body held the string) first reads the other client's own history as its own lead and asserts the comments are there to be leaked.
- Differences from the Java (D17): the clone class's source case is written as rows, not through `POST /cases`, `POST /conditions` and `GET /classification`, so no clone test arranges through an
  endpoint a later task ports (D14; B6's conditions would otherwise sit under B5's clone tests), and its audit test counts one `case.created` row where the Java counted two. The clone
  `Files_` group cannot reach the Java's in-process `AttachmentStore`: "the clone's bytes exist" is read back through the content endpoint, and the orphan (`store.delete` after an
  upload) is a file row over a key nothing stored (`Seed.OrphanAttachmentAsync`), which is the state the Java's write ordering leaves. The draft tests' `PATCH` bodies are the SPA's full
  payload through `CaseBody`. Every refusal test that then asserts something did not change asserts the refusal's status first.
- The Java answered, literally, and the tests keep it: delete `204` with no body, a second delete `404`, `updated_by` the deleter and `created_by` the author; a quarantine `200` with the
  `CaseFlake`, `flakeScore` null and `executions` 0 for an unscored case, a release of a case never quarantined writes no `case_flake` row and answers `quarantined: false`; a draft with no
  row is `204` with no body, `updatedBy` is not served, the key is (case, user), a draft over 256 KiB is `400` naming `content`; the versions list serves `[]` for no history and `404` with no
  body for a deleted case whose rows survive; a clone is `201` first and `200` on an `Idempotency-Key` replay, copies the checksum, answers the source's suite when none is named and
  `400` on `suiteId` for another project's, sets `TO_BE_AUTOMATED` and a null key for an `AUTOMATED` source.
- Ledger: the six Java classes and their 24 nested groups are `ported` (30 rows); `check.py --module repository` ok.
- Observation, not changed (a Q3 test name): `Versioning_Should_WriteTheNextVersion_When_ARealChangeFollowsANoOpSave` contains `OpS`, which the case-insensitive `~Ops` of the 025 filter
  matches; `--list-tests` for that filter shows 175 names, none of Q4's. B4 renames it if the 025 count has to stay 172.
- Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx --verify-no-changes` clean; the Java filter 131/131; `.Repository.` as above; `docker compose down -v` (this session
  created `.env`, deleted).

### Q5 — Gherkin, `.feature` import and bulk edits, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Repository/`, the intent of `CaseGherkinEndpointTest`,
`FeatureImportTest` and `CaseBulkEndpointTest` is ported. The `BothBackends` tests pass against Java and are red on
`501` on .NET.
**Depends on:** Q4 (same test project).
**Budget:** ~135k — floor 25k, `qa-dotnet` skills 16k, plan D2 2k, the 3 Java classes (~2,700 lines) 30k, the
contract's four Gherkin refusal types and the bulk schemas 5k, 5 files written + `.feature` fixtures 22k, runs 8k,
churn ×1.2
**Gate: own tests** — the Q1 gate's compose start, then `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Repository.CaseGherkinEndpoint|FullyQualifiedName~.Repository.FeatureImport|FullyQualifiedName~.Repository.CaseBulkEndpoint)&TestCategory=BothBackends"`
(all pass), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository."` (red only for the
recorded reason; earlier counts unchanged), `docker compose down`. Do not run the unfiltered suite.

- `parse-gherkin` takes `text/plain` and `feature` returns `text/plain` (`CaseController.java:220`, `:381`): the
  client sends and reads raw text, never JSON.
- The four Gherkin refusals carry their code as the `Problem`'s `type` and the position as `line` (025 D22): assert
  the Java's literals, line numbers included.
- `.feature` fixtures are files in the test project, copied to the output, shared by both targets.
- **Not in Q5:** making any test green (B6, B7).

**As built (2026-12-17):**
- `tests/Tcms.IntegrationTests/Repository/`: `CaseGherkinEndpointTests` (29; Java `CaseGherkinEndpointTest`; prefixes `Rendering_`, `Parsing_`, `RefusalLine_`, `RenderingADraft_`, `RoundTrip_`, `Gate_`),
  `FeatureImportTests` (32; `Preview_`, `Gate_`, `Apply_`) and `CaseBulkEndpointTests` (61; `Single_` for the Java's `SingleCaseStatus`, `ApproveGate_`, `Ladder_`, `Accounting_`, `Versions_`,
  `Argument_` for `TheOtherActions`, `Request_`, `Gate_`): 122 tests, each class citing its Java class. No name joins the 025 filter: one (`…TheFileDropsIt`) contained `ops` and was renamed;
  `--list-tests` for that filter still shows 175. The Java had 115 `@Test`s; the extra 7 are five anonymous-401 tests (feature, parse, render, bulk, status — the api rule wants one per endpoint, D19) and two
  Java tests that asserted two things split in two (the two-scenarios/empty-paste refusals; the empty file list/unknown suite id).
- Fixtures: the eight `.feature` files the import test reads are copied, byte for byte, from `backend/src/test/resources/gherkin/import/` to `Repository/Features/import/` and copied to the output by one
  `<None Update=… CopyToOutputDirectory>` in the csproj; `FeatureFixtures.Text(name)` reads them from `AppContext.BaseDirectory`, so both targets send the same bytes. (`everything.feature` and `report.json` belong to
  Java unit/execution tests and were not copied.)
- Harness added: `CaseGherkinSeeder`, `CaseBulkSeeder`, `FeatureImportSeeder` (each a world over `CaseLifecycleSeeder`; the import's uses the new `SeedWithoutSuitesAsync`, because its Java fixture counts
  suites: five, `TS-1`…`TS-5`, counter at 6, and the orphan `TC-900` / sibling `TC-901`), `Seed.Import.cs` (`CaseRenameAsync`, `CaseLifecycleAsync`, `CustomRoleAsync`/`DropCustomRoleAsync` — the role holding every key
  the import asks about except `library:manage`, dropped in `[TearDown]` so `SeedDataTests`' instance-wide custom-role count stays zero), `CaseWriteProbe` + `RowCountAsync`, `CaseIdOfAutomationKeyAsync`,
  `ImportedOfAsync` → `StoredImport`, `ImportedAutomationKeysAsync`, `OptOutCountOfAsync`, `ConditionCountOfAsync`, `AuditActionsAsync` (oldest first), and `StoredAudit.Id`; `CaseClient` + `ParseGherkin*`
  (`text/plain` in, a content type argument for the 415 test), `RenderGherkin*`, `Feature*` (sends `Accept: text/plain`: RestSharp's default `Accept` is JSON and `GET …/feature` answers `406` to it, which the
  Java's MockMvc never sent), `SetStatusRawAsync`, `BulkJsonRawAsync`/`BulkJsonAsync`; `Api.FeatureImports(token)`; `ApiClient.Header` now reads content headers too (`Content-Disposition`);
  `BulkBodies`, `ImportBodies`, `GherkinBodies` (request bodies member by member over `CaseBody`, so `dryRun` can be absent and `ownerId` an explicit `null`), `ImportPlanRows`, `FeatureText.MatchedInOrder`
  (the Java's `containsSubsequence` over lines).
- Proof, against Java (compose, `TCMS_TEST_TARGET=java`): the three classes **122/122** on the first run after the `Accept` fix, and on two reruns (the second after the rename); no custom role is left in the
  database (`select count(*) from role where not built_in` → 0).
- On .NET (`.Repository.`, 719 tests = 597 + 122, classified from the TRX): **698 red, every one `NotImplemented` (501)** — 116 of them Q5's — and **21 green**: the 15 of Q1–Q4 and Q5's six
  anonymous-`401` tests (three for the Gherkin endpoints, one for the import, two for bulk and status). 025's filter 175 names, unchanged.
- The Java answered, literally, and the tests keep it: the four refusals as `400` with `type` `gherkin-syntax` (`Line 4, column 3: …`, line 4), `gherkin-outline` (line 3), `gherkin-many-scenarios` (`This text holds 2
  scenarios; paste one, or import the file`, line 4 — the surplus) and `gherkin-empty` (`No steps found`, no `line` member); `413 payload-too-large` over 256 KiB with no `line`; `415` for a JSON paste and a
  text render; `404` with no body for a member with no grant; the feature served as `text/plain` named `inline; filename="E3OLB-1.feature"`; a read-only caller gets `200` and a plan with every row refused
  (`needs case:create`); a replay is `SKIP` `exists (SKIP)`, an unchanged file under `UPDATE` is `SKIP` `unchanged since import` and keeps a human's rename; bulk answers `200` with `skipped` carrying the
  display key (or the id's text for one that resolves to no case of the project) and the ladder's sentence, and `403` where the ladder asks `case:approve` of the whole request.
- Observation, not changed: the plan's task table says Q5's reds turn green at B6/B7, but the 12 `PUT …/status` tests of `CaseBulkEndpointTests.Single_` need only B4 (D18).
- Ledger: the three Java classes and their 15 nested groups are `ported` (3 + 15 rows; `AuditRow`, the bulk test's record, `dropped`); `check.py --module repository` ok.
- Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx --verify-no-changes` clean; the Java filter 122/122; `.Repository.` as above; `docker compose down -v` (this session created `.env`, deleted).

### Q6 — Conditions, AI proposals and case attachments, proven against Java; storage roots in the harness

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Repository/`, the intent of `ConditionWriteEndpointTest`,
`ConditionLibraryEndpointTest`, `AiProposalEndpointTest` and `CaseAttachmentEndpointTest` is ported. The
`AiProposalEndpointTests` cases that need the documentation module are `Awaits-029` (§2). `TcmsAppFactory` sets
`Storage:Evidence:Root`, `Storage:Reports:Root` and `Storage:RawReports:Root` to per-run temporary directories
(D8). The `BothBackends` tests pass against Java and are red on `501` on .NET; the 025 and earlier-Q filters are
unchanged.
**Depends on:** Q5 (same test project).
**Budget:** ~145k — floor 25k, `qa-dotnet` skills 16k, plan §2 D8 3k, 025 D37 2k, the 4 Java classes (~3,060 lines)
34k, `TcmsAppFactory.cs` and the multipart contract 4k, 7 files written 24k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's compose start, then `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Repository.ConditionWriteEndpoint|FullyQualifiedName~.Repository.ConditionLibraryEndpoint|FullyQualifiedName~.Repository.AiProposalEndpoint|FullyQualifiedName~.Repository.CaseAttachmentEndpoint)&TestCategory=BothBackends"`
(all pass, the `Awaits-029` ones included: Java has the documentation module), `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.&TestCategory!~Awaits"` (red only for the
recorded reason), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"` (green with the new keys),
`docker compose down`. Do not run the unfiltered suite.

- The storage keys go in `TcmsAppFactory` itself, so every host the harness builds (the shared one and each
  fixture's own) has writable roots, and each directory is deleted on dispose.
- A file over `Storage:MaxFileBytes` (10 MiB) is refused: assert the Java's status and body for the oversize case.
- A credential (API token) cannot accept a proposal, and an agent principal reaches the endpoint
  (`AiProposalEndpointTest` "aCredentialCannotAccept", "theAgentReachesTheEndpoint"): seed them with 026's
  API-token and assistant seeding.
- **Not in Q6:** making any test green (B5, B6); the storage probe at start-up (B5).

**As built (2026-12-17):**
- `tests/Tcms.IntegrationTests/Repository/`: `ConditionWriteEndpointTests` (49; three partial files; prefixes `Creating_`, `Editing_`, `Attaching_`, `Declining_`; Java `ConditionWriteEndpointTest`),
  `ConditionLibraryEndpointTests` (31 methods, 33 cases with the blank-`q` pair; `Library_`, `Type_`, `Search_`, `Gate_`), `AiProposalEndpointTests` (55; four partial files; `Gate_`, `Verdict_`, `Body_`,
  `Replay_` for the Java's `Idempotency`, `Queue_`, `Decision_`, `Verifies_`) and `CaseAttachmentEndpointTests` (22; `Gate_`, `Scoping_`, `Detail_`, `Writes_`): **159 tests** (157 methods + 2 `[TestCase]` rows),
  each class citing its Java class. The Java had 135 `@Test`s in the four; the extra 24 are the anonymous-`401` tests (POST and PUT conditions, the library, five proposal operations in one test, three attachment operations in one), the oversize upload,
  and Java tests that asserted two things split in two. Not ported: `CaseAttachmentEndpointTest.OwnerTypes` and `ConditionLibraryEndpointTest.Predicate` (D20).
- **`Awaits-029`: 8 tests**, all in `AiProposalEndpointTests.Verifies.cs`: `Verifies_Should_CarryTheClaimsBackExactlyAsFiled…`, `…BeFiledAndRefusedAtAccept_When_TheClaimNamesABlockThatIsGone`, `…Answer400_When_TheBlockIsOnAnotherPageOfTheProject`,
  `…Answer400AtFileTime_When_TheRelationshipIsOutsideTheThree`, `…LinkTheCaseToTheClaimedBlockOnly…`, `…WriteTheRelationshipSent_When_TwoClaimsBecomeTwoLinks`, `…WriteOneLink_When_TheEventIsDeliveredTwice`,
  `…LoseTheLinkAndKeepTheCase_When_ThePageIsDeletedBetweenAcceptAndDelivery` — exactly the Java methods that call its `page`, `linksOn` or `deliver` helpers. `bothIdsAreRequired`, `nothingClaimedIsTheEmptyArray` and `nothingClaimedIsNoNotice` need no page and are not tagged. 029's first `Q` task removes the category.
- `TcmsAppFactory`: `Storage:Evidence:Root`, `Storage:Reports:Root` and `Storage:RawReports:Root` are `evidence`, `reports` and `raw-reports` under one `Directory.CreateTempSubdirectory("tcms-storage-")` per host, created lazily, deleted on dispose (D8); set before the `customize` callback so a fixture can still override.
- Harness added: `Clients/ConditionClient`, `Clients/AiProposalClient`, `Clients/DocPageClient` (`POST`/`GET /doc-pages`, only what the Awaits-029 tests need) and `Api.Conditions/AiProposals/DocPages(token)`; `Dtos/AiProposalDto` (lenient: a proposal's `testCase` is a fragment, not a `TestCaseInput`);
  `ConditionWriteSeeder`, `ConditionLibrarySeeder`, `CaseAttachmentSeeder`, `AiProposalSeeder` (worlds over `CaseLifecycleSeeder`); `ConditionBodies`, `ProposalBodies`; `Seed.Condition.cs` (`ConditionStoredUsageAsync`, `ConditionRetiredAsync`,
  `SuiteConditionDeletedAsync`, `AgentCredentialAsync`, `DocPageDeletedAsync`, `OutboxRequeuedAsync`); `CaseWriteProbe.ProposalColumnAsync/OutboxEventTypesAsync/OutboxStatusesAsync`; `OutboxDelivery.AwaitSentAsync` (below);
  `CaseClient.AttachBytesRawAsync/AttachBytesAsync` (Q4's four attachment methods and `AttachmentsOfAsync` are reused, not duplicated); `ServedJson.NullItemNames`.
- `OutboxDelivery`: the Java test calls the dispatcher by hand; a black-box test cannot, so it waits on the target's own, polling the outbox row status with a `PeriodicTimer` (1 s tick, 3 min deadline). On compose Java `tcms.outbox.interval` defaults to one minute, so a delivering test takes up to a minute; the four delivery tests are the slowest of the 159.
- Proof, against Java (compose, `TCMS_TEST_TARGET=java`, GitHub client pair set): **159/159** (4 min 39 s) after one fix: RestSharp's `AddFile` with a null type sends `text/plain`, and the Java answered it, so the "no content type" test writes its multipart body by hand
  (`CaseClient.WithoutPartType`) and gets `application/octet-stream`. The oversize upload (10 MiB + 1 byte) answers **`413`**, no attachment row written.
- On .NET (`.Repository.&TestCategory!~Awaits`, 870 tests = 719 + 151, classified from the TRX): **844 red, every one `NotImplemented` (501)** and **26 green**, the 21 of Q1–Q5 and five anonymous-`401` tests (POST and PUT conditions, library, proposals, attachments). With the 8 `Awaits-029` tests `.Repository.` is 878.
- 025's filter (`Tenancy|Schema|Ops`): `--list-tests` shows 175 names, unchanged after one rename (`…NeverExposeTheTenancyFields…` → `…NeverExposeTheCompanyOrProjectColumns…`). It runs 173 and the one red in it is Q1's `Tree_Should_NeverExposeTheTenancyColumns_When_ASuiteIsServed`, red on 501 by design since Q1 (D13).
- Ledger: the four Java classes and 19 of their 23 nested groups `ported` (4 + 19 rows), `OwnerTypes`, `Predicate` and the test-local records `Page` and `AgentToken` `dropped` with notes; `check.py --module repository` ok.
- Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx --verify-no-changes` clean; the Java filter 159/159; `.Repository.` as above; `docker compose down -v` (this session created `.env`, deleted).

### Q7 — Case health and the dashboard

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Repository/`, the intent of `CaseHealthRecomputeTest`
(`DotnetOnly`: it drives the recompute and the six fact sources) and `DashboardEndpointTest` (`BothBackends`) is
ported. `DashboardEndpointTests` pass against Java and are red on `501` on .NET; `CaseHealthRecomputeTests` are red
on `NotImplementedException("B8")` only.
**Depends on:** Q6 (same test project).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §3 D5 D6 3k, the 2 Java classes (~2,960 lines) 32k,
`Harness/OutboxBinding.cs` as the binding pattern 3k, 5 files written + the health seam 22k, runs 8k, churn ×1.2
**Gate: own tests** — the Q1 gate's compose start, then `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.DashboardEndpoint&TestCategory=BothBackends"`
(all pass), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.&TestCategory!~Awaits"`
(red only for the recorded reason; earlier counts unchanged), `docker compose down`. Do not run the unfiltered suite.

- `CaseHealthRecomputeTest` autowires `CaseHealthRecomputeService`, `ExecutionFacts`, `ApprovalFacts`,
  `ConditionDrift`, `SpecLinkage`, `OwnerStanding`, `CaseCompleteness` and `CaseHealthProperties`. Reach them through
  interfaces declared in `src/Tcms.Repository/Health/` with `Pending*` implementations throwing
  `NotImplementedException("B8")`, or through a `Harness/CaseHealthBinding` that B8 binds where an interface would
  invent a shape early (025 D32). Record which in `As built`.
- Seed `test_run`, `test_execution`, `doc_link`, `review` and the other foreign rows with SQL as `tcms_owner`, with
  the company set on each insert; the event-driven recompute is exercised by recording `execution.results_changed`
  and `documentation.links_changed` through `IOutbox` and dispatching (no `Awaits-028`/`-029`, §2).
- Thresholds and signal order are the Java test's literals.
- **Not in Q7:** making any test green (B8).

**As built (2026-12-17):**
- **Seam: both, as D21 says.** `src/Tcms.Repository/Health/` declares `ICaseHealthRecompute` (`RecomputeAsync(ct)`, the number of cases written), `IExecutionFacts` (`RecomputeExecutionSignalsAsync(cutoff, now, ct)`, `RecomputeAutomationDriftAsync(cutoff, now, ct)`),
  `IApprovalFacts`, `IConditionDrift`, `ISpecLinkage`, `IOwnerStanding` and `ICaseCompleteness` (each `Recompute…Async(now, ct)`), and `Health/Pending/Pending*` are `internal sealed` and throw `NotImplementedException("B8")`; `AddTcmsRepository()` `TryAddScoped`s them.
  `PendingHealthRecomputeHandler : IOutboxHandler<JsonElement>` is registered with `AddOutboxHandler` for both `OutboxEvents.ResultsChanged` and `OutboxEvents.DocLinksChanged`, so a delivered event fails on its outbox row with the B8 error instead of going `DEAD` for want of a handler.
  `DocumentationFacts` has no interface (the mirror is refreshed inside the recompute; the Java test reaches it only through it) and `CaseHealthProperties` is `Harness/CaseHealthBinding.Thresholds(IServiceProvider)` → `CaseHealthThresholds(LongUnexecuted, StaleAutomation)`, which throws `NotImplementedException("B8")` until B8 binds it to `CaseHealthOptions`.
- `tests/Tcms.IntegrationTests/Repository/`: `CaseHealthRecomputeTests` (`DotnetOnly`, six partial files; 110 tests = 91 methods, the twelve rows of one `[TestCase]` (`Automation_Should_NeverRaiseBothHalvesOfThePair…`) and the seven of one `[TestCaseSource]` (`Boundary_Should_WriteOnlyItsOwnColumns…`, one per fact statement); prefixes `Signals_`, `LastResult_`, `Automation_`, `Approval_`, `Condition_`, `Mirror_`, `Linkage_`, `Owner_`, `Complete_`, `Boundary_`, `Stamp_`, and one `Thresholds_` test for the 90 and 14 day defaults), `CaseHealthRecomputeEventTests`
  (`DotnetOnly`, 4: both events recorded coalesced through `IOutbox` and dispatched on a host of its own with `OutboxBinding.HostSettings`; the name contains `CaseHealthRecompute` and not `Outbox`, so B8's `~Outbox` gate does not pick it up) and `DashboardEndpointTests` (`BothBackends`, three partial files; 32; `Shape_`, `Lifecycle_`, `Health_`, `Feature_`, `Owner_`, `Automation_`, `Activity_`, `FilterKeys_`),
  each citing its Java class. The Java had 92 and 31 `@Test`/`@ParameterizedTest` methods; the extras are the four event tests, `Thresholds_`, the dashboard's anonymous `401`, and the rows of the two parameterised methods, which the count by method does not see. No name contains `ops`, `Tenancy`, `Schema` or `Review` (`…NoReviewAtAll` became `…NoSignOffRecordAtAll`).
- Harness added: `CompanyTransaction` (a pooled owner connection with the company set for the transaction), `CaseHealthSeeder` + `CaseHealthWorld` (the fixture as rows, dated from the target's clock: 10 days is inside both windows, 120 outside both), `CaseHealthProbe` (signals in `SIGNAL_COLUMNS` order, the stored last result, the mirror, and the nudges between two recomputes: a signal set by hand, a link made or withdrawn, executions removed,
  a membership changed), `CaseHealthFlow` (one DI scope per call with `CompanyContext.EnterCompany`; `RecomputeAsync`, `RunAsync` for one statement inside a `TcmsDbContext` transaction, `RecordAsync`/`DispatchAsync` for the events), `CaseHealthBinding`, `CaseHealthStatementRows`, `StoredLastResult`, `MirroredLink`;
  `Clients/DashboardClient` + `Api.Dashboards(token)` (it reads the generated `RepositoryDashboard`), `DashboardSeeder` + `DashboardWorld`, `DashboardPanels` (reads), `DashboardDrill` (follows every tile's and segment's filter to the case list), `Seed.Health.cs` (`CaseCreatedAtAsync`, `CaseHealthResultAsync`), `ContractSchemas.QueryParametersOfAsync` (Java's `OpenApiContract.queryParameterNames`, `$ref`s followed), `ServedJson.NestedItemNamesIn`.
- Every case-health test seeds its own two companies (D22). `Thresholds_` is red on the binding; every other health test is red on `ICaseHealthRecompute`, its first call. The four event tests are red on the row's `last_error`, which every failure message carries: the dispatcher swallows a handler's exception by design (it is recorded on the row and retried), so
  the `NotImplementedException("B8")` is visible only there.
- Proof, against Java (compose, `TCMS_TEST_TARGET=java`, GitHub pair set): **32/32** (4 s). One fix on the way: the generated `DateFormatConverter` reads `2026-11-18` with `DateTimeOffset.Parse`, which is midnight in the machine's own zone, so `UtcDateTime` is the day before east of UTC and the thirty-day axis was off by one on this machine; `DashboardPanels.DayOf` reads the wall-clock date.
- On .NET (`.Repository.&TestCategory!~Awaits`, 1,016 tests = 870 + 146, classified from the TRX): **989 red, every one the recorded reason** (114 health tests on `NotImplementedException("B8")`; 29 dashboard tests on a `501` `not-implemented` body, 2 on `NotImplemented` status) and **27 green** (26 + the dashboard's anonymous `401`). Earlier counts unchanged.
- 025's filter (`Tenancy|Schema|Ops`): `--list-tests` still shows 175 names.
- Ledger: `CaseHealthRecomputeTest` and its 13 nested types and `DashboardEndpointTest` and its 8 `ported` (24 rows; the three test-local records map to harness records); `CaseHealthRecomputeService` and the other main-code rows stay `pending` for B8. `check.py --module repository` ok.
- Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx --verify-no-changes` clean; the Java filter 32/32; `.Repository.` as above; `docker compose down -v` (this session created `.env`, deleted).
- **For B8:** replace `Health/Pending/*` and their registrations (delete the files; `AddOutboxHandler<ResultsChanged, HealthRecomputeOnResultsChanged>` and the `DocLinksChanged` twin, only when `Tcms:CaseHealth:Enabled`); keep the seven interfaces' shapes or change them and nothing else the tests call; bind the body of `CaseHealthBinding.Thresholds` to `CaseHealthOptions`
  (the one edit B8 makes under `tests/`, the 025 D32 pattern); D22 is the contract on transactions.

### B2 — Suites

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's tests pass on .NET. The six suite operations of §3 are ported, and their stubs are gone.
`SuiteEndpoints`, `SuiteWriteService`, `SuiteEdit`, `SuiteService`, `SuiteMembership` (its four native queries
kept as SQL, D5), `SuiteMembershipWriter`, `SuiteVersions`, `SuiteStatusService`, `SuiteConditions` and the
behaviour of `Suite`, `SuiteVersion`, `SuiteCase`, `SuiteTagRule`, `SuiteCondition` are in `Tcms.Repository`, with
unit tests over their branches. The B2 span is emitted.
**Depends on:** Q7 (every `Q` test exists; same solution).
**Budget:** ~135k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §4 §5 D5 3k, the Java
(~1,700 lines; `SuiteWriteService` 220, `SuiteEdit` 152, `SuiteMembership` 140 the densest) 24k, Q1's tests 6k,
~18 files written 36k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Repository.SuiteEndpoint|FullyQualifiedName~.Repository.SuiteWriteEndpoint|(FullyQualifiedName~.Repository.SuiteCompositionVersion&FullyQualifiedName~Creation_Should_RecordVersionOneOfNothing))&TestCategory!~Awaits"`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Project.Review&TestCategory!~Awaits&FullyQualifiedName!~MoveInBulk"` (the bulk test is B6's, D10),
the coverage floor over the files B2 touched, from the repo root `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- Membership is filed ∪ added ∪ tagged; `SuiteMembership`'s SQL (`SuiteMembership.java:83`, `:140`, `:204`,
  `:251`) is kept verbatim, `company_id` spelled beside RLS (D5).
- A suite write takes a new `SuiteVersion` exactly when the Java does; its JSON snapshot keeps the Java member names.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** cases (B3–B8); suite conditions' library (B6 ports `ConditionService`; B2 ports only
  `SuiteConditions`, the suite side).

**As built (2026-12-17):**
- `src/Tcms.Repository/Suites/` (namespace `Tcms.Repository.Suites`): `SuiteEndpoints` (`MapSuiteEndpoints()`, called in `TcmsApp` after `MapAssistantEndpoints`; the six
  operations are off the stub table), `SuiteWriteService` (create, rename, delete), `SuiteStatusService`, `SuiteService` (the one `Suite` view assembler, a
  read and the write read-back), `SuiteEdit` (validation), `SuiteMembership` (the four native queries kept as SQL, `company_id` beside RLS, each with its Java
  `file:line`), `SuiteMembershipWriter` + `SetDiff<T>`, `SuiteConditions` + `SuiteConditionPlan` (the pure reconcile) + `SuiteConditionQueries`, `SuiteVersions` +
  `SuiteComposition` (snapshot `{"caseIds":[…]}`, SHA-256 hex over those bytes, the Java's), `ConditionLibrary` (the two library reads a suite needs; B6 extends it),
  `ProjectScope` (the project gate over `IProjectAccess`, since `ProjectGate` is internal to `Tcms.Project`), `SuiteWrite` (one sealed outcome family for both services),
  `SuiteBody`/`ConditionRefBody`/`SuiteStatusBody` (nullable-member bodies, so absent is told from empty and an unknown status is a field error, not a bind failure).
  Also `LifecycleLadder`, `FieldErrors`, `RepositoryTelemetry` (span `repository.suite.write`, `operation` = `create|rename|delete|status`, plus company, project, user and
  `outcome`; no metric) at the module root, and `Persistence/{Suite,SuiteVersion,SuiteCase,SuiteTagRule,SuiteCondition}.Behaviour.cs`. Services are scoped in `AddTcmsRepository()`.
- `SuiteVersions` carries the case-write half too (`HoldersBeforeAsync`, `ReconcileAfterCaseWriteAsync`), unused until B4–B6: **a case write must read the holders before it
  mutates and call `ReconcileAfterCaseWriteAsync` after**, in its own transaction (the Java calls it from create, update, delete and bulk; its header also names clone, which never calls it). B4's and B6's prompts say so.
- Tests: `Tcms.Repository.UnitTests` 39 → 158 (`Suites/`: `LifecycleLadderTests` all sixteen pairs, `SuiteEditTests`, `SetDiffTests`, `SuiteConditionPlanTests`, `SuiteCompositionTests`
  with the Java's digests as literals, `SuiteEndpointsTests`, `SuiteStatusServiceTests`, `SuiteBehaviourTests`, `SuiteConditionQueriesTests` = the Java's
  `theExclusionLivesInThePredicate`; `RepositoryServices` now registers `AddTcmsProject()` over substituted ports, as `Tcms.Project.UnitTests` does).
- Gate: build 0 warnings; `dotnet format --verify-no-changes` clean; `Tcms.Repository.UnitTests` 158/158; `Tcms.ArchitectureTests` 37/37; the suite filter **126/126** on the first
  run; `.Project.Review&TestCategory!~Awaits&!~MoveInBulk` 30/30; `check.py` ok (46 ledger rows moved: `repository` 289 pending, 201 ported, 15 generated, 19 scaffolded, 23 dropped).
  Branch coverage over the files B2 touched, unit + the filtered integration run merged: **87.5% (253 of 289)**, lines 92.7%; the gaps are `SuiteVersions`' case-write half (74%) and the
  `SuiteMembership` branches `suitesByCase` takes with an empty list (73%), both reached by B4–B6's tests.
- Red as D14 says: `SuiteCompositionVersionTests` outside the one B2 runs is 15 red of 16, every one `Expected: Created / But was: NotImplemented` from its case arrangement (B4, B6); nothing
  else red. Nothing built here is unverified except the concurrent-create idempotency race (`suite_created_idempotency_key_idx` violation answers the winner's suite): no test races two creates.
- Divergences: D23.

### B3 — Case list, cross-project search, detail, versions, tags and step suggestions

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's tests and Q4's `CaseVersionEndpointTests` and `StepSuggestionEndpointTests` pass on .NET
(except any whose Arrange reaches a later task's operation, named in `As built`). The six B3 operations of §3 are
ported, and their stubs are gone. `CaseService`, `CaseSearch` (D3), `CaseSpecifications`, `CaseSort`,
`CaseSummaries`, `CrossProjectSearchService`, `CaseDetailService`, `CaseVersions`, `CaseVersionService`,
`CaseClassifications`, `CaseSteps`, `CaseTags`, `CaseOwners`, `TagService`, `StepSuggestionService`, `HealthSignal`
and `CaseHealth`'s behaviour are ported. `Tcms.Repository.UnitTests` ports `CaseOwnersNullKeyTest` and
`CaseHealthAttributesTest`. The B3 span is emitted.
**Depends on:** B2 (same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 D3 D7 4k, the Java (~1,860 lines; `CaseSpecifications`
141, `CaseSummaries` 122, `CaseDetailService` 95, `TestCaseDetailView` 94) 26k, Q2's and two Q4 tests 8k, ~22 files
written 38k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~.Repository.SuiteEndpoint|FullyQualifiedName~.Repository.SuiteWriteEndpoint|(FullyQualifiedName~.Repository.SuiteCompositionVersion&FullyQualifiedName~Creation_Should_RecordVersionOneOfNothing)|FullyQualifiedName~.Repository.CaseListEndpoint|FullyQualifiedName~.Repository.CaseSearch|FullyQualifiedName~.Repository.CaseDetailEndpoint|FullyQualifiedName~.Repository.TagEndpoint|FullyQualifiedName~.Repository.CaseVersionEndpoint|FullyQualifiedName~.Repository.StepSuggestionEndpoint)&TestCategory!~Awaits"`,
the coverage floor over the files B3 touched, `check.py`. Do not run the unfiltered suite.

- `CaseEndpoints` is a `static partial class` (D7): B3 writes `CaseEndpoints.cs` (`MapCaseEndpoints`, calling each
  part) and `CaseEndpoints.Read.cs`; later parts are added by B4–B7.
- One composed `IQueryable<TestCase>` serves page, total and facets (D3). `LIKE` with `ESCAPE '\'` so `%` and `_`
  are literal; a value parsing as `<KEY>-n` short-circuits to the key (`CaseSpecifications.java:240-250`).
- Key order is `key_seq`, never the text key (`TestCase.java:103-111`).
- Cross-project search intersects the request with the projects the caller can read (026's `IProjectAccess`);
  an ungranted project id matches nothing.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- Q2's As built names the harness (`CaseQuery`, `CaseSearchClient`, `TagClient`, the seeders) and one risk: the list test
  `Page_Should_AgreeWithThePickersCaseCount…` reads `GET /projects` (026 B7), whose `caseCount` must match.
- **Not in B3:** writes (B4); the health recompute and dashboard (B8).

**As built (2026-12-17):**
- `src/Tcms.Repository/Cases/` (namespace `Tcms.Repository.Cases`), scoped in `AddTcmsRepository()`, and in `TcmsApp` after `MapSuiteEndpoints`: `MapCaseEndpoints`,
  `MapCrossProjectSearchEndpoints`, `MapTagEndpoints`, `MapStepSuggestionEndpoints`. The six operations are off the stub table. `CaseEndpoints` is a `static partial class`
  (`CaseEndpoints.cs` = `MapCaseEndpoints` calling `MapReads`; `CaseEndpoints.Read.cs`: list, detail, versions), as D7 says; B4's part adds `MapWrites` and one call.
- Types: `CaseQuery` (`KeySeqOf` the one `TC-n` parse), `CaseScope`, `CaseSpecifications.Matching(db, request, scope)` (the one composed `IQueryable<TestCase>`; every subquery is a captured
  `IQueryable` the predicate tests membership in), `CaseSort.OrderedBy` (CASE ranks built from the contract enum's declared order; every order ends in `key_seq`, `id`), `CaseSearch`
  (`PageAsync`, `TotalAsync`, `TallyAsync(FacetColumn)`, `TallyHealthAsync` over `HealthTotals`), `CaseSummaries`, `CaseRenderer` (the detail: summary + steps, conditions, flake, attachments,
  doc links), `CaseConditions.ForCaseAsync` (read half), `CaseClassifications.LiveValueIdsOfAsync`, `CaseOwners` (+ `PeopleIndex`, which answers a `null` key), `CaseService`
  (`SubtreeOf`, `Facets`), `CaseDetailService` (+ `LiveInProjectAsync`, which B4+ reuse), `CaseVersionService`, `TagService`, `StepSuggestionService` (`NeedleOf`),
  `CrossProjectSearchQuery`/`Service`, `HealthSignals` (the Java order; each signal's column an expression), `LiveSuites`, `Wire.Instant`, `DimensionKeys`, the inline page types
  `CasePage` and `CaseSearchPage`, and the two `[AsParameters]` binders. `Persistence/CaseHealth.Behaviour.cs` holds `Signals()`, `LastResult()` and the pure `ResultOf`.
- Beside them: `Tcms.Project.IProjectClassification` (public; implemented by an internal `ProjectClassification` over `ProjectConfigurationService.ClassificationOfAsync`, now `internal`)
  because the Java read the vocabulary through a service that is internal here; `ProjectScope.VisibleProjectsAsync`; `ProblemResults.BadRequest(title, detail)` (unit-tested in `Tcms.Http.UnitTests`).
- Span `repository.case.search` (`scope` = `project` | `company`, company/project/user ids, `projects`, `total`; no text, tag or title); no metric.
- Tests: `Tcms.Repository.UnitTests` 158 → 252 (`Cases/`: `CaseQueryTests`, `CaseScopeTests`, `CaseServiceTests`, `CaseSqlTests` = the SQL of the composed query, `CaseOwnersTests` =
  `CaseOwnersNullKeyTest`, `HealthSignalsTests` = `CaseHealthAttributesTest`, `CaseHealthBehaviourTests`, `CaseSuggestionAndSearchQueryTests`); `Tcms.Project.UnitTests` +1, `Tcms.Http.UnitTests` +1.
- Gate: build 0 warnings; `dotnet format --verify-no-changes` clean; `Tcms.Repository.UnitTests` 252/252; the gate filter **332/332** on the first run (126 suite + 206 of Q2 and Q4's two classes;
  Q2's 166 non-anonymous all green, and `Page_Should_AgreeWithThePickersCaseCount…` held against 026 B7's `caseCount`); `Tcms.ArchitectureTests` 37/37, `Tcms.Server.UnitTests` 56/56, `Tcms.Project.UnitTests` 171/171;
  `check.py` ok (`repository` 241 pending, 228 ported, 32 generated, 19 scaffolded, 27 dropped). Branch coverage over the files B3 touched, unit + the filtered integration run merged: **87.9% (269 of 306)**,
  lines 96.3%; below 80% are `CaseConditions` (72%: the inherited and declined arms wait for B6's conditions tests) and `CrossProjectSearchService` (67%: `span?.` with no listener).
- Built but unverified durably: **a `case_health` row's rendering and tally.** No Q2 test seeds flags (`Facets_Should_ServeTheHealthGroupWithNoValues…` asserts none exist), so `Signals()`, `LastResult()`
  and `TallyHealthAsync`'s non-empty arm were first run by a throwaway integration test (deleted): two rows (one with three flags and a FAILED result in Chrome, one with one flag) gave the facet
  `OUTDATED_SPEC_CHANGED=1;STALE_APPROVAL=1;UNLINKED=2`, the signals `ERROR, WARNING, INFO` in that order, the last result with its release and configuration, `?healthSignal=STALE_APPROVAL` → TC-1 and
  two signals ORed → TC-1, TC-2. Q7's tests are the durable proof, at B8.
- Divergences: D24.

### B4 — Case create, update, delete and the status ladder

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's tests, Q4's `CaseDeleteEndpointTests` and Q5's `CaseBulkEndpointTests.Single_` group (the `PUT …/status` tests, D18) pass on .NET. The four B4 operations of §3 are
ported, and their stubs are gone. `CaseCreateService`, `CaseUpdateService`, `CaseEdit`, `CaseDeleteService`,
`CaseStatusService` and the behaviour of `TestCase`, `TestStep` and `TestCaseVersion` are ported (`LifecycleLadder` and its
unit test are B2's, D23; B4 calls them); `Idempotency-Key` replays and `If-Match` answer as the Java does. `Tcms.Repository.UnitTests`
ports `CaseEditTest`. B3 left B4 the write halves it did not port (D24): `CaseVersions` (`initial`/`decide`/`write`), `CaseSteps.reconcile`, `CaseTags.reconcile` and
`CaseClassifications.reconcile`, next to the read half in `Tcms.Repository.Cases`. The B4 signals are emitted. Every case write reconciles the suites that held the case: read
`SuiteVersions.HoldersBeforeAsync` before mutating, call `ReconcileAfterCaseWriteAsync` after (B2's As built).
**Depends on:** B3 (same solution; `CaseEndpoints` partial).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k, plan §4 §5 D7 3k, the Java (~2,010 lines; `CaseEdit` 493,
`TestCase` 232, `CaseUpdateService` 215, `CaseCreateService` 168) 28k, Q3's and Q4's delete tests 8k, ~18 files
written 40k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~.Repository.SuiteEndpoint|FullyQualifiedName~.Repository.SuiteWriteEndpoint|(FullyQualifiedName~.Repository.SuiteCompositionVersion&FullyQualifiedName!~Bulk_)|FullyQualifiedName~.Repository.CaseListEndpoint|FullyQualifiedName~.Repository.CaseSearch|FullyQualifiedName~.Repository.CaseDetailEndpoint|FullyQualifiedName~.Repository.TagEndpoint|FullyQualifiedName~.Repository.CaseVersionEndpoint|FullyQualifiedName~.Repository.StepSuggestionEndpoint|FullyQualifiedName~.Repository.CaseCreateEndpoint|FullyQualifiedName~.Repository.CaseUpdateEndpoint|FullyQualifiedName~.Repository.CaseDeleteEndpoint|(FullyQualifiedName~.Repository.CaseBulkEndpoint&FullyQualifiedName~.Single_&FullyQualifiedName!~WhereTheBulkPathSkips))&TestCategory!~Awaits"`,
the coverage floor over the files B4 touched, `check.py`. Do not run the unfiltered suite.

- Keys come from `IDisplayKeys` (025 B5) and are never reused; `key_seq` is the order.
- A stale `If-Match` is detected before the write and again by the concurrency token (`CaseUpdateService.java:59-61`):
  both answer the Java's status.
- Delete is soft (`deleted_at`) and audited as the Java does (`AuditEvent` through `Tcms.Tenancy`).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** drafts, quarantine, clone (B5); conditions on a case (B6); Gherkin (B7).

**As built (2026-12-17):**
- `src/Tcms.Repository/Cases/`: `CaseEndpoints.Write.cs` (`MapWrites`, called from `MapCaseEndpoints`: POST create, PATCH update, DELETE, PUT status; the four stubs are gone) and the services
  `CaseCreateService`, `CaseUpdateService`, `CaseDeleteService`, `CaseStatusService`, all scoped in `AddTcmsRepository()`. One sealed outcome family `CaseWrite` (`NotFound`, `Forbidden`, `NotTheAuthor`,
  `Invalid`, `Stale`, `Refused`, `Created`, `Replayed`, `Updated`, `Deleted`) is shared by the four and mapped once by `CaseEndpoints.Refusal`. Beside them: `CaseEdit` (+ `CaseEditContext`, the parameter
  object that replaces the Java's twelve-argument `validate`), `CaseRequest` (one request for create and update; `CaseRequest.Overlay` is B1's leave-alone merge over a `PatchBody`), `StepRequest`, `CaseStatusBody`,
  `CaseVersions` (`Initial`/`DecideAsync`/`Write`/`Hash`), `CaseSteps`, `CaseTags`, `CaseContentWriter` (steps → classifications → conditions → opt-outs → tags, in the order the V2 trigger needs), `CaseRows`,
  `CaseWriteTrace`, `ClassificationVocabulary`, `JavaUuidOrder`. `CaseClassifications` and `CaseConditions` gained their write halves (D25); `CaseRenderer.RenderAsync` gained an overload that takes the vocabulary
  the write already read; `ProjectScope.HoldsOnAuthoredAsync` answers the OWN-qualified delete. Entity behaviour is in `Persistence/*.Behaviour.cs` (`TestCase.Create`/`ApplyEdit`/`MoveToStatus`/`ReturnToDraftWithEdit`/
  `AdvanceVersion`/`SoftDelete`, `TestStep`, `TestCaseVersion`, `CaseTag`, `CaseClassification`, `CaseCondition`, `CaseConditionOptout`).
- Every write reads `SuiteVersions.HoldersBeforeAsync` before it mutates and calls `ReconcileAfterCaseWriteAsync` inside its own transaction; the counter is incremented after commit, so a rolled-back write is not counted.
  The gate is `ProjectScope` (reachable first → bodiless 404; then the action-named 403), not `RequirePermission` (D23). A single-case status takes no `If-Match`; `CaseStatusService.Keys` (`case:edit`, `case:approve`)
  is public to the module for B6's bulk path.
- Signals: span `repository.case.write` (`operation` = `create`|`update`|`delete`|`status`, company/project/user ids, outcome; no title, key or body), metric `tcms.repository.cases.written` (`{case}`, `operation`;
  a status call that changes nothing is not counted). Audit rows as the Java: `test_case` for create and update (`{key,versionNo}` / `{versionNo,newVersion}`) plus `case.re_review_required`, `case` for delete and status.
- Tests: `Tcms.Repository.UnitTests` 252 → 365 (`Cases/CaseEditLensTests` = `CaseEditTest`, `CaseEditFieldTests`, `CaseEditSetTests`, `CaseRequestOverlayTests`, `CaseVersionsTests`, `CaseRowTests`,
  `CaseStatusServiceTests`, `CaseWriteEndpointsTests`, `JavaUuidOrderTests`; fixtures in `CaseEditFixtures`). Ledger: B4's 56 Java rows are `ported`/`dropped`.
- Gate: build 0 warnings; `dotnet format --verify-no-changes` clean; `Tcms.Repository.UnitTests` 365/365; the gate filter **536/536** (the new classes alone 191/191 on the first run: Q3, Q4's delete and the 12 `Single_`
  tests; `SuiteCompositionVersionTests` Advancing_/Unchanged_ green); `Tcms.ArchitectureTests` 37/37, `Tcms.Server.UnitTests` 56/56; `check.py` ok. Branch coverage over the files B4 touched, unit + the filtered
  integration run + Q6's `ConditionWriteEndpointTests` (whose 28 attach/decline tests pass on .NET already; its 21 library-CRUD tests are B6's): **89.2% (400 of 448)**, lines 97.6%. Without Q6's run `CaseConditions` is 58%
  and the whole is 79.8%: the condition write half is exercised only by tests that sit in B6's gate. `CaseWriteTrace` is 60% (the `Activity?` arms with no listener).
- Divergences: D25.

### B5 — Drafts, quarantine, clone, attachments and AI proposals

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q4's quarantine, clone and draft tests and Q6's `CaseAttachmentEndpointTests` and
`AiProposalEndpointTests` (except `Awaits-029`) pass on .NET. The thirteen B5 operations of §3 are ported, and
their stubs are gone. The attachment upload applies `.WithUploadLimits(options)`. `StorageRootProbe` resolves the
three stores at host start (D8). Accepting a proposal records `repository.proposal_accepted` with the Java
`ProposalAcceptedEvent` member names. The B5 signals are emitted.
**Depends on:** B4 (same solution; `CaseEndpoints` partial; a proposal's accept creates a case through B4's
`CaseCreateService`).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k, plan §4 D8 3k + 025 D37 2k, the Java (~1,640 lines:
`AiProposalService` 302, `AiProposalDecisionService` 218, `CaseCloneService` 177, `AiProposal` 151,
`CaseDraftService` 135, `AiProposalController` 135, `CaseAttachmentService` 129, `CaseAttachmentController` 100,
`CaseQuarantineService` 94) 24k, `Tcms.Storage`'s stores and `UploadLimits.cs` 4k, the tests 8k, ~20 files written
38k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.Storage.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~.Repository.SuiteEndpoint|FullyQualifiedName~.Repository.SuiteWriteEndpoint|(FullyQualifiedName~.Repository.SuiteCompositionVersion&FullyQualifiedName!~Bulk_)|FullyQualifiedName~.Repository.CaseListEndpoint|FullyQualifiedName~.Repository.CaseSearch|FullyQualifiedName~.Repository.CaseDetailEndpoint|FullyQualifiedName~.Repository.TagEndpoint|FullyQualifiedName~.Repository.CaseVersionEndpoint|FullyQualifiedName~.Repository.StepSuggestionEndpoint|FullyQualifiedName~.Repository.CaseCreateEndpoint|FullyQualifiedName~.Repository.CaseUpdateEndpoint|FullyQualifiedName~.Repository.CaseDeleteEndpoint|FullyQualifiedName~.Repository.CaseQuarantineEndpoint|FullyQualifiedName~.Repository.CaseCloneEndpoint|FullyQualifiedName~.Repository.CaseDraftEndpoint|FullyQualifiedName~.Repository.CaseAttachmentEndpoint|FullyQualifiedName~.Repository.AiProposalEndpoint)&TestCategory!~Awaits"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
(green with the probe at start), the coverage floor over the files B5 touched, `check.py`. Do not run the
unfiltered suite.

- D8: `StorageRootProbe : IHostedService` in `Tcms.Storage`, registered by `AddTcmsStorage()`; a unit test in
  `Tcms.Storage.UnitTests` proves an unwritable root fails `StartAsync`. Record the reversal of 025 D37's lazy probe
  in this task's `As built` (D8 is its decision).
- Attachments go through `IAttachmentStore` and the scaffolded `Attachment` with `AttachmentOwner` for a case
  (`AttachmentQueries.OwnedBy`); the content download streams with the stored content type.
- A credential (API token) cannot accept a proposal; an agent principal can file one. The refusal's body is the
  Java's.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B5:** linking an accepted proposal to doc blocks (029's `LinkAcceptedProposal`); conditions (B6).

**As built (2026-12-17):**
- `src/Tcms.Repository/Cases/CaseEndpoints.Lifecycle.cs` (`MapLifecycle`, called from `MapCaseEndpoints`): `PUT …/quarantine`, `POST …/clone`, `GET|PUT|DELETE …/draft`; `DraftResult` is the one draft mapper. `src/Tcms.Repository/Lifecycle/`: `CaseQuarantineService` (`QuarantineWrite`),
  `CaseDraftService` (`DraftWrite`, `CaseDraftBody`, `CaseDraftView`; 256 KiB UTF-8 cap; one buffer per case and user; `Stale` computed from the case row), `CaseCloneService` (builds a `CaseRequest` from `CaseEdit.AsRequest`, AUTOMATED → TO_BE_AUTOMATED and no automation key, step ids dropped,
  conditions and declines carried only into the same suite, then `CaseCreateService.CreateAsync`; D26). `Cases/FlakeViews` is the one `case_flake` rendering, shared with `CaseRenderer`; `CaseConditions.DeclinedAtSuiteAsync` is the clone's one new read.
- `src/Tcms.Repository/Attachments/`: `CaseAttachmentService` (`AttachmentWrite`, `AttachmentDownload`; row and audit, then `IAttachmentStore.PutAsync`, then commit), `CaseAttachmentEndpoints` (POST applies `.WithUploadLimits(options)` and reads the form by hand: 413 "File too large", 400 on `file`; GET content streams with the
  stored type, `Content-Length` and an inline `Content-Disposition`; DELETE → 204), `AttachmentViews` (shared with `CaseRenderer`). `MapCaseAttachmentEndpoints` takes the bound `StorageOptions`, so `TcmsApp` calls it with the options value.
- `src/Tcms.Repository/Proposals/`: `AiProposalService` (file, list, get; the idempotency lookup runs before validation, a replay is 200 with no `Location`; `verdict_source` is derived NONE/EXTERNAL and never bound), `AiProposalDecisionService` (a credential is refused before anything is read: "…is a person's decision, so it cannot be
  done with an API token."; accept → `CaseCreateService` with key `ai-proposal:<id>`, then the decision, audit `ai_proposal.accepted` and, only when claims exist, outbox `repository.proposal_accepted`; reject keeps the first note), `ProposalFiling` (pure validation), `ProposalClaims` (raw SQL over `doc_block`/`doc_page` for
  `PagesOfBlocksAsync` plus a pure `Judge`), `ProposalAcceptedEvent` (`ProposalId`, `ProjectId`, `CaseId`, `AcceptedBy`, `Verifies`), `ProposalWrite`, `AiProposalBodies`, `AiProposalEndpoints`. Entity behaviour: `CaseFlake`, `TestCaseDraft`, `AiProposal` partials.
- `src/Tcms.Storage/StorageRootProbe.cs` + `AddHostedService` in `AddTcmsStorage()`; `Tcms.Http.ProblemResults.PayloadTooLarge`. The 025 D37 lazy probe is **reversed**: a root is probed at host start, so an unwritable `Storage:*:Root` now stops the host (D26 (5)).
- Signals: spans `repository.attachment.upload` and `repository.proposal.decide` (ids and `verdict`/outcome tags only, no title, file name or body); histogram `tcms.repository.attachment.size` (By, no ids); counter `tcms.repository.proposals.decided` (`verdict` = accepted|rejected). Audit rows as the Java:
  `case.quarantined`/`case.quarantine_released`, `case.cloned`, `case.attachment.add`/`.remove`, `ai_proposal.filed`/`.accepted`/`.rejected`.
- Tests: `Tcms.Repository.UnitTests` 365 → 418 (`Persistence/CaseFlakeBehaviourTests`, `TestCaseDraftBehaviourTests`, `AiProposalBehaviourTests`; `Proposals/ProposalFilingTests`, `ProposalClaimsTests`, `ProposalPayloadTests`, `ProposalAcceptedEventTests`, `AiProposalServiceTests`, `ProposalWriteTests`; `Lifecycle/DraftResultTests`;
  `Attachments/AttachmentRefusalTests`, `AttachmentViewsTests`; a registration test; `RepositoryServices` registers a substitute `IAttachmentStore`). `Tcms.Storage.UnitTests` 94 → 99 (`StorageRootProbeTests`: an unwritable root fails `StartAsync`), `Tcms.Http.UnitTests` + `PayloadTooLarge`. Ledger: B5's 66 Java rows are `ported`/`dropped`/`generated`.
- Gate: build 0 warnings; `dotnet format --verify-no-changes` clean; `Tcms.Repository.UnitTests` 418/418, `Tcms.Storage.UnitTests` 99/99, `Tcms.Http.UnitTests` 104/104; the five B5 classes 140/140 on the first run and the whole gate filter green; Tenancy|Schema|Ops 173/173 with the probe at start; `Tcms.ArchitectureTests` 37/37,
  `Tcms.Server.UnitTests` 56/56; `check.py` ok. Branch coverage over the files B5 touched, unit + the gate filter + Q6's `ConditionWriteEndpointTests` (for `CaseConditions`; its 21 library-CRUD tests are B6's and red on `501`): **82.8% (414 of 500)**. Weakest: `AiProposalDecisionService` 63% and `CaseAttachmentService` 72%
  (the claim-resolution and the store-failure arms); the eight `Awaits-029` `Verifies_` tests, run once as a probe, are red on `501` for `POST /doc-pages`, which is 029's, so `ProposalClaims`' SQL runs in no gate.
- Divergences: D26.

### B6 — Conditions and bulk edits

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q6's `ConditionWriteEndpointTests` and `ConditionLibraryEndpointTests` and Q5's
`CaseBulkEndpointTests` pass on .NET. The four B6 operations of §3 are ported, and their stubs are gone.
`ConditionService`, `ConditionEdit`, `CaseBulkService`, `BulkOperations`, `BulkCommand`,
`BulkVerdict` and the behaviour of `Condition` are ported (B4 ported `CaseConditions`' write half and the `CaseCondition`/`CaseConditionOptout` behaviour, D25), with unit tests
over every `BulkCommand` and `BulkVerdict` branch. The B6 signals are emitted.
**Depends on:** B5 (same solution; `CaseEndpoints` partial).
**Budget:** ~135k — floor 25k, `be-dotnet` skills 8k, plan §4 §5 3k, the Java (~1,740 lines: `CaseBulkService`
542, `CaseConditions` 302, `ConditionService` 179, `BulkOperations` 162, `ConditionRepository` 67) 25k, the tests
8k, ~18 files written 36k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Repository.&FullyQualifiedName!~.Repository.CaseGherkinEndpoint&FullyQualifiedName!~.Repository.FeatureImport&FullyQualifiedName!~.Repository.CaseHealthRecompute&FullyQualifiedName!~.Repository.DashboardEndpoint&TestCategory!~Awaits"`
(every class of B2–B6 green), the coverage floor over the files B6 touched, `check.py`. Do not run the unfiltered
suite.

- `BulkCommand` and `BulkVerdict` are sealed hierarchies in Java: port them as abstract records with sealed
  subtypes and exhaustive `switch` expressions, so a new variant is a compile error.
- A bulk request is previewed and applied over the live cases in the project (`findLiveInProjectByIds`); each
  absent id becomes a skipped verdict with the Java's reason, never an error.
- The conditions library search is `LOWER(title) LIKE` (`ConditionRepository.java:47-85`), not the `search_vector` (D3).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B6:** Gherkin (B7); condition drift in case health (B8).

**As built (2026-12-17):**
- `src/Tcms.Repository/Conditions/` (namespace `Tcms.Repository.Conditions`): `ConditionEndpoints` (`MapConditionEndpoints()` in `TcmsApp`; `GET|POST …/conditions`, `PUT …/conditions/{conditionId}`), `ConditionService` (`FindLibraryAsync`, `CreateAsync`, `UpdateAsync`; gate `ProjectScope`, `library:manage`, so the 403 names no key), `ConditionEdit` (pure; `Validate(ConditionBody)`), `ConditionBody`
  (every member nullable; `type` is the caller's spelling, so an unknown one is a `type` field error, D27 (3)), `ConditionQuery` (`Needle`, `Types`), `ConditionWrite` (one sealed family; the Java `Conflict` is `Stale`). `Suites/ConditionLibrary` was **extended, not copied**: `FindLibraryAsync` (`LOWER(title) LIKE … ESCAPE '\'`, D3), `FindLiveInProjectAsync`, `UsageOfAsync` (two distinct-count queries
  for the page), beside B2's `LiveIdsInProjectAsync` and `LiveByIdsAsync`. `Persistence/Condition.Behaviour.cs`: `Create`, `CreateImported`, `ApplyEdit` (bumps `LockVersion`). `ConditionService.createImported`/`retitleImported` and the `findLiveImportedInProject` query are **not** ported: they belong to `FeatureImportService` (B7), whose prompt now says so.
- `src/Tcms.Repository/Bulk/` (namespace `Tcms.Repository.Bulk`): `BulkCommand` (abstract record, private constructor, seven sealed subtypes; `ChangesAuthoredContent`, `Permission`, `AuditAction` and `AuditDetail` are abstract members), `BulkVerdict` (`Changed`/`Unchanged`/`Skipped(Reason)`; `Name` is the metric's `verdict`), `BulkOperations` (pure `Parse`, `Refusal`, the 500 cap, `CaseKeys` = `CaseStatusService.Keys`),
  `BulkOperationBody`/`BulkPayloadBody` (nullable members; `dryRun` absent = preview), `BulkContext` + `BulkVerdicts` (the per-row rules, pure, so a preview and a commit cannot disagree), `CaseBulkService`, `BulkOutcome` (adds `Stale` for a write race), and `Cases/CaseEndpoints.Bulk.cs` (`MapBulk`, called from `MapCaseEndpoints`). The result is the contract's `BulkResult`. `TestCase.Behaviour.cs` gained `ApplyAutomationStatus`, `AssignOwner`, `MoveToSuite` (each bumps `LockVersion`, as the Java `@Version` did).
  The commit is one transaction: per-case mutation (and, for a move or an automation change, `CaseEdit.Of` → `CaseVersions.DecideAsync` → save → render → `Write`), then `SuiteVersions.ReconcileAfterCaseWriteAsync` over the holders read BEFORE any mutation, then one audit row (the id the response returns), then commit. A preview opens no transaction and reads no pre-image.
  `SET_OWNER`'s membership test is `IProjectMemberDirectory.MembersOfAsync(projectId)`, which `Tcms.Identity` implements: the Java `isAssignableTo` and the member list are one question.
- Signals: span `repository.bulk.apply` (tags: company, project and user ids, `action`, `dry_run`, `outcome`; no title, key, tag, reason or id list); counter `tcms.repository.bulk.items` (`{case}`; `action` = the `BulkOperationAction` name of the **command**, so `SUBMIT_FOR_REVIEW` counts as `SET_STATUS`; `verdict` = `Changed`|`Unchanged`|`Skipped`), counted only for a committed run (D27 (2)). The condition writes have no span of their own: §4 names none. Audit verbs as the Java: `condition.created`/`condition.updated` (detail `{"title":…}`), and `case.bulk.status_changed`, `.approved`, `.automation_status_changed`,
  `.owner_changed`, `.moved`, `.tagged`, `.condition_attached`, `.condition_detached`.
- Tests: `Tcms.Repository.UnitTests` 418 → 528 (`Bulk/BulkOperationsTests`, `BulkCommandTests` (a reflection test fails on a variant with no row), `BulkVerdictsTests`; `Conditions/ConditionEditTests`, `ConditionQueryTests`, `ConditionEndpointsTests`; `Persistence/ConditionBehaviourTests`, `TestCaseBulkBehaviourTests`; `RepositoryServices` registers a substitute `IProjectMemberDirectory`). Ledger: B6's 48 Java rows are `ported`/`generated`/`dropped`.
- Gate: build 0 warnings; `dotnet format --verify-no-changes` clean; `Tcms.Repository.UnitTests` 528/528; `ConditionWriteEndpointTests` + `ConditionLibraryEndpointTests` 82/82 and `CaseBulkEndpointTests` 61/61 on their first run; the gate filter (every class of B2–B6, no `Awaits`) **809/809**; `Tcms.Server.UnitTests` 56/56, `Tcms.ArchitectureTests` 37/37; `check.py` ok (repository: 73 pending, from 121). Branch coverage over the files B6 touched
  (`Bulk/*`, `Conditions/*`, `Condition.Behaviour.cs`, `TestCase.Behaviour.cs`, `ConditionLibrary.cs`, `CaseEndpoints.Bulk.cs`), unit + the gate filter merged: **88.4% (377 of 426)**, lines 96.1%. Weakest: `CaseBulkService` 94.2% lines (the write-race and the `default` throws), `CaseEndpoints.Bulk.cs` 61.9% by lines (the 400 `body` arm for a body that is not a bulk operation, the `Stale` arm and the unmapped-outcome throw: no Q test sends an unreadable body to this endpoint).
- Not verified: no test drives a bulk request over 500 rows through the database (the cap is a unit test); a `DbUpdateConcurrencyException` mid-commit (`BulkOutcome.Stale`) is untested, as the Java's `onWriteRace` was; the bulk path renders each versioned case on its own (about ten queries per moved case), so a 500-case move is a few thousand statements in one transaction: correct, not measured.
- Divergences: D27.

### B7 — Gherkin: parse, render, a case as a `.feature`, and `.feature` import

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q5's `CaseGherkinEndpointTests` and `FeatureImportTests` pass on .NET. The four B7 operations of §3
are ported, and their stubs are gone. `GherkinScenarios` (over the `Gherkin` package, D2), `CaseRenderer`,
`FeatureImportService`, `GherkinBackfill` and their records are ported. `Tcms.Repository.UnitTests` ports
`GherkinScenariosTest` and unit-tests `GherkinBackfill`'s branches. The B7 signals are emitted.
**Depends on:** B6 (same solution; `CaseEndpoints` partial).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k, plan §4 D2 3k, the `Gherkin` package's API and nuget.org
version read 4k, the Java (~1,880 lines: `FeatureImportService` 752, `GherkinScenarios` 606, `GherkinBackfill` 189,
`CaseRenderer` 141) 26k, the tests 8k, ~16 files written 38k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Repository.&FullyQualifiedName!~.Repository.CaseHealthRecompute&FullyQualifiedName!~.Repository.DashboardEndpoint&TestCategory!~Awaits"`
(every class of B2–B7 green), the coverage floor over the files B7 touched, `check.py`. Do not run the unfiltered
suite.

- Pin `Gherkin` in `Directory.Packages.props` at the latest stable read from nuget.org (D2).
- `parse-gherkin` reads a `text/plain` body (read `HttpRequest.Body`, no model binding); `feature` writes
  `text/plain`. Both are in the contract; check the stub table no longer lists them.
- The four Gherkin refusals carry the code as `type` and the position as `line` (025 D22).
- `GherkinBackfill` is the service behind `migrate-gherkin-source`; the verb is 033's.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B7:** the `migrate-gherkin-source` operator verb and the demo seeders (033).

**As built (2026-12-17):**
- `src/Tcms.Repository/Features/` (namespace `Tcms.Repository.Features`): `GherkinScenarios` (+ `.Render.cs`; pure; `Parse`, `ParseFeature`, `Render(TestCase)`, `RenderInput`, `Render(GherkinParsed, featureName)`; over `Gherkin` 43.1.1, D28 (1)), `GherkinSyntaxException` + `GherkinRefusal` (type `gherkin-syntax|outline|many-scenarios|empty`, title and optional line), `GherkinRecords` (`GherkinStep`, `BackgroundStep`, `GherkinParsed`, `ParsedFeature`, `ParsedScenario`),
  `ImportPlanning` (pure: request bounds, the `bg:` hash, `KeepStepIds`, `CaseRequestOf`, `Totals`), `FeatureImportService` (plan in either mode, apply in one `WriteTransaction`, every write through the case, suite and condition services; the provenance triple through `TestCase.RecordImport`), `FeatureImportBodies` (`FeatureImportBody`, `ImportInput`, `ImportOutcome` with `Raced`), `FeatureImportEndpoints` (`MapFeatureImportEndpoints()`
  in `TcmsApp`, `Respond` maps outcomes), `GherkinBackfill` + `GherkinBackfillPlan` + `GherkinBackfillReport` (service only, D28 (6)). `Cases/CaseEndpoints.Gherkin.cs` (`MapGherkin`: `parse-gherkin` reads `HttpRequest.Body` by hand under a 256 KiB + 1 cap, `text/plain` only; `render-gherkin`; `feature` with `Content-Disposition: inline; filename="<KEY>.feature"`), `CaseDetailService.ParseGherkinAsync`/`RenderGherkinAsync`. The four stubs are gone.
  Also: `WriteTransaction` (D28 (2)), `ConditionService.CreateImportedAsync`/`RetitleImportedAsync`, `ConditionLibrary.FindLiveImportedInProjectAsync`, `TestCase.RecordImport`, and in `Tcms.Http` `ProblemResults.Gherkin`, `PasteTooLarge` and a `BadRequest(title, detail, errors)` overload. `Directory.Packages.props`: `Gherkin` 43.1.1.
- Signals: spans `repository.gherkin.parse` (company, project, user ids, `outcome` = `parsed` or the refusal `type`) and `repository.feature_import.run` (ids, `mode`, `outcome`); counter `tcms.repository.feature_import.files` (`{file}`, `outcome`; D28 (5)). No step text, Gherkin source, path or file name in any attribute or log.
- Tests: `Tcms.Repository.UnitTests` 528 → 641 (`Features/GherkinScenariosTests` over the copied `everything.feature`, `ImportPlanningTests`, `FeatureImportBodiesTests`, `GherkinBackfillTests`, `GherkinEndpointsTests`, `TestCaseImportStampTests`); `Tcms.Http.UnitTests` 104 → 108 (`GherkinProblemResultsTests`). Ledger: 43 rows moved off `pending`: B7's own Java types and their test class, the five shared enums, `DimensionKeys` (B3) and `LifecycleLadderTest` (B2), which those tasks left `pending`.
- Gate: build 0 warnings; `dotnet format --verify-no-changes` clean; `Tcms.Repository.UnitTests` 641/641; `CaseGherkinEndpointTests` + `FeatureImportTests` 61/61 on the first run; the gate filter (every class of B2–B7, no `Awaits`) **870/870**; `Tcms.Http.UnitTests` 108/108, `Tcms.ArchitectureTests` 37/37, `Tcms.Server.UnitTests` 56/56; `check.py` ok (repository: 30 pending, from 73). Branch coverage over the files B7 touched, unit + the gate filter merged: **82.9% (496 of 598)**;
  without `GherkinBackfill.cs` (D28 (6)) 86.1% (494 of 574). Weakest: `GherkinBackfill` 2 of 24, `CaseDetailService` 37 of 52 (B3's arms, not B7's), `WriteTransaction` 6 of 8 (the owned begin and the joined rollback need a connection).
- Not verified: the library's own syntax-error wording against Java's (D28 (1)); `GherkinBackfill` against a database; an import of the 500-scenario cap through the database (a unit test of the bound only); the two raced-key `409`s (no test races two imports; the constraint-name mapping is read, not run).
- Divergences: D28.

### B8 — Case health, its job and handlers, and the dashboard

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q7's tests pass on .NET. `GET /projects/{projectId}/dashboard` is ported, and its stub is gone.
`CaseHealthRecomputeService` and the six fact sources plus `DocumentationFacts` (their 14 native queries kept as
SQL, D5), `CaseHealthJob` on `CompanyJobScope.ForEachCompanyAsync` (D6), the `execution.results_changed` and
`documentation.links_changed` outbox handlers, `CaseHealthOptions`, `DashboardService` and `DashboardTallies` are
ported. `Tcms.Repository.UnitTests` ports `HealthTileOrderTest` and `RaisedSignalTest`, and tests the job on
`FakeTimeProvider`. The B8 signals are emitted. Every `repository` ledger row is non-`pending`.
**Depends on:** B7 (same solution).
**Budget:** ~130k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §3 §4 D5 D6 4k, the Java (~1,260
lines: `DashboardService` 246, `DashboardTallies` 126, `DocumentationFacts` 102, `CaseFlake` 101, `ExecutionFacts`
83, the rest small) 20k, `CompanyJobScope.cs` and `OutboxEvents.cs` 2k, Q7's tests 6k, ~18 files written 32k, runs
8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Repository.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Repository.&TestCategory!~Awaits"` (all green), `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~Outbox"`, the coverage floor over the files B8 touched, from the repo root `uv run
scripts/dotnet-port/check.py --module repository --strict`. Do not run the unfiltered suite.

- Handlers: `services.AddOutboxHandler<ResultsChanged, HealthRecomputeOnResultsChanged>(OutboxEvents.ResultsChanged)`
  and the same for `OutboxEvents.DocLinksChanged`, the payload read into this module's own type (025 D36). Both
  events are coalesced; each handler runs one whole-company recompute.
- `CaseHealthJob`: `PeriodicTimer` on the injected `TimeProvider`, 2 min then every hour; it and both handlers are
  registered only when `Tcms:CaseHealth:Enabled` is true (default). The per-company catch is
  `CompanyJobScope`'s; do not add one.
- The fact SQL comes from `queries.tsv` (`ApprovalFacts.java:108`, `CaseCompleteness.java:162`,
  `ConditionDrift.java:121`, `DocumentationFacts.java:120,222,224`, `ExecutionFacts.java:204,332`,
  `OwnerStanding.java:141`, `SpecLinkage.java:176`), with `company_id = @company` kept.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- Q7's seam (its As built): the seven interfaces in `Health/` are the shapes the tests call, so the real services implement them and `Health/Pending/*` is deleted; `CaseHealthBinding.Thresholds` is bound to `CaseHealthOptions` (the only edit under `tests/`).
  The fact sources write through the scope's `TcmsDbContext` connection and transaction, and `RecomputeAsync` opens its own (D22). The four `CaseHealthRecomputeEventTests` dispatch on a host of their own: the handlers must be registered by the module, not by the test.
- **Not in B8:** the producers of either event (028, 029).

**As built (2026-12-17):**
- `src/Tcms.Repository/Health/` (namespace `Tcms.Repository.Health`): `CaseHealthRecomputeService` (implements `ICaseHealthRecompute`; one `WriteTransaction.BeginAsync`, so a caller's transaction is joined and never nested; span `repository.health.recompute` tagged `trigger`, `cases`, company id; counter `tcms.repository.health.recomputes{trigger}` and histogram `tcms.repository.health.recompute.duration` (`s`) on commit only),
  the six fact sources `ExecutionFacts`, `ApprovalFacts`, `ConditionDrift`, `SpecLinkage`, `OwnerStanding`, `CaseCompleteness` (each implements its Q7 interface; the Java SQL as `db.Database.ExecuteSqlAsync($"""…""")` over the scope's connection and transaction), `DocumentationFacts` (internal, no interface: `RefreshCaseDocLinksAsync` = the DELETE and the INSERT … UNION ALL),
  `CaseHealthOptions` (`Tcms:CaseHealth`: `Enabled` true, `LongUnexecuted` 90 d, `StaleAutomation` 14 d, as `TimeSpan`s) + `CaseHealthOptionsValidator` (positive windows, `ValidateOnStart`), `HealthTrigger` (+ `Tag()`), `CaseHealthJob : BackgroundService` over `ICaseHealthPass`/`CaseHealthPass` (`CompanyJobScope.ForEachCompanyAsync` → `ICaseHealthRecompute`; no catch of its own),
  `HealthRecomputeOnResultsChanged`/`HealthRecomputeOnLinksChanged` (`IOutboxHandler<RecomputeRequest>`, an empty module-owned record). `Health/Pending/*` is deleted. `src/Tcms.Repository/Dashboard/`: `DashboardService` (static `Health`, `Lifecycle`, `CoverageOf`, `FeatureLabels` are the pure rules), `DashboardTallies` (LINQ over `CaseSpecifications.Matching`), `DashboardEndpoints` (`MapDashboardEndpoints()` in `TcmsApp`, gate = `ProjectScope.IsVisibleAsync`, bodiless 404).
  `AddTcmsRepository(IConfiguration? = null)`; `TcmsApp` passes `builder.Configuration`.
- `ICaseHealthRecompute.RecomputeAsync(HealthTrigger, ct)` is the interface; the one-argument call Q7's tests make is the extension `CaseHealthRecomputeExtensions.RecomputeAsync(ct)` (runs as `Schedule`). The one edit under `tests/Tcms.IntegrationTests`: `Harness/CaseHealthBinding.Thresholds` reads `IOptions<CaseHealthOptions>` from the host.
- Signals added: span `repository.health.recompute`; metrics `tcms.repository.health.recomputes` (`{run}`, `trigger` = `schedule`|`results_changed`|`links_changed`), `tcms.repository.health.recompute.duration` (`s`). Logs: `Debug` per recompute (case and link counts), `Debug` per pass, `Warning` when a pass fails before reaching a company. Counted on commit only, as B4–B7.
- Tests: `Tcms.Repository.UnitTests` 641 → 696 (`Dashboard/HealthTileOrderTests` = `HealthTileOrderTest`, `Cases/RaisedSignalTests` = `RaisedSignalTest`, `Dashboard/DashboardRulesTests`, `Health/CaseHealthJobTests` on a `FakeTimeProvider`, `CaseHealthOptionsTests`, `CaseHealthRegistrationTests`, `CaseHealthRecomputeServiceTests`); `RepositoryServices.Build(IConfiguration?)`; the project references `Microsoft.Extensions.TimeProvider.Testing`.
  `RaisedSignalTests` builds a `CaseHealth` by reflection over private setters, as the Java test did over private fields: the entity has no public factory for a bare row.
- Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` clean; `Tcms.Repository.UnitTests` 696/696; `CaseHealthRecompute*` 114/114 and `DashboardEndpoint*` 32/32 on the first run; `.Repository.&TestCategory!~Awaits` 1,016/1,016 (was 27 green, 989 red); `~Outbox` 26/26; also `Tcms.Server.UnitTests` 56/56 (`stubbed 202 of 310`) and `Tcms.ArchitectureTests` 37/37.
  Coverage (unit + the two integration classes, merged, files B8 touched): 91.1% branches (62 of 68); weakest `CaseHealthJob` 1 of 2, `DashboardService` 15 of 16. `check.py --module repository --strict`: 547 rows, 0 pending (431 ported, 56 generated, 19 scaffolded, 41 dropped).
- Not verified: the job's real `CaseHealthPass` against a company list (no gate test advances a host's clock); `Enabled=false` through a factory host (D29 (2)); the telemetry smoke (G1).
- Divergences: D29.

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run except `Awaits-029`, the `BothBackends` tests against
Java as well, and 026's formerly `Awaits-027` tests pass. Branch coverage is ≥ 80% over the plan's hand-written
`src/` files. `check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository --strict` passes.
`ContractRouteTableTests` reports **202 stubbed** (240 − 38). The telemetry smoke finds every §4 signal. `Status:`
names what is built, what is unverified, and plan 028's starting facts.
**Depends on:** B8 (and through it every task above).
**Budget:** ~125k — floor 25k, `be-dotnet` skills 8k, plan §2 §4 4k, the whole set's read-back 14k + 2k × 15 tasks,
the fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository --strict
cd backend-dotnet
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in ContractGen.Tests ArchitectureTests Http.UnitTests Server.UnitTests Tenancy.UnitTests Storage.UnitTests \
         Repository.UnitTests; do dotnet test tests/Tcms.$p || break; done
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.&TestCategory!~Awaits"
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Project.Review&TestCategory!~Awaits"
(cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.&TestCategory=BothBackends"
git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/027-dotnet-port-test-repository.md)" HEAD -- backend-dotnet/src
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f ../deploy/local/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.&TestCategory!~Awaits"
../deploy/local/smoke.sh <trace-id> tcms.repository.cases.written tcms.repository.bulk.items tcms.repository.health.recomputes …   # every §4 signal
docker compose -f ../deploy/local/docker-compose.yml down -v
```

- The unit projects are this plan's (`Repository.UnitTests`) and the ones this plan changed (`Storage.UnitTests`,
  D8), plus the foundation projects every module's build touches; no other plan's integration filter runs, except
  026's review tests, whose `Awaits-027` this plan removed.
- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only what
  failed, then the whole set once to close. A failure that moves between runs is an isolation defect fixed in the
  harness, never retried until green.
- No frontend or packages smoke suite applies: the .NET backend serves no traffic yet.
- Write plan 028's starting facts into `Status:`: the stub count (202), the `Awaits-*` counts per plan (this plan's
  `Awaits-029` count; `Awaits-027` = 0), the review-subject registrations 028 extends (`IReviewSubjectDirectory`
  for plans), the outbox handlers that wait on 028's producer (`execution.results_changed`), `check.py`'s
  per-module counts.
- **Filing duty:** G1 is the last task (Documentation task: none — see the header). When its prompt block is
  deleted, it files the plan (close-out step 8).

**As built (2026-12-17):**
- No code changed. Every test this plan wrote passed on the first run of the gate, in the gate's order; nothing was fixed, retried or re-run to turn it green. The two plan inputs the prompt said not to re-derive held: `check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository --strict` is `ok (strict)` with 0 `pending` across 1,332 rows, and `ContractRouteTableTests.Should_AccountForEveryOperation…` prints `stubbed 202 of 310; ported 108`.
- Gate, in run order: `inventory.py` ok (0 rows added); `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format Tcms.slnx --verify-no-changes` clean; the seven unit projects `ContractGen.Tests` 23, `ArchitectureTests` 37, `Http.UnitTests` 108, `Server.UnitTests` 56, `Tenancy.UnitTests` 131, `Storage.UnitTests` 99, `Repository.UnitTests` 696 (1,150, all green); `.Repository.&TestCategory!~Awaits` **1,016/1,016**; `.Project.Review&TestCategory!~Awaits` **31/31** (026's formerly `Awaits-027` tests included: `Awaits-027` is 0 tests now); `TCMS_TEST_TARGET=java … .Repository.&TestCategory=BothBackends` **910/910** against the compose stack (4 m 57 s; `/actuator/health` UP first).
- Coverage: unit projects and the two integration filters run under `--collect:"XPlat Code Coverage"`, merged by one `reportgenerator` (nine cobertura files). Over this plan's hand-written files, **86.4% branches (2,104 of 2,435), 94.8% lines, 160 files**: the files changed since 026 was merged (`68c1c70c`), minus `*.g.cs` and files headed "Scaffolded by tools/scaffold.sh" (D30). Weakest: `GherkinBackfill` 2 of 24 (D28 (6)), `Tcms.Project.ProjectConfigurationService` 1 of 8 (026's, touched by B3's `IProjectClassification`), `CaseWriteTrace` 5 of 12, `BulkContext` 5 of 8, `CaseDeleteService` 5 of 8, `AiProposalDecisionService` 34 of 54 (claim paths wait on 029), `CrossProjectSearchService` 8 of 12, `SuiteWriteService` 35 of 50.
- Telemetry smoke (`deploy/local/`, image `grafana/otel-lgtm:0.43.0`): `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317` over `.Repository.&TestCategory!~Awaits`, 1,016/1,016 again. `smoke.sh <trace of PATCH …/cases/{caseId}>` with `SMOKE_SPANS` = all nine §4 spans and all seven §4 metrics: `smoke: OK`. Spans found: `repository.suite.write`, `.case.search`, `.case.write`, `.attachment.upload`, `.proposal.decide`, `.bulk.apply`, `.gherkin.parse`, `.feature_import.run`, `.health.recompute`. Metrics found: `tcms.repository.cases.written`, `.attachment.size` (histogram), `.proposals.decided`, `.bulk.items`, `.feature_import.files`, `.health.recomputes`, `.health.recompute.duration` (histogram, `s`); `…health.recomputes` has one series each for `schedule`, `results_changed` and `links_changed`. The trace's logs reached Loki (5 lines carrying its trace id).
- Not proven by the smoke, as the prompt said: the hourly `CaseHealthJob` (the hosts' clock is fake); `Tcms:CaseHealth:Enabled=false` through a factory host (unit-tested only, D29 (2)).
- Environment this run made and removed: `.env` copied from `.env.example` (gitignored) and the `tcms` compose project's volumes `tcms_pgdata` and `tcms_tcmsblobs` did not exist before, so `docker compose down -v` and the `.env` removal were this run's own; the telemetry stack went down with `-v`. `docker ps` is empty afterwards.
- Left out of scope: the Java backend, 026's unit projects (not in this plan's gate), the `Awaits-029` tests (029 removes the category), the `Awaits-028` and `Awaits-030` tests (028, 030).
- Divergences: D30.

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
stays exactly as it is; `Q` tasks and G1 only run it). This plan starts only after plan 026 is filed, and plan 028
starts only after this plan is filed.

What runs together: nothing. Every task shares one solution and one build tree, so each waits for the one above it.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| Q1 | `qa` | `qa-api-dotnet` | B1 | — | ~130k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~140k |
| Q3 | `qa` | `qa-api-dotnet` | Q2 | — | ~130k |
| Q4 | `qa` | `qa-api-dotnet` | Q3 | — | ~145k |
| Q5 | `qa` | `qa-api-dotnet` | Q4 | — | ~135k |
| Q6 | `qa` | `qa-api-dotnet` | Q5 | — | ~145k |
| Q7 | `qa` | `qa-api-dotnet` | Q6 | — | ~140k |
| B2 | `be` | `be-dotnet` | Q7 | — | ~135k |
| B3 | `be` | `be-dotnet` | B2 | — | ~140k |
| B4 | `be` | `be-dotnet` | B3 | — | ~145k |
| B5 | `be` | `be-dotnet` | B4 | — | ~145k |
| B6 | `be` | `be-dotnet` | B5 | — | ~135k |
| B7 | `be` | `be-dotnet` | B6 | — | ~145k |
| B8 | `be` | `be-dotnet` | B7 | — | ~130k |
| G1 | `be` | `be-dotnet` | B8 | — | ~125k |
