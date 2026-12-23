# 046 — Findings verified before they are logged — plan (2026-12-20)

**Goal:** What a test run found is kept in the cut release as a full report, and a person who checked it
turns it, with one confirmation, into a linked bug, a failed verdict or a link to the issue that already
describes it. Spec: `docs/specs/2026-12-20-findings-design.md` (system plan 024, F17).

**Status:** Built: the contract and schema (C1, B1), the test design (TD1, TD2), the acceptance tests (Q1–Q5), recording,
completing, listing, noting and filing findings (B2), the client, CLI and MCP (T1) and the screens (FE1, FE2). Next: B3
(verify and log, close, reopen, similar), then B4, G1 and DOC1. Built but unverified: the screens against the server (only
fetch doubles), B2's telemetry signals, and whatever a task's `As built` names. The log, similar, close and reopen
operations still answer `501`. Re-planned 2026-12-22 to plan format v7 (D10).
**Runs after plan 045** (D7): Plan Queue starts it when that plan merges, beside plans 047 and 048. No task calls a model
vendor; the one real run is the owner's (`## Go-live checks`).

**Runs after:** 045

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. The API criteria are tests in the
temporary projects `Tcms.Acceptance.046Q1`, `…Q2` and `…Q3` (G1 folds them into `Tcms.IntegrationTests`),
AC15 and AC3's upload paths are package tests (Q5), and AC17's page and the journeys J1–J4 are Vitest + RTL
journey tests written once, in Q4 (D11). There is no browser e2e suite, and no task drives a journey by hand
(D3, D10).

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
| TD1, TD2 | `docs/test-plans/046-findings.md`, `docs/test-cases/046-findings.md` |
| Q1 | `backend/tests/Tcms.Acceptance.046Q1/` (project file, `QSuiteSetup.cs`, `FindingReportTests.cs`, `FindingAccessTests.cs`, helpers named `Rec…`); nothing outside it |
| B2 | `Releases/Findings/FindingRules.cs`, `FindingService.cs`, `FindingReader.cs`, `FindingEndpoints.cs`; `Attachments/FindingFiles.cs`; `tests/Tcms.Tracker.UnitTests/Releases/Findings/` (`FindingRulesTests.cs`, `FindingServiceTests.cs`) |
| Q2 | `backend/tests/Tcms.Acceptance.046Q2/` (project file, `QSuiteSetup.cs`, `FindingLogTests.cs`, `FindingRulingTests.cs`, helpers named `Log…`); nothing outside it |
| B3 | `Releases/Findings/BugReportText.cs`, `FindingLogService.cs`, `SimilarReader.cs`, `FindingEndpoints.cs`, `FindingRules.cs`; `Releases/TestVerdictService.cs`; `Attachments/IssueFiles.cs`, `IssueAttachmentService.cs`; `tests/Tcms.Tracker.UnitTests/Releases/Findings/` (`BugReportTextTests.cs`, `SimilarReaderTests.cs`, `FindingRulesTests.cs`) |
| Q3 | `backend/tests/Tcms.Acceptance.046Q3/` (project file, `QSuiteSetup.cs`, `FindingReadTests.cs`, helpers named `Read…`); nothing outside it |
| B4 | `Releases/ReleaseContentsReader.cs`, `Releases/Runs/RunReader.cs`, `RunService.cs` (file removal), `Releases/Packs/PackPromptBuilder.cs`, `DefaultTestProcedure.md`; `Issues/IssueViews.cs`, `Agent/AgentContextService.cs`; `tests/Tcms.Tracker.UnitTests/Releases/Findings/PackPromptFindingsTests.cs` |
| Q4 | `frontend/src/features/releases/FindingJourneys.test.tsx` (new; read-only to FE1 and FE2) |
| Q5 | `packages/cli/src/findings.acceptance.test.ts`, `packages/mcp/src/findings.acceptance.test.ts` (new; read-only to T1) |
| T1 | `packages/cli`, `packages/mcp` (its own tests in `findings.test.ts` beside each), `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/findings.ts` (new), `keys.ts`, `index.ts`; `features/releases/FindingsPage.tsx`, `FindingPage.tsx`, `IssueFindings.tsx` (new) and their tests, `ReleaseContentsView.tsx`; `app/router.tsx`; `lib/labels.ts` |
| FE2 | `features/releases/VerifyFindingDialog.tsx` (new) and its test, `FindingPage.tsx`, `RunPage.tsx`, the close dialog; `api/queries/findings.ts`; the issue page in `features/tracker/` |
| G1 | moves `backend/tests/Tcms.Acceptance.046Q1/`, `…Q2/` and `…Q3/` into `backend/tests/Tcms.IntegrationTests/Acceptance/Findings/`; fixes of what the whole set finds |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running for a task that
runs a backend Q project or `Tcms.IntegrationTests`. `packages/client` is built
(`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

**Every task gates its own work** (plan format §5): it builds what it touched and runs the tests it wrote
itself, filtered, the acceptance tests bound to its deliverable (turned green) and the static checks over
its files. Never the tests of a task above it, a coverage measurement, the smoke suite, another plan's
tests or an unfiltered suite: those are G1's, once. No task starts the app, drives a browser or calls an
endpoint by hand.

```bash
# A backend Q task (Q1, Q2, Q3): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.046Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.046Q<n> --no-build --list-tests

# A backend implementation task (B2, B3, B4): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.046Q<n>                                  # needs Docker
dotnet test tests/Tcms.ArchitectureTests                                   # static: module references

# The web Q task (Q4): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/FindingJourneys.test.tsx)
# A web implementation task (FE1, FE2): build, lint, its own component tests, its Q4 tests by name
(cd frontend && npm run build && npm run lint && npx vitest run <its own test files> src/features/releases/FindingJourneys.test.tsx -t "<its Q4 names>")

# The packages Q task (Q5) lists; T1 builds, lints and runs its own tests and Q5's files
(cd packages && npm ci && npm run build && npx vitest list --root cli src/findings.acceptance.test.ts && npx vitest list --root mcp src/findings.acceptance.test.ts)
```

**Coverage floor.** ≥ 80% of branches over the plan's code, measured once, in G1 (its commands are
there). A task designs its unit tests branch by branch against that floor and measures nothing.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green, and
nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance tests beside
the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web and the CLI have met the
contract's fetch doubles and never the server, and coverage has not been measured. After B1 the schema is
new, the twelve operations answer `501` and the new response members are empty. After B2 findings can be
recorded, completed and read through the API. After B3 they can be verified, ruled and closed. After B4 the
release, run and issue reads and the prompt carry them. No screen changes until FE1.

## Decisions

**D1 — Plans 036–045 are prerequisites.** A finding hangs on a run (045) and a verdict (043). C1 and B1 stop
with `PLAN_QUEUE: BLOCKED plan 045 is not built` when `backend/db/migrations/V*__runbooks.sql` is missing.
Cost: the queue runs them first.

**D2 — Migration `V31`, additive.** `V30` is plan 045's. Cost: none.

**D3 — No browser e2e suite.** As plans 036–045: ~~RTL journey tests and a walk in G1. Cost: a route or upload
fault shows only in the walk.~~ → superseded 2026-12-22 by D10 and D11: J1–J4 are Q4's RTL journey tests, and nobody walks them. Cost: a route or upload
fault is found only by the nightly whole-suite run and the owner's go-live checks.

**D4 — The concurrency member is `rowVersion`** (column `row_version`), because `version` on a finding's
shapes is the release's. Cost: none.

**D5 — Logging reuses the issue, comment and verdict services**, never a second insert path, so keys,
events, sorting, card moves and history happen as for any other write. Cost: B3 has to make those calls
join one transaction.

**D6 — Acceptance tests are split in two tasks** (Q1 reports, Q2 verifying): 18 criteria with their refusals
do not fit one session. ~~Two tasks, Q1 and Q2.~~ → superseded 2026-12-22 by D10: five Q tasks, one per implementation task.

**D7 — Runs after 045 (2026-12-21).** D1 stands: a finding hangs on 045's run and 043's verdict. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plans 047 and 048, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D8). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D8 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 046 start`: it records this plan's own diff as `refs/plan-queue/046/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 046 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D10: no compose stack is used any more, so G1 never takes the stack lock; its test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 046 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D9 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D10: TD2 blocks nothing, and a Q task waits for TD1 and the contract and stubs only. Cost: none.

**D10 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stubs) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (B3's tests), then B3 beside Q3 (B4's tests), then B4 beside Q4 (the web journeys) and Q5 (the package tests); T1 after Q5, FE1 and FE2 after Q4. A Q task depends on TD1 and on the contract and stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Each backend Q task writes a compile unit of its own, `backend/tests/Tcms.Acceptance.046Q<n>/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.Findings`, keeps its helpers inside the project (`Rec…`, `Log…`, `Read…`) and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2, B3 and B4 run their own Q project first and repair its wiring only, naming each repair in `As built`. G1 folds the three projects into `Tcms.IntegrationTests/Acceptance/Findings/` (a move, no assertion changes; shims and projects deleted) before the whole set. The old Q1 and Q2 kept their ids and are narrowed to B2's and B3's tests. **Every criterion is bound to the Q task of the task that builds its behaviour**, so six criteria split: Q1 holds AC1 (record, number, recorder, assistant flag, replay), AC2, AC3 (attach, the cited result's files, remove its own), AC4's list and filters, AC5, AC9's ruling of a question a bug, AC11's recording half with the refusals of assign, kind and ruling, AC12's stale update, AC13's no new finding and completing after the close, and AC18; Q2 holds AC6 (the bug, its evidence, the link), AC7, AC8, AC9's unloggable question and close as not a bug, AC10, AC11's verifying, closing and reopening, AC12's concurrent log, AC13's ruling, closing and logging after the close, and AC16's files; Q3 holds AC1 and AC4's findings on each issue of the release contents, AC3's `removeRunFile` refusal, AC6's two issue pages, AC13's open count and a release that closes with open findings, AC14, AC16's agent context and AC17's data; Q4 holds AC17's page and J1–J4; Q5 holds AC15 and AC3's upload paths. No task checks anything by hand: no walk of J1–J4, no local stack, no telemetry smoke, no endpoint called by hand. A telemetry signal is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests; coverage is measured once, in G1. Cost: a Q task writes against a stub it cannot run, so a wrong path or fixture is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; three Q projects mean a fold step and a possible helper-name clash in G1 (their helper prefixes differ); the criteria split across Q tasks need their halves read together when a failure is investigated; no journey is ever driven against the real server.

**D11 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q4 writes every `fe` task's journeys (J1–J4 and AC17's page) in one file, `FindingJourneys.test.tsx`, drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend and packages tasks only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 and FE2 no longer write journey tests: FE1 turns Q4's "J3 …" and "J4 step 2 …" green, FE2 the other four, and each writes its own component tests. Q5 does the same for `packages/` and never runs beside T1. Cost: Q4 is written before any screen exists, so a test naming a control is wired to the spec's `## Experience`, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D12 — Client tasks bind to the contract, not to B4 (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint; each shares no file and no build tree with B4. G1 waits for B4, T1 and FE2. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

**D13 — The migration is `V42__findings.sql` (2026-12-23, TD1).** D2 and the spec say `V31`; `release_finding` refers to `runbook_run` and the file alters `release_check`, which `V38` creates and `V41__runbooks.sql` alters, and it widens the `owner_type` CHECK that `V41` restates last. DbUp runs in number order, so `V31` fails on a fresh database. Wherever this plan says `V31`, read `V42`; D8's renumbering still holds. Cost: none.

**D14 — FE2 changes the web's copy of the default procedure (2026-12-23, TD1).** `frontend/src/features/settings/defaultTestProcedure.ts` says it must read as the server's `DefaultTestProcedure.md`, which B4 changes; §3 gives the copy to no task, and no test compares the two. FE2 removes the "Draft bugs" step, with a test of its own (TP-085) added to its gate. Cost: none.

**D15 — AC18 for similar, log, close and reopen is Q2's (2026-12-23, TD1).** D10 gives AC18 to Q1; Q1's tests run in B2's gate, where those four operations still answer `501`. Q1 asserts isolation over B2's eight operations, Q2 over B3's four, as arms of TP-045 and TP-051. The counts do not change. Cost: AC18 is read across two classes.

**D16 — `finding` is a member of `TestVerdict` (2026-12-23, C1).** The spec gives it to the agent context's `failedVerdict` only. Built as plan 045 D16 built `runEvidence`: one schema, required and nullable, set on `AgentTaskContext.failedVerdict` and null everywhere else; `TestVerdictSummary` has `findingId` and `findingNumber` only. A separate `FailedVerdict` schema would redden earlier plans' package tests, which serve `testVerdict()` as the failed verdict. Cost: the history rows carry one more always-null member.

**D17 — `Issue.attachments` lists the files of findings logged to the issue (2026-12-23, C1).** The spec says only that the issue's attachment `GET …/content` resolves them. The web resolves `attachment:<id>` against the list the read serves (`MarkdownText.tsx`), so without this the bug's description reads "File removed" (AC6). Built in the contract: listed with a null `commentId` and the issue's path as `url`, not removable there (`422 finding-logged`). They stay out of `IssueFiles.RowsOf`. The comment of an `EXISTING` log names the same files, and its renderer reads `comment.attachments`, which do not hold them: FE2 gives it the issue's. Cost: B3 adds them to the issue read.

**D18 — The CLI flags and MCP argument names of findings (2026-12-23, Q5).** The spec and T1 name the commands, tools and arms and leave their flags and arguments open (TD2 Q-9). Q5's tests fix them. CLI: a finding is named by its number; `release finding-save STACK VERSION --run RUN_ID --report-file F [--file PATH]...` records and `release finding-save STACK VERSION N --report-file F [--file PATH]...` replaces; the report file holds the contract's report members, plus `rowVersion` on a replacement (as a test file holds `replaces`); `release finding-note STACK VERSION N --body TEXT [--run RUN_ID]`; `release finding` prints the `rowVersion`. MCP: `release`, `findingId` and `runId` are ids; the report members are arguments of their own, with `rowVersion` on `update`; files are `paths` or `draftIds`; a note is `body`; `upload-link` takes `filename`. `list` takes `areaId`, as T1's bullet says, where the runbook tools take `area` by name. Cost: T1 builds to these names.

**D19 — What a new finding opened from a result is filled with (2026-12-23, Q4).** J4 says "filled from the
test and what was seen" and names no field (TD2's Q-2). Built into Q4's "J4 step 2 …": title is the test's
title, what happened is the result's `observed`, found in is the issue the result carries, and the form shows
the run's environment and build (TC-FND-007). Steps are not asserted. Cost: FE1 builds these; a result carrying
more than one issue is not covered.

**D20 — Both `guideCopies.test.ts` are red after T1 (2026-12-23, T1).** They want the four commands, both
tools and `61 tools` in `frontend/src/features/help/sections.tsx`; T1 writes nothing under `frontend/`, where
FE1 was working beside it, and §3 gives the file to no task. G1 adds the lines, as plan 045 D20 did. Cost:
`packages` tests are red until G1.

**D21 — `release findings` needs a VERSION (2026-12-23, T1).** The spec's consumers table says `release
findings STACK [VERSION]`; T1's prompt and D18's form take both. Without a version a command means the open
release, which holds no finding, so the answer would always read as none. Cost: the version is typed.

**D22 — Where Q1's data differs from TD2's (2026-12-23, Q1).** (a) TC-FND-057's `W-F` holds four findings, the
fourth found in FI-14. `TP-017` has five: the fourth is found in a Checkout issue and the fifth comes from a run
with no area, so "the found-in issue's area over the run's" and `noArea` each match something; its expected
numbers are its own. (b) TD2 has Milo start the second run `R2`; an area part is its first tester's
(`area-owned`), so `R2` is Nora's. Cost: those two cases and the tests are read side by side, not number for number.

**D23 — Where Q2's data differs from TD2's (2026-12-23, Q2).** (a) TD2's `FI-15` is a bug under the story
`FI-12`, which no operation can make (a Bug is a story-level type): Q2 files it and sets `issue.parent_id` by SQL
before the cut. (b) `FI-13`, a task of `FI-12`, is filed as a `Sub-task`, the type that sits under a story. Cost:
`TP-033`'s uncounted-bug arm stands on a shape only a direct write produces.

**D24 — FE1 touches more than §3 lists, and draws Verify and log disabled (2026-12-23, FE1).** §3 gives FE1 the
queries, three screens, the release view, the router and the labels. The row marks also need
`ReleaseContentsRow.tsx` and `ReleaseAreaGroup.tsx` (a `projectId` prop), a route needs its `app/routeMeta.ts`
row, the filters type is in `api/types.ts`, and the finding page is split into several files. S3 lists
`Finding.VerifyButton`, whose dialog is FE2's: FE1 draws it disabled, not absent. Cost: none for FE2, which
edits the button's place in `FindingPage.tsx`.

**D25 — Where Q3's data differs from TD2's (2026-12-23, Q3).** (a) TD2's `F4` has no file, and `TP-060` (with
`TC-FND-065`) asks for the finding's files: `TP-060` gives `F4` one of its own, `split-total.png`, and leaves
`noFileReason` out. (b) Only `TP-061` cites a test result; elsewhere `F1` carries a `noFileReason` in place of
`T4`'s file. (c) `TP-061` cites two results of one run, one by the open finding and one by the logged one, where
`TC-FND-061` logs on a fresh run. (d) `TP-053` has a logged, a closed and an open finding (the third found in
the task), as Q3's bullet asks, where `TC-FND-056` has `F1`, `F2` and one in `FI-13`. (e) As D23 (b), `FI-13`
is a `Sub-task`; `FI-10` is not filed, since no row asserts an epic. Cost: cases and tests are read side by
side, not number for number.

**D26 — What S4 and S6 leave open, as FE2 built it (2026-12-23, FE2).** (a) The spec preselects an outcome only
for a report that says it still fails; otherwise the dialog opens on **New bug**, the other reading being no
outcome chosen. (b) **Already known** offers the similar issues and a search over the project's open
non-epic issues; nothing is picked in either. (c) D17 lists a logged finding's files in `Issue.attachments`
with nothing that tells them from the issue's own, so the issue page's description still offers **Remove** on
them and the press is refused (`422 finding-logged`). The contract says they cannot be removed there; hiding
the button needs a member that marks them. Cost: (c) is a refused press with a notification; the plan owner
decides whether the contract should carry the mark.

**D27 — What B2 settled where the plan and the spec are silent, or read two ways (2026-12-23, B2).** (a) The spec says
`row_version` is "raised by every change". A note and a removed file do **not** raise it: neither answers the new version,
a note is a row of its own, and raising it would refuse the next save of a person editing the report beside an assistant
that notes. The other reading is every write that changes what `getFinding` shows. (b) `updateFinding` judges
`foundInKey`, `testId` and `stackId` only when they differ from what the finding holds, so an issue that has left the
release does not stop the report being completed; the other reading re-judges every replace. A deleted found-in or
same-as issue reads as an absent key, so a replace then clears the link. (c) A finding turned back from `BUG` to
`QUESTION` loses `ruled_by` and `ruled_at`. (d) `foundInKey` may be a task listed under a story of the release (§2's "a
task's story's epic"); the refusal's detail says issue, not bug or story. (e) The own-run rule for a token covers removing
a file as well as recording and editing. (f) `assignFinding` has no state rule: any finding, in any release state.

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
- **As built (2026-12-23):** `docs/specs/openapi.yaml` carries the twelve operations (`listFindings` :13720 …
  `removeFindingFile`), the `FindingId` parameter, 20 new schemas and the changed ones; `schema.d.ts` and
  `schema.ts` regenerated. Where the spec was silent: `severity` and `priority` are `Priority`; a note takes
  `FindingNoteInput` and answers `FindingNote`; the list answers `FindingSummaryPage`; `SimilarIssue` and
  `SimilarReason` are named; assign and note are allowed in every state; a finding that cannot be reopened is
  `422 finding-not-open`; `FindingLog.checked` is an inline `SCREEN | API_ONLY` (C# `FindingLogChecked`, not
  `CheckedSurface`); `FindingLog.title` is at most 200; `removeFindingFile` answers `404` for a cited result's
  file and `403 assistant-not-allowed` to the in-app and agent tokens. D16, D17. Also written, outside §3: 20
  aliases in `frontend/src/api/types.ts`; 14 factories in each `fixtures.ts` (a bare finding: title only,
  environment and build from the run, so `missing` lists the other six). Both `contractBodies.ts` and
  `lib/labels.ts` untouched. Gate: client 3 files, 13 tests green; `npm run build` in `frontend/` green; the
  releases and tracker tests 761 of 762. The red one, `RunbookJourneys.test.tsx` "J2 TP-002 AC6 …"
  (`unmocked read: /issues/DPT-5/refinement`), fails the same way on a copy of `HEAD` without this task's
  changes: plan 045's journey has no arm for plan 048's read. Left as it is. Also green: `npm run build` and
  lint in `packages/`, frontend lint and `src/api` (868), the CLI and MCP `release*` and `issue*` tests
  (115, 79), `responseCredentials` and `tierClaims`; a throwaway test found every new factory valid against
  the contract. A scratch run of `Tcms.ContractGen` adds 20 types and removes or renames none;
  `Tcms.Server` then has 6 compile errors, all in B1's view builders (`IssueViews.cs`,
  `ReleaseCheckViews.cs`, `ReleaseContentsReader.cs` ×3, `Releases/Runs/RunReader.cs`). Unverified: no
  server answers these operations yet. Not committed: the queue commits.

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
- **As built (2026-12-23):** `backend/db/migrations/V42__findings.sql`: `release_finding`, `release_finding_note`
  (both forced RLS; 130 policies, 33 scripts), `release_check.finding_id`, `issue_type.is_defect` (back-filled per
  company), `FINDING` in the `owner_type` CHECK, the seed function restated from `V25`'s; one constraint beyond the
  spec, `ck_release_finding_number` (`>= 1`). Entities scaffolded (`Tracker/Persistence/ReleaseFinding*.cs`), no
  behaviour partial. `AttachmentOwner.Finding`. The stubs are automatic (`MapContractStubs`), so neither a stub
  table nor `ContractStubEndpointsTests.cs` changed. The new members are served empty or null in `IssueViews`,
  `ReleaseCheckViews`, `ReleaseContentsReader` and `RunReader`. Also written, outside §3: ERD §7c point 11; two
  `by_token` rows in `Harness/ExportCoverage.KeptOnPurpose`; the pinned table, script and policy lists; positional
  constructors in seven `Tracker.UnitTests` files; `Schema/FindingSchemaTests.cs` and
  `Schema/DefectTypeMigrationTests.cs` (TP-071, TP-072). Gate: build 0 warnings, format clean; ContractGen 23,
  Server unit filter 4, Storage unit 177, Architecture 158, `.Schema.` 186, all green. Storage ran with `TMPDIR` on
  a scratch disk image: this Mac's disk is under the 5% floor, and one test is red without it. Also green: the
  edited unit classes (Server 5, Tenancy 5, Tracker 326) and the two export sweeps (9). Not run:
  `Tcms.ContractTests`, whose stub checks are expected red until B3 has served all twelve. Not committed: the queue
  commits.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/046-findings.md` has a `TP-` scenario for each of AC1–AC18, each bound to
its executor (Q1–Q5, B2's and B3's unit tables where they hold a criterion), the harness looked up from the repo, and Definition of Ready and Done.
**Depends on:** none (D9).
**Budget:** ~85k. Floor 25k; `qa-dotnet` skills 12k; spec `## Acceptance criteria`, `## Testing`,
`## API surface` 15k; `Harness/`, two acceptance folders 12k; writes 12k; read-back 6k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- Each criterion is bound to the Q task of the task that builds it (D10): Q1 (B2) AC1–AC5, AC18 and the
  recording halves of AC9, AC11, AC12, AC13; Q2 (B3) AC6–AC8, AC10, the deciding halves of AC9, AC11, AC12,
  AC13, and AC16's files; Q3 (B4) the findings on the reads, AC14, AC16's agent context and AC17's data;
  Q4 AC17's page and J1–J4; Q5 AC15 and AC3's upload paths. A scenario bound to Q1–Q3 names its class.
- §2's "Complete" and "Logging" tables get their own rows, one per table row.
- **Not in TD1:** cases (TD2) and tests (Q1–Q5, B2–B4, T1, FE1, FE2).
- **As built (2026-12-23):** `docs/test-plans/046-findings.md`, 91 scenarios `TP-001`–`TP-091`: J1–J4 and the run
  page `TP-001`–`006` (Q4), Q1 `007`–`028`, Q2 `029`–`052`, Q3 `053`–`061`, Q5 `062`–`070`, implementation
  tasks' own and G1 `071`–`086`, existing coverage `087`–`091`. AC1–AC18 are traced in §10.1, §2's "Complete"
  and "Logging" tables row by row in §10.3, the spec's errors in §10.4; Ready and Done are §11. Executors
  `qa-api-dotnet`, `fe-react`, `tooling-engineer`, `be-dotnet`. No existing test covers findings (§7). Added
  D13 (`V42`, not `V31`), D14 (the web's procedure copy), D15 (half of AC18 to Q2) and wrote the `TP-` rows
  into the Q blocks. Open for the spec owner: §12 OQ1, OQ3, OQ5, OQ7, OQ11. No gate (a document); nothing was
  run.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/046-findings.md` holds a case for every one of AC1–AC18 and a journey case
for J1–J4, each citing the spec's `AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1. No task depends on TD2 (D10): a Q task reads its cases if they have landed.
**Budget:** ~95k. Floor 25k; `qa-dotnet` skills 12k; TD1 7k; spec `## Architecture`, `## Error handling`,
`## Acceptance criteria`, `## Experience` 20k; plan §2 5k; writes 20k; read-back 8k.
**Gate: none** — a suite of documents.

- Worked examples: every row of §2's "Complete" and "Logging" tables; the composed bug text of one report
  with an image and a log file, and of one with a no-file reason, both as literals.
- **Not in TD2:** automation.
- **As built (2026-12-23):** `docs/test-cases/046-findings.md`, 76 cases `TC-FND-001`–`076` (journeys 12,
  rules 25, states and permissions 14, data, interaction and concurrency 20, field 5; P1 67, P2 9). J1–J4 are
  `001`–`003`, `004`, `005`–`006`, `007`; "AC → TC" covers AC1–AC18 and "TP → TC" `TP-001`–`091` (086, 089–091
  have no case, automation only). Literals are in "Worked numbers": `missing` arrays W-C1–W-C3, the six refusals
  W-L, the composed bug text in full W-T1 (image and log) and W-T2 (no file), similar W-S, list filters W-F,
  prompt substrings W-P. Also written, not in §3: the basis `docs/test-cases/046-findings-basis.md`, with
  questions Q-1–Q-9. To read before writing tests: the prompt's wording is specified nowhere, so W-P's substrings
  bind Q3 and B4 (Q-1); TP-038's "empty sections left out" cannot be reached through `logFinding` (Q-5);
  `missing` follows §2's order, not the contract enum's (Q-3). No gate (a document); nothing was run.

### Q1 — API acceptance tests: recording, lists, notes, files

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.046Q1/` (a temporary project, D10) holds 22 acceptance tests
in the namespace `Tcms.IntegrationTests.Acceptance.Findings`, each citing its `AC<k>` and `TP-` id, for what
B2 builds: AC1, AC2, AC3 (attach, the cited result's files, remove only its own), AC4's list and filters,
AC5, AC9's ruling of a question a bug, the recording half of AC11 (with the refusals of assign, kind and
ruling), AC12's stale update, AC13's no new finding and completing after the close, and AC18. They build
and list, 22 of them; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~120k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 6k (TD2's
cases 6k more if landed); spec `## API surface` 9k; plan §2 4k. `Harness/`, `Acceptance/Runbooks/` (how a run
is set up), `Acceptance/Media/` as patterns ~22k. Project and shim 3k; two classes and helpers 20k; read-back
6k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.046Q1 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.046Q1 --no-build --list-tests`; the list shows 22 tests. It runs none.

- The project is as `docs/specs/parallel-work-rules.md` says: references
  `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, one `QSuiteSetup` (`[SetUpFixture]` calling
  `new SuiteSetup().StartAsync()` and `StopAsync()`), helpers inside the project named `Rec…`, not in
  `Tcms.slnx`, nothing written under `Harness/`. If the harness has no build output yet, build
  `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- Classes: `FindingReportTests` (17: AC1 ×3 — a Member records, an assistant token records on its person's
  run and is flagged, an `Idempotency-Key` replay; AC2 ×4 — the missing parts, evidence, expected and
  decided-by for a bug, environment and build copied from the run; AC3 ×3; AC4 ×1; AC5 ×2; AC9 ×1; AC12 ×1;
  AC13 ×2) and `FindingAccessTests` (5: AC11 ×3 — a token on another person's run, each non-person
  credential refused assign, kind and ruling, the in-app assistant, the server agent and a CI token record
  none; AC18 ×2 — another company, a project with no grant).
- A scripted token plays the assistant; no model is called. A run is set up through the API as
  `Acceptance/Runbooks/` does.
- Expected values are the literals of TD2's cases, or of the spec and plan §2's tables where TD2 has not
  landed; never computed by a copy of the rules.
- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** verifying, closing, reopening (Q2); what the release, run, issue and prompt reads show (Q3);
  UI (Q4); package tests (Q5); running anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.046Q1/` holds the 22: `FindingReportTests.cs` (17,
  `TP-007`–`023`) and `FindingAccessTests.cs` with two fixtures, `FindingAccessTests` (`TP-024`–`026`, on
  `RunStartAiTest`) and `FindingIsolationTests` (`TP-027`, `028`, on `RunStartTest`); helpers `RecBodies`,
  `RecFindingClient`, `RecSweep`; `QSuiteSetup`. Gate: build 0 warnings, 0 errors; `--list-tests` shows 22;
  `dotnet format <project> --verify-no-changes` clean. **Built, never run.** Arranged by SQL: the `LOGGED` and
  `CLOSED` rows of `TP-017`; `created_at` of findings, notes and a result file moved back (the clock stands still);
  in `TP-022` a run row copied onto the open release, so the refusal does not depend on which check comes first.
  Where the basis was silent or could not be staged: TD2's `R2` "started by Milo" is `409 area-owned` once Nora
  owns the part, so `TP-019`'s is Nora's second run and `TP-024` uses Bo's assistant on Milo's run; `TP-018`
  asserts the `400` for a stranger as owner by status only; `TP-020` expects `release.finding_ruled` for a ruling
  with no found-in issue too; `TP-026` adds `removeFindingFile` (TC-FND-046) to record, update and note; `TP-017`
  lists five findings (D22).

### B2 — recording a finding: report, completeness, notes, owner, files

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `listFindings`, `createFinding`, `getFinding`, `updateFinding`, `assignFinding`,
`addFindingNote`, `getFindingFile` and `removeFindingFile` work; Q1's 22 acceptance tests pass, and
`FindingRulesTests.cs` (the "Complete" table) and `FindingServiceTests.cs` cover the branches.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` "A full report", `## API surface`,
`## Error handling` 12k; plan §2 6k; `Releases/Runs/RunService.cs`, `Attachments/` (`IssueFiles.cs`,
`RunFiles.cs`, claim, download) ~32k; Q1's classes ~12k. Files 24k, two unit test classes 8k; read-back 10k;
churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"`,
`dotnet test tests/Tcms.Acceptance.046Q1`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q1's tests: a compile error, a fixture that does not start or a path the contract
  does not have is a wiring repair, named in `As built`; never an assertion, data or timeout.
- Create locks the release row, refuses by state, then takes `max(number) + 1`; `Idempotency-Key` replays.
- `environment` and `build` absent on create are copied from the run.
- `updateFinding` replaces the report: an absent optional member is cleared, `severity` excepted; a session
  changing `QUESTION` to `BUG` with `expected` and `decidedBy` sets `ruled_by`, `ruled_at` and posts the
  ruling comment.
- `draftIds` and `attachment:` references in `steps` and `actual` are claimed to owner `FINDING`.
- The cited result's files are listed with the finding's own and served by `getFindingFile`;
  `removeFindingFile` removes only a finding's own.
- Design the `FindingRules` and `FindingService` unit tests branch by branch against the floor G1 measures;
  measure nothing.
- **Not in B2:** similar, log, close, reopen (B3); marks on other reads (B4).
- **As built (2026-12-23):** the eight operations are served (`backend/src/Tcms.Server/TcmsApp.cs:204`,
  `Releases/Findings/FindingEndpoints.cs`). Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format Tcms.slnx
  --verify-no-changes` exit 0; `…Releases.Findings` 84 passed; `Tcms.Acceptance.046Q1` 22 passed on its first run, so no
  wiring repair (`Storage__MinFreePercent=1`: the disk here is 97% full); `Tcms.ArchitectureTests` 158 passed. Also run,
  filtered, for the two existing things changed: `Tcms.IntegrationTests` `~Comment` 67 passed, `Tcms.ContractTests`
  `~ErrorBodyPolicy` 18 passed. Code: `Releases/Findings/` (`FindingService`, `FindingReader`, `FindingRules`,
  `FindingEndpoints`, `FindingAnswer`, `FindingCaller`, `FindingWrite`, `FindingContent` and the body records),
  `Attachments/FindingFiles.cs`, `Persistence/ReleaseFinding*.Behaviour.cs`. Outside §3's list: six problem types in
  `Tcms.Http/ProblemResults.cs`; `CommentService.StageAsync` (one comment added to the caller's unit of work, used by
  the ruling); the DI rows, `TrackerTelemetry` and the route mapping. The 84 unit tests were each seen failing against a
  mutated source. Unverified: no test asserts the span `tracker.release.finding.create`, the counter
  `tcms.tracker.releases.findings` (`event=recorded`) or any of the five log lines; `FindingServiceTests` covers the
  answer mapping, the entity's changes and the list's own decisions, while the service's writes are covered by Q1 alone;
  `FindingReader`'s `duplicateOf` has no data until B3 closes a duplicate.

### Q2 — API acceptance tests: verifying, ruling, closing

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.046Q2/` (a temporary project, D10) holds 24 acceptance tests
in the namespace `Tcms.IntegrationTests.Acceptance.Findings`, each citing its `AC<k>` and `TP-` id, for what
B3 builds: AC6 (the bug, its evidence, the link), AC7, AC8, AC9's question that cannot be logged and the
close as not a bug, AC10, AC11's deciding half, AC12's concurrent log, AC13's ruling, closing and logging
after the release closes, and AC16's files. They build and list, 24 of them; none is run and none asserts
`501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~125k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 8k (TD2's
cases 8k more if landed); spec `## Architecture`, `## API surface`, `## Error handling` 17k; plan §2 6k.
Q1's project as the pattern ~8k. Project and shim 3k; two classes and helpers 22k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.046Q2 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.046Q2 --no-build --list-tests`; the list shows 24 tests. It runs none.

- The project is shaped as Q1's, with its own helpers named `Log…`, so G1's fold meets no clash. B2 is
  mid-edit beside you: build only this project, against the harness's last build (Q1 left one); never
  `Tcms.slnx`, never `Tcms.IntegrationTests`.
- Classes: `FindingLogTests` (17: one per row of §2's "Logging" table (6) and of "What each outcome writes"
  (3); the bug's evidence and the link; the similar list; one concurrent pair of `logFinding` calls making
  one issue; `finding-changed` on a log; a log after the release closed; two for AC16; a non-person refused
  to verify) and `FindingRulingTests` (7: not a bug with a reason; cannot reproduce; duplicate, with
  `not-a-duplicate-target`; two reopens; a non-person refused to close and reopen; a close after the release
  closed).
- Expected values are the literals of TD2's cases, or of the spec and plan §2's tables where TD2 has not
  landed.
- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** recording, completing, listing, noting (Q1); the other reads and the prompt (Q3); UI (Q4);
  package tests (Q5); running anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.046Q2/` holds the 24: `FindingLogTests.cs` (17,
  `TP-029`–`045`) and `FindingRulingTests.cs` (7, `TP-046`–`052`) on `LogFindingTest` (over `RunStartTest`);
  helpers `LogFindingClient`, `LogFindingBodies`, `LogFindingTexts`, `LogFindingShop`, `LogFindingRecords.cs`;
  `QSuiteSetup`. Gate: build 0 warnings; `--list-tests` shows 24; `dotnet format <project> --verify-no-changes`
  clean. **Built, never run.** Arranged by SQL: the uncounted bug's parent (D23) and the product-AI tokens'
  `api_token.purpose`. Assumed where the contract names no key: a closure's `400` is keyed `note` or
  `duplicateOfId`; `finding-incomplete`'s `detail` holds `account` and `decid`. `TP-038`'s "empty sections left
  out" is not asserted (it cannot be reached through `logFinding`).

### B3 — verify and log, similar, close and reopen

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `listSimilarToFinding`, `logFinding`, `closeFinding` and `reopenFinding` work; a logged issue
serves the finding's files; `FindingRules` passes every row of §2's tables in unit tests, and
`BugReportTextTests.cs` and `SimilarReaderTests.cs` cover their branches. Q2's 24 acceptance tests pass.
**Depends on:** Q2 (the tests it turns green), B2 (same solution; the report and its files exist).
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec `## Architecture` from "Verifying is logging" to
"What a finding's files are" 9k; plan §2 8k; `IssueWriteService.cs`, `IssueService.cs` create path,
`CommentService.cs`, `TestVerdictService.cs`, `IssueFiles.cs`, `IssueAttachmentService.cs` ~42k; Q2's two
classes ~14k. Files 20k, unit tables 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"`,
`dotnet test tests/Tcms.Acceptance.046Q2`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q2's tests: wiring repairs only, named in `As built`.
- One transaction per log (§2); the issue, comment and verdict services join it (D5). Events leave through
  the outbox only on commit.
- The issue attachment `GET …/content` also resolves files of findings whose `issue_id` is that issue, the
  cited results' included; `DELETE` on one answers `422 finding-logged`. They are not added to
  `IssueFiles.RowsOf`, which the issue's delete removes.
- `reopenFinding`: `CLOSED`, or `LOGGED` with outcome `EXISTING`, or `LOGGED` with a deleted issue; it
  clears the log and close columns.
- Design the unit tables branch by branch against the floor G1 measures; measure nothing.
- **Not in B3:** the other reads and the prompt (B4).

### Q3 — API acceptance tests: what every read shows, and the prompt

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.046Q3/` (a temporary project, D10) holds 9 acceptance tests
in the namespace `Tcms.IntegrationTests.Acceptance.Findings`, each citing its `AC<k>` and `TP-` id, for what
B4 builds: AC1 and AC4's findings on each issue of the release contents (a task's under its story), the
run's findings (AC17's data), AC6's two issue pages (`findings`, `loggedFrom`, the verdict's finding), AC13's
`openFindingCount` and a release that closes with open findings, AC14 twice (the prompt, and a stack's own
procedure keeping it), AC16's agent context, and AC3's `removeRunFile` refusal. They build and list, 9 of
them; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~90k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 4k (TD2's cases
4k more if landed); spec "The prompt", `## API surface` "Changed", `## Acceptance criteria` 7k; plan §2 3k.
Q1's project as the pattern ~8k. Project and shim 3k; one class and helpers 12k; read-back 5k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.046Q3 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.046Q3 --no-build --list-tests`; the list shows 9 tests. It runs none.

- The project is shaped as Q1's, with its own helpers named `Read…`. B3 is mid-edit beside you: build only
  this project, against the harness's last build; never `Tcms.slnx`, never `Tcms.IntegrationTests`.
- Class: `FindingReadTests`. A test sets its findings up through the API (a recorded, a logged and a
  closed finding), then asserts what the read serves.
- The prompt tests assert the report instructions the spec's "The prompt" lists, as literals from TD2's
  cases; a plan 045 prompt test that this contradicts is not yours to edit.
- **Read-only from here:** B4 treats these tests as the spec and repairs wiring only.
- **Not in Q3:** the findings' own operations (Q1, Q2); UI (Q4); package tests (Q5); running anything.
- **As built (2026-12-23):** `backend/tests/Tcms.Acceptance.046Q3/`: the project file, `QSuiteSetup.cs`,
  `FindingReadTests.cs` (9, `TP-053`–`061`), `ReadFindingTest.cs` (on `RunStartTest`), `ReadFindingClient.cs`,
  `ReadFindingBodies.cs`, `ReadFindingShop.cs`. `dotnet build tests/Tcms.Acceptance.046Q3 --no-dependencies`:
  0 warnings, 0 errors; `--no-build --list-tests` lists 9; `dotnet format … --verify-no-changes` on the project
  exits 0. None has run. All but `TP-058` and `TP-059` set up through `createFinding`, `logFinding` and
  `closeFinding`, so they need B2 and B3. Data differences from TD2 are D25. Order is asserted by number on the
  contents rows and the run, and newest first on the found-in issue's `findings` (the first finding's
  `created_at` moved back by SQL); `loggedFrom` holds one finding, so its order is not asserted. The prompt
  tests assert `W-P`'s four substrings under `## Report` and no `Draft bugs`: "read the release's findings
  first" and "tell the tester how many and where" have no literal in TD2, so no test proves them.

