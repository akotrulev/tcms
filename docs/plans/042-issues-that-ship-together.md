# 042 — Issues that ship together — plan (2026-12-20)

**Goal:** A Member says that an issue needs an issue of another stack; both issues and their cards show
it; a cut warns when one would go to testers without the other, and cuts both releases in one
confirmation. Spec: `docs/specs/2026-12-20-issues-that-ship-together-design.md` (system plan 024, F9).

**Status:** Nothing built. **Runs after plan 041** (D8): Plan Queue starts it when that plan merges, beside plan 050. Next after that: C1. Every acceptance test is unwritten.

**Runs after:** 041

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC16. UI journeys J1–J3 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser
e2e suite (D3).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–041 were not on it: rows
that name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A link from one issue to another | `issue_link` points from an issue at test cases, with no foreign key (`backend/db/migrations/V3__tracker_core.sql:236`, `backend/src/Tcms.Tracker/Releases/VerificationService.cs:21`) | `issue_dependency`, add and remove | C1, B1, B2 |
| Where an issue's work stands | Plan 036 `release_included_at` and release status; plan 038 `issue.merge_waiting` | One stage rule, behind and unmet | B2 |
| The issue read | `backend/src/Tcms.Tracker/Issues/IssueViews.cs:21` | `needs`, `neededBy` | B2 |
| The board card | `backend/src/Tcms.Tracker/Boards/ProjectCardsReader.cs:16`; plan 037's card face | Card needs and marks | B2, FE1 |
| The assistant's task context | `backend/src/Tcms.Tracker/Agent/AgentContextService.cs:14` | `needs` | B2 |
| The issue page | `frontend/src/features/tracker/IssueDetailPage.tsx:48` | Needs section | FE1 |
| The cut | Plan 041 B2: `Releases/ReleaseCutService.cs` cuts one release against `seenKeys`; `getCutPreview`; `getReleaseContents` | Needs on preview and contents; `also`; acknowledgment | B2, B3 |
| The cut page and the cut release page | Plan 041 FE1, FE2: `CutReleasePage.tsx`, `ReleaseContentsView.tsx` | Warnings, joint cut, row marks | FE1, FE2 |
| CLI and MCP | Plan 041 T1: `release cut`, grouped reads | `issue need`/`unneed`, `--with`, needs shown | T1 |

## 2. The rules the tasks implement

The spec's `## Data flow`, `## Data model`, `## API surface` and `## Error handling` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration, table | `V27__issue_dependency.sql`; `issue_dependency` (`company_id`, `issue_id`, `needs_issue_id`, `created_at`, `created_by`) |
| Operations | `addIssueNeed` (`PUT /issues/{key}/needs/{needsKey}`), `removeIssueNeed` (`DELETE`, same path) |
| Schemas | `NeedStage`, `NeedLink`, `CardNeed`, `IssueNeed`, `CutRef`, `NeedPair` (spec `## API surface`) |
| Problem types | `need-same-issue`, `need-without-stack`, `need-same-stack` (422); `release-needs-unmet` (409) |
| History and audit | issue history `issue.need_added`, `issue.need_removed`, on both issues; `release.cut` audit detail gains `cutWithoutNeeds` |
| Telemetry | counters `tcms.tracker.needs.changed` (tag `action`), `tcms.tracker.releases.cut_without_needs`; span `tracker.release.cut` gains `releases` |

**Stage** (`NeedStage`, in this order): `NOT_IN_RELEASE` when the issue has no release or
`release_included_at` is null; otherwise its release's status, `OPEN`, `CUT` or `CLOSED`.

**Behind:** `stage(needed) < max(stage(needing), OPEN)`. `NeedLink.behind` answers it for the link, on
both ends' lists.

| needing | needed | behind |
|---|---|---|
| `NOT_IN_RELEASE` | `NOT_IN_RELEASE` | yes |
| `NOT_IN_RELEASE` | `OPEN` | no |
| `OPEN` | `OPEN` | no |
| `CUT` | `OPEN` | yes |
| `OPEN` | `CUT` or `CLOSED` | no |
| `CLOSED` | `CUT` | yes |

