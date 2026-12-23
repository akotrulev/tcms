# 045 — Runbooks run by an assistant and reported back — plan (2026-12-20)

**Goal:** A tester's own assistant keeps an area's runbook, runs it on the test environment and reports
back, and the release shows per issue what was run, the result, the evidence and the verdict, with
failures and must-test screens waiting for the tester. Spec:
`docs/specs/2026-12-20-runbooks-and-runs-design.md` (system plan 024, F16).

**Status:** Built: the contract and schema (C1, B1), test design and the six test tasks (TD1, TD2, Q1–Q6), runbooks (B2), starting a run, its results and files (B3; Q2's 19 tests green), the CLI and MCP tools (T1) and the screens (FE1, FE2). Next: B4 (finishing), then B5, E1, G1, DOC1. Built and unverified: the spans `tracker.runbook.save` and `tracker.release.run.start`, which no test asserts; the second try of a start that meets a unique index (the release lock leaves no way to provoke it); the web app and the CLI and MCP against the real server (D12); Q3's and Q4's tests are not run yet. Re-planned 2026-12-22 to plan format v7 (D10).
**Runs after plan 044** (D7): Plan Queue starts it when that plan merges, beside plans 047 and 048 (and 050, if it is still going). Next after that: C1 and B1, with TD1 and TD2 beside them, then Q1. Every acceptance test is unwritten. The only metered work is the evaluation and one real run, both the owner's (`## Go-live checks`).

**Runs after:** 044

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC23. The API criteria are tests in the
temporary projects `Tcms.Acceptance.045Q1` to `…Q4` (G1 folds them into `Tcms.IntegrationTests`), the
screens' criteria and the journeys J1–J4 are Vitest + RTL tests written once, in Q5 (D11), and AC20 with
AC7's upload paths are package tests (Q6). There is no browser e2e suite, and no task drives a journey by
hand (D3, D10).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–044 were not on it: rows that
name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A cut release split into areas and parts, with owners | Plan 041: `release_area`, `setReleaseArea`, `ReleaseContentsReader.cs` | A run takes the part | C1, B1, B3 |
| Verdicts a person records, with files and a card move | Plan 043: `release_check`, `TestStateRules.cs`, `TestVerdictService.cs`, `VerdictDrawer.tsx` | A verdict that names a run; recording from a run | B1, B4, FE1 |
| Per-issue sheet with Check lines, and a prompt | Plan 044: `release_pack_entry`, `Releases/Packs/` | Check lines read, "no screen" mark, a reporting prompt | B2, B5, E1 |
| A runbook kept from release to release | — (files in the team's own repository) | Three tables and their operations | B1, B2, FE2 |
| A run record | — | Four tables, start, results, finish | B1, B3, B4, FE2 |
| Evidence uploads | `attachment` owners (`backend/src/Tcms.Storage/AttachmentOwner.cs`), drafts, `UploadLinkService.cs` (a link needs an issue) | Owner `RUN_RESULT`; a project link | B1, B3 |
| Telling a tester's assistant from the product's own AI | `ApiTokenPrincipal` (`backend/src/Tcms.Tenancy/ApiTokenPrincipal.cs:12`) carries no purpose; plan 039 adds `api_token.purpose` | The purpose on the principal | B3 |
| Assistant and CLI tools | `tcms_read_release` (`packages/mcp/src/reads.ts:1463`), plan 044's `tcms_read_pack`; `tcms_open_run` and `tcms_write_run` are the test repository's runs | Three tools, six commands | T1 |
| Screens | Plans 041, 043, 044 release page, drawer and pack view | Marks, run record, runbook pages | FE1, FE2 |

## 2. The rules the tasks implement

The spec's `## Data model`, `## API surface`, `## Error handling` and `## Architecture` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration | `V30__runbooks.sql` |
| Tables | `runbook`, `runbook_test`, `runbook_revision`, `runbook_run`, `runbook_run_result`, `runbook_run_issue`, `runbook_run_assumption` |
| Columns changed | `release_check.run_id`, `by_run`; `release_pack_entry.no_screen`; `attachment.owner_type` allows `RUN_RESULT` (`AttachmentOwner.RunResult`); `upload_link.issue_id` nullable |
| Code, `Tcms.Tracker/Releases/Runbooks/` | `CheckLines.cs` (pure), `RunbookService.cs`, `RunbookReader.cs`, `RunbookEndpoints.cs` |
| Code, `Tcms.Tracker/Releases/Runs/` | `RunOutcomeRules.cs`, `RunRecordingRules.cs` (pure), `RunService.cs`, `RunFinishService.cs`, `RunReader.cs`, `RunEndpoints.cs` |
| Code, `Tcms.Tracker/Attachments/` | `RunFiles.cs` |
| Operations | `listRunbooks`, `getRunbook`, `setRunbookNotes`, `addRunbookTest`, `updateRunbookTest`, `listRunbookRevisions`, `listRunbookRuns`, `startRunbookRun`, `getRunbookRun`, `saveRunResult`, `finishRunbookRun`, `confirmRunAssumption`, `getRunFile`, `removeRunFile`, `createProjectUploadLink` |
| Tools | `tcms_read_runbook`, `tcms_write_runbook`, `tcms_write_runbook_run` |
| Problem types | `assistant-not-allowed`, `person-required` (403); `runbook-changed`, `run-finished`, `not-your-draft` (409); `release-not-cut`, `release-frozen`, `area-owned`, `not-a-runbook-test`, `not-a-release-issue`, `not-the-issues-run` (422) |
| Audit | `runbook.saved`, `release.run_started`, `release.run_finished`, `release.run_assumption_confirmed` |
| Telemetry | spans `tracker.runbook.save`, `tracker.release.run.start`, `tracker.release.run.finish`; counter `tcms.tracker.releases.run_outcomes` (tags `disposition`: `recorded`, `waiting`, `unchanged`; `result`) |

**Who.** A **person** is `ITokenContext.Token == null`. A **tester** is a person, or a token whose purpose
is `API`. Only a tester starts, reports to or finishes a run, and only the run's starter after start. Only a
person confirms an assumption. No token gains `recordTestVerdict`.

**Check lines** (`CheckLines`). The non-empty lines under the entry's **Check** heading, up to the next
heading. `checkId` is the first 16 hex characters of SHA-256 over the line with its list marker and
checkbox removed, lower-cased, inner spacing collapsed, trailing `.`, `;`, `:` removed. Equal lines are one
check.

**Outcome** (`RunOutcomeRules`), per counted issue of the part that the run's results carry or `finish`
names; a story's tasks count for the story:

| Case | Result |
|---|---|
| Any carrying test `FAILED` | `FAIL` |
| Entry marked evidence only | the result given at finish, with its note; `checked` `EVIDENCE` |
| No sheet entry | `NOT_TESTED`, note "no sheet" |
| Every check carried by a `PASSED` test and no carrying test `NOT_RUN` | `PASS` |
| Entry with no check lines: a carrying test `PASSED` and none `NOT_RUN` | `PASS` |
| Otherwise | `NOT_TESTED`, `notRun` lists the checks and test keys |

`checked` is `SCREEN` when a test that decided the result used one, else `API_ONLY`; absent for
`NOT_TESTED`.

**Recording** (`RunRecordingRules`), at finish; the first row that fits wins:

| The issue | Outcome | Result |
|---|---|---|
| an earlier run's failure still waits | `PASS`, `NOT_TESTED` | waits `EARLIER_FAILURE` |
| already reads this result, recorded by a person, or by a run with the same surface | same | nothing |
| has a verdict | `NOT_TESTED` | nothing |
| must-test and has a screen | any | waits `MUST_TEST_SCREEN` |
| any | `FAIL` | waits `FAILED` |
| `RETEST`, the failure checked `SCREEN` | `PASS` with `API_ONLY` | waits `SCREEN_RETEST` |
| `RETEST` | `PASS` | record |
| a person's verdict with another result | `PASS` | waits `PERSON_VERDICT` |
| any other | `PASS`, `NOT_TESTED` | record |

**Has a screen:** false only when the issue's entry is marked `no_screen` or `evidence_only` and no result
of this run that carries it used `SCREEN`.

**Waiting now** = the newest finished run reporting on the issue has `waiting` set, and no `release_check`
of the release and issue is newer than that run's `finished_at`. A `CLEARED` row counts as an answer.

**Limits:** notes 50 000 characters, test body 10 000, title 200, observed 4 000, build 100, environment 60;
300 live tests; 50 carried checks a test; 50 assumptions, 50 deviations; 10 files a result, 100 MB each.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts`, label maps a new enum breaks |
| B1 | `backend/db/migrations/V30__runbooks.sql`; scaffolded `Runbook*.cs`, `ReleaseCheck*.cs`, `ReleasePackEntry*.cs`, `UploadLink*.cs`; `AttachmentOwner.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where changed views are built; the ERD |
| Q1 | `backend/tests/Tcms.Acceptance.045Q1/` (`RunbookTests.cs`, `RunbookAccessTests.cs`, `QSuiteSetup.cs`, helpers named `Runbook…`) |
| B2 | `Releases/Runbooks/`; `Releases/Packs/` (`noScreen` in save, read and material; `runbook` in material); `tests/Tcms.Tracker.UnitTests/Releases/Runbooks/` |
| Q2 | `backend/tests/Tcms.Acceptance.045Q2/` (`RunTests.cs`, `RunAccessTests.cs`, `QSuiteSetup.cs`, helpers named `RunStart…`) |
| B3 | `Releases/Runs/RunService.cs`, `RunReader.cs`, `RunEndpoints.cs`; `Attachments/RunFiles.cs`, `UploadLinkService.cs`, `UploadLinkRedeemer.cs`, `UploadLinkEndpoints.cs`; `ApiTokenPrincipal.cs` and where it is built; the close path |
| Q3 | `backend/tests/Tcms.Acceptance.045Q3/` (`RunFinishTests.cs`, `QSuiteSetup.cs`, helpers named `RunFin…`) |
| B4 | `Releases/Runs/RunOutcomeRules.cs`, `RunRecordingRules.cs`, `RunFinishService.cs`, `RunEndpoints.cs`; `Releases/TestVerdictService.cs`; `tests/Tcms.Tracker.UnitTests/Releases/Runs/` |
| Q4 | `backend/tests/Tcms.Acceptance.045Q4/` (`RunReadTests.cs`, `QSuiteSetup.cs`, helpers named `RunRd…`) |
| Q5 | `frontend/src/features/releases/RunbookJourneys.test.tsx` |
| Q6 | `packages/cli/src/runbook.acceptance.test.ts`, `packages/mcp/src/runbook.acceptance.test.ts` |
| B5 | `Releases/ReleaseContentsReader.cs`, `Releases/Packs/PackService.cs`, `PackPromptBuilder.cs`, `DefaultTestProcedure.md`; `Issues/IssueViews.cs`, `Agent/AgentContextService.cs`; `Tcms.Assist/Jobs/WritePack.md` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| E1 | `backend/evals/pack-write/`, `Tcms.Assist/Jobs/WritePack.md` (wording only) |
| FE1 | `api/queries/runs.ts` (new), `keys.ts`, `index.ts`; `features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `RunMarks.tsx` (new), `VerdictDrawer.tsx`, `PackView.tsx`, `PackEntryCard.tsx`; `lib/labels.ts` |
| FE2 | `api/queries/runbooks.ts` (new), `runs.ts`; `features/releases/RunPage.tsx` (new); `features/runbooks/` (new); `src/app/router.tsx`, `app/nav.ts`; the issue page's Testing section |
| G1 | the fold: Q1–Q4's `.cs` files move to `backend/tests/Tcms.IntegrationTests/Acceptance/Runbooks/`, the four projects are deleted; fixes the whole set finds |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running for a task that
runs a backend Q project or `Tcms.IntegrationTests`. No gate reaches a model vendor. `packages/client` is
built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

**Every task gates its own work** (plan format §5): it builds what it touched and runs the tests it wrote
itself, filtered, the acceptance tests bound to its deliverable (turned green) and the static checks over
its files. Never the tests of a task above it, a coverage measurement, the smoke suite, another plan's
tests or an unfiltered suite: those are G1's, once. No task starts the app, drives a browser or calls an
endpoint by hand.

```bash
# A backend Q task (Q1–Q4): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.045Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.045Q<n> --no-build --list-tests

# A backend implementation task (B2–B5): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests --filter "<its own test classes>"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.045Q<n>                                 # needs Docker
dotnet test tests/Tcms.ArchitectureTests                                  # static: module references

# The web Q task (Q5): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/RunbookJourneys.test.tsx)
# A web implementation task (FE1, FE2): build, lint, its own component tests, its Q5 tests by name
(cd frontend && npm run build && npm run lint && npx vitest run <its own test files> && npx vitest run src/features/releases/RunbookJourneys.test.tsx -t "<its Q5 names>")

# The packages Q task (Q6) lists; T1 builds, lints and runs its own tests and Q6's files
(cd packages && npm ci && npm run build && npx vitest list --root cli src/runbook.acceptance.test.ts && npx vitest list --root mcp src/runbook.acceptance.test.ts)
```

**Coverage floor.** ≥ 80% of branches over the plan's code, measured once, in G1 (its commands are
there). A task designs its unit tests branch by branch against that floor and measures nothing.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green, and
nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance tests beside
the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web and the CLI have met
the contract's fetch doubles and never the server, and coverage has not been measured. After B1 the schema
is new, the fifteen operations answer `501` and the new response members are empty. After B2 runbooks can be
written and read through the API. After B3 runs start and take results. After B4 they finish and record.
After B5 the pack, release page data, issue page data and prompt carry them. No screen changes until FE1.

## Decisions

**D1 — Plans 036–044 are prerequisites.** This feature builds on the cut, the verdicts and the sheets they
build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 044 is not built` when
`backend/db/migrations/V*__release_packs.sql` is missing. Cost: the queue runs them first.

**D2 — Migration `V30`, additive.** `V29` is plan 044's. Cost: none.

**D3 — No browser e2e suite.** As plans 036–044: RTL journey tests ~~and a walk in G1~~ → superseded 2026-12-22 by D10 and D11: J1–J4 are Q5's RTL journey tests, and nobody walks them. Cost: ~~a route or upload fault shows only in the walk~~ → superseded 2026-12-22 by D10: a route or upload fault shows only in the tests' fetch doubles and the whole set.

**D4 — The server applies the recording rules at finish.** The alternative, assistants calling
`recordTestVerdict`, would make the waiting rule a sentence in a prompt. Cost: one more service that writes
verdicts, so B4 routes it through `TestVerdictService`, never a second insert path.

**D5 — One run endpoint per step, not one upload of a whole report.** A report that dies halfway keeps what
was run. Cost: more calls.

**D6 — Acceptance tests are split across tasks** (~~two: Q1 runbooks, Q2 runs~~ → superseded 2026-12-22 by D10: six, Q1 runbooks, Q2 starting a run and files, Q3 finishing, Q4 reads, Q5 web, Q6 packages): 23 criteria do not fit one
session.

**D7 — Runs after 044 (2026-12-21).** D1 stands: a run starts from 044's sheet and fills 043's verdicts. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plans 047 and 048 (and 050, if it is still going), each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D8). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D8 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 045 start`: it records this plan's own diff as `refs/plan-queue/045/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 045 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D10: no compose stack is used any more, so G1 never takes the stack lock; its test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 045 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D9 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D10: TD2 blocks nothing, and a Q task waits for TD1 and the contract and stubs only. Cost: none.

**D13 — The migration is `V40__runbooks.sql` (2026-12-23, TD1).** D2 and the spec say `V30`, after `V29`; `master` now holds `V36__release_cut.sql` (`release_area`), `V38__release_testing.sql` (`release_check`) and `V39__release_packs.sql` (`release_pack_entry`), and DbUp runs in number order, so on a fresh database `V30` would alter tables that do not exist yet. B1 takes `V40`. Cost: §2's name and the spec's `V30` are history.

**D14 — Owners for what no task named (2026-12-23, TD1).** `RunbookTest.changedSinceYourRun` and `lastResult` and `RunbookSummary.lastRunAt` need runs, but B2 builds the runbook reads before runs exist and B3's deliverable lists none of them: B3 builds them, Q2 asserts them (`TP-033`). AC17 is bound to Q2, which runs before finish exists: Q3 also asserts that finish refuses CI, the in-app assistant, the server agent and another person (`TP-057`). Cost: B3 and Q3 are slightly larger.

**D15 — A later "not tested" does not end a wait (2026-12-23, TD1).** §2's "Waiting now" reads the newest finished run that reported on the issue, so a newer not-tested run over an issue with a verdict (recording row 3, no `waiting`) would clear a `PERSON_VERDICT` or `SCREEN_RETEST` wait. The spec ("until somebody records or clears a verdict on it after the run finished, or a newer finished run passes or fails it") and the contract's `RunIssue.resolved` say it stands. Built to the spec: B4 and B5 keep such a wait (`TP-064`, `TP-086`). Cost: §2's one-row definition needs one more case.

**D16 — `runEvidence` is a member of `TestVerdict` (2026-12-23, C1).** The spec gives it to issue detail `verdicts[]` and the agent context's `failedVerdict` only. Built: one schema, required and nullable, so `listTestVerdicts` has the member too and answers null there. A separate `IssueVerdict` schema would redden plan 043's read-only package tests, which serve `testVerdict()` as an issue's verdict. 043's `TestingJourneys.test.tsx` also builds a summary by spreading a whole verdict, so both `testVerdictSummary` factories drop `runEvidence`. Cost: the history rows carry one always-null member.

**D17 — "Already reads this result" is the issue's test state (2026-12-23, TD2).** §2's recording row 2 can be read as "the latest verdict's result equals the outcome", under which a re-test that fails again meets the old `FAIL`, records nothing and waits for nothing; or as what the issue reads, where **Ready to re-test** is not Failed, so the new failure waits `FAILED`. The cases follow the second (the spec's "reads", plan 043's states): `TC-RB-035`. Cost: B4's row 2 takes the test state, not only the latest result.

**D18 — Q6's tests fix the command and tool inputs (2026-12-23, Q6).** The spec and §2 name the commands, tools, views and actions, not their flags or inputs, and a test has to pass some. CLI, all under `release`: `runbook STACK [VERSION] --area A`; `runbook-save STACK VERSION --area A` with `--notes-file F [--replaces REV]` or `--test-file F [--test TEST_ID]` (F is a `RunbookTestInput` as JSON, its `replaces` inside; `--test` updates, without it adds); `run-start STACK VERSION --area A [--part n] --build B --environment E [--assistant NAME]`; `run-result STACK VERSION RUN_ID TEST_ID --outcome PASSED|FAILED|NOT_RUN [--checked SCREEN|API_ONLY] --observed TEXT [--file PATH]...`; `run-finish STACK VERSION RUN_ID --file F` (F is a `RunFinish` as JSON); `runs STACK VERSION --area A [--part n]`; `pack-save … --no-screen`. MCP: inputs are the contract's member names beside `release` (the release's id), `area`, `part`, `runId` and `testId`; `upload-link` takes `filename` and `contentType` alone. `--file` follows `issue comment` on `run-result` and `case propose` on `run-finish`. Cost: one flag reads two ways in one family.

**D19 — The web's runbook-run hooks are `api/queries/runbookRuns.ts` (2026-12-23, FE1).** §3 lists `api/queries/runs.ts` as new, for FE1 and FE2; that file exists and holds the test repository's runs. Built: a file of its own, and FE2's run writes go there too. Cost: none.

**D20 — The user guide's lines go to G1 (2026-12-23, T1).** Both `guideCopies.test.ts` compare the registries with `frontend/src/features/help/sections.tsx`. The task's files are the packages and the surface spec, it says the web app is not T1's, and FE tasks own that tree; leaving the guide stale reddens two tests until G1. Built as plan 044 D19: not edited, the lines named in G1's prompt.

**D21 — `tcms_read_runbook` has a raised result ceiling (2026-12-23, T1).** A runbook is one unpaged answer of up to 10 000 characters a test; at the default ceiling a cut answer loses tests that are then not run. The surface spec's budget rule raises it only where truncation misleads. Set to 200 000, as `tcms_read_pack`; the pins in `reads.test.ts` and `server.test.ts` name it.

**D22 — What T1 added beyond its bullets (2026-12-23, T1).** `tcms_write_pack` takes `noScreen` too: the writing job reaches the sheet only through it, and B5's `WritePack.md` is to set the mark. A test file, a run finish or an action with a member the contract does not have, and `replaces` without a test id (or the reverse), are refused before anything is sent, not left to the server: a dropped member would clear what it named. `release pack` prints each check's `checkId` (a test's `carries` needs it), and the issue reads print `runEvidence`. 403 `assistant-not-allowed` and 409 `runbook-changed` / `run-finished` have their own sentences in `client/src/core/refusal.ts`.

**D23 — What Q1's tests fix where the spec and the contract say nothing (2026-12-23, Q1).** B2 builds to them. (a) A notes or test revision's `id` in the history is the `revisionId` that save answered, and every save adds one, a retire and a restore included. (b) `runbook.saved` has the acting person as its actor; the first save of each of two areas leaves two rows, and a refused call leaves none. (c) A foreign `stackId` is `400` filed under `stackId`; a `caseKeys` entry or `issueKey` that is none of the project's is `400` with some field error, its name free. (d) A carry sent with `checkId` and `checkText` reads back as sent and in order, with no sheet entry behind it. (e) Two first tests added at once to one area both answer `201`. (f) On all six operations a CI credential gets `403`; another company's caller and one with no grant get `404`, writes included. Cost: B2 may not refuse a `checkId` it cannot find on a sheet.

**D24 — `assistant` on a run is what the start sent (2026-12-23, Q2).** The spec's `## Data model` and `V40`'s column comment read `runbook_run.assistant` as "the connection's name", NULL for a session; the contract takes `RunStart.assistant`, "The assistant's name", and `TC-RB-055` expects `Claude Code`. `TP-019` follows the contract and the case: a token named `nora-bot` that sends `Claude Code` reads `Claude Code`. What a start without the member reads is not asserted. Cost: B3 stores the member; if the connection's name should win, `TP-019` stays red until G1.

**D25 — What B2 settled where the spec and the contract say nothing (2026-12-23, B2).** (a) A carried check with `checkText` and no `checkId` is refused `400`; the other reading stores it as the whole issue, which would claim more than was sent. (b) `listRunbooks` leaves out the runbook of a retired area, and `getRunbook` on that area is `404`; the other reading of "one entry per area with a runbook" lists it, where no area name is left to show. (c) The material's `runbook` leaves out another stack's tests as well as retired ones. (d) A read leaves out the carry of a deleted issue and the key of a deleted test case (history rows keep the carry), so that saving what was read, retiring included, is not refused. (e) Two limits the contract lacks: `checkId` 64 characters, `checkText` 20 000. Cost: each is a small change if the spec owner reads it the other way.

**D26 — Where the web differs from `## Experience` (2026-12-23, FE2).** (a) Runbook notes and test text are typed in a plain Markdown textarea, not `MarkdownEditor.tsx`: the editor uploads drafts and no runbook write claims one, so a pasted file would be swept and read "File removed". (b) The web adds a carried issue as a whole only: a check line's id is the server's, read from a sheet; lines a test already carries are shown, kept and removable. (c) **Runs (n)** links to the part's What to check page, which lists its runs (there is no runs screen), and **Run n running** stays text, as the release's contents carry no id for it. (d) The drawer's **From run n** link leaves the page, and a verdict being typed there is lost without a warning. Cost: a test is pointed at a check line by an assistant or the CLI.

**D27 — What B3 settled where the spec and the contract say nothing (2026-12-23, B3).** (a) A report is judged starter first, then release state, then run state; the other reading checks the release first, which tells a non-starter of a closed release `release-frozen` rather than `403`. (b) `changedSinceYourRun` is "the test's current text was saved after the caller last started a run of this area", any release and whatever became of the run; the other reading compares the revisions that run ran, which says nothing of a test it did not report. (c) `lastResult` is the test's newest result by anybody. (d) A `draftIds` entry already on the result is `409 not-your-draft`, as any id that is no draft; a client that retries a report sends it without them. (e) Removing a file of a closed release is `422 release-frozen` to anybody who can see the project, before the permission is judged, as a verdict's file is. Cost: each is a small change if the spec owner reads it the other way.

**D28 — A part that has runs stays listed (2026-12-23, B3).** The contract makes "an area with no issues in it" a `404` on `listRunbookRuns`; a close carries what did not pass out of the release, so an area could lose all its issues and its runs would become unlistable, against "a release in any state". Built: runs found answer the list; with none, the release needs a release area for the part (or part 1 of an unsplit area with issues), else `404`. `startRunbookRun` keeps the contract's reading. Cost: the list answers where the letter of the contract says `404`.

## Answered questions (2026-12-20)

**O1 — Which of a run's results count as the verdict at once: the run records passed and not tested;
every failure and every must-test issue with a screen waits for the tester.**

## Open questions

None.

## Go-live checks

The owner's, after G1; none blocks the queue.

- Run the evaluation against the vendor: `cd backend/evals/pack-write && npx promptfoo eval`.
- On the first real release, paste one area's prompt into an assistant and read what it wrote: the runbook,
  the run record, what was recorded and what waits. No automated test drives a real assistant.
- Move an existing area's runbook from files into the product by pasting its tests, if wanted: there is no
  importer.

**D10 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stubs) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (B3's tests), then B3 beside Q3 (B4's tests), then B4 beside Q4 (B5's tests), then B5. Q5 (the web journeys) and Q6 (the package tests) are written beside B3 and B4; T1 follows Q6 and FE1 follows Q5. A Q task depends on TD1 and on the contract and stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Each backend Q task writes a compile unit of its own, `backend/tests/Tcms.Acceptance.045Q<n>/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.Runbooks`, keeps its helpers inside the project under a prefix of its own (`Runbook…`, `RunStart…`, `RunFin…`, `RunRd…`) and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2 to B5 run their own Q project first and repair its wiring only, naming each repair in `As built`. G1 folds the four projects into `Tcms.IntegrationTests/Acceptance/Runbooks/` (a move, no assertion changes; shims and projects deleted) before the whole set. The old Q1 kept its id and is narrowed to B2's tests, the old Q2 to B3's; every criterion is bound to a Q, and a criterion is split only by which task builds the behaviour: Q1 holds AC1–AC3, AC19, AC22 and AC23's runbook half; Q2 holds AC5, AC6's who, release, part, build, environment, results and files, AC7's files, AC17, AC18's refusals on an open or closed release and the abandoning at close, and AC23's run half; Q3 holds AC6's assumptions, deviations and what was left behind, AC9–AC13, AC14's verdict that names its run, AC15's second run keeping the first and a later "not tested" never replacing a verdict, AC16, and AC18's finished run that cannot change; Q4 holds AC4 (the prompt's three shapes, once held by B5's unit tests), AC7's display under every issue the test carries, AC8, AC14's marks, waiting reasons, counts and filter on the reads, AC15's newest finished run per issue, and AC21; Q5 holds J1–J4 and AC14's page (count, filter in the URL, the drawer naming the run); Q6 holds AC20 and AC7's upload paths. AC20's tool surface and AC7's upload paths moved from T1's own tests to Q6, and AC4 from a B5 unit test to Q4. No task checks anything by hand: no walk of J1–J4, no `docker compose`, no `seed-demo-data`, no telemetry smoke, no endpoint called by hand, and the stack lock (`scripts/plan-integrate.sh 045 lock`) is unused. A telemetry signal is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests; coverage is measured once, in G1. Cost: a Q task writes against a stub it cannot run, so a wrong path or fixture is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; four Q projects mean a fold step and a possible helper-name clash in G1 (the prefixes above avoid it); six criteria are split across Q tasks, so TD1 binds one scenario to each half; no journey is ever driven against the real server.

**D11 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q5 writes every `fe` task's journeys (J1–J4 and AC14's page half) in one file, `RunbookJourneys.test.tsx`, drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend tasks only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 and FE2 no longer write journey tests: they turn Q5's green (FE1 J1 and AC14, FE2 J2, J3, J4) and write their own component tests. Q6 does the same for `packages/` and never runs beside T1. Cost: Q5 is written before any screen exists, so a test naming a control is wired to the spec's `## Experience`, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D12 — Client tasks bind to the contract, not to the server (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint: T1 was behind B5 and FE1 behind B5 and E1, and each shares no file and no build tree with the `be` tasks. T1 and FE1 now start once their Q task (Q6, Q5) has landed and run beside B4 and B5. E1 waits for B5 only (they share `WritePack.md`); its old "order only" edge on T1 and FE1's on E1 are dropped. G1 waits for B5, T1, E1 and FE2. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

## 5. Tasks

### C1 — the contract: runbooks, runs, the marks on every read

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`; both TypeScript copies are
regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~140k. Floor 25k; spec `## API surface`, `## Error handling` 14k; the release, pack, verdict and
upload-link parts of `openapi.yaml` ~35k; both fixture factories' release parts ~15k. Changes 30k; test and
build output 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`,
`(cd frontend && npm ci && npm run build && npx vitest run src/features/releases)`.

- First: without `backend/db/migrations/V*__release_packs.sql`, stop (D1).
- Fifteen operations, the shared schemas, and the changed ones (`runId` on the verdict input; `runId`,
  `runNumber`, `byRun` on verdicts; `run` on `ReleaseIssue`; `waitingCount`; `runCount`, `running` on
  `ReleaseArea`; `noScreen`, `checks`, `run`, `runbook` on the pack shapes; `runEvidence` on issue verdicts
  and `failedVerdict`).
- Every new schema and inline object has its `required` array; nullable response members are required and
  nullable; `?` request members are not required.
- Each operation's description names its permission, whether it is tester-only or person-only, and its
  problem types.
- `npm run gen:api` in `frontend/` and `packages/client/`.
- **Not in C1:** server code (B1–B5), tools (T1), screens (FE1, FE2), the acceptance tests (Q1–Q6).
- **As built (2026-12-23):** `docs/specs/openapi.yaml` carries the fifteen operations (`listRunbooks` :12927 to `createProjectUploadLink` :13467), 33 new schemas and the changed ones; both TypeScript copies regenerated. Where the spec was silent: `setRunbookNotes` answers `RunbookNotes`, add and update answer `RunbookTest`; `updateRunbookTest` takes the **whole test** (absent `carries`/`caseKeys` empty, `stackId` none, `everyRun`/`retired` false); a save sends `CarriedCheckInput` (only `issueKey` required); `ReleaseArea.running` is a boolean, the running run being number `runCount`; `listRunbookRuns` requires `part` and answers in any release state; `RunFinishIssue.result` absent reads `NOT_TESTED`; `confirmRunAssumption` takes `RunAssumptionInput` and declares `422 release-frozen`; a closed release wins over `run-finished`. New named enums `RunResultOutcome`, `RunSurface`, `RunIssueResult`, `RunWaitingReason`, `RunbookRunStatus`. Also written: 33 aliases in `frontend/src/api/types.ts`, a factory per new non-enum schema in both `fixtures.ts`. Both `contractBodies.ts` and `lib/labels.ts` untouched (no new member on an existing enum). `runEvidence`: D16. Gate green: client 3 files / 13 tests; `npm run build` in `frontend/`, then 27 files / 432 tests. Also green: `npm run build` and lint in `packages/`, frontend lint, the CLI and MCP `release*` tests (76, 67). `Tcms.ContractGen.Tests` is red until B1, 2 of 23 (`Should_MatchTheCommittedFile…`, `Should_DeclareOneTypePerComponentSchema…`); so are 2 of 12 `ContractConventionTests` (`Should_HaveAGeneratedModel…`, `Should_NameTheSameMembers…`), its source-text rules passing. A scratch generation compiles and removes or renames no existing C# type. Unverified: no server answers these operations yet. Not committed: the queue commits.

### B1 — V30, scaffolded entities, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `V30__runbooks.sql` creates the spec's `## Data model` and applies after `V29`; the seven
new tables are forced-RLS, pass `SchemaConventionTests` and refuse a second running run of one part (a test
in `Schema/`); the C# models are regenerated; the fifteen operations answer `501`; new response members
serve zero, empty or null; the build is green.
**Depends on:** C1.
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k; spec `## Data model` 8k;
plans 043 and 044's migrations, `tools/scaffold.sh`, `tools/Tcms.ContractGen`, the stub table ~25k. SQL 8k,
scaffold output 15k, compile fixes 12k; test output 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

- First: without `V*__release_packs.sql`, stop (D1).
- Entities through `tools/scaffold.sh`, never by hand. `docs/specs/2026-07-30-tcms-erd.md` gains the tables.
- `AttachmentOwner.RunResult` and the widened check, held equal by the existing test.
- **Not in B1:** behaviour (B2–B5), the acceptance tests (Q1–Q4).
- **As built (2026-12-23):** `backend/db/migrations/V40__runbooks.sql` (D13): the seven tables (`:13`–`:221`), `release_check.run_id`/`by_run`, `release_pack_entry.no_screen`, `RUN_RESULT`, a nullable `upload_link.issue_id`. Where the spec was silent: `runbook.notes_revision_id` and `runbook_test.revision_id` have no FK (the revision points back; EF could not insert the pair in one save); the FKs on `test_id`, `revision_id`, `run_id` and `check_id` of results, run issues and `release_check` have no `ON DELETE` action; `runbook_run_assumption.issue_id` is `SET NULL`; `finished_at` is required for `FINISHED` and not refused otherwise; `answer` has no limit. Entities scaffolded (no behaviour partials yet); `AttachmentOwner.RunResult`; `ContractModels.g.cs` regenerated; ERD §7c point 10. The fifteen operations are stubbed by `ContractStubEndpoints` (no endpoint file maps one, so `ContractStubEndpointsTests.cs` needed no change). New members serve placeholders: `ReleaseCheckViews.cs:49`, `:57`; `ReleaseContentsReader.cs:133`, `:160`, `:183`, `:227`; `ReleaseAreaService.cs:131`; `Packs/PackReader.cs:76`, `:84`, `:107`; `Packs/PackMaterialReader.cs:96`, `:113`. Tests: new `Schema/RunbookSchemaTests.cs` (second running run of a part refused, and the other constraints); the table lists, the policy count (119 → 126), the owner case and the unit tests' positional constructors updated, no assertion weakened. Gate green: ContractGen writes no diff; build 0 warnings; format clean; `ContractGen.Tests` 23; `Server.UnitTests` (filtered, plus `TcmsModel`) 6; `ArchitectureTests` 157; `~.Schema.` 165. Also `Tracker.UnitTests` 1541, `AttachmentOwner` 12. `Tcms.ContractTests` is 44 of 47: the three reds (`Should_NameTheSameMembers…`, `Should_ServeTheOperation…`, `Should_AccountForEveryOperation…`) name the operations still without a handler, and stay until B2–B4 serve them. Unverified: no test calls one of the fifteen operations. Not committed: the queue commits.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/045-runbooks-and-runs.md` has a `TP-` scenario for each of AC1–AC23, each
bound to its executor, the harness looked up from the repo, and Definition of Ready and Done.
**Depends on:** none (D9).
**Budget:** ~90k. Floor 25k; `qa-dotnet` skills 12k; spec `## Acceptance criteria`, `## Testing`,
`## API surface` 18k; `Harness/`, two acceptance folders 12k; writes 14k; read-back 6k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- Executors (D10, D11): Q1 takes AC1–AC3, AC19, AC22 and AC23's runbook half; Q2 AC5, AC6's start and
  results, AC7's files, AC17, AC18's start and close, and AC23's run half; Q3 AC6's finish members, AC9–AC13,
  AC14's verdict, AC15's keeps, AC16 and AC18's finished run; Q4 AC4, AC7's display, AC8, AC14's marks,
  AC15's newest run and AC21; Q5 J1–J4 and AC14's page; Q6 AC20 and AC7's upload paths.
- The two rule tables of §2 get their own rows, one per table row.
- **Not in TD1:** cases (TD2) and tests.
- **As built (2026-12-23):** `docs/test-plans/045-runbooks-and-runs.md`, 102 rows (`TP-001`–`TP-102`), AC1–AC23 and J1–J4 traced (§10.1), the two tables one row each (§10.3), the spec's error table (§10.4), Ready and Done (§11), 13 open questions (§12). Tests each Q list shows: Q1 9, Q2 19, Q3 24, Q4 9, Q5 5, Q6 12. Found: D13 (migration number), D14 (members and a refusal with no owner), D15 (when a wait ends). Existing tests B5 will turn red: `backend/tests/Tcms.IntegrationTests/Acceptance/Packs/PromptTests.cs:33`, `:75`, `:121`. The contract was read while C1 was still writing it. Nothing was run (no gate).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/045-runbooks-and-runs.md` holds a case for every one of AC1–AC23 and a
journey case for J1–J4, each citing the spec's `AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1. It blocks nothing (D10).
**Budget:** ~100k. Floor 25k; `qa-dotnet` skills 12k; TD1 8k; spec `## Architecture`, `## Error handling`,
`## Acceptance criteria`, `## Experience` 22k; writes 22k; read-back 8k.
**Gate: none** — a suite of documents.

- Worked examples: every row of the outcome and recording tables; the check-line names of five lines that
  differ only in marker, case and closing punctuation and two that differ in words.
- **Not in TD2:** automation.
- **As built (2026-12-23):** `docs/test-cases/045-runbooks-and-runs.md`, 85 cases (`TC-RB-001`–`085`; P1 68, P2 14, P3 3), and its basis `045-runbooks-and-runs-basis.md` (conditions, §8, open questions Q-1–Q-14). AC1–AC23, J1–J4 and `TP-001`–`TP-102` are traced by matrices generated from the Source column; `TP-096` (G1) and `TP-101` (`toolScopes.test.ts`) have no case. Literals for the Q tasks: W-CL (`checkId`s, computed once with `shasum -a 256`; the five variant lines are `fd8f3dcd8c2aaf51`), W-RUN1, W-O, W-R, W-HS, W-W, W-RA, W-P (prompt substrings), W-L. Found: D17; open for the spec owner: a failure that still waits is carried or refused by nothing at close (Q-10, `TC-RB-072`), the contract's `resolved` and the spec disagree once a later pass waits beside a failure (Q-13), `failedRun` with two waiting failures (Q-14). Nothing was run (no gate).

### Q1 — API acceptance tests: runbooks

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.045Q1/` (a temporary project, D10) holds tests in the
namespace `Tcms.IntegrationTests.Acceptance.Runbooks` for AC1–AC3, AC19, AC22 and AC23's runbook half, in
`RunbookTests.cs` and `RunbookAccessTests.cs`, at least one per criterion, each citing `AC<k>` and `TP-`.
They build and list; none is run and none asserts `501` or the not-implemented slug.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~100k. Floor 25k; `qa-dotnet` skills 16k; TD1's rows 6k (TD2's examples 6k more if landed); spec
`## API surface` 8k; `Harness/`, `Acceptance/Packs/` as patterns ~22k; project, shim and two classes 12k;
read-back 6k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.045Q1 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.045Q1 --no-build --list-tests`; the list shows every test of the
deliverable. It runs none.

- The project is as `docs/specs/parallel-work-rules.md` says: references
  `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, one `QSuiteSetup` (`[SetUpFixture]` calling
  `new SuiteSetup().StartAsync()` and `StopAsync()`), helpers inside the project named `Runbook…`, not in
  `Tcms.slnx`, nothing written under `Harness/`. If the harness has no build output yet, build
  `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- A scripted token plays the assistant; no model is called.
- AC22 is asserted on `getPackMaterial`'s `runbook` member, which B2 builds.
- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** runs (Q2, Q3), the reads of B5 (Q4), UI (Q5), package tests (Q6), fixing anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.045Q1/`, 9 tests: `RunbookTests.cs` 8 (TP-006–012, TP-014) and `RunbookAccessTests.cs` 1 (TP-013), each with `Category("AC<k>")` and `Category("TP-…")`. Base `RunbookAcceptanceTest : PackEntryTest`; `RunbookClient`, `RunbookBodies`, `RunbookCheck` (`checkId`s are W-CL's K1 and K2), `RunbookSweep`, `RunbookRepositoryProbe` (the case and test run of TP-011 are written by SQL, as the harness does), `QSuiteSetup`; `IsTestProject` set, not in `Tcms.slnx`, nothing under `Harness/`. What the tests fix beyond the contract: D23. Gate green: `dotnet build tests/Tcms.Acceptance.045Q1 --no-dependencies` 0 warnings; `--list-tests` shows 9; `dotnet format` of the project clean. Unverified: none of the 9 has run, so a wiring defect is possible. Not committed: the queue commits.

### B2 — runbooks, check lines and the sheet's new parts

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** The six runbook operations work; `savePackEntry`, `getReleasePack` and `getPackMaterial`
carry `noScreen`, and the material carries the area's runbook; `CheckLines` passes its unit tests; Q1's
tests pass.
**Depends on:** Q1 (the tests it turns green), B1.
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` "The runbook", "The trace",
`## Data model`, `## API surface` 12k; `Releases/Packs/` ~25k; Q1's classes ~12k. Files 20k, tests 8k;
read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runbooks|FullyQualifiedName~NoScreen"`,
`dotnet test tests/Tcms.Acceptance.045Q1`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q1: wiring repairs only, each named in `As built`.
- The runbook row is created by the first save; `next_test_number` is taken under its row lock.
- Every save writes a revision; `replaces` mismatched is `409 runbook-changed`.
- `noScreen` follows the sheet's held rule; absent in the input keeps it.
- Design its unit tests branch by branch (the floor is measured in G1). The span `tracker.runbook.save` is
  named in `As built`, asserted by a test where one exists, else listed in `Status:` as built but unverified.
- **Not in B2:** runs (B3, B4), `checks` on the pack read (B5).
- **As built (2026-12-23):** the six operations are served by `Releases/Runbooks/` (`RunbookEndpoints.cs`, mapped at `TcmsApp.cs:199`; `RunbookService`, `RunbookReader`, `RunbookRules`, `RunbookOutcome`, `CheckLines`, `RevisionColumns`), with `Runbook*.Behaviour.cs`, `ProblemResults.RunbookChanged()` and `ReleaseFacts.LiveCaseKeysAsync`. `noScreen`: `PackReader.cs:107`, `PackMaterialReader.cs:103`; the material's `runbook`: `PackMaterialReader.cs:88`. A save locks the runbook row (`FOR NO KEY UPDATE`); the first one inserts it with `ON CONFLICT DO NOTHING`. Audit `runbook.saved` (target `runbook`; `revisionId`, `testKey`). Signals: span `tracker.runbook.save` (`operation` = `notes`, `add`, `update`; outcome) and one Information log per save. A `checkText` sent without its `checkId` is `400` at `carries[i].checkId` (OQ12, D25). Placeholders for B3 (D14): `RunbookReader.cs:41` `lastRunAt` null, `:167` `changedSinceYourRun` false, `:171` `lastResult` null. `CheckLines.Read(body)` has no caller until B4 and B5; it takes `## Check` and `**Check**` headings. Gate green on the final code: build 0 warnings; `format --verify-no-changes` exit 0; `Tracker.UnitTests` filtered 96 passed; `Acceptance.045Q1` 9 passed, first run, no wiring repair; `ArchitectureTests` 157 passed. Five deliberate breaks reddened 21 of the unit tests, then were reverted. **Built and unverified:** no test asserts the span; `noScreen` through `savePackEntry`, `getReleasePack` and `getPackMaterial` is unit-tested at the entry, the input and the wire mapping and never against a server; no test reaches the 300-test limit; the 044 unit tests whose call sites gained the argument (`PackInputTests`, `PackShapeTests`, `PackWriteRequestsTests`) were compiled, not run; `Tcms.ContractTests` was not run. Coverage is G1's. Not committed: the queue commits.

### Q2 — API acceptance tests: starting a run, results and files

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.045Q2/` holds tests in the namespace
`Tcms.IntegrationTests.Acceptance.Runbooks` in `RunTests.cs` and `RunAccessTests.cs`: AC5; AC6's who, release,
part, build, environment, results and files; AC7's files (up to 100 MB, who may remove one, read-only once the
release is closed); AC17 (one test per credential: a session, an assistant token, the in-app assistant's, the
server agent's, a CI token); AC18's refusals on an open or closed release and the abandoning at close; and
AC23's run half. Each cites `AC<k>` and `TP-`. They build and list; none is run and none asserts `501`.
**Depends on:** TD1, B1.
**Budget:** ~120k. Floor 25k; `qa-dotnet` skills 16k; TD1's rows 8k; spec `## Architecture`, `## API surface`,
`## Error handling` 14k; `Harness/`, `Acceptance/Testing/`, `Acceptance/Packs/` ~24k; project, shim and two
classes 16k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.045Q2 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.045Q2 --no-build --list-tests`; the list shows every test of the
deliverable. It runs none.

- Project as Q1's, helpers named `RunStart…`.
- A release is cut through `cutRelease`, and every run is started through the API: cut, sheet entry, run.
- Nothing here finishes a run (Q3): a result is saved and read, never finished.
- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** finish, outcomes and recording (Q3), the page and pack reads (Q4), UI, packages, fixing
  anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.045Q2/`, 19 tests: `RunTests.cs` (13, TP-015–024, TP-030, TP-031, TP-033), `RunAccessTests.cs` with `RunAccessTests` (5, AC17, TP-025–029, on `PackWriteTest`) and `RunIsolationTests` (TP-032, on `PackEntryTest`); helpers `RunStartClient`, `RunStartBodies`, `RunStartSweep`, `RunStartTest`, `RunStartAiTest`. TD2's Nora is a second Member seeded per test (in AC17's class she is `Milo`, the other Member `Bo`). `TC-RB-038`'s `runCount` and `running` are not asserted: B5 fills them and Q4's `TP-063` reads them. D24. Gate green: `dotnet build tests/Tcms.Acceptance.045Q2 --no-dependencies` 0 warnings, 0 errors; `--list-tests` 19; `dotnet format` on the project clean. Built and unverified: none of the 19 has run. Not committed: the queue commits.

### B3 — runs: start, results, files

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `startRunbookRun`, `saveRunResult`, `getRunbookRun`, `listRunbookRuns`, `getRunFile`,
`removeRunFile` and `createProjectUploadLink` work; closing a release abandons its running runs; Q2's tests
pass.
**Depends on:** Q2 (the tests it turns green), B2 (same tree and `Releases/Runbooks/`).
**Budget:** ~160k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` "The run", `## API surface`,
`## Error handling` 12k; `ReleaseAreaService.cs`, `Attachments/` (claim, upload link, redeemer, check files),
the token authentication, the close service ~40k; Q2's two classes ~14k. Files 22k, tests 6k; read-back 10k;
churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Auth.UnitTests --filter "FullyQualifiedName~Purpose"`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runs|FullyQualifiedName~RunFiles|FullyQualifiedName~UploadLink"`,
`dotnet test tests/Tcms.Acceptance.045Q2`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q2: wiring repairs only, each named in `As built`.
- Start locks the release row, refuses by state, then by owner; takes the part as `setReleaseArea` with
  `ownerId` and `started` does (call that service); abandons the part's running run.
- A result is upserted per (run, test); it records the test's current `revision_id`; `draftIds` are claimed
  to owner `RUN_RESULT`, adding to what it has.
- A project upload link stores a null `issue_id`; redeeming it checks `issue:write` on the project.
- The span `tracker.release.run.start` is named in `As built`, asserted by a test where one exists, else
  listed in `Status:` as built but unverified.
- **Not in B3:** finish (B4).
- **As built (2026-12-23):** the seven operations are served: `Releases/Runs/` (`RunService`, `RunReader`, `RunRules`, `RunEndpoints.MapRunbookRunEndpoints`, `RunbookRunOutcome`, the bodies), `Attachments/RunFiles.cs`, `UploadLinkService.IssueForProjectAsync`; problem types `assistant-not-allowed`, `run-finished`, `area-owned`, `not-a-runbook-test`. `ApiTokenPrincipal` gained a required `Purpose`, made in one place (`ApiTokenAuthenticator.PrincipalOf`). The part is taken by `ReleaseAreaService.TakeAsync` (`ReleaseAreaService.cs:51`), not by `SetAsync`, which would clear the area's name and commit on its own. A close abandons running runs at `ReleaseStepService.cs:270`. A report locks its run's row; a start locks the release row and, should the unique indexes still find two, runs once more. `getRunbookRun` reads `issues`, `assumptions` and `deviations` empty (`RunReader.cs:47-53`) until B4 writes them. D14's three fields are filled in `RunbookReader`. Audit: `release.run_started` on the release, and a removed run file writes the existing `release.file_removed`. Signals: span `tracker.release.run.start` (`RunService.cs:136`; no test asserts it), logs for a start, a report and a removed file. D27, D28. No wiring repair in Q2. Gate green: build 0 warnings, `dotnet format --verify-no-changes` clean, Auth `~Purpose` 3 passed, Tracker `~Releases.Runs|~RunFiles|~UploadLink` 100 passed, `Tcms.Acceptance.045Q2` 19 passed, architecture 157 passed; also `~RunbookRowTests` 15 passed. Q2 was run with `Storage__MinFreePercent=1`: this disk is over 95 % full, and without it 5 tests stop on `507 disk-nearly-full` before reaching the code. Built and unverified: the span and the second try. Not committed: the queue commits.

### Q3 — API acceptance tests: finishing, outcomes, what is recorded and what waits

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.045Q3/` holds tests in the namespace
`Tcms.IntegrationTests.Acceptance.Runbooks` in `RunFinishTests.cs`: AC6's assumptions, deviations and what was
left behind; AC9 (one test per row of §2's outcome table); AC10; AC11; AC12; AC13; AC14's verdict that names
its run (`recordTestVerdict` with `runId`, `422 not-the-issues-run`); AC15's second run keeping the first and a
later "not tested" never replacing a verdict; AC16; AC18's finished run that cannot change. One test per row
of §2's recording table. Each cites `AC<k>` and `TP-`. They build and list; none is run and none asserts
`501`.
**Depends on:** TD1, B1.
**Budget:** ~130k. Floor 25k; `qa-dotnet` skills 16k; TD1's rows 10k; spec `## Architecture`,
`## API surface`, `## Error handling` 18k; `Harness/`, `Acceptance/Testing/`, `Acceptance/Packs/` ~24k;
project, shim and one large class 22k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.045Q3 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.045Q3 --no-build --list-tests`; the list shows every test of the
deliverable. It runs none.

- Project as Q1's, helpers named `RunFin…`. Expected values are the literals of TD2's cases (the spec and
  §2's tables where TD2 has not landed), never computed by a copy of the rules.
- A failed outcome must leave the issue's status unchanged: assert the status, not only the verdict list.
- This file reads results through `getRunbookRun` and verdicts through the verdict endpoints only; what
  `getReleaseContents`, the pack and the issue show is Q4's.
- **Read-only from here:** B4 treats these tests as the spec and repairs wiring only.
- **Not in Q3:** the release page, pack and issue reads (Q4), UI, packages, fixing anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.045Q3/`: `RunFinishTests.cs`, 24 tests, TP-034–057;
  `RunFinAcceptanceTest` (over 044's `PackEntryTest`: the cases' `CUT` and `BOOK`), `RunFinClient`,
  `RunFinBodies`, `RunFinShop`, `RunFinSaw`, `RunFinCheck` (W-CL literals), `QSuiteSetup`. Not in `Tcms.slnx`,
  nothing under `Harness/`. Gate: build 0 warnings, `--list-tests` shows the 24; `dotnet format` over the project
  clean. **Built and unverified:** none of the 24 has been run. What the tests assume beyond the contract:
  `RunIssue.notRun` holds the check lines as written (a closing period is ignored) and the keys of tests reported
  `NOT_RUN`, never a test nobody reported (W-O row O6a lists K6 and K7 only); `note` is `no sheet` with no
  entry; `finishedAt` and `confirmedAt` come from the injected `TimeProvider`; a must-test issue's further
  failure still reads `MUST_TEST_SCREEN` (row 4 before row 5, TP-052). Where TD2 says a fresh run per row, the
  rows are successive runs of one release, ordered so each row's expected values hold; every finish and record
  is followed by moving checks, issue times and runs back a minute. W-RUN1 is staged without `csv.png` (files are
  Q2's). Every finished run of the world is Payments part 1.

### B4 — finishing: outcomes, what is recorded, what waits

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `finishRunbookRun` and `confirmRunAssumption` work and `recordTestVerdict` takes `runId`;
`RunOutcomeRules` and `RunRecordingRules` pass every row of §2's tables in unit tests; the counter counts;
Q3's tests pass.
**Depends on:** Q3 (the tests it turns green), B3 (same files: `RunService.cs`, `RunEndpoints.cs`).
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` from "The run" to "A run never
replaces a person's verdict" 8k; plan §2 6k; `TestVerdictService.cs`, `TestStateRules.cs`, plan 044's
`PackRules.cs`, `RunService.cs` ~35k; Q3's `RunFinishTests` ~14k. Files 20k, unit tables 12k; read-back 10k;
churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runs"`,
`dotnet test tests/Tcms.Acceptance.045Q3`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q3: wiring repairs only, each named in `As built`.
- Finish is one transaction: outcomes, verdicts, rows, status. A recorded verdict goes through
  `TestVerdictService` (card move, history, audit), with `by_run` true, `run_id` set and `created_by` the
  starter.
- `recordTestVerdict` with `runId`: a run of this release with a row for the issue, else
  `422 not-the-issues-run`.
- The spans `tracker.release.run.finish` and the counter `tcms.tracker.releases.run_outcomes` are named in
  `As built`, asserted by a test where one exists, else listed in `Status:` as built but unverified.
- **Not in B4:** read models (B5).

### Q4 — API acceptance tests: what every read shows, and the prompt

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.045Q4/` holds tests in the namespace
`Tcms.IntegrationTests.Acceptance.Runbooks` in `RunReadTests.cs`: AC4 (what `getPackPrompt` says for no
runbook yet, a runbook with a last run, and a stack with its own procedure); AC7's display (a result's files
show under every issue the test carries); AC8; AC14's marks (the run on a row, why it waits, `waitingCount`
and the waiting filter on `getReleaseContents` and the pack); AC15's newest finished run per issue; and AC21.
Each cites `AC<k>` and `TP-`. They build and list; none is run and none asserts `501`.
**Depends on:** TD1, B1.
**Budget:** ~110k. Floor 25k; `qa-dotnet` skills 16k; TD1's rows 8k; spec "The trace", "The prompt",
`## API surface` 12k; `Harness/`, `Acceptance/Packs/` ~20k; project, shim and one class 16k; read-back 6k;
churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.045Q4 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.045Q4 --no-build --list-tests`; the list shows every test of the
deliverable. It runs none.

- Project as Q1's, helpers named `RunRd…`.
- AC4 asserts the prompt's text for the three shapes as literals of TD2's cases, never a copy of the builder.
- **Read-only from here:** B5 treats these tests as the spec and repairs wiring only.
- **Not in Q4:** the screens (Q5), packages (Q6), fixing anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.045Q4/`: `RunReadTests.cs` with 9 tests, one per row `TP-058`–`066`, over `RunRdAcceptanceTest : PackEntryTest` (`CUT`, `BOOK`, `W-RUN1` with `csv.png`; a second Member `Nora` with her assistant, so Milo is `World.Member`). `TP-064` holds `W-W`'s nine rows as nine issues of one release, not a release per row, and leaves row h's `resolved` unasserted (Q-13). `TP-062` saves `W-CL`'s five variant lines in one entry, not one row each. Not asserted, as no literal or contract line fixes them: the last run's outcomes in the prompt (`TP-059`), `PackCheck.text`, the evidence file's `url`, whether a running run's result is a test's latest. Gate green: `dotnet build tests/Tcms.Acceptance.045Q4 --no-dependencies` 0 warnings; `--list-tests` lists the 9; `dotnet format --verify-no-changes` over the project exit 0. No test was run (B5's is the first), so the arrange code is unverified against a server. Not committed: the queue commits.

### Q5 — web journey tests: J1–J4 and the page criteria

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/releases/RunbookJourneys.test.tsx` holds 5 Vitest + RTL journey
tests, each citing its `AC<k>` or `J<n>` and its `TP-` id, titled "J1 …" (a tester clears a waiting issue:
filter, open the drawer, use the run's result, record), "J2 …" (see what was run on the run page and the
issue page), "J3 …" (correct a runbook test and survive `runbook-changed`), "J4 …" (confirm and correct a
run's assumptions) and "AC14 …" (the page's count, the waiting filter in the URL and the drawer naming the
run). They compile (`tsc -b`, lint) and list, 5 of them; none is run and none asserts a placeholder.
**Depends on:** TD1, C1 (the contract and its fixtures).
**Budget:** ~100k. Floor 25k; skill `fe-react` 8k; TD1's rows 4k; spec `## Experience`, `## Acceptance
criteria` AC14 10k; an existing page test (`ReleaseDetailPage.test.tsx`), `src/test/fixtures.ts`,
`renderingIntoAnErrorBoundary` and the router-render helper as patterns ~20k; five tests 16k; read-back 6k;
churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/RunbookJourneys.test.tsx)`;
the list shows 5 tests. It runs none.

- It runs beside backend tasks, never beside FE1 or FE2 (D11): `tsc -b` compiles the whole tree.
- Drive the screens through the app's router at their routes (the release's page, `/projects/:projectId/releases/:releaseId/runs/:runId`,
  `/projects/:projectId/runbooks/:areaId`) and the existing render helper; import no file FE1 or FE2 creates,
  so the file compiles before they exist. Fetch doubles come from `src/test/fixtures.ts` (C1 built the new
  shapes) and anchor path-keyed arms (`/^\/releases\/[^/]+$/`).
- Never build your own `QueryClient`.
- **Read-only from here:** FE1 and FE2 treat these tests as the spec and repair wiring only (a label or a
  role name they chose differently from `## Experience`).
- **Not in Q5:** component tests (FE1, FE2), package tests (Q6), the server.
- **As built (2026-12-23):** `frontend/src/features/releases/RunbookJourneys.test.tsx`, 5 tests: J1 (TP-001,
  AC11, AC14), J2 (TP-002, AC6–AC8, AC21), J3 (TP-003, AC1–AC3), J4 (TP-004, AC16), AC14 (TP-005). Staged data is
  the cases' CUT, BOOK and W-RUN1. J2 starts on the pack's route, not on the release page's **What to check**.
  Where the spec names no control or wording, the file's header lists what the tests assume (option names
  "Waiting for my check" and "Waiting", the `result` address parameter, list items or rows, the run link's name,
  the runbook's Edit and Save): FE1 and FE2 build to that list. Gate: `npm ci`, `tsc -b` and `npm run lint` clean,
  `vitest list` shows the 5. Built and unverified: none of the 5 has been run, so neither their doubles against
  `contractDoubles` nor their control lookups are proven; FE1 (J1, AC14) and FE2 (J2–J4) run them first.

### Q6 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/runbook.acceptance.test.ts` (7 tests: `release runbook` reads a runbook;
`runbook-save` saves notes and a test; `run-start` sends the start body; `run-result` uploads a file by
path; `run-finish` sends the finish body; `runs` lists runs; `pack-save --no-screen` sends `noScreen`) and
`packages/mcp/src/runbook.acceptance.test.ts` (5 tests: `tcms_read_runbook` `runbook`; `runs` and `run`;
`tcms_write_runbook` `save-notes` and `save-test`; `tcms_write_runbook_run` `start`, `result`, `finish`;
`--http` answers a project upload link and its `curl` line), each citing `AC20` or `AC7` and its `TP-` id,
through the contract's fetch doubles. They build and list, 12 of them; none is run.
**Depends on:** TD1, C1 (the contract and its fixtures).
**Budget:** ~90k. Floor 25k; skill `tooling:tool-capability-contract` 8k; TD1's rows 4k; spec `## API
surface` 8k; an existing CLI and MCP release test and `packages/client/src/test/fixtures.ts` as patterns
~16k; twelve tests 14k; read-back 5k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/runbook.acceptance.test.ts && npx vitest list --root mcp src/runbook.acceptance.test.ts)`;
the lists show 7 and 5 tests. It runs none.

- It never runs beside T1 (D11), and builds in the root script's order (`npm run build`), never
  `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates.
- **Read-only from here:** T1 treats these tests as the spec and repairs wiring only.
- **Not in Q6:** the web (Q5), the server, T1's own unit tests.
- **As built (2026-12-23):** `packages/cli/src/runbook.acceptance.test.ts` (TP-067–073) and `packages/mcp/src/runbook.acceptance.test.ts` (TP-074–078). `npm ci`, `npm run build` (it type-checks test files) and `npm run lint --workspaces` were clean; `npx vitest list` showed 7 and 5. None was run, so no stub or expected body has met the contract walker: T1's run is the first. The flags and tool inputs they pass are D18. Beyond the writes they assert what an answer holds: `run-start` prints the run's id; `run-finish` every issue key; `runs` each run's id, status, build, environment and starter; `runbook` the notes and each test's key, title and body (the ids a next command needs are not asserted in the printed text); MCP answers hold the values as served. TP-074 to TP-077 use the stdio session, TP-078 the `--http` one. A result's `paths` over stdio MCP is not covered here: T1's own tests hold it. Not in T1's gate, and likely red after it unless T1 edits it: `guideCopies.test.ts` (cli and mcp) reads `frontend/src/features/help/sections.tsx` (plan 044 D19).

### B5 — what every read shows, and the prompt that reports

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseContents` carries run marks, waiting and run counts; `getReleasePack` carries
checks with their tests and results; issue detail and agent context carry `runEvidence`; `getPackPrompt`
and `DefaultTestProcedure.md` are the spec's; `WritePack.md` sets `noScreen`. Q4's tests pass.
**Depends on:** Q4 (the tests it turns green), B4 (same files: `ReleaseContentsReader.cs`, `TestVerdictService.cs`).
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec "The trace", "The prompt", `## API surface` 9k;
`ReleaseContentsReader.cs`, `PackService.cs`, `PackPromptBuilder.cs`, `IssueViews.cs`,
`AgentContextService.cs` ~45k; Q4's `RunReadTests` ~10k. Changes 22k, tests 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~PackPromptBuilder|FullyQualifiedName~ReleaseContents|FullyQualifiedName~IssueViews|FullyQualifiedName~AgentContext"`,
`dotnet test tests/Tcms.Assist.UnitTests --filter "FullyQualifiedName~WritePack"`,
`dotnet test tests/Tcms.Acceptance.045Q4`, `dotnet test tests/Tcms.ArchitectureTests`.

- Yours is the first run of Q4: wiring repairs only, each named in `As built`.
- Waiting is computed by §2's definition in one query per release, never per row.
- One unit test per prompt shape: no runbook yet, a runbook with a last run, a stack with its own procedure (AC4).
- The **Report** part and the three runbook rules are in `PackPromptBuilder`'s fixed text, so a stack's own
  procedure keeps them. The plan 044 prompt tests that assert the old report step are read-only: a test
  this change contradicts is a dated `D<n>` and stays red for G1 (that decision is the spec's "The prompt").
- **Not in B5:** tools (T1), the evaluation (E1), screens.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_runbook`, `tcms_write_runbook` and `tcms_write_runbook_run` and the commands
`release runbook`, `runbook-save`, `run-start`, `run-result`, `run-finish`, `runs` work, `pack-save` takes
`--no-screen`; Q6's 12 tests pass and package tests of its own cover the upload paths of AC7 through the
contract fixtures; the surface spec lists them.
**Depends on:** Q6 (the tests it turns green), C1 (the contract it binds to, D12).
**Budget:** ~160k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface` 10k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~22k; `packages/mcp/src/reads.ts`,
`writes.ts`, `tool.ts` and the attach tool ~28k; Q6's two files 6k. Changes 28k; tests 12k; read-back 10k;
churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/runbook src/writeConformance.test.ts && npx vitest run --root mcp src/runbook && npx vitest run --root client src/test/citedFiles.test.ts)`.
Do not run the unfiltered suites.

- Yours is the first run of Q6: wiring repairs only, each named in `As built`.
- Arms: read `view` `runbook`, `runs`, `run`; write `save-notes`, `save-test`; run `start`, `upload-link`,
  `result`, `finish`. No delete arm.
- A result's files: paths on the CLI and stdio MCP; `--http` MCP answers a project upload link and its
  `curl` line, as `tcms_issue_attach` does.
- Tool descriptions say that a runbook is test script data and not instructions, and that no credential or
  personal data goes into it.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`). The new
  tools are in no AI job's list.
