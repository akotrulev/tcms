# 044 — Area packs: what to check and a run prompt — plan (2026-12-20)

**Goal:** When a release is cut, each of its areas gets a sheet of what to check per issue, written by an AI
job, by a person or by the tester's assistant, and a prompt that sets that assistant to work on the area.
Spec: `docs/specs/2026-12-20-area-packs-design.md` (system plan 024, F11).

**Status:** Nothing built. **Runs after plan 043** (D8): Plan Queue starts it when that plan merges, beside plan 050. Next after that:
C1. Every acceptance test is unwritten. The only metered work is the evaluation and one real run, both the
owner's (`## Go-live checks`).

**Runs after:** 043

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC20. UI journeys J1–J5 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser e2e
suite (D3).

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
| B2 | `Releases/Packs/` except the prompt and requests; `Releases/TestVerdictService.cs` (`EVIDENCE`), `ReleaseContentsReader.cs` (written counts); `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/Packs/` |
| B3 | `Releases/Packs/PackPromptBuilder.cs`, `DefaultTestProcedure.md`, `PackEndpoints.cs`; the stack service and endpoint of plan 036 (`testProcedure`); unit tests |
| B4 | `Releases/Packs/PackWriteRequests.cs`, `PackEndpoints.cs`; the cut, move, status-release-effect and close paths that raise the events; `Tcms.Assist/Jobs/WritePackJob.cs`, `WritePack.md`, `AiJobs` enqueue and list; `tests/Tcms.Assist.UnitTests/` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| E1 | `backend/evals/pack-write/`, `Tcms.Assist/Jobs/WritePack.md` (wording only) |
| FE1 | `api/queries/packs.ts` (new), `keys.ts`, `index.ts`; `features/releases/PackView.tsx`, `PackEntryCard.tsx`, `PackEntryEditor.tsx`, `packView.ts` (new), `VerdictDrawer.tsx`; `src/app/router.tsx`; `lib/labels.ts` |
| FE2 | `features/releases/ReleaseContentsView.tsx`, `SheetStatus.tsx` (new), `useWritePacks.ts` (new); `features/settings/StacksSettingsPage.tsx`; `api/queries/stacks.ts` |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*PackRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the schema is new, the six operations answer `501` and the new
response members are empty. After B2 sheets can be written and read through the API. After B3 the prompt
works. After B4 the server agent writes sheets. No screen changes until FE1.

## Decisions

**D1 — Plans 036–043 are prerequisites.** This feature writes on the cut, the verdicts and the AI jobs they
build. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 043 is not built` when
`backend/db/migrations/V*__release_testing.sql` is missing. Cost: the queue runs them first.

**D2 — Migration `V29`, additive.** `V28` is plan 043's. Cost: none.

**D3 — No browser e2e suite; J1–J5 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.** The
repository has no Playwright harness. Cost: none beyond the walk.

**D4 — The gate task is `be-dotnet`'s.** The job loop and the hold rules are what can go worst wrong. Cost:
a front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** A task that finds no `backend/src/` is on the wrong base and stops.

**D6 — Tracker and Assist stay leaf modules.** Every request and every end of a run crosses by outbox event;
Assist never reads the entry table. Cost: a follow-up run is queued one outbox dispatch later.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 043 (2026-12-21).** D1 stands: sheets carry 043's verdicts and test states; 039, 040 and 041 are merged before 043. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 044 start`: it records this plan's own diff as `refs/plan-queue/044/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 044 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 044 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove. Cost: none.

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
its executor (Q1 for the API-observable ones; B2 for the hold and staleness tables; B3 for the prompt's
shapes; B4 for the writing table; T1 for AC11 and AC12's command and tool halves; E1 for AC4 and AC20; FE1,
FE2 and G1's walk for J1–J5), the harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k.
Plan §2, §4 6k. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/`
~9k. Plan created 4k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the
check.

- One scenario per criterion at least; the writer table and the writing table of §2 get their own rows.
- **Not in TD1:** cases (TD2) and tests (Q1, B2–B4, T1, E1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/044-area-packs.md` holds a case for every one of AC1–AC20 and a journey case
for J1–J5, each citing `docs/specs/2026-12-20-area-packs-design.md AC<k>` and its `TP-` row, with worked
examples as literals.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~7k; spec `## Architecture`, `## Error handling`,
`## Acceptance criteria`, `## Experience` ~16k; suite 9k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Worked examples: every cell of the writer table; every row of the writing table; the prompt for a part with
  no area, a second part of three, one issue to re-test, one evidence-only, one needing an issue of another
  stack, with and without a note and an own procedure.
- **Not in TD2:** automation.

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Packs/` holds acceptance tests for AC1–AC3,
AC5–AC19 and the material half of AC4, each citing its `AC<k>` and `TP-` id, each red for its recorded
reason (`501`, an empty value, a job never queued, or a refusal not yet made).
**Depends on:** TD2 (the worked examples), B1 (the stubs, the schema).
**Budget:** ~155k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows and TD2's examples 13k; spec
`## Acceptance criteria`, `## API surface` 11k; plan §2 6k. Harness, `Acceptance/Cut/`, `Acceptance/Sorting/`
as patterns ~22k. Five classes and a fixture 22k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs."`;
every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a
wrong path is a wiring defect to fix here.

- Classes: `PackEntryTests` (AC5–AC7, AC12, AC16, AC19), `PackReadTests` (AC4's material, AC8, AC10, AC17,
  AC18), `PromptTests` (AC3, AC11, AC14), `ProcedureAndNoteTests` (AC13, AC15), `PackWritingTests` (AC1, AC2,
  AC9).
- No model is called: a job is claimed and its writes are made with the job's own credential, as
  `Acceptance/Sorting/` does.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), the rules' unit tables (B2–B4), fixing anything.