**Unmet at a cut.** *Going* = every non-epic issue included in one of the releases being cut and not held
back, tasks under a story included (not only F8's counted set). A link is unmet when the needing issue is
going, the needed one is not, and the needed one's stage is below `CUT`.

| Releases cut | Held back | Link API-7 (Backend, open) needed by WEB-12 (Frontend, open) | Unmet |
|---|---|---|---|
| Frontend | — | | yes |
| Frontend, Backend | — | | no |
| Frontend, Backend | API-7 | | yes |
| Frontend, Backend | WEB-12 | | no |
| Backend | — | | no (a note: WEB-12 is in Frontend's open release) |

**Which links exist to readers.** Both ends live (not deleted) and not epics. Every read goes through one
reader, `IssueNeedReader`, so the rule is written once. Ordered by the other issue's number.

**Adding.** Both keys are live issues of one project the caller may see, else `404`; then same issue,
either without a stack (an epic has none), same stack. An existing pair answers `200` and records nothing;
two adds racing on the primary key answer `200` too.

**A joint cut, in one transaction.** `releaseId` and `also[].releaseId` are distinct (`400`) releases of
one project (`404`). Lock every release row `FOR UPDATE` in id order; run plan 041 §2's steps 1–4 for
each; read the links and refuse with `409 release-needs-unmet` when an unmet pair is not in
`acknowledgedNeeds` (extra pairs are ignored); only then run steps 5–8 for each. A refusal from any
release names its stack and version and nothing is written.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V27__issue_dependency.sql`; scaffolded `IssueDependency*.cs`; `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where the changed views are built; the ERD |
| B2 | `Tcms.Tracker/Releases/NeedCheck.cs`; `Issues/IssueNeedReader.cs`, `IssueNeedService.cs`, `IssueNeedEndpoints.cs`, `IssueViews.cs`; `Boards/` card reading; `Releases/ReleaseContentsReader.cs`, the preview in `ReleaseCutService.cs`; `Agent/AgentContextService.cs`; `TrackerTelemetry.cs`, registration; `tests/Tcms.Tracker.UnitTests/Releases/NeedCheckTests.cs` |
| B3 | `Releases/ReleaseCutService.cs`, `CutBody.cs`, `ReleaseCutEndpoints.cs`, `CutRules.cs`; `tests/Tcms.Tracker.UnitTests/Releases/` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/issues.ts`, `keys.ts`, `index.ts`; `features/tracker/NeedsPanel.tsx` (new), `IssueDetailPage.tsx`; `features/board/BoardCardFace.tsx`; `features/releases/ReleaseContentsView.tsx`; `lib/labels.ts` |
| FE2 | `api/queries/releases.ts`; `features/releases/CutReleasePage.tsx`, `cutNeeds.ts` (new) |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running.
`packages/client` is built (`cd packages && npm ci && npm run build`) before the CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Needs."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*NeedCheck.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the table exists, the two operations answer `501`, every new
list is empty (truthfully: nothing can add a need yet) and a cut with `also` answers `501`. After B2 needs
work and show everywhere through the API, but a cut ignores them until B3. No screen shows or adds a need
until FE1, and the cut page does not warn until FE2.

## Decisions

**D1 — Plan 041 is a prerequisite, and through it 036, 037, 038 and 040.** The cut, its preview and its
page are what this feature extends. C1 and B1 stop with `PLAN_QUEUE: BLOCKED plan 041 is not built` when
`backend/db/migrations/V*__release_cut.sql` is missing. Cost: the queue must run it first.

**D2 — Migration `V27`, additive.** `V26` is plan 041's. Cost: none.

**D3 — No browser e2e suite; J1–J3 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.** The
repository has no Playwright harness. Cost: none beyond the walk.

**D4 — The gate task is `be-dotnet`'s.** What can go wrong worst here is a joint cut's transaction. Cost:
a front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the
frontend traps.

**D5 — Cited paths are `master`'s.** This plan was written on a branch behind it; a task that finds no
`backend/src/` is on the wrong base and stops.

**D6 — The unmet rule is written twice, in C# for the cut and in TypeScript for the cut page**, both
against §2's tables, so ticks cost no round trip. Cost: two copies to keep in step; the server's decides.

**D7 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D8 — Runs after 041 (2026-12-21).** D1 stands: needs extend 041's cut. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D9). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D9 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 042 start`: it records this plan's own diff as `refs/plan-queue/042/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 042 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 042 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D10 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove. Cost: none.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering
calls` are for review.

## Open questions

None.

## 5. Tasks

### C1 — the contract: needs, and the joint cut

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: `addIssueNeed`,
`removeIssueNeed`, the six schemas, `needs`/`neededBy` on the issue detail and board cards, `needs` on
`ReleaseIssue`, its tasks, `CutPreview` and the agent context, `also` and `acknowledgedNeeds` on
`CutInput`, `also` on `CutResult`, and `409` `release-needs-unmet` on `cutRelease`. Both TypeScript copies
are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~100k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`,
`## Error handling` 5k; `openapi.yaml`'s issue, board-card, cut and agent sections ~20k; fixtures ~10k;
edits, regenerated copies, read-back 15k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`,
`(cd frontend && npm ci && npm run build && npx vitest run src/features/tracker src/features/board src/features/releases)`.
Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1
until B1; record that under As built.

- Every new schema and inline object has its `required` array; nullable members are required and
  nullable. `CutInput.also` and `acknowledgedNeeds` are optional.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code, CLI and MCP surface (T1), screens (FE1, FE2).

### B1 — V27, scaffolded entity, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V27__issue_dependency.sql` creates the spec's `## Data model` and
applies after `V26`; `issue_dependency` is forced-RLS, passes `SchemaConventionTests` and refuses a row on
itself (a test in `Schema/`); the C# models are regenerated; the two new operations answer `501`;
`cutRelease` with a non-empty `also` answers `501`; the changed responses serve empty lists; the build is
green.
**Depends on:** C1.
**Budget:** ~110k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Spec `## Data model`,
plan §2 6k. `V26`'s RLS block and grants as the pattern, `ContractStubEndpointsTests.cs`,
`SchemaConventionTests` ~12k; the view builders that gain members ~12k. Migration, scaffold, stubs, one
test 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."`.

- First: without `backend/db/migrations/V*__release_cut.sql`, stop with D1's `BLOCKED` line.
- Entities through `tools/scaffold.sh`, never by hand.
- The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains `issue_dependency`.
- **Not in B1:** behaviour (B2, B3).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/042-issues-that-ship-together.md` has a `TP-` scenario for each of
AC1–AC16, each bound to its executor (Q1 for the API-observable ones; B2 for the stage, behind and unmet
tables; T1 for AC2's CLI and MCP half and AC15; FE1, FE2 and G1's walk for AC5, AC10 and J1–J3), the
harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D10).
**Budget:** ~80k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 10k.
Plan §2, §4 5k. `backend/tests/Tcms.IntegrationTests/Harness/` and `Acceptance/Cut/` ~8k. Plan created
3k; read-back 6k; churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- **Not in TD1:** cases (TD2) and tests (Q1, B2, T1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/042-issues-that-ship-together.md` holds a case for every one of AC1–AC16
and a journey case for J1–J3, each citing
`docs/specs/2026-12-20-issues-that-ship-together-design.md AC<k>` and its `TP-` row, with worked examples
as literals.
**Depends on:** TD1.
**Budget:** ~85k. Floor 25k; skill 8k. TD1 ~6k; spec `## Acceptance criteria`, `## Data flow`, `## Error
handling`, `## Experience` ~12k; suite 8k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Tables: every stage pair of needing and needed; needed held back, needing held back, both; a task under
  a story needing a task of another stack; a chain of three stacks; a mutual pair; a need added between
  preview and confirm; an acknowledged pair that stopped being unmet; one release of a joint cut empty,
  changed or with a taken version.
- **Not in TD2:** automation.

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Needs/` holds acceptance tests for
AC1–AC9, AC11–AC14 and AC16, and AC10's and AC15's server half, each citing its `AC<k>` and `TP-` id, each
red for its recorded reason (`501`, an empty list, or an unmet cut that is not yet refused).
**Depends on:** TD2 (the worked examples), B1 (the stubs, the schema).
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows and TD2's examples 12k; spec
`## Acceptance criteria`, `## API surface` 10k; plan §2 4k. Harness and `Acceptance/Cut/` as patterns
~22k. Four classes and a fixture 16k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Needs."`;
every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a
wrong path is a wiring defect to fix here.

- Classes: `NeedLinkTests` (AC1–AC4, AC16), `NeedReadTests` (AC5, AC6, AC13), `CutNeedsTests` (AC7, AC8,
  AC11, AC12, AC14), `JointCutTests` (AC9, AC10, AC15).
- A CI token adds and removes a need; a person with no grant on the project is refused.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), the rule's unit tables (B2), fixing anything.

### B2 — needs, and every read that shows them

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `addIssueNeed` and `removeIssueNeed` work per plan §2; the issue detail, board cards,
`getReleaseContents`, `getCutPreview` and the agent context carry their needs; `NeedCheck` passes plan
§2's two tables in `tests/Tcms.Tracker.UnitTests/Releases/NeedCheckTests.cs`; the counter
`tcms.tracker.needs.changed` counts. Q1's `NeedLinkTests` and `NeedReadTests` are green.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 4k; spec
`## Data flow`, `## API surface`, `## Error handling` 7k. `IssueViews.cs`, the card readers,
`ReleaseContentsReader.cs`, `ReleaseCutService.cs`'s preview, `AgentContextService.cs`,
`IssueWriteService.cs`'s history ~32k; Q1's classes ~8k. Four files created 10k, changes 8k, a test 3k;
read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~NeedCheck"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Needs.NeedLink|FullyQualifiedName~.Acceptance.Needs.NeedRead|FullyQualifiedName~.Schema."`,
`dotnet test tests/Tcms.ArchitectureTests`, then the floor over `NeedCheck.cs`, `IssueNeedReader.cs`,
`IssueNeedService.cs`.

- A board page reads its needs in one query over its issue ids, never one per card.
- Repository reads need a transaction, or RLS returns no rows.
- **Not in B2:** `also`, the acknowledgment, the refusal (B3).

### B3 — the cut refuses an unmet need, and cuts several releases

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `cutRelease` follows plan §2's joint cut: unacknowledged unmet needs answer
`409 release-needs-unmet`; `also` cuts several releases in one transaction; the audit names what was cut
without; the counter `tcms.tracker.releases.cut_without_needs` counts. All of Q1's tests are green, and
plan 041's `Acceptance/Cut/` tests stay green.
**Depends on:** B2 (same solution; the reader and the check).
**Budget:** ~120k. Floor 25k; skill `be-dotnet` 8k. Plan §2 and plan 041 §2's cut 6k; spec `## Data
flow`, `## Error handling` 5k. `ReleaseCutService.cs`, `CutRules.cs`, `CutBody.cs`,
`ReleaseCutEndpoints.cs` ~24k; Q1's two classes ~10k. Changes 12k, a test 3k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Needs.|FullyQualifiedName~.Acceptance.Cut.|FullyQualifiedName~.Schema."`,
then the floor over the files it changed.

- Every release's old row is saved as `CUT` before its next is inserted (`uq_release_open_per_stack`).
- Lock in release id order, never in the order the request names them.
- **Not in B3:** the screens, CLI, MCP.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms issue need KEY ON_KEY` and `tcms issue unneed KEY ON_KEY` work and `issue show`
prints both lists; `tcms release cut STACK --with STACK… --accept-unmet` prints the unmet needs and cuts
all or none; `release show` marks a behind need; `tcms_write_issue` gains `need` and `unneed` (a delete
arm), `tcms_read_issue` and `tcms_read_release` show needs. Package tests cover AC2 and AC15 through the
contract fixtures; the surface spec lists the change.
**Depends on:** B3 (the server the surface describes).
**Budget:** ~120k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 4k;
`packages/cli/src/commands.ts`, `reads.ts`, `writes.ts` issue and release-cut parts ~22k;
`packages/mcp/src/reads.ts`, `writes.ts`, `tool.ts` ~18k. Changes 14k; tests 10k; read-back 8k; churn
×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`,
then the floor over the files it changed.

- With unmet needs and no `--accept-unmet` the command cuts nothing, `--yes` or not.
- MCP gets no cut.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- **Not in T1:** the web app.

### FE1 — the issue's needs, the card marks, the release rows

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screens S1, S2 and S4 work: a Member adds and removes a need from either issue, the
board card names what it needs and what needs it, and a cut release's rows show needs with behind ones
marked. RTL journey tests prove J1.
**Depends on:** C1 (the contract), B3 (the server; FE runs against it in G1).
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 7k; `IssueDetailPage.tsx`,
`BoardCardFace.tsx`, `ReleaseContentsView.tsx`, `api/queries/issues.ts`, `keys.ts`, `lib/labels.ts` ~36k;
fixtures 6k. One component and queries 14k; changes 8k; tests 14k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/tracker src/features/board src/features/releases)`,
then the floor over the files it changed.

- `NeedStage`'s labels go in `lib/labels.ts` with `satisfies Record<…>`.
- "behind" is text and icon, never colour alone.
- A change invalidates both issues' queries and the board.
- **Not in FE1:** the cut page (FE2).

### FE2 — the cut page warns and cuts both

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screen S3 works: unmet needs and the needed side's notes are listed, **Cut … too**
adds a release as a section, warnings follow sections and ticks, **Add to release** brings in a done or
waiting issue, and confirm needs **Cut without them** while anything is unmet. RTL journey tests prove J2,
J3 and AC10.
**Depends on:** FE1 (queries; same tree).
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Data flow` 8k; plan §2's
tables 2k; `CutReleasePage.tsx`, `api/queries/releases.ts`, its tests ~32k; fixtures 6k. `cutNeeds.ts`
and its test 5k; page changes 12k; journey tests 12k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/tracker src/features/board src/features/releases)`,
then the floor over the files it and FE1 changed.

- `cutNeeds.ts` is pure and tested against plan §2's unmet table (D6).
- Ticks and added sections survive a `release-changed` or `release-needs-unmet` reload; the
  acknowledgment is unticked again.
- The request sends the unmet pairs shown, never a bare yes.
- **Not in FE2:** closing (F10).

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally these are green: the .NET solution's build with warnings as errors and every test
project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and
release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds
both counters and the joint cut's span. TD1's Definition of Done is checked line by line. J1–J3 are walked
on the local stack, or listed as unverified in `Status:`.
**Depends on:** FE2, T1.
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §4, D3–D6 4k; TD1's
Definition of Done 3k. Gate output and the fix loop (12k + 2k × 11) 34k; fixes ~22k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/042/base PLAN_HEAD=refs/plan-queue/042/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel042)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

`BASE` is the commit that added this plan, so the diff also lists files that plans run since then changed;
hold the floor to this plan's files (§3). Then read "Branch coverage" in
`backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the local stack up,
`tests/Tcms.IntegrationTests` filtered to `.Acceptance.Needs.` with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`, and confirm the
counters `tcms.tracker.needs.changed` and `tcms.tracker.releases.cut_without_needs` and the span
`tracker.release.cut` with `releases=2`. The fix loop: reproduce each failure with the narrowest filter,
fix it there, rerun only what failed, then the whole set once to close. A Q1 test you believe wrong stays
red as a dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, add a second
  stack, then J1–J3 as a Manager and as a Member.
- **Not in G1:** feature work, product documentation (DOC1).
- **First (D9):** `scripts/plan-integrate.sh 042 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/042/base` against `refs/plan-queue/042/head`. `scripts/plan-integrate.sh 042 lock` before the walk and the telemetry smoke, the only steps on fixed ports. **Last:** `scripts/plan-integrate.sh 042 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release guide in `docs/business-model/` describe the need link,
the card and row marks, the cut's warning and the joint cut, and the CLI and MCP commands, as the code at
HEAD does; `docs/deliveries/042-issues-that-ship-together.md` states what people can do now, what works
differently (a cut with unmet needs must be acknowledged) and which acceptance criteria were not
delivered.
**Depends on:** G1.
**Budget:** ~100k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation` 8k;
`docs/business-model/INDEX.md` and the guide ~10k; `docs/features.md` release and issue sections ~8k; code
at HEAD ~14k; changes 8k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Needs / Needed by*, *Behind* and *Joint cut* (2026-12-20) gain their "Called in code".
- Closing's warning is F10's: listed as not delivered here.
- This task deletes the last prompt block, so it files the plan (Close-out step 8).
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

Run them top to bottom, one session each; every block is complete on its own, and every gate runs locally.
Nothing here starts until plan 041 is built. TD1 and TD2 run beside C1 and B1 (D10); T1 runs beside FE1 and FE2; everything else is in order.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~100k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~110k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~80k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1 | ~85k |
| Q1 | `qa` | `qa-api-dotnet` | B1, TD2 | — | ~150k |
| B2 | `be` | `be-dotnet` | B1, Q1 | — | ~140k |
| B3 | `be` | `be-dotnet` | B2 | — | ~120k |
| T1 | `ts` | `tooling-engineer` | B3 | FE1, FE2 | ~120k |
| FE1 | `fe` | `fe-react` | B3 | T1 | ~140k |
| FE2 | `fe` | `fe-react` | FE1 | T1 | ~140k |
| G1 | `be` | `be-dotnet` | FE2, T1 | — | ~140k |
| DOC1 | `docs` | `documenter` | G1 | — | ~100k |

All twelve prompts are live.

---

### C1 — the contract: needs, and the joint cut (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/specs/openapi.yaml carries the spec's `## API surface`: addIssueNeed, removeIssueNeed,
the six schemas, needs/neededBy on the issue detail and board cards, needs on ReleaseIssue, its tasks,
CutPreview and the agent context, also and acknowledgedNeeds on CutInput, also on CutResult, and 409
release-needs-unmet on cutRelease. Both TypeScript copies are regenerated, both fixture factories build
the new shapes, and the web app builds.

