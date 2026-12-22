# Test Plan — Issue sorting: area, audience, stack and plain summary (040)

**Covers:** `docs/specs/2026-12-20-issue-sorting-design.md` AC1–AC21 and journeys J1–J3
**Plan version:** 1 · 2026-12-22 (task TD1 of `docs/plans/040-issue-sorting.md`)

## 1. Overview & references

An issue that is created or changed gets an area (or a proposed one), an audience, a stack and one plain
summary line. A person or their assistant sets or corrects each; only a signed-in person confirms. Where
no AI is connected it is all done by hand.

Headline risks: **automation overwriting what a person checked** (or a token passing as a person), a run
reaching another project's issues or writing into a frozen release, and the Feature → Area rename losing
case classification. The third thing no test here can show is answer quality against a real model (AC21).

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC21; "What sorting may write"; error table; J1–J3, S1–S3; endpoint map | the spec | documented |
| Names, numbers, `SortRequest.Mark`, confirmed rule, task split | plan 040 §2, D1–D11 | documented |
| Harness and existing coverage | code at `2662f2e1` and `7f3ad2c1`, cited in §6–§7 | #observed |
| Plan 039's AI jobs and helpers | merged into the plan branch as `7f3ad2c1`, while this plan was being written | #observed |
| Defaults where the spec is silent | §12 | #assumption |

No `docs/business-model/` area covers tracker issues or releases, so cross-feature rows (frozen releases,
`NEEDS_STACK`, imports, reports, export) come from the spec, plans 036–039 and the code.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/040-issue-sorting-5b2698`, base `7f3ad2c1` (039 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Contract | `docs/specs/openapi.yaml` `0.1.0-mock`, as C1 leaves it | detected: `openapi.yaml:4` |
| Database | `V24__assist.sql` is the latest; this plan adds `V25__issue_sorting.sql`, number provisional (D8) | detected |
| Spec | 2026-12-20, sha256 `1b27b9ccbb71` | detected |
| Sorting model (AC21 only) | `claude-sonnet-5-5` | stated: plan E1 |

**Tested on**

| Platform | Versions | Why |
|---|---|---|
| Database | `postgres:17` (Testcontainers) | detected: `compose.yaml:68`, `Harness/PostgresFixture.cs`. RLS, checks, the flatten migration |
| Component tests | jsdom `^28.1.0` | detected: `frontend/package.json`. No browser is in the matrix: nothing is driven in one (D10) |
| Node | `>=22.12.0`; 22.23.4 on this machine | detected: `packages/package.json`, `node -v` |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md` |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 | detected: `backend/global.json` |
| NUnit · RestSharp · Testcontainers.PostgreSql · Mvc.Testing · TimeProvider.Testing | 4.6.1 · 114.1.0 · 4.17.0 · 10.0.16 · 11.1.0 | detected: `backend/Directory.Packages.props` |
| Vitest · RTL · coverage-v8 | `^4.1.11` · `^16.3.2` · `^4.1.11` | detected: `frontend/package.json`, `packages/package.json` |
| promptfoo | `[TBD — E1 pins it]` (OQ9) | absent: no `backend/evals/` |

## 3. Scope

**In scope:** AC1–AC21 and J1–J3, one row per criterion in §10.1, each with its scenarios; plus the
spec's error table, the `V25` flatten of existing Feature data and the rename's effect on case screens,
filters, dashboard and reports.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Grouping a release by area or audience (F8), mapping cases by area (F12), board filters and card changes | spec "Out" | their plans |
| AI suggesting audiences or new stacks | spec "Out" | — |
| A walk of J1–J3, a local stack, a browser e2e suite, a telemetry smoke | D3, D10: nothing is checked by hand | a browser harness exists |
| The agent gateway's own run loop | plan 039's; the model is played by `take`/`apply` calls | — |