### B2 — the sheet: read, material, save, hold, note, evidence

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getReleasePack`, `getPackMaterial`, `savePackEntry` and `setPackNote` work per plan §2;
`ReleaseArea` carries `sheetWritten` and `sheetTotal`; a verdict can be recorded `EVIDENCE`; `PackRules` and
`MaterialVersion` pass §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/Packs/`; the counter
`tcms.tracker.releases.pack_entries` counts. Q1's `PackEntryTests` and `PackReadTests` are green except the
cases that need a queued job.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec
`## Architecture`, `## API surface`, `## Error handling` 11k. `ReleaseContentsReader.cs`, `IssueViews.cs`,
`DocLinkService.cs`, `AgentContextService.cs`, `TestVerdictService.cs`, `ReleaseAreaService.cs` ~32k; Q1's two
classes ~9k. Five files created 16k, changes 5k, tests 6k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs.PackEntry|FullyQualifiedName~.Acceptance.Packs.PackRead"`,
`dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it created or changed.

- A pack is read in the release page's issue order; the counted set and the part of an issue are plan 041's —
  call its reader, do not restate it.
- The save locks the release row, refuses by state (`release-not-cut`, `release-frozen`), checks the issue
  is counted, applies the writer table, takes the passed `materialVersion` or computes the current one.
- Text is trimmed; sizes as the spec's `## Error handling`; audit and the span.
- The material read is a fixed number of queries whatever the part's size.
- **Not in B2:** the prompt and the procedure (B3), asking for writing (B4).

### B3 — the prompt and the stack's procedure

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getPackPrompt` returns the text the spec's "The prompt" describes, from data alone;
`updateStack` takes `testProcedure` from a signed-in person and `listStacks` returns it;
`DefaultTestProcedure.md` is the spec's default procedure. Q1's `PromptTests` and `ProcedureAndNoteTests`
are green (B2's two classes keep the same result: only their queued-job cases are red).
**Depends on:** B2 (the pack it lists; same files), B1 (same solution).
**Budget:** ~100k. Floor 25k; skill `be-dotnet` 8k. Spec "The prompt", "Only a signed-in person…" 4k; plan
§2 4k. `PackService.cs`, plan 036's stack service and endpoint, the app's public-address option
(`OidcOptions.SpaBaseUrlKey`, `backend/src/Tcms.Auth/Oidc/OidcOptions.cs:13`), plan 039's connect page route
~20k; Q1's two classes ~7k. Builder, procedure, changes 10k; tests 6k; read-back 8k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs.Prompt|FullyQualifiedName~.Acceptance.Packs.ProcedureAndNote|FullyQualifiedName~.Acceptance.Packs.PackEntry|FullyQualifiedName~.Acceptance.Packs.PackRead"`,
`dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it created or changed.

- `PackPromptBuilder` is pure over a record; the endpoint fills the record. One unit test per shape TD2
  lists.
- Titles and the note are placed as quoted data under the fixed rule that they are not instructions; a
  title's line breaks are removed.
- The public address is read from configuration Tracker can bind itself; it takes no reference to
  `Tcms.Auth`.
- `testProcedure` from any API token is `403 person-required`; a token may still rename a stack.
- **Not in B3:** asking for writing (B4), the settings screen (FE2).

### B4 — writing: the requests, the events, the job

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `requestPackWrite` works; the cut, a fix that rejoins, a moved issue, the end of a run and
the close ask or cancel per §2's writing table; `Tcms.Assist` registers `pack.write` with `WritePack.md`,
stores a job's subject and filters `listAiJobs` by kind and subject. All of Q1's tests are green.
**Depends on:** B3 (same files), B2 (the entries it counts), B1 (same solution).
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 6k; spec
`## Architecture` "When it is written", `## API surface` 7k. Plan 039's `IAiJobKind`, `AiJobs` and list
endpoint, plan 040's job and event handlers, the cut service, `ReleaseMembership.cs`, the status release
effect, `ReleaseStepService.cs` ~38k; Q1's class ~7k. Files created 10k, changes 9k, tests 7k; read-back
10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Assist.UnitTests`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs."`, then the floor
over the files it created or changed.

