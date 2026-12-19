# 030 — .NET port: the tracker and work — plan (2026-12-16)

**Goal:** Port the Java modules `tracker` and `work` (`backend/src/main/java/com/tcms/{tracker,work}/`, 9,748 lines of
code, and their tests, 9,547) to `backend-dotnet/src/Tcms.Tracker` and `backend-dotnet/src/Tcms.Work`. When it lands,
the .NET backend answers for real for issues and their search, the project workflow, transitions, comments,
watchers, issue doc links, the agent task context, boards, cards, the backlog and ranks, labels, releases with
readiness, roadmap and verification, Jira and Azure DevOps imports with their preview, runs and reaper, and the
person's work board with its annotations. Every one of the **48 operations** the two modules own is ported, and
none is left on the `501` stub.

**Status:** Running (2026-12-19). **Built:** B1 (`Tcms.Tracker`, `Tcms.Work`, their 17 tables, unit test projects and
the no-velocity rule), Q1 (126 issue, workflow, transition, comment, doc-link, issue-fact and agent tests; `Awaits-030`
removed), Q2 (123 board, label, card, rank and release tests; eleven tracker service interfaces declared with `Pending`
stubs), Q3 (29 import tests over a fake source and 64 work-board tests; `IImportSource` and `IImportReaper` declared
with `Pending` stubs). **Next:** B2. **Built and unverified:** nothing reads or writes the new tables yet; the
`backend-dotnet` image has not been built with the two new projects; Q1's 13 `DotnetOnly` projection tests have never
run past their setup, Q2's service-driven tests past their first service call, and Q3's import tests past their first
`501` or the reaper stub.
Plan 029 is filed; D9–D15 carry its facts into the prompt blocks. The Java backend at `1564e33d` and its tests are the
specification. No task here edits it.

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
(comments, blanks and imports stripped). Operations are from `backend-dotnet/port/endpoint-map.tsv` (rows whose Java
method is under `com/tcms/tracker/` or `com/tcms/work/`; the 13 `integration/tracker/` rows are 029's), queries from
`backend-dotnet/port/queries.tsv`.

| Need | Today | Gap |
|---|---|---|
| The modules' 17 tables mapped in house style | `board`, `board_column`, `board_column_status`, `issue_label`, `issue_label_assignment` (V5), `issue`, `issue_comment`, `issue_doc_link`, `issue_link`, `issue_status`, `issue_transition`, `issue_type`, `issue_watcher` (V3), `release` (V6), `import_run`, `import_dropped_field` (V7), `derived_item_annotation` (V1) exist in `db/migrations/`; none is scaffolded. Only `issue`, `board`, `release` carry `lock_version`, and the Java maps `@Version` on exactly those three (`Issue.java:205`, `Board.java:55`, `Release.java:95`), so the template's default concurrency token is right for all 17 | B1 |
| `Tcms.Tracker` and `Tcms.Work` as module projects | No projects. The Java `tracker` and `work` import only `api`, `tenancy`, `identity`, `project` (computed); `work` imports nothing from `tracker` | B1 |
| The no-velocity rule over the .NET source and the contract | `architecture/NoVelocityAnywhereTest` (026 §3 gives it to this plan); ledger row `pending` | B1 (D6) |
| Issues: create (keys, `Idempotency-Key`), read, list, update, delete, search | `IssueService` (589), `Issue` (295, soft delete, `@Version`), `IssueEdit`, `IssueController`, `IssueSearchService`, `IssueRepository` (5 JPQL queries); records `tracker.issues_changed` (coalesced) and `work.item_assigned` | Q1, B2 |
| Workflow, transitions, comments, watchers, issue doc links, the issue fact projection, the agent context | `WorkflowService`, `TransitionService` (the review-to-close refusal), `CommentService`, `WatcherService`, `IssueDocLinkFacts` + `DocLinkRefreshOnLinksChanged` (handler of `documentation.links_changed`), `IssueFactProjection` + `IssueFactOnIssuesChanged` (the only writer of `issue_fact`), `agent/AgentContextService` | Q1, B3 |
| Board configuration, columns and the status claim, coverage, labels | `board/BoardConfigService` (292), `BoardCoverageService`, `LabelService`, three controllers | Q2, B4 |
| Cards, moves, the backlog, ranks | `board/BoardCardService` (574), `BoardMoveService`, `RankService` (fractional rank, 2 native queries), `BacklogController`, `RankController` | Q2, B5 |
| Releases, readiness, the roadmap, case verification | `release/ReleaseService`, `ReadinessService` (298, 3 native queries), `ReleaseFacts` (4 native, reads `execution_fact`), `RoadmapService`, `VerificationService`, `LinkedCaseFacts` | Q2, B6 |
| Import sources, the URL guard and the preview | `imports/JiraImportSource` (299), `AzureDevOpsImportSource` (355), `ImportHttp`, `ImportUrlGuard` (a mirrored copy of `integration.OutboundUrlGuard`), `ImportPreviewService`, `DroppedFields` | Q3, B7 |
| Import runs, the writer and the reaper | `imports/ImportRunService`, `ImportWriter` (357, `@Async`, one transaction), `ImportDispatch` (in memory, carries the credential), `ImportReaper` (`@Scheduled`, initial delay 2 min, every 5 min, per company) | Q3, B8 (D2, D3) |
| The person's work board and its annotations | `work/BoardService` (329), `BoardFacts` (290, 7 native queries over earlier modules' tables), `BoardPeople`, `CardAnnotation` | Q3, B9 |
| `[Category("Awaits-030")]` taken off earlier plans' tests | 026–028 as committed create none, and 029 §2 says it creates none ("needs no `Awaits-030`"). The grep is still the authority, because an executing task may have added one | Q1 |
| Every Java type of the two modules accounted for | `ledger.tsv`: `tracker` 322 rows (299 `pending`, 23 `generated`), `work` 29 rows (28 `pending`, 1 `generated`); `com.tcms.architecture.NoVelocityAnywhereTest` `pending` | every task; G1 `--strict` |

## 2. Where this plan sits

The rewrite's plans run strictly one after another: 025 (filed) foundation · 026 auth, identity, project,
provisioning · 027 repository · 028 execution · 029 documentation and integration · **030 tracker and work** · 031
reporting · 032 crm, staffing, time, billing · 033 seeding, contract tests, parity and cutover. Each starts only
after the one above it is filed, because all of them share one solution and one build tree. 026 §2 holds this
plan's row: `tracker`, `work`, 9,748 lines of main code, 9,547 of test code. This plan counts **48 operations**.

**This plan follows 026's rules, by reference, not restated:**

- **The Awaits rule** (026 §2, 026 D3). A test whose subject a later plan ports carries
  `[Category("Awaits-0NN")]`, the plan that ports the subject. Gates here filter with `TestCategory!~Awaits`. The
  plan named in the category removes the category in its first `Q` task; that removal is the only edit a later plan
  makes to an earlier plan's acceptance test.
- **What this plan removes:** every `[Category("Awaits-030")]` in `backend-dotnet/tests/`, found by
  `grep -rln 'Awaits-030' backend-dotnet/tests` (computed, never listed by hand). Q1 removes them. On the plans as
  committed the expected list is **empty**: 026, 027 and 028 name no `Awaits-030`, and 029 §3 states
  `ItemAssignedNotifier` "needs no `Awaits-030`". If the grep finds any, Q1 removes them and names each in its
  `As built` with the `B` task that turns it green.
- **What this plan creates: no `Awaits-*` category.** Computed on 2026-12-16: no type in `tracker` or `work` imports
  from `reporting`, `crm`, `staffing`, `time` or `billing`, and no test of theirs drives one of those modules'
  services. Where they read a later module's table they read it by SQL (§3), and their tests write the row directly
  (`ReleaseReadinessTest` inserts `execution_fact` rows itself). A `Q` task that still finds a test needing a later
  plan marks it with that plan's number and records it in its `As built`.
- **029 as a dependency:** this plan assumes 029 ported all of `documentation` and `integration`, including
  `TrackerBindings`, the `documentation.links_changed` producers, `ItemAssignedNotifier` and `OutboundUrlGuard` with
  its `BEGIN MIRRORED SOURCE` block (029 D3). It depends on nothing else inside 029.

## 3. What this plan ports

| .NET project | Java | Main | Tests (Java) | Tables |
|---|---|---|---|---|
| `src/Tcms.Tracker` (module) | `tracker` (322 ledger rows) | 8,879 | 7,992 (26 integration classes, 3 fixtures, 10 unit) | the 16 of §1 other than `derived_item_annotation` |
| `src/Tcms.Work` (module) | `work` (29 ledger rows) | 869 | 1,555 (2 integration classes) | `derived_item_annotation` |
| `tests/Tcms.Tracker.UnitTests`, `tests/Tcms.Work.UnitTests` | the 10 unit classes | — | 995 | — |
| `tests/Tcms.ArchitectureTests` | `architecture/NoVelocityAnywhereTest` | — | 81 | — |

Both are **ordinary modules** (025 D8, 026 D6): each references only `Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`,
`Tcms.Identity` and `Tcms.Project`. **`Tcms.Work` does not reference `Tcms.Tracker`**, as the Java `work` imports
nothing from `tracker`: `BoardFacts` reads `issue` by SQL, beside the earlier modules' tables.

**The Java tests, classified.** An integration test is one that extends `IntegrationTestBase` (directly or through
`TrackerEndpointTestBase`/`ImportTestBase`) or boots its own database. Lines are the inventory's code lines; `@Test`
counts methods.

| Java class | Lines | `@Test` | Kind | .NET home | Task | Target |
|---|---|---|---|---|---|---|
| `tracker/IssueEndpointTest` | 431 | 23 | integration, HTTP | `Tracker/IssueEndpointTests` | Q1 → B2 | BothBackends |
| `tracker/TransitionEndpointTest` | 295 | 15 | integration, HTTP | `Tracker/TransitionEndpointTests` | Q1 → B3 | BothBackends |
| `tracker/WorkflowEndpointTest` | 326 | 14 | integration, HTTP | `Tracker/WorkflowEndpointTests` | Q1 → B3 | BothBackends |
| `tracker/CommentEndpointTest` | 193 | 9 | integration, HTTP | `Tracker/CommentEndpointTests` | Q1 → B3 | BothBackends |
| `tracker/AgentCloseRefusalTest` | 326 | 11 | integration, HTTP | `Tracker/AgentCloseRefusalTests` | Q1 → B3 | BothBackends |
| `tracker/AgentContextScopeTest` | 201 | 6 | integration, HTTP | `Tracker/AgentContextScopeTests` | Q1 → B3 | BothBackends |
| `tracker/IssueDocLinkTest` | 251 | 6 | integration, HTTP plus `DocLinkProjection` | `Tracker/IssueDocLinkTests` | Q1 → B3 | HTTP parts BothBackends; the projection driven directly DotnetOnly |
| `tracker/IssueFactProjectionTest` | 244 | 9 | integration, drives `IssueFactProjection`; one source-text check | `Tracker/IssueFactProjectionTests` | Q1 → B3 | DotnetOnly |
| `tracker/WorkflowSeedTest` | 224 | 9 | integration (schema: `tcms_seed_project_defaults`) | `Tracker/WorkflowSeedTests` | Q1 | DotnetOnly, expected green at Q1 |
| `tracker/WorkItemMigrationTest` | 253 | 5 | own database, V2 → V3 counted | `Tracker/WorkItemMigrationTests` | Q1 | DotnetOnly, expected green at Q1 (D7) |
| `tracker/TrackerEndpointTestBase` | 155 | — | fixture | `Harness/Seed.cs` (the tracker fixture) | Q1 | — |
| `tracker/board/BoardConfigEndpointTest` | 260 | 9 | integration, HTTP | `Tracker/BoardConfigEndpointTests` | Q2 → B4 | BothBackends |
| `tracker/board/BoardConfigServiceTest` | 261 | 8 | integration, drives services | `Tracker/BoardConfigServiceTests` | Q2 → B4 | DotnetOnly |
| `tracker/board/StatusClaimTest` | 161 | 4 | integration, drives services | `Tracker/StatusClaimTests` | Q2 → B4 | DotnetOnly |
| `tracker/board/BoardCoverageTest` | 171 | 5 | integration, drives services | `Tracker/BoardCoverageTests` | Q2 → B4 | DotnetOnly |
| `tracker/board/BoardSchemaTest` | 356 | 7 | integration (schema: V5) | `Tracker/BoardSchemaTests` | Q2 | DotnetOnly, expected green at Q2 |
| `tracker/board/BoardCardServiceTest` | 572 | 19 | integration, drives services | `Tracker/BoardCardServiceTests` | Q2 → B5 | DotnetOnly |
| `tracker/board/BoardMoveServiceTest` | 360 | 7 | integration, drives services | `Tracker/BoardMoveServiceTests` | Q2 → B5 | DotnetOnly |
| `tracker/board/RankServiceTest` | 256 | 9 | integration, drives `RankService` | `Tracker/RankServiceTests` | Q2 → B5 | DotnetOnly |
| `tracker/release/ReleaseEndpointTest` | 242 | 9 | integration, HTTP | `Tracker/ReleaseEndpointTests` | Q2 → B6 | BothBackends |
| `tracker/release/ReleaseReadinessTest` | 352 | 12 | integration, drives services | `Tracker/ReleaseReadinessTests` | Q2 → B6 | DotnetOnly |
| `tracker/imports/ImportSourceProjectsEndpointTest` | 88 | 5 | integration, HTTP over `FakeImportSource` | `Tracker/ImportSourceProjectsEndpointTests` | Q3 → B7 | DotnetOnly (D4) |
| `tracker/imports/ImportPreviewWritesNothingTest` | 175 | 5 | integration, HTTP over the fake | `Tracker/ImportPreviewWritesNothingTests` | Q3 → B7 | DotnetOnly |
| `tracker/imports/ImportRunEndpointTest` | 227 | 4 | integration, HTTP over the fake | `Tracker/ImportRunEndpointTests` | Q3 → B8 | DotnetOnly |
| `tracker/imports/ImportWriterTest` | 214 | 6 | integration, HTTP over the fake | `Tracker/ImportWriterTests` | Q3 → B8 | DotnetOnly |
| `tracker/imports/ImportReportMatchesPreviewTest` | 125 | 2 | integration, HTTP over the fake | `Tracker/ImportReportMatchesPreviewTests` | Q3 → B8 | DotnetOnly |
| `tracker/imports/ImportReaperTest` | 95 | 2 | integration, drives `ImportReaper` | `Tracker/ImportReaperTests` | Q3 → B8 | DotnetOnly |
| `tracker/imports/ImportTestBase` | 77 | — | fixture | `Harness/ImportFixture.cs` | Q3 | — |
| `tracker/imports/FakeImportSource` | 106 | — | test double | `Harness/FakeImportSource.cs` | Q3 | — (D4) |
| `work/BoardEndpointTest` | 1,076 | 54 | integration, HTTP, 8 nested classes | `Work/BoardEndpointTests` (nested fixtures keep the Java names: `Shape`, `Derived`, `Reviews`, `Quarantine`, `Gates`, `Mine`, `MyWork`, `TeamBoard`) | Q3 → B9 | BothBackends |
| `work/BoardCompositionTest` | 479 | 8 | integration, HTTP | `Work/BoardCompositionTests` | Q3 → B9 | BothBackends |
| `tracker/CompletionTest` | 72 | 9 | unit (`Completion`) | `Tcms.Tracker.UnitTests` | B2 | — |
| `tracker/EpicStatusTest` | 37 | 5 | unit (`EpicStatus`) | `Tcms.Tracker.UnitTests` | B2 | — |
| `tracker/IssueAssignedPayloadTest` | 34 | 2 | unit (`IssueAssignedEvent`) | `Tcms.Tracker.UnitTests` | B2 | — |
| `tracker/IssueEditTest` | 83 | 8 | unit (`IssueEdit`) | `Tcms.Tracker.UnitTests` | B2 | — |
| `tracker/release/ReleaseSortOrderTest` | 31 | 4 | unit (subject `api/ReleaseSortKey`, ported in 025 as `Tcms.Http.ReleaseSortKey`) | `Tcms.Tracker.UnitTests` | B6 | — |
| `tracker/imports/JiraImportSourceTest` | 180 | 8 | unit, `MockRestServiceServer` | `Tcms.Tracker.UnitTests` | B7 | — |
| `tracker/imports/AzureDevOpsImportSourceTest` | 388 | 15 | unit, `MockRestServiceServer` | `Tcms.Tracker.UnitTests` | B7 | — |
| `tracker/imports/ImportUrlGuardTest` | 82 | 6 | unit, 2 nested | `Tcms.Tracker.UnitTests` | B7 | — |
| `tracker/imports/ImportUrlGuardMirrorsTheOutboundGuardTest` | 42 | 2 | unit, source text | `Tcms.Tracker.UnitTests` | B7 (D5) | — |
| `tracker/imports/DroppedFieldsTest` | 46 | 3 | unit (`DroppedFields`) | `Tcms.Tracker.UnitTests` | B7 | — |
| `architecture/NoVelocityAnywhereTest` | 81 | 2 | source text | `Tcms.ArchitectureTests/NoVelocityAnywhereTests` | B1 (D6) | — |

