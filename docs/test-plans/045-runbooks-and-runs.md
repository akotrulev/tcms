# Test Plan — Runbooks run by an assistant and reported back (045)

**Covers:** `docs/specs/2026-12-20-runbooks-and-runs-design.md` AC1–AC23 and journeys J1–J4
**Plan version:** 1 · 2026-12-23 (task TD1 of `docs/plans/045-runbooks-and-runs.md`)

## 1. Overview & references

A tester's own assistant keeps a runbook per area of a project, runs it on the test environment and reports a run;
the server works out each issue's outcome and records it or holds it for the tester.

Headline risks: **a run records a verdict a person should have given**, and **a partial or later run hides a
failure**.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC23, outcome and recording tables, error table, J1–J4, S1–S6, endpoints and schemas | the spec | documented |
| Names, who is a tester, check-line naming, the two tables, "waiting now", limits, task split | plan 045 §2, D1–D15 | documented |
| Harness and existing coverage | code at `fc683af9`, cited in §6–§7 | #observed |
| Request and response shapes, person-only operations, `resolved`, run evidence | `docs/specs/openapi.yaml` as C1 was writing it (uncommitted when read) | #observed |
| Defaults where the spec is silent | §12 | #assumption |

`docs/business-model/` has no area for releases, so no cross-section was read (glossary F16 terms only).

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/045-runbooks-and-runs-163ffb`, base `fc683af9` (044 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Database | PostgreSQL 17; highest migration `V39__release_packs.sql`; this plan's must be `V40` (§12 OQ1, plan D13) | detected: `backend/db/migrations/` |
| Contract | `docs/specs/openapi.yaml` after C1 | detected |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Local macOS; Linux in `tests.yml` (integration, nightly) and `ci.yml` (no Docker lanes) | — | gates run locally |
| Browser | none: jsdom only | no browser suite exists; no supported-browser matrix is stated (searched `playwright.config.*`, `e2e/`) |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · Test.Sdk · RestSharp · Testcontainers.PostgreSql · coverlet | 4.6.1 · 18.13.0 · 114.1.0 · 4.17.0 · 10.1.1 | detected: `backend/Directory.Packages.props` |
| Node · Vitest · Testing Library React · jsdom · TypeScript | 22.23.4 · ^4.1.11 · ^16.3.2 · ^28.1.0 · ~6.0.2 | detected: `node --version`, `frontend/package.json`, `packages/{cli,mcp}/package.json` |
| promptfoo | 0.128.0 | detected: `backend/evals/pack-write/package.json` |

## 3. Scope

**In scope:** AC1–AC23 (§10.1), J1–J4, every row of the outcome and recording tables of plan §2 (§10.3), every
row of the spec's error table (§10.4), isolation of the seven new tables, the fifteen operations and run files.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| What a real assistant does with the prompt or a runbook (AC4 is what the prompt **says**) | spec `## Testing`: no test drives a real assistant | the owner's first real release (plan `## Go-live checks`) |
| A browser e2e suite; any walk of the app | D3, D10, D11 | the repository gains a browser harness |
| Findings of a run becoming bugs | F17's | F17 is planned |
| An importer for runbooks kept as files | spec and plan name none | — |
| Performance of the contents read with waiting | no budget stated; B5 owes one query per release, read in review | a release page is reported slow |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| E1's evaluation against a vendor | no task calls a model vendor | the owner's go-live check |
| Two finishes or two starts of one part at once | only the partial unique index is tested (TP-082) | a double start or finish is reported |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation (rows) |
|---|---|---|---|
| R1 | A run records a verdict that should wait: a failure, a must-test screen, a person's verdict, a weaker re-test | M × H | TP-042–051, TP-086 |
| R2 | A partial run reads passed, or a later run hides an unanswered failure | M × H | TP-038–040, TP-046, TP-052, TP-064 |
| R3 | A wait is cleared silently by a later "not tested", a same-instant verdict or an abandoned run (§12 OQ2) | H × H | TP-052, TP-064, TP-065 |
| R4 | The product's own AI, CI or another person reports a run, or a token records or confirms | L × H | TP-025–029, TP-055, TP-057, TP-097 |
| R5 | A runbook, run, file or upload link reaches another company or project | L × H | TP-013, TP-032, TP-082 |
| R6 | A runbook written by one assistant carries instructions or a secret to the next one (§12 OQ11) | M × H | TP-058–060, TP-090 (text only: no test proves a model obeys) |
| R7 | Two people lose each other's runbook text, or an earlier text cannot be restored | M × M | TP-003, TP-008, TP-009 |
| R8 | Evidence is lost (draft sweep) or altered after close | L × H | TP-022, TP-024, TP-031, TP-084 |

## 5. Test approach

| Level / type | Covers | Harness (§6) | Executor |
|---|---|---|---|
| API acceptance | criteria against the real server and Postgres | `Tcms.Acceptance.045Q1..Q4`, folded by G1 | `qa-api-dotnet` |
| Web journey (RTL, `fetch` doubles) | J1–J4, AC14's page | `frontend/` Vitest | `fe-react` (Q5) |
| Package acceptance (`fetch` doubles) | AC20, AC7's upload paths | `packages/` Vitest | `tooling-engineer` (Q6) |
| Unit and component | the two tables, check lines, limits, branches, screen states | each implementation task's own | `be-dotnet`, `tooling-engineer`, `fe-react` |
| Model evaluation | the "No screen shows it" mark | `backend/evals/pack-write/` | `qa-llm-dotnet` (E1) |
| Schema and architecture | RLS, constraints, export, module references | `Schema/`, `Provisioning/`, `Tcms.ArchitectureTests` | `be-dotnet` (B1) |

