# 041 — Cut a release — plan (2026-12-20)

**Goal:** A Manager cuts a stack's open release: its list is fixed, the next release opens at the same
moment, and testers get one page of the cut release grouped by audience and area, each issue with its
plain summary and each area with an owner, large areas split into parts. Spec:
`docs/specs/2026-12-20-cut-a-release-design.md` (system plan 024, F8).

**Status:** Nothing built. **Runs after plan 040** (D7): Plan Queue starts it when that plan merges, beside plan 050. Next after that: C1. Every acceptance test is unwritten.

**Runs after:** 040

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. UI journeys J1–J3 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a browser
e2e suite (D3).

---

## 1. What already exists, and what is missing

Read on `master` on 2026-12-20, where the .NET backend is `backend/`. Plans 036–040 were not on it: rows
that name them cite their plans.

| Need | Today | Gap | Tasks |
|---|---|---|---|
| A release that can be cut | `PublishAsync` marks a release released (`backend/src/Tcms.Tracker/Releases/ReleaseService.cs:60`); plan 036 B1–B2 replaces it with `OPEN`/`CUT`/`CLOSED`, one open release per stack, `NextVersion`, and builds no transition | The cut, its preview | C1, B2 |
| The permission to cut | `release:cut`, seeded to Manager (`backend/db/migrations/V16__two_project_roles.sql:115`) | — (used as is) | — |
| Which issues a release holds for testing | Plan 036 B4's counted set, one predicate shared by readiness and burn-up | Read them with their values, and their tasks | B2 |
| Merged work waiting outside a release | Plan 038: `issue.merge_waiting` | Shown at the cut | B2, FE1 |
| Area, audience, summary, unconfirmed marks | Plan 040 B1–B2 | Read by the preview and the page | B2 |
| An owner per area, and parts | — | `release_area`, the issue's part, the split | B1, B2, B3 |
| The project's limit | `project_settings`, edited by `updateProjectSettings` (`backend/src/Tcms.Project/ProjectSettingsService.cs:46`) | `release_area_limit`, default 9 | B1, B2, FE1 |
| A cut list that does not change | Plan 036 B3 refuses a stack or release change (`release-frozen`); `DeleteAsync` deletes any issue (`backend/src/Tcms.Tracker/Issues/IssueWriteService.cs:78`); a membership write reads the open release without a lock | Refuse the delete; lock against a racing cut | B3 |
| Screens | `frontend/src/features/releases/ReleaseDetailPage.tsx:47`, `features/board/ProjectBoardView.tsx:156`, Settings → Stacks (plan 036 FE1) | Cut page, cut release page, Cut button, limit | FE1, FE2 |
| CLI and MCP | `release publish` (`packages/cli/src/writes.ts:2189`), `tcms_read_release` (`packages/mcp/src/reads.ts:1463`); plan 036 T1 removes publish and takes a stack | `release cut`, grouped reads, owner, part | T1 |

## 2. The rules the tasks implement

The spec's `## Data flow`, `## Data model`, `## API surface` and `## Error handling` are the rules. What
follows is what tasks must agree on.

**Names.**

| Thing | Name |
|---|---|
| Migration | `V26__release_cut.sql` |
| Table, columns | `release_area`; `release.cut_by`; `issue.release_part`, `issue.release_part_area_id`; `project_settings.release_area_limit` |
| Unique index | `uq_release_area` (`company_id`, `release_id`, `area_id`, `part`) `NULLS NOT DISTINCT` |
| Operations | `getCutPreview`, `cutRelease`, `getReleaseContents`, `setReleaseArea`, `moveReleaseIssue` |
| Problem types | `release-changed` (409), `release-version-taken` (409), `release-not-open`, `release-empty`, `release-not-cut`, `release-frozen`, `not-a-release-issue` (422) |
| Tracker folder | `backend/src/Tcms.Tracker/Releases/` |
| History and audit | issue history `issue.release_cut`, `issue.release_held_back`; audit `release.cut` |
| Telemetry | span `tracker.release.cut`; counter `tcms.tracker.releases.cut` |

**The cut, in order, in one transaction** (`WriteTransaction`):

1. Lock the release row `FOR UPDATE`; not `OPEN` → `release-not-open`.
2. Read its counted set; the keys differ from `seenKeys` as a set → `release-changed`. `holdBack` not a
   subset of `seenKeys` → `400`.
3. Nothing left after `holdBack` → `release-empty`.
4. Next version = the one sent, else `NextVersion` of this one; taken in the stack →
   `release-version-taken`.
5. Set `CUT`, `cut_at`, `cut_by` and **save**; then insert the new `OPEN` release and save.
6. Move to the new release: issues only targeting (`release_included_at` null, stays null); held-back
   issues and their tasks in this release (`release_included_at` kept).
7. Split each area of what stayed; write `release_part`, `release_part_area_id`, one `release_area` row a
   part, `owner_id` from the same area and part of the stack's latest earlier cut or closed release, when
   that person holds `project:contribute` on the project.
