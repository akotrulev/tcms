# Test Plan — Stacks, each with one open release (036)

**Covers:** `docs/specs/2026-12-20-stacks-and-open-releases-design.md` AC1–AC25 and journeys J1–J4
**Plan version:** 1 · 2026-12-20 (task TD1 of `docs/plans/036-stacks-and-open-releases.md`)

## 1. Overview & references

A project gets stacks (Backend, Frontend, Mobile; "Main" by default), each with exactly one open release.
Issues carry a stack, target the open release ahead of time and are moved "in" when their work lands.
Planned and Released become Open, Cut and Closed; readiness, burn-up, roadmap, calendar, results and imports
are re-based; the CLI and MCP follow. The headline risk is a release that is wrong without anyone noticing:
two open releases, an issue counted twice or in a release of a stack it no longer has, results counted for
the wrong stack, or a stack deleted or archived over live work.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC25, journeys J1–J4, endpoint map, error table, data model | the spec above | documented |
| Rules, counted set, result matching, import, D3–D16 | plan 036 §2, Decisions | documented |
| The contract as C1 and B1 left it | `docs/specs/openapi.yaml`, plan D13 | documented |
| What exists today: harness, seeds, stubs, existing release tests | code at `6a314cd7`, cited in §7 | #observed |
| Defaults where the spec is silent or contradicts itself or the code | §12 | #assumption |

No `docs/business-model/` area covers tracker issues or releases, so cross-feature rows come from the spec
and the code. The spec's `## Testing` says "Unit tests: the issue rules as a decision table"; the plan binds
that to B3 (`IssueReleaseRulesTests`), which this plan records as TP-049.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/036-stacks-and-open-releases-55dce9`, planned against `6a314cd7` (C1, B1 landed). G1 records the commit it ran | detected: `git log` |
| Contract | `openapi.yaml`, `info.version` `0.1.0-mock`, as C1 left it | detected: `docs/specs/openapi.yaml` (plan D13 lists where it differs from the spec) |
| Database schema | V20 (`V19__stacks.sql`, `V20__release_rebuild.sql`) | detected: `backend/db/migrations/` |
| Spec | 2026-12-20 | stated |
| Operations answering `501` today | nine: seven stack operations, `includeInRelease`, `excludeFromRelease` | detected: `backend/tests/Tcms.ContractTests/ContractRouteTableTests.cs:63`, plan B1 As built |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Database | `postgres:17` | detected: `Harness/PostgresFixture.cs`. RLS, the partial unique index and `lower(name)` indexes have no in-memory substitute |
| Component tests | jsdom `^28.1.0` | detected: `frontend/package.json:71` |
| Manual walk | one current desktop Chrome, local stack (`docker compose up --build`, `seed-demo-data`) | #assumption; the supported-browser matrix is `[TBD — product owner]` (OQ14) |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md`, "Run the gates locally" |

Mobile, other locales and screen sizes are not in the matrix: the plan changes no layout system.

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 | detected: `backend/global.json` |
| NUnit · RestSharp · Testcontainers.PostgreSql · Mvc.Testing · TimeProvider.Testing | 4.6.1 · 114.1.0 · 4.17.0 · 10.0.16 · 11.1.0 | detected: `backend/Directory.Packages.props` (fingerprint `70bbcec95f01`) |
| Node | v22.23.4 on the planning machine (`packages`: `>=22.12.0`) | detected: `node -v`; `packages/package.json` |
| Vitest · RTL | ^4.1.11 · ^16.3.2 | detected: `frontend/package.json`, `packages/package.json` |
| coverlet.collector · ReportGenerator | 10.1.1 · global tool in `backend/.config/dotnet-tools.json` | detected: `backend/Directory.Packages.props:50`, `backend/.config/dotnet-tools.json:5` |

## 3. Scope

**In scope**

| Item | Basis ref | Why it matters |
|---|---|---|
| Add a stack, first version, default Main | AC1, AC4 | the starting point of every project |
| Who may manage stacks | AC2 | a CI key or Member must not reshape the plan |
| Name uniqueness in any case | AC3 | CI matches stack names as text |
| Exactly one open release per active stack | AC5 | every other rule assumes it |
| Stack on an issue; assistants and CI | AC6, AC7 | the data the readers count |
| Release only for a stack's open release; targeting vs in; moving stack | AC8, AC9, AC10 | the new model |
| Edit the open release; `NextVersion` | AC11, AC12 | proposed versions F8 reuses |
| Rename, archive, unarchive, delete | AC13–AC16 | nothing that shipped is lost |
| Release list | AC17 | the one place every stack's state shows |
| Counted set: readiness and burn-up | AC18 | one predicate, two readers |
| Results by stack and version | AC19 | CI passes strings |
| Roadmap, calendar, overview | AC20, AC21 | re-based on the open release |
| Repository's stack | AC22 | a hint F5 and F7 read |
| CLI and MCP | AC23 | the assistant's path |
| Isolation | AC24 | another client's plan |
| Imports | AC25 | released history kept, unreleased listed |
| Data migration over releases that issues point at | spec `## Data model`, plan D5, D14 | data loss on upgrade |
| Audit row and `StackChanged` per stack change; issue history | spec `## Components` | the record of who changed the plan |

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Browser e2e suite | none exists (searched `playwright.config.*`, `e2e/`; plan D4) | the repository gets one |
| The cut and closing transitions, `release:cut` | F8 and F10; F3 builds the columns, the index and `NextVersion` only. Cut and Closed rows are seeded past the API | F8 lands |
| Board and the In release column, merged-PR placing, AI choosing the stack | F4, F5, F7 | those land |
| Performance and load | no number is stated | one is |
| A separate security pass (`qa-security`) | no task runs it; authorization, isolation and credential rows (TP-038, TP-039, TP-043, TP-047, TP-052, TP-071, TP-077) are the cover | the owner asks |
| Accessibility audit | no criterion names it; keyboard reorder is a functional row (TP-086) | a criterion does |
| Hotfix or parallel release lines | not modelled (system plan D7) | — |

**Deferred** (open questions in §12; no test asserts them until answered)

| Item | Reason | Target |
|---|---|---|
| Unarchive of a stack with no release left | "the version after its last one" has no last (OQ3) | owner |
| Delete after the only issue carrying a stack let go of it | "ever carried" against what the service can test (OQ4) | owner |
| Release description while Cut or Closed | API rule and screen text differ (OQ5) | owner |
| Where an import report lists unreleased versions | no field in `ImportRun` (OQ1) | owner / C1 |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation |
|---|---|---|---|
| R-01 | A stack has zero or two open releases: a race, an unarchive, a rename or reorder that forgets one. The index holds "at most one"; "at least one" is the service's | M × H | TP-016–TP-021 |
| R-02 | An issue is counted twice, or counted in a stack it left; readiness and burn-up disagree because the predicate text drifted (D11) | H × H | TP-049, TP-053–TP-055, TP-057–TP-060 |
| R-03 | A stack is archived or deleted over live work: an issue targeting the open release, a cut release, a soft-deleted issue | M × H | TP-019, TP-026–TP-029, TP-033 |
| R-04 | Results count for the wrong stack or none, silently; a rename breaks CI matching | M × H | TP-061–TP-063 |
| R-05 | V20 deletes releases: issues, test runs and `issue_fact` are left inconsistent on an instance that held data | M × H | TP-081 |
| R-06 | The wrong credential reshapes the plan: a Member, assistant or CI key manages stacks or edits a release; another company's stack is read | M × H | TP-038, TP-039, TP-043, TP-047, TP-052, TP-071, TP-077 |
| R-07 | A removed operation (create, delete, publish) still answers, or an old client gets a misleading answer | L × M | TP-034, TP-079 |
| R-08 | The spec and the code disagree where a test needs a literal: no home for the import report's version list (OQ1), Azure DevOps brings no versions (OQ2) | certain × M | §12; TP-072–TP-075 |
| R-09 | Web screens drift from the server: a delete offered that the server refuses, a picker that offers an archived stack, an empty state that hides a failed read | M × M | TP-084–TP-098 |

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API acceptance | every API-observable criterion, permissions, isolation, concurrency, the readers | yes, written before the behaviour (red until B2–B4) | `qa-api-dotnet` (Q1) |
| Backend unit | `NextVersion`, the issue-rule decision table, the shared counted-set predicate | yes | `be-dotnet` (B2, B3, B4) |
| Component and journey (RTL) | S1, the issue's fields, release list and detail, roadmap, calendar, overview, J1–J4 | yes | `fe-react` (FE1, FE2) |
| Package tests | CLI commands and MCP tools under contract conformance | yes | `tooling-engineer` (T1) |
| Manual walk | real drag, the screens against the real server, J1–J4 as Manager and as Member | no | `fe-react` (G1) |
| Telemetry smoke | spans of B2–B4's endpoints | yes | `fe-react` (G1) |
| Case design | steps for every row | document | `qa-test-case-designer` (TD2) |

