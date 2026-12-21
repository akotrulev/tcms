# 045 — Runbooks run by an assistant and reported back — plan (2026-12-20)

**Goal:** A tester's own assistant keeps an area's runbook, runs it on the test environment and reports
back, and the release shows per issue what was run, the result, the evidence and the verdict, with
failures and must-test screens waiting for the tester. Spec:
`docs/specs/2026-12-20-runbooks-and-runs-design.md` (system plan 024, F16).

**Status:** Nothing built; nothing is built but unverified. Re-planned 2026-12-22 to plan format v7 (D10).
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

Every task is live.

---

### C1 — the contract: runbooks, runs, the marks on every read (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/045-runbooks-and-runs.md: the contract.

Deliverable: `docs/specs/openapi.yaml` carries the spec's `## API surface`: fifteen new operations, the shared schemas and the changed ones (`runId` on the verdict input; `runId`, `runNumber`, `byRun` on verdicts; `run` on `ReleaseIssue`; `waitingCount`; `runCount` and `running` on `ReleaseArea`; `noScreen`, `checks`, `run`, `runbook` on the pack shapes; `runEvidence` on issue verdicts and `failedVerdict`). Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## API surface`, `## Error handling`.
2. The plan: §2 (names, who), task C1.
3. `docs/specs/openapi.yaml`: the release, pack, verdict and upload-link parts.
4. `frontend/src/test/fixtures.ts`, `packages/client/src/test/fixtures.ts`, both `contractBodies.ts`.
5. The plan's "Close-out — every task".

Build:
- Every new schema and inline object has its `required` array; nullable response members are required and nullable; optional request members (`?` in the spec) are not required.
- Each operation's description names its permission, whether it is tester-only or person-only, and its problem types (§2).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- Not in C1: server code (B1–B5), tools and commands (T1), screens (FE1, FE2).

Traps:
- Without `backend/db/migrations/V*__release_packs.sql`, stop with `PLAN_QUEUE: BLOCKED plan 044 is not built`.
- `contractBodies.ts` has a marked region byte-identical in both copies: edit one, edit both.
- "run" already means a test run in this contract (`Run`, `/runs`): the new names all carry `Runbook` or `runbook-runs`.

Gate: own tests — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/features/releases)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

