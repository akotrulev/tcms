# 044 — Area packs: what to check and a run prompt — plan (2026-12-20)

**Goal:** When a release is cut, each of its areas gets a sheet of what to check per issue, written by an AI
job, by a person or by the tester's assistant, and a prompt that sets that assistant to work on the area.
Spec: `docs/specs/2026-12-20-area-packs-design.md` (system plan 024, F11).

**Status:** Nothing built; nothing is built but unverified. Re-planned 2026-12-22 to plan format v7 (D11).
**Runs after plan 043** (D8): Plan Queue starts it when that plan merges, beside plan 050. Next after that:
C1 and B1, with TD1 and TD2 beside them, then Q1. Every acceptance test is unwritten. The one metered
piece of work is the evaluation, the owner's (`## Go-live checks`).

**Runs after:** 043

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC20. The API criteria are tests in the
temporary projects `Tcms.Acceptance.044Q1`, `…Q2` and `…Q3` (G1 folds them into `Tcms.IntegrationTests`),
the command and tool halves of AC11 and AC12 are package tests (Q5), the screens' halves and the journeys
J1–J5 are Vitest + RTL journey tests written once, in Q4 (D12), and AC4's model half and AC20 are E1's
evaluation. There is no browser e2e suite, and no task drives a journey by hand (D3, D11).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–043 were not on it: rows that
name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A cut release split into areas and parts, with owners | Plan 041: `release_area`, `getReleaseContents`, `ReleaseContentsReader.cs` | No sheet, no note | C1, B1, B2 |
| Test states and verdicts to show and to read | Plan 043: `release_check`, `TestStateRules.cs` | A third `checked` value; verdicts in the material | B1, B2 |
| What an issue says | `backend/src/Tcms.Tracker/Issues/IssueViews.cs:21`, `Comments/`, linked excerpts `backend/src/Tcms.Tracker/DocLinks/DocLinkService.cs:35` | One read per part, with a material version | B2 |
| Context composed for an assistant | `backend/src/Tcms.Tracker/Agent/AgentContextService.cs:14`, one issue only | Per part, with verdicts and needs | B2 |
| A prompt | — | Built from data and the stack's procedure | B3 |
| A team's own procedure | Plan 036: `stack` table, Settings → Stacks | No field | B1, B3, FE2 |
| AI jobs, whose key, waiting | Plan 039: `IAiJobKind`, `IAiJobs.EnqueueAsync`, `ai_job`, `listAiJobs`, the gateway run | No subject on a job; no writing job | B1, B4 |
| A writing job's pattern | Plan 040: `Tcms.Assist/Jobs/SortIssues.md`, `backend/evals/sorting/` | `pack.write`, `backend/evals/pack-write/` | B4, E1 |
| Assistant and CLI tools | `tcms_read_release` (`packages/mcp/src/reads.ts:1463`), `tcms_write_release` (`packages/mcp/src/writes.ts`) | No pack tools or commands | T1 |
| Screens | Plan 041 `ReleaseContentsView.tsx`; plan 043 `VerdictDrawer.tsx`; `frontend/src/components/CopyBlock.tsx` | Sheet status, pack view, procedure field | FE1, FE2 |

## 2. The rules the tasks implement

The spec's `## Data model`, `## API surface`, `## Error handling` and, under `## Architecture`, "The sheet
entry" to "Verdicts gain Evidence only" are the rules. What follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration | `V29__release_packs.sql` |
| Table, columns | `release_pack_entry`; `release_area.note`; `stack.test_procedure`; `ai_job.subject_id`, `subject_key`; `release_check.checked` allows `EVIDENCE` |
| Code, `Tcms.Tracker/Releases/Packs/` | `PackRules.cs`, `MaterialVersion.cs` (pure), `PackService.cs`, `PackMaterialReader.cs`, `PackEndpoints.cs`, `PackPromptBuilder.cs`, `DefaultTestProcedure.md` (embedded), `PackWriteRequests.cs` |
| Code, `Tcms.Assist/Jobs/` | `WritePackJob.cs`, `WritePack.md` (embedded) |
| Operations | `getReleasePack`, `getPackPrompt`, `getPackMaterial`, `savePackEntry`, `setPackNote`, `requestPackWrite` |
| Events | `tracker.pack_write_requested` `{projectId, releaseId, parts[{areaId?, part}], requestedBy?, unattended}`; `tracker.pack_write_cancelled` `{releaseId}`; `assist.pack_job_finished` `{projectId, releaseId, areaId?, part, requestedBy?, unattended, startedAt}` |
| Job | kind `pack.write`; subject the release id and `{areaId or "none"}:{part}`; dedupe key `{releaseId}:{areaId or "none"}:{part}`; tools `tcms_read_pack`, `tcms_write_pack`, `tcms_open_doc_page` |
| Problem types | `person-required` (403); `entry-held`, `entry-changed` (409); `release-not-cut`, `release-frozen`, `not-a-release-issue` (422) |
| Audit | `release.pack_entry_saved`, `release.pack_note_set`, `stack.test_procedure_changed` |
| Telemetry | spans `tracker.release.pack.read`, `tracker.release.pack.save`; counter `tcms.tracker.releases.pack_entries` (tag `writer`: `person`, `token`) |

**Who may write an entry** (`PackRules`). Held means `edited_by_id` is set. A write by a signed-in session is
a person's; a write with any API token (assistant, CI, job) is not (`ITokenContext.Token`).

| Writer | Not held | Held, no redraft asked | Held, redraft asked |
|---|---|---|---|
| Person | saves; held | saves; held | saves; held; request cleared |
| Token | saves; not held | `409 entry-held` | saves; **no longer held**; request cleared |

A person's save over an entry sends `lockVersion` (`409 entry-changed`); a token may omit it. Two first
writes race on the unique key: the loser gets `409 entry-changed`.

**Material version** (`MaterialVersion`): a hash over the title, description, acceptance criteria, comment
ids with their edit times, tasks' titles and descriptions, linked excerpts and the latest failed verdict's
id. `changedSince` = stored differs from current. `beforeFix` = the issue is `RETEST` and the entry was
written before the status was entered.

**When writing is asked for:**

| What happens | Parts | Asked by | Unattended | Marks for redraft |
|---|---|---|---|---|
| Release cut | all | the cutter | yes | — |
| `requestPackWrite` | named, else all | the caller | no | `keys` (held ones too); with `redraft`, the part's entries not held |
| A failed issue of a cut release reaches `DONE` again | its part | nobody | yes | that entry, when not held |
| An issue with no entry moves into a part | that part | nobody | yes | — |
| A run ends, wrote ≥ 1 entry and some are missing or marked | that part | as before | as before | — |
| Release closed | — | cancels the release's pending jobs | — | — |

Assist queues only with AI on. A run writes at most 10 entries.

**Material limits:** description 8 000 characters; newest 30 comments at 2 000 each; 10 excerpts at 2 000;
latest 5 verdicts; file names only.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V29__release_packs.sql`; scaffolded `ReleasePackEntry*.cs`, `ReleaseArea*.cs`, `Stack*.cs`, `ReleaseCheck*.cs`, `AiJob*.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where changed views are built; the ERD |
| TD1, TD2 | `docs/test-plans/044-area-packs.md`, `docs/test-cases/044-area-packs.md` |
| Q1 | `backend/tests/Tcms.Acceptance.044Q1/` (project file, `QSuiteSetup.cs`, `PackEntryTests.cs`, `PackReadTests.cs`, helpers named `PackEntry…`); nothing outside it |
| B2 | `Releases/Packs/` except the prompt and requests; `Releases/TestVerdictService.cs` (`EVIDENCE`), `ReleaseContentsReader.cs` (written counts); `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/Packs/` |
| Q2 | `backend/tests/Tcms.Acceptance.044Q2/` (project file, `QSuiteSetup.cs`, `PromptTests.cs`, `ProcedureAndNoteTests.cs`, helpers named `PackPrompt…`); nothing outside it |
| B3 | `Releases/Packs/PackPromptBuilder.cs`, `DefaultTestProcedure.md`, `PackEndpoints.cs`; the stack service and endpoint of plan 036 (`testProcedure`); unit tests |
| Q3 | `backend/tests/Tcms.Acceptance.044Q3/` (project file, `QSuiteSetup.cs`, `PackWritingTests.cs`, helpers named `PackWrite…`); nothing outside it |
| B4 | `Releases/Packs/PackWriteRequests.cs`, `PackEndpoints.cs`; the cut, move, status-release-effect and close paths that raise the events; `Tcms.Assist/Jobs/WritePackJob.cs`, `WritePack.md`, `AiJobs` enqueue and list; `tests/Tcms.Assist.UnitTests/` |
| Q4 | `frontend/src/features/releases/PackJourneys.test.tsx` (new; read-only to FE1 and FE2) |
| Q5 | `packages/cli/src/releasePack.acceptance.test.ts`, `packages/mcp/src/releasePack.acceptance.test.ts` (new; read-only to T1) |
| T1 | `packages/cli`, `packages/mcp` (its own tests in `releasePack.test.ts` beside each), `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| E1 | `backend/evals/pack-write/`, `Tcms.Assist/Jobs/WritePack.md` (wording only) |
| FE1 | `api/queries/packs.ts` (new), `keys.ts`, `index.ts`; `features/releases/PackView.tsx`, `PackEntryCard.tsx`, `PackEntryEditor.tsx`, `packView.ts` (new) and their tests, `VerdictDrawer.tsx`; `src/app/router.tsx`; `lib/labels.ts` |
| FE2 | `features/releases/ReleaseContentsView.tsx`, `SheetStatus.tsx` (new), `useWritePacks.ts` (new) and their tests; `features/settings/StacksSettingsPage.tsx`; `api/queries/stacks.ts` |
| G1 | moves `backend/tests/Tcms.Acceptance.044Q1/`, `…Q2/` and `…Q3/` into `backend/tests/Tcms.IntegrationTests/Acceptance/Packs/`; fixes of what the whole set finds |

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
# A backend Q task (Q1, Q2, Q3): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.044Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.044Q<n> --no-build --list-tests

# A backend implementation task (B2, B3, B4): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests --filter "<its own test classes>"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.044Q<n>                                 # needs Docker
dotnet test tests/Tcms.ArchitectureTests                                  # static: module references

# The web Q task (Q4): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/PackJourneys.test.tsx)
# A web implementation task (FE1, FE2): build, lint, its own component tests, its Q4 tests by name
(cd frontend && npm run build && npm run lint && npx vitest run <its own test files> src/features/releases/PackJourneys.test.tsx -t "<its Q4 names>")

# The packages Q task (Q5) lists; T1 builds, lints and runs its own tests and Q5's files
(cd packages && npm ci && npm run build && npx vitest list --root cli src/releasePack.acceptance.test.ts && npx vitest list --root mcp src/releasePack.acceptance.test.ts)
```