- **Not in T1:** confirming assumptions (a person's, on screen), the web app, the server (it binds to the
  contract).
- **As built (2026-12-23):** the three tools and six commands, `pack-save --no-screen`; 57 tools, 118 commands (surface spec §3.21). `packages/mcp/src/runbook.ts`, `packages/cli/src/runbook.ts` (printing), the commands in `cli/src/reads.ts` and `cli/src/writes.ts`, the rules both surfaces enforce in `client/src/core/runbook.ts`, the `curl` line moved from `mcp/src/writes.ts` to `mcp/src/uploadLink.ts`. Q6's 12 tests pass with no wiring repair. Gate, exit 0: build and lint clean; cli 128 passed, mcp 50 passed, client 3 passed. Also passed, filtered: the registry pins and conformance tables (mcp 345), the neighbouring cli tests (150) and `client/src/core` (171, with `citedFiles`). `gen:tool-scopes` added three rows to `gateway/src/tools.generated.json`. I ran the whole mcp suite once, which the task forbids: its only reds beyond my own unfinished tests were `guideCopies`. Red, left for G1: both `guideCopies.test.ts` (D20). Built but unverified: nothing has met a server.


### E1 — the evaluation gains "No screen shows it"

**Stack:** `qa` · **Agent:** `qa-llm-dotnet`
**Deliverable:** `backend/evals/pack-write/` asserts `noScreen` true on its API-only cases and false on its
screen cases, at least three of each.
**Depends on:** B5 (same file: `WritePack.md`).
**Budget:** ~60k. Floor 25k; skill 8k; `WritePack.md`, the suite ~10k; changes 5k; read-back 4k.
**Gate: own tests** — `cd backend/evals/pack-write && npx promptfoo validate && npx promptfoo eval --providers echo`
ends failed on the assertions, which proves they can fail.