8. History, audit, and `tracker.issues_changed` for every issue touched.

**The split** (`AreaSplit`, pure). Input per area: the issues' number, audience position (none last) and
parent number (none last), and the limit (null = one part). Order by audience, parent, number. Up to the
limit: one part. Over it: take consecutive runs of the same audience and parent (an issue without a
parent is a run of one); a run goes into the current part if it fits; otherwise it starts a new part if
it fits in an empty one; otherwise it fills the current part and continues in the next.

| Limit | Runs, in order | Parts |
|---|---|---|
| 9 | twelve issues without a parent | 9, 3 |
| 9 | 5 of one parent, 5 of another, 2 without | 5, 7 |
| 9 | 4 of one parent, 11 of another | 9, 6 |
| 9 | 9 issues | 9 |
| none | 30 issues | 30 |

**The part an issue reads as:** `release_part` when `release_part_area_id` is not distinct from its
current live area and a `release_area` row of that area and part exists; otherwise the area's lowest part
in the release, or 1.

**Settings.** `releaseAreaLimit` absent from an update keeps the stored value; `null` turns splitting off;
a project with no settings row reads 9.

**Membership lock.** Every write that puts an issue into a stack's open release, or targets it, reads that
release row `FOR SHARE` through one method, and reads once more when the row no longer matches `OPEN`
(the cut just committed; the second read sees the new release).

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` |
| B1 | `backend/db/migrations/V26__release_cut.sql`; scaffolded `Release*.cs`, `ReleaseArea*.cs`, `Issue*.cs` (Tracker), `ProjectSettings*.cs` (Project); `ContractModels.g.cs`; the stub table and `ContractStubEndpointsTests.cs`; compile fixes where `Release` or `ProjectSettings` views are built; the ERD |
| B2 | `Tcms.Tracker/Releases/AreaSplit.cs`, `CutRules.cs`, `ReleaseContentsReader.cs`, `ReleaseCutService.cs`, `ReleaseCutEndpoints.cs`, `CutBody.cs`; `TrackerTelemetry.cs`; `Tcms.Project` settings body, service and a public limit reader; `tests/Tcms.Tracker.UnitTests/Releases/` |
| B3 | `Tcms.Tracker/Releases/ReleaseAreaService.cs`, `ReleaseAreaEndpoints.cs`, `ReleaseMembership.cs`, `ReleaseService.cs` (`cutBy`); `Issues/IssueWriteService.cs`; `tests/Tcms.Tracker.UnitTests/Releases/` |
| T1 | `packages/cli`, `packages/mcp`, `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/releases.ts`, `keys.ts`, `index.ts`; `features/releases/CutReleasePage.tsx` (new), `ReleaseDetailPage.tsx` (the Cut button); `features/board/ProjectBoardView.tsx`; `features/settings/StacksSettingsPage.tsx`; `app/router.tsx` |
| FE2 | `features/releases/ReleaseContentsView.tsx` (new), `releaseFilters.ts` (new), `ReleaseDetailPage.tsx`; `lib/labels.ts` |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running. No gate
reaches a model vendor. `packages/client` is built (`cd packages && npm ci && npm run build`) before the
CLI and MCP tests.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Cut."
```

**Coverage floor.** ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*AreaSplit.cs;+*CutRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** after B1 the schema is new and the five operations answer `501`. After B2
a Manager can cut through the API, but a merge racing a cut can still land in the cut release and an issue
of a cut release can still be deleted, until B3. No screen cuts or shows a cut release until FE1 and FE2.

## Decisions

**D1 — Plans 036, 037, 038 and 040 are prerequisites.** Stacks and releases, the board's release groups
and `ReleaseMembership`, the waiting mark, and the issue's area, audience and summary are theirs. B1 stops
with `PLAN_QUEUE: BLOCKED plans 036, 037, 038 and 040 are not built` when
`backend/db/migrations/V*__issue_sorting.sql` is missing. Cost: the queue must run them first.

**D2 — Migration `V26`, additive.** `V19`–`V25` are those plans'. Cost: none.

**D3 — No browser e2e suite; J1–J3 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.** The
repository has no Playwright harness. Cost: none beyond the walk.

**D4 — The gate task is `be-dotnet`'s.** What can go wrong worst here is the cut's transaction. Cost: a
front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** This plan was written on a branch behind it; a task that finds no
`backend/src/` is on the wrong base and stops.

**D6 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D7 — Runs after 040 (2026-12-21).** D1 stands: the cut reads 040's area, audience and summary. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D8). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.

**D8 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 041 start`: it records this plan's own diff as `refs/plan-queue/041/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 041 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 041 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D9 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove. Cost: none.

## Answered questions

