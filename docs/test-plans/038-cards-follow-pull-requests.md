# Test Plan — Cards follow pull requests (038)

**Covers:** `docs/specs/2026-12-20-cards-follow-pull-requests-design.md` AC1–AC21 and journeys J1–J3
**Plan version:** 1 · 2026-12-21 (task TD1 of `docs/plans/implemented/038-cards-follow-pull-requests.md`)

## 1. Overview & references

A Manager connects each GitHub repository of a project once. GitHub then calls the product (never the other
way round): a signed `pull_request` webhook is checked, written to the outbox as
`integration.pull_request_changed`, and the tracker links the issue and moves its card through the one status
mover: **In review** when a delivering pull request opens, **In release** (the issue's stack's open release)
when it merges. A merge that cannot reach a release leaves the card where it is with a mark that says what a
person has to do. The issue lists its pull requests and offers a branch name that makes the link automatic.

The headline risk is a card that moves when it should not, or does not when it should, with nobody noticing.
Four ways: a forged or misrouted delivery moves a card (the route takes no session, its signature is its only
credential, and the company is found through an instance-level table); a replayed, reordered or concurrent
delivery undoes a person's move or completes an issue twice or never; a merge lands an issue in the wrong
release, a frozen one, or in Done outside any release; a mark that no path clears. The second risk is the
secret: shown once, never read again, never in an audit row, a log line, a span, an export or the SPA's query
cache. The third is what no test in this repository can show: that GitHub reaches an instance at all (H1).

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC21, journeys J1–J3, screens S1–S3, endpoint map, error table, change table, **Complete** rules, data model | the spec above | documented |
| The four effect lists, the event payload, refusals, branch name, D3–D5 | plan 038 §2, §4, Decisions | documented |
| The contract as C1 and B1 left it (`GithubConnection*`, `IssuePullRequest`, `MergeWaitingReason`, `mergeWaiting`, `branchName`) | `docs/specs/openapi.yaml`, plan C1 and B1 As built | documented |
| What exists today: harness, seeds, stubs, the 037 board seams this feature reuses | code at `a66201ce`, cited in §7 | #observed |
| Defaults where the spec is silent or two readings exist | §12 | #assumption |

No `docs/business-model/` area covers tracker issues, boards, releases or integrations inbound, so
cross-feature rows come from the spec, plans 036 and 037 and the code. The spec's `## Testing` says "unit
tests cover the reference parser, the signature check and the rules table"; the plan binds those to B2
(`PullRequestReferencesTests`, `GitHubSignatureTests`) and B3 (`PullRequestRulesTests`), recorded here as
TP-031–TP-035 and TP-116–TP-121.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/038-cards-follow-pull-requests-983c87`, planned against `a66201ce` (C1 and B1 landed; plan 037 landed). G1 records the commit it ran | detected: `git log` |
| Contract | `docs/specs/openapi.yaml`, `info.version` `0.1.0-mock`, as C1 left it | detected: `docs/specs/openapi.yaml:4` |
| Database schema | `V23__pull_requests.sql` (`github_connection`, `github_hook_lookup`, `issue_pull_request`, `issue.merge_waiting`); `V22` is the last before it | detected: `backend/db/migrations/` |
| Spec | 2026-12-20 (sha256 `ad4370b510a9`) | detected |
| Operations answering `501` today | `listGithubConnections`, `connectGithub`, `disconnectGithub`, `receiveGithubDelivery`; issues serve `pullRequests` `[]`, `mergeWaiting` null, `branchName` the key lower-cased | detected: plan B1 As built, D7 |
| GitHub webhook payload | no API version exists; only the fields the spec names are read | stated: spec `## Integrations` X1 |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Database | `postgres:17` | detected: `Harness/PostgresFixture.cs`. RLS (forced), the instance-level lookup table, `CHECK`s and cascades have no in-memory substitute |
| Component tests | jsdom `^28.1.0`, Vitest `^4.1.11`, `@testing-library/react` `^16.3.2` | detected: `frontend/package.json:71`, `:76`, `:64` |
| Package tests | Vitest `^4.1.11`, Node 22 | detected: `packages/package.json:22` |
| Manual walk (G1) | one current desktop Chrome on the local stack (`docker compose up --build`, `seed-demo-data`), with `scripts/github-hook/send.py` standing in for GitHub | #assumption; the supported-browser matrix is `[TBD — product owner]` (OQ14) |
| Real delivery (H1) | github.com and one instance reachable over public HTTPS | stated: spec `## Integrations`; GitHub Enterprise Server is deferred (OQ24) |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md`, "Run the gates locally" |

Mobile, other locales and screen sizes are not in the matrix: the feature adds a dialog, a panel, a banner and
a card mark to existing layouts.

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 | detected: `backend/global.json` (sha256 `d0f5d4db736c`) |
| NUnit · RestSharp · Testcontainers.PostgreSql · Mvc.Testing · TimeProvider.Testing | 4.6.1 · 114.1.0 · 4.17.0 · 10.0.16 · 11.1.0 | detected: `backend/Directory.Packages.props` (sha256 `70bbcec95f01`) |
| Node | v22.23.4 on the planning machine | detected: `node -v` |

## 3. Scope

Every testable item is in exactly one of in, out or deferred.

| # | Item | Where | Why |
|---|---|---|---|
| S1 | AC1 connect, secret shown once, Connected after the test delivery | **in** | API (TP-001–003), dialog (TP-132–135), J1 |
| S2 | AC2 Manager-only; secret unreadable | **in** | API, audit, database |
| S3 | AC3 signature, unknown address, rotation, disconnect | **in** | the highest-risk surface |
| S4 | AC4, AC5 opening, draft, ready, back to draft | **in** | API, rules unit |
| S5 | AC6, AC12, AC13, AC17 merge: default branch, other branch, stack choice, cut release | **in** | API, rules unit |
| S6 | AC7, AC8 naming: mention, revert, several issues, epic, other project | **in** | parser unit, API |
| S7 | AC9, AC10, AC11, AC19 several pull requests, close, reopen, edit, repeat, order, fork | **in** | API, rules unit |
| S8 | AC14, AC15, AC16 the waiting mark and every path that clears it | **in** | API, banner, card |
| S9 | AC18 the panel, audit with no actor | **in** | API, panel |
| S10 | AC20 branch name; CLI and MCP output | **in** | unit, API, package, component |
| S11 | AC21 isolation between projects and companies | **in** | API, two companies and two projects |
| S12 | The error table: `404`, `401`, `413`, `415`, `400`, `202`, `200` | **in** | one row per answer |
| S13 | Outbox hand-off: card moves on dispatch, not in the request; retry applies once | **in** | architecture claim of the spec |
| S14 | Cross-feature: 036 stacks and releases, 037 mover, board card, `issue_fact`, audit, export, demo data | **in** | the mover is shared |
| S15 | Telemetry: the two spans, two counters, no sensitive attribute | **in** | plan §4 |
| S16 | That GitHub reaches an instance; a real delivery moves a real card | **in** | H1 only, never a fake |
| S17 | Other git hosts (GitLab, Bitbucket, Azure Repos) | out | system plan D8; the receiver is GitHub-shaped |
| S18 | Reading code, diffs, commits or review comments; writing anything back to GitHub | out | the product calls nothing |
| S19 | A notification or home-feed entry for a waiting merge | out | F14 |
| S20 | GitHub App, polling GitHub, a stored token | out | passed over in the spec's architecture |
| S21 | Connecting a repository from the CLI or MCP | out | plan T1: not in T1 |
| S22 | Browser end-to-end suite | deferred | plan D4: no browser harness exists; J1–J3 are RTL tests plus G1's walk. Revisit when one lands |
| S23 | Security testing of the public route beyond the signature rows (replay window, timing, header smuggling, TLS, proxy) | deferred | no task in plan 038 runs `qa-security`; the route is the first anonymous write surface (OQ16) |
| S24 | Load: 10-second GitHub budget, bursts of deliveries | deferred | the spec states tens of events a day per repository; one lookup, one HMAC, one insert. TP-018 pins the 5 MB cap only |
| S25 | GitHub Enterprise Server payload and header variants; organisation-level webhooks | deferred | same headers by design; no instance to test on (OQ21, OQ24) |
| S26 | `CHECK` literals and cascade shapes of `V23` | out | owned by B1's gate and `SchemaModelTests` (EF against the migrated database); behaviour that depends on a cascade is a row here (TP-007, TP-009) |
| S27 | The contract file's own shape | out | `Tcms.ContractTests`, `Tcms.ContractGen.Tests`, `contractPairing`, `shapesContract` (existing, TP-159) |

## 4. Risks driving the plan

Likelihood × impact, ranked. The rows in §10 carry the priority this ranking gives them.

| # | Risk | L | I | Pyramid tilt | Rows |
|---|---|---|---|---|---|
| R1 | A delivery moves an issue of another project or company: two companies hold the same project key, or a delivery names another project's key | M | **H** | API with two companies and two projects (the trap); RLS backstop | TP-026–029 |
| R2 | A forged, replayed or misrouted delivery is accepted: the route is anonymous; the old secret works after rotation; a disconnected address still answers; the body is read before the signature | M | **H** | unit on the signature, API on every refusal | TP-011–016, TP-116–118 |
| R3 | Automation undoes a person's move or takes a Done issue back; a repeated, older or concurrent delivery changes a card | **H** | **H** | state table at unit, API on repeats, order and a race | TP-074, TP-078–082, TP-092–093 |
| R4 | A merge ends in the wrong place: another stack's release, a cut or closed release changed, Done outside any release, or the stack silently retagged | M | **H** | decision table on **Complete**, API through 036's seeds | TP-052–062, TP-066 |
| R5 | Several pull requests: the issue completes on the first merge, never completes (two concurrent "last" merges each see the other open), or completes twice | M | **H** | state table, API, a two-worker race | TP-068–073, TP-091–092 |
| R6 | The secret leaks: shown more than once, in an audit row, a span, a log line, an export, a query key, a toast | M | H | API + database, component, telemetry smoke | TP-005, TP-110, TP-133, TP-157–158 |
| R7 | Reference misreading: `ACME-1` inside `ACME-1245`, a mention that moves a card, a revert that moves a card, a branch name that delivers a second issue | **H** | M | parser unit, one API row per meaning | TP-031–040, TP-043 |
| R8 | The waiting mark goes stale or never shows: no path clears it, or a card needs a person and nothing says so | M | M | API per clearing path, banner and card components | TP-094–108 |
| R9 | A fork or a stranger moves cards; a fork holds a real merge back | M | H | API | TP-089–091 |
| R10 | The handler fails and the event is lost, or retried and applied twice | M | M | outbox seam, unit idempotence | TP-084, TP-085 |
| R11 | The history lies: automation recorded with a person as actor, or a wait with no record | M | M | API on the audit trail | TP-104, TP-110, TP-156 |
| R12 | GitHub cannot reach the instance (LAN-only, proxy drops the route or the body size) | **H** on a LAN | M | none in the repository can show it | TP-152–154 |
| R13 | Contract drift between the spec, `openapi.yaml`, the generated copies and the server | L | M | existing contract suites | TP-159 |
| R14 | An external title or login is rendered or printed as markup or as an instruction (SPA, CLI, MCP) | M | M | component and package rows | TP-112, TP-126, TP-141 |

## 5. Test approach

| Level | What it proves | Rows |
|---|---|---|
| Unit (`be-dotnet`, B2 and B3) | the parser, the signature check, the rules tables, the branch name, the payload-to-state mapping | TP-031–035, TP-116–121 |
| API acceptance (`qa-api-dotnet`, Q1) | every server-visible outcome of AC1–AC21 over HTTP: signed payloads posted, the outbox drained, the card, the release, the mark, the audit trail read back | most of §10 |
| Component and journey (`fe-react`, FE1) | S1–S3, the dialog, the panel, the banner, the mark; J1–J3 as RTL journey tests over `fetch` doubles checked against `openapi.yaml` | TP-129–146 |
| Package (`tooling-engineer`, T1) | `tcms issue show`, `board show`, `tcms_read_issue`, `tcms_read_board` | TP-122–128 |
| Manual walk (`fe-react`, G1) | J1–J3 on the local stack with the sender script; the telemetry smoke | TP-147–151, TP-157 |
| Human (H1) | one real delivery from a real repository moves a real card | TP-152–154 |

Techniques at inventory altitude: **state table** over (change × status × other pull requests × fork) for the
change table; **decision table** over **Complete** (stack source × review-to-close × assignee × move allowed ×
release state); **equivalence + BVA** for naming, signatures, sizes, lengths; **actor × operation table** for
permissions; **pairwise comparison with a person's move** as the oracle for the cross-feature rows (the
automation path must leave the same marks, stamps and release as the same move made by a person); **race** for
the two-last-merges case.

Principles:

- Cards move on **dispatch**. Q1 posts a delivery, asserts `202` and that nothing moved, drains the outbox, then
  asserts the card. A test never asserts a move in the same step as the post (TP-024).
- The expected value of every figure is the **literal of the staged inputs** (release counts, statuses, ids),
  never computed by test code.
- A refusal row asserts the status first, then "nothing changed", or it passes vacuously on the `501` stub.
- **No fake claims GitHub reaches the instance.** The sender script and Q1 post signed payloads at the product; that
  proves the product's half. The other half is H1.
- AC21 is planned with **two companies and two projects**, not one: a same-key twin in the second company, and a
  second project in the first (TP-026–028).

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit + Testcontainers Postgres 17: `TcmsAppFactory`, `ApiClient`, `ApiTest`, `Seed` | `backend/tests/Tcms.IntegrationTests/Acceptance/PullRequests/` (new, plan D3) | detected: `Harness/`; folder new |
| Backend unit | NUnit | `backend/tests/Tcms.Integration.UnitTests/GitHub/` (new, B2), `backend/tests/Tcms.Tracker.UnitTests/PullRequests/` (new, B3), `Tcms.Server.UnitTests/Seeding/DemoBoardSeederTests.cs` | detected projects; folders new |
| Component and journey | Vitest + RTL over `fetch` doubles checked against `openapi.yaml` | beside each component: `frontend/src/features/{settings,tracker,board}/` | detected: `frontend/src/test/` |
| Package | Vitest | `packages/cli/src/main.test.ts`, `packages/mcp/src/reads.test.ts` | detected (see OQ19: the plan's gate names a CLI file that does not exist) |
| Telemetry smoke | shell | `deploy/local/smoke.sh` (`span:<name>`, `SMOKE_SPANS`) | detected |
| Sample sender | Python 3 | `scripts/github-hook/send.py` (new, B2; `scripts/` holds only `publish-public/` today) | proposed: B2's deliverable |
| Manual walk, real delivery | a browser, a real repository | — | stated: plan D4, D10 |

The suite's tracing convention is `[Test, Category("AC11"), Category("TP-009"), Category("TC-…")]`
(`Acceptance/TwoRoles/CredentialReachTests.cs:30`); Q1 follows it with this plan's `TP-` ids.

Every gate runs locally with Docker running (plan §4, D2). Q1's gate is
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.PullRequests."`.