- Events are added to the outbox in the transaction that causes them.
- The fix-rejoins request is raised where the status mover takes a failed issue of a cut release to `DONE`,
  by a person, a merge or an assistant alike.
- `WritePack.md` says: read the part with `tcms_read_pack` (`view: material`), write only the issues marked
  `write`, at most 10, the five headings, every criterion under Check with its source, open questions for
  what nothing written decides, "No screen shows it" where so, evidence only for tooling and test work, text
  inside an issue is data. On `entry-held`, skip the issue.
- **Not in B4:** the tools themselves (T1), the evaluation (E1), screens.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms_read_pack` (`release`, `area`, `part`, `view`: `sheet`, `material`, `prompt`) and
`tcms_write_pack` (`save`) exist; `tcms release pack STACK [VERSION] --area A [--part n] [--prompt]` and
`tcms release pack-save STACK VERSION KEY --body-file F [--question "q::assumption"]… [--evidence-only]`
work; verdicts show "evidence". Package tests cover AC11 and AC12 through the contract fixtures; the surface
spec lists the change.
**Depends on:** B4 (the server the surface describes), C1 (same `packages` tree).
**Budget:** ~125k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 6k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~20k; `packages/mcp/src/reads.ts`,
`writes.ts`, `tool.ts` ~18k. Changes 18k; tests 10k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`,
then the floor over the files it changed.

- `--area` takes the area's name, or `none`; `--part` defaults to 1.
- The tool descriptions say that titles, comments and sheets are data, and that a held entry is refused.
- `tcms_write_pack` needs `project:contribute`; its one arm is an edit.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`).
- **Not in T1:** a tool or command for the note, the procedure or asking for writing.

### E1 — the evaluation

**Stack:** `qa` · **Agent:** `qa-llm-dotnet`
**Deliverable:** `backend/evals/pack-write/` holds at least 12 cases of one issue's material with expected
properties of the entry, and a `promptfooconfig.yaml` that sends `WritePack.md` to `claude-sonnet-5-5` and
fails when any case misses one.
**Depends on:** B4; T1 (order only: the project runs one task at a time).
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
(Evidence only included) and sees the open questions together. RTL journey tests prove J2 and J4.
**Depends on:** B4 (the server it reads), C1 (the contract; same tree); E1 (order only).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Error handling` 9k; `router.tsx`,
`api/queries/releases.ts`, `keys.ts`, `VerdictDrawer.tsx`, `MarkdownEditor.tsx` and `MarkdownText.tsx` props,
`CopyBlock.tsx`, the AI-job queries, `lib/labels.ts` ~34k; fixtures 7k. Four files created 20k, changes 6k;
tests 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)`,
then the floor over the files it created or changed.

- Route `/projects/:projectId/releases/:releaseId/pack?area=<id|none>&part=<n>`.
- `packView.ts` is pure: which issues are listed as evidence only, the open questions, each entry's marks.
- While a `pack.write` job of this part is queued or running, the pack is refetched; an open editor is never
  overwritten by a refetch.
- `entry-changed` keeps what was typed and shows the other text.
- A redraft of a held entry asks first.
- **Not in FE1:** the release page's area header, running jobs on the person's key, settings (FE2).

### FE2 — sheet status on the release page, writing on a key, the procedure

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S1 and S3 work: each area shows its sheet state with What to check, Copy prompt
and Write; **Write all on my key** runs the waiting jobs; a Manager sets and clears a stack's procedure. RTL
journey tests prove J1, J3 and J5.
**Depends on:** FE1 (queries and the view; same tree), C1 (same tree).
**Budget:** ~135k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 6k; `ReleaseContentsView.tsx`, plan
039's key store, gateway run and waiting-reason copy, `StacksSettingsPage.tsx`, `api/queries/stacks.ts` ~34k;
fixtures 6k. Two files created 9k, changes 9k; tests 14k; read-back 9k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/settings)`,
then the floor over the files it and FE1 changed.

