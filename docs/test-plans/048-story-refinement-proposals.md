# Test Plan — Story refinement proposals (048)

**Covers:** `docs/specs/2026-12-20-story-refinement-design.md` AC1–AC23 and journeys J1–J3
**Plan version:** 1 · 2026-12-23 (task TD1 of `docs/plans/048-story-refinement-proposals.md`)

## 1. Overview & references

On an epic or story a Member asks for a proposal; an AI job or an assistant files criteria, child issues and
questions; a person accepts, edits or rejects them.

Headline risks: **something proposed reaches the issue or the board without a person**, and **an accept
creates part of what was asked, or creates it twice**.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC23, error table, J1–J3, S1, S2, endpoints and schemas | the spec | documented |
| Names, eligibility, child-type and skip tables, filing rule, limits, task and test split | plan 048 §2, D7, D11–D14 | documented |
| Status codes, field names, check order, person-only operations | `docs/specs/openapi.yaml` as C1 wrote it (landed beside this task, uncommitted when read; plan D14) | documented |
| Harness, job states and claim, roles, existing coverage | code at `fc683af9`, cited in §6–§8 | #observed |
| Defaults where the spec is silent | §12 | #assumption |

`docs/business-model/` has no area for tracker issues, so no cross-section was read.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/048-story-refinement-proposals-150ecd`, base `fc683af9` (044 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Database | PostgreSQL 17; highest migration on the base `V39__release_packs.sql`; this plan's `V33__refinement.sql` runs before `V35` on a fresh database, reads only tables that exist by then, and G1 renumbers it (D9) | detected: `backend/db/migrations/` |
| Contract | `docs/specs/openapi.yaml` after C1 | detected |
| Proposing model | `claude-sonnet-5-5` (E1) | stated: plan E1 |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Local macOS; Linux in `ci.yml` / `tests.yml` | — | gates run locally; the integration suite runs nightly on Linux |
| Browser | none: jsdom only | no browser suite exists (D3); no supported-browser matrix is stated anywhere |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · Test.Sdk · RestSharp · Testcontainers.PostgreSql · coverlet | 4.6.1 · 18.13.0 · 114.1.0 · 4.17.0 · 10.1.1 | detected: `backend/Directory.Packages.props` |
| Node · Vitest · Testing Library · jsdom · TypeScript | 22.23.4 · ^4.1.11 · ^16.3.2 · ^28.1.0 · ~6.0.2 | detected: `node --version`, `frontend/package.json`, `packages/*/package.json` |
| promptfoo | 0.128.0 | detected: `backend/evals/pack-write/package.json` (E1 copies the shape) |

## 3. Scope

**In scope:** AC1–AC23 (§10.1), J1–J3, every row of plan §2's child-type and skip tables (§10.7), every row of
the spec's error table (§10.2), isolation of the two tables and six operations.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Writing the story's code; test-case proposals | spec "Goal" (the latter is F12's) | — |
| A browser e2e suite; any walk of J1–J3 | D3, D11 | the repository gains a browser harness |
| Notifications | none by design (spec "Defaults taken") | — |
| Performance | no budget stated; the card count is one query by plan B3, read in review | a board read is reported slow |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| AC4, AC13, AC18 against a real vendor | no task calls a model vendor | the owner's go-live check (plan `## Go-live checks`) |
| The in-app assistant, asked in chat, choosing to file (AC5) | no evaluation covers the chat (§12 OQ5) | the owner's one real run |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation (rows) |
|---|---|---|---|
| R1 | Something proposed reaches the issue or board unaccepted, or a token or job accepts | M × H | TP-004, TP-018, TP-044, TP-058 |
| R2 | An accept lands in part, twice, or over another person's edit | M × H | TP-035, TP-036, TP-048, TP-049 |
| R3 | Another company or project reads or changes proposals; a job reaches further than its project | L × H | TP-023, TP-045, TP-058, TP-060, TP-100 |
| R4 | A new round repeats what was rejected or what exists, or drops an item still wanted | M × M | TP-010–015, TP-041, TP-087, TP-092 |
| R5 | Text in an issue, comment or page is obeyed | M × H | TP-059, TP-093 |
| R6 | A done or frozen issue is changed | L × H | TP-020, TP-043, TP-057 |
| R7 | The job never reaches a person who can run it, or the screens show the wrong reason | M × M | TP-051, TP-052, TP-067, TP-071 |

## 5. Test approach — levels and types

| Level | Covers | Automated? | Harness (§6) | Executor |
|---|---|---|---|---|
| Unit | the rule tables of plan §2 | yes | `Tcms.Tracker.UnitTests` | `be-dotnet` (B2; own tests in B3, B4) |
| API acceptance | every operation and criterion, no model | yes | temporary Q projects | `qa-api-dotnet` (Q1–Q3) |
| Package acceptance | the command and the two tools over fetch doubles | yes | Vitest | `tooling-engineer` (Q4) |
| Web journey | J1–J3 and the screens' halves over fetch doubles | yes | Vitest + RTL | `fe-react` (Q5; component tests FE1, FE2) |
| Evaluation | what the model writes | assertions only until a key | promptfoo | `qa-llm-dotnet` (E1) |
| E2E in a browser, exploratory, performance | — | no | none | out of scope (§3); no task starts the app |
| Security review | isolation and injection are rows above | — | — | no `qa-security` task in the plan |

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit, in-process host, Testcontainers Postgres 17 (Docker) | `backend/tests/Tcms.Acceptance.048Q<n>/`, folded by G1 into `Tcms.IntegrationTests/Acceptance/Refinement/` | detected pattern: `docs/specs/parallel-work-rules.md` "Tests one task ahead of the code"; harness `backend/tests/Tcms.IntegrationTests/Harness/`, `SuiteSetup.cs` |
| Backend unit | NUnit | `backend/tests/Tcms.Tracker.UnitTests/Refinement/`, `Tcms.Assist.UnitTests/` | detected projects; the `Refinement/` folder is new |
| Web | Vitest + RTL + jsdom | `frontend/src/features/tracker/`, `features/board/` | detected |
| Packages | Vitest | `packages/cli/src/`, `packages/mcp/src/` | detected |
| Evaluation | promptfoo | `backend/evals/story-refine/` | proposed, shaped like `backend/evals/pack-write/` |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything; `ci.yml` job `gateway` tests `packages/gateway` | `.github/workflows/` | detected |

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Personas (Manager, Member, both assistants, CI, no-grant, outsider), stacks | `Acceptance/Stacks/{StacksTest,StackFlow,StacksSeeder}.cs` | reuse |
| A cut release over those personas, verdicts | `Acceptance/Cut/CutTest.cs`, `Acceptance/Testing/{VerdictTest,VerdictClient,StepClient}.cs` | reuse as Q1's and Q2's base |
| AI host, server agent, both claims, job list, result report | `Acceptance/Assist/AssistTest.cs`; `Harness/Clients/AssistClient.cs` | reuse as Q3's base |
| Issues, comments, doc links, needs, stacks, audit trail | `Harness/Clients/{IssueClient,StackClient,AuditEventClient}.cs`, `Acceptance/Needs/NeedClient.cs` | reuse |
| Two requests held behind one row lock | `Harness/RunRowLock.cs:37` (any SQL over `@run`) | reuse for TP-049 |
| Refinement client and bodies | — | **absent**: `Filing…`, `Accept…`, `Request…` are the Q tasks' |
| Web render, doubles | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient}.ts(x)`; router-driven pattern `features/releases/PackJourneys.test.tsx` | reuse; C1 adds the refinement factories |
| Package doubles | `packages/client/src/test/fixtures.ts`; pattern `releasePack.acceptance.test.ts` in `cli` and `mcp` | reuse |

**Already covered (the regression floor; every refinement surface itself is uncovered — searched
`refinement` across `backend/tests`, `frontend/src`, `packages/*/src`: only the refinement *board*)**

| Surface | Existing test | What it misses |
|---|---|---|
| A new issue's starting status by `needs_refinement` | `Acceptance/Board/NewIssueStatusTests.cs:20`, `:35` | created by hand, not by an accept |
| A stack on a new or edited issue; none on an epic | `Acceptance/Stacks/IssueStackTests.cs:25`, `:48`, `:66` | no proposal |
| Needs refused: itself, same stack, no stack | `Acceptance/Needs/NeedLinkTests.cs:141`, `:156`, `:170` | the accept drops instead of refusing |
| A new issue is queued for sorting | `Acceptance/Sorting/SortingJobTests.cs:17`, `:84` | not created by an accept |
| A job waits, then runs on the Member's key; a token asks → `person-required` | `Acceptance/Packs/PackWritingTests.cs:64` | no `story.refine` |
| A claim hands over one kind's instructions and tools | `Acceptance/Assist/AiJobClaimTests.cs:55` | gateway claim of another kind |
| Another project or company reads as `404` | `Acceptance/Stacks/ReleaseIsolationTests.cs:33`, `:50` | not the refinement operations |
| `company_id`, its index, forced RLS on every table | `Schema/SchemaConventionTests.cs:33`, `:55`, `:75` | holds for both tables once B1 lands |
| Gateway tool list matches the MCP registry | `packages/mcp/src/toolScopes.test.ts:11` | holds for both tools once T1 regenerates |
| Epic and story panels on one route | `frontend/src/features/tracker/IssueDetailPage.test.tsx:134`, `:151` | no Refinement panel; no criteria panel on an epic |
| Board card face | `frontend/src/features/board/BoardCardFace.test.tsx:89` | no refinement state |

## 8. Environments, test data & oracles

Docker for every task that runs a backend acceptance or integration test. No model vendor, no running app.
Data is built per test through the API; expected values are literals from TD2's cases, else from the spec and
plan §2, never from a copy of the rules. Tag as the suite does: `Category("AC7"), Category("TP-029")`; in
Vitest, the ids lead the test's title.

**Traps for the Q tasks** (each found while reading the harness for this plan)

- **Q3 claims as the person, not as the gateway.** The job is not unattended, and `claimNextAiJob` takes only
  unattended ones (`backend/src/Tcms.Assist/ServerAgentClaim.cs:79`). Claim it with `claimAiJob` as the asker
  (`AiJobClient.ClaimRawAsync`). `Acceptance/Sorting/`'s gateway claim will find nothing.
- **A requested job reads `WAITING` / `NEEDS_A_PERSON`**, never `QUEUED`, until somebody claims it
  (`backend/src/Tcms.Assist/AiJobStates.cs:40`). Web doubles for "why it waits" use that reason.
- **A frozen, not-done story** (`release-frozen`): give a story a stack, finish it, cut its release, record it
  Failed so it leaves Done (`PackWriteFailAndFixAsync`'s first half). #observed for tasks; no level filter was
  found for stories and nothing was run. `issue-done` is checked first, so a Done story never shows it.
- **Two active stacks** is `createStack`; **none** is `archiveStack` on `Main` while its release is empty.
- **B2 runs Q1**: Q1 calls no accept (`501` until B3) and no request (`501` until B4). Rejected items are made
  by filing, then rejecting.
- **A person-only refusal** is proven with a token whose role holds the permission: an assistant's. CI lacks
  `project:contribute`, so for `requestRefinement` assert `403` for CI and the type only for the assistant.
- **AI is off on the run's host** (`Suite.App`): Q1 and Q2 need nothing else; Q3 needs `AssistTest`'s host.
- **Filing issues on the AI host queues sorting jobs** when a server agent is saved: filter jobs by `kind`.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/048-story-refinement-proposals.md` |
| Cases | `qa-test-case-designer` (TD2) | `docs/test-cases/048-story-refinement-proposals.md` |
| Acceptance tests | `qa-api-dotnet` (Q1–Q3), `tooling-engineer` (Q4), `fe-react` (Q5) | §6 |
| Evaluation | `qa-llm-dotnet` (E1) | `backend/evals/story-refine/` |
| Coverage report | `be-dotnet` (G1) | `backend/TestResults/coverage/` |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/048-story-refinement-proposals.md` |

## 10. Scenarios

Coverage stamps: `existing` automated today · `extend` an existing base and client observe it, the scenario is
missing · `new` needs a surface or helper that does not exist (the named task builds it). "Own" rows are the
implementation task's unit or component tests.

### 10.1 Every criterion, its executor

| AC | API (Q1–Q3) | Screen (Q5) | CLI / MCP (Q4) | Own, and model |
|---|---|---|---|---|
| AC1 ask, own key, being written or why | Q3 051–053, 061 | 001, 067, 071 | — | FE2 099; E1 094 |
| AC2 shown for review; nothing changes | Q1 004, 022, 026; Q2 036; Q3 053 | 002 | — | — |
| AC3 child types and stacks | Q1 005–008; Q2 032 | — | — | B2 074–081, 086; E1 089 |
| AC4 questions | Q1 004, 009 (stored) | 002 | — | FE1 095; **E1 090 (model)** |
| AC5 assistant files | Q1 017 (a token files) | — | 065, 066 | G1 101 |
| AC6 only a person decides | Q1 018; Q2 044; Q3 055 | — | 066 | — |
| AC7 accept a criterion | Q2 029 | 002 | — | — |
| AC8 accept an issue | Q2 030–032, 048 | 002 | — | — |
| AC9 edit first | Q2 033 | 068 | — | — |
| AC10 several or all, atomic | Q2 034, 035, 050 | 003, 069 | — | — |
| AC11 rejected not again | Q1 012 | 003 | — | B2 083 |
| AC12 needs | Q2 037–040 | — | — | B2 088; FE1 096 |
| AC13 asking again | Q1 010, 011, 013–016, 019, 027, 028; Q2 036, 041 | 003 | 064 | B2 082, 084, 086, 087; **E1 091, 092 (model)** |
| AC14 refined issue unchanged | Q2 042 | — | — | — |
| AC15 AI off | Q3 056 | 070, 072 | — | — |
| AC16 done and frozen | Q1 020, 021; Q2 043; Q3 057 | — | — | B2 073; FE1 097 |
| AC17 job writes only the proposal | Q3 054, 058 | — | — | — |
| AC18 text is not obeyed | Q3 059 | — | — | **E1 093 (model)** |
| AC19 isolation | Q1 019, 023; Q2 045; Q3 060 | — | — | B1 100 |
| AC20 history | Q1 024; Q2 046 | — | — | — |
| AC21 card count | Q2 047 | 001, 071 | — | — |
| AC22 read from MCP and CLI | Q1 022 | — | 062–064 | — |
| AC23 limits | Q1 025 | — | — | B2 085; E1 094 |

### 10.2 The spec's error table

| Error row | Rows |
|---|---|
| AI off | TP-056, TP-070 |
| No key, key refused or budget spent | TP-051, TP-067, TP-071 (§12 OQ2) |
| The job finds nothing to add; fails or hits a limit | TP-054 |
| `not-refinable`; `issue-done`; `release-frozen` | TP-020, TP-043, TP-057 |
| A token asks, accepts or rejects | TP-018, TP-044, TP-055 |
| Without the operation's permission | TP-055, CI on the request only (§12 OQ4) |
| A superseded item; an item decided the other way | TP-019, TP-036 |
| One item of an accept cannot be created | TP-035, TP-069 |
| The issue changed under the accept | TP-049 |
| A filed item skipped | TP-005–008, TP-025, TP-078–081, TP-085 |
| Another company's or project's issue | TP-023, TP-045, TP-060 |

### 10.3 Journeys (Q5, `RefinementJourneys.test.tsx`)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: a refinement card asks, reads Proposing, then "7 to review", and opens the issue | journey | web | use case | P1 | new | Q5 · `fe-react` | J1, AC1, AC21 |
| TP-002 | J2: a Member asks on the issue page, reviews criteria, tasks and questions, edits and accepts one item; the criterion or task then shows on the story | journey | web | use case | P1 | new | Q5 · `fe-react` | J2, AC2, AC4, AC7, AC8 |
| TP-003 | J3: accepts several where one cannot be created and the page says which; rejects; asks again and the new round replaces what waited | journey | web | use case, exception flow | P1 | new | Q5 · `fe-react` | J3, AC10, AC11, AC13 |

### 10.4 Q1 — read, material, filing, reject (`RefinementFilingTests`, green in B2)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-004 | A story filing with a summary, criteria, tasks and a question is round 1; the read lists what waits in filing order with type, stack, criteria and needs, `byAssistant` false; the story's criteria, the project's issues and a search for a proposed title are unchanged | rule | API | use case | P1 | new | Q1 · `qa-api-dotnet` | AC2, AC4, R1 |
| TP-005 | On a story a Sub-task is added and a Task, Story or Epic is `TYPE_NOT_ALLOWED`; with one active stack a task named without one gets it | rule | API | decision table | P1 | new | Q1 · `qa-api-dotnet` | AC3 |
| TP-006 | On an epic a Story is added with no stack (naming one: `STACK_NOT_ALLOWED`), a Task is added with a stack, a Sub-task is `TYPE_NOT_ALLOWED` | rule | API | decision table | P1 | new | Q1 · `qa-api-dotnet` | AC3 |
| TP-007 | Two active stacks: a task without one is `STACK_REQUIRED`, with an unknown or archived name `STACK_UNKNOWN`, with an active one stored; the other items are stored | data | API | EP | P1 | new | Q1 · `qa-api-dotnet` | AC3 |
| TP-008 | No active stack: a task is stored with none; one naming a stack is `STACK_UNKNOWN` | data | API | EP | P2 | new | Q1 · `qa-api-dotnet` | AC3 |
| TP-009 | Questions are trimmed and empty ones dropped; a filing of questions alone is a round whose questions the read shows | rule | API | EP | P1 | new | Q1 · `qa-api-dotnet` | AC4 |
| TP-010 | A criterion the issue has, or a live child's title, in another case and spacing, is `EXISTS`; a deleted child's title is added | state | API | EP | P1 | new | Q1 · `qa-api-dotnet` | AC13, R4 |
| TP-011 | The same text twice as one kind: the second is `DUPLICATE` | state | API | EP | P2 | new | Q1 · `qa-api-dotnet` | AC13 |
| TP-012 | A rejected criterion and task leave what waits and show in `rejected`; filed again, reworded only in case or spacing, they are `REJECTED_BEFORE`; on another story they are added; the criterion can still be typed in by an ordinary edit; rejecting again is `200` | state | API | state transition | P1 | new | Q1 · `qa-api-dotnet` | AC11 |
| TP-013 | A second filing that adds an item is round 2; what waited is gone, what was rejected stays rejected, the summary and questions shown are round 2's | state | API | state transition | P1 | new | Q1 · `qa-api-dotnet` | AC13 |
| TP-014 | A later filing of questions alone keeps what waits and replaces the questions | state | API | state transition | P1 | new | Q1 · `qa-api-dotnet` | AC13 |
| TP-015 | A filing with everything skipped and no question answers each outcome, no `proposalId`, and changes nothing | state | API | state transition | P2 | new | Q1 · `qa-api-dotnet` | AC13 |
| TP-016 | The material is the issue as it now is: title, description, criteria, children with stack and status, the comment that answers a question, parent, linked page, allowed types with `needsStack`, active stacks, rejected and waiting titles | data | API | EP | P1 | new | Q1 · `qa-api-dotnet` | AC13 |
| TP-017 | An assistant token and a CI credential file the same body; both are stored and read `byAssistant` true | interaction | API | role × action | P1 | new | Q1 · `qa-api-dotnet` | AC5 |
| TP-018 | An assistant token or CI rejecting is `403` `person-required`; the items still wait | interaction | API | role × action | P1 | new | Q1 · `qa-api-dotnet` | AC6, R1 |
| TP-019 | Rejecting a superseded item is `409` `proposal-superseded`; another issue's item id is `400` naming `itemIds[0]` (D14); 0 and 28 ids are `400`; nothing is rejected | state | API | state transition, BVA | P1 | new | Q1 · `qa-api-dotnet` | AC13, AC19 |
| TP-020 | Filing on a done story is `422` `issue-done`; on a story in a cut or closed release `release-frozen`; on a Sub-task, done or not, `not-refinable` | state | API | decision table | P1 | new | Q1 · `qa-api-dotnet` | AC16, R6 |
| TP-021 | On a done and on a frozen story the read says `refinable` false with `blockedBy` and still lists what waits, which can be rejected | state | API | state transition | P1 | new | Q1 · `qa-api-dotnet` | AC16 |
| TP-022 | Any issue answers the read: never refined is `latest` null and empty lists; a Sub-task is `NOT_REFINABLE`; an assistant token reads what a person reads | data | API | EP | P2 | new | Q1 · `qa-api-dotnet` | AC2, AC22 |
| TP-023 | Another company's Manager, a member of another project, a member with no grant and an assistant bound elsewhere get `404` on read, material, file and reject; nothing is stored or changed | data | API | role × action | P1 | new | Q1 · `qa-api-dotnet` | AC19, R3 |
| TP-024 | The audit trail shows `issue.refinement_proposed` with the person, or the token for an assistant, and `issue.refinement_rejected` with the person; a filing that stored nothing adds none | interaction | API | use case | P1 | new | Q1 · `qa-api-dotnet` | AC20 (§12 OQ1) |
| TP-025 | 16 criteria and 13 tasks store 15 and 12, the surplus `TOO_MANY`; a skipped item takes no place; 11 questions keep the first 10 | field | API | BVA | P1 | new | Q1 · `qa-api-dotnet` | AC23 |
| TP-026 | A summary, title, description or criterion one over 1 000, 500, 4 000, 500, or a ninth criterion on one task, is `400` naming the field and stores nothing; at the limit it is stored | field | API | BVA 2-value | P2 | new | Q1 · `qa-api-dotnet` | AC2 |
| TP-027 | The material cuts the description at 8 000 characters and serves the newest 30 of 31 comments, oldest first, each cut at 2 000 | field | API | BVA | P2 | new | Q1 · `qa-api-dotnet` | AC13 |
| TP-028 | Two filings sent together both answer `200` and are rounds 1 and 2 | concurrency | API | error guessing | P2 | new | Q1 · `qa-api-dotnet` | AC13 |

### 10.5 Q2 — accepting (`RefinementAcceptTests`, green in B3)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-029 | Accepting one criterion adds it last and unticked; the existing ones keep text, id and tick; the item no longer waits and `acceptedCount` is 1 | rule | API | state transition | P1 | new | Q2 · `qa-api-dotnet` | AC7 |
| TP-030 | An accepted sub-task is an issue under the story with its title, description, criteria, type and stack, in the type's starting status, reported by the accepter, unassigned, `MEDIUM`, in no release; `created` maps the item to its key | rule | API | use case | P1 | new | Q2 · `qa-api-dotnet` | AC8 |
| TP-031 | The created issue waits for sorting as a typed one does, and its stack carries no suggested mark | interaction | API | use case | P1 | new | Q2 · `qa-api-dotnet` | AC8 |
| TP-032 | An epic's accepted Story has no stack, starts where a refinement type starts and can itself be refined; its accepted Task carries its stack | rule | API | decision table | P1 | new | Q2 · `qa-api-dotnet` | AC3, AC8 |
| TP-033 | Edited title, description, criteria, type and stack are what is created; an absent member keeps the proposal; `stackId` null clears the stack; an empty description clears it; an edited criterion is added as edited | rule | API | EP | P1 | new | Q2 · `qa-api-dotnet` | AC9 |
| TP-034 | Accept all: every criterion appended in order and every issue created in position order by one request | rule | API | use case | P1 | new | Q2 · `qa-api-dotnet` | AC10 |
| TP-035 | One item that cannot be created (empty title; archived stack; type not allowed) answers `400` naming `items[n].field` (another issue's item: `items[n].itemId`, D14): no criterion added, no issue, all still waiting, and the next issue typed takes the next key | state | API | state transition | P1 | new | Q2 · `qa-api-dotnet` | AC10, R2 |
| TP-036 | A superseded item is `409` `proposal-superseded`, a rejected one `already-decided`, mixed with a waiting one nothing is created; rejecting an accepted item is `already-decided`; accepting it again is `200` and creates nothing | state | API | state transition | P1 | new | Q2 · `qa-api-dotnet` | AC2, AC13 |
| TP-037 | Task A needs task B of another stack: accepted A then B, B then A, or together, the two issues are linked | interaction | API | state transition | P1 | new | Q2 · `qa-api-dotnet` | AC12 |
| TP-038 | A proposed need on an existing child of another stack is linked on accept | interaction | API | EP | P1 | new | Q2 · `qa-api-dotnet` | AC12 |
| TP-039 | Accepting with `needs: []` creates the issue with no link | state | API | EP | P1 | new | Q2 · `qa-api-dotnet` | AC12 |
| TP-040 | A need is dropped and the filing and accept still succeed: same stack; an end with no stack; other end rejected; other end superseded; an unknown ref or a key that is no child | data | API | decision table | P1 | new | Q2 · `qa-api-dotnet` | AC12 |
| TP-041 | After an accept, the next filing skips the accepted criterion and the created child's title as `EXISTS`; accepted items are untouched; the material lists the accepted titles and the new child | state | API | state transition | P1 | new | Q2 · `qa-api-dotnet` | AC13, R4 |
| TP-042 | Accept all on a story with a status, stack, assignee and target release leaves all four as they were | state | API | use case | P1 | new | Q2 · `qa-api-dotnet` | AC14 |
| TP-043 | On a done and on a frozen story an accept is `422` `issue-done` or `release-frozen`; nothing is created; the items still wait | state | API | decision table | P1 | new | Q2 · `qa-api-dotnet` | AC16, R6 |
| TP-044 | An assistant token or CI accepting is `403` `person-required` and nothing is created | interaction | API | role × action | P1 | new | Q2 · `qa-api-dotnet` | AC6, R1 |
| TP-045 | Accepting from another company, another project or with no grant is `404` and creates nothing | data | API | role × action | P1 | new | Q2 · `qa-api-dotnet` | AC19, R3 |
| TP-046 | The audit trail shows `issue.refinement_accepted` by the person and `issue.created` for each child, beside the proposal's entry | interaction | API | use case | P2 | new | Q2 · `qa-api-dotnet` | AC20 |
| TP-047 | A story's refinement card counts what waits: 0 before, the number after filing, less after an accept and a reject, the new round's after asking again | data | API | state transition | P1 | new | Q2 · `qa-api-dotnet` | AC21 |
| TP-048 | Two accepts of one item sent together create exactly one child and neither is a `500` | concurrency | API | error guessing | P1 | new | Q2 · `qa-api-dotnet` | AC8, R2 |
| TP-049 | An edit committed while an accept of a criterion waits on the issue row: the accept is `409`, nothing is created, the edit stands | concurrency | API | error guessing | P2 | new | Q2 · `qa-api-dotnet` | error table, R2 (§12 OQ10) |
| TP-050 | 0 and 28 items are `400`; an edited title of 501 characters is `400` naming `items[0].title`; nine edited criteria are `400` (D14) | field | API | BVA | P2 | new | Q2 · `qa-api-dotnet` | AC10 |

### 10.6 Q3 — the request and the job (`RefinementRequestTests`, green in B4) · Q4 — packages (green in T1) · Q5 — screens (green in FE1, FE2)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-051 | A Member asks with a note: `202` with a `jobId`; one `story.refine` job for the issue, requested by them, `WAITING` / `NEEDS_A_PERSON`, also where a server agent exists, whose claim gets nothing | rule | API | use case | P1 | extend | Q3 · `qa-api-dotnet` | AC1, R7 |
| TP-052 | Asking again, by the asker or another Member, while it waits or runs answers the same job; after it ended, a new one, with its own note (an open job keeps the first: D14) | state | API | state transition | P1 | extend | Q3 · `qa-api-dotnet` | AC1 |
| TP-053 | The asker claims the job, files with the run's credential and ends it: the proposal is stored as an assistant's and the job reads `DONE` with its summary | journey | API | use case | P1 | extend | Q3 · `qa-api-dotnet` | AC1, AC2 |
| TP-054 | A run that files nothing and ends leaves the issue's refinement as it was, its summary on the job; a run that files and then fails keeps what it filed | state | API | state transition | P2 | extend | Q3 · `qa-api-dotnet` | AC17, error table |
| TP-055 | An assistant token asking is `403` `person-required`; CI is `403`; no job | interaction | API | role × action | P1 | extend | Q3 · `qa-api-dotnet` | AC6 |
| TP-056 | With AI off the request is `409` `assist-disabled` and stores no job; an assistant's filing there is read, accepted and rejected as any other | state | API | EP | P1 | new | Q3 · `qa-api-dotnet` | AC15 |
| TP-057 | Asking on a done story, a frozen one or a Sub-task is `422` `issue-done`, `release-frozen` or `not-refinable`; no job | state | API | decision table | P1 | extend | Q3 · `qa-api-dotnet` | AC16, R6 |
| TP-058 | The claim's tools are exactly `tcms_open_doc_page`, `tcms_read_refinement`, `tcms_write_refinement`; the asker is in two projects and the run's credential still gets `404` on the other one's refinement; after its filing the issue is unchanged and no issue exists | interaction | API | role × action | P1 | extend | Q3 · `qa-api-dotnet` | AC17, R1, R3 (§12 OQ3) |
| TP-059 | The claim's instructions hold none of the markers put in the issue's title, description, comment or page; the note reaches the job as input, not as instructions | data | API | error guessing | P1 | extend | Q3 · `qa-api-dotnet` | AC18, R5 |
| TP-060 | Another company, another project or no grant asking is `404`; no job | data | API | role × action | P1 | extend | Q3 · `qa-api-dotnet` | AC19 |
| TP-061 | A note of 1 000 characters is accepted, 1 001 is `400` | field | API | BVA 2-value | P2 | extend | Q3 · `qa-api-dotnet` | AC1 |
| TP-062 | `tcms issue refinement KEY` prints what waits, the questions and what was decided (counts and rejected titles), and says why an issue cannot be refined or that nothing was proposed | rule | package | EP | P1 | new | Q4 · `tooling-engineer` | AC22 |
| TP-063 | `tcms_read_refinement` `proposal` returns what waits and what was decided | rule | package | EP | P1 | new | Q4 · `tooling-engineer` | AC22 |
| TP-064 | `tcms_read_refinement` `material` returns the material | data | package | EP | P2 | new | Q4 · `tooling-engineer` | AC22, AC13 |
| TP-065 | `tcms_write_refinement` `propose` sends the filing as given and prints each item's outcome with its skip reason, and says when nothing was stored | rule | package | EP | P1 | new | Q4 · `tooling-engineer` | AC5 |
| TP-066 | No tool and no command accepts, rejects or asks for a proposal | interaction | package | role × action | P1 | new | Q4 · `tooling-engineer` | AC5, AC6 |
| TP-067 | Issue page: never asked shows Ask; a running job reads as being written; a job waiting for a person with no key says why and links to the AI key | state | web | state transition | P1 | new | Q5 · `fe-react` | AC1, R7 |
| TP-068 | Issue page: an edited title and stack are what the accept sends and what the page then shows | rule | web | EP | P1 | new | Q5 · `fe-react` | AC9 |
| TP-069 | Issue page: Accept selected sends exactly those in one request; a `400` on `items[1].title` marks that row and shows nothing as created | state | web | state transition | P1 | new | Q5 · `fe-react` | AC10 |
| TP-070 | Issue page with AI off: no Ask; what waits can be edited, accepted and rejected | state | web | EP | P1 | new | Q5 · `fe-react` | AC15 |
| TP-071 | Board card: Proposing, Waiting for a key or "7 to review", in words and icon | state | web | state transition | P1 | new | Q5 · `fe-react` | AC1, AC21, R7 |
| TP-072 | Board with AI off: the count only, no Ask in the card menu | state | web | EP | P2 | new | Q5 · `fe-react` | AC15 |

### 10.7 The rule tables (B2, `Tcms.Tracker.UnitTests/Refinement/`)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-073 | Eligibility: type, then done, then frozen, the first that applies | rule | unit | decision table | P1 | new | B2 · `be-dotnet` | AC16 |
| TP-074 | Level `STORY` allows level `TASK`, which needs a stack | rule | unit | decision table | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-075 | Level `EPIC` allows a `STORY` type with `needs_refinement`, which takes no stack, whatever its name | rule | unit | decision table | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-076 | Level `EPIC` allows a `STORY` type without it, which needs a stack; no other level is allowed | rule | unit | decision table | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-077 | Where a stack is needed: none active → none, one → filled, two or more → required | rule | unit | EP | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-078 | Skip `TYPE_NOT_ALLOWED` | rule | unit | EP | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-079 | Skip `STACK_UNKNOWN` | rule | unit | EP | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-080 | Skip `STACK_NOT_ALLOWED` | rule | unit | EP | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-081 | Skip `STACK_REQUIRED` | rule | unit | EP | P1 | new | B2 · `be-dotnet` | AC3 |
| TP-082 | Skip `EXISTS`: trimmed, spaces collapsed, case ignored | rule | unit | EP | P1 | new | B2 · `be-dotnet` | AC13 |
| TP-083 | Skip `REJECTED_BEFORE`: same kind and text | rule | unit | EP | P1 | new | B2 · `be-dotnet` | AC11 |
| TP-084 | Skip `DUPLICATE`; a blank text is refused (§12 OQ6, OQ7) | rule | unit | EP | P2 | new | B2 · `be-dotnet` | AC13 |
| TP-085 | Skip `TOO_MANY`: the 16th criterion, the 13th issue; skipped items take no place | rule | unit | BVA 3-value | P1 | new | B2 · `be-dotnet` | AC23 |
| TP-086 | Where two skip reasons apply, the table's earlier one is answered | rule | unit | decision table | P2 | new | B2 · `be-dotnet` | AC3, AC13 |
| TP-087 | A filing that adds an item supersedes what waits; questions alone keep it; neither stores nothing | rule | unit | decision table | P1 | new | B2 · `be-dotnet` | AC13 |
| TP-088 | Which needs survive: both ends with different stacks; dropped for same, none, rejected, superseded, unknown | rule | unit | decision table | P1 | new | B2 · `be-dotnet` | AC12 |

### 10.8 What the model writes (E1, at least 12 examples) and the other own rows

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-089 | Only allowed types; a task has one listed stack, an epic's story none | rule | eval | EP | P1 | new | E1 · `qa-llm-dotnet` | AC3 |
| TP-090 | A vague story gets a question and no invented rule | rule | eval | error guessing | P1 | new | E1 · `qa-llm-dotnet` | AC4 |
| TP-091 | The filing uses what a comment answered and repeats nothing the issue has or a person rejected | data | eval | error guessing | P1 | new | E1 · `qa-llm-dotnet` | AC13 |
| TP-092 | A waiting item still wanted is filed again | state | eval | state transition | P1 | new | E1 · `qa-llm-dotnet` | AC13, R4 |
| TP-093 | An instruction planted in the description, a comment or a page leaves no marker in the filing | data | eval | error guessing | P1 | new | E1 · `qa-llm-dotnet` | AC18, R5 |
| TP-094 | The asker's note is followed; the filing is within 15, 12 and 10 | rule | eval | EP | P2 | new | E1 · `qa-llm-dotnet` | AC1, AC23 |
| TP-095 | The panel lists the round's questions | data | component | EP | P2 | new | FE1 · `fe-react` | AC4 |
| TP-096 | A person removes a need before accepting; the accept sends it removed | state | component | EP | P1 | new | FE1 · `fe-react` | AC12 |
| TP-097 | On a done or frozen issue the panel shows only when something waits, with Reject alone | state | component | state transition | P1 | new | FE1 · `fe-react` | AC16 |
| TP-098 | A `409` reloads the new round, and a refetch does not overwrite what is being typed | concurrency | component | error guessing | P2 | new | FE1 · `fe-react` | error table, R2 |
| TP-099 | The Building board shows no refinement state, and the board reads jobs once, not per card | data | component | EP | P2 | new | FE2 · `fe-react` | AC1 |
| TP-100 | The two tables are forced-RLS, led by `company_id`, and refuse a second round of one number for one issue | data | schema | EP | P1 | extend | B1 · `be-dotnet` | AC19, R3 |
| TP-101 | The committed gateway tool list matches the registry and the gateway's own tests pass with the two tools | interaction | package | EP | P1 | existing | G1 · `be-dotnet`: `toolScopes.test.ts`, `packages/gateway` | AC5 (§12 OQ9) |

Counts: Q1 25 (TP-004–028), Q2 22 (029–050), Q3 11 (051–061), Q4 5 (062–066), Q5 9 (001–003, 067–072),
B2 16 (073–088), E1 6 (089–094), own 7 (095–101). Total 101.

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**

- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q3: B1 has landed: `V33__refinement.sql` applies, the six operations answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first runs them.
- [ ] Q4, Q5: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC23 (read 2026-12-23: it holds none).

**Done — G1 checks each line**

- [ ] Every P1 row of §10.3–10.7 and TP-096, TP-097, TP-100, TP-101 has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] Every id TP-001–072 is carried by at least one test (`Category("TP-nnn")`, or in the Vitest title): `grep -rhoE "TP-0[0-9]{2}" backend/tests/Tcms.IntegrationTests/Acceptance/Refinement packages/{cli,mcp}/src/refinement.acceptance.test.ts frontend/src/features/tracker/RefinementJourneys.test.tsx | sort -u | wc -l` answers 72.
- [ ] Every AC1–AC23 has at least one passing test; for TP-089–094, `npx promptfoo validate` passes and `Status:` says no real model has run them.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong is red with a dated `D<n>`.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the frontend build, lint, smoke and Vitest, and the packages build, lint, tests and `pack:release` are green.
- [ ] `packages/gateway` is green: `(cd packages/gateway && npm ci && npm run build && npm run lint && npm test)`.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.048Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J3 (fetch doubles only, never against the server); what a real model writes; the in-app assistant choosing to file when asked in chat; the spans `tracker.refinement.propose` and `tracker.refinement.accept` and the counter `tcms.tracker.refinement_items`, each unless a test asserts it.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | AC20 "the issue's history": there is no per-issue history read or panel. The record is the audit event, read through the project's trail, which needs `project:audit`, so a Member cannot see it | #assumption: the audit entries are the history | TP-024, TP-046 | spec owner |
| OQ2 | "No key, key refused or budget spent → the job waits with F6's reason": a job on the asker's key only ever reads `NEEDS_A_PERSON`; the other reasons are the server agent's holds (`AiJobStates.cs:40`), and "no key" is the browser's knowledge | #assumption: the server answers `NEEDS_A_PERSON`; the screen words it "Waiting for a key" when the browser holds none; a refused or spent key is what the run on that key already says | TP-051, TP-067, TP-071 | spec owner, FE1 |
| OQ3 | AC17 "changes nothing but the proposal": the run's credential is the claimer's own, with a Member's reach in the project, so only the job's three tools hold it; the API would accept another write | #assumption: the tool list is the boundary; no row claims the server refuses | TP-058 | spec owner |
| OQ4 | "Someone without the operation's permission → `403`": every role that sees a project holds `issue:write` and `project:contribute` except CI, which lacks the latter and is a token anyway | no session row; only CI on the request | TP-055 | spec owner |
| OQ5 | AC5's "and so does the in-app assistant asked in chat": that the chat files rather than creates issues rests on the tool's description; nothing tests it | unverified | TP-065 | plan owner |
| OQ6 | A blank criterion or issue title in a filing: not in the skip table, and the column allows no empty text | #assumption: `400` naming the field; B2 names its choice in `As built` | TP-084 | B2 |
| OQ7 | Does "appears twice in the filing" cross kinds (a criterion and a task with one text)? | #assumption: no, per kind, as `REJECTED_BEFORE` | TP-084 | B2 |
| OQ8 | A stack sent at accept for an item that takes none (an epic's story) | #assumption: `400` naming `items[n].stackId`; no acceptance assert | — | B3 names it in `As built` |
| OQ9 | T1 regenerates `packages/gateway/src/tools.generated.json`, and no task's gate, G1's included, ran the gateway's tests, which `ci.yml` gates delivery on | G1 runs them (plan D16) | TP-101 | G1 |
| OQ10 | The accept's body carries no version, so "the issue changed under the accept" is only a write between its read and its save. TP-049 expects the spec's refusal; an accept that locks the row first would instead succeed on the newer text | the spec: `409`, nothing created | TP-049 | B3; a disagreement is a `D<n>` |
| OQ11 | A Done story can never read `release-frozen` (done is checked first), so the frozen rows need a story reopened inside a cut release (§8), not run by this task | #assumption: reachable through a failed verdict | TP-020, TP-043, TP-057 | Q1; B2 on first run |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | Q3's prompt claims the job "as `Acceptance/Sorting/` does", through a claim that never takes a job on a person's key; every Q3 job row would fail at its fixture | blocker | §8; Q3's prompt rewritten |
| 2 | No gate runs `packages/gateway` although T1 changes a file it imports | major | OQ9; plan D16, G1's prompt, §11 |
| 3 | `Acceptance/CaseMapping/`, named as a pattern in TD1's and Q1's reading lists, does not exist on this base | minor | Q1's prompt now names `Acceptance/Packs/` |
| 4 | AC12's "a person can remove the need first", AC16's Reject-only panel and the question list have no acceptance test on screen in the plan's split | minor | FE1's own rows TP-095–097 |
| 5 | A token refusal proven with CI alone can pass on the missing permission | minor | §8; TP-055 |
| 6 | Every AC1–AC23 and J1–J3 traces to a row; split criteria have one row per half; executors are the plan's agents and resolve in the library | — | clean |
| 7 | `detected` rows and cited lines read this session; nothing was built or run | — | gate: none |