**Deferred (owner's, after the plan)**

| Item | Reason | Target |
|---|---|---|
| AC21 scored against the real model | needs the owner's key; E1 delivers the suite | plan 040 "Go-live checks" (TP-098) |
| One real run with plan 039's gateway and a server agent | needs a deployed gateway and a vendor key | same |

## 4. Risks driving the plan

| ID | Risk | L×I | Mitigation (rows) |
|---|---|---|---|
| R1 | Sorting or a token overwrites or confirms what a person decided | M×H | a row per cell of the write table; token and person on every write (TP-011–022, TP-034) |
| R2 | A run reaches another project's or company's issues; hostile issue text steers a write | L×H | TP-037–039, TP-070 |
| R3 | A frozen (cut or closed) release changes under its testers; sorting puts an issue into a release | M×H | TP-025–028 |
| R4 | The flatten loses or merges case classification | M×H | a migrated scratch database (TP-047–049) |
| R5 | The queue loses an issue, loops, or spends a budget unasked | M×M | attempts, revision, one job per project, no import queueing |
| R6 | A screen or report still says Feature, or a retired value still shows | H×L | TP-045, TP-046, TP-052 |
| R7 | The rename turns existing tests red outside every task's gate | H×M | TP-099, OQ3 |

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API (in-process host, real Postgres) | the criteria's server halves, the write rules, events and jobs | yes | `qa-api-dotnet`: Q1, Q2, Q3 |
| Web journey (Vitest + RTL, fetch doubles) | J1–J3 and the screens' halves | yes | `fe-react`: Q4 |
| Package (Vitest, fetch doubles) | the CLI and MCP halves of AC5 | yes | `tooling-engineer`: Q5 |
| LLM evaluation | AC21 | suite yes, run by the owner | `qa-llm-dotnet`: E1 |
| Whole set, coverage, contract and schema conformance | what only the set shows | yes | `be-dotnet`: G1 |
| Unit and component | branches (≥ 80%, measured once in G1) | yes | B2, B3, B4, T1, FE1, FE2 with their own code; not inventoried here |

No performance, accessibility or security-review lane: the plan has no task for one. Isolation is tested
in the API lane (R2).

## 6. Harness & tooling

Paths are under `backend/tests/Tcms.IntegrationTests/` unless they start elsewhere.

| Level | Framework · runner | Where | Status |
|---|---|---|---|
| API acceptance | NUnit on `SuiteSetup` (`SuiteSetup.cs:13`), `ApiTest`, `TcmsAppFactory` with `FakeTimeProvider` (`Harness/TcmsAppFactory.cs:26`) | `backend/tests/Tcms.Acceptance.040Q{1,2,3}/` until G1 folds them into `Acceptance/Sorting/` | harness **detected**; the projects are **proposed** by D10 and `docs/specs/parallel-work-rules.md` |
| Unit | NUnit | `backend/tests/Tcms.{Tracker,Project,Repository}.UnitTests/` | detected, `Tcms.Assist.UnitTests` included |
| Web | Vitest + RTL | `frontend/src/features/tracker/SortingJourneys.test.tsx` | harness detected (`frontend/src/test/`), file proposed |
| Packages | Vitest | `packages/{cli,mcp}/src/sorting.acceptance.test.ts` | harness detected (`src/test/harness.ts` in each), files proposed |
| Evaluation | promptfoo | `backend/evals/sorting/` | proposed (D4) |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly | `.github/workflows/` | detected |

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Issue API, comments, rank, move, include | `Harness/Clients/IssueClient.cs:16`–`:261`, `Harness/IssueFlow.cs:19` | reuse; new fields go through `CaseBody` |
| Lists | `Harness/Clients/ClassificationClient.cs:13`–`:68`, `Harness/Seed.Project.cs:78` (`FeatureValueAsync`) | reuse |
| Personas | `Harness/Seed.Issue.cs:15`–`:43`; `Harness/Seed.Ingestion.cs:38` (`ProjectApiTokenAsync`); `Harness/Clients/AssistantClient.cs:10` | reuse |
| Stacks and frozen releases | `Harness/Seed.Stack.cs`, `Acceptance/Stacks/StacksSeeder.cs` | reuse |
| Merged pull requests, outbox drain | `Acceptance/PullRequests/PullRequestFlow.cs:29`–`:121`, `OutboxDrain.cs:18` | reuse. The Q projects reference this assembly, so these are public reach, not copies |
| History | `Harness/Clients/AuditEventClient.cs:24` | reuse |
| Import | `Harness/ImportFlow.cs:10`, `Harness/Clients/ImportClient.cs:34` | reuse |
| Migrating old data | `Harness/ScratchDatabase.cs:20` (`MigrateTo`), `:34` (`MigrateToLatest`) | reuse; stop before the `*__issue_sorting.sql` number, read from the file name |
| Telemetry assertions | `Tenancy/OutboxTelemetryTests.cs:56` (in-memory exporter) | pattern |
| AI jobs, server agent, gateway claim | `Acceptance/Assist/AssistTest.cs` (`SaveAgentAsync`, `ClaimAsync`, `ReportAsync`, AI host), `Harness/AssistProbe.cs:53`, `Harness/Clients/AssistClient.cs` | reuse (`AssistTest.cs:40`, `:74`, `:213`, `:247`, `:267`; the AI host's settings `:100`) |
| Web doubles | `frontend/src/test/fixtures.ts`, `contractDoubles.ts`, `TestProviders.tsx`, `queryClient.ts` | reuse; C1 adds the shapes |
| AI work page | `frontend/src/features/assistant/AiWorkPage.tsx` | detected; FE2 adds the button |
| BDD, page objects, browser e2e | searched `*.feature` under tests, `*Page.ts`, `playwright.config.*`, `e2e/` | none |

**Already covered.** No test covers any sorting behaviour (the migration, the seven operations, the job and
the tool do not exist). These touch the surface and are the regression floor:

| Surface | Existing test | What it misses / what breaks |
|---|---|---|
| Who may write a project list | `Project/ClassificationValueWriteEndpointTests.cs:72`, `:97` | keyed to `feature` and a two-level tree; no `audience`, no `appliesTo` |
| New project's seeded dimensions | `Project/ProjectCreateEndpointTests.cs:382` | asserts `feature` |
| Served vocabulary | `Project/ProjectConfigurationEndpointTests.cs:25`, `:81`, `:101` | asserts `feature`, hierarchical |
| Case filters, dashboard, report selection | `Repository/CaseListEndpointTests.Filters.cs`, `Repository/DashboardEndpointTests.cs`, `Reporting/AggregateSelectionTests.cs:38` | `featureId`/`featureIds` |
| Web labels | `frontend/src/features/cases/{CaseFilterBar,ClassificationPicker,CaseEditorPage}.test.tsx`, `features/settings/ClassificationSettingsPage.test.tsx:34` | fixtures keyed `feature`, label "Feature" |
| Tenant columns, EF model | `Schema/SchemaConventionTests.cs:17`, `Schema/SchemaModelTests.cs:11` | cover the new columns as they are |
| Contract against server | `backend/tests/Tcms.ContractTests` | stubs satisfy it until B2–B4 |

## 8. Environments & test data

| Environment | Purpose | Accounts | External deps |
|---|---|---|---|
| In-process host + Testcontainers Postgres | Q1–Q3, G1 | seeded per test (fresh ids) | none; the model is `take`/`apply` calls; GitHub is signed deliveries from `PullRequestFlow` |
| jsdom | Q4, FE | permission fixtures | fetch doubles |
| Vitest node | Q5, T1 | token in env | fetch doubles |
| Owner's machine | TP-098 | `ANTHROPIC_API_KEY` | the real vendor, **only here** |

Test data: seeded through the harness, never a shared row. Two projects in one company and one in another
for isolation; personas Member, Manager, assistant token, server-agent token (039), CI token.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/040-issue-sorting.md` |
| Case suite | `qa-test-case-designer` (TD2) | `docs/test-cases/040-issue-sorting.md` |
| API acceptance tests | `qa-api-dotnet` (Q1–Q3) | the three Q projects, then `Acceptance/Sorting/` |
| Journey tests · package tests | `fe-react` (Q4) · `tooling-engineer` (Q5) | §6 |
| Evaluation | `qa-llm-dotnet` (E1) | `backend/evals/sorting/` |
| Coverage report, `Status:` of unverified items | `be-dotnet` (G1) | `backend/TestResults/coverage/`, the plan |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/040-issue-sorting.md` |

## 10. Scenarios

### 10.1 Every criterion, its executor and its halves

A split criterion names each half. Splits D10 does not name are marked † (plan 040 D13).

| AC | Carried out by | Rows |
|---|---|---|
| AC1 new issue gets the four values | **Q3** (create → job → answers) | TP-004, TP-005 |
| AC2 what re-sorts, what does not | **Q3** | TP-050–056 |
| AC3 no server agent | **Q3**: the one waiting entry, a Member's run on their key · **Q4**: the "Run on my key" row | TP-006, TP-003 |
| AC4 AI off | **Q1**: four values set and changed by hand · **Q4**: no screen mentions sorting. † **Q3**: nothing is enqueued | TP-007, TP-008, TP-057 |
| AC5 anyone sets or corrects | **Q1**: API writes · **Q4**: the issue page · **Q5**: MCP and CLI | TP-009, TP-001, TP-077–080 |
| AC6 suggested against confirmed | **Q1**: person and assistant by hand · † **Q2**: set by sorting · † **Q4**: the Suggested mark | TP-011–014, TP-017, TP-001 |
| AC7 confirm | **Q1**: a Member confirms, a token cannot · † **Q4**: the Confirm button | TP-015, TP-016, TP-001 |
| AC8 confirmed values kept | **Q2** | TP-018–021 |
| AC9 stack, release, epic | **Q2** | TP-022–025 |
| AC10 cut or closed release | **Q2** | TP-026–028 |
| AC11 proposed area | **Q2**: API · † **Q4**: shown on the issue and the settings page | TP-029–031, TP-002 |
| AC12 accept and dismiss | **Q2**: API, Member refused · **Q4**: a Member sees no action, can still give one issue an area | TP-032–036, TP-002, TP-058 |
| AC13 the lists | **Q1** · † **Q4**: "J2" (proposals); add, rename, retire screens are the existing settings tests plus FE1's component tests. † **Q2**: sorting may refill a retired value | TP-040–044, TP-002 |
| AC14 Area where Feature was | **Q1**: data kept and flat, `appliesTo`, case write refusal, report document · **Q4**: case form, filters, dashboard, report dialog | TP-045–049, TP-059 |
| AC15 one area, one audience | **Q1** | TP-060, TP-061 |
| AC16 queue unsorted | **Q2**: API · **Q4**: the button | TP-062–065, TP-003 |
| AC17 20 a run | **Q2**: 20 and the 21st · **Q3**: the rest by further runs | TP-066, TP-067 |
| AC18 changed during a run | **Q2** | TP-072 |
| AC19 history | **Q1**: hand edits and confirm · **Q2**: sorting rows and who it acted as | TP-068, TP-069 |
| AC20 own project, one tool | **Q2**: reads and writes · † **Q3**: the job's tool list | TP-037–039, TP-070, TP-071 |
| AC21 80% on 30 issues | **E1** builds and proves it can fail; **the owner** runs it | TP-097, TP-098 |

**G1** carries only what the whole set shows: TP-099–103. No criterion rests on G1 alone.

### 10.2 Inventory

Layer: journey · rule · state · data · interaction · temporal · concurrency · field. Coverage:
`extend` = the seam in §7 exists, the scenario does not; `new` = a seam must be built first; `existing`
= already automated. Executor is the task; its agent is in §5. Priority P1 = R1–R4 or a criterion's main
path.

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: open an issue, read the four values with their Suggested marks, Confirm; or pick another, saved and confirmed; a refused save restores the old value and says why | journey | web | use case | P1 | new | Q4 | J1, AC5–AC7 |
| TP-002 | J2: a proposed area with its count is added, renamed, mapped to an existing area or dismissed; an already-decided one refreshes the list; the issue shows "Proposed new area" | journey | web | use case | P1 | new | Q4 | J2, AC11–AC13 |
| TP-003 | J3: AI work → Sort unsorted issues → the waiting row → Run on my key; no key offers Add your key | journey | web | use case | P1 | new | Q4 | J3, AC3, AC16 |
| TP-004 | With a server agent and stacks, create an issue, claim the job, `take`, `apply`: area, audience, summary and stack are set, all suggested, nothing typed | journey | API | end to end | P1 | new | Q3 | AC1 |
| TP-005 | The same where no area fits and the project has no stacks: a proposed area instead, no stack | journey | API | decision table | P1 | new | Q3 | AC1 |
| TP-006 | No server agent: AI work lists one waiting entry however many issues wait; a Member claims it on their key and the issues are sorted | journey | API | use case | P1 | new | Q3 | AC3 |
| TP-007 | AI off: a Member sets all four by hand on create and edit, then changes each | journey | API | use case | P1 | extend | Q1 | AC4 |
| TP-008 | AI off: issue page, create form, settings and AI work say nothing about sorting | rule | web | negative | P1 | new | Q4 | AC4 |
| TP-009 | A Member sets and corrects area, audience, stack and summary by `PATCH`, and gives area and audience on create | rule | API | EP | P1 | extend | Q1 | AC5 |
| TP-010 | A person outside the project cannot set any of them | rule | API | role matrix | P2 | extend | Q1 | AC5 |
| TP-011 | A signed-in person's write marks each written field confirmed, a resend of the same value included; an absent member keeps its mark | rule | API | decision table | P1 | new | Q1 | AC6, R1 |
| TP-012 | An assistant's write leaves the field suggested, and turns a confirmed one back to suggested | rule | API | state transition | P1 | new | Q1 | AC6, spec state diagram |
| TP-013 | A field a person clears is confirmed empty; one a token clears is not confirmed | state | API | decision table | P1 | new | Q1 | AC6, AC8 |
| TP-014 | A stack set by automation (a delivering pull request's repository) is never confirmed; one a person sets is | rule | API | decision table | P2 | extend | Q1 | AC6, plan B2 |
| TP-015 | Confirm marks every suggested value confirmed and changes no value; with nothing suggested it is harmless | rule | API | state transition | P1 | new | Q1 | AC7 |
| TP-016 | Confirm with an assistant, CI or server-agent token is `403` and changes nothing | rule | API | role matrix | P1 | new | Q1 | AC7, error table |
| TP-017 | What sorting applies is listed in `suggested` | rule | API | EP | P1 | new | Q2 | AC6 |
| TP-018 | Area confirmed: not overwritten by a live name (`skipped: confirmed`) | rule | API | decision table | P1 | new | Q2 | AC8 |
| TP-019 | Audience confirmed: not overwritten; unconfirmed: overwritten | rule | API | decision table | P1 | new | Q2 | AC8 |
| TP-020 | Summary confirmed: not overwritten; unconfirmed: overwritten | rule | API | decision table | P1 | new | Q2 | AC8 |
| TP-021 | Confirmed empty (a person cleared it) stays empty, for each of the four; a person confirms between `take` and `apply` and that value holds | state | API | state transition | P1 | new | Q2 | AC8, R1 |
| TP-022 | Stack: empty is filled; set by anyone, suggested or confirmed, is kept (`already-set`) | rule | API | decision table | P1 | new | Q2 | AC9 |
| TP-023 | An epic gets area, audience and summary and no stack (`epic`) | rule | API | EP | P1 | new | Q2 | AC9 |
| TP-024 | Sorting changes no issue's release, whatever it sets | rule | API | negative | P1 | new | Q2 | AC9 |
| TP-025 | A merge waiting on `NEEDS_STACK` still waits after sorting gives the stack | interaction | API | cross-feature | P1 | extend | Q2 | AC9, spec "What sorting may write" |
| TP-026 | An issue in a cut release: every field skipped `frozen`, nothing changes | state | API | state table | P1 | extend | Q2 | AC10 |
| TP-027 | The same for a closed release | state | API | state table | P1 | extend | Q2 | AC10 |
| TP-028 | `take` stops the wait of a frozen issue and of one with nothing fillable; neither is handed out; creating or editing one in a frozen release never marks it waiting | state | API | state transition | P1 | extend | Q2 | AC10, AC16 |
| TP-029 | An unknown area name becomes the proposed area; the area stays as it was; the project's list is unchanged | rule | API | decision table | P1 | new | Q2 | AC11 |
| TP-030 | Names match without case: a live area in another case is applied, not proposed; a pending proposal is offered by `take` | rule | API | EP | P2 | new | Q2 | AC11 |
| TP-031 | Setting an existing area by hand, or sorting applying one, clears the proposal | state | API | state transition | P1 | new | Q2 | AC11, AC12 |
| TP-032 | Accept as is: the area is created and set, suggested, on every issue carrying the name, compared without case | rule | API | decision table | P1 | new | Q2 | AC12 |
| TP-033 | Accept renamed, and accept as an existing area (no new value); a `newName` already live is used, not duplicated | rule | API | decision table | P1 | new | Q2 | AC12 |
| TP-034 | A Member or a token without `project:settings` can neither accept nor dismiss (`403`); a Member can still give one issue an existing area | rule | API | role matrix | P1 | new | Q2 | AC12, R1 |
| TP-035 | Dismiss: every issue carrying the name loses it and stays without an area | rule | API | state transition | P1 | new | Q2 | AC12 |
| TP-036 | The list groups by name without case with `issueCount` and the first 20 keys, newest first; accept or dismiss of a name nobody carries is `404` | data | API | BVA | P2 | new | Q2 | AC12, error table |
| TP-037 | `apply` naming another project's issue is `not-found` and writes nothing there; another company's project is refused | rule | API | negative | P1 | new | Q2 | AC20, R2 |
| TP-038 | `take` hands out only its own project's issues, areas, audiences, stacks and proposals | rule | API | negative | P1 | new | Q2 | AC20 |
| TP-039 | A server agent of one project cannot `take` or `apply` in another | rule | API | role matrix | P1 | new | Q2 | AC20 |
| TP-040 | A Manager adds, renames and retires an area and an audience; a Member cannot | rule | API | role matrix | P1 | extend | Q1 | AC13 |
| TP-041 | A new project has audiences Customer facing, Operator facing, Internal and no areas | data | API | EP | P1 | extend | Q1 | AC13 |
| TP-042 | A retired area or audience reads as no value and no mark on the issue, and is gone from the test case | state | API | state transition | P1 | extend | Q1 | AC13 |
| TP-043 | After a retirement sorting may fill the field again, a confirmed mark not surviving it | state | API | state transition | P2 | new | Q2 | AC13, error table |
| TP-044 | `areaId` or `audienceId` that is retired, another project's, or of the other list is `400` | field | API | EP | P1 | extend | Q1 | AC13, spec validation |
| TP-045 | The vocabulary answers `appliesTo`: Area `BOTH`, Audience `ISSUE`, the others `CASE` | data | API | EP | P1 | extend | Q1 | AC14 |
| TP-046 | A case write naming an audience value is `400`; naming an area is kept | rule | API | decision table | P1 | extend | Q1 | AC14, AC15 |
| TP-047 | Migrating a database with a Feature tree: a child becomes `Payments › Refunds` with no parent, ids and case assignments kept | data | DB | migration | P1 | new | Q1 | AC14, R4 |
| TP-048 | The same migration: every existing project gains the Audience list with its three values | data | DB | migration | P1 | new | Q1 | AC13, spec seed |
| TP-049 | Case list `areaId`, the dashboard breakdown and report parameters `areaIds` count the classified cases as `featureId` did | data | API | EP | P1 | extend | Q1 | AC14 |
| TP-050 | Create queues; a change of title, description, or acceptance criteria queues | temporal | API | decision table | P1 | new | Q3 | AC2 |
| TP-051 | A change of type, and of parent, queues | temporal | API | decision table | P1 | new | Q3 | AC2 |
| TP-052 | A delivering pull request's merge queues | interaction | API | cross-feature | P1 | extend | Q3 | AC2 |
| TP-053 | A status move, a comment, a rank change and a label change queue nothing | temporal | API | negative | P1 | new | Q3 | AC2 |
| TP-054 | An import queues nothing | interaction | API | negative | P1 | extend | Q3 | AC2, R5 |
| TP-055 | A second change while a job is open adds no job; a finished run with issues still waiting adds one; none waiting adds none | state | API | state transition | P1 | new | Q3 | AC2, AC17 |
| TP-056 | A run that ends `FAILED` or `CANCELLED` queues no further job; a later change does | state | API | state transition | P2 | new | Q3 | error table, plan B4 |
| TP-057 | AI off: create, edit and "sort unsorted" enqueue no job | rule | API | negative | P1 | new | Q3 | AC4 |
| TP-058 | A Member sees proposals read-only (no Add, map or Dismiss) and gives an issue an existing area from its page | rule | web | role matrix | P1 | new | Q4 | AC12 |
| TP-059 | Case form, filters, dashboard and report dialog say Area, offer only lists that apply to cases, show no tree | rule | web | checklist | P1 | new | Q4 | AC14 |
| TP-060 | An issue holds one area and one audience: a second write replaces the first | rule | API | EP | P2 | new | Q1 | AC15 |
| TP-061 | A test case takes several areas and no audience | rule | API | EP | P2 | extend | Q1 | AC15 |
| TP-062 | "Sort unsorted" queues every issue missing a fillable value, old and imported ones included, and answers `queued`; `0` when none | rule | API | decision table | P1 | new | Q2 | AC16 |
| TP-063 | It leaves out cut and closed releases, deleted issues, and an issue whose only gaps are confirmed empty or an epic's stack | rule | API | decision table | P1 | new | Q2 | AC16, AC10 |
| TP-064 | A Member may call it; a person without `project:contribute` may not | rule | API | role matrix | P2 | new | Q2 | AC16 |
| TP-065 | The answered count is shown on AI work, and "nothing needed it" at 0 | state | web | EP | P2 | new | Q4 | AC16 |
| TP-066 | 21 waiting: `take` hands 20, longest waiting first, `remaining` 1; the next hands the 21st; `limit` 1 and 20 allowed, 0 and 21 refused | rule | API | BVA | P1 | new | Q2 | AC17 |
| TP-067 | With more than 20 waiting, further jobs run until none waits | temporal | API | state transition | P1 | new | Q3 | AC17 |
| TP-068 | History shows each hand edit with its changed fields and `issue.sorting_confirmed`, with the person | data | API | EP | P1 | extend | Q1 | AC19 |
| TP-069 | History shows what sorting set, and the user or agent it acted as | data | API | EP | P1 | extend | Q2 | AC19 |
| TP-070 | A description that orders other writes changes nothing beyond the four fields of its own project's waiting issues; `take` cuts it at 4,000 characters (3,999 · 4,000 · 4,001) | data | API | BVA + negative | P1 | new | Q2 | AC20, R2, plan §2 |
| TP-071 | A claimed `issues.sort` job allows exactly `tcms_write_sorting` | interaction | API | EP | P1 | new | Q3 | AC20 |
| TP-072 | An issue changed between `take` and `apply`: the answers are written where allowed and it stays waiting; `apply` with no or the same revision ends the wait | concurrency | API | state transition | P1 | new | Q2 | AC18 |
| TP-073 | Three runs take an issue and answer nothing: it is handed out 3 times, not a 4th, and is no longer `sortingPending` or counted | temporal | API | BVA | P1 | new | Q2 | error table, R5 |
| TP-074 | A change or "sort unsorted" after three attempts resets them and it is handed out again | temporal | API | state transition | P1 | new | Q2 | error table |
| TP-075 | Unknown audience or stack, and a missing or deleted issue, are skipped with their reason while the rest of the batch applies | rule | API | decision table | P1 | new | Q2 | error table |
| TP-076 | `take` returns, per issue, the fields it may fill and the context named in the spec (parent title, delivering pull request titles, criteria) | data | API | EP | P2 | new | Q2 | spec data flow |
| TP-077 | `tcms issue` create and edit take area, audience and summary by name; an unknown name is refused with the list | interaction | package | EP | P1 | extend | Q5 | AC5 |
| TP-078 | `tcms issue` reads show the values and which are suggested | data | package | EP | P2 | extend | Q5 | AC5, AC6 |
| TP-079 | `tcms_write_issue` takes the same by name; `tcms_write_sorting` `take` and `apply` pass names through and is a write tool | interaction | package | EP | P1 | new | Q5 | AC5, surface spec |
| TP-080 | Neither client offers a confirm action | rule | package | negative | P1 | new | Q5 | AC7 |
| TP-081 | `apply` with 20 results is taken and with 21 is `400`, nothing applied | field | API | BVA | P1 | new | Q2 | error table |
| TP-082 | `apply` with no results is `400` | field | API | BVA | P3 | new | Q2 | `SortingAnswers` 1–20 |
| TP-083 | A 200-character summary is stored, 201 is `400` in `apply`, nothing applied | field | API | BVA | P1 | new | Q2 | error table |
| TP-084 | A 201-character summary or one with a line break is `400` by hand | field | API | BVA | P2 | extend | Q1 | spec validation |
| TP-097 | The suite holds 30 issues (empty area list, proposals to reuse, an instructing description, too little text), loads, and fails on an echo provider below 80% for area or audience | data | eval | oracle check | P1 | new | E1 | AC21 |
| TP-098 | **Owner's go-live check, the only vendor call:** area and audience each ≥ 80% right | journey | eval | dataset | P1 | new | owner | AC21 |
| TP-099 | The whole .NET suite, the folded `Acceptance/Sorting/` beside it, the existing `feature` tests of §7 updated | interaction | all | regression | P1 | extend | G1 | R7 |
| TP-100 | New columns and renamed `area_ids` pass schema convention, EF model and company export tests | data | DB | conformance | P1 | existing | G1 | spec data model |
| TP-101 | Contract conformance and the three generated copies agree; no operation of this feature answers `501` | interaction | contract | conformance | P1 | existing | G1 | spec API surface |
| TP-102 | Frontend build, lint and full Vitest; packages build, lint, tests, pack | interaction | all | regression | P1 | existing | G1 | R7 |
| TP-103 | Branch coverage ≥ 80% over the plan's changed files in each stack | data | all | measurement | P1 | extend | G1 | plan §4 |

`TP-085`–`TP-096` are unused: the next free id is `TP-104`.

Layers, of 91 rows: journey 8, rule 37, state 11, data 14, interaction 9, temporal 6, concurrency 1,
field 5 (5%). Coverage: new 63, extend 25, existing 3.

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] `backend/src/Tcms.Assist/` and `V24__assist.sql` are on the plan branch (true since `7f3ad2c1`).
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q3: B1 has landed: `V25__issue_sorting.sql` exists, `Tcms.slnx` builds, the seven operations answer `501`. The harness has a build output; Docker runs for the task that first runs them.
- [ ] Q4, Q5: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC21 and no open question (read 2026-12-22: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row of §10.2 whose executor is a task has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] Every AC1–AC20 has at least one passing test; each half in §10.1 has its own.
- [ ] AC21: the suite of TP-097 exists and fails on the echo provider; the score itself is recorded as unverified until TP-098.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong is red with a dated `D<n>`.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the frontend build, lint, smoke and Vitest, and the packages build, lint, tests and `pack:release` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.040Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J3 (fetch doubles only, never against the server), the span `tracker.sorting.apply`, the counters `tcms.tracker.sorting.requests` and `.fields` unless a test asserts them, the one real run with plan 039's gateway, and AC21.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | Answered 2026-12-22: plan 039 was not on the base when this task started; it was merged (`7f3ad2c1`) before it ended | the seams of §7 as merged | TP-004–006, TP-050–057, TP-071 | — |
| OQ2 | The rendered report says "Failures by feature", column "Feature", filter entry "Features" (`Tcms.Reporting/AggregateExecutionReport.Sections.cs:166`, `:182`, `AggregateSelection.cs:144`). AC14 says reports say Area, and no task named it | plan D14: Q1 asserts the document, B2 changes the three strings | TP-049 | `qa-api-dotnet` (Q1), `be-dotnet` (B2) |
| OQ3 | Existing tests keyed to `feature` (§7) sit outside B1's, B2's and FE1's gate filters and stay red until G1 | G1 updates them; they are not Q tests | TP-099 | `be-dotnet` (G1) |
| OQ4 | The value write service accepts a `parentId` in any dimension (`Tcms.Project/ClassificationValueWriteService.cs:59`); may a Manager still nest an area? | #assumption: not asserted; screens offer no tree | TP-059 | spec owner |
| OQ5 | The dashboard response field is `byFeature`; the spec renames only `featureId` and `featureIds` | #assumption: the field keeps its name, the label says Area | TP-049, TP-059 | spec owner |
| OQ6 | May a signed-in person still edit or confirm the values of an issue in a cut or closed release? The spec bars sorting only | #assumption: the issue's ordinary edit rules apply; not asserted | TP-026 | spec owner |
| OQ7 | Does a suggested summary or value count as "missing" for "sort unsorted"? | #assumption: no, only an empty field a run may fill | TP-062, TP-063 | spec owner |
| OQ8 | Status of an `apply` with no results, and of `limit` outside 1–20 on `take` | #assumption: `400` | TP-066, TP-082 | `be-dotnet` (B3) |
| OQ9 | promptfoo version | `[TBD]`: E1 records it in `As built` | TP-097 | `qa-llm-dotnet` (E1) |
| OQ10 | No test asserts the span or the counters (D10) | listed unverified unless B3 adds one | — | `be-dotnet` (B3, G1) |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | AC14's report document had no owner | major | OQ2, plan D14, Q1 and B2 prompts amended |
| 2 | D10 binds AC20 whole to Q2, which cannot see the job's tool list (B4 builds it) | major | TP-071 to Q3, plan D13 |
| 3 | 039 was merged while this plan was written; its seams and paths were re-read on the new base | — | OQ1 closed |
| 4 | Every AC1–AC21 and J1–J3 traces to a row; every executor is a plan task with a library agent (`qa-api-dotnet`, `fe-react`, `tooling-engineer`, `qa-llm-dotnet`, `be-dotnet`) or the owner (TP-098 only) | — | clean |
| 5 | `detected` rows and cited lines read this session; 039 seams re-read in the tree after the merge | — | stated in §1, §7 |
| 6 | Nothing was built or run for this plan | — | gate: none |
