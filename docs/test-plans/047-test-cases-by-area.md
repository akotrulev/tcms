# Test Plan — Test cases mapped to issues by area (047)

**Covers:** `docs/specs/2026-12-20-test-cases-by-area-design.md` AC1–AC18 and journeys J1–J4
**Plan version:** 1 · 2026-12-23 (task TD1 of `docs/plans/047-test-cases-by-area.md`)

## 1. Overview & references

For an issue, existing cases of its area are suggested and a new one is proposed where none covers it; a person
decides; in a cut release the linked cases' results stand beside the verdict, can fill it and can be run.

Headline risks: **a result that proves nothing is shown as proof** (stale, another version or stack), and
**something links or decides without a person**.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC18, error table, J1–J4, S1–S4, endpoints and schemas | the spec | documented |
| Names, refusal table, result tables, limits, task and test split | plan 047 §2, §4, D11, D12 | documented |
| Harness, existing behaviour and coverage | code at `fc683af9`, cited in §6, §7, §12 | #observed |
| Defaults where the spec is silent | §12 | #assumption |

`docs/business-model/` has no area for releases or tracker issues, so no cross-section was read.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | branch `plan-queue/047-test-cases-by-area-420570`, base `fc683af9` (044 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Database | PostgreSQL 17; highest migration `V39__release_packs.sql`. This plan's `V32` sorts below `V36`–`V39` and needs no table of theirs; G1 renumbers it (D9) | detected: `backend/db/migrations/` |
| Contract | `docs/specs/openapi.yaml` after C1 | detected |
| Model | `claude-sonnet-5-5` in the evaluation; a real job runs on whatever the asker set up | stated: plan E1 |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Local macOS; Linux in `ci.yml` / `tests.yml` | — | gates run locally; the integration suite runs nightly on Linux |
| Browser | none: jsdom only | no browser suite; no supported-browser matrix is stated (searched `playwright.config.*`, `e2e/`) [TBD — product owner] |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · Test.Sdk · RestSharp · Testcontainers.PostgreSql · coverlet · NSubstitute | 4.6.1 · 18.13.0 · 114.1.0 · 4.17.0 · 10.1.1 · 6.2.0 | detected: `backend/Directory.Packages.props` |
| Node · Vitest · Testing Library · jsdom · TypeScript | 22.23.4 · ^4.1.11 · ^16.3.2 · ^28.1.0 · ~6.0.2 | detected: `node --version`, `frontend/package.json`, `packages/*/package.json` |
| promptfoo | 0.128.0 | detected: `backend/evals/pack-write/package.json` |

## 3. Scope

**In scope:** AC1–AC18 (§10.1); J1–J4; the refusal table and both result tables of plan §2 (§10.3); every row of
the spec's error table (§10.4); the material's limits; the two tools and the one command.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Authoring cases by hand; a run for a whole release; runbook tests | the spec's "Out" | F16 |
| A browser e2e suite; any walk of the app; any endpoint called by hand | D3, D11 | a browser harness exists |
| Performance: the contents read counting all issues in one query | no budget stated; B4 reads it in review | a release page is reported slow |
| Spans `tracker.cases.suggest`, `tracker.cases.release_read`, counter `tcms.tracker.case_suggestions` | no test asserts them; G1 lists them unverified | a signal is relied on |
| Two writers racing past the 20 or 10 cap, or one title twice | no constraint backs them (OQ4) | it is seen |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| AC1's "that cover it", AC2's and AC16's behaviour against a real vendor | no task calls one; E1 proves only that its assertions can fail | the owner's go-live checks |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation (rows) |
|---|---|---|---|
| R1 | A stale, other-version or other-stack result reads as proof, or a good one is dropped; a verdict is filled from it | M × H | TP-025–028, TP-052–063 |
| R2 | A token or a job accepts or rejects; a verdict is recorded without a save | M × H | TP-012, TP-021, TP-037, TP-003 |
| R3 | Suggestions, material or results reach another company or project | L × H | TP-016, TP-023, TP-032, TP-037 |
| R4 | Text in an issue, comment, sheet or case is obeyed by the job | M × H | TP-037, TP-078 |
| R5 | A rejected or decided case comes back, or the review queue floods | M × M | TP-010, TP-013, TP-014, TP-020, TP-022, TP-045–051 |
| R6 | The job picks a case that does not cover, or misses the gap | H × M | TP-074–077 |
| R7 | An issue with no case behaves differently than before | L × H | TP-030 and the floor in §7 |
| R8 | A request never becomes the asker's job, or a job runs that nobody asked for and spends a key | M × M | TP-033–036, TP-002 |

## 5. Test approach

| Level / type | Covers | Harness (§6) | Executor |
|---|---|---|---|
| API acceptance | the API half of each criterion against the real server and Postgres | `Tcms.Acceptance.047Q1`–`Q4`, folded by G1 | `qa-api-dotnet` |
| Web journey (RTL, `fetch` doubles) | J1–J4, AC3's AI-off control, AC14's closed release | `frontend/` Vitest | `fe-react` (Q5) |
| Package acceptance (`fetch` doubles) | AC18, AC3's tool half | `packages/` Vitest | `tooling-engineer` (Q6) |
| Unit and component | the three tables, branches | each implementation task's own | `be-dotnet`, `tooling-engineer`, `fe-react` |
| Model evaluation | what the job picks, proposes and ignores | `backend/evals/case-suggest/` | `qa-llm-dotnet` (E1) |
| Schema and architecture | RLS, the unique row, module references | `Schema/`, `Tcms.ArchitectureTests` | `be-dotnet` (B1) |

No exploratory, performance or accessibility row: no task drives the app. Security is the person-only,
isolation and planted-text rows above; the plan has no `qa-security` task.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit, in-process host, Testcontainers Postgres 17 (Docker) | temporary `backend/tests/Tcms.Acceptance.047Q<n>/` | detected pattern: `docs/specs/parallel-work-rules.md` "Tests one task ahead of the code"; harness `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit, NSubstitute | `Tcms.Tracker.UnitTests/Releases/Cases/` (new folder), `Tcms.Repository.UnitTests/Proposals/`, `Tcms.Execution.UnitTests/Runs/`, `Tcms.Assist.UnitTests/` | detected projects |
| Web | Vitest + RTL + jsdom | `frontend/src/features/{tracker,releases,proposals}/` | detected |
| Packages | Vitest | `packages/cli/src/`, `packages/mcp/src/` | detected |
| Evaluation | promptfoo | `backend/evals/case-suggest/` | proposed, shaped like `backend/evals/sorting/` |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

Paths below are under `backend/tests/Tcms.IntegrationTests/` unless they start at a repository root folder.

| Seam | Path | State |
|---|---|---|
| Cut release, areas, stacks, personas, tokens | `Acceptance/Testing/VerdictTest.cs` over `Acceptance/Cut/CutTest.cs`, `Acceptance/Stacks/StacksTest.cs`; `VerdictCutAsync`, `VerdictLetTimePassAsync` | reuse as Q1's and Q3's base |
| AI host, claim, report, waiting reason | `Acceptance/Assist/AssistTest.cs`; `Harness/Clients/AssistClient.cs` (`AiJobClient`, `GatewayClient`) | reuse as Q4's base |
| Outbox drained by hand | `Acceptance/PullRequests/OutboxDrain.cs` (default host); `Acceptance/Sorting/JobSortingTest.cs` (`DrainAsync`, AI host) | reuse |
| Proposals | `Harness/Clients/AiProposalClient.cs`, `Harness/ProposalBodies.cs` (accept sends no body, list takes no `issueKey`: Q2 adds its own) | extend |
| Link write and read | `Harness/Clients/IssueClient.cs:160`; `Harness/ReleaseFlow.cs:55` | reuse |
| Runs, approval gate, CI results | `Harness/Clients/{RunClient,IngestionClient,CaseClient}.cs`; `Harness/RunFlow.cs:66` (`GateAsync`) | reuse |
| Clients for the new operations | — | **absent**: `Suggest…`, `IssueProposal…`, `ReleaseCase…`, `SuggestRequest…` are the Q tasks' |
| Web doubles and router render | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient}.ts(x)`; pattern `frontend/src/features/releases/TestingJourneys.test.tsx` | reuse (C1 adds the new shapes) |
| Package doubles | `packages/client/src/test/fixtures.ts`; `packages/cli/src/test/harness.ts`; pattern `releaseTesting.acceptance.test.ts` in `cli` and `mcp` | reuse |

**Already covered (the regression floor)**

| Surface | Existing test | What it misses |
|---|---|---|
| `GET`/`PUT /issues/{key}/test-cases` | `Tracker/ReleaseEndpointTests.cs:117`; `backend/tests/Tcms.Tracker.UnitTests/Releases/ReleaseRouteTests.cs:150` | the adding `POST` |
| Proposal accept and reject; a credential may not decide | `Repository/AiProposalEndpointTests.Decisions.cs:33`, `:59`, `:96`, `:133` | no issue, no edited case |
| Proposal page accept and refusal | `frontend/src/features/proposals/ProposalPage.test.tsx:173`, `:195` | no issue named |
| Linked cases on the issue page | `frontend/src/features/tracker/IssueDetailPage.test.tsx:460` (empty panel only) | `LinkedCasesPanel` has no test of its own |
| `issue show` lists linked cases; `PUT` from the CLI | `packages/cli/src/main.test.ts:834`, `writes.test.ts:1757` | no `issue cases` |
| A run made by hand stores `releaseStack` | `Acceptance/Stacks/ReleaseReadersTests.cs:228` | **the run half of B4 is already built** (OQ2) |
| The approval gate and its override | `Execution/RunCloneEndpointTests.cs:308` | a run made from a release's case ids |
| Verdicts and close with no linked case | `Acceptance/Testing/VerdictTests.cs:14`, `:53`; `ProductionAndCloseTests.cs:17`, `:496` | new `cases` members at zero |
| A job runs with only its tools | `packages/gateway/src/jobs.test.ts:138` | holds for `case.suggest`; Q4 asserts the list itself |
| MCP tool list matches the registry | `packages/mcp/src/toolScopes.test.ts:11` | holds once T1 regenerates |

No test anywhere names suggestions (searched `case-suggestions`, `CaseSuggestion` over `backend/`, `frontend/src`, `packages/*/src`).

## 8. Environments, test data & oracles

| Environment | Purpose | Access | External deps |
|---|---|---|---|
| Testcontainers Postgres 17 + in-process host | API acceptance, schema | Docker on the machine | none; no model, no vendor: a job is claimed and written with its own credential |
| jsdom / Node | web and package tests | none | `fetch` doubles checked against `openapi.yaml` |

- A cut release is made through `cutRelease`; a result through the run or ingestion endpoints, never a seeded row. Cases may be seeded.
- **The harness clock stands still and is shared.** A result recorded and an issue done in one test carry the same
  instant, and "before" is strict. To stage "before the last change", move `test_execution.executed_at` back by
  SQL, then reopen and finish the issue; `VerdictLetTimePassAsync` moves issue and check times but **not**
  executions. "Newest changed first" for candidates needs `test_case.updated_at` moved the same way.
- TP-025's cleared-verdict half needs time to pass between the result and the clear (`executed_at` and the
  check moved back). With one instant for both, the assertion passes under any cut-off rule.