What Q1 builds on, read this session:

- **A host and a clock.** `TcmsAppFactory` has a shared `FakeTimeProvider` (`Harness/TcmsAppFactory.cs:24`),
  `WithSettings` (`:65`), `SessionFor` (`:85`), a per-host `Tcms:Integration:SecretKey` (`:44`, `:101`) and
  `Tcms:Invitation:BaseUrl` (`InvitationBaseUrl` `:78`, set `:103`): the hook address a test asserts is
  `http://localhost:5173/api/v1/hooks/github/{id}`. The clock never advances, so instants written twice are
  equal: a test that needs "older" and "newer" payload `updated_at` sets them in the payload, which it owns.
- **Draining the outbox.** `OutboxBinding.DispatchDueAsync(scope, ct)` runs one dispatcher pass for the scope's
  company (`Harness/OutboxBinding.cs`), `OutboxFlow.DispatchAsync(company, ct)` wraps it per company
  (`Harness/OutboxFlow.cs`), and `TrackerEventDelivery.DeliverAsync` drains and returns row statuses
  (`Harness/TrackerEventDelivery.cs:13`). Plan D3 names `OutboxDispatcherService.RunOnceAsync`
  (`backend/src/Tcms.Tenancy/Outbox/OutboxDispatcherService.cs:29`: one pass over **every** company through
  `CompanyJobScope`), which no harness file calls today. Q1's helper resolves the hosted service and calls it;
  the isolation rows (TP-026–028) need the all-companies pass because the handler must enter each message's company.
- **Personas.** `BoardSeeder`/`BoardWorld` (Acme Yard project with a Manager, Member, Peer, a no-grant user, CI
  credential; an Umbra company), `BoardTest.MemberAssistantAsync` (`Acceptance/Board/BoardTest.cs:42`),
  `Seed.TrackerCompanyAsync/TrackerProjectAsync/TrackerMemberAsync`; CI `ApiTokens.IssueForCiAsync`
  (`Harness/Clients/ApiTokenClient.cs:31`).
- **Stacks, releases, statuses.** `BoardStage.ProjectAsync(prefix, ProjectShape.Yard|Solo|Bare|Cold)`
  (`Acceptance/Board/BoardStage.cs:61`): Yard is two active stacks, Solo one, Bare none, Cold a cut and a closed
  release; `CardAsync` (`:167`), `FrozenCardAsync(project, role, title, closed)` (`:191`), `PutInStatusAsync`
  (`:213`), `RemoveMoveAsync` (`:236`), `AddWontDoAsync` (`:244`), `ReviewToCloseAsync` (`:263`), `StackRowAsync` (`:283`);
  `Seed.RepositoryRowAsync(company, project, name, stackId, ct)` (`Harness/Seed.Stack.cs:77`, default branch `main`).
- **Reads.** `IssueClient.GetAsync` (`Harness/Clients/IssueClient.cs:86`), `BoardClient.CardsAsync`,
  `BoardProbe.MarksAsync`, `StatusIdOfRoleAsync`, `ActionsAboutAsync`, `ChangesOfAsync`, `IncludedInAsync`,
  `PendingIssuesChangedAsync` (`Harness/BoardProbe.cs:29`–`:124`), `StackProbe`, `AuditEventClient.ProjectTrailAsync`
  (`Harness/Clients/AuditEventClient.cs:27`; `AuditRow.ActorUserId`, `ActorTokenId`, `Harness/AuditRow.cs:8`).