### B4 — what every read shows, and the prompt that records

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseContents` carries `openFindingCount` and each issue's findings; `getRunbookRun`
carries its findings; issue detail carries `findings`, `loggedFrom` and verdicts' finding; agent context
carries the finding of a failed verdict; `removeRunFile` refuses a file a logged finding cites;
`getPackPrompt` and `DefaultTestProcedure.md` say what the spec's "The prompt" says. Q3's 9 acceptance tests
pass, and `PackPromptFindingsTests.cs` covers the report part's branches.
**Depends on:** Q3 (the tests it turns green), B3 (same solution).
**Budget:** ~130k. Floor 25k; skill `be-dotnet` 8k; spec "The prompt", `## API surface` "Changed" 5k;
`ReleaseContentsReader.cs`, `Runs/RunReader.cs`, `Runs/RunService.cs`, `PackPromptBuilder.cs`,
`IssueViews.cs`, `AgentContextService.cs` ~48k; Q3's class ~6k. Changes 20k, tests 6k; read-back 10k; churn
×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"`,
`dotnet test tests/Tcms.Acceptance.046Q3`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q3's tests: wiring repairs only, named in `As built`.
- Findings of a release are read once per page, never per row; a task's finding shows under its story.
- The finding instructions are in `PackPromptBuilder`'s fixed **Report** text, so a stack's own procedure
  keeps them; the default procedure loses "Draft bugs for the tester to read". A plan 045 prompt test that
  asserts that step is another plan's and is not run here: G1 finds it, and one this change contradicts is a
  dated `D<n>` (the decision is the spec's "The prompt").
- Design the prompt-report unit tests branch by branch against the floor G1 measures; measure nothing.
- **Not in B4:** tools (T1), screens.

### Q4 — web journey tests: J1–J4 and the run page

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/releases/FindingJourneys.test.tsx` holds 6 Vitest + RTL journey tests,
each citing its `AC<k>` or `J<n>` and its `TP-` id, titled "J3 …" (a Member rules a question a bug, or not a
bug with a reason), "J4 step 2 …" (a new finding opened from `new?runId=&testId=` arrives filled in), "J1 …"
(verify and log as a new bug, with a similar issue shown and `finding-changed` surviving), "J2 …" (a bug
that still fails: `<KEY> still fails`, Screen checked, the row reads Failed), "J4 step 1 …" (**Write
finding** on a failed result) and "AC17 …" (the run page lists the run's findings). They compile (`tsc -b`,
lint) and list, 6 of them; none is run and none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~95k. Floor 25k; skill `fe-react` 8k. TD1's rows 4k; spec `## Experience`, `## Acceptance
criteria` AC17 10k. An existing page test, `src/test/fixtures.ts`, `renderingIntoAnErrorBoundary` and the
router-render helper as patterns ~18k. Six tests 14k; read-back 6k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/FindingJourneys.test.tsx)`;
the list shows 6 tests. It runs none.

- It runs beside backend and packages tasks, never beside FE1 or FE2 (D11): `tsc -b` compiles the whole tree.
- Drive the screens through the app's router at their routes (`/projects/:projectId/releases/:releaseId/findings`,
  `…/findings/:findingId`, `…/findings/new`, the run's page) with the existing render helper; import no file
  FE1 or FE2 creates, so the file compiles before they exist. Fetch doubles come from `src/test/fixtures.ts`
  (C1 built the new shapes) and anchor path-keyed arms (`/^\/findings\/[^/]+$/`).
- Never build your own `QueryClient`.
- **Read-only from here:** FE1 and FE2 treat these tests as the spec and repair wiring only (a label or a
  role name they chose differently from `## Experience`).
- **Not in Q4:** component tests (FE1, FE2), package tests (Q5), the server.
- **As built (2026-12-23):** `frontend/src/features/releases/FindingJourneys.test.tsx` holds the 6 tests (`J1` :520, `J2`
  :630, `J3` :690, `J4 step 1` :779, `J4 step 2` :801, `AC17` :853). TD2's cases landed during
  the task, so the data is theirs: FI-12, FI-14, T4, F1, F2, F4 and the ruling texts. `J1` sends three logs
  (`finding-incomplete`, then completed in place, then `finding-changed`, then accepted). Not covered here:
  TC-FND-003's conflict between two page edits (FE1's TP-081) and the ruling comments, which the server posts.
  The controls assumed where `## Experience` names none are listed in the file's header. D19. Gate:
  `npm ci && npx tsc -b && npm run lint` green, `npx vitest list` shows 6; `citedFiles` and `tierClaims` 10 of
  10. Unverified: none of the 6 has run. `docs/agent-context/fe-react.md` not updated (the prompt allowed one
  file). Not committed: the queue commits.