Read, in this order:
1. CLAUDE.md ("Working agreement").
2. The plan: §2 (names, problem types), D1, task C1.
3. docs/specs/2026-12-20-issues-that-ship-together-design.md: `## API surface`, `## Error handling`.
4. docs/specs/openapi.yaml: the issue detail, board card, cut and agent context paths and schemas.
5. The plan: "Close-out — every task".

Traps:
- With no `cutRelease` operation in openapi.yaml, stop with "PLAN_QUEUE: BLOCKED plan 041 is not built".
- Every schema and inline object needs `required`; nullable members are required and nullable.
  CutInput.also and acknowledgedNeeds are optional.
- Regenerate both copies (frontend and packages/client). The C# models are B1's.

Gate: own tests
  (cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)
  (cd frontend && npm ci && npm run build && npx vitest run src/features/tracker src/features/board src/features/releases)
Do not run the unfiltered suites.

Commit: `feat(contract): issue needs and the joint cut (042 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V27, scaffolded entity, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: backend/db/migrations/V27__issue_dependency.sql creates the spec's `## Data model` and applies
after V26; issue_dependency is forced-RLS, passes SchemaConventionTests and refuses a row on itself (a
test in Schema/); the C# models are regenerated; the two new operations answer 501; cutRelease with a
non-empty `also` answers 501; the changed responses serve empty lists; the build is green.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4 (halfway stop), D1, D2, task B1.
3. The spec: `## Data model`.
4. backend/db/migrations/V*__release_cut.sql (the RLS block and grants to copy),
   backend/tests/Tcms.Server.UnitTests/ContractStubEndpointsTests.cs.
