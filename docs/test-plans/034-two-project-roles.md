# Test Plan — Two project roles (034)

**Covers:** `docs/specs/2026-12-12-two-project-roles-design.md` AC1–AC17 and journeys J1–J5
**Plan version:** 1 · 2026-12-20 (task TD1 of `docs/plans/034-two-project-roles.md`)

## 1. Overview & references

A project's four roles become two (Manager, Member) and its 59 permission keys become 11. Managers
invite people, keep at least one Manager per project and issue CI credentials. The headline risk is
access that is wrong in either direction: a check left on the wrong key, a project left with nobody
who can run it, or a screen that cannot show what an acceptance criterion promises.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC17, journeys J1–J5, screens S1–S5, endpoint map and error contract | the spec above | documented |
| Old → new key mapping and the grant rules | plan 034 §2, §3 | documented |
| Contract operations for the new endpoints | `docs/specs/openapi.yaml` | documented |
| What the server does today (grant list, removal, self-lockout, self-approval) | code at `83399594`, cited in §7 and §12 | #observed |
| Defaults where the spec is silent | §12 | #assumption |

The spec's `## Testing` names `qa-api-java` and `qa-ui-java`. Plan D5, D6 and D8 replaced them.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch; planned against `83399594` (C1, S1, B1). G1 records the commit it ran | detected: `git rev-parse` |
| Contract | `openapi.yaml`, `info.version` `0.1.0-mock`, as C1 left it | detected: `docs/specs/openapi.yaml:4` |
| Database schema | V16 | detected: `backend/db/migrations/V16__two_project_roles.sql` |
| Spec | 2026-12-12 | stated |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Database | `postgres:17` | detected: `compose.yaml:68`, `Harness/PostgresFixture.cs:67`. RLS has no substitute |
| Component tests | jsdom `^28.1.0` | detected: `frontend/package.json` |
| Manual walk | one current desktop Chrome | #assumption. The supported-browser matrix is `[TBD — product owner]` |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md`, "Run the gates locally" |

Mobile, other locales and screen sizes are not in the matrix: the plan changes no layout system.

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · adapter · Test SDK | 4.6.1 · 6.4.0 · 18.13.0 | detected: `backend/Directory.Packages.props` |
| RestSharp · Mvc.Testing · Testcontainers.PostgreSql | 114.1.0 · 10.0.16 · 4.17.0 | same |
| coverlet · ReportGenerator | 10.1.1 · 5.6.3 | same; `backend/.config/dotnet-tools.json` |
| Node | 22.12.0 | detected: `frontend/.nvmrc` |
| Vitest · RTL · user-event | ^4.1.11 · ^16.3.2 · ^14.6.1 | detected: `frontend/package.json` |

## 3. Scope

**In scope**

| Item | Basis ref | Why it matters |
|---|---|---|
| Member does project work | AC1 | over-gating stops daily work |
| Member is refused Manager-only actions | AC2 | under-gating is privilege escalation |
| Manager does both | AC3 | the only role that can run a project |
| Add, promote, demote, remove people and teams | AC4, J1 | the new management surface |
| Invite by email, no account disclosure | AC5, J2 | crosses companies |
| Last Manager | AC6, J3 | a project nobody can run |
| Removing a sole Manager from the company | AC7 | the one allowed exception |
| First Manager on create | AC8, J5 | every new project needs one |
| Member on every project | AC9 | a grant the project cannot remove |
| Manager never to a team or company-wide | AC10 | scope escalation |
| Assistant equals Member | AC11 | an unattended credential |
| CI credential reach | AC12 | a leaked CI token is the realistic breach |
| CI credential lifecycle | AC13, J4 | secret handling |
| Joining a company gives no project | AC14 | default access |
| Only the new roles anywhere | AC15 | a retired name means an unswept site |
| No approving your own work | AC16 | review integrity |
| Members see People | AC17 | transparency |

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Browser e2e suite | none exists; D6 | the repository gets one |
| Performance and load | no requirement; lists are small and unpaged | a number is stated |
| A separate security test pass | authorization and isolation are TP-019–TP-046; no task runs `qa-security` | the owner asks |
| CLI and MCP verbs for the new endpoints | none are added (plan B4) | a consumer is named |
| COMPANY and SYSTEM keys, switching operations modules off | F15 owns them | plan 024 F15 |
| Carrying old grants over | D2: instances are rebuilt | — |

