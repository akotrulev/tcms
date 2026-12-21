# 046 — Findings verified before they are logged — plan (2026-12-20)

**Goal:** What a test run found is kept in the cut release as a full report, and a person who checked it
turns it, with one confirmation, into a linked bug, a failed verdict or a link to the issue that already
describes it. Spec: `docs/specs/2026-12-20-findings-design.md` (system plan 024, F17).

**Status:** Nothing built. **Runs after plan 045** (D7): Plan Queue starts it when that plan merges, beside plans 047 and 048. Next after that: C1. Every acceptance test is unwritten. No task calls a model vendor; the one real
run is the owner's (`## Go-live checks`).

**Runs after:** 045

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. UI journeys J1–J4 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser e2e
suite (D3).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–045 were not on it: rows that
name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A run to hang a finding on, with its results and files | Plan 045: `runbook_run`, `runbook_run_result`, `Releases/Runs/`, owner `RUN_RESULT` | A record that names a run and a result | C1, B1, B2 |
| A full report, owner, status, notes | — (report files and a hand-built register in the team's own repository) | Two tables and their operations | B1, B2 |
| Creating the bug | `IIssueWriteService.CreateAsync` (`backend/src/Tcms.Tracker/Issues/IIssueWriteService.cs`); the `Bug` type is seeded by `tcms_seed_project_defaults` and nothing marks it as the bug type | A mark, a composed report, the link | B1, B3 |
| A failed verdict from a finding | Plan 043: `TestVerdictService.cs`, `release_check`; plan 045 adds `run_id` | `finding_id`, and the service called from logging | B1, B3 |
| Files on a finding that the bug shows | `AttachmentOwner` (`backend/src/Tcms.Storage/AttachmentOwner.cs`), `IssueFiles.RowsOf` (`backend/src/Tcms.Tracker/Attachments/IssueFiles.cs:47`) resolves an issue's and its comments' files only | Owner `FINDING`; an issue also serves the files of findings logged to it | B1, B2, B3 |
| An already-known issue | `searchIssues` (`Issues/IssueSearchService.cs`) matches key prefix and title substring | Similar issues for one finding | B3 |
| The findings on the release, run and issue pages | Plans 041, 043, 045 pages | Marks, lists, the dialog | B4, FE1, FE2 |
| The assistant records them | Plan 045's prompt drafts bugs for the tester to read; `tcms_write_runbook_run` | Two tools, four commands, the prompt's report part | B4, T1 |

## 2. The rules the tasks implement

The spec's `## Data model`, `## API surface`, `## Error handling` and `## Architecture` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration | `V31__findings.sql` |
| Tables | `release_finding`, `release_finding_note` |
| Columns changed | `release_check.finding_id`; `issue_type.is_defect`; `attachment.owner_type` allows `FINDING` (`AttachmentOwner.Finding`) |
| Code, `Tcms.Tracker/Releases/Findings/` | `FindingRules.cs`, `BugReportText.cs` (pure), `FindingService.cs`, `FindingReader.cs`, `FindingLogService.cs`, `SimilarReader.cs`, `FindingEndpoints.cs` |
| Code, `Tcms.Tracker/Attachments/` | `FindingFiles.cs` |
| Operations | `listFindings`, `createFinding`, `getFinding`, `updateFinding`, `assignFinding`, `addFindingNote`, `listSimilarToFinding`, `logFinding`, `closeFinding`, `reopenFinding`, `getFindingFile`, `removeFindingFile` |
| Tools | `tcms_read_findings`, `tcms_write_finding` |
| Problem types | `person-required`, `assistant-not-allowed` (403); `finding-changed`, `check-changed`, `not-your-draft` (409); `release-not-cut`, `release-frozen`, `not-a-release-issue`, `not-a-run-result`, `finding-incomplete`, `finding-question`, `finding-not-open`, `not-returnable`, `issue-not-open`, `not-a-duplicate-target`, `finding-logged` (422) |
| Audit | `release.finding_recorded`, `release.finding_ruled`, `release.finding_logged`, `release.finding_closed`, `release.finding_reopened` |
| Telemetry | spans `tracker.release.finding.create`, `tracker.release.finding.log`; counter `tcms.tracker.releases.findings` (tags `event`: `recorded`, `logged`, `closed`, `reopened`; `as`: `new_bug`, `returned`, `existing`, `not_a_bug`, `cannot_reproduce`, `duplicate`) |

**Who.** A **person** is `ITokenContext.Token == null`. A **tester** is a person, or a token whose purpose is
`API` (plan 045 puts the purpose on the principal). A token records and edits findings only on runs its own
person started, and may add a note to any. Verifying, ruling, changing `kind`, closing, reopening and assigning are a person's.

**Complete** (`FindingRules.Missing`), in this order:

| Missing | When |
|---|---|
| `STEPS`, `ACTUAL`, `ENVIRONMENT`, `BUILD`, `ACCOUNT` | the field is empty after trimming |
| `EVIDENCE` | no file of its own, none on the cited result, and no `no_file_reason` |
| `EXPECTED`, `DECIDED_BY` | kind `BUG` and the field is empty |

**Logging** (`FindingRules.CanLog`), checked in this order:

| Case | Refusal |
|---|---|
| status is not `OPEN` | `finding-not-open` |
| kind `QUESTION` | `finding-question` |
| anything missing | `finding-incomplete` |
| `RETURNED` and the release is closed | `release-frozen` |
| `RETURNED` and the found-in issue is not an issue for testing in this release whose type `is_defect` | `not-returnable` |
| `EXISTING` and the issue is an epic or in a `DONE`-kind status | `issue-not-open` |

**What each outcome writes**, in one transaction holding the finding's row (`SELECT … FOR UPDATE`):

| Outcome | Writes |
|---|---|
| `NEW_BUG` | an issue through `IIssueWriteService`: the project's `is_defect` type, `title` (the finding's unless sent), description from `BugReportText`, `priority` (sent, else severity), stack (`stackId` as sent: absent is none), area (`areaId` as sent: absent is none; a person's value, so confirmed), parent the found-in story's epic (a task's story's epic), no assignee, no release, not must-test |
| `RETURNED` | a `FAIL` verdict on the found-in issue through `TestVerdictService`: `checked` and `replaces` as sent, note `Finding <n>: <title>` and the `actual` text, `finding_id`, and `run_id` when the finding's run has a `runbook_run_issue` row for it |
| `EXISTING` | a comment on the issue: `Seen again by testing in <stack> <version> (finding <n>).` and `BugReportText` |

Then `status = LOGGED`, `issue_id`, `outcome`, `verified_by`, `verified_at`, `row_version + 1`, history on the
found-in issue and the logged one, audit, counter.

**Concurrency.** The column is `row_version`, the member on the wire `rowVersion`: on these shapes `version`
is the release's version string (D4).

**The report text** (`BugReportText`), Markdown, a section left out when its field is empty:

```markdown
## Steps to reproduce
<steps>

## Expected result
<expected>

Source: <decided_by>

## Actual result
<actual>

## Environment
<environment> · build <build> · account: <account>

## Evidence
![<name>](attachment:<id>)      an image
[<name>](attachment:<id>)       anything else

Found while testing <KEY> in <stack> <version> (finding <n>).
```

With no file the Evidence section holds `No file: <no_file_reason>`. With no found-in issue the last line is
`Found while testing <stack> <version> (finding <n>).`

**Ruling comment** on the found-in issue: `Finding <n> of <stack> <version> ruled a bug.` then the expected
result and `Source: <decided_by>`; or `… ruled not a bug.` then the close note.

**Similar** (`SimilarReader`): at most 5 issues, deduplicated, in this order: `SAME_SOURCE` (issues logged from
findings with the same found-in issue), `REPORTER` (`same_as_issue_id`), `TITLE` (open, non-epic, live issues
of the project whose title matches any word of three or more letters or digits:
`to_tsvector('simple', title) @@ to_tsquery('simple', 'a | b')`, ranked by `ts_rank`; the words are reduced
to letters and digits before the query is built). Done issues are left out of all three. At most 5 open
findings of the project with the same found-in issue, the finding itself excluded.

**Limits:** title 200; steps and actual 10 000; expected 4 000; decided by 2 000; environment 60; build 100;
account and no-file reason 500; note 10 000; close note 2 000; 20 files a finding, 100 MB each.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts`, label maps a new enum breaks |
| B1 | `backend/db/migrations/V31__findings.sql`; scaffolded `ReleaseFinding*.cs`, `ReleaseCheck*.cs`, `IssueType*.cs`; `AttachmentOwner.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where changed views are built; the ERD |
| B2 | `Releases/Findings/FindingRules.cs`, `FindingService.cs`, `FindingReader.cs`, `FindingEndpoints.cs`; `Attachments/FindingFiles.cs`; `tests/Tcms.Tracker.UnitTests/Releases/Findings/` |
| B3 | `Releases/Findings/BugReportText.cs`, `FindingLogService.cs`, `SimilarReader.cs`, `FindingEndpoints.cs`, `FindingRules.cs`; `Releases/TestVerdictService.cs`; `Attachments/IssueFiles.cs`, `IssueAttachmentService.cs`; the unit tests |
| B4 | `Releases/ReleaseContentsReader.cs`, `Releases/Runs/RunReader.cs`, `RunService.cs` (file removal), `Releases/Packs/PackPromptBuilder.cs`, `DefaultTestProcedure.md`; `Issues/IssueViews.cs`, `Agent/AgentContextService.cs` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/findings.ts` (new), `keys.ts`, `index.ts`; `features/releases/FindingsPage.tsx`, `FindingPage.tsx`, `IssueFindings.tsx` (new), `ReleaseContentsView.tsx`; `app/router.tsx`; `lib/labels.ts` |
| FE2 | `features/releases/VerifyFindingDialog.tsx` (new), `FindingPage.tsx`, `RunPage.tsx`, the close dialog; `api/queries/findings.ts`; the issue page in `features/tracker/` |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*FindingRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the schema is new, the twelve operations answer `501` and the new
response members are empty. After B2 findings can be recorded, completed and read through the API. After B3
they can be verified, ruled and closed. After B4 the release, run and issue reads and the prompt carry them.
No screen changes until FE1.

## Decisions

**D1 — Plans 036–045 are prerequisites.** A finding hangs on a run (045) and a verdict (043). C1 and B1 stop
with `PLAN_QUEUE: BLOCKED plan 045 is not built` when `backend/db/migrations/V*__runbooks.sql` is missing.
Cost: the queue runs them first.

**D2 — Migration `V31`, additive.** `V30` is plan 045's. Cost: none.

**D3 — No browser e2e suite.** As plans 036–045: RTL journey tests and a walk in G1. Cost: a route or upload
fault shows only in the walk.

**D4 — The concurrency member is `rowVersion`** (column `row_version`), because `version` on a finding's
shapes is the release's. Cost: none.

**D5 — Logging reuses the issue, comment and verdict services**, never a second insert path, so keys,
events, sorting, card moves and history happen as for any other write. Cost: B3 has to make those calls
join one transaction.

**D6 — Acceptance tests are split in two tasks** (Q1 reports, Q2 verifying): 18 criteria with their refusals
do not fit one session.

**D7 — Runs after 045 (2026-12-21).** D1 stands: a finding hangs on 045's run and 043's verdict. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plans 047 and 048, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D8). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D8 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 046 start`: it records this plan's own diff as `refs/plan-queue/046/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 046 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 046 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D9 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove. Cost: none.

## Answered questions (2026-12-20)

None: no direction question was open.

## Open questions

None.

## Go-live checks

The owner's, after G1; none blocks the queue.

- On the first real release, paste one area's prompt into an assistant and read the findings it wrote:
  whether each is complete, whether it wrote a question where nothing decides, and whether a second run added
  notes instead of duplicates. No automated test drives a real assistant.
- Open a logged bug as a developer and check the report and its screenshots read well on their own.

## 5. Tasks

### C1 — the contract: findings and the marks on every read

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`; both TypeScript copies are
regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~140k. Floor 25k; spec `## API surface`, `## Error handling` 14k; the release, run, verdict,
issue-detail and agent-context parts of `openapi.yaml` ~35k; both fixture factories' release parts ~15k.
Changes 30k; test and build output 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`,
`(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/tracker)`.

- First: without `backend/db/migrations/V*__runbooks.sql`, stop (D1).
- Twelve operations, the shared schemas, and the changed ones (`openFindingCount` on `ReleaseContents`;
  `findings` on `ReleaseIssue` and `RunbookRun`; `findings`, `loggedFrom` on issue detail; `findingId`,
  `findingNumber` on verdicts; `finding` on agent context `failedVerdict`).
- `rowVersion` is the concurrency member; `version` on these shapes is the release's version string (D4).
- Every new schema and inline object has its `required` array; nullable response members are required and
  nullable; `?` request members are not required.
- Each operation's description names its permission, whether it is tester-only or person-only, and its
  problem types.
- `npm run gen:api` in `frontend/` and `packages/client/`.
- **Not in C1:** server code (B1–B4), tools (T1), screens (FE1, FE2).

### B1 — V31, scaffolded entities, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `V31__findings.sql` creates the spec's `## Data model` and applies after `V30`; the two new
tables are forced-RLS, pass `SchemaConventionTests` and refuse a `LOGGED` row with no issue (a test in
`Schema/`); every project's `Bug` type reads `is_defect`, a new project's included; the C# models are
regenerated; the twelve operations answer `501`; new response members serve zero or empty; the build is
green.
**Depends on:** C1.
**Budget:** ~130k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k; spec `## Data model` 6k;
plans 043 and 045's migrations, the latest `tcms_seed_project_defaults`, `tools/scaffold.sh`,
`tools/Tcms.ContractGen`, the stub table ~28k. SQL 8k, scaffold output 10k, compile fixes 8k; test output 8k;
churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.Storage.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

- First: without `V*__runbooks.sql`, stop (D1).
- The column is `row_version` (D4).
- `tcms_seed_project_defaults` is restated from its newest definition (grep the migrations; do not copy
  `V13`'s), with `is_defect` true for `Bug`.
- Entities through `tools/scaffold.sh`, never by hand. `docs/specs/2026-07-30-tcms-erd.md` gains the tables.
- `AttachmentOwner.Finding` and the widened check, held equal by the existing test.
- **Not in B1:** behaviour (B2–B4).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/046-findings.md` has a `TP-` scenario for each of AC1–AC18, each bound to
its executor, the harness looked up from the repo, and Definition of Ready and Done.
**Depends on:** none (D9).
**Budget:** ~85k. Floor 25k; `qa-dotnet` skills 12k; spec `## Acceptance criteria`, `## Testing`,
`## API surface` 15k; `Harness/`, two acceptance folders 12k; writes 12k; read-back 6k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- Q1 takes AC1–AC5, AC18 and the recording half of AC11 and AC12; Q2 takes AC6–AC10, AC13, AC14, AC16 and the
  deciding half of AC11 and AC12; T1 AC15; FE2 AC17; FE1, FE2 and G1's walk J1–J4.
- §2's "Complete" and "Logging" tables get their own rows, one per table row.
- **Not in TD1:** cases (TD2) and tests.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/046-findings.md` holds a case for every one of AC1–AC18 and a journey case
for J1–J4, each citing the spec's `AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~95k. Floor 25k; `qa-dotnet` skills 12k; TD1 7k; spec `## Architecture`, `## Error handling`,
`## Acceptance criteria`, `## Experience` 20k; plan §2 5k; writes 20k; read-back 8k.
**Gate: none** — a suite of documents.

- Worked examples: every row of §2's "Complete" and "Logging" tables; the composed bug text of one report
  with an image and a log file, and of one with a no-file reason, both as literals.
- **Not in TD2:** automation.

### Q1 — API acceptance tests: reports, lists, notes, files

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Findings/FindingReportTests.cs` and
`FindingAccessTests.cs` hold tests for AC1–AC5, AC18 and the recording half of AC11 and AC12, each citing
`AC<k>` and `TP-`, each red on `501`.
**Depends on:** TD2, B1.
**Budget:** ~130k. Floor 25k; `qa-dotnet` skills 16k; TD rows 10k; spec `## API surface` 9k; `Harness/`,
`Acceptance/Runbooks/`, `Acceptance/Media/` ~26k; classes 22k; output and read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.FindingReport|FullyQualifiedName~.Acceptance.Findings.FindingAccess"`;
every test runs and fails for its recorded reason.

- A scripted token plays the assistant; no model is called. A run is set up through the API as
  `Acceptance/Runbooks/` does.
- AC11 uses four credentials: a session, an assistant token, the in-app assistant's and the server agent's.
- **Not in Q1:** verifying (Q2), UI, package tests.

### Q2 — API acceptance tests: verifying, ruling, closing, the reads

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `FindingLogTests.cs`, `FindingRulingTests.cs` and `FindingReadTests.cs` in the same folder
hold tests for AC6–AC10, AC13, AC14, AC16 and the deciding half of AC11 and AC12, each red for its recorded
reason.
**Depends on:** Q1.
**Budget:** ~155k. Over 150k: the split is `FindingLogTests` / the ruling and read classes. Floor 25k;
`qa-dotnet` skills 16k; TD rows 14k; spec `## Architecture`, `## API surface`,
`## Error handling` 17k; plan §2 6k; `Harness/`, `Acceptance/Testing/`, Q1's classes ~24k; classes 28k; output
and read-back 14k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.FindingLog|FullyQualifiedName~.Acceptance.Findings.FindingRuling|FullyQualifiedName~.Acceptance.Findings.FindingRead"`;
every test runs and fails for its recorded reason.

- One test per row of the "Logging" table and one per outcome of "What each outcome writes".
- AC12: two concurrent `logFinding` calls make one issue.
- AC13 closes a release with an open finding, then logs it.
- **Not in Q2:** UI, package tests, fixing anything.

### B2 — recording a finding: report, completeness, notes, owner, files

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `listFindings`, `createFinding`, `getFinding`, `updateFinding`, `assignFinding`,
`addFindingNote`, `getFindingFile` and `removeFindingFile` work; Q1's two classes are green.
**Depends on:** Q2, B1.
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` "A full report", `## API surface`,
`## Error handling` 12k; plan §2 6k; `Releases/Runs/RunService.cs`, `Attachments/` (`IssueFiles.cs`,
`RunFiles.cs`, claim, download) ~32k; Q1's classes ~14k. Files 24k, unit tests 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.FindingReport|FullyQualifiedName~.Acceptance.Findings.FindingAccess"`,
then the floor over the files it created or changed.

- Create locks the release row, refuses by state, then takes `max(number) + 1`; `Idempotency-Key` replays.
- `environment` and `build` absent on create are copied from the run.
- `updateFinding` replaces the report: an absent optional member is cleared, `severity` excepted; a session
  changing `QUESTION` to `BUG` with `expected` and `decidedBy` sets `ruled_by`, `ruled_at` and posts the
  ruling comment.
- `draftIds` and `attachment:` references in `steps` and `actual` are claimed to owner `FINDING`.
- The cited result's files are listed with the finding's own and served by `getFindingFile`;
  `removeFindingFile` removes only a finding's own.
- **Not in B2:** similar, log, close, reopen (B3); marks on other reads (B4).

### B3 — verify and log, similar, close and reopen

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `listSimilarToFinding`, `logFinding`, `closeFinding` and `reopenFinding` work; a logged issue
serves the finding's files; `FindingRules` passes every row of §2's tables in unit tests; Q2's
`FindingLogTests` and `FindingRulingTests` are green except cases that read the release page or the prompt.
**Depends on:** B2.
**Budget:** ~160k. Over 150k: the split is logging / similar, close and reopen. Floor 25k; skill `be-dotnet`
8k; spec `## Architecture` from "Verifying is logging" to
"What a finding's files are" 9k; plan §2 8k; `IssueWriteService.cs`, `IssueService.cs` create path,
`CommentService.cs`, `TestVerdictService.cs`, `IssueFiles.cs`, `IssueAttachmentService.cs` ~42k; Q2's two
classes ~14k. Files 24k, unit tables 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.|FullyQualifiedName~.Acceptance.Testing.|FullyQualifiedName~.Acceptance.Media."`,
then the floor over the files it created or changed.

- One transaction per log (§2); the issue, comment and verdict services join it (D5). Events leave through
  the outbox only on commit.
- The issue attachment `GET …/content` also resolves files of findings whose `issue_id` is that issue, the
  cited results' included; `DELETE` on one answers `422 finding-logged`. They are not added to
  `IssueFiles.RowsOf`, which the issue's delete removes.
- `reopenFinding`: `CLOSED`, or `LOGGED` with outcome `EXISTING`, or `LOGGED` with a deleted issue; it
  clears the log and close columns.
- **Not in B3:** the other reads and the prompt (B4).

### B4 — what every read shows, and the prompt that records

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseContents` carries `openFindingCount` and each issue's findings; `getRunbookRun`
carries its findings; issue detail carries `findings`, `loggedFrom` and verdicts' finding; agent context
carries the finding of a failed verdict; `removeRunFile` refuses a file a logged finding cites;
`getPackPrompt` and `DefaultTestProcedure.md` say what the spec's "The prompt" says. Every test in
`Acceptance/Findings/` is green.
**Depends on:** B3.
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k; spec "The prompt", `## API surface` "Changed" 5k;
`ReleaseContentsReader.cs`, `Runs/RunReader.cs`, `Runs/RunService.cs`, `PackPromptBuilder.cs`,
`IssueViews.cs`, `AgentContextService.cs` ~48k; Q2's `FindingReadTests` ~8k. Changes 20k, tests 6k; read-back
10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.|FullyQualifiedName~.Acceptance.Runbooks.|FullyQualifiedName~.Acceptance.Testing."`,
then the floor over the files it created or changed.

- Findings of a release are read once per page, never per row; a task's finding shows under its story.
- The finding instructions are in `PackPromptBuilder`'s fixed **Report** text, so a stack's own procedure
  keeps them; the default procedure loses "Draft bugs for the tester to read". A plan 045 prompt test that
  asserts that step is read-only: one this change contradicts is a dated `D<n>` (the decision is the spec's
  "The prompt").
- **Not in B4:** tools (T1), screens.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_findings` and `tcms_write_finding` and the commands `release findings`,
`release finding`, `finding-save`, `finding-note` work; package tests cover AC15 and AC3's upload paths
through the contract fixtures; the surface spec lists them.
**Depends on:** B4 (the server they describe), C1 (same `packages` tree).
**Budget:** ~145k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface` 9k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~22k; `packages/mcp/src/reads.ts`,
`writes.ts`, `tool.ts` and the upload-link arm ~28k. Changes 22k; tests 14k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`,
then the floor over the files it changed.

- Arms: read `view` `list`, `finding`, `similar`; write `create`, `update`, `note`, `upload-link`. No log,
  close, reopen or assign arm.
- `list` takes a release, or `areaId` with `status` for the area's past findings.
- Files: paths on the CLI and stdio MCP; `--http` MCP answers a project upload link and its `curl` line, as
  `tcms_write_runbook_run` does.
- Tool descriptions say: one finding per fault, read the list first, never a password, PIN or token.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`). The new
  tools are in no AI job's list.
- **Not in T1:** verifying (a person's, on screen).

### FE1 — the findings list, a finding, and the release page's marks

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1–S3 work apart from **Verify and log**: the release page shows the count and
each issue's findings, the list filters, and a finding is read, completed, written from `new?runId=&testId=`,
assigned, noted, ruled, closed and reopened. RTL journey tests prove J3 and J4's second step.
**Depends on:** B4, C1 (same tree); T1 (order only).
**Budget:** ~160k. Over 150k: the split is the list and release marks / the finding page. Floor 25k; skill
`fe-react` 8k; spec `## Experience` S1–S3 8k; `ReleaseContentsView.tsx`,
`router.tsx`, `MarkdownEditor.tsx` and `MarkdownText.tsx` props, queries and `lib/labels.ts` ~35k; fixtures
7k. Files 34k; tests 18k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)`,
then the floor over the files it created or changed.

- Routes `/projects/:projectId/releases/:releaseId/findings` and `…/findings/:findingId`, `new` for a new
  one.
- Filters live in the address; the list opens on **To verify**.
- Status, kind and **Not complete** are text with an icon, never colour alone.
- `finding-changed` keeps what was typed and shows the other change.
- **Not in FE1:** the verify dialog, the run, close-dialog and issue-page changes (FE2).

### FE2 — verify and log, and findings elsewhere

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S4–S6 work: **Verify and log** with its three outcomes, **Write finding** on a
failed result and the run's findings, the close dialog's count, and the issue page's two blocks. RTL journey
tests prove J1, J2 and J4.
**Depends on:** FE1.
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k; spec `## Experience` S4–S6 7k; `FindingPage.tsx`,
`RunPage.tsx`, the close dialog, `IssueDetailPage.tsx`'s Testing section, `VerdictDrawer.tsx` props ~38k;
fixtures 7k. Files 26k; tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/tracker)`,
then the floor over the files it and FE1 changed.

- **<KEY> still fails** is offered only when the finding reads `returnable`, and preselected when `stillFails`;
  **Screen checked / API only** has no default.
- Nothing in the similar list is preselected.
- The dialog sends `stackId` and `areaId` as shown; **Not sure** sends none.
- After a new bug, **Record a verdict on <KEY>** opens the existing verdict drawer.
- **Not in FE2:** server code.

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally these are green: the .NET build with warnings as errors and every test project, the
frontend build, lint and full Vitest run, and the packages build, lint, tests and release pack. Branch
coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds both spans and the
counter. TD1's Definition of Done is checked line by line. J1–J4 are walked on the local stack, or listed as
unverified in `Status:`.
**Depends on:** FE2, T1.
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k; plan §2, §4, D3–D5 8k; TD1's
Definition of Done 3k; gate output and the fix loop 34k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/046/base PLAN_HEAD=refs/plan-queue/046/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel046)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed;
hold the floor to this plan's files (§3). Then read "Branch coverage" in
`backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the local stack up,
`tests/Tcms.IntegrationTests` filtered to `.Acceptance.Findings.` with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`, and confirm the spans and
the counter of §2. The fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only
what failed, then the whole set once to close. A Q test you believe wrong stays red as a dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, cut a release,
  start a run with an API token and the CLI, record a bug and a question, then J1–J4 as a Member.
- **Not in G1:** feature work, product documentation (DOC1), a real assistant.
- **First (D8):** `scripts/plan-integrate.sh 046 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/046/base` against `refs/plan-queue/046/head`. `scripts/plan-integrate.sh 046 lock` before the walk and the telemetry smoke, the only steps on fixed ports. **Last:** `scripts/plan-integrate.sh 046 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release guide in `docs/business-model/` describe findings, what a
full report holds, verifying and what it creates, questions and rulings, and the tools and commands, as the
code at HEAD does; `docs/deliveries/046-findings.md` states what people can do now, what works differently
(the prompt records findings in the product) and which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~110k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k;
`docs/business-model/INDEX.md` and the guide ~10k; `docs/features.md` release sections ~8k; code at HEAD
~20k; changes 10k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Finding*, *Question* (of a run), *Verify and log*, *Returned* and *Already known*
  (2026-12-20) gain their "Called in code".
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
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~130k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1 | ~95k |
| Q1 | `qa` | `qa-api-dotnet` | TD2, B1 | — | ~130k |
| Q2 | `qa` | `qa-api-dotnet` | Q1 | — | ~155k |
| B2 | `be` | `be-dotnet` | Q2, B1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~160k |
| B4 | `be` | `be-dotnet` | B3 | — | ~140k |
| T1 | `ts` | `tooling-engineer` | C1, B4 | — | ~145k |
| FE1 | `fe` | `fe-react` | C1, B4, T1 | — | ~160k |
| FE2 | `fe` | `fe-react` | FE1 | — | ~150k |
| G1 | `be` | `be-dotnet` | FE2, T1 | — | ~145k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