5. The plan: "Close-out — every task".

Traps:
- Without backend/db/migrations/V*__release_cut.sql, stop with
  "PLAN_QUEUE: BLOCKED plan 041 is not built".
- The primary key starts with company_id.
- A cut must never accept `also` and ignore it: 501 until B3.
- Entities through tools/scaffold.sh, never by hand.
- Update the ERD (docs/specs/2026-07-30-tcms-erd.md).

Gate: own tests
  cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.ContractGen.Tests
  dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"
  dotnet test tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."

Commit: `feat(tracker): V27 issue needs, 501 stubs (042 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/test-plans/042-issues-that-ship-together.md has a TP- scenario for each of AC1–AC16,
each bound to its executor (Q1 for the API-observable ones; B2 for the stage, behind and unmet tables; T1
for AC2's CLI and MCP half and AC15; FE1, FE2 and G1's walk for AC5, AC10 and J1–J3), the harness looked
up from the repo, Definition of Ready and Done.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4, D3, D6, task TD1.
3. docs/specs/2026-12-20-issues-that-ship-together-design.md: `## Acceptance criteria`, `## Testing`,
   `## API surface`.
4. backend/tests/Tcms.IntegrationTests/Harness/ and Acceptance/Cut/.
5. The plan: "Close-out — every task".