Integration test lines per `Q` task: Q1 2,899, Q2 2,991, Q3 2,662 (sum 8,552; with the 995 unit lines, 9,547).

**The 48 operations, each owned by exactly one `B` task:**

| Task | Operations |
|---|---|
| B2 (6) | `GET /issues` (`listIssues`), `POST /issues` (`createIssue`), `GET /issues/{key}` (`getIssue`), `PATCH /issues/{key}` (`updateIssue`), `DELETE /issues/{key}` (`deleteIssue`), `GET /issues/search` (`searchIssues`) |
| B3 (9) | `GET /projects/{projectId}/workflow` (`getProjectWorkflow`), `PUT …/workflow` (`putProjectWorkflow`), `DELETE …/workflow/statuses/{statusId}` (`deleteWorkflowStatus`), `POST /issues/{key}/transitions` (`transitionIssue`), `GET /issues/{key}/comments` (`listIssueComments`), `POST /issues/{key}/comments` (`createIssueComment`), `PUT /issues/{key}/watchers` (`putIssueWatch`), `GET /issues/{key}/doc-links` (`listIssueDocLinks`), `GET /issues/{key}/agent-context` (`getAgentTaskContext`) |
| B4 (11) | `GET /projects/{projectId}/boards` (`listBoards`), `POST …/boards` (`createBoard`), `GET /boards/{boardId}` (`getBoardConfig`), `PATCH /boards/{boardId}` (`updateBoard`), `DELETE /boards/{boardId}` (`deleteBoard`), `GET /projects/{projectId}/boards/coverage` (`getBoardCoverage`), `GET /projects/{projectId}/labels` (`listLabels`), `POST …/labels` (`createLabel`), `PATCH /labels/{labelId}` (`updateLabel`), `DELETE /labels/{labelId}` (`deleteLabel`), `PUT /issues/{key}/labels` (`putIssueLabels`) |
| B5 (4) | `GET /boards/{boardId}/cards` (`getBoardCards`), `POST /boards/{boardId}/cards/{key}/move` (`moveBoardCard`), `GET /projects/{projectId}/backlog` (`getBacklog`), `PUT /issues/{key}/rank` (`rankIssue`) |
| B6 (11) | `GET /projects/{projectId}/releases` (`listReleases`), `POST …/releases` (`createRelease`), `GET /releases/{releaseId}` (`getRelease`), `PATCH /releases/{releaseId}` (`updateRelease`), `DELETE /releases/{releaseId}` (`deleteRelease`), `POST /releases/{releaseId}/publish` (`publishRelease`), `GET /releases/{releaseId}/readiness` (`getReleaseReadiness`), `GET /projects/{projectId}/roadmap` (`getRoadmap`), `GET /issues/{key}/test-cases` (`listIssueTestCases`), `PUT /issues/{key}/test-cases` (`putIssueTestCases`), `GET /projects/{projectId}/case-verifications` (`listCaseVerifications`) |
| B7 (2) | `POST /imports/source-projects` (`listSourceProjects`), `POST /imports/preview` (`previewImport`) |
| B8 (3) | `GET /imports` (`listImportRuns`), `POST /imports` (`startImport`), `GET /imports/{importRunId}` (`getImportRun`) |
| B9 (2) | `GET /board` (`getBoard`), `PUT /board/annotations/{sourceType}/{sourceId}` (`putCardAnnotation`) |

The endpoint map's `java_only` section has no row in either module (the map has 310 `contract` rows and no other
section).