**Deferred** (planned as open questions in §12; no test asserts them)

| Item | Reason | Target |
|---|---|---|
| A Manager demoting or removing **themselves** while another Manager exists | the spec and contract disagree (§12 OQ3) | before B4 |
| Approving a case somebody else submitted but you wrote | the rule compares the submitter (§12 OQ4) | owner |
| What a re-invited, previously removed person gets back | old grants revive (§12 OQ5) | owner |
| Whether an operator-deactivated account still counts as Manager | not stated (§12 OQ6) | owner |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation |
|---|---|---|---|
| R-01 | A check site keeps a retired key (`500`, D16) or takes the wrong new one | H × H | TP-013–TP-025, TP-061–TP-063 |
| R-02 | Member, assistant or CI reaches a Manager-only or excluded action | M × H | TP-019–TP-022, TP-033, TP-009 |
| R-03 | A project is left with no working Manager: a race, or a removed member's kept grant counted as a Manager | M × H | TP-037–TP-042 |
| R-04 | People cannot show roles: `GET /role-assignments` returns only what the caller may administer, so AC17 and AC9 fail today | certain × H | TP-012, TP-049 |
| R-05 | The invitation response reveals an existing account or another company | L × H | TP-028 |
| R-06 | A CI secret leaks, a Manager touches another project's credential, or a pipeline dies silently with its creator | M × H | TP-034, TP-035, TP-044 |
| R-07 | A new endpoint crosses a tenant or project boundary | L × H | TP-045 |
| R-08 | The web app offers a Manager-only control to a Member, or Manager company-wide | M × M | TP-047, TP-050, TP-053 |

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API integration | rules, states, concurrency, every API-observable criterion | yes | `qa-api-dotnet` (Q1) |
| Schema and migration | seeded matrix, V16 over populated data | yes, exists | `SeedDataTests`, `TwoProjectRolesMigrationTests` |
| Backend unit | branches of B4's services | yes | `be-dotnet` (B4) |
| Component and journey (RTL) | J1–J5, screens, gated controls | yes | `fe-react` (FE1, FE2) |
| Source guards | retired keys and role names | yes | `be-dotnet`, `tooling-engineer`, `fe-react` |
| Manual walk | J1–J5 in a real browser against a real server | no | `fe-react` (G1) |
| Telemetry smoke | spans of B4's endpoints | yes | `fe-react` (G1) |

