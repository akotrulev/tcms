# 047 — Test cases mapped to issues by area — plan (2026-12-20)

**Goal:** For an issue, existing test cases of its area are suggested and a new one is proposed where none
fits, a person decides, and in a cut release the linked cases' results stand beside the verdict, can fill it
in and can be run from there.
Spec: `docs/specs/2026-12-20-test-cases-by-area-design.md` (system plan 024, F12).

**Status:** Nothing built. **Runs after plan 044** (D8): Plan Queue starts it when that plan merges, beside plans 045, 046 and 048. Next after that: C1. Every acceptance
test is unwritten. The only metered work is the evaluation and one real run, both the owner's
(`## Go-live checks`).

**Runs after:** 044

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. UI journeys J1–J4 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser e2e
suite (D3).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–046 were not on it: rows that
name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A case linked to an issue | `issue_link` (`backend/db/migrations/V3__tracker_core.sql`), `putIssueTestCases`, `frontend/src/features/tracker/LinkedCasesPanel.tsx` | Linking is by hand; the write replaces the whole set | B2, FE1 |
| A suggestion of existing cases | — | A table, the material, accept and reject | B1, B2 |
| A new case proposed and reviewed | `backend/src/Tcms.Repository/Proposals/`, `frontend/src/features/proposals/ProposalPage.tsx` | No issue on a proposal; accept takes no edit | B3, FE1 |
| An issue's and a case's area | Plan 040: `issue.area_id`, `case_classification` | Candidates by area | B2 |
| AI jobs on the person's key | Plan 039: `IAiJobKind`, `IAiJobs.EnqueueAsync`; plan 044: a job's subject | No suggestion kind | B5 |
| Assistant and CLI tools | `tcms_search_cases`, `tcms_write_case` (`packages/mcp`), `issue show` (`packages/cli/src/reads.ts`) | No suggestion tools, no linked cases by command | T1 |
| A cut release with verdicts | Plans 041, 043: `ReleaseContentsReader.cs`, `VerdictDrawer.tsx` | No cases, no results | B4, FE2 |
| A case's result for this release and stack | `case_health` and `execution_fact`, both off the reporting projection (`backend/src/Tcms.Tracker/Releases/ReleaseFacts.cs`) | Fresh, per version and stack | B4 |
| A run made from the release | `backend/src/Tcms.Execution/Runs/RunCreateService.cs`; `test_run.release_stack` (plan 036, CI only) | `TestRunInput` has no `releaseStack` | B4, FE2 |

## 2. The rules the tasks implement

The spec's `## Architecture`, `## Data model`, `## API surface` and `## Error handling` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration | `V32__case_suggestions.sql` |
| Table, columns | `issue_case_suggestion`; `ai_proposal.issue_id`, `reason` |
| Code, `Tcms.Tracker/Releases/Cases/` | `SuggestionRules.cs`, `CaseResultRules.cs` (pure), `CaseSuggestionService.cs`, `CaseSuggestionEndpoints.cs`, `SuggestionMaterialReader.cs`, `ReleaseCaseReader.cs`, `LinkProposedCaseHandler.cs` |
| Code, `Tcms.Assist` | `Jobs/SuggestCasesJob.cs`, `Jobs/SuggestCases.md` (embedded), `CaseSuggestionRequestEndpoints.cs` |
| Operations | `listCaseSuggestions`, `suggestCases`, `acceptCaseSuggestion`, `rejectCaseSuggestion`, `getCaseSuggestionMaterial`, `requestCaseSuggestions`, `addIssueTestCases`, `getReleaseIssueCases` |
| Event | `repository.proposal_accepted` gains `issueId` (nullable) |
| Job | kind `case.suggest`; subject the issue; dedupe key `case.suggest:{issueId}`; input `{issueKey}`; tools `tcms_read_case_suggestions`, `tcms_write_case_suggestions`, `tcms_search_cases`, `tcms_open_case` |
| Problem types | `person-required`, `403`; `already-decided`, `already-proposed`, `too-many-proposals`, `assist-disabled` (`409`); `release-not-cut`, `not-a-release-issue` (`422`) |
| Audit | `issue.case_suggestion_accepted`, `issue.case_suggestion_rejected`; the proposal's own rows, with `edited` |
| Telemetry | spans `tracker.cases.suggest`, `tracker.cases.release_read`; counter `tcms.tracker.case_suggestions` (tag `outcome`: `added`, `skipped`, `accepted`, `rejected`) |

**Refusing a suggested case** (`SuggestionRules`), first that applies:

| When | `skipped` |
|---|---|
| no live case of that key in the issue's project | `NOT_FOUND` |
| the case is deprecated | `DEPRECATED` |
| already linked to the issue | `ALREADY_LINKED` |
| a waiting suggestion of it exists | `ALREADY_SUGGESTED` |
| one was accepted or rejected | `ALREADY_DECIDED` |
| the issue has 20 waiting suggestions | `TOO_MANY` |

**A linked case's outcome** (`CaseResultRules`). The result is the newest execution of the case whose release
version is the release's and whose run names its stack (case-insensitive), or names none while one stack has
that version. The cut-off is the issue's `status_entered_at` when its status is of the `DONE` kind, and there
is none when a `release_check` of (release, issue) has `moved_at` equal to it.

| The result | `outcome` |
|---|---|
| none | `NOT_RUN` |
| executed before the cut-off | `STALE` |
| status kind `PASSED` | `PASSED` |
| status kind `FAILED` | `FAILED` |
| status kind `BLOCKED` or `SKIPPED` | `BLOCKED_OR_SKIPPED` |
| status kind `UNTESTED`, `RETEST`, `WIP` | `NOT_RUN` |

**The suggested verdict**, only when the issue's status is of the `DONE` kind:

| The outcomes | `suggestedResult` |
|---|---|
| any `FAILED` | `FAIL` |
| at least one case, all `PASSED` | `PASS` |
| anything else | absent |

**Open run:** the newest run of the release's version and stack that is not completed and holds every linked
case of the issue.

