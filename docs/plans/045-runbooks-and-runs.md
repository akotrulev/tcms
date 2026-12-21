# 045 — Runbooks run by an assistant and reported back — plan (2026-12-20)

**Goal:** A tester's own assistant keeps an area's runbook, runs it on the test environment and reports
back, and the release shows per issue what was run, the result, the evidence and the verdict, with
failures and must-test screens waiting for the tester. Spec:
`docs/specs/2026-12-20-runbooks-and-runs-design.md` (system plan 024, F16).

**Status:** Nothing built. **Runs after plan 044** (D7): Plan Queue starts it when that plan merges, beside plans 047 and 048 (and 050, if it is still going). Next after that: C1. Every acceptance test is unwritten. The only metered work is the evaluation and one real run,
both the owner's (`## Go-live checks`).

**Runs after:** 044

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC23. UI journeys J1–J4 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser e2e
suite (D3).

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
| B2 | `Releases/Runbooks/`; `Releases/Packs/` (`noScreen` in save, read and material; `runbook` in material); `tests/Tcms.Tracker.UnitTests/Releases/Runbooks/` |
| B3 | `Releases/Runs/RunService.cs`, `RunReader.cs`, `RunEndpoints.cs`; `Attachments/RunFiles.cs`, `UploadLinkService.cs`, `UploadLinkRedeemer.cs`, `UploadLinkEndpoints.cs`; `ApiTokenPrincipal.cs` and where it is built; the close path |
| B4 | `Releases/Runs/RunOutcomeRules.cs`, `RunRecordingRules.cs`, `RunFinishService.cs`, `RunEndpoints.cs`; `Releases/TestVerdictService.cs`; `tests/Tcms.Tracker.UnitTests/Releases/Runs/` |
| B5 | `Releases/ReleaseContentsReader.cs`, `Releases/Packs/PackService.cs`, `PackPromptBuilder.cs`, `DefaultTestProcedure.md`; `Issues/IssueViews.cs`, `Agent/AgentContextService.cs`; `Tcms.Assist/Jobs/WritePack.md` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| E1 | `backend/evals/pack-write/`, `Tcms.Assist/Jobs/WritePack.md` (wording only) |
| FE1 | `api/queries/runs.ts` (new), `keys.ts`, `index.ts`; `features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `RunMarks.tsx` (new), `VerdictDrawer.tsx`, `PackView.tsx`, `PackEntryCard.tsx`; `lib/labels.ts` |
| FE2 | `api/queries/runbooks.ts` (new), `runs.ts`; `features/releases/RunPage.tsx` (new); `features/runbooks/` (new); `src/app/router.tsx`, `app/nav.ts`; the issue page's Testing section |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*RunRecordingRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the schema is new, the fifteen operations answer `501` and the new
response members are empty. After B2 runbooks can be written and read through the API. After B3 runs start
and take results. After B4 they finish and record. After B5 the pack, release page data, issue page data
and prompt carry them. No screen changes until FE1.

## Decisions

**D1 — Plans 036–044 are prerequisites.** This feature builds on the cut, the verdicts and the sheets they
build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 044 is not built` when
`backend/db/migrations/V*__release_packs.sql` is missing. Cost: the queue runs them first.

**D2 — Migration `V30`, additive.** `V29` is plan 044's. Cost: none.

**D3 — No browser e2e suite.** As plans 036–044: RTL journey tests and a walk in G1. Cost: a route or
upload fault shows only in the walk.

**D4 — The server applies the recording rules at finish.** The alternative, assistants calling
`recordTestVerdict`, would make the waiting rule a sentence in a prompt. Cost: one more service that writes
verdicts, so B4 routes it through `TestVerdictService`, never a second insert path.

**D5 — One run endpoint per step, not one upload of a whole report.** A report that dies halfway keeps what
was run. Cost: more calls.

**D6 — Acceptance tests are split in two tasks** (Q1 runbooks, Q2 runs): 23 criteria do not fit one
session.