None: the interview asked no direction question; the spec's `## Defaults taken` and `## Engineering
calls` are for review.

## Open questions

None.

## 5. Tasks

### C1 — the contract: the cut, the release's contents, owners, parts, the limit

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: the five operations of its
endpoint map, its shared schemas, `cutBy` on `Release` and `ReleaseSummary`, `releaseAreaLimit` on
`ProjectSettings` (required) and `ProjectSettingsUpdate` (optional), and `422` on `deleteIssue`. Both
TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —
**Budget:** ~100k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface`,
`## Error handling` 6k; `openapi.yaml`'s release, project-settings, issue-delete sections ~20k; fixtures
~8k; edits, regenerated copies, read-back 16k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`,
`(cd frontend && npm ci && npm run build && npx vitest run src/features/settings src/features/releases)`.
Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1
until B1; record that under As built.

- Every new schema and inline object has its `required` array; nullable members are required and
  nullable. Each operation's description names its permission and its problem types (plan §2).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code, CLI and MCP surface (T1), screens (FE1, FE2).

### B1 — V26, scaffolded entities, contract models, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V26__release_cut.sql` creates what the spec's `## Data model`
says and applies after `V25`; `release_area` is forced-RLS and passes `SchemaConventionTests`;
`uq_release_area` refuses a second "No area" part 1 of one release (a test in `Schema/`); the C# models
are regenerated; the five new operations answer `501`; the build is green.
**Depends on:** C1.
**Budget:** ~110k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Spec `## Data model`,
plan §2 6k. `V19`'s RLS block and grants as the pattern, `V1`'s `project_settings` ~8k;
`ContractStubEndpointsTests.cs`, `SchemaConventionTests` ~10k. Migration, scaffold, stubs, one test 12k;
read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."`.

- First: without `backend/db/migrations/V*__issue_sorting.sql`, stop with D1's `BLOCKED` line.
- Entities through `tools/scaffold.sh`, never by hand.
- `ProjectSettingsBody` gains a member: update its callers (`Tcms.Server/Seeding/`) so the solution
  builds.
- The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains `release_area` and the four columns.
- **Not in B1:** behaviour (B2, B3).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/041-cut-a-release.md` has a `TP-` scenario for each of AC1–AC18, each
bound to its executor (Q1 for the API-observable ones; B2 for the split table; T1 for AC15; FE1, FE2 and
G1's walk for AC10 and J1–J3), the harness looked up from the repo, Definition of Ready and Done.
**Depends on:** none (D9).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k.
Plan §2, §4 5k. `backend/tests/Tcms.IntegrationTests/Harness/` ~8k. Plan created 3k; read-back 6k;
churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- **Not in TD1:** cases (TD2) and tests (Q1, B2, T1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/041-cut-a-release.md` holds a case for every one of AC1–AC18 and a
journey case for J1–J3, each citing `docs/specs/2026-12-20-cut-a-release-design.md AC<k>` and its `TP-`
row, with worked examples as literals.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~6k; spec `## Acceptance criteria`, `## Data flow`, `## Error
handling`, `## Experience` ~14k; suite 8k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Boundaries and tables: areas of 9, 10 and 19 issues at limit 9; limits 1, 100 and none; a story with
  tasks in, targeting, and absent; hold back one, a story, everything; cut with 0 and 1 issue; owner
  carried, previous owner gone from the project, area new this release; a title edit and an added issue
  between preview and confirm.
- **Not in TD2:** automation.

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Cut/` holds acceptance tests for AC1–AC9,
AC11–AC14 and AC16–AC18, each citing its `AC<k>` and `TP-` id, each red for its recorded reason (`501`,
or a delete or a racing merge that is not yet refused).
**Depends on:** TD2 (the worked examples), B1 (the stubs, the schema).
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows and TD2's examples 12k; spec
`## Acceptance criteria`, `## API surface` 12k; plan §2 3k. Harness and `Acceptance/Stacks/`,
`Acceptance/Sorting/` as patterns ~22k. Six classes and a fixture 18k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Cut."`;
every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a
wrong path is a wiring defect to fix here.