Traps:
- There is no browser e2e project: UI criteria are Vitest + RTL and a manual walk.
- The joint cut's all-or-nothing needs a scenario per refusing release.

Gate: none — a document; your own review is the check.

Commit: `docs(qa): test plan for issues that ship together (042 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/test-cases/042-issues-that-ship-together.md holds a case for every one of AC1–AC16 and a
journey case for J1–J3, each citing docs/specs/2026-12-20-issues-that-ship-together-design.md AC<k> and
its TP- row, with worked examples as literals.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (the behind and unmet tables), task TD2.
3. docs/test-plans/042-issues-that-ship-together.md.
4. The spec: `## Acceptance criteria`, `## Data flow`, `## Error handling`, `## Experience`.
5. The plan: "Close-out — every task".

Include: every stage pair of needing and needed; needed held back, needing held back, both; a task under a
story needing a task of another stack; a chain of three stacks; a mutual pair; a need added between
preview and confirm; an acknowledged pair that stopped being unmet; one release of a joint cut empty,
changed or with a taken version.

Gate: none — a suite of documents.

Commit: `docs(qa): test cases for issues that ship together (042 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests (qa-api-dotnet, qa)

````
Depends on: B1, TD2
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/042-issues-that-ship-together.md (skills include
`qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.IntegrationTests/Acceptance/Needs/ holds acceptance tests for AC1–AC9,
AC11–AC14 and AC16, and AC10's and AC15's server half, each citing its AC<k> and TP- id, each red for its
recorded reason (501, an empty list, or an unmet cut that is not yet refused).

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, task Q1.
3. docs/test-plans/042-issues-that-ship-together.md and docs/test-cases/042-issues-that-ship-together.md.
4. The spec: `## Acceptance criteria`, `## API surface`, `## Error handling`.
5. backend/tests/Tcms.IntegrationTests/Harness/ and Acceptance/Cut/ as patterns.
6. The plan: "Close-out — every task".