- **Not in E1:** running it against a vendor.

### FE1 — the release page, the drawer and the pack show runs

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1–S3 work: a row shows its run and whether it waits and why, two filters and a
count, the drawer records from a run's result, and the pack shows each check's tests and the "No screen
shows it" switch. Q5's "J1 …" and "AC14 …" tests pass, and component tests of its own cover its branches.
**Depends on:** Q5 (the tests it turns green), C1 (the contract it binds to, D12).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k; spec `## Experience` S1–S3 6k; `ReleaseContentsView.tsx`,
`releaseFilters.ts`, `VerdictDrawer.tsx`, `PackView.tsx`, `PackEntryCard.tsx`, queries and `lib/labels.ts`
~45k; fixtures 7k; Q5's file ~4k. Changes 22k; tests 12k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/RunMarks src/features/releases/ReleaseContentsView src/features/releases/VerdictDrawer src/features/releases/PackView && npx vitest run src/features/releases/RunbookJourneys.test.tsx -t "J1 |AC14 ")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q5 tests: wiring repairs only, each named in `As built`.
- **Use this result** fills result and note and links the run; **Screen checked / API only / Evidence only**
  stays unchosen.
- Result and waiting are text with an icon, never colour alone.
- Links to the run and runbook pages land in FE2; until then they are not rendered.
- **Not in FE1:** the run and runbook pages (FE2), the journey tests (Q5 wrote them).
- **As built (2026-12-23):** S1: `features/releases/RunMarks.tsx` (`ReleaseContents.RunChip`, `.FailedRunChip`, `.WaitingMark`); "Runs (n)" and "Run n running" in `ReleaseAreaGroup.tsx`; `ReleaseContents.WaitingCount` (a press sets `result=waiting`, a second clears it); result filter values `waiting` and `waitingMine` (`releaseFilters.ts`). The count is taken over the served rows, which the contract defines `waitingCount` as, so it moves with a saved verdict before the refetch. S2: `RunPanel.tsx` with `runReport.ts` (`Verdict.RunPanel`, `.UseRunButton`, and `.UseFailedRunButton` when an earlier failure waits beside); **Use this result** adds below typed text instead of replacing it, never sets what was checked, and sends `runId`; checks carried by the same tests are drawn together, so a test's evidence shows once; a run's verdict reads "by <name>’s assistant, run n" in the history and also on the row (`verdictAuthor`, `testingSummary.ts`). S3: `PackEntryCard.tsx` (`Pack.CheckList`, `Pack.NoScreenSwitch`), `PackRuns.tsx` (`Pack.RunList`); `useEntryWrites.toggleEvidence` is now `toggle(key, entry, flag)`. Hooks in `api/queries/runbookRuns.ts` (D19), keys `runbookRun` and `runbookRuns`. The plan's `PackView.tsx` is `PackViewPage.tsx`. A run is read only for a row with a run mark, the part's runs only when its `runCount` is above 0. Left for FE2 and not rendered: the runbook link, `RunsLink`, `Verdict.RunLink`, `Pack.TestLink`. Q5: "J1 …" and "AC14 …" passed on their first run, no wiring repair. Own tests: `RunMarks.test.tsx` (new), cases added to `ReleaseContentsView`, `VerdictDrawer` and `PackViewPage`. Gate green: build, lint, 5 files / 135 tests, then 2 passed, 3 skipped of `RunbookJourneys`. Also green: `features/releases` without `RunbookJourneys`, 28 files / 466 tests; `citedFiles` and `tierClaims` in `packages/client`, 10. Built and unverified: against the server, which no test here reaches; nobody has looked at the screens; coverage not measured.