The weight is on API integration: the risks are authorization and state, which need the real
database and RLS. A journey is automated at component level only (D6), so the manual walk is the one
check that the screens and the server agree.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API integration | NUnit + Testcontainers Postgres 17: `TcmsAppFactory`, `ApiClient`, `ApiTest`, `Seed` | `backend/tests/Tcms.IntegrationTests/Acceptance/TwoRoles/` (new folder) | detected: `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit | `backend/tests/Tcms.{Identity,Project}.UnitTests` | detected |
| Component and journey | Vitest + RTL over `fetch` doubles checked against `openapi.yaml` | beside each screen under `frontend/src/features/` | detected: `frontend/vitest.config.ts`, `frontend/src/test/contractDoubles.ts` |
| Source guards | NUnit; Vitest | `Tcms.ArchitectureTests`, `packages/client/src/test/`, `frontend/src/test/` | proposed (plan B2, T1, FE1) |
| Telemetry smoke | shell | `deploy/local/smoke.sh` | detected |
| Manual walk | a browser | — | stated: plan D6 |

**Every gate runs locally, with Docker running** (plan §4): `Tcms.IntegrationTests` boots Postgres
through Testcontainers, and `dotnet test` takes one project per call. There is no browser e2e harness
(searched: `playwright.config.*`), and none is built.

CI does not observe most of this before merge: per push it runs no integration test and only the
frontend smoke lane, which excludes `features/**`. Q1 and the journey tests are seen by G1's local run
and by nightly `tests.yml`.

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Role ids | `Harness/RoleIds.cs` (`Manager`, `Member`, `Agent`, `AutomationService`) | reusable |
| Grant, team, token and membership seeding | `Harness/Seed.Identity.cs`, `Seed.Access.cs`, `Seed.Ingestion.cs` (`ProjectApiTokenAsync`) | reusable |
| Typed clients | `ApiClient.RoleAssignments`, `Projects`, `ApiTokens`, `Assistants`, `Users`, `Roles`, `AuditEvents` | reusable |
| Clients for change-grant, project invitation, CI credentials | — | **absent**: Q1 builds them |
| Persona and row probes | `Harness/AccessProbe.cs`, `IdentityProbe.cs`, `RolePersonaSeeder.cs` | reusable |
| Web fixtures | `frontend/src/test/fixtures.ts` (C1 added the six new factories), `permissions.ts` (role sets, rewritten by FE1), `TestProviders.tsx` | reusable |
| Secret-shown-once pattern | `features/admin/IssueTokenDialog.test.tsx:168`, `:190` | reusable |
| Page tests for access, project create, role reference | — | **absent** (searched `frontend/src/**/*.test.{ts,tsx}`) |

**Already covered** (paths under `backend/tests/Tcms.IntegrationTests/`)

| Surface | Existing test | Verdict |
|---|---|---|
| Seeded matrix, Agent = Member, five Manager keys, CI's four | `Schema/SeedDataTests.cs:76`, `:134`, `:143`, `:318` | covered |
| Retired grants and tokens removed; one direct grant at the database | `Schema/TwoProjectRolesMigrationTests.cs:101`, `:116`, `:157` | covered |
| Self-approval switch | `Project/ReviewEndpointTests.Policy.cs:80`, `:98`, `:110` | partial: plans only, not a Member submitter on cases and suites |
| Company invitation grants nothing | `Identity/UserInvitationEndpointTests.cs:145` | partial: SSO first sign-in uncovered (searched `Auth/`) |
| Company-wide grant inherited and replaced | `Identity/PermissionEvaluatorTests.cs:489`, `:514`, `:540` | partial: evaluator only |
| Staffing and revoking on a project | `Identity/RoleGrantEndpointTests.cs:105`, `:288`, `:532` | partial: no change-in-place, no last Manager |
| Token secret once, revoke | `Identity/ApiTokenEndpointTests.cs:132`, `:310`, `:326` | partial: company endpoint only |
| Token capped by its role and owner | `Auth/ApiTokenAuthenticationTests.cs:113`, `:150` | partial |
| CI refused quarantine, attach, record by hand; may start a run | `Repository/CaseQuarantineEndpointTests.cs:45`, `Repository/CaseAttachmentEndpointTests.cs:79`, `Execution/ExecutionEndpointTests.Recording.cs:210`, `Execution/RunCreateEndpointTests.cs:68` | partial: no issue writes |
| Member list of a project | `Identity/ProjectMemberEndpointTests.cs:73` | partial: names, no roles |
| Removed member keeps inert grants | `Identity/UserRemovalEndpointTests.cs:141` | partial |
| Invitation accept gives the company baseline only | `Identity/InvitationServiceTests.cs:141` | covered for that half of AC14 |

**Existing tests that assert the old behaviour** and must change with the task that changes it:

| Test | Asserts today | New behaviour | Task |
|---|---|---|---|
| `Identity/MeAssistantsTests.cs:155` | an assistant may not delete an issue its owner may | Members delete issues, so its assistant does too (AC1, AC11) | B3 |
| `Project/ProjectCreateEndpointTests.cs:188` | creating grants no project role | the creator becomes Manager (AC8) | B4 |
| `Identity/RoleGrantEndpointTests.cs:604` | revoking your own lead grant is `400` | a sole Manager gets `409 last-manager` (§12 OQ3) | B4 |
| `Identity/RoleGrantEndpointTests.cs:775` | the list is "exactly what the caller could revoke" | anyone on the project reads its grants (§12 OQ1) | B4 |

## 8. Environments & test data

| Environment | Purpose | Access / accounts | External deps |
|---|---|---|---|
| In-process host + Testcontainers Postgres | all automated backend tests | each test seeds its own companies | mail, identity providers: in-harness doubles |
| jsdom | component and journey tests | permission sets from `frontend/src/test/permissions.ts` | `fetch` doubles |
| Running stack for the walk | J1–J5 | `seed-demo-data`: `lead@northwind.test` (Manager), `engineer@` (Member on two), `tester@` (Member on every project); the verb prints the password | Keycloak and Postgres from `compose.yaml`; no relay needed, the link is shown |

- The walk needs a server running **this** build. The lab gets a build only from `master`, and no task
  may deploy, so use the local stack unless the lab already serves the commit under test (§12 OQ7).
- `compose.yaml` names the project `tcms` from any directory, so a worktree shares its volumes with
  the main checkout. Do not remove volumes without asking.
- `seed-demo-data` fails until B2 (D15).

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Test cases | `qa-test-case-designer` (TD2) | `docs/test-cases/034-two-project-roles.md` |
| Acceptance tests and their recorded red reasons | `qa-api-dotnet` (Q1) | `backend/tests/Tcms.IntegrationTests/Acceptance/TwoRoles/`; Q1's As built |
| Journey and screen tests | `fe-react` (FE2) | `frontend/src/features/` |
| Coverage summaries | `fe-react` (G1) | `backend/TestResults/coverage/Summary.txt`; Vitest text report |
| Walk result, J1–J5 | `fe-react` (G1) | the plan: G1's As built and `Status:` |
| Delivery note with criteria not delivered | `documenter` (DOC1) | `docs/deliveries/034-two-project-roles.md` |

## 10. Scenarios

Coverage: **existing** (automated now) · **extend** (harness there, scenario not) · **new** (a client,
page or guard must be built first). Level: API = integration over HTTP.

### Journeys

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: Manager adds a person, makes them Manager; `already-on-project` shown in the dialog | journey | RTL | use case, main + exception | P1 | new | `fe-react` (FE2) | AC4, AC3 |
| TP-002 | J2: invite by email; the row shows Member, Invited | journey | RTL | use case | P1 | new | `fe-react` (FE2) | AC5 |
| TP-003 | J3: make the only Manager a Member; the refusal appears on the row and the role is unchanged | journey | RTL | use case, exception | P1 | new | `fe-react` (FE2) | AC6 |
| TP-004 | J4: create a CI credential, secret shown once and gone after Done, listed, revoked after confirming | journey | RTL | use case | P1 | new | `fe-react` (FE2) | AC13 |
| TP-005 | J5: new project with First Manager prefilled with the caller; People lists them as Manager | journey | RTL | use case, main + other person chosen | P1 | new | `fe-react` (FE2) | AC8 |
| TP-006 | J1–J5 walked in a browser as Company Admin, Manager and Member, including that a Member is offered no Manager-only control | journey | manual | scenario walk | P1 | new | `fe-react` (G1) | AC2–AC6, AC8, AC13 |
| TP-007 | Invitee accepts, sees only that project, does Member work; promoted, changes its settings | journey | API | end to end | P1 | new | `qa-api-dotnet` | AC5, AC4, AC14 |
| TP-008 | A Manager's CI credential: post a report, open an issue for a failure, comment, edit; delete refused; revoked, then refused `401` | journey | API | end to end | P1 | new | `qa-api-dotnet` | AC13, AC12 |
| TP-009 | A Manager's assistant does Member work, is refused Manager work; its owner taken off the project, it is refused there on the next call | journey | API | end to end, hand-off | P1 | extend | `qa-api-dotnet` | AC11 |
| TP-010 | Company Admin removes a sole Manager from the company: allowed, no Manager listed, a new one can be granted | journey | API | exception flow | P1 | extend | `qa-api-dotnet` | AC7 |
| TP-011 | Company Admin makes a person and a team Member on every project: on old and new projects; a Manager promotes the person on one; the Manager cannot revoke the company grant | journey | API | end to end over time | P1 | extend | `qa-api-dotnet` | AC9 |
| TP-012 | A Member reads who is on the project and each role: direct, team, company-wide and Company Admin grants | journey | API | use case | P1 | new | `qa-api-dotnet` | AC17, AC9, R-04 |

### Rules

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-013 | Member: create, edit, delete a case and suite; start and close a run; amend a result | rule | API | one sample per module | P1 | extend | `qa-api-dotnet` | AC1, R-01 |
| TP-014 | Member: publish a document, edit an artifact, read and export a report | rule | API | sample | P1 | extend | `qa-api-dotnet` | AC1, R-01 |
| TP-015 | Member: delete and import issues, rank the backlog, edit (not publish) a release | rule | API | sample | P1 | extend | `qa-api-dotnet` | AC1, R-01 |
| TP-016 | Member: log and read their own time | rule | API | sample | P2 | extend | `qa-api-dotnet` | AC1 |
| TP-017 | Member approves a case, suite and plan another person submitted | rule | API | role × action | P1 | extend | `qa-api-dotnet` | AC1, AC16 |
| TP-018 | Switch on (default): the Member who submitted is refused approval (`409`), nothing changes; switch off: approved. Case, suite, plan | rule | API | decision table | P1 | extend | `qa-api-dotnet` | AC16 |
| TP-019 | Member refused settings, board columns and workflow: `403`, unchanged | rule | API | role × action | P1 | extend | `qa-api-dotnet` | AC2 |
| TP-020 | Member refused grant, change, revoke, invite and CI credential create, list, revoke: `403`, unchanged | rule | API | role × action | P1 | new | `qa-api-dotnet` | AC2 |
| TP-021 | Member refused publishing a release and reading the audit trail | rule | API | role × action | P1 | extend | `qa-api-dotnet` | AC2 |
| TP-022 | Member refused others' time, timesheet approval and staffing | rule | API | role × action | P1 | extend | `qa-api-dotnet` | AC2 |
| TP-023 | Manager succeeds at each action TP-019–TP-022 refuses, and at Member work | rule | API | role × action | P1 | extend | `qa-api-dotnet` | AC3 |
| TP-024 | Manager adds a person and a team as Member, promotes, demotes (another Manager present), removes; each takes effect on the next request; same role again is `200`, no change | state | API | state transition, 0-switch | P1 | extend | `qa-api-dotnet` | AC4 |
| TP-025 | Company Admin and Instance Admin, with no grant on a project, do its Manager actions | rule | API | role × action | P2 | extend | `qa-api-dotnet` | AC3, AC13 |
| TP-026 | {person, team} × {project, company-wide} × {Manager, Member}: only person + project takes Manager; else `400` on `roleId`. Same on change | rule | API | decision table, 8 cells | P1 | extend | `qa-api-dotnet` | AC10 |
| TP-027 | Effective role from company Member and project grant: none, Member, Manager; removing the project Manager grant falls back to Member | rule | API | decision table | P1 | extend | `qa-api-dotnet` | AC9 |
| TP-028 | Invite: new address, address with an account elsewhere, pending, expired, active member: same body shape, name as typed, `201` when a link is minted else `200`; invitee is Member | rule | API | EP on the address + decision table | P1 | new | `qa-api-dotnet` | AC5, R-05 |
| TP-029 | Inviting somebody already on the project returns their grant unchanged; a Manager stays Manager | rule | API | state | P2 | new | `qa-api-dotnet` | AC5 |
| TP-030 | Company invitation and SSO first sign-in put the person on no project | rule | API | sample per entry path | P1 | extend | `qa-api-dotnet` | AC14 |
| TP-031 | Create with no `firstManagerId`, with an active member, with an invited member: that person is Manager as soon as the project exists | rule | API | EP | P1 | extend | `qa-api-dotnet` | AC8 |
| TP-032 | CI credential: read cases, issues, board; start a run; post results and evidence; ~~add a quarantine case~~ add a case to any suite (034 D20); create, edit, move, comment on an issue | rule | API | role × action, allowed set | P1 | extend | `qa-api-dotnet` | AC12 |
| TP-033 | CI refused: delete an issue; edit or delete a case; ~~case outside quarantine~~ (dropped, 034 D20); read a report; close a run; settings, people, release publish, audit | rule | API | role × action, refused set | P1 | extend | `qa-api-dotnet` | AC12, R-02 |
| TP-034 | Create, list, revoke: secret only in the create response, not in the list or audit; newest first; only this project's CI credentials; revoke again is `204`, same `revokedAt` | state | API | state transition | P1 | new | `qa-api-dotnet` | AC13, R-06 |
| TP-035 | Manager of another project refused; a sibling's token or a non-CI token is `404` and stays live; Company Admin succeeds anywhere | rule | API | role × resource | P1 | new | `qa-api-dotnet` | AC13, R-06 |
| TP-036 | The role list is exactly the eight names; no response in the grant, project or role reads names a retired role | rule | API | exact set | P2 | extend | `qa-api-dotnet` | AC15 |

### State, concurrency, data and interaction

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-037 | Demote the only Manager, as themselves and as Company Admin: `409 last-manager`, unchanged | state | API | invalid transition | P1 | new | `qa-api-dotnet` | AC6 |
| TP-038 | Revoke the only Manager's grant, as themselves and as Company Admin: the same `409` | state | API | invalid transition | P1 | extend | `qa-api-dotnet` | AC6 |
| TP-039 | Two Managers: one can be demoted or removed; the other then cannot. A team or company-wide Member does not count | state | API | BVA on Manager count (1, 2) | P1 | extend | `qa-api-dotnet` | AC6, AC4 |
| TP-040 | Manager A, and Manager B since removed from the company: demoting A is `409`; with B gone alone, the grant list shows no Manager | interaction | API | cross-feature state | P1 | new | `qa-api-dotnet` | AC6, AC7, R-03 |
| TP-041 | Second, different role for a grantee already on the project: `409 already-on-project`; a company-wide Member grant and a project grant coexist | data | API | state transition | P1 | extend | `qa-api-dotnet` | AC4 |
| TP-042 | Two Managers demote or revoke each other at once: exactly one succeeds, one Manager remains | concurrency | API | concurrent pair | P1 | new | `qa-api-dotnet` | AC6, R-03 |
| TP-043 | The same grant, and the same invitation, sent twice at once: one grant, no `500` | concurrency | API | duplicate delivery | P2 | new | `qa-api-dotnet` | AC4, AC5 |
| TP-044 | CI credential after its creator is demoted to Member (still works) and removed from the project (refused) | interaction | API | state of the owner | P1 | new | `qa-api-dotnet` | AC13, R-06 |
| TP-045 | New endpoints against another company's project, grant or token: `404`, nothing written; a person off the project gets no grants and cannot write | data | API | isolation | P1 | new | `qa-api-dotnet` | R-07 |
| TP-046 | A person removed from a team that is a Member, or whose direct grant is revoked, loses the project on the next request | interaction | API | cross-feature | P2 | extend | `qa-api-dotnet` | AC4, AC11 |

### Screens

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-047 | People for a Member: every person and role, no Add, Invite or row actions | rule | RTL | role × action | P1 | new | `fe-react` (FE2) | AC17, AC2 |
| TP-048 | No-Manager banner when there is no direct Manager grant (team or company grants only); absent otherwise | state | RTL | EP | P1 | new | `fe-react` (FE2) | AC7 |
| TP-049 | A Manager sees "from the company" rows with no actions, and can still add such a person on the project and make them Manager | rule | RTL | use case | P1 | new | `fe-react` (FE2) | AC9 |
| TP-050 | Manager is offered in no company grant dialog, for no team, and in neither add nor invite | rule | RTL | exact set of options | P1 | extend | `fe-react` (FE2) | AC10, AC15 |
| TP-051 | Role reference: six roles and two credentials, no retired name | data | RTL | exact set | P2 | new | `fe-react` (FE2) | AC15 |
| TP-052 | Settings rail: People for everyone on the project, CI credentials only with `project:members`; `/access` redirects to People | rule | RTL | role × item | P2 | extend | `fe-react` (FE2) | AC17, AC13 |
| TP-053 | Existing screens offer a Member no Manager-only control (settings, columns, workflow, publish, approval, staffing, audit) | rule | RTL | role × control | P1 | extend | `fe-react` (FE1) | AC2 |
| TP-054 | Existing screens keep a Member's controls for AC1 work | rule | RTL | role × control | P2 | extend | `fe-react` (FE1) | AC1 |

### Fields

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-055 | Invitation email (malformed, over 320) and name (empty, over 200); CI name (empty, over 100), past expiry; change to a company role: `400` on the field. A refused caller gets `403` before the body is judged | field | API | EP + BVA | P2 | new | `qa-api-dotnet` | AC5, AC13, spec error contract |
| TP-056 | `firstManagerId` unknown, another company's, removed: `400` on the field, no project created | field | API | EP | P1 | new | `qa-api-dotnet` | AC8 |
| TP-057 | Invite, first-Manager and CI dialogs put each server field error on its field | field | RTL | EP | P3 | new | `fe-react` (FE2) | spec error contract |

### Floor and guards

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-058 | Seeded roles and keys equal the roles spec cell by cell | data | schema | exact set | P1 | existing | `SeedDataTests` | AC15, AC3 |
| TP-059 | V16 over a populated database removes retired grants and keeps history | data | migration | state | P2 | existing | `TwoProjectRolesMigrationTests` | AC15 |
| TP-060 | Demo data gives every project a Manager and has no Viewer | data | API | exact set | P3 | extend | `be-dotnet` (B2) | AC15 |
| TP-061 | No retired key or role string in `backend/src` | data | guard | source scan | P1 | new | `be-dotnet` (B2) | AC15, R-01 |
| TP-062 | The same over `packages/*/src` | data | guard | source scan | P1 | new | `tooling-engineer` (T1) | AC15, R-01 |
| TP-063 | The same over `frontend/src` | data | guard | source scan | P1 | new | `fe-react` (FE1) | AC15, R-01 |
| TP-064 | CLI and MCP refusals and tool filtering name the new keys | rule | unit | sample per tool class | P2 | extend | `tooling-engineer` (T1) | AC11, R-01 |
| TP-065 | B4's new branches at ≥ 80% | rule | unit | branch | P2 | new | `be-dotnet` (B4) | AC4–AC6, AC8, AC13 |
| TP-066 | Each new endpoint emits its span | interaction | smoke | sample | P3 | extend | `fe-react` (G1) | plan §4 |

**Totals:** 66 rows (50 P1): 2 existing, 33 extend, 31 new; 3 field rows.

**Main rows per criterion** (the Traces column is complete): AC1 013–017, 054 · AC2 019–022, 053 · AC3 023, 025 · AC4 001, 024, 041 · AC5 002, 007,
028, 029 · AC6 003, 037–040, 042 · AC7 010, 040, 048 · AC8 005, 031, 056 · AC9 011, 027, 049 ·
AC10 026, 050 · AC11 009 · AC12 008, 032, 033 · AC13 004, 008, 034, 035, 044 · AC14 007, 030 ·
AC15 036, 050, 051, 058–063 · AC16 017, 018 · AC17 012, 047.

**Order matters for Q1:** B2 and B3 gate on `MemberReachTests` and B3 on `CredentialReachTests`' AC11
and AC12 cases. Those cases must arrange through `Seed` or endpoints that exist today, never through
the five stubs, and rows that need B4 (TP-012, TP-020) go in a class B4 gates.

## 11. Definition of Ready and Definition of Done

**Ready — Q1 may start when**
- [ ] No criterion AC1–AC17 holds a `[TBD]` (true on 2026-12-20)
- [ ] B1 is landed: V16 applies, `dotnet build Tcms.slnx` succeeds, the five operations answer `501`
- [ ] Docker is running and the SDK in §2 is installed
- [ ] §12 OQ1–OQ3 each state the default Q1 and B4 follow; the owner may overturn one before B4 starts

**Ready — the manual walk may start when**
- [ ] B2, B3, B4, FE1 and FE2 are landed and `seed-demo-data` runs
- [ ] A running stack serves the commit under test

**Done — G1 checks each line**
- [ ] Every P1 row has a passing test or, for TP-006, a recorded walk
- [ ] Each of AC1–AC17 has at least one passing test
- [ ] Every test under `Acceptance/TwoRoles/` passes, or is red under a dated `D<n>` with both readings
- [ ] TP-001–TP-005 pass
- [ ] J1–J5 are each recorded as walked (on which stack, which commit) or listed as unverified in `Status:`
- [ ] Every .NET test project, the frontend build, lint and full Vitest run, and the packages build,
      lint, tests and release pack are green locally; the one allowed red is `ExportTablesTests` (033 D47)
- [ ] ≥ 80% branch coverage over the plan's changed files in each stack
- [ ] `grep -rn "034: was Viewer" backend/tests` returns nothing
- [ ] TP-061–TP-063 exist and pass
- [ ] The telemetry smoke finds the spans B4 named
- [ ] No open blocker or major defect; each minor accepted by name
- [ ] Every §12 row is answered or listed in `Status:` as accepted on its default

## 12. Assumptions & open questions

| # | Question | Default the tasks follow | Who answers |
|---|---|---|---|
| OQ1 | `GET /role-assignments` returns only grants the caller may administer (`backend/src/Tcms.Identity/AdminDirectory.cs:172-187`): a Member gets `[]`, a Manager no company-wide rows. AC17 and AC9 need both, and no task changes the read | #assumption: `project:read` on a project reads its grants; company-wide grants are read by anyone on at least one project; writes stay as gated. B4 builds it | product owner |
| OQ2 | A removed member's grants are kept (`MembershipRemovalService.cs`). Counted as they stand, AC6 can be bypassed and AC7's "no Manager" never shows | #assumption: a removed member's grant is neither counted as a Manager nor listed; the row stays in the database | product owner |
| OQ3 | Today nobody can revoke the grant that lets them revoke (`RoleGrantService.cs:117-121`). How does that meet the last-Manager rule? | #assumption: sole Manager on themselves → `409 last-manager`. With another Manager present: `DELETE` stays `400` (contract text), `PATCH` to Member is `200` (contract lists no refusal). Only the first is tested | product owner |
| OQ4 | AC16 says "authored"; the rule refuses the person who **submitted** (`backend/src/Tcms.Project/ReviewPolicy.cs:61`) | #assumption: the existing rule stays; tests use one person as author and submitter | product owner |
| OQ5 | A removed person who returns gets old grants back, and a project invitation returns an old Manager grant unchanged, against "joins as Member" (AC5) and "on no project" (AC14) | not tested; AC5 and AC14 are tested with new people | product owner |
| OQ6 | Does a deactivated account, or an invited person, count as a Manager? | plan §3 counts direct grants, so an invited first Manager counts; deactivation is not tested | product owner |
| OQ7 | G1 walks J1–J5 "on the lab", which serves only `master` | walk the local stack; say which in the As built | plan owner |
| OQ8 | Supported browsers | one current desktop Chrome | product owner |
| OQ9 | S2 names `GET /permissions/{permission}/grantees` as its picker, which returns at most three display names and no id | FE2 builds the picker from `GET /users` and `GET /teams` | spec owner |