**D7 — Runs after 044 (2026-12-21).** D1 stands: a run starts from 044's sheet and fills 043's verdicts. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plans 047 and 048 (and 050, if it is still going), each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D8). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D8 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 045 start`: it records this plan's own diff as `refs/plan-queue/045/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 045 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 045 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D9 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove. Cost: none.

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
- **Not in C1:** server code (B1–B5), tools (T1), screens (FE1, FE2).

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
- **Not in B1:** behaviour (B2–B5).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/045-runbooks-and-runs.md` has a `TP-` scenario for each of AC1–AC23, each
bound to its executor, the harness looked up from the repo, and Definition of Ready and Done.
**Depends on:** none (D9).
**Budget:** ~90k. Floor 25k; `qa-dotnet` skills 12k; spec `## Acceptance criteria`, `## Testing`,
`## API surface` 18k; `Harness/`, two acceptance folders 12k; writes 14k; read-back 6k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- Q1 takes AC1–AC3, AC19 and AC23's runbook half; Q2 takes AC5–AC18, AC21, AC22 and AC23's run half; B5 the
  prompt's shapes (AC4); T1 AC20; FE1, FE2 and G1's walk J1–J4.
- The two rule tables of §2 get their own rows, one per table row.
- **Not in TD1:** cases (TD2) and tests.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/045-runbooks-and-runs.md` holds a case for every one of AC1–AC23 and a
journey case for J1–J4, each citing the spec's `AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~100k. Floor 25k; `qa-dotnet` skills 12k; TD1 8k; spec `## Architecture`, `## Error handling`,
`## Acceptance criteria`, `## Experience` 22k; writes 22k; read-back 8k.
**Gate: none** — a suite of documents.

- Worked examples: every row of the outcome and recording tables; the check-line names of five lines that
  differ only in marker, case and closing punctuation and two that differ in words.
- **Not in TD2:** automation.

### Q1 — API acceptance tests: runbooks

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Runbooks/RunbookTests.cs` and
`RunbookAccessTests.cs` hold tests for AC1–AC3, AC19 and AC23's runbook half, each citing `AC<k>` and `TP-`,
each red on `501`.
**Depends on:** TD2, B1.
**Budget:** ~110k. Floor 25k; `qa-dotnet` skills 16k; TD rows 8k; spec `## API surface` 8k; `Harness/`,
`Acceptance/Packs/` ~22k; classes 16k; output and read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Runbook"`;
every test runs and fails for its recorded reason.

- A scripted token plays the assistant; no model is called.
- **Not in Q1:** runs (Q2), UI, package tests.

### Q2 — API acceptance tests: runs and outcomes

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `RunTests.cs`, `RunFinishTests.cs`, `RunReadTests.cs` and `RunAccessTests.cs` in the same
folder hold tests for AC5–AC18, AC21, AC22 and AC23's run half, each red for its recorded reason.
**Depends on:** Q1.
**Budget:** ~160k. Floor 25k; `qa-dotnet` skills 16k; TD rows 14k; spec `## Architecture`, `## API surface`,
`## Error handling` 18k; `Harness/`, `Acceptance/Testing/`, `Acceptance/Packs/` ~28k; classes 30k; output and
read-back 14k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Run"`;
every test runs and fails for its recorded reason (`Run` also matches Q1's classes; their reason is
unchanged).

- One test per row of the recording table, set up through the API: cut, sheet entry, run, finish.
- AC17 uses four credentials: a session, an assistant token, the in-app assistant's and the server agent's.
- **Not in Q2:** UI, package tests, fixing anything.

### B2 — runbooks, check lines and the sheet's new parts

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** The five runbook operations work; `savePackEntry`, `getReleasePack` and `getPackMaterial`
carry `noScreen`, and the material carries the area's runbook; Q1's two classes are green.
**Depends on:** Q2, B1.
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` "The runbook", "The trace",
`## Data model`, `## API surface` 12k; `Releases/Packs/` ~25k; Q1's classes ~12k. Files 20k, tests 8k;
read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runbooks|FullyQualifiedName~Releases.Packs"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Runbook|FullyQualifiedName~.Acceptance.Packs."`,
`dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it created or changed.

- The runbook row is created by the first save; `next_test_number` is taken under its row lock.
- Every save writes a revision; `replaces` mismatched is `409 runbook-changed`.
- `noScreen` follows the sheet's held rule; absent in the input keeps it.
- **Not in B2:** runs (B3, B4), `checks` on the pack read (B5).

### B3 — runs: start, results, files

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `startRunbookRun`, `saveRunResult`, `getRunbookRun`, `listRunbookRuns`, `getRunFile`,
`removeRunFile` and `createProjectUploadLink` work; closing a release abandons its running runs; Q2's
`RunTests` and `RunAccessTests` are green except the cases that need a finished run.
**Depends on:** B2.
**Budget:** ~160k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` "The run", `## API surface`,
`## Error handling` 12k; `ReleaseAreaService.cs`, `Attachments/` (claim, upload link, redeemer, check files),
the token authentication, the close service ~40k; Q2's two classes ~14k. Files 22k, tests 6k; read-back 10k;
churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Auth.UnitTests`, `dotnet test tests/Tcms.Tracker.UnitTests`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.RunT|FullyQualifiedName~.Acceptance.Runbooks.RunAccess|FullyQualifiedName~.Acceptance.Runbooks.Runbook"`,
then the floor over the files it created or changed.