### Q5 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/findings.acceptance.test.ts` (4 tests: `release findings` lists;
`release finding` reads one with its similar issues; `finding-save` creates, and updates, a finding with files
by path; `finding-note` adds a note) and `packages/mcp/src/findings.acceptance.test.ts` (5 tests:
`tcms_read_findings` `list`, `finding` and `similar`; `tcms_write_finding` `create`, `update` and `note`;
`upload-link` over `--http` answers a project upload link and its `curl` line; stdio takes file paths; no
log, close, reopen or assign arm is offered), each citing `AC15` or `AC3` and its `TP-` id, through the
contract's fetch doubles. They build and list, 9 of them; none is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~80k. Floor 25k; skill `tooling:tool-capability-contract` 8k. TD1's rows 3k; spec `## API
surface` 6k. An existing CLI and MCP release test and `packages/client/src/test/fixtures.ts` as patterns
~14k. Nine tests 10k; read-back 5k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/findings.acceptance.test.ts && npx vitest list --root mcp src/findings.acceptance.test.ts)`;
the lists show 4 and 5 tests. It runs none.

- It never runs beside T1 (D11), and builds in the root script's order (`npm run build`), never
  `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates.
- Expected bodies are literals checked against `openapi.yaml`, never built by copying the CLI's own code.
- **Read-only from here:** T1 treats these tests as the spec and repairs wiring only.
- **Not in Q5:** the web (Q4), the server, T1's own unit tests.
- **As built (2026-12-23):** `packages/cli/src/findings.acceptance.test.ts` holds 4 tests (TP-062–065, `describe` at
  :158, :176, :209, :264) and `packages/mcp/src/findings.acceptance.test.ts` holds 5 (TP-066–070, :180, :234, :275,
  :305, :337). Flags and argument names are D18's. TP-070 cites AC15; the test plan traces it to AC11. TP-062 also
  accepts `open` or `to verify` for a finding's standing, and TP-063 expects the `rowVersion` printed. The gate is
  green: `npm ci`, `npm run build` (which type-checks both files), lint in the three packages, and both `vitest list`
  commands (4 and 5); `citedFiles` and `tierClaims` pass (10 tests). Built and unverified: neither acceptance file
  has been run. `docs/agent-context/tooling-engineer.md` was not updated: the task's prompt allowed two files.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_findings` and `tcms_write_finding` and the commands `release findings`,