Commit: `feat(contract): runbooks, runbook runs, run marks (045 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V30, scaffolded entities, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/045-runbooks-and-runs.md: V30, entities, contract models, 501 stubs.

Deliverable: `backend/db/migrations/V30__runbooks.sql` creates the spec's `## Data model` and applies after `V29`; the seven new tables are forced-RLS, pass `SchemaConventionTests` and refuse a second running run of one part (a test in `Schema/`); the C# models are regenerated; the fifteen operations answer `501`; new response members serve zero, empty or null; the build is green.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` and `.claude/rules/data/` if present.
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Data model`.
3. The plan: §2, D1, D2, task B1.
4. `backend/db/migrations/V*__release_testing.sql`, `V*__release_packs.sql`.
5. The plan's "Close-out — every task".

Build:
- Entities through `tools/scaffold.sh`, never by hand. `docs/specs/2026-07-30-tcms-erd.md` gains the tables and columns.
- `AttachmentOwner.RunResult` (`backend/src/Tcms.Storage/AttachmentOwner.cs`) and the widened check.
- `dotnet run --project tools/Tcms.ContractGen`; stub the fifteen operations.
- Not in B1: behaviour (B2–B5).

Traps:
- Without `V*__release_packs.sql`, stop with `PLAN_QUEUE: BLOCKED plan 044 is not built`.
- `area_id` is null for No area: the unique keys on `runbook` and `runbook_run` need `NULLS NOT DISTINCT`.
- Each new table needs its RLS policy with `FORCE` and its `tcms_app` grants, or reads return nothing.

Gate: own tests — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

Commit: `feat(db): runbooks and runbook runs (045 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/045-runbooks-and-runs.md: the test plan.

Deliverable: `docs/test-plans/045-runbooks-and-runs.md` has a `TP-` scenario for each of AC1–AC23, each bound to its executor (Q1: AC1–AC3, AC19, AC22, AC23's runbook half; Q2: AC5, AC6's start and results, AC7's files, AC17, AC18's start and close, AC23's run half; Q3: AC6's finish members, AC9–AC13, AC14's verdict, AC15's keeps, AC16, AC18's finished run; Q4: AC4, AC7's display, AC8, AC14's marks, AC15's newest run, AC21; Q5: J1–J4 and AC14's page; Q6: AC20 and AC7's upload paths), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Acceptance criteria`, `## Testing`, `## API surface`.
2. The plan: §2, §4, task TD1.
3. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Testing/`, `Acceptance/Packs/`.
4. The plan's "Close-out — every task".

Build:
- An AC split across Q tasks (D10) gets one scenario per half, each bound to its own Q.
- One scenario per criterion at least; each row of §2's outcome and recording tables gets its own row.
- Not in TD1: cases (TD2) and tests.

Traps:
- AC4 is what a prompt says, not what a model then does: deterministic tests check the text; a real assistant is a go-live check.

Gate: none — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

Commit: `docs(test-plan): runbooks and runs (045 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/045-runbooks-and-runs.md: the test cases.

Deliverable: `docs/test-cases/045-runbooks-and-runs.md` holds a case for every one of AC1–AC23 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-runbooks-and-runs-design.md AC<k>` and its `TP-` row, with worked examples as literals.

Read, in this order:
1. `docs/test-plans/045-runbooks-and-runs.md`.
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Architecture`, `## Error handling`, `## Acceptance criteria`, `## Experience`.
3. The plan: §2, task TD2.
4. The plan's "Close-out — every task".

Build:
- Worked examples: every row of the outcome and recording tables; five check lines that differ only in marker, case and closing punctuation (one check) and two that differ in words (two).
- Not in TD2: automation.

Traps:
- Expected values are literals in the cases, never a formula the test recomputes (no expected hash computed by the test: assert which lines are the same check).

Gate: none — a suite of documents.

Commit: `docs(test-cases): runbooks and runs (045 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests: runbooks (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/045-runbooks-and-runs.md (skills include `qa-dotnet:test-first`): API acceptance tests for runbooks.

Deliverable: backend/tests/Tcms.Acceptance.045Q1/, a temporary project (D10), holds tests in RunbookTests.cs and RunbookAccessTests.cs for AC1–AC3, AC19, AC22 and AC23's runbook half, at least one per criterion, each citing its AC<k> and TP- id. They build and list; none is run and none asserts 501 or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D10, task Q1.
4. docs/test-plans/045-runbooks-and-runs.md, and docs/test-cases/045-runbooks-and-runs.md if it has landed.
5. The spec docs/specs/2026-12-20-runbooks-and-runs-design.md: `## Acceptance criteria`, `## API surface`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and the acceptance folders named in the task, as patterns.
7. The plan: "Close-out — every task".

Build:
- The project references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, holds one QSuiteSetup ([SetUpFixture] calling new SuiteSetup().StartAsync() and StopAsync()), keeps its helpers inside the project named Runbook…, is not in Tcms.slnx, and writes nothing under Harness/.
- If the harness has no build output, build tests/Tcms.IntegrationTests once; never Tcms.slnx.
- Namespace Tcms.IntegrationTests.Acceptance.Runbooks. Expected values are the literals of TD2's cases (the spec and the plan's §2 tables where TD2 has not landed), never computed by a copy of the rules.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: the implementation task beside or after you is the first run.
- A scripted token plays the assistant; no model is called.
- AC22 is asserted on getPackMaterial's runbook member, which B2 builds.
- Read-only from here: B2 treats these tests as the spec.
- Not in Q1: runs (Q2, Q3), the reads of B5 (Q4), UI (Q5), package tests (Q6), fixing anything.

Traps:
- AC19 asserts that case, test-run and report reads are unchanged after runbook writes.
- Cross-company and no-grant reads are 404.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.045Q1 --no-dependencies
  dotnet test tests/Tcms.Acceptance.045Q1 --no-build --list-tests
The list shows every test of the deliverable. Run none of them.

Commit: `test: API acceptance for runbooks (045 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — runbooks, check lines and the sheet's new parts (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/045-runbooks-and-runs.md: runbooks.

Deliverable: `listRunbooks`, `getRunbook`, `setRunbookNotes`, `addRunbookTest`, `updateRunbookTest` and `listRunbookRevisions` work; `savePackEntry`, `getReleasePack` and `getPackMaterial` carry `noScreen`, and the material carries the area's runbook; `CheckLines` passes unit tests; Q1's tests pass.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` if present.
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: "The runbook", "The trace", `## Data model`, `## API surface`.
3. The plan: §2 (check lines), D10, task B2.
4. `backend/src/Tcms.Tracker/Releases/Packs/`.
5. Q1's `RunbookTests`, `RunbookAccessTests` in `backend/tests/Tcms.Acceptance.045Q1/`.
6. The plan's "Close-out — every task".

Build:
- The runbook row is created by the first save; `next_test_number` is taken under its row lock.
- Every save writes a revision; a wrong or missing `replaces` over existing text is `409 runbook-changed`.
- `noScreen` follows the sheet's held rule; absent in the input keeps it.
- `carries[].issueKey` is stored as the issue's id; `checkText` is kept beside `checkId`.
- Design the unit tests branch by branch; the floor is measured once, in G1. The span `tracker.runbook.save` is named in `As built`, asserted by a test where one exists, else listed in `Status:` as built but unverified.
- Not in B2: runs (B3, B4), `checks` on the pack read (B5).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Repository reads need a transaction, or RLS returns no rows.
- `areaId` absent means No area: compare with `IS NOT DISTINCT FROM`.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runbooks|FullyQualifiedName~NoScreen"`, `dotnet test tests/Tcms.Acceptance.045Q1`, `dotnet test tests/Tcms.ArchitectureTests`. Nothing else: no coverage, no other plan's tests, no unfiltered suite.

Commit: `feat(releases): area runbooks with history, no-screen mark (045 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — API acceptance tests: starting a run, results and files (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/045-runbooks-and-runs.md (skills include `qa-dotnet:test-first`): API acceptance tests for starting a run, results and files.

Deliverable: backend/tests/Tcms.Acceptance.045Q2/ holds tests in RunTests.cs and RunAccessTests.cs: AC5; AC6's who, release, part, build, environment, results and files; AC7's files (up to 100 MB, who may remove one, read-only once the release is closed); AC17 (one test per credential: a session, an assistant token, the in-app assistant's, the server agent's, a CI token); AC18's refusals on an open or closed release and the abandoning at close; and AC23's run half. Each cites its AC<k> and TP- id. They build and list; none is run and none asserts 501.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D10, task Q2.
4. docs/test-plans/045-runbooks-and-runs.md, and docs/test-cases/045-runbooks-and-runs.md if it has landed.
5. The spec docs/specs/2026-12-20-runbooks-and-runs-design.md: `## Architecture` ('The run'), `## Error handling`, `## API surface`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and the acceptance folders named in the task, as patterns.
7. The plan: "Close-out — every task".

Build:
- The project references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, holds one QSuiteSetup ([SetUpFixture] calling new SuiteSetup().StartAsync() and StopAsync()), keeps its helpers inside the project named RunStart…, is not in Tcms.slnx, and writes nothing under Harness/.
- If the harness has no build output, build tests/Tcms.IntegrationTests once; never Tcms.slnx.
- Namespace Tcms.IntegrationTests.Acceptance.Runbooks. Expected values are the literals of TD2's cases (the spec and the plan's §2 tables where TD2 has not landed), never computed by a copy of the rules.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: the implementation task beside or after you is the first run.
- A release is cut through cutRelease, never by seeding rows; every run is started through the API: cut, sheet entry, run.
- Nothing here finishes a run (Q3): a result is saved and read, never finished.
- Read-only from here: B3 treats these tests as the spec.
- Not in Q2: finish, outcomes and recording (Q3), the page, pack and issue reads (Q4), UI, packages, fixing anything.