Every task is live.

---

### C1 — the contract: findings and the marks on every read (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/046-findings.md: put the findings contract into
openapi.yaml and regenerate the two TypeScript copies.

First: if `backend/db/migrations/V*__runbooks.sql` is missing, plan 045 is not built. Stop and end with
`PLAN_QUEUE: BLOCKED plan 045 is not built`.

Deliverable: `docs/specs/openapi.yaml` carries the spec's `## API surface`; both TypeScript copies are
regenerated, both fixture factories build the new shapes, and the web app builds.

Read, in this order:
1. CLAUDE.md, "Working agreement" and "Test-harness rules the suites enforce".
2. The plan: §2, D4, task C1.
3. docs/specs/2026-12-20-findings-design.md: `## API surface`, `## Error handling`.
4. The release, runbook-run, verdict, issue-detail and agent-context parts of docs/specs/openapi.yaml.

Traps:
- On a finding's shapes `version` is the release's version string; the concurrency member is `rowVersion`.
- `required` does not descend: every new schema and inline object needs its own array.
- `contractBodies.ts` has a marked region byte-identical across both copies: edit both.
- Regenerate BOTH copies: `npm run gen:api` in frontend/ and in packages/client/. The C# models are B1's.

Gate (own tests):
  (cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)
  (cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/tracker)

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V31, scaffolded entities, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/046-findings.md: the schema, the models and the stubs.