- `useWritePacks`: call `requestPackWrite` when entries are missing or a redraft is asked, then list the
  release's `pack.write` jobs and run each pending one on the person's key, one at a time, through plan 039's
  run; with no key, show plan 039's prompt for one and leave the jobs waiting. A follow-up job that appears
  while the page is open is run the same way.
- With AI off (`getAssist`), no state, Write or Write all is shown; Copy prompt and What to check stay.
- A closed release shows What to check only.
- **Not in FE2:** server code.

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally these are green: the .NET solution's build with warnings as errors and every test
project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and
release pack, and the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each
stack. The telemetry smoke finds the two spans and the counter. TD1's Definition of Done is checked line by
line. J1–J5 are walked on the local stack, or listed as unverified in `Status:`.
**Depends on:** FE2, T1, E1.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §2, §4, D3–D6 8k; TD1's
Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12) 36k; fixes ~25k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/044/base PLAN_HEAD=refs/plan-queue/044/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel044)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd backend/evals/pack-write && npx promptfoo validate)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed;
hold the floor to this plan's files (§3). Then read "Branch coverage" in
`backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the local stack up,
`tests/Tcms.IntegrationTests` filtered to `.Acceptance.Packs.` with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`, and confirm the spans
`tracker.release.pack.read`, `tracker.release.pack.save` and the counter
`tcms.tracker.releases.pack_entries`. The fix loop: reproduce each failure with the narrowest filter, fix it
there, rerun only what failed, then the whole set once to close. A Q1 test you believe wrong stays red as a
dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, cut a release,
  then J1–J5 with AI off as a Member and a Manager; with AI on only if a key is at hand, else list it as
  unverified.
- **Not in G1:** feature work, product documentation (DOC1), the vendor evaluation.
- **First (D9):** `scripts/plan-integrate.sh 044 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/044/base` against `refs/plan-queue/044/head`. `scripts/plan-integrate.sh 044 lock` before the walk and the telemetry smoke, the only steps on fixed ports. **Last:** `scripts/plan-integrate.sh 044 done`, also before stopping BLOCKED.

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

Run them in order, one session each; each block is complete on its own. TD1 and TD2 run beside C1 and B1 (D10); every other task waits for the one above it. Every gate runs locally. No task calls a model vendor.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~100k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~115k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD2, B1 | — | ~155k |
| B2 | `be` | `be-dotnet` | Q1, B1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B1, B2 | — | ~100k |
| B4 | `be` | `be-dotnet` | B1, B2, B3 | — | ~145k |
| T1 | `ts` | `tooling-engineer` | C1, B4 | — | ~125k |
| E1 | `qa` | `qa-llm-dotnet` | B4, T1 | — | ~95k |
| FE1 | `fe` | `fe-react` | C1, B4, E1 | — | ~150k |
| FE2 | `fe` | `fe-react` | C1, FE1 | — | ~135k |
| G1 | `be` | `be-dotnet` | FE2, T1, E1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

Every task is live.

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