Traps:
- AC17: no token records a verdict except by finishing a run; here assert the refusals only.
- Cross-company and no-grant reads are 404.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.045Q2 --no-dependencies
  dotnet test tests/Tcms.Acceptance.045Q2 --no-build --list-tests
The list shows every test of the deliverable. Run none of them.

Commit: `test: API acceptance for starting runbook runs (045 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — runs: start, results, files (be-dotnet, be)

````
Depends on: Q2, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/045-runbooks-and-runs.md: runs, results, files.

Deliverable: `startRunbookRun`, `saveRunResult`, `getRunbookRun`, `listRunbookRuns`, `getRunFile`, `removeRunFile` and `createProjectUploadLink` work; closing a release abandons its running runs; Q2's tests pass.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: "The run", `## API surface`, `## Error handling`.
2. The plan: §2 (who), D10, task B3.
3. `backend/src/Tcms.Tracker/Releases/` (areas, the close), `backend/src/Tcms.Tracker/Attachments/`, `backend/src/Tcms.Tenancy/ApiTokenPrincipal.cs` and where it is built.
4. Q2's `RunTests`, `RunAccessTests` in `backend/tests/Tcms.Acceptance.045Q2/`.
5. The plan's "Close-out — every task".

Build:
- A tester is a session, or a token whose purpose is `API`: put the purpose on `ApiTokenPrincipal` if plan 039 did not.
- Start locks the release row, refuses by state, then by owner; takes the part through the area service (`ownerId`, `started`); abandons the part's running run.
- A result is upserted per (run, test) with the test's current `revision_id`; `draftIds` are claimed to `RUN_RESULT`, adding to its files.
- A project upload link stores a null `issue_id`; redeeming it checks `issue:write` on the project.
- Design the unit tests branch by branch; the floor is measured once, in G1. The span `tracker.release.run.start` is named in `As built`, asserted by a test where one exists, else listed in `Status:` as built but unverified.
- Not in B3: finish (B4).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `upload_link_lookup` has no RLS: the redeemer enters the company from it, keep that order.
- The draft sweep deletes unclaimed drafts after 24 hours: a claim must change the owner in the same transaction.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Auth.UnitTests --filter "FullyQualifiedName~Purpose"`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runs|FullyQualifiedName~RunFiles|FullyQualifiedName~UploadLink"`, `dotnet test tests/Tcms.Acceptance.045Q2`, `dotnet test tests/Tcms.ArchitectureTests`. Nothing else: no coverage, no other plan's tests, no unfiltered suite.