First: if `backend/db/migrations/V*__runbooks.sql` is missing, stop and end with
`PLAN_QUEUE: BLOCKED plan 045 is not built`.

Deliverable: `V31__findings.sql` creates the spec's `## Data model` and applies after `V30`; the two new
tables are forced-RLS, pass `SchemaConventionTests` and refuse a `LOGGED` row with no issue (a test in
`Schema/`); every project's `Bug` type reads `is_defect`, a new project's included; the C# models are
regenerated; the twelve operations answer `501`; new response members serve zero or empty; the build is
green.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 "Names", D2, D4, task B1.
3. docs/specs/2026-12-20-findings-design.md `## Data model`.
4. The newest definition of `tcms_seed_project_defaults` (grep backend/db/migrations), the V28 and V30
   migrations as the pattern, backend/tools/scaffold.sh, and how the stub table and
   ContractStubEndpointsTests list operations.

Traps:
- The concurrency column is `row_version`.
- Restate the seed function from its newest definition, not V13's.
- Never hand-edit a scaffolded entity.
- `AttachmentOwner` and the column's CHECK are held equal by a test.

Gate (own tests):
  cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.ContractGen.Tests
  dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"
  dotnet test tests/Tcms.Storage.UnitTests
  dotnet test tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/046-findings.md: the test plan for findings.