Classes: NeedLinkTests (AC1–AC4, AC16), NeedReadTests (AC5, AC6, AC13), CutNeedsTests (AC7, AC8, AC11,
AC12, AC14), JointCutTests (AC9, AC10, AC15).

Traps:
- Expected values are the cases' literals, never computed by a copy of the rule.
- A CI token adds and removes a need; a person with no grant on the project is refused.
- A refused joint cut is asserted on every release: each still OPEN, no next release made.
- Red on a compile error, a wrong URL or a 404 from a wrong path is a wiring defect: fix it.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Needs."
Every test runs and fails for its recorded reason.

Commit: `test(needs): acceptance tests, red on the stubs (042 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — needs, and every read that shows them (be-dotnet, be)

````
Depends on: B1, Q1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/042-issues-that-ship-together.md.

Deliverable: addIssueNeed and removeIssueNeed work per plan §2; the issue detail, board cards,
getReleaseContents, getCutPreview and the agent context carry their needs; NeedCheck passes plan §2's two
tables in tests/Tcms.Tracker.UnitTests/Releases/NeedCheckTests.cs; the counter tcms.tracker.needs.changed
counts. Q1's NeedLinkTests and NeedReadTests are green.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (stage, behind, unmet, the one reader, adding), task B2.
3. The spec: `## Data flow`, `## API surface`, `## Error handling`.
4. In backend/src/Tcms.Tracker: Issues/IssueViews.cs, Issues/IssueWriteService.cs (history),
   Boards/ProjectCardsReader.cs and BoardCardService.cs, Releases/ReleaseContentsReader.cs and
   ReleaseCutService.cs, Agent/AgentContextService.cs.