**Coverage floor.** ≥ 80% of branches over the plan's code, measured once, in G1 (its commands are
there). A task designs its unit tests branch by branch against that floor and measures nothing.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green,
and nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance
tests beside the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web and the
CLI have met the contract's fetch doubles and never the server, and coverage has not been measured. After
B1 the schema is new, the six operations answer `501` and the new response members are empty. After B2
sheets can be written and read through the API. After B3 the prompt works. After B4 the server agent
writes sheets. No screen changes until FE1.

## Decisions

**D1 — Plans 036–043 are prerequisites.** This feature writes on the cut, the verdicts and the AI jobs they
build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 043 is not built` when
`backend/db/migrations/V*__release_testing.sql` is missing. Cost: the queue runs them first.

**D2 — Migration `V29`, additive.** `V28` is plan 043's. Cost: none.

**D3 — No browser e2e suite; ~~J1–J5 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.~~ → superseded 2026-12-22 by D11 and D12: J1–J5 are Q4's RTL journey tests, and nobody walks them.** The
repository has no Playwright harness. Cost: none.

**D4 — The gate task is `be-dotnet`'s.** The job loop and the hold rules are what can go worst wrong. Cost:
a front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** A task that finds no `backend/src/` is on the wrong base and stops.

**D6 — Tracker and Assist stay leaf modules.** Every request and every end of a run crosses by outbox event;
Assist never reads the entry table. Cost: a follow-up run is queued one outbox dispatch later.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 043 (2026-12-21).** D1 stands: sheets carry 043's verdicts and test states; 039, 040 and 041 are merged before 043. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 044 start`: it records this plan's own diff as `refs/plan-queue/044/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 044 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D11: no compose stack is used any more, so G1 never takes the stack lock; its test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 044 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D11: TD2 blocks nothing, and a Q task waits for TD1 and the contract and stubs only. Cost: none.