**The ports these modules use, implement or declare** (026 §3's rule: directories resolve as `IEnumerable<T>`; a
single-valued port's `Pending<T>` is replaced by the plan that ports its implementer):

| Interface | Declared in | Implementer | Plan | What 030 does |
|---|---|---|---|---|
| `IPeopleDirectory`, `ITeamDirectory` | `Tcms.Project` (026) | `identity/Identity*` (026 B2) | 026 | Used as 026 left them: `IssueService`, `BoardCardService`, `ReadinessService` (people); `BoardService`, `BoardFacts` (teams) |
| The project write gate (`project.ProjectService`'s `GateResult`), project settings and `ReviewSettings` | `Tcms.Project` (026 B7, B8) | 026 | 026 | Used for every write and for the review-to-close setting `TransitionService` and `BoardCardService` read |
| `IDisplayKeys` (the Java `ProjectKeys` allocation) | `Tcms.Tenancy` (025) | 025 | 025 | `IssueService` and `ImportWriter` allocate issue keys through it |
| The project-membership service (`identity.ProjectMembershipService`) and the project-repository read (`project.ProjectRepoService`) | `Tcms.Identity`, `Tcms.Project` (026) | 026 | 026 | `TrackerPeople`, `ImportWriter`, `BoardPeople`; `AgentContextService` |
| `IImportSource` | `Tcms.Tracker` (declared Q3) | `JiraImportSource`, `AzureDevOpsImportSource` (B7); `Harness/FakeImportSource` in tests | **030** | Resolved as `IEnumerable<IImportSource>`; `ImportSources` picks the one claiming the provider. The test host replaces them with the fake alone (D4) |
| Service interfaces the `DotnetOnly` tests drive (`IWorkflowService`, `ITransitionService`, `IDocLinkProjection`, `IIssueFactProjection`, `IBoardConfigService`, `IBoardCoverageService`, `ILabelService`, `IBoardCardService`, `IBoardMoveService`, `IRankService`, `IReleaseService`, `IReadinessService`, `IVerificationService`, `IImportReaper`) | `Tcms.Tracker` (declared by Q1–Q3) | the B task named in §3's test table | **030** | Each starts as a `Pending*` throwing `NotImplementedException("B<n>")` (026 Q1's pattern, 028 §5); its `B` task replaces the registration |

**Interfaces later plans implement: none. Interfaces needed from later plans: none.** Computed on 2026-12-16:
`grep -rlE "implements[^{]*\bImportSource\b" backend/src/main/java/com/tcms` names only
`tracker/imports/JiraImportSource.java` and `AzureDevOpsImportSource.java`; neither module declares another interface
that anything implements; no main or test type in either module imports `reporting`, `crm`, `staffing`, `time` or
`billing`. So this plan registers no `Pending*` for 031–032.

**Tables read by SQL across the module line** (no port; the tables exist from the migrations whichever plan maps
them, D8): `ReleaseFacts` reads `execution_fact` (031 refreshes it) and `test_case`/`test_execution` (027, 028);
`LinkedCaseFacts` reads cases (027); `IssueDocLinkFacts` reads `doc_link`/`doc_block` (029); `BoardFacts` reads
`issue`, `test_execution`, `review`, test cases and their health (026–028). The other way: `issue_fact`, which
`IssueFactProjection` alone writes, is read by `reporting` (031) and `time`/`billing` (032); 029's `CatalogueFacts`
reads `issue`.

**The outbox events these modules produce and consume** (025 D36: the consumer reads the payload into its own type,
and the JSON member names stay the ones the Java writes; all four constants already exist in
`src/Tcms.Tenancy/Outbox/OutboxEvents.cs`):

| Event (wire name; .NET constant) | Producer (plan, task) | Consumer here (task) | Other consumers (plan) |
|---|---|---|---|
| `tracker.issues_changed` (`OutboxEvents.IssuesChanged`, coalesced, no payload) | `IssueService` (B2), `TransitionService` (B3), `ImportWriter` (B8) | `IssueFactOnIssuesChanged` → `IssueFactProjection.Refresh` (B3) | none in the Java (computed: the only `eventType()` returning it is tracker's). Until B3 registers the handler, a recorded row is parked `DEAD` with "No handler claims the event type" (`OutboxDispatcher.cs:137-140`); B2's tests assert the recorded row, never its delivery |
| `work.item_assigned` (`OutboxEvents.ItemAssigned`), payload `IssueAssignedEvent(eventId, itemId, title, projectId, assigneeId)`, aggregate `issue`, not coalesced | `IssueService.announceAssignment` (B2) | — | `ItemAssignedNotifier` (029 B6, already registered; its payload pinned by 029's `ItemAssignedPayloadTest`) |
| `documentation.links_changed` (`OutboxEvents.DocLinksChanged`, coalesced) | 029 (`DocPageWriteService`, `BlockLinkService`, `ExternalLinkService`, `IssueLinkService`) | `DocLinkRefreshOnLinksChanged` → `IssueDocLinkFacts` (B3) | `HealthRecomputeOnLinksChanged` (027 B8). The dispatcher hands every handler of a type the message (`OutboxDispatcher.cs:109`), so two consumers need nothing new |

## 4. Telemetry

026 §4's scheme, unchanged: one `ActivitySource` and one `Meter` per module from `TcmsTelemetry.For("Tracker")` and
`TcmsTelemetry.For("Work")`; span names `tracker.<op>` / `work.<op>` in snake case; metric names `tcms.tracker.*` /
`tcms.work.*` with a unit. Spans may carry `tcms.company.id`, `tcms.project.id`, `tcms.user.id`. **Metrics never
carry an id**, only the bounded attributes named below. No issue title, comment, description, label or status name,
source site URL, source account, token or annotation text goes into any attribute or log message. An import
source's credential is in no attribute, log line or exception message (the Java's `ImportConnection` overrides
`toString` for this). Calls to Jira and Azure DevOps get `HttpClient` client spans from 026 O2's instrumentation, the
reaper's per-company run gets O2's `job.company` span, and each handler run gets `outbox.dispatch`.

| Task | Spans | Metrics |
|---|---|---|
| B2 | `tracker.issue.create`, `tracker.issue.update` | `tcms.tracker.issues.created` (`{issue}`; `level` = `epic`\|`story`\|`task`) |
| B3 | `tracker.issue.transition`, `tracker.issue_fact.refresh`, `tracker.doc_links.refresh` | `tcms.tracker.transitions` (`{transition}`; `outcome` = `moved`\|`unknown_status`\|`not_allowed`\|`blocking_from_done`\|`close_refused`) |
| B4 | `tracker.board.write` | — |
| B5 | `tracker.board.move`, `tracker.issue.rank` | `tcms.tracker.board.moves` (`{move}`; `outcome` = `moved`\|`not_allowed`\|`blocking_from_done`\|`close_refused`) |
| B6 | `tracker.release.readiness`, `tracker.release.publish` | `tcms.tracker.releases.published` (`{release}`) |
| B7 | `tracker.import.preview` (`provider`) | `tcms.tracker.import.source_calls` (`{call}`; `provider` = `jira_cloud`\|`jira_data_center`\|`azure_devops`, `outcome` = `ok`\|`refused`\|`unavailable`), counted where `ImportSources` hands the call to whichever `IImportSource` answers, so the fake counts too |
| B8 | `tracker.import.run` (`provider`), `tracker.import.reap` (inside `job.company`) | `tcms.tracker.import.runs` (`{run}`; `provider`, `outcome` = `completed`\|`failed`\|`abandoned`), `tcms.tracker.import.issues_written` (`{issue}`) |
| B9 | `work.board.read`, `work.annotation.put` | `tcms.work.board.cards` (histogram, `{card}`) |

## 5. How the two modules are built

Every task follows 025 §3's method, as 026 §5 applies it: scaffold the tables, have `Q` tasks port the Java
integration tests, then `B` tasks port the code, add unit tests, take their operations off the stub table and move
their ledger rows.

- **Authentication and permissions are 026's** (026 §5). Every endpoint maps into `app.MapGroup(TcmsApp.ApiPrefix)`
  before `MapContractStubs`, and checks permissions exactly as the Java controller and service do (roles spec §A3),
  through 026's `RequirePermission` and project write gate. Code checks permissions, never role names. The Java's
  refusal sentences ("You do not have permission to create issues in this project.", `IssueController.java:129`)
  are kept word for word.
- **One endpoint class per Java controller** (025 D9): `IssueEndpoints`, `IssueSearchEndpoints`,
  `WorkflowEndpoints`, `TransitionEndpoints`, `CommentEndpoints`, `WatcherEndpoints`, `DocLinkEndpoints`,
  `AgentContextEndpoints`, `BoardConfigEndpoints`, `LabelEndpoints`, `BoardCardEndpoints`, `BacklogEndpoints`,
  `RankEndpoints`, `ReleaseEndpoints`, `ReadinessEndpoints`, `VerificationEndpoints`, `ImportEndpoints` in
  `Tcms.Tracker`; `BoardEndpoints`, `AnnotationEndpoints` in `Tcms.Work`. `ImportController`'s operations are split
  between B7 and B8: `ImportEndpoints` is one `static partial class`, one file per task (027 D7's shape).
- **Native SQL keeps its text** (027 D5, 028 D8, and D8 here). The 22 native rows of `queries.tsv` (15 `tracker`,
  7 `work`) port as `Database.SqlQueryRaw<T>`/`FromSql`/`ExecuteSqlRaw` with the SQL text verbatim and its Java
  `file:line` in a comment. The 7 JPQL rows (`IssueRepository` ×5, `BoardRepository#maxPositionOf`,
  `VerificationLinkRepository#findInProject`) port as LINQ.
- **Optimistic locks are where the Java put them:** `Issue`, `Board` and `Release` answer `409` on a stale
  `lockVersion`, the template's default for a `lock_version` column. No other table has the column, so no exception
  list entry is needed (028 D6's list stays as it is).
- **Composite keys scaffold as EF composite keys.** The six Java id classes (`IssueTransitionId`, `IssueWatcherId`,
  `IssueLabelAssignmentId`, `BoardColumnStatusId`, `VerificationLinkId`, `CardAnnotationId`) become `dropped` ledger
  rows saying so, as 026 B1 did for its two.
- **Java names through the pluralizer** (025 D29): `issue_link` → `VerificationLink` and `derived_item_annotation` →
  `CardAnnotation` are `TcmsPluralizer.JavaNames` rows. Every other table's singular is its Java name; B1 confirms
  `board_column_status` → `BoardColumnStatus` and `issue_status` → `IssueStatus` from the scaffold output and adds a
  row where EF's singular differs.
- **`Idempotency-Key`** follows 028 D5: `IssueService` (B2) and `ImportRunService` (B8) each declare
  `const int MaxIdempotencyKey = 200`, refuse a longer key with the Java's field error ("Send a key of at most 200
  characters.", `IssueService.java:303-305`), and answer a replay with the first result. 028's
  `IdempotencyKeyCapTests` check (3) then covers both files without an edit.
- **Events** are recorded on the caller's unit of work with `IOutbox.Record` and `RecordCoalescedAsync` (025 D25,
  D36), with the Java payload member names kept. Handlers register with `AddOutboxHandler<TEvent, THandler>(…)`.
- **Imports** run in memory, never through the outbox (D2); stranded runs are failed by a per-company hosted job
  (D3). The import client is a named `HttpClient` with the Java's limits: `Tcms:Tracker:Imports:ReadTimeout` (30 s),
  no redirects, a response cap, `ImportUrlGuard` checked before each call (`ImportHttp.java`'s header). Settings are
  `Tcms:Tracker:Imports:MaxIssues` (5000), `ReadTimeout` (`00:00:30`), `RunTimeout` (`00:30:00`),
  `AllowPrivateHosts` (`false`): the Java's `tcms.tracker.imports.*` defaults (`application.yml:535-566`), none of
  them a secret.
- **Each Java test class is one .NET class citing it** (025 D10). `DotnetOnly` tests that drive a service are written
  against an interface declared in `src/Tcms.Tracker` with a `Pending*` implementation throwing
  `NotImplementedException("B<n>")`, which the named `B` task replaces (026 Q1's pattern). The interface holds only
  the members the Java test calls, with the Java's outcome and view shapes.
- **A bound test that reaches an operation a later `B` task builds** is red on that operation's `501`. The task
  names it in `As built`, and the task that builds the operation runs it green. Such a test is never edited.

**What a halfway stop leaves:** each landed task's tests and coverage are green over its own files. The whole
suite has not run, and the acceptance tests written by `Q` tasks have not run together until G1.

## Decisions

**D1 — 029's facts win over this plan's blocks (026 D1, applied).** All eight porting plans were written on
2026-12-16, before 029 ran. B1 reads 029's `Status:` starting facts and its `Decisions` first. Where they contradict
a block here — a harness name, the stub count, `OutboundUrlGuard`'s file and its mirrored block's lines, a scaffold
rule, the `ItemAssignedPayload` member names — they win. The difference is recorded as a dated `D<n>` in this plan,
and the blocks below are rewritten in place.

**D2 — An import runs in memory: a `Channel<ImportDispatch>` read by a hosted runner, each run in its company
through `CompanyJobScope.RunInCompanyAsync`.** The Java hands `ImportDispatch` to an `@Async` method after the
gate's transaction commits (`ImportRunService.java:54-59`). The dispatch carries the source credential, which is
written nowhere (`ImportDispatch.java`'s header: "a parameter and never an outbox payload"). A restart loses the run,
and the reaper (D3) fails it.

| Option | Verdict | Why |
|---|---|---|
| Record the dispatch on the outbox | rejected | Writes the credential to a table, the exact thing the Java's D-a refuses |
| `Task.Run` from the endpoint | rejected | No DI scope and no company (025 §5: the company is a property of the scope), an exception nobody observes, and nothing stops it at shutdown |
| An unbounded `Channel<ImportDispatch>` (singleton), written after the commit; `ImportRunner : BackgroundService` reads it and starts each run as its own task inside `CompanyJobScope.RunInCompanyAsync(dispatch.CompanyId, …)` (025 D36's one-company form) | **chosen** | The credential stays in memory. The company comes from the dispatch, never from an ambient value (the Java's `CompanyScopedEvent`). Runs proceed concurrently, as on the Java's `SimpleAsyncTaskExecutor`. Shutdown cancels the token, and an interrupted run is the reaper's |

The run writes in one transaction, as the Java does (`ImportWriter`'s D-b), and records `tracker.issues_changed`
once inside it. Every exception the run can see becomes `FAILED` with the Java's sentence.

**D3 — `ImportReaper` is a `BackgroundService` over `CompanyJobScope.ForEachCompanyAsync`, per company.** The
Java loops every company and opens a context per company, because `import_run` is under `FORCE ROW LEVEL SECURITY`
and an instance-wide query reads zero rows (`ImportReaper.java`'s header and `failStuckRuns`). So it is per
company, not instance-wide. Timing is the Java's: first pass 2 minutes after start, then every 5 minutes
(`@Scheduled(initialDelayString = "PT2M", fixedDelayString = "PT5M")`, `:96`), on `TimeProvider` with a
`PeriodicTimer`. The cutoff is `now − Tcms:Tracker:Imports:RunTimeout`. Each stranded run is failed by id in its own
unit of work, with `ABANDONED`'s sentence verbatim, and logged at warning per row with the run id only.

| Option | Verdict | Why |
|---|---|---|
| Quartz.NET or Hangfire | rejected | A second scheduler; neither gets a company except through `CompanyJobScope` (025 D36), as 027 D6 and 028 D4 decided |
| A `Tcms:Tracker:Imports:ReaperEnabled` switch, off in the test host | rejected | The Java has none. The harness host runs on a fake clock (`docs/agent-context/qa-api-dotnet.md`), so the timer never fires unless a test advances it; `ImportReaperTests` drives `IImportReaper.ReapOpenCompanyAsync` directly |
| `BackgroundService` + `PeriodicTimer` on `TimeProvider` over `ForEachCompanyAsync`; the per-company half is `IImportReaper.ReapOpenCompanyAsync`, returning the count | **chosen** | Inherits the per-company catch and `job.company` span (026 O2); the test drives the same half the Java test drives (`reapOpenCompany`) |

**D4 — The test host replaces every `IImportSource` with `FakeImportSource`, which stays in the test tree.** The
Java's `FakeImportSource` is a test bean that outranks the real sources through `Ordered`, so no import test dials a
real Jira (`ImportTestBase.java`'s header). It is not on the production classpath, unlike 029's tracker fake
(029 D4).

| Option | Verdict | Why |
|---|---|---|
| Port `Ordered` as an `Order` property on `IImportSource`, sorted by `ImportSources` | rejected | Adds a ranking to `src/` that exists only so a test can win it |
| A setting that registers a fake in `src/`, as 029 D4 | rejected | The Java keeps this fake out of main on purpose; no screen drives it |
| `ImportFixture`'s host calls `services.RemoveAll<IImportSource>()` and registers the one `FakeImportSource` instance | **chosen** | No test can reach a real source, which is stronger than winning a race; `ImportSources` keeps the Java's "first claiming the provider" rule unchanged |

Because the Java in compose has no fake, every import class is `DotnetOnly`. A case that never reaches a source
(the permission gate, a validation `400`, a private-host refusal) may be written `BothBackends` in the same class,
and Q3 names those in its `As built`.

**D5 — `ImportUrlGuard` keeps a copy of 029's `OutboundUrlGuard` rules, and the mirror test compares the two C#
regions.** `Tcms.Tracker` may not reference `Tcms.Integration` (025 D8), as `tracker.imports` may not import
`integration` in the Java (014 D-c). The Java guards the copy with `ImportUrlGuardMirrorsTheOutboundGuardTest`.

| Option | Verdict | Why |
|---|---|---|
| Move the rules into `Tcms.Http` and call them from both | rejected | Edits 029's landed guard and reverses the Java's recorded choice of two guards with two `AllowPrivateHosts` switches; a change for after cutover if wanted |
| Port the copy between `// ---- BEGIN MIRRORED FROM … ----` / `// ---- END MIRRORED … ----` markers, and port the test to read both `.cs` files (linked into the unit test output under `repo/`, the `RepositoryFiles` way) | **chosen** | One rule, computed. The regions are compared byte for byte. The non-empty check keeps `isPrivate`/`isLinkLocalAddress`'s C# counterparts as required substrings, and its line count is the C# region's own, because the Java's `hasLineCount(75)` counts Java lines. B7 records the number in `As built` |

The markers' exact text follows 029's block (029 D3: `// ---- BEGIN MIRRORED SOURCE ----`); D1 applies if 029
built them differently.

**D6 — The no-velocity rule reads the .NET source and the contract, with comments and descriptions stripped.** The
Java test reads `backend/src/main/java` (comments stripped) and `docs/specs/openapi.yaml` (`description:`,
`summary:`, `- name:` blocks and `#` lines stripped), and fails on `velocity`, case-insensitive. The frontend half,
`frontend/src/app/noVelocity.test.ts`, stays where it is.

| Option | Verdict | Why |
|---|---|---|
| Keep reading the Java tree | rejected | Guards code that the cutover deletes and says nothing about the .NET code that replaces it |
| `Tcms.ArchitectureTests/NoVelocityAnywhereTests`: every `*.cs` under `backend-dotnet/src/` (outside `bin/` and `obj/`, found from `ProjectGraph.FindRoot`), with `//`, `///` and `/* */` comments stripped, plus `../docs/specs/openapi.yaml` stripped as the Java strips it | **chosen** | The same rule over the code that will ship. Generated `*.g.cs` contract models are read too, which catches a velocity field arriving through the contract twice. The corpus floor stays the Java's `> 200` files; if B1 counts fewer, that is a dated `D<n>` with the count, never a lowered literal without one |

**D7 — `WorkItemMigrationTest` ports to `ScratchDatabase`, migrating to V2, seeding, then to V3, counted as the
superuser.** The Java starts its own containers to count `work_item` rows before V3 and `issue` rows after it,
because reading V3's `DO` block cannot find a project whose rows silently did not move (the test's header).

| Option | Verdict | Why |
|---|---|---|
| Drop it: the SQL is verbatim (025 D5) | rejected | The runner is not the same. DbUp with a transaction per script runs V3's `DO` block, not Flyway; a count is the only check that the .NET migrator moves every row |
| `PostgresFixture.CreateScratchDatabaseAsync` → `ScratchDatabase.MigrateTo(2)`, seed `work_item` as the superuser, `MigrateTo(3)`, count both sides with `SuperuserConnectionString` | **chosen** | The harness already migrates step by step with the product's own `TcmsMigrator` as `tcms_owner` (025 Q-task harness), so the migration clears the policy the way production does |

**D8 — `tracker` and `work` read other modules' tables through their SQL, and `issue_fact` has exactly one writer,
checked over the .NET source.** `IssueFactProjection` is "the only writer of `issue_fact`"
(`IssueFactProjection.java`'s header), and `IssueFactProjectionTest.nothingOutsideTrackerWritesIssueFact` greps the
Java main tree for a second one. The .NET test reads every `*.cs` under `backend-dotnet/src/` and fails on an
`INSERT INTO issue_fact`, `UPDATE issue_fact` or `DELETE FROM issue_fact` outside `src/Tcms.Tracker/`. It runs over
the files linked into the integration test output (the `RepositoryFiles` way), because the class also drives the
database. Reads of `execution_fact`, cases, executions, reviews and doc links stay native SQL with the text kept, as
027 D5 and 028 D8 decided for the same shape. `Tcms.Tracker` and `Tcms.Work` reference no module project.

**D9 — The registration methods are `AddTcmsTracker()` and `AddTcmsWork()` (B1, 2026-12-19; 028 D9, 029 D9).**
Reading 1: `AddTracker()` / `AddWork()`, as this plan wrote them. Reading 2, **chosen**: every module's is
`AddTcms<Module>()`.

**D10 — Each module gates through its own internal `ProjectScope` over `IProjectAccess`, not `RequirePermission` (B1,
2026-12-19; 028 D10, 029 D10).** Reading 1: §5, 026's `RequirePermission` and project write gate. `RequirePermission`'s
`403` names the permission key, and it turns a bodiless `404` on an unreachable project into a `403`; `Tcms.Project`'s
`ProjectGate` is internal. Reading 2, **chosen**: neither Java module has a `@PreAuthorize`; their services ask
`ProjectService` (`writeGranted` 18, `readVisible` 13, `readGranted` 9). B2 creates `Tcms.Tracker/ProjectScope.cs` and B9
`Tcms.Work/ProjectScope.cs`, shaped like `Tcms.Documentation/ProjectScope.cs`. A `403` carries what the Java controller
sends and nothing more.

**D11 — `Awaits-030` is on 4 tests, not none (B1, 2026-12-19; 029 `Status:`).** Reading 1: §1 and §2, the expected list
is empty. Reading 2, **chosen**: `Identity/MeAssistantsTests` (the two `TheCap_*` issue tests) and
`Identity/ProjectMemberEndpointTests` (the two `Agreement_*` tests) carry it. Their `IssueClient` reads
`GET /projects/{projectId}/workflow` (B3) before it files an issue (B2), so all four turn green in B3. The check
"`grep -rln 'Awaits-030'` prints nothing" cannot pass, because both files' doc comments and the built DLLs name the
category; it is `grep -rn 'Category("Awaits-030")' backend-dotnet/tests --include='*.cs'`. Q1 removes the four
attributes and edits no comment.

**D12 — G1 expects 68 stubs (B1, 2026-12-19).** 029 left 116 of 310 stubbed (194 ported), read again at B1. This plan
ports 48.

**D13 — The mirrored block is 029's, markers included (B1, 2026-12-19).** Reading 1: D5, markers of the form
`BEGIN MIRRORED FROM …`. Reading 2, **chosen**: `src/Tcms.Integration/OutboundUrlGuard.cs` lines 41–121, between
`// ---- BEGIN MIRRORED SOURCE ----` and `// ---- END MIRRORED SOURCE ----`; B7's copy uses the same two lines.

**D14 — G1's coverage base is the merge of 029, `bedd3559` (B1, 2026-12-19; 027 D30, 028 D12, 029 D12).** Reading 1: the
commit that added this plan file, which predates 027–029 and so lists their files too. Reading 2, **chosen**:
`git diff --name-only --diff-filter=d bedd3559 HEAD -- backend-dotnet/src`.

**D15 — Harness facts for the `Q` tasks (B1, 2026-12-19; 029 D13, D17, D36).** (1) A test of an anonymous caller's `401`
passes on the .NET stub, because deny-by-default answers before the `501`: keep it and count it apart. (2) Seeds are
`Harness/Seed` partials, one `Seed.<Area>.cs` per area, which pool. `Seed.Tracker.cs` is already 029's (integration's
tracker bindings), so Q1's fixture is `Seed.Issue.cs`. (3) `Harness/Clients/IssueClient.cs` exists (026): extend it.
(4) The shared .NET host's clock is frozen: a test waiting for a delivery dispatches for itself (029 D17), and an order
by time needs an id tie-break in `src/`.

**D16 — Q1's greens on .NET are 31, not the schema classes and the `401`s alone (Q1, 2026-12-19).** Reading 1: task Q1,
every other test red. Reading 2, **chosen**: 15 anonymous `401`s (D15), 9 `WorkflowSeedTests`, 5
`WorkItemMigrationTests`, and two that reach only what already works: the `reviewEnabledIssue` round-trip (026's
settings operations) and D8's only-writer check (no writer exists yet; it also asserts at most one writer and more than
200 sources read). Also: `WorkflowSeedTests` sweeps the projects it seeds, not every project of the shared database,
where other fixtures rename and remove statuses. Added beyond the Java: the anonymous `401`s, and one test that an
assigned create replayed records `work.item_assigned` once and `tracker.issues_changed`.

**D17 — Two close-guard tests wait past B3 (Q1, 2026-12-19).** Reading 1: task B3, every `AgentCloseRefusalTests` passes.
Reading 2, **chosen**: `Should_DropDoneFromTheBoardCardForTheAssigneeOnly_…` reads `listBoards` (B4) and `getBoardCards`
(B5), and `Should_DropDoneFromThePersonalBoardCard_…` reads `getBoard` (B9), so each turns green in B5 and B9. The B3–B8
prompt blocks exclude them by name until then.

**D18 — D11's grep prints one doc-comment line (Q1, 2026-12-19).** Reading 1: task Q1, the grep prints nothing. Reading 2,
**chosen**: `Identity/ProjectMemberEndpointTests.cs:18` names `[Category("Awaits-030")]` in its remarks, and D11 says to
edit no comment. No attribute remains.

**D19 — Q2's greens on .NET are 42, not `BoardSchemaTests` alone (Q2, 2026-12-19).** Reading 1: task Q2, every test red
except `BoardSchemaTests`. Reading 2, **chosen**: also 26 anonymous `401`s (D15; 15 board, label, card, backlog and rank
operations, 11 release and verification ones, none of them in the Java) and `RankServiceTests`'
`Should_AlreadyBeRankedAtTheEnd_When_AnIssueIsNew`, which reaches only V5's trigger. `BoardSchemaTests` is 15.

**D20 — Where Q2's port says something differently from the Java (Q2, 2026-12-19).** (1) `GateResult` is internal to
`Tcms.Project`, so the services answer a public `TrackerGate<T>` of `Tcms.Tracker`'s own. (2) The Java
`WorkflowService#replace` takes a `WorkflowView` whose new status has a null id; the generated `IssueStatusRef.Id` is not
nullable, so `ReplaceAsync` takes `WorkflowSubmission`. (3) `publishIsIdempotent`. Reading 1: port it as written.
Reading 2, **chosen**: the shared .NET clock is frozen (D15), so two stamps are equal even from a publish that restamps;
the port moves `released_at` back a day between the two publishes and asserts the second answers the moved value.

**D21 — Q3's greens on .NET are 8, and the preview snapshot is one company's (Q3, 2026-12-19).** Reading 1: task Q3, every
test red. Reading 2, **chosen**: 7 anonymous `401`s (D15; none in the Java) and
`Should_SeeAWrite_When_TheSnapshotIsTakenAroundOne`, the control that proves the "wrote nothing" snapshot can see a write.
The snapshot hashes every `company_id` table for the test's own company, not whole tables as the Java did: the database is
shared with fixtures running beside it.

**D22 — A private-host refusal names the target's own setting (Q3, 2026-12-19).** Reading 1: port the Java's assertion, the
detail names `tcms.tracker.imports.allow-private-hosts`. Reading 2, **chosen**: that is what Java is asked; .NET is asked
for `Tcms:Tracker:Imports:AllowPrivateHosts`, the key its operator sets (029's refusal names
`Tcms:Integration:Outbound:AllowPrivateHosts` the same way). B7 writes that key into the sentence.

## Open questions

None.

## 6. Tasks

### B1 — `Tcms.Tracker`, `Tcms.Work`, their tables, their unit test projects and the no-velocity rule

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `src/Tcms.Tracker` and `src/Tcms.Work` exist with `AddTracker()` and `AddWork()` called by
`TcmsApp`, each registering its assembly as a model module; each `.csproj` references only foundation projects. The
17 tables of §1 are scaffolded into each project's `Persistence/` by `tools/scaffold.sh`. `issue_link` maps to
`VerificationLink` and `derived_item_annotation` to `CardAnnotation` through `TcmsPluralizer.JavaNames`.
`tests/Tcms.Tracker.UnitTests` and `tests/Tcms.Work.UnitTests` exist in `Tcms.slnx`, each with a registration test.
`Tcms.ArchitectureTests/NoVelocityAnywhereTests` holds D6's rule and passes. `SchemaModelTests` (025 Q2) and
`Tcms.ArchitectureTests` stay green.
**Depends on:** — (029 filed; D1).
**Budget:** ~110k — floor 25k, `be-dotnet` skills 8k, 029 Status and Decisions 6k, plan §1 §3 §5 D1 D6 5k,
`be-dotnet.md` "Entities", `tools/scaffold.sh`, `TcmsPluralizer.cs`, `ModuleRules.cs`, `ProjectGraph.cs` 6k, the 17
Java entities read for names and lock boundaries (1,317 lines) 15k, `NoVelocityAnywhereTest` 2k, scaffold output
read-back 10k, project and test files 12k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test
tests/Tcms.Work.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, from the
repo root `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- Read 029's `Status:` and `Decisions` first (D1). Record every difference from this plan as a dated `D<n>`, and
  rewrite the affected blocks below in place.
- `tools/scaffold.sh Tracker board board_column board_column_status import_dropped_field import_run issue
  issue_comment issue_doc_link issue_label issue_label_assignment issue_link issue_status issue_transition
  issue_type issue_watcher release`; `tools/scaffold.sh Work derived_item_annotation`.
- `TcmsPluralizer.JavaNames` gains `issue_link` → `VerificationLink` and `derived_item_annotation` →
  `CardAnnotation` (025 D29), as EF's candidate-name keys the map already uses. Read the scaffold output for every
  other name, and add a row wherever EF's singular differs from the Java entity name.
- `Issue`, `Board`, `Release` keep the template's concurrency token; no other table has `lock_version` (§5).
- Ledger: the 17 entity rows → `scaffolded` with their `dotnet_type`; the six composite-key id classes → `dropped`
  ("EF composite key"); `com.tcms.architecture.NoVelocityAnywhereTest` → `ported` to `NoVelocityAnywhereTests`.
- **Not in B1:** any behaviour on the entities, any endpoint (B2–B9).
- **As built (2026-12-19):** registration is `AddTcmsTracker()` / `AddTcmsWork()` (D9), in `TcmsApp.cs` after
  `AddTcmsIntegration`. `tools/scaffold.sh` wrote 16 classes to `src/Tcms.Tracker/Persistence/` and `CardAnnotation` to
  `src/Tcms.Work/Persistence/`, all `ICompanyOwned`; `TcmsPluralizer.cs` gained only the two planned rows, and every
  other name is the Java's. Concurrency tokens: `Board`, `Issue`, `Release` only. The database keys
  `board_column_status` and `issue_label_assignment` on `(company_id, …)`, so their EF keys have three parts where the
  Java id classes have two. Also edited: `ModuleRules.Declarations` (two rows), `TcmsModelTests` (17 tables, twice),
  `Tcms.slnx`. Ledger: 17 rows `scaffolded`, 6 `dropped`; the `NoVelocityAnywhereTest` row was `dropped` with "plan 030
  ports it", not `pending` as §1 says, and is now `ported`. The corpus is over 1,000 `.cs` files, so D6's floor stands.
  Gate: build 0 warnings, `format --verify-no-changes` exit 0, `ArchitectureTests` 52/52, `Tracker.UnitTests` 23/23,
  `Work.UnitTests` 3/3, `Schema` 85/85, `check.py` ok; also `Server.UnitTests` 66/66 and `stubbed 116 of 310`. The new
  velocity test named a planted `TeamVelocity` file, and the registration and mapping tests failed with
  `RegisterModule` removed. Unverified: no query has run against the 17 mappings beyond `SchemaModelTests`.

### Q1 — Issues, workflow, transitions, comments, doc links and the agent, proven against Java; `Awaits-030` removed

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Tracker/`, the intent of `IssueEndpointTest`,
`TransitionEndpointTest`, `WorkflowEndpointTest`, `CommentEndpointTest`, `AgentCloseRefusalTest`,
`AgentContextScopeTest`, `IssueDocLinkTest`, `IssueFactProjectionTest`, `WorkflowSeedTest` and
`WorkItemMigrationTest` is ported, one .NET class per Java class, each citing it. The `BothBackends` tests pass
against the Java backend in compose. Against .NET every new test is red on `501` or `NotImplementedException` and
nothing else, except `WorkflowSeedTests` and `WorkItemMigrationTests` (schema tests, green on .NET). `grep -rln
'Awaits-030' backend-dotnet/tests` prints nothing; any test it found has its category removed and is named in
`As built` with the `B` task that turns it green.
**Depends on:** B1 (the entities the seeds use; same solution).
**Budget:** ~150k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 §5 D7 D8 4k, the 11 Java classes (2,899 lines) 34k,
the harness (`Seed.cs`, `SessionTokenProvider.cs`, `ApiClient.cs`, `BothBackendsTest.cs`, `DotnetOnlyTest.cs`,
`ScratchDatabase.cs`, `OutboxProbe.cs`, `RepositoryFiles.cs`) 9k, the `Awaits-030` grep 1k, ~14 files written 26k, two
runs' read-back 8k, churn ×1.2 — at the edge; if it runs over, `AgentCloseRefusalTest` and `AgentContextScopeTest`
move to a Q1b before Q2, recorded in Decisions
**Gate: own tests** — from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in `backend-dotnet/`: `dotnet build Tcms.slnx`;
`TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Tracker.&TestCategory=BothBackends"` (all pass); `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~.Tracker."` (red only for the recorded reasons, counted from the TRX;
`WorkflowSeedTests` and `WorkItemMigrationTests` green); `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"` (green); `docker compose down` (`-v`
only if this session created `.env`). Do not run the unfiltered suite.

- Extend `Harness/Seed.cs` with `TrackerEndpointTestBase`'s fixture where 026–029 have not: a company, an active
  user, a membership, a project grant, and a project seeded through `tcms_seed_project_defaults` (its eleven
  statuses, six types and three boards), as `tcms_owner` with the company set on each insert. Q2 and Q3 reuse it.
  The fixture's ledger row → `ported` to `Seed`.
- Typed clients for the issue, workflow, transition, comment, watcher, doc-link and agent-context operations on
  `ApiClient`, over the generated contract models (`Tcms.Http.Contract.*`).
- `IssueFactProjectionTests` (DotnetOnly) drives `IIssueFactProjection`, and `IssueDocLinkTests`' projection half
  drives `IDocLinkProjection`. Declare both in `src/Tcms.Tracker` with `Pending*` implementations throwing
  `NotImplementedException("B3")`, registered by `AddTracker()`. Its source-text test is D8's, over files linked
  into the test output under `repo/`.
- `WorkItemMigrationTests` follows D7 on `ScratchDatabase`; seed and count as the superuser.
- Issue creation, `Idempotency-Key` replays and `work.item_assigned` are asserted as recorded outbox rows
  (`OutboxProbe`), never their delivery (§3).
- Ledger: each Java test class → `ported` to its .NET class.
- **Not in Q1:** making any test green (B2, B3).
- **As built (2026-12-19):** 126 tests in `backend-dotnet/tests/Tcms.IntegrationTests/Tracker/`, ten classes
  (`IssueDocLinkTests` is three nested fixtures: `Endpoints`, `Projection`, `Anonymous`). Java in compose:
  `.Tracker.&TestCategory=BothBackends` 98/98. .NET: `.Tracker.` 95 red, every one on a `501`, and 31 green (D16). None
  is red on `NotImplementedException` yet: each projection test stops at its first create's `501`. Also: build 0
  warnings, `dotnet format` clean, `Tenancy|Schema|Ops` 173/173, `Tcms.ArchitectureTests` 52/52, `check.py` ok, 11
  ledger rows `ported`.
  Green from B3 (ex-`Awaits-030`, 4/4 on Java, red on `getProjectWorkflow`'s `501` on .NET):
  `TheCap_Should_RefuseTheTokenAndAllowTheOwner_When_ATestLeadsAssistantDeletesAnIssue`,
  `TheCap_Should_AttributeTheActToThePersonViaTheAssistant_When_TheTokenFilesAnIssue`,
  `Agreement_Should_AcceptEveryListedMemberAsAnAssignee_When_AnIssueIsCreated`,
  `Agreement_Should_RefuseAnAssignee_When_TheyAreAbsentFromTheList`.
  Added in `src/Tcms.Tracker`: `IIssueFactProjection`, `IDocLinkProjection` (`Task<int> RefreshAsync`) and their
  `Pending/` stubs (`"B3"`), registered by `AddTcmsTracker()`.
  Harness: `Seed.Issue.cs`, `TrackerProbe`, `HostSession`, `IssueBodies`, `IssueFlow`, `CloseGuardFlow`,
  `TrackerProjections`, `WorkflowEdits`, clients `IssueClient` (extended), `WorkflowClient`, `BoardClient`;
  `RepositoryFiles.FilesUnder/WritersOfAsync` over `src/**/*.cs` linked under `repo/backend-dotnet/src/`.
  **Unverified:** what follows each test's first `501` is proven on Java only, and the `DotnetOnly` projection tests
  (`IssueFactProjectionTests`' eight, `IssueDocLinkTests.Projection`'s five) are ported by reading: no backend has run
  their assertions.

### Q2 — Boards, columns, labels, cards, ranks and releases, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Tracker/`, the intent of `BoardConfigEndpointTest`,
`BoardConfigServiceTest`, `StatusClaimTest`, `BoardCoverageTest`, `BoardSchemaTest`, `BoardCardServiceTest`,
`BoardMoveServiceTest`, `RankServiceTest`, `ReleaseEndpointTest` and `ReleaseReadinessTest` is ported, each citing
its Java class. The service-driven classes are `DotnetOnly` over `IWorkflowService` and `ITransitionService`
(`Pending*`, `NotImplementedException("B3")`), `IBoardConfigService`, `IBoardCoverageService` and `ILabelService`
(`"B4"`), `IBoardCardService`, `IBoardMoveService` and `IRankService` (`"B5"`), `IReleaseService`,
`IReadinessService` and `IVerificationService` (`"B6"`), declared in `src/Tcms.Tracker`. The `BothBackends` tests pass
against Java. On .NET every test is red on `501`/`NotImplementedException` and nothing else, except
`BoardSchemaTests` (green).
**Depends on:** Q1 (the tracker seed and clients; same test project).
**Budget:** ~150k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 3k, the 10 Java classes (2,991 lines) 34k, the
Java service signatures and their outcome records for the 11 interfaces 8k, Q1's harness changes 4k, ~16 files
written 28k, runs 8k, churn ×1.2 — at the edge; if it runs over, `ReleaseEndpointTest` and `ReleaseReadinessTest`
move to a Q2b before Q3, recorded in Decisions
**Gate: own tests** — the Q1 gate's commands, with `FullyQualifiedName~.Tracker.&TestCategory=BothBackends` on java
and `FullyQualifiedName~BoardConfigEndpoint|FullyQualifiedName~BoardConfigService|FullyQualifiedName~StatusClaim|FullyQualifiedName~BoardCoverage|FullyQualifiedName~BoardSchema|FullyQualifiedName~BoardCardService|FullyQualifiedName~BoardMoveService|FullyQualifiedName~RankService|FullyQualifiedName~ReleaseEndpoint|FullyQualifiedName~ReleaseReadiness`
on dotnet (red for the right reason; `BoardSchema` green), plus Q1's dotnet filter (unchanged counts). Do not run
the unfiltered suite.

- Each interface holds only the members the Java test calls, with the Java's `Outcome` records and views; an
  outcome that maps to a contract schema uses the generated model.
- `ReleaseReadinessTests` writes `execution_fact` rows directly as the Java does (`ReleaseReadinessTest.java:447-480`),
  so it awaits nothing from 031.
- Rank and move assertions are the Java test's literals (rank strings, the order returned, the refusal sentences);
  never derived.
- **Not in Q2:** making any test green (B3–B6).
- **As built (2026-12-19):** 123 tests in `backend-dotnet/tests/Tcms.IntegrationTests/Tracker/`, ten classes named as
  the Java's with `Tests`; no Q2b. Java in compose: `.Tracker.&TestCategory=BothBackends` 142/142 (Q1's 98 and 44 new).
  .NET, Q2's filter: 81 red, each on a `501` or `NotImplementedException("B3"|"B4"|"B5"|"B6")`, and 42 green (D19).
  Q1's counts unchanged inside `.Tracker.` (95 red, 31 green; 176 and 73 with Q2's). Also: build 0 warnings,
  `dotnet format` clean, `Tenancy|Schema|Ops` 188/188 (`BoardSchemaTests` joins it), `Tcms.ArchitectureTests` 52/52,
  `check.py --module tracker` ok, 11 ledger rows `ported`.
  Declared, registered by `AddTcmsTracker()` with one stub each in `src/Tcms.Tracker/Pending/`: `IWorkflowService`,
  `ITransitionService`, `TrackerGate<T>` (root); `Boards/` `IBoardConfigService`, `IBoardCoverageService`,
  `ILabelService`, `IBoardCardService` (`BoardCardFilter`), `IBoardMoveService`, `IRankService`; `Releases/`
  `IReleaseService` (list, create, publish), `IReadinessService`, `IVerificationService`. Each takes the caller's
  `userId`.
  Harness: `Seed.Board.cs`, `IssueRows`, `TrackerServices`, `TrackerAnswers`, `BoardFlow`, `RankFlow`, `ReleaseFlow`,
  `BoardInputs`, `BoardSchemaRows`, `TrackerProbe` (extended), clients `BoardClient` (extended) and `ReleaseClient`,
  `RoleIds.ProjectManager`.
  **Unverified:** what follows each service-driven test's first service call is ported by reading; no backend has run
  those assertions. Their SQL seeds and probe reads ran once, in a throwaway test.

### Q3 — Imports and the work board, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Tracker/`, the intent of `ImportSourceProjectsEndpointTest`,
`ImportPreviewWritesNothingTest`, `ImportRunEndpointTest`, `ImportWriterTest`, `ImportReportMatchesPreviewTest` and
`ImportReaperTest` is ported over `Harness/FakeImportSource` (implementing `IImportSource`, declared in
`src/Tcms.Tracker` with the Java `ImportSource`'s members and source records) and `Harness/ImportFixture` (a host
with every `IImportSource` replaced by the fake, D4). In `tests/Tcms.IntegrationTests/Work/`, the intent of
`BoardEndpointTest` (its 8 nested classes as nested NUnit fixtures with the Java names) and `BoardCompositionTest`
is ported. `ImportReaperTests` drives `IImportReaper.ReapOpenCompanyAsync` (`PendingImportReaper`,
`NotImplementedException("B8")`). The `BothBackends` tests pass against Java; on .NET every test is red on
`501`/`NotImplementedException` and nothing else.
**Depends on:** Q2 (same test project).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 D2–D4 4k, the 8 Java classes plus `ImportTestBase`
and `FakeImportSource` (2,662 lines) 30k, `ImportSource` and its records 3k, Q1's seed 3k, ~13 files written 26k, runs
8k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands, with `(FullyQualifiedName~.Tracker.Import|FullyQualifiedName~.Work.)&TestCategory=BothBackends`
on java and `FullyQualifiedName~.Tracker.Import|FullyQualifiedName~.Work.` on dotnet (red for the right reason), plus
Q1's and Q2's dotnet filters (unchanged counts). Do not run the unfiltered suite.

- `FakeImportSource` keeps the Java's switches (`failAfter`, `rejecting(status)`, page size, extra statuses) and a
  `Reset()` called from every `[SetUp]` that uses it.
- `ImportFixture.AwaitTerminalAsync` polls `GET /imports/{importRunId}` until the run leaves `RUNNING`, with the
  Java's 20-second deadline (`ImportTestBase.java`'s `awaitTerminal`). It is what a client does, never a reach into
  the runner.
- Work-board tests seed issues, executions, reviews and quarantined cases by SQL through `Seed`, on both targets
  alike; nested fixtures share no ids or slugs (`TrackerEndpointTestBase.java`'s header).
- **Not in Q3:** making any test green (B7, B8, B9).

**As built (2026-12-19):**
- `src/Tcms.Tracker/Imports/`: `IImportSource` (the Java's four members, taking the contract's `ImportConnection` and
  `ImportProvider`), the eight `Source*` records, `ImportSourceUnavailableException`, `IImportReaper`.
  `Pending/PendingImportSource` (`"B7"`) and `PendingImportReaper` (`"B8"`), registered in `AddTcmsTracker()`.
- Tests: the six import classes (24 Java cases and 5 added anonymous `401`s); `Work/BoardEndpointTests` (the Java's 54
  in 8 nested fixtures and 2 added `401`s); `Work/BoardCompositionTests` (8).
- `BothBackends` in the import classes, all in `ImportSourceProjectsEndpointTests+Refusals`: the engineer's `403`, the
  plain-`http` `400`, the private-host `400` and the five `401`s. Everything else there is `DotnetOnly`.
- Proven: Java 72/72. .NET 93 = 85 red (83 on `501`, 2 on `NotImplementedException: B8`), 8 green (D21). Q1's 249 =
  176 red, 73 green (`.Tracker.` now needs `&FullyQualifiedName!~.Tracker.Import` to count them); Q2's 123 = 81 red,
  42 green; `Tenancy|Schema|Ops` 188 green; `Tcms.ArchitectureTests` 52; build 0 warnings; format clean.
- Ledger: 29 rows `ported` (the test classes, `ImportTestBase`, `FakeImportSource`, and the source types now in `src/`);
  `check.py` green for `tracker` and `work`.
- **Unverified:** what follows the first `501` in an import test (the poller, the report assertions) is ported by
  reading. The probe SQL, the fake and the fixture's single-source wiring were checked once by a throwaway test, then
  deleted.
- **Not cleaned up:** auto mode refused `docker compose down`, so the stack was stopped (`docker compose stop`) and its
  containers and volumes remain. The `.env` this task created is deleted.

### B2 — Issues: create, read, list, update, delete and search

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `IssueEndpointTests` pass on .NET, except tests red on a B3–B9 operation's `501` (each named in
`As built`). The six B2 operations of §3 are ported and off the stub table. Issue keys come from `IDisplayKeys`. A
create honours `Idempotency-Key` (`MaxIdempotencyKey = 200`). A write records the coalesced `tracker.issues_changed`,
and a change of assignee records `work.item_assigned` with `IssueAssignedEvent`'s member names. A delete is soft.
`Issue` answers `409` on a stale `lockVersion`. `Tcms.Tracker.UnitTests` ports `CompletionTest`, `EpicStatusTest`,
`IssueAssignedPayloadTest` and `IssueEditTest`. The B2 signals are emitted.
**Depends on:** Q3 (every `Q` test exists; same solution).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §4 §5 4k, the Java (~1,720
lines: `IssueService` 589, `Issue` 295, `IssueEdit`, `IssueController`, `IssueSearchService`, `IssueSearchController`,
`IssueRepository`, `IssueType`, `IssueStatus`, `Completion`, `AcceptanceCriteria`, `EpicStatus`, `TrackerPeople`, the
views, inputs and enums, `IssueAssignedEvent`) 24k, the four unit tests 3k, Q1's `IssueEndpointTests` 5k, 028's
`IdempotencyKeyCapTests` 2k, ~22 files written 38k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap|FullyQualifiedName~ContractRouteTable"`, `dotnet test
tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Tracker.IssueEndpointTests&TestCategory!~Awaits"`, B1's gate projects, the coverage floor over
the files B2 touched, `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `IssueRepository`'s five JPQL queries (`findExistingKeys`, `findReplay`, `findFiltered`, `reassignStatus`,
  `reassignBlockedOrigin`; `IssueRepository.java:74-168`) port as LINQ; the two `reassign*` updates as
  `ExecuteUpdateAsync`, never read-then-write.
- `announceAssignment` records only when the assignee changes to someone (`IssueService.java:601-605`), one event
  per issue, not coalesced.
- `IssueAssignedEvent`'s JSON member names (`eventId`, `itemId`, `title`, `projectId`, `assigneeId`) are what 029's
  `ItemAssignedNotifier` reads; D1 applies if 029's `Status:` names them differently.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** workflow, transitions, comments, watchers, doc links, the agent context (B3).

### B3 — Workflow, transitions, comments, watchers, doc links, the issue fact and the agent context

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `TransitionEndpointTests`, `WorkflowEndpointTests`, `CommentEndpointTests`,
`AgentCloseRefusalTests`, `AgentContextScopeTests`, `IssueDocLinkTests` and `IssueFactProjectionTests` pass on .NET,
and so do B2's tests that were red on a B3 operation. The nine B3 operations of §3 are ported and off the stub table.
`IWorkflowService`, `ITransitionService`, `IIssueFactProjection` and `IDocLinkProjection` are real (their `Pending*`
deleted). `IssueFactOnIssuesChanged` handles `tracker.issues_changed`, and `DocLinkRefreshOnLinksChanged` handles
`documentation.links_changed`. The B3 signals are emitted.
**Depends on:** B2 (`Issue`, `IssueEndpoints`; same solution).
**Budget:** ~135k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 D8 4k, the Java (~1,360 lines: `WorkflowService`,
`WorkflowController`, `TransitionService`, `TransitionController`, `IssueTransition`, `CommentService`,
`IssueComment`, `CommentController`, `WatcherService`, `IssueWatcher`, `WatcherController`, `IssueDocLink`,
`IssueDocLinkFacts`, `DocLinkService`, `DocLinkController`, `DocLinkProjection`, `DocLinkRefreshOnLinksChanged`,
`IssueFactProjection`, `IssueFactOnIssuesChanged`, `agent/` 94) 20k, Q1's seven bound classes 8k, 029's doc-link
tables and `DocLinksChanged` producers 3k, ~22 files written 36k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~TransitionEndpoint|FullyQualifiedName~WorkflowEndpoint|FullyQualifiedName~CommentEndpoint|FullyQualifiedName~AgentCloseRefusal|FullyQualifiedName~AgentContextScope|FullyQualifiedName~IssueDocLink|FullyQualifiedName~IssueFactProjection)&TestCategory!~Awaits"`,
B2's integration filter (green), the coverage floor over the files B3 touched, `uv run scripts/dotnet-port/check.py`.
Do not run the unfiltered suite.

- `IssueFactProjection#refresh` (`IssueFactProjection.java:153`) and `IssueDocLinkFacts#refreshIssueDocLinks`
  (`:122`, `:124`) are native SQL kept verbatim (D8). The projection is a whole-company upsert; `done_at` survives a
  reopen; a deleted issue is mirrored, not removed (`IssueFactProjectionTest`'s names).
- The review-to-close refusal (`TransitionService.Outcome.CloseRefused`) reads 026's review settings: off by
  default, refused for the assignee, allowed for a second person (`AgentCloseRefusalTest`'s display name).
- Workflow edits refuse a status in use, two blocking statuses and removing the last done status with the Java's
  sentences (`WorkflowService.java:85-113`).
- Both handlers read nothing from the message (coalesced events carry no payload) and are idempotent under
  at-least-once delivery.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B3:** boards and labels (B4).

### B4 — Board configuration, the status claim, coverage and labels

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `BoardConfigEndpointTests`, `BoardConfigServiceTests`, `StatusClaimTests`, `BoardCoverageTests`
and `BoardSchemaTests` pass on .NET. The eleven B4 operations of §3 are ported and off the stub table.
`IBoardConfigService`, `IBoardCoverageService` and `ILabelService` are real. `Board` answers `409` on a stale
`lockVersion`. The B4 span is emitted.
**Depends on:** B3 (`IWorkflowService`; same solution).
**Budget:** ~115k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 3k, the Java (~1,060 lines:
`BoardConfigService` 292, `BoardConfigController`, `BoardCoverageService`, `LabelService`, `LabelController`,
`Board`, `BoardColumn`, `BoardColumnStatus`, `IssueLabel`, `IssueLabelAssignment`, the repositories with
`BoardRepository#maxPositionOf`, the views and `SwimlaneBy`) 15k, Q2's five bound classes 6k, ~16 files written 30k,
runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~BoardConfigEndpoint|FullyQualifiedName~BoardConfigService|FullyQualifiedName~StatusClaim|FullyQualifiedName~BoardCoverage|FullyQualifiedName~BoardSchema)&TestCategory!~Awaits"`,
B2's and B3's integration filters (green), the coverage floor over the files B4 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- One status is claimed by one column per board; a status added later lands where its neighbour already is
  (`StatusClaimTest`'s display name). The database enforces the claim (`BoardSchemaTest`); answer the Java's
  `Unprocessable` outcome, never a raw constraint violation.
- `PUT /issues/{key}/labels` replaces the whole set, as `LabelService.Outcome.Replaced` does.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** cards, moves, backlog, ranks (B5).

### B5 — Cards, moves, the backlog and ranks

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `BoardCardServiceTests`, `BoardMoveServiceTests` and `RankServiceTests` pass on .NET. The four
B5 operations of §3 are ported and off the stub table. `IBoardCardService`, `IBoardMoveService` and `IRankService` are
real. A card move goes through the same transition rules as `POST /issues/{key}/transitions`. The B5 signals are
emitted.
**Depends on:** B4 (`IBoardConfigService`, `ILabelService`; same solution).
**Budget:** ~115k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 3k, the Java (~1,060 lines: `BoardCardService`
574, `BoardCardController`, `BoardMoveService`, `RankService` with its two native queries, `RankController`,
`BacklogController`, the views) 16k, V5's rank column and its midpoint function 3k, Q2's three bound classes 6k, ~12
files written 28k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~BoardCardService|FullyQualifiedName~BoardMoveService|FullyQualifiedName~RankService)&TestCategory!~Awaits"`,
B2–B4's integration filters (green), the coverage floor over the files B5 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `RankService#adjacentRank` and `#rebalance` (`RankService.java:218`, `:242`) are native SQL kept verbatim; a
  midpoint insert never rewrites its neighbours.
- A move refuses what a transition refuses (`BoardMoveService.Outcome`: `NotAllowed`, `BlockingFromDone`,
  `CloseRefused`), with the same sentences; it calls B3's `ITransitionService` rule, never a copy of it.
- WIP breaches are reported, not refused (`WipBreachView`), as the Java does.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B5:** releases (B6).

### B6 — Releases, readiness, the roadmap and case verification

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `ReleaseEndpointTests` and `ReleaseReadinessTests` pass on .NET. The eleven B6 operations of §3
are ported and off the stub table. `IReleaseService`, `IReadinessService` and `IVerificationService` are real.
`Release` answers `409` on a stale `lockVersion`. `Tcms.Tracker.UnitTests` ports `ReleaseSortOrderTest` against
`Tcms.Http.ReleaseSortKey`. The B6 signals are emitted.
**Depends on:** B5 (same solution).
**Budget:** ~125k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 D8 3k, the Java (~1,330 lines: `ReadinessService`
298, `ReleaseService`, `ReleaseFacts`, `VerificationService`, `Release`, `ReleaseController`, `RoadmapService`,
`VerificationController`, `LinkedCaseFacts`, `VerificationLink`, `ReadinessController`, the views; 9 native queries)
19k, Q2's two classes 5k, ~20 files written 34k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ReleaseEndpoint|FullyQualifiedName~ReleaseReadiness)&TestCategory!~Awaits"`, B2–B5's
integration filters (green), the coverage floor over the files B6 touched, `uv run scripts/dotnet-port/check.py`. Do
not run the unfiltered suite.

- `ReadinessService` (`:377`, `:398`, `:422`), `ReleaseFacts` (`:170`, `:187`, `:205`, `:222`), `RoadmapService#epicsOf`
  (`:126`) and `VerificationService#issueRefsOf` (`:205`) are native SQL kept verbatim with their `file:line` (D8).
  `ReleaseFacts` reads `execution_fact`, which exists whether or not 031 has landed.
- "Scope added after creation" reads `issue_fact.release_assigned_at` (B3's projection), never `issue.updated_at`
  (`IssueFactProjection.java`'s header).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B6:** imports (B7, B8).

### B7 — Import sources, the import client, the URL guard and the preview

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `ImportSourceProjectsEndpointTests` and `ImportPreviewWritesNothingTests` pass on .NET.
`POST /imports/source-projects` and `POST /imports/preview` are ported and off the stub table (the first file of
`ImportEndpoints`). `JiraImportSource` and `AzureDevOpsImportSource` implement `IImportSource` over the named import
client, behind `ImportUrlGuard` (D5). `Tcms.Tracker.UnitTests` ports `JiraImportSourceTest`,
`AzureDevOpsImportSourceTest`, `ImportUrlGuardTest`, `ImportUrlGuardMirrorsTheOutboundGuardTest` and
`DroppedFieldsTest`. The B7 signals are emitted.
**Depends on:** B6 (same solution).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k + `dotnet-api.md` `dotnet-config.md` 3k, plan §3 §4 §5 D4 D5 4k,
the Java (~1,290 lines: `AzureDevOpsImportSource` 355, `JiraImportSource` 299, `ImportPreviewService` 231,
`ImportUrlGuard`, `ImportHttp`, `DroppedFields`, `ImportSources`, `ImportSites`, the two exceptions, `ImportProperties`,
the source and preview records, `ImportController`'s preview half) 18k, the five unit tests (738 lines) 9k, 029's
`OutboundUrlGuard` block and its named-client and stub-handler pattern 4k, Q3's two classes 3k, ~24 files written
38k, runs 6k, churn ×1.2 — at the edge; if it runs over, `AzureDevOpsImportSource` and its test move to a B7b before
B8, recorded in Decisions
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ConfigConvention"`,
`dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ImportSourceProjectsEndpoint|FullyQualifiedName~ImportPreviewWritesNothing)&TestCategory!~Awaits"`,
B2–B6's integration filters (green), the coverage floor over the files B7 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- The two source tests port `MockRestServiceServer` fixtures as a stub `HttpMessageHandler` behind the named import
  client, the way 029 B3 ported `TrackerTransportTest`. They assert the request sent and the parse of the answer.
  "Built and unverified against a real Jira or Azure DevOps" stays true.
- The client follows no redirect, caps the response, and times out at `Tcms:Tracker:Imports:ReadTimeout`
  (`ImportHttp.java`'s header). `ImportUrlGuard` resolves every address and refuses private, loopback, link-local
  and unique-local unless `Tcms:Tracker:Imports:AllowPrivateHosts`, which is this module's own switch and not
  029's.
- The preview refuses above `MaxIssues`, naming the number, and writes nothing (`ImportPreviewWritesNothingTest`).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B7:** starting a run, the writer, the reaper (B8).

### B8 — Import runs, the writer, the in-memory dispatch and the reaper

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `ImportRunEndpointTests`, `ImportWriterTests`, `ImportReportMatchesPreviewTests` and
`ImportReaperTests` pass on .NET. `GET /imports`, `POST /imports` and `GET /imports/{importRunId}` are ported and off
the stub table (the second file of `ImportEndpoints`). An accepted import answers `202` and runs through D2's channel
and `ImportRunner`. `ImportReaperJob` fails stranded runs per company (D3). `IImportReaper` is real. A replay of a
completed `Idempotency-Key` answers with the first run. The B8 signals are emitted. Every `tracker` ledger row is
non-`pending`.
**Depends on:** B7 (`IImportSource`, `ImportEndpoints`; same solution).
**Budget:** ~130k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §3 §4 §5 D2 D3 4k, the Java (~1,120
lines: `ImportWriter` 357, `ImportRunService` 277, `ImportRun` 167, `ImportDroppedField`, `ImportReaper`,
`ImportDispatch`, `ImportController`'s run half, the run views, `ImportRunRepository`, `ImportWriter#nextRank`) 17k,
027's or 028's per-company job as the pattern 3k, Q3's four classes 5k, ~18 files written 34k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~IdempotencyKeyCap"`,
`dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ImportRunEndpoint|FullyQualifiedName~ImportWriter|FullyQualifiedName~ImportReportMatchesPreview|FullyQualifiedName~ImportReaper)&TestCategory!~Awaits"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Tracker.&TestCategory!~Awaits"` (every tracker
class green), the coverage floor over the files B8 touched, `uv run scripts/dotnet-port/check.py --module tracker
--strict`. Do not run the unfiltered suite.

- The `RUNNING` row is written and committed by the request, and dispatched only after the commit
  (`ImportRunService.java:54-59`); a dispatch inside the transaction hands the runner an invisible row.
- The write is one transaction: issues, comments, people, dropped fields, `issue_fact`'s feed
  (`tracker.issues_changed` once, inside it), `ImportWriter#nextRank` native SQL kept (`ImportWriter.java:619`). A
  mid-run failure writes nothing (`ImportWriterTest`).
- `ImportReaperJob` runs on `TimeProvider` (2 min, then 5 min); `ABANDONED`'s sentence is the Java's verbatim. Tests
  await `ExecuteTask.WaitAsync(timeout)`, never assume `ExecuteAsync` ran synchronously.
- No credential is logged, put in an exception message, or kept after the run (D2).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B8:** the work board (B9).

### B9 — The work board and its annotations

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `BoardEndpointTests` (all 8 nested fixtures) and `BoardCompositionTests` pass on .NET.
`GET /board` and `PUT /board/annotations/{sourceType}/{sourceId}` are ported in `Tcms.Work` and off the stub table.
`Tcms.Work` references no module project (`Tcms.ArchitectureTests` green). The B9 signals are emitted. Every `work`
ledger row is non-`pending`.
**Depends on:** B8 (same solution).
**Budget:** ~110k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 §5 D8 3k, the Java (869 lines: `BoardService` 329,
`BoardFacts` 290 with 7 native queries, `BoardPeople`, `CardAnnotation`, `BoardController`, `AnnotationController`,
the records) 13k, Q3's two classes (1,555 Java lines) 8k, ~12 files written 26k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Work.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~.Work.&TestCategory!~Awaits"`, B8's `.Tracker.` filter (green), the coverage floor over
the files B9 touched, `uv run scripts/dotnet-port/check.py --module work --strict`. Do not run the unfiltered suite.

- `BoardFacts`' seven native queries (`assignedIssues` `:168`, `legalMoves` `:261`, `assignedExecutions` `:330`,
  `pendingReviews` `:435`, `teamMembers` `:521`, `casesNeedingAttention` `:590`, `quarantinedCases` `:687`) keep their
  SQL verbatim (D8). Issues are read by SQL; nothing references `Tcms.Tracker`.
- An annotation is keyed by `(sourceType, sourceId)` per person (`CardAnnotationId`), an upsert.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B9:** anything outside `work`.

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run, except `Awaits-*`. The `BothBackends` tests pass
against Java as well. Any test Q1 took out of `Awaits-030` passes on .NET. Branch coverage is ≥ 80% over the plan's
hand-written `src/` files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work
--strict` passes, and the `com.tcms.architecture.NoVelocityAnywhereTest` ledger row is `ported`.
`ContractRouteTableTests` reports **029's G1 stub count minus 48**. The telemetry smoke finds every §4 signal.
`Status:` names what is built, what is unverified, and plan 031's starting facts.
**Depends on:** B9 (and through it every task above).
**Budget:** ~120k — floor 25k, `be-dotnet` skills 8k, plan §3 §4 4k, the whole set's read-back 14k + 2k × 12 tasks,
the fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work --strict
awk -F'\t' '$1=="com.tcms.architecture.NoVelocityAnywhereTest"' backend-dotnet/port/ledger.tsv   # → ported
cd backend-dotnet
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in ArchitectureTests Server.UnitTests Tracker.UnitTests Work.UnitTests; do dotnet test tests/Tcms.$p || break; done
dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.)&TestCategory!~Awaits"
#   plus, by name, any test Q1 took out of Awaits-030 (Q1's As built lists them; none if the grep found none)
(cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.)&TestCategory=BothBackends"
git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/030-dotnet-port-tracker-and-work.md)" HEAD -- backend-dotnet/src
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f ../deploy/local/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.)&TestCategory!~Awaits"
../deploy/local/smoke.sh <trace-id> tcms.tracker.issues.created tcms.tracker.transitions tcms.tracker.board.moves tcms.tracker.releases.published tcms.tracker.import.source_calls tcms.tracker.import.runs tcms.tracker.import.issues_written tcms.work.board.cards
docker compose -f ../deploy/local/docker-compose.yml down -v
```

- The smoke also checks the spans of §4 by name in Tempo, and one log line on the chosen trace in Loki. `outcome` =
  `abandoned` comes from `ImportReaperTests`' direct call; the job's timer is never shortened in committed
  configuration to produce it.
- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only what
  failed, then the whole set once to close. A failure that moves between runs is an isolation defect fixed in the
  harness, never retried until green.
- Resolve every `D<n>` a `B` task left about a `Q` test it believed wrong, with the user.
- This gate runs this plan's tests, and any test this plan took out of `Awaits-030`. It runs no other plan's tests.
- Write plan 031's starting facts into `Status:`: the stub count, the `Awaits-*` counts per plan (`Awaits-031` and
  `Awaits-032` as 026–029 left them; this plan adds none), that `issue_fact` is written by `IssueFactProjection`
  alone and fed by `tracker.issues_changed`, the tracker seed in `Harness/Seed.cs`, and `check.py`'s per-module
  counts.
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

Run them one session each; each block is complete on its own. Every gate runs **locally** with Docker running; no
task uses shanks or `~/bin/tcms-remote`, and no task pushes. No task edits anything under `backend/` (the Java stays
exactly as it is; `Q` tasks and G1 only run it). This plan starts only after plan 029 is filed; plan 031 starts only
after this plan is filed.

What runs together: nothing. Every task shares one solution and one build tree, so each waits for the one above.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| B1 | `be` | `be-dotnet` | none | — | ~110k |
| Q1 | `qa` | `qa-api-dotnet` | B1 | — | ~150k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~150k |
| Q3 | `qa` | `qa-api-dotnet` | Q2 | — | ~140k |
| B2 | `be` | `be-dotnet` | Q3 | — | ~145k |
| B3 | `be` | `be-dotnet` | B2 | — | ~135k |
| B4 | `be` | `be-dotnet` | B3 | — | ~115k |
| B5 | `be` | `be-dotnet` | B4 | — | ~115k |
| B6 | `be` | `be-dotnet` | B5 | — | ~125k |
| B7 | `be` | `be-dotnet` | B6 | — | ~145k |
| B8 | `be` | `be-dotnet` | B7 | — | ~130k |
| B9 | `be` | `be-dotnet` | B8 | — | ~110k |
| G1 | `be` | `be-dotnet` | B9 | — | ~120k |

Landed: B1 (2026-12-19), Q1 (2026-12-19), Q2 (2026-12-19), Q3 (2026-12-19). Every prompt below is live.

---

### B2 — Issues: create, read, list, update, delete and search (be-dotnet, be)

````
Depends on: Q3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/030-dotnet-port-tracker-and-work.md: the issue operations, keys,
idempotency and the two events an issue write records.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Persistence", "Seams and conventions").
2. .claude/rules/be-dotnet/dotnet-persistence.md.
3. The plan: §3 (operations B2, the events table), §4 (B2's signals), §5, D9, D10, task B2, and "Close-out — every task".
   Q1's As built. Plan 028 D5 (docs/plans/implemented/028-*.md).
4. Q1's tests/Tcms.IntegrationTests/Tracker/IssueEndpointTests.cs; tests/Tcms.Server.UnitTests' IdempotencyKeyCapTests.
5. The Java, as you port each: backend/src/main/java/com/tcms/tracker/IssueService, Issue, IssueEdit,
   IssueController, IssueSearchService, IssueSearchController, IssueRepository, IssueType, IssueStatus, Completion,
   AcceptanceCriteria, EpicStatus, TrackerPeople, IssueAssignedEvent, the Issue* views and inputs, IssueLevel,
   IssueStatusKind, Priority; unit tests CompletionTest, EpicStatusTest, IssueAssignedPayloadTest, IssueEditTest.

Deliverable: all of Q1's IssueEndpointTests pass on .NET: they reach only this task's operations (type and status ids
are read from the database). listIssues, createIssue, getIssue, updateIssue, deleteIssue, searchIssues are ported and off the stub table.
Keys come from IDisplayKeys. Create honours Idempotency-Key (const int MaxIdempotencyKey = 200; over it → 400 field
error "Send a key of at most 200 characters."; a replay → 200 with the first issue). Writes record the coalesced
tracker.issues_changed; an assignee change records work.item_assigned with IssueAssignedEvent's member names
(eventId, itemId, title, projectId, assigneeId; aggregate "issue"). Delete is soft. Issue answers 409 on a stale
lockVersion. Tcms.Tracker.UnitTests ports the four unit tests. Spans tracker.issue.create, tracker.issue.update;
metric tcms.tracker.issues.created (level).

Traps:
- Gate as D10: create src/Tcms.Tracker/ProjectScope.cs over IProjectAccess, shaped like
  src/Tcms.Documentation/ProjectScope.cs; no RequirePermission. Register services in AddTcmsTracker() (D9).
- Entity names collide with Tcms.Http.Contract (Issue, IssueComment, IssueDocLink, Board, BoardColumn, Release,
  ImportRun): alias one. The shared host's clock is frozen: every order by time ends in an id (029 D36).
- IssueRepository's JPQL (findExistingKeys, findReplay, findFiltered, reassignStatus, reassignBlockedOrigin;
  IssueRepository.java:74-168) ports as LINQ; the reassign updates as ExecuteUpdateAsync, never read-then-write.
- announceAssignment records only on a change to someone (IssueService.java:601-605), one event per issue, never
  coalesced.
- Refusal sentences are the Java's word for word (IssueController.java:129, :167, :185).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Work.UnitTests`, `dotnet test
tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~IdempotencyKeyCap|FullyQualifiedName~ContractRouteTable"`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Tracker.IssueEndpointTests&TestCategory!~Awaits"`, `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~Schema"`, the coverage floor (plan 025 §4's reportgenerator command) over the files B2
touched, `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

Not in B2: workflow, transitions, comments, watchers, doc links, the agent context (B3).

Commit: `feat(dotnet): tracker issues, keys and search (030 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — Workflow, transitions, comments, watchers, doc links, the issue fact and the agent context (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/030-dotnet-port-tracker-and-work.md: the rest of the issue surface, the
issue_fact projection and the two outbox handlers.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations B3, the events table), §4 (B3's signals), §5, D8, task B3, and "Close-out — every task".
   B2's As built.
3. Q1's TransitionEndpointTests, WorkflowEndpointTests, CommentEndpointTests, AgentCloseRefusalTests,
   AgentContextScopeTests, IssueDocLinkTests, IssueFactProjectionTests; Q2's use of IWorkflowService and
   ITransitionService (their declared members).
4. src/Tcms.Tenancy/Outbox/OutboxHandlerRegistration.cs and a handler 027 or 028 registered (the pattern).
5. The Java, as you port each: backend/src/main/java/com/tcms/tracker/WorkflowService, WorkflowController,
   TransitionService, TransitionController, IssueTransition, CommentService, IssueComment, CommentController,
   WatcherService, IssueWatcher, WatcherController, IssueDocLink, IssueDocLinkFacts, DocLinkService,
   DocLinkController, DocLinkProjection, DocLinkRefreshOnLinksChanged, IssueFactProjection, IssueFactOnIssuesChanged;
   tracker/agent/ (all).

Deliverable: Q1's seven bound classes pass on .NET, except the two AgentCloseRefusalTests that read boards (D17).
getProjectWorkflow, putProjectWorkflow, deleteWorkflowStatus, transitionIssue, listIssueComments,
createIssueComment, putIssueWatch, listIssueDocLinks, getAgentTaskContext are ported and off the stub table.
IWorkflowService, ITransitionService, IIssueFactProjection, IDocLinkProjection are real (Pending* deleted).
IssueFactOnIssuesChanged handles OutboxEvents.IssuesChanged; DocLinkRefreshOnLinksChanged handles
OutboxEvents.DocLinksChanged. Spans tracker.issue.transition, tracker.issue_fact.refresh, tracker.doc_links.refresh;
metric tcms.tracker.transitions (outcome).

Traps:
- Q2 declared IWorkflowService, ITransitionService and TrackerGate<T> (src/Tcms.Tracker/); delete their two Pending/
  stubs. ReplaceAsync takes WorkflowSubmission: a new status has a null Id, which the generated IssueStatusRef cannot
  hold, so the controller maps an absent id to null (D20).
- Q2's service-driven tests call every service inside HostUnitOfWork's open transaction, company entered, and pass the
  caller's userId: join the open transaction, and read no caller from HttpContext.
- The Java replace calls BoardConfigService#claimNewStatus (WorkflowService.java:240). There is no board service until
  B4, which ports the claim and wires it in.
- The projection tests call RefreshAsync (Task<int>) inside HostUnitOfWork's open transaction: a service that begins
  its own joins an open one (`db.Database.CurrentTransaction is null`, src/Tcms.Execution/Schedules/
  RunScheduleFiring.cs:101). Their assertions have never run on any backend (Q1's As built).
- Q1's only-writer check reads every src/*.cs, comments included: one file in src/Tcms.Tracker writes issue_fact.
- Gate through B2's ProjectScope, never RequirePermission (D10).
- The four tests Q1 took out of Awaits-030 (Identity/MeAssistantsTests, Identity/ProjectMemberEndpointTests) turn
  green here: they need getProjectWorkflow (D11). Run them by name with your gate.
- IssueFactProjection#refresh (:153) and IssueDocLinkFacts#refreshIssueDocLinks (:122, :124) are native SQL kept
  verbatim with their file:line (D8). Whole-company upsert; done_at survives a reopen; a deleted issue is mirrored.
- Review-to-close: off by default, refused for the assignee, allowed for a second person; the setting is 026's.
- Workflow refusals (status in use, two blocking statuses, the last done status) keep the Java's sentences
  (WorkflowService.java:85-113).
- Both handlers read no payload and are idempotent under at-least-once delivery.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~TransitionEndpoint|FullyQualifiedName~WorkflowEndpoint|FullyQualifiedName~CommentEndpoint|FullyQualifiedName~AgentCloseRefusal|FullyQualifiedName~AgentContextScope|FullyQualifiedName~IssueDocLink|FullyQualifiedName~IssueFactProjection)&TestCategory!~Awaits"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Tracker.IssueEndpointTests&TestCategory!~Awaits"`
(green), the coverage floor over the files B3 touched, `uv run scripts/dotnet-port/check.py`. Do not run the
unfiltered suite.

Add `&Name!~DropDoneFromTheBoardCard&Name!~DropDoneFromThePersonalBoardCard` to the gate's first
filter (D17).

Not in B3: boards and labels (B4).

Commit: `feat(dotnet): workflow, transitions, comments, doc links and issue facts (030 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — Board configuration, the status claim, coverage and labels (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/030-dotnet-port-tracker-and-work.md: board configuration, the status
claim, board coverage and labels.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations B4), §4, §5, task B4, and "Close-out — every task". B3's As built.
3. Q2's BoardConfigEndpointTests, BoardConfigServiceTests, StatusClaimTests, BoardCoverageTests, BoardSchemaTests, and
   the IBoardConfigService, IBoardCoverageService, ILabelService declarations.
4. The Java, as you port each: backend/src/main/java/com/tcms/tracker/board/BoardConfigService,
   BoardConfigController, BoardCoverageService, LabelService, LabelController, Board, BoardColumn, BoardColumnStatus,
   IssueLabel, IssueLabelAssignment, BoardRepository (maxPositionOf), the other repositories, the board and label
   views, SwimlaneBy.

Deliverable: Q2's five bound classes pass on .NET. listBoards, createBoard, getBoardConfig, updateBoard, deleteBoard,
getBoardCoverage, listLabels, createLabel, updateLabel, deleteLabel, putIssueLabels are ported and off the stub
table. IBoardConfigService, IBoardCoverageService, ILabelService are real. Board answers 409 on a stale lockVersion.
Span tracker.board.write.

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10).
- Q2 declared the three interfaces in src/Tcms.Tracker/Boards/; delete their Pending/ stubs. Its tests call them inside
  HostUnitOfWork's open transaction with the caller's userId: join it.
- StatusClaimTests go through IWorkflowService.ReplaceAsync: port claimNewStatus (BoardConfigService.java:161) and call
  it from B3's WorkflowService.
- board_column_status and issue_label_assignment key on (CompanyId, …): the EF keys have three parts where the Java id
  classes have two.
- The database enforces one column per status per board (BoardSchemaTests); answer the Java's Unprocessable outcome,
  never a raw constraint violation.
- putIssueLabels replaces the whole set (LabelService.Outcome.Replaced); a duplicate label name is the Java's
  Duplicate outcome.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~BoardConfigEndpoint|FullyQualifiedName~BoardConfigService|FullyQualifiedName~StatusClaim|FullyQualifiedName~BoardCoverage|FullyQualifiedName~BoardSchema)&TestCategory!~Awaits"`,
B2's and B3's integration filters (green), the coverage floor over the files B4 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.
Where a filter takes in AgentCloseRefusalTests, add `&Name!~DropDoneFromTheBoardCard&Name!~DropDoneFromThePersonalBoardCard` (D17).

Not in B4: cards, moves, backlog, ranks (B5).

Commit: `feat(dotnet): board configuration, coverage and labels (030 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — Cards, moves, the backlog and ranks (be-dotnet, be)

````
Depends on: B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/030-dotnet-port-tracker-and-work.md: board cards, card moves, the backlog
and ranks.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations B5), §4 (B5's signals), §5, task B5, and "Close-out — every task". B4's As built.
3. Q2's BoardCardServiceTests, BoardMoveServiceTests, RankServiceTests and the IBoardCardService, IBoardMoveService,
   IRankService declarations.
4. backend/src/main/resources/db/migration/V5__tracker_board.sql: the rank column and its midpoint function only.
5. The Java, as you port each: backend/src/main/java/com/tcms/tracker/board/BoardCardService, BoardCardController,
   BoardMoveService, RankService, RankController, BacklogController, BoardIssueCardView, BacklogRowView, the move,
   rank and lane views.

Deliverable: Q2's three bound classes pass on .NET. getBoardCards, moveBoardCard, getBacklog, rankIssue are ported and
off the stub table. IBoardCardService, IBoardMoveService, IRankService are real. A move applies B3's transition rules
through ITransitionService. Spans tracker.board.move, tracker.issue.rank; metric tcms.tracker.board.moves (outcome).

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10).
- Q2 declared the three interfaces in src/Tcms.Tracker/Boards/ (BoardCardFilter beside IBoardCardService); delete their
  Pending/ stubs. Its tests call them inside HostUnitOfWork's open transaction with the caller's userId: join it.
- getBacklog refuses releaseId with unscheduled (400, errors.unscheduled): Q2's ReleaseEndpointTests assert it, and they
  run first in B6's gate.
- RankService#adjacentRank (:218) and #rebalance (:242) are native SQL kept verbatim; a midpoint insert never
  rewrites its neighbours.
- A move refuses what a transition refuses (NotAllowed, BlockingFromDone, CloseRefused) with the same sentences, by
  calling the rule, never by copying it.
- A WIP breach is reported (WipBreachView), not refused.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~BoardCardService|FullyQualifiedName~BoardMoveService|FullyQualifiedName~RankService)&TestCategory!~Awaits"`,
B2–B4's integration filters (green), the coverage floor over the files B5 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.
Where a filter takes in AgentCloseRefusalTests, add `&Name!~DropDoneFromThePersonalBoardCard` (D17). Q1's
`--filter "Name~DropDoneFromTheBoardCard"` turns green here: run it with your gate.

Not in B5: releases (B6).

Commit: `feat(dotnet): board cards, moves, backlog and ranks (030 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B6 — Releases, readiness, the roadmap and case verification (be-dotnet, be)

````
Depends on: B5
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B6 of docs/plans/030-dotnet-port-tracker-and-work.md: releases, their readiness and
publication, the roadmap, and the issue-to-case verification links.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations B6, the tables read by SQL), §4 (B6's signals), §5, D8, task B6, and "Close-out — every
   task". B5's As built.
3. Q2's ReleaseEndpointTests and ReleaseReadinessTests, and the IReleaseService, IReadinessService,
   IVerificationService declarations.
4. The Java, as you port each: backend/src/main/java/com/tcms/tracker/release/ (all: ReadinessService, ReleaseService,
   ReleaseFacts, VerificationService, Release, ReleaseController, RoadmapService, VerificationController,
   LinkedCaseFacts, VerificationLink, ReadinessController, the views); the unit test ReleaseSortOrderTest.

Deliverable: Q2's two release classes pass on .NET. listReleases, createRelease, getRelease, updateRelease,
deleteRelease, publishRelease, getReleaseReadiness, getRoadmap, listIssueTestCases, putIssueTestCases,
listCaseVerifications are ported and off the stub table. IReleaseService, IReadinessService, IVerificationService are
real. Release answers 409 on a stale lockVersion. Tcms.Tracker.UnitTests ports ReleaseSortOrderTest against
Tcms.Http.ReleaseSortKey. Spans tracker.release.readiness, tracker.release.publish; metric
tcms.tracker.releases.published.

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10). VerificationLink maps issue_link.
- Q2 declared the three interfaces in src/Tcms.Tracker/Releases/ with only what its tests call (IReleaseService: list,
  create, publish): add get, update and delete. Delete their Pending/ stubs; the tests call them inside HostUnitOfWork's
  open transaction with the caller's userId: join it.
- A second publish answers the stored releasedAt: the test moves it back a day between the two calls (D20).
- ReadinessService (:377, :398, :422), ReleaseFacts (:170, :187, :205, :222), RoadmapService#epicsOf (:126),
  VerificationService#issueRefsOf (:205) are native SQL kept verbatim with file:line (D8). ReleaseFacts reads
  execution_fact, which exists whether or not 031 has landed.
- Scope added after creation reads issue_fact.release_assigned_at (B3's projection), never issue.updated_at.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ReleaseEndpoint|FullyQualifiedName~ReleaseReadiness)&TestCategory!~Awaits"`, B2–B5's
integration filters (green), the coverage floor over the files B6 touched, `uv run scripts/dotnet-port/check.py`. Do
not run the unfiltered suite.
Where a filter takes in AgentCloseRefusalTests, add `&Name!~DropDoneFromThePersonalBoardCard` (D17).

Not in B6: imports (B7, B8).

Commit: `feat(dotnet): releases, readiness, roadmap and verification (030 B6)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B7 — Import sources, the import client, the URL guard and the preview (be-dotnet, be)

````
Depends on: B6
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B7 of docs/plans/030-dotnet-port-tracker-and-work.md: the Jira and Azure DevOps import
sources, the import client and URL guard, and the two preview-side operations.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-api.md and dotnet-config.md.
3. The plan: §3 (operations B7, the ports table), §4 (B7's signals), §5 (imports), D4, D5, task B7, and
   "Close-out — every task". B6's As built. Plan 029 D2, D3 and B3's As built (docs/plans/implemented/029-*.md): the
   named-client pattern, OutboundUrlGuard's file and its mirrored block, the stub HttpMessageHandler pattern.
4. Q3's ImportSourceProjectsEndpointTests, ImportPreviewWritesNothingTests, Harness/FakeImportSource.cs,
   Harness/ImportFixture.cs and the IImportSource declaration.
5. The Java, as you port each: backend/src/main/java/com/tcms/tracker/imports/JiraImportSource,
   AzureDevOpsImportSource, ImportHttp, ImportUrlGuard, ImportPreviewService, DroppedFields, ImportSources,
   ImportSites, ImportUrlRefusedException, ImportSourceUnavailableException, ImportProperties, the Source* and
   preview records, ImportController (sourceProjects, preview); the unit tests JiraImportSourceTest,
   AzureDevOpsImportSourceTest, ImportUrlGuardTest, ImportUrlGuardMirrorsTheOutboundGuardTest, DroppedFieldsTest.

Deliverable: Q3's two preview-side classes pass on .NET. listSourceProjects and previewImport are ported and off the
stub table, in the first file of ImportEndpoints (a static partial class). JiraImportSource and AzureDevOpsImportSource
implement IImportSource over the named import client behind ImportUrlGuard. Settings Tcms:Tracker:Imports:MaxIssues
(5000), ReadTimeout (00:00:30), RunTimeout (00:30:00), AllowPrivateHosts (false). Tcms.Tracker.UnitTests ports the
five unit tests; the mirror test compares the two C# marked regions byte for byte and pins the C# region's own line
count (D5). Span tracker.import.preview; metric tcms.tracker.import.source_calls (provider, outcome).

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10).
- The guard to copy is src/Tcms.Integration/OutboundUrlGuard.cs lines 41–121, between `// ---- BEGIN MIRRORED
  SOURCE ----` and `// ---- END MIRRORED SOURCE ----`; your copy uses the same two marker lines (D13).
- MockRestServiceServer fixtures become a stub HttpMessageHandler behind the named client, as 029 B3 did; assert the
  request sent and the parse. "Built and unverified against a real Jira or Azure DevOps" stays true.
- No redirects, a response cap, the read timeout; the guard resolves every address and refuses private, loopback,
  link-local and unique-local unless this module's own AllowPrivateHosts.
- The preview refuses above MaxIssues naming the number, and writes nothing.
- No credential in any log line, attribute or exception message. The generated `ImportConnection` is a record whose
  `ToString()` prints `ApiToken` (the Java overrides it): never log or interpolate it, or any input that holds it.
- Resolve sources only as `IEnumerable<IImportSource>` and pick by `Supports`: `ImportFixture` removes that service and
  registers the fake, so a source resolved by its concrete type would dial out under test. Delete `PendingImportSource`
  and its registration.
- The private-host refusal names `Tcms:Tracker:Imports:AllowPrivateHosts` (D22); the plain-http one says `https://`; a
  source failure is `502` titled "The source system did not answer" (the Java's `ImportController`).
- Q3's import tests have never run past their first `501`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- If this session runs over budget, AzureDevOpsImportSource and its test move to a B7b before B8: write its prompt
  block below yours and record the split in Decisions.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~ConfigConvention"`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ImportSourceProjectsEndpoint|FullyQualifiedName~ImportPreviewWritesNothing)&TestCategory!~Awaits"`,
B2–B6's integration filters (green), the coverage floor over the files B7 touched, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.
Where a filter takes in AgentCloseRefusalTests, add `&Name!~DropDoneFromThePersonalBoardCard` (D17).

Not in B7: starting a run, the writer, the reaper (B8).

Commit: `feat(dotnet): import sources, URL guard and preview (030 B7)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B8 — Import runs, the writer, the in-memory dispatch and the reaper (be-dotnet, be)

````
Depends on: B7
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B8 of docs/plans/030-dotnet-port-tracker-and-work.md: starting and reading import runs, the
one-transaction writer, the in-memory dispatch and the reaper.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Seams and conventions").
2. .claude/rules/be-dotnet/dotnet-jobs.md.
3. The plan: §3 (operations B8, the events table), §4 (B8's signals), §5, D2, D3, task B8, and "Close-out — every
   task". B7's As built. Plan 025 D36 (CompanyJobScope). The per-company job 027 or 028 built (027 D6, 028 D4), as
   the pattern.
4. Q3's ImportRunEndpointTests, ImportWriterTests, ImportReportMatchesPreviewTests, ImportReaperTests and the
   IImportReaper declaration.
5. The Java, as you port each: backend/src/main/java/com/tcms/tracker/imports/ImportRunService, ImportWriter,
   ImportRun, ImportDroppedField, ImportReaper, ImportDispatch, ImportRunRepository, ImportController (list, start,
   report), ImportRunView, ImportRunSummaryView, ImportInput, ImportOptions, StatusMappingEntry, ImportCounts,
   ImportRunStatus.

Deliverable: Q3's four run-side classes pass on .NET. listImportRuns, startImport, getImportRun are ported and off the
stub table, in the second file of ImportEndpoints. An accepted import answers 202 and runs through D2: a singleton
Channel<ImportDispatch> written after the commit, read by ImportRunner (a BackgroundService) that starts each run in
CompanyJobScope.RunInCompanyAsync(dispatch.CompanyId, …). ImportReaperJob (a BackgroundService on TimeProvider: first
pass 2 min, then every 5 min) runs ForEachCompanyAsync over IImportReaper.ReapOpenCompanyAsync, which is real. A
replay of a completed Idempotency-Key (MaxIdempotencyKey = 200) answers with the first run. Spans tracker.import.run,
tracker.import.reap; metrics tcms.tracker.import.runs (provider, outcome = completed|failed|abandoned),
tcms.tracker.import.issues_written. Every tracker ledger row is non-pending.

Traps:
- Gate through B2's ProjectScope, never RequirePermission (D10).
- Dispatch only after the RUNNING row's transaction commits (ImportRunService.java:54-59).
- One write transaction: issues, comments, people, dropped fields, tracker.issues_changed once inside it,
  ImportWriter#nextRank native SQL kept (:619). A mid-run failure writes nothing and ends FAILED with the Java's
  sentence.
- The credential is never logged, stored, or kept after the run (D2). ABANDONED's sentence is the Java's verbatim.
- Await ExecuteTask.WaitAsync(timeout) in job tests; never assume ExecuteAsync ran synchronously.
- ImportReaperTests calls ReapOpenCompanyAsync inside CompanyJobScope with no transaction around it: the reaper opens its
  own. Its cutoff comes from TimeProvider (the host's fake clock reads 2026-12-16, so machine time would reap the fresh
  run). Delete PendingImportReaper.
- That fake clock never advances and ImportRunPoller waits 20 real seconds: ImportRunner must not wait on a
  TimeProvider delay or tick before it starts a dispatched run.
- ImportInput holds the connection, whose generated ToString() prints ApiToken: never log or interpolate either.
- No Q3 test reads listImportRuns beyond its 401, or replays an Idempotency-Key (the Java has neither): port both from
  the Java and report them as unverified or add your own tests.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests --filter
"FullyQualifiedName~IdempotencyKeyCap"`, `dotnet test tests/Tcms.IntegrationTests --filter
"(FullyQualifiedName~ImportRunEndpoint|FullyQualifiedName~ImportWriter|FullyQualifiedName~ImportReportMatchesPreview|FullyQualifiedName~ImportReaper)&TestCategory!~Awaits"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Tracker.&TestCategory!~Awaits"` (every tracker
class green), the coverage floor over the files B8 touched, `uv run scripts/dotnet-port/check.py --module tracker
--strict`. Do not run the unfiltered suite.
Where a filter takes in AgentCloseRefusalTests, add `&Name!~DropDoneFromThePersonalBoardCard` (D17).

Not in B8: the work board (B9).

Commit: `feat(dotnet): import runs, writer, dispatch and reaper (030 B8)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B9 — The work board and its annotations (be-dotnet, be)

````
Depends on: B8
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B9 of docs/plans/030-dotnet-port-tracker-and-work.md: the person's work board and its
annotations, in Tcms.Work.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (operations B9, the tables read by SQL), §4 (B9's signals), §5, D8, task B9, and "Close-out — every
   task". B8's As built.
3. Q3's tests/Tcms.IntegrationTests/Work/BoardEndpointTests.cs and BoardCompositionTests.cs.
4. The Java, as you port each: backend/src/main/java/com/tcms/work/ (all: BoardService, BoardFacts, BoardPeople,
   CardAnnotation, CardAnnotationRepository, BoardController, AnnotationController, BoardCardView, CardStatus,
   BoardStatusRef, CardAnnotationView, CardAnnotationInput).

Deliverable: Q3's BoardEndpointTests (all 8 nested fixtures) and BoardCompositionTests pass on .NET. getBoard and
putCardAnnotation are ported in Tcms.Work and off the stub table. Tcms.Work references no module project
(Tcms.ArchitectureTests green). Spans work.board.read, work.annotation.put; metric tcms.work.board.cards (histogram).
Every work ledger row is non-pending.

Traps:
- Gate with src/Tcms.Work/ProjectScope.cs over IProjectAccess, never RequirePermission, and never Tracker's (D10).
  Register in AddTcmsWork() (D9). The entity CardAnnotation collides with Tcms.Http.Contract: alias one.
- BoardFacts' seven native queries (assignedIssues :168, legalMoves :261, assignedExecutions :330, pendingReviews
  :435, teamMembers :521, casesNeedingAttention :590, quarantinedCases :687) keep their SQL verbatim (D8). Issues are
  read by SQL; nothing references Tcms.Tracker.
- An annotation is keyed per person by (sourceType, sourceId), an upsert.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Work.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Work.&TestCategory!~Awaits"`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Tracker.&TestCategory!~Awaits"` (green), the coverage floor
over the files B9 touched, `uv run scripts/dotnet-port/check.py --module work --strict`. Do not run the unfiltered
suite.
Q1's `--filter "Name~DropDoneFromThePersonalBoardCard"` turns green here (D17).

Not in B9: anything outside work.

Commit: `feat(dotnet): the work board and annotations (030 B9)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B9
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/030-dotnet-port-tracker-and-work.md: run every test this plan wrote once,
fix what fails, prove the telemetry, and file the plan.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: Status, §2, §3, §4, task G1, every task's As built, Decisions from D9 on (D11, D12 and D14 change this
   gate), and "Close-out — every task".
3. deploy/local/README.md (the stack and smoke.sh).

Deliverable: every test this plan wrote passes in one run, Awaits-* excepted, and the BothBackends tests pass against
Java as well; the four tests Q1 took out of Awaits-030 (D11) pass on .NET. Branch coverage ≥ 80% over the plan's hand-written
src/ files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work
--strict` passes and the com.tcms.architecture.NoVelocityAnywhereTest ledger row is `ported`.
ContractRouteTableTests reports 68 stubs (029's 116 minus 48, D12). The telemetry smoke finds every §4 signal. Status names
what is built, what is unverified, and plan 031's starting facts (stub count, Awaits-* counts per plan, issue_fact's
one writer and its feed, the tracker seed in Harness/Seed.Issue.cs, check.py's per-module counts).

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration,tracker,work --strict
  awk -F'\t' '$1=="com.tcms.architecture.NoVelocityAnywhereTest"' backend-dotnet/port/ledger.tsv   (→ ported)
  cd backend-dotnet && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  one `dotnet test tests/Tcms.<P>` per project: ArchitectureTests Server.UnitTests Tracker.UnitTests Work.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.)&TestCategory!~Awaits"
    plus, by name, the four tests Q1 took out of Awaits-030:
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~MeAssistantsTests.TheCap_|FullyQualifiedName~ProjectMemberEndpointTests.Agreement_"
  (cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.)&TestCategory=BothBackends"
  git diff --name-only --diff-filter=d bedd3559 HEAD -- backend-dotnet/src      (D14)
    → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
  docker compose -f ../deploy/local/docker-compose.yml up -d
  OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.)&TestCategory!~Awaits"
  ../deploy/local/smoke.sh <a trace id from that run> tcms.tracker.issues.created tcms.tracker.transitions tcms.tracker.board.moves tcms.tracker.releases.published tcms.tracker.import.source_calls tcms.tracker.import.runs tcms.tracker.import.issues_written tcms.work.board.cards
  docker compose -f ../deploy/local/docker-compose.yml down -v
  docker compose down (with -v and the .env removed only if this run created them)

Traps:
- The smoke also finds §4's spans by name in Tempo and one log line on the chosen trace in Loki. The abandoned
  outcome comes from ImportReaperTests' direct call; never shorten the job's committed 2-minute delay to produce it.
- The fix loop: reproduce each failure with the narrowest filter, fix it, rerun only what failed, then the whole
  set once to close. A failure that moves between runs is an isolation defect fixed in the harness, never retried.
- A Q test you believe wrong stays red as a dated D<n>; resolve it with the user, never by editing it.
- `dotnet test` takes one project per call (MSB1008). Run no other plan's tests beyond any this plan took out of
  Awaits-030.

Filing duty: G1 is the last task (Documentation task: none). When its prompt block is deleted, it files the plan.

Commit: `chore(dotnet): 030 gated whole (030 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