5. The plan: "Close-out — every task".

Traps:
- Leave issue_link alone: it is the test-case link and is replaced wholesale on write.
- Deleted or epic ends are hidden by the reader, nowhere else.
- One query per page of cards, never one per card.
- Repository reads need a transaction, or RLS returns no rows.
- `also`, the acknowledgment and the cut's refusal are B3's.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~NeedCheck"
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Needs.NeedLink|FullyQualifiedName~.Acceptance.Needs.NeedRead|FullyQualifiedName~.Schema."
  dotnet test tests/Tcms.ArchitectureTests
  then the branch floor (§4) over NeedCheck.cs, IssueNeedReader.cs, IssueNeedService.cs.

Commit: `feat(tracker): issue needs, shown on issues, cards and releases (042 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — the cut refuses an unmet need, and cuts several releases (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/042-issues-that-ship-together.md.

Deliverable: cutRelease follows plan §2's joint cut: unacknowledged unmet needs answer 409
release-needs-unmet; `also` cuts several releases in one transaction; the audit names what was cut
without; the counter tcms.tracker.releases.cut_without_needs counts. All of Q1's tests are green, and plan
041's Acceptance/Cut/ tests stay green.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (unmet, the joint cut), task B3; docs/plans/implemented/041-cut-a-release.md (or
   docs/plans/041-cut-a-release.md) §2, the cut's order.
3. The spec: `## Data flow`, `## Error handling`.
4. backend/src/Tcms.Tracker/Releases/: ReleaseCutService.cs, CutRules.cs, CutBody.cs,
   ReleaseCutEndpoints.cs, NeedCheck.cs.
5. The plan: "Close-out — every task".

Traps:
- Lock in release id order, never in the order the request names them.
- Every release's checks run before any write.
- Save each old release as CUT before inserting its next (uq_release_open_per_stack).
- Extra acknowledged pairs are ignored; a missing one refuses.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Needs.|FullyQualifiedName~.Acceptance.Cut.|FullyQualifiedName~.Schema."
  then the branch floor (§4) over the files you changed.

Commit: `feat(tracker): a cut checks needs and cuts several releases at once (042 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: B3
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: `tcms issue need KEY ON_KEY` and `tcms issue unneed KEY ON_KEY` work and `issue show` prints
both lists; `tcms release cut STACK --with STACK… --accept-unmet` prints the unmet needs and cuts all or
none; `release show` marks a behind need; tcms_write_issue gains `need` and `unneed` (a delete arm),
tcms_read_issue and tcms_read_release show needs. Package tests cover AC2 and AC15 through the contract
fixtures; the surface spec lists the change.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, task T1.
3. The spec: `## API surface`, AC2, AC15.
4. packages/cli/src/commands.ts, reads.ts, writes.ts (issue and release cut); packages/mcp/src/tool.ts,
   reads.ts, writes.ts (the issue tool, and the `unlink` arm as the delete pattern);
   docs/specs/2026-08-08-mcp-tool-and-command-surface.md.
5. The plan: "Close-out — every task".

Traps:
- With unmet needs and no --accept-unmet the command cuts nothing, --yes or not.
- MCP gets no cut.
- The packages build order is client → cli → mcp (`npm run build`).
- packages/gateway/src/tools.generated.json, when it exists, is regenerated the way plan 040 T1 did.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)
  then the branch floor over the files you changed.

Commit: `feat(cli,mcp): issue needs and the joint cut (042 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the issue's needs, the card marks, the release rows (fe-react, fe)

````
Depends on: C1, B3
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: spec screens S1, S2 and S4 work: a Member adds and removes a need from either issue, the
board card names what it needs and what needs it, and a cut release's rows show needs with behind ones
marked. RTL journey tests prove J1.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules").
2. The plan: task FE1.
3. The spec: `## Experience` (S1, S2, S4, J1), `## Error handling`.
4. frontend/src: features/tracker/IssueDetailPage.tsx, features/board/BoardCardFace.tsx,
   features/releases/ReleaseContentsView.tsx, api/queries/ (issues, keys), lib/labels.ts.