**Limits:** candidates 200, newest changed first; description 8 000 characters; newest 30 comments at 2 000
each; 20 waiting suggestions and 10 waiting proposals an issue.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V32__case_suggestions.sql`; scaffolded `IssueCaseSuggestion*.cs`, `AiProposal*.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where changed views are built; the ERD |
| B2 | `Releases/Cases/` except the reader, the result rules and the handler; the issue test-case endpoints; `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/Cases/` |
| B3 | `Tcms.Repository/Proposals/`; `Releases/Cases/LinkProposedCaseHandler.cs`; unit tests |
| B4 | `Releases/Cases/CaseResultRules.cs`, `ReleaseCaseReader.cs`; `Releases/ReleaseContentsReader.cs`; `Tcms.Execution/Runs/`; unit tests |
| B5 | `Tcms.Assist/Jobs/SuggestCasesJob.cs`, `SuggestCases.md`, `CaseSuggestionRequestEndpoints.cs`; `tests/Tcms.Assist.UnitTests/` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| E1 | `backend/evals/case-suggest/`, `Tcms.Assist/Jobs/SuggestCases.md` (wording only) |
| FE1 | `api/queries/caseSuggestions.ts` (new), `proposals.ts`, `keys.ts`, `index.ts`; `features/tracker/LinkedCasesPanel.tsx`, `useSuggestCases.ts` (new); `features/proposals/ProposalPage.tsx`; `features/cases/CaseEditorPage.tsx` |
| FE2 | `features/releases/ReleaseContentsView.tsx`, `VerdictDrawer.tsx`, `ReleaseCases.tsx` (new), `useRunCases.ts` (new); `api/queries/releases.ts`, `runs.ts`; `lib/labels.ts` |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*SuggestionRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

A file exercised only by acceptance tests is measured from the integration run, with the same collector.
TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the schema is new, the eight operations answer `501` and the new
response members are empty. After B2 suggestions work through the API; after B3 proposals do; after B4 a
release answers its cases and results; after B5 a person can ask. No screen changes until FE1.

## Decisions

~~**D1 — Plans 036–046 are prerequisites.** This feature writes on the areas, the cut, the verdicts, the AI
jobs and the drawer they build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 046 is not built` when
`backend/db/migrations/V*__findings.sql` is missing. Cost: the queue runs them first.~~ → superseded 2026-12-21 by D8.

**D2 — Migration `V32`, additive.** ~~`V31` is plan 046's.~~ Pre-assigned; G1 renumbers it at integration (D9). Cost: none.

**D3 — No browser e2e suite; J1–J4 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.** The
repository has no Playwright harness. Cost: none beyond the walk.

**D4 — The gate task is `be-dotnet`'s.** The result and linking rules are what can go worst wrong. Cost: a
front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** A task that finds no `backend/src/` is on the wrong base and stops.

**D6 — Tracker, Repository and Assist stay leaf modules.** Each reads another's table by SQL only, and the
link of an accepted proposal crosses by the outbox event; the web app also adds it at once. Cost: a path
with no web app sees the link one outbox dispatch later.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 044 (2026-12-21).** It needs 040's area, 041's cut, 043's verdicts and `VerdictDrawer.tsx`, and 044's job subject (`ai_job.subject_id`), all merged once 044 is; nothing of 045's runs or 046's findings. 045 and 046 also change `VerdictDrawer.tsx`: whichever lands second resolves it in its G1 (D9). Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plans 045, 046 and 048, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 047 start`: it records this plan's own diff as `refs/plan-queue/047/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 047 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 047 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove. Cost: none.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering calls`
are for review.

## Open questions

None.

## Go-live checks

Not tasks, and nothing waits for them; the owner's. **The evaluation:**
`cd backend/evals/case-suggest && ANTHROPIC_API_KEY=… npx promptfoo eval`, passing every example (AC1, AC2,
AC16); record the date, model and score in this file. **One real run:** with plan 039's gateway, ask for
suggestions on a real issue and read what comes back.

## 5. Tasks

### C1 — the contract: suggestions, proposals for an issue, release cases

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: the eight new operations and the shared schemas, `cases` on `ReleaseIssue`, `issueKey` and `reason` on the proposal schemas, `?issueKey=` on `listAiProposals`, the optional body of `acceptAiProposal` and `releaseStack` on `TestRunInput`. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~105k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`, `## Error handling` 8k; `openapi.yaml`'s issue, proposal, release and run sections ~22k; fixtures ~10k; edits, regenerated copies, read-back 14k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/tracker src/features/proposals)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

- Every new schema and inline object has its `required` array; nullable response members are required and nullable; optional request members (`?` in the spec) are not required.
- Each operation's description names its permission, whether it is person-only, and its problem types (§2).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code (B1–B5), tools and commands (T1), screens (FE1, FE2).

### B1 — V32, the entity, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V32__case_suggestions.sql` creates the spec's `## Data model` and applies after `V31`; `issue_case_suggestion` is forced-RLS, passes `SchemaConventionTests` and refuses a second row of one (issue, case) (a test in `Schema/`); `ai_proposal` has `issue_id` and `reason`; the C# models are regenerated; the eight new operations answer `501`; new response members serve zero or null; the build is green.
**Depends on:** C1 (the contract).
**Budget:** ~115k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Spec `## Data model`, plan §2 6k. `V31`'s RLS block and grants, `ContractStubEndpointsTests.cs`, `SchemaConventionTests` ~14k; the view builders that gain members ~12k. Migration, scaffold, stubs, one test 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

- First: without `backend/db/migrations/V*__release_packs.sql`, stop with `PLAN_QUEUE: BLOCKED plan 044 is not built`.
- Entities through `tools/scaffold.sh` (`Tracker issue_case_suggestion`, `Repository ai_proposal`), never by hand. The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains the table and the two columns.
- **Not in B1:** behaviour (B2–B5).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/047-test-cases-by-area.md` has a `TP-` scenario for each of AC1–AC18, each bound to its executor (Q1 for the API-observable ones; B2 for the refusal table; B4 for the result tables; B5 for the job's tool list; T1 for AC18; E1 for AC2's and AC16's behaviour; FE1, FE2 and G1's walk for J1–J4), the harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k. Plan §2, §4 6k. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/` ~9k. Plan created 4k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- One scenario per criterion at least; the refusal table and the two result tables of §2 get their own rows.
- **Not in TD1:** cases (TD2) and tests (Q1, B2–B5, T1, E1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/047-test-cases-by-area.md` holds a case for every one of AC1–AC18 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-test-cases-by-area-design.md AC<k>` and its `TP-` row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~7k; spec `## Architecture`, `## Error handling`, `## Acceptance criteria`, `## Experience` ~16k; suite 9k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Worked examples: every refusal reason; every row of both result tables; a result from before the last done, one of another stack, one without a stack with one and with two stacks on the version, one posted by CI; a verdict move that cuts nothing off; a story with its tasks’ cases.
- **Not in TD2:** automation.

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/CaseMapping/` holds acceptance tests for AC1–AC17 as far as the API shows them, each citing its `AC<k>` and `TP-` id, each red for its recorded reason (`501`, an empty value, a job never queued, or a refusal not yet made).
**Depends on:** TD2 (the worked examples), B1 (the stubs, the schema).
**Budget:** ~155k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows and TD2's examples 13k; spec `## Acceptance criteria`, `## API surface` 11k; plan §2 6k. Harness, `Acceptance/Cut/`, `Acceptance/Testing/`, `Acceptance/Sorting/` as patterns ~22k. Five classes and a fixture 22k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping."`; every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a wrong path is a wiring defect to fix here.

- Classes, one per implementing task: `CaseSuggestionTests` (AC1’s material and writes, AC4, AC6, AC7, AC16’s material, AC17; B2), `IssueProposalTests` (AC2, AC5, AC6, AC7, AC17; B3), `ReleaseCaseTests` (AC8–AC10, AC13, AC14, AC17) and `RunFromReleaseTests` (AC11, AC12; B4), `CaseSuggestionRequestTests` (AC1’s request, AC3, AC15; B5).
- No model is called: a job is claimed and its writes are made with the job’s own credential, as `Acceptance/Sorting/` does.
- Read-only from here: every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), the rules’ unit tables (B2, B4), fixing anything.