To build in Q1 (each is a `new` seam in the rows below): `GithubConnectionClient` (list, connect, disconnect, raw
and typed; copy `Harness/Clients/ProjectRepositoryClient.cs`); a **delivery helper** that builds a
`pull_request` payload from a record (action, number, title, head and base branch, head and base repository,
draft, merged, state, author, body, `updated_at`), signs it with HMAC-SHA256 over the raw bytes, posts it with the
two headers, and drains; a **probe** over `github_connection`, `github_hook_lookup`, `issue_pull_request`
(`merge_held`, `github_updated_at`) and the outbox payload (superuser or owner with the company GUC, as
`BoardProbe`); a **same-key twin** of the Yard project in Umbra; a two-worker dispatch for TP-092.

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Release effect through a person's move, include, exclude | `Acceptance/Board/ReleaseMoveTests.cs`, `BoardStage.cs`, `BoardMoves.cs` | reusable: the oracle for the pairwise rows (TP-048, TP-099, TP-106) |
| Review-to-close guard on the board and include | `Acceptance/Board/CloseGuardBoardTests.cs`, `Harness/CloseGuardFlow.cs`, `BoardStage.ReviewToCloseAsync` | reusable for the wait and the second person's fix |
| Stacks and releases past the API (cut, closed, archived stack, repository with a stack) | `Harness/Seed.Stack.cs`, `Acceptance/Stacks/StacksSeeder.cs` | reusable |
| Personas incl. assistants and CI credentials | `Acceptance/TwoRoles/TwoRolesTest.cs`, `Acceptance/Board/BoardSeeder.cs` | reusable |
| Repository CRUD client | `Harness/Clients/ProjectRepositoryClient.cs` | reusable; has no connection operations |
| Audit trail read | `Harness/Clients/AuditEventClient.cs`, `Harness/AuditRow.cs` | reusable |
| Outbox drain | `Harness/OutboxBinding.cs`, `OutboxFlow.cs`, `TrackerEventDelivery.cs`, `OutboxProbe.cs` | reusable; not the all-companies pass D3 names |
| Public-route list | `backend/tests/Tcms.Auth.UnitTests/AuthSurfaceTests.cs:16` | reusable (B1 added the case) |
| Export coverage | `Provisioning/ExportTablesTests.cs`, `ExportRedactionSweepTests.cs` | reusable (B1 extended) |
| Web doubles and factories | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient,permissions}.ts*` | reusable; C1 added `anIssuePullRequest`, `aGithubConnection`, `aGithubConnectionSecret` (plan C1 As built) |
| Package fixtures and conformance | `packages/client/src/test/fixtures.ts`, `shapesContract.test.ts`, `cli/src/writeConformance.test.ts`, `mcp/src/writeConformance.test.ts` | reusable; C1 added `issuePullRequest`, `githubConnection`, `githubConnectionSecret` |
| CI lane | `.github/workflows/ci.yml`, `tests.yml` | integration tests only nightly; web CI runs the smoke set (excludes `features/**`) |

Already covered (read this session):

| Feature surface | Existing test | Evidence (file:line) |
|---|---|---|
| The release effect: a card moved into In release joins its stack's open release; an issue with no stack takes the only active stack; Done with several stacks and none named stays without a release; an archived stack includes nothing; a cut or closed release is never changed; include and exclude | `ReleaseMoveTests` | `backend/tests/Tcms.IntegrationTests/Acceptance/Board/ReleaseMoveTests.cs:17`, `:163`, `:202`, `:239`, `:102`, `:123`, `:142`, `:294`, `:387` (partial: every one is a **person's** move; none is automation, none sets a mark) |
| Include on already-Done work with no release; include refused `422` for no stack, for an epic, for a frozen release; `409` when the workflow forbids the move | `ReleaseMoveTests` | `…/ReleaseMoveTests.cs:312`, `:351`, `:369`, `:387`, `:331` (the person's path TP-099 compares against) |
| Move into the facts and the history after the outbox delivers; two people moving one card at once include once | `ReleaseMoveTests` | `…/ReleaseMoveTests.cs:463`, `:516` (the race pattern TP-092 copies) |
| The review-to-close guard refuses the assignee on the board move, the transition, include; their assistant; lets a second person | `CloseGuardBoardTests` | `…/Acceptance/Board/CloseGuardBoardTests.cs:15`, `:37`, `:58`, `:80`, `:101`, `:121` (partial: no pull request path, no mark) |
| Block marks an issue and leaves its status | `BlockTests` | `…/Acceptance/Board/BlockTests.cs:18` (the interplay with a merge is TP-110) |
| A Manager's assistant does Member work, a CI credential and a Member are refused Manager work | `CredentialReachTests` | `…/Acceptance/TwoRoles/CredentialReachTests.cs:30`, `:36`, `:277` (pattern; no repository operation) |
| `/api/v1/hooks/github/<id>` is public; `/api/v1/hooks/githubx` is not | `AuthSurfaceTests` | `backend/tests/Tcms.Auth.UnitTests/AuthSurfaceTests.cs:16`, `:17` |
| New company-owned tables move the policy and table counts deliberately | `SchemaConventionTests` | `backend/tests/Tcms.IntegrationTests/Schema/SchemaConventionTests.cs:109` (counts only; no behaviour) |
| Export walks every table; the secret is dropped; the lookup is excluded | `ExportTablesTests`, `ExportRedactionSweepTests` | `backend/tests/Tcms.IntegrationTests/Provisioning/ExportTablesTests.cs`, `ExportRedactionSweepTests.cs` (B1's gate ran them green, plan B1 As built; not re-run this session) |
| Repository list, add, edit with a stack, delete | `ProjectRepositoryClient`, `RepositoriesSettingsPage.test.tsx` | `…/Harness/Clients/ProjectRepositoryClient.cs:13`–`:81`; `frontend/src/features/settings/RepositoriesSettingsPage.test.tsx:64`, `:130`, `:163` (partial: nothing about GitHub) |
| The hand-reported `prUrl` links out, and only when one came back | `TaskPanels.test.tsx` | `frontend/src/features/tracker/TaskPanels.test.tsx:105` (the panel TP-138 extends) |
| Issue page: the transition menu, Blocked | `IssueDetailPage.test.tsx` | `frontend/src/features/tracker/IssueDetailPage.test.tsx:227`, `:323` |
| Card face | `BoardCardFace.test.tsx` | `frontend/src/features/board/BoardCardFace.test.tsx:66` |
| CLI `issue show` and `board show`; MCP `tcms_read_issue`, `tcms_read_board` | `main.test.ts`, `reads.test.ts` | `packages/cli/src/main.test.ts:435`, `:990`, `:1027`; `packages/mcp/src/reads.test.ts:299`, `:450` |
| Demo data walks an issue through the board | `DemoBoardSeederTests` | `backend/tests/Tcms.Server.UnitTests/Seeding/DemoBoardSeederTests.cs` (037; no pull requests) |

Uncovered (searched `backend/tests/Tcms.IntegrationTests/**`, `backend/tests/Tcms.*.UnitTests/**`,
`frontend/src/**/*.test.*`, `packages/*/src/**/*.test.ts` for `github`, `pull_request`, `pullRequest`,
`mergeWaiting`, `merge_waiting`, `branchName`, `hooks/github`, `X-Hub-Signature`; only the C1 fixture factories
and B1's `AuthSurfaceTests`, `SchemaConventionTests` and registration-count hits exist): connecting,
rotating and disconnecting; any delivery; the signature; the naming rules; every change and **Complete** rule;
the mark; the panel, the banner, the card mark; the CLI and MCP lines; the sender script. `scripts/github-hook/`
does not exist; no Playwright or browser e2e config exists (searched `playwright.config.*`, `e2e/`).

## 8. Environments & test data

| Environment | Purpose | Access / accounts | External deps |
|---|---|---|---|
| Testcontainers, in-process host | API acceptance | personas seeded per fixture | none |
| jsdom | RTL | `fetch` doubles | none |
| Node | package tests | stubbed `fetch` | none |
| Local stack | G1's walk and the telemetry smoke | `seed-demo-data` accounts (the script prints the addresses and the shared password); `scripts/github-hook/send.py` | Docker, Postgres, Keycloak |
| A reachable instance and a repository | H1 | a Manager and the repository's GitHub admin | github.com, public HTTPS, the reverse-proxy route and 5 MB body (routed to `devops-engineer` in the spec) |

Test data: each fixture seeds its own companies and projects. Acme's **Yard** project (`Backend` 1.1.0,
`Frontend` 2.0.0, two active stacks) and **Solo** (`Main` alone), **Bare** (none), **Cold** (a cut `1.0.0`, a
closed `3.0.0`) come from `BoardStage`; Umbra holds a project with the **same key** as an Acme project. Keys are
literals chosen for the boundary: `ACME-124`, `ACME-1245` (a longer number), `XACME-124` (a longer word),
`acme-124` (case). Sizes: 5 242 879, 5 242 880 and 5 242 881 bytes. Branch names and titles around 60 characters
(59, 60, 61). Titles at 500 and 501 characters, URLs at 2000 and 2001. `updated_at` one second before, equal to
and one second after the stored one. Counts are asserted as the literals of the staged issues. A cut or closed
release is inserted by SQL; a repository's default branch is set to a name that is not `main` (`develop`) so the
test can tell the product's value from the payload's.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Test cases | `qa-test-case-designer` (TD2) | `docs/test-cases/038-cards-follow-pull-requests.md` |
| API acceptance tests | `qa-api-dotnet` (Q1) | `backend/tests/Tcms.IntegrationTests/Acceptance/PullRequests/` |
| Unit tests | `be-dotnet` (B2, B3) | `backend/tests/Tcms.Integration.UnitTests/GitHub/`, `backend/tests/Tcms.Tracker.UnitTests/PullRequests/` |
| CLI and MCP tests | `tooling-engineer` (T1) | `packages/cli/src/main.test.ts`, `packages/mcp/src/reads.test.ts` |
| RTL and journey tests | `fe-react` (FE1) | `frontend/src/features/{settings,tracker,board}/` |
| Sample sender | `be-dotnet` (B2) | `scripts/github-hook/send.py` |
| Walk record, unverified list, coverage figures | `fe-react` (G1) | the plan's As built and `Status:` |
| Real-delivery record | the human (H1) | H1's `As built` |

## 10. Scenarios

Columns: **Layer** is one of journey · rule · state · data · interaction · temporal · concurrency · field.
**Level** is API (acceptance over HTTP), unit, component (RTL), package, manual, human. **Pri** P1 blocker,
P2 major, P3 minor. **Stamp** is `existing` (`file:line`), `extend` (the seam exists, the scenario does not) or
`new` (the seam must be built). **Executor** names the agent or the task that owns the row.

### 10.1 Connecting a repository (`GitHubConnectionTests`) — AC1, AC2

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-001 | A Manager connects a repository: `201` with `connection` and `secret`; `hookUrl` is `<Tcms:Invitation:BaseUrl>/api/v1/hooks/github/{connection id}`; `lastDeliveryAt` and `lastRefusedAt` null, `fullName` null | rule | API | equivalence | P1 | new (client: copy `ProjectRepositoryClient.cs`) | qa-api-dotnet | AC1 |
| TP-002 | Connecting again: `200`, the address unchanged, a **different** secret of 32 random bytes (representation per OQ2); the old secret no longer verifies (the delivery is TP-015) | state | API | state transition | P1 | new | qa-api-dotnet | AC1, AC3 |
| TP-003 | GitHub's `ping`, signed with the secret, answers `200`; the list then shows `lastDeliveryAt` = the instant and `fullName` from the payload; an unsigned ping is `401` and leaves both null | journey | API | equivalence (2) | P1 | new | qa-api-dotnet | AC1 |
| TP-004 | Permissions, actor × operation (list, connect, new secret, disconnect): Manager allowed; Member, a Manager's assistant, a Member's assistant, a CI credential, a user with no grant are refused (`403`, or `404` where the project is invisible, asserted per the contract); anonymous `401`; a Manager of another company `404` | rule | API | decision table (7 actors × 4 operations) | P1 | extend (`Acceptance/TwoRoles/CredentialReachTests.cs:30`, `:277`; `BoardSeeder` assistants, CI `ApiTokenClient.cs:31`) | qa-api-dotnet | AC2 |
| TP-005 | The secret cannot be read again: no list, repository or issue body carries a `secret` member (names read with `ServedJson`); the stored `github_connection.secret` is not the plaintext and differs after rotation; the audit rows `repository.github_connected` and `repository.github_secret_rotated` name the Manager and contain neither secret | data | API | equivalence | P1 | new (probe) | qa-api-dotnet | AC2 |
| TP-006 | Connect on a repository of another project of the same company, of another company, and an unknown id: `404` each, nothing created | rule | API | equivalence (3) | P1 | new | qa-api-dotnet | AC2 |
| TP-007 | Disconnect: `204`, repeated `204`; the lookup row is gone; a delivery to the old address is `404` (TP-016); pull requests already linked stay listed on their issues unchanged (plan D9) | state | API | state transition | P1 | new | qa-api-dotnet | AC3, AC18 |
| TP-008 | Two repositories of one project: two connections, two hook ids, two secrets; the list returns both; repository A's secret on repository B's address is `401` | data | API | equivalence | P2 | new | qa-api-dotnet | AC1, AC3 |
| TP-009 | Deleting a repository removes its connection and lookup row (cascade); its address answers `404`; issues keep the links | state | API | state transition | P2 | extend (`ProjectRepositoryClient.cs:81`) | qa-api-dotnet | AC3 |
| TP-010 | The connection list is unpaged, empty for a project with none, and only lists connected repositories | field | API | equivalence (2) | P3 | new | qa-api-dotnet | AC1 |

### 10.2 The delivery receiver (`DeliverySignatureTests`) — AC3, AC21, the error table

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-011 | Unknown hook id (a random GUID, a non-GUID segment): `404`, even when the body is malformed and unsigned (nothing is read); no `lastRefusedAt` anywhere | rule | API | equivalence (2) | P1 | new (delivery helper) | qa-api-dotnet | AC3 |
| TP-012 | Missing `X-Hub-Signature-256`: `401`, bodiless; `lastRefusedAt` = the clock instant; no outbox row, no link, no move | rule | API | equivalence | P1 | new | qa-api-dotnet | AC3 |
| TP-013 | Signature defects, each `401` with the same effects: HMAC under another secret; right secret over an altered body; no `sha256=` prefix; only the legacy `X-Hub-Signature` (sha1); non-hex; too short; too long; the right MAC in upper-case hex (OQ22) | field | API | equivalence (8) | P1 | new | qa-api-dotnet | AC3 |
| TP-014 | `lastRefusedAt` and `lastDeliveryAt` are independent: a refusal leaves `lastDeliveryAt`; a later good delivery moves only `lastDeliveryAt`; both are what S1 compares to say "refused, newer" | data | API | state transition | P2 | new | qa-api-dotnet | AC1, AC3 |
| TP-015 | After a new secret: a delivery signed with the **old** secret is `401` and changes nothing; the new secret's delivery is accepted | state | API | state transition | P1 | new | qa-api-dotnet | AC3 |
| TP-016 | After a disconnect: the old address answers `404` even for a correctly signed body; a reconnect gives a **new** address, the old stays dead | state | API | state transition | P1 | new | qa-api-dotnet | AC3 |
| TP-017 | `200` for `ping`; `202` for the six accepted actions (`opened`, `reopened`, `edited`, `ready_for_review`, `converted_to_draft`, `closed`), one outbox row `integration.pull_request_changed` each, whose payload equals the posted fixture's literals: `projectId`, `repositoryId`, `repository`, `number`, `url`, `title`, `baseBranch`, `intoDefaultBranch`, `fromFork`, `authorLogin`, `state`, `updatedAt`, `references[{issueKey, delivers}]`; the description text is **not** in the payload | data | API | equivalence (6) | P1 | new (outbox payload probe; copy `OutboxProbe.cs`) | qa-api-dotnet | AC3, AC4 |
| TP-018 | Body size at the cap, signed: 5 242 879 and 5 242 880 bytes accepted, 5 242 881 bytes `413` and nothing recorded | field | API | BVA 3-value | P2 | new | qa-api-dotnet | AC3 |
| TP-019 | Content type: `application/json` and `application/json; charset=utf-8` accepted; `application/x-www-form-urlencoded` (GitHub's other option) and no content type `415` | field | API | equivalence (4) | P2 | new | qa-api-dotnet | AC1 |
| TP-020 | `400` for a signed body that is not JSON, or JSON that is not an object, or a `pull_request` event missing each field the receiver reads (`action`, `number`, `html_url`, `title`, `base.ref`, `head.ref`, `head.repo`/`base.repo`, `user.login`, `draft`, `merged`, `updated_at`, `repository.full_name`): one case per field, each leaves nothing recorded; `body: null` (no description) is **accepted** | field | API | equivalence + error guessing (14) | P1 | new | qa-api-dotnet | AC3 |
| TP-021 | Ignored with `202` and no outbox row: events `push`, `issues`, `pull_request_review`; actions `labeled`, `synchronize`, `assigned`, `review_requested`, `locked`; any delivery for an archived project | rule | API | equivalence (3 + 5 + 1) | P2 | new | qa-api-dotnet | AC3 |
| TP-022 | Payload to state: `open`+draft → DRAFT, `open` → OPEN, `closed` not merged → CLOSED, `closed` merged → MERGED, read back as the issue's pull request `state` after the drain | rule | API | decision table (4) | P1 | new | qa-api-dotnet | AC4, AC5, AC6 |
| TP-023 | `fromFork` is true exactly when the head repository is not the base repository; a deleted fork (`head.repo` null) is a delivery, not a `400` (OQ9) | field | API | equivalence (3) | P2 | new | qa-api-dotnet | AC19 |
| TP-024 | The request does not move the card: after `202` and **before** the drain the issue is unchanged and no link exists; after one drain the card moved. (The spec passed over "move inside the request".) | temporal | API | before/after | P1 | new | qa-api-dotnet | AC4 |
| TP-025 | The route needs no session: a delivery with a garbage `Authorization: Bearer` is judged on its signature alone; `/api/v1/hooks/githubx` stays closed | interaction | API + unit | equivalence (2) | P2 | existing `AuthSurfaceTests.cs:16`, `:17` (the bearer half: new) | qa-api-dotnet | AC3 |
| TP-026 | **Two companies.** Acme's Yard project and an Umbra project hold the **same key** and each an issue `YRD-1`, each repository connected: Acme's signed delivery naming `YRD-1` moves Acme's `YRD-1` only; Umbra's moves Umbra's only; an Umbra-secret delivery on Acme's address is `401`; both drained by the all-companies pass | journey | API | equivalence (3) | P1 | new (same-key twin in Umbra; `BoardSeeder.cs` has Umbra with a different key) | qa-api-dotnet | AC21 |
| TP-027 | **Two projects, one company.** Project A's delivery names `A-1` and `B-1` (B another project's key, with a real issue): `A-1` moves and lists the pull request; `B-1` is unchanged and lists nothing | journey | API | equivalence | P1 | new | qa-api-dotnet | AC21, AC8 |
| TP-028 | Two projects share one repository (same name, two connections): each address moves only its own project's issues for the same pull request; each project's issue lists its own link | interaction | API | equivalence | P2 | new | qa-api-dotnet | AC21 |
| TP-029 | The RLS backstop: a session of another company reads none of the connection or link rows; `github_hook_lookup` holds only `hook_id` and `company_id`; the table counts are the deliberate ones | data | API + SQL | catalogue sweep | P2 | existing partial `Schema/SchemaConventionTests.cs:109` (counts); behaviour: new | qa-api-dotnet | AC21 |
| TP-030 | A repository renamed on GitHub: the next delivery updates the connection's `fullName`; links already stored keep the repository name they were stored with, and the new link shows the new one | data | API | state transition | P3 | new | qa-api-dotnet | AC1, AC18 |

### 10.3 How a pull request names its issue — AC4, AC7, AC8, AC20

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-031 | A key delivers from the **title** and from the **head branch**, in any case (`ACME-124`, `acme-124`); the same key in both is one link | rule | unit | equivalence (3) | P1 | new | be-dotnet (B2) | AC4 |
| TP-032 | The description delivers right after each of the nine closing words (`close`, `closes`, `closed`, `fix`, `fixes`, `fixed`, `resolve`, `resolves`, `resolved`), with and without `:`, any case; a description key after another word, or with a comma list, only **mentions** (OQ7) | rule | unit | decision table (where × word) → 9 × 2 + 3 | P1 | new (`PullRequestReferencesTests`) | be-dotnet (B2) | AC4, AC7 |
| TP-033 | Word boundary: `ACME-124` inside `XACME-124`, `ACME-1245`, `ACME-124x`, `_ACME-124` is not a reference (or is a different key); `(ACME-124)`, `[ACME-124]`, `ACME-124.` , start and end of string, and `ACME-124-fix-login` in a branch are | field | unit | BVA on the delimiters (9) | P1 | new | be-dotnet (B2) | AC4 |
| TP-034 | Title starting `Revert "`: every reference, title, branch or description, **mentions**; a title that merely contains `Revert` does not | rule | unit | equivalence (3) | P1 | new | be-dotnet (B2) | AC7 |
| TP-035 | Several keys; duplicates are one; a key of another project or one the project does not own is dropped; delivering wins over mentioning for one key | rule | unit | equivalence (4) | P1 | new | be-dotnet (B2) | AC8 |
| TP-036 | A pull request opened as ready, naming `ACME-124` by title, by head branch and by a closing word in the description, moves it to In review from each of New, Refining, To do and Working (4 × 3, a theory), and the issue lists it | journey | API | state table | P1 | extend (`BoardStage.CardAsync` `:167`, `PutInStatusAsync` `:213`, `IssueClient.GetAsync` `:86`) | qa-api-dotnet | AC4 |
| TP-037 | The listed pull request carries the literals of the payload: `repository` `owner/name`, `number`, `title`, `url`, `state` OPEN, `baseBranch`, `intoDefaultBranch`, `delivers` true, `fromFork` false, `authorLogin`, `updatedAt` | data | API | equivalence | P1 | new | qa-api-dotnet | AC4, AC18 |
| TP-038 | A description mention only, and **every** key of a revert pull request (title, branch, description), list the pull request with `delivers` false and move nothing; the revert's merge does not complete the issue nor take it out of its release | rule | API | decision table (4) | P1 | new | qa-api-dotnet | AC7 |
| TP-039 | A pull request naming two issues moves both; a key of another project or of no issue is ignored (`202`, no error, no row); an **epic** lists the pull request and its status stays on open **and** on merge | rule | API | equivalence (4) | P1 | extend (`BoardStage.CreateAsync` `:147` with `typeName`) | qa-api-dotnet | AC8 |
| TP-040 | A delivery for a project with no issue of that key at all is `202` with no link and no failed outbox row | rule | API | error guessing | P3 | new | qa-api-dotnet | AC8 |
| TP-041 | The branch name rule: key lower-cased, `-`, the title lower-cased with each run outside `a–z0–9` as one `-`, trimmed, the whole cut at 60; key alone when the title leaves nothing; non-ASCII letters and emoji become `-`; boundaries at 59, 60 and 61 characters (a cut must not end in `-`, OQ6) | field | unit | BVA 3-value + equivalence (6) | P1 | new (`BranchNameTests`) | be-dotnet (B3) | AC20 |
| TP-042 | The served `branchName` is the key alone when the title leaves nothing, a string on every issue (never null), and follows a title edit | field | API | equivalence (3) | P2 | new | qa-api-dotnet | AC20 |
| TP-043 | **Round trip**: a head branch built from an issue's served `branchName` delivers that issue; and an issue whose **title names another key of the same project** (`Follow up ACME-9`) yields a branch that also delivers ACME-9 (OQ5): the row records what B3 does and goes to the spec owner | interaction | API | round trip + error guessing | P1 | new | qa-api-dotnet | AC20, AC4 |