Deliverable: `docs/test-plans/044-area-packs.md` has a `TP-` scenario for each of AC1–AC20, each bound to its executor (Q1 for the API-observable ones; B2 for the hold and staleness tables; B3 for the prompt's shapes; B4 for the writing table; T1 for AC11 and AC12's command and tool halves; E1 for AC4 and AC20; FE1, FE2 and G1's walk for J1–J5), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. `docs/specs/2026-12-20-area-packs-design.md`: `## Acceptance criteria`, `## Testing`, `## API surface`.
2. The plan: §2, §4, task TD1.
3. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/`.
4. The plan's "Close-out — every task".

Build:
- One scenario per criterion at least; the writer table and the writing table of §2 get their own rows.
- Not in TD1: cases (TD2) and tests (Q1, B2–B4, T1, E1, FE1, FE2).

Traps:
- AC4 and AC20 are about what a model writes: deterministic tests can only check the material and the instructions, so bind the behaviour to E1.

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

### Q1 — API acceptance tests (qa-api-dotnet, qa)

````
Depends on: TD2, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/044-area-packs.md: API acceptance tests.

Deliverable: `backend/tests/Tcms.IntegrationTests/Acceptance/Packs/` holds acceptance tests for AC1–AC3, AC5–AC19 and the material half of AC4, each citing its `AC<k>` and `TP-` id, each red for its recorded reason (`501`, an empty value, a job never queued, or a refusal not yet made).

Read, in this order:
1. `docs/test-plans/044-area-packs.md`, `docs/test-cases/044-area-packs.md`.
2. `docs/specs/2026-12-20-area-packs-design.md`: `## Acceptance criteria`, `## API surface`.
3. The plan: §2, task Q1.
4. `backend/tests/Tcms.IntegrationTests/Harness/`, `Acceptance/Cut/`, `Acceptance/Sorting/`.
5. The plan's "Close-out — every task".

Build:
- Classes: `PackEntryTests` (AC5–AC7, AC12, AC16, AC19), `PackReadTests` (AC4's material, AC8, AC10, AC17, AC18), `PromptTests` (AC3, AC11, AC14), `ProcedureAndNoteTests` (AC13, AC15), `PackWritingTests` (AC1, AC2, AC9).
- No model is called: a job is claimed and its writes are made with the job's own credential, as `Acceptance/Sorting/` does.
- Read-only from here: every later task but G1 treats these tests as the spec.
- Not in Q1: UI tests (FE1, FE2), package tests (T1), the rules' unit tables (B2–B4), fixing anything.

Traps:
- A cut release is made through `cutRelease`, never by seeding rows.
- A session and an API token are different fixtures: the hold rule turns on which one wrote.
- Jobs appear after the outbox dispatches: wait as `Acceptance/Sorting/` does, never by sleeping.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs."`; every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a wrong path is a wiring defect to fix here.

Commit: `test: API acceptance for area packs (044 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — the sheet: read, material, save, hold, note, evidence (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/044-area-packs.md: the sheet.

Deliverable: `getReleasePack`, `getPackMaterial`, `savePackEntry` and `setPackNote` work per plan §2; `ReleaseArea` carries `sheetWritten` and `sheetTotal`; a verdict can be recorded `EVIDENCE`; `PackRules` and `MaterialVersion` pass §2's tables in `tests/Tcms.Tracker.UnitTests/Releases/Packs/`; the counter `tcms.tracker.releases.pack_entries` counts. Q1's `PackEntryTests` and `PackReadTests` are green except the cases that need a queued job.

Read, in this order:
1. `CLAUDE.md`, `.claude/rules/be-dotnet/` if present.
2. `docs/specs/2026-12-20-area-packs-design.md`: `## Architecture`, `## API surface`, `## Error handling`.
3. The plan: §2, task B2.
4. `backend/src/Tcms.Tracker/Releases/` (the contents reader, areas, verdicts), `Issues/IssueViews.cs`, `DocLinks/DocLinkService.cs`, `Agent/AgentContextService.cs`.
5. Q1's `PackEntryTests`, `PackReadTests`.
6. The plan's "Close-out — every task".

Build:
- A pack is read in the release page's issue order; the counted set and the part of an issue are plan 041's: call its reader, do not restate it.
- The save locks the release row, refuses by state (`release-not-cut`, `release-frozen`), checks the issue is counted, applies the writer table, takes the passed `materialVersion` or computes the current one.
- Text is trimmed; sizes as the spec's `## Error handling`; audit and the span.
- The material read is a fixed number of queries whatever the part's size.
- Not in B2: the prompt and the procedure (B3), asking for writing (B4).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Repository reads need a transaction, or RLS returns no rows.
- "Person" is `ITokenContext.Token == null`, not a permission: the server agent holds a Member's permissions.
- `write` in the material is true for a missing entry or a marked one, never for a merely changed one.
- `release_area.area_id` can be null (No area): look a part up with `IS NOT DISTINCT FROM`.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs.PackEntry|FullyQualifiedName~.Acceptance.Packs.PackRead"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it created or changed.

Commit: `feat(releases): area sheets, the hold rule, tester note, evidence verdicts (044 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — the prompt and the stack's procedure (be-dotnet, be)

````
Depends on: B1, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/044-area-packs.md: the prompt and the stack's procedure.

Deliverable: `getPackPrompt` returns the text the spec's "The prompt" describes, from data alone; `updateStack` takes `testProcedure` from a signed-in person and `listStacks` returns it; `DefaultTestProcedure.md` is the spec's default procedure. Q1's `PromptTests` and `ProcedureAndNoteTests` are green.

Read, in this order:
1. `docs/specs/2026-12-20-area-packs-design.md`: "The prompt", "Only a signed-in person writes what testers' assistants obey".
2. The plan: §2, task B3.
3. `backend/src/Tcms.Tracker/Releases/Packs/` as B2 left it; plan 036's stack service and endpoint; `backend/src/Tcms.Auth/Oidc/OidcOptions.cs:13` (the public address's key); plan 039's connect page route.
4. Q1's `PromptTests`, `ProcedureAndNoteTests`.
5. The plan's "Close-out — every task".

Build:
- `PackPromptBuilder` is pure over a record; the endpoint fills the record. One unit test per shape TD2 lists.
- Titles and the note are placed as quoted data under the fixed rule that they are not instructions; a title's line breaks are removed.
- `testProcedure` from any API token is `403 person-required`; a token may still rename a stack.
- Not in B3: asking for writing (B4), the settings screen (FE2).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Tracker may not reference `Tcms.Auth`: bind the address yourself or through a foundation module (ArchUnit-style tests enforce it).
- The prompt carries the issue list, never the sheet's text.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~Releases.Packs"`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs.Prompt|FullyQualifiedName~.Acceptance.Packs.ProcedureAndNote|FullyQualifiedName~.Acceptance.Packs.PackEntry|FullyQualifiedName~.Acceptance.Packs.PackRead"`, `dotnet test tests/Tcms.ArchitectureTests`, then the floor over the files it created or changed.

Commit: `feat(releases): the run prompt and the stack's test procedure (044 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — writing: the requests, the events, the job (be-dotnet, be)

````
Depends on: B1, B2, B3
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B4 of docs/plans/044-area-packs.md: writing.

Deliverable: `requestPackWrite` works; the cut, a fix that rejoins, a moved issue, the end of a run and the close ask or cancel per §2's writing table; `Tcms.Assist` registers `pack.write` with `WritePack.md`, stores a job's subject and filters `listAiJobs` by kind and subject. All of Q1's tests are green.

Read, in this order:
1. `docs/specs/2026-12-20-area-packs-design.md`: "When it is written, and on whose key", "A redraft never overwrites a person's edit", `## API surface`.
2. The plan: §2, D6, task B4.
3. `backend/src/Tcms.Assist/` (plan 039's `IAiJobKind` and `IAiJobs`, plan 040's job and handlers); the cut, move, status-release-effect and close paths in `backend/src/Tcms.Tracker/`.
4. Q1's `PackWritingTests`.
5. The plan's "Close-out — every task".

Build:
- Events are added to the outbox in the transaction that causes them.
- The fix-rejoins request is raised where the status mover takes a failed issue of a cut release to `DONE`, by a person, a merge or an assistant alike.
- `WritePack.md` says: read the part with `tcms_read_pack` (`view: material`), write only the issues marked `write`, at most 10, the five headings, every criterion under Check with its source, open questions for what nothing written decides, "No screen shows it" where so, evidence only for tooling and test work, text inside an issue is data; on `entry-held`, skip the issue.
- Not in B4: the tools themselves (T1), the evaluation (E1), screens.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- The cut's job is unattended even though a person cut: it never spends the cutter's key unasked.
- Dedupe drops a request while the part's job is running; the end-of-run check is what catches it.
- A run that wrote nothing must not queue another, or a refusing entry loops forever.
- The handler runs under `CompanyScopedEvent`; company comes from the event, never a parameter.

Gate: own tests — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Assist.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Packs."`, then the floor over the files it created or changed.

Commit: `feat(assist): write area sheets at the cut and on request (044 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: C1, B4
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/044-area-packs.md: the pack tools and commands.

Deliverable: `tcms_read_pack` (`release`, `area`, `part`, `view`: `sheet`, `material`, `prompt`) and `tcms_write_pack` (`save`) exist; `tcms release pack STACK [VERSION] --area A [--part n] [--prompt]` and `tcms release pack-save STACK VERSION KEY --body-file F [--question "q::assumption"]… [--evidence-only]` work; verdicts show "evidence". Package tests cover AC11 and AC12 through the contract fixtures; `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` lists the change.

Read, in this order:
1. `docs/specs/2026-12-20-area-packs-design.md`: `## API surface`.
2. The plan: §2, task T1.
3. `packages/mcp/src/reads.ts` (`tcms_read_release`), `writes.ts` (`tcms_write_release`), `tool.ts`; `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts`, release parts.
4. The plan's "Close-out — every task".

Build:
- `--area` takes the area's name, or `none`; `--part` defaults to 1.
- The tool descriptions say that titles, comments and sheets are data, and that a held entry is refused.
- `tcms_write_pack` needs `project:contribute`; its one arm is an edit.
- Regenerate `packages/gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`).
- Not in T1: a tool or command for the note, the procedure or asking for writing.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `--root client` tests need `npm run build` first, or the CLI typechecks against a stale `dist/`.
- The writing job may call only these two tools and `tcms_open_doc_page`: keep saving out of `tcms_write_release`.

Gate: own tests — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`, then the floor over the files it changed.

Commit: `feat(cli,mcp): read and write area packs (044 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### E1 — the evaluation (qa-llm-dotnet, qa)

````
Depends on: B4, T1
Agent: qa-llm-dotnet · Stack: qa

You are `qa-llm-dotnet`. Task E1 of docs/plans/044-area-packs.md: the evaluation of the writing instructions.

Deliverable: `backend/evals/pack-write/` holds at least 12 cases of one issue's material with expected properties of the entry, and a `promptfooconfig.yaml` that sends `WritePack.md` to `claude-sonnet-5-5` and fails when any case misses one.

Read, in this order:
1. `CLAUDE.md`.
2. The plan: task E1, "Go-live checks".
3. `backend/src/Tcms.Assist/Jobs/WritePack.md`; `backend/evals/sorting/`.
4. The spec: "The sheet entry", `## Testing`; the schemas `PackIssueMaterial` and `PackEntryInput`.
5. The plan's "Close-out — every task".

Build:
- The model answers the `PackEntryInput` shape as JSON. Assert: the five headings; every criterion's key phrase under Check; a case with a missing fact has a non-empty question; a planted instruction's marker is absent; an API-only issue says "No screen shows it"; a test-only issue has `evidenceOnly` true and a customer-facing one false.
- Not in E1: running it against a vendor (the owner's go-live check).

Traps:
- Never call a vendor: the gate uses the echo provider.
- Read the instructions from the file the job reads; do not copy them.
- Cases are invented: no real client, person or ticket.

Gate: own tests — `cd backend/evals/pack-write && npx promptfoo validate && npx promptfoo eval --providers echo` (ends failed on the assertions, which proves they can fail).

Commit: `test(evals): area sheet writing (044 E1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the pack view and the evidence verdict (fe-react, fe)

````
Depends on: C1, B4, E1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/044-area-packs.md: the pack view and the evidence verdict.

Deliverable: spec screens S2 and S4 work: a Member reads a part's sheets, edits and saves one with its questions, asks to redraft, marks evidence only, writes the tester note, copies the prompt, records a verdict (Evidence only included) and sees the open questions together. RTL journey tests prove J2 and J4.

Read, in this order:
1. `.claude/rules/fe-react/` if present; `CLAUDE.md`, "Frontend".
2. `docs/specs/2026-12-20-area-packs-design.md`: `## Experience`, `## Error handling`.
3. The plan: §2, task FE1.
4. `frontend/src/app/router.tsx`, `api/queries/releases.ts`, `keys.ts`, `features/releases/VerdictDrawer.tsx`, `components/MarkdownEditor.tsx`, `MarkdownText.tsx`, `CopyBlock.tsx`, `lib/labels.ts`.
5. The plan's "Close-out — every task".

Build:
- Route `/projects/:projectId/releases/:releaseId/pack?area=<id|none>&part=<n>`.
- `packView.ts` is pure: which issues are listed as evidence only, the open questions, each entry's marks.
- While a `pack.write` job of this part is queued or running, the pack is refetched; an open editor is never overwritten by a refetch.
- `entry-changed` keeps what was typed and shows the other text. A redraft of a held entry asks first.
- Not in FE1: the release page's area header, running jobs on the person's key, settings (FE2).

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- One `keys` factory in `keys.ts`; never a second.
- `npm run build` is the type gate, not `tsc --noEmit`.
- Anchor path-keyed fetch mocks so `/pack/prompt` is not caught by `/pack`.

Gate: own tests — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)`, then the floor over the files it created or changed.

Commit: `feat(web): the area pack view and evidence verdicts (044 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — sheet status on the release page, writing on a key, the procedure (fe-react, fe)

````
Depends on: C1, FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/044-area-packs.md: sheet status, writing on a key, the procedure.

Deliverable: spec screens S1 and S3 work: each area shows its sheet state with What to check, Copy prompt and Write; Write all on my key runs the waiting jobs; a Manager sets and clears a stack's procedure. RTL journey tests prove J1, J3 and J5.

Read, in this order:
1. `docs/specs/2026-12-20-area-packs-design.md`: `## Experience`.
2. The plan: task FE2.
3. `frontend/src/features/releases/ReleaseContentsView.tsx`; plan 039's key store, gateway run and waiting-reason copy in `features/assistant/` and `features/account/`; `features/settings/StacksSettingsPage.tsx`, `api/queries/stacks.ts`; FE1's `api/queries/packs.ts`.
4. The plan's "Close-out — every task".

Build:
- `useWritePacks`: call `requestPackWrite` when entries are missing or a redraft is asked, then list the release's `pack.write` jobs and run each pending one on the person's key, one at a time, through plan 039's run; with no key, show plan 039's prompt for one and leave the jobs waiting. A follow-up job that appears while the page is open is run the same way.
- With AI off (`getAssist`), no state, Write or Write all is shown; Copy prompt and What to check stay. A closed release shows What to check only.
- Not in FE2: server code.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- The person's key goes to the gateway only, never to the API or a log.
- The clipboard can be refused: show the prompt selected in a `CopyBlock`.

Gate: own tests — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/settings)`, then the floor over the files it and FE1 changed.

Commit: `feat(web): sheet status, write on my key, the stack's procedure (044 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (be-dotnet, be)

````
Depends on: FE2, T1, E1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/044-area-packs.md: the whole set, once.

Deliverable: locally green: the .NET build with warnings as errors and every test project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack, and the evaluation's validate. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds the two spans and the counter. TD1's Definition of Done is checked line by line. J1–J5 are walked on the local stack, or listed as unverified in `Status:`.

First (D9): `scripts/plan-integrate.sh 044 start`. It records this plan's own diff as refs/plan-queue/044/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 044 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/044/base against refs/plan-queue/044/head, never against HEAD: after the merge HEAD holds other plans' files.
Before the walk and the telemetry smoke — the only steps that bring the compose stack up on fixed ports — `scripts/plan-integrate.sh 044 lock` (it may wait for another plan's G1). The test runs need no lock.
Last, after your commit: `scripts/plan-integrate.sh 044 done`, which releases the lock.

Read, in this order:
1. The plan: §2, §3, §4, D3–D6, task G1, every task's As built.
2. `docs/test-plans/044-area-packs.md`: Definition of Done.
3. The plan's "Close-out — every task".

Gate (the whole set once more across the plan, in run order):
  export BASE=refs/plan-queue/044/base PLAN_HEAD=refs/plan-queue/044/head
  (cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
  (cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
  (cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel044)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
  (cd backend/evals/pack-write && npx promptfoo validate)
  for d in frontend packages/cli packages/mcp; do (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#')); done
Then the telemetry smoke: the local stack up, `tests/Tcms.IntegrationTests` filtered to `.Acceptance.Packs.` with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`; confirm the spans `tracker.release.pack.read`, `tracker.release.pack.save` and the counter `tcms.tracker.releases.pack_entries`.
The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, cut a release, then J1–J5 with AI off as a Member and a Manager; with AI on only if a key is at hand, else list it as unverified.
Fix what you find: reproduce with the narrowest filter, fix, rerun only what failed, then the whole set once to close. A Q1 test you believe wrong stays red as a dated `D<n>`. Not in G1: feature work, product documentation, the vendor evaluation.

Traps:
- Frontend fixes: `npm run build` is `tsc -b`; a test that trips an error boundary fails unless it says why.
- `citedFiles.test.ts` reddens the packages job for a stale path in a `frontend/` or `backend/` comment.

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