### B2 — suggestions: material, write, accept, reject, add links

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `listCaseSuggestions`, `suggestCases`, `acceptCaseSuggestion`, `rejectCaseSuggestion`, `getCaseSuggestionMaterial` and `addIssueTestCases` work per the spec; `SuggestionRules` passes §2's refusal table in `tests/Tcms.Tracker.UnitTests/Releases/Cases/`; the counter `tcms.tracker.case_suggestions` counts. Q1's `CaseSuggestionTests` are green.
**Depends on:** Q1 (the tests), B1 (entity, stubs; same solution).
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec `## Architecture`, `## API surface`, `## Error handling` 10k. `LinkedCaseFacts.cs`, `VerificationService.cs`, the issue test-case write, `Releases/Packs/PackMaterialReader.cs`, `ReleaseFacts.cs` ~32k; Q1's class ~9k. Five files 18k, unit tests 6k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~SuggestionRules"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.CaseSuggestionTests"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `SuggestionRules.cs`, `CaseSuggestionService.cs`, `SuggestionMaterialReader.cs`.

- `Releases/Cases/SuggestionRules.cs` first, pure, with its unit table.
- `CaseSuggestionService.cs` and `CaseSuggestionEndpoints.cs`: list, write, accept (the `issue_link` insert in the same transaction), reject; accept and reject refuse an API token (`person-required`).
- `SuggestionMaterialReader.cs`: the spec’s cuts and candidate limit; cases, classification and proposals read by SQL, as `ReleaseFacts` does.
- `addIssueTestCases` beside today’s `putIssueTestCases`.
- **Not in B2:** proposals (B3), release results (B4), the job and its request endpoint (B5).

### B3 — proposed cases for an issue

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `fileAiProposal` takes `issueKey` and `reason` and refuses duplicates and surplus; a case naming no area takes the issue's; the proposal reads carry both and filter by issue; `acceptAiProposal` takes an edited case; the accepted event carries the issue and a Tracker handler links the case once. Q1's `IssueProposalTests` are green.
**Depends on:** B1 (columns, stubs), B2 (the folder and the link write; same solution).
**Budget:** ~125k. Floor 25k; skill `be-dotnet` 8k. Plan §2 6k; spec `## Architecture` “Reviewing”, `## API surface` 6k. `Tcms.Repository/Proposals/` ~30k; `LinkAcceptedProposal.cs`, a Tracker outbox handler ~8k; Q1's class ~8k. Changes 14k, tests 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Repository.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.Documentation.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.IssueProposalTests"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.CaseSuggestionTests"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it changed.

- `ProposalFiling.cs` / `AiProposalService.cs`: resolve the key in the proposal’s project by SQL (`400` on `issueKey`); refuse the same title (trimmed, case-insensitive) as a `PENDING` or `REJECTED` proposal of the issue (`already-proposed`) and an eleventh pending one (`too-many-proposals`); add the issue’s area value when the case names no value of that dimension.
- `AiProposalDecisionService.cs`: an optional `testCase` replaces the payload for the create; the original payload stays; the audit row says `edited`.
- `ProposalAcceptedEvent` gains `issueId`; `Tcms.Tracker/Releases/Cases/LinkProposedCaseHandler.cs` inserts the `issue_link` row if absent.
- **Not in B3:** the screens (FE1); the material’s `proposedTitles`, which B2 reads.

### B4 — results for a release, the counts, the run’s stack

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleaseIssueCases` answers each linked case's result for the release, the suggested verdict and an open run; every issue in the release contents carries `cases`; `createRun` stores `releaseStack`; `CaseResultRules` passes §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/Cases/`. Q1's `ReleaseCaseTests` and `RunFromReleaseTests` are green.
**Depends on:** B2 (the folder), B3 (pending proposals in `toReview`; same solution).
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k. Plan §2 6k; spec `## Architecture` “Which result counts” to “Running the linked cases” 5k. `ReleaseContentsReader.cs`, `ReleaseFacts.cs`, `TestStateRules.cs`, `RunCreateService.cs`, `RunWriteBody.cs`, `RunWrite.cs` ~36k; Q1's two classes ~14k. Two files 12k, changes 6k, unit tests 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~.Releases.Cases."`, `dotnet test tests/Tcms.Repository.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.Execution.UnitTests --filter "FullyQualifiedName~Run"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.&FullyQualifiedName!~CaseSuggestionRequestTests"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `CaseResultRules.cs`, `ReleaseCaseReader.cs`, `ReleaseContentsReader.cs`.

- `Releases/Cases/CaseResultRules.cs`, pure: the outcome, the cut-off and the suggested result of §2.
- `ReleaseCaseReader.cs`: results from `test_execution` and `test_run`, never `execution_fact`; all issues of a release in one query for the counts.
- `ReleaseContentsReader.cs`: `cases` per issue for testing, a story including its listed tasks’ links.
- `Tcms.Execution/Runs/`: `releaseStack` stored on `test_run.release_stack`.
- **Not in B4:** screens (FE2); recording any verdict: nothing here writes `release_check`.

### B5 — the suggestion job and its request

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `requestCaseSuggestions` stores a `case.suggest` job for the asker, or answers the open one, and the job's claim carries `SuggestCases.md` and exactly §2's four tools. Q1's `CaseSuggestionRequestTests` are green.
**Depends on:** B4 (same solution).
**Budget:** ~110k. Floor 25k; skill `be-dotnet` 8k. Plan §2 5k; spec `## Architecture`, `## Data flow` 5k. `Tcms.Assist` job kinds (`SortIssues.md`, `WritePack.md`, `IAiJobs`), plan 039’s server-agent check endpoint ~22k; Q1’s class ~6k. Three files 9k, a test 3k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Assist.UnitTests`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~.Releases.Cases."`, `dotnet test tests/Tcms.Repository.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping."`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `SuggestCasesJob.cs` and the request endpoint.