Deliverable: `docs/test-plans/046-findings.md` has a `TP-` scenario for each of AC1–AC18, each bound to its
executor, the harness looked up from the repo, and Definition of Ready and Done.

Read, in this order:
1. CLAUDE.md, "Commands" and "Test-harness rules the suites enforce".
2. The plan: §2, §4, D1, D3, D6, task TD1.
3. docs/specs/2026-12-20-findings-design.md: `## Acceptance criteria`, `## Testing`, `## API surface`.
4. backend/tests/Tcms.IntegrationTests/Harness/, and the Acceptance/Runbooks/ and Acceptance/Testing/
   folders.

Bind: Q1 takes AC1–AC5, AC18 and the recording half of AC11 and AC12; Q2 takes AC6–AC10, AC13, AC14, AC16 and
the deciding half of AC11 and AC12; T1 AC15; FE2 AC17; FE1, FE2 and G1's walk J1–J4. §2's "Complete" and
"Logging" tables get one row each per table row.

Gate: none — a document. Review it yourself: every criterion traced, every executor resolves.

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/046-findings.md: the test cases for findings.

Deliverable: `docs/test-cases/046-findings.md` holds a case for every one of AC1–AC18 and a journey case for
J1–J4, each citing the spec's `AC<k>` and its `TP-` row, with worked examples as literals.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, task TD2.
3. docs/test-plans/046-findings.md.
4. docs/specs/2026-12-20-findings-design.md: `## Architecture`, `## Error handling`, `## Acceptance
   criteria`, `## Experience`.