Commit: `feat(releases): start a runbook run and report results with evidence (045 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q3 — API acceptance tests: finishing, outcomes, what is recorded and what waits (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q3 of docs/plans/045-runbooks-and-runs.md (skills include `qa-dotnet:test-first`): API acceptance tests for finishing a run.

Deliverable: backend/tests/Tcms.Acceptance.045Q3/ holds tests in RunFinishTests.cs: AC6's assumptions, deviations and what was left behind; AC9 (one test per row of the plan's §2 outcome table); AC10; AC11; AC12; AC13; AC14's verdict that names its run (recordTestVerdict with runId, and 422 not-the-issues-run); AC15's second run keeping the first and a later "not tested" never replacing a verdict; AC16; AC18's finished run that cannot change. One test per row of §2's recording table. Each cites its AC<k> and TP- id. They build and list; none is run and none asserts 501.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D10, task Q3.
4. docs/test-plans/045-runbooks-and-runs.md, and docs/test-cases/045-runbooks-and-runs.md if it has landed.
5. The spec docs/specs/2026-12-20-runbooks-and-runs-design.md: `## Architecture` ('The run' to 'A run never replaces a person's verdict'), `## Error handling`, `## API surface`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and the acceptance folders named in the task, as patterns.
7. The plan: "Close-out — every task".