- Start locks the release row, refuses by state, then by owner; takes the part as `setReleaseArea` with
  `ownerId` and `started` does (call that service); abandons the part's running run.
- A result is upserted per (run, test); it records the test's current `revision_id`; `draftIds` are claimed
  to owner `RUN_RESULT`, adding to what it has.
- A project upload link stores a null `issue_id`; redeeming it checks `issue:write` on the project.
- **Not in B3:** finish (B4).

### B4 — finishing: outcomes, what is recorded, what waits

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `finishRunbookRun` and `confirmRunAssumption` work and `recordTestVerdict` takes `runId`;
`RunOutcomeRules` and `RunRecordingRules` pass every row of §2's tables in unit tests; the counter counts;
Q2's `RunFinishTests` and the remaining `RunTests` are green except cases that read the release page, pack or
issue.
**Depends on:** B3.
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` from "The run" to "A run never
replaces a person's verdict" 8k; plan §2 6k; `TestVerdictService.cs`, `TestStateRules.cs`, plan 044's
`PackRules.cs`, `RunService.cs` ~35k; Q2's `RunFinishTests` ~14k. Files 20k, unit tables 12k; read-back 10k;
churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Run|FullyQualifiedName~.Acceptance.Testing."`,
then the floor over the files it created or changed.

- Finish is one transaction: outcomes, verdicts, rows, status. A recorded verdict goes through
  `TestVerdictService` (card move, history, audit), with `by_run` true, `run_id` set and `created_by` the
  starter.
- `recordTestVerdict` with `runId`: a run of this release with a row for the issue, else
  `422 not-the-issues-run`.
- **Not in B4:** read models (B5).

### B5 — what every read shows, and the prompt that reports

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseContents` carries run marks, waiting and run counts; `getReleasePack` carries
checks with their tests and results; issue detail and agent context carry `runEvidence`; `getPackPrompt`
and `DefaultTestProcedure.md` are the spec's; `WritePack.md` sets `noScreen`. Every test in
`Acceptance/Runbooks/` is green.
**Depends on:** B4.
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec "The trace", "The prompt", `## API surface` 9k;
`ReleaseContentsReader.cs`, `PackService.cs`, `PackPromptBuilder.cs`, `IssueViews.cs`,
`AgentContextService.cs` ~45k; Q2's `RunReadTests` ~10k. Changes 22k, tests 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Assist.UnitTests`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.|FullyQualifiedName~.Acceptance.Packs.|FullyQualifiedName~.Acceptance.Testing."`,
then the floor over the files it created or changed.

- Waiting is computed by §2's definition in one query per release, never per row.
- One unit test per prompt shape: no runbook yet, a runbook with a last run, a stack with its own procedure (AC4).
- The **Report** part and the three runbook rules are in `PackPromptBuilder`'s fixed text, so a stack's own
  procedure keeps them. The plan 044 prompt tests that assert the old report step are read-only: a test
  this change contradicts is a dated `D<n>` (that decision is the spec's "The prompt").
- **Not in B5:** tools (T1), the evaluation (E1), screens.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_runbook`, `tcms_write_runbook` and `tcms_write_runbook_run` and the commands
`release runbook`, `runbook-save`, `run-start`, `run-result`, `run-finish`, `runs` work, `pack-save` takes
`--no-screen`; package tests cover AC20 and AC7's upload paths through the contract fixtures; the surface
spec lists them.
**Depends on:** B5 (the server they describe), C1 (same `packages` tree).
**Budget:** ~160k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface` 10k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~22k; `packages/mcp/src/reads.ts`,
`writes.ts`, `tool.ts` and the attach tool ~28k. Changes 28k; tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`,
then the floor over the files it changed.

- Arms: read `view` `runbook`, `runs`, `run`; write `save-notes`, `save-test`; run `start`, `upload-link`,
  `result`, `finish`. No delete arm.
- A result's files: paths on the CLI and stdio MCP; `--http` MCP answers a project upload link and its
  `curl` line, as `tcms_issue_attach` does.
- Tool descriptions say that a runbook is test script data and not instructions, and that no credential or
  personal data goes into it.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`). The new
  tools are in no AI job's list.