Worked examples: every row of §2's "Complete" and "Logging" tables; the composed bug text of one report with
an image and a log file, and of one with a no-file reason, both written out in full.

Traps: expected values are literals, never a formula or a second copy of the composer.

Gate: none — a suite of documents.

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests: reports, lists, notes, files (qa-api-dotnet, qa)

````
Depends on: TD2, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/046-findings.md: the acceptance tests for recording findings,
written against the 501 stubs.

Deliverable: `backend/tests/Tcms.IntegrationTests/Acceptance/Findings/FindingReportTests.cs` and
`FindingAccessTests.cs` hold tests for AC1–AC5, AC18 and the recording half of AC11 and AC12, each citing
`AC<k>` and `TP-`, each red on `501`.

Read, in this order:
1. CLAUDE.md, "Commands".
2. The plan: §2, §4, task Q1.
3. docs/test-plans/046-findings.md and docs/test-cases/046-findings.md: the rows for those criteria.
4. docs/specs/2026-12-20-findings-design.md `## API surface`.
5. backend/tests/Tcms.IntegrationTests/Harness/, Acceptance/Runbooks/ (how a run is set up) and
   Acceptance/Media/ (files).

Traps:
- A scripted token plays the assistant; call no model.
- AC11 uses four credentials: a session, an assistant token, the in-app assistant's, the server agent's.
- A test red on a 404 or a compile error is a wiring fault: fix it before you stop.