The weight is on API acceptance: the risks are an invariant ("exactly one"), counts that two readers must
agree on, and authorization, which need the real database. A journey is automated at component level only
(D4), so the walk is the one check that the screens and the server agree, and the only proof of real
drag-to-reorder.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit + Testcontainers Postgres 17: `TcmsAppFactory`, `ApiClient`, `ApiTest`, `Seed` | `backend/tests/Tcms.IntegrationTests/Acceptance/Stacks/` (new folder) | detected: `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit | `backend/tests/Tcms.Tracker.UnitTests/` (`NextVersionTests.cs`, `StackRulesTests.cs`, `IssueReleaseRulesTests.cs` are new), `Tcms.Reporting.UnitTests`, `Tcms.Execution.UnitTests` | detected (projects); files new |
| Schema | NUnit over `ScratchDatabase` | `Tcms.IntegrationTests/Schema/` | detected: `StackReleaseSchemaTests.cs`, `ReleaseRebuildMigrationTests.cs` |
| Component and journey | Vitest + RTL over `fetch` doubles checked against `openapi.yaml` | beside each component and screen under `frontend/src/` | detected: `frontend/src/test/` (`fixtures.ts`, `contractDoubles.ts`, `TestProviders.tsx`) |
| Package | Vitest | `packages/{client,cli,mcp}/src/*.test.ts` | detected |
| Telemetry smoke | shell | `deploy/local/smoke.sh` | detected (plan §4) |
| Manual walk | a browser | — | stated: plan D4 |

Every gate runs locally, with Docker running (plan §4). Q1's gate is
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Stacks."`.

What the API harness already does, and Q1 builds on:

- A host per fixture, a shared `FakeTimeProvider` (`Harness/TcmsAppFactory.cs:24`; `WithSettings` `:65`,
  `SessionFor` `:85`). Moving the shared clock also ages sessions, so a test that needs a dated row sets it
  by SQL (the `Seed.StackedReleaseAsync` way) or takes a host of its own.
- Personas: `Seed.TrackerCompanyAsync`, `TrackerProjectAsync`, `TrackerMemberAsync(…, RoleIds.Manager | Member |
  AutomationService, …)` as `Tracker/ReleaseEndpointTests.cs:25` does; an assistant is
  `Seed.ProjectApiTokenAsync(…, RoleIds.Agent, …)` as `Acceptance/TwoRoles/CredentialReachTests.cs:277`
  does, or `Api.Assistants(session).ConnectAsync` (`:36`); a CI credential `ApiTokens.IssueForCiAsync`
  (`Harness/Clients/ApiTokenClient.cs:31`).
- A release or stack row past the API: `Seed.StackedReleaseAsync` (`Harness/Seed.Delivery.cs:19`). It writes
  an **OPEN** release in a stack of its own named `Stack of <version>` at position 1, and every seeded
  project already holds "Main" with `1.0.0`.

To build in Q1 (each is a `new` seam in the rows below): a `StackClient` (seven operations, raw and typed)
and `includeInRelease`/`excludeFromRelease` on `TrackerIssueClient` or `IssueClient`; a seeder for **CUT**
and **CLOSED** releases and for a stack with chosen name and position (no operation can make either); a
`StacksWorld` (two Acme projects, an Umbra project, one person per role, an assistant, a CI credential); a
probe that counts `OPEN` releases per stack and lists `issue.stack_id`/`release_included_at`; an outbox
delivery step so `issue_fact` is filled before burn-up is read (the `Harness/TrackerEventDelivery.cs` and
`OutboxFlow.cs` pattern); and a Jira-shaped snapshot with versions in `FakeImportSource`.

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Release client | `Harness/Clients/ReleaseClient.cs` | list, get, update, readiness, roadmap; no create, delete or publish (B1). Reusable; no stack filter parameters yet |
| Release flow and seed | `Harness/ReleaseFlow.cs`, `Harness/Seed.Delivery.cs:19` | reusable; the stacked-release seed is OPEN only |
| Issue clients and filing | `Harness/Clients/IssueClient.cs`, `TrackerIssueClient.cs`, `Harness/IssueBodies.cs`, `IssueFlow.cs` | reusable; no stack, release-state or include/exclude methods |
| Repository client | `Harness/Clients/ProjectRepositoryClient.cs` | `AddRawAsync`, `EditRawAsync`; no `stackId` helper |
| Ingestion | `Harness/Clients/IngestionClient.cs:14`, `Harness/IngestionBodies.cs` | reusable; no `releaseStack` in the bodies |
| Analytics client | `Harness/Clients/AnalyticsClient.cs` (`BurnUpAsync`) | reusable |
| Import harness | `Harness/FakeImportSource.cs`, `Harness/ImportFixture.cs`, `ImportFlow.cs` | reusable; `FakeImportSource` carries issues, projects, statuses, no versions yet |
| Audit and row probes | `Harness/AuditEventReader.cs`, `TrackerProbe.cs`, `SqlSession.cs` | reusable |
| Role personas | `Acceptance/TwoRoles/TwoRolesTest.cs`, `TwoRolesWorld.cs` | the pattern for a world per test |
| Web doubles and factories | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient,permissions}.ts*` | reusable; C1 added `stack`, `stackRef`, `stackInput`, `stackUpdate`, `stackOrder`, `roadmapLane` (plan C1 As built) |
| Package fixtures and conformance | `packages/client/src/test/fixtures.ts`, `shapesContract.test.ts`, `cli/src/writeConformance.test.ts`, `mcp/src/writeConformance.test.ts` | reusable |
| CI lane | `.github/workflows/ci.yml`, `tests.yml` | integration tests only nightly; the web CI runs the smoke set, which leaves out `src/features/**` |

Already covered (read this session; statuses are against the new model):

| Feature surface | Existing test | Evidence (file:line) |
|---|---|---|
| A second `OPEN` release in one stack is refused by `uq_release_open_per_stack`; an open one beside a cut one is fine; two stacks open at once | `StackReleaseSchemaTests` | `backend/tests/Tcms.IntegrationTests/Schema/StackReleaseSchemaTests.cs:65`, `:75`, `:87` |
| A version is unique per stack in any case | `StackReleaseSchemaTests` | `…/Schema/StackReleaseSchemaTests.cs:100` |
| "Main" with `1.0.0` is seeded once, not twice, and not again after an archive | `StackReleaseSchemaTests` | `…/Schema/StackReleaseSchemaTests.cs:153`, `:172`, `:186` |
| V20 leaves only Main's open release, a Main stack per project, `stack_id NOT NULL`, validated CHECKs | `ReleaseRebuildMigrationTests` | `…/Schema/ReleaseRebuildMigrationTests.cs:48`, `:60`, `:72`, `:84` |
| `stack` has RLS, `FORCE` and the isolation predicate | `SchemaConventionTests` | `…/Schema/SchemaConventionTests.cs:75`, `:95` |
| The nine unmapped operations are counted | `ContractRouteTableTests` | `backend/tests/Tcms.ContractTests/ContractRouteTableTests.cs:63` |
| A CI credential is 403 (not 404) on list, readiness and roadmap | `ReleaseEndpointTests` | `backend/tests/Tcms.IntegrationTests/Tracker/ReleaseEndpointTests.cs:47` |
| PATCH leaves absent fields alone | `ReleaseEndpointTests` | `…/Tracker/ReleaseEndpointTests.cs:65` |
| Anonymous is 401 on list, get, patch, readiness, roadmap | `ReleaseEndpointTests` | `…/Tracker/ReleaseEndpointTests.cs:133-141` (the eight rows) |
| Roadmap answers the seeded Main lane and no epics | `ReleaseEndpointTests` | `…/Tracker/ReleaseEndpointTests.cs:84` |
| Results for another version do not count | `ReleaseReadinessTests` | `…/Tracker/ReleaseReadinessTests.cs:132` (partial: version text only, no stack) |
| Readiness arithmetic over the old story-level set | `ReleaseReadinessTests` | `…/Tracker/ReleaseReadinessTests.cs:31`–`:112` (partial: asserts the set B4 replaces; B1 says some are built but unrun) |
| Burn-up late scope; isolation; anonymous 401 | `AnalyticsIsolationTests` | `…/Reporting/Analytics/AnalyticsIsolationTests.cs:27`, `:46`, `:103` (partial: scope line only, no done line on `release_included_at`) |
| A Member's assistant does Member work, not Manager work | `CredentialReachTests` | `…/Acceptance/TwoRoles/CredentialReachTests.cs:30`, `:56` |
| `issue_fact` is written only by the tracker; carries type, level and counting | `IssueFactProjectionTests` | `…/Tracker/IssueFactProjectionTests.cs:42`, `:57` (partial: no `stack_id`, no `release_included_at`) |
| Web release list, detail, calendar, roadmap, overview, new page | `ReleaseListPage.test.tsx`, `ReleaseDetailPage.test.tsx`, `CalendarView.test.tsx`, `RoadmapView.test.tsx`, `ProjectOverviewPage.test.tsx`, `ReleaseNewPage.test.tsx` | `frontend/src/features/releases/`, `frontend/src/features/projects/` (old model; B1/C1 left them failing to compile, FE1/FE2 rewrite them) |
| Stale on arrival | `ReleaseEndpointTests` `Should_AnswerAFieldError_When_AnIssueTargetsAReleaseThatIsNotTheProjects` | `…/Tracker/ReleaseEndpointTests.cs:113`: posts `releaseId`, which C1 replaced with `release: TARGET\|NONE`; B2 and B3 gates both run this class (§12 OQ11) |

Uncovered (searched `Tcms.IntegrationTests/**` for `stack`, `Stack`, `includeInRelease`, `releaseStack`,
`release_included_at`): every stack operation, issue stack and release state, include and exclude, results
by stack, `resultsWithoutStack`, the repository stack, imported versions, and the Stacks screen. A search of
`ImportFixture.cs`, `FakeImportSource.cs` and the import tests for `version` and `release` found no
versions in the fake source.

## 8. Environments & test data

| Environment | Purpose | Access / accounts | External deps |
|---|---|---|---|
| Testcontainers, in-process host | API and unit tests | personas seeded per fixture | none |
| jsdom | RTL | `fetch` doubles | none |
| Node | package tests | stubbed `fetch` | none |
| Local stack | G1's walk and the telemetry smoke | `seed-demo-data` accounts (the script prints the sign-in addresses and the shared password) | Docker, Postgres, Keycloak |

Test data: each fixture seeds its own company and project; a second company and a second project in the
first are needed for AC24, and a project the caller holds no grant on. Stack names and versions are literals
chosen for the boundary they prove: names of 1, 40 and 41 characters; "backend" against "Backend"; versions
`2.4.0`, `4.2.0`, `v3.0`, `2.4.1-rc.1`, `7`, `nightly`. Counts are asserted as the literals of the staged
issues (one story and its task in one release is 1, not 2). Cut and Closed releases are inserted by SQL with
fixed `cut_at` and `closed_at`.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Test cases | `qa-test-case-designer` (TD2) | `docs/test-cases/036-stacks-and-open-releases.md` |
| API acceptance tests | `qa-api-dotnet` (Q1) | `backend/tests/Tcms.IntegrationTests/Acceptance/Stacks/` |
| Unit tests | `be-dotnet` (B2, B3, B4) | `backend/tests/Tcms.{Tracker,Reporting,Execution}.UnitTests/` |
| CLI and MCP tests | `tooling-engineer` (T1) | `packages/{cli,mcp}/src/` |
| RTL tests | `fe-react` (FE1, FE2) | `frontend/src/features/{settings,tracker,releases,projects,analytics}/` |
| Walk record, unverified list, coverage figures | `fe-react` (G1) | the plan's As built and `Status:` |

## 10. Scenarios

**Coverage** is against what exists on 2026-12-20: `existing` = already automated (§7), `extend` = the
client, component or test file exists and the scenario does not, `new` = the seam is built first.
**Level:** API = acceptance over HTTP, unit, RTL = component or journey, pkg = CLI or MCP, schema, walk.
Q1's class is named after the executor row; an arm that needs a later task's code sits in that task's class,
so each build task's gate goes green (B2: `StackLifecycle`, `StackAccess`, `OpenReleaseInvariant`,
`ReleaseEditAndList`, `RepositoryStack`, `ImportedReleases`; B3: `IssueStack`, `TargetAndInclude`; B4:
`ReleaseReaders`). `ReleaseIsolation` goes green with whichever arms exist; each arm names its task.

**Journeys and the walk**

| ID | Scenario (behavior, not steps) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1 settings part: a Manager adds Backend (first version 2.4.0), adds Frontend, drags Frontend above Backend; the list shows both in that order with their open releases | journey | RTL | use-case | P1 | new | `fe-react` FE1 | AC1, AC2 |
| TP-002 | J1 release part: Releases shows two groups in stack order, each with its open release (2.4.0 and 1.0.0) | journey | RTL | use-case | P1 | extend | `fe-react` FE2 | AC1, AC17 |
| TP-003 | J2 issue part: a Member opens an issue, picks Backend, sees "Targeting Backend 2.5.0"; the action switches it to "In the release" | journey | RTL | use-case | P1 | extend | `fe-react` FE1 | AC6, AC8, AC9 |
| TP-004 | J2 release part: Move in on release detail lists the issue under In the release and the figure's done line is labelled "In the release" | journey | RTL | use-case | P1 | extend | `fe-react` FE2 | AC9, AC18 |
| TP-005 | J3: a Member opens Backend's open release, changes the version to 3.0.0 and sets a date; list, roadmap and calendar show it at once from one cache | journey | RTL | use-case | P1 | extend | `fe-react` FE2 | AC11, AC20 |
| TP-006 | J4: a Manager archives "Mobile" with an empty open release; it leaves the issue picker and the main release groups, and its old releases sit under "Archived stacks" | journey | RTL | use-case | P1 | new | `fe-react` FE2 (the archive action itself: FE1, TP-085) | AC14 |
| TP-007 | API journey: a Manager adds Backend 2.4.0; a Member files, tags and targets an issue, moves it in; release list, readiness and burn-up show it (target 1 then in 1) | journey | API | use-case | P1 | new | `qa-api-dotnet` TargetAndInclude | AC1, AC6, AC9, AC18 |
| TP-008 | J1–J4 walked on the local stack as a Manager and as a Member: real drag, screens against the real server | journey | walk | use-case | P1 | new | `fe-react` G1 | J1, J2, J3, J4; AC1, AC9, AC11, AC14 |
| TP-009 | J1 walk: Add Backend 2.4.0 and Frontend, reorder by real drag and by keyboard, Releases shows two groups | journey | walk | use-case | P1 | new | `fe-react` G1 | J1; AC1, AC17 |
| TP-010 | A CLI and MCP session: an assistant lists stacks, sets an issue's stack, targets the open release, moves it in, reads the release by stack and version; a Manager's CLI adds and archives a stack | journey | pkg | use-case | P1 | extend | `tooling-engineer` T1 | AC23 |

TP-008 stands for J1–J4 as one record; TP-009 repeats J1's drag because jsdom proves events, not a pointer
(plan D4). J2–J4 each have their RTL row (TP-003–TP-006) and are walked inside TP-008.

**Rules, state and data**

| ID | Scenario (behavior, not steps) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-011 | A Manager adds "Backend": 201 with the stack and its open release `1.0.0`; it is listed with `openRelease` and appears in the release list | rule | API | use-case | P1 | new | `qa-api-dotnet` StackLifecycle | AC1 |
| TP-012 | Adding with first version `4.2.0` gives the open release `4.2.0` | rule | API | EP | P1 | new | `qa-api-dotnet` StackLifecycle | AC1 |
| TP-013 | A repeated `createStack` with one `Idempotency-Key` answers the first stack and adds none | interaction | API | error guessing | P2 | new | `qa-api-dotnet` StackLifecycle | AC1 (API surface) |
| TP-014 | A project made through the API starts with one active stack "Main", position 0, with an open release `1.0.0` | rule | API | use-case | P1 | new | `qa-api-dotnet` StackLifecycle | AC4 |
| TP-015 | At schema and migration level: Main is seeded once, not again after an archive; every existing project gets Main and `1.0.0` in V20 | data | schema | EP | P1 | existing | `Tcms.IntegrationTests` `StackReleaseSchemaTests.cs:153`, `:172`, `:186`; `ReleaseRebuildMigrationTests.cs:60` | AC4 |
| TP-016 | Exactly one `OPEN` release per active stack and none for an archived one, read by SQL after each of: add, rename, reorder, archive, unarchive, delete of another stack | state | API | state transition | P1 | new | `qa-api-dotnet` OpenReleaseInvariant | AC5 |
| TP-017 | Two parallel `createStack` calls with different names: both succeed, each stack has one open release | concurrency | API | error guessing | P1 | new | `qa-api-dotnet` OpenReleaseInvariant | AC5 |
| TP-018 | Two parallel `unarchiveStack` calls on one archived stack: afterwards exactly one open release; neither answers 500 | concurrency | API | error guessing | P1 | new | `qa-api-dotnet` OpenReleaseInvariant | AC5, AC15 |
| TP-019 | Parallel `archiveStack` and a Member targeting the stack's open release: either the archive is refused with the count, or the target is refused; never an issue pointing at a deleted release | concurrency | API | error guessing | P1 | new | `qa-api-dotnet` OpenReleaseInvariant | AC5, AC14 |
| TP-020 | The database refuses a second `OPEN` release for one stack; an open one beside a cut one is accepted | data | schema | EP | P1 | existing | `Tcms.IntegrationTests` `StackReleaseSchemaTests.cs:65`, `:75`, `:87` | AC5 |
| TP-021 | The same operations on a stack of another project or company never change this stack's open release (a 404 changes nothing) | state | API | error guessing | P2 | new | `qa-api-dotnet` OpenReleaseInvariant | AC5, AC24 |
| TP-022 | A name differing only in capitals ("backend" after "Backend") is 409 `stack-name-taken` naming the name; no second stack | rule | API | EP | P1 | new | `qa-api-dotnet` StackLifecycle | AC3 |
| TP-023 | Two parallel adds of one name in different cases: one 201, one 409, never 500, one stack | concurrency | API | error guessing | P1 | new | `qa-api-dotnet` StackLifecycle | AC3 |
| TP-024 | A stack name of 1 and 40 characters is accepted; blank and 41 are 400 on `name`; the same name in another project is accepted | field | API | BVA 3-value | P2 | new | `qa-api-dotnet` StackLifecycle | AC3 (spec `## Data model`; OQ6) |
| TP-025 | A Manager renames a stack: its releases (`stackName`), issues (`stack.name`) and repositories show the new name; renaming "backend" to "Backend" on the same stack succeeds; renaming into another stack's name is 409 | rule | API | state transition | P1 | new | `qa-api-dotnet` StackLifecycle | AC13, AC3 |
| TP-026 | Archive an empty-open-release stack with no cut release: it leaves the active list (present with `includeArchived`), its open release is deleted, `openRelease` is null, its Closed releases stay readable, issues tagged with it still show it | rule | API | state transition | P1 | new | `qa-api-dotnet` StackLifecycle | AC14 |
| TP-027 | Archive with 0, 1 and 2 issues in the open release (targeting counts as holding): 0 succeeds; 1 and 2 are 409 `stack-in-use` naming 1 and 2; nothing changes | rule | API | BVA | P1 | new | `qa-api-dotnet` StackLifecycle | AC14 |
| TP-028 | Archive with a cut release and an empty open one: 409 `stack-in-use` naming the cut version | rule | API | decision table | P1 | new | `qa-api-dotnet` StackLifecycle | AC14 |
| TP-029 | Archiving a stack whose tagged issues sit in no release (stack set, release none) or in a Closed release: allowed, the issues keep the stack | rule | API | decision table | P2 | new | `qa-api-dotnet` StackLifecycle | AC14 |
| TP-030 | Unarchive opens a new release with `NextVersion` of the stack's last: last `2.4.0` gives `2.5.0`; a taken `2.5.0` gives `2.6.0`; the stack is active again with one open release | rule | API | state transition | P1 | new | `qa-api-dotnet` StackLifecycle | AC15, AC12 |
| TP-031 | Unarchive of an active stack, and of a stack archived with no release left, answer a defined status and never a second open release | rule | API | error guessing | P2 | new | `qa-api-dotnet` StackLifecycle | AC15, AC5 (OQ3) |
| TP-032 | Delete a stack that never carried an issue: 204, stack and empty open release gone; a repository that named it now has no stack | rule | API | state transition | P1 | new | `qa-api-dotnet` StackLifecycle | AC16, AC22 |
| TP-033 | Delete is 409 `stack-has-history` (message says archive) when an issue carries it, when a soft-deleted issue carried it, and when it has a Cut or Closed release; each with its own case | rule | API | decision table | P1 | new | `qa-api-dotnet` StackLifecycle | AC16 |
| TP-034 | Create, delete and publish of a release have no operation: each answers a refusal (not 2xx), creates nothing, and the contract lists none | interaction | API | error guessing | P2 | new | `qa-api-dotnet` ReleaseEditAndList; contract arm existing `Tcms.ContractTests` `ContractRouteTableTests.cs:63` | AC17 (OQ12) |
| TP-035 | Every stack change writes an audit row and raises `StackChanged` in the company's scope | interaction | API | EP | P2 | new | `qa-api-dotnet` StackLifecycle | spec `## Components` (Stacks) |
| TP-036 | The stack list shape: `issueCount` is the live issues carrying it, `openRelease` is `{id, version, status}` and null only while archived, position order is the Manager's order | data | API | EP | P2 | new | `qa-api-dotnet` StackLifecycle | AC1, AC14 (spec `## API surface`) |
| TP-037 | Reorder with every active stack once reorders; a missing, duplicated or archived id is 422 and nothing moves; an unknown id is 404 | rule | API | decision table | P1 | new | `qa-api-dotnet` StackAccess | AC5, AC24 (plan B2) |
| TP-038 | Add, rename, reorder, archive, unarchive, delete: Manager succeeds; Member, a Member's assistant, a Manager's assistant and a CI credential are 403 on each, cell by cell; each refusal changes nothing and leaves no audit row | rule | API | role × action | P1 | new | `qa-api-dotnet` StackAccess | AC2 |
| TP-039 | Reading the stack list is 200 for a Manager, a Member, an assistant and a CI credential (`project:read`); anonymous is 401 on all seven operations | rule | API | role × action | P1 | extend | `qa-api-dotnet` StackAccess (anonymous rows extend `ReleaseEndpointTests.cs:133`) | AC2 |
| TP-040 | A Member edits the open release's version, target date and description; fields absent are left alone; clearing the date sends null | rule | API | EP | P1 | extend | `qa-api-dotnet` ReleaseEditAndList (partial: `ReleaseEndpointTests.cs:65`) | AC11 |
| TP-041 | Version `2.4.0` is 409 `release-version-taken` (naming it) when Backend already has `2.4.0`, in any case, and accepted when only Frontend has it; keeping one's own version, or changing its case, is accepted | rule | API | decision table | P1 | new | `qa-api-dotnet` ReleaseEditAndList | AC11 |
| TP-042 | Editing version or target date of a Cut or Closed release is 422 `release-frozen`; nothing changes | rule | API | state transition | P1 | new | `qa-api-dotnet` ReleaseEditAndList | AC11 (spec `## Error handling`) |
| TP-043 | A release edit by a Manager, Member and Member's assistant is 200; by a CI credential 403 (reads already 403); another project's or company's release is 404 | rule | API | role × action | P1 | extend | `qa-api-dotnet` ReleaseEditAndList (partial: `ReleaseEndpointTests.cs:47`) | AC11, AC24 |

TP-024 is the BVA for the 1–40 rule; the refusal status for 0 and 41 is not stated (OQ6).

**Issues, release state and the readers**

| ID | Scenario (behavior, not steps) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-044 | A Member sets and clears a stack on a story, task, bug, spike and sub-task, on create and on edit; the response carries `stack` and the issue lists it | rule | API | EP | P1 | new | `qa-api-dotnet` IssueStack | AC6 |
| TP-045 | A stack on an epic (type level `EPIC`, found by level, not name) is 422 `epic-has-no-stack` on create and edit; the epic is unchanged | rule | API | decision table | P1 | new | `qa-api-dotnet` IssueStack | AC6 |
| TP-046 | An archived stack cannot be set (422 `stack-archived`); an issue already carrying it keeps it and can be edited otherwise or cleared | rule | API | decision table | P1 | new | `qa-api-dotnet` IssueStack | AC6, AC14 |
| TP-047 | An assistant and a CI credential set and clear a stack, at create and edit, and get the same refusals (epic, archived) as a Member | rule | API | role × action | P1 | new | `qa-api-dotnet` IssueStack | AC7 |
| TP-048 | No stack, `release: TARGET` is 422 `release-needs-stack`; with a stack it targets that stack's open release and not another stack's open release of the same version; `NONE` clears it | rule | API | decision table | P1 | new | `qa-api-dotnet` IssueStack | AC8 |
| TP-049 | The issue-rule decision table over level (epic, other) × stack (none, active, archived) × release (none, open, cut, closed) × intent (target, include, exclude, change stack, clear stack): each cell is its named refusal or its result, including `release-not-open` and `release-wrong-stack`, which no API input can trigger | rule | unit | decision table | P1 | new | `be-dotnet` B3 (`IssueReleaseRulesTests`) | AC6, AC8, AC10 (D13) |
| TP-050 | Targeting shows `releaseState` TARGETING and counts as `targetingCount` 1 / `includedCount` 0; listed under the release by `listIssues?releaseId`; include shows IN (1 / 0 swapped); exclude returns it to TARGETING | state | API | state transition | P1 | new | `qa-api-dotnet` TargetAndInclude | AC9 |
| TP-051 | Include on an issue with a stack but no release targets the open release first, then sets it in; include twice and exclude on a targeting issue do not fail | state | API | state transition | P2 | new | `qa-api-dotnet` TargetAndInclude | AC9 (OQ8) |
| TP-052 | Include and exclude: Member, assistant and CI credential succeed; anonymous 401; an issue of another company or ungranted project 404; no stack 422 `release-needs-stack`; an epic 422; a Cut or Closed release 422 `release-frozen` | rule | API | role × action | P1 | new | `qa-api-dotnet` TargetAndInclude | AC9, AC7, AC24 |
| TP-053 | Changing a targeting issue's stack Backend → Frontend moves it to Frontend's open release, still targeting; an included one moves still in | rule | API | state transition | P1 | new | `qa-api-dotnet` IssueStack | AC10 |
| TP-054 | Clearing the stack clears release and state; the old release's counts drop by one; a stack with no release gains none by a change of stack | rule | API | state transition | P1 | new | `qa-api-dotnet` IssueStack | AC10 |
| TP-055 | A stack change to an archived stack, or while the issue is in a Cut or Closed release, is 422 and changes nothing; a story's tasks are not moved by its stack change | rule | API | decision table | P2 | new | `qa-api-dotnet` IssueStack | AC10 (OQ9) |
| TP-056 | The issue's history records each stack, target and include change as field changes, and `IssueFactProjection` writes `stack_id`, `release_assigned_at` and `release_included_at` | interaction | API | EP | P1 | extend | `be-dotnet` B3 (`IssueFactProjectionTests.cs:57` extended); history arm `qa-api-dotnet` IssueStack | spec `## Components` (Issues) |
| TP-057 | The counted set: a story and its own task in one release count once; a task whose story is in another release counts in its own; an epic never; targeting and in both count as scope, only in as done. Staged literal totals | rule | API | decision table | P1 | new | `qa-api-dotnet` ReleaseReaders | AC18 |
| TP-058 | Readiness and burn-up give the same scope for the same release, and one predicate text sits in `ReadinessService` and `DeliveryFacts` (a test compares them) | rule | unit | error guessing | P1 | new | `be-dotnet` B4 | AC18 (D11) |
| TP-059 | Burn-up's scope line steps on `release_assigned_at`, its done line on `release_included_at`: moving an issue in raises done, out lowers it; the figure is read after the projection ran | state | API | state transition | P1 | extend | `qa-api-dotnet` ReleaseReaders (partial: `AnalyticsIsolationTests.cs:27`) | AC18 |
| TP-060 | A readiness read shows targeting issues in scope and not done, and says "not ready" until every counted issue is in and its cases pass | rule | API | state transition | P1 | extend | `qa-api-dotnet` ReleaseReaders (partial: `ReleaseReadinessTests.cs:76`, `:92`) | AC18 |
| TP-061 | Results naming `--stack Backend --release 2.4.0` count for Backend 2.4.0 and not for Frontend 2.4.0; the stack name matches in any case | rule | API | decision table | P1 | new | `qa-api-dotnet` ReleaseReaders | AC19 |
| TP-062 | Results naming only `2.4.0`: counted when one stack has that version; for neither stack when two do, and `resultsWithoutStack` equals their count on both releases' readiness and `ReleaseTests`; matched for none when no stack has it | rule | API | decision table | P1 | new | `qa-api-dotnet` ReleaseReaders | AC19 |
| TP-063 | Results naming a stack that does not exist (a renamed stack's old name) count for no release and are not in `resultsWithoutStack` | rule | API | error guessing | P2 | new | `qa-api-dotnet` ReleaseReaders | AC19, AC13 (OQ7) |
| TP-064 | A run made by hand carries `releaseStack`; a cloned run does not; the stack stays text | data | API | EP | P3 | extend | `qa-api-dotnet` ReleaseReaders (`RunClient`) | AC19 (D13) |
| TP-065 | The roadmap has one lane per active stack in stack order and none for an archived one; each open release sits at its target date, one without a date is listed in its lane with a null date | rule | API | decision table | P1 | extend | `qa-api-dotnet` ReleaseReaders (partial: `ReleaseEndpointTests.cs:84`) | AC20 |
| TP-066 | An epic is on a release when any descendant (child or grandchild) targets or is in it; an epic with none, or with no dates, is in "Unscheduled"; a Cut release is drawn at `cut_at`, a Closed one at `closed_at` | rule | API | decision table | P1 | new | `qa-api-dotnet` ReleaseReaders | AC20 (spec `## Components`) |
| TP-067 | The roadmap, list and readiness are 200 for a Manager, a Member and a Member's assistant, 403 for a CI credential (existing) | rule | API | role × action | P2 | existing | `Tcms.IntegrationTests` `ReleaseEndpointTests.cs:47` | AC20 |
| TP-068 | A `cut_at` of 23:30 UTC on 31 December is drawn on 31 December, not the next day | temporal | API | BVA | P3 | new | `qa-api-dotnet` ReleaseReaders | AC20 (OQ10) |

**Lists, repositories, imports, isolation, migration**

| ID | Scenario (behavior, not steps) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-069 | The release list is ordered by stack position, then Open, Cut, Closed newest first; `?stackId` and `?status` filter and combine; an archived stack's releases are still listed | rule | API | decision table | P1 | new | `qa-api-dotnet` ReleaseEditAndList | AC17, AC14 (OQ13) |
| TP-070 | A Manager sets a repository's stack through `PATCH`; the list shows `stackId`; absent leaves it, null clears it | rule | API | EP | P1 | new | `qa-api-dotnet` RepositoryStack | AC22 |
| TP-071 | A Member, a Member's assistant and a CI credential cannot set a repository's stack (403); an archived stack is refused (assumption OQ15); a stack of another project is 404 | rule | API | role × action | P1 | new | `qa-api-dotnet` RepositoryStack | AC22, AC24 |
| TP-072 | A Jira import with released versions makes one archived stack "Imported" (made on first need) with each released version a Closed release at import time, holding its issues; a second import reuses it and does not trip `release-version-taken` | rule | API | state transition | P1 | new | `qa-api-dotnet` ImportedReleases | AC25 |
| TP-073 | Issues of unreleased versions arrive with no stack and no release; no release is made for them | rule | API | EP | P1 | new | `qa-api-dotnet` ImportedReleases | AC25 |
| TP-074 | The import report lists the unreleased version names (home to be decided; OQ1), and the preview's `fixVersions` total agrees with what the run does | interaction | API | error guessing | P1 | new | `qa-api-dotnet` ImportedReleases | AC25 (OQ1) |
| TP-075 | An Azure DevOps import creates no release and does not fail (its source carries no versions today, OQ2) | rule | API | error guessing | P2 | extend | `qa-api-dotnet` ImportedReleases | AC25 (OQ2) |
| TP-076 | An issue naming a released and an unreleased version follows the one rule of `ImportWriteRules.cs:31` and its unreleased name is still reported; a project that already has an "Imported" stack of its own is handled without a 500 (OQ16) | rule | API | error guessing | P2 | new | `qa-api-dotnet` ImportedReleases | AC25 (OQ16) |
| TP-077 | Another company's stack or release, and a project the caller holds no grant on: read, patch, archive, unarchive, delete, reorder, include, exclude, list, roadmap, readiness all 404, cell by cell; stack ids of another project in an issue or repository edit are 404 | interaction | API | role × action | P1 | new | `qa-api-dotnet` ReleaseIsolation (stack arms in StackAccess) | AC24 |
| TP-078 | `stack` is under forced RLS with the isolation predicate | interaction | schema | EP | P2 | existing | `Tcms.IntegrationTests` `SchemaConventionTests.cs:75`, `:95` | AC24 |
| TP-079 | The `501` stubs are accounted for: nine today, two after B2, none after B3 | interaction | unit | EP | P3 | existing | `Tcms.ContractTests` `ContractRouteTableTests.cs:63` | R-07 |
| TP-080 | The stack list and the audit trail of one company never show another company's rows (`issueCount`, `openRelease`) | interaction | API | EP | P2 | new | `qa-api-dotnet` ReleaseIsolation | AC24 |
| TP-081 | V20 over a database whose releases have issues, test runs and `issue_fact` rows pointing at them: every release gone, issues keep no release, test runs keep `release_version` text, `issue_fact.release_id` and `release_assigned_at` are cleared | data | schema | error guessing | P1 | extend | `qa-api-dotnet` Q1 (`Schema/ReleaseRebuildMigrationTests.cs`; §12 OQ17) | R-05 (plan D5, D14) |

**NextVersion, the web, the packages**

| ID | Scenario (behavior, not steps) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-082 | `NextVersion`: `2.4.0` → `2.5.0`; `v3.0` → `v3.1`; `2.4.1-rc.1` → `2.5.0`; `7` → `8`; `nightly` → `nightly-next`; a version taken in the stack is skipped | rule | unit | EP | P1 | new | `be-dotnet` B2 (`NextVersionTests`) | AC12 |
| TP-083 | `NextVersion` keeps the segment count and prefix (`1.2.3.4` → `1.3.0.0`, `1.2` → `1.3`, `v1.0` → `v1.1`), drops pre-release and build, bumps again over several taken ones in any case, and never throws on `""`, `v`, `1.`, `.1`, huge segments (falls to `-next`) | rule | unit | BVA | P1 | new | `be-dotnet` B2 (`NextVersionTests`) | AC12 (OQ18) |
| TP-084 | S1: the list shows name, open release version, issue count and state in order; the Add dialog defaults to `1.0.0`; a 409 name-taken shows the server's naming; a 41-character name is refused before sending | rule | RTL | EP | P1 | new | `fe-react` FE1 | AC1, AC3 |
| TP-085 | S1: rename warns that CI results naming the old name stop matching; the row menu offers Archive or Unarchive by state; a 409 `stack-in-use` shows the count; Delete is offered only when the stack has no issues and the server's `stack-has-history` is shown with the archive hint if it refuses anyway | rule | RTL | decision table | P1 | new | `fe-react` FE1 | AC13, AC14, AC16 (OQ4) |
| TP-086 | S1: reorder by drag and by keyboard sends the full active order; a failed `PUT` restores the list | rule | RTL | state transition | P1 | new | `fe-react` FE1 | J1; AC5 |
| TP-087 | A Member sees no Stacks entry in the settings subnav and is turned away at the address; a Manager sees it | rule | RTL | role × action | P1 | new | `fe-react` FE1 | AC2 |
| TP-088 | Settings → Repositories: a Stack column with a picker of active stacks and "None", editable for a Manager only; the row shows the saved stack | rule | RTL | EP | P1 | extend | `fe-react` FE1 | AC22 |
| TP-089 | The issue's Stack picker is hidden for an epic (by level), offers active stacks and "None", and shows an archived stack read-only when the issue carries one | rule | RTL | decision table | P1 | extend | `fe-react` FE1 | AC6, AC14 |
| TP-090 | The Release field: absent with no stack; "Targeting" or "In the release" with the action to switch; a Cut or Closed release as a read-only name; picking another stack updates the field; a 422 reads in plain words | rule | RTL | state transition | P1 | extend | `fe-react` FE1 | AC8, AC9, AC10 |
| TP-091 | New issue: the Stack picker and a target-release choice; the created issue carries both | rule | RTL | EP | P2 | extend | `fe-react` FE1 | AC6, AC8 |
| TP-092 | `ReleaseStatus` and the issue release states have labels in `lib/labels.ts` (`satisfies Record`); no "Planned" or "Released" remains in a screen | rule | RTL | EP | P2 | extend | `fe-react` FE1, FE2 | AC17 |
| TP-093 | Release list: groups in stack order, open release first with version, date, description, in and targeting counts and a readiness meter, then Cut, then Closed newest first; archived stacks collapsed at the end; stack and state filters live in the URL | rule | RTL | decision table | P1 | extend | `fe-react` FE2 | AC17, AC14 |
| TP-094 | No "New release" or "Mark released" anywhere; `/projects/:id/releases/new` redirects to the list; `ReleaseNewPage` and its test are gone; `routeMeta` and `noVelocity` tests follow only that route | rule | RTL | error guessing | P1 | extend | `fe-react` FE2 | AC17 |
| TP-095 | With no active stack the list says "Add your first stack in Settings → Stacks" (a link for a Manager, the sentence alone for a Member); a failed read is a failure, not that empty state | rule | RTL | role × action | P1 | extend | `fe-react` FE2 | AC4 |
| TP-096 | Release detail: Member edits version, date and description while Open; read-only once Cut or Closed; two lists, "Move in"/"Move out" for `issue:write` only; "results posted without a stack" with its count | rule | RTL | state transition | P1 | extend | `fe-react` FE2 | AC9, AC11, AC19 (OQ5) |
| TP-097 | Roadmap: a lane per active stack, each open release at its date, one with no date listed in its lane with no date; calendar: open on its target date, cut on its cut day, closed on its closed day, each with the stack's name | rule | RTL | decision table | P1 | extend | `fe-react` FE2 | AC20 |
| TP-098 | Project overview: one line per active stack with the open release's version, target date and in / targeting counts; none for an archived stack | rule | RTL | EP | P1 | extend | `fe-react` FE2 | AC21 |
| TP-099 | CLI: `stack list`, and as a Manager `stack add|rename|archive|unarchive|delete`; a stack is given by name, never a bare id; an unknown name lists the stacks | rule | pkg | EP | P1 | extend | `tooling-engineer` T1 | AC23 |
| TP-100 | CLI: `issue create|edit --stack NAME|none` and `--release target|in|none` (in is the include call); `release list [--stack] [--state]`; `release show STACK [VERSION]` (STACK alone is the open release); `release edit STACK [VERSION]`; `result post --stack` | rule | pkg | EP | P1 | extend | `tooling-engineer` T1 | AC23, AC19 |
| TP-101 | CLI: `release create` and `release publish` are gone and fail as unknown commands | rule | pkg | error guessing | P2 | extend | `tooling-engineer` T1 | AC23 (spec `### Command line and MCP`) |
| TP-102 | MCP: `tcms_read_release` by `stack` (and `version`, default the open release) and a stack list with neither; `tcms_write_release` has only `update`; `tcms_write_issue` takes `stack` and `release` (`target`, `in`, null); the results tool takes `stack`; a bare id is never asked of a model | rule | pkg | EP | P1 | extend | `tooling-engineer` T1 | AC23 |
| TP-103 | `shapesContract` and the write-conformance suites agree with the contract: the offered properties leave `UNOFFERED`, no operation is unmapped | rule | pkg | EP | P2 | existing | `tooling-engineer` T1 (`packages/client/src/test/shapesContract.test.ts:87`) | AC23 |
| TP-104 | A refusal (`stack-in-use` with its count, `release-frozen`, `epic-has-no-stack`) reads in the CLI and MCP in the server's words | rule | pkg | error guessing | P2 | extend | `tooling-engineer` T1 | AC23 |
| TP-105 | The new endpoints' spans (`StackWriteSpan` and the release and issue spans) are found by the smoke | interaction | walk | error guessing | P2 | extend | `fe-react` G1 | plan §4 |

Field rows are TP-024, TP-064, TP-083: 3 of 105, within the one-third bound. Technique tally: every `AC<k>`
has at least one row (see the matrix below), every role-by-action table is one row per table and is expanded
cell by cell by TD2, BVA is 3-value on the name length and archive count and 2-value elsewhere.

### Traceability

| AC | Rows | AC | Rows |
|---|---|---|---|
| AC1 | TP-001, 002, 007, 009, 011, 012, 013, 036, 084 | AC14 | TP-006, 019, 026–029, 036, 046, 069, 085, 089, 093 |
| AC2 | TP-001, 038, 039, 087 | AC15 | TP-018, 030, 031 |
| AC3 | TP-022, 023, 024, 025, 084 | AC16 | TP-032, 033, 085 |
| AC4 | TP-014, 015, 095 | AC17 | TP-002, 034, 069, 092, 093, 094 |
| AC5 | TP-016–021, 031, 037, 086 | AC18 | TP-004, 007, 057–060 |
| AC6 | TP-003, 044–047, 049, 089, 091 | AC19 | TP-061–064, 096, 100 |
| AC7 | TP-047, 052 | AC20 | TP-005, 065–068, 097 |
| AC8 | TP-003, 048, 049, 090, 091 | AC21 | TP-098 |
| AC9 | TP-003, 004, 007, 050–052, 090, 096 | AC22 | TP-032, 070, 071, 088 |
| AC10 | TP-049, 053–055, 090 | AC23 | TP-010, 099–104 |
| AC11 | TP-005, 040–043, 096 | AC24 | TP-021, 037, 043, 052, 071, 077, 078, 080 |
| AC12 | TP-030, 082, 083 | AC25 | TP-072–076 |
| AC13 | TP-025, 063, 085 | J1–J4 | TP-001–TP-006, TP-008, TP-009 |

AC4's empty state is TP-095 (FE2) and its "Main" half TP-014 and TP-015. AC12 is `be-dotnet` B2's unit table
(TP-082, TP-083); TP-030 is its one API appearance. The task's binding (Q1 for AC1–AC11, AC13–AC20, AC22,
AC24, AC25; B2 for AC12; T1 for AC23; FE1 and FE2 for AC4's empty state, AC21 and the journeys; G1's walk
for J1–J4) holds: every Q1 row above names a Q1 class listed in plan task Q1, except TP-081 (§12 OQ17).
AC21's only automated proof is TP-098 (the counts it shows are proved by TP-050 and TP-057).

## 11. Definition of Ready and Definition of Done

**Ready — testing may start when**

- [ ] C1 and B1 are on the branch: V20 applies, the nine new operations answer `501`, and create, delete and
      publish of releases have no endpoint (`git log` shows both; `dotnet build Tcms.slnx` is clean)
- [ ] Docker is running and `Tcms.IntegrationTests`' existing suites pass, the one known red apart
      (`ExportTablesTests`, 033 D47); `Tcms.ContractTests`' reds are the four B1 named (plan B1 As built)
- [ ] The Q1 harness gaps in §6 ("To build in Q1") are accepted as part of Q1's scope
- [ ] OQ1–OQ5 in §12 are answered, or their assumptions stand
- [ ] For the walk only: the local stack runs this branch and is seeded with `seed-demo-data`

**Done — testing is finished when**

- [ ] Every AC1–AC25 and J1–J4 has at least one passing row
- [ ] Every P1 row is executed and passing; every `new` and `extend` P1 row outside the walk is automated
- [ ] No Q1 test is red. One believed wrong stays red as a dated `D<n>`, and this line stays unticked until
      the user decides
- [ ] G1's gate is green: every .NET test project, the frontend build, lint and full suite, the packages
      build, lint, tests and release pack (the known red above apart, named in `Status:`)
- [ ] Branch coverage of the changed files is at least 80% in each of the three stacks
- [ ] TP-105's spans are found by `deploy/local/smoke.sh`
- [ ] TP-008 and TP-009 are walked as a Manager and a Member, or each is listed as unverified in `Status:`
- [ ] TP-081 has run against a database that held releases with issues, runs and facts pointing at them
- [ ] Readiness and burn-up share one predicate text and TP-058 compares them
- [ ] 0 open blocker or major defects; each minor accepted by name
- [ ] Every §12 question is answered, or accepted by the owner in the delivery note

## 12. Assumptions & open questions

| # | Question, and the assumption planned on | Who answers |
|---|---|---|
| OQ1 | AC25 says the import's report lists the unreleased version names. `ImportRun` (`docs/specs/openapi.yaml:21885`) has `releasesCreated` and `droppedFields` and no list of names; `ImportPreviewTotals.fixVersions` still reads "Each becomes a release" (`:21755`). #assumption: names go in `droppedFields` (`name`, `fieldType`, `valueCount`, `reason`), so no contract change; TP-074 asserts that. If the owner wants a field, C1 changes | owner; `tooling-engineer` |
| OQ2 | AC25 names Azure DevOps, but its source builds `FixVersions: []` (`backend/src/Tcms.Tracker/Imports/AzureDevOpsImportSource.cs:166`) and the fake source has no versions. #assumption: only Jira can bring versions; TP-075 asserts Azure makes none and fails nothing | owner |
| OQ3 | AC15 unarchives "with the version after its last one", but archiving an unused stack deletes its only release, so nothing is last. #assumption: `1.0.0` (TP-031) | owner |
| OQ4 | AC16 refuses delete once a stack "ever carried" an issue; the service tests `issue.stack_id` rows (soft-deleted included) and the stack's non-empty-open releases. An issue that carried it and later cleared it leaves no trace there. #assumption: such a stack stays deletable. Also, `Stack` has `issueCount` but no "has history" flag, so the screen cannot know when Delete is refused: #assumption it offers Delete at `issueCount` 0 and shows the server's refusal (TP-085) | owner; B2 |
| OQ5 | The spec lets a Member edit "description" on a Cut release (`ReleaseService.Update`, Components) but the release-detail screen says read-only once Cut or Closed. #assumption: the API allows a description edit, the screen does not; TP-042 asserts only version and date frozen | owner |
| OQ6 | AC3 and the data model give 1–40 characters; no status is stated for 0 or 41. #assumption: 400 on field `name`, whitespace trimmed first | B2 |
| OQ7 | A result naming a stack that does not exist (a renamed one) counts for none. The spec says the rename is "shown by the without a stack / unmatched count", yet `resultsWithoutStack` is defined as results posted without a stack. #assumption: not in that count; TP-063 asserts it, and DOC1 and the rename warning say so | owner |
| OQ8 | A second `include`, `exclude` on a targeting issue, and the `release_included_at` of an issue whose stack changes while in. #assumption: both are no-ops that answer 200, an existing stamp is kept, a stack change keeps the state; no row asserts the timestamp | B3 |
| OQ9 | Changing a story's stack does not move its tasks (no cascade is stated). #assumption: no cascade; the counted set then shows the story and task in different releases (TP-055) | owner |
| OQ10 | The day a `cut_at` or `closed_at` falls on is the UTC day. #assumption; the browser may show another day | owner |
| OQ11 | `ReleaseEndpointTests.cs:113` still posts `releaseId` (replaced by `release` in C1) and expects `releaseId` 400; both B2's and B3's gates run it. #assumption: B3 rewrites it for `release: TARGET` (and Q1's TP-048 covers it); B2's gate will show it red until then | B2, B3 |
| OQ12 | The status of the removed create, delete and publish paths: a route that no longer exists on a path that still has GET answers 404 or 405 (plan D9 says 404). #assumption: TP-034 asserts "refused, not 2xx, nothing created" and Q1 records the code seen | Q1 |
| OQ13 | Whether `listReleases` includes an archived stack's releases (spec: "its releases stay readable", "Archived stacks are shown collapsed"; `ReleaseSummary` has no archived flag). #assumption: included, the screen groups by the stack list's `archivedAt` | owner |
| OQ14 | Supported browsers, `[TBD]`; the walk uses one desktop Chrome | product owner |
| OQ15 | A repository's stack set to an archived stack. #assumption: refused 422 `stack-archived`, as an issue's | B2 |
| OQ16 | An import into a project that already has an "Imported" stack the Manager made, and an issue that names both a released and an unreleased version. #assumption: no 500, no second stack of that name, no second open release; the exact choice is whatever B2 builds and Q1 records | B2 |
| OQ17 | TP-081 extends `Schema/ReleaseRebuildMigrationTests.cs` (B1's file), outside the classes Q1's block lists. The plan's Q1 text also says "seven classes" and then names ten. #assumption: Q1 adds TP-081 in that file and builds all ten; the plan's block needs the file named | Q1 owner |
| OQ18 | `NextVersion` of an uppercase `V` prefix, of `nightly-next` (second bump), and a numeric segment above `int`. #assumption: `V` is not a prefix (so `-next`), `nightly-next-next`, a huge segment falls to `-next` | B2 |

Cross-feature note: the spec's `## Testing` says the issue rules are a unit decision table; D13 notes that
`release-not-open` and `release-wrong-stack` cannot be triggered by `TARGET | NONE`. They are therefore tested
only at unit level (TP-049), and a later feature that accepts a release name must add API rows.

## 13. Review

| Check | Result |
|---|---|
| Scope closed: every AC1–AC25 in exactly one of in / out / deferred | pass: all in scope; the four deferred items (§3) are sub-questions of AC14–AC16, AC11, AC25 with their rows planned on an assumption |
| Every `existing` / `detected` claim cites a path read this session | pass: §6, §7 and the rows cite files read on 2026-12-20; line numbers from `grep -n` |
| Every executor resolves | pass: `qa-api-dotnet`, `be-dotnet`, `fe-react`, `tooling-engineer`, `qa-test-case-designer`, and suite names `Tcms.IntegrationTests`, `Tcms.ContractTests` |
| Every `#assumption` is an open question | pass: OQ1–OQ18 |
| Ready and Done are checkable by looking | pass |
| Gaps found in the basis | OQ1, OQ2 (spec against contract and code); OQ11 (a stale existing test); OQ17 (plan text) |
