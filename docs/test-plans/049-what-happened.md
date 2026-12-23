# Test Plan — What happened and what needs you (049)

**Covers:** `docs/specs/2026-12-20-what-happened-design.md` AC1–AC26 and journeys J1–J3
**Plan version:** 1 · 2026-12-23 (task TD1 of `docs/plans/049-what-happened-and-what-needs-you.md`)

## 1. Overview & references

Home shows what waits on the reader, what is in progress, what was finished and by whom, one AI-written digest
per project and the share of issue changes AI made. Everything but the digest is computed on read, by SQL over
other modules' tables.

Headline risks: **something that waits on a person is not on their Home**, **Home disagrees with the screen it
links to**, and **a row reaches a reader who cannot open its project**.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC26, J1–J3, the kinds table, "How a change is counted", the digest rules, the error table, endpoints | the spec | documented |
| Names, ownership rule, one-item-per rule, actor kind, change key, periods, limits, task split | plan 049 §2, D1–D14 | documented |
| Harness, existing coverage, the state rules Home writes a second time | code at `b6f61062`, cited in §6–§8 | #observed |
| Request and response shapes, problem types, `400` for invalid bodies and queries | `docs/specs/openapi.yaml` as C1 was writing it (uncommitted when read) | #observed |
| Defaults where the spec is silent | §12 | #assumption |

`docs/business-model/` was not read for a cross-section: plan and spec name the sources Home reads, and §10
traces each one.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | branch `plan-queue/049-what-happened-and-what-needs-you-f3bfc4`, base `b6f61062` (046 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Database | PostgreSQL 17; highest migration on the base `V43__findings.sql`; this plan adds `V34__home.sql`, renumbered by G1 (D9) | detected: `backend/db/migrations/` |
| Contract | `docs/specs/openapi.yaml` after C1 | detected |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Local macOS | — | gates run locally; `tests.yml` runs the whole set on Linux nightly |
| Browser | none: jsdom only | no browser suite (searched `playwright.config.*`, `e2e/`) and no supported-browser matrix is stated |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · Test.Sdk · Testcontainers.PostgreSql · NSubstitute · TimeProvider.Testing · coverlet | 4.6.1 · 18.13.0 · 4.17.0 · 6.2.0 · 11.1.0 · 10.1.1 | detected: `backend/Directory.Packages.props` |
| Vitest · Testing Library React · jsdom · TypeScript | ^4.1.11 · ^16.3.2 · ^28.1.0 · ~6.0.2 | detected: `frontend/package.json`, `packages/{,cli,mcp}/package.json` |
| promptfoo | 0.128.0 | detected: `backend/evals/*/package.json` |

## 3. Scope

**In scope:** AC1–AC26 (§10.1), J1–J3, the eighteen kinds (§10.3), agreement with the release page, the run page
and the AI work list (D6), the spec's error table (§10.4), isolation of `project_digest` and of the five
operations.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| What a real model writes in a digest | not deterministic; E1 writes the examples, the owner runs them (plan `## Go-live checks`) | the owner's evaluation run |
| A browser e2e suite; any walk of the app | D3, D12 | the repository gains a browser harness |
| Email or webhook notifications, dismissing or snoozing, a share per person, live push | spec `## Goal`, "Out" | another feature plans them |
| Timesheet approvals and the other operations modules on Home | spec `## Defaults taken`: they put nothing there | F15 changes that |
| Performance of the three reads and of the `audit_event` index | no budget stated | Home is reported slow |
| The exploratory and accessibility levels | no task drives a running app | a running-app task exists |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| Spans `work.home.*`, counters `tcms.work.digests_written`, `tcms.assist.digest_jobs_queued` | no harness asserts telemetry; G1 lists them in `Status:` (D12) | a telemetry seam exists |
| The cap of 200 done items | capped in SQL, outside every unit table; 201 items is too dear to arrange | a Home reaches it |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation (rows) |
|---|---|---|---|
| R1 | What waits on a person is missing, or listed for the wrong one | M × H | TP-010–028, TP-092, TP-093 |
| R2 | A title, a count or a digest reaches a reader without the project, or another company | L × H | TP-032, TP-033, TP-056, TP-070, TP-080 |
| R3 | A state rule written a second time (F6, F10, F16) drifts from its own screen | H × M | TP-036–040 |
| R4 | The AI share or "who" is wrong: actor kind, grouping, a day boundary | M × H | TP-046–050, TP-060–069, TP-094–097 |
| R5 | A person or an outside assistant writes what everyone reads, or the digest follows text inside an issue | L × H | TP-079, TP-080, TP-108 |
| R6 | The daily digest is not queued, is queued twice, or spends a key it should not | M × M | TP-081–086, TP-098, OQ7 |
| R7 | An item stays after its cause is resolved | M × M | the "Gone when" column of §10.3 |
| R8 | The web app and the CLI meet fetch doubles only, never the server | H × M | TP-001–005, TP-105–107; §11 names it unverified |

## 5. Test approach

| Level / type | Covers | Harness (§6) | Executor |
|---|---|---|---|
| API acceptance | the criteria against the real server and Postgres | `Tcms.Acceptance.049Q1..Q5`, folded by G1 | `qa-api-dotnet` |
| Unit | the rule tables (ownership, actor, grouping, share), the queue and options | `Tcms.Work.UnitTests/Home/`, `Tcms.Assist.UnitTests/` | `be-dotnet` (B2–B6) |
| Web journey (RTL, `fetch` doubles) | AC1, J1–J3 | `frontend/` Vitest | `fe-react` (Q6) |
| Web component | region states, links, folding, the switch | `frontend/` Vitest | `fe-react` (FE1, FE2) |
| Package acceptance (`fetch` doubles) | AC25's command and tools | `packages/` Vitest | `tooling-engineer` (Q7; T1's own) |
| Model evaluation | AC26 | `backend/evals/digest/` | `qa-llm-dotnet` (E1) |
| Schema and architecture | RLS, the unique key, export, module references | `Schema/`, `Provisioning/`, `Tcms.ArchitectureTests` | `be-dotnet` (B1) |