Gate (own tests; every test must run and fail for its recorded reason):
  cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.FindingReport|FullyQualifiedName~.Acceptance.Findings.FindingAccess"

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — API acceptance tests: verifying, ruling, closing, the reads (qa-api-dotnet, qa)

````
Depends on: Q1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/046-findings.md: the acceptance tests for verifying, ruling,
closing and what the reads show.

Deliverable: `FindingLogTests.cs`, `FindingRulingTests.cs` and `FindingReadTests.cs` in
`backend/tests/Tcms.IntegrationTests/Acceptance/Findings/` hold tests for AC6–AC10, AC13, AC14, AC16 and the
deciding half of AC11 and AC12, each red for its recorded reason.

Read, in this order:
1. CLAUDE.md, "Commands".
2. The plan: §2, §4, task Q2.
3. docs/test-plans/046-findings.md and docs/test-cases/046-findings.md: the rows for those criteria.
4. docs/specs/2026-12-20-findings-design.md: `## Architecture`, `## API surface`, `## Error handling`.
5. Q1's two classes, and Acceptance/Testing/ (verdicts and closing).

Cover: one test per row of §2's "Logging" table and one per row of "What each outcome writes"; two concurrent
`logFinding` calls make one issue; close a release with an open finding, then log it.

Gate (own tests; every test must run and fail for its recorded reason):
  cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.FindingLog|FullyQualifiedName~.Acceptance.Findings.FindingRuling|FullyQualifiedName~.Acceptance.Findings.FindingRead"

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — recording a finding: report, completeness, notes, owner, files (be-dotnet, be)