`release finding`, `finding-save`, `finding-note` work. Q5's 9 acceptance tests pass (AC15 and AC3's upload
paths through the contract fixtures), `findings.test.ts` beside each package's sources covers the branches,
and the surface spec lists them.
**Depends on:** Q5 (the tests it turns green), C1 (the contract it binds to, D12).
**Budget:** ~125k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface` 9k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~22k; `packages/mcp/src/reads.ts`,
`writes.ts`, `tool.ts` and the upload-link arm ~28k; Q5's two files ~4k. Changes 20k; tests 10k; read-back
10k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/findings && npx vitest run --root mcp src/findings && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`.
Do not run the unfiltered suites.

- Yours is the first run of Q5's tests: wiring repairs only, named in `As built`.
- Arms: read `view` `list`, `finding`, `similar`; write `create`, `update`, `note`, `upload-link`. No log,
  close, reopen or assign arm.
- `list` takes a release, or `areaId` with `status` for the area's past findings.
- Files: paths on the CLI and stdio MCP; `--http` MCP answers a project upload link and its `curl` line, as
  `tcms_write_runbook_run` does.
- Tool descriptions say: one finding per fault, read the list first, never a password, PIN or token.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`). The new
  tools are in no AI job's list.
- **Not in T1:** verifying (a person's, on screen); the server (it binds to the contract).
- **As built (2026-12-23):** `release findings` and `release finding` (`packages/cli/src/reads.ts:2053`,
  `:2095`), `release finding-save` and `finding-note` (`packages/cli/src/writes.ts:2747`, `:2825`),
  `tcms_read_findings` and `tcms_write_finding` (`packages/mcp/src/finding.ts:93`, `:232`). 123 commands, 61
  tools. What both refuse before sending is `packages/client/src/core/finding.ts`; `draftsBeside` in
  `core/files.ts` now serves it and `uploadRunFiles`. Beyond D18: `release findings` takes `--status`,
  `--page`, `--size` (`view: list` the same, 25 a page); `release finding-save` takes `--idempotency-key` with
  `--run`; `--json` of `release finding` is `{finding, similar}`; a report member nobody has, or `runId` in
  the file, is refused. The `assistant-not-allowed` sentence now names runs and findings, and `409
  finding-changed` has one of its own (`core/refusal.ts`). Surface spec §3.23. Q5's 9 tests passed on their
  first run: no wiring repair. Gate green: build and lint in the three packages; CLI 268, MCP 34, client 10
  tests. Also green: the MCP conformance, count, server, read and tool-scope tests, `citedFiles`,
  `tierClaims`, the client's `core` tests. Red: both `guideCopies.test.ts` (D20). Built and unverified: the
  tools and commands have met the contract's fetch doubles only, never a server or a real assistant.

### FE1 — the findings list, a finding, and the release page's marks

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1–S3 work apart from **Verify and log**: the release page shows the count and
each issue's findings, the list filters, and a finding is read, completed, written from `new?runId=&testId=`,
assigned, noted, ruled, closed and reopened. Q4's "J3 …" and "J4 step 2 …" tests pass, and component tests
of its own cover the list, the finding page and the release page's marks.
**Depends on:** Q4 (the tests it turns green), C1 (the contract it binds to, D12).
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k; spec `## Experience` S1–S3 8k; `ReleaseContentsView.tsx`,
`router.tsx`, `MarkdownEditor.tsx` and `MarkdownText.tsx` props, queries and `lib/labels.ts` ~35k; fixtures
7k; Q4's file ~4k. Files 30k; component tests 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/FindingsPage src/features/releases/FindingPage src/features/releases/IssueFindings && npx vitest run src/features/releases/FindingJourneys.test.tsx -t "J3 |J4 step 2")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q4 tests: wiring repairs only, named in `As built`.
- Routes `/projects/:projectId/releases/:releaseId/findings` and `…/findings/:findingId`, `new` for a new
  one.