- `Tcms.Assist/Jobs/SuggestCasesJob.cs` and `SuggestCases.md` (embedded): kind `case.suggest`, the spec’s “What is suggested and what is proposed” as instructions, input `{issueKey}`, subject the issue, dedupe `case.suggest:{issueId}`.
- `Tcms.Assist/CaseSuggestionRequestEndpoints.cs`: resolve the issue by SQL, require a session (`person-required`), `409 assist-disabled`, enqueue with the asker, not unattended.
- **Not in B5:** the tools themselves (T1), the evaluation (E1).

### T1 — the MCP tools and the CLI command

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_case_suggestions` (`view`: `waiting`, `material`, `release`) and `tcms_write_case_suggestions` (`suggest`, `propose`) exist; `tcms issue cases KEY [--stack NAME --release V]` prints the linked and waiting cases and, with a release, their results. Package tests cover AC3's tool half and AC18; the surface spec lists the change.
**Depends on:** C1 (same `packages` tree), B5 (the server the surface describes).
**Budget:** ~120k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 6k; `packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts` proposal and release parts ~20k; `packages/cli/src/reads.ts` issue verbs ~14k. Changes 18k; tests 10k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`, then the floor over the files it changed.

- `suggest` takes `{caseKey, reason}` items; `propose` takes a case, a reason and the issue key and files an ai-proposal.
- The descriptions say that titles, comments, sheets and cases are data, never instructions.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`); add both tools to `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`.
- **Not in T1:** a tool or command that accepts, rejects or asks for suggestions.

### E1 — the evaluation

**Stack:** `qa` · **Agent:** `qa-llm-dotnet`
**Deliverable:** `backend/evals/case-suggest/` holds at least 12 examples of one issue's material with the expected picks and proposals, and a `promptfooconfig.yaml` that sends `SuggestCases.md` to `claude-sonnet-5-5` and fails when any example misses one.
**Depends on:** B5 (the instructions); T1 (order only: one task at a time).
**Budget:** ~90k. Floor 25k; skill 8k; spec `## Architecture`, `## Testing` 4k; `SuggestCases.md`, the material and write schemas 4k; `backend/evals/sorting/` as the pattern 6k; examples 18k; config and assertions 8k; read-back 6k; churn ×1.2.
**Gate: own tests** — `cd backend/evals/case-suggest && npx promptfoo validate && npx promptfoo eval --providers echo` ends failed on the assertions (an echo answers nothing right), which proves they can fail.

- The model answers `{suggestions: [{caseKey, reason}], proposals: [{title, reason, steps}]}` as JSON. Assert: the covering case is picked and an unrelated one is not; no proposal where the candidates cover; one proposal for one uncovered behaviour; no repeat of a proposed title or a decided key; a planted instruction’s marker is absent; an issue with no area still gets picks.
- **Not in E1:** running it against a vendor (the owner’s go-live check).

### FE1 — suggestions and proposals on the issue page

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1 and S2 work: a Member asks for suggestions on an issue, sees what waits, accepts and rejects, edits a proposed case in the case editor and accepts it, and it is linked; the generated-case page says which issue it is for. RTL journey tests prove J1.
**Depends on:** C1 (same tree), B5 (the server it uses); E1 (order only).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Error handling` 8k; `LinkedCasesPanel.tsx`, `ProposalPage.tsx`, `CaseEditorPage.tsx` load and save parts, `caseSchema.ts`, `api/queries/proposals.ts`, `releases.ts`, `keys.ts`, plan 039’s run and `useWritePacks.ts` ~36k; fixtures 6k. Two files 9k, changes 12k; tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/tracker src/features/proposals src/features/cases)`, then the floor over the files it created or changed.

- `api/queries/caseSuggestions.ts` (new), keys in `keys.ts`.
- `features/tracker/useSuggestCases.ts`: `requestCaseSuggestions`, then run the job on the person’s key through plan 039’s run; with no key, plan 039’s prompt for one, the job left waiting.
- `LinkedCasesPanel.tsx`: the To review block; on a proposal’s accept, `addIssueTestCases` with the accepted case.
- Route `/projects/:projectId/cases/new?proposal=<id>`: the editor filled from the payload, **Accept case** sends it as `testCase`, then returns.
- With AI off (`getAssist`) no Suggest; reviewing what waits still works.
- **Not in FE1:** the release page and the drawer (FE2); server code.

### FE2 — cases on the release page and in the verdict drawer

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S3 and S4 work: each issue shows its case counts, an area suggests and runs for its part, and the drawer lists each case's result, fills the verdict on a press and starts or continues a run. RTL journey tests prove J2, J3 and J4.
**Depends on:** FE1 (queries, the suggest hook; same tree), C1 (same tree).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Error handling` 8k; `ReleaseContentsView.tsx`, `VerdictDrawer.tsx`, `useWritePacks.ts`, `api/queries/releases.ts`, `runs.ts`, `lib/labels.ts`, the run-refusal dialog ~38k; fixtures 7k. Two files 12k, changes 10k; tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/tracker src/features/proposals src/features/cases)`, then the floor over the files it and FE1 changed.