````
Depends on: Q2, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/046-findings.md: record, complete, list, note and file findings.

Deliverable: `listFindings`, `createFinding`, `getFinding`, `updateFinding`, `assignFinding`,
`addFindingNote`, `getFindingFile` and `removeFindingFile` work; Q1's two classes are green.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4, D4, task B2.
3. docs/specs/2026-12-20-findings-design.md: `## Architecture` "A full report", `## API surface`,
   `## Error handling`.
4. backend/src/Tcms.Tracker/Releases/Runs/RunService.cs, Attachments/IssueFiles.cs, RunFiles.cs, the claim
   and download code.

Build in `Releases/Findings/`: `FindingRules.cs` (pure), `FindingService.cs`, `FindingReader.cs`,
`FindingEndpoints.cs`; `Attachments/FindingFiles.cs`.

Traps:
- Lock the release row, refuse by state, then take `max(number) + 1`.
- `updateFinding` replaces the report: an absent optional member is cleared, `severity` excepted.
- A session changing QUESTION to BUG with `expected` and `decidedBy` is a ruling: `ruled_by`, `ruled_at`,
  and a comment on the found-in issue.
- A token works only on runs its own person started; `kind` and owner are a person's.
- A repository read outside a transaction returns zero rows under RLS, silently.
- Acceptance tests are read-only: one you believe wrong stays red as a dated `D<n>`.