- Filters live in the address; the list opens on **To verify**.
- Status, kind and **Not complete** are text with an icon, never colour alone.
- `finding-changed` keeps what was typed and shows the other change.
- Design the component tests branch by branch against the floor G1 measures; measure nothing.
- **Not in FE1:** the verify dialog, the run, close-dialog and issue-page changes (FE2); the journey tests
  (Q4 wrote them).
- **As built (2026-12-23):** S1–S3 work apart from **Verify and log**, which is drawn disabled (title "Verifying on
  this screen is not built yet.") for FE2 to wire. Routes `frontend/src/app/router.tsx:981` and `:989`; release
  header and rows `ReleaseContentsView.tsx` (`FindingsBar`) and `ReleaseContentsRow.tsx:88`. New in
  `features/releases/`: `FindingsPage.tsx` (with `findingFilters.ts`), `FindingPage.tsx`, `NewFinding.tsx`,
  `IssueFindings.tsx`, `FindingReportForm.tsx`, `FindingReportView.tsx`, `FindingFiles.tsx`, `FindingNotes.tsx`,
  `FindingDialogs.tsx`, `TheirChanges.tsx`, `findingReport.ts`, `findingPageState.ts`, `findingPageParts.tsx`,
  `useFocusFirstError.ts`; also `api/queries/findings.ts` and `lib/findingPaths.ts`. Test ids: the spec's, plus
  `Findings.{Content,Row,Link,IssueLink,Foot,PreviousPage,NextPage,Empty,NoMatch,ShowAll,BackToRelease}`,
  `Finding.{Header,Content,Facts,Outcome,ClosedBanner,NoRun,NotABugButton,EditButton,CancelButton,TheirChanges,
  RuleBugDialog,CloseDialog,NoteRunSelect}`. **Q4's "J3 …" and "J4 step 2 …" passed on their first run, with no
  wiring repair.** Choices: **Seen again in** offers only later runs of the finding's own run part
  (`listRunbookRuns` needs a part); S2 names no found-in filter, so there is none; **Remove** is offered on a
  file only once the cited result is read and does not list it. Built and unverified: nothing was run against a
  server or a browser. Gate: `npm ci`, `npm run build`, `npm run lint` clean; the three component prefixes 70 of
  70; `-t "J3 |J4 step 2"` 2 passed, 4 skipped.
- **As built (2026-12-23), outside the gate:** a slip in a file search ran the unfiltered frontend suite once,
  4753 of 4759. The six red: Q4's four that are FE2's; `RunbookJourneys` "J2 TP-002 AC6 …" (C1's note,
  `unmocked read: /issues/DPT-5/refinement`); and `ModulesJourneys` "AC7 TP-007 …", red alone too: it wants no
  `Palette.Row` containing "Timesheet", and `app/CommandPalette.tsx:433` always draws `Search all test cases for
  “Timesheet”`. FE1 touches neither file.

### FE2 — verify and log, and findings elsewhere

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S4–S6 work: **Verify and log** with its three outcomes, **Write finding** on a
failed result and the run's findings, the close dialog's count, and the issue page's two blocks. Q4's other
four tests ("J1 …", "J2 …", "J4 step 1 …", "AC17 …") pass, and component tests of its own cover the dialog,
the run's block and the issue page's blocks.
**Depends on:** Q4 (the tests it turns green), FE1 (same tree; `FindingPage.tsx`, `findings.ts`).
**Budget:** ~135k. Floor 25k; skill `fe-react` 8k; spec `## Experience` S4–S6 7k; `FindingPage.tsx`,
`RunPage.tsx`, the close dialog, `IssueDetailPage.tsx`'s Testing section, `VerdictDrawer.tsx` props ~38k;
fixtures 7k; Q4's file ~4k. Files 22k; component tests 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/VerifyFindingDialog && npx vitest run src/features/releases/FindingJourneys.test.tsx)`.
Do not run the unfiltered suites.

- Yours is the first run of those Q4 tests: wiring repairs only, named in `As built`.
- **<KEY> still fails** is offered only when the finding reads `returnable`, and preselected when `stillFails`;
  **Screen checked / API only** has no default.
- Nothing in the similar list is preselected.
- The dialog sends `stackId` and `areaId` as shown; **Not sure** sends none.
- After a new bug, **Record a verdict on <KEY>** opens the existing verdict drawer.
- Design the component tests branch by branch against the floor G1 measures; measure nothing.
- **Not in FE2:** server code; the journey tests (Q4 wrote them).
- **As built (2026-12-23):** S4–S6 work. **Verify and log** is `features/releases/VerifyFindingDialog.tsx:42`
  (with `VerifyNewBug.tsx`, `useNewBug.ts`, `VerifyIssuePicker.tsx`, `VerifySimilar.tsx`), opened from
  `FindingPage.tsx:253`; after a new bug it hands over to the release's `VerdictDrawer`. Hooks
  `useSimilarToFinding` and `useLogFinding` (`api/queries/findings.ts:58`, `:76`). **Write finding**
  `RunResults.tsx:114` and the run's findings `RunPage.tsx:144`; the close dialog's count
  `ReleaseStepDialog.tsx:363`; the issue page's `tracker/FoundByTesting.tsx`, the findings and the verdict's link
  in `TestingSection.tsx`, and D17's files handed to `CommentFeed`. D14: step 9 is gone from
  `settings/defaultTestProcedure.ts`. D26. Test ids: the spec's, plus
  `VerifyFinding.{Dialog,TitleInput,PrioritySelect,AreaSelect,IssueRadio,IssueSearchInput,MissingList,NoLonger,
  Replaces,CancelButton,DoneButton,IssueLink}`, `ReleaseStep.FindingsLink`,
  `IssueDetail.VerdictFindingLink`. **Q4's "J1 …", "J2 …", "J4 step 1 …" and "AC17 …" passed on their first
  run, with no wiring repair** (all 6 of the file pass). Gate: `npm run build` and `npm run lint` clean;
  `VerifyFindingDialog` and `defaultTestProcedure` 25 of 25; `FindingJourneys.test.tsx` 6 of 6. TP-084 is in
  `releases/RunFindings.test.tsx` and `tracker/IssueFindingsBlocks.test.tsx`, which the gate line does not name:
  16 of 16. The existing tests of the other files touched (run page, close dialog, issue page, comments,
  finding page) were not run: G1's full run is their first. Built and unverified: nothing was run against a
  server or a browser.

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 046 start` and the fold of `Tcms.Acceptance.046Q1`, `…Q2`
and `…Q3` into `backend/tests/Tcms.IntegrationTests/Acceptance/Findings/`, locally these are green: the .NET
solution's build with warnings as errors and every test project (the folded acceptance tests included), the
frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack.
Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line
by line. `Status:` records what is built but unverified: J1–J4 proven only by fetch-double RTL tests, never
driven against the server, and each telemetry signal (the spans `tracker.release.finding.create` and
`tracker.release.finding.log`, their log lines, the counter `tcms.tracker.releases.findings`) that no test
asserts.
**Depends on:** B4, T1, FE2.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k; plan §2, §4, D3–D5, D10 9k; TD1's
Definition of Done 3k. The fold 10k. Gate output and the fix loop 34k; fixes ~28k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/046/base PLAN_HEAD=refs/plan-queue/046/head
# after `scripts/plan-integrate.sh 046 start`: fold every Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Findings && for n in 1 2 3; do
  for f in $(find tests/Tcms.Acceptance.046Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Findings/; done
  git rm -rf -q tests/Tcms.Acceptance.046Q$n && rm -rf tests/Tcms.Acceptance.046Q$n; done)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel046)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`; hold the floor to this plan's
files (§3), since the diff also lists files that plans merged since then changed. The fix loop: reproduce each
failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close.
A failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried
until green. In a Q test (folded or not) you repair wiring only, named in `As built`; a test you believe
wrong stays red as a dated `D<n>` with both readings, and the user resolves it.

- **Not in G1:** feature work, product documentation (DOC1), a real assistant, any hand check: nothing here
  starts the app, a browser or a stack.
- **First (D8):** `scripts/plan-integrate.sh 046 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/046/base` against `refs/plan-queue/046/head`. **Then the fold:** each Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/Findings/` with no assertion changes (a helper-name clash is a rename, never a merge of two bodies), the `QSuiteSetup` shims and the three projects are deleted, and `grep -rn "Acceptance.046Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 046 done`, also before stopping BLOCKED.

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

Run them in the table's order, one session each; every block is complete on its own, and every gate runs
locally. None of them starts the app, a browser or a stack, and none calls a model vendor: what no test
proves is written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~140k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~130k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~95k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~120k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2 | ~140k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2 | ~125k |
| B3 | `be` | `be-dotnet` | Q2, B2 | Q3 | ~150k |
| Q3 | `qa` | `qa-api-dotnet` | TD1, B1 | B3 | ~90k |
| B4 | `be` | `be-dotnet` | Q3, B3 | Q4, Q5, T1, FE1, FE2 | ~130k |
| Q4 | `fe` | `fe-react` | TD1, C1 | B4, Q5 | ~95k |
| Q5 | `ts` | `tooling-engineer` | TD1, C1 | B4, Q4 | ~80k |
| T1 | `ts` | `tooling-engineer` | Q5, C1 | B4, FE1, FE2 | ~125k |
| FE1 | `fe` | `fe-react` | Q4, C1 | B4, T1 | ~140k |
| FE2 | `fe` | `fe-react` | Q4, FE1 | B4, T1 | ~135k |
| G1 | `be` | `be-dotnet` | B4, T1, FE2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D9); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts and Q2 is written beside it; when Q2 and B2 have landed, B3
starts and Q3 is written beside it; when Q3 and B3 have landed, B4 starts, and Q4 (the web journeys) and Q5
(the package tests) are written beside it, side by side. T1 starts once Q5 has landed, FE1 once Q4 has
landed, and both bind to the contract, not to B3 or B4 (D12), so they run beside B4; FE2 follows FE1, and T1
runs beside FE1 and FE2. Q4 never runs beside FE1 or FE2, Q5 never beside T1, and no two `fe` tasks or two
`ts` tasks run together (D11). G1 waits for B4, T1 and FE2, then DOC1.