Build:
- The project references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, holds one QSuiteSetup ([SetUpFixture] calling new SuiteSetup().StartAsync() and StopAsync()), keeps its helpers inside the project named RunFin…, is not in Tcms.slnx, and writes nothing under Harness/.
- If the harness has no build output, build tests/Tcms.IntegrationTests once; never Tcms.slnx.
- Namespace Tcms.IntegrationTests.Acceptance.Runbooks. Expected values are the literals of TD2's cases (the spec and the plan's §2 tables where TD2 has not landed), never computed by a copy of the rules.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: the implementation task beside or after you is the first run.
- This file reads results through getRunbookRun and verdicts through the verdict endpoints only; what getReleaseContents, the pack and the issue show is Q4's.
- Read-only from here: B4 treats these tests as the spec.
- Not in Q3: the release page, pack and issue reads (Q4), UI, packages, fixing anything.

Traps:
- A failed outcome must leave the issue's status unchanged: assert the status, not only the verdict list.
- A release is cut through cutRelease, never by seeding rows.
- The first fitting row of the recording table wins; EARLIER_FAILURE comes first.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.045Q3 --no-dependencies
  dotnet test tests/Tcms.Acceptance.045Q3 --no-build --list-tests
The list shows every test of the deliverable. Run none of them.

Commit: `test: API acceptance for finishing runbook runs (045 Q3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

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
- Design the unit tests branch by branch; the floor is measured once, in G1. The span `tracker.release.run.finish` and the counter `tcms.tracker.releases.run_outcomes` are named in `As built`, asserted by a test where one exists, else listed in `Status:` as built but unverified.
- Not in B4: read models (B5).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `recordTestVerdict` stays person-only: the run records through the service, not by lifting the refusal.
- The first fitting row of the recording table wins; `EARLIER_FAILURE` comes first.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runs"`, `dotnet test tests/Tcms.Acceptance.045Q3`, `dotnet test tests/Tcms.ArchitectureTests`. Nothing else: no coverage, no other plan's tests, no unfiltered suite.

Commit: `feat(releases): finish a run, record passes, hold failures for the tester (045 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q4 — API acceptance tests: what every read shows, and the prompt (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q4 of docs/plans/045-runbooks-and-runs.md (skills include `qa-dotnet:test-first`): API acceptance tests for the reads and the prompt.

Deliverable: backend/tests/Tcms.Acceptance.045Q4/ holds tests in RunReadTests.cs: AC4 (what getPackPrompt says for no runbook yet, a runbook with a last run, and a stack with its own procedure); AC7's display (a result's files show under every issue the test carries); AC8; AC14's marks (the run on a row, why it waits, waitingCount and the waiting filter on getReleaseContents and the pack); AC15's newest finished run per issue; AC21. Each cites its AC<k> and TP- id. They build and list; none is run and none asserts 501.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D10, task Q4.
4. docs/test-plans/045-runbooks-and-runs.md, and docs/test-cases/045-runbooks-and-runs.md if it has landed.
5. The spec docs/specs/2026-12-20-runbooks-and-runs-design.md: 'The trace', 'The prompt', `## Acceptance criteria`, `## API surface`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and the acceptance folders named in the task, as patterns.
7. The plan: "Close-out — every task".

Build:
- The project references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, holds one QSuiteSetup ([SetUpFixture] calling new SuiteSetup().StartAsync() and StopAsync()), keeps its helpers inside the project named RunRd…, is not in Tcms.slnx, and writes nothing under Harness/.
- If the harness has no build output, build tests/Tcms.IntegrationTests once; never Tcms.slnx.
- Namespace Tcms.IntegrationTests.Acceptance.Runbooks. Expected values are the literals of TD2's cases (the spec and the plan's §2 tables where TD2 has not landed), never computed by a copy of the rules.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: the implementation task beside or after you is the first run.
- AC4 asserts the prompt's text for the three shapes as literals of TD2's cases, never a copy of the builder.
- Runs are set up through the API: cut, sheet entry, run, result, finish.
- Read-only from here: B5 treats these tests as the spec.
- Not in Q4: the screens (Q5), packages (Q6), fixing anything.