- Classes: `CutTests` (AC1, AC3, AC6, AC7, AC18), `CutPreviewTests` (AC2, AC4, AC5), `FrozenListTests`
  (AC8: include, stack change, delete, and a merge sent while a cut's transaction is open),
  `ReleaseContentsTests` (AC9, AC14, AC16, AC17), `ReleaseAreaTests` (AC11, AC13), `AreaSplitTests`
  (AC12, and AC13's limit, through `cutRelease` and the settings endpoint).
- A Member, an assistant token and a CI token each try to cut.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), the split's unit table (B2), fixing anything.

### B2 — the preview, the cut and the split

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getCutPreview`, `cutRelease` and `getReleaseContents` work per plan §2; `AreaSplit`
passes plan §2's table in `tests/Tcms.Tracker.UnitTests/Releases/AreaSplitTests.cs`; a cut emits the
span `tracker.release.cut` and the counter `tcms.tracker.releases.cut` and logs one line; the project setting
reads and writes `releaseAreaLimit`. Q1's `CutTests`, `CutPreviewTests`, `AreaSplitTests` and
`ReleaseContentsTests` are green.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 4k; spec
`## Data flow`, `## API surface`, `## Error handling` 8k. 036's `ReleaseService.cs`, `ReadinessService.cs`
(the counted set), `NextVersion.cs`, 040's issue values, `WriteTransaction.cs`, `ProjectSettingsService.cs`
~30k; Q1's classes ~12k. Six files created 16k; a unit test class 4k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~AreaSplit|FullyQualifiedName~CutRules"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Cut.CutTests|FullyQualifiedName~.Acceptance.Cut.CutPreview|FullyQualifiedName~.Acceptance.Cut.AreaSplit|FullyQualifiedName~.Acceptance.Cut.ReleaseContents|FullyQualifiedName~.Schema."`,
`dotnet test tests/Tcms.ArchitectureTests`, then the floor over `AreaSplit.cs`, `CutRules.cs`,
`ReleaseCutService.cs`, `ReleaseContentsReader.cs` and the Project files it changed.

- `uq_release_open_per_stack` is checked row by row: save the old release as `CUT` before inserting the
  new one.
- The counted set is 036 B4's predicate; do not write a third one.
- `Tcms.Tracker` reads the limit through a public interface of `Tcms.Project`, never its entity.
- `ReleaseContents` for an open release has no release areas and every issue in part 1.
- **Not in B2:** owners and parts, the frozen delete, the membership lock (B3).

### B3 — owners and parts, the frozen list, the racing merge

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `setReleaseArea` and `moveReleaseIssue` work; `Release` and `ReleaseSummary` carry
`cutBy`; deleting an issue of a cut or closed release answers `422 release-frozen`; every membership write
takes plan §2's lock. All of Q1's tests are green.
**Depends on:** B2 (same solution; cut releases exist).
**Budget:** ~120k. Floor 25k; skill `be-dotnet` 8k. Plan §2 3k; spec `## API surface`, `## Error
handling` 6k. `ReleaseMembership.cs` (037), `IssueWriteService.cs`, `ReleaseService.cs`,
`ReleaseCutService.cs` ~24k; Q1's two classes ~8k. Two files created 8k, changes 8k, a test 3k; read-back
10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Cut.|FullyQualifiedName~.Schema."`,
then the floor over the files it changed.

- `FOR SHARE` needs raw SQL; run it inside the writer's transaction and check the SQL EF sends, since a
  composed query may wrap it in a subquery.
- A part left with no issue is deleted with its owner and name; numbers are not renumbered.
- **Not in B3:** the screens, CLI, MCP.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms release cut STACK [--hold KEY…] [--next-version V] [--next-date D] [--yes]` prints
the preview and cuts; `tcms release show` groups a cut release as the page does; `tcms release area` sets
an owner and name; `tcms release move-part` moves an issue; `tcms_read_release` returns the contents and
`tcms_write_release` gains `set-area` and `move-part`. AC15 is covered by package tests through the
contract fixtures; the surface spec lists the change.
**Depends on:** B3 (the server the surface describes).
**Budget:** ~120k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 5k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~18k; `packages/mcp/src/reads.ts`,
`writes.ts` release tools ~16k. Changes 16k; tests 10k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`,
then the floor over the files it changed.

- `release cut` without `--yes` asks before it cuts; with no terminal it refuses without `--yes`.
- MCP gets no cut: an assistant holds no `release:cut`.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- **Not in T1:** the web app.

### FE1 — the cut page, the Cut button, the limit

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screens S1, S3 and S4 work: a Manager cuts from the board or the release page through
the cut page, holds issues back, adds a waiting one, sees what needs a look, and survives
`release-changed`; Settings → Stacks sets the limit. RTL journey tests prove J1 and that a Member sees no
Cut button.
**Depends on:** C1 (the contract), B3 (the server; FE runs against it in G1).
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 8k; `ReleaseDetailPage.tsx`,
`ProjectBoardView.tsx`'s group head, `StacksSettingsPage.tsx`, `api/queries/releases.ts`, `keys.ts`,
`router.tsx`, `lib/permissions.ts` ~35k; fixtures 6k. Page and queries 18k; changes 8k; tests 14k;
read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases src/features/board src/features/settings src/app)`,
then the floor over the files it changed.

- The route is `/projects/:projectId/releases/:releaseId/cut`; `routeMeta.test.ts` reads the route table.
- One `keys` factory in `keys.ts`; a cut invalidates the releases, stacks, board and release queries.
- Ticks survive a `release-changed` reload for the keys still listed.
- **Not in FE1:** the cut release's page (FE2).

### FE2 — the cut release's page

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screen S2 works for a cut or closed release: grouped by audience and area with
counts, filters and search in the URL, "Mine" and "Nobody", owner and part name editing, move to another
part, tasks under their story, **No audience** and **No area** last. RTL journey tests prove AC9, AC10, J2
and J3.
**Depends on:** FE1 (queries; same tree).
**Budget:** ~130k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Acceptance criteria` 8k;
`ReleaseDetailPage.tsx`, `lib/labels.ts`, F7's suggested mark, a filter-in-URL page as the pattern ~28k.
Two components 16k; changes 6k; tests 14k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/board src/features/settings src/app)`,
then the floor over the files it and FE1 changed.

- Grouping and filtering are pure functions with their own tests; the component only renders them.
- One area can appear under two audiences: it shows the same owner in both, and changing one changes both.
- **Not in FE2:** verdicts and states (F10), the dependency warning (F9).

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally these are green: the .NET solution's build with warnings as errors and every test
project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and
release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds
the span, its log line and the counter. TD1's Definition of Done is checked line by line. J1–J3 are walked on the local
stack, or listed as unverified in `Status:`.
**Depends on:** FE2, T1.
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §4, D3–D5 4k; TD1's
Definition of Done 3k. Gate output and the fix loop (12k + 2k × 11) 34k; fixes ~22k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/041/base PLAN_HEAD=refs/plan-queue/041/head
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel041)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke: the
local stack up, `tests/Tcms.IntegrationTests` filtered to `.Acceptance.Cut.` with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh`, and confirm the span
`tracker.release.cut`, a log line with its trace id and the counter `tcms.tracker.releases.cut`. The fix loop: reproduce
each failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to
close. A Q1 test you believe wrong stays red as a dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, then J1–J3 as a
  Manager and as a Member.