TD1, TD2, C1, B1, Q1, B2, Q2, Q3, Q5, Q4, T1, FE1 and FE2 have landed (2026-12-23); the other four prompts are live.

---


### B3 — verify and log, similar, close and reopen (be-dotnet, be)

````
Depends on: Q2, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/046-findings.md: verifying, which is logging.

Deliverable: `listSimilarToFinding`, `logFinding`, `closeFinding` and `reopenFinding` work; a logged issue
serves the finding's files; `FindingRules` passes every row of §2's tables in unit tests, and
`BugReportTextTests.cs` and `SimilarReaderTests.cs` cover their branches. Q2's 24 acceptance tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, D5, D10, task B3, and B2's "As built".
3. docs/specs/2026-12-20-findings-design.md `## Architecture` from "Verifying is logging" to "What a
   finding's files are".
4. backend/tests/Tcms.Acceptance.046Q2/ (the tests you turn green; read-only).
5. backend/src/Tcms.Tracker/Issues/IssueWriteService.cs and the create path, Comments/CommentService.cs,
   Releases/TestVerdictService.cs, Attachments/IssueFiles.cs, IssueAttachmentService.cs.
6. The plan: "Close-out — every task".

Build: `BugReportText.cs` (pure), `FindingLogService.cs`, `SimilarReader.cs`.