5. The plan: "Close-out — every task".

Traps:
- One `keys` factory in keys.ts; a change invalidates both issues and the board.
- NeedStage labels in lib/labels.ts with `satisfies Record<…>`.
- "behind" is text and icon, never colour alone.
- A search result of the same stack, an epic or the issue itself is not offered.
- The build is the gate (`npm run build`), never `tsc --noEmit`; lint is 0 warnings.

Gate: own tests
  (cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/tracker src/features/board src/features/releases)
  then the branch floor over the files you changed.

Commit: `feat(web): issue needs on the issue, the card and the release (042 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — the cut page warns and cuts both (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/042-issues-that-ship-together.md.

Deliverable: spec screen S3 works: unmet needs and the needed side's notes are listed, "Cut … too" adds a
release as a section, warnings follow sections and ticks, "Add to release" brings in a done or waiting
issue, and confirm needs "Cut without them" while anything is unmet. RTL journey tests prove J2, J3 and
AC10.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules").
2. The plan: §2 (unmet and its table), D6, task FE2.
3. The spec: `## Data flow`, `## Experience` (S3, J2, J3).
4. frontend/src/features/releases/CutReleasePage.tsx and its tests, api/queries/releases.ts.
5. The plan: "Close-out — every task".

Traps:
- cutNeeds.ts is pure and tested against the plan's unmet table; the server's answer decides.
- Ticks and added sections survive a release-changed or release-needs-unmet reload; the acknowledgment is
  unticked again.
- The request sends the unmet pairs shown, never a bare yes.
- A render that trips an error boundary fails a Vitest test unless it says why.

Gate: own tests
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/tracker src/features/board src/features/releases)
  then the branch floor over the files you and FE1 changed.

Commit: `feat(web): the cut warns about needs and cuts both releases (042 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (be-dotnet, be)

````
Depends on: FE2, T1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: locally these are green: the .NET build with warnings as errors and every test project (Q1
included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack.
Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds both counters
and the joint cut's span. TD1's Definition of Done is checked line by line. J1–J3 are walked on the local
stack, or listed as unverified in Status.

First (D9): `scripts/plan-integrate.sh 042 start`. It records this plan's own diff as refs/plan-queue/042/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 042 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/042/base against refs/plan-queue/042/head, never against HEAD: after the merge HEAD holds other plans' files.
Before the walk and the telemetry smoke — the only steps that bring the compose stack up on fixed ports — `scripts/plan-integrate.sh 042 lock` (it may wait for another plan's G1). The test runs need no lock.
Last, after your commit: `scripts/plan-integrate.sh 042 done`, which releases the lock.

Read, in this order:
1. CLAUDE.md.
2. The plan: §3, §4, D3–D6, task G1 (its gate commands).
3. TD1's Definition of Done in docs/test-plans/042-issues-that-ship-together.md.
4. The plan: "Close-out — every task".

Traps:
- The frontend gate is `npm run build`, never `tsc --noEmit`; lint is 0 warnings.
- A render that trips an error boundary fails a Vitest test unless it says why; never build a QueryClient.
- The packages build order is client → cli → mcp (`npm run build`).
- Never run the whole set to check one fix.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
run the commands in task G1's block, then the coverage figures and the telemetry smoke it names.
Fix what you find; a failure may belong to any earlier task. A Q1 test you believe wrong stays red as a
dated D<n>.

Commit: `chore: issues that ship together, gated whole (042 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/042-issues-that-ship-together.md.

Deliverable: docs/features.md and the release guide in docs/business-model/ describe the need link, the
card and row marks, the cut's warning and the joint cut, and the CLI and MCP commands, as the code at HEAD
does; docs/deliveries/042-issues-that-ship-together.md states what people can do now, what works
differently (a cut with unmet needs must be acknowledged) and which acceptance criteria were not
delivered.

First (D9): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. CLAUDE.md.
2. The plan: every As built note, task DOC1.
3. The spec: `## Goal`, `## Acceptance criteria` — for purpose, never as proof of what was built.
4. docs/business-model/INDEX.md, the release guide, docs/features.md's release and issue sections, then
   the code.
5. The plan: "Close-out — every task".

Traps:
- What was not built is listed under Not delivered, never described as built; closing's warning is F10's.
- The glossary rows Needs / Needed by, Behind and Joint cut gain "Called in code".

Gate: own tests — the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: issues that ship together (042 DOC1)`.
This task deletes the last prompt block: file the plan (Close-out step 8).
Close out per the plan's "Close-out — every task" before you stop.
````