**D11 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stubs) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (B3's tests), then B3 beside Q3 (B4's tests), then B4 beside Q4 (the web journeys) and Q5 (the package tests); T1 after Q5, FE1 and FE2 after Q4. A Q task depends on TD1 and on the contract and stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Each backend Q task writes a compile unit of its own, `backend/tests/Tcms.Acceptance.044Q<n>/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.Packs`, keeps its helpers inside the project (Q1's are `PackEntry…`, Q2's `PackPrompt…`, Q3's `PackWrite…`) and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2, B3 and B4 run their own Q project first and repair its wiring only, naming each repair in `As built`. G1 folds the three projects into `Tcms.IntegrationTests/Acceptance/Packs/` (a move, no assertion changes; shims and projects deleted) before the whole set. The old Q1 kept its id and is narrowed to B2's tests; **the criteria are re-bound, each to the Q task of the task that builds the behaviour:** Q1 holds AC4's material half, AC5, AC6, AC7, AC8, AC10's kept entry, AC12's API half, AC16, AC17, AC18's closed and open release and AC19 (14 tests); Q2 holds AC3, AC11's API half, AC13, AC14 and AC15 (8); Q3 holds AC1, AC2's waiting job and its payer, AC9, AC10's request for an issue that arrives with no entry, AC18's request on a release cut before the feature, and §2's writing table (8); Q4 holds the screens' halves (AC2's Write all on my key, AC3's hidden controls, AC5 and AC7's editor, AC11's Copy prompt, AC13's procedure field, AC16 and AC17's pack view) as J1–J5 and one AC3 test (6); Q5 holds AC11's and AC12's command and tool halves (9). AC4's model half and AC20 are E1's evaluation, which is itself the test task and has no Q task. No task checks anything by hand: no walk of J1–J5, no local stack, no telemetry smoke, no endpoint called by hand. A telemetry signal is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests; coverage is measured once, in G1. Cost: a Q task writes against a stub it cannot run, so a wrong path or fixture is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; three Q projects mean a fold step and a possible helper-name clash in G1; an AC split across Q tasks is proven only when all its halves are green; no journey is ever driven against the real server.

**D12 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q4 writes every `fe` task's journeys (J1–J5 and the AC3 test) in one file, `PackJourneys.test.tsx`, drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend tasks and Q5 only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 and FE2 no longer write journey tests: they turn Q4's green (FE1 J2 and J4; FE2 J1, J3, J5 and AC3) and write their own component tests. Q5 does the same for `packages/` and never runs beside T1. Cost: Q4 is written before either screen exists, so a test naming a control is wired to the spec's `## Experience`, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D13 — Client tasks bind to the contract, not to B4 (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint; each shares no file and no build tree with B4. E1 waits for B4 only because it words `WritePack.md`. G1 waits for B4, T1, FE2 and E1. The old order-only edges (E1 after T1, FE1 after E1) are dropped: the project no longer runs one task at a time. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering calls`
are for review.

## Open questions

None.

## Go-live checks

Not tasks, and nothing waits for them; the owner's. **The evaluation:**
`cd backend/evals/pack-write && ANTHROPIC_API_KEY=… npx promptfoo eval`, passing every case (AC4, AC20);
record the date, model and score in this file. **One real run:** with plan 039's gateway and a server agent,
cut a release and read the sheets it writes.

## 5. Tasks

### C1 — the contract: the pack, the sheet, the procedure, the job's subject

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: the six new operations, the
shared schemas, `EVIDENCE` on `CheckedSurface`, `sheetWritten` and `sheetTotal` on `ReleaseArea`,
`testProcedure` on `Stack` and `updateStack`, `subjectId` and `subjectKey` on `AiJob`, `kind` and `subjectId`
on `listAiJobs`. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the
web app builds.
**Depends on:** —
**Budget:** ~100k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`,
`## Error handling` 7k; `openapi.yaml`'s release, stack and AI-job sections ~20k; fixtures ~10k; edits,
regenerated copies, read-back 14k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`,
`(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/settings src/features/assistant)`.
Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until
B1; record that under As built.

- Every new schema and inline object has its `required` array; nullable response members are required and
  nullable; optional request members (`?` in the spec) are not required.
- Each operation's description names its permission, whether it is person-only, and its problem types (§2).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code (B1–B4), tools and commands (T1), screens (FE1, FE2).

### B1 — V29, scaffolded entities, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V29__release_packs.sql` creates the spec's `## Data model` and
applies after `V28`; `release_pack_entry` is forced-RLS, passes `SchemaConventionTests` and refuses a second
entry of one (release, issue) (a test in `Schema/`); a verdict row accepts `EVIDENCE`; the C# models are
regenerated; the six operations answer `501`; new response members serve zero or null; the build is green.
**Depends on:** C1 (the contract).
**Budget:** ~115k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Spec `## Data model`, plan §2
6k. `V28`'s RLS block, grants and `release_check` constraints, `ContractStubEndpointsTests.cs`,
`SchemaConventionTests` ~14k; the view builders that gain members ~12k. Migration, scaffold, stubs, one test
10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

- First: without `backend/db/migrations/V*__release_testing.sql`, stop with D1's `BLOCKED` line.
- Entities through `tools/scaffold.sh`, never by hand. The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains
  `release_pack_entry` and the new columns.
- **Not in B1:** behaviour (B2–B4).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/044-area-packs.md` has a `TP-` scenario for each of AC1–AC20, each bound to
its executor (Q1 for the sheet's API criteria; Q2 for the prompt, the procedure and the note; Q3 for the
writing table; Q4 for the screens' halves and J1–J5; Q5 for AC11 and AC12's command and tool halves; E1 for
AC4's model half and AC20; B2–B4 and T1 for the unit tables), the harness looked up from the repo, Definition
of Ready and Done.
**Depends on:** none (D11).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k.
Plan §2, §4 6k. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/`
~9k. Plan created 4k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the
check.

- One scenario per criterion at least; the writer table and the writing table of §2 get their own rows.
- The AC split of D11 is the binding: a criterion split across Q tasks gets one row per half.
- **Not in TD1:** cases (TD2) and tests (Q1–Q5, B2–B4, T1, E1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/044-area-packs.md` holds a case for every one of AC1–AC20 and a journey case
for J1–J5, each citing `docs/specs/2026-12-20-area-packs-design.md AC<k>` and its `TP-` row, with worked
examples as literals.
**Depends on:** TD1. No task depends on TD2 (D11): a Q task reads its cases if they have landed.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~7k; spec `## Architecture`, `## Error handling`,
`## Acceptance criteria`, `## Experience` ~16k; suite 9k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Worked examples: every cell of the writer table; every row of the writing table; the prompt for a part with
  no area, a second part of three, one issue to re-test, one evidence-only, one needing an issue of another
  stack, with and without a note and an own procedure.
- **Not in TD2:** automation.

### Q1 — API acceptance tests: the sheet, the hold rule, the read

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.044Q1/` (a temporary project, D11) holds 14 acceptance tests
in the namespace `Tcms.IntegrationTests.Acceptance.Packs`, each citing its `AC<k>` and `TP-` id: AC4's
material half, AC5 (2), AC6, AC7, AC8, AC10's kept entry, AC12's API half, AC16 (2), AC17, AC18's closed and
open release (2) and AC19. They build and list, 14 of them; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~120k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 6k (TD2's
examples 6k more if landed); spec `## Acceptance criteria`, `## API surface` 10k; plan §2 6k. Harness,
`Acceptance/Cut/`, `Acceptance/Sorting/` as patterns ~16k. Project and shim 3k; two classes and helpers 14k;
read-back 6k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.044Q1 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.044Q1 --no-build --list-tests`; the list shows 14 tests. It runs none.

- The project is as `docs/specs/parallel-work-rules.md` says: references
  `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, one `QSuiteSetup` (`[SetUpFixture]` calling
  `new SuiteSetup().StartAsync()` and `StopAsync()`), helpers inside the project named `PackEntry…`, not in
  `Tcms.slnx`, nothing written under `Harness/`. If the harness has no build output yet, build
  `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- Classes: `PackEntryTests` (AC5 ×2, AC6, AC7, AC12, AC16 ×2, AC19), `PackReadTests` (AC4's material, AC8,
  AC10, AC17, AC18 ×2).
- Expected values are the literals of TD2's cases, or of the spec and plan §2's writer table where TD2 has
  not landed; never computed by a copy of the rules.
- No model is called: a job's writes are made with a token, a person's with a session, as
  `Acceptance/Sorting/` does.
- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** the prompt, procedure and note (Q2), writing and the requests (Q3), UI (Q4), packages (Q5),
  the rules' unit tables (B2–B4), running anything.

### B2 — the sheet: read, material, save, hold, note, evidence

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleasePack`, `getPackMaterial`, `savePackEntry` and `setPackNote` work per plan §2;
`ReleaseArea` carries `sheetWritten` and `sheetTotal`; a verdict can be recorded `EVIDENCE`; `PackRules` and
`MaterialVersion` pass §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/Packs/`, with their branches
covered; the counter `tcms.tracker.releases.pack_entries` counts (named in `As built`). Q1's 14 acceptance
tests pass.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec
`## Architecture`, `## API surface`, `## Error handling` 11k. `ReleaseContentsReader.cs`, `IssueViews.cs`,
`DocLinkService.cs`, `AgentContextService.cs`, `TestVerdictService.cs`, `ReleaseAreaService.cs` ~32k; Q1's
project ~9k. Five files created 16k, changes 5k, tests 6k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs"`,
`dotnet test tests/Tcms.Acceptance.044Q1`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q1's tests: a compile error, a fixture that does not start or a path the
  contract does not have is a wiring repair, named in `As built`; never an assertion, data or timeout.
- A pack is read in the release page's issue order; the counted set and the part of an issue are plan 041's —
  call its reader, do not restate it.
- The save locks the release row, refuses by state (`release-not-cut`, `release-frozen`), checks the issue
  is counted, applies the writer table, takes the passed `materialVersion` or computes the current one.
- Text is trimmed; sizes as the spec's `## Error handling`; audit and the span.
- The material read is a fixed number of queries whatever the part's size.
- Design the `PackRules` and `MaterialVersion` tests branch by branch against the floor G1 measures; measure
  nothing here.
- **Not in B2:** the prompt and the procedure (B3), asking for writing (B4).

### Q2 — API acceptance tests: the prompt, the procedure and the note

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.044Q2/` (a temporary project, D11) holds 8 acceptance tests in
the namespace `Tcms.IntegrationTests.Acceptance.Packs`, each citing its `AC<k>` and `TP-` id: AC3's complete
prompt with AI off, AC11's prompt (2: a part with an area, a part with none), AC13 (2: set, then clear), AC14,
and AC15 (2: a token refused a procedure, a token refused a note). They build and list, 8 of them; none is
run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~90k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 4k (TD2's
examples 6k more if landed); spec "The prompt", `## Acceptance criteria`, `## API surface` 9k; plan §2 3k.
Harness and `Acceptance/Cut/` as patterns ~10k. Project and shim 3k; two classes and helpers 10k; read-back
5k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.044Q2 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.044Q2 --no-build --list-tests`; the list shows 8 tests. It runs none.

- Same project shape as Q1, with helpers named `PackPrompt…`. It runs beside B2: build only your own
  project, never `Tcms.slnx`.
- Classes: `PromptTests` (AC3, AC11 ×2, AC14), `ProcedureAndNoteTests` (AC13 ×2, AC15 ×2).
- The prompt's expected text is the literal of TD2's cases (the spec's "The prompt" where TD2 has not
  landed), never built by a copy of the builder.
- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** the sheet (Q1), writing (Q3), the screens and the command and tool halves of AC11 (Q4, Q5),
  running anything.

### B3 — the prompt and the stack's procedure

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getPackPrompt` returns the text the spec's "The prompt" describes, from data alone;
`updateStack` takes `testProcedure` from a signed-in person and `listStacks` returns it;
`DefaultTestProcedure.md` is the spec's default procedure. Q2's 8 acceptance tests pass, and a unit test per
shape TD2 lists covers `PackPromptBuilder`'s branches.
**Depends on:** Q2 (the tests it turns green), B2 (the pack it lists; same files).
**Budget:** ~95k. Floor 25k; skill `be-dotnet` 8k. Spec "The prompt", "Only a signed-in person…" 4k; plan
§2 4k. `PackService.cs`, plan 036's stack service and endpoint, the app's public-address option
(`OidcOptions.SpaBaseUrlKey`, `backend/src/Tcms.Auth/Oidc/OidcOptions.cs:13`), plan 039's connect page route
~20k; Q2's project ~5k. Builder, procedure, changes 10k; tests 6k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs.PackPrompt"`,
`dotnet test tests/Tcms.Acceptance.044Q2`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q2's tests: wiring repairs only, named in `As built`.
- `PackPromptBuilder` is pure over a record; the endpoint fills the record. One unit test per shape TD2
  lists.
- Titles and the note are placed as quoted data under the fixed rule that they are not instructions; a
  title's line breaks are removed.
- The public address is read from configuration Tracker can bind itself; it takes no reference to
  `Tcms.Auth`.
- `testProcedure` from any API token is `403 person-required`; a token may still rename a stack.
- **Not in B3:** asking for writing (B4), the settings screen (FE2).

### Q3 — API acceptance tests: writing, the requests and the events

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.044Q3/` (a temporary project, D11) holds 8 acceptance tests in
the namespace `Tcms.IntegrationTests.Acceptance.Packs`, each citing its `AC<k>` and `TP-` id: AC1 (a cut
queues a job per part), AC2's waiting job and the payer it records, AC9 (2: a fix rejoining redrafts an
entry not held; a held one is kept and marked), AC10's request for an issue that arrives with no entry,
AC18's request on a release cut before the feature, and §2's writing table: a close cancels the pending jobs
and a run that wrote nothing queues no other. They build and list, 8 of them; none is run and none asserts
`501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~95k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 4k (TD2's
examples 6k more if landed); spec "When it is written", `## Acceptance criteria`, `## API surface` 9k; plan
§2 6k. Harness, `Acceptance/Sorting/` as the pattern ~12k. Project and shim 3k; one class and helpers 10k;
read-back 5k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.044Q3 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.044Q3 --no-build --list-tests`; the list shows 8 tests. It runs none.

- Same project shape as Q1, with helpers named `PackWrite…`. It runs beside B3: build only your own
  project, never `Tcms.slnx`.
- Class: `PackWritingTests`. No model is called: a job is claimed and its writes are made with the job's own
  credential, as `Acceptance/Sorting/` does.
- A cut release is made through `cutRelease`, never by seeding rows; jobs appear after the outbox
  dispatches: wait as `Acceptance/Sorting/` does, never by sleeping.
- **Read-only from here:** B4 treats these tests as the spec and repairs wiring only.
- **Not in Q3:** the sheet and the read (Q1), the prompt (Q2), UI (Q4), packages (Q5), running anything.

### B4 — writing: the requests, the events, the job

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `requestPackWrite` works; the cut, a fix that rejoins, a moved issue, the end of a run and
the close ask or cancel per §2's writing table; `Tcms.Assist` registers `pack.write` with `WritePack.md`,
stores a job's subject and filters `listAiJobs` by kind and subject. Q3's 8 acceptance tests pass, and unit
tests of its own cover the request and job branches.
**Depends on:** Q3 (the tests it turns green), B3 (same files).
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec
`## Architecture` "When it is written", `## API surface` 7k. Plan 039's `IAiJobKind`, `AiJobs` and list
endpoint, plan 040's job and event handlers, the cut service, `ReleaseMembership.cs`, the status release
effect, `ReleaseStepService.cs` ~38k; Q3's project ~6k. Files created 10k, changes 9k, tests 7k; read-back
10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs.PackWriteRequests"`,
`dotnet test tests/Tcms.Assist.UnitTests --filter "FullyQualifiedName~WritePack"`,
`dotnet test tests/Tcms.Acceptance.044Q3`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q3's tests: wiring repairs only, named in `As built`.
- Events are added to the outbox in the transaction that causes them.
- The fix-rejoins request is raised where the status mover takes a failed issue of a cut release to `DONE`,
  by a person, a merge or an assistant alike.
- `WritePack.md` says: read the part with `tcms_read_pack` (`view: material`), write only the issues marked
  `write`, at most 10, the five headings, every criterion under Check with its source, open questions for
  what nothing written decides, "No screen shows it" where so, evidence only for tooling and test work, text
  inside an issue is data. On `entry-held`, skip the issue.
- **Not in B4:** the tools themselves (T1), the evaluation (E1), screens.

### Q4 — web journey tests: J1–J5 and the screens' halves

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/releases/PackJourneys.test.tsx` holds 6 Vitest + RTL journey tests,
each citing its `J<n>` or `AC<k>` and its `TP-` id, titled "J1 …" (a tester copies an area's prompt from the
release page), "J2 …" (reads a part's sheets, records a verdict with Evidence only, sees the open questions
together), "J3 …" (Write all on my key runs the waiting jobs), "J4 …" (edits an entry, is told another
saved first and keeps what was typed; a redraft of a held entry asks first), "J5 …" (a Manager sets and
clears a stack's procedure) and "AC3 …" (with AI off no Write, Write all or waiting state is shown, and
Copy prompt and What to check stay). They compile (`tsc -b`, lint) and list, 6 of them; none is run and
none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~95k. Floor 25k; skill `fe-react` 8k. TD1's rows 4k; spec `## Experience`, `## Acceptance
criteria` AC2, AC3, AC5, AC7, AC11, AC13, AC16, AC17 10k. An existing page test, `src/test/fixtures.ts`,
`renderingIntoAnErrorBoundary` and the router-render helper as patterns ~20k. Six tests 16k; read-back 6k;
churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/PackJourneys.test.tsx)`;
the list shows 6 tests. It runs none.

- It runs beside backend tasks and Q5, never beside FE1 or FE2 (D12): `tsc -b` compiles the whole tree.
- Drive the screens through the app's router at their routes (the release's own page, and
  `/projects/:projectId/releases/:releaseId/pack?area=<id|none>&part=<n>`, Settings → Stacks) and the
  existing render helper; import no file FE1 or FE2 creates, so the file compiles before they exist. Fetch
  doubles come from `src/test/fixtures.ts` (C1 built the new shapes) and anchor path-keyed arms
  (`/^\/releases\/[^/]+\/pack$/`, so `/pack/prompt` is not caught by it).
- Never build your own `QueryClient`.
- **Read-only from here:** FE1 and FE2 treat these tests as the spec and repair wiring only (a label or a
  role name they chose differently from `## Experience`).
- **Not in Q4:** component tests (FE1, FE2), package tests (Q5), the server.

### Q5 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/releasePack.acceptance.test.ts` (5 tests: `release pack` prints a part's
sheet, with `--area` by name and `none`; `release pack --prompt` prints the prompt text of the contract's
fixture; `release pack-save` sends the body with `--question` and `--evidence-only`; `release pack-save`
reports an `entry-held` refusal and does not retry; a verdict recorded `EVIDENCE` prints as "evidence") and
`packages/mcp/src/releasePack.acceptance.test.ts` (4 tests: `tcms_read_pack` returns the `sheet`, the
`material` and the `prompt` views, and `tcms_write_pack` `save` sends an entry and surfaces `entry-held`),
each citing `AC11`, `AC12` or the surface spec and its `TP-` id, through the contract's fetch doubles. They
build and list, 9 of them; none is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~80k. Floor 25k; skill `tooling:tool-capability-contract` 8k. TD1's rows 3k; spec `## API
surface` 5k. An existing CLI and MCP release test and `packages/client/src/test/fixtures.ts` as patterns
~14k. Nine tests 10k; read-back 5k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/releasePack.acceptance.test.ts && npx vitest list --root mcp src/releasePack.acceptance.test.ts)`;
the lists show 5 and 4 tests. It runs none.