- **Not in G1:** feature work, product documentation (DOC1).
- **First (D8):** `scripts/plan-integrate.sh 041 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/041/base` against `refs/plan-queue/041/head`. `scripts/plan-integrate.sh 041 lock` before the walk and the telemetry smoke, the only steps on fixed ports. **Last:** `scripts/plan-integrate.sh 041 done`, also before stopping BLOCKED.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the release guide in `docs/business-model/` describe the cut,
holding back, the cut release's page, area owners and parts, the limit, and the CLI and MCP commands, as
the code at HEAD does; `docs/deliveries/041-cut-a-release.md` states what people can do now, what works
differently (a cut release's issues cannot be deleted; a cut is not undone) and which acceptance criteria
were not delivered.
**Depends on:** G1.
**Budget:** ~100k. Floor 25k; skills `product:doc-business-model` 8k, `product:business-documentation`
8k; `docs/business-model/INDEX.md` and the guide ~10k; `docs/features.md` release sections ~8k; code at
HEAD ~14k; changes 8k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- Glossary rows *Release area*, *Part*, *Area owner* and *Held back* (2026-12-20) gain their "Called in
  code".
- This task deletes the last prompt block, so it files the plan (Close-out step 8).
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

Run them top to bottom, one session each; every block is complete on its own, and every gate runs locally.
Nothing here starts until plans 036, 037, 038 and 040 are built. TD1 and TD2 run beside C1 and B1 (D9); T1 runs beside FE1 and FE2; everything
else is in order.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~100k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~110k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | B1, TD2 | — | ~150k |
| B2 | `be` | `be-dotnet` | Q1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~120k |
| T1 | `ts` | `tooling-engineer` | B3 | FE1, FE2 | ~120k |
| FE1 | `fe` | `fe-react` | B3 | T1 | ~140k |
| FE2 | `fe` | `fe-react` | FE1 | T1 | ~130k |
| G1 | `be` | `be-dotnet` | FE2, T1 | — | ~140k |
| DOC1 | `docs` | `documenter` | G1 | — | ~100k |

All twelve prompts are live.

---

### C1 — the contract: the cut, the release's contents, owners, parts, the limit (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/041-cut-a-release.md.

Deliverable: docs/specs/openapi.yaml carries the spec's `## API surface`: the five operations of its
endpoint map, its shared schemas, cutBy on Release and ReleaseSummary, releaseAreaLimit on
ProjectSettings (required) and ProjectSettingsUpdate (optional), and 422 on deleteIssue. Both TypeScript
copies are regenerated, both fixture factories build the new shapes, and the web app builds.

Read, in this order:
1. CLAUDE.md ("Working agreement").
2. The plan: §2 (names, problem types), task C1.
3. docs/specs/2026-12-20-cut-a-release-design.md: `## API surface`, `## Error handling`.
4. docs/specs/openapi.yaml: the release paths and schemas, /projects/{projectId}/settings, deleteIssue.
5. The plan: "Close-out — every task".

Traps:
- This plan waits for plans 036, 037, 038 and 040: with no `Stack` or `SortingField` schema in
  openapi.yaml, stop with "PLAN_QUEUE: BLOCKED plans 036, 037, 038 and 040 are not built".
- Every schema and inline object needs `required`; nullable members are required and nullable.
- releaseAreaLimit is optional in the update: absent keeps the stored value, null turns splitting off. Say
  so in its description.
- Regenerate both copies (frontend and packages/client). The C# models are B1's.

Gate: own tests
  (cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)
  (cd frontend && npm ci && npm run build && npx vitest run src/features/settings src/features/releases)
Do not run the unfiltered suites.

Commit: `feat(contract): cut a release, its contents, owners and parts (041 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V26, scaffolded entities, contract models, 501 stubs (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/041-cut-a-release.md.

Deliverable: backend/db/migrations/V26__release_cut.sql creates what the spec's `## Data model` says and
applies after V25; release_area is forced-RLS and passes SchemaConventionTests; uq_release_area refuses a
second "No area" part 1 of one release (a test in Schema/); the C# models are regenerated; the five new
operations answer 501; the build is green.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, D1, D2, task B1.
3. The spec: `## Data model`.
4. backend/db/migrations/V19__stacks.sql (the RLS block and grants to copy), V1's project_settings,
   backend/tests/Tcms.Server.UnitTests/ContractStubEndpointsTests.cs.
5. The plan: "Close-out — every task".

Traps:
- Without backend/db/migrations/V*__issue_sorting.sql, stop with
  "PLAN_QUEUE: BLOCKED plans 036, 037, 038 and 040 are not built".
- The unique index is NULLS NOT DISTINCT, or "No area" gets two part 1 rows.
- Entities through tools/scaffold.sh, never by hand.
- ProjectSettingsBody is a positional record: its callers in Tcms.Server/Seeding must change with it.
- Update the ERD (docs/specs/2026-07-30-tcms-erd.md).

Gate: own tests
  cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.ContractGen.Tests
  dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"
  dotnet test tests/Tcms.ArchitectureTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."

Commit: `feat(tracker): V26 release areas and the cut's columns, 501 stubs (041 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/041-cut-a-release.md.

Deliverable: docs/test-plans/041-cut-a-release.md has a TP- scenario for each of AC1–AC18, each bound to
its executor (Q1 for the API-observable ones; B2 for the split table; T1 for AC15; FE1, FE2 and G1's walk
for AC10 and J1–J3), the harness looked up from the repo, Definition of Ready and Done.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4, D3, task TD1.
3. docs/specs/2026-12-20-cut-a-release-design.md: `## Acceptance criteria`, `## Testing`,
   `## API surface`.
4. backend/tests/Tcms.IntegrationTests/Harness/ and the newest Acceptance/ folder.
5. The plan: "Close-out — every task".

Traps:
- There is no browser e2e project: UI criteria are Vitest + RTL and a manual walk.
- AC8's racing merge needs its own scenario with a named way to hold the cut's transaction open.

Gate: none — a document; your own review is the check.

Commit: `docs(qa): test plan for cutting a release (041 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/041-cut-a-release.md.

Deliverable: docs/test-cases/041-cut-a-release.md holds a case for every one of AC1–AC18 and a journey
case for J1–J3, each citing docs/specs/2026-12-20-cut-a-release-design.md AC<k> and its TP- row, with
worked examples as literals.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (the split and its table), task TD2.
3. docs/test-plans/041-cut-a-release.md.
4. The spec: `## Acceptance criteria`, `## Data flow`, `## Error handling`, `## Experience`.
5. The plan: "Close-out — every task".

Include: areas of 9, 10 and 19 issues at limit 9; limits 1, 100 and none; a story with tasks in,
targeting and absent; holding back one issue, a story, everything; cutting with 0 and 1 issue; an owner
carried, a previous owner gone from the project, a new area; a title edit and an added issue between
preview and confirm.

Gate: none — a suite of documents.

Commit: `docs(qa): test cases for cutting a release (041 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests (qa-api-dotnet, qa)

````
Depends on: B1, TD2
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/041-cut-a-release.md (skills include
`qa-dotnet:test-first`).

Deliverable: backend/tests/Tcms.IntegrationTests/Acceptance/Cut/ holds acceptance tests for AC1–AC9,
AC11–AC14 and AC16–AC18, each citing its AC<k> and TP- id, each red for its recorded reason (501, or a
delete or a racing merge that is not yet refused).

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, task Q1.
3. docs/test-plans/041-cut-a-release.md and docs/test-cases/041-cut-a-release.md.
4. The spec: `## Acceptance criteria`, `## API surface`, `## Error handling`.
5. backend/tests/Tcms.IntegrationTests/Harness/, Acceptance/Stacks/ and Acceptance/Sorting/ as patterns.
6. The plan: "Close-out — every task".

Classes: CutTests (AC1, AC3, AC6, AC7, AC18), CutPreviewTests (AC2, AC4, AC5), FrozenListTests (AC8:
include, stack change, delete, and a merge sent while a cut's transaction is open), ReleaseContentsTests
(AC9, AC14, AC16, AC17), ReleaseAreaTests (AC11, AC13), AreaSplitTests (AC12, and AC13's limit, through cutRelease and the
settings endpoint).

Traps:
- Expected values are the cases' literals, never computed by a copy of the split.
- A Member, an assistant token and a CI token each try to cut: all refused.
- Red on a compile error, a wrong URL or a 404 from a wrong path is a wiring defect: fix it.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Cut."
Every test runs and fails for its recorded reason.

Commit: `test(cut): acceptance tests, red on the stubs (041 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — the preview, the cut and the split (be-dotnet, be)

````
Depends on: Q1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/041-cut-a-release.md.

Deliverable: getCutPreview, cutRelease and getReleaseContents work per plan §2; AreaSplit passes plan §2's
table in tests/Tcms.Tracker.UnitTests/Releases/AreaSplitTests.cs; a cut emits the span tracker.release.cut
and the counter tcms.tracker.releases.cut and logs one line; the project setting reads and writes
releaseAreaLimit. Q1's CutTests, CutPreviewTests, AreaSplitTests and ReleaseContentsTests are green.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (the cut's order, the split, the part rule), task B2.
3. The spec: `## Data flow`, `## API surface`, `## Error handling`.
4. In backend/src/Tcms.Tracker: Releases/ReleaseService.cs, ReadinessService.cs (the counted set),
   NextVersion.cs, WriteTransaction.cs; Tcms.Project/ProjectSettingsService.cs.
5. The plan: "Close-out — every task".

Traps:
- uq_release_open_per_stack is checked row by row: save the old release as CUT before inserting the new.
- The counted set is 036 B4's predicate; do not write a third one.
- Tracker reads the limit through a public interface of Tcms.Project, never its entity.
- Repository reads need a transaction, or RLS returns no rows.
- An open release's contents have no release areas and every issue in part 1.
- Owners and parts, the frozen delete and the membership lock are B3's.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~AreaSplit|FullyQualifiedName~CutRules"
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Cut.CutTests|FullyQualifiedName~.Acceptance.Cut.CutPreview|FullyQualifiedName~.Acceptance.Cut.AreaSplit|FullyQualifiedName~.Acceptance.Cut.ReleaseContents|FullyQualifiedName~.Schema."
  dotnet test tests/Tcms.ArchitectureTests
  then the branch floor (§4) over AreaSplit.cs, CutRules.cs, ReleaseCutService.cs, ReleaseContentsReader.cs.

Commit: `feat(tracker): cut a release, with its preview, contents and area split (041 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — owners and parts, the frozen list, the racing merge (be-dotnet, be)

````
Depends on: B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/041-cut-a-release.md.

Deliverable: setReleaseArea and moveReleaseIssue work; Release and ReleaseSummary carry cutBy; deleting an
issue of a cut or closed release answers 422 release-frozen; every membership write takes plan §2's lock.
All of Q1's tests are green.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2 (the part rule, the membership lock), task B3.
3. The spec: `## API surface`, `## Error handling`.
4. backend/src/Tcms.Tracker: Releases/ReleaseMembership.cs, ReleaseService.cs, ReleaseCutService.cs,
   Issues/IssueWriteService.cs (DeleteAsync, and the target and stack writes).
5. The plan: "Close-out — every task".

Traps:
- FOR SHARE needs raw SQL, inside the writer's transaction; check the SQL EF sends.
- After waiting on a cut, the locking read returns no row: read once more to find the new open release.
- A part left with no issue is deleted; numbers are not renumbered.

Gate: own tests
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests
  dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Cut.|FullyQualifiedName~.Schema."
  then the branch floor (§4) over the files you changed.

Commit: `feat(tracker): area owners and parts, and a cut list that cannot change (041 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server (tooling-engineer, ts)

````
Depends on: B3
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/041-cut-a-release.md.

Deliverable: `tcms release cut STACK [--hold KEY…] [--next-version V] [--next-date D] [--yes]` prints the
preview and cuts; `tcms release show` groups a cut release as the page does; `tcms release area` sets an
owner and name; `tcms release move-part` moves an issue; `tcms_read_release` returns the contents and
`tcms_write_release` gains `set-area` and `move-part`. AC15 is covered by package tests through the
contract fixtures; docs/specs/2026-08-08-mcp-tool-and-command-surface.md lists the change.

Read, in this order:
1. CLAUDE.md.
2. The plan: task T1.
3. The spec: `## API surface`, `## Error handling`.
4. The release commands and tools in packages/cli/src/reads.ts, writes.ts, commands.ts and
   packages/mcp/src/reads.ts, writes.ts.
5. The plan: "Close-out — every task".

Traps:
- `release cut` asks before cutting; with no terminal it refuses without --yes.
- MCP gets no cut: an assistant holds no release:cut.
- Build the packages in the root script's order (`npm run build`), never `--workspaces`.
- Regenerate packages/gateway/src/tools.generated.json when it exists, as plan 040 T1 did.
- Another task may be running in frontend/: stage and touch only packages/ and the surface spec.

Gate: own tests
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)
  then the branch floor (§4) over the files you changed.

Commit: `feat(cli,mcp): cut a release and work its areas (041 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the cut page, the Cut button, the limit (fe-react, fe)

````
Depends on: B3
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/041-cut-a-release.md.

Deliverable: spec screens S1, S3 and S4 work: a Manager cuts from the board or the release page through
the cut page, holds issues back, adds a waiting one, sees what needs a look, and survives
release-changed; Settings → Stacks sets the limit. RTL journey tests prove J1 and that a Member sees no
Cut button.

Read, in this order:
1. CLAUDE.md ("Frontend").
2. The plan: task FE1.
3. The spec: `## Experience` (S1, S3, S4, J1), `## Error handling`.
4. frontend/src/features/releases/ReleaseDetailPage.tsx, features/board/ProjectBoardView.tsx (the In
   release group head), features/settings/StacksSettingsPage.tsx, api/queries/releases.ts and keys.ts.
5. The plan: "Close-out — every task".

Traps:
- Route /projects/:projectId/releases/:releaseId/cut; routeMeta.test.ts reads the route table.
- One keys factory; a cut invalidates releases, stacks, board and release queries.
- Ticks survive a release-changed reload for the keys still listed.
- Never build your own QueryClient in a test.
- Another task may be running in packages/: touch only frontend/.

Gate: own tests
  (cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases src/features/board src/features/settings src/app)
  then the branch floor (§4) over the files you changed.

Commit: `feat(web): cut a release from the board and the release page (041 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — the cut release's page (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/041-cut-a-release.md.

Deliverable: spec screen S2 works for a cut or closed release: grouped by audience and area with counts,
filters and search in the URL, "Mine" and "Nobody", owner and part name editing, move to another part,
tasks under their story, No audience and No area last. RTL journey tests prove AC9, AC10, J2 and J3.

Read, in this order:
1. CLAUDE.md ("Frontend").
2. The plan: task FE2.
3. The spec: `## Experience` (S2, J2, J3), `## Acceptance criteria` AC9–AC14.
4. features/releases/ReleaseDetailPage.tsx as FE1 left it, lib/labels.ts, the issue page's suggested mark.
5. The plan: "Close-out — every task".

Traps:
- Grouping and filtering are pure functions with their own tests.
- One area under two audiences shows one owner; changing it changes both.
- Filter state lives in the URL, not in state.
- A cut release with no release areas (imported) still renders, one part per area, no owner control for a
  closed one.

Gate: own tests
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/board src/features/settings src/app)
  then the branch floor (§4) over the files you and FE1 changed.

