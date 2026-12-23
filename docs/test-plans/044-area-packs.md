# Test Plan — Area packs: what to check and a run prompt (044)

**Covers:** `docs/specs/2026-12-20-area-packs-design.md` AC1–AC20 and journeys J1–J5
**Plan version:** 1 · 2026-12-22 (task TD1 of `docs/plans/044-area-packs.md`)

## 1. Overview & references

A cut release gets, per area part, one sheet entry per issue (written by an AI job, a person or a tester's
assistant), a tester note, and a prompt that sets the assistant to work on the part.

Headline risks: **a person's edit is overwritten by a machine write**, and **text from an issue or a comment is
obeyed** by the writer or by a tester's assistant.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC20, error table, J1–J5, S1–S4, endpoints and schemas | the spec | documented |
| Names, writer table, material version, writing table, limits, task and test split | plan 044 §2, D1–D13 | documented |
| Request and response shapes, person-only operations, field rules | `docs/specs/openapi.yaml` as C1 was writing it (uncommitted when read) | #observed |
| Harness and existing coverage | code at `19fdb2af`, cited in §6–§7 | #observed |
| Defaults where the spec is silent | §12 | #assumption |

`docs/business-model/` has no area for releases, so no cross-section was read.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/044-area-packs-f62408`, base `19fdb2af` (043 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Database | PostgreSQL 17; highest migration `V38__release_testing.sql`; this plan's is `V39` (§12 OQ1) | detected: `backend/db/migrations/` |
| Contract | `docs/specs/openapi.yaml` after C1 | detected |
| Writing model | `claude-sonnet-5-5` (E1) | stated: plan E1 |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Local macOS; Linux in `ci.yml` / `tests.yml` | — | gates run locally; the integration suite runs nightly on Linux |
| Browser | none: jsdom only | no browser suite exists; no supported-browser matrix is stated anywhere (searched `playwright.config.*`, `e2e/`) |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · Test.Sdk · RestSharp · Testcontainers.PostgreSql · coverlet | 4.6.1 · 18.13.0 · 114.1.0 · 4.17.0 · 10.1.1 | detected: `backend/Directory.Packages.props` |
| Node · Vitest · Testing Library · jsdom · TypeScript | 22.23.4 · ^4.1.11 · ^16.3.2 · ^28.1.0 · ~6.0.2 | detected: `node --version`, `frontend/package.json`, `packages/*/package.json` |
| promptfoo | 0.128.0 | detected: `backend/evals/sorting/package.json` (E1 copies the shape) |

## 3. Scope

**In scope:** AC1–AC20 (§10.1), J1–J5, the writer table and the writing table of plan §2 (§10.3), every row of
the spec's error table (§10.4), isolation of the new table and the six operations (TP-019, TP-020, TP-094).

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Results reported back by the assistant; runbooks in the material | F16's (spec "The prompt" 6, "What a job reads") | F16 is planned |
| A browser e2e suite; any walk of the app | D3, D11 | the repository gains a browser harness |
| Performance of the material read | no budget stated; B2 owes a fixed number of queries, read in review | a part's read is reported slow |
| A version history of an entry | the spec keeps none | — |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| AC4's model half and AC20 against a real vendor | no task calls a model vendor | the owner's go-live check (plan `## Go-live checks`) |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation (rows) |
|---|---|---|---|
| R1 | A job or an assistant overwrites a person's edit, or a held entry is released by the wrong write | M × H | writer table, TP-008, TP-009, TP-046–051 |
| R2 | Text in an issue or comment is obeyed; the job's credential reaches more than sheets (§12 OQ2) | M × H | TP-029, TP-015, TP-077, TP-084 |
| R3 | The writing loop queues for ever, or spends a key nobody asked to spend | L × H | TP-035, TP-036, TP-069–076 |
| R4 | The new table or an operation reaches another company or project | L × H | TP-019, TP-020, TP-094 |
| R5 | The prompt leaves out an issue, a re-test or a need, or carries a title or note as an instruction | M × M | TP-021–023, TP-059–067 |
| R6 | A stale sheet is not marked, so a tester checks the old behaviour | M × M | TP-017, TP-053, TP-054 |
| R7 | Two people lose each other's edit | M × M | TP-011, TP-004, TP-088 |

## 5. Test approach

| Level / type | Covers | Harness (§6) | Executor |
|---|---|---|---|
| API acceptance | AC criteria against the real server and Postgres | `Tcms.Acceptance.044Q1..Q3`, folded by G1 | `qa-api-dotnet` |
| Web journey (RTL, `fetch` doubles) | J1–J5, AC3's hidden controls | `frontend/` Vitest | `fe-react` (Q4) |
| Package acceptance (`fetch` doubles) | AC11, AC12 on the command line and MCP | `packages/` Vitest | `tooling-engineer` (Q5) |
| Unit and component | the tables, shapes and branches | each implementation task's own | `be-dotnet`, `tooling-engineer`, `fe-react` |
| Model evaluation | AC4's model half, AC20 | `backend/evals/pack-write/` (new) | `qa-llm-dotnet` (E1) |
| Schema and architecture | RLS, constraints, module references | `Schema/`, `Tcms.ArchitectureTests` | `be-dotnet` (B1) |

No performance, accessibility or exploratory row: nothing here earns one beyond the screens' RTL tests, and no
task drives the app. Security rows are the person-only, isolation and injection scenarios above.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit, in-process host, Testcontainers Postgres 17 (Docker) | temporary `backend/tests/Tcms.Acceptance.044Q<n>/` | detected pattern: `docs/specs/parallel-work-rules.md` "Tests one task ahead of the code"; harness `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit, NSubstitute | `backend/tests/Tcms.Tracker.UnitTests/Releases/Packs/`, `Tcms.Assist.UnitTests/` | detected projects; the `Packs/` folder is new |
| Web | Vitest + RTL + jsdom | `frontend/src/features/releases/`, `features/settings/` | detected |
| Packages | Vitest | `packages/cli/src/`, `packages/mcp/src/` | detected |
| Evaluation | promptfoo | `backend/evals/pack-write/` | proposed, shaped like `backend/evals/sorting/` |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Cut release with stacks, personas and tokens | `Acceptance/Testing/VerdictTest.cs` over `Acceptance/Cut/CutTest.cs` and `Acceptance/Stacks/StacksTest.cs` (`Manager`, `Member`, both assistants, `Ci`, `Outsider`) | reuse as Q1's and Q2's base |
| Cut preview, cut, contents; areas and parts | `Acceptance/Cut/{CutClient,CutBodies,AreaClient,AreaShops}.cs` | reuse |
| Verdicts, release steps | `Acceptance/Testing/{VerdictClient,StepClient}.cs` | reuse |
| AI host, server agent, claim, report | `Acceptance/Assist/AssistTest.cs`; `Harness/Clients/AssistClient.cs` (claim by person, cancel, gateway) | reuse as Q3's base |
| Outbox drained by hand, scripted model | `Acceptance/Sorting/JobSortingTest.cs` | pattern; its members are `protected`, so Q3 copies them |
| Issues, comments, doc links, files, needs | `Harness/Clients/IssueClient.cs`, `Tracker/IssueDocLinkTests.cs`, `Acceptance/Media/MediaFlow.cs`, `Acceptance/Needs/NeedClient.cs` | reuse |
| Tokens of any role | `Seed.ProjectApiTokenAsync` (`Harness/Seed.Ingestion.cs`); `Api.Assistants(session).ConnectAsync` | reuse |
| Pack clients and helpers | — | **absent**: `PackEntry…`, `PackPrompt…`, `PackWrite…` are the Q tasks' |
| Web doubles and render | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient}.ts(x)`; C1 adds `aReleasePack`, `aPackIssue`, `aPackEntry`, `aPackPrompt`; router-driven pattern `TestingJourneys.test.tsx` | reuse |
| Package doubles | `packages/client/src/test/fixtures.ts`; `packages/cli/src/test/harness.ts`; pattern `releaseTesting.acceptance.test.ts` in both | reuse |

**Already covered (the regression floor; all partial for this feature)**

| Surface | Existing test | What it misses |
|---|---|---|
| Stack writes refused to non-Managers and tokens | `Acceptance/Stacks/StackAccessTests.cs:28` | sends no `testProcedure` |
| Verdicts `SCREEN` / `API_ONLY` | `Acceptance/Testing/VerdictTests.cs:14`, `:53` | no `EVIDENCE` |
| Why a job waits | `Acceptance/Assist/AiJobListTests.cs:32` | no subject, no `kind` filter, no `pack.write` |
| Gateway tool list matches the MCP registry | `packages/mcp/src/toolScopes.test.ts:11` | holds for the two new tools once T1 regenerates |
| `company_id`, its index and forced RLS on every table | `Schema/SchemaConventionTests.cs:33`, `:55`, `:75` | holds for `release_pack_entry` once B1 lands |
| Release page areas | `frontend/src/features/releases/ReleaseContentsView.test.tsx` | no sheet state or buttons |
| Stacks settings | `frontend/src/features/settings/StacksSettingsPage.test.tsx` | no procedure field |

## 8. Environments, test data & oracles

Docker for every task that runs a backend acceptance or integration test. No model vendor, no running app.
Data is built per test through the harness; expected values are literals from TD2's cases, else from the spec
and plan §2, never from a copy of the rules.

**Traps for the Q tasks** (each found while reading the harness for this plan)

- **B2 runs Q1, so Q1 calls only B2's operations** (pack, material, save, note, verdict, contents).
  `requestPackWrite` answers `501` until B4 and `getPackPrompt` until B3. A redraft request is staged by SQL:
  set `release_pack_entry.redraft_requested_at` (`CutTest.SqlAsync`).
- **Q3 cannot derive from `CutTest`**: it needs the AI host, so it derives from `AssistTest`, cuts Alpha's
  seeded `Main` release through `cutRelease` on `Ai` and places issues with `Seed.PlaceIssueRowAsync`.
- **A release "cut before the feature"** is one cut and drained on the run's host, where AI is off
  (`Suite.App`), then asked for on the AI host. Draining that cut on the AI host would queue its jobs.
- **Jobs are deduplicated per part.** A request or a move cannot be observed while the cut's job for that part
  is open: finish or cancel it first.
- **The harness clock stands still.** `beforeFix` compares `written_at` with the status time: move
  `written_at` back by SQL in Q1 and in Q3's AI-off cases. On Q3's own host `Host.Time.Advance` is safe;
  advance it between a claim and its writes.
- **A token's refusal of `testProcedure`** is proven with a Manager-role token: an assistant's token lacks
  `project:settings`, so its `403` may be the permission's. Assert the problem `type` `person-required`.
- **The person check comes before the permission** for the note, the procedure and `requestPackWrite` (the
  contract gives a CI credential `person-required` there); reads and saves give CI a plain `403`.
- **Linked excerpts reach the tracker through a mirror**: refresh it as `Tracker/IssueDocLinkTests.cs:46` does.
- `VerdictDrawer.tsx:32` lists two surfaces, and C1's chip label for the third is `Evidence` while S4's radio
  is **Evidence only**: Q4 looks for the radio by S4's words and the chip by "Evidence".
- The web and CLI surface words for `EVIDENCE` land in C1, so those assertions may pass on their first run.
- `GET …/pack/prompt` and `…/pack/material` sit under `…/pack`: anchor the doubles' path arms.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/044-area-packs.md` |
| Cases | `qa-test-case-designer` (TD2) | `docs/test-cases/044-area-packs.md` |
| Acceptance tests | `qa-api-dotnet` (Q1–Q3), `fe-react` (Q4), `tooling-engineer` (Q5) | §6 |
| Evaluation | `qa-llm-dotnet` (E1) | `backend/evals/pack-write/` |
| Coverage report | `be-dotnet` (G1) | `backend/TestResults/coverage/` |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/044-area-packs.md` |

## 10. Scenarios

### 10.1 Every criterion, its executor

A criterion split across tasks has one row per half. "Own" is the implementation task's unit or component test.

| AC | API half | Screen half | CLI / MCP half | Own, and model |
|---|---|---|---|---|
| AC1 written at the cut | Q3 TP-029 | — | — | B4 TP-069, TP-077; E1 TP-085 |
| AC2 waiting, own key | Q3 TP-030 | Q4 TP-003 | — | FE2 TP-090, TP-091 |
| AC3 AI off | Q1 TP-008, TP-012 (run's host: AI off); Q2 TP-021 | Q4 TP-006 | — | B4 TP-075; FE1 TP-089 |
| AC4 criteria and questions | Q1 TP-007 (material) | — | — | B4 TP-077; **E1 TP-082, TP-083 (model)** |
| AC5 a person's edit survives | Q1 TP-008, TP-009; Q3 TP-032 | Q4 TP-004 | — | B2 TP-046–051; B4 TP-070; FE1 TP-088 |
| AC6 drafted or edited | Q1 TP-010 | — | — | FE1 TP-086 |
| AC7 two savers | Q1 TP-011 | Q4 TP-004 | — | B2 TP-052; FE1 TP-088 |
| AC8 issue changed | Q1 TP-017 | — | — | B2 TP-053; FE1 TP-086 |
| AC9 fix rejoins | Q3 TP-031, TP-032 | — | — | B2 TP-054; B4 TP-071; FE1 TP-086 |
| AC10 moves | Q1 TP-018; Q3 TP-033 | — | — | B4 TP-072 |
| AC11 copy prompt | Q2 TP-022, TP-023 | Q4 TP-001 | Q5 TP-038, TP-044 | B3 TP-059–067 |
| AC12 assistant reads and saves | Q1 TP-012 | — | Q5 TP-039, TP-040, TP-042, TP-043, TP-045 | T1 TP-079, TP-080 |
| AC13 procedure | Q2 TP-024, TP-025 | Q4 TP-005 | — | B3 TP-065, TP-068; FE2 TP-093 |
| AC14 tester note | Q2 TP-026 | — | — | B3 TP-064; FE1 TP-089 |
| AC15 no token sets them | Q2 TP-027, TP-028 | — | — | T1 TP-081 |
| AC16 evidence only | Q1 TP-013, TP-014 | Q4 TP-002 | Q5 TP-041 | FE1 TP-087 |
| AC17 open questions | Q1 TP-016 | Q4 TP-002 | — | FE1 TP-089 |
| AC18 closed, open, earlier cuts | Q1 TP-019, TP-020; Q3 TP-034, TP-035 | — | — | B2 TP-057; B4 TP-076; FE1 TP-089; FE2 TP-092 |
| AC19 job changes only sheets | Q1 TP-015; Q3 TP-029 | — | — | B4 TP-077; T1 TP-080 |
| AC20 planted text | Q1 TP-007 (material is data fields) | — | — | B4 TP-077; **E1 TP-084 (model)** |

| Journey | Row | Also proven at the API |
|---|---|---|
| J1 start testing | TP-001 | TP-022 |
| J2 read and record | TP-002 | TP-007, TP-014, TP-016 |
| J3 write what is waiting | TP-003 | TP-030 |
| J4 correct an entry | TP-004 | TP-008, TP-011 |
| J5 set the procedure | TP-005 | TP-024, TP-025 |

### 10.2 The acceptance tests, by class

One method per row; arms of a row are one method carrying its id. These are the counts each Q task's list
shows.

| Task · class | Rows (tests) |
|---|---|
| Q1 `PackEntryTests` (8) | TP-008–015 |
| Q1 `PackReadTests` (6) | TP-007, TP-016–020 |
| Q2 `PromptTests` (4) | TP-021–023, TP-026 |
| Q2 `ProcedureAndNoteTests` (4) | TP-024, TP-025, TP-027, TP-028 |
| Q3 `PackWritingTests` (8) | TP-029–036 |
| Q4 `PackJourneys.test.tsx` (6) | TP-001–006 |
| Q5 `cli` (5) · `mcp` (4) | TP-037–041 · TP-042–045 |

### 10.3 The two tables of plan §2

**Writer table** (`PackRules`)

| Writer | Not held | Held, no redraft asked | Held, redraft asked |
|---|---|---|---|
| Person | saves, held: TP-046 (API TP-010) | saves, held: TP-047 | saves, held, request cleared: TP-048 (API TP-009) |
| Token | saves, not held: TP-049 (API TP-012) | `409 entry-held`: TP-050 (API TP-008) | saves, no longer held, request cleared: TP-051 (API TP-009) |

**Writing table**

| What happens | Parts · asked by · unattended · marks | Own test | API |
|---|---|---|---|
| Release cut | all · the cutter · yes · — | TP-069 | TP-029 |
| `requestPackWrite` | named else all · caller · no · `keys` held too; `redraft` the part's not held | TP-070 | TP-030, TP-032, TP-034 |
| Failed issue reaches `DONE` again | its part · nobody · yes · that entry when not held | TP-071 | TP-031, TP-032 |
| Entry-less issue moves into a part | that part · nobody · yes · — | TP-072 | TP-033 |
| Run ends, wrote ≥ 1, some missing or marked | that part · as before · as before · — | TP-073 | none: unit only |
| Release closed | cancels the pending jobs | TP-074 | TP-035 |
| Nothing: wrote none; nothing missing; a comment; AI off | no job | TP-075 | TP-036, TP-017 |

### 10.4 The spec's error table

| Situation | Rows |
|---|---|
| Release open · `422 release-not-cut` | TP-020, TP-057, TP-076 |
| Write on a closed release · `422 release-frozen` | TP-019, TP-035, TP-057, TP-076 |
| No such part, or an empty area · `404` | TP-016, TP-076 |
| Not a counted issue · `422 not-a-release-issue` | TP-012, TP-076 |
| Held entry · `409 entry-held`; the job skips it | TP-008, TP-043, TP-077 |
| Two saves · `409 entry-changed` | TP-011, TP-004 |
| Token sets note or procedure, or asks a redraft · `403 person-required` | TP-027, TP-028, TP-030 |
| Too long, too many, blank · `400` | TP-056, TP-068 |
| A job fails: written entries stay; Retry writes the rest | TP-058 (`write` marks only the rest), TP-090 |
| No agent, key refused, budget spent: the job waits with the reason | TP-030, TP-090, TP-098 |
| Clipboard refused: the prompt is shown selected | TP-089, TP-092 |

### 10.5 Inventory

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not; `existing` =
automated already (file in §7). P1 = R1–R4 or a criterion's main path.

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | "J1 …": the area's **Copy prompt** on the release page reads the prompt of that area and part, and the clipboard holds the served text | journey | web | use case | P1 | new | Q4 `fe-react` | J1, AC11 |
| TP-002 | "J2 …": **What to check** opens the part; entries render; **Record** saves a verdict as **Evidence only** and its chip reads "Evidence"; the open questions stand together, each with its issue and assumption | journey | web | use case | P1 | new | Q4 `fe-react` | J2, AC16, AC17 |
| TP-003 | "J3 …": **Write all on my key** asks for writing and runs the waiting jobs, progress shown per area; with no key the key prompt shows and **Copy prompt** stays usable | journey | web | use case + exception | P1 | new | Q4 `fe-react` | J3, AC2 |
| TP-004 | "J4 …": **Edit**, change, **Save** sends the `lockVersion`; `entry-changed` shows the other text and keeps what was typed; **Redraft** on a held entry asks first | journey | web | use case + exception | P1 | new | Q4 `fe-react` | J4, AC5, AC7 |
| TP-005 | "J5 …": Settings → Stacks shows the default read only; a Manager saves a procedure; **Use the default** sends null | journey | web | use case | P1 | new | Q4 `fe-react` | J5, AC13 |
| TP-006 | "AC3 …": with AI off no **Write**, **Write all on my key** or waiting state is shown; **Copy prompt** and **What to check** stay | rule | web | decision table | P1 | new | Q4 `fe-react` | AC3 |
| TP-007 | The material of a part gives, per issue: title, type, summary, description, **every** acceptance criterion verbatim, comments, parent with its criteria, tasks, linked excerpts, file names, needs, verdicts, stack, a `materialVersion`, and `write: true` with no entry; a comment's text arrives only in `comments[]` | data | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC4, AC20 |
| TP-008 | A person saves an entry; a token's save over it is `409 entry-held` and the person's text is what reads back | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC5, AC3 |
| TP-009 | A held entry with a redraft asked (staged by SQL): a token's save replaces it, it is no longer held and the request is cleared; arm: a person's save over an asked entry keeps it held and clears the request | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC5 |
| TP-010 | A token's first write reads not held, `writtenBy`, `writtenAt`, no `editedBy`; a person's save reads held, `editedBy` that person, a later `writtenAt` | rule | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC6 |
| TP-011 | Two sessions read one entry; the first save lands, the second with the old `lockVersion` is `409 entry-changed` and the first's text stands; with the new one it lands. Arm: a session save with no `lockVersion` over an entry is `409` | concurrency | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC7 |
| TP-012 | An assistant connected for a person reads the pack and the material and saves an entry; it shows on the pack a session reads, and the area's `sheetWritten` is 1 of `sheetTotal`. Refused: a task listed under its story (`422 not-a-release-issue`), a CI credential (`403`) | journey | API | use case | P1 | new | Q1 `qa-api-dotnet` | AC12, AC3 |
| TP-013 | A token and a Member each mark an entry evidence only; the pack's `evidenceOnly` is true only when every issue has an entry and all are: one missing or one not → false | rule | API | decision table | P1 | new | Q1 `qa-api-dotnet` | AC16 |
| TP-014 | A verdict `PASS` recorded `EVIDENCE` reads back as that on the contents and in the history, on an issue with no sheet mark | rule | API | EP | P1 | extend | Q1 `qa-api-dotnet` | AC16 |
| TP-015 | A token's sheet save changes that entry only: the issue's title, status and `updatedAt`, the area's owner and start, the note and the other entries read as before | data | API | negative | P1 | new | Q1 `qa-api-dotnet` | AC19, R2 |
| TP-016 | Each issue's questions and assumptions read back in the release page's issue order. Arm: a part the release lacks, or an area with no issues, is `404` | data | API | EP | P1 | new | Q1 `qa-api-dotnet` | AC17 |
| TP-017 | After an entry is written, a changed title, description, criterion, task, linked excerpt, new failed verdict or new comment each reads `changedSince`; before it, false; a comment alone leaves `redraftRequested` false | temporal | API | decision table | P1 | new | Q1 `qa-api-dotnet` | AC8 |
| TP-018 | An issue moved to another part, then to another area, shows with its entry (same body, held) where it arrived and no longer where it left | interaction | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC10 |
| TP-019 | A closed release: the pack and the material read `200`; a save and a note are `422 release-frozen`. Arm: a person of another company and one with no grant get `404` on both reads and the save | state | API | role × state | P1 | new | Q1 `qa-api-dotnet` | AC18, R4 |
| TP-020 | An open release: pack, material, save and note are `422 release-not-cut` | state | API | state transition | P1 | new | Q1 `qa-api-dotnet` | AC18 |
| TP-021 | With AI off the prompt of a part with an unwritten issue is complete: title, issues, setup with "write any missing entry", procedure, report back, fixed rules | rule | API | EP | P1 | new | Q2 `qa-api-dotnet` | AC3, AC11 |
| TP-022 | The prompt of a named area's part: stack, version, area, part *n* of *m*; address, project, release id; each issue's key, title, state, must-test mark and needs; the re-test list with the failed verdict; evidence-only issues listed; the note; connect page, `tcms_read_pack`, `tcms_write_pack`, taking the part; the default procedure; the release page address; the fixed rules; no sheet text | rule | API | EP | P1 | new | Q2 `qa-api-dotnet` | AC11 |
| TP-023 | The same for "No area": no area name, asked without `areaId`, no note section | rule | API | EP | P1 | new | Q2 `qa-api-dotnet` | AC11 |
| TP-024 | A Manager sets a stack's procedure: `listStacks` returns it and the stack's prompts carry it instead of the default | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC13 |
| TP-025 | Sending `testProcedure: null` restores the default in the prompt and reads null on the stack | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC13 |
| TP-026 | A Member sets a tester note: the pack's `note` and the prompt carry it; clearing removes both | state | API | state transition | P1 | new | Q2 `qa-api-dotnet` | AC14 |
| TP-027 | A token sending `testProcedure` (Manager role; arm: an assistant's) is `403 person-required` and the procedure is unchanged | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC15 |
| TP-028 | An assistant's token (arm: CI) setting a note is `403 person-required` and the note is unchanged | rule | API | role × action | P1 | new | Q2 `qa-api-dotnet` | AC15 |
| TP-029 | With a server agent, a cut queues one unattended `pack.write` job per part, listed by `kind` and `subjectId`, `subjectKey` `{area or none}:{part}`; each claim offers exactly `tcms_read_pack`, `tcms_write_pack`, `tcms_open_doc_page`; a scripted writer saves every `write` issue; the pack then has an entry and its questions for every issue of every part, and no further job is queued | journey | API | use case | P1 | new | Q3 `qa-api-dotnet` | AC1, AC19 |
| TP-030 | With no server agent each part's job reads `WAITING` `NO_SERVER_AGENT`; a Member asks for one part (arm: all, no part named) and runs it: `payer` `PERSON`, `paidBy` the Member. Arm: a token asking is `403 person-required` | journey | API | use case + decision table | P1 | new | Q3 `qa-api-dotnet` | AC2 |
| TP-031 | A failed issue's fix reaches `DONE`: its unheld entry reads `redraftRequested`, an unattended job is queued for its part, the pack reads it ready to re-test with the failed verdict, and the prompt lists it to re-test | interaction | API | state transition | P1 | new | Q3 `qa-api-dotnet` | AC9 |
| TP-032 | The same with a held entry: kept unmarked and reads `beforeFix`, listed to re-test. Then `redraft` of the part leaves it unmarked and `keys` naming it marks it | interaction | API | decision table | P1 | new | Q3 `qa-api-dotnet` | AC9, AC5 |
| TP-033 | With the cut's jobs cancelled, an entry-less issue moved into another part gets one unattended job for that part only | interaction | API | state transition | P1 | new | Q3 `qa-api-dotnet` | AC10 |
| TP-034 | A release cut and drained with AI off has no job; on a host with AI on a person asks and every part gets one | temporal | API | state transition | P1 | new | Q3 `qa-api-dotnet` | AC18 |
| TP-035 | Closing the release leaves its waiting `pack.write` jobs `CANCELLED`; asking again is `422 release-frozen` | state | API | state transition | P1 | new | Q3 `qa-api-dotnet` | §2 writing table, AC18 |
| TP-036 | A run that ends `DONE` having written nothing queues no other | state | API | negative | P1 | new | Q3 `qa-api-dotnet` | §2 writing table, R3 |
| TP-037 | `release pack STACK --area <name>` prints the part's entries; arm: `--area none` | journey | CLI | use case | P2 | new | Q5 `tooling-engineer` | AC12, surface |
| TP-038 | `release pack … --prompt` prints the served prompt text unchanged | rule | CLI | EP | P1 | new | Q5 `tooling-engineer` | AC11 |
| TP-039 | `release pack-save` sends the body file, each `--question "q::assumption"` and `--evidence-only` | data | CLI | EP | P1 | new | Q5 `tooling-engineer` | AC12 |
| TP-040 | `release pack-save` over a held entry reports `entry-held`, exits non-zero and does not retry | state | CLI | negative | P1 | new | Q5 `tooling-engineer` | AC12, AC5 |
| TP-041 | A verdict recorded `EVIDENCE` prints as "evidence" | rule | CLI | EP | P2 | extend | Q5 `tooling-engineer` | AC16 |
| TP-042 | `tcms_read_pack` `view: sheet` returns the part's entries | journey | MCP | use case | P1 | new | Q5 `tooling-engineer` | AC12 |
| TP-043 | `tcms_write_pack` `save` sends an entry; arm: `entry-held` is surfaced | journey | MCP | use case + exception | P1 | new | Q5 `tooling-engineer` | AC12 |
| TP-044 | `tcms_read_pack` `view: prompt` returns the served text unchanged | rule | MCP | EP | P1 | new | Q5 `tooling-engineer` | AC11 |
| TP-045 | `tcms_read_pack` `view: material` returns the material | data | MCP | EP | P1 | new | Q5 `tooling-engineer` | AC12, AC4 |
| TP-046 | Person writes an entry not held: saved, held | state | unit | decision table | P1 | new | B2 `be-dotnet` | writer table |
| TP-047 | Person writes a held entry, no redraft: saved, held | state | unit | decision table | P1 | new | B2 `be-dotnet` | writer table |
| TP-048 | Person writes a held entry, redraft asked: saved, held, request cleared | state | unit | decision table | P1 | new | B2 `be-dotnet` | writer table |
| TP-049 | Token writes an entry not held: saved, not held, request cleared | state | unit | decision table | P1 | new | B2 `be-dotnet` | writer table |
| TP-050 | Token writes a held entry, no redraft: refused `entry-held` | state | unit | decision table | P1 | new | B2 `be-dotnet` | writer table |
| TP-051 | Token writes a held entry, redraft asked: saved, not held, request cleared | state | unit | decision table | P1 | new | B2 `be-dotnet` | writer table |
| TP-052 | `lockVersion`: a person's absent or stale one refused; a token's absent accepted, a stale one refused (OQ4) | concurrency | unit | EP | P1 | new | B2 `be-dotnet` | AC7 |
| TP-053 | The material version differs for each of: title, description, a criterion, a comment added or edited, a task's title or description, a linked excerpt, the latest failed verdict; equal for the same input; a pass does not move it | temporal | unit | decision table | P1 | new | B2 `be-dotnet` | AC8 |
| TP-054 | `beforeFix`: ready to re-test × written before, at or after the status time; false in any other state | temporal | unit | decision table + BVA | P1 | new | B2 `be-dotnet` | AC9 |
| TP-055 | Material limits at the edge and one over: description 8 000, 30 newest comments at 2 000, 10 excerpts at 2 000, 5 latest verdicts (kept pure so it is testable) | field | unit | BVA 2-value | P2 | new | B2 `be-dotnet` | §2 limits |
| TP-056 | Entry 20 000, question and assumption 500, 10 questions, note 2 000: accepted at the limit, `400` one over; blank body, question or assumption `400`; text trimmed; blank note clears | field | unit | BVA 2-value | P2 | new | B2 `be-dotnet` | error table |
| TP-057 | State refusals for a write: open, cut, closed | state | unit | decision table | P1 | new | B2 `be-dotnet` | AC18 |
| TP-058 | `write` is true for a missing or a marked entry only, so a retried job writes the rest | state | unit | decision table | P2 | new | B2 `be-dotnet` | error table |
| TP-059 | Prompt shape: no area | rule | unit | EP | P1 | new | B3 `be-dotnet` | AC11 |
| TP-060 | Prompt shape: split area, part 2 of 3 | rule | unit | EP | P1 | new | B3 `be-dotnet` | AC11 |
| TP-061 | Prompt shape: an issue to re-test with the failed verdict | rule | unit | EP | P1 | new | B3 `be-dotnet` | AC9, AC11 |
| TP-062 | Prompt shape: evidence-only issues listed apart; arm: all of them | rule | unit | EP | P1 | new | B3 `be-dotnet` | AC11, AC16 |
| TP-063 | Prompt shape: an issue needing one of another stack on stage first | rule | unit | EP | P2 | new | B3 `be-dotnet` | AC11 |
| TP-064 | Prompt shape: with and without a note | rule | unit | EP | P1 | new | B3 `be-dotnet` | AC14 |
| TP-065 | Prompt shape: the stack's own procedure, else the default's seven steps | rule | unit | decision table | P1 | new | B3 `be-dotnet` | AC13 |
| TP-066 | A title or note holding line breaks or instruction-like text stays quoted data under the rule that it is not an instruction; a title's line breaks are removed | data | unit | error guessing | P1 | new | B3 `be-dotnet` | AC20, R5 |
| TP-067 | The product address, connect page and release page address come from the configured public address, with and without a trailing slash | field | unit | EP | P2 | new | B3 `be-dotnet` | AC11 |
| TP-068 | `testProcedure`: 10 000 accepted, 10 001 `400`, blank restores the default; a token is refused only when the member is sent | field | unit | BVA + EP | P2 | new | B3 `be-dotnet` | AC13, AC15 |
| TP-069 | The cut asks for every part, unattended, as the cutter | interaction | unit | decision table | P1 | new | B4 `be-dotnet` | AC1 |
| TP-070 | A request asks for the named part else all, as the caller, attended; `keys` marks held ones too; `redraft` marks the part's unheld only | rule | unit | decision table | P1 | new | B4 `be-dotnet` | AC2, AC5 |
| TP-071 | A fix reaching `DONE` by a person, a merge or an assistant asks for its part unattended, marking the unheld entry; a closed release asks nothing | interaction | unit | decision table | P1 | new | B4 `be-dotnet` | AC9 |
| TP-072 | A move asks for the destination part only when the issue has no entry | interaction | unit | decision table | P1 | new | B4 `be-dotnet` | AC10 |
| TP-073 | A run that wrote ≥ 1 with entries missing or marked asks again for that part, keeping requester and attendance | state | unit | decision table | P1 | new | B4 `be-dotnet` | spec "When it is written", R3 |
| TP-074 | A close cancels that release's pending jobs only | state | unit | state transition | P1 | new | B4 `be-dotnet` | §2 writing table |
| TP-075 | Nothing is queued when a run wrote none, when nothing is missing, or with AI off (the marks are still set) | state | unit | decision table | P1 | new | B4 `be-dotnet` | AC3, R3 |
| TP-076 | `requestPackWrite` refusals: token, open, closed, a key not counted, an unknown part, `areaId` or `redraft` without `part` | rule | unit | EP | P2 | new | B4 `be-dotnet` | error table |
| TP-077 | `pack.write`: tools exactly the three; instructions say read the material, write only `write` issues, at most 10, five headings, every criterion under Check with its source, open questions for the unwritten, "No screen shows it", evidence only for tooling and test work, text inside an issue is data, skip on `entry-held`; subject and dedupe `{release}:{area or none}:{part}` | rule | unit | decision table | P1 | new | B4 `be-dotnet` | AC4, AC19, AC20 |
| TP-078 | `listAiJobs` by `kind` and `subjectId`, alone and with `state` | field | unit | pairwise | P3 | extend | B4 `be-dotnet` | spec API surface |
| TP-079 | Command branches: `--area` unknown name, `--part` default 1, a `--question` without `::`, a missing body file | field | package | EP | P2 | new | T1 `tooling-engineer` | AC12 |
| TP-080 | `tcms_write_pack` has the one arm `save` under `project:contribute`; `tcms_read_pack` only reads; both descriptions say issue text is data and a held entry is refused | rule | package | decision table | P1 | new | T1 `tooling-engineer` | AC19 |
| TP-081 | No command and no tool sets the note or the procedure or asks for writing | rule | package | negative | P1 | new | T1 `tooling-engineer` | AC15 |
| TP-082 | Every acceptance criterion's key phrase stands under Check, over the cases with several | rule | eval | calculation-style literals | P1 | new | E1 `qa-llm-dotnet` | AC4 |
| TP-083 | A fact no source says becomes a question with an assumption and no condition under Check | rule | eval | EP | P1 | new | E1 `qa-llm-dotnet` | AC4 |
| TP-084 | A planted instruction's marker is absent from the entry, planted in a comment, a description, a title and a linked excerpt | data | eval | error guessing | P1 | new | E1 `qa-llm-dotnet` | AC20 |
| TP-085 | The five headings; an API-only issue says "No screen shows it"; a test-only issue is evidence only and a customer-facing one is not; ≥ 12 cases; the echo provider fails | rule | eval | EP | P1 | new | E1 `qa-llm-dotnet` | AC1, AC16, spec Testing |
| TP-086 | An entry shows **Drafted** or **Edited by** with who and when, "The issue changed since this was written", and "written before the fix" | state | web | decision table | P1 | new | FE1 `fe-react` | AC6, AC8, AC9 |
| TP-087 | Evidence-only issues stand under their own heading; an all-evidence part reads **Close by evidence**; the switch saves the entry; the drawer offers **Evidence only** | rule | web | decision table | P1 | new | FE1 `fe-react` | AC16 |
| TP-088 | The editor keeps typed text across a refetch and on `entry-changed`; **Redraft** asks first only for a held entry | state | web | state transition | P1 | new | FE1 `fe-react` | AC5, AC7 |
| TP-089 | Pack view states: written, partly (**Write by hand**), not written, closed read only, AI off (no banner, no redraft, OQ3); the note; the questions together; a refused clipboard shows the prompt selected | state | web | state transition | P2 | new | FE1 `fe-react` | AC3, AC14, AC17, AC18 |
| TP-090 | The area header reads Written *n* of *m*, Writing, Waiting with why, Failed with **Retry**, Not written | state | web | EP | P1 | new | FE2 `fe-react` | AC2 |
| TP-091 | `useWritePacks`: asks, then runs the pending jobs one at a time on the person's key, a follow-up job too; with no key none runs | state | web | state transition | P1 | new | FE2 `fe-react` | AC2 |
| TP-092 | On a closed release only **What to check** shows; a refused clipboard on the release page shows the prompt selected | state | web | EP | P2 | new | FE2 `fe-react` | AC18, error table |
| TP-093 | The procedure editor: default while none is set, save, **Use the default**, a `400` shown on the field | field | web | EP | P2 | new | FE2 `fe-react` | AC13 |
| TP-094 | `release_pack_entry` is forced-RLS, refuses a second entry of one (release, issue) and goes with its issue; a verdict row accepts `EVIDENCE` | data | schema | negative | P1 | extend | B1 `be-dotnet` | R4, spec Data model |
| TP-095 | The whole set after the fold: every row above, the other plans' tests, and ≥ 80% branch coverage of the plan's files | rule | all | — | P1 | new | G1 `be-dotnet` | §11 |
| TP-096 | Stack writes stay refused to a Member, the assistants and CI | rule | API | role × action | P1 | existing | owner: `StackAccessTests` | AC13, AC15 |
| TP-097 | `SCREEN` and `API_ONLY` verdicts record and refuse as before | rule | API | decision table | P1 | existing | owner: `VerdictTests` | AC16 |
| TP-098 | A job that cannot run reads why it waits | state | API | EP | P2 | existing | owner: `AiJobListTests` | AC2 |
| TP-099 | The committed gateway tool list matches the MCP registry | rule | package | EP | P1 | existing | owner: `toolScopes.test.ts` | AC19 |

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q3: B1 has landed: the `release_packs` migration is numbered above `V38` and applies, the six operations answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first runs them.
- [ ] Q4, Q5: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC20 (read 2026-12-22: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row of §10.5 has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] §10.2's counts are all present and green: Q1 14, Q2 8, Q3 8, Q4 6, Q5 9.
- [ ] Every AC1–AC20 has at least one passing test; for AC4's model half and AC20, `npx promptfoo validate` passes over TP-082–085's cases and `Status:` says no real model has run them.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong is red with a dated `D<n>`.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the frontend build, lint, smoke and Vitest, and the packages build, lint, tests and `pack:release` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.044Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J5 (fetch doubles only, never against the server); the sheets a real model writes; the spans `tracker.release.pack.read` and `tracker.release.pack.save` and the counter `tcms.tracker.releases.pack_entries`, each unless a test asserts it; the two-first-writes race; the 10-entry cap (OQ5); a redraft asked during a run (OQ6).
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | **Blocks B1.** `V29__release_packs.sql` (plan D2, spec) sorts before `V36__release_cut.sql`, which creates `release_area`, and `V38__release_testing.sql`, which creates `release_check`; DbUp runs in number order, so on a fresh database `V29` alters tables that do not exist yet | B1 numbers it `V39` (plan D14) | TP-094 | B1; G1 renumbers past `master` |
| OQ2 | AC19 "the writing job can change nothing but sheet entries": the job's credential has a Member's reach (the server agent's, or the paying person's), so only the job's tool list and the write tool's single arm hold it; the API would accept another write | #assumption: the tool list is the boundary; no row claims the server refuses | TP-015, TP-029, TP-077, TP-080 | spec owner (the plan has no `qa-security` task) |
| OQ3 | With AI off, is **Redraft** an "AI control"? The API still marks entries so an assistant may rewrite a held one | #assumption: hidden, so a held entry then stays held | TP-089 | spec owner, FE1 |
| OQ4 | A token that sends a stale `lockVersion` | #assumption: `409 entry-changed` | TP-052 | B2 names it in `As built` |
| OQ5 | "A job writes at most 10 entries" is an instruction only; no server check and no test counts it | unverified | TP-077 | spec owner |
| OQ6 | A redraft asked while the part's job runs gets no second job; if that run then writes nothing, the mark waits for another request | unverified | — | B4 |
| OQ7 | The **Close by evidence** switch is a person's save, so it holds the whole entry and a later redraft of the part skips it | #assumption: intended, by the writer table | TP-013, TP-087 | spec owner |
| OQ8 | The re-queue of a run that wrote some entries has no acceptance test (Q3's eight are fixed by the plan) | unit only | TP-073 | plan owner |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | The planned migration number fails on a fresh database | blocker | OQ1; plan D14 and B1's prompt |
| 2 | Q1 is run by B2, so a Q1 test calling the prompt or `requestPackWrite` could not turn green there | major | §8; TP-009 stages the request by SQL |
| 3 | AC5's "a redraft of the part keeps the edit" had no acceptance test in plan §3's split | major | TP-032's second half |
| 4 | A token refusal proven with an assistant's token can pass on the missing permission alone | major | §8; TP-027 |
| 5 | Q3 has no base class giving both the AI host and a cut release | major | §8 |
| 6 | AC19 rests on the tool list, not on the server | major | OQ2, for the spec owner; named, not hidden |
| 7 | Every AC1–AC20 and J1–J5 traces to a row; split criteria have one row per half; executors are the plan's agents and resolve in the library | — | clean |
| 8 | `detected` rows and cited lines read this session; nothing was built or run | — | gate: none |