Gate (own tests):
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"
  dotnet test tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.FindingReport|FullyQualifiedName~.Acceptance.Findings.FindingAccess"
  then ≥ 80% branches over the files you created or changed (§4).

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — verify and log, similar, close and reopen (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/046-findings.md: verifying, which is logging.

Deliverable: `listSimilarToFinding`, `logFinding`, `closeFinding` and `reopenFinding` work; a logged issue
serves the finding's files; `FindingRules` passes every row of §2's tables in unit tests; Q2's
`FindingLogTests` and `FindingRulingTests` are green except cases that read the release page or the prompt.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, D5, task B3, and B2's "As built".
3. docs/specs/2026-12-20-findings-design.md `## Architecture` from "Verifying is logging" to "What a
   finding's files are".
4. backend/src/Tcms.Tracker/Issues/IssueWriteService.cs and the create path, Comments/CommentService.cs,
   Releases/TestVerdictService.cs, Attachments/IssueFiles.cs, IssueAttachmentService.cs.

Build: `BugReportText.cs` (pure), `FindingLogService.cs`, `SimilarReader.cs`.

Traps:
- One transaction per log, holding the finding's row: the issue, comment or verdict services must join it,
  not commit their own (D5).
- Do not add finding files to `IssueFiles.RowsOf`: deleting the issue deletes what it returns.
- Reduce title words to letters and digits before building the text query.
- A value a person chose (area) is confirmed, not suggested.

Gate (own tests):
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests
  dotnet test tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.|FullyQualifiedName~.Acceptance.Testing.|FullyQualifiedName~.Acceptance.Media."
  then ≥ 80% branches over the files you created or changed (§4).

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — what every read shows, and the prompt that records (be-dotnet, be)

````
Depends on: B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/046-findings.md: findings on the other reads and in the prompt.

Deliverable: `getReleaseContents` carries `openFindingCount` and each issue's findings; `getRunbookRun`
carries its findings; issue detail carries `findings`, `loggedFrom` and verdicts' finding; agent context
carries the finding of a failed verdict; `removeRunFile` refuses a file a logged finding cites;
`getPackPrompt` and `DefaultTestProcedure.md` say what the spec's "The prompt" says. Every test in
`Acceptance/Findings/` is green.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, task B4, and B2 and B3's "As built".
3. docs/specs/2026-12-20-findings-design.md: "The prompt", `## API surface` "Changed".
4. Releases/ReleaseContentsReader.cs, Runs/RunReader.cs, Runs/RunService.cs, Packs/PackPromptBuilder.cs,
   Issues/IssueViews.cs, Agent/AgentContextService.cs.

Traps:
- One query for a release's findings, never one per row; a task's finding shows under its story.
- The finding instructions go in the fixed Report text, so a stack's own procedure keeps them.
- A plan 045 prompt test that this change contradicts stays red as a dated `D<n>` (the spec's "The
  prompt" decides).

Gate (own tests):
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests
  dotnet test tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Findings.|FullyQualifiedName~.Acceptance.Runbooks.|FullyQualifiedName~.Acceptance.Testing."
  then ≥ 80% branches over the files you created or changed (§4).

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: C1, B4
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/046-findings.md: the tools an assistant records findings
with.

Deliverable: `tcms_read_findings` and `tcms_write_finding` and the commands `release findings`,
`release finding`, `finding-save`, `finding-note` work; package tests cover AC15 and AC3's upload paths
through the contract fixtures; the surface spec lists them.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, task T1.
3. docs/specs/2026-12-20-findings-design.md `## API surface`.
4. packages/cli/src/reads.ts, writes.ts, commands.ts (release parts); packages/mcp/src/reads.ts, writes.ts,
   tool.ts and how `tcms_write_runbook_run` answers an upload link.

Arms: read `view` `list`, `finding`, `similar`; write `create`, `update`, `note`, `upload-link`. No log,
close, reopen or assign arm. `list` takes a release, or `areaId` with `status`.

Traps:
- `npm run build` at the packages root, not `--workspaces` (it builds in the wrong order).
- Regenerate packages/gateway/src/tools.generated.json (`npm run gen:tool-scopes -w @tcms/mcp`).
- Tool descriptions: one finding per fault, read the list first, never a password, PIN or token.

Gate (own tests):
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)
  then ≥ 80% branches over the files you changed (§4).

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the findings list, a finding, and the release page's marks (fe-react, fe)

````
Depends on: C1, B4, T1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/046-findings.md: read and write findings on screen.

Deliverable: Spec screens S1–S3 work apart from **Verify and log**: the release page shows the count and each
issue's findings, the list filters, and a finding is read, completed, written from `new?runId=&testId=`,
assigned, noted, ruled, closed and reopened. RTL journey tests prove J3 and J4's second step.

Read, in this order:
1. CLAUDE.md, "Frontend" and "Test-harness rules the suites enforce".
2. The plan: §3, task FE1.
3. docs/specs/2026-12-20-findings-design.md `## Experience` S1–S3 and J3, J4.
4. frontend/src/features/releases/ReleaseContentsView.tsx, src/app/router.tsx, the MarkdownEditor and
   MarkdownText props, src/api/queries/ and lib/labels.ts.

Traps:
- One `keys` factory; filters live in the address; the list opens on To verify.
- Status, kind and Not complete are text with an icon, never colour alone.
- `finding-changed` keeps what was typed and shows the other change.
- A new enum member needs its label in `lib/labels.ts` or the build fails.
- Never build your own `QueryClient` in a test.

Gate (own tests):
  (cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)
  then ≥ 80% branches over the files you created or changed (§4).

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — verify and log, and findings elsewhere (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/046-findings.md: verify and log, and findings on the run, close
dialog and issue page.

Deliverable: Spec screens S4–S6 work: **Verify and log** with its three outcomes, **Write finding** on a
failed result and the run's findings, the close dialog's count, and the issue page's two blocks. RTL journey
tests prove J1, J2 and J4.

Read, in this order:
1. CLAUDE.md, "Frontend".
2. The plan: §2 "What each outcome writes", task FE2, FE1's "As built".
3. docs/specs/2026-12-20-findings-design.md `## Experience` S4–S6, J1, J2, J4.
4. FindingPage.tsx, RunPage.tsx, the close dialog, the Testing section of
   features/tracker/IssueDetailPage.tsx, VerdictDrawer.tsx props.

Traps:
- "<KEY> still fails" only when `returnable`, preselected when `stillFails`; Screen / API has no default.
- Preselect nothing from the similar list.
- Send `stackId` and `areaId` as shown; "Not sure" sends none.

Gate (own tests):
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/tracker)
  then ≥ 80% branches over the files you and FE1 changed (§4).

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (be-dotnet, be)

````
Depends on: FE2, T1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/046-findings.md: the plan's one run of the whole set; fix what it
finds. No feature work.

Deliverable: Locally these are green: the .NET build with warnings as errors and every test project, the
frontend build, lint and full Vitest run, and the packages build, lint, tests and release pack. Branch
coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds both spans and the
counter. TD1's Definition of Done is checked line by line. J1–J4 are walked on the local stack, or listed as
unverified in `Status:`.

First (D8): `scripts/plan-integrate.sh 046 start`. It records this plan's own diff as refs/plan-queue/046/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 046 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/046/base against refs/plan-queue/046/head, never against HEAD: after the merge HEAD holds other plans' files.
Before the walk and the telemetry smoke — the only steps that bring the compose stack up on fixed ports — `scripts/plan-integrate.sh 046 lock` (it may wait for another plan's G1). The test runs need no lock.
Last, after your commit: `scripts/plan-integrate.sh 046 done`, which releases the lock.

Read, in this order:
1. CLAUDE.md, "Commands".
2. The plan: §2, §3, §4, D3, D5, task G1, every "As built".
3. docs/test-plans/046-findings.md, Definition of Done.

Gate (the whole set, in run order):
  export BASE=refs/plan-queue/046/base PLAN_HEAD=refs/plan-queue/046/head
  (cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
  (cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
  (cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel046)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
  for d in frontend packages/cli packages/mcp; do (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#')); done
Then the telemetry smoke: the local stack up, tests/Tcms.IntegrationTests filtered to
`.Acceptance.Findings.` with OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317, then deploy/local/smoke.sh;
confirm the spans and counter of §2.

Traps: `BASE`'s diff also lists later plans' files, so hold the floor to this plan's (§3). Rerun only what
failed, then the whole set once. A Q test you believe wrong stays red as a dated `D<n>`.

The walk: docker compose up --build; docker compose run --rm backend seed-demo-data; cut a release; start a
run with an API token and the CLI; record a bug and a question; J1–J4 as a Member.

Read the plan's "Close-out — every task" last.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/046-findings.md: document findings from the code that landed
and write the delivery note.

Deliverable: `docs/features.md` and the release guide in `docs/business-model/` describe findings, what a full
report holds, verifying and what it creates, questions and rulings, and the tools and commands, as the code at
HEAD does; `docs/deliveries/046-findings.md` states what people can do now, what works differently (the prompt
records findings in the product) and which acceptance criteria were not delivered.

First (D8): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. CLAUDE.md.
2. The plan: every "As built", task DOC1.
3. docs/business-model/INDEX.md and its release guide; docs/features.md release sections.
4. docs/specs/2026-12-20-findings-design.md `## Goal` and `## Acceptance criteria`, as the source of
   purpose, never as evidence of what was built.
5. backend/src/Tcms.Tracker/Releases/Findings/ and the findings screens.

Also: the glossary rows Finding, Question (of a run), Verify and log, Returned and Already known gain their
"Called in code".

Gate (own tests): the documenter's doc lint over the documents you touched and over docs/deliveries/.

Read the plan's "Close-out — every task" last. You delete the last prompt, so you file the plan.
Close out per the plan's "Close-out — every task" before you stop.
````