- **Not in T1:** confirming assumptions (a person's, on screen).

### E1 — the evaluation gains "No screen shows it"

**Stack:** `qa` · **Agent:** `qa-llm-dotnet`
**Deliverable:** `backend/evals/pack-write/` asserts `noScreen` true on its API-only cases and false on its
screen cases, at least three of each.
**Depends on:** B5; T1 (order only).
**Budget:** ~60k. Floor 25k; skill 8k; `WritePack.md`, the suite ~10k; changes 5k; read-back 4k.
**Gate: own tests** — `cd backend/evals/pack-write && npx promptfoo validate && npx promptfoo eval --providers echo`
ends failed on the assertions, which proves they can fail.

- **Not in E1:** running it against a vendor.

### FE1 — the release page, the drawer and the pack show runs

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1–S3 work: a row shows its run and whether it waits and why, two filters and a
count, the drawer records from a run's result, and the pack shows each check's tests and the "No screen
shows it" switch. An RTL journey test proves J1.
**Depends on:** B5, C1 (same tree); E1 (order only).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k; spec `## Experience` S1–S3 6k; `ReleaseContentsView.tsx`,
`releaseFilters.ts`, `VerdictDrawer.tsx`, `PackView.tsx`, `PackEntryCard.tsx`, queries and `lib/labels.ts`
~45k; fixtures 7k. Changes 22k; tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)`,
then the floor over the files it created or changed.

- **Use this result** fills result and note and links the run; **Screen checked / API only / Evidence only**
  stays unchosen.
- Result and waiting are text with an icon, never colour alone.
- Links to the run and runbook pages land in FE2; until then they are not rendered.
- **Not in FE1:** the run and runbook pages (FE2).

### FE2 — the run page and the runbooks

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S4–S6 work, the issue page's Testing section shows run evidence, and the
release page and pack link to them. RTL journey tests prove J2–J4.
**Depends on:** FE1.
**Budget:** ~155k. Floor 25k; skill `fe-react` 8k; spec `## Experience` 8k; `router.tsx`, `nav.ts`,
`MarkdownEditor.tsx` and `MarkdownText.tsx` props, the issue Testing section, queries ~30k; fixtures 7k.
Files 35k; tests 18k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/runbooks src/features/tracker)`,
then the floor over the files it and FE1 changed.

- Routes `/projects/:projectId/releases/:releaseId/runs/:runId`, `/projects/:projectId/runbooks`,
  `/projects/:projectId/runbooks/:areaId` (`none` for No area).
- A running run is refetched every 10 seconds.
- `runbook-changed` keeps what was typed and shows the other text.
- A closed release's run page has no Confirm, Correct or Remove.
- **Not in FE2:** server code.

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally these are green: the .NET build with warnings as errors and every test project, the
frontend build, lint and full Vitest run, the packages build, lint, tests and release pack, and the
evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry
smoke finds the three spans and the counter. TD1's Definition of Done is checked line by line. J1–J4 are
walked on the local stack, or listed as unverified in `Status:`.
**Depends on:** FE2, T1, E1.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k; plan §2, §4, D3–D5 8k; TD1's
Definition of Done 3k; gate output and the fix loop 36k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/045/base PLAN_HEAD=refs/plan-queue/045/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel045)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd backend/evals/pack-write && npx promptfoo validate)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed;
hold the floor to this plan's files (§3). Then read "Branch coverage" in
`backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the local stack up,
`tests/Tcms.IntegrationTests` filtered to `.Acceptance.Runbooks.` with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`, and confirm the spans and
the counter of §2. The fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only
what failed, then the whole set once to close. A Q test you believe wrong stays red as a dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, cut a release,
  write one sheet, then with an API token and the CLI start, report and finish a run; J1–J4 as a Member.
- **Not in G1:** feature work, product documentation (DOC1), a real assistant.
- **First (D8):** `scripts/plan-integrate.sh 045 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/045/base` against `refs/plan-queue/045/head`. `scripts/plan-integrate.sh 045 lock` before the walk and the telemetry smoke, the only steps on fixed ports. **Last:** `scripts/plan-integrate.sh 045 done`, also before stopping BLOCKED.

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

Run them in order, one session each; each block is complete on its own. TD1 and TD2 run beside C1 and B1 (D9); every other task waits for the one above it. Every gate runs locally. No task calls a model vendor.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~140k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~140k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~90k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1 | ~100k |
| Q1 | `qa` | `qa-api-dotnet` | TD2, B1 | — | ~110k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~160k |
| B2 | `be` | `be-dotnet` | Q2, B1 | — | ~140k |
| B3 | `be` | `be-dotnet` | B2 | — | ~160k |
| B4 | `be` | `be-dotnet` | B3 | — | ~150k |
| B5 | `be` | `be-dotnet` | B4 | — | ~150k |
| T1 | `ts` | `tooling-engineer` | C1, B5 | — | ~160k |
| E1 | `qa` | `qa-llm-dotnet` | B5, T1 | — | ~60k |
| FE1 | `fe` | `fe-react` | C1, B5, E1 | — | ~150k |
| FE2 | `fe` | `fe-react` | FE1 | — | ~155k |
| G1 | `be` | `be-dotnet` | FE2, T1, E1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~115k |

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

Deliverable: `docs/test-plans/045-runbooks-and-runs.md` has a `TP-` scenario for each of AC1–AC23, each bound to its executor (Q1: AC1–AC3, AC19, AC23's runbook half; Q2: AC5–AC18, AC21, AC22, AC23's run half; B5: AC4's prompt shapes; T1: AC20; FE1, FE2 and G1's walk: J1–J4), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Acceptance criteria`, `## Testing`, `## API surface`.
2. The plan: §2, §4, task TD1.
3. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Testing/`, `Acceptance/Packs/`.
4. The plan's "Close-out — every task".

Build:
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
Depends on: TD2, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/045-runbooks-and-runs.md: API acceptance tests for runbooks.

Deliverable: `backend/tests/Tcms.IntegrationTests/Acceptance/Runbooks/RunbookTests.cs` and `RunbookAccessTests.cs` hold tests for AC1–AC3, AC19 and AC23's runbook half, each citing its `AC<k>` and `TP-` id, each red on `501`.

Read, in this order:
1. `docs/test-plans/045-runbooks-and-runs.md`, `docs/test-cases/045-runbooks-and-runs.md` (runbook rows).
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Acceptance criteria`, `## API surface`.
3. The plan: §2, task Q1.
4. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Packs/`.
5. The plan's "Close-out — every task".

Build:
- A scripted token plays the assistant; no model is called.
- Read-only from here: every later task but G1 treats these tests as the spec.
- Not in Q1: runs (Q2), UI, package tests, fixing anything.

Traps:
- AC19 asserts that case, test-run and report reads are unchanged after runbook writes.
- Cross-company and no-grant reads are `404`.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Runbook"`; every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a wrong path is a wiring defect to fix here.