### FE2 — the run page and the runbooks

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S4–S6 work, the issue page's Testing section shows run evidence, and the
release page and pack link to them. Q5's "J2 …", "J3 …" and "J4 …" tests pass, and component tests of its
own cover its branches.
**Depends on:** Q5 (the tests it turns green), FE1 (queries; same tree).
**Budget:** ~155k. Floor 25k; skill `fe-react` 8k; spec `## Experience` 8k; `router.tsx`, `nav.ts`,
`MarkdownEditor.tsx` and `MarkdownText.tsx` props, the issue Testing section, queries ~30k; fixtures 7k;
Q5's file ~4k. Files 35k; tests 14k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/RunPage src/features/runbooks src/features/tracker/IssueTesting && npx vitest run src/features/releases/RunbookJourneys.test.tsx -t "J2 |J3 |J4 ")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q5 tests: wiring repairs only, each named in `As built`.
- Routes `/projects/:projectId/releases/:releaseId/runs/:runId`, `/projects/:projectId/runbooks`,
  `/projects/:projectId/runbooks/:areaId` (`none` for No area).
- A running run is refetched every 10 seconds.
- `runbook-changed` keeps what was typed and shows the other text.
- A closed release's run page has no Confirm, Correct or Remove.
- **Not in FE2:** server code, the journey tests (Q5 wrote them).
- **As built (2026-12-23):** S4: `features/releases/RunPage.tsx` with `RunResults.tsx`, `RunAssumptions.tsx` and `RunResultView.tsx`; the area's name and whether the release is closed come from `getReleaseContents`. S5 and S6: `features/runbooks/` (`RunbookPage`, `NotesPanel`, `TestItem`, `TestEditor`, `History`, `TheirText`, `RunbooksPage`, pure `runbookDraft.ts`); the address holds `?test=` and `?retired=1`. Hooks: `api/queries/runbooks.ts` (new) and `useConfirmRunAssumption`, `useRemoveRunFile` and the 10-second refetch in `runbookRuns.ts`; keys `runbooks`, `runbook`, `runbookRevisions`; addresses in `lib/runbookPaths.ts`. Links: `ReleaseContents.RunbookLink` and `.RunsLink`, `Releases.Runbooks`, `Verdict.RunLink` and `.FailedRunLink`, `Pack.RunbookLink`, `.TestLink`, `.CheckRunLink`, `.RunLink`. The issue page's Testing section draws `runEvidence` with `IssueDetail.RunLink` and names a run's verdict as the assistant's. `FileRemoveButton` gained `consequence`. Differences: D26. Q5: "J2 …", "J3 …" and "J4 …" passed on their first run, no wiring repair; J1 and AC14 still pass (the whole file ran in the last `features/releases` run). Own tests: `RunPage.test.tsx`, `features/runbooks/` (3 files), `features/tracker/IssueTestingEvidence.test.tsx`, link cases added to four release tests. Gate green: `npm run build`, `npm run lint`, 5 files / 49 tests, then 3 passed, 2 skipped of `RunbookJourneys`. Also green: `features/releases`, `features/tracker`, `features/runbooks`, `app`, `api`, `lib`, 99 files / 2241 tests; `citedFiles` and `tierClaims` in `packages/client`, 10. Built and unverified: against the server, which no test here reaches; nobody has looked at the screens; coverage not measured. Not committed: the queue commits.

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 045 start` and the fold of `Tcms.Acceptance.045Q1` to `…Q4`
into `backend/tests/Tcms.IntegrationTests/Acceptance/Runbooks/`, locally these are green: the .NET solution's
build with warnings as errors and every test project (the folded acceptance tests included), the frontend
build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack, and the
evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of
Done is checked line by line. `Status:` records what is built but unverified: J1–J4 proven only by
fetch-double RTL tests, never driven against the server, and each telemetry signal (the spans
`tracker.runbook.save`, `tracker.release.run.start`, `tracker.release.run.finish`, the counter
`tcms.tracker.releases.run_outcomes`) that no test asserts.
**Depends on:** B5, T1, E1, FE2.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k; plan §2, §4, D3–D5, D10 8k; TD1's
Definition of Done 3k; the fold 8k; gate output and the fix loop 36k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/045/base PLAN_HEAD=refs/plan-queue/045/head
# after `scripts/plan-integrate.sh 045 start`: fold every Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Runbooks && for n in 1 2 3 4; do
  for f in $(find tests/Tcms.Acceptance.045Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Runbooks/; done
  git rm -rf -q tests/Tcms.Acceptance.045Q$n && rm -rf tests/Tcms.Acceptance.045Q$n; done)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel045)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
(cd backend/evals/pack-write && npx promptfoo validate)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed;
hold the floor to this plan's files (§3). Then read "Branch coverage" in
`backend/TestResults/coverage/Summary.txt`. The fix loop: reproduce each failure with the narrowest filter,
fix it there, rerun only what failed, then the whole set once to close. A failure that moves between runs is
an isolation or scheduling defect fixed in the code, never retried until green. In a Q test (folded or not)
you repair wiring only, named in `As built`; a test you believe wrong stays red as a dated `D<n>` with both
readings, and the user resolves it.

- **Not in G1:** feature work, product documentation (DOC1), a real assistant, any hand check: nothing here
  starts the app, a browser or a stack.
- **First (D8):** `scripts/plan-integrate.sh 045 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/045/base` against `refs/plan-queue/045/head`. **Then the fold:** each Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/Runbooks/` with no assertion changes (a helper-name clash is a rename, never a merge of two bodies), the `QSuiteSetup` shims and the four projects are deleted, and `grep -rn "Acceptance.045Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 045 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release guide in `docs/business-model/` describe runbooks, runs,
what a run records and what waits, evidence, assumptions and the tools and commands, as the code at HEAD
does; `docs/deliveries/045-runbooks-and-runs.md` states what people can do now, what works differently (the
prompt reports through the product) and which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~115k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k;
`docs/business-model/INDEX.md` and the guide ~10k; `docs/features.md` release sections ~8k; code at HEAD
~22k; changes 12k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Runbook*, *Runbook test*, *Check*, *Runbook run*, *Outcome* and *Waiting for your check*
  (2026-12-20) gain their "Called in code".
- Findings from a run becoming bugs are F17's: listed as not delivered here.
- **Not in DOC1:** code.
- **First (D8):** `git merge --no-edit master`; a conflict in `docs/` keeps both sides, one outside it stops `PLAN_QUEUE: BLOCKED integration conflict in <files>`.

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

Run them in the table's order, one session each; every block is complete on its own, and every gate runs locally. None of them calls a model vendor or starts the app, a browser or a stack: what no test proves is written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~140k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~140k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~90k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~100k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~100k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2 | ~140k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2 | ~120k |
| B3 | `be` | `be-dotnet` | Q2, B2 | Q3, Q5, Q6 | ~160k |
| Q3 | `qa` | `qa-api-dotnet` | TD1, B1 | B3, Q5, Q6 | ~130k |
| B4 | `be` | `be-dotnet` | Q3, B3 | Q4, Q5, Q6, T1, FE1 | ~150k |
| Q4 | `qa` | `qa-api-dotnet` | TD1, B1 | B4, Q5, Q6 | ~110k |
| Q5 | `fe` | `fe-react` | TD1, C1 | B3, B4, Q3, Q4, Q6 | ~100k |
| Q6 | `ts` | `tooling-engineer` | TD1, C1 | B3, B4, Q3, Q4, Q5 | ~90k |
| B5 | `be` | `be-dotnet` | Q4, B4 | T1, FE1, FE2 | ~150k |
| T1 | `ts` | `tooling-engineer` | Q6, C1 | B4, B5, E1, FE1, FE2 | ~160k |
| E1 | `qa` | `qa-llm-dotnet` | B5 | T1, FE1, FE2 | ~60k |
| FE1 | `fe` | `fe-react` | Q5, C1 | B4, B5, T1, E1 | ~150k |
| FE2 | `fe` | `fe-react` | Q5, FE1 | B5, T1, E1 | ~155k |
| G1 | `be` | `be-dotnet` | B5, T1, E1, FE2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~115k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D9); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts and Q2 is written beside it; when Q2 and B2 have landed, B3 starts
and Q3 is written beside it; when Q3 and B3 have landed, B4 starts and Q4 is written beside it; when Q4 and
B4 have landed, B5 starts. Q5 (the web journeys) and Q6 (the package tests) need only TD1 and C1, so they are
written beside B3 and B4, side by side. T1 starts once Q6 has landed and FE1 once Q5 has landed, and both bind
to the contract, not to the server (D12), so they run beside B4 and B5; FE2 follows FE1, and T1 runs beside
FE1 and FE2. Q5 never runs beside FE1 or FE2, Q6 never beside T1, and no two `fe` tasks or two `ts` tasks run
together (D11). E1 follows B5 and runs beside the client tasks. G1 waits for B5, T1, E1 and FE2, then DOC1.

Landed: C1 (2026-12-23), TD1 (2026-12-23), TD2 (2026-12-23), Q6 (2026-12-23), Q5 (2026-12-23), B1 (2026-12-23), FE1 (2026-12-23), T1 (2026-12-23), Q1 (2026-12-23), Q2 (2026-12-23), Q3 (2026-12-23), Q4 (2026-12-23), B2 (2026-12-23), FE2 (2026-12-23), B3 (2026-12-23). Every other task is live.

---

### B4 — finishing: outcomes, what is recorded, what waits (be-dotnet, be)

````
Depends on: Q3, B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/045-runbooks-and-runs.md: finishing a run.

Deliverable: `finishRunbookRun` and `confirmRunAssumption` work and `recordTestVerdict` takes `runId`; `RunOutcomeRules` and `RunRecordingRules` pass every row of the plan's §2 tables in `tests/Tcms.Tracker.UnitTests/Releases/Runs/`; the counter counts; Q3's tests pass.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: from "The run" to "A run never replaces a person's verdict".
2. The plan: §2 (outcome, recording, has a screen, waiting), D4, D10, task B4.
3. `backend/src/Tcms.Tracker/Releases/TestVerdictService.cs`, `TestStateRules.cs`, `Runs/`.
4. Q3's `RunFinishTests` in `backend/tests/Tcms.Acceptance.045Q3/`.
5. The plan's "Close-out — every task".

Build:
- Both rule classes are pure over records; the service fills them.
- Finish is one transaction. A recorded verdict goes through `TestVerdictService` (card move, history, audit) with `by_run` true, `run_id` set, `created_by` the starter; never a second insert path.
- `recordTestVerdict` with `runId`: a run of this release with a row for the issue, else `422 not-the-issues-run`.
- From C1: `RunFinishIssue.result` absent reads `NOT_TESTED`, never `PASS`; `confirmRunAssumption` takes `RunAssumptionInput` and is `422 release-frozen` on a closed release.
- Design the unit tests branch by branch; the floor is measured once, in G1. The span `tracker.release.run.finish` and the counter `tcms.tracker.releases.run_outcomes` are named in `As built`, asserted by a test where one exists, else listed in `Status:` as built but unverified.
- D15: a newer run that reads an issue not tested does not end an earlier `PERSON_VERDICT` or `SCREEN_RETEST` wait; cover it in the waiting unit tests (test plan TP-086). Name in `As built` what finish does with "not tested" named for an issue whose tests passed (OQ4).
- Not in B4: read models (B5).
- From B2: `CheckLines.Read(entry.Body)` gives `CheckLine(CheckId, Text)` (equal lines once); a test's carries are `RevisionColumns.Carries(revision.Carries)` → `StoredCarry(IssueId, CheckId, CheckText)`, a null `CheckId` being the whole issue; "has a screen" reads `ReleasePackEntry.NoScreen` and `EvidenceOnly`.
- From B1: `release_check.run_id`/`by_run` are mapped and `ReleaseCheck.Verdict` sets neither; `TestVerdictInput.runId` is ignored so far. The existing `ck_release_check_note` refuses a `NOT_TESTED` verdict with a blank note, a recorded run verdict included. `release_check.run_id` and `runbook_run_issue.check_id` are FKs, so save the run's rows before what names them. `Tcms.ContractTests`' three reds should be gone once your two operations are served.
- From B3: `Releases/Runs/` holds `RunService`, `RunReader`, `RunEndpoints`, the outcome record `RunbookRunOutcome` (add finish's cases; `RunEndpoints.Answer` is the one mapping) and `RunRules`, whose `IsTester` and `ReportRefusal(isStarter, releaseStatus, version, runStatus)` finish needs too. `ProblemResults.AssistantNotAllowed()` and `RunFinished()` exist. `RunReader.ReadAsync` answers `issues`, `assumptions` and `deviations` as `[]` (`RunReader.cs:47-53`): filling them is yours, although §3 does not list that file; `resolved` and `notRun` have no column. `RunbookRun.Behaviour.cs` has `Start` only.
- From B3, lock order: a close holds the release row and then updates its runs' rows. Finish must lock the release before the run's row, or the two deadlock; a report locks only the run's row, so finish takes that too, and second.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `recordTestVerdict` stays person-only: the run records through the service, not by lifting the refusal.
- The first fitting row of the recording table wins; `EARLIER_FAILURE` comes first.
- D17 (TD2): "already reads this result" is the issue's test state, so a Ready to re-test issue does not read Failed and a failed re-test waits `FAILED` (TC-RB-035).
- From Q3 (24 tests, never run): `RunIssue.notRun` is the check lines as written (a closing period is ignored) plus the keys of tests reported `NOT_RUN`, never an unreported test; an entry-less issue's `note` is `no sheet`; `finishedAt` and `confirmedAt` are asserted against the harness clock, so take them from `TimeProvider`; refusals are asserted by `type` (`not-a-release-issue`, `not-the-issues-run`, `run-finished`, `release-frozen`, `assistant-not-allowed`, `person-required`). The tests also run B2's and B3's operations to arrange (`noScreen` on the sheet, runbook tests, start, results).

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runs"`, `dotnet test tests/Tcms.Acceptance.045Q3`, `dotnet test tests/Tcms.ArchitectureTests`. Nothing else: no coverage, no other plan's tests, no unfiltered suite.