Traps:
- One transaction per log, holding the finding's row: the issue, comment or verdict services must join it,
  not commit their own (D5).
- Do not add finding files to `IssueFiles.RowsOf`: deleting the issue deletes what it returns.
- Reduce title words to letters and digits before building the text query.
- A value a person chose (area) is confirmed, not suggested.
- `Issue.attachments` also lists the files of findings logged to the issue (null `commentId`, the issue's
  path as `url`), still not through `RowsOf` (D17).
- `FindingLog.checked` is generated as `FindingLogChecked`, not `CheckedSurface`: map it for the verdict.
- A finding that cannot be reopened is `422 finding-not-open`.
- Q2's tests key a closure's `400` on `note` or `duplicateOfId`, want `account` and `decid` in
  `finding-incomplete`'s `detail`, and expect the cited result's file above the finding's own, later upload in
  the bug's Evidence (oldest upload first, `created_at` then `id`; the harness clock stands still).
- A reopen clears `close_reason`, `closed_by`, `closed_at` and `duplicate_of_id`, or `outcome`, `issue_id`,
  `verified_by` and `verified_at`: `V42`'s CHECKs refuse an open finding that keeps one.
- The bug's type is the project's `issue_type.is_defect`; `release_check.finding_id` is mapped, and
  `ReleaseCheck`'s behaviour does not set it yet.
