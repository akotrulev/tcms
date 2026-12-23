# Test Plan — Findings verified before they are logged (046)

**Covers:** `docs/specs/2026-12-20-findings-design.md` AC1–AC18 and journeys J1–J4
**Plan version:** 1 · 2026-12-23 (task TD1 of `docs/plans/046-findings.md`)

## 1. Overview & references

What a test run found is kept in the cut release as a full report. A person who checked it turns it, with one
confirmation, into a linked bug, a failed verdict or a link to the issue that already describes it.

Headline risks: **one finding becomes two bugs or half a bug**, and **something other than a signed-in person
decides**.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC18, J1–J4, S1–S6, error table, endpoints and schemas | the spec | documented |
| Names, who is a tester, the "Complete", "Logging" and outcome tables, report text, limits, task split | plan 046 §2, D1–D14 | documented |
| Harness and existing coverage | code at `41f73439`, cited in §6–§7 | #observed |
| Request and response shapes, person-only and tester-only operations, problem types per operation | `docs/specs/openapi.yaml` as C1 was writing it (uncommitted when read) | #observed |
| Defaults where the spec is silent | §12 | #assumption |

`docs/business-model/` has no area for releases, so no cross-section was read.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/046-findings-f24166`, base `41f73439` (045 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Database | PostgreSQL 17; highest migration `V41__runbooks.sql`; this plan's must be `V42` (plan D13) | detected: `backend/db/migrations/` |
| Contract | `docs/specs/openapi.yaml` after C1 | detected |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Local macOS; Linux in `tests.yml` (integration, nightly) and `ci.yml` (no Docker lanes) | — | gates run locally |
| Browser | none: jsdom only | no browser suite exists and no supported-browser matrix is stated (searched `playwright.config.*`, `e2e/`) |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · Test.Sdk · RestSharp · Testcontainers.PostgreSql · NSubstitute · coverlet | 4.6.1 · 18.13.0 · 114.1.0 · 4.17.0 · 6.2.0 · 10.1.1 | detected: `backend/Directory.Packages.props` |
| Node · Vitest · Testing Library React · jsdom · TypeScript | 22.23.4 · ^4.1.11 · ^16.3.2 · ^28.1.0 · ~6.0.2 | detected: `node --version`, `frontend/package.json`, `packages/{cli,mcp}/package.json` |

## 3. Scope

**In scope:** AC1–AC18 (§10.1), J1–J4, every row of the "Complete", "Logging" and outcome tables of plan §2
(§10.3), every row of the spec's error table (§10.4), isolation of the two new tables, the twelve operations and
finding files.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| What a real assistant does with the prompt (AC14 is what the prompt **says**) | spec `## Testing`: no test drives a real assistant | the owner's first real release (plan `## Go-live checks`) |
| A browser e2e suite; any walk of the app | D3, D10, D11 | the repository gains a browser harness |
| Filing a bug by hand; sending a bug to an outside tracker; a finding from outside a run | spec `## Goal`, "Out" | another feature plans them |
| That `account` holds no password, PIN or token | the spec states a rule for the writer, and no check | a check is specified |
| Performance of the list, similar and contents reads | no budget stated; B4 owes one findings query per page, read in review | a release page is reported slow |
| The performance, accessibility and exploratory levels | no budget stated, and no task drives the app | a budget or a running-app task exists |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| Spans `tracker.release.finding.create` / `.log`, counter `tcms.tracker.releases.findings` | no harness asserts telemetry; named in `As built` and `Status:` (D10) | a telemetry seam exists |
| Two findings logged at once onto one found-in issue | only one finding's row is locked; `check-changed` is asserted for a stale `replaces`, not for the interleave | it is reported |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation (rows) |
|---|---|---|---|
| R1 | One finding makes two bugs, or an issue is made and the finding stays open | M × H | TP-035, TP-040, TP-041 |
| R2 | A token, the product's own AI or CI verifies, rules, closes or assigns, or an assistant edits another person's run | M × H | TP-024–026, TP-045, TP-051 |
| R3 | A finding or its file reaches another company or project, the issue attachment path included | L × H | TP-027, TP-028, TP-043, TP-045, TP-051 |
| R4 | A returned finding fails the wrong issue or overwrites a newer verdict, and a card moves | M × H | TP-032, TP-033, TP-036 |
| R5 | The bug a developer reads lacks its evidence: a file swept, removed or not served | M × H | TP-014–016, TP-038, TP-043, TP-044, TP-061 |
| R6 | The migration fails on a fresh database (`V31` sorts before the tables it alters) | H × H | plan D13, TP-071, TP-090 |
| R7 | Two people lose each other's edit | M × M | TP-021, TP-041 |
| R8 | An incomplete report or a question is logged as a bug | M × H | TP-010–012, TP-030, TP-031 |

## 5. Test approach