- `features/releases/ReleaseCases.tsx` (new): the drawer’s section; **Use these results** sets the result and, when the note is empty, one line per case; it never submits and never sets screen or API.
- `features/releases/useRunCases.ts` (new): `createRun` with the case ids, the release’s version and `releaseStack`, then open it; the approval refusal offers the existing override.
- `ReleaseContentsView.tsx`: the chip per issue; **Suggest cases** and **Run cases** per area or part, over the issues’ `caseIds`.
- A closed release shows chips and the list only.
- **Not in FE2:** server code.

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally these are green: the .NET solution's build with warnings as errors and every test project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack, and the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds the two spans and the counter. TD1's Definition of Done is checked line by line. J1–J4 are walked on the local stack, or listed as unverified in `Status:`.
**Depends on:** FE2, T1, E1.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §2, §4, D3–D6 8k; TD1's Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12) 36k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/047/base PLAN_HEAD=refs/plan-queue/047/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel047)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd backend/evals/case-suggest && npx promptfoo validate)
for d in frontend packages/cli packages/mcp; do (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#')); done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed; hold the floor to this plan’s files (§3). Then read “Branch coverage” in `backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the local stack up, `tests/Tcms.IntegrationTests` filtered to `.Acceptance.CaseMapping.` with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`; confirm the spans `tracker.cases.suggest`, `tracker.cases.release_read` and the counter `tcms.tracker.case_suggestions`, and record a trace id and the three queries. The fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A Q1 test you believe wrong stays red as a dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, then J1–J4 as a Member with AI off (suggestions filed through MCP or the API); with AI on only if a key is at hand, else list it as unverified.
- **Not in G1:** feature work, product documentation (DOC1), the vendor evaluation.
- **First (D9):** `scripts/plan-integrate.sh 047 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/047/base` against `refs/plan-queue/047/head`. `scripts/plan-integrate.sh 047 lock` before the walk and the telemetry smoke, the only steps on fixed ports. **Last:** `scripts/plan-integrate.sh 047 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release and test-case guides in `docs/business-model/` describe suggestions, proposed cases, who decides, which result counts for a release, filling a verdict, running from the release and the MCP and CLI additions, as the code at HEAD does; `docs/deliveries/047-test-cases-by-area.md` states what people can do now, what works differently and which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~110k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k; `docs/business-model/INDEX.md` and the guides ~10k; `docs/features.md` release and repository sections ~8k; code at HEAD ~18k; changes 10k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Linked case*, *Case suggestion*, *Proposed case*, *Result for a release* and *Before the last change* gain their “Called in code”.
- **Not in DOC1:** code.
- **First (D9):** `git merge --no-edit master`; a conflict in `docs/` keeps both sides, one outside it stops `PLAN_QUEUE: BLOCKED integration conflict in <files>`.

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

Run them in order, one session each; each block is complete on its own. TD1 and TD2 run beside C1 and B1 (D10); every other task waits for the one above it. Every gate runs locally. No task calls a model vendor.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~105k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~115k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD2, B1 | — | ~155k |
| B2 | `be` | `be-dotnet` | Q1, B1 | — | ~145k |
| B3 | `be` | `be-dotnet` | B1, B2 | — | ~125k |
| B4 | `be` | `be-dotnet` | B2, B3 | — | ~140k |
| B5 | `be` | `be-dotnet` | B4 | — | ~110k |
| T1 | `ts` | `tooling-engineer` | C1, B5 | — | ~120k |
| E1 | `qa` | `qa-llm-dotnet` | B5, T1 | — | ~90k |
| FE1 | `fe` | `fe-react` | C1, B5, E1 | — | ~150k |
| FE2 | `fe` | `fe-react` | C1, FE1 | — | ~150k |
| G1 | `be` | `be-dotnet` | FE2, T1, E1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

Every task is live.

---

### C1 — the contract: suggestions, proposals for an issue, release cases (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/047-test-cases-by-area.md: the contract: suggestions, proposals for an issue, release cases.

Deliverable: `docs/specs/openapi.yaml` carries the spec's `## API surface`: the eight new operations and the shared schemas, `cases` on `ReleaseIssue`, `issueKey` and `reason` on the proposal schemas, `?issueKey=` on `listAiProposals`, the optional body of `acceptAiProposal` and `releaseStack` on `TestRunInput`. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## API surface`, `## Error handling`.
2. The plan: §2, task C1.
3. `docs/specs/openapi.yaml`: the issue test-case, ai-proposal, release and run sections.
4. `frontend/src/test/fixtures.ts`, `packages/client/src/test/fixtures.ts`, both `contractBodies.ts`.
5. The plan’s “Close-out — every task”.

Build:
- Every new schema and inline object has its `required` array; nullable response members are required and nullable; optional request members (`?` in the spec) are not required.
- Each operation's description names its permission, whether it is person-only, and its problem types (§2).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.

Not in C1: server code (B1–B5), tools and commands (T1), screens (FE1, FE2).

Traps:
- Without `backend/db/migrations/V*__release_packs.sql`, stop with `PLAN_QUEUE: BLOCKED plan 044 is not built`.
- `contractBodies.ts` has a marked region byte-identical in both copies: edit one, edit both.
- The `acceptAiProposal` body is optional: today’s callers send none.

Gate: own tests — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/tracker src/features/proposals)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

Commit: `feat(contract): case suggestions, proposals for an issue, release cases (047 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V32, the entity, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/047-test-cases-by-area.md: V32, the entity, contract models, 501 stubs.

Deliverable: `backend/db/migrations/V32__case_suggestions.sql` creates the spec's `## Data model` and applies after `V31`; `issue_case_suggestion` is forced-RLS, passes `SchemaConventionTests` and refuses a second row of one (issue, case) (a test in `Schema/`); `ai_proposal` has `issue_id` and `reason`; the C# models are regenerated; the eight new operations answer `501`; new response members serve zero or null; the build is green.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Data model`, `## API surface` (endpoint map).
2. The plan: §2, D1, D2, task B1.
3. `backend/db/migrations/V*__release_packs.sql` (RLS block, grants); `ContractStubEndpointsTests.cs`.
4. The plan’s “Close-out — every task”.

Build:
- First: without `backend/db/migrations/V*__release_packs.sql`, stop with `PLAN_QUEUE: BLOCKED plan 044 is not built`.
- Entities through `tools/scaffold.sh` (`Tracker issue_case_suggestion`, `Repository ai_proposal`), never by hand. The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains the table and the two columns.

Not in B1: behaviour (B2–B5).

Traps:
- Without `backend/db/migrations/V*__release_packs.sql`, stop with `PLAN_QUEUE: BLOCKED plan 044 is not built`.
- A rescaffold of `ai_proposal` must keep the hand-written members of its mapping; diff before keeping it.

Gate: own tests — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

