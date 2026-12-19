# 029 — .NET port: documentation and integrations — plan (2026-12-16)

**Goal:** Port the Java modules `documentation` and `integration` to the .NET backend in `backend-dotnet/`, as
`src/Tcms.Documentation` and `src/Tcms.Integration`. When it lands, a project's documentation pages, their blocks,
versions, search and review answer for real on .NET. So do the links from cases, suites and issues to blocks, the
plan document, the artifact register with its files, and page attachments. A project can bind an issue tracker
(Jira Cloud, Jira Data Center, Azure DevOps). A person can connect their own tracker account, and search, read and
file issues through it. Notification channels (Slack, Teams, email) deliver review, run and assignment notices
through the outbox. Every one of the 48 operations these modules own is ported, and none is left on the `501` stub.

**Status:** B1, Q1, Q2 and Q3 landed (2026-12-19): every acceptance test of the plan exists. Q1 and Q2 wrote 332
`.Documentation.` tests (302 red on `501`, 30 green on .NET) and released the 14 `Awaits-029` tests. Q3 wrote 168
`.Integration.` tests; the 95 `BothBackends` ones pass on Java, and on .NET the 168 are 76 red on `501`, 41 on
`NotImplementedException: B3`, 29 on `B6` and 22 green (D19). Next: B2; every task runs one after another. 028 was
filed and green, so the precondition is met; where its facts contradicted a block here, D9–D14 record it. Built and
unverified: no test has yet got a .NET read or write of the 12 new entities past the `501`, so B1's `LTree`,
`NpgsqlTsVector` and `jsonb` mappings are proven by column type only; no member of `DocumentationBinding` or
`IntegrationBinding` has been reached, and no .NET code has opened a secret the harness sealed. The Java backend at
`1564e33d` and its tests are the specification. No task here edits it.

**Mode:** EXISTING — the Java backend is the behaviour authority (025 §2).

**Gates run locally** (CLAUDE.md "Run the gates locally"). Docker must be running. The integration suite boots
Postgres 17 through Testcontainers, the `BothBackends` runs start the Java stack in compose, and G1 starts the
local telemetry stack (`deploy/local/`, 026 O1).

**Test design:** no `TD` tasks. This plan ports existing behaviour with no feature spec. The acceptance tests are
the Java suite's intent, ported test class by test class (025 D10) and proven against the Java backend first
(025 D17). D1 adds route tests for the 19 `integration` operations the Java tests never call over HTTP.

**Documentation task: none** — nothing a user or an operator can see changes. The .NET backend serves no
traffic until the cutover plan (033), which owns every documentation change.

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `4c1a4924`. Sizes are lines of code from `backend-dotnet/port/java-inventory.tsv`
(comments, blanks and imports stripped). Main code: `documentation` 4,956, `integration` 3,716. Test code:
`documentation` 5,846, `integration` 3,222.