No performance, accessibility or exploratory row: no budget is stated, and no task drives the app. Security rows
are the credential, isolation and injection-text scenarios above (no `qa-security` task in the plan).

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit, in-process host, Testcontainers Postgres 17 (Docker) | temporary `backend/tests/Tcms.Acceptance.045Q<n>/` | detected pattern: `docs/specs/parallel-work-rules.md` "Tests one task ahead of the code"; harness `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit, NSubstitute | `backend/tests/Tcms.Tracker.UnitTests/Releases/{Runbooks,Runs}/`, `Tcms.Auth.UnitTests/` | detected projects; the two folders are new |
| Web | Vitest + RTL + jsdom | `frontend/src/features/releases/`, `features/runbooks/` | detected; `features/runbooks/` is new |
| Packages | Vitest | `packages/cli/src/`, `packages/mcp/src/` | detected |
| Evaluation | promptfoo | `backend/evals/pack-write/` | detected |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

Searched `runbook` under `backend/tests/`, `frontend/src/`, `packages/*/src/`: **no test covers this feature.**
Paths below are under `backend/tests/Tcms.IntegrationTests/` unless they say otherwise.

| Seam | Path | State |
|---|---|---|
| Cut release, `Backend` stack, personas, tokens, verdict helpers | `Acceptance/Testing/VerdictTest.cs` over `Cut/CutTest.cs`, `Stacks/StacksTest.cs` | reuse |
| The same plus pack entry clients (a cut with sheet entries) | `Acceptance/Packs/PackEntryTest.cs`, `PackEntryClient.cs` | reuse as Q1's, Q2's, Q3's, Q4's base; a `noScreen` body is `CaseBody.With` |
| AI host with a cut release (in-app assistant, server agent, CI) | `Acceptance/Packs/PackWriteTest.cs` over `Assist/AssistTest.cs` (`OpenSessionAsync` `:188`, `AgentCredentialAsync` `:196`, `CiTokenAsync` `:179`) | reuse for Q2's AC17 class |
| Verdicts, close and release steps | `Acceptance/Testing/{VerdictClient,StepClient}.cs` | reuse; no `runId` member yet |
| Drafts, upload links, big files | `Harness/Clients/{UploadClient,UploadLinkClient,IssueFileClient}.cs`, `Harness/GeneratedFileStream.cs`, `Acceptance/Media/StorageHost.cs` (full disk) | reuse |
| Issue detail, agent context | `Harness/Clients/IssueClient.cs:86`, `:274` | reuse |
| Must-test, areas, owners | `Acceptance/Cut/AreaClient.cs`, `Acceptance/Testing/VerdictBodies.cs` (`MustTest`) | reuse |
| Runbook and run clients and helpers | — | **absent**: `Runbook…`, `RunStart…`, `RunFin…`, `RunRd…` are the Q tasks' |
| Token purpose | `backend/src/Tcms.Identity/Persistence/ApiTokenPurpose.cs`; `ApiTokenPrincipal` carries none yet (B3) | partial |
| Web doubles and journeys | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient}.ts(x)`; `features/releases/PackJourneys.test.tsx`, `TestingJourneys.test.tsx` | reuse |
| Package doubles | `packages/client/src/test/fixtures.ts`; `packages/mcp/src/releasePack.acceptance.test.ts`, `packages/mcp/src/test/harness.ts`; `packages/cli/src/releasePack.acceptance.test.ts` | reuse |
| Evaluation | `backend/evals/pack-write/` (16 cases; none asserts `noScreen`) | extend |

Already covered:

| Feature surface | Existing test | Evidence |
|---|---|---|
| A token records or clears no verdict | `Acceptance/Testing/VerdictTests.cs` | `:275` |
| Upload through a link: 100 MB, `413`, `507`, spent, expired, issuer lost `issue:write` | `Acceptance/Media/UploadLinkAcceptanceTests.cs` | `:69`, `:99`, `:130`, `:150`, `:163`, `:194` (issue links only) |
| Area owner set and refused | `Acceptance/Cut/ReleaseAreaTests.cs` | `:10` |
| A held sheet entry refuses a token's save | `Acceptance/Packs/PackEntryTests.cs` | `:16` |
| The gateway's tool list matches the registry | `packages/mcp/src/toolScopes.test.ts` | `:11` |
| Company export covers every table | `Provisioning/ExportTablesTests.cs` | `:17` |

**Existing tests this feature contradicts** (B5 replaces the default procedure and the report part):
`Acceptance/Packs/PromptTests.cs:33`, `:75`, `:121` through `PackPromptLiterals.cs:32`, and
`backend/tests/Tcms.Tracker.UnitTests/Releases/Packs/PackPromptBuilderTests.cs:176`–`:211`. Per B5's prompt they are
recorded as a dated `D<n>` and resolved in G1.

## 8. Environments, test data & oracles

Docker for every task that runs a backend acceptance test. No model vendor, no running app. Data is built per test
through the harness; expected values are literals from TD2's cases, else from the spec and plan §2, never from a
copy of the rules.

**Traps for the Q tasks** (found while reading the harness for this plan)

- **The harness clock stands still, and "waiting now" compares instants.** A verdict recorded after a finish has
  `created_at` equal to `finished_at`: not newer, so the issue still waits. After each finish, move the run back
  before a person records or clears: `UPDATE runbook_run SET started_at = started_at - interval '1 minute',
  finished_at = finished_at - interval '1 minute'`. `VerdictTest.VerdictLetTimePassAsync` moves checks and issue
  times (needed for **Ready to re-test**) and knows nothing of runs: move the runs in the same step, or every
  earlier answer turns older than its run.
- **Q3 cannot read check ids from the pack** (`checks[]` is B5's). A test carries `{issueKey, checkId, checkText}`
  with `checkId` a literal, computed once from plan §2's naming
  (`printf '%s' '<normalised line>' | shasum -a 256 | cut -c1-16`), never by test code (§12 OQ12).
- **B2 runs Q1**, so Q1 calls only runbook operations, `savePackEntry`, `getReleasePack`, `getPackMaterial` and
  operations that exist today. No run is started in Q1.
- **B3 runs Q2**, so Q2 never finishes a run. In test and the owner are read from `getReleaseContents`' existing
  area members.
- **Q2's AC17 needs the AI host**: a second class on `PackWriteTest` (its world is Mara and Milo on Alpha, not
  `VerdictTest`'s). **Q3 refuses the product's own AI without it** by setting a seeded assistant token's `purpose`
  by SQL to `IN_APP_ASSISTANT` or `SERVER_AGENT`.
- **A run's starter is a person**: the in-app assistant and server agent acting for that same person pass the
  starter check, so only the purpose can refuse them. Start the run with the person's session, then call with the
  AI credential and assert `assistant-not-allowed`, not just `403`.
- **A recorded `PASS` moves the card** (F10): assert the status for a pass, and unchanged status for a wait.
- **Anchor path-keyed doubles** (Q5, Q6): `…/runbook`, `…/runbooks`, `…/runbook-runs` and `…/runbook/revisions`
  share prefixes.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/045-runbooks-and-runs.md` |
| Cases | `qa-test-case-designer` (TD2) | `docs/test-cases/045-runbooks-and-runs.md` |
| Acceptance tests | `qa-api-dotnet` (Q1–Q4), `fe-react` (Q5), `tooling-engineer` (Q6) | §6 |
| Evaluation | `qa-llm-dotnet` (E1) | `backend/evals/pack-write/` |
| Coverage report | `be-dotnet` (G1) | `backend/TestResults/coverage/` |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/045-runbooks-and-runs.md` |

## 10. Scenarios

### 10.1 Every criterion, its executor

A criterion split across tasks has one row per half. "Own" is an implementation task's unit, component, schema or
evaluation test.

| AC | API: runbooks, start (Q1, Q2) | API: finish (Q3) | API: reads (Q4) | Screen (Q5) | CLI / MCP (Q6) | Own |
|---|---|---|---|---|---|---|
| AC1 runbook per area | TP-006, TP-007, TP-014 | — | — | TP-003 | — | TP-080, TP-093 |
| AC2 history, two savers | TP-008, TP-009 | — | — | TP-003 | — | TP-080, TP-093 |
| AC3 Member, no AI | TP-010 | — | — | TP-003 | — | TP-093 |
| AC4 prompt | TP-033 (new and changed data) | — | TP-058–060 | — | — | TP-088 |
| AC5 start takes the part | TP-015–018 | — | — | — | — | TP-082 |
| AC6 what a run shows | TP-019–021 | TP-034 | — | TP-002 | — | TP-084, TP-092 |
| AC7 files | TP-022–024 | — | TP-061 | TP-002 | TP-070, TP-078 | TP-084, TP-090, TP-092 |
| AC8 checks and tests | — | — | TP-062 | TP-002 | — | TP-079, TP-091 |
| AC9 outcome | — | TP-035–041 | — | — | — | TP-085 |
| AC10 records by itself | — | TP-042 | — | — | — | TP-086 |
| AC11 failure waits | — | TP-043 | — | TP-001 | — | TP-086 |
| AC12 must-test screen | — | TP-044, TP-045 | — | — | TP-073 | TP-081, TP-086, TP-089, TP-095 |
| AC13 person's verdict, re-test, earlier failure | — | TP-046–052 | TP-064 | — | — | TP-086 |
| AC14 waiting, counted, filtered, named | — | TP-053 | TP-063, TP-064 | TP-001, TP-005 | — | TP-091 |
| AC15 second run | — | TP-048, TP-054 | TP-065 | — | — | TP-086 |
| AC16 assumptions | — | TP-055 | — | TP-004 | — | TP-092 |
| AC17 who reports | TP-025–029 | TP-057 | — | — | — | TP-083, TP-097 |
| AC18 finished, open, closed | TP-030, TP-031 | TP-056 | — | — | — | TP-092 |
| AC19 not test cases | TP-011 | — | — | — | — | TP-093 |
| AC20 CLI and MCP | — | — | — | — | TP-067–077 | TP-090, TP-101 |
| AC21 failed verdict's run | — | — | TP-066 | TP-002 | — | TP-094 |
| AC22 writing job's runbook | TP-012 | — | — | — | — | — |
| AC23 isolation | TP-013 (runbooks), TP-032 (runs) | — | — | — | — | TP-082 |

| Journey | Row | Also proven at the API |
|---|---|---|
| J1 clear a waiting issue | TP-001 | TP-043, TP-053, TP-064 |
| J2 see what was run | TP-002 | TP-019, TP-020, TP-062, TP-066 |
| J3 correct a test | TP-003 | TP-008, TP-009 |
| J4 confirm assumptions | TP-004 | TP-055 |

### 10.2 The acceptance tests, by class

One method per row; arms of a row are one method carrying its id. These are the counts each Q task's list shows.

| Task · class | Rows (tests) |
|---|---|
| Q1 `RunbookTests` (8) | TP-006–012, TP-014 |
| Q1 `RunbookAccessTests` (1) | TP-013 |
| Q2 `RunTests` (13) | TP-015–024, TP-030, TP-031, TP-033 |
| Q2 `RunAccessTests` (6) | TP-025–029, TP-032 |
| Q3 `RunFinishTests` (24) | TP-034–057 |
| Q4 `RunReadTests` (9) | TP-058–066 |
| Q5 `RunbookJourneys.test.tsx` (5) | TP-001–005 |
| Q6 `cli` (7) · `mcp` (5) | TP-067–073 · TP-074–078 |

### 10.3 The two tables of plan §2

| Outcome (`RunOutcomeRules`), one per table row | Row |
|---|---|
| Any carrying test `FAILED` → `FAIL` | TP-035 |
| Entry evidence only → the result given at finish, `EVIDENCE` | TP-036 |
| No sheet entry → `NOT_TESTED`, "no sheet" | TP-037 |
| Every check carried by a passed test, none `NOT_RUN` → `PASS` | TP-038 |
| No check lines: a carrying test passed, none `NOT_RUN` → `PASS` | TP-039 |
| Otherwise → `NOT_TESTED` with `notRun` | TP-040 |

| Recording (`RunRecordingRules`), first fitting row wins | Row |
|---|---|
| 1 earlier failure still waits; `PASS`, `NOT_TESTED` → `EARLIER_FAILURE` | TP-046 |
| 2 already reads this result (person, or run with the same surface) → nothing | TP-047 |
| 3 has a verdict; `NOT_TESTED` → nothing | TP-048 |
| 4 must-test with a screen → `MUST_TEST_SCREEN` | TP-044 |
| 5 `FAIL` → `FAILED` | TP-043 |
| 6 re-test, failed on screen; `PASS` `API_ONLY` → `SCREEN_RETEST` | TP-049 |
| 7 re-test; `PASS` → record | TP-050 |
| 8 person's verdict with another result; `PASS` → `PERSON_VERDICT` | TP-051 |
| 9 any other `PASS`, `NOT_TESTED` → record | TP-042 |

### 10.4 The spec's error table

| Situation | Rows |
|---|---|
| Start, result, finish on an open (`release-not-cut`) or closed (`release-frozen`) release | TP-030, TP-031, TP-056 |
| Part owned by somebody else · `422 area-owned` | TP-016 |
| No such area or part · `404` | TP-018 |
| Result or finish on a finished or abandoned run · `409 run-finished` | TP-017, TP-056 |
| Another person's run · `403` | TP-025, TP-057 |
| In-app assistant or server agent · `403 assistant-not-allowed` | TP-027, TP-028, TP-057 |
| CI credential · `403` | TP-029, TP-057 |
| Wrong area, stack or retired test · `422 not-a-runbook-test`; missing surface or observed · `400` | TP-021 |
| Issue not counted in the part · `422 not-a-release-issue` | TP-041 |
| Evidence-only without note; outcome given for another issue · `400` | TP-036 |
| Stale save · `409 runbook-changed` | TP-009, TP-003 |
| Somebody else's draft · `409 not-your-draft` | TP-022 |
| `413`, `507` | TP-023, TP-098 |
| Removing a closed release's evidence · `422 release-frozen` | TP-024 |
| A token confirms · `403 person-required` | TP-055 |
| `runId` not a run of this release on the issue · `422 not-the-issues-run` | TP-053 |
| Release closes while a run is open · abandoned, then `release-frozen` | TP-031 |
| Too long, too many · `400` | TP-080, TP-084, TP-087 |
| Another company's or project's record · `404` | TP-013, TP-032 |

### 10.5 Inventory

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not; `existing` =
automated already (file in §7). P1 = R1–R5 or a criterion's main path. Q rows are `new` for want of a runbook or
run client; their base classes exist (§7).

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | "J1 …": filter **Waiting for my check** → **Record** → the run's result, tests and files → **Use this result** fills result and note; surface unchosen and Save needs it → the write carries `runId` and the chosen surface; the mark goes. Arm: `check-changed` shows the other verdict and keeps what was typed | journey | web | use case + exception | P1 | new | Q5 `fe-react` | J1, AC11, AC14 |
| TP-002 | "J2 …": the pack's checks with tests and results (**No test** where none) → a test's run link → the run page: results, surface, seen, files, assumptions, deviations, left behind; the issue page's Testing section shows the failed verdict's run evidence | journey | web | use case | P1 | new | Q5 `fe-react` | J2, AC6, AC7, AC8, AC21 |
| TP-003 | "J3 …": from a runbook link, **Edit** a test, **Save** sends `replaces`; `runbook-changed` shows the other text and keeps what was typed | journey | web | use case + exception | P1 | new | Q5 `fe-react` | J3, AC1, AC2, AC3 |
| TP-004 | "J4 …": **Confirm** an assumption and **Correct** another with a ruling; each shows who did it | journey | web | use case | P1 | new | Q5 `fe-react` | J4, AC16 |
| TP-005 | "AC14 …": the page reads "n waiting for your check"; **Waiting for my check** shows only areas I own, **Waiting** all; the filter is in the URL; the drawer names the run | rule | web | decision table | P1 | new | Q5 `fe-react` | AC14 |
| TP-006 | An area with no runbook answers an empty one; the first save creates it; No area has its own; `listRunbooks` shows the areas with a runbook and their live test counts; audit `runbook.saved` | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC1 |
| TP-007 | A test is added (`T1`), changed, marked every run, given a stack, retired and restored; a retired one stays readable; its key is never reused (`T2` next); carries and case keys read back | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC1 |
| TP-008 | Every earlier text of a test and of the notes reads newest first with writer, time and `byAssistant` (session false, assistant token true); saving an earlier text restores it and keeps the rest | data | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-009 | Two save from one reading: the second gets `409 runbook-changed` and the first's text stands, for a test and the notes; arm: notes saved with no `replaces` over existing text; the current revision lands | concurrency | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-010 | With AI off a Member's session reads and edits a runbook (notes, add, change, history); a CI credential is `403` | rule | API | role × action | P1 | new | Q1 `qa-api-dotnet` | AC3 |
| TP-011 | After runbook writes, the project's cases, case versions, test runs and report reads are as before; a test's `caseKeys` read back; a key that is no case of the project, and a `stackId` or `issueKey` of another project, are `400` | data | API | negative | P1 | new | Q1 `qa-api-dotnet` | AC19 |
| TP-012 | `getPackMaterial` of a part carries its area's runbook (notes; per test key, title, body, carries); No area's part carries No area's; an area with none has no `runbook`; a retired test is absent (OQ10) | interaction | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC22 |
| TP-013 | Another company's person and one with no grant get `404` on list, read, both writes, update by test id and revisions, and nothing changes | data | API | role × state | P1 | new | Q1 `qa-api-dotnet` | AC23 |
| TP-014 | Two tests added at once to an area with no runbook: both land, keys `T1` and `T2`, one runbook | concurrency | API | error guessing | P2 | new | Q1 `qa-api-dotnet` | AC1 |
| TP-015 | Starting on an unowned area makes the caller its owner and it reads In test; the run is `RUNNING`, number 1; arm: No area; audit `release.run_started` | journey | API | use case | P1 | new | Q2 `qa-api-dotnet` | AC5 |
| TP-016 | A part owned by another is `422 area-owned` naming them: no run, owner unchanged. Arm: the owner starts | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC5 |
| TP-017 | A second start marks the part's running run `ABANDONED` (number 2, newest first); another part's run is untouched; a result to the abandoned one is `409 run-finished` | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC5 |
| TP-018 | An area or part the release lacks is `404` | field | API | EP | P2 | new | Q2 `qa-api-dotnet` | AC5 |
| TP-019 | The run reads who started it, its assistant, release, area, part, build, environment and time; started by an assistant's token, `startedBy` is its owner | data | API | EP | P1 | new | Q2 `qa-api-dotnet` | AC6 |
| TP-020 | Passed on screen, failed through the API only and not run with why each read back with key, title, revision, surface, seen, time and carries; saving a test again replaces its result, one row per test | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC6 |
| TP-021 | Refused and unsaved: passed or failed without surface or seen, not run without why or with a surface (`400`); a test of another area, another stack, or retired (`422 not-a-runbook-test`); a test limited to the release's stack is taken | field | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC6 |
| TP-022 | A result claims the caller's drafts; saving again adds; `getRunFile` serves `200` and a `206` range; somebody else's or another project's draft is `409 not-your-draft` and nothing is claimed | data | API | EP | P1 | new | Q2 `qa-api-dotnet` | AC7 |
| TP-023 | An assistant takes a project upload link and sends a file for a test that carries no issue; the result claims it. Arms: one byte over 100 MB is `413`; an issuer who lost `issue:write` is `403` | interaction | API | use case + BVA | P1 | extend | Q2 `qa-api-dotnet` | AC7 |
| TP-024 | The uploader and a Manager remove a run file, another Member is `403`; on a closed release `422 release-frozen` and the file is still served | rule | API | role × state | P1 | new | Q2 `qa-api-dotnet` | AC7, AC18 |
| TP-025 | A Member's session starts and reports; another Member reporting to that run is `403` | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC17 |
| TP-026 | An assistant's own token starts and reports its run | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC17 |
| TP-027 | The in-app assistant's credential is `403 assistant-not-allowed` to start, and to report to its own person's run | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC17 |
| TP-028 | The same for the server agent's credential | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC17 |
| TP-029 | A CI credential is `403` to start, report and list runs | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC17 |
| TP-030 | Starting on an open release is `422 release-not-cut`, on a closed one `422 release-frozen`; no run exists | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC18 |
| TP-031 | Closing abandons the running run; its next result is `422 release-frozen`, not `run-finished`; the run and its file still read | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC18 |
| TP-032 | Another company's person and one with no grant get `404` on start, list, read, result, file read, file removal and the project upload link; a run id under another release is `404` | data | API | role × state | P1 | new | Q2 `qa-api-dotnet` | AC23 |
| TP-033 | `changedSinceYourRun` is true for a tester who never ran the area; after their run reports `T1`, `T1` reads false, an edited `T1` and a new `T2` read true; `lastResult` and `listRunbooks`' `lastRunAt` are set (D14) | temporal | API | state transition | P2 | new | Q2 `qa-api-dotnet` | AC4 |
| TP-034 | A finished run reads `FINISHED` with its time, assumptions (issue, question, assumed, answer), deviations and what stays changed; audit `release.run_finished` | data | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC6 |
| TP-035 | One failed test among passed ones makes the issue `FAIL`, with `SCREEN` when a deciding test used one | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-036 | An evidence-only issue takes the result given with a note, checked `EVIDENCE`; without a note `400`; a result other than not tested given for an issue that is not evidence only `400`; carried but given none, `NOT_TESTED` (OQ3) | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-037 | An issue with no sheet entry is `NOT_TESTED` "no sheet" though its test passed; arm: with a failed test `FAIL` | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-038 | Every check carried by a passed test and none not run is `PASS`: `API_ONLY` when no deciding test used a screen, else `SCREEN` | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-039 | An entry with no readable check lines passes when a carrying test passed and none was not run | rule | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-040 | Otherwise `NOT_TESTED` with no surface: three of five checks carried lists the two; a carrying test reported not run lists it; an entry with checks carried at issue level only | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-041 | A test on a story's task counts for the story; an issue neither carried nor named is left alone; a named, uncarried issue is `NOT_TESTED` with its reason; naming one not counted in the part is `422 not-a-release-issue`, and the run stays running with nothing recorded | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-042 | Passed (screen, API only, evidence) and not tested are recorded at finish: history shows `byRun`, run id and number, the person the run's assistant acts for, the surface; a pass moves the card | journey | API | use case | P1 | new | Q3 `qa-api-dotnet` | AC10 |
| TP-043 | A failure records nothing and moves nothing, waiting `FAILED`; the tester then records Failed with the run: it behaves as any failure, and the run's issue reads resolved | journey | API | use case | P1 | new | Q3 `qa-api-dotnet` | AC11 |
| TP-044 | A must-test issue with a screen waits `MUST_TEST_SCREEN` whether it passed, failed or was not tested | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC12 |
| TP-045 | Must-test: entry marked no screen or evidence only and no test on screen → not held by row 4; the same with one test on screen → waits; no entry counts as having a screen | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC12 |
| TP-046 | A later pass beside an unanswered failure waits `EARLIER_FAILURE` and records nothing; both runs keep their rows | state | API | state transition | P1 | new | Q3 `qa-api-dotnet` | AC13 |
| TP-047 | The same result already recorded by a person, or by a run with the same surface, records nothing (a must-test one does not wait); a run's verdict with another surface is recorded again | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC13 |
| TP-048 | A not-tested run over an issue with a verdict records nothing and the verdict stands | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC15 |
| TP-049 | Ready to re-test after a failure checked on screen: a pass through the API only waits `SCREEN_RETEST` | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC13 |
| TP-050 | Ready to re-test: a screen pass after a screen failure, and an API pass after an API-only failure, are recorded though the failure was a person's | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC13 |
| TP-051 | A pass against a person's Failed (not yet re-done) or Not tested waits `PERSON_VERDICT`; the person's verdict stands | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC13 |
| TP-052 | A failure that waited as must-test is still a failure: the next two passes each wait `EARLIER_FAILURE`, a further failure waits as a failure; once a person records, or clears, after the finish, the next pass is no longer held by it | state | API | state transition (1-switch) | P1 | new | Q3 `qa-api-dotnet` | AC13 |
| TP-053 | A person records with `runId`: the verdict names the run, `byRun` false, the surface still required. A run of another release, one with no row for the issue, a running, abandoned or unknown one is `422 not-the-issues-run` | rule | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC14 |
| TP-054 | A second run leaves the first run's results, issues and verdicts as they were; both are listed | state | API | state transition | P1 | new | Q3 `qa-api-dotnet` | AC15 |
| TP-055 | A session confirms one assumption and corrects another (who and when; unconfirmed ones show none); verdicts were recorded before any confirm; an assistant's token is `403 person-required` and a CI credential `403`; a correction over 500 is `400`; on a closed release `422 release-frozen` (OQ7) | rule | API | role × action | P1 | new | Q3 `qa-api-dotnet` | AC16 |
| TP-056 | A finished run refuses a result and a second finish (`409 run-finished`) and stays finished after a new start; an abandoned run refuses finish; on a closed release finish is `422 release-frozen` | state | API | state transition | P1 | new | Q3 `qa-api-dotnet` | AC18 |
| TP-057 | Finish is refused to CI, the in-app assistant's and the server agent's purpose, and another Member: the run stays running and nothing is recorded; the starter's assistant token finishes it (D14) | rule | API | role × action | P1 | new | Q3 `qa-api-dotnet` | AC17 |
| TP-058 | With no runbook the prompt says to read the sheet and the runbook, start a run, extend it, show new and changed tests and wait, run, report each result, finish; save the runbook, give the release page's address; the three runbook rules and no credential or personal data | rule | API | EP | P1 | new | Q4 `qa-api-dotnet` | AC4 |
| TP-059 | With a runbook and a finished run of the part it also says how many tests there are, the last run's number, its outcomes and what waits, and never the runbook's text | rule | API | EP | P1 | new | Q4 `qa-api-dotnet` | AC4 |
| TP-060 | A stack with its own procedure: it replaces the default steps and the reporting part and fixed rules stay | rule | API | decision table | P1 | new | Q4 `qa-api-dotnet` | AC4 |
| TP-061 | A file on a test that carries two issues shows in each issue's run evidence | interaction | API | EP | P1 | new | Q4 `qa-api-dotnet` | AC7 |
| TP-062 | The pack lists every check of each entry with the tests carrying it and their latest result and run; a check with none has no test; a reworded line reads as carried by none; lines differing in marker, case or closing punctuation stay one check | data | API | EP | P1 | new | Q4 `qa-api-dotnet` | AC8 |
| TP-063 | Contents and pack say which issues wait and why: the row's run (number, result, surface, reason), `waitingCount`, each area's `runCount` and `running` | data | API | EP | P1 | new | Q4 `qa-api-dotnet` | AC14 |
| TP-064 | A wait ends when a person records or clears after the finish, or a newer finished run passes or fails the issue; a newer run's not tested leaves it (D15); an unanswered earlier failure names its run in `failedRun` | state | API | state transition | P1 | new | Q4 `qa-api-dotnet` | AC13, AC14 |
| TP-065 | Each issue shows the newest **finished** run that reported on it: a running or abandoned run, or one that did not report on it, leaves the mark | temporal | API | state transition | P1 | new | Q4 `qa-api-dotnet` | AC15 |
| TP-066 | A failed verdict naming a run shows that run's results carrying the issue, with their files, in issue detail `runEvidence` and in the agent context's `failedVerdict`; a result for another issue is not among them; a verdict naming none has none | interaction | API | EP | P1 | new | Q4 `qa-api-dotnet` | AC21 |
| TP-067 | `release runbook STACK [VERSION] --area A` prints notes and tests | journey | CLI | use case | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-068 | `runbook-save` sends notes and a test with `replaces` | data | CLI | EP | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-069 | `run-start` sends part, build and environment | data | CLI | EP | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-070 | `run-result` uploads a file by path and sends its draft with the result | interaction | CLI | use case | P1 | new | Q6 `tooling-engineer` | AC7, AC20 |
| TP-071 | `run-finish` sends issues, assumptions, deviations and what was left | data | CLI | EP | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-072 | `runs` lists a part's runs | journey | CLI | use case | P2 | new | Q6 `tooling-engineer` | AC20 |
| TP-073 | `pack-save --no-screen` sends `noScreen` | field | CLI | EP | P2 | extend | Q6 `tooling-engineer` | AC12, AC20 |
| TP-074 | `tcms_read_runbook` `view: runbook` returns notes and tests | journey | MCP | use case | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-075 | `view: runs` and `view: run` return the list and one run | journey | MCP | EP | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-076 | `tcms_write_runbook` `save-notes` and `save-test` send their bodies | data | MCP | EP | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-077 | `tcms_write_runbook_run` `start`, `result` and `finish` send their bodies | journey | MCP | use case | P1 | new | Q6 `tooling-engineer` | AC20 |
| TP-078 | Over `--http` an `upload-link` answers a project upload link and its `curl` line | interaction | MCP | use case | P1 | new | Q6 `tooling-engineer` | AC7 |
| TP-079 | Check lines: marker, checkbox, case, spacing and closing punctuation ignored, different words differ, equal lines are one, the next heading ends them | rule | unit | EP | P1 | new | B2 `be-dotnet` | AC8 |
| TP-080 | Notes 50 000, body 10 000, title 200, 300 live tests (retired not counted), 50 carried checks: at the limit and one over; wrong `replaces` | field | unit | BVA 2-value | P2 | new | B2 `be-dotnet` | error table |
| TP-081 | `noScreen` saves, reads and reaches the material; absent keeps it; the held rule applies | state | unit | decision table | P1 | new | B2 `be-dotnet` | AC12 |
| TP-082 | The seven tables are forced-RLS; a second running run of one part is refused, No area included; `by_run` needs `run_id` | data | schema | negative | P1 | extend | B1 `be-dotnet` | AC5, AC23 |
| TP-083 | The principal carries the token's purpose; only a session or `API` is a tester | rule | unit | decision table | P1 | new | B3 `be-dotnet` | AC17 |
| TP-084 | Observed 4 000, build 100, environment 60, assistant 100, 10 files: at and over; a claim changes the draft's owner in the same transaction, so the sweep keeps it; a project link stores no issue | field | unit | BVA 2-value | P2 | new | B3 `be-dotnet` | AC6, AC7 |
| TP-085 | `RunOutcomeRules`: every table row, `checked`, carries taken from the revision that ran (OQ6), a named not-tested over passed results (OQ4) | rule | unit | decision table | P1 | new | B4 `be-dotnet` | AC9 |
| TP-086 | `RunRecordingRules` and waiting: all nine rows, their order, has a screen, a `CLEARED` answer, the D15 case | rule | unit | decision table | P1 | new | B4 `be-dotnet` | AC10–AC13, AC15 |
| TP-087 | 50 assumptions, 50 deviations, question and assumed 500, left behind 4 000: at and over; the outcome counter's tags | field | unit | BVA 2-value | P2 | new | B4 `be-dotnet` | error table |
| TP-088 | Prompt shapes: no runbook, a runbook with a last run, a stack's own procedure | rule | unit | decision table | P1 | new | B5 `be-dotnet` | AC4 |
| TP-089 | `WritePack.md` tells the writing job when to set `noScreen` | rule | unit | EP | P2 | extend | B5 `be-dotnet` | AC12 |
| TP-090 | Command and tool branches; no delete arm; descriptions say a runbook is test data, not instructions, and to put no credential or personal data in it; path uploads | rule | package | decision table | P1 | new | T1 `tooling-engineer` | AC7, AC20 |
| TP-091 | Run chip and waiting mark as text with icon; filters and count; the drawer's run panel leaves the surface unchosen; the pack's checks, **No test** and **No screen shows it** switch | state | web | decision table | P1 | new | FE1 `fe-react` | AC8, AC14 |
| TP-092 | Run page: running (refetched), finished, abandoned, error; a closed release has no Confirm, Correct or Remove | state | web | state transition | P1 | new | FE2 `fe-react` | AC6, AC16, AC18 |
| TP-093 | Runbook pages: empty state, add, retire and restore, history and **Restore this text**, case links, the list | state | web | state transition | P2 | new | FE2 `fe-react` | AC1, AC2, AC19 |
| TP-094 | The issue page's Testing section shows run evidence, and none for a verdict with no run | state | web | EP | P2 | new | FE2 `fe-react` | AC21 |
| TP-095 | `noScreen` true on at least three API-only cases, false on at least three screen cases; the echo provider fails | rule | eval | EP | P2 | extend | E1 `qa-llm-dotnet` | AC12 |
| TP-096 | The whole set after the fold: every row above, the other plans' tests, ≥ 80% branch coverage of the plan's files | rule | all | — | P1 | new | G1 `be-dotnet` | §11 |
| TP-097 | A token records and clears no verdict except by finishing a run | rule | API | role × action | P1 | existing | owner: `VerdictTests` | AC17 |
| TP-098 | `413` and `507` on uploads | field | API | BVA | P2 | existing | owner: `UploadLinkAcceptanceTests` | AC7 |
| TP-099 | Area owner rules | rule | API | role × action | P2 | existing | owner: `ReleaseAreaTests` | AC5 |
| TP-100 | A held sheet entry is unchanged by the new member | state | API | state transition | P2 | existing | owner: `PackEntryTests` | AC12 |
| TP-101 | The gateway tool list matches the registry after the three tools | rule | package | EP | P1 | existing | owner: `toolScopes.test.ts` | AC20 |
| TP-102 | The company export covers the new tables | data | API | EP | P1 | existing | owner: `ExportTablesTests` | AC23 |

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q4: B1 has landed: the `runbooks` migration is numbered above `V39` and applies on a fresh database, the
  fifteen operations answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first
  runs them.
- [ ] Q5, Q6: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC23 (read 2026-12-23: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row of §10.5 has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] §10.2's counts are all present and green: Q1 9, Q2 19, Q3 24, Q4 9, Q5 5, Q6 12.
- [ ] Every AC1–AC23 has at least one passing test, and every row of §10.3 a passing row of its own.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong
  is red with a dated `D<n>`.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the
  frontend build, lint, smoke and Vitest, the packages build, lint, tests and `pack:release`, and `promptfoo
  validate` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.045Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J4 (fetch doubles only, never against the server); what a real
  assistant does with the prompt and a runbook; the mark a real model sets; the spans `tracker.runbook.save`,
  `tracker.release.run.start`, `tracker.release.run.finish` and the counter `tcms.tracker.releases.run_outcomes`,
  each unless a test asserts it; two starts or two finishes at once.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | **Blocks B1.** `V30__runbooks.sql` (plan D2, spec) sorts before `V36` (`release_area`), `V38` (`release_check`) and `V39` (`release_pack_entry`), which it alters or refers to; DbUp runs in number order, so a fresh database fails | B1 numbers it `V40` (plan D13) | TP-082 | B1; G1 renumbers past `master` |
| OQ2 | The spec and the contract (`RunIssue.resolved`) say a wait stands until a person answers or a newer run **passes or fails** the issue; plan §2's "waiting now" reads the newest reporting run's `waiting`, so a newer not-tested run would clear a `PERSON_VERDICT` or `SCREEN_RETEST` wait | the spec and contract: the wait stands (plan D15) | TP-064, TP-086 | B4 |
| OQ3 | An evidence-only issue a run carries but finish gives no result for | #assumption: `NOT_TESTED`, never `PASS` without a note | TP-036 | spec owner |
| OQ4 | Finish names "not tested, because …" for an issue whose tests all passed: does the tester's word or the table win? | not asserted at the API | TP-085 | spec owner |
| OQ5 | Outcomes count **reported** results: a check carried by one passed test and one never reported passes | as the spec reads; no acceptance row asserts it | — | spec owner |
| OQ6 | Carries are those of the revision that ran, not the test's current ones | #assumption | TP-085 | B4 |
| OQ7 | Confirming an assumption on a closed release is in no error row of the spec | settled by the contract: `422 release-frozen` | TP-055 | — |
| OQ8 | AC14 asks the page **and the pack** to count and filter; the pack screen (S3) lists no filter or count, and the contents read takes no filter parameter | #assumption: filtering is the web's, on the release page only; Q4 asserts the data | TP-005, TP-063 | spec owner |
| OQ9 | AC21 "that run's results": all of them, or those carrying the issue? | settled by the contract (`RunEvidence`): those whose test carries the issue | TP-066 | — |
| OQ10 | The writing job's runbook excerpt: retired tests, and tests limited to another stack | #assumption: live only; stack not asserted | TP-012 | spec owner |
| OQ11 | The in-app assistant and server agent are refused for runs only; they may write a runbook that testers' assistants then run | #assumption: allowed; no row claims a refusal | — | spec owner (no `qa-security` task) |
| OQ12 | A client takes `checkId` from `PackIssue.checks` (contract), which B4's tests cannot read yet; a carry with neither id nor text is the issue as a whole. What a `checkText` sent without its id means is unsaid | tests send literal ids | TP-038–040 | B2 names it in `As built` |
| OQ13 | Who builds `changedSinceYourRun`, `lastResult` and `lastRunAt`: they need runs, B2 lands before them, and no deliverable names them; AC17's refusal of **finish** had no test task either | B3 builds them, Q2 asserts; Q3 asserts finish (plan D14) | TP-033, TP-057 | plan owner |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | The planned migration number fails on a fresh database | blocker | OQ1; plan D13 and B1's prompt |
| 2 | "Waiting now" in plan §2 contradicts the spec for non-failure waits | major | OQ2; plan D15, TP-064 |
| 3 | Three runbook read members and the refusal of finish had no owner | major | OQ13; plan D14, TP-033, TP-057 |
| 4 | With a still clock, a verdict recorded after a finish does not answer the wait | major | §8 |
| 5 | Q3 has no operation that hands it a check id | major | §8, OQ12 |
| 6 | B5 turns plan 044's prompt tests red on purpose | major | §7 names them |
| 7 | Every AC1–AC23 and J1–J4 traces to a row; both tables have one row each; executors are the plan's agents and resolve in the library | — | clean |