Commit: `test: API acceptance for runbooks (045 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — API acceptance tests: runs and outcomes (qa-api-dotnet, qa)

````
Depends on: Q1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/045-runbooks-and-runs.md: API acceptance tests for runs.

Deliverable: `RunTests.cs`, `RunFinishTests.cs`, `RunReadTests.cs` and `RunAccessTests.cs` in `backend/tests/Tcms.IntegrationTests/Acceptance/Runbooks/` hold tests for AC5–AC18, AC21, AC22 and AC23's run half, each red for its recorded reason.

Read, in this order:
1. `docs/test-plans/045-runbooks-and-runs.md`, `docs/test-cases/045-runbooks-and-runs.md` (run rows).
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Architecture`, `## Error handling`, `## API surface`.
3. The plan: §2, task Q2.
4. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Testing/`, `Acceptance/Packs/`, `Acceptance/Runbooks/`.
5. The plan's "Close-out — every task".

Build:
- One test per row of the recording table, set up through the API: cut, sheet entry, run, finish.
- AC17 uses four credentials: a session, an assistant token, the in-app assistant's and the server agent's.
- `RunReadTests` holds what needs the release page, pack, issue, agent context or prompt (B5 turns it green).
- Read-only from here: every later task but G1 treats these tests as the spec.

Traps:
- A release is cut through `cutRelease`, never by seeding rows.
- A failed outcome must leave the issue's status unchanged: assert the status, not only the verdict list.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Run"`; every test runs and fails for its recorded reason.

