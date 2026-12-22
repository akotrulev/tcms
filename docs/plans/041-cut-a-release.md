# 041 — Cut a release — plan (2026-12-20)

**Goal:** A Manager cuts a stack's open release: its list is fixed, the next release opens at the same
moment, and testers get one page of the cut release grouped by audience and area, each issue with its
plain summary and each area with an owner, large areas split into parts. Spec:
`docs/specs/2026-12-20-cut-a-release-design.md` (system plan 024, F8).

**Status:** Built: C1, B1, TD1, TD2, Q1, B2, Q2, B3, Q3, Q4, T1, FE1, FE2 and G1 (2026-12-22): the whole set ran once
over the integrated tree, the migration is `V36`, branch coverage is .NET 91.2%, web 91.1% and packages 95.6% of the
changed lines (D27). Next: DOC1. Red, all from earlier plans and left for the user (D26): 13 integration tests (038 D17,
D20; 040 D26, D27, D29) and one web test (050 D17). Built but unverified: J1–J3 are proven only by fetch-double RTL
tests, never driven against the server; no web page, CLI or MCP command has called it, and nothing was looked at in a
browser; no test asserts the span `tracker.release.cut`, the counter `tcms.tracker.releases.cut`, the cut's log line or
the areas' one; only a merge is raced against a cut (no include, edit, exclude, move, delete or stack archive during
one, and no two area writes at once); a move in an area with no `release_area` row, and a retired area there, against a
database; `packages/gateway` was not run. Open for the user or the spec owner: D25 (a parent change on a cut release is
not refused) and OQ4 (a plain Manager has no credential for AC15's command-line cut). Minor defects accepted: renaming a
part whose owner has left the project is refused `400`; `release cut` has no `Idempotency-Key`, so repeating it after a
lost answer cuts the next release; a closed release imported after a cut leaves the next cut no owner to carry.

**Runs after:** 040

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. The API criteria are tests in the
temporary projects `Tcms.Acceptance.041Q1` and `Tcms.Acceptance.041Q2` (G1 folds them into
`Tcms.IntegrationTests`), AC15 is package tests (Q4), and the page's criteria AC9 and AC10 and the
journeys J1–J3 are Vitest + RTL journey tests written once, in Q3 (D11). There is no browser e2e suite,
and no task drives a journey by hand (D3, D10).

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
| Migration | ~~`V26__release_cut.sql`~~ → `V36__release_cut.sql` (renumbered by G1, D8) |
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
| TD1, TD2 | `docs/test-plans/041-cut-a-release.md`, `docs/test-cases/041-cut-a-release.md` |
| Q1 | `backend/tests/Tcms.Acceptance.041Q1/` (project file, `QSuiteSetup.cs`, `CutTests.cs`, `CutPreviewTests.cs`, `ReleaseContentsTests.cs`, `AreaSplitTests.cs`, helpers named `Cut…`); nothing outside it |
| B2 | `Tcms.Tracker/Releases/AreaSplit.cs`, `CutRules.cs`, `ReleaseContentsReader.cs`, `ReleaseCutService.cs`, `ReleaseCutEndpoints.cs`, `CutBody.cs`; `TrackerTelemetry.cs`; `Tcms.Project` settings body, service and a public limit reader; `tests/Tcms.Tracker.UnitTests/Releases/` (`AreaSplitTests.cs`, `CutRulesTests.cs`) |
| Q2 | `backend/tests/Tcms.Acceptance.041Q2/` (project file, `QSuiteSetup.cs`, `FrozenListTests.cs`, `ReleaseAreaTests.cs`, helpers named `Area…`); nothing outside it |
| B3 | `Tcms.Tracker/Releases/ReleaseAreaService.cs`, `ReleaseAreaEndpoints.cs`, `ReleaseMembership.cs`, `ReleaseService.cs` (`cutBy`); `Issues/IssueWriteService.cs`; `tests/Tcms.Tracker.UnitTests/Releases/` (`ReleaseAreaServiceTests.cs`, `ReleaseMembershipTests.cs`) |
| Q3 | `frontend/src/features/releases/CutJourneys.test.tsx` (new; read-only to FE1 and FE2) |
| Q4 | `packages/cli/src/releaseCut.acceptance.test.ts`, `packages/mcp/src/releaseCut.acceptance.test.ts` (new; read-only to T1) |
| T1 | `packages/cli`, `packages/mcp` (its own tests in `releaseCut.test.ts` beside each), `packages/gateway/src/tools.generated.json`, `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` |
| FE1 | `api/queries/releases.ts`, `keys.ts`, `index.ts`; `features/releases/CutReleasePage.tsx` (new) and its test, `ReleaseDetailPage.tsx` (the Cut button); `features/board/ProjectBoardView.tsx`; `features/settings/StacksSettingsPage.tsx`; `app/router.tsx` |
| FE2 | `features/releases/ReleaseContentsView.tsx` (new), `releaseFilters.ts` (new) and their tests, `ReleaseDetailPage.tsx`; `lib/labels.ts` |
| G1 | moves `backend/tests/Tcms.Acceptance.041Q1/` and `…Q2/` into `backend/tests/Tcms.IntegrationTests/Acceptance/Cut/`; fixes of what the whole set finds |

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
# A backend Q task (Q1, Q2): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.041Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.041Q<n> --no-build --list-tests

# A backend implementation task (B2, B3): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests --filter "<its own test classes>"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.041Q<n>                                 # needs Docker
dotnet test tests/Tcms.ArchitectureTests                                  # static: module references

# The web Q task (Q3): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/CutJourneys.test.tsx)
# A web implementation task (FE1, FE2): build, lint, its own component tests, its Q3 tests by name
(cd frontend && npm run build && npm run lint && npx vitest run <its own test files> src/features/releases/CutJourneys.test.tsx -t "<its Q3 names>")

# The packages Q task (Q4) lists; T1 builds, lints and runs its own tests and Q4's files
(cd packages && npm ci && npm run build && npx vitest list --root cli src/releaseCut.acceptance.test.ts && npx vitest list --root mcp src/releaseCut.acceptance.test.ts)
```

**Coverage floor.** ≥ 80% of branches over the plan's code, measured once, in G1 (its commands are
there). A task designs its unit tests branch by branch against that floor and measures nothing.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green,
and nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance
tests beside the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web and the
CLI have met the contract's fetch doubles and never the server, and coverage has not been measured. After
B1 the schema is new and the five operations answer `501`. After B2 a Manager can cut through the API, but
a merge racing a cut can still land in the cut release and an issue of a cut release can still be
deleted, until B3. No screen cuts or shows a cut release until FE1 and FE2.

## Decisions

**D1 — Plans 036, 037, 038 and 040 are prerequisites.** Stacks and releases, the board's release groups
and `ReleaseMembership`, the waiting mark, and the issue's area, audience and summary are theirs. B1 stops
with `PLAN_QUEUE: BLOCKED plans 036, 037, 038 and 040 are not built` when
`backend/db/migrations/V*__issue_sorting.sql` is missing. Cost: the queue must run them first.

**D2 — Migration `V26`, additive.** `V19`–`V25` are those plans'. Cost: none.

**D3 — No browser e2e suite; ~~J1–J3 are RTL journey tests in FE1 and FE2 plus a manual walk in G1.~~ → superseded 2026-12-22 by D10 and D11: J1–J3 are Q3's RTL journey tests, and nobody walks them.** The repository has no Playwright harness. Cost: none.

**D4 — The gate task is `be-dotnet`'s.** What can go wrong worst here is the cut's transaction. Cost: a
front-end failure found in G1 is fixed by a backend-specialist session; G1's prompt carries the frontend
traps.

**D5 — Cited paths are `master`'s.** This plan was written on a branch behind it; a task that finds no
`backend/src/` is on the wrong base and stops.

**D6 — The spec file is dated, not numbered**, as plan 036 D1. Cost: none.

**D7 — Runs after 040 (2026-12-21).** D1 stands: the cut reads 040's area, audience and summary. Plan Queue starts this plan when it merges (`**Runs after:**` above), and it runs beside plan 050, each in its own worktree. C1 and B1 look for that plan' migrations by name, `V*__<name>.sql`, since a number can change at integration (D8). Cost: none; the order stays the system plan's (024 §5) wherever a dependency is real.


**D8 — G1 integrates `master` first; the migration number is provisional (2026-12-21).** Plans run beside each other, so G1 opens with `scripts/plan-integrate.sh 041 start`: it records this plan's own diff as `refs/plan-queue/041/base..head`, merges `master` into the plan branch, and renumbers this plan's migration past the highest `master` holds (D2's number is the pre-assigned one). ~~Only the steps that bring the compose stack up on fixed ports (the walk, the telemetry smoke) take the machine-wide stack lock, with `scripts/plan-integrate.sh 041 lock`; the test runs use Testcontainers' free ports and go beside another plan's G1.~~ → superseded 2026-12-22 by D10: no compose stack is used any more, so G1 never takes the stack lock; its test runs use Testcontainers' free ports and go beside another plan's G1. Conflicts: the contract is resolved keeping both sides and the three copies regenerated, never hand-merged; code keeps both sides' behaviour, proven by the whole set that follows, which runs every merged plan's tests. Coverage diffs the recorded refs, not `HEAD`. G1 ends with `scripts/plan-integrate.sh 041 done`; DOC1 merges `master` again before it writes. Rules: `docs/specs/parallel-work-rules.md`, "Plans in parallel". Cost: G1 may resolve another plan's conflicts, and fixes the references to a renumbered migration.

**D9 — TD1 and TD2 run beside C1 and B1 (2026-12-21).** They read the spec, the plan and the test harness, nothing C1 or B1 writes, so they start with the plan and write only their own documents. ~~Q1 still waits for TD2 and B1, and the implementation for Q1: the acceptance tests stay written before the code they prove.~~ → superseded 2026-12-22 by D10: TD2 blocks nothing, and a Q task waits for TD1 and the contract and stubs only. Cost: none.

**D10 — Plan format v7: tests one task ahead (2026-12-22).** Order: C1 and B1 (the contract, the schema, the `501` stubs) with TD1 and TD2 beside them; then every implementation task has its own Q task and depends on it, never on a later one: Q1 (B2's tests) first, then B2 beside Q2 (B3's tests), then B3 beside Q3 (the web journeys) and Q4 (the package tests); T1 after Q4, FE1 and FE2 after Q3. A Q task depends on TD1 and on the contract and stubs (B1 for the API, C1 for the web and the packages), never on an implementation task; TD2 blocks nothing and a Q task reads its cases only if they have landed. Each backend Q task writes a compile unit of its own, `backend/tests/Tcms.Acceptance.041Q<n>/`, as `docs/specs/parallel-work-rules.md` ("Tests one task ahead of the code") says: it references the `Tcms.IntegrationTests` project for the harness, holds one `QSuiteSetup` shim, uses the namespace `Tcms.IntegrationTests.Acceptance.Cut`, keeps its helpers inside the project and stays out of `Tcms.slnx`. A Q task builds and lists its tests (`--no-dependencies`, then `--no-build --list-tests`), runs none, and asserts behaviour a stub cannot give, never `501` or the not-implemented slug. B2 and B3 run their own Q project first and repair its wiring only, naming each repair in `As built`. G1 folds both projects into `Tcms.IntegrationTests/Acceptance/Cut/` (a move, no assertion changes; shim and projects deleted) before the whole set. The old Q1 kept its id and is narrowed to B2's tests; its criteria are re-bound: Q1 holds AC1–AC7, AC9, AC11 (the owner carried at the cut), AC12, AC13 (the limit), AC14 and AC16–AC18; Q2 holds AC8, AC11 (set, take, clear) and AC13 (name, move); Q3 holds AC9 and AC10 as the page shows them, and J1–J3; Q4 holds AC15. No task checks anything by hand: no walk of J1–J3, no local stack, no telemetry smoke, no endpoint called by hand. A telemetry signal is named in its task's `As built`, asserted by a test where one exists, and otherwise listed in `Status:` as built but unverified. Every task's gate is its own tests; coverage is measured once, in G1. Cost: a Q task writes against a stub it cannot run, so a wrong path or fixture is found by the task that first runs the test (a wiring repair), and a test believed wrong stays red until G1 resolves it with the user; two Q projects mean a fold step and a possible helper-name clash in G1 (Q1's helpers are `Cut…`, Q2's `Area…`); no journey is ever driven against the real server.

**D11 — One web Q task and one packages Q task (2026-12-22).** `tsc -b` and Vitest compile everything under `frontend/src/`, so two web Q tasks, or a web Q task beside an `fe` task, would build each other's half-written tests. Q3 writes every `fe` task's journeys (J1–J3 and the page criteria AC9 and AC10) in one file, `CutJourneys.test.tsx`, drives the screens through the app's router and the contract's fixtures (never an import of a file FE1 or FE2 creates), runs beside backend tasks only, and lands before FE1 starts; FE1 and FE2 both depend on it. FE1 and FE2 no longer write journey tests: they turn Q3's green (FE1 J1 and the Member test, FE2 AC9, AC10, J2, J3) and write their own component tests. Q4 does the same for `packages/` and never runs beside T1. Cost: Q3 is written before either screen exists, so a test naming a control is wired to the spec's `## Experience`, and a label FE1 or FE2 chooses differently is a wiring repair they name in `As built`.

**D12 — Client tasks bind to the contract, not to B3 (2026-12-22).** T1, FE1 and FE2 read `openapi.yaml` and the fixtures C1 built, and their tests use fetch doubles checked against it, so none waits for the server task behind its endpoint; each shares no file and no build tree with B3. G1 waits for B3, T1 and FE2. Cost: until G1 nothing shows the web app or the CLI working against the real server; `Tcms.ContractTests` and the whole set in G1 are what catch a drift between the contract and the server.

**D13 — Cut and area inputs are required and nullable (2026-12-22, C1).** The spec's `## Shared schemas`
writes `nextVersion?` and `nextTargetDate?` (and `areaId?`, `ownerId?`, `name?`), and also says nullable
members are required and nullable. Read as optional, a client may leave them out; read as required, it
sends `null`. C1 took the second for `CutInput` and `ReleaseAreaInput`: it is the plan's rule, and
`setReleaseArea` states the owner and name "as they should now be", where an absent member has no safe
reading. `releaseAreaLimit` in the settings update stays optional, as the spec says. Cost: every caller of
`cutRelease` sends all four members.

**D14 — The contents list what is in the release, not what only targets it (2026-12-22, C1).** The spec
says the issues are "the counted set" and defines it over issues *in* the release; plan 036 B4's counted
set, which B2 is told to reuse, holds targeting and in. The contract says **in** (`releaseState` `IN`), an
open release included: targeting issues move at the cut, the preview counts them as `targetingCount`, and
`seenKeys` would otherwise name issues that do not go to testing. So a task that is in while its story only
targets is listed on its own. Cost: B2 applies the counted predicate over the `IN` issues only.

**D15 — `YamlDotNet` 18.1.2 (2026-12-22, B1).** The solution was red on arrival: advisory
GHSA-r5w3-c3gf-w53h (updated 2026-12-21, patched in 18.1.2) failed restore with `NU1903` for the pinned
18.1.1 and for NSwag's transitive 16.3.0, so the contract generator could not run. A red build is normally
reported, not absorbed; B1 took it because its gate needs that build. `Directory.Packages.props` pins
18.1.2 and `tools/Tcms.ContractGen` references it directly. Cost: two files outside §3's row; `master`
has the same red until this merges, and G1's merge keeps the higher version if `master` bumped it too.

**D16 — Until B2, a settings update accepts `releaseAreaLimit` and stores nothing (2026-12-22, B1).** §3
gives the settings body and service to B2, while B1's block has the body gain the member. B1 added it as a
`JsonElement` (absent, `null` and a number are three answers) and left validation and the write to B2.
Cost: between B1 and B2 a sent limit is silently ignored.

**D17 — The cut page names a floor for the parts, not their number (2026-12-22, FE1).** Spec S1 says "will
split into n parts". The split keeps one parent's issues together and `ReleaseIssue` names no parent, so the
page cannot compute it. It says "<area> will split into at least n parts", n being the issues going to testing
over the limit, rounded up. Adding the parent or the part count to the preview is a contract change. Cost: the
cut can make more parts than the figure shown.

**D18 — "Nothing to cut" on the board is asked of the whole stack (2026-12-22, FE1).** Spec S3 says the
button is disabled when the group is empty. With swimlanes a group is one lane's share, and under a filter a
group can be empty only because its cards are hidden. It is disabled when no lane holds a card of that stack
in release and no filter is applied. Cost: under a filter it can lead to a cut page that says "Nothing to
cut".

**D19 — MCP reads the contents grouped and paged, not as served (2026-12-22, T1).** The plan says
`tcms_read_release` "returns the contents". One reading is `ReleaseContents` verbatim, as `readiness` is
answered; the other is the page's grouping with names, which the spec's AC15 asks for ("grouped as the
page is") and whose names are what `set-area` takes. T1 took the second, with the issues paged in page
order (default 25, the tool's `page`/`size`), and `move-part` answers only where the issue landed. The
command line's `--json` stays verbatim, and on a cut or closed release `release show --json` prints
`ReleaseContents` in place of the readiness. Cost: an assistant reading a large release pages it.

**D20 — No request changes an issue's type, so its refusal is not tested (2026-12-22, Q2).** The spec's
`## Error handling`, TP-026 and TC-CUT-039 say changing an issue of a cut release to an epic is
`422 release-frozen`; `IssueUpdate` has no `typeId` (`openapi.yaml:21903`). One reading: the list cannot change
that way, so there is nothing to build or assert. The other: the contract should take a type change and refuse
it here, which is a contract change no task of this plan makes. Q2 took the first. Cost: a later type change
could reach a cut release with no acceptance test to stop it.

**D21 — "part n of m" counts to the area's highest part number (2026-12-22, FE2).** Spec S2 says "part n of
m" and the contract lets a part left empty be removed while the others keep their numbers. m can be the number of
parts listed, or the highest number. FE2 took the highest, as T1's `groupContents` does, so the page and the
command line agree and "Part 3" in the move menu matches the heading. Cost: after part 2 of 3 empties, two parts
read "of 3".

**D22 — The cut locks the stack and the release's issues too, not only the release row (2026-12-22, B2).**
§2 step 1 locks the release row `FOR UPDATE`. One reading: that one lock is enough, as the membership lock
covers every writer. The other: an archive takes the stack `FOR UPDATE` and then deletes the open release,
while the cut would take the release and then insert one referencing the stack, which can deadlock (test plan
OQ5). B2 took the second: stack `FOR SHARE`, then the release row, then the release's issues
`FOR NO KEY UPDATE`, so a title edit waits instead of turning the cut into `409`. Cost: a writer that holds
an issue row and then asks for the release row (`PullRequestHandler`) can deadlock with the cut once B3 adds
the share lock; Postgres then aborts one of the two.

**D23 — The membership lock also covers what leaves a release, and reads the issue again (2026-12-22, B3).**
§2 names writes that put an issue into the open release or target it. One reading: only those. The other:
exclude, a move out of the `DONE` status, `release: NONE`, a stack change and delete too, since the cut does not
bump the `lock_version` of a task listed under its story, so a removal that read the release before the cut
committed would take the task out of the cut list. B3 took the second: the lock is followed by a reload of the
issue; every person's transition, include, exclude and delete takes it, an edit when it sends `stackId` or
`release`. `PullRequestHandler` takes every active stack's lock before its issue locks, which orders it against
the cut (D22's deadlock). A story with children in a cut release is refused `422 release-frozen` before the
`409`. Cost: a card moved while a cut of its stack runs waits for it, and a pull-request delivery waits for a
cut of any stack of its project.

**D24 — Area and part writes (2026-12-22, B3).** A part number that emptied and lies below the highest is a
`400`, not reused: the contract allows a part of the area or one above its highest. An area with no
`release_area` row (issues corrected into it after the cut) gets part 1 beside the new one on its first move,
or those staying would read as the new part. A retired area is `400` on `areaId`. Both writes lock the release
row `FOR NO KEY UPDATE`, so two take turns. Neither writes history or an audit row: one reading is that every
write is audited, the other that §2 names rows for the cut only; B3 took the second. Cost: who set an owner or
moved an issue is only in a log line, which names neither.

**D25 — A parent change on a cut release is not refused (2026-12-22, B3; for the user).** The spec refuses a
change of stack, release or type, and a delete; it does not name `PATCH` `parentKey`. One reading: AC8's fixed
list covers it, since moving a sub-task under another story, or out, changes which issues are listed. The other:
a parent is not membership. B3 took the second and added no refusal. Cost: on a cut release's page a parent edit
can turn a listed issue into a task under its story, or the reverse.

**D26 — The older reds stay red (2026-12-22, G1).** The deliverable says every test project and the full Vitest run
are green. One reading: G1 makes them green, editing whatever test or code that takes. The other: a red that an earlier
plan recorded as a test it believes wrong is read-only here and the user's to resolve. G1 took the second. The 13 in
`Tcms.IntegrationTests` are 038's D17 (six `GitHubConnectionTests` rows) and D20 (`IssuePullRequestReadTests` for `Ci`,
`WS8`), and 040's D26 (two frozen-release rows), D27 (one bodiless `404`) and D29 (two AI-off rows), each failing the way
its decision says. The web one is 050's D17 (AC7 TP-007), red on `master` `562a0ff2` too (run on an exported copy).
`CLAUDE.md`'s "the integration suite has no allowed reds" is out of date on this. Cost: `tests.yml` stays red nightly,
and the Definition of Done's "all green" line is not met.

**D27 — Which branches the 80% floor counts (2026-12-22, G1).** G1 says "the plan's changed files"; §4 says "the plan's
code". Whole changed files: .NET 91.25% (897/983), web 91.07% (612/672), packages 71.75% (1,379/1,922): client 100%,
MCP 82.4%, CLI 63.8%, the CLI's shortfall being older code in `reads.ts`, `context.ts` and `main.ts`. Lines the plan
added or changed: .NET 91.24% (323/354), web 97.5% (351/360), packages 95.63% (197/206). G1 took the lines for the
packages, as 040 D32 did, and added no test for code this plan did not write. Cost: the CLI's whole files stay under
the floor.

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
- **As built (2026-12-22):** `docs/specs/openapi.yaml`: paths `/releases/{releaseId}/cut-preview`, `/cut`,
  `/contents`, `/areas`, `/issues/{key}/part` (`openapi.yaml:11910`–`12063`), operation ids as §2; schemas
  `ReleaseContents`, `ReleaseArea`, `ReleaseIssue`, `CutPreview`, `CutInput`, `CutResult`,
  `ReleaseAreaInput`, `ReleasePartInput` (`openapi.yaml:23013`–`23186`); `audiences[]` and `areas[]` reuse
  `IssueSortingValue`; `cutBy` on `Release` and `ReleaseSummary`; `releaseAreaLimit` on both settings
  schemas; `422` on `deleteIssue`. Each new operation's description reads ``Requires `key` `` (so
  `writeConformance.test.ts` checks T1's arms against it) and names its problem types; all five declare
  `400`. The release prose saying no release leaves `OPEN` yet is struck through. Choices: D13 (required
  nullable inputs), D14 (which issues the contents list). A `key` that is no issue of the release is `404`
  on `moveReleaseIssue` (validation catalogue V5.5). Both TypeScript copies regenerated. Fixtures:
  `releaseContents`, `releaseArea`, `releaseIssue`, `cutPreview`, `cutInput`, `cutResult`,
  `releaseAreaInput`, `releasePartInput` (packages) and the same with an `a` prefix (frontend);
  `projectSettings` defaults `releaseAreaLimit: 9`. Outside §3's row: eight aliases in
  `frontend/src/api/types.ts`, and `releaseAreaLimit: 9` in `ReviewSettingsPage.test.tsx`'s typed factory
  (`tsc -b` needs it). Both `contractBodies.ts` untouched; no packages `projectSettings` factory exists.
  Gate: client build and 3 files / 13 tests passed; web build passed, 26 files / 322 tests; also lint 0
  (web, client), `responseCredentials` and `tierClaims` 9 tests, and every new factory passed
  `violationsOf` in a throwaway test (12 passed, then deleted). Built and unverified: no server answers
  these operations. `Tcms.ContractGen.Tests` is expected red until B1 regenerates the C# models; not run.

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
- **As built (2026-12-22):** `backend/db/migrations/V26__release_cut.sql`: `release_area` (forced
  `company_isolation`, `uq_release_area … NULLS NOT DISTINCT`, `ck_release_area_part`,
  `ck_release_area_name_length`), `release.cut_by`, `issue.release_part` (`ck_issue_release_part`) and
  `release_part_area_id`, `project_settings.release_area_limit`
  (`ck_project_settings_release_area_limit`). Scaffolded: new `ReleaseArea.cs` and its configuration;
  `Release`, `Issue`, `ProjectSettings` re-scaffolded. No `ReleaseArea.Behaviour.cs` (B2). By hand:
  `ProjectSettings.DefaultReleaseAreaLimit` = 9 set by `Initial`, and
  `ProjectSettingsValuesConfiguration` (`ValueGeneratedNever`, so "never split" inserts as null). The
  settings view reads the stored limit (9 with no row); `ProjectSettingsBody.ReleaseAreaLimit` is a
  `JsonElement`, default absent, so the seeding callers did not change (D16). `ReleaseService` passes
  `cutBy: null` in both views (B3). Contract models regenerated; the five operations are the generic
  `501` stubs, listed in `Tcms.ContractTests` (`StubbedUntilPlan041`, eight `DivergenceByDecision` rows,
  stubbed count 5). Test call sites fixed for the new positional members (`CloseGuardFlow`, `BoardStage`,
  `ProjectEndpointTests`, `ReleaseRouteTests`; `BurnUpServiceTests` aliases `ReleaseIssue`, which the
  contract now also declares), pinned counts moved (27 scripts, 116 policies, the table lists), ERD §7c.
  `YamlDotNet` 18.1.1/16.3.0 → 18.1.2 (D15). Gate: build 0 warnings, format clean, ContractGen 23,
  ContractStub/ContractDocument 4, Architecture 155, Schema+Tenancy 210 (`ReleaseAreaSchemaTests` 8; the
  duplicate "No area" case failed with `NULLS NOT DISTINCT` removed, then restored). Also: every
  `*.UnitTests` project and `Tcms.ContractTests` (47) green. Not run: the rest of
  `Tcms.IntegrationTests`. Built and unverified: the settings view's `releaseAreaLimit` over HTTP.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/041-cut-a-release.md` has a `TP-` scenario for each of AC1–AC18, each
bound to its executor (Q1 or Q2 for the API-observable ones; B2's unit table for the split; Q4 for AC15;
Q3 for AC9 and AC10 as the page shows them and for J1–J3), the harness looked up from the repo,
Definition of Ready and Done.
**Depends on:** none (D9).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface` 12k.
Plan §2, §4 5k. `backend/tests/Tcms.IntegrationTests/Harness/` ~8k. Plan created 3k; read-back 6k;
churn ×1.2.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is
the check.

- A criterion bound to Q1 or Q2 names the class it belongs to; AC8's racing merge names the way the cut's
  transaction is held open.
- **Not in TD1:** cases (TD2) and tests (Q1–Q4, B2, T1, FE1, FE2).
- **As built (2026-12-22):** `docs/test-plans/041-cut-a-release.md`: rows `TP-001`–`TP-062` (next free
  `TP-063`), AC1–AC18 and J1–J3 traced in §10.1; the acceptance tests by class in §10.2 (Q1 18, Q2 8,
  Q3 6, Q4 9); the split's table is `TP-042`–`TP-046` (B2); the racing merge is `TP-028` with the hold
  method in §8 (a `FOR UPDATE` on an issue the cut moves late, `Harness/RunRowLock.cs`); Ready and Done in
  §11. Open for the spec owner (§12): OQ4, a Manager has no credential for AC15's command-line cut
  (`ApiTokenService.cs:145`); OQ5, a cut racing a stack archive. OQ3 (no history action is named for a
  targeting issue moved on) is B2's to name. D13 and D14 landed while it was written and are followed.
  Nothing was built or run: gate none.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/041-cut-a-release.md` holds a case for every one of AC1–AC18 and a
journey case for J1–J3, each citing `docs/specs/2026-12-20-cut-a-release-design.md AC<k>` and its `TP-`
row, with worked examples as literals.
**Depends on:** TD1. No task depends on TD2 (D10): a Q task reads its cases if they have landed.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~6k; spec `## Acceptance criteria`, `## Data flow`, `## Error
handling`, `## Experience` ~14k; suite 8k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Boundaries and tables: areas of 9, 10 and 19 issues at limit 9; limits 1, 100 and none; a story with
  tasks in, targeting, and absent; hold back one, a story, everything; cut with 0 and 1 issue; owner
  carried, previous owner gone from the project, area new this release; a title edit and an added issue
  between preview and confirm.
- **Not in TD2:** automation.
- **As built (2026-12-22):** `docs/test-cases/041-cut-a-release.md`: `TC-CUT-001`–`065` (journeys 9, rules
  and calculations 28, states 12, data/interaction/concurrency 13, field 3; P1 41, P2 21, P3 3); every
  AC1–AC18, J1–J3 and `TP-001`–`TP-058` has a case (its "Coverage Summary"), worked figures W-1–W-8. Beside
  it, `041-cut-a-release-basis.md` (the designer's usual companion, not in §3's row). `TP-059`–`TP-062` are
  G1's gate and are not carried, save the release figures (TC-CUT-056). Open for the spec owner (basis
  Q-1–Q-12), the two majors: Q-1, §2's membership lock does not cover a delete or **Move out** sent while a
  cut runs, so AC8 may be broken (TC-CUT-057); Q-2, re-parenting an issue of a cut release is not frozen
  and changes the listed rows (TC-CUT-042). `#assumption` literals a Q task may meet: `targetingCount` does
  not count a targeting task under an included story (Q-3, TC-CUT-014 b); a part's name is not carried
  (Q-11). Written before the behaviour; nothing was run (gate none).

### Q1 — API acceptance tests: the preview, the cut, the contents

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.041Q1/` (a temporary project, D10) holds 18 acceptance
tests in the namespace `Tcms.IntegrationTests.Acceptance.Cut`, each citing its `AC<k>` and `TP-` id:
AC1–AC7, AC9, AC11 (the owner carried at the cut), AC12, AC13 (the limit), AC14 and AC16–AC18, plus three
refusals to cut (a Member, an assistant token, a CI token). They build and list, 18 of them; none is run
and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~105k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 6k (TD2's
examples 6k more if landed); spec `## Acceptance criteria`, `## API surface` 10k; plan §2 3k. Harness and
`Acceptance/Stacks/`, `Acceptance/Sorting/` as patterns ~14k. Project and shim 3k; four classes and
helpers 12k; read-back 6k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.041Q1 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.041Q1 --no-build --list-tests`; the list shows 18 tests. It runs none.

- The project is as `docs/specs/parallel-work-rules.md` says: references
  `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`, one `QSuiteSetup` (`[SetUpFixture]` calling
  `new SuiteSetup().StartAsync()` and `StopAsync()`), helpers inside the project named `Cut…`, not in
  `Tcms.slnx`, nothing written under `Harness/`. If the harness has no build output yet, build
  `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- Classes: `CutTests` (AC1, AC3, AC6, AC7, AC11's carried owner, AC18, and the three refusals),
  `CutPreviewTests` (AC2, AC4, AC5), `ReleaseContentsTests` (AC9, AC14, AC16, AC17), `AreaSplitTests`
  (AC12, and AC13's limit, through `cutRelease` and the settings endpoint).
- Expected values are the literals of TD2's cases, or of the spec and plan §2's split table where TD2 has
  not landed; never computed by a copy of the split.
- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** AC8, AC11's set and clear and AC13's naming and moving (Q2), UI (Q3), packages (Q4), the
  split's unit table (B2), running anything.
- **As built (2026-12-22):** `backend/tests/Tcms.Acceptance.041Q1/`: `CutTests` (9: TP-004–007, 011–014,
  024), `CutPreviewTests` (3: TP-008–010), `ReleaseContentsTests` (4: TP-015, 021–023), `AreaSplitTests` (2:
  TP-016, 017). Helpers: `CutTest` (on `Acceptance/Stacks/StacksTest`), `CutClient`, `CutBodies`, `CutShop`
  (TD2's `R-SHOP`; its "Shoppers" and "Staff" are the seeded `Customer facing` and `Operator facing`). The
  csproj sets `IsTestProject`, so the test analyzers apply before the fold. Gate:
  `dotnet build … --no-dependencies` 0 warnings, 0 errors; `--list-tests` lists 18;
  `dotnet format whitespace --folder` clean. None has run: built and unverified. Not asserted by any of
  them: `cutBy` on `Release` and `ReleaseSummary` (B3's; "who cut it" is read from `ReleaseContents.cutBy`),
  and TD2's assumption Q-3 about `targetingCount` under an included story. What they pin beyond §2's words is
  listed in B2's prompt.

### B2 — the preview, the cut and the split

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `getCutPreview`, `cutRelease` and `getReleaseContents` work per plan §2; `AreaSplit`
passes plan §2's table in `tests/Tcms.Tracker.UnitTests/Releases/AreaSplitTests.cs` and its branches are
covered by `CutRulesTests.cs`; a cut emits the span `tracker.release.cut` and the counter
`tcms.tracker.releases.cut` and logs one line (named in `As built`); the project setting reads and writes
`releaseAreaLimit`. Q1's 18 acceptance tests pass.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2 4k; spec
`## Data flow`, `## API surface`, `## Error handling` 8k. 036's `ReleaseService.cs`, `ReadinessService.cs`
(the counted set), `NextVersion.cs`, 040's issue values, `WriteTransaction.cs`, `ProjectSettingsService.cs`
~30k; Q1's classes ~12k. Six files created 16k; two unit test classes 6k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~AreaSplit|FullyQualifiedName~CutRules"`,
`dotnet test tests/Tcms.Acceptance.041Q1`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q1's tests: a compile error, a fixture that does not start or a path the
  contract does not have is a wiring repair, named in `As built`; never an assertion, data or timeout.
- `uq_release_open_per_stack` is checked row by row: save the old release as `CUT` before inserting the
  new one.
- The counted set is 036 B4's predicate; do not write a third one.
- `Tcms.Tracker` reads the limit through a public interface of `Tcms.Project`, never its entity.
- `ReleaseContents` for an open release has no release areas and every issue in part 1.
- Design `AreaSplit` and `CutRules` tests branch by branch against the floor G1 measures; measure nothing.
- **Not in B2:** owners set by hand and parts moved (B3), the frozen delete, the membership lock (B3).
- **As built (2026-12-22):** `Tcms.Tracker/Releases/`: `ReleaseCutService` (+ `CutOutcome`),
  `ReleaseContentsReader`, `CutRules`, `AreaSplit`, `SortingLists`, `CutBody`, `ReleaseCutEndpoints`
  (mapped in `TcmsApp.cs`); `CountedSet.InReleaseIdsAsync` is 036's predicate over the `IN` issues (D14);
  writers `Release.MarkCut`, `Issue.CarryTo` and `GivePart`, `ReleaseArea.AtCut`; `ReleaseService.ViewOfAsync`
  is now internal; `ProblemResults.ReleaseNotOpen`, `ReleaseChanged`, `ReleaseEmpty`. `Tcms.Project`:
  `IReleaseAreaLimits`, and the settings update keeps an absent `releaseAreaLimit`, stores `null` or 1–100,
  else `400`. Signals: span `tracker.release.cut` (company, user, project; outcome `cut`, `refused`, `stale`,
  `denied` or `unreachable`), counter `tcms.tracker.releases.cut` (no tags), one Information log, "Release
  {ReleaseId} of project {ProjectId} cut: {Tested} to testing, {HeldBack} held back, {MovedOn} moved on; next
  release {NextReleaseId}". History: `issue.release_cut`, `issue.release_held_back`, and for a targeting issue
  that moved on (OQ3) the existing `issue.release_targeted` with its usual fields; audit `release.cut`. OQ5:
  the stack share lock makes a cut and an archive wait for each other (D22); a cut that waited finds no
  release and answers `404`. Q1: 18 of 18 on the first run, no wiring repair. Also changed: the three stub
  lists in `Tcms.ContractTests` (2 stubs left), `TrackerServices.cs`, `SettingsEditTests.cs`; new
  `ReleaseCutAnswerTests` and `SortingListsTests`. Gate: build 0 warnings, 0 errors; format exit 0;
  `AreaSplit|CutRules` 42 passed; 041Q1 18; architecture 155; contract 47; also the whole Tracker (1102),
  Project (191) and Server (304) unit projects. Coverage not measured (G1). Built and unverified: the span,
  counter and log line (no test asserts them); the lock order and OQ5 (no concurrent test); until B3 adds the
  membership lock, a write that puts an issue into the open release during a cut can land in the cut one.
  A closed release imported after a cut is the stack's latest by `cut_at` and has no areas, so the next cut
  carries no owner.

### Q2 — API acceptance tests: the frozen list, owners and parts

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.041Q2/` (a temporary project, D10) holds 8 acceptance
tests in the namespace `Tcms.IntegrationTests.Acceptance.Cut`, each citing its `AC<k>` and `TP-` id: AC8
four ways (include, stack change, delete, and a merge sent while a cut's transaction is open), AC11 twice
(a Member takes an area, a Member clears it) and AC13 twice (name a part, move an issue to another or a
new part). They build and list, 8 of them; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the schema).
**Budget:** ~85k. Floor 25k; `qa-dotnet` skill `test-first` and the API rules 10k. TD1's rows 4k; spec
`## Acceptance criteria`, `## API surface` 6k; plan §2 2k. Q1's project as the pattern ~8k. Project and
shim 3k; two classes and helpers 8k; read-back 5k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.041Q2 --no-dependencies`, then
`dotnet test tests/Tcms.Acceptance.041Q2 --no-build --list-tests`; the list shows 8 tests. It runs none.

- The project is shaped as Q1's, with its own helpers named `Area…`, so G1's fold meets no clash. B2 is
  mid-edit beside you: build only this project, against the harness's last build (Q1 left one); never
  `Tcms.slnx`, never `Tcms.IntegrationTests`.
- Classes: `FrozenListTests` (AC8), `ReleaseAreaTests` (AC11, AC13). A test makes the cut through
  `cutRelease`, then asserts what the cut release then does.
- A merge sent while a cut's transaction is open uses the way TD1 names to hold the transaction.
- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** the cut itself (Q1), UI (Q3), packages (Q4), running anything.
- **As built (2026-12-22):** `backend/tests/Tcms.Acceptance.041Q2/`: `FrozenListTests` (TP-025–028, on
  `PullRequestTest`) and `ReleaseAreaTests` (TP-029–032), with `AreaTest`, `AreaClient`, `AreaBodies`,
  `AreaRefusal`, `AreaShops`, `AreaFrozenSeeder` and `QSuiteSetup`. TP-026 asserts the stack and release
  changes, not the type change (D20). Not automated, as no row lists them: TC-CUT-043 steps 4 (a Member's
  assistant sets an owner) and 6 (a CI credential gets `403`), and TC-CUT-044 (an owner who leaves stays
  named). Gate: `dotnet build tests/Tcms.Acceptance.041Q2 --no-dependencies` 0 warnings, 0 errors;
  `--list-tests` shows 8; also `dotnet format whitespace … --folder --verify-no-changes` exit 0 (the style and
  analyzer passes not run). Built and unverified: none of the eight has run, so a wrong path or fixture shows
  first in B3; TP-028's two waits (the cut on the held row, the merge behind the cut) are untried.

### B3 — owners and parts, the frozen list, the racing merge

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `setReleaseArea` and `moveReleaseIssue` work; `Release` and `ReleaseSummary` carry
`cutBy`; deleting an issue of a cut or closed release answers `422 release-frozen`; every membership write
takes plan §2's lock. Q2's 8 acceptance tests pass, and `ReleaseAreaServiceTests.cs` and
`ReleaseMembershipTests.cs` cover the branches.
**Depends on:** Q2 (the tests it turns green), B2 (same solution; cut releases exist).
**Budget:** ~110k. Floor 25k; skill `be-dotnet` 8k. Plan §2 3k; spec `## API surface`, `## Error
handling` 6k. `ReleaseMembership.cs` (037), `IssueWriteService.cs`, `ReleaseService.cs`,
`ReleaseCutService.cs` ~24k; Q2's two classes ~6k. Two files created 8k, changes 8k, two unit test
classes 5k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~ReleaseAreaService|FullyQualifiedName~ReleaseMembership"`,
`dotnet test tests/Tcms.Acceptance.041Q2`, `dotnet test tests/Tcms.ArchitectureTests`.
Do not run the unfiltered suites.

- Yours is the first run of Q2's tests: wiring repairs only, named in `As built`.
- `FOR SHARE` needs raw SQL; run it inside the writer's transaction and check the SQL EF sends, since a
  composed query may wrap it in a subquery.
- A part left with no issue is deleted with its owner and name; numbers are not renumbered.
- **Not in B3:** the screens, CLI, MCP.
- **As built (2026-12-22):** `Tcms.Tracker/Releases/`: `ReleaseAreaService` (+ `ReleaseAreaOutcome`),
  `ReleaseAreaRules`, `ReleaseAreaBody`, `ReleasePartBody`, `ReleaseAreaEndpoints` (mapped in `TcmsApp.cs`);
  `ProblemResults.ReleaseNotCut`, `NotAReleaseIssue`; `ReleaseArea.AtCut` is renamed `Create`, beside
  `Describe`. `cutBy`: `ReleaseService.ViewOf`, `SummaryOf`. Delete: `IssueReleaseRules.DeleteRefusal`. The lock:
  `ReleaseMembership.LockedOpenReleaseAsync` (the second read), `ReleaseMembershipQueries.HoldMembershipAsync`
  and `HoldMembershipOfAsync`; EF sends `SELECT id AS "Value" FROM release WHERE stack_id = @p0 AND status =
  'OPEN' FOR SHARE`, unwrapped (asserted). **Every writer that takes it, by grep:** create and edit with a
  target or stack (`Issues/IssuePlacementQueries.cs:23`, reached from `IssueWriteService.cs:546`); an edit
  sending `stackId` or `release` (`IssueWriteService.cs:312`); include and exclude (`:429`, `:461`); delete
  (`:122`); transition and board move (`Workflow/TransitionService.cs:111`, `:283`, `:297` through
  `ReleaseMembershipQueries.cs:62`); the pull-request handler (`PullRequests/PullRequestHandler.cs:108`, `:317`,
  `:332`). Not sorting (it gives a stack only to an issue with none) nor the importer (closed releases only).
  D23–D25. The last two stubs and their rows in `Tcms.ContractTests` are gone. Signal: one Information log,
  "Areas of release {ReleaseId} of project {ProjectId} changed: {Change}" (`Set` or `Moved`); no span or metric.
  Q2: 8 of 8 on the first run, no wiring repair. Unit: `ReleaseAreaServiceTests`, `ReleaseMembershipTests` and
  `ReleaseViewTests` (`cutBy`); 21 of them seen failing with the behaviour broken. Gate: build 0 warnings, 0
  errors; format exit 0; `ReleaseAreaService|ReleaseMembership` 52 passed (`ReleaseView` 3); 041Q2 8;
  architecture 155; contract 47. Coverage not measured (G1). Built and unverified: only a merge is raced against
  a cut (an include, edit, exclude, move or delete during one is not, nor two area writes at once, nor the
  handler's lock order against the cut, D22); a move in an area with no `release_area` row and a retired area,
  against a database; the log line; and no older plan's integration test has run since every issue writer
  changed.

### Q3 — web journey tests: J1–J3 and the page criteria

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/features/releases/CutJourneys.test.tsx` holds 6 Vitest + RTL journey tests,
each citing its `AC<k>` or `J<n>` and its `TP-` id, titled "J1 …" (a Manager cuts from the board through
the cut page, holds one back, and survives `release-changed`), "Member sees no Cut button", "AC9 …" (the
cut release's page groups by audience and area with summaries), "AC10 …" (counts, filters and search in
the URL), "J2 …" and "J3 …". They compile (`tsc -b`, lint) and list, 6 of them; none is run and none
asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~100k. Floor 25k; skill `fe-react` 8k. TD1's rows 4k; spec `## Experience`, `## Acceptance
criteria` AC9, AC10 10k. An existing page test, `src/test/fixtures.ts`, `renderingIntoAnErrorBoundary` and
the router-render helper as patterns ~20k. Six tests 14k; read-back 6k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/releases/CutJourneys.test.tsx)`;
the list shows 6 tests. It runs none.

- It runs beside backend tasks, never beside FE1 or FE2 (D11): `tsc -b` compiles the whole tree.
- Drive the screens through the app's router at their routes (`/projects/:projectId/releases/:releaseId/cut`
  and the release's own page) and the existing render helper; import no file FE1 or FE2 creates, so the
  file compiles before they exist. Fetch doubles come from `src/test/fixtures.ts` (C1 built the new
  shapes) and anchor path-keyed arms (`/^\/releases\/[^/]+$/`).
- Never build your own `QueryClient`.
- **Read-only from here:** FE1 and FE2 treat these tests as the spec and repair wiring only (a label or a
  role name they chose differently from `## Experience`).
- **Not in Q3:** component tests (FE1, FE2), package tests (Q4), the server.
- **As built (2026-12-22):** `frontend/src/features/releases/CutJourneys.test.tsx`, six tests in the order
  J1 (TP-001), Member (TP-018), AC9 (TP-019), AC10 (TP-020), J2 (TP-002), J3 (TP-003). The data is TD2's
  R-SHOP with its W-1 and W-2 figures; SHP-5's title is "Card without its number", so a key search is told
  from a title one. J1 types next version `3.0.0` and no date. J3 also moves SHP-7 to a new part and names
  Checkout "Card flows" (TP-003 traces AC13). Not asserted: search over tasks and counts under filters
  (TD2 Q-6), and TC-CUT-012's typed cut address for a Member (not in TP-018). Where the spec names no
  control, the tests assume what the file's header and the FE1 and FE2 prompts say. Gate: `npm ci`,
  `tsc -b` and `npm run lint` exit 0; `vitest list` shows 6. Built and unverified: none of the six has
  run, so a wrong path, fixture or label shows first in FE1 or FE2.

### Q4 — package acceptance tests: the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/cli/src/releaseCut.acceptance.test.ts` (5 tests: `release show` groups a cut
release as the page does; `release cut --yes` sends the cut body; `release cut` without `--yes` and with
no terminal refuses; `release area` sets an owner and name; `release move-part` moves an issue) and
`packages/mcp/src/releaseCut.acceptance.test.ts` (4 tests: `tcms_read_release` returns the contents,
`tcms_write_release` `set-area`, `move-part`, and no cut action is offered), each citing `AC15` or the
surface spec and its `TP-` id, through the contract's fetch doubles. They build and list, 9 of them; none
is run.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~80k. Floor 25k; skill `tooling:tool-capability-contract` 8k. TD1's rows 3k; spec `## API
surface` 5k. An existing CLI and MCP release test and `packages/client/src/test/fixtures.ts` as patterns
~14k. Nine tests 10k; read-back 5k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest list --root cli src/releaseCut.acceptance.test.ts && npx vitest list --root mcp src/releaseCut.acceptance.test.ts)`;
the lists show 5 and 4 tests. It runs none.

- It never runs beside T1 (D11), and builds in the root script's order (`npm run build`), never
  `--workspaces`.
- Drive the commands and tools through their entry points with fetch doubles from the fixtures; import no
  file T1 creates.
- **Read-only from here:** T1 treats these tests as the spec and repairs wiring only.
- **Not in Q4:** the web (Q3), the server, T1's own unit tests.
- **As built (2026-12-22):** `packages/cli/src/releaseCut.acceptance.test.ts` (5, TP-033–037 in that order)
  and `packages/mcp/src/releaseCut.acceptance.test.ts` (4, TP-038–041). Gate: `npm ci`, `npm run build`,
  lint 0 in the three packages, `vitest list` 5 and 4. The plan named no syntax for the two new CLI commands
  or the MCP arguments, so these tests fix it: `release area STACK VERSION --area NAME --part N --owner NAME
  --name TEXT`; `release move-part STACK VERSION KEY --part N`; `--hold` repeated, once a key;
  `tcms_read_release {stack, version, contents: true}` (a flag like `readiness`: `{stack, version}` alone
  keeps answering the release, as `packages/mcp/src/reads.test.ts` asserts); `tcms_write_release`
  `{action: set-area, stack, release, area, part, owner, name}` and `{action: move-part, stack, release,
  issue, part}`. Areas and owners are given by name. TP-041 also grants the token `release:cut`, and the
  cut is still not offered. Built and unverified: none of the nine has run, so a wrong path or fixture
  shows first in T1.

### T1 — the CLI and the MCP server

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `tcms release cut STACK [--hold KEY…] [--next-version V] [--next-date D] [--yes]` prints
the preview and cuts; `tcms release show` groups a cut release as the page does; `tcms release area` sets
an owner and name; `tcms release move-part` moves an issue; `tcms_read_release` returns the contents and
`tcms_write_release` gains `set-area` and `move-part`. Q4's 9 acceptance tests pass (AC15 through the
contract fixtures), `releaseCut.test.ts` beside each package's sources covers the branches, and the
surface spec lists the change.
**Depends on:** Q4 (the tests it turns green), C1 (the contract it binds to, D12).
**Budget:** ~110k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## API surface` 5k;
`packages/cli/src/reads.ts`, `writes.ts`, `commands.ts` release parts ~18k; `packages/mcp/src/reads.ts`,
`writes.ts` release tools ~16k; Q4's two files ~4k. Changes 16k; tests 8k; read-back 8k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts src/releaseCut && npx vitest run --root mcp src/releaseCut && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`.
Do not run the unfiltered suites.

- Yours is the first run of Q4's tests: wiring repairs only, named in `As built`.
- `release cut` without `--yes` asks before it cuts; with no terminal it refuses without `--yes`.
- MCP gets no cut: an assistant holds no `release:cut`.
- `packages/gateway/src/tools.generated.json`, when it exists, is regenerated the way plan 040 T1 did.
- **Not in T1:** the web app; the server (it binds to the contract).
- **As built (2026-12-22):** CLI: `release cut` (`packages/cli/src/writes.ts:2461`, `release:cut`, asks after
  printing the preview; no terminal and no `--yes` exits `130`), `release area` (`:2542`), `release
  move-part` (`:2605`); `release show` of a cut or closed release adds the grouped list
  (`cli/src/releaseContents.ts`). `CommandContext` gained `confirm`, with `Declined` beside `UsageError`.
  MCP: `tcms_read_release {contents}` (`packages/mcp/src/reads.ts:1568`), `tcms_write_release` `set-area` and
  `move-part` (`mcp/src/writes.ts`), still 52 tools. Shared: `packages/client/src/core/releaseContents.ts`
  (`groupContents`, `releaseAreaBody`, `releaseOwnerToSet`). Surface spec §3.17; three `tcms release …`
  lines in `help/sections.tsx`; D19. `tools.generated.json` compared with the built registry and unchanged.
  Q4's 9 tests passed with no wiring repair. Pin moved: `mcp/src/writes.test.ts` expected `update` as the
  only arm. Gate: build, lint, cli 241, mcp 23, client 10; also run, as tests of files touched: mcp 339 (7
  files), cli `guideCopies` + `main` 63, client `citedFiles` + `tierClaims` 10.
  **Seen, not T1's:** renaming a part whose owner has since left the project sends that owner back, which the
  contract answers `400`; the owner must be replaced or cleared first (the web page will meet the same).
  `release cut` has no `Idempotency-Key` in the contract: repeated after a lost answer it cuts the next
  release. **Built and unverified:** nothing has called the real server; the gateway's tests were not run.

### FE1 — the cut page, the Cut button, the limit

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screens S1, S3 and S4 work: a Manager cuts from the board or the release page through
the cut page, holds issues back, adds a waiting one, sees what needs a look, and survives
`release-changed`; Settings → Stacks sets the limit. Q3's "J1 …" and "Member sees no Cut button" tests
pass, and component tests of its own cover the cut page, the board's Cut button and the limit field.
**Depends on:** Q3 (the tests it turns green), C1 (the contract it binds to, D12).
**Budget:** ~130k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 8k; `ReleaseDetailPage.tsx`,
`ProjectBoardView.tsx`'s group head, `StacksSettingsPage.tsx`, `api/queries/releases.ts`, `keys.ts`,
`router.tsx`, `lib/permissions.ts` ~35k; fixtures 6k; Q3's file ~4k. Page and queries 18k; changes 8k;
component tests 8k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases/CutReleasePage src/features/settings/StacksSettingsPage src/features/board/ProjectBoardView src/app/routeMeta && npx vitest run src/features/releases/CutJourneys.test.tsx -t "J1 |Member sees no Cut button")`.
Do not run the unfiltered suites.

- Yours is the first run of those Q3 tests: wiring repairs only, named in `As built`.
- The route is `/projects/:projectId/releases/:releaseId/cut`; `routeMeta.test.ts` reads the route table.
- One `keys` factory in `keys.ts`; a cut invalidates the releases, stacks, board and release queries.
- Ticks survive a `release-changed` reload for the keys still listed.
- **Not in FE1:** the cut release's page (FE2), the journey tests (Q3 wrote them).
- **As built (2026-12-22):** S1 is `features/releases/CutReleasePage.tsx` (with `CutIssueList.tsx`,
  `CutWaitingList.tsx` and the pure `releaseGroups.ts`) at `/projects/:projectId/releases/:releaseId/cut`
  (`app/router.tsx`, `app/routeMeta.ts`); S3 is `features/board/CutButton.tsx`, drawn in the group head through
  `Swimlane`'s new `groupAction` prop; the release page's button is `Release.Cut` ("Cut release"); S4 is
  `features/settings/AreaLimitPanel.tsx`. `api/queries/releases.ts` holds a hook for all five operations, FE2's
  three included (`useReleaseContents`, `useSetReleaseArea`, `useMoveReleaseIssue`, the writes `meta.handled`);
  `keys.cutPreview` is a root of its own. Ids beyond the spec's: `CutRelease.Summary`, `.Cancel`, `.Changed`,
  `.Error`, `.Refused`, `.Warning.<NoArea|NoAudience|Unconfirmed|ProposedArea|Unsorted>`,
  `.WaitingStackSelect`, `Stacks.AreaLimitSave`. The footer reads "This cut: n go to testing …": J1 asks for
  no digit before the first figure, and the last row can end in one. A Needs-a-look filter is `?look=` in the
  address. A waiting issue with no stack is `PATCH`ed with the chosen stack, then included. No wiring repair
  to Q3's tests; one older Stacks test gained a `/settings` arm. Gate: `npm ci`, `npm run build`, `npm run
  lint` exit 0; the four paths 135 passed; "J1 …" and "Member …" 2 passed, FE2's 4 skipped. Also run:
  `releaseGroups.test.ts`, `api/queries/releaseCut.test.tsx`, `ReleaseDetailPage.test.tsx` and the
  source-scanning checks, green. Not committed by this task: tasks were running beside it. Built and
  unverified: nothing run against a server or looked at in a browser.

### FE2 — the cut release's page

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** spec screen S2 works for a cut or closed release: grouped by audience and area with
counts, filters and search in the URL, "Mine" and "Nobody", owner and part name editing, move to another
part, tasks under their story, **No audience** and **No area** last. Q3's four other tests ("AC9 …",
"AC10 …", "J2 …", "J3 …") pass, and unit tests of the grouping and filtering functions and component
tests of its own cover its branches.
**Depends on:** Q3 (the tests it turns green), FE1 (queries; same tree).
**Budget:** ~120k. Floor 25k; skill `fe-react` 8k. Spec `## Experience`, `## Acceptance criteria` 8k;
`ReleaseDetailPage.tsx`, `lib/labels.ts`, F7's suggested mark, a filter-in-URL page as the pattern ~28k;
Q3's file ~4k. Two components 16k; changes 6k; tests 10k; read-back 10k; churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases/ReleaseContentsView src/features/releases/releaseFilters && npx vitest run src/features/releases/CutJourneys.test.tsx)`.
Do not run the unfiltered suites.

- Yours is the first run of those Q3 tests: wiring repairs only, named in `As built`.
- Grouping and filtering are pure functions with their own tests; the component only renders them.
- One area can appear under two audiences: it shows the same owner in both, and changing one changes both.
- **Not in FE2:** verdicts and states (F10), the dependency warning (F9), the journey tests (Q3).
- **As built (2026-12-22):** S2 is `features/releases/ReleaseContentsView.tsx:46`, with `ReleaseAreaGroup.tsx` and
  `ReleaseContentsRow.tsx`, drawn by `ReleaseDetailPage.tsx` for a `CUT` or `CLOSED` release in place of the two
  lists (`ReleaseIssueLists` now serves an open one only, its frozen branch removed). `releaseFilters.ts`
  (`filterIssues`) and `releaseGroups.ts` (`AreaGroup.parts`, `partNumbers`, `releaseAreaAt`, `listedId`) are the
  pure functions. Filters are `?audience=`, `?area=` (`none` for No audience / No area), `?owner=` (`mine`,
  `nobody`, a user id), `?q=`; audiences collapse. The header reads "cut by <name> on <date>". A part name field
  is drawn for a split area or a named one; D21 says what "of m" counts. A 403 on a write shows the server's
  `detail`. `lib/labels.ts` (§3) needed nothing. Ids beyond the spec's: `ReleaseContents.Audience`,
  `.AudienceToggle`, `.IssueLink`, `.TaskLink`, `.TasksToggle`, `.MoveToPartItem`, `.NewPartItem`, `.Total`,
  `.Clear`, `.Empty`, `.NoMatch`, `.Content`. No wiring repair to Q3's tests: all 6 passed on their first run with
  this view. One older test changed, not a Q task's: `ReleaseDetailPage.test.tsx` "offers neither move on a cut
  release" expected the two lists S2 replaces, and is now "gives way to the grouped contents". Gate: `npm run
  build`, `npm run lint` exit 0; `ReleaseContentsView` + `releaseFilters` 40 passed; `CutJourneys` 6 passed. Also
  run: `features/releases`, `features/board`, `app`, `components`, `lib`, `test`, `api` 2180 passed, branch
  coverage 96.9% over the five S2 files; client `citedFiles` + `tierClaims` 10. **Built and unverified:** nothing
  run against a server or looked at in a browser; no design or accessibility audit of the screen.

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** After `scripts/plan-integrate.sh 041 start` and the fold of `Tcms.Acceptance.041Q1` and
`…Q2` into `backend/tests/Tcms.IntegrationTests/Acceptance/Cut/`, locally these are green: the .NET
solution's build with warnings as errors and every test project (the folded acceptance tests included),
the frontend build, lint, smoke suite and full Vitest run, the packages build, lint, tests and release
pack. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is
checked line by line. `Status:` records what is built but unverified: J1–J3 proven only by fetch-double
RTL tests, never driven against the server, and each telemetry signal (the span `tracker.release.cut`,
its log line, the counter `tcms.tracker.releases.cut`) that no test asserts.
**Depends on:** B3, T1, FE2.
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k. Plan §4, D3–D5, D10 5k; TD1's
Definition of Done 3k. The fold 8k. Gate output and the fix loop (12k + 2k × 11) 34k; fixes ~28k; churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
export BASE=refs/plan-queue/041/base PLAN_HEAD=refs/plan-queue/041/head
# after `scripts/plan-integrate.sh 041 start`: fold every Q project into Tcms.IntegrationTests (a move)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Cut && for n in 1 2; do
  for f in $(find tests/Tcms.Acceptance.041Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Cut/; done
  git rm -rf -q tests/Tcms.Acceptance.041Q$n && rm -rf tests/Tcms.Acceptance.041Q$n; done)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel041)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
for d in frontend packages/cli packages/mcp; do
  (cd "$d" && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" "$PLAN_HEAD" -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
done
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`. The fix loop: reproduce each
failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close.
A failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried
until green. In a Q test (folded or not) you repair wiring only, named in `As built`; a test you believe
wrong stays red as a dated `D<n>` with both readings, and the user resolves it.

- **Not in G1:** feature work, product documentation (DOC1), any hand check: nothing here starts the app,
  a browser or a stack.
- **First (D8):** `scripts/plan-integrate.sh 041 start` — records this plan's own diff, merges `master` (contract resolved, the three copies regenerated), renumbers this plan's migration past `master`'s and lists the references to fix; exit 3 means conflicts wait. The coverage filters diff `refs/plan-queue/041/base` against `refs/plan-queue/041/head`. **Then the fold:** each Q project's tests and helpers move to `Tcms.IntegrationTests/Acceptance/Cut/` with no assertion changes (a helper-name clash is a rename, never a merge of two bodies), the `QSuiteSetup` shims and both projects are deleted, and `grep -rn "Acceptance.041Q" backend` finds nothing. **Last:** `scripts/plan-integrate.sh 041 done`, also before stopping BLOCKED.
- **As built (2026-12-22):** `scripts/plan-integrate.sh 041 start`: `master` (`562a0ff2`) was already merged in, no
  conflict; `V26__release_cut.sql` → `V36__release_cut.sql`, with `TcmsMigratorTests` (`Range(1, 25)`, 35, 36) and the
  spec's migration row following. Fold: 16 files to `backend/tests/Tcms.IntegrationTests/Acceptance/Cut/` as pure
  renames, no rename of a helper, shims and projects deleted, `grep -rn "Acceptance.041Q" backend` empty. No product
  code changed; one test added, `packages/client/src/core/releaseContents.test.ts` (19; the file ran only through the
  CLI's and MCP's `dist` import, so its own package counted 0%).
  Gate: build 0 warnings, format clean; 23 Docker-free projects 5,866 passed; `Tcms.IntegrationTests` 5,945 of 5,958 in
  50 min (D26), the 26 folded Cut tests green; packages build, lint, cli 346, client 258, mcp 449, `pack:release`; web
  build, lint, smoke 1,785, Vitest 4,111 of 4,112 (D26); coverage D27. Measured otherwise than the block: OpenCover, not
  Cobertura (a Cobertura merge takes the larger branch count, not the union); `packages/client` measured too;
  `@vitest/coverage-v8` installed `--no-save` in `packages/`. Not committed by this task: the queue commits.
  **Definition of Done:** P1 rows — each with a task executor ran green; TP-059 and TP-061 hold D26's reds. AC1–AC18 —
  each has a passing acceptance test; Q1 18, Q2 8, Q3 6, Q4 9. No acceptance test skipped or re-asserted. TP-028 green;
  every writer that can join an open release calls the membership lock (grep of the callers; sorting gives a stack only
  to an issue with none). Build and format met; "every test project green" not met (D26). Coverage met (D27). `grep` met.
  `Status:` names the unverified. Open: OQ4, which TD1 §13 rates major; D25; D26. §12: OQ1, OQ2, OQ6 answered; OQ3 and
  OQ5 answered by B2; OQ7 and OQ8 stand in `Status:`; OQ4 is open, for DOC1's delivery note.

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

Run them in the table's order, one session each; every block is complete on its own, and every gate runs
locally. Nothing here starts until plans 036, 037, 038 and 040 are built. None of them starts the app, a
browser or a stack: what no test proves is written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1, TD2 | ~100k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2 | ~110k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | C1, B1, Q1 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2 | ~105k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2 | ~140k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2 | ~85k |
| B3 | `be` | `be-dotnet` | Q2, B2 | Q3, Q4, T1, FE1, FE2 | ~110k |
| Q3 | `fe` | `fe-react` | TD1, C1 | B3, Q4, T1 | ~100k |
| Q4 | `ts` | `tooling-engineer` | TD1, C1 | B3, Q3, FE1, FE2 | ~80k |
| T1 | `ts` | `tooling-engineer` | Q4, C1 | B3, FE1, FE2 | ~110k |
| FE1 | `fe` | `fe-react` | Q3, C1 | B3, T1 | ~130k |
| FE2 | `fe` | `fe-react` | Q3, FE1 | B3, T1 | ~120k |
| G1 | `be` | `be-dotnet` | B3, T1, FE2 | — | ~145k |
| DOC1 | `docs` | `documenter` | G1 | — | ~100k |

**What runs together.** TD1 and TD2 run beside C1 and B1 (D9); TD2 blocks nothing. Q1 is written first,
beside TD2. When Q1 has landed, B2 starts and Q2 is written beside it; when Q2 and B2 have landed, B3
starts, and Q3 (the web journeys) and Q4 (the package tests) are written beside it, side by side. T1 starts
once Q4 has landed, FE1 once Q3 has landed, and both bind to the contract, not to B3 (D12), so they run
beside B3; FE2 follows FE1, and T1 runs beside FE1 and FE2. Q3 never runs beside FE1 or FE2, Q4 never
beside T1, and no two `fe` tasks or two `ts` tasks run together (D11). G1 waits for B3, T1 and FE2, then
DOC1.

C1, B1, TD1, TD2, Q1, B2, Q2, B3, Q3, Q4, FE1, FE2, T1 and G1 have landed; DOC1's prompt is live.

---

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
- Two things are open and go in the delivery note: OQ4 (a plain Manager has no credential for AC15's command-line
  cut) and D25 (a parent change on a cut release is not refused). The accepted minor defects are in `Status:`.
- D26's red tests belong to plans 038, 040 and 050; they are not this delivery's.

Gate: own tests — the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: cutting a release (041 DOC1)`.
This task deletes the last prompt block: file the plan (Close-out step 8).
Close out per the plan's "Close-out — every task" before you stop.
````