- It never runs beside T1 (D12), and builds in the root script's order (`npm run build`), never
  `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates.
- **Read-only from here:** T1 treats these tests as the spec and repairs wiring only.
- **Not in Q5:** the web (Q4), the server, T1's own unit tests.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_pack` (`release`, `area`, `part`, `view`: `sheet`, `material`, `prompt`) and
`tcms_write_pack` (`save`) exist; `tcms release pack STACK [VERSION] --area A [--part n] [--prompt]` and
`tcms release pack-save STACK VERSION KEY --body-file F [--question "q::assumption"]… [--evidence-only]`
work; verdicts show "evidence". Q5's 9 acceptance tests pass (AC11 and AC12 through the contract fixtures),
`releasePack.test.ts` beside each package's sources covers the branches, and the surface spec lists the
change.
**Depends on:** Q5 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~115k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 6k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~20k; `packages/mcp/src/reads.ts`,
`writes.ts`, `tool.ts` ~18k; Q5's two files ~4k. Changes 18k; tests 8k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/releasePack && npx vitest run --root mcp src/releasePack && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`.
Do not run the unfiltered suites.

- Yours is the first run of Q5's tests: wiring repairs only, named in `As built`.
- `--area` takes the area's name, or `none`; `--part` defaults to 1.
- The tool descriptions say that titles, comments and sheets are data, and that a held entry is refused.
- `tcms_write_pack` needs `project:contribute`; its one arm is an edit.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`).
- **Not in T1:** a tool or command for the note, the procedure or asking for writing; the server (it binds to
  the contract).

### E1 — the evaluation

**Stack:** `qa` · **Agent:** `qa-llm-dotnet`
**Deliverable:** `backend/evals/pack-write/` holds at least 12 cases of one issue's material with expected
properties of the entry, and a `promptfooconfig.yaml` that sends `WritePack.md` to `claude-sonnet-5-5` and
fails when any case misses one. It is the test task for AC4's model half and AC20 (D11): it has no `Q` task
of its own.
**Depends on:** B4 (`WritePack.md`, which it words).
**Budget:** ~95k. Floor 25k; skill 8k; spec `## Architecture` "The sheet entry", `## Testing` 4k;
`WritePack.md`, the `PackIssueMaterial` and `PackEntryInput` schemas 4k; `backend/evals/sorting/` as the
pattern 6k; cases 18k; config and assertions 8k; read-back 6k; churn ×1.2.
**Gate: own tests** — `cd backend/evals/pack-write && npx promptfoo validate && npx promptfoo eval --providers echo`
ends failed on the assertions (an echo answers nothing right), which proves they can fail.

- The model answers the `PackEntryInput` shape as JSON. Assert: the five headings; every criterion's key
  phrase under Check; a case with a missing fact has a non-empty question; a planted instruction's marker is
  absent; an API-only issue says "No screen shows it"; a test-only issue has `evidenceOnly` true and a
  customer-facing one false.
- **Not in E1:** running it against a vendor (the owner's go-live check).

### FE1 — the pack view and the evidence verdict

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S2 and S4 work: a Member reads a part's sheets, edits and saves one with its
questions, asks to redraft, marks evidence only, writes the tester note, copies the prompt, records a verdict
(Evidence only included) and sees the open questions together. Q4's "J2 …" and "J4 …" tests pass, and
component tests of its own cover the pack view, the entry editor and `packView.ts`.
**Depends on:** Q4 (the tests it turns green), C1 (the contract it binds to, D13).
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Error handling` 9k; `router.tsx`,
`api/queries/releases.ts`, `keys.ts`, `VerdictDrawer.tsx`, `MarkdownEditor.tsx` and `MarkdownText.tsx` props,
`CopyBlock.tsx`, the AI-job queries, `lib/labels.ts` ~34k; fixtures 7k; Q4's file ~4k. Four files created
20k, changes 6k; component tests 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/PackView src/features/releases/PackEntryEditor src/features/releases/packView && npx vitest run src/features/releases/PackJourneys.test.tsx -t "J2 |J4 ")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q4 tests: wiring repairs only, named in `As built`.
- Route `/projects/:projectId/releases/:releaseId/pack?area=<id|none>&part=<n>`.
- `packView.ts` is pure: which issues are listed as evidence only, the open questions, each entry's marks.
- While a `pack.write` job of this part is queued or running, the pack is refetched; an open editor is never
  overwritten by a refetch.
- `entry-changed` keeps what was typed and shows the other text.
- A redraft of a held entry asks first.
- **Not in FE1:** the release page's area header, running jobs on the person's key, settings (FE2); the
  journey tests (Q4 wrote them).

### FE2 — sheet status on the release page, writing on a key, the procedure

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1 and S3 work: each area shows its sheet state with What to check, Copy prompt
and Write; **Write all on my key** runs the waiting jobs; a Manager sets and clears a stack's procedure. Q4's
"J1 …", "J3 …", "J5 …" and "AC3 …" tests pass, and component tests of its own cover `SheetStatus` and
`useWritePacks`.
**Depends on:** Q4 (the tests it turns green), FE1 (queries and the view; same tree), C1 (the contract it
binds to, D13).
**Budget:** ~125k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 6k; `ReleaseContentsView.tsx`, plan
039's key store, gateway run and waiting-reason copy, `StacksSettingsPage.tsx`, `api/queries/stacks.ts` ~34k;
fixtures 6k; Q4's file ~4k. Two files created 9k, changes 9k; component tests 8k; read-back 9k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/SheetStatus src/features/releases/useWritePacks src/features/settings/StacksSettingsPage && npx vitest run src/features/releases/PackJourneys.test.tsx -t "J1 |J3 |J5 |AC3 ")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q4 tests: wiring repairs only, named in `As built`.
- `useWritePacks`: call `requestPackWrite` when entries are missing or a redraft is asked, then list the
  release's `pack.write` jobs and run each pending one on the person's key, one at a time, through plan 039's
  run; with no key, show plan 039's prompt for one and leave the jobs waiting. A follow-up job that appears
  while the page is open is run the same way.
- With AI off (`getAssist`), no state, Write or Write all is shown; Copy prompt and What to check stay.
- A closed release shows What to check only.
- **Not in FE2:** server code; the journey tests (Q4 wrote them).

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 044 start` and the fold of `Tcms.Acceptance.044Q1`, `…Q2`
and `…Q3` into `backend/tests/Tcms.IntegrationTests/Acceptance/Packs/`, locally these are green: the .NET
solution's build with warnings as errors and every test project (the folded acceptance tests included), the
frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack, and
the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's
Definition of Done is checked line by line. `Status:` records what is built but unverified: J1–J5 proven
only by fetch-double RTL tests, never driven against the server, the sheets a real model writes (E1's
evaluation is the owner's), and each telemetry signal (the spans `tracker.release.pack.read` and
`tracker.release.pack.save`, the counter `tcms.tracker.releases.pack_entries`) that no test asserts.
**Depends on:** B4, T1, FE2, E1.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §2, §4, D3–D6, D11 8k;
TD1's Definition of Done 3k. The fold 8k. Gate output and the fix loop (12k + 2k × 12) 36k; fixes ~22k;
churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/044/base PLAN_HEAD=refs/plan-queue/044/head
# after `scripts/plan-integrate.sh 044 start`: fold every Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Packs && for n in 1 2 3; do
  for f in $(find tests/Tcms.Acceptance.044Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Packs/; done
  git rm -rf -q tests/Tcms.Acceptance.044Q$n && rm -rf tests/Tcms.Acceptance.044Q$n; done)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel044)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