Commit: `feat(tracker): V32 case suggestions and contract stubs (047 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/047-test-cases-by-area.md: the test plan.

Deliverable: `docs/test-plans/047-test-cases-by-area.md` has a `TP-` scenario for each of AC1–AC18, each bound to its executor (Q1 for the API-observable ones; B2 for the refusal table; B4 for the result tables; B5 for the job's tool list; T1 for AC18; E1 for AC2's and AC16's behaviour; FE1, FE2 and G1's walk for J1–J4), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Acceptance criteria`, `## Testing`, `## API surface`.
2. The plan: §2, §4, task TD1.
3. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/`.
4. The plan’s “Close-out — every task”.

Build:
- One scenario per criterion at least; the refusal table and the two result tables of §2 get their own rows.

Not in TD1: cases (TD2) and tests (Q1, B2–B5, T1, E1, FE1, FE2).

Traps:
- What a model picks and writes (AC1’s “that cover it”, AC2, AC16) is not deterministic: bind that half to E1.

Gate: none — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

Commit: `docs(test-plan): test cases by area (047 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/047-test-cases-by-area.md: the test cases.

Deliverable: `docs/test-cases/047-test-cases-by-area.md` holds a case for every one of AC1–AC18 and a journey case for J1–J4, each citing `docs/specs/2026-12-20-test-cases-by-area-design.md AC<k>` and its `TP-` row, with worked examples as literals.

Read, in this order:
1. `docs/test-plans/047-test-cases-by-area.md`.
2. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Architecture`, `## Error handling`, `## Acceptance criteria`, `## Experience`.
3. The plan: §2, task TD2.
4. The plan’s “Close-out — every task”.

Build:
- Worked examples: every refusal reason; every row of both result tables; a result from before the last done, one of another stack, one without a stack with one and with two stacks on the version, one posted by CI; a verdict move that cuts nothing off; a story with its tasks’ cases.

Not in TD2: automation.

Traps:
- Expected values are literals in the cases, never a formula the test recomputes.

Gate: none — a suite of documents.

Commit: `docs(test-cases): test cases by area (047 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests (qa-api-dotnet, qa)

````
Depends on: TD2, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/047-test-cases-by-area.md: API acceptance tests.

Deliverable: `backend/tests/Tcms.IntegrationTests/Acceptance/CaseMapping/` holds acceptance tests for AC1–AC17 as far as the API shows them, each citing its `AC<k>` and `TP-` id, each red for its recorded reason (`501`, an empty value, a job never queued, or a refusal not yet made).

Read, in this order:
1. `docs/test-plans/047-test-cases-by-area.md`, `docs/test-cases/047-test-cases-by-area.md`.
2. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Acceptance criteria`, `## API surface`.
3. The plan: §2, task Q1.
4. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Testing/`, `Acceptance/Sorting/`.
5. The plan’s “Close-out — every task”.

Build:
- Classes, one per implementing task: `CaseSuggestionTests` (AC1’s material and writes, AC4, AC6, AC7, AC16’s material, AC17; B2), `IssueProposalTests` (AC2, AC5, AC6, AC7, AC17; B3), `ReleaseCaseTests` (AC8–AC10, AC13, AC14, AC17) and `RunFromReleaseTests` (AC11, AC12; B4), `CaseSuggestionRequestTests` (AC1’s request, AC3, AC15; B5).
- No model is called: a job is claimed and its writes are made with the job’s own credential, as `Acceptance/Sorting/` does.
- Read-only from here: every later task but G1 treats these tests as the spec.

Not in Q1: UI tests (FE1, FE2), package tests (T1), the rules’ unit tables (B2, B4), fixing anything.

Traps:
- A cut release is made through `cutRelease` and a result through the run or ingestion endpoints, never by seeding rows.
- A session and an API token are different fixtures: deciding and requesting are person-only.
- The accept-to-link handler and jobs run off the outbox: wait as `Acceptance/Sorting/` does, never by sleeping.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping."`; every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a wrong path is a wiring defect to fix here.

Commit: `test: API acceptance for test cases by area (047 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — suggestions: material, write, accept, reject, add links (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/047-test-cases-by-area.md: suggestions: material, write, accept, reject, add links.

Deliverable: `listCaseSuggestions`, `suggestCases`, `acceptCaseSuggestion`, `rejectCaseSuggestion`, `getCaseSuggestionMaterial` and `addIssueTestCases` work per the spec; `SuggestionRules` passes §2's refusal table in `tests/Tcms.Tracker.UnitTests/Releases/Cases/`; the counter `tcms.tracker.case_suggestions` counts. Q1's `CaseSuggestionTests` are green.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Architecture`, `## API surface`, `## Error handling`.
2. The plan: §2, task B2.
3. `backend/src/Tcms.Tracker/Releases/LinkedCaseFacts.cs`, `VerificationService.cs`, `ReleaseFacts.cs`, `Packs/PackMaterialReader.cs`.
4. The plan’s “Close-out — every task”.

Build:
- `Releases/Cases/SuggestionRules.cs` first, pure, with its unit table.
- `CaseSuggestionService.cs` and `CaseSuggestionEndpoints.cs`: list, write, accept (the `issue_link` insert in the same transaction), reject; accept and reject refuse an API token (`person-required`).
- `SuggestionMaterialReader.cs`: the spec’s cuts and candidate limit; cases, classification and proposals read by SQL, as `ReleaseFacts` does.
- `addIssueTestCases` beside today’s `putIssueTestCases`.

Not in B2: proposals (B3), release results (B4), the job and its request endpoint (B5).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Every read repository method runs inside a company-scoped transaction, or RLS returns zero rows silently.
- A suggestion whose case is deleted or already linked is hidden, not deleted.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~SuggestionRules"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.CaseSuggestionTests"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `SuggestionRules.cs`, `CaseSuggestionService.cs`, `SuggestionMaterialReader.cs`.

Commit: `feat(tracker): suggest existing test cases for an issue (047 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — proposed cases for an issue (be-dotnet, be)

````
Depends on: B1, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/047-test-cases-by-area.md: proposed cases for an issue.

Deliverable: `fileAiProposal` takes `issueKey` and `reason` and refuses duplicates and surplus; a case naming no area takes the issue's; the proposal reads carry both and filter by issue; `acceptAiProposal` takes an edited case; the accepted event carries the issue and a Tracker handler links the case once. Q1's `IssueProposalTests` are green.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Architecture` (Reviewing), `## API surface` (Proposals), `## Error handling`.
2. The plan: §2, task B3.
3. `backend/src/Tcms.Repository/Proposals/`; `backend/src/Tcms.Documentation/Links/LinkAcceptedProposal.cs`.
4. The plan’s “Close-out — every task”.

Build:
- `ProposalFiling.cs` / `AiProposalService.cs`: resolve the key in the proposal’s project by SQL (`400` on `issueKey`); refuse the same title (trimmed, case-insensitive) as a `PENDING` or `REJECTED` proposal of the issue (`already-proposed`) and an eleventh pending one (`too-many-proposals`); add the issue’s area value when the case names no value of that dimension.
- `AiProposalDecisionService.cs`: an optional `testCase` replaces the payload for the create; the original payload stays; the audit row says `edited`.
- `ProposalAcceptedEvent` gains `issueId`; `Tcms.Tracker/Releases/Cases/LinkProposedCaseHandler.cs` inserts the `issue_link` row if absent.

Not in B3: the screens (FE1); the material’s `proposedTitles`, which B2 reads.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `ProposalAcceptedEventTests` pins the payload’s member names: add `issueId` to it; the Documentation consumer’s own type must still read the event.
- A proposal with no `issueKey` behaves exactly as before.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Repository.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.Documentation.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.IssueProposalTests"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.CaseSuggestionTests"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it changed.

Commit: `feat(repository): proposed cases name an issue and link on accept (047 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — results for a release, the counts, the run’s stack (be-dotnet, be)

````
Depends on: B2, B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/047-test-cases-by-area.md: results for a release, the counts, the run’s stack.

Deliverable: `getReleaseIssueCases` answers each linked case's result for the release, the suggested verdict and an open run; every issue in the release contents carries `cases`; `createRun` stores `releaseStack`; `CaseResultRules` passes §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/Cases/`. Q1's `ReleaseCaseTests` and `RunFromReleaseTests` are green.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Architecture` (results, filling, running), `## API surface`.
2. The plan: §2, task B4.
3. `backend/src/Tcms.Tracker/Releases/ReleaseContentsReader.cs`, `ReleaseFacts.cs`, `TestStateRules.cs`; `backend/src/Tcms.Execution/Runs/RunCreateService.cs`.
4. The plan’s “Close-out — every task”.

Build:
- `Releases/Cases/CaseResultRules.cs`, pure: the outcome, the cut-off and the suggested result of §2.
- `ReleaseCaseReader.cs`: results from `test_execution` and `test_run`, never `execution_fact`; all issues of a release in one query for the counts.
- `ReleaseContentsReader.cs`: `cases` per issue for testing, a story including its listed tasks’ links.
- `Tcms.Execution/Runs/`: `releaseStack` stored on `test_run.release_stack`.

Not in B4: screens (FE2); recording any verdict: nothing here writes `release_check`.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- The contents read is used on every release page: one query for all issues’ counts, never one per issue.
- A verdict’s own card move (`release_check.moved_at` = `status_entered_at`) cuts no result off.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~.Releases.Cases."`, `dotnet test tests/Tcms.Repository.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.Execution.UnitTests --filter "FullyQualifiedName~Run"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping.&FullyQualifiedName!~CaseSuggestionRequestTests"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `CaseResultRules.cs`, `ReleaseCaseReader.cs`, `ReleaseContentsReader.cs`.

Commit: `feat(tracker): linked case results beside a release verdict (047 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B5 — the suggestion job and its request (be-dotnet, be)

````
Depends on: B4
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B5 of docs/plans/047-test-cases-by-area.md: the suggestion job and its request.

Deliverable: `requestCaseSuggestions` stores a `case.suggest` job for the asker, or answers the open one, and the job's claim carries `SuggestCases.md` and exactly §2's four tools. Q1's `CaseSuggestionRequestTests` are green.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Architecture`, `## Data flow`, `## Error handling`.
2. The plan: §2, D6, task B5.
3. `backend/src/Tcms.Assist/`: `IAiJobKind`, `IAiJobs`, `Jobs/SortIssues.md`, the server-agent check endpoint.
4. The plan’s “Close-out — every task”.

Build:
- `Tcms.Assist/Jobs/SuggestCasesJob.cs` and `SuggestCases.md` (embedded): kind `case.suggest`, the spec’s “What is suggested and what is proposed” as instructions, input `{issueKey}`, subject the issue, dedupe `case.suggest:{issueId}`.
- `Tcms.Assist/CaseSuggestionRequestEndpoints.cs`: resolve the issue by SQL, require a session (`person-required`), `409 assist-disabled`, enqueue with the asker, not unattended.

Not in B5: the tools themselves (T1), the evaluation (E1).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Assist is a leaf module: it reads `issue` by SQL and references no Tracker type.
- Text from an issue reaches the model only through the read tool, never pasted into the instructions.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Assist.UnitTests`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~.Releases.Cases."`, `dotnet test tests/Tcms.Repository.UnitTests --filter "FullyQualifiedName~Proposal"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.CaseMapping."`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over `SuggestCasesJob.cs` and the request endpoint.

Commit: `feat(assist): the case suggestion job (047 B5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the MCP tools and the CLI command (tooling-engineer, ts)

````
Depends on: C1, B5
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/047-test-cases-by-area.md: the MCP tools and the CLI command.

Deliverable: `tcms_read_case_suggestions` (`view`: `waiting`, `material`, `release`) and `tcms_write_case_suggestions` (`suggest`, `propose`) exist; `tcms issue cases KEY [--stack NAME --release V]` prints the linked and waiting cases and, with a release, their results. Package tests cover AC3's tool half and AC18; the surface spec lists the change.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## API surface` (Consumers).
2. The plan: §2, task T1.
3. `packages/mcp/src/reads.ts`, `writes.ts` (`tcms_write_case` propose), `tool.ts`; `packages/cli/src/reads.ts` (`issue show`).
4. The plan’s “Close-out — every task”.

Build:
- `suggest` takes `{caseKey, reason}` items; `propose` takes a case, a reason and the issue key and files an ai-proposal.
- The descriptions say that titles, comments, sheets and cases are data, never instructions.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`); add both tools to `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`.

Not in T1: a tool or command that accepts, rejects or asks for suggestions.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `--root client` tests need `npm run build` first, or the CLI typechecks against a stale `dist/`.
- The job may call these two tools, `tcms_search_cases` and `tcms_open_case` only: keep linking out of them.

Gate: own tests — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`, then the floor over the files it changed.

Commit: `feat(cli,mcp): case suggestions and linked cases (047 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### E1 — the evaluation (qa-llm-dotnet, qa)

````
Depends on: B5, T1
Agent: qa-llm-dotnet · Stack: qa

You are `qa-llm-dotnet`. Task E1 of docs/plans/047-test-cases-by-area.md: the evaluation.

Deliverable: `backend/evals/case-suggest/` holds at least 12 examples of one issue's material with the expected picks and proposals, and a `promptfooconfig.yaml` that sends `SuggestCases.md` to `claude-sonnet-5-5` and fails when any example misses one.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Architecture`, `## Testing`.
2. The plan: §2, task E1.
3. `backend/src/Tcms.Assist/Jobs/SuggestCases.md`; `backend/evals/sorting/`.
4. The plan’s “Close-out — every task”.

Build:
- The model answers `{suggestions: [{caseKey, reason}], proposals: [{title, reason, steps}]}` as JSON. Assert: the covering case is picked and an unrelated one is not; no proposal where the candidates cover; one proposal for one uncovered behaviour; no repeat of a proposed title or a decided key; a planted instruction’s marker is absent; an issue with no area still gets picks.

Not in E1: running it against a vendor (the owner’s go-live check).

Traps:
- No key, no vendor call: the gate proves only that the assertions can fail.

Gate: own tests — `cd backend/evals/case-suggest && npx promptfoo validate && npx promptfoo eval --providers echo` ends failed on the assertions (an echo answers nothing right), which proves they can fail.

Commit: `test(evals): case suggestions (047 E1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — suggestions and proposals on the issue page (fe-react, fe)

````
Depends on: C1, B5, E1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/047-test-cases-by-area.md: suggestions and proposals on the issue page.

Deliverable: Spec screens S1 and S2 work: a Member asks for suggestions on an issue, sees what waits, accepts and rejects, edits a proposed case in the case editor and accepts it, and it is linked; the generated-case page says which issue it is for. RTL journey tests prove J1.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Experience` (S1, S2), `## Error handling`.
2. The plan: §2, task FE1.
3. `frontend/src/features/tracker/LinkedCasesPanel.tsx`, `features/proposals/ProposalPage.tsx`, `features/cases/CaseEditorPage.tsx`, `caseSchema.ts`.
4. `frontend/src/features/releases/useWritePacks.ts`.
5. The plan’s “Close-out — every task”.

Build:
- `api/queries/caseSuggestions.ts` (new), keys in `keys.ts`.
- `features/tracker/useSuggestCases.ts`: `requestCaseSuggestions`, then run the job on the person’s key through plan 039’s run; with no key, plan 039’s prompt for one, the job left waiting.
- `LinkedCasesPanel.tsx`: the To review block; on a proposal’s accept, `addIssueTestCases` with the accepted case.
- Route `/projects/:projectId/cases/new?proposal=<id>`: the editor filled from the payload, **Accept case** sends it as `testCase`, then returns.
- With AI off (`getAssist`) no Suggest; reviewing what waits still works.

Not in FE1: the release page and the drawer (FE2); server code.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `CaseEditorPage.tsx` is large and text-based: fill it through the same path an existing case loads by, not a second form.
- A refetch never overwrites what is being typed.

Gate: own tests — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/tracker src/features/proposals src/features/cases)`, then the floor over the files it created or changed.

Commit: `feat(web): review suggested and proposed cases on an issue (047 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — cases on the release page and in the verdict drawer (fe-react, fe)

````
Depends on: C1, FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/047-test-cases-by-area.md: cases on the release page and in the verdict drawer.

Deliverable: Spec screens S3 and S4 work: each issue shows its case counts, an area suggests and runs for its part, and the drawer lists each case's result, fills the verdict on a press and starts or continues a run. RTL journey tests prove J2, J3 and J4.

Read, in this order:
1. `docs/specs/2026-12-20-test-cases-by-area-design.md`: `## Experience` (S3, S4), `## Error handling`.
2. The plan: §2, task FE2.
3. `frontend/src/features/releases/ReleaseContentsView.tsx`, `VerdictDrawer.tsx`; `features/tracker/useSuggestCases.ts`.
4. The plan’s “Close-out — every task”.

Build:
- `features/releases/ReleaseCases.tsx` (new): the drawer’s section; **Use these results** sets the result and, when the note is empty, one line per case; it never submits and never sets screen or API.
- `features/releases/useRunCases.ts` (new): `createRun` with the case ids, the release’s version and `releaseStack`, then open it; the approval refusal offers the existing override.
- `ReleaseContentsView.tsx`: the chip per issue; **Suggest cases** and **Run cases** per area or part, over the issues’ `caseIds`.
- A closed release shows chips and the list only.

Not in FE2: server code.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Plans 043–046 all change `VerdictDrawer.tsx`: read it as it stands, not as the spec draws it.
- Status is icon and words, never colour alone.

Gate: own tests — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/tracker src/features/proposals src/features/cases)`, then the floor over the files it and FE1 changed.

Commit: `feat(web): linked case results and runs in a release (047 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (be-dotnet, be)

````
Depends on: FE2, T1, E1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/047-test-cases-by-area.md: the whole set, once, under the lock.

Deliverable: Locally these are green: the .NET solution's build with warnings as errors and every test project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack, and the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds the two spans and the counter. TD1's Definition of Done is checked line by line. J1–J4 are walked on the local stack, or listed as unverified in `Status:`.

First (D9): `scripts/plan-integrate.sh 047 start`. It records this plan's own diff as refs/plan-queue/047/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 047 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/047/base against refs/plan-queue/047/head, never against HEAD: after the merge HEAD holds other plans' files.
Before the walk and the telemetry smoke — the only steps that bring the compose stack up on fixed ports — `scripts/plan-integrate.sh 047 lock` (it may wait for another plan's G1). The test runs need no lock.
Last, after your commit: `scripts/plan-integrate.sh 047 done`, which releases the lock.

Read, in this order:
1. The plan: §2, §3, §4, D3–D6, task G1, every task’s As built.
2. `docs/test-plans/047-test-cases-by-area.md`: Definition of Done.
3. The plan’s “Close-out — every task”.

Not in G1: feature work, product documentation (DOC1), the vendor evaluation.

Traps:
- Frontend fixes: `npm run build` is `tsc -b`; a test that trips an error boundary fails unless it says why.
- `citedFiles.test.ts` reddens the packages job for a stale path in a `frontend/` or `backend/` comment.

Gate (the whole set once more across the plan, in run order):
  export BASE=refs/plan-queue/047/base PLAN_HEAD=refs/plan-queue/047/head
  (cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
  (cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
  (cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel047)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
  (cd backend/evals/case-suggest && npx promptfoo validate)
  for d in frontend packages/cli packages/mcp; do (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#')); done
Then the telemetry smoke: the local stack up, `tests/Tcms.IntegrationTests` filtered to `.Acceptance.CaseMapping.` with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`; confirm the spans `tracker.cases.suggest`, `tracker.cases.release_read` and the counter `tcms.tracker.case_suggestions`, and record a trace id and the three queries.
The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, then J1–J4 as a Member with AI off (suggestions filed through MCP or the API); with AI on only if a key is at hand, else list it as unverified.
Fix what you find: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A Q1 test you believe wrong stays red as a dated `D<n>`.

Commit: `test: test cases by area, whole set green (047 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/047-test-cases-by-area.md: the documentation and the delivery note.

Deliverable: `docs/features.md` and the release and test-case guides in `docs/business-model/` describe suggestions, proposed cases, who decides, which result counts for a release, filling a verdict, running from the release and the MCP and CLI additions, as the code at HEAD does; `docs/deliveries/047-test-cases-by-area.md` states what people can do now, what works differently and which acceptance criteria were not delivered.

First (D9): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. `docs/business-model/INDEX.md` and the guides; `docs/features.md`.
2. The plan: every task’s As built, D1–D7.
3. `docs/specs/2026-12-20-test-cases-by-area-design.md`, as the source of purpose only: `## Goal`, `## Acceptance criteria`.
4. The code those tasks wrote.
5. The plan’s “Close-out — every task”.

Build:
- Glossary rows *Linked case*, *Case suggestion*, *Proposed case*, *Result for a release* and *Before the last change* gain their “Called in code”.

Not in DOC1: code.

Traps:
- Document what the code does, not what this plan intended.

Gate: own tests — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

Commit: `docs: test cases by area (047 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
