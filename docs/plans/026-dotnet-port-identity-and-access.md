# 026 — .NET port: who you are and what you may do — plan (2026-12-16)

**Goal:** Port the Java modules `auth`, `identity`, `project` and `provisioning` to the .NET backend in
`backend-dotnet/`, and give that backend a telemetry base (OpenTelemetry traces, metrics and logs) that every
later module plan instruments onto. When it lands, a person can sign in to the .NET backend by password, SSO,
LDAP, GitHub or an API token. The company context is set on every request from that sign-in, and permissions are
checked by the ported evaluator. Projects, their settings, classification and reviews answer for real. The four
operator verbs run. Every one of the 70 operations these modules own is ported, and none is left on the `501` stub.

**Status:** O1 and O2 landed (2026-12-16). O1: the local telemetry stack `deploy/local/`
(`grafana/otel-lgtm:0.43.0`) and `smoke.sh`. O2: the .NET backend's OpenTelemetry base (`AddTcmsTelemetry`,
`TcmsTelemetry.For`) and the outbox and job signals; its telemetry smoke passed against the .NET backend for the
first time. B1 (2026-12-17): `Tcms.Identity`, `Tcms.Project`, `Tcms.Auth` and `Tcms.Provisioning` exist, their 27
tables are scaffolded, the module rules are pinned (`ModuleRules.Declarations`), and `ICompanyOwned` follows RLS (D10).
Q1 (2026-12-17): the sign-in, session, token and access tests are ported (12 classes, 124 tests); the
57 BothBackends ones pass against Java, and on .NET all are red, 121 on `501`/`NotImplementedException` and 3 on
`404` until B3 (D13); the identity service interfaces and their `Pending*` stubs exist. Two limit classes are
DotnetOnly and never ran against Java (D12). Q2 (2026-12-17): the SSO, LDAP, social and provider tests are ported
(7 classes, 81 tests) with three HTTPS/TLS doubles from a per-run root (D14); the 40 BothBackends ones pass against Java
(started with GitHub configured, D14), and on .NET all 81 are red, 49 on `501` and 32 on `NotImplementedException: B4`.
Q3 (2026-12-17): the invitation, user, grant, member and audit-log tests are ported (9 classes, 174 tests) with a
GreenMail relay (`Harness/MailFixture`); the 145 BothBackends ones pass against Java on its no-relay install, the
29 DotnetOnly ones prove the mail (D16); on .NET all 174 are red, 151 on `501` and 23 on
`NotImplementedException: B5`. Twelve stay red past B5 (D17). Q4 (2026-12-17): the team, org-chart, API-token and
assistant tests are ported (5 classes, 125 tests); the 119 BothBackends ones pass against Java and are red on `501` on
.NET; the 6 DotnetOnly RLS cases are green. Six stay red past B6 on `GET /projects` (D18) and two are `Awaits-030`.
Q5 (2026-12-17): the project tests are ported (8 classes, 149 tests in `Project/`); the 142 BothBackends ones pass
against Java, and on .NET 147 are red, 141 on `501` and 6 on `NotImplementedException: B7`, and 2 schema/catalogue reads
are green already; `Tcms.Project.IProjectKeys` and its `PendingProjectKeys` stub exist; no test needed a CRM client, so
none is `Awaits-032`; `ProjectKeySequenceSchemaTest` is re-filed, its provisioning case handed to Q7 (D19).
Q6 (2026-12-17): the review tests are ported (3 classes, 105 tests in `Project/`); the 97 BothBackends ones pass
against Java; 25 are not Awaits and are red on `501` on .NET; 72 BothBackends ones and the 8 DotnetOnly directory rows
are `Awaits-027/028/029` by the code they reach (D20); `Tcms.Project.IReviewSubjectDirectory` is declared, nothing
registered. Q7 (2026-12-17): the provisioning tests are ported as in-process verb runs (7 DotnetOnly classes, 58 tests in
`Provisioning/`, `Harness/OperatorVerbRunner`); all 58 are red on the verb being unknown (exit 2) until B9; four
service-only Java cases go to B9's unit tests and the export's kept-column decisions live in the harness (D21).
B2 (2026-12-17): the identity core and the permission evaluator are ported — catalogue (compiled in, D22), permission
set, qualifiers, evaluator (no API token ceiling until B3, D23), the account, membership and grant repositories, the
reach question, the project ports `Tcms.Project` declares and `Tcms.Identity` implements; Q1's four DotnetOnly identity
classes are green (58), `Tcms.Identity.UnitTests` 118. B3 (2026-12-17): password sign-in, sessions (HS256, `pv`),
API-token authentication with the evaluator's token ceiling, the company per request (D24), deny-by-default (D27),
`RequirePermission` (D28) and the Java limiter family are ported; Q1 is green on .NET but for D12's five B5 and 26 B7
tests, red on `501` only; `UnknownPathTests` green; the `dotnet` compose profile needs the JWT secret (D30).
B4 (2026-12-17): SSO (OIDC + PKCE), directory sign-in (LDAP over Novell, D31), GitHub/GitLab/Google sign-in and
linking, provider administration and AES-GCM provider secrets are ported — 15 operations; Q2 is green on .NET (86/86);
the attempt purge is a hosted job; ids are monotonic (D35) and the .NET harness no longer follows redirects (D33).
B5 (2026-12-17): invitations (hashed tokens, MailKit after commit through `AfterCommit`), users, roles, grants,
grantees, project members and the audit log are ported (12 operations). Q3 is green on .NET but for D17's ten and one
Q4 org-chart test, all red on `501` only. `emailed` means the mail left (D36); there is no SMTP TLS/AUTH yet (D37).
B6 (2026-12-17): teams (6 operations), the org chart, API tokens (3) and assistants (3) are ported; every identity and
auth ledger row is dispositioned (`--strict` ok). The `.Auth.|.Identity.` filter is 476/500, its 24 reds all `501` on
B7's project reads (Q1's three classes, D17's eight, D18's five — D39); two API-token counters beyond §4 (D40).
B7 (2026-12-17): projects (list, create, detail, archive, colour), classification (4), statuses, settings (3, review-impact
included, D42) and repositories (4) are ported — 17 operations, gated in Project's services through `IProjectAccess`
(D41); Q5 is green on .NET (149/149) and the `.Auth.|.Identity.` filter 500/500; Q6's 23 settings/impact tests pass,
its 2 other non-Awaits ones wait on B8's `GET /reviews`; span `project.create`; `IClientDirectory` pending 032 (D44); a
null status colour is a 500 (D43). One coverage run of the auth filter failed all 500 once and never again (B7 As built).
B8 (2026-12-17): reviews are ported — the 6 `/reviews` operations, the five writes' gates through `ProjectGate`, the three
review events on the outbox with the Java member names (`ReviewSubjectType` now serializes as `CASE`, D45), the ladder half
as the public `IReviewLadder` for 027–029 (D45), `ITrackerBindingDirectory` pending 029; Q6's 25 non-Awaits tests pass,
`.Project.&!~Awaits` 174/174, `.Auth.|.Identity.` 500/504 (the 4 reds are `Awaits-030`); every `project` ledger row but
`ClientContactRef` (032) is non-pending; stubs 240 of 310. The coverage floor over B8's files is not met (56.2%):
`ReviewService`'s writes are reached only by `Awaits-*` tests, and B8's span and metric have no emitter until 027/028 (D46).
B9 (2026-12-17): the four provisioning verbs are ported (`provision-company`, `grant-instance-admin`, `issue-invitation`,
`export-company`), run as the owner on a host that is never started (D48); Q7 is 57/58 on .NET, the one red an assertion no
correct manifest can pass (D47); every `provisioning` ledger row is non-pending; 88.1% branches; the four spans were seen in
Tempo. `export-company` refuses a company with no project, as the Java does (D51).
Next: G1, the last task. Built but unverified: the verbs from the container image (B9); LDAP StartTLS and `objectGUID` subjects, GitLab and
Google against real issuers (B4); OTLP export from a deployed container (only the
in-process host has exported; 033 owns production export); production SMTP from .NET (D37, the cutover adds STARTTLS/AUTH); Q4's two
`Awaits-030` tests have run only against Java; Q5's 7 DotnetOnly tests (`ProjectKeysTests`, the key-counter sweep) have
never run against Java; Q6's `Awaits-*` tests have run only against Java; B2's role-name queries now run under the org chart's cells (B6); its team directory (`IdentityTeamDirectory`) is reached by no kept test until B7; B7's `uq_project_key` race, a project naming a client (032) and the `project.create` span's export; every review write, the review ladder, the three review events and B8's signals (D46).
Precondition met: plan 025 is filed and its G1 was green (`docs/plans/implemented/025-dotnet-backend-foundation.md`
Status, "Starting facts for plan 2"). The Java backend at `1564e33d` and its tests are the specification. It is not
edited by any task here.

**Mode:** EXISTING — the Java backend is the behaviour authority (025 §2).

**Gates run locally** (CLAUDE.md "Run the gates locally"). Docker must be running: the integration suite boots
Postgres 17 through Testcontainers, the `BothBackends` runs start the Java stack in compose, and O1/O2/G1 start
the local telemetry stack.

**Test design:** no `TD` tasks. This plan ports existing behaviour with no feature spec; the acceptance tests are
the Java suite's intent, ported test class by test class (025 D10) and proven against the Java backend first
(025 D17).

**Documentation task: none** — nothing a user or an operator can see changes. The .NET backend serves no
traffic until the cutover plan (033), which owns every documentation change.

---

## 1. What already exists, and what is missing

Read in the code on 2026-12-16 at `b3f89e4e`. Sizes are lines of code from `backend-dotnet/port/java-inventory.tsv`
(comments, blanks and imports stripped).