The isolation and credential rows are the security coverage; the plan has no `qa-security` task.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit, in-process host, Testcontainers Postgres 17 (Docker) | temporary `backend/tests/Tcms.Acceptance.049Q<n>/` | detected pattern: `docs/specs/parallel-work-rules.md` "Tests one task ahead of the code"; harness `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit | `backend/tests/Tcms.Work.UnitTests/`, `Tcms.Assist.UnitTests/` | detected projects; `Home/` is new |
| Web | Vitest + RTL + jsdom | `frontend/src/features/dashboard/` | detected |
| Packages | Vitest | `packages/cli/src/`, `packages/mcp/src/` | detected |
| Evaluation | promptfoo | `backend/evals/digest/` | detected pattern: `backend/evals/story-refine/`; the folder is new |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

Searched `needs-you|getNeedsYou|getActivity|getAiShare|writeDigest|requestDigest|project_digest|daily_?[Dd]igest|ai_share|digest\.write|tcms_read_home|tcms_write_digest`
under `backend/{src,tests,db}`, `frontend/src`, `packages/*/src` and `openapi.yaml` before C1's edits: **no hit,
nothing covers this feature.** Paths below are under `backend/tests/Tcms.IntegrationTests/` unless they say
otherwise.

| Seam | Path | State |
|---|---|---|
| Host, clock, a session on an own host | `Harness/TcmsAppFactory.cs` (`Time` `:26`, `WithSettings` `:67`, `SessionFor` `:87`) | reuse |
| AI host, server agent, jobs, claim and report, only this test's companies | `Acceptance/Assist/AssistTest.cs` (`:43`), `Harness/Clients/AssistClient.cs` | reuse as Q2's, Q4's, Q5's base |
| Stacks, a cut release, areas | `Acceptance/Stacks/StacksTest.cs`, `Cut/{CutTest,CutClient,AreaClient}.cs` | reuse |
| Verdicts, release steps, production, close | `Acceptance/Testing/{VerdictTest,VerdictClient,StepClient}.cs` | reuse |
| Runs: start, finish, read, assumptions | `Acceptance/Runbooks/{RunStartTest,RunFinClient,RunRdClient}.cs` | reuse |
| Findings | `Acceptance/Findings/{LogFindingTest,LogFindingClient,RecFindingClient}.cs` | reuse |
| Blocked, board moves, Won't do | `Acceptance/Board/{BoardTest,BoardStage}.cs` | reuse |
| Signed pull request deliveries, outbox drain | `Acceptance/PullRequests/{PullRequestTest,PullRequestFlow,OutboxDrain}.cs` | reuse |
| Area proposals | `Acceptance/Sorting/{AreaProposalTests,ApplyClient,ApplyFlow}.cs` | reuse |
| Refinement, case suggestions, proposed cases, reviews | `Acceptance/Refinement/{RequestTest,FilingFlow,AcceptClient}.cs`, `CaseMapping/{SuggestClient,IssueProposalFlow}.cs`, `Harness/ReviewFlow.cs`, `Harness/Clients/AiProposalClient.cs` | reuse |
| Assistants, CI token, audit trail | `Harness/Clients/{AssistantClient,ApiTokenClient,AuditEventClient}.cs` (`IssueForCiAsync` `:31`) | reuse |
| Home clients, bodies, arrangements | — | **absent**: `Release…`, `Proposal…`, `Activity…`, `Share…`, `Digest…` are the Q tasks' |
| Web render, doubles, router journeys | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient,permissions,renderFailures}.ts(x)`; `features/releases/CutJourneys.test.tsx` renders `AppRouter` | reuse |
| Package doubles and acceptance shape | `packages/client/src/test/fixtures.ts`; `packages/{cli,mcp}/src/releaseCut.acceptance.test.ts` | reuse |
| Eval shape | `backend/evals/story-refine/{cases.json,assertions.cjs,promptfooconfig.yaml}` | reuse |

Already covered, or partly:

| Feature surface | Existing test | Evidence | What it misses |
|---|---|---|---|
| Why a job waits (F6) | `Acceptance/Assist/AiJobListTests.cs` | `:32`, `:55`, `:66` | Home's copy of the reason |
| Failed and ready to re-test (F10) | `Acceptance/Testing/FailedIssueTests.cs`; `backend/tests/Tcms.Tracker.UnitTests/Releases/TestStateRulesTests.cs` | `:15` | Home's copy |
| A run's waiting outcome (F16) | `backend/tests/Tcms.Tracker.UnitTests/Releases/Runs/RunRecordingRulesTests.cs` | `:32`, `:38` | Home's copy |
| Saving the server agent | `Acceptance/Assist/ServerAgentSettingsTests.cs` | `:34` | `dailyDigest` |
| A new company table has forced RLS and the one predicate; the export walks it | `Schema/SchemaConventionTests.cs`; `Provisioning/ExportTablesTests.cs` | `:75`, `:95`; `:26` | the one-row-per-project key |
| Which module hides which surface | `frontend/src/app/moduleSurfaces.test.tsx` | `:189`, `:234`–`:239` | both assume today's addresses |
| The Projects link and wordmark | `frontend/src/app/AppShell.test.tsx` | `:140`–`:142` | asserts `/` for Projects |
| The Awaiting you strip | `frontend/src/features/board/MyWorkPage.test.tsx` | `:583` | removed by FE1 |
| Tool list, write arms, gateway scopes | `packages/mcp/src/{server,writeConformance,toolScopes}.test.ts` | `:74`, `:278`, `:11` | the two new tools |

## 8. Environments, test data & oracles

Docker for every task that runs a backend acceptance test. No model vendor, no running app. Data is built per
test through the public API and the harness; SQL only where no operation sets the value. Expected values are
literals from TD2's cases, else from the spec and plan §2, never from a copy of the rules.

**Traps for the Q and B tasks** (found reading the harness for this plan)

- **Never advance the run's shared host clock.** A test that needs time to pass builds its own host and advances
  that one. After G1's fold the suite shares one process.
- The clock starts at **2026-12-16 09:00 UTC, a Wednesday**, stands still and cannot go back. Arrange the oldest
  first. A session lasts an hour of the host's clock: sign a new one after advancing.
- **Two operations by one actor at one instant are one change.** Advance between changes that must count twice.
- **`project.ai_share_from` defaults to the database's real date**, after the fake today. Every baseline test
  sets it by SQL. `audit_event.occurred_at` is written by the application (`AuditEvent.Behaviour.cs:33`).
- **AI is off on the run's host.** Arrangements with jobs or AI credentials derive from `AssistTest`.
- **Scheduled jobs wait on `TimeProvider`** (`CaseHealthJob.cs:31`), so advancing a host past the digest hour can
  fire `DigestQueueJob` by itself. Assert the stored jobs, not the number `RunAsync` returns.
- **Ready to re-test** is `status_entered_at` later than the failing verdict (`TestStateRules.cs`), whether or not
  the failure moved the issue. **A held run outcome stops waiting** by the run page's rule
  (`RunRecordingRules.IsResolved`): a later verdict, or a newer run, and a failure is replaced only by a newer
  failure.
- The digest hour's setting is under `Tcms:Assist` (`AssistOptions.SectionName`), as every setting is.
- `requestDigest` takes a required body; send `{}` for the default period.
- **Anchor path-keyed doubles** (Q6, Q7): `/projects` is a prefix of the digest paths.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/049-what-happened.md` |
| Cases | `qa-test-case-designer` (TD2) | `docs/test-cases/049-what-happened.md` |
| Acceptance tests | `qa-api-dotnet` (Q1–Q5), `fe-react` (Q6), `tooling-engineer` (Q7) | §6 |
| Evaluation | `qa-llm-dotnet` (E1) | `backend/evals/digest/` |
| Coverage report | `be-dotnet` (G1) | `backend/TestResults/coverage/` |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/049-what-happened-and-what-needs-you.md` |

## 10. Scenarios

### 10.1 Every criterion, its executor

"Own" is an implementation task's unit, component or schema test.

| AC | Acceptance (task) | Rows | Own | Journey |
|---|---|---|---|---|
| AC1 Home, Projects one click away | Q6 | TP-001 | TP-099, TP-101 | TP-001 |
| AC2 yours and open | Q1 | TP-029, TP-030, TP-031, TP-035 | TP-092, TP-100 | TP-002 |
| AC3 failed, re-test | Q1 | TP-010, TP-011, TP-036 | TP-092 | — |
| AC4 run check, assumption | Q1 | TP-012, TP-013, TP-037 | TP-092 | — |
| AC5 findings | Q1 | TP-014, TP-015, TP-039 | TP-092 | — |
| AC6 no tester, cannot close | Q1 | TP-016, TP-017, TP-038 | TP-092 | — |
| AC7 blocked, merge waiting | Q1 | TP-018, TP-019, TP-028 | TP-092 | — |
| AC8 proposed area | Q2 | TP-020 | TP-093 | — |
| AC9 refinement | Q2 | TP-021, TP-022 | TP-093 | — |
| AC10 cases, reviews | Q2 | TP-023, TP-024, TP-025 | TP-093 | — |
| AC11 AI waiting, failed | Q2 | TP-026, TP-027, TP-040 | TP-093 | — |
| AC12 leaves when resolved | Q1 (ten kinds), Q2 (eight) | §10.3, TP-034 | — | TP-002 |
| AC13 nothing unreadable or archived | Q1 needs-you, Q3 activity, Q4 share | TP-032, TP-056, TP-070 | — | — |
| AC14 in progress | Q3 | TP-041–044, TP-059 | TP-099 | — |
| AC15 done, when and who | Q3 | TP-045–053, TP-058 | TP-094 | TP-004 |
| AC16 with AI, no audit trail | Q3 | TP-054, TP-055 | — | — |
| AC17 one change | Q4 | TP-060–063 | TP-094, TP-095 | — |
| AC18 per project, 30 days, 12 weeks | Q4 | TP-064–066 | TP-096, TP-097, TP-103 | TP-005 |
| AC19 baseline | Q4 | TP-067–069 | TP-097, TP-103 | TP-005 |
| AC20 daily digest | Q5 | TP-081–086 | TP-098 | — |
| AC21 ask for a digest | Q5 | TP-087–090 | TP-098 | TP-003 |
| AC22 the digest | Q4 | TP-072–078 | TP-102 | TP-003 |
| AC23 who cannot write | Q4 | TP-079, TP-080 | — | — |
| AC24 switch off | Q5 | TP-006, TP-091 | TP-104 | TP-006 |
| AC25 assistant and command line | Q1, Q3, Q4 (API), Q7 (command, tools) | TP-033, TP-057, TP-071, TP-105, TP-106 | TP-107 | TP-105 |
| AC26 the instructions | E1 | TP-108 | — | — |

| Journey | Row | Also proven at the API |
|---|---|---|
| J1 clear what waits | TP-002 | TP-010, TP-029, TP-034 |
| J2 ask what happened | TP-003 | TP-087, TP-072 |
| J3 look back | TP-004, TP-005 | TP-045, TP-051, TP-064 |

### 10.2 The acceptance tests, by task

| Task | File | Rows |
|---|---|---|
| Q1 | `NeedsYouReleaseTests.cs` | TP-010–019, TP-028–039 |
| Q2 | `NeedsYouProposalTests.cs` | TP-020–027, TP-040 |
| Q3 | `ActivityTests.cs` | TP-041–059 |
| Q4 | `AiShareTests.cs` | TP-060–071 |
| Q4 | `DigestWriteTests.cs` | TP-072–080 |
| Q5 | `DigestJobTests.cs` | TP-006, TP-081–091 |
| Q6 | `HomeJourneys.test.tsx` (5 tests) | TP-001–005 |
| Q7 | `cli/src/home.acceptance.test.ts` (3), `mcp/src/home.acceptance.test.ts` (4) | TP-105, TP-106 |

A test cites its criterion and row: `[Test, Category("AC3"), Category("TP-011")]`, and the same ids in a Vitest title.

### 10.3 The eighteen kinds

One row per kind (plus the second-person merge). Level API, layer rule, technique decision table, coverage
`new`, priority P1. **Yours** and **Anyone** are cases listed `YOU` and `ANYONE`; **Left out** is what the caller
must not see; **Gone when** is AC12. Executor `qa-api-dotnet`: Q1 for TP-010–019 and TP-028, Q2 for TP-020–027.

| ID | Kind · AC | Yours | Anyone | Left out | Gone when |
|---|---|---|---|---|---|
| TP-010 | `VERDICT_FAILED` · AC3 | the failed issue's assignee | it has no assignee | another's; a passed or cleared issue; a closed release (OQ10) | a pass or a clear |
| TP-011 | `RETEST` · AC3 | owner of its release part, also when the failure moved nothing | the part has no owner | another's part, even for the assignee | a pass |
| TP-012 | `RUN_CHECK` · AC4 | the part's owner; with no owner, who started the run | — | the starter when the part has an owner; a closed release | a verdict after the run finished |
| TP-013 | `RUN_ASSUMPTION` · AC4 | as TP-012; `count` = unconfirmed | — | as TP-012 | every assumption confirmed (one of two lowers `count`); the release closes |
| TP-014 | `FINDING` · AC5 | its owner, in a closed release too | no owner (OQ1) | another's | logged or closed |
| TP-015 | `FINDING_QUESTION` · AC5 | its owner, in a closed release too | no owner (OQ1) | another's | closed; ruled a bug it becomes `FINDING` |
| TP-016 | `AREA_UNOWNED` · AC6 | — | a part of a cut release with an issue to test and no owner | a part with an owner; a release not cut | an owner is given |
| TP-017 | `CLOSE_BLOCKED` · AC6 | — | in production with no passed smoke test; smoke passed, a must-test issue not passed | not in production; nothing blocks; closed | both pass, or the release closes |
| TP-018 | `ISSUE_BLOCKED` · AC7 | the assignee | no assignee | another's | unblocked |
| TP-019 | `MERGE_WAITING` · AC7 (needs a stack; move not allowed) | the assignee | no assignee | another's | the merge wait clears |
| TP-028 | `MERGE_WAITING`, second person · AC7 | — | everyone but the assignee; no assignee: everyone | the assignee | a second person moves it |
| TP-020 | `AREA_PROPOSED` · AC8 | each Manager of the project | — | a Member | accepted or dismissed |
| TP-021 | `REFINEMENT_ITEMS` · AC9, one per issue | who asked for the latest round | the server agent filed it | another person's round | every item accepted or rejected |
| TP-022 | `REFINEMENT_QUESTION` · AC9 | as TP-021 | as TP-021 | as TP-021; answered by any person's later comment, not by a token's | a person comments |
| TP-023 | `CASE_REVIEW` · AC10, suggested and proposed, one per issue | the part's owner in a cut release; else the assignee | no part owner and no assignee | another's; the assignee when the part has an owner | every case decided |
| TP-024 | `CASE_PROPOSAL` · AC10, one per project | — | pending proposals tied to no issue; `count` | proposals tied to an issue | every one decided |
| TP-025 | `REVIEW_REQUESTED` · AC10 | the person asked; each member of a team asked | — | everyone else | the review is decided |
| TP-026 | `AI_WAITING` · AC11, one per project and reason, `count` | `NEEDS_A_PERSON`: who asked; `KEY_REFUSED`, `BUDGET_SPENT`: a Manager | `NO_SERVER_AGENT`, `SERVER_AGENT_OFF`; the two key reasons for a non-Manager | another's `NEEDS_A_PERSON`; a `QUEUED` job | the job is run or cancelled, or the cause fixed |
| TP-027 | `AI_FAILED` · AC11 | who asked, failed 6 days ago | nobody asked | another's; failed 8 days ago | retried, or 7 days pass |

Each row also asserts the item's subject (`issueKey`, `releaseId`, `runId`, `findingId`, `reviewId`,
`waitingReason` as the kind has them) and `title`. `since` is asserted for the verdict, the run's finish, the
job's creation, the finding's report and the block; for the other kinds only that it is set (OQ5).

### 10.4 The spec's error table

| Case | Rows |
|---|---|
| No project · every region says so, link to Projects | TP-035, TP-099 |
| Nothing waits | TP-099 |
| One region fails | TP-099 |
| `projectId` the reader cannot open · `404` | TP-031, TP-056, TP-070 |
| More than 200 items · oldest 200 and the total | TP-092 |
| Digest written by a person or outside assistant · `403 ai-credential-required` | TP-079 |
| Summarise from a token · `403 person-required` | TP-090 |
| AI off · `409 assist-disabled`, nothing queued, button hidden | TP-084, TP-090, TP-102 |
| Digest job fails · `FAILED` on AI work, the old digest stays | TP-074 |
| A token of a removed or archived project · nothing | TP-033 |

### 10.5 Inventory

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not; `existing` =
automated already (§7). Acceptance rows are `new` for want of a Home client or screen; their arrangements exist
(§7). §10.3's rows are part of this inventory.

**Journeys**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | "AC1 …": `/` is Home; Projects is at `/projects`, one click away | journey | web | use case | P1 | new | Q6 `fe-react` | AC1 |
| TP-002 | "J1 …": see what waits (yours, open), open a row's screen, come back and the row is gone; a removed target shows its own not-found | journey | web | use case + exception | P1 | new | Q6 `fe-react` | J1, AC2, AC12 |
| TP-003 | "J2 …": **Summarise** → Writing → the digest; with no key the key prompt, and the job waits | journey | web | use case + exception | P1 | new | Q6 `fe-react` | J2, AC21, AC22 |
| TP-004 | "J3 done …": Done for today, 7 and 30 days, by day, saying what, who and with AI | journey | web | use case | P1 | new | Q6 `fe-react` | J3, AC15 |
| TP-005 | "J3 share …": the 30-day figure and three counts, baseline or day n of 30, 12 weeks, a row per project; the project filter narrows | journey | web | use case | P1 | new | Q6 `fe-react` | J3, AC18, AC19 |
| TP-006 | A Manager switches the daily digest off; the next run queues none for that project and still queues for another; Summarise still works | journey | API | use case | P1 | new | Q5 `qa-api-dotnet` | AC24 |

**Needs you, across kinds** (with §10.3)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-029 | Two readers of one project get their own split; what waits on the other is in neither group | rule | API | role × item | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-030 | Oldest first across kinds and projects; `total` counts the items | rule | API | ordering | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-031 | `projectId` narrows; an ungranted, archived or foreign one is `404`; a non-UUID `400` | field | API | EP | P2 | new | Q1 `qa-api-dotnet` | AC13, error table |
| TP-032 | An ungranted project, an archived one and another company's contribute no item, to a caller who owns causes there | state | API | isolation | P1 | new | Q1 `qa-api-dotnet` | AC13, R2 |
| TP-033 | A person's token and an assistant read the person's list; a project token of an archived project reads nothing | interaction | API | role | P1 | new | Q1 `qa-api-dotnet` | AC25, R2 |
| TP-034 | A deleted issue takes its items with it | state | API | error guessing | P2 | new | Q1 `qa-api-dotnet` | AC12 |
| TP-035 | A reader with no project gets an empty list and `total` 0 | state | API | EP | P2 | new | Q1 `qa-api-dotnet` | AC2, error table |
| TP-036 | **Agreement, release page:** Failed and Ready to re-test match `listReleaseIssues`, a failure that moved nothing included | interaction | API | cross-feature agreement | P1 | new | Q1 `qa-api-dotnet` | D6, AC3, R3 |
| TP-037 | **Agreement, run page:** a waiting check matches the run's mark: a newer pass leaves an earlier failure waiting and ends an earlier non-failure | interaction | API | def-use | P1 | new | Q1 `qa-api-dotnet` | D6, AC4, R3 |
| TP-038 | **Agreement, release page:** `CLOSE_BLOCKED` is listed exactly while the release refuses to close for the smoke test or a must-test issue | interaction | API | cross-feature agreement | P1 | new | Q1 `qa-api-dotnet` | D6, AC6 |
| TP-039 | **Agreement, release page:** the finding items of a release number its open findings | interaction | API | cross-feature agreement | P2 | new | Q1 `qa-api-dotnet` | D6, AC5 |
| TP-040 | **Agreement, AI work list:** per project, each reason's `count` and each failed job match `listAiJobs`, the first reason when several hold | interaction | API | cross-feature agreement | P1 | new | Q2 `qa-api-dotnet` | D6, AC11, R3 |

**Activity**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-041 | Issues in the Working and In review roles only, with assignee, blocked mark and summary, else title | state | API | EP on status role | P1 | new | Q3 `qa-api-dotnet` | AC14 |
| TP-042 | Cut, unclosed releases with passed, failed, to test and in production, equal to the release page; open and closed ones absent | state | API | state; agreement | P1 | new | Q3 `qa-api-dotnet` | AC14 |
| TP-043 | Running runbook runs with area (null for no area), part and starter; finished ones absent | state | API | state | P1 | new | Q3 `qa-api-dotnet` | AC14 |
| TP-044 | `aiQueued` and `aiRunning` count those states; waiting, done and failed jobs count in neither | state | API | EP on job state | P1 | new | Q3 `qa-api-dotnet` | AC14 |
| TP-045 | One project with all six done kinds: each with its time, its subject's id and who, newest first, `doneTotal` | rule | API | EP on kind | P1 | new | Q3 `qa-api-dotnet` | AC15 |
| TP-046 | Who: a person | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC15, R4 |
| TP-047 | Who: an assistant, in-app and outside (Agent role) alike, with its person | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC15, R4 |
| TP-048 | Who: the server agent | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC15, R4 |
| TP-049 | Who: a pull request, `user` null, from a signed delivery | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC15, R4 |
| TP-050 | Who: CI | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC15, R4 |
| TP-051 | `1d`, `7d` (the default) and `30d` start at 00:00 UTC: the last instant before is out, the first is in; `from` and `to` | temporal | API | BVA on each start | P1 | new | Q3 `qa-api-dotnet` | AC15, R4 |
| TP-052 | Not finished work: an epic, an issue moved back out of Done, a Won't do, a deleted issue | state | API | error guessing | P2 | new | Q3 `qa-api-dotnet` | AC15 |
| TP-053 | AI work: finished jobs counted per project and kind; failed, cancelled and older ones not | rule | API | calculation | P1 | new | Q3 `qa-api-dotnet` | AC15 |
| TP-054 | With AI: any change ever by AI marks a finished issue, whoever finished it; none when only people and automatic changed it | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC16 |
| TP-055 | A Member reads it all while the audit trail refuses them; a settings, grant, role and token change adds no line | rule | API | role × action | P1 | new | Q3 `qa-api-dotnet` | AC16 |
| TP-056 | An ungranted, archived or foreign project is in no list, count or digest; its `projectId` is `404` | state | API | isolation | P1 | new | Q3 `qa-api-dotnet` | AC13, R2 |
| TP-057 | A token reads the activity its person reads | interaction | API | role | P1 | new | Q3 `qa-api-dotnet` | AC25 |
| TP-058 | A `since` other than the three is `400` | field | API | EP | P2 | new | Q3 `qa-api-dotnet` | AC15 |
| TP-059 | 101 issues in progress: 100 served, `issuesTotal` 101 | field | API | BVA | P3 | new | Q3 `qa-api-dotnet` | AC14 |

**The AI share**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-060 | Create, edit, move, comment, verdict and delete each count once; a bulk operation counts once per issue | rule | API | EP on operation | P1 | new | Q4 `qa-api-dotnet` | AC17 |
| TP-061 | One actor's operations on one issue at one instant are one change; an instant later, or another actor, two | rule | API | decision table on the change key | P1 | new | Q4 `qa-api-dotnet` | AC17 |
| TP-062 | A refused close and a merge left waiting add nothing | rule | API | EP, negative | P1 | new | Q4 `qa-api-dotnet` | AC17 |
| TP-063 | Changes by each actor kind land in `ai`, `people`, `automatic`; `percent` from the three, a half rounding up | rule | API | calculation | P1 | new | Q4 `qa-api-dotnet` | AC17, AC18 |
| TP-064 | Two projects: each its own figures, the totals their sums; `projectId` narrows | rule | API | calculation | P1 | new | Q4 `qa-api-dotnet` | AC18 |
| TP-065 | 30 days back from now; 12 weeks oldest first, Monday 00:00 UTC splitting two; an empty week has `percent` null | temporal | API | BVA | P1 | new | Q4 `qa-api-dotnet` | AC18, R4 |
| TP-066 | No member of the answer names a person | rule | API | negative | P2 | new | Q4 `qa-api-dotnet` | AC18 |
| TP-067 | Baseline while measuring: day 1, a day between, day 30, `counts` null | temporal | API | BVA on the day | P1 | new | Q4 `qa-api-dotnet` | AC19 |
| TP-068 | From day 31 `day` is null and `counts` hold the first 30 days, unmoved by later changes | temporal | API | BVA on the window | P1 | new | Q4 `qa-api-dotnet` | AC19 |
| TP-069 | A measured project with no change in its window: zero counts, `percent` null | rule | API | calculation, zero | P1 | new | Q4 `qa-api-dotnet` | AC19 |
| TP-070 | An unreadable or archived project is in no figure or total; its `projectId` is `404` | state | API | isolation | P1 | new | Q4 `qa-api-dotnet` | AC13, R2 |
| TP-071 | A token reads the share its person reads | interaction | API | role | P1 | new | Q4 `qa-api-dotnet` | AC25 |

**The digest store**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-072 | The in-app assistant writes: `payer` `PERSON`, its person in `writtenBy`, body trimmed; every Member reads it with period and time | rule | API | decision table on credential | P1 | new | Q4 `qa-api-dotnet` | AC22 |
| TP-073 | The server agent's job credential writes: `payer` `SERVER_AGENT` | rule | API | decision table on credential | P1 | new | Q4 `qa-api-dotnet` | AC22 |
| TP-074 | The next write replaces it, one per project; with no next write (a failed job) the old one stays | state | API | state | P1 | new | Q4 `qa-api-dotnet` | AC22, error table |
| TP-075 | Served a few hours short of 7 days old, gone a few hours past (OQ6) | temporal | API | BVA | P1 | new | Q4 `qa-api-dotnet` | AC22 |
| TP-076 | Markdown, markup and a link come back as the characters sent | rule | API | error guessing | P2 | new | Q4 `qa-api-dotnet` | AC22 |
| TP-077 | Body of 1 and 2 000 characters accepted; empty, blank and 2 001 `400` | field | API | BVA | P2 | new | Q4 `qa-api-dotnet` | AC22 |
| TP-078 | `periodFrom` not before `periodTo`, or `periodTo` after now, is `400` | field | API | BVA | P2 | new | Q4 `qa-api-dotnet` | AC22 |
| TP-079 | A session, a person's token, an outside assistant and CI are `403 ai-credential-required`; nothing is written or replaced | rule | API | role × action | P1 | new | Q4 `qa-api-dotnet` | AC23, R5 |
| TP-080 | An AI credential writes no other project's digest: `404`, nothing written | state | API | isolation | P1 | new | Q4 `qa-api-dotnet` | AC23, R2, R5 |

**The daily digest, the request and the switch**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-081 | A runnable server agent, the switch on, a change in the last 24 hours: one unattended `digest.write` job for those hours, titled with the key, paid by the server agent when claimed | rule | API | decision table, the yes rule | P1 | new | Q5 `qa-api-dotnet` | AC20 |
| TP-082 | None: the last change is older than 24 hours; only settings changed | temporal | API | BVA on the 24 hours | P1 | new | Q5 `qa-api-dotnet` | AC20 |
| TP-083 | None: no server agent, agent off, key refused, budget spent, each alone | rule | API | decision table | P1 | new | Q5 `qa-api-dotnet` | AC20 |
| TP-084 | AI off on the instance: nothing queued | rule | API | decision table | P1 | new | Q5 `qa-api-dotnet` | AC20, error table |
| TP-085 | The queue run twice, or on two hosts at once, stores one job | concurrency | API | duplicate run | P1 | new | Q5 `qa-api-dotnet` | AC20, R6 |
| TP-086 | None for an archived project (#assumption, OQ9) | state | API | state | P2 | new | Q5 `qa-api-dotnet` | AC20 |
| TP-087 | A Member asks: `202`, not unattended, reads `WAITING` `NEEDS_A_PERSON`, and a person's claim runs it | rule | API | use case | P1 | new | Q5 `qa-api-dotnet` | AC21 |
| TP-088 | Asked again, or over the server agent's open job: the same job, none stored | state | API | state | P1 | new | Q5 `qa-api-dotnet` | AC21 |
| TP-089 | `since` omitted is 7 days; `1d` and `30d` set the job's period; another value `400` | field | API | EP | P2 | new | Q5 `qa-api-dotnet` | AC21 |
| TP-090 | A token is `403 person-required`; AI off `409 assist-disabled`; an ungranted project `404`; nothing stored | rule | API | role × action | P1 | new | Q5 `qa-api-dotnet` | AC21, error table |
| TP-091 | `dailyDigest` is served `true` by default; a save without it keeps the value | state | API | state | P2 | extend | Q5 `qa-api-dotnet` | AC24 |

**Rules, screens, packages, model, schema** — the implementation tasks' own tests, Q7 and E1

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-092 | `HomeRules`: owner sets to yours, open or out; the second person; the 200 oldest | rule | unit | decision table | P1 | new | B2 `be-dotnet` | AC2–AC7 |
| TP-093 | `HomeRules`: the proposal, review and AI-work owners, the Managers' exception, a job nobody asked for | rule | unit | decision table | P1 | new | B3 `be-dotnet` | AC8–AC11 |
| TP-094 | `ActorRules`: the first rule that applies wins (the server agent's user over its token; no token with an actor is a person) | rule | unit | decision table | P1 | new | B4 `be-dotnet` | AC15, AC17 |
| TP-095 | `ActorRules`: the change key, an array of targets unnested, the two excluded actions | rule | unit | decision table | P1 | new | B4 `be-dotnet` | AC17 |
| TP-096 | `ShareRules`: percent half up, null for zero | rule | unit | calculation | P1 | new | B5 `be-dotnet` | AC18 |
| TP-097 | `ShareRules`: the 30 days, 12 ISO weeks across a year end, baseline day and window | temporal | unit | BVA | P1 | new | B5 `be-dotnet` | AC18, AC19 |
| TP-098 | Queue qualification, the digest hour 0–23 refused outside it at start, the job's tools and instructions | rule | unit | decision table; BVA | P1 | new | B6 `be-dotnet` | AC20, AC21 |
| TP-099 | Each region loads and fails alone, skeleton, retry; "Nothing waits on you"; no project links to Projects | state | component | state | P1 | new | FE1 `fe-react` | AC1, AC14, error table |
| TP-100 | A sentence and a link per kind; more than three of one kind in one project fold | rule | component | decision table; BVA | P2 | new | FE1 `fe-react` | AC2 |
| TP-101 | Every "Projects" link goes to `/projects`; the strip is gone, the Timesheet approvals link stays behind Time's switch | interaction | component | regression | P1 | extend | FE1 `fe-react` | AC1 |
| TP-102 | The digest is text, "Written by AI" with period and time; AI off hides Summarise and keeps the digest | rule | component | error guessing | P1 | new | FE2 `fe-react` | AC22 |
| TP-103 | A null percent says no changes, never 0%; "measuring, day n of 30"; weekly numbers as text | rule | component | EP | P1 | new | FE2 `fe-react` | AC18, AC19 |
| TP-104 | The **Daily digest** switch shows the saved value and sends it | state | component | state | P2 | extend | FE2 `fe-react` | AC24 |
| TP-105 | `tcms home`: yours before open, then done; `--project` narrows both reads; `--since` is sent | journey | package | use case | P1 | new | Q7 `tooling-engineer` | AC25 |
| TP-106 | `tcms_read_home` per view, its text calling content data; `tcms_write_digest` sends the body; no tool requests a digest or changes the switch | interaction | package | EP on view | P1 | new | Q7 `tooling-engineer` | AC25, surface spec |
| TP-107 | Optional project and period absent and present, a refusal reaching the caller | field | package | EP | P2 | new | T1 `tooling-engineer` | AC25 |
| TP-108 | At least 10 examples: only the material's keys and numbers, who did what, nothing waiting, ≤ 2 000 plain characters, a quiet period said, a planted instruction not followed | rule | eval | error guessing | P1 | new | E1 `qa-llm-dotnet` | AC26, R5 |
| TP-109 | `project_digest` refuses a second row per project | data | schema | constraint | P1 | new | B1 `be-dotnet` | AC22 |
| TP-110 | The new table has forced RLS and the one predicate, and the company export walks it | data | schema | regression | P1 | existing | `Schema/SchemaConventionTests`, `Provisioning/ExportTablesTests` | R2 |
| TP-111 | A job's waiting reason, an issue's failed and re-test state and a run's waiting outcome as their own screens compute them | rule | API, unit | regression | P1 | existing | `AiJobListTests`, `FailedIssueTests`, `RunRecordingRulesTests` | R3 |
| TP-112 | The two new tools pass the tool list, write conformance and the gateway's scopes | interaction | package | regression | P1 | extend | T1 `tooling-engineer` | AC25 |

109 rows, `TP-007`–`TP-009` unused: 103 `new`, 4 `extend`, 2 `existing`. Field rows: 7.

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q5: B1 has landed: `V34__home.sql` applies on a fresh database, the five operations answer `501`,
  `IDigestQueue` is registered, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first
  runs them.
- [ ] Q6, Q7: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC26 (read 2026-12-23: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row has a test that ran green (TP-108: `promptfoo validate` green and the echo run failing on its
  assertions), or is named in `Status:` as unverified with the reason.
- [ ] Every row of §10.2 is in its file; `HomeJourneys.test.tsx` holds 5 tests, the two package files 3 and 4.
- [ ] Every AC1–AC26 has at least one passing test, AC26 excepted until the owner's run; each row of §10.3 has a
  passing test of its own.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong
  is red with a dated `D<n>`.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every .NET test project, the
  frontend build, lint, smoke and Vitest, the packages build, lint, tests and `pack:release` are green, the two
  web tests that were red before this plan excepted until the user decides them (plan D16).
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.049Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J3 (fetch doubles only, never against the server), what a real
  model writes (AC26), the three spans and two counters, and the done cap.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | An open finding may have no owner (`release_finding.owner_id` is nullable, `Assign(null)`); the spec's table shows no fallback, plan §2 says an item with no owner is `ANYONE` | #assumption: `ANYONE`, so it is not lost | TP-014, TP-015 | spec owner |
| OQ2 | `CASE_REVIEW` in a cut release whose part has no owner, the issue having an assignee: the spec names neither | not asserted at the API; B3's table takes `ANYONE` | TP-023, TP-093 | spec owner |
| OQ3 | `AREA_UNOWNED` "has issues to test": a part whose issues all have verdicts | not asserted | TP-016 | spec owner |
| OQ4 | `HomeRelease` has `passed`, `failed`, `toTest`; the release page also counts ready-to-re-test and not tested | #assumption: re-test is in `toTest`, not tested in none; asserted with neither present | TP-042 | spec owner |
| OQ5 | "Waiting since" for re-test, no tester, cannot close, merge waiting (no column: the audit row), proposed area (no column), refinement, cases and review | asserted only as set | §10.3 | spec owner |
| OQ6 | A digest exactly 7 days old: the spec hides it ("once 7 days old"), the contract serves it ("older than 7 days is not served") | the instant is not asserted | TP-075 | spec owner, C1 |
| OQ7 | A person's `digest.write` job waiting for a key holds the dedupe key (`AiJobQueue.cs:21`), so the daily queue stores nothing for that project until it is run or cancelled | not asserted | TP-085, TP-088 | plan owner |
| OQ8 | "A change in the last 24 hours" (B6: any `issue` or `release` audit row) takes in a refused close and a merge left waiting, which plan §2 says changed nothing | not asserted | TP-082 | plan owner |
| OQ9 | Is an archived project queued? Spec and B6 name no such condition | #assumption: it is not | TP-086 | spec owner |
| OQ10 | A failed issue of a closed release: the spec says "cut release" | #assumption: not listed | TP-010 | spec owner |
| OQ11 | An imported release is stored cut and closed at the import's instant with nobody who cut it (`Release.Behaviour.cs`), so Done would list every imported version | not asserted | TP-045 | spec owner |
| OQ12 | "Finding logged": when a run reported it, or when a person logged it | #assumption: when logged, by who logged it | TP-045 | spec owner |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | B2's prompt reads Ready to re-test from `release_check.moved_at`; the release page reads `status_entered_at` after the verdict, so the two would disagree for a failure that moved nothing | major | B2's prompt corrected (plan D17); TP-036 |
| 2 | Removing the strip drops the test id `MyWork.Awaiting.Approvals` that `moduleSurfaces.test.tsx:189` needs; that file and `AppShell.test.tsx` assume Projects at `/`; FE1's gate runs neither | major | FE1's prompt |
| 3 | A new write tool reddens `writeConformance`, `toolScopes` or `server` tests that T1's gate does not run | major | T1's prompt, TP-112 |
| 4 | A waiting person's job stops that project's daily digest | major | OQ7, open for the plan owner |
| 5 | `packages/` declares no coverage provider, so G1's coverage command cannot run as written | minor | G1's prompt |
| 6 | `V34` sorts before `V35`–`V43` on a fresh database; it needs only `V1` and `V24`, so it applies | minor | none; G1 renumbers (D9) |
| 7 | Every AC1–AC26, J1–J3 and each of the eighteen kinds traces to a row; executors are the plan's agents | — | clean |