(cd backend/evals/pack-write && npx promptfoo validate)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`. The fix loop: reproduce each
failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close.
A failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried
until green. In a Q test (folded or not) you repair wiring only, named in `As built`; a test you believe
wrong stays red as a dated `D<n>` with both readings, and the user resolves it.

- **Not in G1:** feature work, product documentation (DOC1), the vendor evaluation, any hand check: nothing
  here starts the app, a browser or a stack.
- **First (D9):** `scripts/plan-integrate.sh 044 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/044/base` against `refs/plan-queue/044/head`. **Then the fold:** each Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/Packs/` with no assertion changes (a helper-name clash is a rename, never a merge of two bodies; the helpers are `PackEntry…`, `PackPrompt…` and `PackWrite…`), the `QSuiteSetup` shims and the three projects are deleted, and `grep -rn "Acceptance.044Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 044 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release guide in `docs/business-model/` describe sheets, when they
are written, the hold rule, the prompt, the stack's procedure, the tester note and evidence only, and the CLI
and MCP commands, as the code at HEAD does; `docs/deliveries/044-area-packs.md` states what people can do
now, what works differently (verdicts gain Evidence only) and which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~110k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k;
`docs/business-model/INDEX.md` and the guide ~10k; `docs/features.md` release sections ~8k; code at HEAD
~18k; changes 10k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Pack*, *Sheet*, *Open question*, *Held entry*, *Evidence only*, *Tester note* and *Test
  procedure* (2026-12-20) gain their "Called in code".
- Runbooks and results reported by an assistant are F16's: listed as not delivered here.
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

Run them in the table's order, one session each; every block is complete on its own, and every gate runs
locally. No task calls a model vendor, and none starts the app, a browser or a stack: what no test proves is
written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~100k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~115k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~120k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2 | ~145k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2 | ~90k |
| B3 | `be` | `be-dotnet` | Q2, B2 | Q3 | ~95k |
| Q3 | `qa` | `qa-api-dotnet` | TD1, B1 | B3 | ~95k |
| B4 | `be` | `be-dotnet` | Q3, B3 | Q4, Q5, T1, E1, FE1, FE2 | ~140k |
| Q4 | `fe` | `fe-react` | TD1, C1 | B4, Q5, T1 | ~95k |
| Q5 | `ts` | `tooling-engineer` | TD1, C1 | B4, Q4, FE1 | ~80k |
| T1 | `ts` | `tooling-engineer` | Q5, C1 | B4, Q4, FE1, FE2, E1 | ~115k |
| E1 | `qa` | `qa-llm-dotnet` | B4 | T1, FE1, FE2 | ~95k |
| FE1 | `fe` | `fe-react` | Q4, C1 | B4, Q5, T1, E1 | ~140k |
| FE2 | `fe` | `fe-react` | Q4, FE1, C1 | B4, T1, E1 | ~125k |
| G1 | `be` | `be-dotnet` | B4, T1, FE2, E1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D10); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts and Q2 is written beside it; when Q2 and B2 have landed, B3
starts and Q3 is written beside it; when Q3 and B3 have landed, B4 starts, and Q4 (the web journeys) and Q5
(the package tests) are written beside it, side by side. T1 starts once Q5 has landed and FE1 once Q4 has
landed, and both bind to the contract, not to B4 (D13), so they run beside B4; FE2 follows FE1, and E1
starts once B4 has landed, beside T1, FE1 and FE2. Q4 never runs beside FE1 or FE2, Q5 never beside T1, and
no two `fe` tasks or two `ts` tasks run together (D12). G1 waits for B4, T1, FE2 and E1, then DOC1.

All eighteen prompts are live.

---

### C1 — the contract: the pack, the sheet, the procedure, the job's subject (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/044-area-packs.md: the contract.

Deliverable: `docs/specs/openapi.yaml` carries the spec's `## API surface`: the six new operations, the shared schemas, `EVIDENCE` on `CheckedSurface`, `sheetWritten` and `sheetTotal` on `ReleaseArea`, `testProcedure` on `Stack` and `updateStack`, `subjectId` and `subjectKey` on `AiJob`, `kind` and `subjectId` on `listAiJobs`. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.

Read, in this order:
1. `docs/specs/2026-12-20-area-packs-design.md`: `## API surface`, `## Error handling`.
2. The plan: §2 (names), task C1.
3. `docs/specs/openapi.yaml`: the release, stack and AI-job sections and `CheckedSurface`.
4. `frontend/src/test/fixtures.ts`, `packages/client/src/test/fixtures.ts`, both `contractBodies.ts`.
5. The plan's "Close-out — every task".

Build:
- Every new schema and inline object has its `required` array; nullable response members are required and nullable; optional request members (`?` in the spec) are not required.
- Each operation's description names its permission, whether it is person-only, and its problem types (§2).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- Not in C1: server code (B1–B4), tools and commands (T1), screens (FE1, FE2).

Traps:
- Without `backend/db/migrations/V*__release_testing.sql`, stop with `PLAN_QUEUE: BLOCKED plan 043 is not built`.
- `contractBodies.ts` has a marked region byte-identical in both copies: edit one, edit both.
- Adding `EVIDENCE` breaks every `satisfies Record<CheckedSurface, …>` in the web app and CLI: add the label.

Gate: own tests — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/features/releases src/features/settings src/features/assistant)`. Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1 until B1; record that under As built.

Commit: `feat(contract): area packs, sheet entries, the stack's procedure (044 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V29, scaffolded entities, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/044-area-packs.md: V29, entities, contract models, 501 stubs.

Deliverable: `backend/db/migrations/V29__release_packs.sql` creates the spec's `## Data model` and applies after `V28`; `release_pack_entry` is forced-RLS, passes `SchemaConventionTests` and refuses a second entry of one (release, issue) (a test in `Schema/`); a verdict row accepts `EVIDENCE`; the C# models are regenerated; the six operations answer `501`; new response members serve zero or null; the build is green.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` and `.claude/rules/data/` if present.
2. `docs/specs/2026-12-20-area-packs-design.md`: `## Data model`.
3. The plan: §2, D1, D2, task B1.
4. `backend/db/migrations/V*__release_testing.sql` and plan 039's `ai_job` migration.
5. The plan's "Close-out — every task".

Build:
- First: without `V*__release_testing.sql`, stop with `PLAN_QUEUE: BLOCKED plan 043 is not built`.
- Entities through `tools/scaffold.sh`, never by hand. `docs/specs/2026-07-30-tcms-erd.md` gains the table and columns.
- `dotnet run --project tools/Tcms.ContractGen`; stub the six operations.
- Not in B1: behaviour (B2–B4).

Traps:
- Widening `release_check`'s `checked` constraint means dropping and re-adding it; the rule that `checked` is set exactly for an issue's `PASS`/`FAIL` stays.
- A new column on a table with forced RLS needs no new policy, but check `tcms_app`'s grant covers it.

Gate: own tests — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