Traps:
- The prompt carries the issue list, never the sheet's or runbook's text.
- Plan 044's tests of the old "Report back" step are not yours to edit.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.045Q4 --no-dependencies
  dotnet test tests/Tcms.Acceptance.045Q4 --no-build --list-tests
The list shows every test of the deliverable. Run none of them.

Commit: `test: API acceptance for run reads and the reporting prompt (045 Q4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q5 — web journey tests: J1–J4 and the page criteria (fe-react, fe)

````
Depends on: TD1, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task Q5 of docs/plans/045-runbooks-and-runs.md.

Deliverable: frontend/src/features/releases/RunbookJourneys.test.tsx holds 5 Vitest + RTL journey tests, each citing its AC<k> or J<n> and its TP- id, titled "J1 …" (a tester clears a waiting issue: filter, open the drawer, use the run's result, record), "J2 …" (see what was run on the run page and the issue page), "J3 …" (correct a runbook test and survive runbook-changed), "J4 …" (confirm and correct a run's assumptions) and "AC14 …" (the page's count, the waiting filter in the URL and the drawer naming the run). They compile and list, 5 of them; none is run and none asserts a placeholder.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules the suites enforce").
2. The plan: D10, D11, task Q5.
3. docs/test-plans/045-runbooks-and-runs.md, and docs/test-cases/045-runbooks-and-runs.md if it has landed.
4. The spec docs/specs/2026-12-20-runbooks-and-runs-design.md: `## Experience` (S1–S6, J1–J4), `## Acceptance criteria` AC14.
5. An existing page test (frontend/src/features/releases/ReleaseDetailPage.test.tsx), src/test/fixtures.ts and the router-render helper it uses, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You run beside backend tasks only, never beside FE1 or FE2: tsc -b compiles the whole tree.
- Drive the screens through the app's router at their routes (the release's page, /projects/:projectId/releases/:releaseId/runs/:runId, /projects/:projectId/runbooks/:areaId) with the existing render helper; import no file FE1 or FE2 creates, so the file compiles before they exist.
- Fetch doubles come from src/test/fixtures.ts (C1 built the new shapes); anchor path-keyed arms (/^\/releases\/[^/]+$/) so a sub-resource is not caught by a prefix.
- Never build your own QueryClient; a render into an error boundary needs renderingIntoAnErrorBoundary().
- You run none of them: FE1 turns J1 and AC14 green, FE2 turns J2, J3 and J4 green.
- Touch only this one file.

Gate: own tests
  (cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/RunbookJourneys.test.tsx)
The list shows 5 tests. Run none of them.

Commit: `test(web): journey tests for runbooks and run results (045 Q5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q6 — package acceptance tests: the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: TD1, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task Q6 of docs/plans/045-runbooks-and-runs.md.

Deliverable: packages/cli/src/runbook.acceptance.test.ts (7 tests: release runbook reads a runbook; runbook-save saves notes and a test; run-start sends the start body; run-result uploads a file by path; run-finish sends the finish body; runs lists runs; pack-save --no-screen sends noScreen) and packages/mcp/src/runbook.acceptance.test.ts (5 tests: tcms_read_runbook runbook; runs and run; tcms_write_runbook save-notes and save-test; tcms_write_runbook_run start, result, finish; --http answers a project upload link and its curl line), each citing AC20 or AC7 and its TP- id, through the contract's fetch doubles. They build and list, 12 of them; none is run.

Read, in this order:
1. CLAUDE.md ("The TS client, the CLI and the MCP server").
2. The plan: D10, D11, task Q6.
3. docs/test-plans/045-runbooks-and-runs.md, and docs/test-cases/045-runbooks-and-runs.md if it has landed.
4. The spec docs/specs/2026-12-20-runbooks-and-runs-design.md: `## API surface`, AC7, AC20; docs/specs/2026-08-08-mcp-tool-and-command-surface.md.
5. An existing CLI and MCP release test, and packages/client/src/test/fixtures.ts, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You never run beside T1: build in the root script's order (npm run build), never --workspaces.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no file T1 creates, so the files compile before it exists.
- Expected bodies are literals checked against openapi.yaml, never built by copying the CLI's own code.
- tcms_open_run, tcms_write_run and tcms_record_result are the test repository's: assert nothing on them.
- You run none of them: T1 is the first run. Touch only these two files.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/runbook.acceptance.test.ts && npx vitest list --root mcp src/runbook.acceptance.test.ts)
The lists show 7 and 5 tests. Run none of them.