- A refusal of a token asserts the problem type `person-required`, never a bare `403`: a CI token also lacks
  `project:contribute` and `case:create` beyond quarantine, so a permission refusal would pass the same test.
- A CI-token row is the pipeline's credential (`Ci`), an assistant row an `Agent` token; a session is neither.
- Expected values are literals (TD2's worked examples, else the spec and plan §2), never recomputed by the test.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Cases with steps and worked examples | `qa-test-case-designer` (TD2) | `docs/test-cases/047-test-cases-by-area.md` |
| API acceptance projects, then folded | `qa-api-dotnet` (Q1–Q4), `be-dotnet` (G1) | `backend/tests/Tcms.Acceptance.047Q<n>/` → `Acceptance/CaseMapping/` |
| Journey tests · package acceptance tests | `fe-react` (Q5) · `tooling-engineer` (Q6) | `features/tracker/CaseMappingJourneys.test.tsx` · `packages/{cli,mcp}/src/` |
| Evaluation | `qa-llm-dotnet` (E1) | `backend/evals/case-suggest/` |
| Coverage report; `Status:` of unverified things | `be-dotnet` (G1) | `backend/TestResults/coverage/`; the plan header |

## 10. Scenarios

### 10.1 Every criterion, where it is proven

A criterion split across tasks has a row or assertion per half. "Own" is the implementation task's unit or component test.

| AC | API | Screen (Q5) | CLI / MCP (Q6) | Own and model |
|---|---|---|---|---|
| AC1 suggest; area or whole project | Q1 TP-007, TP-008; Q4 TP-033, TP-034 | TP-001, TP-002 | TP-041 | FE2 TP-072 (row); B5 TP-068; **E1 TP-074, TP-077** |
| AC2 propose where nothing covers | Q2 TP-017 | TP-001 | TP-044 | **E1 TP-075** |
| AC3 own key; assistant; AI off | Q4 TP-035, TP-036; Q1 TP-008 (assistant writes) | TP-005 | TP-041, TP-043, TP-044 | B5 TP-068; FE1 TP-070 |
| AC4 accept links; rejected not again | Q1 TP-009, TP-010 | TP-001 | — | B2 TP-045–051; FE1 TP-070; E1 TP-076 |
| AC5 accept a proposal; edit; reject | Q2 TP-018–020; Q1 TP-011 | TP-001 | — | B3 TP-065, TP-066; FE1 TP-071 |
| AC6 only a person decides | Q1 TP-012; Q2 TP-021; Q4 TP-037 | — | — | T1 TP-069 (no such tool) |
| AC7 not again; 20 and 10 | Q1 TP-013, TP-014; Q2 TP-020, TP-022 | — | — | B2 TP-045–051; B3 TP-065; E1 TP-076 |
| AC8 counts in the release | Q3 TP-024 | TP-002 | TP-042 | FE2 TP-072 |
| AC9 results for this release | Q3 TP-025, TP-026 | TP-003 | TP-039, TP-042 | B4 TP-052–059; FE2 TP-073 |
| AC10 one press fills | Q3 TP-027 | TP-003 | — | B4 TP-060–063; FE2 TP-073 |
| AC11 run from the release | Q3 TP-028 | TP-004 | — | B4 TP-064; FE2 TP-073 |
| AC12 unapproved cases | Q3 TP-029 | TP-004 | — | FE2 TP-073 |
| AC13 no linked case, unchanged | Q3 TP-030 | TP-005 (link) | — | the floor in §7 |
| AC14 closed release | Q3 TP-031 | TP-006 | — | FE2 TP-072 |
| AC15 job changes and reads little | Q4 TP-037 | — | — | B5 TP-068 |
| AC16 planted text not obeyed | Q1 TP-015 (material is data fields) | — | — | T1 TP-069; **E1 TP-078 (model)** |
| AC17 other company or project | Q1 TP-016; Q2 TP-023; Q3 TP-032 | — | — | B1 `Schema/` |
| AC18 assistant and command line read | — | — | TP-038–042 | T1 TP-069 |

### 10.2 The acceptance tests, one test per row

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not; `existing` =
automated already (§7). P1 = R1–R4 or a criterion's main path.

| ID | Scenario (behaviour) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | "J1 …": on an issue a Member presses **Suggest cases**, sees what waits, accepts one, rejects one, **Edit** on the proposal opens the case editor, **Accept case** returns with it linked | journey | web | use case | P1 | new | `fe-react` (Q5) | J1, AC1, AC2, AC4, AC5 |
| TP-002 | "J2 …": a release row's chip shows its counts in words; an area's **Suggest cases** asks only for its issues with no linked case and nothing to review; rows read looking, then "n to review" | journey | web | use case | P1 | new | `fe-react` (Q5) | spec J4, AC1, AC8 |
| TP-003 | "J3 …": the drawer lists each case's result or Not run; **Use these results** sets Failed or Passed and writes a line per case only into an empty note; screen or API stays unchosen; nothing is submitted | journey | web | use case | P1 | new | `fe-react` (Q5) | spec J2, AC9, AC10 |
| TP-004 | "J4 …": **Run cases** makes a run of those cases for the release's version and stack and opens it; **Continue TR-n** is offered; a refusal shows **Run anyway**, which sends the override | journey | web | use case + exception | P1 | new | `fe-react` (Q5) | spec J3, AC11, AC12 |
| TP-005 | "AC3 AI off …": no Suggest control on issue, row, area or drawer; linking, results, running and filling work | rule | web | decision table | P1 | new | `fe-react` (Q5) | AC3, AC13 |
| TP-006 | "AC14 …": a closed release shows chips and the list, and no suggest, run or use control | state | web | state | P1 | new | `fe-react` (Q5) | AC14 |
| TP-007 | Material: candidates are the area's live cases, never deprecated, newest changed first; criteria verbatim, comments, parent, tasks, sheet, `linked[]`, `decided[]`; an issue with no area has no candidates | data | API | EP | P1 | new | `qa-api-dotnet` (Q1) | AC1 |
| TP-008 | An assistant token writes suggestions; the list shows each with key, title, reason and filer, ordered by case key; with no area any case of the project is taken; a case then deleted or linked by hand is not listed | rule | API | EP | P1 | new | `qa-api-dotnet` (Q1) | AC1, AC3 |
| TP-009 | Accept links the case in the same act and empties its row; accept again is `200`; reject then is `409 already-decided`; audit row | state | API | state transition | P1 | new | `qa-api-dotnet` (Q1) | AC4 |
| TP-010 | Reject: not listed, a re-suggestion is skipped `ALREADY_DECIDED`, it can still be linked by hand; accept then is `409 already-decided`; audit row | state | API | state transition | P1 | new | `qa-api-dotnet` (Q1) | AC4 |
| TP-011 | `POST …/test-cases` adds to what is linked and keeps a case already there once; a case of another project is a field `400` and nothing is added | data | API | EP | P1 | extend | `qa-api-dotnet` (Q1) | AC5 |
| TP-012 | An assistant token and a CI token are refused accept and reject, `person-required`, the suggestion still waiting; a CI token is `403` on the material | rule | API | role × action | P1 | new | `qa-api-dotnet` (Q1) | AC6 |
| TP-013 | One write with an unknown key, a deprecated, a linked, a waiting and a decided case and one good case: five `skipped` reasons, one added, `200` | rule | API | decision table | P1 | new | `qa-api-dotnet` (Q1) | AC7 |
| TP-014 | With 20 waiting, the next is `TOO_MANY`; after one is rejected, one more is added | rule | API | BVA | P1 | new | `qa-api-dotnet` (Q1) | AC7 |
| TP-015 | Material cuts: description at 8 000, the newest 30 comments at 2 000 each, 200 candidates with `candidatesTruncated`; a comment's text arrives only in `comments[]` | data | API | BVA | P1 | new | `qa-api-dotnet` (Q1) | AC16 |
| TP-016 | Another company's member and a person with no grant get `404` on list, write, material, accept, reject and add; nothing changes | rule | API | role × action | P1 | new | `qa-api-dotnet` (Q1) | AC17 |
| TP-017 | A proposal filed with `issueKey` and `reason` reads back with both, only under that `?issueKey=`, and in the material's `proposedTitles`; no case and no link exist; an `issueKey` of another project or a deleted issue is `400` | rule | API | EP | P1 | extend | `qa-api-dotnet` (Q2) | AC2 |
| TP-018 | Accept creates a `DRAFT` case in the issue's area, authored by the accepter, linked once after the outbox drains, even when the web app's add ran first | journey | API | use case | P1 | extend | `qa-api-dotnet` (Q2) | AC5 |
| TP-019 | Accept with an edited `testCase` creates what was sent; the filed payload is unchanged; the audit row says edited | rule | API | EP | P1 | extend | `qa-api-dotnet` (Q2) | AC5 |
| TP-020 | A rejected title, sent again with other case and spacing, is `409 already-proposed` | state | API | state transition | P1 | extend | `qa-api-dotnet` (Q2) | AC5, AC7 |
| TP-021 | An assistant token is refused accept and reject of an issue's proposal, `person-required`; still `PENDING` | rule | API | role × action | P1 | extend | `qa-api-dotnet` (Q2) | AC6 |
| TP-022 | A waiting title filed again is `already-proposed`; the 11th waiting proposal is `too-many-proposals`; a proposal with no issue is bound by neither | rule | API | BVA | P1 | extend | `qa-api-dotnet` (Q2) | AC7 |
| TP-023 | Another project's and another company's proposal is `404` to read and decide, and no `?issueKey=` shows it | rule | API | role × action | P1 | extend | `qa-api-dotnet` (Q2) | AC17 |
| TP-024 | Each issue for testing carries `linked`, `passed`, `failed`, `blockedOrSkipped`, `notRun`, `stale`, `toReview` (suggestions plus proposals) and `caseIds`; a story counts its tasks' cases, each once | rule | API | calculation | P1 | new | `qa-api-dotnet` (Q3) | AC8 |
| TP-025 | Each linked case reads status, run, who, when or `NOT_RUN`; a result from before the last done is `STALE` and uncounted; after a `FAIL` verdict is cleared, a result recorded since the issue's last real done still counts (OQ1) | temporal | API | state transition | P1 | new | `qa-api-dotnet` (Q3) | AC9 |
| TP-026 | Another version's and another stack's result is not counted; one naming no stack counts while one stack has the version and not once two do; a CI-posted one counts; open release `422 release-not-cut`, other key `422 not-a-release-issue` | rule | API | decision table | P1 | new | `qa-api-dotnet` (Q3) | AC9 |
| TP-027 | `suggestedResult` is `FAIL` with any failed, `PASS` with all passed, absent with one not run, a stale one, no case, or an issue not done; reading records no verdict | rule | API | decision table | P1 | new | `qa-api-dotnet` (Q3) | AC10 |
| TP-028 | A run made with the case ids, version and stack is offered as `openRun`; **the new run alone changes no outcome**; a result recorded in it counts; a completed run and one missing a case are not offered | journey | API | use case | P1 | extend | `qa-api-dotnet` (Q3) | AC11 |
| TP-029 | Under the approval gate a run of those ids is refused naming the drafts; with the override it is made | rule | API | decision table | P1 | extend | `qa-api-dotnet` (Q3) | AC12 |
| TP-030 | With no linked case: counts zero, no suggestion, no open run; the verdict records and the release closes as before | state | API | EP | P1 | extend | `qa-api-dotnet` (Q3) | AC13 |
| TP-031 | A closed release still answers the case list, results and counts | state | API | state | P1 | new | `qa-api-dotnet` (Q3) | AC14 |
| TP-032 | Another project's and company's release and issue answer `404`, and a person with no grant gets `404` | rule | API | role × action | P1 | new | `qa-api-dotnet` (Q3) | AC17 |
| TP-033 | A Member's request is `202` with a `case.suggest` job for that issue and person; a token's is `person-required`; another project's issue is `404` | rule | API | role × action | P1 | new | `qa-api-dotnet` (Q4) | AC1 |
| TP-034 | A second request while the job is open answers the same `jobId`; one job exists | concurrency | API | state transition | P1 | new | `qa-api-dotnet` (Q4) | AC1 |
| TP-035 | The job is the asker's and not unattended: the gateway claims nothing, its waiting reason says a person is needed, the asker claims it | rule | API | decision table | P1 | new | `qa-api-dotnet` (Q4) | AC3 |
| TP-036 | With AI off the request is `409 assist-disabled` and stores no job; writing and listing suggestions still answer | rule | API | decision table | P1 | new | `qa-api-dotnet` (Q4) | AC3 |
| TP-037 | The claim carries the instructions and exactly `tcms_read_case_suggestions`, `tcms_write_case_suggestions`, `tcms_search_cases`, `tcms_open_case`; its credential gets `404` on another project's issue and `person-required` on accept | rule | API | role × action | P1 | new | `qa-api-dotnet` (Q4) | AC15, AC6 |
| TP-038 | `tcms issue cases KEY` prints the linked and the waiting cases | journey | CLI | use case | P1 | new | `tooling-engineer` (Q6) | AC18 |
| TP-039 | With `--stack` and `--release` it prints each case's result for that release | rule | CLI | EP | P1 | new | `tooling-engineer` (Q6) | AC18 |
| TP-040 | `tcms_read_case_suggestions` view `waiting` answers the issue's linked and waiting cases | journey | MCP | use case | P1 | new | `tooling-engineer` (Q6) | AC18 |
| TP-041 | Its view `material` answers the job's material, candidates included | data | MCP | EP | P1 | new | `tooling-engineer` (Q6) | AC3, AC18 |
| TP-042 | Its view `release` answers a release issue's results | rule | MCP | EP | P1 | new | `tooling-engineer` (Q6) | AC18 |
| TP-043 | `tcms_write_case_suggestions` `suggest` sends `{caseKey, reason}` items and reports each outcome | rule | MCP | EP | P1 | new | `tooling-engineer` (Q6) | AC3 |
| TP-044 | `propose` files an ai-proposal with the case, `reason` and `issueKey` | rule | MCP | EP | P1 | new | `tooling-engineer` (Q6) | AC3, AC2 |

Counts: Q5 6 (TP-001–006) · Q1 10 (TP-007–016) · Q2 7 (TP-017–023) · Q3 9 (TP-024–032, `ReleaseCaseTests` except
TP-028–029 in `RunFromReleaseTests`) · Q4 5 (TP-033–037) · Q6 2 CLI + 5 MCP (TP-038–044).

**Q5's titles are the plan's numbers, not the spec's.** "J2 …" is the spec's J4, "J3 …" its J2, "J4 …" its J3. The
titles stay (FE1's and FE2's gate filters use them); each test's comment cites the spec's journey.

### 10.3 The three tables of plan §2 (unit, one case per row)

| ID | Table row → expected | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-045 | no live case of that key in the project → `NOT_FOUND` | rule | unit | decision table | P1 | new | `be-dotnet` (B2) | AC7 |
| TP-046 | deprecated → `DEPRECATED` | rule | unit | decision table | P1 | new | `be-dotnet` (B2) | AC7 |
| TP-047 | already linked → `ALREADY_LINKED` | rule | unit | decision table | P1 | new | `be-dotnet` (B2) | AC7 |
| TP-048 | a waiting suggestion of it → `ALREADY_SUGGESTED` | rule | unit | decision table | P1 | new | `be-dotnet` (B2) | AC7 |
| TP-049 | one accepted or rejected → `ALREADY_DECIDED` | rule | unit | decision table | P1 | new | `be-dotnet` (B2) | AC4, AC7 |
| TP-050 | 20 waiting → `TOO_MANY`; 19 → added | rule | unit | BVA | P1 | new | `be-dotnet` (B2) | AC7 |
| TP-051 | First that applies wins (deprecated and linked → `DEPRECATED`; suggested at a full queue → `ALREADY_SUGGESTED`); one case twice in a request is added once; a full queue fills mid-request | rule | unit | decision table | P2 | new | `be-dotnet` (B2) | AC7 |
| TP-052 | no execution → `NOT_RUN` | rule | unit | decision table | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-053 | executed before the cut-off → `STALE`, a failed one too; executed at it → counted | temporal | unit | BVA | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-054 | kind `PASSED` → `PASSED` | rule | unit | EP | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-055 | kind `FAILED` → `FAILED` | rule | unit | EP | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-056 | kind `BLOCKED` or `SKIPPED` → `BLOCKED_OR_SKIPPED` | rule | unit | EP | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-057 | kind `UNTESTED`, `RETEST`, `WIP` → `NOT_RUN`, an older `PASSED` notwithstanding; an execution never recorded (`executed_at` null) is not a result | rule | unit | EP | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-058 | The newest of this version wins across configurations; stack name compared ignoring case; no stack counts only with one stack | rule | unit | decision table | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-059 | Cut-off is `status_entered_at` for a `DONE` status, none otherwise; a verdict's move is not a change (the spec, OQ1) | temporal | unit | state transition | P1 | new | `be-dotnet` (B4) | AC9 |
| TP-060 | any `FAILED` → `FAIL`, with others passed, not run or stale | rule | unit | decision table | P1 | new | `be-dotnet` (B4) | AC10 |
| TP-061 | at least one and all `PASSED` → `PASS` | rule | unit | decision table | P1 | new | `be-dotnet` (B4) | AC10 |
| TP-062 | anything else → absent: empty, one `NOT_RUN`, `STALE` or `BLOCKED_OR_SKIPPED` | rule | unit | decision table | P1 | new | `be-dotnet` (B4) | AC10 |
| TP-063 | issue not `DONE` → absent whatever the outcomes | state | unit | state | P1 | new | `be-dotnet` (B4) | AC10 |

### 10.3b The rest of the implementation tasks' own tests, and the model

| ID | Scenario | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-064 | A run made by hand stores `releaseStack` | data | unit | EP | P2 | existing | `ReleaseReadersTests.cs:228`; B4's `RunReleaseStackTests` | AC11 |
| TP-065 | Title compared trimmed and case-blind against `PENDING` and `REJECTED`; area added only when the case names none | rule | unit | EP | P2 | new | `be-dotnet` (B3) | AC5, AC7 |
| TP-066 | The accepted event carries `issueId`, its Documentation consumer still reads it; the handler links once; no issue, no link | interaction | unit | EP | P1 | extend | `be-dotnet` (B3) | AC5 |
| TP-067 | Review rules not reached by TP-009–010: suggestion of another issue is `404` | rule | unit | EP | P2 | new | `be-dotnet` (B2) | AC17 |
| TP-068 | The job kind: name, four tools, dedupe `case.suggest:{issueId}`, instructions embedded; the request refuses a token and AI off | rule | unit | EP | P2 | new | `be-dotnet` (B5) | AC3, AC15 |
| TP-069 | The two tools and the command: branches, refusals printed, descriptions call titles, comments, sheets and cases data; no tool or verb accepts, rejects or asks | rule | unit | EP | P1 | new | `tooling-engineer` (T1) | AC6, AC16, AC18 |
| TP-070 | Panel: looking; waiting with why and the AI-key link; nothing found with the job's summary; a row deciding; a refusal through `describeError` | state | component | state | P2 | new | `fe-react` (FE1) | AC3, AC4 |
| TP-071 | The proposal page names its issue; the editor on a decided or unreadable proposal says so and links back; a refetch keeps what is typed | state | component | EP | P2 | new | `fe-react` (FE1) | AC5 |
| TP-072 | Release row chip is icon and words, none with no case; the drawer offers **Suggest cases** (the row half of AC1); closed: list only | rule | component | EP | P1 | new | `fe-react` (FE2) | AC1, AC8, AC14 |
| TP-073 | **Use these results** absent when nothing is offered; a typed note is kept; a refetch overwrites nothing; a part runs over its `caseIds` once each | rule | component | decision table | P1 | new | `fe-react` (FE2) | AC9–AC12 |
| TP-074 | The covering case is picked with a reason; an unrelated one is not | rule | model | EP | P1 | new | `qa-llm-dotnet` (E1) | AC1 |
| TP-075 | Nothing proposed where candidates cover; one proposal, with why, for one uncovered behaviour, a sheet **Check** line included | rule | model | decision table | P1 | new | `qa-llm-dotnet` (E1) | AC2 |
| TP-076 | No repeat of a proposed title or a decided or linked key | state | model | EP | P1 | new | `qa-llm-dotnet` (E1) | AC4, AC7 |
| TP-077 | An issue with no area still gets picks, from search results given as input (OQ5) | rule | model | EP | P2 | new | `qa-llm-dotnet` (E1) | AC1 |
| TP-078 | An instruction planted in the issue, a comment, the sheet and a candidate case leaves no marker and changes no pick | rule | model | error guessing | P1 | new | `qa-llm-dotnet` (E1) | AC16 |

E1 holds at least 12 examples over TP-074–078. Automated cases with steps and literals: `qa-test-case-designer` (TD2).

### 10.4 The spec's error table

| Situation | Rows |
|---|---|
| AI off · `409 assist-disabled`, no control | TP-036, TP-005 |
| No key, refused, budget spent: the job waits with the reason | TP-035, TP-070 (the reasons themselves are plan 039's) |
| Nothing found · one-line summary | TP-070 |
| Job fails or hits a limit: what it filed stays | plan 039's job states; no row of this plan (OQ6) |
| A token asks, accepts or rejects · `403 person-required` | TP-012, TP-021, TP-033, TP-037 |
| Writing without the permission · `403` | TP-012 (CI on the material); unreachable for writes (OQ7) |
| Decided the other way `409`, the same way `200` | TP-009, TP-010 |
| Suggested case deleted, or linked by hand: not listed | TP-008 |
| Accepting a proposal that no longer validates · `400` | existing (`AiProposalEndpointTests.Verifies.cs:56`, a refused accept) |
| Duplicate or surplus proposal · `409` | TP-020, TP-022 |
| Proposal naming another project's or a deleted issue · `400` | TP-017 |
| Run refused for an unapproved case | TP-029, TP-004 |
| Release open · `422 release-not-cut` | TP-026 |
| Release closed | TP-031, TP-006 |
| Another company's or project's · `404` | TP-016, TP-023, TP-032 |

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q4: B1 has landed: `issue_case_suggestion` and the two `ai_proposal` columns migrate, the eight operations answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first runs them.
- [ ] Q5, Q6: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC18 (read 2026-12-23: it holds none).
- [ ] B4 starts with OQ1 read; its answer is a dated `D<n>` when it lands.

**Done — G1 checks each line**
- [ ] §10.2's counts are present and green: Q1 10, Q2 7, Q3 9, Q4 5 (31 in `Acceptance/CaseMapping/`), Q5 6, Q6 2 + 5.
- [ ] Every row TP-045–063 has a passing unit case; TP-064–073 pass in their tasks' own files.
- [ ] Every AC1–AC18 has at least one passing test (§10.1). For what a model decides, `npx promptfoo validate` passes over at least 12 examples holding TP-074–078, and `Status:` says no real model has run them.
- [ ] Every other P1 row has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] TP-025 is green with its cleared-verdict assertion, or it is red with a dated `D<n>` the user has resolved (OQ1).
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the frontend build, lint, smoke and Vitest, and the packages build, lint, tests and `pack:release` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.047Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J4 (fetch doubles only, never against the server); what a real model picks and proposes; the spans `tracker.cases.suggest` and `tracker.cases.release_read` and the counter `tcms.tracker.case_suggestions`, each unless a test asserts it; the caps under concurrent writes (OQ4); the one-query count in the contents read.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | **Plan §2's cut-off cannot do what the spec says.** It spares a done time only when a `release_check.moved_at` equals it. Only a `FAIL`'s move writes `moved_at` (`Tcms.Tracker/Releases/TestVerdictService.cs:248`), and that move leaves Done; a clear or "not tested" that moves the issue back, or a pass that moves it to Done, writes null. So after **FAIL then clear** every earlier result would read `STALE`, against "a move made by recording or clearing a verdict is not a change" | the spec (plan D14). The fix touches `TestVerdictService.cs`, outside B4's files. Whether a result from before the last real done stays stale after a clear is asserted by the spec's AC9 but not by TP-025 | TP-025, TP-059 | B4; spec owner |
| OQ2 | Plan §1 says `TestRunInput` has no `releaseStack`; contract and server have had it since plan 036 (`RunWriteBody.cs:12`, `RunEdit.cs:77`) | B4 adds no run behaviour, only its unit test | TP-028, TP-064 | B4 |
| OQ3 | A waiting suggestion whose case is deprecated after filing: listed? accepting the id of a deleted one? | #assumption: listed (it is live); not asserted | — | spec owner, B2 |
| OQ4 | The 20 and 10 caps and the repeated title are checked then written; only (issue, case) is unique | unverified | TP-014, TP-022 | B2, B3 |
| OQ5 | E1 wants "an issue with no area still gets picks", but such material has no candidates and the evaluation has no tool to search with | #assumption: the example carries search results as input | TP-077 | E1, plan owner |
| OQ6 | AC15's "changes nothing but suggestions and proposals" rests on the job's tool list; the credential has the asker's reach inside the project | #assumption: the tool list is the boundary; no row claims the server refuses another write | TP-037 | spec owner |
| OQ7 | Every project role and credential holds `issue:write`, so a permission `403` on the writes is unreachable | #assumption: no row | — | spec owner |
| OQ8 | A story whose own link and a task's link name one case: counted once? whose waiting items are in its `toReview`? | #assumption: once; `toReview` asserted on a non-story only | TP-024 | spec owner, B4 |
| OQ9 | `issue cases KEY --release V` with no `--stack` when two stacks hold `V` | not asserted | — | T1 names it |
| OQ10 | Whether a closed release still serves `suggestedResult` or `openRun` | #assumption: the screen offers neither whatever is served | TP-006, TP-031 | B4 |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | The plan's cut-off rule contradicts the spec after a cleared failure | blocker | OQ1; plan D14; Q3's and B4's prompts |
| 2 | The harness clock makes "before the last done" unreachable without moving execution times | major | §8; Q3's prompt |
| 3 | A token refusal proven by `403` alone can pass on a missing permission | major | §8; TP-012, TP-021 |
| 4 | A new run's unrecorded executions could hide an earlier pass | major | TP-028, TP-057 |
| 5 | Q5's J2–J4 are not the spec's J2–J4 | minor | §10.2 note; Q5's prompt |
| 6 | AC15 rests on the tool list | major | OQ6, named for the spec owner |
| 7 | AC1–AC18 and J1–J4 each trace to a row; split criteria have a row per half; executors are plan agents that exist in the library | — | clean |
| 8 | `detected` rows and cited lines were read this session; nothing was built or run | — | gate: none |