Commit: `feat(web): the cut release, grouped for testers (041 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (be-dotnet, be)

````
Depends on: FE2, T1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/041-cut-a-release.md.

Deliverable: locally these are green: the .NET build with warnings as errors and every test project (Q1
included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release pack.
Branch coverage ≥ 80% over the plan's changed files in each stack. The telemetry smoke finds the span
tracker.release.cut, its log line and the counter tcms.tracker.releases.cut. TD1's Definition of Done is checked line by line. J1–J3 are walked on the local
stack, or listed as unverified in Status.

First (D8): `scripts/plan-integrate.sh 041 start`. It records this plan's own diff as refs/plan-queue/041/base..head, merges `master` into this branch and renumbers this plan's migration past `master`'s highest, listing the references to fix. Exit 3 means conflicts wait: resolve them as it prints — the contract by hand keeping both sides, then regenerate the three copies (never hand-merge a generated file); code keeps both sides' behaviour — and run it again. A conflict you cannot resolve keeping both: run `scripts/plan-integrate.sh 041 done`, then stop with `PLAN_QUEUE: BLOCKED integration conflict in <files>`.
Every coverage filter diffs refs/plan-queue/041/base against refs/plan-queue/041/head, never against HEAD: after the merge HEAD holds other plans' files.
Before the walk and the telemetry smoke — the only steps that bring the compose stack up on fixed ports — `scripts/plan-integrate.sh 041 lock` (it may wait for another plan's G1). The test runs need no lock.
Last, after your commit: `scripts/plan-integrate.sh 041 done`, which releases the lock.

Read, in this order:
1. CLAUDE.md.
2. The plan: §2, §4, D3–D5, task G1 (its gate commands).
3. TD1's Definition of Done in docs/test-plans/041-cut-a-release.md.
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

Commit: `chore: cutting a release, gated whole (041 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/041-cut-a-release.md.

Deliverable: docs/features.md and the release guide in docs/business-model/ describe the cut, holding
back, the cut release's page, area owners and parts, the limit, and the CLI and MCP commands, as the code
at HEAD does; docs/deliveries/041-cut-a-release.md states what people can do now, what works differently
(a cut release's issues cannot be deleted; a cut is not undone) and which acceptance criteria were not
delivered.

First (D8): `git merge --no-edit master`. Resolve a conflict in `docs/` keeping both sides; a conflict outside `docs/` → `PLAN_QUEUE: BLOCKED integration conflict in <files>`. Document only this plan's feature, as HEAD holds it after the merge.

Read, in this order:
1. CLAUDE.md.
2. The plan: every As built note, task DOC1.
3. The spec: `## Goal`, `## Acceptance criteria` — for purpose, never as proof of what was built.
4. docs/business-model/INDEX.md, the release guide, docs/features.md's release sections, then the code.
5. The plan: "Close-out — every task".

Traps:
- What was not built is listed under Not delivered, never described as built.
- The glossary rows Release area, Part, Area owner and Held back gain "Called in code".

Gate: own tests — the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: cutting a release (041 DOC1)`.
This task deletes the last prompt block: file the plan (Close-out step 8).
Close out per the plan's "Close-out — every task" before you stop.
````