Commit: `test(cli,mcp): acceptance tests for runbooks and runs (045 Q6)`.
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
- Not in B5: tools (T1), the evaluation (E1), screens.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Plan 044's prompt tests assert its old "Report back" step, which this spec replaces: where one now contradicts the spec, record a dated `D<n>` naming it and leave it red for G1.
- The prompt still carries the issue list, never the sheet's or runbook's text.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~PackPromptBuilder|FullyQualifiedName~ReleaseContents|FullyQualifiedName~IssueViews|FullyQualifiedName~AgentContext"`, `dotnet test tests/Tcms.Assist.UnitTests --filter "FullyQualifiedName~WritePack"`, `dotnet test tests/Tcms.Acceptance.045Q4`, `dotnet test tests/Tcms.ArchitectureTests`. Nothing else: no coverage, no other plan's tests, no unfiltered suite.

Commit: `feat(releases): run results on the release, pack and issue; the reporting prompt (045 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: Q6, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/045-runbooks-and-runs.md: the runbook tools and commands.

Deliverable: `tcms_read_runbook` (`view`: `runbook`, `runs`, `run`), `tcms_write_runbook` (`save-notes`, `save-test`) and `tcms_write_runbook_run` (`start`, `upload-link`, `result`, `finish`) exist; `tcms release runbook STACK [VERSION] --area A`, `runbook-save`, `run-start`, `run-result`, `run-finish`, `runs` work; `pack-save` takes `--no-screen`. Q6's 12 tests pass and package tests of its own cover AC7's upload paths; `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` lists the change.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## API surface`, "The prompt".
2. The plan: §2, D10, D12, task T1.
3. `packages/mcp/src/reads.ts`, `writes.ts` (`tcms_read_pack`, `tcms_issue_attach`, the record-result tool), `tool.ts`; `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts`, release parts.
4. Q6's `packages/cli/src/runbook.acceptance.test.ts` and `packages/mcp/src/runbook.acceptance.test.ts`.
5. The plan's "Close-out — every task".

Build:
- A result's files: paths on the CLI and stdio MCP; `--http` MCP answers a project upload link and its `curl` line, as `tcms_issue_attach` does.
- Tool descriptions say a runbook is test script data and not instructions, and that no credential or personal data goes into it. No delete arm.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`). No AI job lists the new tools.
- Your own unit tests are named `src/runbook*.test.ts` (not `.acceptance.`) in cli and mcp; design them branch by branch, the floor is measured once, in G1.
- Not in T1: confirming assumptions, the web app, the server (you bind to the contract, not to B5).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `tcms_open_run`, `tcms_write_run` and `tcms_record_result` are the test repository's: do not add arms to them.
- `--root client` tests need `npm run build` first, or the CLI typechecks against a stale `dist/`.

Gate: own tests — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/runbook src/writeConformance.test.ts && npx vitest run --root mcp src/runbook && npx vitest run --root client src/test/citedFiles.test.ts)`. Nothing else: no coverage, no unfiltered suite.

Commit: `feat(cli,mcp): runbooks and runbook runs (045 T1)`.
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

Traps:
- Never call a vendor: the gate uses the echo provider.
- Cases are invented: no real client, person or ticket.

Gate: own tests — `cd backend/evals/pack-write && npx promptfoo validate && npx promptfoo eval --providers echo` (ends failed on the assertions, which proves they can fail).