| Need | Today | Gap |
|---|---|---|
| The two modules' 12 tables mapped in house style | In `db/migrations/V1…V15`; none scaffolded | B1 |
| `Tcms.Documentation` and `Tcms.Integration` as ordinary modules | Neither project exists | B1 |
| Documentation pages: the space, the page tree, blocks whose ids survive an edit, versions, status, full-text search | `documentation/DocPageController.java`, `DocPageService`, `DocPageWriteService`, `PageContent` (the block-identity rule), `PageVersions`, `DocPageRepository#search` (native, `ts_rank_cd`) | Q1, B2 |
| A document under review | `documentation/DocReviewSubjects` (`IReviewSubjectDirectory`), `DocReviewImpact` (`IReviewImpactSource`); on .NET both directories resolve as `IEnumerable<T>` with no document member (026 B8) | Q1, B2 |
| Links from a block, a case or a suite, external links (URL, commit), issue links, the plan document, links made by an accepted proposal | `BlockLinkService`, `BlockLinks`, `ExternalLinkService`, `IssueLinkService`, `PlanDocumentService`, `CatalogueFacts`, `PlanFacts`, `LinkAcceptedProposal` (outbox handler) and four controllers | Q1, Q2, B4 |
| The artifact register: files, page references, URLs, pinned reports, supersession, circulation | `ArtifactWriteService` (590, the module's largest class), `ArtifactController`, `ArtifactFileController` (multipart), `ArtifactFiles`, `ReportFacts` | Q2, B5 |
| Page attachments (multipart upload, download, delete) | `DocPageAttachmentController`, `DocPageAttachmentService`, `PageAttachments`; `Tcms.Storage` has the stores and `WithUploadLimits`, and no endpoint uses it before 027 (025 D37) | Q1, B5 |
| Tracker bindings, per-person tracker identities, issue search, lookup and filing, Jira and Azure DevOps adapters, the fault-driving fake | `integration/tracker/` (39 files); on .NET `ITrackerBindingDirectory` is `PendingTrackerBindingDirectory` (`NotImplementedException("029")`, 026 B8) | Q3, B3 |
| Credentials encrypted at rest, and outbound calls refused to private destinations | `integration/SecretCipher` (AES-GCM), `IntegrationProperties` (`tcms.integration.secret-key`, no default), `OutboundUrlGuard`, `SecretRedaction`, `SecretHint` | Q3, B3 |
| Notification channels, their deliveries, the six notifiers, Slack, Teams and email | `NotificationChannelService`, `NotificationDispatchService`, `NotificationLedger`, `*Notifier` (six outbox handlers), `SlackWebhookAdapter`, `TeamsWebhookAdapter`, `EmailNotificationAdapter`, `WebhookPoster` | Q3, B6 |
| An HTTP test of the 19 `integration` operations | The Java tests drive the services (`@Autowired NotificationChannelService`, `TrackerBindingService`, …), never the controllers | Q3 (D1) |
| Tests that waited for this plan | `[Category("Awaits-029")]` on: 026 Q6's document-subject review tests; 027 Q6's `AiProposalEndpointTests` cases that build a page through `/doc-pages`, read its links back, or deliver `repository.proposal_accepted` to `LinkAcceptedProposal` (027 §2, 8 methods by its plan-time grep); 028 Q3's `ExecutionEndpointTests+DefectLinks` tests whose defect link names a `bindingId` (028 §3, they need `ITrackerBindingDirectory`) | Q1 removes the category from every test `grep -rln 'Awaits-029' backend-dotnet/tests` finds; B2–B4 turn them green; G1 runs them all |
| `config/GitObjectNameRuleTest` (one commit-id rule in two declarations) | Assigned to this plan by 026 §3; its second declaration, `execution.RunEdit`, is 028's | B4 |
| Every Java type of the two modules accounted for | `ledger.tsv`: `documentation` 204 rows, `integration` 165 rows, plus `config/GitObjectNameRuleTest`, all `pending` | every task; G1 `--strict` |

## 2. Where this plan sits

026 §2 holds the whole port, plan by plan. This plan's row: `documentation` and `integration`, 8,672 lines of main
code, 9,068 of test code, **48 operations** (`endpoint-map.tsv` rows whose Java method is in either module; no
`java_only` row names either).

026 §2's **Awaits rule** and 026 D3 apply unchanged. A test whose subject a later plan ports carries
`[Category("Awaits-0NN")]`. The plan named removes the category in its first `Q` task, and that plan's gate is the
first to run the test green. This plan removes `Awaits-029` (Q1) from every test that carries it, wherever it was
created. Q1 does not work from a fixed list; it greps (`grep -rln 'Awaits-029' backend-dotnet/tests`). The known
sources are 026 (review tests over a document subject, or reading a document's review impact), 027 (the
`AiProposalEndpointTests` page, link-read-back and `proposal_accepted`-delivery cases) and 028 (the defect-link tests
naming a `bindingId`). Each turns green in the task that ports its subject:

| Created by | Tests | Need | Green in |
|---|---|---|---|
| 026 Q6 | review tests over a document subject; review-impact tests reading a document | `DocReviewSubjects`, `DocReviewImpact` | B2 |
| 027 Q6 | `AiProposalEndpointTests` cases that build a page (`POST /doc-pages`) or read its links (`GET /doc-pages/{pageId}`) | the page operations, the page read with links | B2; a case that also needs a link write → B4 |
| 027 Q6 | `AiProposalEndpointTests` cases that deliver `repository.proposal_accepted` | `LinkAcceptedProposal` | B4 |
| 028 Q3 | `ExecutionEndpointTests+DefectLinks` tests whose link names a `bindingId` | `ITrackerBindingDirectory` (`TrackerBindings`) | B3 |

It creates no `Awaits-*` category of its own: no
type in these two modules imports from, or is implemented in, `tracker`, `work`, `reporting`, `crm`, `staffing`,
`time` or `billing` (§3, computed). A `Q` task that still finds a test needing one of them marks it with that plan's
number and records it in its As built.

## 3. What this plan ports

| .NET project | Java | Main | Tests (Java) | Tables |
|---|---|---|---|---|
| `src/Tcms.Documentation` | `documentation` (204 ledger rows) | 4,956 | 5,846 (7 classes: 6 integration, 1 unit) | `doc_space`, `doc_page`, `doc_block`, `doc_page_version`, `doc_link`, `artifact` |
| `src/Tcms.Integration` | `integration` (165 ledger rows) | 3,716 | 3,222 (17 classes: 5 integration, 12 unit) | `notification_channel`, `notification_subscription`, `notification_delivery`, `tracker_binding`, `tracker_identity`, `tracker_issue_creation` |
| `tests/Tcms.Server.UnitTests` | `config/GitObjectNameRuleTest` | — | 71 | — |

Both are **ordinary modules** (025 D8, 026 D6). Each references only the foundation projects: `Tcms.Http`,
`Tcms.Tenancy`, `Tcms.Storage`, `Tcms.Identity`, `Tcms.Project`. Computed on 2026-12-16: every `import com.tcms.*`
in the two modules' main code outside their own packages is `api`, `tenancy`, `storage`, `identity` or `project`.
`documentation` and `integration` do not import each other. They meet through `ITrackerBindingDirectory`, a
`Tcms.Project` port, and through the outbox.

**The Java integration tests, and the task that ports each.** An integration test is one that extends
`IntegrationTestBase`.

| Java class | Lines | `@Test` | Drives | Q | Turned green by |
|---|---|---|---|---|---|
| `documentation/DocPageEndpointTest` | 1,568 | 91 | HTTP (MockMvc), plus `DocReviewImpact` | Q1 | B2; nested `Traceability` B4; nested `ImageBlocks` B5 |
| `documentation/DocPageAttachmentEndpointTest` | 561 | 24 | HTTP, plus `AttachmentStore` | Q1 | B5 |
| `documentation/PlanDocumentEndpointTest` | 723 | 26 | HTTP | Q1 | B4 |
| `documentation/ArtifactEndpointTest` | 1,408 | 84 | HTTP | Q2 | B5 |
| `documentation/ArtifactFileEndpointTest` | 565 | 19 | HTTP, plus `AttachmentStore` | Q2 | B5 |
| `documentation/ExternalLinkEndpointTest` | 919 | 48 | HTTP (external and issue links) | Q2 | B4 |
| `integration/tracker/TrackerConnectionTest` | 487 | 26 | services, RLS | Q3 | B3 |
| `integration/tracker/TrackerIssueEndpointTest` | 355 | 15 | services under `tracker-fake` | Q3 | B3 |
| `integration/NotificationChannelTest` | 429 | 18 | services, RLS | Q3 | B6 |
| `integration/NotificationDeliveryTest` | 283 | 9 | `execution.RunStatusService` → outbox → notifier | Q3 | B6 |
| `integration/ReviewNotificationTest` | 334 | 7 | `project.ReviewService`, `execution.Plan*Service` → outbox → notifiers | Q3 | B6 |

**The Java unit tests, ported by the `B` task that ports their subject** (into `tests/Tcms.Documentation.UnitTests`
or `tests/Tcms.Integration.UnitTests`):

| Java class | Lines | Subject | Task |
|---|---|---|---|
| `integration/CredentialProtectionTest` | 130 | `SecretCipher`, `SecretRedaction`, `SecretHint`, `IntegrationProperties` | B3 |
| `integration/OutboundUrlGuardTest` | 103 | `OutboundUrlGuard` | B3 |
| `integration/tracker/TrackerCacheTest` | 121 | `TrackerCache` | B3 |
| `integration/tracker/TrackerTransportTest` | 276 | `JiraAdapter`, `AzureDevOpsAdapter`, `TrackerClient` (against `MockRestServiceServer`) | B3 |
| `integration/tracker/TrackerIssueCreatedEventTest` | 66 | `TrackerIssueCreatedEvent` payload | B3 |
| `documentation/ArtifactCirculationTest` | 102 | `ArtifactWriteService` circulation | B5 |
| `integration/NotificationEventTypeTest` | 44 | the notifiers' event types | B6 |
| `integration/NotificationRenderingTest` | 201 | `NotificationTexts` | B6 |
| `integration/ReviewNotifierTest` | 95 | the four review notifiers | B6 |
| `integration/ReviewPayloadTest` | 104 | the review payload records | B6 |
| `integration/ReviewRenderingTest` | 110 | `ReviewNotices` | B6 |
| `integration/RunCompletedPayloadTest` | 50 | `RunCompletedPayload` | B6 |
| `integration/ItemAssignedPayloadTest` | 34 | `ItemAssignedPayload` | B6 |

**The ports these modules implement or declare** (026 §3's rule: an `IEnumerable<T>` directory gains a member; a
single-valued port's `Pending<T>` registration is replaced):

| Interface | Declared in | Java implementer → .NET | Task | Registration |
|---|---|---|---|---|
| `IReviewSubjectDirectory` | `Tcms.Project` (026 B8) | `documentation/DocReviewSubjects` | B2 | joins the `IEnumerable<IReviewSubjectDirectory>` |
| `IReviewImpactSource` | `Tcms.Project` (026 B8) | `documentation/DocReviewImpact` | B2 | joins the `IEnumerable<IReviewImpactSource>` |
| `ITrackerBindingDirectory` | `Tcms.Project` (026 B8) | `integration/tracker/TrackerBindings` | B3 | replaces `PendingTrackerBindingDirectory`, which B3 deletes |
| `ITrackerPort` | `Tcms.Integration` | `JiraAdapter`, `AzureDevOpsAdapter`, `FakeTrackerAdapter` | B3 | `IEnumerable<ITrackerPort>`, chosen by `Tcms:Integration:Tracker:Fake` (D4) |
| `INotificationChannelPort` | `Tcms.Integration` | `SlackWebhookAdapter`, `TeamsWebhookAdapter`, `EmailNotificationAdapter` | B6 | `IEnumerable<INotificationChannelPort>` |

**Interfaces needed from later plans: none.** Computed on 2026-12-16:
`grep -rlE "implements[^{]*\b(TrackerPort|NotificationChannelPort)\b" backend/src/main/java/com/tcms` names only
files in `integration/`. Neither module imports a type from `tracker`, `work`, `reporting`, `crm`, `staffing`,
`time` or `billing`. So this plan registers no `Pending*` for 030–032 and creates no `Awaits-03x` test. What these
modules read from later plans' **tables** they read by native SQL, which needs no port. The tables exist from the
migrations regardless of which plan maps them: `CatalogueFacts` reads `issue` (030's table), and `ReportFacts`
reads `report_job` (031's).

**The outbox events these modules produce and consume** (025 D36: the consumer reads the payload into its own
type, and the JSON member names stay the ones the Java writes):

| Event (wire name; .NET `OutboxEvents` constant where 027/028 named it) | Producer (plan) | Consumer here (task) | Other consumers (plan) |
|---|---|---|---|
| `documentation.links_changed` (`OutboxEvents.DocLinksChanged`, coalesced) | `DocPageWriteService`, `BlockLinkService`, `ExternalLinkService`, `IssueLinkService` (B2, B4) | — | `HealthRecomputeOnLinksChanged` (027 B8, already registered), `tracker/DocLinkRefreshOnLinksChanged` (030) |
| `repository.proposal_accepted` (`OutboxEvents.ProposalAccepted`) | `AiProposalDecisionService` (027 B5, payload `ProposalAcceptedEvent` with the Java member names) | `LinkAcceptedProposal` (B4) | — |
| `integration.tracker_issue_created` (`OutboxEvents.TrackerIssueCreated`) | `TrackerIssueService` (B3) | — | `TrackerDefectLinkBackstop` (028 B6, already registered; its tests record the event directly) |
| `REVIEW_REQUESTED`, `REVIEW_APPROVED`, `REVIEW_CHANGES_REQUESTED`, `REVIEW_ENDORSED` | `project/ReviewService` (026) | the four review notifiers (B6) | — |
| `execution.run_completed` | `RunStatusService` (028); until B6 the dispatcher parks each row `DEAD` with "No handler claims the event type" (028 §3) | `RunCompletedNotifier` (B6) | — |
| `ITEM_ASSIGNED` | `tracker/IssueService` (030) | `ItemAssignedNotifier` (B6) | — |

`ItemAssignedNotifier`'s producer is 030's. Its payload is pinned here by `ItemAssignedPayloadTest` (B6). No test
in this plan drives it end to end, so it needs no `Awaits-030`.

## 4. Telemetry

026 §4's scheme, unchanged. One `ActivitySource` and one `Meter` per module from `TcmsTelemetry.For("Documentation")`
and `TcmsTelemetry.For("Integration")`. Spans are named `documentation.<op>` / `integration.<op>` in snake case.
Metrics are `tcms.documentation.*` / `tcms.integration.*` with a unit. Spans may carry `tcms.company.id`,
`tcms.project.id` and `tcms.user.id`. **Metrics never carry an id.** No webhook URL, token, credential, email
address or page text goes into any attribute or log message. A webhook URL *is* the credential (`WebhookPoster`'s
comment). Outbound calls to trackers and webhooks get `HttpClient` client spans from 026 O2's instrumentation
without any code here, and every handler run gets O2's `outbox.dispatch` span.

| Task | Spans | Metrics |
|---|---|---|
| B2 | `documentation.page.save`, `documentation.page.search` | `tcms.documentation.page.saved` (`{page}`; `outcome` = `created`\|`edited`\|`refused`) |
| B3 | `integration.tracker.call` (`provider`, `operation`), `integration.tracker.issue.create` | `tcms.integration.tracker.calls` (`{call}`; `provider` = `jira_cloud`\|`jira_dc`\|`azure_devops`\|`fake`, `outcome` = `ok`\|`unavailable`\|`refused`), `tcms.integration.tracker.cache` (`{lookup}`; `result` = `hit`\|`miss`), `tcms.integration.outbound.refused` (`{request}`; `verdict`) |
| B4 | `documentation.link.write` | `tcms.documentation.links.written` (`{link}`; `kind` = `block`\|`external`\|`issue`\|`plan_document`, `op` = `create`\|`delete`\|`relabel`) |
| B5 | `documentation.artifact.write`, `documentation.file.upload` | `tcms.documentation.file.uploaded` (`{file}`; `owner` = `artifact`\|`doc_page`, `outcome` = `stored`\|`refused`), `tcms.documentation.file.size` (`By`, histogram) |
| B6 | `integration.notification.deliver` (`channel_kind`, `event_type`) | `tcms.integration.notification.deliveries` (`{delivery}`; `channel_kind` = `slack`\|`teams`\|`email`, `event_type`, `outcome` = `sent`\|`failed`) |

G1 runs the telemetry smoke (plan-format §5) against `deploy/local/`. It checks that every signal above reaches
Tempo and Prometheus through Grafana's datasource proxy, and that a log line carries one of those traces' ids in
Loki.

## 5. How the two modules are built

025 §3's method, as in 026 §5: scaffold the tables, have `Q` tasks port the Java integration tests and prove them on
Java, then `B` tasks port the code with unit tests. Each `B` task takes its operations off the stub table and moves
its ledger rows.

- **Authentication and permissions are 026's.** Every endpoint is behind 026 B3's authentication handlers and
  `RequirePermission("<permission>")`. Code checks permissions, never role names. HTTP tests sign in through
  `SessionTokenProvider` (`POST /auth/login`, both targets). The Java `ExternalLinkEndpointTest` mints tokens with
  `SessionTokens`, and its port signs in instead.
- **Endpoints** are one `<Resource>Endpoints.cs` per Java controller (025 D9), over the generated contract models,
  mapped before `MapContractStubs`. The 48 operations split by task: B2 7, B3 13, B4 12, B5 10, B6 6.
- **Uploads.** `ArtifactFileController#register` and `DocPageAttachmentController#attach` take
  `multipart/form-data`. Their endpoints call `.WithUploadLimits(options)` (025 D37). They store through
  `Tcms.Storage`'s `IAttachmentStore`, on the storage roots as 027 left them: 027 sets the roots in the harness and
  moves the root probe to start-up (025 D37's reversal). This plan adds no `Storage:*` key.
- **Native SQL keeps its text.** The 10 native queries in `queries.tsv` for these modules
  (`DocPageRepository#search`, `CatalogueFacts` ×2, `PlanFacts` ×3, `ReportFacts`,
  `ArtifactRepository#isSupersedingSomething`, `DocBlockRepository#count*` ×2) are ported with `FromSql`/`SqlQuery`
  and the SQL text kept, each with its Java `file:line` in a comment. The 25 JPQL/derived ones become LINQ where EF
  can say them (026 B2's rule). `doc_page.path`
  is `ltree`: bind it with `CAST(@p AS ltree)` (qa-api-dotnet.md "Facts").
- **Outbox handlers** register with `services.AddOutboxHandler<TEvent, THandler>(eventType)` and read the payload
  into their own record (025 D36). Producers record through `IOutbox` in the writer's unit of work. `DOC_LINKS_CHANGED`
  is coalesced, as the Java's `recordCoalesced`.
- **Settings.** The secret is required with no default and no value in any committed `appsettings*.json`. It is
  bound with `ValidateOnStart`, and 026 D4's `ConfigConventionTests` holds it:
  - `Tcms:Integration:SecretKey` — Base64 of exactly 32 bytes (D5). The harness generates one per run.
  - `Tcms:Integration:Outbound:AllowPrivateHosts` — default `false` (D3).
  - `Tcms:Integration:Mail:FromAddress` — default `tcms@localhost`, the Java's.
  - `Tcms:Integration:Tracker:Fake` — default `false` (D4).
- **Mail** for email channels goes through MailKit over 026 §5's `Tcms:Mail:*` relay settings. There is no second
  relay section. Like the Java, an install with no relay configured reports the failure at delivery, not at start.
- **Test doubles for external services.** The Java tests use an unreachable loopback port (`127.0.0.1:1`) for
  webhooks, and `FakeTrackerAdapter` under the `tracker-fake` profile for trackers; the ports keep both. A unit test
  that needs an answering server uses a stub `HttpMessageHandler` in its unit project. That covers
  `TrackerTransportTest`'s `MockRestServiceServer`, which intercepts at the request factory the same way. An
  integration test that needs one uses an in-process HTTP stub in `Harness/`, as 026 Q2's `StubGithub` does, on
  `127.0.0.1` with `AllowPrivateHosts` on for that fixture's host. Such a test is `DotnetOnly`. The Java in compose
  runs with `allow-private-hosts` false, so its `OutboundUrlGuard` refuses `host.docker.internal` and any loopback
  stub. The 026 §5 `host.docker.internal` approach therefore cannot reach a double from the Java target here (D1).
- **Unbuilt .NET types in `DotnetOnly` tests** are reached through a `Harness/<Module>Binding` whose members throw
  `NotImplementedException("<task>")`, the 025 D32 pattern. The `B` task binds it and edits no test. This covers
  the Java tests that `@Autowired` a service (`NotificationChannelService`, `TrackerBindingService`, …,
  `DocReviewImpact`), and the notifier handlers the two end-to-end delivery tests need.

**What a halfway stop leaves:** each landed task's tests and coverage are green over its own files. The whole suite
has not run, and the acceptance tests written by `Q` tasks have not run together until G1.

## Decisions

**D1 — The 19 `integration` operations get `BothBackends` route tests written here, because the Java tests drive
services.** `NotificationChannelTest`, `TrackerConnectionTest` and `TrackerIssueEndpointTest` call
`NotificationChannelService`, `TrackerBindingService`, `TrackerIdentityService` and `TrackerIssueService` directly.
No Java test sends a request to `NotificationChannelController`, `TrackerBindingController`,
`TrackerIdentityController` or `TrackerIssueController`.

| Option | Verdict | Why |
|---|---|---|
| Port only the service tests (`DotnetOnly`) and leave the routes to 033's contract tests | rejected | 19 operations would leave the stub table with no HTTP test of their status codes, permission gates or response shapes before cutover. A route wired to the wrong permission would pass every gate in this plan |
| Q3 also writes one `BothBackends` class per controller, proven on Java, asserting only what needs no outbound call | **chosen** | Proven against Java like every other HTTP test (025 D17). It is limited to the gate (anonymous `401`, member without the permission `403`), another company's id (`404`), validation `400`s, reads and deletes over SQL-seeded rows, and the rule that no response body carries a credential. Anything that reaches a tracker or a webhook stays in the `DotnetOnly` service tests, because the Java in compose refuses every destination a test could stub (§5) |

Each new class cites the Java controller method (`endpoint-map.tsv`'s `file:line`) in place of a Java test.

**D2 — Outbound HTTP uses named `HttpClient`s with the Java's limits and no resilience pipeline.**

| Option | Verdict | Why |
|---|---|---|
| `Microsoft.Extensions.Http.Resilience`'s standard handler (retry, circuit breaker, timeouts) | rejected | The Java retries nothing at the HTTP layer. A notification is retried by the outbox's backoff (025 D36), and a failed tracker read renders "unavailable". A retried webhook `POST` posts the message twice, and `NotificationDeliveryTest` counts attempts |
| `IHttpClientFactory` named clients (`tracker`, `webhook`) on `SocketsHttpHandler`, with the Java's numbers: connect 5 s, response 10 s, the tracker client's redirects off (`AllowAutoRedirect = false`, the Java's `DONT_FOLLOW`), and a tracker body capped at 1 MiB (`TrackerClient.withinCap`) | **chosen** | Same observable behaviour. Client spans come from 026 O2 |

**D3 — `OutboundUrlGuard` ports the Java's resolve-then-check, with its mirrored-source markers kept.**

| Option | Verdict | Why |
|---|---|---|
| Check the address actually connected to, in `SocketsHttpHandler.ConnectCallback` | rejected for the port | It would close the gap between check and connect, but it changes when and how a refusal surfaces: an `HttpRequestException` mid-send instead of a `Verdict` before it. It would also diverge from the source that `tracker/imports/ImportUrlGuardMirrorsTheOutboundGuardTest` (030) compares byte for byte |
| Port `check(url)` as written: `MALFORMED`, `NOT_HTTPS`, `UNRESOLVABLE`, `PRIVATE_DESTINATION`, `ALLOWED`. Https only. Resolve **every** address with `Dns.GetHostAddressesAsync` and refuse any private, loopback, link-local or unique-local one, unless `Tcms:Integration:Outbound:AllowPrivateHosts`, which skips resolution entirely | **chosen** | The Java behaviour (025 §2). The C# keeps the `// ---- BEGIN MIRRORED SOURCE ----` / `// ---- END MIRRORED SOURCE ----` block (Java lines 108–184) so 030 can port the mirror test against it. The check-to-connect gap is the Java's too; closing it is a change for after cutover |

`WebhookPoster` keeps the Java's asymmetry. A refused verdict on a **webhook** is a warning that names the verdict,
never the URL, and the post proceeds; it also counts `tcms.integration.outbound.refused`. On a **tracker** it is a
refusal (`TrackerUnavailableException`).

**D4 — The tracker fake is a setting, not a profile, and it ships in `src/`.** The Java selects
`FakeTrackerAdapter` with `@Profile("tracker-fake")`, and the two real adapters with `!tracker-fake`.

| Option | Verdict | Why |
|---|---|---|
| Move the fake into the test project and swap it in with `ConfigureTestServices` | rejected | The Java ships it in main as the fault switch for the tracker states (down, issue not visible, never connected) that no screen can otherwise reach. CLAUDE.md: "Build the fault switch before the feature it proves". Its ledger row is a port, not a test helper |
| `Tcms:Integration:Tracker:Fake` (default `false`) read at registration: `true` registers `FakeTrackerAdapter` as the only `ITrackerPort`, `false` registers `JiraAdapter` and `AzureDevOpsAdapter` | **chosen** | Same exclusivity as the two profiles. `TrackerIssueEndpointTest`'s port sets it on its fixture's host |

**D5 — Integration credentials are AES-256-GCM under their own key.** `SecretCipher` ports to
`System.Security.Cryptography.AesGcm`: a 96-bit nonce stored with the ciphertext and a 128-bit tag, as the Java's
`GCMParameterSpec`. The key is `Tcms:Integration:SecretKey`, Base64 of exactly 32 bytes, refused at start when blank,
not Base64 or the wrong length, with the Java's messages. It stays separate from 026's `Tcms:Auth:ProviderSecretKey`,
for the Java's reason (`application.yml:157`): a rotation's reach is one subsystem. Nothing Java encrypted is read
(025 D2).

**D6 — Page search keeps the Java's native full-text SQL.**

| Option | Verdict | Why |
|---|---|---|
| Restate it in LINQ with Npgsql's `EF.Functions.ToTsVector`/`WebSearchToTsQuery` | rejected | A second spelling of the ranking is a second, silently different answer. `DocPageRepository`'s own comment refuses to restate the order outside the native query |
| `SqlQuery`/`FromSql` with the SQL text from `DocPageRepository.java:171`, then load the pages by id and re-impose the order it returned, as the Java's `findLiveInProjectByIds` does | **chosen** | Same rows, same order. `DocPageEndpointTest`'s `Searching` group asserts both |

**D7 — `TrackerCache` ports the Java's own LRU, not `IMemoryCache`.**

| Option | Verdict | Why |
|---|---|---|
| `IMemoryCache` with `SizeLimit` and per-entry TTLs | rejected | Its compaction evicts a percentage by priority and age, not least-recently-used one at a time, so `TrackerCacheTest`'s eviction assertions have no counterpart |
| A port of the class: key `(userId, bindingId, issueId)`, hit TTL 60 s, miss TTL 10 s, 2,000 entries, access-ordered eviction, time from `TimeProvider` | **chosen** | The per-user key is the leak boundary both `TrackerCacheTest` and `TrackerIssueEndpointTest` pin, and it ports one to one |

**D8 — No git library and no markdown library.** The Java has neither. Two things in it could be taken for one.
"Git" here is a commit-id rule: `ExternalLinkService`'s `SHA` pattern `[0-9a-fA-F]{7,40}`, the same rule as
028's `RunEdit`. A page is typed blocks in a JSONB column (`DocBlock`, `BlockContent`, `PageContent`), not markdown
text. So `GitObjectNameRuleTest` is ported as what it is: a source-text check that every declaration of the rule
under `backend-dotnet/src/` spells the same pattern, and that there are exactly two, in `ExternalLinkService` and
`RunEdit`. The C# declaration form is the one 028 used for `RunEdit`. B4 reads it there and declares
`ExternalLinkService`'s identically. If 028 left no single form the check can match, B4 records the form it fixes
as a `D<n>`.

**D9 — The registration methods are `AddTcmsDocumentation()` and `AddTcmsIntegration()` (B1, 2026-12-19; 028 D9).**
Reading 1: `AddDocumentation()` / `AddIntegration()`, as this plan wrote them. Reading 2, **chosen**: every module's is
`AddTcms<Module>()`.

**D10 — Each module gates through its own internal `ProjectScope` over `IProjectAccess`, not `RequirePermission` (B1,
2026-12-19; 028 D10).** Reading 1: §5, every endpoint declares `RequirePermission`. Its `403` names the permission key,
which the Java never did, and it turns the Java's bodiless `404` on an unreachable project into a `403`. Reading 2,
**chosen**: neither Java module has a `@PreAuthorize`; its services ask `ProjectService` (`writeGranted` 28 calls,
`readGranted` 9, `readVisible` 5). B2 creates `Tcms.Documentation/ProjectScope.cs` and B3
`Tcms.Integration/ProjectScope.cs`, shaped like `Tcms.Execution/ProjectScope.cs`, which is internal to a module they
may not reference. A read on an unreachable project is a bodiless `404`; a `403` names the action, never the key.

**D11 — The idempotency cap is `const int MaxIdempotencyKey = 200;`, and no declaration count can go red (B1,
2026-12-19; 028 D5, D11).** Reading 1: B2's trap, a pinned count of `MAX_IDEMPOTENCY_KEY` declarations. Reading 2,
**chosen**: 028's `IdempotencyKeyCapTests` pins no count. It checks that every `MaxIdempotencyKey` under `src/` is
200, and that each project declares at least as many as it has `*Endpoints*.cs` files naming `"Idempotency-Key"`. A
constant spelled any other way is invisible to it and fails the second check.

**D12 — G1's coverage base is the merge of 028, `dc8cdae7` (B1, 2026-12-19; 027 D30, 028 D12).** Reading 1: the commit
that added this plan file, which predates 027 and 028, so it lists their files too. Reading 2, **chosen**:
`git diff --name-only --diff-filter=d dc8cdae7 HEAD -- backend-dotnet/src`.

**D13 — Two harness facts for every `Q` task (B1, 2026-12-19; 028 D13).** (1) A test of an anonymous caller's `401`
passes on the .NET stub, because deny-by-default answers before the `501`: keep it and count it apart. (2) Seeds go in
`Harness/Seed` (a partial class, one `Seed.<Area>.cs` per area), which pools; a new `NpgsqlConnection` per statement
runs the macOS ephemeral ports out.

**D14 — Uploads read their form by hand, and a download's filename is made header-safe (B1, 2026-12-19; 028 D17,
D28 (2)).** Reading 1: §5, `IFormFile` binding with `.WithUploadLimits(options)`, and the Java's
`filename="…"` header. Reading 2, **chosen**: `IFormFile` binding answers an over-limit body with the framework's
envelope, so B5 calls `Request.ReadFormAsync`, maps `InvalidDataException` to `ProblemResults.PayloadTooLarge` and
still applies `.WithUploadLimits(options)`. Kestrel answers `500` for a non-ASCII header and `TestServer` does not
check, so a name outside ASCII travels as RFC 6266 `filename*` beside an ASCII `filename`, as
`Tcms.Execution/Attachments/EvidenceEndpoints.Disposition` does.

**D15 — Two of Q1's groups need only B2's operations (Q1, 2026-12-19).** Reading 1: the plan and B2's block, the
nested `DocPageEndpointTests+Traceability` stays red on `501` until B4, and `PlanDocumentEndpointTests` turns green in
B4. Reading 2, **chosen**: the Java seeds `Traceability`'s links by SQL, so its 4 tests only create, edit, delete and
read pages; `PlanDocumentEndpointTests+Depth` (4) only creates and reads them. Expect all 8 green in B2. The same
holds for the two `ImageBlocks` tests that upload nothing. No gate filter changes: B4's and B5's still run them.

**D16 — The plan document's two `409`s carry members the contract does not declare (Q1, 2026-12-19).**
`PlanDocumentController` sets `pageId` on one and `planId` on the other; `openapi.yaml`'s `Problem` declares neither,
no client reads them, and the Java test asserts only `$.detail`. Q1 asserts only `detail`, through `ServedJson.Text`,
because the typed `Problem` read refuses an unknown member. For B4: Reading 1, leave them out, as the contract does.
Reading 2, **chosen**: send them as the Java does (025 §2). No test holds either reading.

**D17 — Delivery-waiting tests dispatch for themselves on .NET (Q2, 2026-12-19).** Reading 1: `OutboxDelivery` (027 Q6)
waits for the target's own dispatcher on both targets, and it and `Seed.OutboxRequeuedAsync` stay as 027 wrote them.
Reading 2, **chosen**: under Reading 1 no B task could turn these tests green. The shared .NET host's clock is a fake
that nothing advances, so its dispatcher never ticks, and `now() - interval '1 hour'` is later than that clock. On
.NET each poll now runs one dispatcher pass in the company's scope, as 028's `TrackerEventDelivery` does, and the
re-queued row is due at the epoch. Java's path is unchanged and no test or assertion changed. It covers 027's four
`AiProposalEndpointTests` `Verifies_*` delivery tests (B4's) and Q2's three in `ExternalLinkEndpointTests+IssueLinks`.

**D18 — One Q2 test is already green on .NET (Q2, 2026-12-19).** Reading 1: the Q2 block, every new test is red on
`501` or `NotImplementedException` on .NET. Reading 2, **chosen**:
`ArtifactEndpointTests+Qualifier.Should_ServeAQualifierPerKey_When_PermissionsAreRead` calls only
`GET /me/permissions`, which 026 ported, as the Java test does, so it is green and stays so.

**D19 — Three delivery tests and 19 anonymous ones are already green on .NET (Q3, 2026-12-19).** Reading 1: the Q3
block, the new tests are red for the right reason. Reading 2, **chosen**: `NotificationDeliveryTests`'
`Should_RecordOneOccurrenceWithItsPayload_*` and `Should_RecordNothing_*`, and `ReviewNotificationTests`'
`Should_RecordAndDeliverNothing_When_ReviewIsSwitchedOff`, assert only what the producers record. 026 and 028 ported
those, so they are green and stay so. The 19 route tests of an anonymous `401` are green as D13 says.

**D20 — The delivery fixtures write their channel by SQL (Q3, 2026-12-19).** Reading 1: the Java tests create it
through `NotificationChannelService`. Reading 2, **chosen**: through the binding every test would stop at `B6` in the
arrange and the dispatcher would never run, so the recorded red (no delivery row, `LastError` naming `B6`) could not be
seen. `Harness/NotificationDeliverySeeder` seals the webhook in D5's layout under the host's key. The service's own
create is covered by `NotificationChannelTests`. The threshold and disabled-channel tests also assert the event is
`SENT`, so an empty ledger cannot pass while nothing handles it.

**D21 — The route tests include the writes that make no outbound call (Q3, 2026-12-19).** Reading 1: D1 and the Q3
block, refusals, SQL-seeded reads and deletes. Reading 2, **chosen**: channel create and update, binding create and
patch, identity connect and rotate, and an issue replay answered from a seeded ledger row also call nothing, and they
are the only HTTP proof of `201`/`200`/`409`, `Location` and that a write echoes no credential. All pass on Java.

## Open questions

None.

## 6. Tasks

### B1 — The two projects, their tables, and the unit test projects

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `src/Tcms.Documentation` and `src/Tcms.Integration` exist, with `AddDocumentation()` and
`AddIntegration()` registrations called by `TcmsApp`, each registering its assembly as a model module. Each
references only foundation projects. The 12 tables of §3 are scaffolded into each project's `Persistence/` by
`tools/scaffold.sh`. `tests/Tcms.Documentation.UnitTests` and `tests/Tcms.Integration.UnitTests` exist in
`Tcms.slnx`, each with a registration test. `SchemaModelTests` (025 Q2) and the architecture tests stay green. Plan
028's starting facts and Decisions have been read, and any contradiction with this plan is a dated `D<n>` here.
**Depends on:** — (precondition: plan 028 filed)
**Budget:** ~95k — floor 25k, `be-dotnet` skills 8k, 028's Status and Decisions 6k, plan §3 §5 4k, `be-dotnet.md`
"Entities" and `tools/scaffold.sh` 6k, the Java entities of 12 tables (~1,270 lines) 14k, scaffold output read-back
8k, project and test files 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ArchitectureTests`, the two new unit test projects one per call, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, `uv run scripts/dotnet-port/check.py` from the
repo root. Do not run the unfiltered suite.

- `tools/scaffold.sh Documentation doc_space doc_page doc_block doc_page_version doc_link artifact`;
  `tools/scaffold.sh Integration notification_channel notification_subscription notification_delivery
  tracker_binding tracker_identity tracker_issue_creation`.
- Every Java entity name equals EF's singular of its table as read on 2026-12-16. Check it against the
  `@Table` mappings. A difference is a row in `TcmsPluralizer.JavaNames` (025 D29), never a hand edit.
- `doc_page.path` is `ltree` and `doc_block` content is JSONB. Record in As built what the templates scaffold them
  as. A template change for either is a `D<n>` (025 D27's rule for template rules).
- Ledger: each scaffolded entity row → `scaffolded` with its `dotnet_type`.
- **Not in B1:** any behaviour or endpoint (B2–B6).
- **As built (2026-12-19):** both projects exist, registered by `AddTcmsDocumentation()` / `AddTcmsIntegration()` (D9)
  after `AddTcmsExecution()` in `TcmsApp`, not in `ProvisioningVerb`. Each references the five foundation projects.
  `ModuleRules` has both rows and `Tcms.Integration` joined `Leaves` (Java: "integration is a leaf"); the Java allows
  `integration` only `api`, `tenancy` and `project`, and the row here is the plan's wider five. `scaffold.sh` wrote
  6 entities and 6 configurations per module. All 12 are `ICompanyOwned`, with no navigation, and foreign keys that
  leave the module (`project`, `test_plan`, `attachment`) are scalar ids. No `TcmsPluralizer.JavaNames` row, template
  rule or `unversionedTables` entry was needed: the five `lock_version` tables (`doc_page`, `artifact`,
  `notification_channel`, `tracker_binding`, `tracker_identity`) all carry `@Version` in Java.
  - What the templates produced: `doc_page.path` → `Microsoft.EntityFrameworkCore.LTree`; `doc_page.search_vector`
    (trigger-maintained) → a plain `NpgsqlTsVector?` that no writer sets; `doc_block.content`,
    `doc_page_version.snapshot`, `notification_channel.config` and `tracker_binding.config` → `string` with
    `HasColumnType("jsonb")`; `bytea` → `byte[]`; `timestamptz` → `DateTime`.
  - `tests/Tcms.Documentation.UnitTests` and `tests/Tcms.Integration.UnitTests`: `<Module>Services.Build()`,
    `<Module>RegistrationTests`, `ScaffoldedMappingTests`, 13 tests each. `TcmsModelTests` lists the 12 tables in both
    sets. Ledger: 12 rows `pending` → `scaffolded`.
  - Gate: build 0 warnings; `dotnet format --verify-no-changes` exit 0; architecture 38/38; documentation unit 13/13;
    integration unit 13/13; `~Schema` 85/85; `check.py` `ok`. Also run: server unit 59/59.

### Q1 — Documentation pages, page attachments and the plan document, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** First, `[Category("Awaits-029")]` is removed from every test that carries it. The list comes from
`grep -rln 'Awaits-029' backend-dotnet/tests`, never a fixed list. It holds at least 026 Q6's document-subject
review tests, 027 Q6's `AiProposalEndpointTests` page, link and `proposal_accepted` cases, and 028 Q3's
`DefectLinks` tests naming a `bindingId` (§2's table). The As built names each test, with the plan that created its
category and the task that turns it green per §2's table, and gives the count per creating plan against 027's and
028's recorded counts. Then, in `tests/Tcms.IntegrationTests/Documentation/`, the intent of
`DocPageEndpointTest`, `DocPageAttachmentEndpointTest` and `PlanDocumentEndpointTest` is ported, one .NET class per
Java class, each citing it. Each Java `@Nested` group becomes a nested fixture of the same name. The
`BothBackends` tests **pass against the Java backend** in compose, and so do the formerly `Awaits-029`
`BothBackends` tests. Against .NET every new test is red on `501` or `NotImplementedException`, and nothing else.
The formerly `Awaits-029` tests are red for the reason recorded per test.
**Depends on:** B1 (the entities the seeds use; same solution).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 §5 4k, the 3 Java classes (2,852 lines) 32k,
the harness (`Seed.cs`, `SessionTokenProvider.cs`, `BothBackendsTest.cs`, `DotnetOnlyTest.cs`) 6k, the
`Awaits-029` grep and edits 4k, 8 files written 22k, two runs' read-back 10k, churn ×1.2
**Gate: own tests** — from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in `backend-dotnet/`: `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Documentation.&TestCategory=BothBackends"`
(all pass), the same on Java over the formerly `Awaits-029` `BothBackends` tests by name (all pass), `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Documentation."` (red only on `501`/`NotImplementedException`,
counted from the TRX), the 025 filter `FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops`
(still green); `docker compose down` (`-v` only if this session created `.env`). Do not run the unfiltered suite.

- The Java seeds by SQL: `test_case`, `suite`, `test_plan`, `case_health`, `doc_link`. Port those inserts as `Seed`
  helpers, as `tcms_owner` with the company GUC set in each transaction.
- `DocPageAttachmentEndpointTest` reads `AttachmentStore`, and on the Java target the blob is in the container's
  volume. Split each such test. Its HTTP-observable half is `BothBackends`. Its store half is `DotnetOnly`, through
  `IAttachmentStore` on the in-process host.
- `DocPageEndpointTest` reaches `DocReviewImpact` directly. That part is `DotnetOnly`, through
  `Harness/DocumentationBinding` (throws `NotImplementedException("B2")`).
- Ledger: each Java test class → `ported` to its .NET class.
- **Not in Q1:** making any test green (B2, B4, B5).
- **As built (2026-12-19):** `tests/Tcms.IntegrationTests/Documentation/` holds `DocPageEndpointTests` (five files),
  `DocPageAttachmentEndpointTests` and `PlanDocumentEndpointTests`, a nested fixture per Java `@Nested` class. Java's
  91 / 24 / 26 `@Test` are all there. Added: `DocPageEndpointTests+GatesInProcess` (the one `DocReviewImpact` test),
  `DocPageAttachmentEndpointTests+WritesInProcess` (the store halves of two tests; their HTTP halves are in `Writes`),
  and an `Anonymous` fixture per class (16 cases). Ledger: 24 rows → `ported`.
  - Harness: `DocPageSeeder` + `DocPageWorld` (also `CoverageCases`, `PlanDocumentCatalogue`), `DocPageBodies`,
    `Seed.Documentation.cs` (`DocLinkAsync`), `DocumentationProbe` (`BothBackendsTest.DocRows`), `PlanDocumentFlow`,
    `DocumentationBinding.DraftDocPagesAsync(host, companyId, projectId, ct)` (throws `"B2"`), `DocPageClient` extended,
    `DocPageAttachmentClient`, `PlanClient.*Document*`, `SessionTokenProvider.SignInAsync(SeededAccount, api, ct)`,
    `ServedJson.Text(member)`.
  - `Awaits-029` removed: 12 attributes, and the `Doc` row's category in `Harness/ReviewSubjectRows`. 14 tests: 026
    Q6 3, 027 Q6 8, 028 Q3 3, which is what 027's As built and 028's Status recorded. Three doc comments still name
    `Awaits-029` (`AiProposalEndpointTests.cs`, its `.Verifies.cs`, `ReviewImpactEndpointTests.cs`), so the `grep -rln`
    still lists those files: the removal was the only edit allowed (026 D3). Under `Tcms.IntegrationTests.`:

    | Test | Created by | Green in | Red on .NET today |
    |---|---|---|---|
    | `Project.ReviewSubjectDirectoryTests.Should_HaveExactlyOneDirectory_When_TheSubjectTypeIs(Doc)` | 026 Q6 | B2 | 0 directories claim `Doc` |
    | `Project.ReviewSubjectDirectoryTests.Should_AnswerNothing_When_TheSubjectDoesNotResolve(Doc)` | 026 Q6 | B2 | `Sequence contains no matching element` |
    | `Project.ReviewImpactEndpointTests.Sources_Should_FoldTheDraftPagesIn_When_TheProjectHasADraftDocumentationPage` | 026 Q6 | B2 | `DraftDocPages` 0, expected 1 |
    | `Repository.AiProposalEndpointTests.Verifies_Should_CarryTheClaimsBackExactlyAsFiled_When_AProposalClaimsOneBlock` | 027 Q6 | B2 | `501` |
    | `Repository.AiProposalEndpointTests.Verifies_Should_BeFiledAndRefusedAtAccept_When_TheClaimNamesABlockThatIsGone` | 027 Q6 | B2 | `501` |
    | `Repository.AiProposalEndpointTests.Verifies_Should_Answer400_When_TheBlockIsOnAnotherPageOfTheProject` | 027 Q6 | B2 | `501` |
    | `Repository.AiProposalEndpointTests.Verifies_Should_Answer400AtFileTime_When_TheRelationshipIsOutsideTheThree` | 027 Q6 | B2 | `501` |
    | `Repository.AiProposalEndpointTests.Verifies_Should_LinkTheCaseToTheClaimedBlockOnly_When_APersonAccepts` | 027 Q6 | B4 | `501` |
    | `Repository.AiProposalEndpointTests.Verifies_Should_WriteTheRelationshipSent_When_TwoClaimsBecomeTwoLinks` | 027 Q6 | B4 | `501` |
    | `Repository.AiProposalEndpointTests.Verifies_Should_WriteOneLink_When_TheEventIsDeliveredTwice` | 027 Q6 | B4 | `501` |
    | `Repository.AiProposalEndpointTests.Verifies_Should_LoseTheLinkAndKeepTheCase_When_ThePageIsDeletedBetweenAcceptAndDelivery` | 027 Q6 | B4 | `501` |
    | `Execution.ExecutionEndpointTests+DefectLinks.Should_FallBackToExternal_When_TheProjectHasNoSuchBinding` | 028 Q3 | B3 | `500` |
    | `Execution.ExecutionEndpointTests+DefectLinks.Should_HoldOneRow_When_TheBackstopFollowsALinkThatNamedTheBinding` | 028 Q3 | B3 | `500` |
    | `Execution.ExecutionEndpointTests+DefectLinks.Should_NameTheResolvedTracker_When_ABindingIsSent` | 028 Q3 | B3 | `500` |

    The `500` is `PendingTrackerBindingDirectory`'s `NotImplementedException("029")`, read from the code: the host log
    is not in the test output.
  - Evidence: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0. Java:
    `~.Documentation.&TestCategory=BothBackends` 161/161, the released `BothBackends` tests by name 15/15 (the 12, plus
    3 `Verifies_*` the filter also matches). .NET: `~.Documentation.` 164 = 148 red on `501`, 16 green (anonymous
    `401`); the 025 filter 173/173; `check.py` `ok`. No `src/` file changed, so no coverage floor applies.
  - Unverified: on .NET every new non-anonymous test stops at its first `501`, so nothing past it has run there.

### Q2 — Artifacts, artifact files, external and issue links, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Documentation/`, the intent of `ArtifactEndpointTest`,
`ArtifactFileEndpointTest` and `ExternalLinkEndpointTest` is ported, one .NET class per Java class with its
`@Nested` groups as nested fixtures. The `BothBackends` tests pass against Java and are red on
`501`/`NotImplementedException` on .NET.
**Depends on:** Q1 (same test project).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 3k, the 3 Java classes (2,892 lines) 32k, the
artifact, external-link and issue-link operations in the contract 4k, 8 files written 24k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands with the same filters, with Q1's .NET counts unchanged. Do not run the
unfiltered suite.

- The Java seeds `artifact`, `report_artifact`, `report_job`, `test_plan`, `suite`, `test_case` and
  `tracker_binding` by SQL. Port those as `Seed` helpers. A pinned report needs only those rows, not 031's code.
- `ExternalLinkEndpointTest` mints tokens with Java's `SessionTokens`; the port signs in through
  `SessionTokenProvider`.
- `ArtifactFileEndpointTest`'s store assertions split as Q1's attachment ones do.
- **Not in Q2:** making any test green (B4, B5).
- **As built (2026-12-19):** `tests/Tcms.IntegrationTests/Documentation/` holds `ArtifactEndpointTests` (five files),
  `ArtifactFileEndpointTests` and `ExternalLinkEndpointTests` (three files), a nested fixture per Java `@Nested` class.
  Java's 84 / 19 / 48 `@Test` are all there. Added: `ArtifactFileEndpointTests+RegistrationInProcess` (1) and
  `+RemovalInProcess` (3), the store halves of four tests, and an `Anonymous` fixture per class (13 cases). Ledger: 30
  rows → `ported` (`ExternalLinkEndpointTest.Row` → `Harness.StoredDocLink`).
  - Harness: `ArtifactSeeder` + `ArtifactWorld`, `CaseLinkSeeder` + `CaseLinkWorld`, `ArtifactBodies`,
    `CaseLinkBodies`, `Seed.Artifact.cs`, `Seed.Tracker.cs` (`TrackerBindingAsync`, `DeleteTrackerBindingAsync`),
    `DocumentationProbe` extended, clients `Api.Artifacts/ExternalLinks/IssueLinks(token)`.
  - `OutboxDelivery` and `Seed.OutboxRequeuedAsync` changed (D17). The .NET arm was run once by a temporary test, since
    deleted: a `documentation.links_changed` row with a `{}` payload reached `SENT`, was re-queued and reached `SENT`
    again.
  - The multipart `artifact` part goes out as the SPA sends it: filename `blob`, `application/json`.
  - Evidence: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0. Java:
    `~.Documentation.&TestCategory=BothBackends` 325/325; with `~AiProposalEndpointTests.Verifies` 336/336 after D17.
    .NET: `~.Documentation.` 332 = 302 red on `501`, 30 green (Q1's 16 and Q2's 13 anonymous `401`, and D18's one);
    Q1's 164 are unchanged; the 025 filter 173/173; `check.py` `ok`. No `src/` file changed, so no coverage floor
    applies.
  - Unverified: on .NET every new test but the 14 green stops at its first `501`. The three issue-link delivery tests
    have never delivered a link event a real write recorded, outside Java.

### Q3 — Tracker connections and issues, notification channels and deliveries

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Integration/`, the intent of `TrackerConnectionTest`,
`TrackerIssueEndpointTest`, `NotificationChannelTest`, `NotificationDeliveryTest` and `ReviewNotificationTest` is
ported. They are `DotnetOnly`, because the Java drives services. They reach the unbuilt services and notifier
handlers through `Harness/IntegrationBinding`, whose members throw `NotImplementedException("B3")` or `("B6")`.
Under D1, four new `BothBackends` classes cover the 19 `integration` operations: `NotificationChannelRouteTests`,
`TrackerBindingRouteTests`, `TrackerIdentityRouteTests` and `TrackerIssueRouteTests`. They pass against Java and
are red on `501` on .NET. The harness host sets `Tcms:Integration:SecretKey` (a key generated per run).
**Depends on:** Q2 (same test project).
**Budget:** ~135k — floor 25k, `qa-dotnet` skills 16k, plan §3 §5 D1 D3 D4 5k, the 5 Java classes (1,888 lines)
22k, the 4 controllers and the 19 operations in the contract 8k, 11 files written 26k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands with `FullyQualifiedName~IntegrationTests.Integration.&TestCategory=BothBackends`
on Java (all pass) and `FullyQualifiedName~IntegrationTests.Integration.` on .NET (red for the right reason), plus
Q1's and Q2's .NET filters (unchanged counts). Do not run the unfiltered suite.

- The two end-to-end tests (`NotificationDeliveryTest`, `ReviewNotificationTest`) drive the real 026 `ReviewService`
  and the real 028 `RunStatusService`, `PlanCreateService` and `PlanStatusService`, and they run the real outbox
  dispatcher. Their notifier handlers are bound through the binding, which B6 binds. Their expected red is a missing
  delivery row, with the outbox row's `LastError` naming `NotImplementedException: B6`. Q3 records that
  classification. Registering pending handlers in `src/` instead would change what 027's and 028's dispatcher tests
  see for `RUN_COMPLETED`.
- The RLS arms (both spellings of "no company", the `V4` trap) port onto the harness's `SqlSession`/`TenancyProbe`,
  as 025 Q1's isolation tests do.
- `TrackerIssueEndpointTest` runs on a fixture host with `Tcms:Integration:Tracker:Fake=true` (D4).
- D1's route tests seed rows by SQL and never need an outbound call: refusals, SQL-seeded reads and deletes, and no
  credential in any response body. A row whose credential column must decrypt is not seeded on Java; that case
  stays in the `DotnetOnly` classes.
- Ledger: each Java test class → `ported`.
- **Not in Q3:** making any test green (B3, B6).
- **As built (2026-12-19):** `tests/Tcms.IntegrationTests/Integration/` holds `TrackerConnectionTests` (26),
  `TrackerIssueEndpointTests` (15), `NotificationChannelTests` (18), `NotificationDeliveryTests` (8) and
  `ReviewNotificationTests` (6), one for each Java `@Test`, and the four route classes (95 cases):
  `TrackerBindingRouteTests`, `TrackerIdentityRouteTests`, `TrackerIssueRouteTests`, `NotificationChannelRouteTests`.
  `Harness/IntegrationBinding` answers `Gated<T>` and `Written<T>` (`Harness/ServiceAnswers.cs`) over the contract
  types; `TcmsAppFactory.IntegrationSecretKey` is `Tcms:Integration:SecretKey`, random per factory. Added to the Java's
  intent: a test-only string member each for `authMethod` and an event type the contract's enums cannot say, a seeded
  `tracker_issue_creation` row and in-company counts so the RLS arms cannot pass on empty tables. 16 ledger rows are
  `ported`. D19–D21. Evidence: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0; Java
  `Passed: 95, Total: 95`; .NET `Failed: 146, Passed: 22, Total: 168`, every failure `501`, `B3` or `B6`;
  `.Documentation.` unchanged at 302 red and 30 green; 025's filter 173 passed; `check.py` ok. Unverified: every
  binding member's body, and the 76 route cases past `501`.

### B2 — Documentation pages, blocks, versions, search, and documents under review

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `DocPageEndpointTests` pass on .NET, except the nested `Traceability` group (red on `501`
until B4) and `ImageBlocks` (red on `501` until B5). The formerly `Awaits-029` tests Q1 assigned to B2 pass. Seven
operations are ported and off the stub table: `GET|POST /projects/{projectId}/doc-pages`,
`GET /doc-pages/search`, `GET|PATCH|DELETE /doc-pages/{pageId}` and `PUT /doc-pages/{pageId}/status`. The page
read carries its blocks' links and coverage (`BlockLinks`, `CatalogueFacts`) and its attachments (`PageAttachments`).
`DocReviewSubjects` and `DocReviewImpact` join the `Tcms.Project` directories, and `Harness/DocumentationBinding`
is bound. `DOC_LINKS_CHANGED` is recorded as the Java does. §4's B2 signals are emitted.
**Depends on:** Q3 (every `Q` test exists; same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §5 D6 4k, the Java
(~2,100 lines: `DocPageController`'s seven operations, `DocPageService`, `DocPageWriteService`, `PageContent`,
`PageVersions`, `BlockLinks`, `CatalogueFacts`, `PageAttachments`, the five entities' behaviour, three repositories,
`DocReviewSubjects`, `DocReviewImpact`, the views and inputs) 28k, Q1's tests 8k, ~22 files written 38k, runs 8k,
churn ×1.2 — at the edge; if it runs over, search and versions (`DocPageRepository#search`, `PageVersions`, the
`Searching` group) are the split, as B2b
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Documentation.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~DocPageEndpointTests&FullyQualifiedName!~Traceability&FullyQualifiedName!~ImageBlocks"`, the
formerly `Awaits-029` tests Q1 assigned to B2 by name, `dotnet test tests/Tcms.ArchitectureTests`, the coverage floor
over the files B2 touched, `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `PageContent`'s block-identity rule ports exactly. A submitted id on the page is rewritten in place, an absent id
  is a new block, an id not on the page is a `400`, an omitted block is deleted, and position is array order. Unit
  tests in `Tcms.Documentation.UnitTests` cover each case.
- Search is D6. `CatalogueFacts` and `DocBlockRepository#count*` are native, SQL kept (§5).
- The page create honours `Idempotency-Key` with the Java's cap (`MAX_IDEMPOTENCY_KEY` = 200 in
  `DocPageWriteService`). Read how 028's port of `config/IdempotencyKeyCapTest` counts declarations (028 As
  built). If this declaration moves its count and that test goes red, the test is read-only: record a `D<n>` with
  both readings for G1.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** the link writes (B4); attachment upload (B5).

### B3 — Tracker bindings, identities and issues; credentials and the outbound guard

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `TrackerConnectionTests`, `TrackerIssueEndpointTests`, `TrackerBindingRouteTests`,
`TrackerIdentityRouteTests` and `TrackerIssueRouteTests` pass on .NET. The formerly `Awaits-029` tests Q1 assigned
to B3 pass. Thirteen operations are ported and off the stub table: `/me/tracker-identities` (4),
`/projects/{projectId}/tracker/bindings` (5), `/tracker/connected-members` and `/tracker/issues` (3).
`TrackerBindings` implements `ITrackerBindingDirectory`, and `PendingTrackerBindingDirectory` is deleted.
`TrackerIssueService` records `TRACKER_ISSUE_CREATED`. `SecretCipher` (D5), `OutboundUrlGuard` (D3), the named
clients (D2), `TrackerCache` (D7) and the fake switch (D4) exist. `Tcms.Integration.UnitTests` ports
`CredentialProtectionTest`, `OutboundUrlGuardTest`, `TrackerCacheTest`, `TrackerTransportTest` and
`TrackerIssueCreatedEventTest`. §4's B3 signals are emitted.
**Depends on:** B2 (same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k + `dotnet-config.md` 2k, plan §3 §5 D2–D5 D7 5k, the Java
(~2,150 lines, `integration/tracker/` plus `SecretCipher`, `SecretRedaction`, `SecretHint`, `IntegrationProperties`,
`OutboundProperties`, `OutboundUrlGuard`) 28k, Q3's tracker tests 6k, the five unit tests (~700 lines) 8k, ~26 files
written 40k, runs 6k, churn ×1.2 — at the edge; if it runs over, the two real adapters with `TrackerClient`,
`TrackerAuthHeader` and `TrackerTransportTest` are the split, as B3b
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Integration.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests` (`ConfigConventionTests` over the new
key), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~IntegrationTests.Integration.&FullyQualifiedName~Tracker"`,
the formerly `Awaits-029` tests assigned to B3 by name, B2's gate filter, `dotnet test tests/Tcms.ArchitectureTests`,
the coverage floor over the files B3 touched, `check.py`. Do not run the unfiltered suite.

- Per-person isolation is the service's, not RLS's. Every identity read and write filters `user_id` = the caller.
  `/tracker/connected-members` returns exactly the Java's key set (`TrackerConnectedMemberView`), never the identity
  view.
- "At most one default binding" is the index. "Never zero" is the service.
- The issue create honours `Idempotency-Key` (`TrackerIssueService`'s cap), under B2's trap for the cap test.
- `TrackerTransportTest`'s fixtures port as a stub `HttpMessageHandler` behind the named `tracker` client. Assert
  the request sent and the parse of the answer, as the Java does; the "built and unverified against a real Jira or
  ADO" sentence stays true.
- The `TRACKER_ISSUE_CREATED` payload keeps the Java's member names: 028's `TrackerDefectLinkBackstop` reads it.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B3:** notification channels (B6); issue links on cases (B4).

### B4 — Block links, external and issue links, the plan document, and accepted proposals

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** These pass on .NET: Q2's `ExternalLinkEndpointTests`, Q1's `PlanDocumentEndpointTests`, and the
nested `DocPageEndpointTests+Traceability`. The formerly `Awaits-029` tests Q1 assigned to B4 pass. Twelve
operations are ported and off the stub table: the doc-page block link create, unlink and relabel (3),
`/cases/{caseId}/external-links` (3), `/cases/{caseId}/issue-links` (3) and `/plans/{planId}/document` (3).
`LinkAcceptedProposal` handles `PROPOSAL_ACCEPTED`. `GitObjectNameRuleTests` in `Tcms.Server.UnitTests` ports
`config/GitObjectNameRuleTest` (D8). §4's B4 signals are emitted.
**Depends on:** B3 (`ITrackerBindingDirectory`, which `IssueLinkService` uses; same solution).
**Budget:** ~125k — floor 25k, `be-dotnet` skills 8k, plan §3 §5 D8 3k, the Java (~1,200 lines:
`BlockLinkService`, `ExternalLinkService`, `IssueLinkService`, `PlanDocumentService`, `PlanFacts`,
`LinkAcceptedProposal`, the three controllers and `DocPageController`'s link methods, the inputs and views) 16k,
`GitObjectNameRuleTest` and 028's `RunEdit` port 3k, the tests 8k, ~16 files written 30k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Documentation.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~ExternalLinkEndpointTests|FullyQualifiedName~PlanDocumentEndpointTests|(FullyQualifiedName~DocPageEndpointTests&FullyQualifiedName~Traceability)"`,
the formerly `Awaits-029` tests assigned to B4 by name, B2's and B3's gate filters, the coverage floor over the files
B4 touched, `check.py`. Do not run the unfiltered suite.

- Every link write records `DOC_LINKS_CHANGED` coalesced, as the Java's four `recordCoalesced` sites do.
- `PlanFacts`' three native reads of `test_plan` keep their SQL (§5).
- `GitObjectNameRuleTests` reads the C# under `backend-dotnet/src/` as text. It asserts one pattern,
  `[0-9a-fA-F]{7,40}`, exactly two declarations (`ExternalLinkService.cs`, `RunEdit.cs`), and the rule's own
  accept/refuse cases. Declare `ExternalLinkService`'s rule in the form 028 used for `RunEdit` (D8).
- `LinkAcceptedProposal` reads the payload into its own record, with the member names 027's
  `AiProposalDecisionService` writes.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** artifacts and attachments (B5).

### B5 — The artifact register, artifact files and page attachments

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's `ArtifactEndpointTests` and `ArtifactFileEndpointTests`, Q1's `DocPageAttachmentEndpointTests`,
and the nested `DocPageEndpointTests+ImageBlocks` pass on .NET. Every `FullyQualifiedName~.Documentation.` test is
green. Ten operations are ported and off the stub table: `/projects/{projectId}/artifacts` (5),
`POST /artifacts/files`, `GET /artifacts/{artifactId}/content`, and `/doc-pages/{pageId}/attachments` (3). The two
upload endpoints apply `.WithUploadLimits(options)`. `Tcms.Documentation.UnitTests` ports `ArtifactCirculationTest`.
§4's B5 signals are emitted. Every `documentation` ledger row is non-`pending`.
**Depends on:** B4 (same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k, plan §5 3k, 025 D37 and `Tcms.Storage`'s `IAttachmentStore`
and `AttachmentQueries` 4k, the Java (~1,650 lines: `ArtifactWriteService` 590, `ArtifactController`,
`ArtifactFileController`, `ArtifactService`, `ArtifactFiles`, `ArtifactPeople`, `ReportFacts`, `Artifact`'s behaviour,
`DocPageAttachmentService`, `DocPageAttachmentController`) 22k, the tests 8k, ~18 files written 34k, runs 6k,
churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Documentation.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Documentation."`
(all green), B3's gate filter, the coverage floor over the files B5 touched, `check.py --module documentation
--strict`. Do not run the unfiltered suite.

- Blobs go through `IAttachmentStore` with `AttachmentOwner`, never a string owner (`AttachmentQueries`). The
  storage roots are as 027 left them (025 D37); add no `Storage:*` key.
- The artifact and file registers honour `Idempotency-Key` (`ArtifactWriteService`'s cap), under B2's trap for the
  cap test.
- A pinned report's download route is the reports route, not the register's `/content`, because it costs
  `report:export` (`ArtifactEndpointTest` `PinnedReports`). `ReportFacts` reads `report_job` by native SQL; 031's
  code is not needed.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B5:** notifications (B6).

### B6 — Notification channels, deliveries and the six notifiers

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's `NotificationChannelTests`, `NotificationDeliveryTests`, `ReviewNotificationTests` and
`NotificationChannelRouteTests` pass on .NET. Every `FullyQualifiedName~IntegrationTests.Integration.` test is green.
Six operations are ported and off the stub table: `/projects/{projectId}/notification-channels` (5) and
`/notification-channels/{channelId}/deliveries`. The six notifiers handle `REVIEW_REQUESTED`, `REVIEW_APPROVED`,
`REVIEW_CHANGES_REQUESTED`, `REVIEW_ENDORSED`, `RUN_COMPLETED` and `ITEM_ASSIGNED`. Slack, Teams and email adapters
deliver, and the delivery ledger records each attempt. `Harness/IntegrationBinding`'s B6 members are bound.
`Tcms.Integration.UnitTests` ports `NotificationEventTypeTest`, `NotificationRenderingTest`, `ReviewNotifierTest`,
`ReviewPayloadTest`, `ReviewRenderingTest`, `RunCompletedPayloadTest` and `ItemAssignedPayloadTest`. §4's B6
signals are emitted. Every `integration` ledger row is non-`pending`.
**Depends on:** B5 (same solution).
**Budget:** ~145k — floor 25k, `be-dotnet` skills 8k, plan §3 (the events table) §5 D2 4k, the Java (~1,560 lines:
`NotificationChannelService`, `NotificationDispatchService`, `NotificationLedger`, `NotificationTexts`,
`ReviewNotices`, `ReviewSubjects`, the six notifiers, the three adapters, `WebhookPoster`, the three entities'
behaviour, the payloads) 22k, the seven unit tests (~640 lines) 8k, Q3's notification tests 6k, ~24 files written
38k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Integration.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~IntegrationTests.Integration."`
(all green), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Documentation."`, the coverage
floor over the files B6 touched, `check.py --module integration --strict`. Do not run the unfiltered suite.

- A webhook URL is the credential. It is encrypted at rest (B3's `SecretCipher`). It is never in a view, a log line,
  a delivery row's error or an exception message (`SecretRedaction`). An update that omits it keeps the stored one,
  never blanks it (`NotificationChannelTest`).
- A retry updates the delivery attempt and never duplicates it (`NotificationLedger`). Retries are the outbox's
  (D2).
- Each payload record keeps the producer's JSON member names: 026's review events, 028's `RunCompletedPayload`,
  030's `ItemAssignedPayload`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B6:** the end-to-end producer of `ITEM_ASSIGNED` (030).

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run, `Awaits-*` excepted. So do the formerly `Awaits-029`
tests, and the `BothBackends` tests against Java as well. Branch coverage is ≥ 80% over the plan's hand-written
`src/` files. `check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration --strict`
passes. `ContractRouteTableTests` reports **028's G1 stub count minus 48**. The telemetry smoke finds every §4
signal. `Status:` names what is built, what is unverified, and plan 030's starting facts.
**Depends on:** B6 (and through it every task above).
**Budget:** ~120k — floor 25k, `be-dotnet` skills 8k, plan §4 3k, the whole set's read-back 12k + 2k × 9 tasks, the
fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration --strict
cd backend-dotnet
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in $(grep -oE 'tests/Tcms\.[A-Za-z.]+' Tcms.slnx | grep -v 'tests/Tcms.IntegrationTests' | sort -u); do dotnet test "$p" || break; done   # every unit and architecture project, one per call
dotnet test tests/Tcms.IntegrationTests --filter "TestCategory!~Awaits"
(cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends&TestCategory!~Awaits"
git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/029-dotnet-port-documentation-and-integrations.md)" HEAD -- backend-dotnet/src
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f ../deploy/local/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Documentation.|FullyQualifiedName~IntegrationTests.Integration."
../deploy/local/smoke.sh <trace-id> tcms.documentation.page.saved tcms.integration.tracker.calls tcms.integration.notification.deliveries …   # every §4 signal
docker compose -f ../deploy/local/docker-compose.yml down -v
```

- The fix loop of plan-format §5. Reproduce each failure with the narrowest filter, fix it, rerun only what failed,
  then run the whole set once to close. A failure that moves between runs is an isolation defect fixed in the
  harness, never retried until green.
- Resolve every `D<n>` a `B` task left about a `Q` test it believed wrong, with the user.
- No frontend or packages smoke suite applies: the .NET backend serves no traffic yet.
- Write plan 030's starting facts into `Status:`. They include the stub count, the `Awaits-*` counts per plan,
  `ITrackerBindingDirectory`'s registration, and the `OutboundUrlGuard` mirrored block's file and line range (for
  030's mirror test). Also give `DOC_LINKS_CHANGED`'s producers and `ItemAssignedPayload`'s member names (030
  produces `ITEM_ASSIGNED`), and `check.py`'s per-module counts.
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
stays exactly as it is; `Q` tasks and G1 only run it). This plan starts only after plan 028 is filed, and plan 030
starts only after this plan is filed.

What runs together: nothing. Every task shares one solution and one build tree, and each `Q` task shares one test
project with the one before it.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| B1 | `be` | `be-dotnet` | none | — | ~95k |
| Q1 | `qa` | `qa-api-dotnet` | B1 | — | ~140k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~140k |
| Q3 | `qa` | `qa-api-dotnet` | Q2 | — | ~135k |
| B2 | `be` | `be-dotnet` | Q3 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~150k |
| B4 | `be` | `be-dotnet` | B3 | — | ~125k |
| B5 | `be` | `be-dotnet` | B4 | — | ~140k |
| B6 | `be` | `be-dotnet` | B5 | — | ~145k |
| G1 | `be` | `be-dotnet` | B6 | — | ~120k |

Landed: B1 (2026-12-19), Q1 (2026-12-19), Q2 (2026-12-19), Q3 (2026-12-19). Every prompt below is live.

---

### B2 — Documentation pages, blocks, versions, search, and documents under review (be-dotnet, be)

````
Depends on: Q3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/029-dotnet-port-documentation-and-integrations.md: documentation pages
— the space, the tree, blocks with stable ids, versions, status, search — and documents as review subjects.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Working agreement"), then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-persistence.md and dotnet-api.md.
3. The plan: §3 (the ports and events tables), §4 (B2's signals), §5, D6, D10, D11, task B1's As built, task B2,
   Q1's As built (which formerly Awaits-029 tests are B2's), and "Close-out — every task". Then
   backend-dotnet/src/Tcms.Execution/ProjectScope.cs.
4. Q1's tests in tests/Tcms.IntegrationTests/Documentation/DocPageEndpointTests*.cs and Harness/DocumentationBinding
   (bind `DraftDocPagesAsync(host, companyId, projectId, ct)`).
5. The Java, as you port each: backend/src/main/java/com/tcms/documentation/DocPageController (tree, create,
   search, page, edit, delete, status — not link/unlink/relabel), DocPageService, DocPageWriteService,
   PageContent, PageVersions, BlockLinks, CatalogueFacts, PageAttachments, DocPage, DocBlock, DocPageVersion,
   DocSpace, DocLink (read side), DocPageRepository, DocBlockRepository, DocPageVersionRepository,
   DocSpaceRepository, DocLinkRepository, DocReviewSubjects, DocReviewImpact, the Doc* views, inputs and enums,
   BlockContent, DocBlockTypeConverter.

Deliverable: DocPageEndpointTests pass on .NET; the nested Traceability (B4) and ImageBlocks (B5) groups are outside
your filter. Traceability and PlanDocumentEndpointTests+Depth need only your operations, so expect both green (D15);
the rest of PlanDocumentEndpointTests stays red on 501. The formerly Awaits-029 tests Q1 assigned to B2 pass. Seven operations are ported and off
the stub table: GET|POST /projects/{projectId}/doc-pages, GET /doc-pages/search, GET|PATCH|DELETE
/doc-pages/{pageId}, PUT /doc-pages/{pageId}/status. The page read carries its blocks' links and coverage and its
attachments. DocReviewSubjects and DocReviewImpact join the Tcms.Project directories; Harness/DocumentationBinding
is bound. DOC_LINKS_CHANGED is recorded (coalesced) as the Java does. Spans documentation.page.save,
documentation.page.search; metric tcms.documentation.page.saved ({page}; outcome = created|edited|refused).
Tcms.Documentation.UnitTests covers PageContent's rules.

Traps:
- PageContent's identity rule ports exactly. An id on the page is rewritten in place. An absent id is a new block.
  An id not on the page is a 400. An omitted block is deleted. Position is array order and is never read from the
  payload.
- Search is D6: the SQL text from DocPageRepository.java:171, then load by id and re-impose its order.
  CatalogueFacts and DocBlockRepository#count* are native: FromSql/SqlQuery with the SQL kept and the Java file:line
  in a comment. doc_page.path binds as CAST(@p AS ltree).
- The gate is an internal Tcms.Documentation/ProjectScope.cs over IProjectAccess that you create, not
  RequirePermission (D10): a read on an unreachable project is a bodiless 404; a 403 names the action, never the key.
- Idempotency-Key on create: declare `const int MaxIdempotencyKey = 200;` in the write service, spelled exactly so
  (D11; Tcms.Server.UnitTests/IdempotencyKeyCapTests reads the source).
- The entities are scaffolded (B1): DocPage.Path is EF's LTree, SearchVector is trigger-maintained (never set it),
  block content and version snapshots are `string` over jsonb, DocPage.LockVersion is the token and you bump it by
  hand. No test has yet read or written a row of them: prove the LTree round trip early.
- AddTcmsDocumentation() is the registration (D9); unit tests go through DocumentationServices.Build().
- If this task runs over ~150k, split out search and versions (DocPageRepository#search, PageVersions, the
  Searching group) as B2b: write its block and prompt, and record it.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Documentation.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~DocPageEndpointTests&FullyQualifiedName!~Traceability&FullyQualifiedName!~ImageBlocks"`, the
formerly Awaits-029 tests Q1 assigned to B2 (by name), `dotnet test tests/Tcms.ArchitectureTests`, the coverage
floor (plan 025 §4's reportgenerator command) over the files B2 touched minus scaffolded Persistence/ mappings,
from the repo root `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

Not in B2: the link writes (B4); attachment upload (B5).

Commit: `feat(dotnet): documentation pages, search and document reviews (029 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — Tracker bindings, identities and issues; credentials and the outbound guard (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/029-dotnet-port-documentation-and-integrations.md: the tracker
integration, the credential cipher and the outbound guard.

Read, in this order:
1. CLAUDE.md ("Working agreement": the ${VAR} lesson), then docs/agent-context/be-dotnet.md.
2. .claude/rules/be-dotnet/dotnet-config.md and dotnet-api.md.
3. The plan: §3 (ports and events), §4 (B3's signals), §5 (settings, test doubles), D2, D3, D4, D5, D7, task B3,
   D10, D11, B1's, Q1's and Q3's As built, and "Close-out — every task". Plan 026 D4 (secrets) and 026 B8's As built
   (PendingTrackerBindingDirectory).
4. Q3's tracker tests in tests/Tcms.IntegrationTests/Integration/ and Harness/IntegrationBinding,
   ServiceAnswers.cs, TrackerIssueSeeder.cs.
5. The Java, as you port each: backend/src/main/java/com/tcms/integration/tracker/ (all 39 files),
   integration/SecretCipher, SecretRedaction, SecretHint, IntegrationProperties, OutboundProperties,
   OutboundUrlGuard; the unit tests integration/CredentialProtectionTest, OutboundUrlGuardTest,
   tracker/TrackerCacheTest, TrackerTransportTest, TrackerIssueCreatedEventTest.

Deliverable: TrackerConnectionTests, TrackerIssueEndpointTests, TrackerBindingRouteTests, TrackerIdentityRouteTests
and TrackerIssueRouteTests pass on .NET, and so do the formerly Awaits-029 tests Q1 assigned to B3. Thirteen
operations are ported and off the stub table: /me/tracker-identities (4), /projects/{projectId}/tracker/bindings
(5), /tracker/connected-members, /tracker/issues (3). TrackerBindings implements ITrackerBindingDirectory and
PendingTrackerBindingDirectory is deleted. TrackerIssueService records TRACKER_ISSUE_CREATED. SecretCipher (D5,
Tcms:Integration:SecretKey required, ValidateOnStart), OutboundUrlGuard (D3), the named clients `tracker` and
`webhook` (D2), TrackerCache (D7) and Tcms:Integration:Tracker:Fake (D4) exist; IntegrationBinding's B3 members
are bound. Tcms.Integration.UnitTests ports the five Java unit tests. Spans integration.tracker.call,
integration.tracker.issue.create; metrics tcms.integration.tracker.calls, tcms.integration.tracker.cache,
tcms.integration.outbound.refused (§4's attributes; never an id).

Q3's seam (101 tracker tests: 41 red on B3, the rest on 501 or already green on an anonymous 401):
- IntegrationBinding's B3 members each open a scope of the host, set the caller's company and call your service.
  They answer Gated<T> or Written<T>; Written.Served is your view serialized with TcmsJson.Options, InvalidFields the
  Invalid arm's keys, Created the 201/200 flag. The fake's members (ResetTracker, RegisterIssue, Entitle, BreakHost,
  TrackerCalls) reach the FakeTrackerAdapter of the host passed in.
- authMethod reaches your service as a string, as in the Java: ConnectWithAuthMethodAsync sends OAUTH, and the route
  answers errors.authMethod for it. Do not bind the request body's authMethod to the contract enum.
- TrackerIssueLookup serves `"issue": null`, the key present (TrackerIssueRouteTests reads it).
- The route tests use https://192.0.2.10: the guard allows that literal with no name lookup, as the Java does.
- The harness sets Tcms:Integration:SecretKey (TcmsAppFactory.IntegrationSecretKey) and seals seeded channel secrets
  as nonce‖ciphertext‖tag (ProviderSecretSealer), which SecretCipher must open for B6.

Traps:
- OutboundUrlGuard keeps the `// ---- BEGIN MIRRORED SOURCE ----` / `// ---- END MIRRORED SOURCE ----` block
  (Java lines 108–184): plan 030 ports a test that compares it. Resolve EVERY address; AllowPrivateHosts skips
  resolution entirely.
- No resilience pipeline and no retry (D2). Tracker client: connect 5 s, response 10 s, AllowAutoRedirect = false,
  body capped at 1 MiB. Exception messages pass through SecretRedaction.
- Per-person isolation is the service's: every identity read and write filters user_id = the caller.
  /tracker/connected-members returns exactly TrackerConnectedMemberView's keys.
- TrackerTransportTest's MockRestServiceServer becomes a stub HttpMessageHandler behind the `tracker` client:
  assert the request sent and the parse, nothing about real Jira or ADO.
- The TRACKER_ISSUE_CREATED payload keeps the Java member names: 028's TrackerDefectLinkBackstop reads it.
- Idempotency-Key on the issue create: `const int MaxIdempotencyKey = 200;` in TrackerIssueService, spelled exactly
  so (D11).
- The project gate is an internal Tcms.Integration/ProjectScope.cs over IProjectAccess that you create, shaped like
  Tcms.Execution/ProjectScope.cs, not RequirePermission (D10). The registration is AddTcmsIntegration() (D9), and
  nothing but Tcms.Server may reference Tcms.Integration (ModuleRules.Leaves).
- If this task runs over ~150k, split out the two real adapters with TrackerClient, TrackerAuthHeader and
  TrackerTransportTest as B3b: write its block and prompt, and record it.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Integration.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~IntegrationTests.Integration.&FullyQualifiedName~Tracker"`,
the formerly Awaits-029 tests Q1 assigned to B3 (by name), B2's gate filter, `dotnet test
tests/Tcms.ArchitectureTests`, the coverage floor over the files B3 touched, `uv run scripts/dotnet-port/check.py`.
Do not run the unfiltered suite.

Not in B3: notification channels (B6); issue links on cases (B4).

Commit: `feat(dotnet): tracker bindings, identities and issues, credential cipher, outbound guard (029 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — Block links, external and issue links, the plan document, and accepted proposals (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/029-dotnet-port-documentation-and-integrations.md: every link write,
the plan document, links made by an accepted proposal, and the commit-id rule check.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: §3 (events: DOC_LINKS_CHANGED, PROPOSAL_ACCEPTED), §4 (B4's signals), §5, D8, D10, task B4, Q1's As
   built (which formerly Awaits-029 tests are B4's), Q2's As built, D17, and "Close-out — every task".
3. Q1's and Q2's tests: DocPageEndpointTests (nested Traceability), PlanDocumentEndpointTests,
   ExternalLinkEndpointTests.
4. Plan 028's port of execution/RunEdit (its commit-sha rule declaration) and 027's AiProposalDecisionService
   payload for PROPOSAL_ACCEPTED.
5. The Java, as you port each: backend/src/main/java/com/tcms/documentation/BlockLinkService, ExternalLinkService,
   ExternalLinkController, IssueLinkService, IssueLinkController, PlanDocumentService, PlanDocumentController,
   PlanFacts, LinkAcceptedProposal, ProposalAcceptedPayload, DocPageController (link, unlink, relabel), the link
   inputs and views; backend/src/test/java/com/tcms/config/GitObjectNameRuleTest.

Deliverable: ExternalLinkEndpointTests, PlanDocumentEndpointTests and DocPageEndpointTests+Traceability pass on
.NET, and so do the formerly Awaits-029 tests Q1 assigned to B4. Twelve operations are ported and off the stub
table: doc-page block link create, unlink, relabel (3), /cases/{caseId}/external-links (3),
/cases/{caseId}/issue-links (3), /plans/{planId}/document (3). LinkAcceptedProposal handles PROPOSAL_ACCEPTED
(AddOutboxHandler). GitObjectNameRuleTests in tests/Tcms.Server.UnitTests ports config/GitObjectNameRuleTest (D8);
its ledger row → `ported`. Span documentation.link.write; metric tcms.documentation.links.written ({link}; kind =
block|external|issue|plan_document, op = create|delete|relabel).

Traps:
- Every link write records DOC_LINKS_CHANGED coalesced, as the Java's recordCoalesced sites do (027 and 030 consume
  it).
- IssueLinkService resolves bindings through ITrackerBindingDirectory (B3's TrackerBindings); Tcms.Documentation
  never references Tcms.Integration.
- Three tests in ExternalLinkEndpointTests+IssueLinks wait for DOC_LINKS_CHANGED: an issue link write must record it,
  and 027's HealthRecomputeOnLinksChanged then writes case_doc_link. They and the four Verifies_* proposal tests
  dispatch for themselves on .NET (OutboxDelivery, D17); a three-minute failure there names the row's status, so read
  its last_error rather than the harness.
- GitObjectNameRuleTests reads backend-dotnet/src as text: one pattern `[0-9a-fA-F]{7,40}`, exactly two
  declarations (ExternalLinkService.cs, RunEdit.cs), and the rule's own accept/refuse cases. Declare
  ExternalLinkService's rule in the form 028 used for RunEdit; if 028 left no matchable single form, record the form
  you fix as a D<n>.
- PlanFacts' three native reads of test_plan keep their SQL (FromSql/SqlQuery, Java file:line in a comment).
- PUT /plans/{planId}/document's two 409s carry `pageId` / `planId` beside `detail`, as PlanDocumentController sends
  them; openapi.yaml declares neither and no test holds them (D16).
- Gate through B2's Tcms.Documentation/ProjectScope, not RequirePermission (D10).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Documentation.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~ExternalLinkEndpointTests|FullyQualifiedName~PlanDocumentEndpointTests|(FullyQualifiedName~DocPageEndpointTests&FullyQualifiedName~Traceability)"`,
the formerly Awaits-029 tests Q1 assigned to B4 (by name), B2's and B3's gate filters, the coverage floor over the
files B4 touched, `uv run scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

Not in B4: artifacts and attachments (B5).

Commit: `feat(dotnet): doc links, case links, plan document and accepted proposals (029 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — The artifact register, artifact files and page attachments (be-dotnet, be)

````
Depends on: B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/029-dotnet-port-documentation-and-integrations.md: the artifact
register, its files, and documentation-page attachments.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Layout": Tcms.Storage, WithUploadLimits).
2. The plan: §4 (B5's signals), §5 (uploads), D10, D11, D14, task B5, and "Close-out — every task". Plan 025 D37
   and the storage-root changes plan 027 recorded (its As built / Decisions). Then
   backend-dotnet/src/Tcms.Execution/Attachments/EvidenceEndpoints.cs (form read by hand, `Disposition`).
3. Q1's and Q2's tests: ArtifactEndpointTests, ArtifactFileEndpointTests, DocPageAttachmentEndpointTests,
   DocPageEndpointTests+ImageBlocks.
4. The Java, as you port each: backend/src/main/java/com/tcms/documentation/ArtifactWriteService,
   ArtifactController, ArtifactFileController, ArtifactService, ArtifactFiles, ArtifactPeople, ReportFacts,
   Artifact (behaviour), ArtifactRepository, the Artifact* views, inputs and enums, DocPageAttachmentService,
   DocPageAttachmentController; the unit test documentation/ArtifactCirculationTest.

Deliverable: ArtifactEndpointTests, ArtifactFileEndpointTests, DocPageAttachmentEndpointTests and
DocPageEndpointTests+ImageBlocks pass on .NET; every `FullyQualifiedName~.Documentation.` test is green. Ten
operations are ported and off the stub table: /projects/{projectId}/artifacts (5), POST /artifacts/files,
GET /artifacts/{artifactId}/content, /doc-pages/{pageId}/attachments (3). Both multipart endpoints apply
.WithUploadLimits(options). Tcms.Documentation.UnitTests ports ArtifactCirculationTest. Spans
documentation.artifact.write, documentation.file.upload; metrics tcms.documentation.file.uploaded ({file}; owner =
artifact|doc_page, outcome = stored|refused), tcms.documentation.file.size (By). Every `documentation` ledger row is
non-pending.

Traps:
- Blobs go through IAttachmentStore with AttachmentOwner (AttachmentQueries), never a string owner. The storage
  roots are as 027 left them; add no Storage:* key.
- A pinned report's download is the reports route, not the register's /content (it costs report:export).
  ReportFacts reads report_job by native SQL; plan 031's code is not needed.
- ArtifactRepository#isSupersedingSomething is native: SQL kept.
- Idempotency-Key on the artifact and file registers: `const int MaxIdempotencyKey = 200;`, spelled exactly so
  (D11).
- Both uploads call Request.ReadFormAsync in the handler, never bind IFormFile: InvalidDataException →
  ProblemResults.PayloadTooLarge, and .WithUploadLimits(options) still applies (D14).
- Both downloads must survive a non-ASCII filename on Kestrel, which TestServer does not check: copy the header
  building of EvidenceEndpoints.Disposition (`filename*` beside an ASCII `filename`) and unit-test it (D14). The
  artifact download is `attachment`, not that method's `inline`: ArtifactFileEndpointTests pins
  `attachment; filename="quarter-plan.xlsx"`.
- The `artifact` JSON part of POST /artifacts/files arrives with filename `blob` (the SPA's Blob, and Q2's client), so
  ReadFormAsync puts it in `form.Files`, not in the form fields. A part with an empty filename, as the Java test sent,
  is a form field: read both.
- Gate through B2's Tcms.Documentation/ProjectScope, not RequirePermission (D10).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Documentation.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Documentation."` (all green), B3's gate filter, the coverage floor over the files B5 touched,
from the repo root `uv run scripts/dotnet-port/check.py --module documentation --strict`. Do not run the
unfiltered suite.

Not in B5: notifications (B6).

Commit: `feat(dotnet): artifact register, artifact files and page attachments (029 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B6 — Notification channels, deliveries and the six notifiers (be-dotnet, be)

````
Depends on: B5
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B6 of docs/plans/029-dotnet-port-documentation-and-integrations.md: notification
channels, their delivery ledger, the six outbox notifiers and the Slack, Teams and email adapters.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md ("Tenancy B5": the outbox, AddOutboxHandler).
2. The plan: §3 (the events table), §4 (B6's signals), §5 (mail, settings), D2, D3 (the webhook asymmetry), task
   B6, Q3's As built, and "Close-out — every task". Plan 026 §5 (Mail) and 026 B5's As built (where the MailKit
   transport lives).
3. Q3's notification tests in tests/Tcms.IntegrationTests/Integration/ and Harness/IntegrationBinding,
   ServiceAnswers.cs, NotificationDeliverySeeder.cs.
4. The Java, as you port each: backend/src/main/java/com/tcms/integration/ (every file outside tracker/ that B3
   did not port: NotificationChannelService, NotificationDispatchService, NotificationLedger, NotificationTexts,
   ReviewNotices, ReviewSubjects, ReviewVerdicts, NotificationProjects, the six *Notifier classes, the payload
   records, SlackWebhookAdapter, TeamsWebhookAdapter, EmailNotificationAdapter, WebhookPoster,
   NotificationMailProperties, the three entities, controller, views and inputs); the unit tests
   NotificationEventTypeTest, NotificationRenderingTest, ReviewNotifierTest, ReviewPayloadTest, ReviewRenderingTest,
   RunCompletedPayloadTest, ItemAssignedPayloadTest.

Deliverable: NotificationChannelTests, NotificationDeliveryTests, ReviewNotificationTests and
NotificationChannelRouteTests pass on .NET; every `FullyQualifiedName~IntegrationTests.Integration.` test is green.
Six operations are ported and off the stub table: /projects/{projectId}/notification-channels (5) and
/notification-channels/{channelId}/deliveries. The six notifiers handle REVIEW_REQUESTED, REVIEW_APPROVED,
REVIEW_CHANGES_REQUESTED, REVIEW_ENDORSED, RUN_COMPLETED, ITEM_ASSIGNED (AddOutboxHandler). IntegrationBinding's
B6 members are bound. Tcms.Integration.UnitTests ports the seven Java unit tests. Span
integration.notification.deliver; metric tcms.integration.notification.deliveries ({delivery}; channel_kind =
slack|teams|email, event_type, outcome = sent|failed). Every `integration` ledger row is non-pending.

Q3's seam (67 notification tests):
- IntegrationBinding's B6 members answer Gated<T> or Written<T> (Served = your view serialized with
  TcmsJson.Options). CreateChannelWithEventTypeAsync passes an event type as a string: your service takes it as one, as
  the Java does, and both it and the route answer errors.subscriptions for work.defect_created.
- IntegrationBinding.AddNotifiers registers a throwing stand-in for the six event types on the delivery fixtures'
  host. Register your notifiers in AddTcmsIntegration() and EMPTY that method, or both run.
- The delivery fixtures write channels by SQL (D20), the secret sealed as SecretCipher's layout under the host's key.
- NotificationDeliveryTests wants `[redacted]` in notification_delivery.error. .NET's connection failure does not
  quote the URL as Java's client does, so compose the message with the address and pass it through SecretRedaction.
  outbox.last_error names the channels and neither the URL nor its host.

Traps:
- A webhook URL is the credential: encrypted at rest (B3's SecretCipher), never in a view, a log line, a delivery
  row's error or an exception message (SecretRedaction). An update that omits it keeps the stored one.
- A refused guard verdict on a webhook is a warning naming the verdict, and the post proceeds (D3); count
  tcms.integration.outbound.refused.
- No HTTP retry (D2): the outbox retries, and a retry updates the delivery attempt, never duplicates it.
- Payload records keep the producers' JSON member names: 026's review events, 028's RunCompletedPayload, 030's
  ItemAssignedPayload.
- Email goes through MailKit over Tcms:Mail:* (026 §5); Tcms:Integration:Mail:FromAddress defaults to
  tcms@localhost. A missing relay fails at delivery, not at start.
- Gate the channel operations through B3's Tcms.Integration/ProjectScope, not RequirePermission (D10).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Gate (own tests): from backend-dotnet/, `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Integration.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~IntegrationTests.Integration."` (all green), `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Documentation."`, the coverage floor over the files B6 touched, from the repo root `uv run
scripts/dotnet-port/check.py --module integration --strict`. Do not run the unfiltered suite.

Not in B6: the end-to-end producer of ITEM_ASSIGNED (plan 030).

Commit: `feat(dotnet): notification channels, deliveries and notifiers (029 B6)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B6
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/029-dotnet-port-documentation-and-integrations.md: run every test this
plan wrote once, fix what fails, prove the telemetry, and file the plan.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: Status, §2, §3, §4, task G1, every task's As built, Decisions from D9 on (D12 is your coverage base),
   and "Close-out — every task".
3. deploy/local/README.md (the stack and smoke.sh).

Deliverable: every test this plan wrote passes in one run, Awaits-* excepted, as do the formerly Awaits-029 tests;
the BothBackends tests pass against Java as well. Branch coverage ≥ 80% over the plan's hand-written src/ files.
`check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration
--strict` passes. ContractRouteTableTests reports `stubbed 116 of 310` (028's 164 minus 48). The telemetry smoke finds every §4
signal. Status names what is built, what is unverified, and plan 030's starting facts.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning,repository,execution,documentation,integration --strict
  cd backend-dotnet && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  one `dotnet test <project>` per unit test project listed in Tcms.slnx (every tests/Tcms.*UnitTests,
    Tcms.ArchitectureTests, Tcms.ContractGen.Tests), one per call
  dotnet test tests/Tcms.IntegrationTests --filter "TestCategory!~Awaits"
  (cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends&TestCategory!~Awaits"
  git diff --name-only --diff-filter=d dc8cdae7 HEAD -- backend-dotnet/src
    → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
  docker compose -f ../deploy/local/docker-compose.yml up -d
  OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Documentation.|FullyQualifiedName~IntegrationTests.Integration."
  ../deploy/local/smoke.sh <a trace id from that run> + every §4 metric; docker compose -f ../deploy/local/docker-compose.yml down -v
  docker compose down (with -v and the .env removed only if this run created them)

Traps:
- The fix loop: reproduce each failure with the narrowest filter, fix it, rerun only what failed, then the whole
  set once to close. A failure that moves between runs is an isolation defect fixed in the harness, never retried.
- A Q test a B task believed wrong stays red as a dated D<n>; resolve it with the user, never by editing it.
- `dotnet test` takes one project per call (MSB1008).
- Status for plan 030 includes: the stub count; Awaits-* counts per plan; ITrackerBindingDirectory's registration;
  the OutboundUrlGuard mirrored block's file and line range (030 ports ImportUrlGuardMirrorsTheOutboundGuardTest);
  DOC_LINKS_CHANGED's producers; ItemAssignedPayload's member names (030 produces ITEM_ASSIGNED); check.py's
  per-module counts.

Filing duty: G1 is the last task (Documentation task: none). When its prompt block is deleted, it files the plan.

Commit: `chore(dotnet): 029 gated whole (029 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