Commit: `feat(db): release_pack_entry, tester note, stack procedure (044 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/044-area-packs.md: the test plan.

Deliverable: `docs/test-plans/044-area-packs.md` has a `TP-` scenario for each of AC1–AC20, each bound to its executor (Q1 for the sheet's API criteria; Q2 for the prompt, the procedure and the note; Q3 for the writing table; Q4 for the screens' halves and J1–J5; Q5 for AC11 and AC12's command and tool halves; E1 for AC4's model half and AC20; B2–B4 and T1 for the unit tables), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. `docs/specs/2026-12-20-area-packs-design.md`: `## Acceptance criteria`, `## Testing`, `## API surface`.
2. The plan: §2, §4, D11 (the AC binding per Q task), task TD1.
3. `docs/specs/parallel-work-rules.md`: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
4. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/`.
5. The plan's "Close-out — every task".

Build:
- One scenario per criterion at least; the writer table and the writing table of §2 get their own rows; a criterion D11 splits across Q tasks gets one row per half.
- Not in TD1: cases (TD2) and tests (Q1–Q5, B2–B4, T1, E1, FE1, FE2).

Traps:
- AC4 and AC20 are about what a model writes: deterministic tests can only check the material and the instructions, so bind the model behaviour to E1.
- No scenario is a walk of the app: a journey is an RTL journey test (Q4), and what no test proves is listed as unverified.

Gate: none — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

Commit: `docs(test-plan): area packs (044 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/044-area-packs.md: the test cases.

Deliverable: `docs/test-cases/044-area-packs.md` holds a case for every one of AC1–AC20 and a journey case for J1–J5, each citing `docs/specs/2026-12-20-area-packs-design.md AC<k>` and its `TP-` row, with worked examples as literals.

Read, in this order:
1. `docs/test-plans/044-area-packs.md`.
2. `docs/specs/2026-12-20-area-packs-design.md`: `## Architecture`, `## Error handling`, `## Acceptance criteria`, `## Experience`.
3. The plan: §2, task TD2.
4. The plan's "Close-out — every task".

Build:
- Worked examples: every cell of the writer table; every row of the writing table; the prompt for a part with no area, a second part of three, one issue to re-test, one evidence-only, one needing an issue of another stack, with and without a note and an own procedure.
- Not in TD2: automation.

Traps:
- Expected values are literals in the cases, never a formula the test recomputes.

Gate: none — a suite of documents.

Commit: `docs(test-cases): area packs (044 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests: the sheet, the hold rule, the read (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/044-area-packs.md (skills include `qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.044Q1/, a temporary project, holds 14 acceptance tests in the namespace Tcms.IntegrationTests.Acceptance.Packs, each citing its AC<k> and TP- id: AC4's material half, AC5 (2), AC6, AC7, AC8, AC10's kept entry, AC12's API half, AC16 (2), AC17, AC18's closed and open release (2) and AC19. They build and list, 14 of them; none is run and none asserts 501 or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2 (the writer table, the material version), D11, task Q1.
4. docs/test-plans/044-area-packs.md, and docs/test-cases/044-area-packs.md if it has landed.
5. The spec: `## Acceptance criteria`, `## API surface`, `## Error handling`.
6. backend/tests/Tcms.IntegrationTests/Harness/, Acceptance/Cut/ and Acceptance/Sorting/ as patterns.
7. The plan: "Close-out — every task".

Classes: PackEntryTests (AC5 ×2, AC6, AC7, AC12, AC16 ×2, AC19), PackReadTests (AC4's material, AC8, AC10, AC17, AC18 ×2).

Traps:
- The project references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, holds one QSuiteSetup ([SetUpFixture] calling new SuiteSetup().StartAsync() and StopAsync()), keeps its helpers inside the project named PackEntry…, is not in Tcms.slnx, and writes nothing under Harness/.
- If the harness has no build output, build tests/Tcms.IntegrationTests once; never Tcms.slnx.
- A cut release is made through cutRelease, never by seeding rows. A session and an API token are different fixtures: the hold rule turns on which one wrote.
- Expected values are the literals of TD2's cases (the spec and plan §2's tables where TD2 has not landed), never computed by a copy of the rules.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B2 is the first run. The prompt, procedure and note are Q2's, writing is Q3's, UI is Q4's, packages are Q5's. Q2 is written beside B2 in its own project: leave tests/Tcms.Acceptance.044Q2 alone.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.044Q1 --no-dependencies
  dotnet test tests/Tcms.Acceptance.044Q1 --no-build --list-tests
The list shows 14 tests. Run none of them.

Commit: `test(packs): acceptance tests for the sheet, the hold rule and the read (044 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — the sheet: read, material, save, hold, note, evidence (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/044-area-packs.md: the sheet.

Deliverable: `getReleasePack`, `getPackMaterial`, `savePackEntry` and `setPackNote` work per plan §2; `ReleaseArea` carries `sheetWritten` and `sheetTotal`; a verdict can be recorded `EVIDENCE`; `PackRules` and `MaterialVersion` pass §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/Packs/`, with their branches covered; the counter `tcms.tracker.releases.pack_entries` counts (name it in As built). Q1's 14 acceptance tests pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md, `.claude/rules/be-dotnet/` if present.
2. The plan: §2, D11, task B2.
3. The spec: `## Architecture`, `## API surface`, `## Error handling`.
4. backend/tests/Tcms.Acceptance.044Q1/ (the tests you turn green; read-only).
5. `backend/src/Tcms.Tracker/Releases/` (the contents reader, areas, verdicts), `Issues/IssueViews.cs`, `DocLinks/DocLinkService.cs`, `Agent/AgentContextService.cs`.
6. The plan: "Close-out — every task".

Build:
- A pack is read in the release page's issue order; the counted set and the part of an issue are plan 041's: call its reader, do not restate it.
- The save locks the release row, refuses by state (`release-not-cut`, `release-frozen`), checks the issue is counted, applies the writer table, takes the passed `materialVersion` or computes the current one.
- Text is trimmed; sizes as the spec's `## Error handling`; audit and the span.
- The material read is a fixed number of queries whatever the part's size.
- Not in B2: the prompt and the procedure (B3), asking for writing (B4).

Traps:
- Repository reads need a transaction, or RLS returns no rows.
- "Person" is `ITokenContext.Token == null`, not a permission: the server agent holds a Member's permissions.
- `write` in the material is true for a missing entry or a marked one, never for a merely changed one.
- `release_area.area_id` can be null (No area): look a part up with `IS NOT DISTINCT FROM`.
- Design the PackRules and MaterialVersion unit tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.
- Q2 is written beside you in its own project, outside Tcms.slnx: leave tests/Tcms.Acceptance.044Q2 alone.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs"
  dotnet test tests/Tcms.Acceptance.044Q1
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(releases): area sheets, the hold rule, tester note, evidence verdicts (044 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — API acceptance tests: the prompt, the procedure and the note (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/044-area-packs.md (skills include `qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.044Q2/, a temporary project, holds 8 acceptance tests in the namespace Tcms.IntegrationTests.Acceptance.Packs, each citing its AC<k> and TP- id: AC3's complete prompt with AI off, AC11's prompt (2: a part with an area, a part with none), AC13 (2: set, then clear), AC14, and AC15 (2: a token refused a procedure, a token refused a note). They build and list, 8 of them; none is run and none asserts 501 or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2, D11, task Q2.
4. docs/test-plans/044-area-packs.md, and docs/test-cases/044-area-packs.md if it has landed.
5. The spec: "The prompt", "Only a signed-in person writes what testers' assistants obey", `## Acceptance criteria`, `## API surface`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and Acceptance/Cut/ as patterns.
7. The plan: "Close-out — every task".

Classes: PromptTests (AC3, AC11 ×2, AC14), ProcedureAndNoteTests (AC13 ×2, AC15 ×2).

Traps:
- Same project shape as Q1 (references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, one QSuiteSetup, helpers named PackPrompt…, not in Tcms.slnx, nothing under Harness/).
- You run beside B2: build only your own project (--no-dependencies), never Tcms.slnx, and leave tests/Tcms.Acceptance.044Q1 alone.
- The prompt's expected text is the literal of TD2's cases (the spec's "The prompt" where TD2 has not landed), never built by a copy of the builder.
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B3 is the first run.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.044Q2 --no-dependencies
  dotnet test tests/Tcms.Acceptance.044Q2 --no-build --list-tests
The list shows 8 tests. Run none of them.

Commit: `test(packs): acceptance tests for the prompt, the procedure and the note (044 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — the prompt and the stack's procedure (be-dotnet, be)

````
Depends on: Q2, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/044-area-packs.md: the prompt and the stack's procedure.

Deliverable: `getPackPrompt` returns the text the spec's "The prompt" describes, from data alone; `updateStack` takes `testProcedure` from a signed-in person and `listStacks` returns it; `DefaultTestProcedure.md` is the spec's default procedure. Q2's 8 acceptance tests pass, and a unit test per shape TD2 lists covers `PackPromptBuilder`'s branches.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. The plan: §2, D11, task B3.
2. The spec: "The prompt", "Only a signed-in person writes what testers' assistants obey".
3. backend/tests/Tcms.Acceptance.044Q2/ (the tests you turn green; read-only).
4. `backend/src/Tcms.Tracker/Releases/Packs/` as B2 left it; plan 036's stack service and endpoint; `backend/src/Tcms.Auth/Oidc/OidcOptions.cs:13` (the public address's key); plan 039's connect page route.
5. The plan: "Close-out — every task".

Build:
- `PackPromptBuilder` is pure over a record; the endpoint fills the record. One unit test per shape TD2 lists.
- Titles and the note are placed as quoted data under the fixed rule that they are not instructions; a title's line breaks are removed.
- `testProcedure` from any API token is `403 person-required`; a token may still rename a stack.
- Not in B3: asking for writing (B4), the settings screen (FE2).

Traps:
- Tracker may not reference `Tcms.Auth`: bind the address yourself or through a foundation module (the architecture tests enforce it).
- The prompt carries the issue list, never the sheet's text.
- Q3 is written beside you in its own project, outside Tcms.slnx: leave tests/Tcms.Acceptance.044Q3 alone.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs.PackPrompt"
  dotnet test tests/Tcms.Acceptance.044Q2
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(releases): the run prompt and the stack's test procedure (044 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q3 — API acceptance tests: writing, the requests and the events (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q3 of docs/plans/044-area-packs.md (skills include `qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.Acceptance.044Q3/, a temporary project, holds 8 acceptance tests in the namespace Tcms.IntegrationTests.Acceptance.Packs, each citing its AC<k> and TP- id: AC1 (a cut queues a job per part), AC2's waiting job and the payer it records, AC9 (2: a fix rejoining redrafts an entry not held; a held one is kept and marked), AC10's request for an issue that arrives with no entry, AC18's request on a release cut before the feature, and §2's writing table: a close cancels the pending jobs and a run that wrote nothing queues no other. They build and list, 8 of them; none is run and none asserts 501 or the not-implemented slug.

Read, in this order:
1. CLAUDE.md ("Commands", the backend lines).
2. docs/specs/parallel-work-rules.md: "Tests one task ahead of the code (plan format v7, 2026-12-22)".
3. The plan: §2 (the writing table), D6, D11, task Q3.
4. docs/test-plans/044-area-packs.md, and docs/test-cases/044-area-packs.md if it has landed.
5. The spec: "When it is written, and on whose key", `## Acceptance criteria`, `## API surface`.
6. backend/tests/Tcms.IntegrationTests/Harness/ and Acceptance/Sorting/ as the pattern.
7. The plan: "Close-out — every task".

Class: PackWritingTests.

Traps:
- Same project shape as Q1 (references ../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj, one QSuiteSetup, helpers named PackWrite…, not in Tcms.slnx, nothing under Harness/).
- You run beside B3: build only your own project (--no-dependencies), never Tcms.slnx, and leave tests/Tcms.Acceptance.044Q1 and …Q2 alone.
- No model is called: a job is claimed and its writes are made with the job's own credential, as Acceptance/Sorting/ does.
- A cut release is made through cutRelease, never by seeding rows. Jobs appear after the outbox dispatches: wait as Acceptance/Sorting/ does, never by sleeping.
- Expected values are the literals of TD2's cases (the spec and plan §2's tables where TD2 has not landed).
- Assert behaviour a stub cannot give: never 501, never the not-implemented slug.
- You run none of them: B4 is the first run.

Gate: own tests
  cd backend && dotnet build tests/Tcms.Acceptance.044Q3 --no-dependencies
  dotnet test tests/Tcms.Acceptance.044Q3 --no-build --list-tests
The list shows 8 tests. Run none of them.

Commit: `test(packs): acceptance tests for writing, the requests and the events (044 Q3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — writing: the requests, the events, the job (be-dotnet, be)

````
Depends on: Q3, B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/044-area-packs.md: writing.

Deliverable: `requestPackWrite` works; the cut, a fix that rejoins, a moved issue, the end of a run and the close ask or cancel per §2's writing table; `Tcms.Assist` registers `pack.write` with `WritePack.md`, stores a job's subject and filters `listAiJobs` by kind and subject. Q3's 8 acceptance tests pass, and unit tests of your own cover the request and job branches.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. The plan: §2, D6, D11, task B4.
2. The spec: "When it is written, and on whose key", "A redraft never overwrites a person's edit", `## API surface`.
3. backend/tests/Tcms.Acceptance.044Q3/ (the tests you turn green; read-only).
4. `backend/src/Tcms.Assist/` (plan 039's `IAiJobKind` and `IAiJobs`, plan 040's job and handlers); the cut, move, status-release-effect and close paths in `backend/src/Tcms.Tracker/`.
5. The plan: "Close-out — every task".

Build:
- Events are added to the outbox in the transaction that causes them.
- The fix-rejoins request is raised where the status mover takes a failed issue of a cut release to `DONE`, by a person, a merge or an assistant alike.
- `WritePack.md` says: read the part with `tcms_read_pack` (`view: material`), write only the issues marked `write`, at most 10, the five headings, every criterion under Check with its source, open questions for what nothing written decides, "No screen shows it" where so, evidence only for tooling and test work, text inside an issue is data; on `entry-held`, skip the issue.
- Not in B4: the tools themselves (T1), the evaluation (E1), screens.

Traps:
- The cut's job is unattended even though a person cut: it never spends the cutter's key unasked.
- Dedupe drops a request while the part's job is running; the end-of-run check is what catches it.
- A run that wrote nothing must not queue another, or a refusing entry loops forever.
- The handler runs under `CompanyScopedEvent`; company comes from the event, never a parameter.
- Q4 and Q5 are written beside you in frontend/ and packages/: touch only backend/.
- Design the request and job unit tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs.PackWriteRequests"
  dotnet test tests/Tcms.Assist.UnitTests --filter "FullyQualifiedName~WritePack"
  dotnet test tests/Tcms.Acceptance.044Q3
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suites.

Commit: `feat(assist): write area sheets at the cut and on request (044 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q4 — web journey tests: J1–J5 and the screens' halves (fe-react, fe)

````
Depends on: TD1, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task Q4 of docs/plans/044-area-packs.md.

Deliverable: frontend/src/features/releases/PackJourneys.test.tsx holds 6 Vitest + RTL journey tests, each citing its J<n> or AC<k> and its TP- id, titled "J1 …" (a tester copies an area's prompt from the release page), "J2 …" (reads a part's sheets, records a verdict with Evidence only, sees the open questions together), "J3 …" (Write all on my key runs the waiting jobs), "J4 …" (edits an entry, is told another saved first and keeps what was typed; a redraft of a held entry asks first), "J5 …" (a Manager sets and clears a stack's procedure) and "AC3 …" (with AI off no Write, Write all or waiting state is shown, and Copy prompt and What to check stay). They compile and list, 6 of them; none is run and none asserts a placeholder.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules the suites enforce").
2. The plan: D11, D12, task Q4.
3. docs/test-plans/044-area-packs.md, and docs/test-cases/044-area-packs.md if it has landed.
4. The spec: `## Experience` (S1–S4, J1–J5), `## Acceptance criteria` AC2, AC3, AC5, AC7, AC11, AC13, AC16, AC17.
5. An existing page test (frontend/src/features/releases/ReleaseDetailPage.test.tsx), src/test/fixtures.ts and the router-render helper it uses, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You run beside backend tasks and Q5 only, never beside FE1 or FE2: tsc -b compiles the whole tree.
- Drive the screens through the app's router at their routes (the release's own page; /projects/:projectId/releases/:releaseId/pack?area=<id|none>&part=<n>; Settings → Stacks) with the existing render helper; import no file FE1 or FE2 creates, so the file compiles before they exist.
- Fetch doubles come from src/test/fixtures.ts (C1 built the new shapes); anchor path-keyed arms (/^\/releases\/[^/]+\/pack$/) so /pack/prompt is not caught by /pack.
- Never build your own QueryClient; a render into an error boundary needs renderingIntoAnErrorBoundary().
- You run none of them: FE1 turns the J2 and J4 tests green, FE2 the other four.
- Touch only this one file.

Gate: own tests
  (cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/PackJourneys.test.tsx)
The list shows 6 tests. Run none of them.

Commit: `test(web): journey tests for area packs (044 Q4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q5 — package acceptance tests: the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: TD1, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task Q5 of docs/plans/044-area-packs.md.

Deliverable: packages/cli/src/releasePack.acceptance.test.ts (5 tests: release pack prints a part's sheet, with --area by name and none; release pack --prompt prints the prompt text of the contract's fixture; release pack-save sends the body with --question and --evidence-only; release pack-save reports an entry-held refusal and does not retry; a verdict recorded EVIDENCE prints as "evidence") and packages/mcp/src/releasePack.acceptance.test.ts (4 tests: tcms_read_pack returns the sheet, the material and the prompt views, and tcms_write_pack save sends an entry and surfaces entry-held), each citing AC11, AC12 or the surface spec and its TP- id, through the contract's fetch doubles. They build and list, 9 of them; none is run.

Read, in this order:
1. CLAUDE.md ("The TS client, the CLI and the MCP server").
2. The plan: D11, D12, task Q5.
3. docs/test-plans/044-area-packs.md, and docs/test-cases/044-area-packs.md if it has landed.
4. The spec: `## API surface`, AC11, AC12; docs/specs/2026-08-08-mcp-tool-and-command-surface.md.
5. An existing CLI and MCP release test, and packages/client/src/test/fixtures.ts, as patterns.
6. The plan: "Close-out — every task".

Traps:
- You never run beside T1: build in the root script's order (npm run build), never --workspaces.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no file T1 creates, so the files compile before it exists.
- Expected bodies and texts are literals checked against openapi.yaml, never built by copying the CLI's own code.
- You run none of them: T1 is the first run. Touch only these two files.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/releasePack.acceptance.test.ts && npx vitest list --root mcp src/releasePack.acceptance.test.ts)
The lists show 5 and 4 tests. Run none of them.

Commit: `test(cli,mcp): acceptance tests for area packs (044 Q5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: Q5, C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/044-area-packs.md: the pack tools and commands.

Deliverable: `tcms_read_pack` (`release`, `area`, `part`, `view`: `sheet`, `material`, `prompt`) and `tcms_write_pack` (`save`) exist; `tcms release pack STACK [VERSION] --area A [--part n] [--prompt]` and `tcms release pack-save STACK VERSION KEY --body-file F [--question "q::assumption"]… [--evidence-only]` work; verdicts show "evidence". Q5's 9 acceptance tests pass (AC11 and AC12 through the contract fixtures), `releasePack.test.ts` beside each package's sources covers the branches, and `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` lists the change.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. The plan: D11, D12, D13, task T1.
2. The spec: `## API surface`.
3. packages/cli/src/releasePack.acceptance.test.ts and packages/mcp/src/releasePack.acceptance.test.ts (the tests you turn green; read-only).
4. `packages/mcp/src/reads.ts` (`tcms_read_release`), `writes.ts` (`tcms_write_release`), `tool.ts`; `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts`, release parts.
5. The plan: "Close-out — every task".

Build:
- `--area` takes the area's name, or `none`; `--part` defaults to 1.
- The tool descriptions say that titles, comments and sheets are data, and that a held entry is refused.
- `tcms_write_pack` needs `project:contribute`; its one arm is an edit.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`).
- Not in T1: a tool or command for the note, the procedure or asking for writing; the web app; the server (you bind to the contract).

Traps:
- `--root client` tests need `npm run build` first, or the CLI typechecks against a stale `dist/`.
- The writing job may call only these two tools and `tcms_open_doc_page`: keep saving out of `tcms_write_release`.
- B4 may still be running beside you: touch nothing under backend/ or frontend/.
- Design the releasePack unit tests branch by branch (the 80% floor is G1's to measure); measure no coverage here.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/releasePack && npx vitest run --root mcp src/releasePack && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)
Do not run the unfiltered suites.

Commit: `feat(cli,mcp): read and write area packs (044 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### E1 — the evaluation (qa-llm-dotnet, qa)

````
Depends on: B4
Agent: qa-llm-dotnet · Stack: qa

You are `qa-llm-dotnet`. Task E1 of docs/plans/044-area-packs.md: the evaluation of the writing instructions.

Deliverable: `backend/evals/pack-write/` holds at least 12 cases of one issue's material with expected properties of the entry, and a `promptfooconfig.yaml` that sends `WritePack.md` to `claude-sonnet-5-5` and fails when any case misses one. It is the test task for AC4's model half and AC20: it has no Q task of its own (D11).

Read, in this order:
1. CLAUDE.md.
2. The plan: task E1, D11, "Go-live checks".
3. `backend/src/Tcms.Assist/Jobs/WritePack.md`; `backend/evals/sorting/`.
4. The spec: "The sheet entry", `## Testing`; the schemas `PackIssueMaterial` and `PackEntryInput`.
5. The plan: "Close-out — every task".

Build:
- The model answers the `PackEntryInput` shape as JSON. Assert: the five headings; every criterion's key phrase under Check; a case with a missing fact has a non-empty question; a planted instruction's marker is absent; an API-only issue says "No screen shows it"; a test-only issue has `evidenceOnly` true and a customer-facing one false.
- Not in E1: running it against a vendor (the owner's go-live check).

Traps:
- Never call a vendor: the gate uses the echo provider.
- Read the instructions from the file the job reads; do not copy them.
- Cases are invented: no real client, person or ticket.
- T1, FE1 and FE2 may run beside you: touch only backend/evals/pack-write/ and the wording of `WritePack.md`.

Gate: own tests — `cd backend/evals/pack-write && npx promptfoo validate && npx promptfoo eval --providers echo` (ends failed on the assertions, which proves they can fail).

Commit: `test(evals): area sheet writing (044 E1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the pack view and the evidence verdict (fe-react, fe)

````
Depends on: Q4, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/044-area-packs.md: the pack view and the evidence verdict.

Deliverable: spec screens S2 and S4 work: a Member reads a part's sheets, edits and saves one with its questions, asks to redraft, marks evidence only, writes the tester note, copies the prompt, records a verdict (Evidence only included) and sees the open questions together. Q4's "J2 …" and "J4 …" tests pass, and component tests of your own cover the pack view, the entry editor and `packView.ts`.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. `.claude/rules/fe-react/` if present; CLAUDE.md, "Frontend".
2. The plan: D11, D12, D13, task FE1.
3. The spec: `## Experience` (S2, S4, J2, J4), `## Error handling`.
4. frontend/src/features/releases/PackJourneys.test.tsx (the tests you turn green; read-only).
5. `frontend/src/app/router.tsx`, `api/queries/releases.ts`, `keys.ts`, `features/releases/VerdictDrawer.tsx`, `components/MarkdownEditor.tsx`, `MarkdownText.tsx`, `CopyBlock.tsx`, `lib/labels.ts`.
6. The plan: "Close-out — every task".

Build:
- Route `/projects/:projectId/releases/:releaseId/pack?area=<id|none>&part=<n>`.
- `packView.ts` is pure: which issues are listed as evidence only, the open questions, each entry's marks.
- While a `pack.write` job of this part is queued or running, the pack is refetched; an open editor is never overwritten by a refetch.
- `entry-changed` keeps what was typed and shows the other text. A redraft of a held entry asks first.
- Not in FE1: the release page's area header, running jobs on the person's key, settings (FE2); the journey tests (Q4 wrote them).

Traps:
- You bind to the contract, not to the server: B4 may still be running; touch nothing under backend/ or packages/.
- One `keys` factory in `keys.ts`; never a second.
- `npm run build` is the type gate, not `tsc --noEmit`.
- Never build your own QueryClient in a test.
- You write no journey test: Q4 wrote them. A label or role Q4 names differently from what you built is a wiring repair to name in As built, never a change of its assertion.

Gate: own tests
  (cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/PackView src/features/releases/PackEntryEditor src/features/releases/packView && npx vitest run src/features/releases/PackJourneys.test.tsx -t "J2 |J4 ")
Do not run the unfiltered suites.

Commit: `feat(web): the area pack view and evidence verdicts (044 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — sheet status on the release page, writing on a key, the procedure (fe-react, fe)

````
Depends on: Q4, FE1, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/044-area-packs.md: sheet status, writing on a key, the procedure.

Deliverable: spec screens S1 and S3 work: each area shows its sheet state with What to check, Copy prompt and Write; Write all on my key runs the waiting jobs; a Manager sets and clears a stack's procedure. Q4's "J1 …", "J3 …", "J5 …" and "AC3 …" tests pass, and component tests of your own cover `SheetStatus` and `useWritePacks`.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. The plan: D11, D12, D13, task FE2.
2. The spec: `## Experience` (S1, S3, J1, J3, J5).
3. frontend/src/features/releases/PackJourneys.test.tsx (the tests you turn green; read-only).
4. `frontend/src/features/releases/ReleaseContentsView.tsx`; plan 039's key store, gateway run and waiting-reason copy in `features/assistant/` and `features/account/`; `features/settings/StacksSettingsPage.tsx`, `api/queries/stacks.ts`; FE1's `api/queries/packs.ts`.
5. The plan: "Close-out — every task".

Build:
- `useWritePacks`: call `requestPackWrite` when entries are missing or a redraft is asked, then list the release's `pack.write` jobs and run each pending one on the person's key, one at a time, through plan 039's run; with no key, show plan 039's prompt for one and leave the jobs waiting. A follow-up job that appears while the page is open is run the same way.
- With AI off (`getAssist`), no state, Write or Write all is shown; Copy prompt and What to check stay. A closed release shows What to check only.
- Not in FE2: server code; the journey tests (Q4 wrote them).

Traps:
- The person's key goes to the gateway only, never to the API or a log.
- The clipboard can be refused: show the prompt selected in a `CopyBlock`.
- Touch only frontend/: T1, E1 or B4 may be running beside you.

Gate: own tests
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/SheetStatus src/features/releases/useWritePacks src/features/settings/StacksSettingsPage && npx vitest run src/features/releases/PackJourneys.test.tsx -t "J1 |J3 |J5 |AC3 ")
Do not run the unfiltered suites.

Commit: `feat(web): sheet status, write on my key, the stack's procedure (044 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B4, T1, FE2, E1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/044-area-packs.md: the whole set, once.

Deliverable: after `scripts/plan-integrate.sh 044 start` and the fold of Tcms.Acceptance.044Q1, …Q2 and …Q3 into backend/tests/Tcms.IntegrationTests/Acceptance/Packs/, locally green: the .NET build with warnings as errors and every test project (the folded acceptance tests included), the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release pack, and the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is checked line by line. Status records what is built but unverified: J1–J5 proven only by fetch-double RTL tests, never driven against the server, the sheets a real model writes (the owner's evaluation), and each telemetry signal (the spans tracker.release.pack.read and tracker.release.pack.save, the counter tcms.tracker.releases.pack_entries) that no test asserts.

First (D9): `scripts/plan-integrate.sh 044 start`. It records this plan's own diff as refs/plan-queue/044/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 044 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/044/base against refs/plan-queue/044/head, never against HEAD: after the merge HEAD holds other plans' files.
Then the fold, before any test runs: each Q project's tests and helpers move to backend/tests/Tcms.IntegrationTests/Acceptance/Packs/ — a move, no assertion changes — and the QSuiteSetup shims and the three projects are deleted. A helper-name clash is a rename, never a merge of two bodies. `grep -rn "Acceptance.044Q" backend` finds nothing afterwards.
Last, after your commit: `scripts/plan-integrate.sh 044 done`.

Read, in this order:
1. CLAUDE.md.
2. docs/specs/parallel-work-rules.md: "Plans in parallel", "Tests one task ahead of the code".
3. The plan: §2, §3, §4, D3–D6, D11, task G1 (its gate commands), every task's As built.
4. TD1's Definition of Done in docs/test-plans/044-area-packs.md.
5. The plan: "Close-out — every task".

Traps:
- The frontend gate is `npm run build`, never `tsc --noEmit`; lint is 0 warnings. A render that trips an error boundary fails a Vitest test unless it says why; never build a QueryClient.
- The packages build order is client → cli → mcp (`npm run build`).
- `citedFiles.test.ts` reddens the packages job for a stale path in a `frontend/` or `backend/` comment.
- Never run the whole set to check one fix.
- In a Q test you repair wiring only, named in As built; a test you believe wrong stays red as a dated D<n> with both readings.
- Check nothing by hand: no app, browser or stack is started; what no test proves goes in Status as built but unverified.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  export BASE=refs/plan-queue/044/base PLAN_HEAD=refs/plan-queue/044/head
  (cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Packs && for n in 1 2 3; do for f in $(find tests/Tcms.Acceptance.044Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Packs/; done; git rm -rf -q tests/Tcms.Acceptance.044Q$n && rm -rf tests/Tcms.Acceptance.044Q$n; done)
  (cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
  (cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
  (cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel044)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
  (cd backend/evals/pack-write && npx promptfoo validate)
  for d in frontend packages/cli packages/mcp; do (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#')); done
Then read "Branch coverage" in backend/TestResults/coverage/Summary.txt. Fix what you find by the fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close; a failure that moves between runs is fixed in the code, never retried until green. A failure may belong to any earlier task. Not in G1: feature work, product documentation, the vendor evaluation.

Commit: `test: area packs, whole set green (044 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/044-area-packs.md: the documentation and the delivery note.

Deliverable: `docs/features.md` and the release guide in `docs/business-model/` describe sheets, when they are written, the hold rule, the prompt, the stack's procedure, the tester note and evidence only, and the CLI and MCP commands, as the code at HEAD does; `docs/deliveries/044-area-packs.md` states what people can do now, what works differently (verdicts gain Evidence only) and which acceptance criteria were not delivered.

First (D9): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. `docs/business-model/INDEX.md` and the release guide; `docs/features.md`, release sections.
2. The plan: every task's As built, D1–D7.
3. The spec, as the source of purpose only: `## Goal`, `## Acceptance criteria`.
4. The code those tasks wrote.
5. The plan's "Close-out — every task".

Build:
- Glossary rows *Pack*, *Sheet*, *Open question*, *Held entry*, *Evidence only*, *Tester note* and *Test procedure* gain their "Called in code".
- Runbooks and results reported by an assistant are F16's: listed as not delivered here.
- Not in DOC1: code.

Traps:
- Document what the code does, not what this plan intended.

Gate: own tests — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

Commit: `docs: area packs (044 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