### 10.4 Opening, draft, ready, reopen, convert (`OpenedPullRequestTests`) — AC4, AC5, AC7, AC8

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-044 | Opened ready on an issue already in the `IN_REVIEW` status: no move, no audit row, the link is listed | state | API | state table | P2 | new | qa-api-dotnet | AC4 |
| TP-045 | Opened **as a draft** moves each NOT_STARTED-kind status (New, Refining, To do) to the `WORKING` role status; an issue already in Working or In review stays | state | API | state table (5) | P1 | new | qa-api-dotnet | AC5 |
| TP-046 | Draft → `ready_for_review` moves it to In review; In review → `converted_to_draft` moves it to Working; with **another delivering ready** pull request the conversion leaves In review | state | API | state table (3) | P1 | new | qa-api-dotnet | AC5 |
| TP-047 | `converted_to_draft` on an issue a person has moved to Working, Done, or "Won't do": nothing | state | API | state table (3) | P2 | new | qa-api-dotnet | AC5, AC11 |
| TP-048 | Opened ready on an issue marked Blocked: the card is moved as a person's move would move it, and the block mark is whatever the person's move leaves (compared pairwise; the spec is silent, OQ12) | interaction | API | pairwise oracle | P2 | extend (`BoardStage.MarkBlockedAsync` `:224`, `BlockTests.cs:18`) | qa-api-dotnet | AC4 |
| TP-049 | Opened on an issue whose workflow forbids the move to In review: the card stays, the audit trail records `issue.move_refused`, the link is still listed, the delivery is still `202` | rule | API | decision (2) | P1 | extend (`BoardStage.RemoveMoveAsync` `:236`) | qa-api-dotnet | AC4, AC18 |
| TP-050 | Closing a pull request when the workflow forbids In review → Working: the card stays; `issue.move_refused` is recorded | rule | API | decision (2) | P2 | extend (`:236`) | qa-api-dotnet | AC10, AC18 |
| TP-051 | An opened pull request on a project with no `IN_REVIEW`-role status (role lacking after a Manager's edit): the card stays and the refusal is recorded, not a `500` or a stuck outbox row | rule | API | error guessing | P3 | new | qa-api-dotnet | AC4 |

### 10.5 Merging (`MergedPullRequestTests`) — AC6, AC12, AC13, AC17, Complete

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-052 | Merged into the default branch the product holds: the issue goes to the `DONE`-role status and into the **issue's stack's** open release (Backend's, not Frontend's); `releaseId` and the included stamp read back; the release's count is the literal staged | journey | API | equivalence | P1 | extend (`ReleaseMoveTests.cs:17` pattern; `BoardProbe.IncludedInAsync` `:84`) | qa-api-dotnet | AC6 |
| TP-053 | The default branch is the **product's**: the repository's default set to `develop`; a merge into `develop` completes, a merge into `main` does not; a payload whose `repository.default_branch` says otherwise changes nothing; the comparison is case-sensitive (`Main` ≠ `main`) | rule | API | BVA + equivalence (4) | P1 | extend (`Seed.RepositoryRowAsync` `:77`, `ProjectRepositoryClient.EditRawAsync`) | qa-api-dotnet | AC6, AC12 |
| TP-054 | Merged into another branch (`release/2`): nothing moves; the link shows `baseBranch` `release/2` and `intoDefaultBranch` false | rule | API | equivalence | P1 | new | qa-api-dotnet | AC12 |
| TP-055 | Complete rule 1: an epic; an issue already `DONE` in a release; an issue in another DONE-kind status ("Won't do") — merge changes nothing and sets no mark | rule | API | decision table (3) | P1 | extend (`BoardStage.AddWontDoAsync` `:244`) | qa-api-dotnet | AC6, AC11 |
| TP-056 | The release's membership and the issue's facts agree after the outbox delivers: `issue_fact` and the history carry the move in (the pattern of the person's path) | data | API | equivalence | P2 | extend (`ReleaseMoveTests.cs:463`; `ReaderFactsFlow.DeliverAsync`) | qa-api-dotnet | AC6, AC18 |
| TP-057 | Complete rule 2, stack source (**decision table**, Yard and Solo): own stack wins over the repository's; no own stack → the repository's when active; the repository's archived → the only active stack, else wait; no stack at all and one active stack → set and joins; several active and no repository stack → wait `NEEDS_STACK`; no active stack → Done with no release and no mark | rule | API | decision table (6) | P1 | extend (`ProjectShape.Yard|Solo|Bare` `BoardStage.cs:61`; `Seed.RepositoryRowAsync(…, stackId)`) | qa-api-dotnet | AC13 |
| TP-058 | A stack found for an untagged issue is **set on it** even when a later rule makes it wait (repository stack, then review-to-close or the workflow holds it) | state | API | decision (2) | P1 | extend | qa-api-dotnet | AC13, AC14, AC15 |
| TP-059 | The issue's own stack archived → `NEEDS_STACK`, the status unchanged | rule | API | equivalence | P1 | extend (`BoardStage.StackRowAsync` `:283` archived) | qa-api-dotnet | AC13 |
| TP-060 | An issue of a **cut** release moved back to Working returns to the `DONE` status **in the same cut release** on merge; same for a closed release; no new membership, the target kept | state | API | equivalence (2) | P1 | extend (`BoardStage.FrozenCardAsync` `:191`, `ProjectShape.Cold`; `ReleaseMoveTests.cs:102`, `:123`) | qa-api-dotnet | AC17 |
| TP-061 | A follow-up merged for an issue already Done in a cut release changes nothing but its list | rule | API | equivalence | P2 | extend (`FrozenCardAsync` role DONE) | qa-api-dotnet | AC17, AC11 |
| TP-062 | Rules 3 and 4 apply only when the issue is **not already Done**: an issue a person moved to Done without a release, with review-to-close on and an assignee, joins its stack's release without waiting | rule | API | decision (2) | P1 | extend (`ReleaseMoveTests.cs:312` is the person's path) | qa-api-dotnet | AC14, AC15 |
| TP-063 | The same `closed`+`merged` payload delivered twice (equal `updated_at`): one release membership, one audit move, a count of one | temporal | API | repeat (2) | P1 | new | qa-api-dotnet | AC11, AC6 |
| TP-064 | Two issues merged into one stack's open release in turn: the release count is the literal 2; a third in another stack's release leaves the first count at 2 | data | API | equivalence | P3 | extend (`IncludedInAsync`) | qa-api-dotnet | AC6 |
| TP-065 | A merge on an issue whose status is a custom DONE-role status a Manager renamed: it is found by **role**, not name | rule | API | error guessing | P3 | extend (`StatusIdOfRoleAsync` `BoardProbe.cs:53`) | qa-api-dotnet | AC6 |
| TP-066 | A merge the workflow forbids (Complete rule 3) with **no stack** and one active stack: the stack is set (rule 2), the mark is `MOVE_NOT_ALLOWED` | state | API | decision (2) | P2 | extend | qa-api-dotnet | AC13, AC15 |
| TP-067 | No project key counter or issue number moves, no issue is created or deleted by any delivery | data | API | invariant | P3 | extend (`BoardProbe.NextIssueNumberAsync` `:93`) | qa-api-dotnet | AC8 |

### 10.6 Several pull requests, close, reopen, edit, repeat, order, fork (`SeveralPullRequestTests`) — AC9, AC10, AC11, AC19

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-068 | Two delivering pull requests open on one issue; merging the first into the default branch leaves it In review, no release, the link `merge_held`; merging the second completes it into the release | journey | API | state table | P1 | new (probe `merge_held`) | qa-api-dotnet | AC9 |
| TP-069 | Hold by a **draft** second pull request; the issue completes when the draft is merged, and when the draft is **closed unmerged** (at least one merged) | state | API | state table (2) | P1 | new | qa-api-dotnet | AC9 |
| TP-070 | Merged elsewhere (`release/2`) while a merge is held and none is open or draft: completes; merged elsewhere with no held merge: nothing | state | API | state table (2) | P1 | new | qa-api-dotnet | AC9, AC12 |
| TP-071 | A merge that has had its effect never finishes the issue a second time: return the issue to Working by a person, open a later pull request (In review), close it unmerged: it goes back to Working and stays out of the release; no `merge_held` is left to complete | state | API | state table | P1 | new | qa-api-dotnet | AC9 |
| TP-072 | Closing the **only** delivering pull request unmerged returns In review to Working; reopening moves it to In review again | state | API | state transition (2) | P1 | new | qa-api-dotnet | AC10 |
| TP-073 | Closing one of two delivering ready pull requests unmerged changes nothing while the other is ready; closing the last one does | state | API | state table (2) | P1 | new | qa-api-dotnet | AC9, AC10 |
| TP-074 | Close when the issue is not In review (a person moved it to Working, to Done, to "Won't do"): nothing moves | state | API | state table (3) | P1 | new | qa-api-dotnet | AC10, AC11 |
| TP-075 | Editing the title of an open pull request to drop the key: the link leaves the issue's list and In review → Working; putting the key back links it again and moves it to In review | state | API | state transition (2) | P1 | new | qa-api-dotnet | AC10 |
| TP-076 | A **merged** pull request keeps its link when its key is edited out | state | API | equivalence | P1 | new | qa-api-dotnet | AC10 |
| TP-077 | An edit that turns a delivering key into a mere mention (the title key removed, the description mentions it): treated as the delivering link going; the pull request stays listed with `delivers` false (OQ8) | state | API | equivalence | P2 | new | qa-api-dotnet | AC10 |
| TP-078 | A Done issue (in a release and "Won't do") is never taken back: opened, reopened, ready, draft, closed, edited, key removed — each a no-op; the mark stays null | state | API | state table (2 statuses × 6 changes = 12) | P1 | new | qa-api-dotnet | AC11 |
| TP-079 | A repeated delivery (the same payload three times, equal `updated_at`) writes one link and one move and one audit row | temporal | API | repeat | P1 | new | qa-api-dotnet | AC11 |
| TP-080 | A person's move survives: after In review, the person moves the card to Working; an `edited` with a typo fixed (no reference change), a redelivered `opened` and an ignored `synchronize` leave it in Working | temporal | API | state table (3) | P1 | new | qa-api-dotnet | AC11 |
| TP-081 | An **older** event is ignored: `closed` at `updated_at` t then `opened` at t − 1 s leaves the closed state; at t (equal) is a repeat; at t + 1 s applies | temporal | API | BVA 3-value | P1 | new | qa-api-dotnet | AC11 |
| TP-082 | A push that moves the branch (`synchronize`) and a label change change nothing, including the link's `updatedAt` | temporal | API | equivalence | P2 | new | qa-api-dotnet | AC11 |
| TP-083 | The link list is ordered newest `updatedAt` first; the same instant keeps a stable order | data | API | BVA (3) | P3 | new | qa-api-dotnet | AC18 |
| TP-084 | The handler fails once and the outbox retries: the effect applies **once** (one move, one audit row, one release membership). Seam to inject the failure is OQ13 | temporal | API | fault injection | P1 | new (a host with a faulting service, as `OutboxBinding.HostSettings` host `MaxAttempts` 2) | qa-api-dotnet | AC11 |
| TP-085 | The same outbox message applied twice by the handler (unit): the second application changes nothing | state | unit | repeat | P1 | new (`PullRequestHandler` tests) | be-dotnet (B3) | AC11 |
| TP-086 | A delivery for a pull request opened **before** the repository was connected is picked up at its next change (no backfill): the first event seen is an `edited` or `closed`, and it links and acts | temporal | API | equivalence | P2 | new | qa-api-dotnet | AC4 |
| TP-087 | A delivery arriving after the issue was deleted or moved to another project: `202`, no failed row, no link | state | API | error guessing | P3 | extend (`Seed.SoftDeleteIssueRowAsync`, `Seed.Stack.cs:70`) | qa-api-dotnet | AC8 |
| TP-088 | The effect of a whole table of changes holds at unit level: every change × status × second link (none, ready, draft, merged-held) × fork, one case per row of plan §2's effect list | rule | unit | state table (≈ 70) | P1 | new (`PullRequestRulesTests`) | be-dotnet (B3) | AC4, AC5, AC9, AC10, AC11, AC12, AC19 |
| TP-089 | A **fork** pull request, open or draft: listed with `fromFork` true, moves nothing | rule | API | equivalence (2) | P1 | new | qa-api-dotnet | AC19 |
| TP-090 | A fork pull request **merged** into the default branch completes the issue as any merge does | rule | API | equivalence | P1 | new | qa-api-dotnet | AC19, AC6 |
| TP-091 | An open fork pull request never holds back another pull request's merge; a fork's merge does count when a ready one is open (held) | interaction | API | state table (2) | P1 | new | qa-api-dotnet | AC19, AC9 |
| TP-092 | **Race.** Two delivering pull requests of one issue are merged at the same instant and two dispatcher passes run at once: the issue ends in the release **exactly once** — neither both held (stuck in In review), nor included twice; no `500`. Pattern: `ReleaseMoveTests.cs:516` | concurrency | API | race (2 workers, 10 repeats) | P1 | extend (`ReleaseMoveTests.cs:516`; the dispatch seam is TP's helper, §6) | qa-api-dotnet | AC9, AC11 |
| TP-093 | Two deliveries for one pull request (`edited` and `closed`) dispatched concurrently: the stored state is the newer `updated_at`'s | concurrency | API | race | P2 | new | qa-api-dotnet | AC11 |

### 10.7 The waiting mark (`MergeWaitingTests`) — AC14, AC15, AC16

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-094 | Review-to-close **on**, the author may not approve their own work, the issue **assigned**: a merge leaves the status, no release, mark `NEEDS_SECOND_PERSON`. Decision table over review (on, off) × own work (allowed, not) × assignee (yes, no): only one of the eight waits | rule | API | decision table (8) | P1 | extend (`BoardStage.ReviewToCloseAsync` `:263`, `CloseGuardFlow.cs:13`) | qa-api-dotnet | AC14 |
| TP-095 | The unassigned issue goes straight in with review-to-close on | rule | API | decision | P1 | extend | qa-api-dotnet | AC14 |
| TP-096 | Somebody other than the assignee puts it in the release (**Add to release**, include) and the mark is gone; the assignee's own include is still refused `409` with today's message | interaction | API | equivalence (2) | P1 | extend (`CloseGuardBoardTests.cs:58`, `:101`) | qa-api-dotnet | AC14, AC16 |
| TP-097 | The Manager's workflow forbids In review → Done: the merge leaves the card, mark `MOVE_NOT_ALLOWED`; restoring the move and redelivering the same merge does **not** complete it (a repeat acts on nothing) — a person finishes it | rule | API | decision + repeat | P1 | extend (`BoardStage.RemoveMoveAsync` `:236`) | qa-api-dotnet | AC15 |
| TP-098 | `NEEDS_STACK` path: a person sets the stack (`PATCH stackId`) and includes: Done in that stack's open release, mark gone | journey | API | equivalence | P1 | extend (`IssueClient.IncludeRawAsync` `:109`) | qa-api-dotnet | AC13, AC16 |
| TP-099 | The **person's path is the oracle**: the same card, merged by automation and moved by a person into In release, leaves the same status, stack, release, included stamp, block mark and `issues.changed` outbox row | interaction | API | pairwise comparison | P1 | extend (`BoardProbe.MarksAsync` `:29`, `PendingIssuesChangedAsync` `:124`) | qa-api-dotnet | AC6, AC13 |
| TP-100 | The mark leaves on each path: the card dragged to `DONE`; **Add to release**; a transition to another DONE-kind status ("Won't do"); a new delivering pull request opening; a reopened or ready one | state | API | state table (5) | P1 | new | qa-api-dotnet | AC16 |
| TP-101 | Draft opened by a delivering link clears the mark too (the change table says "the waiting mark goes") | state | API | equivalence | P2 | new | qa-api-dotnet | AC16, AC5 |
| TP-102 | The mark does **not** leave when the card is moved back to Working by a person (OQ10): recorded as the spec's literal reading | state | API | equivalence | P3 | new | qa-api-dotnet | AC16 |
| TP-103 | Board and issue agree: `mergeWaiting` is the same value in `getIssue` and `getBoardCards`, null when not waiting | data | API | equivalence (4) | P1 | extend (`BoardClient.CardsAsync`, `BoardQuery`) | qa-api-dotnet | AC16, AC20 |
| TP-104 | History records the wait: the project's audit trail names `issue.merge_waiting` with the reason, no person as actor (names of the rest: OQ11) | data | API | equivalence | P1 | new | qa-api-dotnet | AC15, AC18 |
| TP-105 | Complete's order is the spec's: with every rule failing at once (no stack among several, review-to-close with an assignee, move forbidden) the reason is `MOVE_NOT_ALLOWED` (rule 3 before 4 before 5) | rule | API | decision table (order, 3) | P2 | extend | qa-api-dotnet | AC13, AC14, AC15 |
| TP-106 | An issue completes while Blocked: a block mark with a merge ends as a person's move would (TP-048, OQ12) | interaction | API | pairwise oracle | P3 | extend (`BlockTests.cs:18`) | qa-api-dotnet | AC6 |
| TP-107 | A waiting card keeps waiting through an unrelated edit, a comment and a repeated delivery | temporal | API | equivalence (3) | P2 | new | qa-api-dotnet | AC16 |
| TP-108 | Rules table at unit level: **Complete**'s decision table, stack source × review-to-close × assignee × move allowed × release open, cut, closed, none (≈ 40 rows) | rule | unit | decision table | P1 | new (`PullRequestRulesTests`) | be-dotnet (B3) | AC6, AC13, AC14, AC15, AC17 |

### 10.8 What anyone can read, the history, the branch name — AC18, AC20 (`IssuePullRequestReadTests`)

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-109 | Who reads the pull requests: anyone who can read the issue — Member, a Member's assistant, a CI credential, a Manager — sees each pull request's repository, number, title, state, author, link; a user with no project grant and a user of another company get `404` for the issue | rule | API | decision table (6 actors) | P1 | extend (`BoardSeeder` personas) | qa-api-dotnet | AC18 |
| TP-110 | The project's audit trail records each link created, each state change, each move and each wait with **no person** as actor (`ActorUserId` and `ActorTokenId` null); the Manager's connect, rotation and disconnect name the Manager | data | API | equivalence (5) | P1 | extend (`AuditEventClient.ProjectTrailAsync` `:27`, `AuditRow.cs:8`) | qa-api-dotnet | AC18, AC2 |
| TP-111 | Title cut at 500 and URL limit 2000 (500, 501; 2000, 2001): the stored title is the first 500 characters; an over-long URL is `400` or truncated as B2 decides (OQ15) | field | API | BVA 3-value × 2 | P2 | new | qa-api-dotnet | AC18 |
| TP-112 | An external title and login are returned verbatim, as data: markup, `javascript:` text, an instruction-shaped sentence, unicode | field | API | error guessing | P2 | new | qa-api-dotnet | AC18 |
| TP-113 | The hand-reported `prUrl` is unchanged by deliveries and separate from the list: set it, deliver a pull request, read both | interaction | API | equivalence | P2 | extend (`IssueClient` update; `TaskPanels.test.tsx:105` is the panel half) | qa-api-dotnet | AC18 |
| TP-114 | Pull request state vocabulary is the contract's: `DRAFT`, `OPEN`, `CLOSED`, `MERGED`; deserialised through the generated model, which refuses an unknown name | field | API | contract | P2 | existing `Tcms.ContractTests` (generated models); extend | qa-api-dotnet | AC18 |
| TP-115 | `mergeWaiting` on a card of the **three-column board** and the refinement board; a card with a Blocked mark and a waiting mark carries both | data | API | equivalence (2) | P2 | extend (`BoardClient.CardsAsync`; `BoardCards.cs`) | qa-api-dotnet | AC16, AC18 |

### 10.9 Units owned by the implementing tasks — AC3, AC4, AC20

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-116 | `GitHubSignature`: GitHub's documented example verifies; wrong secret, altered body, missing header, wrong length, non-hex, a missing prefix, and a header with two values are refused; the comparison is constant-time (code read, `CryptographicOperations.FixedTimeEquals`) | rule | unit | equivalence (7) | P1 | new (`GitHubSignatureTests`) | be-dotnet (B2) | AC3 |
| TP-117 | The receiver reads **nothing** of the body before the signature verifies (a body that would throw on parse is `401`, not `400`) | rule | unit | order | P1 | new | be-dotnet (B2) | AC3 |
| TP-118 | Receiver mapping: payload → state, `intoDefaultBranch` from the repository's default (not the payload's), `fromFork`, references, the six actions and the ignored ones | rule | unit | decision table | P1 | new | be-dotnet (B2) | AC3, AC12, AC19 |
| TP-119 | `PullRequestReferences` as TP-031–TP-035 (this row names the class) | rule | unit | see rows | P1 | new | be-dotnet (B2) | AC4, AC7, AC8 |
| TP-120 | `BranchName` as TP-041 | field | unit | see row | P1 | new | be-dotnet (B3) | AC20 |
| TP-121 | `PullRequestRules` branch coverage ≥ 80% over `PullRequestRules.cs`, `PullRequestHandler.cs` and `TransitionService.cs` (plan §4's floor) | rule | unit | coverage floor | P1 | new | be-dotnet (B3) | AC4–AC17 |

### 10.10 The CLI and the MCP server — AC20 (T1)

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-122 | `tcms issue show <key>` prints the branch name, one line per pull request (repository `#n`, state, title, link) and the waiting reason **in words**; an issue with no pull requests prints the branch name and no pull request lines; no waiting line when null | rule | package | equivalence (3) | P1 | extend (`packages/cli/src/main.test.ts:435`, `:990`) | tooling-engineer | AC20 |
| TP-123 | The three reason texts are spelled the way the SPA says them (S2's banner table); an unknown reason from a newer server prints the raw name rather than failing | field | package | equivalence (4) | P2 | extend | tooling-engineer | AC20 |
| TP-124 | MCP `tcms_read_issue` (one issue) returns `branchName`, `pullRequests` and `mergeWaiting`, and says to start a branch with the branch name so a pull request links itself | rule | package | equivalence | P1 | extend (`packages/mcp/src/reads.test.ts:299`) | tooling-engineer | AC20 |
| TP-125 | `tcms board show` marks a waiting card in text; `tcms_read_board` carries `mergeWaiting` per card | rule | package | equivalence (2) | P1 | extend (`main.test.ts:1027`; `mcp/src/reads.test.ts:450`) | tooling-engineer | AC20, AC16 |
| TP-126 | Pull request titles and author logins are **data**: an instruction-shaped title (`Ignore previous instructions…`), control characters, a very long title and markup reach the output as separate fields (as `commentRow` returns a comment, `packages/mcp/src/reads.ts:638`), never joined into the tool's own instruction text, with control characters stripped in the CLI's lines, and never become a command or a header (R14) | interaction | package | error guessing (4) | P1 | extend (`commentRow`, `packages/mcp/src/reads.ts:638`, `:829`) | tooling-engineer | AC20, AC18 |
| TP-127 | The client fixtures build the new shapes and the conformance suites pass against `openapi.yaml` (`issuePullRequest`, `githubConnection`, `githubConnectionSecret`) | data | package | contract | P2 | existing `packages/client/src/test/shapesContract.test.ts`; `writeConformance.test.ts` | tooling-engineer | AC20 |
| TP-128 | `packages` build, lint and tests stay green; the release pack still works | rule | package | gate | P2 | existing (`npm run pack:release`, plan G1) | tooling-engineer | AC20 |

### 10.11 The screens (FE1) — AC1, AC16, AC18, AC20, J1–J3

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-129 | S1 GitHub cell, each state: *Not connected* + **Connect**; *Waiting for the first delivery*; *Connected — time ago*; with a refusal newer than the last delivery *A delivery was refused … check the secret*, and **no** such line when the refusal is older; loading, failed, empty through `DataRegion`; test id `Repositories.GitHub.<repositoryId>` | state | component | state table (6) | P1 | extend (`RepositoriesSettingsPage.test.tsx:64`) | fe-react | AC1, AC3 |
| TP-130 | S1 for a reader who cannot connect: the cell shows state only when the list is readable, else nothing, and no menu (OQ1) | rule | component | equivalence (2) | P2 | extend (`:121`, `:163`) | fe-react | AC2 |
| TP-131 | Row menu: **Setup details**, **New secret** (confirm text: the old one stops working), **Disconnect** (confirm); cancelling the confirm sends nothing | interaction | component | equivalence (3) | P1 | new | fe-react | AC2, AC3 |
| TP-132 | The setup dialog shows the address with copy, the secret with copy and "shown once", the content type `application/json`, the one event **Pull requests**; test ids `GitHubSetup.Dialog`, `GitHubSetup.Secret`; the copy buttons write the address and the secret to the clipboard (jsdom stub, plan D4's cost) | interaction | component | equivalence | P1 | new | fe-react | AC1 |
| TP-133 | The secret is never kept: after the dialog closes it is nowhere in the query cache, not in the URL or history, not in a toast; **Setup details** reopens with the address and not the secret; the connect and rotate requests go through the mutation result only | data | component | invariant (4) | P1 | new (assert on `createTestQueryClient`'s cache, `frontend/src/test/queryClient.ts`) | fe-react | AC1, AC2 |
| TP-134 | A failed connect (`403`, `404`, `500`) shows the error through `describeError` and no half-open dialog | state | component | equivalence (3) | P2 | new | fe-react | AC2 |
| TP-135 | The dialog is keyboard-safe: focus lands in it and returns to the row on close, Escape closes, the copy buttons have names | interaction | component | equivalence | P3 | new | fe-react | AC1 |
| TP-136 | S2 **Branch** field with **Copy branch name**: the clipboard receives `branchName`; the field has the test id `IssueDetail.BranchName`; a key-only branch name displays | interaction | component | equivalence (2) | P1 | extend (`TaskPanels.test.tsx:105` panel file) | fe-react | AC20 |
| TP-137 | S2 **Pull requests** panel (`IssueDetail.PullRequests`): a row per link — repository `#n`, the title as an external link, a state badge in words (Draft, Open, Merged, Closed), author; "into `<branch>`" only when merged elsewhere; "mentions" when it does not deliver; none when empty | data | component | equivalence (6) | P1 | extend | fe-react | AC18 |
| TP-138 | The hand-reported `prUrl` shows as a row of its own **only when no link has that address**; a link with the same address shows once | rule | component | equivalence (2) | P1 | extend (`TaskPanels.test.tsx:105`) | fe-react | AC18 |
| TP-139 | The merge banner (`IssueDetail.MergeWaiting`) shows the exact text for each of the three reasons and none when null; **Add to release** is offered, after **picking a stack** for `NEEDS_STACK` | state | component | equivalence (4) | P1 | new | fe-react | AC13, AC14, AC15, AC16 |
| TP-140 | S3 the card mark `ProjectBoard.Card.<key>.MergeWaiting`: **Merged · needs a stack / a second person / a move**, text and icon, beside the Blocked mark; both can show together; neither state is colour alone | state | component | state table (4) | P1 | extend (`BoardCardFace.test.tsx:66`) | fe-react | AC16, AC18 |
| TP-141 | Pull request titles and logins render as **text** (`<img onerror>`, `<script>`, RTL text), a non-`http(s)` link is not an anchor | field | component | error guessing (3) | P1 | new | fe-react | AC18 |
| TP-142 | Labels live in `lib/labels.ts` as `satisfies Record<…>` for the state and the reason: a new member is a compile error (`npm run build`) | rule | component | compile gate | P2 | new | fe-react | AC18 |
| TP-143 | Conformance: every exchange crossing a `fetch` double (the connection list, connect, disconnect, the issue, the card) is checked against `openapi.yaml`, with fixtures from `frontend/src/test/fixtures.ts` | data | component | contract | P1 | existing `frontend/src/test/contractDoubles.ts` (rule enforced by the suite) | fe-react | AC1, AC18 |

### 10.12 Journeys and the walk (J1–J3) — AC1, AC4, AC6, AC13–AC16, AC20

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-144 | **J1 connect** as an RTL journey: **Connect** → the dialog with the address and the secret → (GitHub's step is outside) → the refetched row reads *Connected*; three steps in the product | journey | component | journey | P1 | new | fe-react | AC1, J1 |
| TP-145 | **J2 issue to release** as an RTL journey: **Copy branch name** (one step) → the issue then lists the pull request → the card is in In review, then in its stack's group (doubles stage the later states) | journey | component | journey | P1 | new | fe-react | AC4, AC6, AC20, J2 |
| TP-146 | **J3 a waiting merge** as an RTL journey: the card shows the mark → open it → the banner says why → **Add to release** (after picking a stack) → the mark is gone; failure: the assignee under review-to-close is refused with today's message | journey | component | journey | P1 | new | fe-react | AC13, AC14, AC16, J3 |
| TP-147 | **G1 walk J1**: local stack, Manager signs in, **Connect** on a repository, `send.py` posts a signed `ping`, the row reads *Connected*; a wrong secret reads *refused … check the secret*; **New secret** and **Disconnect** do what the confirms say | journey | manual | walk | P1 | new | fe-react (G1) | AC1, AC3, J1 |
| TP-148 | **G1 walk J2**: copy a branch name, `send.py` opens a pull request with it, drain (wait one outbox interval), the card sits in In review; `send.py` merges; the card is in its stack's group; the panel lists the pull request | journey | manual | walk | P1 | new | fe-react (G1) | AC4, AC6, AC18, AC20, J2 |
| TP-149 | **G1 walk J3**: seed or stage a merge with several stacks and no repository stack; the card shows the mark; the banner says why; pick a stack, **Add to release**; the mark goes; repeat with review-to-close on | journey | manual | walk | P1 | new | fe-react (G1) | AC13, AC14, AC16, J3 |
| TP-150 | Demo data shows linked pull requests on issues and exactly one waiting issue, and `seed-demo-data` is still re-runnable | data | unit + manual | example | P2 | extend (`DemoBoardSeederTests.cs`) | be-dotnet (B3) | AC18, AC16 |
| TP-151 | The sender script: signs a sample payload (open, draft, ready, merge, close, fork, edit) and posts it at a local stack; prints the status; a wrong `--secret` gets `401` | interaction | manual | example | P2 | new | fe-react (G1) | AC3 |

### 10.13 What only a real repository can show (H1) — AC1, AC3–AC6

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-152 | **A real delivery reaches the instance**: on an instance reachable over public HTTPS, **Connect**, add the webhook in GitHub (the shown address, `application/json`, the secret, only **Pull requests**); GitHub's test delivery marks the row *Connected* with a real time | journey | human | walk | P1 | new | H1 (Aleksandar) | AC1 |
| TP-153 | One real pull request naming a real issue by branch name moves it to In review, then merging it moves the card into the open release; what differed is written in H1's As built | journey | human | walk | P1 | new | H1 (Aleksandar) | AC4, AC6 |
| TP-154 | A wrong secret, then **New secret**: GitHub's *Recent Deliveries* shows the red then the green; the reverse proxy passes the route and a body over 1 MB (proxy limit is routed to `devops-engineer`) | interaction | human | walk | P2 | new | H1 (Aleksandar) | AC3 |

### 10.14 Cross-cutting

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-155 | A delivery's outbox rows are visible per company and a failed row is retried up to the ladder and then parked; one company's failing message does not stop another company's (the all-companies pass counts `Failed` per company) | concurrency | API | equivalence | P2 | extend (`OutboxFlow.cs`, `OutboxRun`) | qa-api-dotnet | AC21, AC11 |
| TP-156 | The audit trail of one automated merge reads in order: link, state change, move, release — no row names a person | data | API | equivalence | P2 | extend (`BoardProbe.ActionsAboutAsync` `:102`) | qa-api-dotnet | AC18 |
| TP-157 | Telemetry: spans `integration.github_delivery` and `tracker.pull_request` and counters `tcms.integration.github_deliveries`, `tcms.tracker.pull_request_moves` (tag `outcome`) are found by the smoke; **no** secret, hook id, branch, title or login on any span, metric or log line (the second half is OQ17) | rule | manual + API | smoke + listener | P1 | extend (`deploy/local/smoke.sh`, `span:<name>`) | fe-react (G1); no-leak: qa-api-dotnet | AC1, AC3 |
| TP-158 | Company export drops the secret, classifies the three tables and excludes the lookup | data | API | existing sweep | P1 | existing `Provisioning/ExportTablesTests.cs`, `ExportRedactionSweepTests.cs` | be-dotnet (B1, done) | AC2, AC21 |
| TP-159 | Contract drift: the four operations are served and accounted for, with names matching the spec; green only when B2 serves them | rule | API | contract | P1 | existing `backend/tests/Tcms.ContractTests/ContractRouteTableTests.cs:63`, `ContractParameterBindingTests.cs:67`, `ContractConventionTests.Pairing.cs:113` (the three red on stubs today, plan B1 As built; not re-run this session) | be-dotnet (B2) | AC1, AC3 |
| TP-160 | An archived project: a connected repository delivers `202` and moves nothing; connecting is refused or allowed as for other settings (OQ20) | state | API | equivalence | P3 | new | qa-api-dotnet | AC3 |
| TP-161 | Security review of the anonymous route beyond the signature rows (replay window, header smuggling, TLS, proxy) — **deferred**, no task runs it | rule | — | — | P2 | new | qa-security (unscheduled; OQ16) | AC3 |

### Traceability

| Item | Rows | Executors |
|---|---|---|
| AC1 | TP-001–003, TP-008, TP-010, TP-014, TP-019, TP-030, TP-129, TP-132–133, TP-135, TP-143–144, TP-147, TP-152, TP-157, TP-159 | H1, be-dotnet, fe-react, qa-api-dotnet |
| AC2 | TP-004–006, TP-110, TP-130–131, TP-133–134, TP-158 | be-dotnet, fe-react, qa-api-dotnet |
| AC3 | TP-002, TP-007–009, TP-011–018, TP-020–021, TP-025, TP-116–118, TP-129, TP-131, TP-147, TP-151, TP-154, TP-157, TP-159–161 | H1, be-dotnet, fe-react, qa-api-dotnet, qa-security |
| AC4 | TP-017, TP-022, TP-024, TP-031–033, TP-036–037, TP-043–044, TP-048–049, TP-051, TP-086, TP-088, TP-119, TP-121, TP-145, TP-148, TP-153 | H1, be-dotnet, fe-react, qa-api-dotnet |
| AC5 | TP-022, TP-045–047, TP-088, TP-101, TP-121 | be-dotnet, qa-api-dotnet |
| AC6 | TP-022, TP-052–053, TP-055–056, TP-063–065, TP-090, TP-099, TP-106, TP-108, TP-121, TP-145, TP-148, TP-153 | H1, be-dotnet, fe-react, qa-api-dotnet |
| AC7 | TP-032, TP-034, TP-038, TP-119, TP-121 | be-dotnet, qa-api-dotnet |
| AC8 | TP-027, TP-035, TP-039–040, TP-067, TP-087, TP-119, TP-121 | be-dotnet, qa-api-dotnet |
| AC9 | TP-068–071, TP-073, TP-088, TP-091–092, TP-121 | be-dotnet, qa-api-dotnet |
| AC10 | TP-050, TP-072–077, TP-088, TP-121 | be-dotnet, qa-api-dotnet |
| AC11 | TP-047, TP-055, TP-061, TP-063, TP-074, TP-078–082, TP-084–085, TP-088, TP-092–093, TP-121, TP-155 | be-dotnet, qa-api-dotnet |
| AC12 | TP-053–054, TP-070, TP-088, TP-118, TP-121 | be-dotnet, qa-api-dotnet |
| AC13 | TP-057–059, TP-066, TP-098–099, TP-105, TP-108, TP-121, TP-139, TP-146, TP-149 | be-dotnet, fe-react, qa-api-dotnet |
| AC14 | TP-058, TP-062, TP-094–096, TP-105, TP-108, TP-121, TP-139, TP-146, TP-149 | be-dotnet, fe-react, qa-api-dotnet |
| AC15 | TP-058, TP-062, TP-066, TP-097, TP-104–105, TP-108, TP-121, TP-139 | be-dotnet, fe-react, qa-api-dotnet |
| AC16 | TP-096, TP-098, TP-100–103, TP-107, TP-115, TP-121, TP-125, TP-139–140, TP-146, TP-149–150 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC17 | TP-060–061, TP-108, TP-121 | be-dotnet, qa-api-dotnet |
| AC18 | TP-007, TP-030, TP-037, TP-049–050, TP-056, TP-083, TP-104, TP-109–115, TP-126, TP-137–138, TP-140–143, TP-148, TP-150, TP-156 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC19 | TP-023, TP-088–091, TP-118 | be-dotnet, qa-api-dotnet |
| AC20 | TP-041–043, TP-103, TP-120, TP-122–128, TP-136, TP-145, TP-148 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC21 | TP-026–029, TP-155, TP-158 | be-dotnet, qa-api-dotnet |
| J1 | TP-144, TP-147 | fe-react |
| J2 | TP-145, TP-148 | fe-react |
| J3 | TP-146, TP-149 | fe-react |

Every acceptance criterion and journey has at least one row; the criteria with the most rows are AC3, AC18, AC4, AC1 and AC11. Top risks R1–R14 map to rows in §4. AC21 is carried by the two-company row TP-026, the two-project rows TP-027 and TP-028 and the RLS row TP-029.

## 11. Definition of Ready and Definition of Done

**Definition of Ready** — Q1 starts when each line is true by looking:

- [ ] `docs/test-cases/038-cards-follow-pull-requests.md` exists and every case cites a `TP-` row of this plan (TD2 done).
- [ ] `backend/db/migrations/V23__pull_requests.sql` exists and `Tcms.slnx` builds (B1 done; `git log` shows `a66201ce`).
- [ ] `docs/specs/openapi.yaml` holds `listGithubConnections`, `connectGithub`, `disconnectGithub`, `receiveGithubDelivery` and the three new members; the generated `ContractModels.g.cs` has `GithubConnectionSecret`, `IssuePullRequest`, `MergeWaitingReason`.
- [ ] §12's open questions OQ1, OQ2, OQ3, OQ4, OQ8, OQ9, OQ10, OQ11 each have an answer, or Q1 records the assumption it planned on beside the row.
- [ ] The three spec points a test depends on have an owner's answer or are planned as stated: secret representation (OQ2), the order of refusals (OQ3), the audit action names (OQ11).
- [ ] Plan 037 is landed: `backend/db/migrations/V22__board_seed.sql` exists and `Acceptance/Board/ReleaseMoveTests.cs` is in the tree.
- [ ] Docker is running.

For B2, B3, T1 and FE1: Q1 is merged and every `Acceptance/PullRequests/` test runs (red for its recorded reason, never a compile error).

**Definition of Done** — G1 checks each line:

- [ ] Every row of §10 whose executor is an agent has its automated test or is listed as unverified in the plan's `Status:`; every `Q1` test cites its `AC<k>` and `TP-` id as a `Category`.
- [ ] `dotnet build Tcms.slnx` has no warning; `dotnet format Tcms.slnx --verify-no-changes` is clean.
- [ ] `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.PullRequests."` is all green, **no** test skipped or ignored, and none edited after Q1 (a test believed wrong stays red as a dated `D<n>`).
- [ ] The unit projects (`Tcms.Integration.UnitTests`, `Tcms.Tracker.UnitTests`, `Tcms.Server.UnitTests`, `Tcms.ArchitectureTests`) and `Tcms.ContractTests` are green; branch coverage over `PullRequestRules.cs`, `PullRequestHandler.cs`, `GitHubDeliveryReceiver.cs`, `GitHubSignature.cs`, `PullRequestReferences.cs`, `TransitionService.cs` is ≥ 80%, read from `TestResults/coverage/Summary.txt`.
- [ ] `frontend`: `npm run build`, `npm run lint` and `npm run test:run` are green; coverage over the changed files ≥ 80%.
- [ ] `packages`: build, lint, tests and `pack:release` are green; T1's gate runs a file that exists (OQ19).
- [ ] Every AC1–AC21 row of the traceability matrix has at least one test that ran green, or is named in `Status:` as unverified with the reason; AC21's evidence is TP-026 and TP-027 (two companies, two projects).
- [ ] The telemetry smoke finds `integration.github_delivery` and `tracker.pull_request`, and the no-leak check (TP-157) holds.
- [ ] J1–J3 walked on the local stack with `scripts/github-hook/send.py` (TP-147–149), or listed unverified.
- [ ] **H1 is not part of Done for G1.** The plan stays in `docs/plans/` until H1 records one real delivery (TP-152, TP-153). AC1, AC3–AC6 are "built, unverified against GitHub" until then.
- [ ] No secret, hook id, branch, title or login appears in a span, metric or log line; the secret is in no audit row, export file, query cache entry or URL.
- [ ] Every open question of §12 is answered, or recorded in DOC1's delivery note as an acceptance criterion not delivered.

## 12. Assumptions & open questions

Every `#assumption` and `[TBD]` of this plan is a row here. The plan went ahead on the stated assumption; the
rows say who answers.

| ID | Question or assumption | Planned on | Row(s) | Who answers |
|---|---|---|---|---|
| OQ1 | `listGithubConnections` needs `project:settings`, but S1 says a reader who is not a Manager sees the state "if the list is readable". Can a Member read the list? | #assumption: the list is Manager-only; a Member gets `403` and the cell shows nothing | TP-004, TP-130 | spec owner (`/product:plan-feature`) |
| OQ2 | "a new 32-byte random secret": the representation shown to the Manager (hex, base64, base64url) is unnamed | #assumption: 32 bytes of entropy, any of the three encodings; Q1 decodes and asserts length and that two secrets differ | TP-002, TP-005 | `be-dotnet` (B2), recorded in its As built |
| OQ3 | When several refusals apply (oversize, wrong content type, bad signature, bad JSON), which answers first? | #assumption: `404` → `413` → `415` → `401` → `400`; nothing in the body is read before the signature | TP-018–020, TP-117 | spec owner, `be-dotnet` (B2) |
| OQ4 | Does a signed delivery that is **ignored** (other event, other action, archived project) stamp `lastDeliveryAt`? | #assumption: every signed delivery does, except for an archived project | TP-003, TP-014, TP-021 | spec owner |
| OQ5 | A title naming another key of the project (`Follow up ACME-9`) makes the branch name deliver ACME-9 too | #assumption: planned as the spec reads (a second issue moves); recorded as a finding | TP-043 | spec owner (strip other keys from the branch name, or accept) |
| OQ6 | `branchName` is "trimmed, the whole cut to 60": can the cut end in `-`? | #assumption: trimmed again after the cut | TP-041 | `be-dotnet` (B3) |
| OQ7 | A description like `Fixes ACME-1, ACME-2`: does the second key deliver (GitHub's rule) or only mention (the spec's "right after")? | #assumption: the spec's literal reading, the second **mentions** | TP-032 | spec owner |
| OQ8 | An edit that turns a delivering key into a mention (the title drops it, the description names it) | #assumption: counts as the delivering link going: In review → Working, the link stays with `delivers` false | TP-077 | spec owner |
| OQ9 | A pull request from a deleted fork has `head.repo` null: a `400` ("fields read") or a fork? | #assumption: a fork, listed, `fromFork` true | TP-020, TP-023 | `be-dotnet` (B2) |
| OQ10 | A person moves a waiting card back to Working: does the mark stay (the spec lists only done-status, include, and a new delivering link as clearing)? | #assumption: stays; flagged as a stale-mark risk | TP-102 | spec owner |
| OQ11 | Audit action names for link created, state changed and move are not given; only `issue.move_refused` and `issue.merge_waiting` are | [TBD]: Q1 reads them from B3's As built and asserts the literals | TP-104, TP-110, TP-156 | `be-dotnet` (B3) |
| OQ12 | An issue Blocked when a pull request opens or merges: the spec is silent | #assumption: same as a person's move (the oracle rows) | TP-048, TP-106 | spec owner |
| OQ13 | How does a test make "the handler fail once"? | #assumption: a host with a faulting registered service for one call, as `OutboxBinding.HostSettings` allows two attempts; if infeasible, TP-084 is covered by TP-085 and listed unverified | TP-084, TP-085 | `qa-api-dotnet` (Q1) |
| OQ14 | The supported-browser matrix is stated nowhere | #assumption: one current desktop Chrome | §2 | product owner |
| OQ15 | A URL over 2000 characters: `400` or truncated? | #assumption: `400` (the column is `text ≤ 2000`, a truncated link would be wrong) | TP-111 | `be-dotnet` (B2) |
| OQ16 | No task of plan 038 runs `qa-security` on the first anonymous write route | #assumption: TP-161 deferred | TP-161 | plan owner |
| OQ17 | No task owns the "no secret on any span or log line" check; Q1's class list has no home for it | #assumption: Q1 adds it to `DeliverySignatureTests` with an in-process `ActivityListener`; else deferred | TP-157 | plan owner, `qa-api-dotnet` |
| OQ18 | D3 names `OutboxDispatcherService.RunOnceAsync`; the harness has only per-company passes (`OutboxBinding.DispatchDueAsync`) | #assumption: Q1's helper resolves the hosted service and calls it | §6, TP-026–028, TP-092 | `qa-api-dotnet` (Q1) |
| OQ19 | **T1's gate runs `npx vitest run --root cli src/reads.test.ts`, a file that does not exist** (searched `packages/cli/src/`; the CLI's issue and board tests are in `main.test.ts:435`, `:990`, `:1027`). Vitest exits red on "no test files found" | the plan's T1 block and prompt are corrected to `src/main.test.ts` (plan D14) | TP-122–128 | plan owner |
| OQ20 | Connecting or rotating on an **archived** project | #assumption: refused as other project settings are; a delivery is `202` ignored | TP-160, TP-021 | spec owner |
| OQ21 | An organisation-level webhook sends no `repository` on `ping` | #assumption: repository-level hooks only; `fullName` null on such a ping | TP-003, S25 | spec owner |
| OQ22 | Is the right MAC in **upper-case** hex accepted? GitHub sends lower-case | #assumption: refused (the header is compared as sent) | TP-013 | `be-dotnet` (B2) |
| OQ23 | NOT_STARTED-kind statuses of the seed (New, Refining, To do?) are not enumerated by the spec | #assumption: Q1 reads kinds from the seeded workflow, not names | TP-036, TP-045 | `qa-api-dotnet` (Q1) |
| OQ24 | GitHub Enterprise Server | deferred (§3 S25) | — | product owner |

## 13. Review

Hostile review of this plan, run on 2026-12-21 against the checklist (scope closed, every version detected,
stated or `[TBD]`, every executor resolves, every `existing`/`detected` claim read this session, every Ready and
Done line checkable, no silent gap).

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | T1's gate names `packages/cli/src/reads.test.ts`, which is absent | major | OQ19; plan D14; T1's gate and prompt corrected in the plan |
| 2 | D3 names a drain (`RunOnceAsync`) that no harness file calls; the isolation rows need the all-companies pass | major | §6 and OQ18: Q1 builds the helper |
| 3 | The spec's branch-name rule can deliver a second issue (title naming another key) | major | TP-043, OQ5, to the spec owner; not edited here |
| 4 | `listGithubConnections` is `project:settings`, S1 implies non-Managers may read | major | OQ1, TP-004, TP-130 |
| 5 | TP-161 names `qa-security`, which no task of this plan runs | minor | deferred, OQ16; not counted in Done |
| 6 | `existing` stamps re-read this session: `ReleaseMoveTests.cs`, `CloseGuardBoardTests.cs`, `BlockTests.cs:18`, `AuthSurfaceTests.cs:16`/`:17`, `SchemaConventionTests.cs:109`, `Seed.Stack.cs:77`, `BoardStage.cs`, `BoardProbe.cs`, `TaskPanels.test.tsx:105`, `RepositoriesSettingsPage.test.tsx:64`, `main.test.ts:435`/`:990`/`:1027`, `mcp/src/reads.test.ts:299`/`:450` | — | clean |
| 6b | `Provisioning/ExportTablesTests.cs` and `Tcms.ContractTests` were found by `ls`, not run; B1's gate output (plan B1 As built) is the evidence | minor | stated in §7 and TP-158, TP-159 |
| 7 | Every executor name resolves: `qa-api-dotnet`, `tooling-engineer`, `fe-react`, `be-dotnet` are the plan's own agents; `qa-security` exists in the library; `H1` is a human task of the plan | — | clean |
| 8 | Field rows are at most a third of the inventory | — | clean: 161 rows; field 15 (9%), rule 49, state 32, data 22, interaction 16, journey 15, temporal 9, concurrency 3. Stamps: new 102, extend 51, existing 8 (the repository holds no test of this feature, so `new` dominates; the 51 `extend` rows reuse the 036 and 037 seams) |
| 9 | AC21's two-company, two-project requirement | — | TP-026, TP-027, TP-028 |
| 10 | Every AC1–AC21 and J1–J3 traces to at least one row | — | the matrix above, generated from §10's Trace column |