| Level / type | Covers | Harness (§6) | Executor |
|---|---|---|---|
| API acceptance | criteria against the real server and Postgres | `Tcms.Acceptance.046Q1..Q3`, folded by G1 | `qa-api-dotnet` |
| Web journey (RTL, `fetch` doubles) | J1–J4, AC17's page | `frontend/` Vitest | `fe-react` (Q4) |
| Package acceptance (`fetch` doubles) | AC15, AC3's upload paths | `packages/` Vitest | `tooling-engineer` (Q5) |
| Unit and component | the two tables, report text, similar words, limits, prompt, screen states | each implementation task's own | `be-dotnet`, `tooling-engineer`, `fe-react` |
| Schema and architecture | RLS, constraints, export, module references | `Schema/`, `Provisioning/`, `Tcms.ArchitectureTests` | `be-dotnet` (B1) |

Security rows are the credential and isolation scenarios above; the plan has no `qa-security` task.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit, in-process host, Testcontainers Postgres 17 (Docker) | temporary `backend/tests/Tcms.Acceptance.046Q<n>/` | detected pattern: `docs/specs/parallel-work-rules.md` "Tests one task ahead of the code"; harness `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit, NSubstitute | `backend/tests/Tcms.Tracker.UnitTests/Releases/Findings/` | detected project; the folder is new |
| Web | Vitest + RTL + jsdom | `frontend/src/features/releases/` | detected |
| Packages | Vitest | `packages/cli/src/`, `packages/mcp/src/` | detected |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

Searched `releasefinding|release_finding|/findings|FindingMark|tcms_read_findings|finding-save|openFindingCount`
under `backend/`, `frontend/src/` and `packages/*/src/` before C1's edits: **no test covers this feature.** Paths
below are under `backend/tests/Tcms.IntegrationTests/` unless they say otherwise.

| Seam | Path | State |
|---|---|---|
| Cut release, `Backend` stack, areas, personas | `Acceptance/Stacks/StacksTest.cs`, `Cut/CutTest.cs` (`FileAsync` `:46`, `DoneAsync` `:106`, `CutAsync` `:137`, `SqlAsync` `:153`) | reuse |
| A tester and her assistant token, a cut with sheet entries, a runbook test, a run, close | `Acceptance/Runbooks/RunStartTest.cs`, `RunStartClient.cs` (project upload link, run file reads and removal), `RunStartBodies.cs` | reuse as Q1's, Q2's, Q3's base |
| In-app assistant, server agent, CI | `Acceptance/Runbooks/RunStartAiTest.cs` over `Packs/PackWriteTest.cs` | reuse for AC11 |
| Finishing a run (the run's issue rows) | `Acceptance/Runbooks/RunFinClient.cs` | reuse |
| Verdicts, release steps, history, drafts | `Acceptance/Testing/{VerdictTest,VerdictClient,StepClient,VerdictBodies}.cs` | reuse |
| Issues, comments, delete, agent context, `Idempotency-Key` | `Harness/Clients/IssueClient.cs` (`CreateRawAsync` `:37`, `CommentsAsync` `:208`) | reuse |
| Issue files and drafts, upload links | `Harness/Clients/{UploadClient,IssueFileClient,UploadLinkClient}.cs`, `Acceptance/Media/MediaFlow.cs` | reuse |
| A held row, for two writers at once | `Harness/RunRowLock.cs` (its SQL takes any `@run` row, a finding's too) | reuse |
| Audit rows | `Access.AuditRowsAsync`, as `Acceptance/Testing/VerdictTest.cs` does | reuse |
| Finding client, bodies, seeding | — | **absent**: `Rec…`, `Log…`, `Read…` are the Q tasks' |
| Web doubles and journeys | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient,permissions,renderFailures}.ts(x)`; `features/releases/RunbookJourneys.test.tsx` (renders `AppRouter`) | reuse |
| Package doubles | `packages/client/src/test/fixtures.ts`; `packages/mcp/src/test/harness.ts`, `runbook.acceptance.test.ts`; `packages/cli/src/runbook.acceptance.test.ts` | reuse |

Already covered:

| Feature surface | Existing test | Evidence |
|---|---|---|
| `413` and `507` on an upload | `Acceptance/Media/UploadLinkAcceptanceTests.cs`, `LimitAndDiskTests.cs` | `:163`, `:194`; `:95` |
| A new company table has forced RLS and the one predicate | `Schema/SchemaConventionTests.cs` | `:75`, `:95` |
| The company export walks every table | `Provisioning/ExportTablesTests.cs` | `:33`, `:49` |
| `AttachmentOwner` equals the last `owner_type` CHECK | `backend/tests/Tcms.Storage.UnitTests/AttachmentOwnerTests.cs` | `:35` |
| The gateway's tool list matches the registry | `packages/mcp/src/toolScopes.test.ts` | `:21` |

Tests of earlier plans that this plan turns red on purpose (B4 removes the procedure's "Draft bugs" step):
`Acceptance/Packs/PackPromptLiterals.cs:39`, `Acceptance/Runbooks/RunRdPrompt.cs:42`,
`backend/tests/Tcms.Tracker.UnitTests/Releases/Packs/PackPromptBuilderRunbookTests.cs:156`. G1 records a dated
`D<n>` for each it changes.

## 8. Environments, test data & oracles

Docker for every task that runs a backend acceptance test. No model vendor, no running app. Data is built per
test through the harness. Expected values are literals from TD2's cases, else from the spec and plan §2, never
from a copy of the rules.

**Traps for the Q tasks** (found while reading the harness for this plan)

- **Q1 may call only B2's eight operations** (list, create, get, update, assign, note, file read, file remove):
  `similar`, `log` and `closure` still answer `501` in B2's gate. Their isolation arms are Q2's (TP-045, TP-051).
  A `LOGGED` or `CLOSED` row for Q1's status filter is written by SQL, with every column its CHECK demands.
- **A run's `build` and `environment` are required**, so an absent or blank one on create is filled from the run.
  `ENVIRONMENT` and `BUILD` read missing only after an `updateFinding` that leaves them out.
- **`updateFinding` replaces the report**: every update sends every member it means to keep.
- **The harness clock stands still.** Where "newer" matters (a verdict after a run finished), move the stored
  instants back by SQL, as `RunRdAcceptanceTest.RunRdLetTimePassAsync` does.
- **Finishing a run records verdicts by itself** for passed and not-tested issues: a `RETURNED` log then needs
  that verdict's id as `replaces`. `run_id` is set only after a finish wrote the run's issue row.
- **A refusal is checked state first, then `rowVersion`** (spec, "Validation"): the loser of two logs sees
  `422 finding-not-open`; `409 finding-changed` needs an `OPEN` finding and an old `rowVersion`.
- **The product's own AI acts for a person**: assert `assistant-not-allowed`, not a bare `403`, with the AI host
  or with a seeded token's `purpose` set by SQL to `IN_APP_ASSISTANT` or `SERVER_AGENT`.
- **No operation changes an issue's type**: a not-counted or non-bug found-in issue is filed as such.
- **Anchor path-keyed doubles** (Q4, Q5): `…/findings`, `…/findings/{id}`, `…/similar`, `…/log`, `…/closure`
  share prefixes.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/046-findings.md` |
| Cases | `qa-test-case-designer` (TD2) | `docs/test-cases/046-findings.md` |
| Acceptance tests | `qa-api-dotnet` (Q1–Q3), `fe-react` (Q4), `tooling-engineer` (Q5) | §6 |
| Coverage report | `be-dotnet` (G1) | `backend/TestResults/coverage/` |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/046-findings.md` |

## 10. Scenarios

### 10.1 Every criterion, its executor

"Own" is an implementation task's unit, component or schema test.

| AC | Q1 (B2) | Q2 (B3) | Q3 (B4) | Q4 screen | Q5 CLI / MCP | Own |
|---|---|---|---|---|---|---|
| AC1 record, number, recorder | TP-007–009 | — | TP-053 | — | — | TP-082 |
| AC2 missing parts | TP-010–013 | TP-031 | — | TP-001, TP-005 | — | TP-073, TP-081 |
| AC3 files | TP-014–016 | — | TP-061 | — | TP-064, TP-068, TP-069 | TP-074, TP-087 |
| AC4 lists, filters, issue rows | TP-017 | — | TP-053 | — | — | TP-080, TP-082 |
| AC5 owner, notes | TP-018, TP-019 | TP-052 | — | — | — | TP-081 |
| AC6 new bug | — | TP-035, TP-038 | TP-055, TP-056 | TP-001 | — | TP-076, TP-083, TP-084 |
| AC7 still fails | — | TP-032, TP-033, TP-036 | TP-056 | TP-002 | — | TP-075, TP-083 |
| AC8 similar, already known | — | TP-034, TP-037, TP-039 | — | TP-001 | — | TP-077, TP-083 |
| AC9 questions | TP-020 | TP-030, TP-046 | — | TP-003 | — | TP-075, TP-081 |
| AC10 close, reopen | — | TP-046–050 | — | — | — | TP-081 |
| AC11 who decides | TP-024–026 | TP-045, TP-051 | — | — | TP-070 | — |
| AC12 two people | TP-021 | TP-040, TP-041 | — | TP-001 | — | TP-081 |
| AC13 after the close | TP-022, TP-023 | TP-032, TP-042, TP-052 | TP-057 | — | — | TP-084 |
| AC14 the prompt | — | — | TP-058, TP-059 | — | — | TP-078, TP-085 |
| AC15 CLI and MCP | — | — | — | — | TP-062–070 | TP-079, TP-091 |
| AC16 a developer's assistant | — | TP-043, TP-044 | TP-060 | — | — | — |
| AC17 run page | — | — | TP-054 (data) | TP-004–006 | — | TP-084 |
| AC18 isolation | TP-027, TP-028 | TP-045, TP-051 | — | — | — | TP-071, TP-088, TP-089 |

| Journey | Row | Also proven at the API |
|---|---|---|
| J1 verify a new bug | TP-001 | TP-031, TP-035, TP-039, TP-041 |
| J2 a bug that still fails | TP-002 | TP-036, TP-053 |
| J3 rule a question | TP-003 | TP-020, TP-046 |
| J4 write a finding from a failed result | TP-004, TP-005 | TP-013, TP-015, TP-054 |

### 10.2 The acceptance tests, by class

One method per row; arms of a row are one method carrying its id. These are the counts each Q task's list shows.

| Task · class | Rows (tests) |
|---|---|
| Q1 `FindingReportTests` (17) | TP-007–023 |
| Q1 `FindingAccessTests` (5) | TP-024–028 |
| Q2 `FindingLogTests` (17) | TP-029–045 |
| Q2 `FindingRulingTests` (7) | TP-046–052 |
| Q3 `FindingReadTests` (9) | TP-053–061 |
| Q4 `FindingJourneys.test.tsx` (6) | TP-001–006 |
| Q5 `cli` (4) · `mcp` (5) | TP-062–065 · TP-066–070 |

A class may be split into two fixtures in its file where the two need different bases (AC11 on the AI host, AC18
on the stacks world); the counts do not change.

### 10.3 The tables of plan §2

| "Complete" (`FindingRules.Missing`), one per table row | API | Unit |
|---|---|---|
| `STEPS`, `ACTUAL`, `ENVIRONMENT`, `BUILD`, `ACCOUNT` empty after trimming | TP-010 (Q1) | TP-073 |
| `EVIDENCE`: no own file, none on the cited result, no `no_file_reason` | TP-011 (Q1) | TP-073 |
| `EXPECTED`, `DECIDED_BY` empty on kind `BUG` | TP-012 (Q1) | TP-073 |

| "Logging" (`FindingRules.CanLog`), one per table row, in order | API | Unit |
|---|---|---|
| 1 status not `OPEN` → `finding-not-open` | TP-029 (Q2) | TP-075 |
| 2 kind `QUESTION` → `finding-question` | TP-030 (Q2) | TP-075 |
| 3 anything missing → `finding-incomplete` | TP-031 (Q2) | TP-075 |
| 4 `RETURNED`, release closed → `release-frozen` | TP-032 (Q2) | TP-075 |
| 5 `RETURNED`, found-in not a defect counted for testing here → `not-returnable` | TP-033 (Q2) | TP-075 |
| 6 `EXISTING`, issue an epic or `DONE`-kind → `issue-not-open` | TP-034 (Q2) | TP-075 |

| Outcome ("What each outcome writes") | API |
|---|---|
| `NEW_BUG` | TP-035, TP-038 |
| `RETURNED` | TP-036 |
| `EXISTING` | TP-037 |

### 10.4 The spec's error table

| Situation | Rows |
|---|---|
| Record on an open release `422 release-not-cut`; on a closed one `422 release-frozen` | TP-022 |
| A run that is not this release's · `404` | TP-007 |
| A token records on, or edits a finding of, another person's run · `403` | TP-024 |
| In-app assistant, server agent or CI writes · `403` | TP-026 |
| A token verifies, rules, changes kind, closes, reopens, assigns · `403 person-required` | TP-025, TP-045, TP-051 |
| Found in an issue not of this release · `422 not-a-release-issue` | TP-007 |
| A cited test with no result · `422 not-a-run-result` | TP-015 |
| Verify with parts missing; verify a question · `422` | TP-030, TP-031 |
| Verify, close or edit a finding that is not open · `422 finding-not-open` | TP-029 |
| Changed since read · `409 finding-changed` | TP-021, TP-041, TP-001 |
| "Still fails" where not a counted bug · `422 not-returnable` | TP-033 |
| "Still fails" on a closed release; a verdict recorded meanwhile · `422 release-frozen`, `409 check-changed` | TP-032, TP-036 |
| Already known, done issue or epic · `422 issue-not-open` | TP-034 |
| Already known, another project's or unknown issue · `404` | TP-034 |
| Duplicate of itself or of a duplicate · `422 not-a-duplicate-target` | TP-048 |
| Remove a file of a logged finding; any file after the close · `422` | TP-043, TP-023 |
| A draft that is not the caller's · `409 not-your-draft` | TP-014 |
| Over 100 MB; disk nearly full · `413`, `507` | TP-087 |
| Too long, over 20 files · `400` | TP-074 |
| Close without a required note · `400` | TP-046, TP-047 |
| Another company's or project's finding or file · `404` | TP-027, TP-028, TP-045, TP-051 |

### 10.5 Inventory

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not; `existing` =
automated already (file in §7). Acceptance rows are `new` for want of a finding client or screen; their base
classes exist (§7). P1 = R1–R6, R8 or a criterion's main path. Audit rows are asserted inside the row that
writes them.

**Journeys — Q4, `FindingJourneys.test.tsx`**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | "J1 …": release row's finding → **Verify and log** → similar issue shown, none preselected → **New bug** with stack and area shown → confirm → bug key and **Record a verdict on <KEY>**. Arms: `finding-incomplete` names the parts; `finding-changed` shows the other change and keeps what was typed | journey | web | use case + exception | P1 | new | Q4 `fe-react` | J1, AC2, AC6, AC8, AC12 |
| TP-002 | "J2 …": a bug that still fails: **<KEY> still fails**, **Screen checked** (no default) → the write carries `RETURNED`, `checked` → the release row reads Failed | journey | web | use case | P1 | new | Q4 `fe-react` | J2, AC7 |
| TP-003 | "J3 …": a Member rules a question a bug (expected and decided by → **Save**) or **Not a bug** with a reason; the finding shows who | journey | web | use case | P1 | new | Q4 `fe-react` | J3, AC9 |
| TP-004 | "J4 step 1 …": **Write finding** on a failed result of the run page opens `new?runId=&testId=` | journey | web | use case | P1 | new | Q4 `fe-react` | J4, AC17 |
| TP-005 | "J4 step 2 …": the new finding arrives filled from the test and what was seen; add the account → **Save** | journey | web | use case | P1 | new | Q4 `fe-react` | J4, AC17, AC2 |
| TP-006 | "AC17 …": the run page lists the run's findings, each linking to its finding | journey | web | EP | P1 | new | Q4 `fe-react` | AC17 |

**Q1 `FindingReportTests`** (built by B2)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-007 | A Member records against a run: `201`, numbers 1, 2 in the release (two at once differ), owner and recorder the caller, `byAssistant` false, read by `getFinding` and the list; audit `release.finding_recorded`. Arms: found in an issue not of the release; a run of another release `404` | journey | API | use case + EP | P1 | new | Q1 `qa-api-dotnet` | AC1 |
| TP-008 | An assistant's own token records on its person's run: `byAssistant` true, recorder the person | journey | API | use case | P1 | new | Q1 `qa-api-dotnet` | AC1 |
| TP-009 | The same `Idempotency-Key` again answers `200` with the same finding; one row, the next number is not spent | state | API | error guessing | P1 | new | Q1 `qa-api-dotnet` | AC1 |
| TP-010 | `STEPS`, `ACTUAL`, `ENVIRONMENT`, `BUILD`, `ACCOUNT`: each named in `missing` when absent or blank; a partial report saves | rule | API | decision table | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-011 | `EVIDENCE` is missing only with no own file, none on the cited result and no reason; each of the three alone satisfies it | rule | API | decision table | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-012 | `EXPECTED` and `DECIDED_BY` are missing on a bug; a question without them is complete | rule | API | decision table | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-013 | `environment` and `build` absent on create are the run's; sent ones are kept | data | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC2 |
| TP-014 | Drafts (by `draftIds`, by an `attachment:` reference in steps or actual, and one sent through a project upload link) become the finding's and are served `200` and `206`. Arm: another person's draft `409 not-your-draft`, nothing claimed | data | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC3 |
| TP-015 | A finding citing a test lists that result's files with its own and serves them; a test with no result in the run is `422 not-a-run-result` | interaction | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC3 |
| TP-016 | `removeFindingFile` removes its own for the uploader and a Manager, `403` for another Member; a cited result's file is refused and still served (OQ6) | rule | API | role × action | P1 | new | Q1 `qa-api-dotnet` | AC3 |
| TP-017 | The list by release reads by number, project-wide newest first; filters `status` (all three), `kind`, `ownerId`, `unowned`, `stackId`, `issueKey`, `areaId` (the found-in issue's area over the run's), `noArea`; `page`, `size`, `total` | data | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC4 |
| TP-018 | The owner is the recorder; a Member assigns another and then nobody; `rowVersion` rises; a stale one is `409`, a person without `project:contribute` `400` | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC5 |
| TP-019 | Notes read in order with author, `byAssistant` and, naming a later run, its number; earlier notes are unchanged; a run of another release `404` | data | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC5 |
| TP-020 | A session turns a question into a bug with expected and decided by: `ruledBy`, `ruledAt`, one comment `… ruled a bug.` with the result and its source on the found-in issue. Arms: either part absent `400`; no found-in, no comment | rule | API | decision table | P1 | new | Q1 `qa-api-dotnet` | AC9 |
| TP-021 | Two updates from one `rowVersion`: the second is `409 finding-changed` and the first's text stands | concurrency | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC12 |
| TP-022 | No finding is recorded on a closed release (`422 release-frozen`) or on an open one (`422 release-not-cut`) | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC13 |
| TP-023 | After the close an open finding is still completed and noted; removing its file is `422 release-frozen` and the file is served | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC13, AC3 |

**Q1 `FindingAccessTests`** (built by B2)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-024 | An assistant token on another person's run neither records nor edits (`403`), and may add a note | rule | API | role × action | P1 | new | Q1 `qa-api-dotnet` | AC11 |
| TP-025 | Assign, changing the kind and ruling are `403 person-required` to the person's own assistant and `403` to every other token; the finding is unchanged | rule | API | role × action | P1 | new | Q1 `qa-api-dotnet` | AC11 |
| TP-026 | The in-app assistant and server agent (`assistant-not-allowed`) and a CI credential (`403`) record, update and note nothing | rule | API | role × action | P1 | new | Q1 `qa-api-dotnet` | AC11 |
| TP-027 | Another company gets `404` on B2's eight operations and nothing changes | data | API | role × state | P1 | new | Q1 `qa-api-dotnet` | AC18 |
| TP-028 | A person with no grant on the project gets the same | data | API | role × state | P1 | new | Q1 `qa-api-dotnet` | AC18 |

**Q2 `FindingLogTests`** (built by B3)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-029 | A logged and a closed finding are refused a log, an update and a close: `422 finding-not-open`, nothing written | rule | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC12, AC10 |
| TP-030 | A complete question cannot be logged: `422 finding-question` | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC9 |
| TP-031 | An incomplete report cannot be logged: `422 finding-incomplete` naming the parts | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC2 |
| TP-032 | "Still fails" on a closed release is `422 release-frozen`; no verdict | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC7, AC13 |
| TP-033 | "Still fails" with no found-in issue, a found-in Task, or a bug not counted for testing is `422 not-returnable`, and the finding reads `returnable` false | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC7 |
| TP-034 | "Already known" naming an epic or a done issue is `422 issue-not-open`; another project's or an unknown key is `404` | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC8 |
| TP-035 | **New bug**: an issue of the defect type, title and priority (from severity, or as sent), stack and area as sent and none when absent, parent the found-in story's epic (a task's story's), no assignee, release or must-test; no verdict; the finding reads Logged with `issueKey`, who and when; audit `release.finding_logged` | journey | API | use case | P1 | new | Q2 `qa-api-dotnet` | AC6 |
| TP-036 | **Still fails**: the finding reads `returnable`; a `FAIL` verdict with the chosen surface, note, `findingId`, `runId` after a finished run; the card is back in Working; no issue is created. Arm: a stale `replaces` `409 check-changed`, nothing written | journey | API | use case + exception | P1 | new | Q2 `qa-api-dotnet` | AC7 |
| TP-037 | **Already known**: the open issue gets one comment `Seen again by testing in …` with the report; no new issue | journey | API | use case | P1 | new | Q2 `qa-api-dotnet` | AC8 |
| TP-038 | The bug's description is the report's sections in order, an image embedded and another file linked, or `No file: <reason>`; empty sections left out; the last line with and without a found-in key | data | API | EP | P1 | new | Q2 `qa-api-dotnet` | AC6 |
| TP-039 | Similar: `SAME_SOURCE`, `REPORTER`, `TITLE` in that order, each issue once, at most 5, done issues and epics left out of the title match, operator characters in a title harmless; open findings of the same found-in issue without itself | data | API | EP + BVA | P1 | new | Q2 `qa-api-dotnet` | AC8 |
| TP-040 | Two logs at once, both held behind the finding's row: one `200`, one `422 finding-not-open`, exactly one bug | concurrency | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC12 |
| TP-041 | A log from an old `rowVersion` is `409 finding-changed`; no issue, comment or verdict | concurrency | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC12 |
| TP-042 | After the close a question is ruled a bug and logged as a new bug, and another finding as already known | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC13 |
| TP-043 | A developer's assistant reads the logged bug's report and, through the issue's attachment path, the finding's and the cited result's files; neither path removes one (`422 finding-logged`); another company gets `404` | interaction | API | use case + exception | P1 | new | Q2 `qa-api-dotnet` | AC16, AC3 |
| TP-044 | An issue failed by a finding, or given it as already known, serves the finding's files the same way; deleting that issue's own files does not remove them | interaction | API | EP | P1 | new | Q2 `qa-api-dotnet` | AC16 |
| TP-045 | No token verifies (`person-required` for the person's own; `403` for the in-app assistant, server agent, CI); another company and no grant get `404` on similar and log | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC11, AC18 |

**Q2 `FindingRulingTests`** (built by B3)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-046 | A question closed **Not a bug** shows who closed it and the found-in issue gets `… ruled not a bug.` with the reason; no note `400`. Arm: a bug closed so posts no comment | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC9, AC10 |
| TP-047 | **Cannot reproduce** needs a note (`400` without); the finding, its files and notes still read; audit `release.finding_closed` | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC10 |
| TP-048 | **Duplicate** of another finding; of itself or of a duplicate `422 not-a-duplicate-target`; `duplicateOfId` absent, or sent with another reason, `400` | rule | API | decision table | P1 | new | Q2 `qa-api-dotnet` | AC10 |
| TP-049 | Reopening a closed finding makes it open, clears the close, keeps notes, and it can be logged; audit `release.finding_reopened` | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC10 |
| TP-050 | A finding logged as already known, and one whose bug was deleted, reopen; a `NEW_BUG` with a live issue and a `RETURNED` one are refused (OQ4) | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC10 |
| TP-051 | No token closes or reopens; another company and no grant get `404` on both | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC11, AC18 |
| TP-052 | After the release closes a finding is closed and reopened; a note is taken on a closed and on a logged finding | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC13, AC5 |

**Q3 `FindingReadTests`** (built by B4)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-053 | The release contents show each issue's findings, a task's under its story: number, title, kind, status, logged key | data | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC1, AC4 |
| TP-054 | `getRunbookRun` lists the run's findings and not another run's | data | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC17 |
| TP-055 | The logged issue reads `loggedFrom`, the found-in issue reads `findings` | interaction | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC6 |
| TP-056 | A verdict made from a finding names its id and number in the history and on the issue; another verdict names none | interaction | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC6, AC7 |
| TP-057 | `openFindingCount` counts open findings only, and the release closes with some open | state | API | state transition | P1 | new | Q3 `qa-api-dotnet` | AC13 |
| TP-058 | The prompt says: read the release's and the area's closed findings first, note "seen again", record each as a full report or a question, never verify, log, rule or close, tell how many and where; "Draft bugs" is gone | rule | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC14 |
| TP-059 | A stack with its own procedure keeps the same report instructions | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC14 |
| TP-060 | The agent context of an issue failed by a finding carries the finding with its report and files; a verdict with no finding carries none | interaction | API | EP | P1 | new | Q3 `qa-api-dotnet` | AC16 |
| TP-061 | `removeRunFile` refuses a file of a result a logged finding cites (`422 finding-logged`); one cited by an open finding only is removed | rule | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC3 |

**Q5, packages** (built by T1)

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-062 | `release findings STACK [VERSION]` lists them | journey | CLI | use case | P1 | new | Q5 `tooling-engineer` | AC15 |
| TP-063 | `release finding STACK [VERSION] N` prints one with its similar issues | journey | CLI | use case | P1 | new | Q5 `tooling-engineer` | AC15 |
| TP-064 | `finding-save` creates, then updates, with files given by path | journey | CLI | use case | P1 | new | Q5 `tooling-engineer` | AC15, AC3 |
| TP-065 | `finding-note` adds a note | data | CLI | EP | P1 | new | Q5 `tooling-engineer` | AC15 |
| TP-066 | `tcms_read_findings` `list`, `finding`, `similar` | journey | MCP | EP | P1 | new | Q5 `tooling-engineer` | AC15 |
| TP-067 | `tcms_write_finding` `create`, `update`, `note` | journey | MCP | use case | P1 | new | Q5 `tooling-engineer` | AC15 |
| TP-068 | Over `--http`, `upload-link` answers a project upload link and its `curl` line | interaction | MCP | use case | P1 | new | Q5 `tooling-engineer` | AC3 |
| TP-069 | Over stdio, file paths are uploaded and their drafts sent | interaction | MCP | use case | P1 | new | Q5 `tooling-engineer` | AC3 |
| TP-070 | No log, close, reopen or assign arm is offered | rule | MCP | negative | P1 | new | Q5 `tooling-engineer` | AC11 |

**Own tests, the whole set, existing coverage**

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-071 | `V42` applies to a fresh database; both tables are forced-RLS; `LOGGED` without an issue, `CLOSED` without a reason and `DUPLICATE` without a target are refused | data | schema | negative | P1 | extend | B1 `be-dotnet` | R6, AC18 |
| TP-072 | Every existing and new project's `Bug` type reads `is_defect`, no other type | data | schema | EP | P1 | extend | B1 `be-dotnet` | AC6 |
| TP-073 | `FindingRules.Missing`: the three "Complete" rows, their order, trimming | rule | unit | decision table | P1 | new | B2 `be-dotnet` | AC2 |
| TP-074 | Limits (plan §2) at and one over, 20 files, number assignment, replace semantics with `severity` kept | field | unit | BVA 2-value | P2 | new | B2 `be-dotnet` | error table |
| TP-075 | `FindingRules.CanLog`: the six "Logging" rows; with two violations the earlier row answers | rule | unit | decision table | P1 | new | B3 `be-dotnet` | AC7–AC9 |
| TP-076 | `BugReportText`: every section, image and other file, no file, empty sections, no found-in | data | unit | EP | P1 | new | B3 `be-dotnet` | AC6 |
| TP-077 | Similar words: three or more letters or digits, operators stripped, none left, order and deduplication, the cap | rule | unit | EP + BVA | P2 | new | B3 `be-dotnet` | AC8 |
| TP-078 | The prompt's report part, default and own procedure | rule | unit | decision table | P1 | new | B4 `be-dotnet` | AC14 |
| TP-079 | Command and tool branches, descriptions (one finding per fault, read first, no secret), the tools in no AI job's list | rule | package | decision table | P1 | new | T1 `tooling-engineer` | AC15 |
| TP-080 | Findings list: **To verify** by default, filters in the address, empty, nothing matches, error; status, kind and **Not complete** as text with an icon | state | web | decision table | P2 | new | FE1 `fe-react` | AC4 |
| TP-081 | Finding page: missing parts, read-only when logged or closed with notes open, owner, close and reopen, rule, `finding-changed`, Save disabled while uploading | state | web | state transition | P1 | new | FE1 `fe-react` | AC2, AC5, AC9, AC10, AC12 |
| TP-082 | Release page: the count and its link, each issue's findings | data | web | EP | P2 | new | FE1 `fe-react` | AC1, AC4 |
| TP-083 | Verify dialog: outcomes offered per kind and `returnable`, `stillFails` preselects, no default surface, **Not sure** sends no stack, a refusal after another's log reloads the finding (OQ1) | rule | web | decision table | P1 | new | FE2 `fe-react` | AC6, AC7, AC8 |
| TP-084 | Close dialog's count and link; the run page's block; the issue page's **Found by testing**, findings and verdict link | data | web | EP | P2 | new | FE2 `fe-react` | AC6, AC13, AC17 |
| TP-085 | The settings page's built-in procedure has no "Draft bugs" step, as the server's (plan D14) | rule | web | EP | P2 | new | FE2 `fe-react` | AC14 |
| TP-086 | The whole set after the fold: every row above, the other plans' tests, ≥ 80% branch coverage of the plan's files | rule | all | — | P1 | new | G1 `be-dotnet` | §11 |
| TP-087 | `413` and `507` on uploads | field | API | BVA | P2 | existing | owner: `UploadLinkAcceptanceTests` | AC3 |
| TP-088 | Forced RLS and the one predicate on every company table | data | schema | negative | P1 | existing | owner: `SchemaConventionTests` | AC18 |
| TP-089 | The company export covers the new tables | data | API | EP | P1 | existing | owner: `ExportTablesTests` | AC18 |
| TP-090 | `AttachmentOwner` equals the last `owner_type` CHECK | data | unit | EP | P1 | existing | owner: `AttachmentOwnerTests` | AC3, R6 |
| TP-091 | The gateway tool list matches the registry after the two tools | rule | package | EP | P1 | existing | owner: `toolScopes.test.ts` | AC15 |

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q3: B1 has landed: the `findings` migration is numbered above `V41` and applies on a fresh database, the
  twelve operations answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first
  runs them.
- [ ] Q4, Q5: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC18 (read 2026-12-23: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row of §10.5 has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] §10.2's counts are all present and green: Q1 22, Q2 24, Q3 9, Q4 6, Q5 4 + 5.
- [ ] Every AC1–AC18 has at least one passing test, and every row of §10.3 a passing row of its own.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong
  is red with a dated `D<n>`. Each earlier plan's prompt literal changed (§7) has one.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every .NET test project, the
  frontend build, lint, smoke and Vitest, the packages build, lint, tests and `pack:release` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.046Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J4 (fetch doubles only, never against the server); what a real
  assistant does with the prompt; the two spans, their log lines and the counter, each unless a test asserts it;
  two findings returned to one issue at once.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | The loser of two logs reads `422 finding-not-open` (state before `rowVersion`), while AC12 and J1 speak of seeing the other's change through `finding-changed` | #assumption: the API follows the spec's order; the screen reloads the finding on either | TP-040, TP-083 | spec owner |
| OQ2 | The dialog's default stack is "the fix side, else the found-in issue's", and no member of a finding carries the found-in issue's stack | #assumption: the web reads the found-in issue; Q4 stages it | TP-001, TP-083 | FE2; plan owner if the contract should carry it |
| OQ3 | `logFinding` asks `issue:write` too, and every role on a project holds it | no `403` row for it | — | spec owner |
| OQ4 | The problem type of reopening a `NEW_BUG` with a live issue, or a `RETURNED` one | settled by the contract (`reopenFinding`): `422 finding-not-open` | TP-050 | — |
| OQ5 | AC9 "the finding shows who ruled": `ruledBy` is only a question ruled a bug | #assumption: for not a bug it is `closedBy` | TP-046 | spec owner |
| OQ6 | The status of removing a cited result's file through the finding | settled by the contract (`removeFindingFile`): `404` | TP-016 | — |
| OQ7 | May a file be added to an open finding after the close? The error table freezes removal | not asserted | TP-023 | spec owner |
| OQ8 | Assigning a person with no grant on the project, and a note naming a run of another release | settled by the contract: `400`, and `404` | TP-018, TP-019 | — |
| OQ9 | Which stack and area the list filters by | settled by the contract (`FindingSummary`): `stackId` is the fix side; `areaId` the found-in issue's area, else the run's | TP-017 | — |
| OQ10 | No deliverable says which task serves `returnable` | Q2 asserts it, so B3 | TP-033, TP-036 | plan owner |
| OQ11 | `removeFindingFile` is "uploader or `project:settings`", with no tester rule, so an assistant may remove its own upload on a run that is not its person's | not asserted | TP-016 | spec owner |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | `V31__findings.sql` sorts before `V38` (`release_check`) and `V41` (`runbook_run`), which it refers to and alters; a fresh database fails | blocker | plan D13 and B1's prompt: `V42` |
| 2 | `frontend/src/features/settings/defaultTestProcedure.ts` copies the default procedure and no task changes it | major | plan D14, FE2's prompt, TP-085 |
| 3 | AC18 on similar, log, close and reopen cannot be asserted by Q1, whose gate meets them as stubs | major | TP-045, TP-051 (Q2) |
| 4 | Three tests of plans 044 and 045 assert the step B4 removes | major | §7 names them; §11 |
| 5 | Every AC1–AC18 and J1–J4 traces to a row; every row of plan §2's "Complete" and "Logging" tables has one; executors are the plan's agents | — | clean |