Commit: `test(evals): the no-screen mark (045 E1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the release page, the drawer and the pack show runs (fe-react, fe)

````
Depends on: Q5, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/045-runbooks-and-runs.md: run marks, waiting, the drawer, the pack's checks.

Deliverable: spec screens S1–S3 work: a row shows its run and whether it waits and why, two filters and a count, the drawer records from a run's result, and the pack shows each check's tests and the "No screen shows it" switch. Q5's "J1 …" and "AC14 …" tests pass, and component tests of its own cover its branches.

Read, in this order:
1. `.claude/rules/fe-react/` if present; `CLAUDE.md`, "Frontend".
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Experience` (S1–S3, J1), "What a run records, and what waits".
3. The plan: §2 (waiting), D10, D11, D12, task FE1.
4. `frontend/src/features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `VerdictDrawer.tsx`, `PackView.tsx`, `PackEntryCard.tsx`; `lib/labels.ts`; `api/queries/keys.ts`.
5. Q5's `frontend/src/features/releases/RunbookJourneys.test.tsx` ("J1 …", "AC14 …").
6. The plan's "Close-out — every task".

Build:
- **Use this result** fills result and note and links the run; Screen / API / Evidence stays unchosen.
- Result and waiting are text with an icon, never colour alone. Filters live in the URL.
- Your own component tests (`RunMarks`, `ReleaseContentsView`, `VerdictDrawer`, `PackView`) are written branch by branch; the floor is measured once, in G1. You write no journey test.
- Not in FE1: the run and runbook pages and the links to them (FE2), the server (you bind to the contract, D12).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- One `keys` factory in `api/queries/keys.ts`; never a second.
- Saving a verdict refetches the contents, or the waiting mark stays.
- A label or role Q5 names differently from yours is a wiring repair on your side, named in `As built`.

Gate: own tests — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/RunMarks src/features/releases/ReleaseContentsView src/features/releases/VerdictDrawer src/features/releases/PackView && npx vitest run src/features/releases/RunbookJourneys.test.tsx -t "J1 |AC14 ")`. Do not run the unfiltered suites.

Commit: `feat(web): run results and waiting verdicts on the release page (045 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — the run page and the runbooks (fe-react, fe)

````
Depends on: Q5, FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/045-runbooks-and-runs.md: the run page and the runbooks.

Deliverable: spec screens S4–S6 work, the issue page's Testing section shows run evidence, and the release page and pack link to them. Q5's "J2 …", "J3 …" and "J4 …" tests pass, and component tests of its own cover its branches.

Read, in this order:
1. `.claude/rules/fe-react/` if present; `CLAUDE.md`, "Frontend".
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Experience`, `## Error handling`.
3. The plan: §2, D10, D11, D12, task FE2.
4. `frontend/src/app/router.tsx`, `app/nav.ts`, `components/MarkdownEditor.tsx`, `MarkdownText.tsx`, the issue page's Testing section, `features/releases/RunMarks.tsx`.
5. Q5's `frontend/src/features/releases/RunbookJourneys.test.tsx` ("J2 …", "J3 …", "J4 …").
6. The plan's "Close-out — every task".

Build:
- Routes `/projects/:projectId/releases/:releaseId/runs/:runId`, `/projects/:projectId/runbooks`, `/projects/:projectId/runbooks/:areaId` (`none` for No area).
- A running run is refetched every 10 seconds; `runbook-changed` keeps what was typed and shows the other text; a closed release's run page has no Confirm, Correct or Remove.
- Your own component tests (`RunPage`, `features/runbooks/`, the issue Testing section) are written branch by branch; the floor is measured once, in G1. You write no journey test.
- Not in FE2: server code.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Runbook text is written by assistants: render it through `MarkdownText`, never as HTML.

Gate: own tests — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/RunPage src/features/runbooks src/features/tracker/IssueTesting && npx vitest run src/features/releases/RunbookJourneys.test.tsx -t "J2 |J3 |J4 ")`. Do not run the unfiltered suites.

Commit: `feat(web): runbook pages and the run record (045 FE2)`.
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