| Need | Today | Gap |
|---|---|---|
| A telemetry base: traces, metrics, logs exported over OTLP, one naming scheme every module uses | None in either backend; 025 open question 1 answered (user, 2026-12-16): OTel in this plan, and every module plan instruments as it ports | O1 (local stack), O2 (SDK, names, outbox and job instrumentation) |
| The four modules' tables mapped in house style | 27 tables in `db/migrations/V1…V15`; only `company`, `audit_event`, `instance_audit_event`, `outbox`, `attachment` scaffolded (025 B4, B6) | B1 |
| `Tcms.Identity` and `Tcms.Project` as foundation projects, `Tcms.Auth` and `Tcms.Provisioning` as modules | `tests/Tcms.ArchitectureTests/ModuleRules.cs` `FoundationModules` holds Http, Tenancy, Storage; 025 D8 names Project and Identity as the plan-2 additions | B1 |
| Sign-in by password, a session token, sign-out | `auth/AuthController.java`, `AuthenticationService.java`, `SessionTokens.java`, `JwtConfiguration.java` (HS256, `components.securitySchemes.bearerAuth`) | Q1, B3 |
| The company set on every authenticated request | `auth/CompanyContextFilter.java`; on .NET nothing calls `ICompanyContext.EnterCompany` yet (025 Status) | B3 |
| API-token authentication | `auth/ApiTokenAuthenticationFilter.java`, `ApiTokenAuthenticationService.java`, `tenancy/TokenContext.java` (re-filed here, 025 D36) | Q1, B3 |
| Lockout, back-off and rate limits | `auth/SignInGuard.java`, `AttemptBackoff.java`, `GcraBucket.java`, `KeyedBuckets.java`, `RateLimitFilter.java`, `PublicRouteLimitFilter.java`, `TokenRateLimiter.java`, `BindThrottle.java`, `ClientAddress.java`, `AbuseLog.java` | Q1, B3 |
| Permissions evaluated from roles and grants | `identity/PermissionEvaluator.java`, `PermissionSet.java`, `PermissionQualifier.java`, `EffectiveRoleNames.java`, `RoleAssignmentRepository.java` (280 lines of queries); spec `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A3 | Q1, B2 |
| SSO (OIDC), LDAP and GitHub sign-in; provider administration | `auth/SsoLoginService.java`, `OidcClient.java`, `OidcDiscovery.java`, `OidcIdTokenVerifier.java`, `LdapDirectory.java`, `LdapLoginService.java`, `SocialLoginService.java`, `GithubUserClient.java`; `identity/IdentityProviderService.java`, `FederatedIdentityService.java`, `SocialIdentityService.java`, `ProviderSecrets.java` | Q2, B4 |
| Invitations, users, roles, grants, project members, audit log | `identity/InvitationService.java`, `MembershipInviteService.java`, `AdminDirectoryService.java`, `RoleGrantService.java`, `MembershipRemovalService.java`, `AuditLogService.java`, `SmtpInvitationMailer.java`; `auth/InvitationController.java` | Q3, B5 |
| Teams, the org chart, API tokens, assistants | `identity/TeamWriteService.java`, `OrgChartService.java`, `ApiTokenService.java`, `AssistantService.java` | Q4, B6 |
| Projects, settings, classification, repositories, keys | `project/ProjectService.java`, `ProjectCreateService.java`, `ProjectSettingsService.java`, `ClassificationValueWriteService.java`, `ProjectRepoService.java`, `ProjectKeys.java` | Q5, B7 |
| Reviews | `project/ReviewService.java` (596), `ReviewController.java`, five review entities, three outbox events | Q6, B8 |
| The operator verbs `provision-company`, `grant-instance-admin`, `issue-invitation`, `export-company` | `provisioning/` (17 files); .NET has `migrate` only (`src/Tcms.Server/OperatorVerbs.cs`) | Q7, B9 |
| The anonymous unknown-path `401` | Java answers `401`, .NET `404` (025 D33) | Q1 (test), B3 |
| Every Java type of the four modules accounted for | `ledger.tsv`: auth 150, identity 292, project 187, provisioning 54 rows `pending`; plus the `architecture` and `config` test rows this plan owns (§3) | every task; G1 `--strict` |

## 2. The whole port, plan by plan

025 D14 is reversed. It said each module plan would be written when the one above it landed. That was Claude's
decision, written into 025 without the user (it carries no user tag). The user's instruction (2026-12-16) is that
025 was to produce the porting plans. All eight are written now, from the foundation as built and the
inventory (D1 below). Each starts when the one above it is filed, because they share one solution and one build
tree.

| Plan | Java modules | Main code | Test code | Operations |
|---|---|---|---|---|
| **026 — this plan** | `auth`, `identity`, `project`, `provisioning` + `architecture`, `config` tests | 13,745 | 18,712 | 70 |
| 027 — the test repository | `repository` | 12,096 | 21,491 | see 027 |
| 028 — execution | `execution` | 10,237 | 14,782 | see 028 |
| 029 — documentation and integrations | `documentation`, `integration` | 8,672 | 9,068 | see 029 |
| 030 — the tracker and work | `tracker`, `work` | 9,748 | 9,547 | see 030 |
| 031 — reporting | `reporting` | 4,434 | 8,361 | see 031 |
| 032 — clients, staffing, time and billing | `crm`, `staffing`, `time`, `billing` | 6,466 | 3,331 | see 032 |
| 033 — seeding, parity and cutover | `root`, the `contract` tests; deletes `backend/` | 2,319 | 3,456 | 0 |

**A test whose subject a later plan ports** is written in this plan when its Java class is this plan's, and is
marked `[Category("Awaits-0NN")]` with the plan that ports the subject (D3). Example: a review over a test case
needs `CaseReviewSubjects`, a `repository` type that 027 ports. The plan named in the category removes the
category in its first `Q` task. That plan's gate is the first to run the test green on .NET. That removal is the
one edit a later plan makes to an earlier plan's acceptance test.

## 3. What this plan ports

| .NET project | Java | Main | Tests (Java) | Tables |
|---|---|---|---|---|
| `src/Tcms.Identity` (foundation) | `identity` | 5,693 | 7,269 (22 classes) | `app_user`, `user_identity`, `user_social_identity`, `company_membership`, `company_email_domain`, `membership_invitation`, `identity_provider`, `role`, `permission`, `role_assignment`, `instance_role_assignment`, `team`, `team_membership`, `api_token`, `api_token_lookup` |
| `src/Tcms.Project` (foundation) | `project` | 3,678 | 4,621 (10) | `project`, `project_settings`, `project_repository`, `case_status`, `classification_dimension`, `classification_value`, `review`, `review_assignment`, `review_comment`, `review_participation` |
| `src/Tcms.Auth` | `auth` | 2,853 | 3,880 (27) | `sso_login_attempt`, `social_login_attempt` |
| `src/Tcms.Provisioning` | `provisioning` | 1,521 | 1,508 (10) | — |
| `tests/Tcms.ArchitectureTests` | `architecture/ArchitectureRulesTest`, `ModuleStructureTest` | — | 1,174 | — |
| `tests/Tcms.Server.UnitTests` | `config/ConfigConventionTest` | — | 260 | — |

The other `architecture` tests go to the plans that own their subject: `BillingReadsAndNeverWritesTest`,
`StaffingReadsNoTimeEntryTest`, `TimeWritesNoIssueFactTest` → 032; `ReportingReadsAndNeverWritesTest` → 031;
`NoVelocityAnywhereTest` → 030. `config/GitObjectNameRuleTest` → 029 and `config/IdempotencyKeyCapTest` → 028.
The `contract` tests → 033, because they hold across every operation.

**The ports `project` declares and later modules implement:**

| Interface (`Tcms.Project`) | Java implementers | Implemented in |
|---|---|---|
| `IReviewSubjectDirectory` | `repository/CaseReviewSubjects`, `SuiteReviewSubjects`, `documentation/DocReviewSubjects`, `execution/PlanReviewSubjects` | 027, 029, 028 |
| `IReviewImpactSource` | `documentation/DocReviewImpact`, `execution/PlanRunGateImpact` | 029, 028 |
| `ITrackerBindingDirectory` | `integration/tracker/TrackerBindings` | 029 |
| `IClientDirectory` | `crm/CrmClientDirectory` | 032 |
| `IProjectAccess`, `ITeamDirectory`, `IPeopleDirectory`, `IProjectMemberDirectory` | `identity/Identity*` | this plan (B2) |

Each is resolved as `IEnumerable<T>` (the directories) or as a single registration with a `Pending<T>`
implementation that throws `NotImplementedException("<plan>")` (the single-valued ones). The plan that ports the
implementer replaces the registration. Tests that reach a pending one are `Awaits-0NN` (§2).

## 4. Telemetry

**One scheme, decided here, used by every module plan.** The `.claude/rules/be-dotnet/` files hold the house
rules; this section holds the project's names.

- **Resource:** `service.name` = `tcms-backend`, `service.version` = the assembly's informational version,
  `deployment.environment` from `Tcms:Environment` (default `local`).
- **Exporters:** OTLP (gRPC) for traces, metrics and logs, **on only when `OTEL_EXPORTER_OTLP_ENDPOINT` is
  set**. Unset, the SDK still builds and every instrument is created, but nothing is exported. The integration
  suite runs this way by default.
- **Automatic instrumentation:** ASP.NET Core (server spans and `http.server.request.duration`), `HttpClient`
  (OIDC, GitHub, outbound integrations), Npgsql (`Npgsql.OpenTelemetry`: database spans), .NET runtime metrics.
- **The project's own instruments:** one `ActivitySource` and one `Meter` per module, both named
  `Tcms.<Module>` (`Tcms.Tenancy`, `Tcms.Auth`, …), created by `TcmsTelemetry.For("<Module>")` in `Tcms.Http`.
  `AddTcmsTelemetry()` subscribes to the `Tcms.*` wildcard, so a module plan adds instruments without touching
  the host. Span names are `<module>.<operation>` in snake case (`outbox.dispatch`, `auth.sign_in`). Metric
  names are `tcms.<module>.<thing>` with a unit (`tcms.outbox.delivered`, `{event}`).
- **Attributes:** spans may carry `tcms.company.id`, `tcms.project.id` and `tcms.user.id` (UUIDs). **Metrics
  never carry an id**, only bounded values (`outcome`, `method`, `event_type`). No email, name, password, token,
  secret or request body goes into any attribute or log message.
- **Logs:** `Microsoft.Extensions.Logging` → the OTel logging provider, with the current trace and span ids on
  every record; console output stays as it is for `docker logs`.
- **The local stack** (O1): `deploy/local/docker-compose.yml`, one `grafana/otel-lgtm` container (the OTel
  Collector, Tempo, Loki, Prometheus and Grafana in one image), OTLP on `4317`/`4318`, Grafana on `3000`.
- **The telemetry smoke** (plan-format §5) runs in every module plan's gate. It checks that the spans and
  metrics that plan's tasks named reach Tempo and Prometheus through Grafana's datasource proxy. It also checks
  that a log line carries one of those traces' ids in Loki.

Signals named by this plan's tasks (the G1 smoke checks each):

| Task | Spans | Metrics |
|---|---|---|
| O2 | `outbox.dispatch`, `job.company` | `tcms.outbox.delivered`, `tcms.outbox.failed` (`outcome` = `retry`\|`dead`), `tcms.job.company.failed` |
| B3 | `auth.sign_in`, `auth.authenticate` | `tcms.auth.sign_in` (`method` = `password`\|`sso`\|`ldap`\|`social`, `outcome` = `success`\|`refused`\|`locked`\|`throttled`), `tcms.auth.rate_limited` (`bucket`) |
| B4 | `auth.sso.callback`, `auth.ldap.bind`, `auth.social.callback` | (B3's `tcms.auth.sign_in` with their `method`) |
| B5 | `identity.invitation.send` | `tcms.identity.invitation.sent` (`outcome`) |
| B7 | `project.create` | — |
| B8 | `review.transition` | `tcms.review.transitions` (`to_state`) |
| B9 | `provisioning.provision_company`, `.grant_instance_admin`, `.issue_invitation`, `.export_company` (D49) | — |

## 5. How the four modules are built

Every module follows 025 §3's method: scaffold the tables, have a `Q` task port the Java integration tests, then
`B` tasks port the code, add unit tests, take their operations off the stub table and move their ledger rows.

- **Authentication is ASP.NET Core authentication, not a hand-rolled filter chain.** One scheme handler for the
  session bearer token (HS256, the signing key from `Tcms:Auth:Jwt:Secret`, which is required and has no
  default; D4) and one for API tokens. Both resolve a principal, call `ICompanyContext.EnterCompany` exactly
  once, and record the permission version. `RequirePermission("<permission>")` is an endpoint filter backed by
  `IPermissionEvaluator`. Code checks permissions, never role names (CLAUDE.md "Tenancy").
- **Public routes** are exactly the Java's: `/api/v1/auth/**` and `/actuator/health/**`
  (`auth/SecurityConfiguration.java:89-93`). Everything else needs a principal. An anonymous request answers
  `401` with no body before routing, as the Java does (025 D33).
- **Rate limits and lockout** port the Java's own arithmetic (`GcraBucket`, `AttemptBackoff`), not ASP.NET
  Core's `RateLimiter` middleware, because the tests assert the Java's exact retry-after values (D5).
- **Secrets are fresh** (025 D2): provider secrets are encrypted with AES-GCM under `Tcms:Auth:ProviderSecretKey`.
  Password hashes use `BCrypt.Net-Next` (the Java accepted bcrypt only; the harness already seeds bcrypt). API
  tokens and invitation tokens are stored hashed, as in Java. Nothing Java wrote is read.
- **Mail** goes through MailKit over `Tcms:Mail:*`. The test double is a GreenMail container
  (`greenmail/standalone`), the same server the Java tests ran in-process.
- **LDAP** uses `System.DirectoryServices.Protocols`. The test double is an OpenLDAP container with TLS, because
  .NET has no in-memory LDAP server. Q2 records the image and the fixture.
- **OIDC** is verified with `Microsoft.IdentityModel.Protocols.OpenIdConnect` (discovery and JWKS) and
  `Microsoft.IdentityModel.JsonWebTokens`. The test double is an in-process HTTP issuer, like the Java's
  `StubIssuer`.
- **The operator verbs** are `OperatorVerb` delegates in `Program.cs`'s dictionary beside `migrate`, run as
  `tcms_owner` where the Java ran as the owner, and in an instance or company scope set explicitly.

**What a halfway stop leaves:** each landed task's tests and coverage are green over its own files. The whole
suite has not run, and the acceptance tests written by `Q` tasks have not run together until G1.

## Decisions

**D1 — The eight porting plans are written now, together, and 025 D14 is reversed (user, 2026-12-16).** 025
D14 deferred plans 2–9 so each could be written once the plan above it landed. It was Claude's decision, written
into 025 without the user. The user's instruction is that 025 was to produce them. Cost: a later plan can meet a
foundation shape an earlier plan changed. So every later plan's first task reads the previous plan's
`Status:` starting facts and `Decisions` first. Where they contradict its block, they win, and the difference is
recorded as a `D<n>` in that plan.

**D2 — OpenTelemetry now, in this plan, and every module plan instruments as it ports (user, 2026-12-16,
answering 025 open question 1).**

| Option | Verdict | Why |
|---|---|---|
| Health only now, OTel as its own plan after cutover | rejected (user) | Would retrofit seven modules' worth of spans afterwards |
| OTel in this plan; each module plan names its spans and metrics and its gate runs the telemetry smoke | **chosen** | One naming scheme (§4) fixed before the first module, and plan-format §5's smoke has a stack to run against |

**D3 — A test whose subject a later plan ports carries `[Category("Awaits-0NN")]` (§2).** The alternative was
to move those tests into the later plan. Rejected, because the Java test class is this plan's, and splitting a
class across plans loses the one-to-one citation (025 D10). Gates here filter with
`TestCategory!~Awaits`. The awaited plan removes the category, and that removal is the only edit a later plan
makes to an earlier plan's test.

**D4 — Every secret is a required setting with no default, and `ConfigConventionTests` reads the text.** The
Java's `${VAR:-x}` in `application.yml` signed production sessions with a string from the repository (CLAUDE.md
"Working agreement"). The .NET counterpart: no secret key in any committed `appsettings*.json`. Each secret is
bound to options with a `ValidateOnStart` length rule. `ConfigConventionTests` (B3) parses the committed JSON and
fails on any key matching `Secret|Password|Key$` with a value.

**D5 — Rate limiting and back-off port the Java arithmetic, not `Microsoft.AspNetCore.RateLimiting` (§5).** The
framework limiter's windows do not produce the Java GCRA's `Retry-After` values, which `RateLimitTest` and
`SignInLockoutTest` assert.

**D6 — `Tcms.Identity` and `Tcms.Project` join the foundation (025 D8).** The Java `FOUNDATION_MODULES` already
lists `identity` and `project`. `ModuleRules.FoundationModules` gains both in B1; `Tcms.Auth` and
`Tcms.Provisioning` are ordinary modules and reference only foundation projects.

**D7 — `smoke.sh` reads `TCMS_GRAFANA_URL`, not `GRAFANA_URL`, and also checks spans by name (O1, 2026-12-16).**
Two divergences from O1's block:
- **The variable name.** The plan said `GRAFANA_URL` (default `http://127.0.0.1:3000`). The development shell
  already exports `GRAFANA_URL` for the Grafana MCP server, and it points at a different, non-local Grafana. The
  first run of the smoke went there and got a `401`. Honouring the plan's name would aim every gate at that
  instance. So the script reads `TCMS_GRAFANA_URL`, with the same default, and ignores `GRAFANA_URL`.
- **Span names.** The plan's signature checks one trace by id. §4 says the smoke checks *the spans each task
  named*, and a gate has no trace id at hand. So the first argument may be `span:<name>` (the newest trace Tempo's
  search has indexed holding that span), and `SMOKE_SPANS` lists further names that must each exist. The
  positional `<trace-id> <metric>...` form works as the plan wrote it.

**D8 — `tcms.outbox.failed`'s `dead` also counts a row parked `FAILED` at the attempt ceiling (O2, 2026-12-16).**
§4 gives the outcome two values, `retry` | `dead`, and the outbox has three ways a failed attempt ends: pending
again (`retry`), `DEAD` (no handler, an unreadable payload, a crossed company), and `FAILED` (the ceiling).
- Reading 1, a third value `failed`: mirrors the row status exactly. Rejected: it invents a name §4 did not
  decide, and the metric's question is "will this event still arrive by itself".
- Reading 2, **chosen**: `retry` = another attempt is scheduled; `dead` = none will follow, whatever the row says.
  Both `DEAD` and `FAILED` wait for an operator, so an alert on `dead` catches both. The status difference stays
  where an operator looks for it, on the row. To know which happened, `OutboxLedger.FailedAsync` returns the
  status after the transition.

**D9 — The outbox's signals are proven in `Tcms.IntegrationTests`, not `Tcms.Tenancy.UnitTests` (O2, 2026-12-16).**
O2's deliverable says the two unit projects prove each signal with the in-memory exporter. `OutboxDispatcher`
cannot run without Postgres: it reads due rows and claims each with `SELECT … FOR UPDATE` through `TcmsDbContext`.
The unit-project alternative was substituting the connection under EF (`SubstituteConnection`) and scripting every
result set — a test of the substitutes, not the dispatcher. So `OutboxTelemetryTests` (in the `Tenancy` filter the
O2 and G1 gates already run) proves `outbox.dispatch`, its tags, the `job.company` under it, a log line on its
trace and both counters, through the host's own pipeline with an in-memory exporter beside it.
`Tcms.Tenancy.UnitTests` proves `job.company` and `tcms.job.company.failed`; `Tcms.Http.UnitTests` proves the base.

**D10 — `ICompanyOwned` follows `FORCE ROW LEVEL SECURITY`, not the NOT NULL `company_id` alone (B1, 2026-12-17).**
025 D28 decided "a NOT NULL uuid `company_id`" makes a table company-owned. Three of this plan's tables break that
rule. `membership_invitation`, `api_token_lookup` and `sso_login_attempt` are on ERD §0.1's RLS exception list,
and each still has a NOT NULL `company_id`: the company a pre-authentication credential *targets*. Under D28's
rule they scaffolded as `ICompanyOwned`. The company filter would then hide their rows from the lookups that run
before any company is known. Without a company the read throws `CompanyContextMissingException`; in the instance
scope it reads `WHERE FALSE`. 025's own `CompanyFilterTests` (filter iff `pg_class` RLS) would have failed.
- Reading 1, a list of exception tables in the template: rejected, because it copies a list the ERD owns, which
  CLAUDE.md says to compute rather than read.
- Reading 2, **chosen**: `tools/scaffold.sh` reads the tables with `relforcerowsecurity` from `pg_class` after
  migrating. It passes them to `EntityType.t4` as `TCMS_SCAFFOLD_RLS_TABLES` (the template throws when it is unset).
  `ICompanyOwned` = in that set **and** a NOT NULL uuid `company_id`. Tenancy and Storage re-scaffold identically:
  `instance_audit_event` and `company` have no RLS, and `audit_event`, `outbox` and `attachment` do.

**D11 — `Tcms.Project.Persistence.Project` keeps its Java name, and callers alias it (B1, 2026-12-17).** D29 keeps
Java entity names, and the module is `Tcms.Project` (025 D8). So a bare `Project` anywhere outside
`Tcms.Project.Persistence` binds to the namespace and fails with CS0118 ("'Project' is a namespace but is used like
a type"), even with `using Tcms.Project.Persistence;`. A probe build in `Tcms.Project.UnitTests` confirmed it. The
alternative was a `JavaNames` row renaming the entity, for example `ProjectEntity`. Rejected, because it breaks the
one-to-one Java name the ledger and the ported tests cite. A file that needs the entity writes
`using ProjectEntity = Tcms.Project.Persistence.Project;` (as `Tcms.Project.UnitTests/ScaffoldedMappingTests.cs`
does) or qualifies it.

**D12 — Q1 proves on Java what compose can show, and stays inside this plan's operations (Q1, 2026-12-17).** Three
departures from "one BothBackends class per Java class, the Java's own requests":
- *Two classes are DotnetOnly.* `SignInLockoutTest` and `RateLimitTest` ran under their own `@TestPropertySource`
  (3 address attempts and a global ceiling of 1000; a token burst of 3 at 6 a minute) and set each request's remote
  address. The compose stack runs the defaults (10 and 20; 120 at 600 a minute), whose `Retry-After` would not be the
  Java's band, and sees every caller as the Docker gateway, an unknown address. Reading 1, BothBackends against
  compose: rejected, because the Java's literals (D5) could not hold and the address tests could not run. Reading 2,
  a second Java stack with test environment: rejected as a deployment change outside a `qa` task. **Chosen:** both
  are DotnetOnly with their own host, configured by `Harness/AuthLimitsBinding` under `Tcms:RateLimit:*` (the Java
  property names in .NET form) and, for addresses, `Harness/ClientAddressSeam` (an `IStartupFilter` setting
  `RemoteIpAddress` from `X-Test-Client-Address`). B3 binds its options to those keys. Neither was proven on Java.
- *Plan 027's endpoints are replaced by this plan's.* The Java read `/projects/{projectId}/cases` and wrote to
  `/cases` and `/suites`. Under D3 those tests would be `Awaits-027`, and token authentication, the rate limit and the
  error dispatch would go unproven on .NET in this plan. The subject is the credential, the limiter and the
  container, not the cases. **Chosen:** the project-scoped read is `GET /projects/{projectId}` (B7), the refused write
  is `POST /api-tokens`, the unreadable body is an issue request whose `expiresAt` is not an instant (the Java's was an
  unknown enum value), the wrong method is `DELETE /me/permissions`, and the controller's own bodiless 404 is an
  unknown project. All of it passes on Java.
- *Q1's tests go green across B2, B3, B5, B6 and B7, not B2 and B3 alone.* Already true of the Java classes, which
  redeem invitations (B5) and issue tokens (B6). Green at B2: the four `Identity/` classes. Green at B3: everything
  else except the five invitation tests (`AuthEndpointTests` `Should_PreviewAcceptOnceAndAdmit…`,
  `…InvitationTokenIsMadeUp`, `…ChosenPasswordIsWeak`, `…InvitationIsAskedAnonymously`;
  `SignInLockoutTests.…OneInvitationTokenPassesItsBurst`), green at B5, and the classes
  `ApiTokenAuthenticationTests`, `ErrorDispatchStatusTests` and `RateLimitTests`, green at B7 (B6's token endpoints and
  B7's project read). The B3, B5 and B6 prompts say so.

**D13 — Five Q1-era reds are not 501 (Q1, 2026-12-17).** Q1's bar was "red only on 501 or
`NotImplementedException`". Two kinds of test cannot meet it before B3:
- *An anonymous refusal.* `AnonymousRequestTests` (2 cases) and `EndpointAccessTests.Should_OpenOnlyTheHealthProbe…`
  assert the Java's bodiless `401` for an anonymous unknown path and for `/actuator/env`. The .NET has no
  authentication yet and answers `404`. Asserting "not 200" instead would pass on .NET today and assert nothing. Red on
  `404` until B3, for the right reason.
- *A sign-in in another plan's filter.* `SessionTokenProvider`'s .NET branch is deleted, as Q1 required, so
  `Ops/UnknownPathTests` (2 cases, plan 025) signs in on .NET and is red on the `501` of `POST /auth/login`. The 025
  gate filter (`Tenancy|Schema|Ops`) is therefore 170 green, 2 red, until B3. The B3 gate already runs it.

**D14 — Federated sign-in is proven on Java where the Java can be reached, and the doubles are trusted, not
trust-all (Q2, 2026-12-17).** Q2's prompt asked for every BothBackends test on Java and for the LDAP certificate to
be "trusted through the provider's registered CA". Two Java facts make both readings impossible as written:
`identity_provider` has **no CA column** (the Java trusts its JVM truststore, `LdapDirectory`), and the compose JVM
trusts only its default store, so it cannot trust a certificate generated per run. `OidcDiscovery.forIssuer`
refuses a non-https issuer at runtime, and `GithubUserClient` hard-codes `github.com`. What Q2 did instead:
- *One root per run.* `Harness/TestCertificateAuthority` makes a root and issues every double's certificate
  (SANs `localhost`, `127.0.0.1`, `host.docker.internal`). The .NET host trusts that root and nothing broader:
  `TrustInHttpClients` adds a certificate callback to **every `IHttpClientFactory` handler** (so B4 must make its
  OIDC, JWKS and GitHub calls through `IHttpClientFactory`), and LDAPS is trusted through the new setting
  `Tcms:Auth:Ldap:TrustedCaFile` (a PEM path the host loads for the directory's TLS). Reading A (the prompt): a
  per-provider CA. Reading B (taken): a deployment-wide CA file, the .NET form of the Java's truststore, because the
  schema has no column and 026 adds no migration for one.
- *SSO is DotnetOnly.* `SsoFlowTests` drive the two browser legs against an HTTPS `StubOidcIssuer` on the .NET host
  only; on Java it would need the per-run root in the JVM truststore. The Java's `LoopbackDiscovery` exemption is not
  ported: the stub speaks HTTPS, so no http exemption exists on .NET.
- *LDAP is BothBackends.* `LdapLoginEndpointTests` register `ldaps://127.0.0.1:<636>` on .NET and
  `ldap://host.docker.internal:<389>` on Java, seeded directly (registration refuses plain `ldap://`, runtime does
  not), so the Java run is over the plain listener and the .NET run proves the TLS. `Target.HostSeenByTheBackend`
  and `DoubleListenAddress` decide.
- *Social controller is BothBackends* and needs GitHub configured on the Java: **the compose stack for any Java run
  that includes `SocialControllerTests` starts with `TCMS_SOCIAL_GITHUB_CLIENT_ID=gh-client
  TCMS_SOCIAL_GITHUB_CLIENT_SECRET=gh-secret`** (compose passes both through; the values are `Harness/SocialSettings`'s,
  not secrets). Every .NET host gets the same pair. G1's prompt says so.
- *Social login service is DotnetOnly with real stubs, not mocks.* The Java mocked four beans; here `StubGithub` and
  a second `StubOidcIssuer` (Google) answer over HTTPS. That needs three .NET settings the Java hard-codes:
  `Tcms:Auth:Social:Github:WebBaseUrl`, `Tcms:Auth:Social:Github:ApiBaseUrl` (production defaults `https://github.com`
  and `https://api.github.com`) and `Tcms:Auth:Social:Google:Issuer` (default `https://accounts.google.com`).
- *Provider secrets are sealed as the Java seals them*: 12-byte nonce ‖ ciphertext ‖ 16-byte tag, AES-GCM, key
  `Tcms:Auth:ProviderSecretKey` (base64, 32 bytes; `TcmsAppFactory.ProviderSecretKey` per host, compose's
  `TCMS_IDENTITY_SECRET_KEY` on Java). The seeds write that layout, so B4 must read it.
- *The stub issuer signs `iat`/`exp` from the target clock* (`FakeTimeProvider`, starting 2026-12-16 09:00 UTC), so
  B4 must validate token lifetime against `TimeProvider`, not the wall clock.

**D15 — The harness no longer follows redirects (Q2, 2026-12-17).** The SSO and social legs assert the `302`
itself and read its `Location` (`Harness/BrowserRedirect`, asserted inside the clients). `ApiClient.ForJava` sets
`FollowRedirects = false` and `.NET` clients come from `ApiClient.ForHost` (`AllowAutoRedirect = false`). Q1's
counts are unchanged on both targets (57/57 on Java; 63 `501`, 58 B2, 3 `404` on .NET), and the 025 filter is still
170/2. A later test that wants to land on a redirect target follows it explicitly.

**D16 — Invitation mail is proven against a relay only on .NET; both backends share the no-relay install (Q3,
2026-12-17).** The Java tests replaced the mailer with a Mockito bean and read the link off it. Compose's Java has no
relay (`.env.example` leaves `SMTP_HOST` empty, so `UnconfiguredInvitationMailer` answers `emailed: false` and the
invitation is still issued), and the suite cannot repoint it. Reading 1, BothBackends with a relay: rejected, it
needs a second Java deployment. Reading 2, the mock's assertions dropped: rejected, "the link is in the mail" is the
point of `InvitationMailTest`. **Chosen:**
- *Two worlds.* `UserInvitationEndpointTests` (BothBackends) asserts the no-relay world on both backends: the
  shared .NET host is given no `Tcms:Mail:Host` either. What only the mock could show — `emailed: true`, "a refused
  or rejected invite sends nothing", the re-invited colleague redeeming, the Accepting group — is
  `UserInvitationDeliveryTests` (DotnetOnly, its own host on `Harness/MailFixture`, `greenmail/standalone:2.1.18`).
  So `UserInvitationEndpointTest` ports to two .NET classes.
- *The .NET settings B5 binds:* `Tcms:Mail:Host`, `Tcms:Mail:Port` (an absent or empty host is the unconfigured
  mailer: `emailed: false`, issued, logged); `Tcms:Invitation:BaseUrl` (every test host sets
  `http://localhost:5173`, the Java's local default — `TcmsAppFactory.InvitationBaseUrl`), `AcceptPath`
  (`/accept-invitation`), `Validity` (`P7D`), `FromAddress` (`tcms@localhost`). The link is
  `<BaseUrl><AcceptPath>?token=<secret>`.
- *The service seam is `Tcms.Identity.IInvitationService`* (`IssueIfPendingAsync(companyId, userId, issuedBy)` →
  `InvitationIssue(AcceptUrl, ExpiresAt, Issued)`; `PreviewAsync(secret)` → `InvitationDescription?`;
  `AcceptAsync(secret, password)` → `InvitationAcceptance.Accepted | Refused(InvitationRefusal)`), stubbed by
  `Pending/PendingInvitationService` throwing `NotImplementedException("B5")`. The mail goes out after the caller's
  transaction commits and before the call returns (none on rollback; at once with no transaction), so a test reads
  the mailbox once and never waits. A relay that refuses the connection leaves the invitation issued and redeemable
  (`MailFixture.DeadRelaySettings()`, a loopback port nothing listens on, replaces stopping the Java's GreenMail).
- *Issuing without provisioning.* `InvitationServiceTest` and `InvitationMailTest` issued through
  `CompanyProvisioningService.provision` (Q7/B9). Here they seed what provisioning leaves before it issues
  (`Seed.UninvitedAdminAsync`) and call `IssueIfPendingAsync`; `wasNoOp` and the reused account belong to Q7.

**D17 — Twelve Q3 tests cannot be green at B5 (Q3, 2026-12-17).** They read an endpoint a later task or plan ports;
each is red on that endpoint's `501`, never edited to avoid it:
- `GET /projects` (B7): `RoleGrantEndpointTests.Effect_Should_ShowNoProjects_When_AMemberHasNoGrant`,
  `…ShowExactlyTheGrantedProject…`, `…ReportTheGrantedRoleAsMyRole…`, `…ReachTheTeamsMembers…`,
  `Revoking_Should_TakeTheProjectAway_When_TheGrantIsRevoked`, `…RollTheDeleteAndItsAuditBack…`,
  `…TakeTheProjectAway_When_ACompanyAdminRevokesSomebodyElsesGrant`, and
  `UserInvitationDeliveryTests.Accepting_Should_StillSeeNoProjects_When_NobodyGrantedOne`.
- `GET /teams` (B6): `RoleGrantEndpointTests.Reads_Should_RenderTheTeamAndItsMembers…` and
  `…FilterTheTeamsProjectsToTheReadersSight…`.
- Issue creation (plan 030): `ProjectMemberEndpointTests.Agreement_*` (2), `[Category("Awaits-030")]`, so every
  `.Identity.` gate from B5 on adds `&TestCategory!~Awaits`.
Three tests are added beyond the Java's, an anonymous `401` each in `GranteeEndpointTests`,
`ProjectMemberEndpointTests` and `AuditLogReadTests` (the other three classes' are the Java's own). Like every
anonymous request to an unported operation here, they answer `501` on .NET until B5.

**D18 — An assistant's reach is read through `GET /projects/{id}`, not `GET /issues` (Q4, 2026-12-17).** The Java
`MeAssistantsTest` proved a token works, is confined to its project and stops when revoked with `GET /issues?projectId=`
(plan 030). Reading 1, keep the request and mark four more tests `Awaits-030`: rejected, because the subject is the
credential's scope, not the issue list, and the cap would go unproven on .NET in this plan. Reading 2, **chosen**
(after D12): ask `GET /projects/{projectId}` (B7), which answers the same `200` in scope, `404` outside it and `401`
once revoked — proven on Java. The two tests whose subject is an issue — the owner's `issue:delete` the token must not
carry, and the `issue.created` row's `actor_user_id/actor_token_id` — keep the Java's requests and are `Awaits-030`
(D3). So `MeAssistantsTests` goes green across B6 (9), B7 (4) and plan 030 (2), and `TeamEndpointTests.TeamGrantsReach_*`
(2, `GET /projects`) at B7, like D17's.

**D19 — `ProjectKeySequenceSchemaTest` is re-filed as two .NET classes and one Q7 case; issue keys are `IProjectKeys`,
not `IDisplayKeys` (Q5, 2026-12-17).** The Java class had four tests over two creation paths (provisioning,
`ProjectCreateService`) and one cross-company sweep as the superuser.
- Reading 1, one BothBackends class with all four: rejected. Provisioning is an operator verb (B9) that no HTTP request
  reaches, and compose's Java gives the harness no superuser connection for the sweep.
- Reading 2, **chosen**: `Project/ProjectKeyCounterTests` (BothBackends, proven on Java) creates through
  `POST /projects` and asserts the counter at 1 and all seven blocks of `tcms_seed_project_defaults` — the function is
  the subject, and that endpoint calls it; `Project/ProjectKeyCounterSweepTests` (DotnetOnly) is the both-ways sweep as
  the superuser; `provisioningSeedsTheCounter`, whose subject is the verb, moves to Q7 (its prompt says so). The ledger
  row is `ported` to `ProjectKeyCounterTests`, naming the other two.
- The class names leave out `Schema`, which the 025 gate filter matches (and `Tenancy`, `Ops`, `Review`, which other
  gate filters match).
- B7's block said "Project keys come from `IDisplayKeys` and the key sequence". `IDisplayKeys` numbers the five
  company-scoped types; the Java `ProjectKeys` is a second allocator over `project_key_sequence` (its own javadoc says why).
  Q5 declared it as `Tcms.Project.IProjectKeys` (`AllocateAsync(projectId, count)` → `ProjectKeyAllocation(Prefix,
  FirstValue, Count)` with `SeqAt`/`KeyAt`; `InvalidOperationException` naming `tcms_seed_project_defaults` for a missing
  or invisible counter, `ArgumentOutOfRangeException` below one), registered as `Pending/PendingProjectKeys`
  (`NotImplementedException("B7")`), the way Q1 declared the identity interfaces. B7's prompt is rewritten to match; its
  task block's bullet is superseded by this.

**D20 — A review test is `Awaits-0NN` by the code it reaches, not by the subject type it names (Q6, 2026-12-17).**
- Reading 1, by the subject type: every test naming `CASE`, `SUITE`, `PLAN` or `DOC` is `Awaits-027/028/029`. That
  would hold back the four `Counts_` impact tests (review rows seeded past the API: `review.subject_id` has no foreign
  key, the property that lets a review outlive its subject) and `Isolation_…NobodyEverSubmittedTheSubject` (a `GET` by a
  seeded case's id): B8 can make all five green, and nobody would run them on .NET until 029.
- Reading 2, **chosen**: a test is `Awaits-0NN` when it drives code plan 0NN ports — a plan's ladder or edit (028), a
  suite's ladder or the case bulk path (027), a documentation impact source (029), a subject directory (per type). The
  Java `ReviewService` never consults `ReviewSubjectDirectory` (only notifications do), so a review row and a `GET`
  reach no later plan's code. A test that drives two ladders carries both categories; each plan removes its own.
- Plans are created through `POST /plans`, as the Java fixture did ("so its shape is never a fixture's opinion"),
  rather than seeded as the prompt's trap suggested: every plan test is `Awaits-028` either way, and a seeded
  `test_plan` would need its version and scope rows right by hand. Suites and cases are seeded (`Seed.KeyedSuiteAsync`,
  `KeyedCaseAsync`, as the Java wrote them in SQL); a draft page is seeded for the one `Awaits-029` test.
- `ReviewSubjectDirectoryTest` needs the port to compile, so Q6 declared `Tcms.Project.IReviewSubjectDirectory`,
  `ReviewSubject` and `ReviewSubjectType` (no registration), as Q5 declared `IProjectKeys`. `IReviewImpactSource` was not
  declared: the Java `TheSpi.defaultsAnswerNone` tested Java default methods, and its observable is the all-zeros
  test; `registeredSourcesAreFolded` became `Sources_…` over a seeded draft page.

**D21 — The provisioning tests observe the verbs from outside; what only a service call reaches is left to B9 (Q7,
2026-12-17).** The Java classes called the services and read their result records; Q7 runs the verbs.
- Reading 1, port service-level tests: declare `ICompanyProvisioning`, `IExportCompany` and friends in
  `Tcms.Provisioning` with `Pending*` stubs, as Q1/Q5 declared interfaces, and call them in a DI scope. Rejected: the
  prompt's deliverable is the verb, and a service call would fix B9's internal shape in a Q test.
- Reading 2, **chosen**: every test drives a verb through `Harness/OperatorVerbRunner` (the server's own entry point,
  in process) and reads its stdout in the Java commands' words (`Harness/VerbOutput`) and the database. Four Java
  cases no verb can reach are not ported and are B9's unit tests next to `ExportCompanyCommandTest`:
  `ExportCompanyTest.theExportRefusesWithNoCompanyContext` and `…WhenTheContextNamesAnotherCompany` (the verb opens its
  own context from the slug), `GrantInstanceAdminServiceTest.recordsTheActor` (the command always passes no actor) and
  `CompanyProvisioningServiceTest.doesNotLeakCompanyContext` (a Java thread-local). The request-constructor refusals
  became the verb's usage refusals (exit 2, the message on stdout, nothing written).
- `ExportRedactionSweepTest` stays computed from `information_schema.columns`, against what the archive's manifest
  says it redacted (`tables[].redactedColumns`) and excluded (`excludedTables`). The Java `DELIBERATELY_KEPT` never
  reaches the manifest, so its 17 entries — decisions that a suspect-looking name is not a credential, each with the
  Java's reason — are `Harness/ExportCoverage.KeptOnPurpose`, swept both ways like the Java list; the suspect name
  fragments are the Java's rule. `everyKeepCarriesAReason` is not ported: the reason is part of every entry's type.
  A later column that is suspect but benign is added there, by a `Q` task, with its reason.
- The manifest is read as JSON (`Dtos/ExportManifestDto`, unmapped members disallowed), not matched as Jackson's
  pretty-printed text, so B9 keeps the Java's fields and names, not its whitespace. `schemaVersion` is asserted
  non-empty: the .NET head is DbUp's, not Flyway's.

**D22 — The permission catalogue is compiled in, not read from the `permission` table (B2, 2026-12-17).** The Java
`PermissionCatalogue` read the table once, lazily, and threw on an empty read.
- Reading 1, port it as written: a singleton that loads the keys through a scope on first use. Rejected: the plan's
  check "the C# catalogue equals `frontend/src/lib/permissions.ts`" would need a database in `Tcms.Identity.UnitTests`,
  and a new key arrives as a migration and a release either way, so nothing is gained by reading it at run time.
- Reading 2, **chosen**: `Tcms.Identity.PermissionKeys.All` (89 keys, by area) is the third copy;
  `PermissionCatalogue.Default` wraps it and refuses an empty list naming `V1__initial_schema.sql`, as the Java did.
  The copies are compared both ways: `PermissionCatalogueTests` against `permissions.ts`, and
  `PermissionEvaluatorTests.Should_DeriveFullCoverageFromTheCatalogue…` against the table (an Instance Admin holds exactly
  the catalogue). A key in the table but not in the list fails loudly at `PermissionSet.Of`, never as a denial.
  `PermissionRepository` is `dropped`; `PermissionSetTest.catalogueIsMemoized` has nothing to count and is not ported.

**D23 — B2 ports the evaluator without the API token ceiling, and only the role-assignment queries it reads (B2,
2026-12-17).** The Java evaluator capped every term to the token's role (`cappedToToken`, `TokenContext`, a token
component in the memo key) and `RoleAssignmentRepository` holds ten native queries.
- Reading 1, port all of it in B2. Rejected: `TokenContext` is B3's (API token authentication), and four queries
  (`findGrantees`, `findCompanyRoleNames`, `findHeldOnProjects`, `findHeldCompanyWide`) have callers only in B5/B6's
  services, so they would land untested.
- Reading 2, **chosen**: `PermissionQualifiers.NarrowedBy` (the ceiling's arithmetic) is ported and unit-tested; B3
  adds the token term (`RoleRepository#findHeldPermissionsForRole`, the cap, the memo key's token). The evaluator's four
  queries and the two role-name queries are `RoleAssignmentQueries`; the other four go with B5 (`findGrantees`) and B6
  (the org chart's three).

**D24 — Reads before authentication run in child DI scopes; the request's company is entered once, on success (B3,
2026-12-17).** The pv check reads `app_user` (instance scope), the API token resolves `api_token_lookup` (no company)
and then `api_token` (its company), all before the request's company is known.
- Reading 1, enter the request scope as the instance for the reads, then the company. Impossible: a second `Enter*`
  throws by design (025 §5), and "resetting" it is the defect that rule exists to prevent.
- Reading 2, **chosen**: `SessionEpochs` and `ApiTokenAuthenticator` each open a child scope
  (`IServiceScopeFactory.CreateAsyncScope`) with its own context and `DbContext`; the request scope is entered only in
  the handler's success path. Cost: one extra `DbContext` per authenticated request (the Java made one extra query too).

**D25 — `ClientAddress` reads the connection's `IPAddress`; the Java's string-parsing cases are not ported (B3,
2026-12-17).** The Java parsed `getRemoteAddr()` by hand, and `ClientAddressTest.garbageIsUnknown` covered
hostnames, out-of-range octets, zone ids and two addresses in one string.
- Reading 1, port the parser and its rows. Rejected: ASP.NET Core hands over a parsed `IPAddress`; there is no string
  to be wrong, so the rows would test a parser nothing calls.
- Reading 2, **chosen**: `KeyOf(IPAddress?)`; a missing address is the one "garbage" left and is a row. An IPv4-mapped
  IPv6 address is read as its IPv4 address (Kestrel's dual-stack sockets produce them; the Java never saw one).

**D26 — The abuse log does not name the account (B3, 2026-12-17).** The Java `AbuseLog` wrote the sign-in address as
typed (`account=`).
- Reading 1, keep it, flattened. Rejected: plan §4 keeps email out of every log message and attribute.
- Reading 2, **chosen**: route, client address, limit, retry-after and reason only. A lock reads by route and address;
  which account was locked is not recoverable from the log.

**D27 — Deny-by-default is a middleware before routing, not an authorization fallback policy (B3, 2026-12-17).**
- Reading 1, `UseAuthorization` with a `FallbackPolicy` requiring an authenticated user. Rejected: it runs after
  routing and only on matched endpoints, so an anonymous unknown path would be `404` — the route table leaks, which
  025 D33 and `AnonymousRequestTests` refuse.
- Reading 2, **chosen**: `TcmsAuthenticationMiddleware` authenticates and refuses anonymous non-public requests before
  routing (bodiless `401`, status pages off). A *presented* session that fails is `401` on every route, the auth routes
  included, as Spring's bearer filter answered it; an API token that fails is left anonymous, as the Java's filter did.
  No `UseAuthentication`/`UseAuthorization`; permission checks are `RequirePermission` filters (D28).

**D28 — `RequirePermission` lives in `Tcms.Identity`, and answers `404` before `403` on a project route (B3,
2026-12-17).** `Tcms.Auth` is a leaf no other module may reference, and the evaluator is Identity's.
- Reading 1, put it in `Tcms.Auth` or `Tcms.Http`. Rejected: Auth is a leaf; Http cannot see `IPermissionEvaluator`.
- Reading 2, **chosen**: `PermissionEndpoints.RequirePermission<TBuilder>(string)` in `Tcms.Identity` (unknown key →
  `ArgumentException` at mapping). The question follows the request: a `{projectId}` route value → the project term
  (no `project:read` → bodiless `404`, §6t; else `403` scope PROJECT), a company open → company-wide (`403` COMPANY),
  none → instance-wide (`403` SYSTEM). Consequence for B7: `Tcms.Project` must not reference `Tcms.Identity`, so it
  cannot call this itself — B7 decides between applying it from the composition root to the groups Project maps and a
  Project-declared port Identity implements (as `IProjectAccess`), and records it.

**D29 — The shared test host's limits never refill (B3, 2026-12-17).** `IntegrationSuite`'s host runs the default
limits on a frozen `FakeTimeProvider`, so the public-route global bucket (burst 60, every `/auth/**` call but login and
logout) and the failed-sign-in ceiling (burst 20) are spent for the whole run.
- Reading 1, relax the limits for tests in code. Rejected: no `if (env == "Test")`, and the harness is Q-owned.
- Reading 2, **chosen**: record it. Measured on this commit: 504 `.Auth.`/`.Identity.` tests, Q2's and Q3's included,
  no `429` — the limiter runs before the stubs, so today's call volume is already counted. A `429` that appears on the
  shared host once B4/B5's flows land is this, and is the harness's to fix (G1 with the user), never the limits'.

**D30 — `compose.yaml`'s `dotnet` profile needs the JWT secret, and B3 did not edit it (B3, 2026-12-17).** The secret is
now required (D4); `backend-dotnet` in compose sets only `ConnectionStrings__App`, so `docker compose --profile dotnet
up` stops at `ValidateOnStart`.
- Reading 1, add `Tcms__Auth__Jwt__Secret: "${TCMS_JWT_SECRET:?…}"` in B3. Not taken: `compose.yaml` is outside the
  backend tree a `be` task owns.
- Reading 2, **chosen**: G1 adds that line (`.env.example` already carries `TCMS_JWT_SECRET`) and, when B4 lands,
  `Tcms__Auth__ProviderSecretKey` beside it. No gate runs the `dotnet` profile, so nothing goes red meanwhile.
  B4 (2026-12-17): `Tcms__Auth__ProviderSecretKey` is now required too; the Java reads the same key as
  `TCMS_IDENTITY_SECRET_KEY`, which `.env.example` already carries, so G1 maps that variable.

**D31 — LDAP runs over Novell.Directory.Ldap.NETStandard, not System.DirectoryServices.Protocols (B4, 2026-12-17).**
Probed against the fixture's `osixia/openldap` over LDAPS on macOS: S.DS.P binds over plain LDAP, but over LDAPS it
binds only with `LDAPTLS_REQCERT=never`. Neither `LDAPTLS_CACERT` pointing at the run's root,
`TrustedCertificatesDirectory`/`StartNewTlsSessionContext`, nor `VerifyServerCertificate` makes the native libldap trust
a configured CA, so `Tcms:Auth:Ldap:TrustedCaFile` (D14) could not be honoured.
- Reading 1, S.DS.P with `REQCERT=never` on macOS. Rejected: it turns certificate checking off. A directory password
  then goes to whoever answers on the port.
- Reading 2, **chosen**: Novell 4.1.0. It is a managed client over `SslStream`, so the validation callback rebuilds the
  chain against the PEM (`X509ChainTrustMode.CustomRootTrust`; the system's verdict stands when it is clean, and a name
  mismatch is never forgiven). The probe bound and searched with it, and it refused a wrong root. The Linux image needs
  no native libldap.

**D32 — LdapDirectoryTest is ported in two halves (B4, 2026-12-17).** The Java test binds against an in-memory UnboundID
server. .NET has no in-process directory, and a unit test may not start a container.
- Reading 1, a Testcontainers directory in `Tcms.Auth.UnitTests`. Rejected: a unit test constructs the class and starts
  nothing.
- Reading 2, **chosen**: unit tests cover what needs no directory. `LdapValuesTests` covers RFC 4515 escaping, the
  placeholder and `objectGUID` rendering. `LdapDirectoryTests` covers the empty-password refusal, an unreachable or
  malformed URL, and cancellation. The binds (search-then-bind, wrong password, a rename at the directory, an unknown
  person) are Q2's `LdapLoginEndpointTests` against the real fixture.

**D33 — `ApiClient.ForDotnet` no longer follows redirects (B4, 2026-12-17).** D15 says the harness does not follow
redirects. On .NET that held only at the handler: RestSharp 114 follows a `302` itself, past
`AllowAutoRedirect = false`. The in-memory host then answered the SPA or issuer URL it named, so every redirect leg read
`401`. Before B4 nothing answered a `302`, so nothing showed it.
- Reading 1, leave the harness and record 13 red tests. Rejected: the tests and D15 say what is meant, and that is the
  `302`.
- Reading 2, **chosen**: `ForDotnet` sets `FollowRedirects = false`, as `ForJava` does. No assertion, data or timeout
  changed. The client now does what its own summary and D15 already said.

**D34 — GitHub's authorize page has its own setting (B4, 2026-12-17).** Q2's `SocialLoginServiceTests` point
`Github:WebBaseUrl` at the stub and still expect `https://github.com/login/oauth/authorize?`. The Java hard-codes that
URL.
- Reading 1, a constant in code. Rejected: a URL belongs in configuration.
- Reading 2, **chosen**: `Tcms:Auth:Social:Github:AuthorizeUrl`, defaulting to the Java's constant. The browser leg is
  never faked; the back channel (`WebBaseUrl`, `ApiBaseUrl`) is.

**D35 — `UuidV7IdGenerator` is monotonic within a millisecond (B4, 2026-12-17).** Q2's
`SocialIdentityServiceTests.Should_ListOldestFirst…` links two identities under the host's frozen clock. Their
`linked_at` ties, the `ThenBy(id)` tie-break compared two random UUIDv7 tails, and the test passed one run in two. The
same holds for any two ids made within one real millisecond: the generator's own summary ("ids sort by when they were
made") was not enforced.
- Reading 1, order by `xmin`, or record the test as wrong. Rejected: the defect is in the ids, and four other
  `ThenBy(id)` callers share it.
- Reading 2, **chosen**: RFC 9562 §6.2. An id that would not sort after the previous one is the previous one plus one,
  counted across the 74 random bits under a lock. Version and variant are kept, and so is the millisecond until the
  counter carries.

**D36 — `emailed` means the mail left, not "a relay is configured" (B5, 2026-12-17).** The Java answered
`emailed = issued && mailer.isConfigured()`, decided before the mail is sent: a relay that refuses the connection still
said `emailed: true`. B5's prompt states the failure case as "logged, `emailed: false`, and the invitation stays issued
and redeemable".
- Reading 1, the Java's formula. Rejected: the admin would be told that a message that never left was sent, and the
  person would never learn they were invited.
- Reading 2, **chosen**: `emailed` is `InvitationService.Delivered(companyId, userId)`, true only when MailKit's send
  returned for this scope's invitation. Unconfigured, failed and nothing-minted all answer `false`. No Q3 test runs a
  dead relay through `POST /users`, so the two readings differ on no test.

**D37 — The SMTP mailer speaks neither STARTTLS nor AUTH (B5, 2026-12-17).** The Java sends plain SMTP unless
`spring.mail.properties.mail.smtp.starttls.*` and a username/password are set. Production sets them all
(`deploy/compose.prod.yaml`: 587, STARTTLS required, AUTH, 10 s timeouts). D16 binds only `Tcms:Mail:Host`/`Port`.
MailKit's `SecureSocketOptions.Auto` upgrades onto any advertised STARTTLS, and GreenMail advertises it with a private
certificate, so every send failed the handshake and no Q3 mail arrived.
- Reading 1, add `Tcms:Mail:StartTls`/`Username`/`Password` now. Rejected: nothing in this plan consumes them, and a
  knob no test proves is an unset one.
- Reading 2, **chosen**: `SecureSocketOptions.None`, the Java default without those properties. **The cutover plan
  must add** STARTTLS-required, credentials and timeouts before .NET sends production mail.

**D38 — `Tcms:Invitation:Validity` is a .NET `TimeSpan`, not ISO-8601 (B5, 2026-12-17).** D16 writes the default as
`P7D`, the Java `Duration`'s form. The configuration binder reads `TimeSpan` as `d.hh:mm:ss` (`7.00:00:00`) and
refuses `P7D`.
- Reading 1, a custom ISO converter. Rejected: no setting in the repository uses it.
- Reading 2, **chosen**: the binder's format. The default is 7 days; `InvitationOptionsValidator` refuses a
  non-positive value at start-up.

**D39 — Five Q4 tests stay red past B6, not six (B6, 2026-12-17).** D18 lists
`MeAssistantsTests.OwnRowsOnly_Should_AnswerNoContentTwiceAndStopTheSecret…` among the six that read
`GET /projects/{projectId}` and wait for B7. Its last request presents the *revoked* secret: `ApiTokenHandler` refuses it
with `401` before routing, so the stub is never reached and the test is green at B6. Reading 1, it is green by accident
and should be counted red until B7: rejected, the `401` it asserts is the authentication path's real answer, which B7
does not change. Reading 2, **chosen**: count five, and B7's gate expects them. No test was edited.

**D40 — B6 emits two counters §4 did not name (B6, 2026-12-17).** §4's table gives B6 no signal; the core rule asks a
metric per business event, and issuing or revoking a credential is one. B6 adds `tcms.identity.api_token.issued` and
`tcms.identity.api_token.revoked` (`{token}`, tag `surface` = `admin` | `assistant`, no ids), plus `[LoggerMessage]`
decision logs with the token id (never the secret or its prefix). Reading 1, leave them out until a plan names them:
rejected, an unmeasured credential path is the gap the rule exists for. Reading 2, **chosen**: emit them; G1's
telemetry smoke may check them alongside §4's table. No span: ASP.NET Core's server span covers each operation.

**D41 — The project module gates in its services, through `IProjectAccess`; `RequirePermission` is not applied to its
routes (B7, 2026-12-17).** D28 left B7 two options. Reading 1, `Tcms.Server` wraps the route groups Project maps in
`RequirePermission("<key>")`: rejected, because four of the Java's gates are not one constant key per route — a create
names no project (a COMPANY key, honest 403, no 404), a classification write reads its key from the stored dimension
(`project:settings` or `company:vocabulary`, decided only after the dimension resolves, and refused with no `permission`
member), a settings read costs visibility only while its write costs a key, and the refusal sentences differ by what
the caller pressed (archive, colour, settings). A route filter would answer the wrong key or the wrong sentence on each.
Reading 2, **chosen**: the port Identity already implements — `ProjectGate` (`src/Tcms.Project/ProjectGate.cs`) asks
`IProjectAccess.CanViewAsync`/`CanDoAsync`/`CanDoInCompanyAsync`, visibility before the key, as the Java
`ProjectService.readGranted`/`writeGranted`/`createGranted`/`writeGrantedOnTarget` did and as B5's
`ProjectMembershipService` already does. The evaluator behind it applies the API token's role cap and project pin (B3),
so a token pinned elsewhere is a `404` on `GET /projects/{projectId}` (Q1's `…TheTokenIsProjectScoped` cases, green).

**D42 — B7 ports `/settings/review-impact` and declares `IReviewImpactSource` and `ReviewSettings` (B7, 2026-12-17).**
B7's deliverable says `/settings` (3); the third is `GET …/settings/review-impact`, which reads `review` and
`review_participation` and every `IReviewImpactSource`. B8's prompt says B8 declares `IReviewImpactSource`. Reading 1,
leave review-impact on the stub for B8: rejected, the deliverable counts it and the stub would have to come back off
in B8 anyway. Reading 2, **chosen**: B7 ports it, declares `Tcms.Project.IReviewImpactSource` (async,
`DraftDocPagesAsync`, `PlansBlockedFromRunningAsync` → contract `PlansBlockedFromRunning`), resolves it as
`IEnumerable<T>` with none registered, and declares `Tcms.Project.ReviewSettings` (with `EditAfterApprovalMode` string
constants) because the impact read hands it to the sources. The two review counts are the Java JPQL ported as is (IN_REVIEW
rows per subject type; IN_REVIEW reviews with any LGTM from a user other than a non-null `created_by`). Q6's 23 non-Awaits
tests that drive `/settings` and review-impact pass at B7 (below); B8 owns any change they need.

**D43 — A case status with no colour fails the read instead of serving `null` (B7, 2026-12-17).** The contract requires
`CaseStatus.color`; `case_status.color` is nullable; only `tcms_seed_project_defaults` writes statuses and it sets every
colour. The Java served `null`. Reading 1, serve `null` (or `""`) as the Java did: rejected, the generated record's
`color` is non-nullable, and the house rule for a stored value the contract cannot express is `ContractEnum`'s — fail
loudly (`InvalidOperationException`, a `500` naming the trace id) rather than render a default. Reading 2, **chosen**:
throw, in `ProjectConfigurationService.ViewOf`. No test reaches a null; the status-editing endpoint that first can is
where the `NOT NULL` migration belongs, as the Java's own comment says.

**D44 — `IClientDirectory` declares two of the Java's four members (B7, 2026-12-17).** The Java `ClientDirectory` also
has `activeClients()` and `contactsOf(clientId)`, asked by `crm`/`staffing` screens plan 032 ports. Reading 1, declare
all four now: rejected, two members with no consumer in this plan (core rule: every member has a consumer). Reading 2,
**chosen**: `NamesOfAsync` and `ExistsInCompanyAsync`; plan 032 adds the other two with their first consumer and
replaces `PendingClientDirectory`. `ClientContactRef` stays `pending` in the ledger for 032.

**D45 — The ladder half of `ReviewService` is the public port `IReviewLadder`; `ReviewSubjectType` serializes as the
Java names (B8, 2026-12-17).** The Java `ReviewService.moved`/`refuses`/`refusesEach`/`reReviewOnEdit` are called by the
suite, case, plan and page ladders in `repository`, `execution` and `documentation` (027–029). Reading 1, make
`ReviewService` public: rejected, its constructor takes `ProjectGate` and `ProjectSettingsService`, which are internal, and
making those public widens the foundation surface for nobody. Reading 2, **chosen**: a public `Tcms.Project.IReviewLadder`
(those four, async), implemented by the internal `ReviewService` and registered as the same scoped instance, so a ladder and
an endpoint read one policy — the `IProjectKeys` precedent, though the core rule frowns on a one-implementer interface.
`actorId` is a non-null `Guid` (the Java's "null actor" arm had no path and `review_participation.user_id` is `NOT NULL`).
Q6's `ReviewSubjectType` members gained `[JsonStringEnumMemberName("CASE")]` etc.: `TcmsJson`'s enum converter would
otherwise write `Case`, and an outbox consumer indexes on `CASE` (025 D36; `ReviewEventPayloadTests` pins it).

**D46 — The coverage floor over B8's files is not met: `ReviewService`'s write paths are reached only by `Awaits-*` tests
(B8, 2026-12-17).** A review opens only through a status ladder (`IReviewLadder.MovedAsync`), and every ladder is a later
plan's (027/028), so every Q6 test that writes on a review — or asserts a `review.*` outbox row, the `review.transition`
span or `tcms.review.transitions` — is `Awaits-027/028`. Measured over the 28 files B8 touched, unit + the two gate filters
merged: **56.2% branches (162/288)**; `ReviewService` alone 2/115 (it is async EF orchestration: unit tests may not fake
`DbContext` or use the in-memory provider); every other file 160/173 = **92.5%**. Reading 1, reach 80% now with a
DotnetOnly integration test that seeds an open review (`Seed.OpenReviewAsync`) and drives the five writes: rejected here —
integration tests are `qa-api-dotnet`'s, and Q6's tests are read-only. Reading 2, **chosen**: move every rule out of the
service into pure, unit-tested code (`ReviewPolicy`, `ReviewRendering`, `ReviewRows`, the two edits, the entity
behaviours), leave the orchestration to the `Awaits-*` tests, and record the gap. Resolved by plan 028's gate (it removes
`Awaits-028` from 69 of Q6's tests) or, sooner, by G1 with the user — a DotnetOnly seeded-review test is the follow-up if
the user wants the floor met inside 026. The B8 signals are therefore built but never emitted in this plan.

**D47 — One assertion of Q7's `ExportTablesTests` cannot pass, and stays red (B9, 2026-12-17).**
`Should_WalkOrExcludeEveryTableAndNeverBoth_When_ACompanyIsExported` ends with
`Assert.That(Manifest.ExcludedTables.Select(table => table.Reason), Is.SubsetOf(ExclusionReasons))`. NUnit's `SubsetOf`
compares as a multiset: each of the four reasons may be used once. The manifest names 11 excluded tables, so seven
repeats are reported as "Extra items", although every value is one of the four. Reading 1, the code is wrong: rejected,
no manifest that lists each excluded table with its reason can satisfy it (three tables are
`CREDENTIAL_ONLY` in the Java too), and dropping tables or inventing reasons would break the two assertions above it.
Reading 2, **chosen**: the assertion means "every reason is a known one" and needs `.Distinct()` (or
`Is.All.AnyOf(...)`). The test's other two assertions pass. Q tests are read-only, so it is left as it is. G1 resolves it
with the user.

**D48 — How a provisioning verb runs: the owner's connection, an unstarted host, logs on stderr, a verb found past the
options (B9, 2026-12-17).** (a) The verbs use `ConnectionStrings:Owner` as the modules' one pool. Reading 1, `App`, as the
Java did: rejected, Q7 supplies only `Owner` and 025 D24 gives verbs that string. Row-level security is forced on the
owner, so isolation is the same. (b) The host is built and never started. Starting it would run `OutboxDispatcherService`
beside the command and require settings only the web host needs; `ProvisioningVerb` therefore resolves the OTel providers
itself, and disposing the host flushes them. (c) Console logs go to stderr and EF Core's statements are off: stdout is only
what the operator asked for, including the activation link, which is in no log. (d) `OperatorVerbs` finds a registered
verb anywhere among the arguments, by its exact name, as the Java `OperatorCommandsTest.afterOptions` requires; `migrate`
gains this too. An unknown first word is still exit 2.

**D49 — Span names are `provisioning.provision_company`, `.grant_instance_admin`, `.issue_invitation` and
`.export_company`; `schemaVersion` is a number (B9, 2026-12-17).** §4 says `provisioning.<verb>` and also "snake case"; the
verbs are kebab case. Reading 1, the verb verbatim: rejected, every other span is snake case. Reading 2, **chosen**:
snake case. The manifest's `schemaVersion` is the head script's number (`"15"`), as Flyway's was, not DbUp's script name:
an importer compares a version, and the Java's archives carry a number.

**D50 — Only `grant-instance-admin`'s service keeps an actor (B9, 2026-12-17).** All three Java write services take one
and every command passes null. `GrantInstanceAdminService` keeps it because `recordsTheActor` is a case D21 asks for; on
the other two it would be a parameter no caller sets. The Java's lookups of a role by name with a scope check are also
gone: `Role.CompanyAdminId` and `Role.InstanceAdminId` are constants.

**D51 — `export-company` refuses a company that has no project yet, as the Java does (B9, 2026-12-17).** `case_status` is
one of the five sentinel tables, and `V13`'s `tcms_seed_project_defaults` is what fills it, so a company provisioned
without `--project-key` has none and the export exits 1 with "The sentinel table 'case_status' is empty". Found by running
the built verbs; Q7 and the Java tests always provision a first project. Reading 1, drop `case_status` from the sentinels:
a behaviour change to a data-protection path that nobody asked for. Reading 2, **chosen**: port it as it is and record it.
The way round it is to give the company a project first (re-running `provision-company` with `--project-key` and
`--project-name` does). The Java's side is read from its code and seed functions, not run. The fix is small (a sentinel list
without the per-project tables) and is the user's decision, for both backends or after the cutover.

## Open questions

None. 025's open question 1 is answered by D2.

## 6. Tasks

### O1 — The local telemetry stack

**Stack:** `infra` · **Agent:** `observability-engineer-dotnet`
**Deliverable:** `docker compose -f deploy/local/docker-compose.yml up -d` starts one `grafana/otel-lgtm`
container (tag pinned to the latest release read from Docker Hub, never `latest`), with OTLP on
`127.0.0.1:4317`/`4318` and Grafana on `127.0.0.1:3000`. `deploy/local/README.md` gives the start, stop and query
commands and the Grafana datasource UIDs for Tempo, Loki and Prometheus. `deploy/local/smoke.sh <trace-id>
<metric>...` queries the three backends through Grafana's datasource proxy, prints each result and exits non-zero
on a missing signal.
**Depends on:** —
**Budget:** ~60k — floor 25k, the plugin's observability skill 8k, plan §4 3k, `compose.yaml` and `deploy/README.md`
for port and naming conventions 4k, three files written 8k, container start and query read-back 5k, churn ×1.2
**Gate: own tests** — `docker compose -f deploy/local/docker-compose.yml config -q`, `up -d`, wait for
`curl -fsS 127.0.0.1:3000/api/health`, then send one span and one metric with `otel-cli` or a `curl` OTLP/HTTP
JSON post to `:4318`, run `deploy/local/smoke.sh` against them (green), `down -v`.

- Ports bound to `127.0.0.1` only. The project name is `tcms-telemetry`, so `down -v` never touches the `tcms`
  project's volumes.
- `smoke.sh` takes the Grafana URL from `GRAFANA_URL` (default `http://127.0.0.1:3000`) and uses the image's
  anonymous admin. It is a shell script with `curl` and `jq` and no other dependency.
- **Not in O1:** anything in `backend-dotnet/` (O2). Production telemetry (the cutover plan, 033).
- **As built (2026-12-16):**
  - Files: `deploy/local/docker-compose.yml` (project `tcms-telemetry`, service `lgtm`, container
    `tcms-telemetry-lgtm`, volume `tcms-telemetry_lgtm-data` on `/data`, healthcheck on `/api/health`; host ports
    can be overridden with `TELEMETRY_{GRAFANA,OTLP_GRPC,OTLP_HTTP}_PORT`), `deploy/local/smoke.sh`,
    `deploy/local/README.md`, and an extra one, `deploy/local/send-sample.sh`. That script posts one span
    (`smoke.sample`), one log line on it and one counter (`tcms.smoke.sample`, service `tcms-smoke`) over
    OTLP/HTTP JSON and prints the trace id.
  - Image tag `0.43.0`: Docker Hub's newest non-`latest` tag on 2026-12-16 (pushed 2026-12-11); Grafana 13.3.2.
  - Datasource UIDs, read from `/api/datasources`: `tempo`, `loki`, `prometheus` (and `pyroscope`, unused). Loki
    already has a `trace_id` derived field linking to Tempo. smoke.sh does not hard-code the UIDs: it looks each
    one up by type at run time.
  - Diverged (D7): the Grafana URL comes from `TCMS_GRAFANA_URL`, and the script adds `span:<name>` and
    `SMOKE_SPANS`. A metric can be given as an OTel dotted name (translated, matching `_total`, unit and
    `_bucket` suffixes), an exact Prometheus name, or a PromQL selector. Retries are `SMOKE_RETRIES` (10) ×
    `SMOKE_INTERVAL` (2 s). Exit codes: 0 found, 1 missing, 2 usage or Grafana unreachable.
  - Gate evidence: `config -q` passed; `up -d` gave a healthy container, ports `127.0.0.1:{3000,4317,4318}`;
    `trace_id=$(deploy/local/send-sample.sh); deploy/local/smoke.sh "$trace_id" tcms.smoke.sample` printed
    PASS for the trace (1 span), the Loki line `[tcms-smoke] smoke sample log line` and the series
    `tcms_smoke_sample_total = 1`, then `smoke: OK`, exit 0, under bash 5.3 and macOS `/bin/bash` 3.2. The
    `span:smoke.sample` and `SMOKE_SPANS` forms passed too. The negative path: a made-up trace id, a missing
    metric and a missing span name each FAIL, and the script exits 1 after 3 × 2 s (`SMOKE_RETRIES=3`,
    12.5 s). `down -v` removed the container, network and volume; no `tcms_*` volume was touched.
  - Unverified: the smoke against the .NET backend's own signals (O2 is first). The README's hand queries
    (TraceQL search, label values, Loki by service) were each run once against the sample data.

### O2 — The .NET backend exports traces, metrics and logs

**Stack:** `be` · **Agent:** `observability-engineer-dotnet`
**Deliverable:** `AddTcmsTelemetry()` (in `src/Tcms.Http/Telemetry/`) is called by `TcmsApp`. With
`OTEL_EXPORTER_OTLP_ENDPOINT` set, the host exports ASP.NET Core, HttpClient, Npgsql and runtime signals and every
`Tcms.*` source and meter over OTLP. With it unset, nothing is exported. `TcmsTelemetry.For(module)` returns the
module's `ActivitySource` and `Meter`. The outbox and `CompanyJobScope` emit §4's O2 spans and metrics.
`Tcms.Http.UnitTests` and `Tcms.Tenancy.UnitTests` prove each signal with an in-memory exporter.
**Depends on:** O1 (its stack, for the gate's telemetry smoke).
**Budget:** ~110k — floor 25k, `be-dotnet` skills 8k + observability skill 8k, plan §4 4k, `TcmsApp.cs`,
`Outbox/OutboxDispatcher.cs`, `OutboxDispatcherService.cs`, `Jobs/CompanyJobScope.cs` 10k, nuget.org reads for the
package pins 4k, 8 files written 16k, test output and smoke 10k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Http.UnitTests`, `dotnet test tests/Tcms.Tenancy.UnitTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Ops"`, the coverage floor over
the files O2 touched; then the telemetry smoke: O1's stack up, the same integration filter with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `SMOKE_SPANS="job.company" deploy/local/smoke.sh
span:outbox.dispatch tcms.outbox.delivered` (D7: `span:` resolves the trace, and the Loki check wants a log line
on it); O1's stack `down -v`. Do not run the unfiltered suite.

- Packages, pinned in `Directory.Packages.props` at the latest stable read from nuget.org:
  `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`,
  `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Instrumentation.Http`,
  `OpenTelemetry.Instrumentation.Runtime`, `Npgsql.OpenTelemetry` (its major matching the Npgsql that
  `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4 resolves); `OpenTelemetry.Exporter.InMemory` for tests only.
- `src/Tcms.Http/Telemetry/TcmsTelemetry.cs` (`For(string module)` → `ModuleTelemetry(ActivitySource, Meter)`,
  cached per name; names `Tcms.<Module>`), `TelemetryServiceCollectionExtensions.cs` (`AddTcmsTelemetry`), and
  `TelemetryAttributes.cs` (the constants `tcms.company.id`, `tcms.project.id`, `tcms.user.id`, `outcome`,
  `method`, `event_type`).
- The Npgsql data source is built through `NpgsqlDataSourceBuilder.ConfigureTracing` or `UseOpenTelemetry`,
  whichever the pinned version exposes, in `Tcms.Tenancy`'s registration (`TcmsDbContext`'s one
  `NpgsqlDataSource`, `be-dotnet.md` "Persistence").
- Instrument `OutboxDispatcher` (span `outbox.dispatch` per event with `event_type` and `tcms.company.id`;
  counters `tcms.outbox.delivered`, `tcms.outbox.failed` with `outcome`) and `CompanyJobScope` (span
  `job.company` per company run; counter `tcms.job.company.failed`).
- A `Tcms.ArchitectureTests` rule: no `new ActivitySource(` or `new Meter(` outside `TcmsTelemetry.cs`.
- **Not in O2:** any module's own signals (each B task names its own, §4). Production exporter configuration (033).
- **As built (2026-12-16):**
  - Packages (nuget.org, 2026-12-16): `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`
    and `OpenTelemetry.Exporter.InMemory` 1.22.0; `OpenTelemetry.Instrumentation.{AspNetCore,Http,Runtime}` 1.21.0 (the
    contrib train's newest stable against core 1.22.0); `Npgsql.OpenTelemetry` 10.0.4 (= the resolved Npgsql 10.0.4;
    11.0.0 exists and is not for net10.0). `Tcms.Http` references the SDK, exporter and three instrumentations;
    `Tcms.Tenancy` references `Npgsql.OpenTelemetry`; the InMemory exporter is in `Tcms.Http.UnitTests`,
    `Tcms.Tenancy.UnitTests` and `Tcms.IntegrationTests`.
  - `src/Tcms.Http/Telemetry/`: `TcmsTelemetry.cs` (`For(module)`, PascalCase names only, `Lazy` per name in a
    `ConcurrentDictionary`; `Prefix`, `Wildcard = "Tcms.*"`), `ModuleTelemetry.cs` (the record; its own file, one
    type per file), `TelemetryAttributes.cs`, `TelemetryServiceCollectionExtensions.cs`, and an extra
    `ActivityFailures.cs` (`activity.Failed(exception)`: status `Error` described by the exception's type name, plus
    the exception event) for every later module's error spans.
  - The signature is `AddTcmsTelemetry(this IServiceCollection, IConfiguration)`; `TcmsApp` passes
    `builder.Configuration` (`src/Tcms.Server/TcmsApp.cs`). Export is `UseOtlpExporter()` (all three signals, the
    SDK's own `OTEL_EXPORTER_OTLP_*` settings) added only when `OTEL_EXPORTER_OTLP_ENDPOINT` is non-blank. Logs:
    `WithLogging` with `IncludeFormattedMessage`; the console logger stays. The ASP.NET Core trace filter drops
    `/actuator/health` (its request metrics stay). The resource: `service.name=tcms-backend`, `service.version` =
    `Tcms.Http`'s informational version (`1.0.0+<commit>`), `deployment.environment` from `Tcms:Environment`
    (default `local`), plus the SDK's `service.instance.id`.
  - Npgsql: `AddTcmsTenancy()` builds the data source with `NpgsqlDataSourceBuilder.ConfigureTracing` (command and
    batch span names from `Persistence/NpgsqlSpanNames.cs`: the SQL's first keyword from a fixed list, else
    `postgresql`; Npgsql's default names every span after the database) and adds `AddNpgsql()` /
    `AddNpgsqlInstrumentation()` to the host's providers through `ConfigureOpenTelemetry{Tracer,Meter}Provider`.
  - Tenancy's instruments are in `src/Tcms.Tenancy/TenancyTelemetry.cs` (the pattern each B task copies: one
    internal static class per module holding `TcmsTelemetry.For("<Module>")`, its span-name constants and its
    counters). `OutboxDispatcher.DeliverAsync` opens `outbox.dispatch` per claimed row (`tcms.company.id` at once,
    `event_type` after the claim); `tcms.outbox.delivered{event_type}`; `tcms.outbox.failed{event_type,outcome}`.
    `OutboxLedger.FailedAsync` now returns the row's status after the transition, which picks `retry` or `dead`
    (D8). A new Information log, "Outbox entry {EntryId} ({EventType}) delivered to {Handlers} handler(s)", is the
    log line on every delivered trace; the failure warning now names the outcome. `CompanyJobScope.RunInCompanyAsync`
    opens `job.company` (`tcms.company.id`; failed unless shutdown) and `RunEachAsync` counts
    `tcms.job.company.failed` with no attributes.
  - Tests: `tests/Tcms.Http.UnitTests/Telemetry/` (19: names, caching, refusal, resource, span/metric/log export
    with trace and span ids, the export switch, the health filter); `tests/Tcms.Tenancy.UnitTests/`
    `CompanyJobScopeTelemetryTests.cs` (4) and `NpgsqlSpanNamesTests.cs` (13), over `TelemetryCapture.cs`;
    `tests/Tcms.IntegrationTests/Tenancy/OutboxTelemetryTests.cs` (4, D9) over `Harness/LockedCollection.cs`;
    `tests/Tcms.ArchitectureTests/TelemetryConstructionTests.cs` (8: the rule over `src/` and `tools/`, that it
    still sees the two constructions in `TcmsTelemetry.cs`, and its regex's spellings).
  - Gate evidence: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0; Http.UnitTests
    96, Tenancy.UnitTests 128, ArchitectureTests 16, Server.UnitTests 35, integration `Tenancy|Ops` 88, all green;
    branch coverage 81.4% (57/70) over the 11 source files O2 touched (merged from the two unit runs and the
    integration run). Smoke: `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317` integration run, then
    `SMOKE_SPANS="job.company" deploy/local/smoke.sh span:outbox.dispatch tcms.outbox.delivered` → PASS trace
    `583553e0…` (24 spans: `outbox.dispatch`, `job.company`, `SELECT`, `UPDATE`, `SAVEPOINT`, `RELEASE`), PASS
    Loki (5 lines on the trace), PASS `tcms_outbox_delivered_total` = 4, `smoke: OK`. By hand in Prometheus:
    `http_server_request_duration_seconds`, `http_client_*`, `db_client_*` (Npgsql), `dotnet_*` (runtime),
    `target_info{service_name="tcms-backend",deployment_environment="local"}`, and `tcms_outbox_failed_total` with
    `outcome` `retry`/`dead` and no id label. Stack `down -v` after.
  - Static instruments, not `IMeterFactory` (the be-dotnet rule's default): §4 decided `TcmsTelemetry.For`, so the
    rule yields to the plan here; the reason is on `TcmsTelemetry`.
  - Unverified: export from a container (the compose `backend-dotnet` service sets no endpoint); sampling is the
    SDK default (parent-based, always on) — production sampling is 033's. The otel-lgtm Collector copies
    `service_instance_id` onto every series, a new value per process: harmless locally, a cardinality question
    for 033's Collector.

### B1 — The four projects, their tables and the foundation rule

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `src/Tcms.Identity`, `src/Tcms.Project`, `src/Tcms.Auth`, `src/Tcms.Provisioning` exist with
`Add<Module>()` registrations called by `TcmsApp`, each registering its assembly as a model module. The 27 tables
of §3 are scaffolded into each project's `Persistence/` by `tools/scaffold.sh`. `ModuleRules.FoundationModules`
holds `Tcms.Http`, `Tcms.Tenancy`, `Tcms.Storage`, `Tcms.Identity`, `Tcms.Project`. The `architecture`
`ArchitectureRulesTest`/`ModuleStructureTest` intent is in `Tcms.ArchitectureTests`. Four unit test projects exist
(`Tcms.Identity.UnitTests`, `Tcms.Project.UnitTests`, `Tcms.Auth.UnitTests`, `Tcms.Provisioning.UnitTests`), each
with a registration test. `SchemaModelTests` (025 Q2) stays green over the new mappings.
**Depends on:** O2 (same solution).
**Budget:** ~120k — floor 25k, `be-dotnet` skills 8k, plan §3 §5 4k, `be-dotnet.md` "Entities" and
`tools/scaffold.sh` 6k, the Java entities of 27 tables read for names and behaviour boundaries (~2,000 lines) 22k,
the two architecture tests (1,174 lines) 12k, scaffold output read-back 10k, project and test files 14k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ArchitectureTests`, the four new unit test projects one per call, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Schema"`, O2's unit projects, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- `tools/scaffold.sh Identity app_user user_identity user_social_identity company_membership company_email_domain
  membership_invitation identity_provider role permission role_assignment instance_role_assignment team
  team_membership api_token api_token_lookup`; `tools/scaffold.sh Project project project_settings
  project_repository case_status classification_dimension classification_value review review_assignment
  review_comment review_participation`; `tools/scaffold.sh Auth sso_login_attempt social_login_attempt`.
- Where EF's singular differs from the Java entity name (`project_repository` → Java `ProjectRepo`), add the row to
  `TcmsPluralizer.JavaNames` (025 D29). Composite keys (`CompanyMembershipId`, `TeamMembershipId`) scaffold as
  EF composite keys; their Java id classes become `dropped` ledger rows with that note.
- `instance_role_assignment` is on the RLS exception list (ERD §0.1): it must not get `ICompanyOwned` (025 D28),
  and `ScaffoldedMappingTests` pins it.
- Ledger: every scaffolded entity row → `scaffolded` with its `dotnet_type`; the eight `architecture` rows → the
  .NET test they became, or `dropped` with the owning plan named (§3).
- **Not in B1:** any behaviour on the entities (B2–B9), any endpoint.
- **As built (2026-12-17):** the four projects, each with `Add<Module>()` registering its assembly
  (`AddTcmsProject`, `AddTcmsIdentity`, `AddTcmsAuth`, `AddTcmsProvisioning`, called in that order after `AddTcmsStorage`
  in `src/Tcms.Server/TcmsApp.cs`). `Tcms.Provisioning` maps no table and registers its assembly anyway. References
  follow the Java `allowedDependencies`: Project → Http, Tenancy; Identity → Http, Tenancy, **Project**; Auth → Http,
  Tenancy, Identity; Provisioning → Tenancy, Identity, Project, Storage. So `Tcms.Project` must never reference
  `Tcms.Identity`, which would be a cycle, and Project's ports (§3) are implemented in Identity. The 27 tables scaffolded:
  15 + 10 + 2 entity files and as many configurations. `TcmsPluralizer.JavaNames` gained `ProjectRepository` →
  `ProjectRepo` and `ProjectSettings` → `ProjectSettings` (Humanizer made it `ProjectSetting`). **The template's
  `ICompanyOwned` rule changed (D10):** `membership_invitation`, `api_token_lookup` and `sso_login_attempt` are not
  company-owned. Re-running `scaffold.sh` for Tenancy and Storage left their files byte-identical. `Project` is
  both a namespace and the entity's name (D11). `ModuleRules.FoundationModules` already held Project and Identity
  (025 put them there). B1 added `ModuleRules.Declarations` (each module's allowed references), `Leaves`
  (Auth, Provisioning), `UndeclaredReferences` and `Cycles`. New tests: `ModuleStructureTests` (8) and
  `ArchitectureRulesTests` (13, among them a rule that a file's namespace is under its project). Each module has
  `<Module>RegistrationTests` and, except Provisioning, `ScaffoldedMappingTests`: Identity 19 tests, Project 14,
  Auth 3, Provisioning 1. `Tcms.Server.UnitTests/TcmsModelTests` now pins all 32 tables and the 21 filtered ones.
  Ledger: 27 entity rows `scaffolded`, `CompanyMembershipId`/`TeamMembershipId` `dropped`; the `architecture` rows
  are 3 `ported` (ModuleRules, ModuleStructureTests, ArchitectureRulesTests) and 5 `dropped` (032 ×3, 031, 030).
  The `ArchitectureRulesTest` row's note lists where each Java rule went. Rules not ported because they are
  Java-only: the Spring bean-name collision, `Clock.millis`, and the Spring Data/JPA call-graph tallies. Gate, all
  green: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` clean; ArchitectureTests 37;
  Identity 19, Project 14, Auth 3, Provisioning 1; IntegrationTests `~Schema` 85 (plus `~CompanyFilterTests` 5,
  the 025 test D10 agrees with); Http 96; Tenancy 128; Server 35 (run because `TcmsModelTests` changed);
  `check.py` ok (architecture 8/0 pending).

### Q1 — Sign-in, sessions, API tokens and access, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Auth/` and `Identity/`, the intent of `AuthEndpointTest`,
`AccountSecurityEndpointTest`, `SignInLockoutTest`, `ApiTokenAuthenticationTest`, `EndpointAccessTest`,
`ErrorDispatchStatusTest`, `RateLimitTest` (auth), `CompanyReadBaselineTest`, `CompaniesForUserTest`,
`AppUserEmailCaseTest` and `PermissionEvaluatorTest` (identity) is ported, one .NET class per Java class, each
citing it. There is also a new `AnonymousRequestTests` (an anonymous unknown `/api/v1` path is `401`, 025 D33).
The `BothBackends` tests **pass against the Java backend** in compose. Against .NET every test is red on `501` or
on `NotImplementedException`, and nothing else. `SessionTokenProvider` signs in through `POST /auth/login` on
both targets (its .NET branch deleted).
**Depends on:** B1 (the entities the seeds and the DotnetOnly tests use; same solution).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §5 3k, the 11 Java classes (~2,400 lines) 30k,
the harness (`Harness/Seed.cs`, `SessionTokenProvider.cs`, `ApiClient.cs`, `BothBackendsTest.cs`) 8k, 14 files
written 28k, two runs' read-back 8k, churn ×1.2
**Gate: own tests** — from the repo root `cp -n .env.example .env && docker compose up -d --build`, wait for
`curl -fsS localhost:8080/actuator/health`; in `backend-dotnet/`: `dotnet build Tcms.slnx`, `TCMS_TEST_TARGET=java
dotnet test tests/Tcms.IntegrationTests --filter "(FullyQualifiedName~.Auth.|FullyQualifiedName~.Identity.)&TestCategory=BothBackends"`
(all pass), `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Auth.|FullyQualifiedName~.Identity."`
(red only on `501`/`NotImplementedException`, counted from the TRX), the 025 filter
`FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops` (still green); `docker compose down`
(`-v` only if this session created `.env`). Do not run the unfiltered suite.

- `SessionTokenProvider`'s .NET branch returning `string.Empty` is deleted. `UnknownPathTests` keeps its signed-in
  case, and `AnonymousRequestTests` adds the anonymous one as `BothBackends`.
- `PermissionEvaluatorTest`, `CompaniesForUserTest`, `CompanyReadBaselineTest` and `AppUserEmailCaseTest` drive
  services, not HTTP: they are `DotnetOnly`, written against the interfaces B2 will implement. Declare those
  interfaces in `src/Tcms.Identity` with a `Pending*` implementation throwing `NotImplementedException("B2")`, the
  way 025 B3 did for B5 (`Harness/OutboxBinding.cs` is the pattern where a binding is cleaner).
- Rate-limit and lockout tests assert the Java's `Retry-After` values: take them from the Java test's literals,
  never from a formula (D5).
- Ledger: each Java test class → `ported` to its .NET class.
- **Not in Q1:** making any test green (B2, B3).
- **As built (2026-12-17):** 12 classes. `Auth/`: `AuthEndpointTests` (16), `AccountSecurityEndpointTests` (11),
  `ApiTokenAuthenticationTests` (16), `EndpointAccessTests` (2), `ErrorDispatchStatusTests` (10),
  `AnonymousRequestTests` (2) — BothBackends; `SignInLockoutTests` (5), `RateLimitTests` (4) — DotnetOnly (D12).
  `Identity/`: `PermissionEvaluatorTests` (45), `CompanyReadBaselineTests` (6), `CompaniesForUserTests` (4),
  `AppUserEmailCaseTests` (3) — DotnetOnly. Each cites its Java file; dropped methods are named in the class remarks
  (only `AuthEndpointTest.closesTheCompanyContext`, whose subject is the Java `ThreadLocal`). `src/Tcms.Identity`
  gained `IPermissionEvaluator`, `IPermissionCatalogue`, `IAppUserRepository`, `ICompanyMembershipRepository`,
  `IRoleAssignmentRepository`, `IAdminDirectory` (+ `AdminReach`), the shapes `PermissionSet` (members throw "B2")
  and `PermissionQualifier` (`None, Own, PlanScope, All`), and `Pending/Pending*` stubs registered by
  `AddTcmsIdentity()` with `TryAdd*`. The evaluator memoizes per DI scope; an unset scope is expected to throw
  `CompanyContextMissingException`; a "null" project id is `Guid.Empty` (`ArgumentException`). Harness:
  `Seed.Identity.cs` (accounts, memberships, grants, teams, the baseline function, invitations, API tokens,
  deactivation, `pv` bumps), `IdentityProbe`, `IdentityFlow` (each call one DI scope), `SecretMint` (the Java token and
  invitation digests), `SessionTokenForger` with `IntegrationSuite.SessionSigningKey()` (the .NET host's random
  `Tcms:Auth:Jwt:Secret`, which `TcmsAppFactory` now sets, or compose's `TCMS_JWT_SECRET`), `TargetNow` (the host's fake
  clock on .NET), clients `Me`, `ApiTokens`, `Projects`, `Operations` (with the contract sweep), `RoleQualifierOverride`,
  `RolePersonaSeeder`, `LimitRefusal`. `SessionTokenProvider` signs in on both targets. Ledger: 41 rows `ported` (the
  11 classes and their nested groups; `Fixture` → `SeededAccount`, `RoleRow` → `Harness.RoleRow`). **Finding (Java):**
  the sign-in answer's `user.displayName` is `app_user.canonical_name`, not the ACTIVE membership's name, while `/me`
  answers the membership's; the Java test passed only because provisioning gives both the same string, and the seeds
  here do the same. Not a test change; for the cutover (033) to decide. Gate: Java stack up from a fresh `.env`
  (created and deleted by this task, `down -v`); `dotnet build Tcms.slnx` 0 warnings; `dotnet format
  --verify-no-changes` clean; `TCMS_TEST_TARGET=java … (Auth|Identity)&BothBackends` **57/57 passed**; `… .Auth.|.Identity.`
  on .NET **124 failed, 0 passed** — 63 on `501`, 58 on `NotImplementedException: B2`, 3 on `404` (D13), from
  `/tmp/q1-dotnet.trx`; the 025 filter 170 passed, 2 red on the sign-in `501` (D13); `Tcms.ArchitectureTests` 37,
  `Tcms.Identity.UnitTests` 19; `check.py` ok. Unverified: `SignInLockoutTests` and `RateLimitTests` never ran against
  Java (D12), and `ClientAddressSeam` has had no implementation to feed.

### Q2 — SSO, LDAP and GitHub sign-in, and provider administration, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Auth/` and `Identity/`, the intent of `SsoFlowIntegrationTest`,
`LdapLoginEndpointTest`, `SocialControllerTest`, `SocialLoginServiceTest`, `SsoLoginAttemptPurgeTest` (auth),
`IdentityProviderEndpointTest` and `SocialIdentityServiceTest` (identity) is ported, with three test doubles in
`Harness/`. `StubOidcIssuer` is an in-process HTTP issuer serving discovery, JWKS and token, the Java `StubIssuer`.
`LdapDirectoryFixture` is an OpenLDAP container with TLS, the Java `TlsTestDirectory`. `StubGithub` is an
in-process HTTP server. The `BothBackends` tests pass against Java and are red on `501`/`NotImplementedException`
on .NET.
**Depends on:** Q1 (the harness changes; same test project).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, plan §5 3k, the 7 Java classes plus `StubIssuer`,
`TlsTestDirectory`, `TestClock` (~1,700 lines) 22k, the OpenLDAP image docs and its TLS setup 8k, 12 files written
26k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands with the same two filters, plus `FullyQualifiedName~Sso|FullyQualifiedName~Ldap|FullyQualifiedName~Social|FullyQualifiedName~IdentityProvider`
on both targets. Do not run the unfiltered suite.

- The Java backend in compose must reach the doubles on the host: register providers with
  `host.docker.internal` URLs when the target is `java` (`Harness/Target.cs` decides). The in-process .NET host
  reaches `127.0.0.1`.
- The OpenLDAP image is pinned by tag (read from Docker Hub). Its certificate is generated per run and the client
  trusts it through the provider's registered CA, as the Java's `TrustAllTrustManager` did not. Record that as a
  `D<n>` if the assertion changes.
- `SocialLoginServiceTest`, `SocialIdentityServiceTest` and `SsoLoginAttemptPurgeTest` drive services: they are
  `DotnetOnly`, with `Pending*` implementations for B4.
- **Not in Q2:** making any test green (B4).
- **As built (2026-12-17):** 7 classes, 81 tests. `Auth/`: `LdapLoginEndpointTests` (5), `SocialControllerTests`
  (11) — BothBackends; `SsoFlowTests` (9), `SocialLoginServiceTests` (14, its own host with GitHub and Google
  configured against the stubs), `SsoLoginAttemptPurgeTests` (2) — DotnetOnly (D14). `Identity/`:
  `IdentityProviderEndpointTests` (24; the Java's nested groups are name prefixes, `Tenancy` renamed `CrossCompany_`
  so the 025 `~Tenancy` filter does not catch it; one added anonymous-`401` case) — BothBackends;
  `SocialIdentityServiceTests` (16) — DotnetOnly. Doubles: `Harness/StubOidcIssuer` (HTTPS discovery, JWKS, token;
  RS256, `kid` `stub`), `Harness/StubGithub` (HTTPS `/login/oauth/access_token`, `/user`, `/user/emails`), both on
  `InProcessHttpsServer`; `Harness/LdapDirectoryFixture` (`osixia/openldap:1.5.0`, TLS from the run root, ports 389
  and 636, people under `ou=people,dc=acme,dc=test`, bind as `cn=service`); `TestCertificateAuthority` (D14).
  Harness also: `Seed.Federation` (providers sealed by `ProviderSecretSealer`, identities, attempts),
  `FederationProbe`, `FederationFlow` (instance scope for the social services), `BrowserRedirect`, `SocialSettings`,
  `SocialClaimsBuilder`, `IdentityProviderBodies`, clients `Sso`, `Ldap`, `Social`, `SocialIdentities`,
  `IdentityProviders`; `BothBackendsTest.IssuedSessionAsync` forges a session as the target signs one;
  `ApiClient` stops following redirects (D15). `src/`: `Tcms.Identity` gained `ISocialIdentityService`,
  `SocialProviderKey`, `SocialClaims`, `SocialLoginResolution`, `SocialLinkOutcome`, `SocialUnlinkOutcome`;
  `Tcms.Auth` gained `ISocialLoginService` (+ `SocialLoginOutcome`, `SocialSignedIn`) and `ISsoLoginAttemptPurge`; each
  has a `Pending/Pending*` stub throwing `NotImplementedException("B4")`, registered with `TryAdd*`. Every
  `TcmsAppFactory` host sets `Tcms:Auth:ProviderSecretKey`, `Tcms:Auth:Ldap:TrustedCaFile` and the GitHub pair.
  Ledger: 25 rows (14 `ported`, 3 `dropped`: `LoopbackDiscovery`, `TrustAllSockets`, `TestClock`; the 7 nested groups
  → the same class; `Fixture` → `SeededAccount`). Gate: Java stack from a fresh `.env` with GitHub configured
  (created and deleted by this task, `down -v`); `dotnet build Tcms.slnx` 0 warnings; `dotnet format
  --verify-no-changes` clean; `TCMS_TEST_TARGET=java … (Auth|Identity)&BothBackends` **97/97 passed** (Q1's 57 + 40);
  `Sso|Ldap|Social|IdentityProvider` on .NET **81 failed** — 49 on `501`, 32 on `NotImplementedException: B4` — and 5
  passed (025's `LdapSchemaTests`, caught by `~Ldap`), from `/tmp/q2-dotnet.trx`; Q1's `.Auth.|.Identity.` on .NET
  205 failed, Q1's 124 unchanged; the 025 filter 170 passed, 2 red (D13); `Tcms.ArchitectureTests` 37,
  `Tcms.Identity.UnitTests` 19, `Tcms.Auth.UnitTests` 3; `check.py` ok. A throwaway probe (deleted) proved the
  doubles: discovery, JWKS, token and GitHub exchange over HTTPS through an `IHttpClientFactory` client trusting the
  run root, a client without it refused, LDAPS presenting the run's certificate, `ldapadd`/`ldapmodify` succeeding.
  Unverified: the SSO flow and the social service never ran against Java (D14), and no .NET code has bound to the
  directory yet.

### Q3 — Invitations, users, roles, grants, members and the audit log, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Identity/`, the intent of `RoleGrantEndpointTest`,
`UserInvitationEndpointTest`, `UserRemovalEndpointTest`, `InvitationServiceTest`, `InvitationMailTest`,
`GranteeEndpointTest`, `ProjectMemberEndpointTest` and `AuditLogReadTest` is ported. `Harness/MailFixture` runs a
`greenmail/standalone` container and reads the received mail. The `BothBackends` tests pass against Java and are red
on `501`/`NotImplementedException` on .NET.
**Depends on:** Q2 (same test project).
**Budget:** ~140k — floor 25k, `qa-dotnet` skills 16k, the 8 Java classes (~3,000 lines) 34k, the roles spec §A3
4k, 11 files written 26k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands with `FullyQualifiedName~.Identity.` on both targets. Do not run the
unfiltered suite.

- `InvitationMailTest` and `InvitationServiceTest` are `DotnetOnly`. The Java in compose sends mail to its own
  configured SMTP, which the suite cannot repoint at run time.
- Grants and their reach come from roles spec §A3: assert the literal permission names the Java test asserts.
- **Not in Q3:** making any test green (B5).
- **As built (2026-12-17):** 9 classes, 174 tests, all in `Identity/`. BothBackends: `RoleGrantEndpointTests` (65;
  the Java's two identical "company role cannot be narrowed" tests are one), `UserInvitationEndpointTests` (23, the
  no-relay half), `UserRemovalEndpointTests` (19), `ProjectMemberEndpointTests` (17; `Agreement_*` ×2
  `Awaits-030`), `AuditLogReadTests` (16), `GranteeEndpointTests` (5). DotnetOnly: `InvitationServiceTests` (19),
  `UserInvitationDeliveryTests` (6, the mailed half and the Java's Accepting group), `InvitationMailTests` (4, a
  relayed host and a dead-relay host) (D16). Java nested groups are name prefixes. Harness: `MailFixture`
  (`greenmail/standalone:2.1.18`, readiness on `/api/service/readiness`, mail read over its REST API and decoded
  with MimeKit 5.1.1 — new pin in `Directory.Packages.props`; an unknown mailbox answers 400 and reads as empty,
  checked against the image), `AccessProbe` (+ `AccountRow`, `MembershipRow`, `AuditRow`), `Seed.Access`,
  `InvitationFlow`, `GrantInputs`, `AuditAct`, `RoleDto`, `TcmsAppFactory.WithSettings`/`SessionFor`/
  `InvitationBaseUrl`, `ApiClient.FieldErrors`, `RoleIds.Agent`; clients `Users`, `Roles`, `RoleAssignments`,
  `Teams`, `Grantees`, `AuditEvents`, `Issues` and `ProjectClient.ListAsync`/`MembersAsync`; `InvitationAcceptDto.Password`
  is now optional (omitted when null, the Java's `{}`). `src/Tcms.Identity`: `IInvitationService`,
  `InvitationIssue`, `InvitationDescription`, `InvitationAcceptance`, `InvitationRefusal`, and
  `Pending/PendingInvitationService` (`NotImplementedException("B5")`, `TryAddScoped`). Ledger: 38 rows (37
  `ported`, `UserInvitationEndpointTest.Person` `dropped`). Gate: Java stack from a fresh `.env` with GitHub
  configured (created and deleted by this task, `down -v`); `dotnet build Tcms.slnx` 0 warnings; `dotnet format
  --verify-no-changes` clean; `TCMS_TEST_TARGET=java … .Identity.&BothBackends` **169/169 passed** (Q3's 145 + Q2's
  24); `.Identity.` on .NET 272 failed, Q3's 174 as 151 on `501` and 23 on `NotImplementedException: B5`, the rest
  Q1's/Q2's unchanged, from `/tmp/q3-dotnet.trx`; Q1's `.Auth.|.Identity.` 379 failed (124 + 81 + 174);
  `Sso|Ldap|Social|IdentityProvider` 81 failed, 5 passed; the 025 filter 170 passed, 2 red (D13);
  `Tcms.ArchitectureTests` 37, `Tcms.Identity.UnitTests` 19; `check.py` ok. Eight tests that never checked their
  request's status were vacuously green or red on a side effect on .NET; each now asserts the status first.
  Unverified: no .NET code has sent a mail yet, and the delivery and mail classes never ran against Java (D16).

### Q4 — Teams, the org chart, API tokens and assistants, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Identity/`, the intent of `TeamEndpointTest`,
`OrgChartEndpointTest`, `ApiTokenEndpointTest` and `MeAssistantsTest` is ported. The `BothBackends` tests pass
against Java and are red on `501` on .NET.
**Depends on:** Q3 (same test project).
**Budget:** ~115k — floor 25k, `qa-dotnet` skills 16k, the 4 Java classes (~2,000 lines) 24k, 6 files written
18k, runs 8k, churn ×1.2
**Gate: own tests** — the Q3 gate's commands. Do not run the unfiltered suite.

- `MeAssistantsTest` is a Spring MVC slice in Java (no database); port its intent as HTTP over seeded data.
- **Not in Q4:** making any test green (B6).
- **As built (2026-12-17):** 5 classes, 125 tests, all in `Identity/`. BothBackends: `TeamEndpointTests` (36),
  `ApiTokenEndpointTests` (30), `MeAssistantsTests` (15), `OrgChartEndpointTests` (38); DotnetOnly:
  `OrgChartRowSecurityTests` (6, the Java Tenancy group's two RLS arms × three tables, as `tcms_app`, which compose's Java
  gives the suite no connection for). Java nested groups are name prefixes; `OrgChartEndpointTest.Tenancy` →
  `CrossCompany_`. Added beyond the Java: an anonymous `401` in `TeamEndpointTests`, `MeAssistantsTests`,
  `OrgChartEndpointTests`, two in `ApiTokenEndpointTests`. The Java `MeAssistantsTest` was not a slice but a
  `TrackerEndpointTestBase` integration test; it is HTTP over seeded rows here, its reach read through
  `GET /projects/{id}` instead of `GET /issues` (D18). The Java `TeamEndpointTest`'s "another company's admin … 404"
  arm asserts `403` for Southwind's plain member; the literal is kept. The Agreement sweeps ask
  `GET /me/permissions?projectId=` for `project:read` with each person's session, where the Java asked
  `ProjectAccess.canView`. Shown-once: the secret is asserted absent from the list body, the audit row's changes and
  (assistants) the list, and its digest present in `api_token_lookup` read with no company. Harness: clients
  `OrgChart` (→ `OrgChartView`: chart, raw body, property names), `Assistants`; `TeamClient` gains create/update/
  delete/staff/unstaff (raw and typed, a raw `{}` body); `ApiTokenClient.ListAsync`; `IssueClient.CreateAsync`/
  `DeleteRawAsync` with `Dtos/IssueDraftDto`; `OrgChartAgreement`; `AccessProbe.TeamExistsAsync`/`TeamCountAsync`/
  `TeamMembershipsAsync` (→ `TeamMembershipRow`)/`TeamGrantCountAsync`; `AuditRow.ActorTokenId`;
  `IdentityProbe.LookupAsync` (→ `ApiTokenLookupRow`)/`ApiTokenAsync` (→ `ApiTokenRow`); `Seed.ChildTeamAsync`,
  `Seed.DeleteGrantAsync`; `TenancyProbe.CountRowsAsync`/`CountCompanyRowsAsSuperuserAsync`. Ledger: 25 rows `ported`
  (4 classes, 21 nested groups). **Stay red past B6:** six read `GET /projects` (B7) —
  `TeamEndpointTests.TeamGrantsReach_*` (2), `MeAssistantsTests.TheCap_Should_ReadTheScopedProject…`,
  `…ReachNothingInAnotherProject…`, `OwnRowsOnly_Should_AnswerNoContentTwiceAndStopTheSecret…`,
  `…AnswerNotFoundAndLeaveItLive…`; two are `Awaits-030` (`MeAssistantsTests.TheCap_Should_RefuseTheTokenAndAllowTheOwner…`,
  `…AttributeTheActToThePersonViaTheAssistant…`). Gate: Java stack from a fresh `.env` with GitHub configured
  (created and deleted by this task, `down -v`); `dotnet build Tcms.slnx` 0 warnings; `dotnet format
  --verify-no-changes` clean; `TCMS_TEST_TARGET=java … .Identity.&BothBackends` **288/288 passed** (Q4's 119 + 169),
  `(.Auth.|.Identity.)&BothBackends` 361/361; `.Identity.` on .NET 391 failed, 6 passed (`OrgChartRowSecurityTests`;
  RLS already exists) — Q4's 119 all on `501`, the rest Q1–Q3's unchanged (`/tmp/q4-dotnet.trx`); Q1's
  `.Auth.|.Identity.` 498 failed (379 + 119), 6 passed; `Sso|Ldap|Social|IdentityProvider` 81 failed, 5 passed; the
  025 filter 170 passed, 2 red (D13); `check.py` ok. Unverified: the two `Awaits-030` tests ran only against Java.

### Q5 — Projects, settings, classification, repositories and keys, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Project/`, the intent of `ProjectEndpointTest`,
`ProjectCreateEndpointTest`, `ClassificationValueWriteEndpointTest`, `ProjectConfigurationEndpointTest`,
`ProjectRepoTest` and `ProjectKeysTest` is ported, and `tenancy/ProjectKeySequenceSchemaTest` is re-filed (025 D36).
The `BothBackends` tests pass against Java and are red on `501`/`NotImplementedException` on .NET. Tests that need a
CRM client contact are `Awaits-032`.
**Depends on:** Q4 (same test project).
**Budget:** ~135k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 3k, the 7 Java classes (~2,600 lines) 30k, 9
files written 24k, runs 10k, churn ×1.2
**Gate: own tests** — the Q1 gate's commands with `FullyQualifiedName~.Project.` on both targets, and
`TestCategory!~Awaits` on the .NET run. Do not run the unfiltered suite.

- Ledger: `ProjectKeySequenceSchemaTest` (`tenancy`) → `ported`, replacing its `dropped` row and note.
- **Not in Q5:** making any test green (B7).
- **As built (2026-12-17):** 8 classes, 149 tests, all in `Project/`. BothBackends: `ProjectEndpointTests` (39),
  `ProjectCreateEndpointTests` (36), `ClassificationValueWriteEndpointTests` (30), `ProjectConfigurationEndpointTests`
  (25), `ProjectRepoTests` (10), `ProjectKeyCounterTests` (2); DotnetOnly: `ProjectKeysTests` (6, `[NonParallelizable]`,
  a deleted counter restored in TearDown), `ProjectKeyCounterSweepTests` (1). Java nested groups are name prefixes;
  `CompanyGate` → `CrossCompany_`, `NotFoundNotForbidden` → `Unreachable_`. `ProjectKeySequenceSchemaTest` is re-filed as
  D19 says. Every fixture is fresh per test (UUIDv7 companies), so the Java's restore/reset steps are gone. Not ported:
  `ProjectEndpointTest.Projection.companyScopeIsExcludedByTheQueryNotByAccident` (a Java repository predicate; its
  observable, `myRole: null`, is asserted). Changed in the port: `defaultIsDeterministic` compares one key created in two
  companies over HTTP instead of calling `Project.defaultColorFor`; `ClassificationValueWriteEndpointTests` reads its
  dimension ids from the seeded rows instead of `GET /classification`, so each test's first request is its subject; one
  anonymous-`401` added in `ProjectRepoTests`. **Awaits-032: none** — no ported test attaches a CRM client, and the Java
  view reaches `ClientDirectory` only for a project that has one. Harness: clients `Projects` (create/archive/colour/
  settings/statuses, raw JSON-text overloads; enum bodies serialized with `TcmsJson.Options`), `Classification`,
  `ProjectRepositories`; `ApiClient.ErrorFields`; `ServedJson`; `ProjectProbe` (`BothBackendsTest.ProjectRows`);
  `Seed.Project.cs`; `CaseStatusRow`; `ClassificationInputs`; `ProjectRepositoryInputs`; `ProjectKeysFlow`;
  `KeyCounterSweep`. Source: `src/Tcms.Project/IProjectKeys.cs`, `ProjectKeyAllocation.cs`, `Pending/PendingProjectKeys.cs`,
  registered in `AddTcmsProject`. Ledger: 28 rows `ported` (6 project classes, their 20 nested groups and the
  `ProjectEndpointTest.Response` record, and the tenancy row replacing its `dropped`). Gate: Java stack from a fresh
  `.env` with GitHub configured (created and deleted by this task, `down -v`); `dotnet build Tcms.slnx` 0 warnings;
  `dotnet format --verify-no-changes` clean; `TCMS_TEST_TARGET=java … .Project.&BothBackends` **142/142 passed**
  (`/tmp/q5-java.trx`); `.Project.&TestCategory!~Awaits` on .NET 147 failed — 141 on `501`, 6 on
  `NotImplementedException: B7` — and 2 passed (the sweep; the catalogue check), from `/tmp/q5-dotnet.trx`; Q1's
  `.Auth.|.Identity.` 498 failed, 6 passed (unchanged); `Sso|Ldap|Social|IdentityProvider` 81 failed, 5 passed
  (unchanged); the 025 filter 170 passed, 2 red (unchanged, after renaming a `…NoTenancyId…` test that had joined it);
  `Tcms.ArchitectureTests` 37, `Tcms.Project.UnitTests` 14; `check.py` ok. **Finding (test, mine, fixed before landing):**
  a first draft asserted the 403 body never names `project:create`; the Java asserts that of `detail` only, because
  005 C1a puts the key in `Problem.permission`. Unverified: the 7 DotnetOnly tests never ran against Java.

### Q6 — Reviews, proven against Java

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Project/`, the intent of `ReviewEndpointTest`,
`ReviewImpactEndpointTest` and `ReviewSubjectDirectoryTest` is ported. Every test whose subject is a test case or a
suite is `Awaits-027`, a plan `Awaits-028`, a document `Awaits-029` (§3's table). The rest pass against Java and are
red on `501` on .NET.
**Depends on:** Q5 (same test project).
**Budget:** ~135k — floor 25k, `qa-dotnet` skills 16k, plan §2 §3 3k, the 3 Java classes (~2,000 lines) 26k, the
review part of the contract 6k, 6 files written 22k, runs 10k, churn ×1.2
**Gate: own tests** — the Q5 gate's commands. Do not run the unfiltered suite.

- A review on Java needs a real subject. Seed the subject rows with `Seed` (project, suite, case exist; add a plan
  and a document seed where needed), on both targets.
- **Not in Q6:** making any test green (B8).
- **As built (2026-12-17):** 3 classes, 105 tests, all in `Project/`. BothBackends: `ReviewEndpointTests` (87, a
  partial class: `ReviewEndpointTests.cs` holds the fixture, `Ladders_` and six added `Anonymous_` 401 rows, then one
  file per Java group — `.PeerVerdicts.cs`, `.Comments.cs`, `.Assignment.cs`, `.Isolation.cs` (Isolation and Settings),
  `.Policy.cs` (OptIn, AuthorCannotApprove, PeerMinimum, EditAfterApproval)) and `ReviewImpactEndpointTests` (10:
  `Counts_`, `Sources_`, `Gate_` with one added anonymous 401, `DocOptIn_`); DotnetOnly: `ReviewSubjectDirectoryTests`
  (8 rows, computed from the enum). Awaits (D20): 69 `Awaits-028` in `ReviewEndpointTests` (every plan subject; one of
  them, `OptIn_…OnlyPlansAreReviewed`, also `Awaits-027`), 2 more `Awaits-027` (the suite ladder, the case bulk ladder), 1
  `Awaits-029` (`Sources_…DraftDocumentationPage`), and the 8 directory rows `Awaits-027` ×4 / `-028` ×2 / `-029` ×2 per
  subject type. Not Awaits: 25 — the six anonymous rows, `Isolation_` unknown type and never-submitted subject, the 8
  `Settings_` rows, and 9 impact tests over review rows seeded past the API. Source (Q5's `IProjectKeys` precedent):
  `src/Tcms.Project/IReviewSubjectDirectory.cs` (`SubjectType`, `DescribeAsync(projectId, subjectId, ct)` →
  `ReviewSubject?`), `ReviewSubject.cs` (`Key`, `Title`), `ReviewSubjectType.cs` (`Case`, `Suite`, `Plan`, `Doc`);
  nothing registered. Harness: clients `Reviews(token)` (list with a raw string subject type, participate, comment,
  resolve with a raw `{}` overload, assign, unassign), `Plans(token)` (create, get, rename, rescope with `If-Match`,
  status), `Suites(token)` (status), `Cases(token)` (bulk); `ProjectClient` settings GET/PUT (`ReviewSettingsDto`, enum
  as a string) and `ReviewImpact`; DTOs `PlanDraftDto`, `PlanRenameDto`, `PlanScopeDto`, `ReviewVerdictDto`,
  `ReviewSettingsDto`; `ReviewFlow` (plan create/move/attempt/rename/rescope, suite and case moves, `OnlyReviewAsync`,
  `NewestCommentId`, `NewestAssignmentId`); `ReviewProbe` (`BothBackendsTest.ReviewRows`: open reviews, participation/
  comment/resolved/assignment counts, outbox occurrences and payload, plan status and version); `Seed.Review.cs`
  (`KeyedSuiteAsync`, `KeyedCaseAsync`, `ReviewSettingsAsync`, `OpenReviewAsync`, `WithdrawReviewAsync`,
  `PeerVerdictAsync`, `DraftDocPageAsync`, `DeleteTeamRowAsync`); `ServedJson.NamesOfFirst`; `ReviewSubjectFlow`,
  `ReviewSubjectRows`. Plans are created through `POST /plans` (the Java's own fixture), so no plan seed was added; the
  document seed was (D20). Ledger: 17 rows `ported` (the three classes and their 14 nested groups;
  `ReviewEventPayloadTest` stays B8's). Gate: Java stack from a fresh `.env` with GitHub configured (created and removed
  by this task; the stack stopped, not taken down); `dotnet build Tcms.slnx` 0 warnings; `dotnet format
  --verify-no-changes` clean; `TCMS_TEST_TARGET=java … .Project.&BothBackends` **239/239 passed** (Q5's 142 + 97,
  `/tmp/q6-java.trx`); `.Project.&TestCategory!~Awaits` on .NET 174: 172 failed — 166 on `501`, 6 on
  `NotImplementedException: B7` — 2 passed (Q5's two), from `/tmp/q6-dotnet.trx`, so all 25 new ones are red on `501`;
  B7's filter (`…&FullyQualifiedName!~Review`) still 149 (147/2); the 025 filter 170 passed, 2 red; `.Auth.|.Identity.`
  498 failed, 6 passed; `Sso|Ldap|Social|IdentityProvider` 81 failed, 5 passed (all unchanged); the 8 directory rows run
  by name are red on "no directory" (none registered); `Tcms.ArchitectureTests` 37, `Tcms.Project.UnitTests` 14,
  `check.py --module project` ok. Unverified: the 8 DotnetOnly rows never ran against Java (they cannot); the
  `Awaits-*` tests have run only against Java.

### Q7 — The operator verbs and the company export

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** In `tests/Tcms.IntegrationTests/Provisioning/` (all `DotnetOnly`: the verbs run in-process), the
intent of `CompanyProvisioningServiceTest`, `ExportCompanyTest`, `ExportRedactionSweepTest`, `ExportTablesTest`,
`GrantInstanceAdminServiceTest`, `IssueInvitationServiceTest` and `CliContextStartsTest` is ported. The tests call
each verb through `Harness/OperatorVerbRunner` (args in, exit code and stdout/stderr out). Every test is red on the
verb being unknown (exit 2) or on `NotImplementedException`, and nothing else.
**Depends on:** Q6 (same test project).
**Budget:** ~110k — floor 25k, `qa-dotnet` skills 16k, the 7 Java classes (~1,300 lines) 16k, `Program.cs` and
`OperatorVerbs.cs` 3k, 9 files written 20k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Provisioning."` (red for the recorded reason only), the Q1–Q6 filters on .NET (unchanged
counts). Do not run the unfiltered suite.

- `ExportRedactionSweepTest` is computed over the schema (every column it redacts is named by a rule, and every
  secret-bearing column is redacted). Keep it computed from `information_schema`, never a hand list.
- **Not in Q7:** making any test green (B9).
- **As built (2026-12-17):** 7 DotnetOnly classes, 58 tests, in `Provisioning/` over a `[NonParallelizable]` base
  `OperatorVerbTest`: `ProvisionCompanyVerbTests` (20, with D19's
  `Should_SeedTheFirstProjectsIssueKeyCounterAtOne_When_AFirstProjectIsAsked`, named in the ledger note of
  `com.tcms.tenancy.ProjectKeySequenceSchemaTest`), `ExportCompanyVerbTests` (13), `GrantInstanceAdminVerbTests` (7),
  `IssueInvitationVerbTests` (7), `ExportTablesTests` (5), `ExportRedactionSweepTests` (4), `OperatorVerbHostTests` (2,
  from `CliContextStartsTest`). Four Java cases no verb reaches are left to B9's unit tests (D21). Harness:
  `OperatorVerbRunner` (invokes `typeof(Program).Assembly.EntryPoint` in process; owner connection, invitation base
  URL and three blob roots as `--Key=Value` args; console captured per async flow by `FlowConsole`; 2-minute deadline),
  `VerbRun`, `VerbOutput`, `OperatorVerbFlow`, `CompanyDraft`, `ProvisioningProbe`, `Seed.Provisioning.cs`, `ExportFlow`,
  `ExportArchive`, `ExportCoverage` (computed sweeps; `KeptOnPurpose`, D21), `Dtos/Export*Dto.cs` (7). The runner was
  proven against the one real verb with a throwaway test (`migrate`: exit 0, stdout captured), deleted after. Gate:
  `dotnet build Tcms.slnx` 0 warnings; `.Provisioning.` 58 failed / 0 passed, all 58 messages `provision-company
  exited 2 … Unknown verb` or the like (TRX-classified); unchanged: 025 filter 170/2, `.Auth.|.Identity.` 498 red / 6
  green, `Sso|Ldap|Social|IdentityProvider` 81/5, `.Project.&TestCategory!~Awaits` 174 (172 red, 2 green). Ledger: the
  seven Java classes and their 11 nested groups `ported`; `check.py --module provisioning` ok (36 pending: main code
  and the three Java unit tests, B9's). Built but unverified: every assertion past the first verb run has never
  executed — B9 is its first run, including the export's JSON shape and the archive searches.

### B2 — Identity core: users, memberships, roles and the permission evaluator

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's `PermissionEvaluatorTests`, `CompaniesForUserTests`, `CompanyReadBaselineTests` and
`AppUserEmailCaseTests` pass. `Tcms.Identity` ports `PermissionCatalogue`, `PermissionSet`, `PermissionQualifier`,
`PermissionEvaluator`, `EffectiveRoleNames`, the `RoleAssignmentRepository` queries, `IdentityProjectAccess`,
`IdentityPeopleDirectory`, `IdentityTeamDirectory`, `IdentityProjectMemberDirectory`, `PasswordPolicy`, and the
behaviour of `AppUser`, `CompanyMembership`, `Role`, `RoleAssignment`, `InstanceRoleAssignment`.
`Tcms.Identity.UnitTests` holds the ports of `PermissionSetTest`, `PermissionQualifierTest` and
`EffectiveRoleNamesTest`.
**Depends on:** Q7 (every `Q` test exists; same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k + `dotnet-persistence.md` 3k, plan §3 §5 4k, the Java
(~1,500 lines, `RoleAssignmentRepository` the densest) 22k, roles spec §A3 4k, Q1's four test files 6k, ~16 files
written 32k, runs 8k, churn ×1.2
**Gate: own tests** — `cd backend-dotnet && dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Identity.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~PermissionEvaluator|FullyQualifiedName~CompaniesForUser|FullyQualifiedName~CompanyReadBaseline|FullyQualifiedName~AppUserEmailCase"`,
O2's and B1's test projects, the coverage floor over `src/Tcms.Identity/**` minus scaffolded files, `uv run
scripts/dotnet-port/check.py`. Do not run the unfiltered suite.

- "Holds every permission" is derived from the catalogue, never a `'*'` sentinel (CLAUDE.md "Working
  agreement").
- The catalogue's permission names come from the roles spec and the `permission` reference data in V1. A test
  in `Tcms.Identity.UnitTests` compares the C# catalogue to `frontend/src/lib/permissions.ts`, the third copy.
  The harness already links it into the test output (025 Q2 As built).
- The `RoleAssignmentRepository` native queries (`queries.tsv`, module `identity`) port as LINQ where EF can say
  them, otherwise as `FromSql` with the SQL text kept, each with its `file:line` in a comment.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B2:** any endpoint, authentication (B3).
- **As built (2026-12-17):** `src/Tcms.Identity`: `PermissionKeys` + `PermissionCatalogue` (compiled in, D22;
  `IPermissionCatalogue` gained `Contains`), `PermissionSet` (adds `QualifierOf`, `Count`, `Qualifiers`, internal
  `Empty`; `HasAll` validates every key too), `PermissionQualifiers` (`Strongest`, `NarrowedBy`, `OfStored` over Q1's
  enum), `PermissionEvaluator` (internal, scoped; memo is a per-instance dictionary keyed scope/company/user/project;
  `RequireCompany` throws `CompanyContextMissingException` in an unset **and** the instance scope; no token cap, D23),
  `RoleAssignmentQueries` (`SqlQuery` with the Java SQL kept and its `file:line`, aliases quoted to property names;
  `HasProjectScopedAssignmentAsync` is LINQ), `HeldPermissionRow`, `ProjectRoleName`, `InheritedRoleName`,
  `EffectiveRoleNames`, `AppUserRepository` (`FromSql` keeps `CAST(… AS citext)`; `InviteAsync` saves at once),
  `CompanyMembershipRepository` (`tcms_companies_for_user`), `RoleAssignmentRepository` (`DeleteAsync` is
  `ExecuteDeleteAsync`), `AdminDirectory` (Q1's two-field `AdminReach`; projects by name then id), `IdentityProjectAccess`,
  `IdentityPeopleDirectory`, `IdentityTeamDirectory`, `IdentityProjectMemberDirectory` (inlines the Java
  `ProjectMembershipService.memberIdsOf` and `AdminDirectoryService.peopleById` until B5), `PasswordPolicy` (returns
  the reason or null). `Persistence/`: `UserStatus`, `MembershipStatus`, `RoleScope` constants; `AppUser`,
  `CompanyMembership`, `Role` (the eight ids), `RoleAssignment`, `InstanceRoleAssignment` `.Behaviour.cs` — every
  mutator bumps `LockVersion` (the Java `@Version`), `Activate`/`Deactivate` also bump `PermissionVersion`.
  `src/Tcms.Project`: `IProjectAccess`, `IPeopleDirectory`, `ITeamDirectory`, `IProjectMemberDirectory` (async, with
  `CancellationToken`; `UserRef`/`TeamRef` are the contract records). `AddTcmsIdentity()` registers all of them; the six
  B2 `Pending*` files are deleted, `Pending/` keeps B4's and B5's two. `Tcms.Identity.UnitTests` (118): the ports of
  `PermissionSetTest`, `PermissionQualifierTest`, `EffectiveRoleNamesTest`; `PermissionCatalogueTests` (C# = permissions.ts,
  linked into the output); `PasswordPolicyTests`, `EntityBehaviourTests`, `IdentityProjectAccessTests` (NSubstitute
  evaluator), `PermissionEvaluatorGuardTests`, registration rows. Ledger: 38 rows moved (identity core, the four
  `project` ports, the three test classes), `PermissionRepository` `dropped`. Gate: `dotnet build` 0 warnings;
  `dotnet format --verify-no-changes` clean; `Tcms.Identity.UnitTests` 118/118; the B2 integration filter 58/58 in the four
  classes (`PermissionEvaluatorTests` 45, `CompanyReadBaselineTests` 6, `CompaniesForUserTests` 4, `AppUserEmailCaseTests`
  3) — the filter's substring also selects `ProvisionCompanyVerbTests.Should_GrantTheCompanyReadBaselineUnattributed…`
  (B9, unknown verb) and `InvitationServiceTests.Accepting_Should_GrantTheCompanyReadBaseline…` (B5,
  `NotImplementedException`), red as expected; `Tcms.ArchitectureTests` 37, `Tcms.Http.UnitTests` 96,
  `Tcms.Tenancy.UnitTests` 128, Project/Server/Auth/Provisioning unit projects green; coverage over the 36
  non-scaffolded `src/Tcms.Identity` files, unit + filtered integration merged: **85.2% branches (104/122)**, 80.1%
  lines; `check.py` ok. **Built and verified once, not by a kept test:** `EffectiveProjectRoleNamesAsync`, the people,
  team and project-member directories ran against Postgres in a throwaway probe (team Test Lead beat a direct Viewer on
  its project, the inherited Test Engineer applied elsewhere, the invitee and the grantless member were not project
  members, names sorted without case) and the probe was deleted; their acceptance tests are B5/B7's.

### B3 — Password sign-in, sessions, API tokens, the company per request, limits

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q1's tests pass on .NET. `POST /auth/login` and `/auth/logout`, `GET /me`, `/me/permissions`,
`POST /me/password`, `/me/sign-out-others` are ported, and their stubs are gone. Every authenticated request runs
in its company (`ICompanyContext.EnterCompany` from the session or API-token principal). An anonymous non-public
request is `401`. `RequirePermission` exists for every later endpoint. §4's B3 signals are emitted.
`ConfigConventionTests` holds D4. `TokenContext` and `TokenContext.ApiTokenPrincipal` are re-filed `ported`
(025 D36).
**Depends on:** B2 (the evaluator; same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k + `dotnet-api.md` `dotnet-config.md` 4k, plan §4 §5 D4 D5
5k, the Java (~1,900 lines: `SessionTokens`, `JwtConfiguration`, `AuthenticationService`, `AuthController`,
`MeController`, `AccountSecurityService`, `CurrentUserService`, `CompanyContextFilter`, `PermissionVersionFilter`,
the API-token pair, the limiter family, `SignInGuard`, `AttemptBackoff`, `ClientAddress`, `AbuseLog`,
`ApiTokenSecrets`, `tenancy/TokenContext`) 26k, Q1's tests 8k, ~24 files written 40k, runs 8k, churn ×1.2 —
at the edge; if it runs over, the limiter family (`GcraBucket` … `TokenRateLimiter`) is the split, as B3b
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Auth.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, `dotnet test tests/Tcms.IntegrationTests
--filter "(FullyQualifiedName~.Auth.|FullyQualifiedName~.Identity.)&FullyQualifiedName!~Sso&FullyQualifiedName!~Ldap&FullyQualifiedName!~Social&FullyQualifiedName!~IdentityProvider"`
(Q1's classes green; Q2–Q4's still red on `501`), the 025 filters (green), B2's gate tests, the coverage floor over
`src/Tcms.Auth/**` and the files changed in `src/Tcms.Identity`, `src/Tcms.Server`, `check.py`. Do not run the
unfiltered suite.

- Two authentication handlers (`SessionBearerHandler`, `ApiTokenHandler`) behind one policy scheme. The company is
  entered **once**, in the handler's success path; a second `EnterCompany` throws by design (025 §5).
- `/me/sign-out-others` and the password change bump the user's session version, which `PermissionVersionFilter`'s
  port compares on every request.
- Unit tests port `AttemptBackoffTest`, `TokenRateLimiterTest`, `SignInGuardTest`, `ClientAddressTest`,
  `JwtPropertiesTest`, `PublicRouteLimitFilterTest`, and the GCRA arithmetic, all on `FakeTimeProvider`.
  `TestClock` → `dropped` (FakeTimeProvider).
- `ConfigConventionTests` in `Tcms.Server.UnitTests` ports `config/ConfigConventionTest`'s intent (D4).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B3:** SSO, LDAP, social (B4); invitations (B5).
- **As built (2026-12-17):** No B3b split; the limiter family landed here. **Pipeline** (`AuthServiceCollectionExtensions`:
  `AddTcmsAuth`, `UseTcmsAuth`; wired in `src/Tcms.Server/TcmsApp.cs` after `UseStatusCodePages`):
  `PublicRouteLimitMiddleware` → `TcmsAuthenticationMiddleware` (authenticates through the policy scheme `Tcms`, which
  forwards a `Bearer tcms_…` credential to `TcmsApiToken` and anything else to `TcmsSession`; anonymous off
  `PublicRoutes` → bodiless 401 before routing; a presented session that fails → bodiless 401 with
  `WWW-Authenticate: Bearer error="invalid_token"` on any route, D27) → `TokenRateLimitMiddleware`. Handlers:
  `SessionBearerHandler` (`SessionTokens.VerifyAsync`, then `SessionEpochs` — active and `pv` current — then
  `EnterCompany(co)` or `EnterInstance()`), `ApiTokenHandler` (`ApiTokenAuthenticator`: `api_token_lookup` in a child
  instance scope, `api_token` in a child company scope, `MarkUsed` under `Tcms:ApiToken:LastUsedResolution`; then
  `EnterCompany` + `TokenContext.Enter`); pre-authentication reads in child scopes (D24). Claims: `sub`, `co`, `pv`,
  `tkn` (`Tcms.Http.TcmsClaims`, `ClaimsPrincipal.UserId()`). **Endpoints:** `AuthEndpoints` (login, logout),
  `MeEndpoints` (`/me`, `/me/permissions`, `/me/password`, `/me/sign-out-others`) on the `/api/v1` group ahead of the
  stubs; services `PasswordSignIn` (the Java dummy hash on a miss), `CurrentUserService`, `AccountSecurityService`.
  **Identity:** `RequirePermission("<key>")` (`src/Tcms.Identity/PermissionEndpoints.cs`, filter
  `PermissionEndpointFilter`; 404 before 403 on a `{projectId}` route, D28), `PasswordHasher` (`{bcrypt}`, cost 12),
  `ApiTokenSecrets` (`Hash`, `Prefix`; `NewSecret` is B6's), `ApiTokenOptions`, `ApiToken.IsUsable`/`MarkUsed`; the
  evaluator's token ceiling (D23): `RoleAssignmentQueries.RoleHeldPermissionsAsync`, `CappedToTokenAsync`, the pin in
  `ResolveOnProjectAsync`, the token in `MemoKey`. **Tenancy:** `TokenContext`/`ITokenContext`/`ApiTokenPrincipal`
  (scoped, set once). **Options:** `Tcms:Auth:Jwt` (`Secret` required, ≥ 32, no `?`/`-` residue, not the §108 key;
  `Issuer` `tcms`; `Ttl` 8h; `RememberMeTtl` 30d), `Tcms:RateLimit` (+ `:Unauthenticated`), the Java defaults, all
  `ValidateOnStart`. **Packages:** `Microsoft.IdentityModel.JsonWebTokens` 8.25.0 and `Microsoft.Bcl.Cryptography`
  pinned 10.0.16 (8.25.0 brings 10.0.2 transitively, GHSA-jhxf-6qff-p2jg, NU1903 as error); `BCrypt.Net-Next` now
  also in `Tcms.Identity`. **Signals:** spans `auth.sign_in`, `auth.authenticate` (method session | api_token); counters
  `tcms.auth.sign_in` {method, outcome: success | refused | locked | throttled}, `tcms.auth.rate_limited` {bucket:
  account | address | global | token | api_token}; log category `Tcms.Auth.Abuse` without the account (D26).
  `BearerCredential` reads the scheme case-insensitively, as Spring's resolver did. **Unit tests:** Tcms.Auth.UnitTests
  138 (`AttemptBackoffTests`, `TokenRateLimiterTests` with the GCRA rows, `RateLimitOptionsValidatorTests`,
  `SignInGuardTests`, `ClientAddressTests` (D25), `JwtOptionsTests`, `PublicRouteLimitMiddlewareTests`,
  `TokenRateLimitMiddlewareTests`, `SessionTokensTests`, `AuthSurfaceTests`; `AuthServices` now adds
  `AddTcmsIdentity()`), Tcms.Identity.UnitTests 139 (+`PermissionEndpointFilterTests`, `PasswordHasherTests`,
  `ApiTokenSecretsTests`, `ApiTokenOptionsValidatorTests`), Tcms.Server.UnitTests 46 (+`ConfigConventionTests`, D4:
  `CommittedSettings` scans every `appsettings*.json` under `backend-dotnet/` — none is committed today — and the host
  refuses a missing or residue secret), Tcms.Tenancy.UnitTests 131 (+`TokenContextTests`). **Ledger:** 65 rows moved
  (the `com.tcms.auth` sign-in, session, limiter and test rows, `ApiTokenSecrets`, `ApiTokenProperties`, `TokenContext`
  and `TokenContext.ApiTokenPrincipal` → `ported`; `AttemptBackoff.Step`, `PublicRouteLimitFilter.RateRefusal`,
  `AuthController.LoginResponse`, `MeController.PermissionsResponse`, `JwtPropertiesTest.BindJwtProperties`,
  `TokenRateLimiterTest.MutableClock` → `dropped` with notes); `ConfigConventionTest.StorageRoot` stays pending.
  **Gate:** `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0; the B3 integration filter
  109 passed / 314 failed of 423: Q1's `AccountSecurityEndpointTests` 11/11, `AnonymousRequestTests` 2/2,
  `EndpointAccessTests` 2/2, `AuthEndpointTests` 12/16 and `SignInLockoutTests` 4/5 (the five D12 invitation tests,
  red on `501`), `ApiTokenAuthenticationTests` 4/16, `ErrorDispatchStatusTests` 0/10, `RateLimitTests` 0/4 (B7's, red
  on `501`: `/api-tokens` and `GET /projects/{projectId}`); `PermissionEvaluatorTests` 45/45 and B2's other three
  classes green; every other red is a Q3/Q4 class on `501`, two `UserRemovalEndpointTests` (…KeepTheGrantsButMakeThemInert…,
  …RefuseTheirExistingSession…) failing their assertion only because B5's `DELETE /users/{userId}` still answers `501`;
  the 025 filter (`Tenancy|Schema|Ops`) 172/172, `UnknownPathTests` included (D13). A run of every `.Auth.`/`.Identity.`
  class (Q2's included, 504 tests) met no `429` (D29). Coverage, unit + both filtered integration runs merged, over
  `src/Tcms.Auth/**` (mappings and `Pending/` excluded) and the B3 files in Identity, Server, Http and Tenancy: **84.1%
  branches (459/546)**, measured before `TokenRateLimitMiddlewareTests`/`TokenContextTests` were added. `check.py` ok.
  **Built but unverified:** the API-token path past authentication (the 12 red `ApiTokenAuthenticationTests` need B6's
  issuing endpoint; the seeded-token cap test is green); `docker compose --profile dotnet up` now needs
  `Tcms__Auth__Jwt__Secret` in `compose.yaml`, which B3 did not edit (D30).

### B4 — SSO, LDAP and GitHub sign-in, and identity providers

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q2's tests pass on .NET. The 11 operations of `SsoController`, `LdapController`,
`SocialController`, `SocialIdentityController` and `IdentityProviderController` are ported, and their stubs are
gone. Provider secrets are AES-GCM encrypted under `Tcms:Auth:ProviderSecretKey` (required, D4). The SSO
login-attempt purge runs as a hosted job. §4's B4 spans are emitted. `Tcms.Auth.UnitTests` ports
`OidcDiscoveryTest`, `OidcIdTokenVerifierTest`, `LdapDirectoryTest`, `GithubUserClientTest`, `BindThrottleTest`,
`SocialPropertiesTest`, and `Tcms.Identity.UnitTests` ports `FederatedIdentityServiceTest`.
**Depends on:** B3 (authentication; same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k + `dotnet-jobs.md` 2k, plan §5 3k, the Java (~2,100 lines:
`SsoLoginService`, `OidcClient`, `OidcDiscovery`, `OidcIdTokenVerifier`, `LdapDirectory`, `LdapLoginService`,
`SocialLoginService`, `GithubUserClient`, `ProviderResolution`, the four controllers, `SsoLoginAttemptPurge`;
`IdentityProviderService`, `FederatedIdentityService`, `SocialIdentityService`, `ProviderSecrets`) 28k, Q2's tests
6k, ~22 files written 40k, runs 8k, churn ×1.2 — if over, social sign-in (`SocialLoginService`, `GithubUserClient`,
both social controllers) is the split, as B4b
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Auth.UnitTests`, `dotnet test tests/Tcms.Identity.UnitTests`, `dotnet test tests/Tcms.IntegrationTests
--filter "FullyQualifiedName~Sso|FullyQualifiedName~Ldap|FullyQualifiedName~Social|FullyQualifiedName~IdentityProvider"`,
B3's gate filter (green), the coverage floor over the files B4 touched, `check.py`. Do not run the unfiltered suite.

- The purge runs instance-wide or per company exactly as the Java `SsoLoginAttemptPurge` does. If it is per
  company, it goes through `CompanyJobScope.ForEachCompanyAsync`, the only way a job gets a company.
- `ProviderResolution`'s native call `tcms_resolve_identity_provider(…)` is a database function: call it with
  `FromSql`, SQL kept.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B4:** invitations (B5).
- **As built (2026-12-17):** all of B4 in one task; social sign-in was not split off (no B4b). **15 operations on 12
  paths**, not 11 (the deliverable's count missed the five `/identity-providers` and three `/me/social-identities`
  methods): `POST /auth/providers`, `GET /auth/sso/{providerId}/authorize`, `GET /auth/sso/callback`
  (`src/Tcms.Auth/Sso/SsoEndpoints.cs`); `POST /auth/ldap/{providerId}/login` (`Ldap/LdapEndpoints.cs`);
  `GET /auth/social/providers`, `GET /auth/social/{provider}/authorize`, `GET /auth/social/callback`,
  `GET /me/social-identities`, `POST|DELETE /me/social-identities/{provider}` (`Social/SocialEndpoints.cs`);
  `GET|POST /identity-providers`, `PUT /identity-providers/{providerId}`, `GET|PUT /identity-providers/email-domains`
  (`src/Tcms.Identity/IdentityProviderEndpoints.cs`); all mapped in `src/Tcms.Server/TcmsApp.cs` before
  `MapContractStubs`. **Auth** (`src/Tcms.Auth/`): `Oidc/` — `OidcOptions` (`Tcms:Auth:Oidc`, the Java defaults; the SPA
  origin from `Tcms:Invitation:BaseUrl`), `OidcDiscovery` (per-issuer cache on `TimeProvider`, no stale serve),
  `OidcClient` (`client_secret_basic`, never retried), `OidcIdTokenVerifier` (`JsonWebTokenHandler`, asymmetric algorithms
  only, lifetime on `TimeProvider` with 60 s skew, keys cached per issuer+client+JWKS URI, one refetch on an unknown
  `kid`), `FlowSecrets`/`FlowUrls` (state stored as SHA-256 hex, S256 PKCE, the session in the fragment); one named
  `IHttpClientFactory` client (`OidcHttp.ClientName`, `SocketsHttpHandler` with the connect timeout, redirects off,
  `HttpClient.Timeout` = the read timeout) for every outbound call; `Sso/` — `ProviderResolution`
  (`SqlQuery` over `tcms_resolve_identity_provider`, SQL kept; discovery over `tcms_resolve_providers_for_domain`),
  `SsoLoginService` (singleton over `ChildScopes`: attempts in a child instance scope, the provider and identity in a
  child scope entered in the attempt's company, D24; the claim is a conditional `ExecuteUpdateAsync`); `Ldap/` —
  `LdapDirectory` over Novell (D31), `LdapValues` (RFC 4515 escaping, `objectGUID` rendering), `BindThrottle`,
  `LdapLoginService` (answers the contract `AuthResult`, described inside the provider's company scope);
  `Social/` — `SocialOptions` (+ `Github:AuthorizeUrl`, D34), `GithubUserClient`, `SocialLoginService` (scoped,
  replaces `PendingSocialLoginService`; `SocialSignedIn` gained `ExpiresAt`, `ISocialLoginService` gained
  `ConfiguredProviders` and `LandingUrl`); `SsoLoginAttemptPurge` (instance-wide — the Java's is, D10's tables are not
  company-owned — so no `CompanyJobScope`) and `SsoLoginAttemptPurgeService` (4 min, then hourly, on `TimeProvider`);
  `ChildScopes`; `AuthTelemetry.CountSignIn` (B3's `Count` now calls it). **Identity:** `ProviderSecrets` +
  `ProviderSecretOptions(Validator)` (`Tcms:Auth:ProviderSecretKey`, base64 32 bytes, no default, `ValidateOnStart`),
  `IdentityProviderService` (+ `Body`, `Outcome`, `Validation`, `Views`; the Java's not-found-before-forbidden order;
  audit `identity_provider.registered|updated`, `company_email_domain.replaced`, no secret in any document),
  `FederatedIdentityService` over the internal `IFederatedAccounts` port (`FederatedAccounts`: JIT provisioning in one
  transaction with `tcms_grant_company_read_baseline`), `SocialIdentityService` (replaces `PendingSocialIdentityService`;
  unique races mapped by constraint name), the behaviour partials (`IdentityProvider`, `UserIdentity`,
  `UserSocialIdentity`, `CompanyEmailDomain`, `SsoLoginAttempt`, `SocialLoginAttempt`) and `Persistence/ProviderKind`.
  **Tenancy:** `AuditEvent.Record` (`Persistence/AuditEvent.Behaviour.cs`). **Http:** `UuidV7IdGenerator` is monotonic
  within a millisecond (D35). **Harness:** `ApiClient.ForDotnet` sets `FollowRedirects = false` (D33). Packages:
  `Microsoft.IdentityModel.Protocols.OpenIdConnect` 8.25.0, `Novell.Directory.Ldap.NETStandard` 4.1.0. **Signals:**
  spans `auth.sso.callback`, `auth.ldap.bind`, `auth.social.callback` (`method`, `outcome`, `tcms.company.id`,
  `tcms.user.id`); `tcms.auth.sign_in` counted with `method` = `sso|ldap|social`; `[LoggerMessage]` decision logs
  (no address, DN or secret), and the purge's run/failure logs. **Unit tests:** Tcms.Auth.UnitTests 274
  (+`Federation/`: `OidcDiscoveryTests`, `OidcIdTokenVerifierTests`, `OidcClientTests`, `GithubUserClientTests`,
  `BindThrottleTests`, `LdapValuesTests` + `LdapDirectoryTests` (D32), `SocialOptionsTests`, `FlowUrlsTests`,
  `FederationOptionsValidatorTests`, `FederationValuesTests`, `SsoLoginAttemptPurgeServiceTests`, over a handler-level
  `StubHttp`), Tcms.Identity.UnitTests 198 (+`Federation/`: `FederatedIdentityServiceTests`, `ProviderSecretsTests`,
  `ProviderSecretOptionsValidatorTests`, `IdentityProviderValidationTests`, `IdentityProviderEntityTests`;
  `DynamicProxyGenAssembly2` may see Identity's internals), Tcms.Http.UnitTests 98 (+2, D35). **Gate:** build 0
  warnings; format exit 0; the B4 filter **86/86**; B3's filter 109 passed / 314 failed of 423 — the same counts as B3's
  As built: every red a `501`, a downstream of one (the two `UserRemovalEndpointTests`), or `NotImplementedException: B5`
  (23), no other exception, no `429`; coverage, unit + both filtered integration runs merged, over the 71 B4-touched
  source files: **81.6% branches (637/780)**, 93.9% lines; `check.py` ok (84 ledger rows moved; auth pending 2 —
  `InvitationController`, B5's). Each new guard was seen failing under a mutation (nonce check, filter escaping,
  verified-address link, monotonic ids). **Built but unverified:** LDAP StartTLS and an `objectGUID` subject (the fixture
  is OpenLDAP over LDAPS, `entryUUID`); GitLab and Google sign-in against a real issuer (Google is proven against the stub
  issuer only); `docker compose --profile dotnet up` now also needs `Tcms__Auth__ProviderSecretKey` (D30).

### B5 — Invitations, users, roles, grants, project members and the audit log

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q3's tests pass on .NET. `GET|POST /users`, `DELETE /users/{userId}`, `GET /roles`,
`GET|POST /role-assignments`, `DELETE /role-assignments/{assignmentId}`, `GET /permissions/{permission}/grantees`,
`GET /projects/{projectId}/members`, `GET /audit-events`, `GET /projects/{projectId}/audit-events`,
`GET /auth/invitations/{token}` and `POST /auth/invitations/{token}/accept` are ported, and their stubs are gone.
Invitation mail goes through MailKit. §4's B5 signals are emitted.
**Depends on:** B4 (same solution).
**Budget:** ~140k — floor 25k, `be-dotnet` skills 8k, plan §5 3k, the Java (~1,600 lines: `InvitationService`,
`MembershipInviteService`, `InvitationTokens`, `SmtpInvitationMailer`, `MailConfiguration`, `AdminDirectoryService`,
`AdminController`, `MembershipRemovalService`, `RoleGrantService`, `GranteeLookupService`, `GranteeController`,
`ProjectMembershipService`, `ProjectMemberController`, `AuditLogService`, `AuditLogController`,
`auth/InvitationController`) 22k, Q3's tests 8k, ~20 files written 36k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Identity.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~RoleGrant|FullyQualifiedName~UserInvitation|FullyQualifiedName~UserRemoval|FullyQualifiedName~InvitationService|FullyQualifiedName~InvitationMail|FullyQualifiedName~Grantee|FullyQualifiedName~ProjectMember|FullyQualifiedName~AuditLogRead"`,
B3's and B4's gate filters, the coverage floor over the files B5 touched, `check.py`. Do not run the unfiltered suite.

- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B5:** teams and API tokens (B6).
- **As built (2026-12-17):** All twelve operations are mapped in `TcmsApp.cs` before `MapContractStubs`, which skips
  them:
  - `Tcms.Identity.AdminEndpoints`: `/users` ×3, `/roles`, `/role-assignments` ×3.
  - `GranteeEndpoints`, `ProjectMemberEndpoints` and `AuditLogEndpoints`.
  - `Tcms.Auth.InvitationEndpoints`: the two `/auth/invitations` operations.

  **Services:**
  - `InvitationService` (`IInvitationService`) replaces the deleted `Pending/PendingInvitationService`:
    - Tokens: `InvitationTokens` makes 32 CSPRNG bytes, base64url, stored as a SHA-256 hex digest.
    - Redemption runs in child scopes through `ChildScopes`. It lives in `Tcms.Tenancy` now, moved from `Tcms.Auth` so
      Identity can reuse it.
    - It adds `MembershipInvitation.Issue/IsRedeemable/Consume`.
  - `MembershipInviteService`, `MembershipRemovalService`, `RoleGrantService` (outcomes: `RoleGrant`, `RoleRevocation`),
    `GranteeLookupService` and `AuditLogService` (`AuditLogQuery`, `AuditTrail`, `AuditEventPage`).
  - `ProjectMembershipService` replaces `IdentityProjectMemberDirectory`. It is also the `IProjectMemberDirectory`, so
    there is one path to the answer.
  - `AdminDirectory` is widened:
    - `AdminReach` now has the Java's seven fields, plus `MayStaff`/`MaySee`.
    - New methods: `ListUsersAsync`, `ListRolesAsync`, `ListRoleAssignmentsAsync`, `ViewOfAsync`, `PeopleByIdAsync`,
      rendered through `RoleAssignmentRendering`.
  - `RoleAssignmentQueries` gains `RolePermissionsAsync` (RoleRepository.java:40) and `GranteesAsync`
    (RoleAssignmentRepository.java:181). Both keep the raw SQL.
  - `Tcms.Http.ContractEnum.Parse<T>` maps a wire name to a generated enum. `ContractPermissions` uses it.

  **Mail:**
  - `Tcms.Tenancy.Persistence.AfterCommit` is a scoped EF transaction interceptor: work queued inside a transaction
    runs on `CommitAsync` and is dropped on rollback; with no transaction, it runs at once.
  - `SmtpInvitationMailer` (MailKit 5.1.1, plain SMTP, D37) or `UnconfiguredInvitationMailer` is chosen on
    `MailOptions.IsConfigured`.
  - Options: `InvitationOptions` and `MailOptions` with validators and `ValidateOnStart`. Validity is a `TimeSpan`
    (D38). `emailed` means the mail left (D36).

  **Signals:**
  - Span `identity.invitation.send` (`tcms.company.id`, `tcms.user.id`, `outcome`; Error status on a failed send).
  - Counter `tcms.identity.invitation.sent{outcome=sent|failed|unconfigured}`.
  - `[LoggerMessage]` decision logs, with no address and no link.

  **Unit tests** (Tcms.Identity.UnitTests 257, up 59):
  - `InvitationTokensTests`, `InvitationOptionsTests`, `MailOptionsTests`, `InvitationMailTextTests`.
  - `MembershipInviteValidationTests`, `AdminReachTests`, `RoleGrantScopeTests`, `AuditLogQueryTests`,
    `MembershipInvitationBehaviourTests`.
  - Tcms.Http.UnitTests 102 (`ContractEnumTests`).

  **Gate:**
  - Build: 0 warnings. Format: exit 0.
  - Unit tests: Identity, Http, Auth, Tenancy and Server all green; ArchitectureTests 37/37.
  - The B5 filter (`&TestCategory!~Awaits`): **162 passed / 11 failed of 173**.
    - D17's ten fail on `GET /projects` or `GET /teams` `501`.
    - The eleventh is Q4's `OrgChartEndpointTests.TheGaps_Should_CountNoInvitedGrantee…`, caught by `~Grantee` in its
      method name. It fails on `GET /org-chart` `501` and is B6's.
  - B3's filter: 270 passed / 153 failed of 423. Every red is a `501` (checked in the TRX: zero non-501 reds):
    - Q1's B7 classes.
    - Q4's B6 classes.
    - D17's.
    - `ProjectMemberEndpointTests`' two Awaits-030 tests, which that filter does not exclude.

    `AuthEndpointTests`' and `SignInLockoutTests`' invitation cases are green.
  - B4's filter: **86/86**.
  - Coverage: unit runs plus the B5 integration filter (with `AuthEndpointTests` and `SignInLockout`), merged over the
    B5 files: **82.0% branches (355/433)**.
  - `check.py`: ok. 63 ledger rows moved; `IdentityProjectMemberDirectory` is `dropped` (folded).

  **Built but unverified:**
  - A mail failure *during* `POST /users`: only the service-level dead-relay test runs one.
  - Production SMTP (D37).
  - The SYNC-commit guard in `AfterCommit`, which throws if queued work meets a synchronous `Commit`.

### B6 — Teams, the org chart, API tokens and assistants

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q4's tests pass on .NET. `/teams` (6 operations), `GET /org-chart`, `/api-tokens` (3), and
`/me/assistants` (3) are ported, and their stubs are gone.
**Depends on:** B5 (same solution).
**Budget:** ~115k — floor 25k, `be-dotnet` skills 8k, the Java (~1,000 lines: `TeamWriteService`, `TeamEdit`,
`TeamController`, `OrgChartService`, `OrgChartController`, `ApiTokenService`, `ApiTokenController`,
`AssistantService`, `MeAssistantsController`) 14k, Q4's tests 6k, ~14 files written 26k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Identity.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Auth.|FullyQualifiedName~.Identity."`
(every Q1–Q4 class green), the coverage floor over the files B6 touched, `check.py --module identity,auth --strict`.
Do not run the unfiltered suite.

- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B6:** projects (B7).
- **As built (2026-12-17):** All 13 operations are mapped in `TcmsApp.cs` before `MapContractStubs`:
  `Tcms.Identity.TeamEndpoints` (`/teams` ×6), `OrgChartEndpoints` (`GET /org-chart`), `ApiTokenEndpoints` (`/api-tokens`
  ×3) and `AssistantEndpoints` (`/me/assistants` ×3, in Identity beside its service rather than in `Tcms.Auth.MeEndpoints`).
  - **Services** (scoped, `AddTcmsIdentity`): `TeamWriteService` (outcome `TeamWrite`; validation `TeamEdit` with its
    nested `Outcome`), `OrgChartService`, `ApiTokenService` (outcome `ApiTokenOutcome`; `ValidateAsync` static and
    unit-tested; `MintOwnedAsync`/`RevokeOwnedAsync` for assistants), `AssistantService` (outcome `AssistantOutcome`,
    90-day server-set expiry). `AdminDirectory` gains `ListTeamsAsync` (by caller or by a known `AdminReach`),
    `TeamViewOfAsync` (one assembler for the list and the writes) and `StatusNameOf` (the users-list status rule, shared
    with the chart's `OrgChartPersonStatus`).
  - **Queries:** `RoleAssignmentQueries.CompanyRoleNamesAsync`, `HeldOnProjectsAsync`, `HeldCompanyWideAsync` (SQL kept),
    rows `CompanyRoleName`, `HeldOnProject`, `HeldCompanyWide` (D23 closed).
  - **Tokens:** `ApiTokenSecrets.NewSecret()` → `ApiTokenSecret` (`tcms_` + base64url of 32 CSPRNG bytes, digest,
    12-character prefix; `ToString` hides the secret); `ApiToken.Issue(...)` → `MintedApiToken` (the token and its
    `ApiTokenLookup.Of` row together), `ApiToken.Revoke` (keeps the first timestamp), `ApiToken.PrefixLength`.
    `Team.Create`/`ApplyEdit` (bumps `LockVersion`), `TeamMembership.Join`/`SetLead`. `UtcInstant` puts a `timestamptz`
    on the wire.
  - **Bodies:** `TeamMemberBody(bool? Lead)` and `ApiTokenRequest` (nullable `RoleId`) instead of the contract's
    `TeamMemberInput`/`ApiTokenInput`, whose non-nullable members bind a missing field as `false`/the empty id (`{}` must
    not demote a lead). `Tcms.Http.ProblemResults.Conflict(title, detail, errors)` for the team delete's
    `grants`/`children`.
  - **Signals (D40):** counters `tcms.identity.api_token.issued`/`.revoked` {`surface`}; decision logs per issue/revoke.
  - **Unit tests** (Tcms.Identity.UnitTests 313, up 56): `TeamEditTests`, `ApiTokenValidationTests`, `ApiTokenIssueTests`,
    `TeamBehaviourTests`, `B6EndpointRenderingTests`.
  - **Ledger:** 64 identity rows moved; `identity,auth --strict` 0 pending (B4's `IdentityProviderService.Outcome` ×8 →
    `IdentityProviderOutcome`, `AssignmentVia` → the contract enum, `IdentityConfiguration` dropped to `PasswordHasher`,
    the team/token repositories dropped to their DbSets).
  - **Gate:** build 0 warnings; format exit 0; Tcms.Identity.UnitTests 313/313, Tcms.Auth.UnitTests 274/274 (also
    Server 46, Http 102, Architecture 37); the integration filter `(.Auth.|.Identity.)&TestCategory!~Awaits`
    **476 passed / 24 failed of 500, every red a `501`** (checked in the TRX): Q1's `ApiTokenAuthenticationTests` 7,
    `RateLimitTests` 3, `ErrorDispatchStatusTests` 1; D17's 8 (`RoleGrantEndpointTests` 7, `UserInvitationDeliveryTests`
    1); D18's five (D39). Q4's four classes 120/125. Coverage, unit + the integration filter merged, over the 29 files
    B6 touched: **84.8% branches (307/362)**. `check.py --module identity,auth --strict`: ok.
  - **Built but unverified:** the team-name and live-token-name unique races (`uq_team_name`, the partial token index)
    answer `500`, as the Java did; no test drives them.

### B7 — Projects, settings, classification, repositories, colour and keys

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q5's tests pass on .NET, except `Awaits-032`. `/projects` (list, create, detail), archive,
colour, `/classification` (4), `/settings` (3), `/statuses`, and `/repositories` (4) are ported, and their stubs are
gone. `IClientDirectory` is registered as `PendingClientDirectory` (`NotImplementedException("032")`). The B7 span is
emitted.
**Depends on:** B6 (same solution).
**Budget:** ~150k — floor 25k, `be-dotnet` skills 8k, plan §3 3k, the Java (~1,900 lines: `ProjectService`,
`ProjectCreateService`, `ProjectKeys`, `ProjectArchiveService`, `ProjectColorService`, `ProjectConfigurationService`,
`ProjectSettingsService`, `ClassificationValueWriteService`, `ClassificationValueEdit`, `ProjectRepoService`,
`ProjectEdit`, the three controllers) 26k, Q5's tests 8k, ~22 files written 40k, runs 8k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Project.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter
"FullyQualifiedName~.Project.&FullyQualifiedName!~Review&TestCategory!~Awaits"`, B6's gate filter, the coverage
floor over the files B7 touched, `check.py`. Do not run the unfiltered suite.

- Project keys come from `IDisplayKeys` and the key sequence (`ProjectKeySequenceSchemaTests`).
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B7:** reviews (B8).
- **As built (2026-12-17):** All 17 operations are mapped in `TcmsApp.cs` ahead of `MapContractStubs` through
  `MapProjectEndpoints` (`/projects` list/create/detail, `archive`, `color`, `/classification` + 3 value writes,
  `/statuses`), `MapProjectSettingsEndpoints` (GET/PUT `/settings`, GET `/settings/review-impact`, D42) and
  `MapProjectRepoEndpoints` (`/repositories` ×4), all in `src/Tcms.Project/`.
  - **Gates (D41):** `ProjectGate` (scoped) — `VisibleAsync`, `AllVisibleAsync`, `ReadGrantedAsync`, `WriteGrantedAsync`,
    `ReachableForWriteAsync`, `HoldsAsync(RequiredPermission)`, `HoldsInCompanyAsync`; outcome `GateResult`
    (`Allowed`/`Denied`/`Unreachable`). Project never references Identity.
  - **Services** (scoped, `AddTcmsProject`): `ProjectService` (list/detail and the one assembler, `ViewOfCreatedAsync`/
    `ViewOfChangedAsync`; live-case counts by raw SQL over `test_case`/`suite`, row `ProjectCaseCount`; `myRole` from
    `IProjectAccess.EffectiveProjectRoleNamesAsync`), `ProjectWriteService` (create in one transaction: insert,
    `tcms_seed_project_defaults`, settings row, audit; `uq_project_key` race → the key field error; archive; colour;
    outcome `ProjectWrite`), `ProjectConfigurationService`, `ClassificationValueWriteService` (outcome
    `ClassificationWrite`; shared queries `ClassificationDimensions`), `ProjectSettingsService` (outcomes `SettingsWrite`,
    `ImpactRead`; `EffectiveAsync` for B8), `ProjectRepoService` (outcomes `RepoWrite`, `ListRead`).
  - **Validation:** `ProjectEdit`, `ClassificationValueEdit`, `SettingsEdit`, `ProjectRepoService.Validate`, all pure, over
    `FieldErrors` (insertion-ordered). Bodies are internal records with nullable members (`ProjectBody`,
    `ProjectArchiveBody`, `ProjectColorBody`, `ClassificationValueBody`, `ProjectSettingsBody`, `ProjectRepoBody`), as B6
    did, so `{}` and an unknown colour or mode are field errors, not framework 400s. Regexes anchor on `\z`, not `$`.
  - **Entities:** `Project.Behaviour.cs` (`Create`, `Colors`, `DefaultColorFor` = Java `String.hashCode` floorMod 8,
    `Archive`/`Unarchive`/`Recolor` bump `LockVersion`, `AttachClient`), `ProjectSettings.Behaviour.cs` (`Defaults`,
    `Initial`, `Apply`, `ToSettings`), `ProjectRepo.Behaviour.cs` (`Add`, `Apply`; values `ProjectRepoValues`),
    `ClassificationValue.Behaviour.cs` (`Create` with the id-derived ltree label, `Rename`, `Retire`).
  - **Keys:** `ProjectKeys : IProjectKeys` (one `UPDATE project_key_sequence … RETURNING`, row `ProjectKeyRow`) replaces
    `PendingProjectKeys` (deleted); `ProjectKeyAllocation.SeqAt`/`KeyAt` implemented.
  - **Ports:** `IClientDirectory` (D44) → `PendingClientDirectory` (`NotImplementedException("032")`), asked only for a
    project that names a client; `IReviewImpactSource` (D42), none registered.
  - **Signals:** span `project.create` (`ProjectTelemetry`, tags company/project/user id, `outcome` created | invalid |
    forbidden); `[LoggerMessage]` decision logs on create and archive. No metric (§4 names none).
  - **Unit tests** (Tcms.Project.UnitTests 80, up 66): `ProjectEditTests`, `ClassificationValueEditTests`,
    `SettingsEditTests`, `ProjectRepoValidationTests`, `ProjectBehaviourTests`, `ProjectRenderingTests`,
    `ProjectPortRegistrationTests`; `ProjectServices` now registers NSubstitute stand-ins for `IProjectAccess` and
    `IPeopleDirectory` (the host's are Identity's); `TestIds`.
  - **Ledger:** 86 `project` rows moved (ported/generated/dropped with notes); `ProjectKeys.Allocation` corrected from
    `generated → Tcms.Http.Contract.Allocation` to `ported → Tcms.Project.ProjectKeyAllocation`. Still `pending` for B8:
    the review rows, `ReviewSubjectDirectory`/`ReviewSubjectType`, `TrackerBindingDirectory`, `AuthorshipGate`,
    `RowScopeGate` (the Java `writeGrantedByAuthorship`/`ByRowScope` gates, consumed by 027/028; not ported here) and
    `ClientContactRef` (032, D44).
  - **Gate:** `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0; Tcms.Project.UnitTests
    80/80; Tcms.ArchitectureTests 37/37 (also Server 46, Identity 313); `.Project.&!~Review&!~Awaits` **149/149**
    (`/tmp/b7-project-final.trx`); `(.Auth.|.Identity.)&!~Awaits` **500/500** (`/tmp/b7-auth-final.trx`), B6's 24 reds
    included. Coverage over the 41 B7 source files (mappings excluded), unit + the two gate filters merged: **80.8%
    branches (333/412)**; adding Q6's non-Awaits run: 87.6% (361/412). `check.py` ok; `--module project` ok.
  - **Extra evidence (not in the gate):** Q6's `.Project.&Review&!~Awaits` 23/25 — every `Settings_`, `DocOptIn_`,
    `Counts_` and `Gate_` test that drives B7's `/settings` and review-impact passes; the 2 reds are
    `Isolation_…` on B8's `GET /reviews` (`501`).
  - **Finding (unexplained, not reproduced):** one coverage run of the `.Auth.|.Identity.` filter failed all 500 in 18 s
    (a fixture-level failure; its output was not captured). Four later runs, two of them back-to-back after the project
    filter exactly as the failing one was, were 500/500. No code changed for it. G1 should watch for it.
  - **Built but unverified:** the `uq_project_key` race (two interleaved creates; the Java left it untested too); a
    project naming a client (needs 032's directory); a null status colour (D43); the `project.create` span's export
    (no telemetry smoke in B7).

### B8 — Reviews

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q6's tests pass on .NET, except the `Awaits-*` ones. `GET /projects/{projectId}/reviews`,
participations, assignees (2), comments, comment resolution are ported, and their stubs are gone. `ReviewRequested`,
`ReviewApproved` and `ReviewVerdict` are recorded on the outbox as the Java does. `IReviewSubjectDirectory` and
`IReviewImpactSource` are resolved as `IEnumerable<T>` (empty until 027–029). `ITrackerBindingDirectory` is
registered as `PendingTrackerBindingDirectory` (`NotImplementedException("029")`). `Tcms.Project.UnitTests` ports
`ReviewEventPayloadTest`. The B8 signals are emitted. The `project` ledger rows are all non-`pending`.
**Depends on:** B7 (same solution).
**Budget:** ~130k — floor 25k, `be-dotnet` skills 8k, plan §3 3k, the Java (~1,300 lines: `ReviewService`,
`ReviewController`, the five review entities' behaviour, three events, `ReviewSettings`, the ports) 18k, Q6's tests
8k, ~16 files written 32k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Project.UnitTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Project.&TestCategory!~Awaits"`,
B6's gate filter, the coverage floor over the files B8 touched, `check.py --module project --strict`. Do not run
the unfiltered suite.

- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B8:** any subject's directory (027–029).
- **As built (2026-12-17):** All 6 review operations are mapped in `TcmsApp.cs` ahead of `MapContractStubs` through
  `MapReviewEndpoints` (`src/Tcms.Project/ReviewEndpoints.cs`): `GET /reviews?subjectType&subjectId`, `POST
  …/participations` (201), `POST …/comments` (201), `PUT …/comments/{commentId}/resolution` (200), `POST …/assignees` (201),
  `DELETE …/assignees/{assignmentId}` (200). The 403 details are the Java's two sentences and name no key
  (`ProblemResults.Forbidden(detail)`); a closed review is `409 "Review closed"`.
  - **Service:** `ReviewService` (internal, scoped) — `FindForSubjectAsync` behind `ProjectGate.VisibleAsync`; each write
    resolves the review through its project (`ReachableForWriteAsync`, then the review by id and project, then
    `HoldsAsync(RequiredPermission.OnProject(...))`), so an unknown id is 404 before any key; verdict/resolution/assignment
    cost the subject's `*:review`, a comment `case:comment`. The ladder half is the public `IReviewLadder` (`MovedAsync`,
    `RefusesAsync`, `RefusesEachAsync`, `ReReviewOnEditAsync`; D45), registered as the same scoped instance. No write needed
    an `OWN`/`PLAN_SCOPE` gate: `AuthorshipGate` and `RowScopeGate` are `dropped` (027/028 ask
    `IProjectAccess.CanDoOnAuthoredAsync`/`CanDoOnScopeAsync`).
  - **Pure parts (unit-tested):** `ReviewPolicy` (`Decide` → `ReviewMove`, `Refusals`, `StandingLgtms`, `PeerVerdictOf`,
    `EventTypeOf`, `ClosedMessage`, `RemarkOf`), `ReviewRendering` (`Render`, `Threads`, orphan replies surface as roots),
    `ReviewRows` (one people call, one team call, skipped when empty), `ReviewCommentEdit`, `ReviewAssigneeEdit`,
    `ReviewSubjectTypes` (column, `*:review` key, noun, `TryParse`, `FromColumn`, `ToContract`, `CommentPermission`),
    `ReviewSettings.ReviewEnabledFor`. Entities: `Review.Behaviour.cs` (`Open`, `Approve`, `Close`, `IsOpen`, `Subject`; the
    two mutators bump `LockVersion`), `ReviewParticipation/ReviewComment/ReviewAssignment.Behaviour.cs`; column constants
    `Persistence/ReviewStates`, `ReviewParticipationKinds`, `ReviewVerdicts`. Bodies with nullable members:
    `ReviewParticipationBody` (verdict as text, so `APPROVED` is a field error), `ReviewCommentBody`,
    `ReviewCommentResolutionBody` (`bool?`), `ReviewAssignmentBody`; outcome `ReviewWrite`.
  - **Events:** `ReviewRequestedEvent`, `ReviewApprovedEvent`, `ReviewVerdictEvent` (aggregate `review`), recorded through
    `IOutbox` in the same `SaveChangesAsync` as the row; `review.requested` only when a row was added (a re-ask records
    nothing), `review.endorsed`/`review.changes_requested` by verdict, `review.approved` only on the ladder's approval arm.
    Member names are the Java's; `ReviewSubjectType` now serializes as `CASE`… (D45).
  - **Ports:** `ITrackerBindingDirectory` + `TrackerTarget` → `PendingTrackerBindingDirectory` (`NotImplementedException("029")`);
    `IReviewSubjectDirectory` and `IReviewImpactSource` resolved as `IEnumerable<T>`, none registered.
  - **Signals:** span `review.transition` (company/project/user ids, `outcome` = nothing | opened | approved | withdrawn |
    rejected) and counter `tcms.review.transitions` {`to_state`} in `ProjectTelemetry`, both in `MovedAsync`; decision logs
    for a transition, a verdict and an assignment. No caller of `MovedAsync` exists until 027/028, so neither is emitted in
    this plan (D46).
  - **Unit tests** (Tcms.Project.UnitTests 170, up 90): `ReviewEventPayloadTests` (the Java `ReviewEventPayloadTest`, serialized
    with `TcmsJson.Options` as `Outbox` does), `ReviewPolicyTests`, `ReviewSubjectTypesTests`, `ReviewCommentEditTests`,
    `ReviewAssigneeEditTests`, `ReviewRenderingTests`, `ReviewBehaviourTests`, three more in `ProjectPortRegistrationTests`;
    helper `ReviewTestRows`; `ProjectServices` substitutes `ITeamDirectory` too. Mutating `Decide`'s withdraw/reject arm and
    the peer-minimum comparison failed 4 policy tests.
  - **Ledger:** the 44 pending `project` rows moved (ported/generated/dropped with notes); `check.py --module project
    --strict` names one row, `ClientContactRef` (pending for 032, D44) — expected.
  - **Gate:** `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0; Tcms.Project.UnitTests
    170/170; `.Project.&TestCategory!~Awaits` **174/174** (`/tmp/b8-project.trx`; Q6's 25 non-Awaits included);
    `.Auth.|.Identity.` 504: **500 passed, 4 failed — all `Awaits-030`** (`MeAssistantsTests.TheCap_…` ×2,
    `ProjectMemberEndpointTests.Agreement_…` ×2), the prompt's filter carrying no `!~Awaits` (`/tmp/b8-auth.trx`). Extra:
    Tcms.ArchitectureTests 37/37, Tcms.Server.UnitTests 46/46. Coverage over the 28 files B8 touched (unit + both filters):
    **56.2% branches (162/288), below the 80% floor** — `ReviewService` 2/115, every other file 160/173 = 92.5% (D46).
  - **Built but unverified:** every review write, the ladder (`MovedAsync`/`Refuses*`), the three events' rows and the B8
    signals (all reached only by `Awaits-027/028` tests, D46); the assignment race on `uq_review_assignment_user/team`
    surfaces as a 500, as the Java's did.

### B9 — The operator verbs and the company export

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Q7's tests pass. `provision-company`, `grant-instance-admin`, `issue-invitation` and
`export-company` are verbs in `Program.cs`'s dictionary with the Java's flags, output and exit codes
(`provisioning/OperatorCommands.java`). `Tcms.Provisioning.UnitTests` ports `OperatorCommandsTest`,
`ProvisionCompanyCommandTest` and `ExportCompanyCommandTest`. The B9 spans are emitted. The `provisioning` ledger
rows are all non-`pending`.
**Depends on:** B8 (same solution).
**Budget:** ~135k — floor 25k, `be-dotnet` skills 8k, plan §5 3k, the Java (~1,500 lines; `ExportCompanyService`
356 and `ExportTables` the densest) 20k, `src/Tcms.Server/Program.cs`, `OperatorVerbs.cs`, `MigrateVerb.cs` as the
pattern 4k, Q7's tests 6k, ~16 files written 32k, runs 6k, churn ×1.2
**Gate: own tests** — `dotnet build Tcms.slnx`, `dotnet format Tcms.slnx --verify-no-changes`, `dotnet test
tests/Tcms.Provisioning.UnitTests`, `dotnet test tests/Tcms.Server.UnitTests`, `dotnet test
tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Provisioning."`, the coverage floor over the files B9
touched, `check.py --module provisioning --strict`. Do not run the unfiltered suite.

- `MigrateVerb` is the pattern: configuration through `Host.CreateApplicationBuilder`, exit 0 / 1 / 2. A verb
  needing the owner connection validates `ConnectionStrings:Owner` itself (025 D24).
- The export writes the same archive layout and manifest as the Java (`ExportManifest`), with the redactions of
  `ExportRedactions`.
- The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the
  gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is
  wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.
- **Not in B9:** `seed-demo-data` and `migrate-gherkin-source` (033).
- **As built (2026-12-17):**
  - **Verbs:** `OperatorCommands.All` (four names) registered in `Program.cs`, each `new ProvisioningVerb(name, Console.Out,
    Console.Error).RunAsync`; `VerbHost` is the configuration and owner-string step shared with `MigrateVerb`. Dispatch,
    connection, host and logging: D48. `seed-demo-data` and `migrate-gherkin-source` stay unknown (033).
  - **`Tcms.Provisioning`:** `OperatorCommandRunner` (span, usage → exit 2, failure → exit 1, prints the answer) over four
    `IOperatorCommand` singletons; each opens its scopes through `ChildScopes` and calls one scoped service
    (`CompanyProvisioningService`, `GrantInstanceAdminService`, `IssueInvitationService`, `ExportCompanyService`).
    `OperatorOptions` reads `--name=value`. The export is split into `ExportTables` / `ExportRedactions` (what),
    `ExportReader` (SQL), `ExportArchiveWriter` (zip) and `ExportBlobs` (files and reconciliation).
  - **Tenancy:** `Company.Provision` and `InstanceAuditEvent.Record` (two new `.Behaviour.cs` partials).
  - **Exit codes:** 0; 1 refused or failed; 2 usage or no owner string; 3 an export with missing bytes.
  - **Signals:** the four spans (D49) with `tcms.company.id` / `tcms.user.id` and `process.exit.code`; a decision log per
    verb that changed or exported something. No metric, no address or link in a span or log. Proven on the local stack from
    real processes and from Q7's in-process runs: all four in Tempo, the trace's log lines in Loki.
  - **Unit tests:** Tcms.Provisioning.UnitTests 98 (the three Java classes, D21's four cases), Tcms.Server.UnitTests 56.
    11 deliberate breaks of the code each failed at least one of them.
  - **Gate:** `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` exit 0; the two unit projects green;
    `.Provisioning.` **57/58**, the red one being D47's assertion; coverage over the files B9 touched (unit + the filter
    merged) **88.1% branches (201/228)**; `check.py --module provisioning --strict` ok (49 ported, 5 dropped). Extra:
    Tcms.ArchitectureTests 37/37, Tcms.Tenancy.UnitTests 131/131.
  - **Run as real processes** against a throwaway Postgres 17: migrate, provision (twice), grant, re-issue, export
    (112 tables, 114 entries, `schemaVersion` 15) and the usage and refusal exits. That run found D51.
  - **Built but unverified:** the verbs inside the container image (compose gives `backend-dotnet` no `Owner` string, G1);
    a large company's export.

### G1 — The whole plan, gated once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Every test this plan wrote passes in one run except `Awaits-*`, the `BothBackends` tests against
Java as well. Branch coverage is ≥ 80% over the plan's hand-written `src/` files.
`check.py --module api,tenancy,storage,identity,project,auth,provisioning --strict` passes.
`ContractRouteTableTests` reports **240 stubbed** (310 − 70). The telemetry smoke finds every §4 signal. `Status:`
names what is built, what is unverified, and plan 027's starting facts.
**Depends on:** B9, O1 (and through them every task above).
**Budget:** ~120k — floor 25k, `be-dotnet` skills 8k, plan §4 4k, the whole set's read-back 14k + 2k × 18 tasks,
the fix loop ~20k, churn ×1.2
**Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):**

```bash
uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning --strict
cd backend-dotnet
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in ContractGen.Tests ArchitectureTests Http.UnitTests Server.UnitTests Tenancy.UnitTests Storage.UnitTests \
         Identity.UnitTests Project.UnitTests Auth.UnitTests Provisioning.UnitTests; do dotnet test tests/Tcms.$p || break; done
dotnet test tests/Tcms.IntegrationTests --filter "TestCategory!~Awaits"
(cd .. && cp -n .env.example .env && docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends"
git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/026-dotnet-port-identity-and-access.md)" HEAD -- backend-dotnet/src
#   → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
docker compose -f ../deploy/local/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Auth.|FullyQualifiedName~.Project.|FullyQualifiedName~.Provisioning.|FullyQualifiedName~Outbox"
SMOKE_SPANS="outbox.dispatch job.company auth.authenticate auth.sso.callback …" \
  ../deploy/local/smoke.sh span:auth.sign_in tcms.auth.sign_in tcms.outbox.delivered tcms.review.transitions …   # every §4 span and metric (D7)
docker compose -f ../deploy/local/docker-compose.yml down -v
```

- The fix loop of plan-format §5: reproduce each failure with the narrowest filter, fix it, rerun only what
  failed, then the whole set once to close. A failure that moves between runs is an isolation defect fixed in the
  harness, never retried until green.
- No frontend or packages smoke suite applies: the .NET backend serves no traffic yet.
- Write plan 027's starting facts into `Status:`: the stub count, the `Awaits-*` counts per plan, the auth helper
  every later `Q` task signs in with, `RequirePermission`'s shape, `check.py`'s per-module counts.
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
stays exactly as it is; `Q` tasks and G1 only run it). Plan 027 starts only after this plan is filed.

What runs together: nothing. O2 waits for O1's stack, B1 waits for O2's change to the solution, and every
later task shares one solution and one build tree.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| O1 | `infra` | `observability-engineer-dotnet` | none | — | ~60k |
| O2 | `be` | `observability-engineer-dotnet` | O1 | — | ~110k |
| B1 | `be` | `be-dotnet` | O2 | — | ~120k |
| Q1 | `qa` | `qa-api-dotnet` | B1 | — | ~140k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~140k |
| Q3 | `qa` | `qa-api-dotnet` | Q2 | — | ~140k |
| Q4 | `qa` | `qa-api-dotnet` | Q3 | — | ~115k |
| Q5 | `qa` | `qa-api-dotnet` | Q4 | — | ~135k |
| Q6 | `qa` | `qa-api-dotnet` | Q5 | — | ~135k |
| Q7 | `qa` | `qa-api-dotnet` | Q6 | — | ~110k |
| B2 | `be` | `be-dotnet` | Q7 | — | ~140k |
| B3 | `be` | `be-dotnet` | B2 | — | ~150k |
| B4 | `be` | `be-dotnet` | B3 | — | ~150k |
| B5 | `be` | `be-dotnet` | B4 | — | ~140k |
| B6 | `be` | `be-dotnet` | B5 | — | ~115k |
| B7 | `be` | `be-dotnet` | B6 | — | ~150k |
| B8 | `be` | `be-dotnet` | B7 | — | ~130k |
| B9 | `be` | `be-dotnet` | B8 | — | ~135k |
| G1 | `be` | `be-dotnet` | B9, O1 | — | ~120k |

Landed: O1 (2026-12-16), O2 (2026-12-16), B1 (2026-12-17), Q1 (2026-12-17), Q2 (2026-12-17), Q3 (2026-12-17), Q4 (2026-12-17), Q5 (2026-12-17), Q6 (2026-12-17), Q7 (2026-12-17), B2 (2026-12-17), B3 (2026-12-17), B4 (2026-12-17), B5 (2026-12-17), B6 (2026-12-17), B7 (2026-12-17), B8 (2026-12-17), B9 (2026-12-17). Every prompt below is live.

---

### G1 — The whole plan, gated once (be-dotnet, be)

````
Depends on: B9, O1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/026-dotnet-port-identity-and-access.md: run every test this plan
wrote once, fix what fails, prove the telemetry, and file the plan.

Read, in this order:
1. CLAUDE.md, then docs/agent-context/be-dotnet.md.
2. The plan: Status, §2, §4, task G1, every task's As built, Decisions from D7 on, and "Close-out — every task".
3. deploy/local/README.md (the stack and smoke.sh).

Deliverable: every test this plan wrote passes in one run, Awaits-* excepted, and the BothBackends tests pass
against Java as well. Branch coverage ≥ 80% over the plan's hand-written src/ files. `check.py --module
api,tenancy,storage,identity,project,auth,provisioning --strict` passes. ContractRouteTableTests reports 240
stubbed. The telemetry smoke finds every §4 signal. Status names what is built, what is unverified, and plan 027's
starting facts (stub count, Awaits-* counts per plan, the sign-in helper every later Q task uses,
RequirePermission's shape, check.py's per-module counts).

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  uv run scripts/dotnet-port/inventory.py && uv run scripts/dotnet-port/check.py --module api,tenancy,storage,identity,project,auth,provisioning --strict
  cd backend-dotnet && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  one `dotnet test tests/Tcms.<P>` per unit project: ContractGen.Tests ArchitectureTests Http.UnitTests
    Server.UnitTests Tenancy.UnitTests Storage.UnitTests Identity.UnitTests Project.UnitTests Auth.UnitTests
    Provisioning.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "TestCategory!~Awaits"
  (cd .. && cp -n .env.example .env && TCMS_SOCIAL_GITHUB_CLIENT_ID=gh-client TCMS_SOCIAL_GITHUB_CLIENT_SECRET=gh-secret docker compose up -d --build) && TCMS_TEST_TARGET=java dotnet test tests/Tcms.IntegrationTests --filter "TestCategory=BothBackends"
  git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/026-dotnet-port-identity-and-access.md)" HEAD -- backend-dotnet/src
    → the coverage floor over exactly those files, minus *.g.cs and scaffolded Persistence/ mappings, ≥ 80% branches
  docker compose -f ../deploy/local/docker-compose.yml up -d
  OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Auth.|FullyQualifiedName~.Project.|FullyQualifiedName~.Provisioning.|FullyQualifiedName~Outbox"
  SMOKE_SPANS="<every other §4 span>" ../deploy/local/smoke.sh span:auth.sign_in <every §4 metric> (D7; the
    Grafana URL is TCMS_GRAFANA_URL, never GRAFANA_URL); docker compose -f ../deploy/local/docker-compose.yml down -v
  docker compose down (with -v and the .env removed only if this run created them)

Traps:
- The fix loop: reproduce each failure with the narrowest filter, fix it, rerun only what failed, then the whole
  set once to close. A failure that moves between runs is an isolation defect fixed in the harness, never retried.
- A Q test you believe wrong stays red as a dated D<n>; resolve it with the user, never by editing it.
- D46 (B8): `ReviewService`'s writes and `IReviewLadder.MovedAsync` are reached only by `Awaits-027/028` tests, so
  they cover 2 of its 115 branches, and B8's two §4 signals (`review.transition`, `tcms.review.transitions`) have no
  emitter in this plan. Count `ReviewService` into the plan-wide floor and say what it costs; leave both B8
  signals out of the smoke as `Awaits-028` unless the user asks for a DotnetOnly seeded-review test (a
  `qa-api-dotnet` task) to cover them inside 026. Ask the user; never weaken a Q6 test to reach it.
- D47 (B9): `ExportTablesTests.Should_WalkOrExcludeEveryTableAndNeverBoth_When_ACompanyIsExported` is red on its last
  assertion and no correct manifest can pass it (`Is.SubsetOf` counts duplicates). Ask the user for the one-line fix
  (`.Distinct()` on the reasons); until then the run has exactly this one red.
- D51 (B9): `export-company` refuses a company with no project, as the Java does. Put the question to the user; do not
  change it unasked.
- B9's spans come from `.Provisioning.` (in the smoke filter above): provisioning.provision_company,
  provisioning.grant_instance_admin, provisioning.issue_invitation, provisioning.export_company. No B9 metric.
- `docker compose --profile dotnet run --rm backend-dotnet <verb>` exits 2 today: that service has no owner string, on
  purpose (025 D24). Pass it for the one run (`-e ConnectionStrings__Owner="Host=postgres-dotnet;…"`) and
  `-e Tcms__Invitation__BaseUrl=…`, and prove `provision-company` and `export-company` once from the image. Give
  `provision-company` a `--project-key` and `--project-name` (D51).
- `dotnet test` takes one project per call (MSB1008).
- D30: add `Tcms__Auth__Jwt__Secret: "${TCMS_JWT_SECRET:?set it in .env — copy .env.example}"` and B4's
  `Tcms__Auth__ProviderSecretKey: "${TCMS_IDENTITY_SECRET_KEY:?set it in .env — copy .env.example}"` (the Java's
  name for the same base64 32-byte key) to `compose.yaml`'s `backend-dotnet` service and prove
  `docker compose --profile dotnet up` reaches `/actuator/health`. D29: a `429` on the shared test host is the harness's.

Filing duty: G1 is the last task (Documentation task: none). When its prompt block is deleted, it files the plan.

Commit: `chore(dotnet): 026 gated whole (026 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