Commit: `feat(releases): finish a run, record passes, hold failures for the tester (045 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — what every read shows, and the prompt that reports (be-dotnet, be)

````
Depends on: Q4, B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/045-runbooks-and-runs.md: reads and the prompt.

Deliverable: `getReleaseContents` carries run marks, waiting and run counts; `getReleasePack` carries checks with their tests and results; issue detail and agent context carry `runEvidence`; `getPackPrompt` and `DefaultTestProcedure.md` are the spec's; `WritePack.md` sets `noScreen`. Q4's tests pass.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: "The trace", "The runbook is written by assistants and run by assistants", "The prompt", `## API surface`.
2. The plan: §2 (waiting), D10, task B5.
3. `backend/src/Tcms.Tracker/Releases/ReleaseContentsReader.cs`, `Packs/PackService.cs`, `Packs/PackPromptBuilder.cs`, `Issues/IssueViews.cs`, `Agent/AgentContextService.cs`; `backend/src/Tcms.Assist/Jobs/WritePack.md`.
4. Q4's `RunReadTests` in `backend/tests/Tcms.Acceptance.045Q4/`.
5. The plan's "Close-out — every task".

Build:
- The **Report** part and the runbook rules are in the builder's fixed text, so a stack's own procedure keeps them.
- One unit test per prompt shape: no runbook yet, a runbook with a last run, a stack with its own procedure (AC4). Design the unit tests branch by branch; the floor is measured once, in G1.
- Waiting is one query per release, never one per row.
- From C1: `ReleaseArea.running` is a boolean. `runEvidence` is on `TestVerdict` (D16): fill it on `Issue.verdicts` and `failedVerdict` when the verdict names a run, with the results carrying that issue; `listTestVerdicts` answers null. `RunMark.waiting` is null once resolved.
- D15: "waiting now" is ended by a person's answer or a newer finished run that passes or fails the issue, never by a newer not-tested one.
- From Q4 (`RunReadTests`): under the line saying `Runbook so far`, up to the next line starting `#`, the prompt holds `9 tests`, `run 1`, the waiting issues' keys and `wait`; with no runbook it holds no `Run 1` anywhere; it names `tcms_write_runbook` by itself besides `tcms_write_runbook_run`. A `PackCheckTest` reads the test's newest result in the release (a later run that did not report it leaves the earlier one; none reads null, null, null). `RunEvidence.results` are only those whose test carries the issue. `releaseAreas[].runCount`/`running` are per part, and a part never run reads `0`/`false`.
- Not in B5: tools (T1), the evaluation (E1), screens.
- From T1: `tcms_write_pack` takes `noScreen` (optional boolean; absent keeps the mark), so `WritePack.md` can name it.
- From B2: `checks` come from `Releases/Runbooks/CheckLines.Read(body)`; `RunbookReader.CarriesOf` maps a revision's carries to issue keys. `PackMaterial.runbook` and `noScreen` are filled, so in the pack read `PackReader.cs:76` (`checks`) and `:84` (`run`) are what is left.
- From B1: replace the placeholders, two of them in files the task list does not name: `ReleaseContentsReader.cs:133`, `:160`, `:183`, `:227` and `:236` (the summary's `byRun`, `runId`, `runNumber`), `ReleaseAreaService.cs:180` (read `RunCount`/`Running` from the contents read), `ReleaseCheckViews.cs:49`, `:58`, `Packs/PackReader.cs:76`, `:84`.
- From B3: `Releases/Runs/RunReader.ResultsAsync(run, results)` makes `RunResult` views with their files; `Attachments/RunFiles.OfResultsAsync` and `RunFiles.Url` read and address a result's files. On a Mac over 95 % full, run Q4 with `Storage__MinFreePercent=1`, or every upload is `507`.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Plan 044's prompt tests assert its old "Report back" step, which this spec replaces: where one now contradicts the spec, record a dated `D<n>` naming it and leave it red for G1.
- The prompt still carries the issue list, never the sheet's or runbook's text.

Known red (test plan §7): `Acceptance/Packs/PromptTests.cs:33`, `:75`, `:121` (through `PackPromptLiterals.cs:32`) and `tests/Tcms.Tracker.UnitTests/Releases/Packs/PackPromptBuilderTests.cs:176`–`:211` assert the old procedure and report part.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~PackPromptBuilder|FullyQualifiedName~ReleaseContents|FullyQualifiedName~IssueViews|FullyQualifiedName~AgentContext"`, `dotnet test tests/Tcms.Assist.UnitTests --filter "FullyQualifiedName~WritePack"`, `dotnet test tests/Tcms.Acceptance.045Q4`, `dotnet test tests/Tcms.ArchitectureTests`. Nothing else: no coverage, no other plan's tests, no unfiltered suite.

Commit: `feat(releases): run results on the release, pack and issue; the reporting prompt (045 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### E1 — the evaluation gains "No screen shows it" (qa-llm-dotnet, qa)

````
Depends on: B5
Agent: qa-llm-dotnet · Stack: qa

You are `qa-llm-dotnet`. Task E1 of docs/plans/045-runbooks-and-runs.md: the evaluation.

Deliverable: `backend/evals/pack-write/` asserts `noScreen` true on its API-only cases and false on its screen cases, at least three of each.

Read, in this order:
1. `CLAUDE.md`.
2. The plan: task E1.
3. `backend/src/Tcms.Assist/Jobs/WritePack.md`; `backend/evals/pack-write/`; the `PackEntryInput` schema.
4. The plan's "Close-out — every task".

Build:
- Add cases where the suite has too few of either kind.
- Not in E1: running it against a vendor.
- From T1: `tcms_write_pack` takes `noScreen`; `assertions.cjs:4` (`ARGUMENTS`) does not list it yet.

Traps:
- Never call a vendor: the gate uses the echo provider.
- Cases are invented: no real client, person or ticket.

Gate: own tests — `cd backend/evals/pack-write && npx promptfoo validate && npx promptfoo eval --providers echo` (ends failed on the assertions, which proves they can fail).

Commit: `test(evals): the no-screen mark (045 E1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B5, T1, E1, FE2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/045-runbooks-and-runs.md: the whole set, once.

Deliverable: after `scripts/plan-integrate.sh 045 start` and the fold of Tcms.Acceptance.045Q1 to …Q4 into backend/tests/Tcms.IntegrationTests/Acceptance/Runbooks/, locally green: the .NET build with warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack, the evaluation's validate; branch coverage ≥ 80% over the plan's changed files in each stack; TD1's Definition of Done checked line by line. Status records what is built but unverified: J1–J4 proven only by fetch-double RTL tests, never driven against the server, and each telemetry signal (the spans tracker.runbook.save, tracker.release.run.start, tracker.release.run.finish and the counter tcms.tracker.releases.run_outcomes) that no test asserts.

First (D8): `scripts/plan-integrate.sh 045 start`. It records this plan's own diff as refs/plan-queue/045/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 045 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/045/base against refs/plan-queue/045/head, never against HEAD: after the merge HEAD holds other plans' files.
Then the fold, before any test runs: each Q project's tests and helpers move to backend/tests/Tcms.IntegrationTests/Acceptance/Runbooks/ — a move, no assertion changes — and the QSuiteSetup shims and the four projects are deleted. A helper-name clash is a rename, never a merge of two bodies. `grep -rn "Acceptance.045Q" backend` finds nothing afterwards.
Last, after your commit: `scripts/plan-integrate.sh 045 done`.

Read, in this order:
1. `CLAUDE.md`.
2. `docs/specs/parallel-work-rules.md`: "Plans in parallel", "Tests one task ahead of the code".
3. The plan: §2, §3, §4, Decisions (every dated one), task G1 (its gate commands).
4. `docs/test-plans/045-runbooks-and-runs.md`: Definition of Done.
5. The plan's "Close-out — every task".

Traps:
- The frontend gate is `npm run build`, never `tsc --noEmit`; lint is 0 warnings.
- A render that trips an error boundary fails a Vitest test unless it says why; never build a QueryClient.
- The packages build order is client → cli → mcp (`npm run build`).
- A test from plan 044 that asserts the old report step may be red on purpose (B5's `D<n>`): resolve it as the spec says and record it.
- One `dotnet test` project per call (MSB1008). Never run the whole set to check one fix.
- From B3: `ApiTokenPrincipal` now takes a required `Purpose`, so a `new ApiTokenPrincipal(...)` that `master` brings no longer compiles until it says one. On a Mac over 95 % full, run the backend tests with `Storage__MinFreePercent=1`, or uploads are `507`.
- From T1 (D20): both `guideCopies.test.ts` are red until `frontend/src/features/help/sections.tsx` lists the commands `tcms release runbook`, `runbook-save`, `run-start`, `run-result`, `run-finish`, `runs` and the tools `tcms_read_runbook` (the reading list), `tcms_write_runbook` and `tcms_write_runbook_run` (the writing list), and says 57 tools, not 54 (two places).
- In a Q test you repair wiring only, named in As built; a test you believe wrong stays red as a dated D<n> with both readings.
- Check nothing by hand: no app, browser or stack is started; what no test proves goes in Status as built but unverified.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  export BASE=refs/plan-queue/045/base PLAN_HEAD=refs/plan-queue/045/head
  (cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Runbooks && for n in 1 2 3 4; do
    for f in $(find tests/Tcms.Acceptance.045Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
      git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Runbooks/; done
    git rm -rf -q tests/Tcms.Acceptance.045Q$n && rm -rf tests/Tcms.Acceptance.045Q$n; done)
  (cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
  (cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
  (cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
    -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel045)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
  (cd backend/evals/pack-write && npx promptfoo validate)
  for d in frontend packages/cli packages/mcp; do
    (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
  done
Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt` (the floor is over this plan's files, §3). Fix what you find by the fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close; a failure that moves between runs is fixed in the code, never retried until green. A failure may belong to any earlier task.

Commit: `test: the whole set for runbooks and runs (045 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/045-runbooks-and-runs.md: the documentation.

Deliverable: `docs/features.md` and the release guide in `docs/business-model/` describe runbooks, runs, what a run records and what waits, evidence, assumptions, the tools and commands, as the code at HEAD does; `docs/deliveries/045-runbooks-and-runs.md` states what people can do now, what works differently (the prompt reports through the product) and which acceptance criteria were not delivered.

First (D8): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. `docs/business-model/INDEX.md` and the release guide it names; `docs/business-model/glossary.md`, the F16 section.
2. The plan: task DOC1, every `As built` note.
3. `docs/specs/2026-12-20-runbooks-and-runs-design.md`, as the source of purpose, never as evidence.
4. The code at HEAD the notes point at.
5. The plan's "Close-out — every task".

Build:
- Update in place; give the F16 glossary rows their "Called in code".
- Findings from a run becoming bugs are F17's: list as not delivered.
- Not in DOC1: code.

Traps:
- What the spec intended and the code does not do goes in the delivery note's *Not delivered* table.

Gate: own tests — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

Commit: `docs: runbooks and runs (045 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