- What B2 left you: `FindingRules.OpenRefusal(status, rowVersion, read)` (state, then version) and `Missing(finding,
  hasFile)`; `hasFile` is `FindingFiles.OfAsync([finding])[finding.Id].Any()` (own and the cited result's).
  `FindingReader.ReadAsync(finding)` builds the view. `FindingAnswer` and `FindingEndpoints.Answer` take your cases and
  routes. `FindingService.OnReleaseAsync`, its gate, is private: share it rather than write a second one.
  `ProblemResults` already has `FindingChanged`, `FindingNotOpen`, `FindingLogged`, `NotARunResult`, `PersonRequired`.
- A comment inside your transaction goes through `CommentService.StageAsync`; `WriteAsync` opens its own.
- Lock the finding's row first, the release after it, as the file removal does.
- `ReleaseFinding.Behaviour.cs` has no log, close or reopen yet, and `Changed(now)` raises `RowVersion`.
- `TrackerTelemetry.FindingsAre(event)` takes no `as` tag yet; the `…finding.log` span is yours.
- An integration or acceptance run needs `Storage__MinFreePercent=1` while this disk is nearly full.
- Design the unit tables branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q3's project may be mid-edit beside you: build only Tcms.slnx and run only your own Q project.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"
  dotnet test tests/Tcms.Acceptance.046Q2
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(findings): verify and log, similar, close and reopen (046 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — what every read shows, and the prompt that records (be-dotnet, be)

````
Depends on: Q3, B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/046-findings.md: findings on the other reads and in the prompt.

Deliverable: `getReleaseContents` carries `openFindingCount` and each issue's findings; `getRunbookRun`
carries its findings; issue detail carries `findings`, `loggedFrom` and verdicts' finding; agent context
carries the finding of a failed verdict; `removeRunFile` refuses a file a logged finding cites;
`getPackPrompt` and `DefaultTestProcedure.md` say what the spec's "The prompt" says. Q3's 9 acceptance tests
pass, and `PackPromptFindingsTests.cs` covers the report part's branches.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, D10, task B4, and B2 and B3's "As built".
3. docs/specs/2026-12-20-findings-design.md: "The prompt", `## API surface` "Changed".
4. backend/tests/Tcms.Acceptance.046Q3/ (the tests you turn green; read-only).
5. Releases/ReleaseContentsReader.cs, Runs/RunReader.cs, Runs/RunService.cs, Packs/PackPromptBuilder.cs,
   Issues/IssueViews.cs, Agent/AgentContextService.cs.
6. The plan: "Close-out — every task".

Traps:
- One query for a release's findings, never one per row; a task's finding shows under its story.
- `FindingReader.SummaryOf` and the batch read behind it (`ContextAsync`) are private: add your list reads there, so
  `missing`, the area and the files are computed once.
- B1 serves the new members empty or null in `IssueViews`, `ReleaseCheckViews`, `ReleaseContentsReader`
  (`openFindingCount: 0` too) and `RunReader`: fill them there.
- The agent context's finding is `TestVerdict.finding`, set on `failedVerdict` only and null everywhere
  else (D16); `findingId` and `findingNumber` are on every verdict a finding recorded.
- The finding instructions go in the fixed Report text, so a stack's own procedure keeps them.
- A plan 045 prompt test that this change contradicts is another plan's: you do not run it. G1 finds it, and
  it stays red as a dated `D<n>` (the spec's "The prompt" decides).
- Design the unit tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Another task may be running in frontend/ or packages/: touch only backend/.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Findings"
  dotnet test tests/Tcms.Acceptance.046Q3
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(findings): findings on every read and in the prompt (046 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B4, T1, FE2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/046-findings.md: the plan's one run of the whole set; fix what it
finds. No feature work.

Deliverable: after `scripts/plan-integrate.sh 046 start` and the fold of Tcms.Acceptance.046Q1, …Q2 and …Q3
into backend/tests/Tcms.IntegrationTests/Acceptance/Findings/, locally these are green: the .NET build with
warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint,
smoke suite and full Vitest run, and the packages build, lint, tests and release pack. Branch coverage ≥ 80%
over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. Status records
what is built but unverified: J1–J4 proven only by fetch-double RTL tests, never driven against the server,
and each telemetry signal (the spans tracker.release.finding.create and tracker.release.finding.log, their
log lines, the counter tcms.tracker.releases.findings) that no test asserts.

First (D8): `scripts/plan-integrate.sh 046 start`. It records this plan's own diff as refs/plan-queue/046/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 046 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/046/base against refs/plan-queue/046/head, never against HEAD: after the merge HEAD holds other plans' files.
Then the fold, before any test runs: each Q project's tests and helpers move to
backend/tests/Tcms.IntegrationTests/Acceptance/Findings/ — a move, no assertion changes — and the QSuiteSetup
shims and the three projects are deleted. A helper-name clash is a rename, never a merge of two bodies.
`grep -rn "Acceptance.046Q" backend` finds nothing afterwards.
Last, after your commit: `scripts/plan-integrate.sh 046 done`.

Read, in this order:
1. CLAUDE.md, "Commands".
2. docs/specs/parallel-work-rules.md: "Plans in parallel", "Tests one task ahead of the code".
3. The plan: §2, §3, §4, D3–D5, D10, task G1 (its gate commands), every "As built".
4. TD1's Definition of Done in docs/test-plans/046-findings.md.
5. The plan: "Close-out — every task".

Traps:
- The frontend gate is `npm run build`, never `tsc --noEmit`; lint is 0 warnings.
- A render that trips an error boundary fails a Vitest test unless it says why; never build a QueryClient.
- The packages build order is client → cli → mcp (`npm run build`).
- BASE's diff also lists later plans' files: hold the floor to this plan's (§3).
- Red before this plan's C1: `RunbookJourneys.test.tsx` "J2 TP-002 AC6 …" has no double for
  `/issues/{key}/refinement` (plan 045's journey, plan 048's read). Check `master` after the merge.
- Never run the whole set to check one fix.
- In a Q test you repair wiring only, named in As built; a test you believe wrong stays red as a dated
  D<n> with both readings.
- A plan 045 prompt test that B4's change contradicts is found here: it stays red as a dated D<n>.
- `packages/cli` and `packages/mcp` `guideCopies.test.ts` are red since T1 (D20):
  `frontend/src/features/help/sections.tsx` needs `release findings`, `release finding`, `release
  finding-save`, `release finding-note`, `tcms_read_findings`, `tcms_write_finding` and `61 tools` (it says
  59 twice). Add them.
- Check nothing by hand: no app, browser or stack is started; what no test proves goes in Status as built
  but unverified.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
run the commands in task G1's block, then the coverage figures it names. Fix what you find by the fix
loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the
whole set once to close; a failure that moves between runs is fixed in the code, never retried until
green. A failure may belong to any earlier task.

Known red on 2026-12-23 in the full Vitest run, from before FE1 (its As built), to be settled here:
RunbookJourneys "J2 TP-002 AC6" (`unmocked read: /issues/DPT-5/refinement`) and ModulesJourneys "AC7 TP-007"
(the palette's search row contains "Timesheet").

Commit: `chore: findings, gated whole (046 G1)`.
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