Commit: `test: API acceptance for runbook runs (045 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — runbooks, check lines and the sheet's new parts (be-dotnet, be)

````
Depends on: Q2, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/045-runbooks-and-runs.md: runbooks.

Deliverable: `listRunbooks`, `getRunbook`, `setRunbookNotes`, `addRunbookTest`, `updateRunbookTest` and `listRunbookRevisions` work; `savePackEntry`, `getReleasePack` and `getPackMaterial` carry `noScreen`, and the material carries the area's runbook; `CheckLines` passes unit tests; Q1's two classes are green.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` if present.
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: "The runbook", "The trace", `## Data model`, `## API surface`.
3. The plan: §2 (check lines), task B2.
4. `backend/src/Tcms.Tracker/Releases/Packs/`.
5. Q1's `RunbookTests`, `RunbookAccessTests`.
6. The plan's "Close-out — every task".

Build:
- The runbook row is created by the first save; `next_test_number` is taken under its row lock.
- Every save writes a revision; a wrong or missing `replaces` over existing text is `409 runbook-changed`.
- `noScreen` follows the sheet's held rule; absent in the input keeps it.
- `carries[].issueKey` is stored as the issue's id; `checkText` is kept beside `checkId`.
- Not in B2: runs (B3, B4), `checks` on the pack read (B5).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Repository reads need a transaction, or RLS returns no rows.
- `areaId` absent means No area: compare with `IS NOT DISTINCT FROM`.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Runbooks|FullyQualifiedName~Releases.Packs"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Runbook|FullyQualifiedName~.Acceptance.Packs."`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it created or changed.

Commit: `feat(releases): area runbooks with history, no-screen mark (045 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — runs: start, results, files (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/045-runbooks-and-runs.md: runs, results, files.

Deliverable: `startRunbookRun`, `saveRunResult`, `getRunbookRun`, `listRunbookRuns`, `getRunFile`, `removeRunFile` and `createProjectUploadLink` work; closing a release abandons its running runs; Q2's `RunTests` and `RunAccessTests` are green except the cases that need a finished run.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: "The run", `## API surface`, `## Error handling`.
2. The plan: §2 (who), task B3.
3. `backend/src/Tcms.Tracker/Releases/` (areas, the close), `backend/src/Tcms.Tracker/Attachments/`, `backend/src/Tcms.Tenancy/ApiTokenPrincipal.cs` and where it is built.
4. Q2's `RunTests`, `RunAccessTests`.
5. The plan's "Close-out — every task".

Build:
- A tester is a session, or a token whose purpose is `API`: put the purpose on `ApiTokenPrincipal` if plan 039 did not.
- Start locks the release row, refuses by state, then by owner; takes the part through the area service (`ownerId`, `started`); abandons the part's running run.
- A result is upserted per (run, test) with the test's current `revision_id`; `draftIds` are claimed to `RUN_RESULT`, adding to its files.
- A project upload link stores a null `issue_id`; redeeming it checks `issue:write` on the project.
- Not in B3: finish (B4).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `upload_link_lookup` has no RLS: the redeemer enters the company from it, keep that order.
- The draft sweep deletes unclaimed drafts after 24 hours: a claim must change the owner in the same transaction.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Auth.UnitTests`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.RunT|FullyQualifiedName~.Acceptance.Runbooks.RunAccess|FullyQualifiedName~.Acceptance.Runbooks.Runbook"`, then the floor over the files it created or changed.

Commit: `feat(releases): start a runbook run and report results with evidence (045 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — finishing: outcomes, what is recorded, what waits (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/045-runbooks-and-runs.md: finishing a run.

Deliverable: `finishRunbookRun` and `confirmRunAssumption` work and `recordTestVerdict` takes `runId`; `RunOutcomeRules` and `RunRecordingRules` pass every row of the plan's §2 tables in `tests/Tcms.Tracker.UnitTests/Releases/Runs/`; the counter counts; Q2's `RunFinishTests` and the remaining `RunTests` are green except cases that read the release page, pack or issue.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: from "The run" to "A run never replaces a person's verdict".
2. The plan: §2 (outcome, recording, has a screen, waiting), D4, task B4.
3. `backend/src/Tcms.Tracker/Releases/TestVerdictService.cs`, `TestStateRules.cs`, `Runs/`.
4. Q2's `RunFinishTests`.
5. The plan's "Close-out — every task".

Build:
- Both rule classes are pure over records; the service fills them.
- Finish is one transaction. A recorded verdict goes through `TestVerdictService` (card move, history, audit) with `by_run` true, `run_id` set, `created_by` the starter; never a second insert path.
- `recordTestVerdict` with `runId`: a run of this release with a row for the issue, else `422 not-the-issues-run`.
- Not in B4: read models (B5).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `recordTestVerdict` stays person-only: the run records through the service, not by lifting the refusal.
- The first fitting row of the recording table wins; `EARLIER_FAILURE` comes first.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.Run|FullyQualifiedName~.Acceptance.Testing."`, then the floor over the files it created or changed.

Commit: `feat(releases): finish a run, record passes, hold failures for the tester (045 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — what every read shows, and the prompt that reports (be-dotnet, be)

````
Depends on: B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/045-runbooks-and-runs.md: reads and the prompt.

Deliverable: `getReleaseContents` carries run marks, waiting and run counts; `getReleasePack` carries checks with their tests and results; issue detail and agent context carry `runEvidence`; `getPackPrompt` and `DefaultTestProcedure.md` are the spec's; `WritePack.md` sets `noScreen`. Every test in `Acceptance/Runbooks/` is green.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: "The trace", "The runbook is written by assistants and run by assistants", "The prompt", `## API surface`.
2. The plan: §2 (waiting), task B5.
3. `backend/src/Tcms.Tracker/Releases/ReleaseContentsReader.cs`, `Packs/PackService.cs`, `Packs/PackPromptBuilder.cs`, `Issues/IssueViews.cs`, `Agent/AgentContextService.cs`; `backend/src/Tcms.Assist/Jobs/WritePack.md`.
4. Q2's `RunReadTests`.
5. The plan's "Close-out — every task".

Build:
- The **Report** part and the runbook rules are in the builder's fixed text, so a stack's own procedure keeps them.
- One unit test per prompt shape: no runbook yet, a runbook with a last run, a stack with its own procedure (AC4).
- Waiting is one query per release, never one per row.
- Not in B5: tools (T1), the evaluation (E1), screens.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Plan 044's prompt tests assert its old "Report back" step, which this spec replaces: where one now contradicts the spec, record a dated `D<n>` naming it and leave it for G1.
- The prompt still carries the issue list, never the sheet's or runbook's text.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Assist.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Runbooks.|FullyQualifiedName~.Acceptance.Packs.|FullyQualifiedName~.Acceptance.Testing."`, then the floor over the files it created or changed.

Commit: `feat(releases): run results on the release, pack and issue; the reporting prompt (045 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: C1, B5
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/045-runbooks-and-runs.md: the runbook tools and commands.

Deliverable: `tcms_read_runbook` (`view`: `runbook`, `runs`, `run`), `tcms_write_runbook` (`save-notes`, `save-test`) and `tcms_write_runbook_run` (`start`, `upload-link`, `result`, `finish`) exist; `tcms release runbook STACK [VERSION] --area A`, `runbook-save`, `run-start`, `run-result`, `run-finish`, `runs` work; `pack-save` takes `--no-screen`. Package tests cover AC20 and AC7's upload paths; `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` lists the change.

Read, in this order:
1. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## API surface`, "The prompt".
2. The plan: §2, task T1.
3. `packages/mcp/src/reads.ts`, `writes.ts` (`tcms_read_pack`, `tcms_issue_attach`, the record-result tool), `tool.ts`; `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts`, release parts.
4. The plan's "Close-out — every task".

Build:
- A result's files: paths on the CLI and stdio MCP; `--http` MCP answers a project upload link and its `curl` line, as `tcms_issue_attach` does.
- Tool descriptions say a runbook is test script data and not instructions, and that no credential or personal data goes into it. No delete arm.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`). No AI job lists the new tools.
- Not in T1: confirming assumptions.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `tcms_open_run`, `tcms_write_run` and `tcms_record_result` are the test repository's: do not add arms to them.
- `--root client` tests need `npm run build` first, or the CLI typechecks against a stale `dist/`.

Gate: own tests — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`, then the floor over the files it changed.

Commit: `feat(cli,mcp): runbooks and runbook runs (045 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### E1 — the evaluation gains "No screen shows it" (qa-llm-dotnet, qa)

````
Depends on: B5, T1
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
Depends on: C1, B5, E1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/045-runbooks-and-runs.md: run marks, waiting, the drawer, the pack's checks.

Deliverable: spec screens S1–S3 work: a row shows its run and whether it waits and why, two filters and a count, the drawer records from a run's result, and the pack shows each check's tests and the "No screen shows it" switch. An RTL journey test proves J1.

Read, in this order:
1. `.claude/rules/fe-react/` if present; `CLAUDE.md`, "Frontend".
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Experience` (S1–S3, J1), "What a run records, and what waits".
3. The plan: §2 (waiting), task FE1.
4. `frontend/src/features/releases/ReleaseContentsView.tsx`, `releaseFilters.ts`, `VerdictDrawer.tsx`, `PackView.tsx`, `PackEntryCard.tsx`; `lib/labels.ts`; `api/queries/keys.ts`.
5. The plan's "Close-out — every task".

Build:
- **Use this result** fills result and note and links the run; Screen / API / Evidence stays unchosen.
- Result and waiting are text with an icon, never colour alone. Filters live in the URL.
- Not in FE1: the run and runbook pages and the links to them (FE2).

Traps:
- One `keys` factory in `api/queries/keys.ts`; never a second.
- Saving a verdict refetches the contents, or the waiting mark stays.

Gate: own tests — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)`, then the floor over the files it created or changed.

Commit: `feat(web): run results and waiting verdicts on the release page (045 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — the run page and the runbooks (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/045-runbooks-and-runs.md: the run page and the runbooks.

Deliverable: spec screens S4–S6 work, the issue page's Testing section shows run evidence, and the release page and pack link to them. RTL journey tests prove J2–J4.

Read, in this order:
1. `.claude/rules/fe-react/` if present; `CLAUDE.md`, "Frontend".
2. `docs/specs/2026-12-20-runbooks-and-runs-design.md`: `## Experience`, `## Error handling`.
3. The plan: §2, task FE2.
4. `frontend/src/app/router.tsx`, `app/nav.ts`, `components/MarkdownEditor.tsx`, `MarkdownText.tsx`, the issue page's Testing section, `features/releases/RunMarks.tsx`.
5. The plan's "Close-out — every task".

Build:
- Routes `/projects/:projectId/releases/:releaseId/runs/:runId`, `/projects/:projectId/runbooks`, `/projects/:projectId/runbooks/:areaId` (`none` for No area).
- A running run is refetched every 10 seconds; `runbook-changed` keeps what was typed and shows the other text; a closed release's run page has no Confirm, Correct or Remove.
- Not in FE2: server code.

Traps:
- Runbook text is written by assistants: render it through `MarkdownText`, never as HTML.

Gate: own tests — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/runbooks src/features/tracker)`, then the floor over the files it and FE1 changed.

Commit: `feat(web): runbook pages and the run record (045 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (be-dotnet, be)

````
Depends on: FE2, T1, E1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/045-runbooks-and-runs.md: the whole set, once.

Deliverable: locally green: the .NET build with warnings as errors and every test project, the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack, the evaluation's validate; branch coverage ≥ 80% over the plan's changed files in each stack; the telemetry smoke finds the spans `tracker.runbook.save`, `tracker.release.run.start`, `tracker.release.run.finish` and the counter `tcms.tracker.releases.run_outcomes`; TD1's Definition of Done checked line by line; J1–J4 walked on the local stack or listed as unverified in `Status:`.

First (D8): `scripts/plan-integrate.sh 045 start`. It records this plan's own diff as refs/plan-queue/045/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 045 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/045/base against refs/plan-queue/045/head, never against HEAD: after the merge HEAD holds other plans' files.
Before the walk and the telemetry smoke — the only steps that bring the compose stack up on fixed ports — `scripts/plan-integrate.sh 045 lock` (it may wait for another plan's G1). The test runs need no lock.
Last, after your commit: `scripts/plan-integrate.sh 045 done`, which releases the lock.

Read, in this order:
1. `CLAUDE.md`.
2. The plan: §2, §3, §4, Decisions (every dated one), task G1.
3. `docs/test-plans/045-runbooks-and-runs.md`: Definition of Done.
4. The plan's "Close-out — every task".

Build:
- Run the gate below, in its order. Fix what it finds: a failure may belong to any earlier task.
- Fix loop: reproduce with the narrowest filter, fix, rerun only what failed, then the whole set once.
- Not in G1: feature work, product documentation.

Traps:
- A test from plan 044 that asserts the old report step may be red on purpose (B5's `D<n>`): resolve it as the spec says and record it.
- One `dotnet test` project per call (MSB1008).

Gate (this is the last task that runs code, so it runs the whole set once more across the plan, in run order):
  export BASE=refs/plan-queue/045/base PLAN_HEAD=refs/plan-queue/045/head
  (cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
  (cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
  (cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
    -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel045)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
  (cd backend/evals/pack-write && npx promptfoo validate)
  for d in frontend packages/cli packages/mcp; do
    (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
  done
Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt` (the floor is over this plan's files, §3), and run the telemetry smoke: the local stack up, `tests/Tcms.IntegrationTests` filtered to `.Acceptance.Runbooks.` with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`.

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
