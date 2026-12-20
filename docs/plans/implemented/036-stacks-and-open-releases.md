# 036 — Stacks, each with one open release — plan (2026-12-20)

**Goal:** A project's Manager lists its stacks (Backend, Frontend, Mobile…), and each stack always has
exactly one open release with a proposed, editable version and an optional target date. People,
assistants and CI credentials tag issues with a stack, target the open release ahead of time and move
an issue in when its work is in. The release list is grouped by stack; Planned and Released become
Open, Cut and Closed; the roadmap, calendar, burn-up and readiness are re-based; the CLI and MCP do the
same. Spec: `docs/specs/2026-12-20-stacks-and-open-releases-design.md` (system plan 024, F3).

**Status:** Delivered and filed (2026-12-20). Every task landed and its gate is green: C1, B1, TD1, TD2, Q1, B2–B4, T1, FE1, FE2, G1 (the whole set ran once: .NET build and format clean, every backend test project green but two reds that are not this plan's and that `master`'s `ff0b35ac` has since cleared; frontend 3587 tests; packages 795; branch coverage 89.0% backend, 82.9% frontend by G1's reading, packages not re-measured) and DOC1 (the default branch merged, `areas/releases.md` and `areas/stacks-setup.md`, the glossary, `docs/features.md` and `docs/deliveries/036-stacks-and-open-releases.md`, doc lint clean).
Delivered: a project's stacks (default Main, 1.0.0), each with one open release; an issue's stack, target release and "in the release"; the release list, detail, timeline, calendar, overview and burn-up re-based; the CLI and MCP; imports into an archived "Imported" stack. **Not delivered:** the results command of AC23 (it is `run create --stack`), AC25 for Azure DevOps (that import carries no versions), and a burn-up for a Closed release whose issues were all assigned late (D31); the cut (F8), the close (F10) and the board's In release column (F4) are other plans.
**Built but unverified:** a real pointer drag and keyboard-only reorder; `TC-STK-023`'s failed-save rollback; the TP-019 race; V19/V20 against a populated instance (TP-081); a closed release made by an import; the owner's questions OQ1–OQ5 and OQ7 (TD1 §12); the merged tree was not rebuilt or tested after the merge of `ff0b35ac`; packages' branch coverage; screenshots of both guides (pending). Minors left for the owner are in G1's As built.

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC25. UI journeys J1–J4 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the local stack in G1, not by a
browser e2e suite (D4).

---

## 1. What already exists, and what is missing

Read on the default branch (`master`, `6136b976`) on 2026-12-20, where the .NET backend is `backend/`.

| Need | Today | Gap |
|---|---|---|
| A project's list of stacks, "Main" by default | Nothing; project defaults are seeded by `tcms_seed_project_defaults` (latest body in `backend/db/migrations/V13__three_boards_and_blocking.sql:116`); the nearest is the classification lists (`frontend/src/features/settings/ClassificationSettingsPage.tsx`) | C1, B1 (table), B2 (service, endpoints), FE1 (Settings → Stacks) |
| Exactly one open release per stack, Open → Cut → Closed | `release.status` is `PLANNED`/`RELEASED` with `released_at` (`backend/db/migrations/V6__release.sql`); releases belong to a project, created, deleted and published by hand (`backend/src/Tcms.Tracker/Releases/ReleaseService.cs:44`, `:56`, `:60`) | B1 (schema), B2 (lifecycle, `NextVersion`) |
| A stack on an issue; targeting vs in the release | `issue.release_id` only, meaning "target release" (`V6__release.sql`); no stack (`backend/src/Tcms.Tracker/Persistence/Issue.cs`) | B1, B3 |
| A repository's stack | `project_repository` has none (`backend/db/migrations/V8__agent.sql`) | B1, B2, FE1 |
| Readiness and burn-up over a stack's release | Story-level counted set (`backend/src/Tcms.Reporting/Analytics/DeliveryFacts.cs`, `Tcms.Tracker/Releases/ReadinessService.cs`); results matched on version text only (`Tcms.Tracker/Releases/ReleaseFacts.cs`) | B4 |
| CI naming the stack with its results | `releaseVersion` only (`backend/src/Tcms.Execution/Ingestion/IngestionBody.cs`, `test_run.release_version`) | C1, B1, B4, T1 |
| Roadmap and calendar per stack | Roadmap by release with epics (`Tcms.Tracker/Releases/RoadmapService.cs`, `RoadmapLanes.cs`); calendar by `targetDate` (`frontend/src/features/releases/CalendarView.tsx:175`) | B4, FE2 |
| Imports keep working | `ImportReleasesAsync` creates and publishes releases per source version (`ReleaseService.cs:91`) | B2 |
| Release screens | List, detail, new and "Mark released" (`frontend/src/features/releases/*`); release field on the issue (`frontend/src/features/tracker/IssueDetailPage.tsx`) | FE1, FE2 |
| CLI and MCP | `release create|edit|list|show`, `tcms_write_release` create/update/delete/publish, `tcms_write_issue.release` by version (`packages/cli/src/writes.ts:2004`, `packages/mcp/src/writes.ts:2384`, `:1728`) | T1 |

## 2. The rules the tasks implement

The spec's `## Components`, `## Error handling` and `## API surface` are the rules. Restated here
because several tasks enforce one rule each:

- **Stack** — a new project starts with one, "Main", and its open release `1.0.0`
  (`tcms_seed_project_defaults`); every existing project gets the same in `V20`. Name 1–40 chars,
  unique per project in any case. Manager (`project:settings`) adds
  (optional first version, default `1.0.0`; the open release is made in the same transaction), renames,
  reorders, archives (refused with `409 stack-in-use` while the open release holds an issue or a
  release of the stack is `CUT`; the empty open release is deleted), unarchives (opens a release with
  `NextVersion` of the stack's last), deletes (refused with `409 stack-has-history` once any issue,
  deleted or not, has carried it). Everyone reads the list (`project:read`).
- **Release** — `OPEN | CUT | CLOSED`; one `OPEN` per active stack, none per archived stack. Members
  (`project:contribute`) edit version, target date, description while `OPEN`; `422 release-frozen`
  after. Version unique per stack in any case. No create, delete or publish operation.
- **`NextVersion`** — `[v]MAJOR.MINOR[.PATCH…][-pre][+build]` → `[v]MAJOR.(MINOR+1).0…`, same segment
  count and prefix, suffix dropped; `N` → `N+1`; anything else → `<previous>-next`; bump again while
  taken in the stack. Table in the spec's AC12.
- **Issue** (`issue:write`) — epics carry no stack and no release (`422 epic-has-no-stack`); an archived
  stack cannot be set (`stack-archived`); a release needs a stack (`release-needs-stack`), only the
  stack's open release (`release-not-open`, `release-wrong-stack`); nothing changes while in a `CUT` or
  `CLOSED` release (`release-frozen`); a stack change moves an open-release membership to the new
  stack's open release, keeping targeting or in; clearing the stack clears the release. `include` sets
  `release_included_at` (targeting the open release first if none); `exclude` clears it.
- **Counted set** (readiness and burn-up, one predicate text in both, as 020 D-f required): non-epic
  issues with `release_id` = the release whose parent is not in the same release. Scope = targeting +
  in; done = in (`release_included_at`).
- **Results** — `(release_stack, release_version)` both given: that release, stack name compared
  case-insensitively. Version alone: the one release of that version when exactly one stack has it,
  else none, and readiness reports `resultsWithoutStack`.
- **Import** — released source versions → `CLOSED` releases in the archived stack "Imported" (made on
  first need); unreleased → no release, the issues get no stack, the run report lists the names.

## 3. Files and the task that owns each

| Tree | Files | Task |
|---|---|---|
| contract | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` | C1 |
| backend | `db/migrations/V19__stacks.sql`, `V20__release_rebuild.sql`; scaffolded `Tcms.Tracker/Persistence/Stack*.cs`, `Release*.cs`, `Issue*.cs`, `IssueFact*.cs`, `Tcms.Project` repository entity, `Tcms.Execution/Persistence/TestRun*.cs`; `Release.Behaviour.cs`; `Tcms.Http/Contract/ContractModels.g.cs`; `ReleaseEndpoints.cs`, `ReleaseService.cs` (removed operations); `tests/Tcms.Server.UnitTests/ContractStubEndpointsTests.cs`; `docs/specs/2026-07-30-tcms-erd.md` | B1 |
| backend | `Tcms.Tracker/Releases/StackService.cs`, `StackEndpoints.cs`, `StackRules.cs`, `NextVersion.cs`, `ReleaseService.cs`, `ReleaseRules.cs`, `ReleaseQueries.cs`, `ReleaseEndpoints.cs`, `ReleaseBody.cs`; `Tcms.Project/IProjectRepositories.cs` and the repository endpoint; `tests/Tcms.Tracker.UnitTests/NextVersionTests.cs`, `StackRulesTests.cs` | B2 |
| backend | `Tcms.Tracker/Issues/IssueService.cs`, `IssueWriteService.cs`, `IssueEdit.cs`, `IssuePatch.cs`, `IssueBody.cs`, `IssueUpdateBody.cs`, `IssueViews.cs`, `IssueEndpoints.cs`; `Tcms.Tracker/Facts/IssueFactProjection.cs`; `tests/Tcms.Tracker.UnitTests/IssueReleaseRulesTests.cs` | B3 |
| backend | `Tcms.Tracker/Releases/ReadinessService.cs`, `ReleaseFacts.cs`, `RoadmapService.cs`, `RoadmapLanes.cs`; `Tcms.Reporting/Analytics/DeliveryFacts.cs`, `BurnUpService.cs`; `Tcms.Execution/Ingestion/IngestionBody.cs`, `IngestionWrite.cs`, `IngestionService.cs`; `Tcms.Execution/Runs/RunWriteBody.cs`, `RunWrite.cs` | B4 |
| packages | `packages/cli/src/reads.ts`, `writes.ts`, `commands.ts`; `packages/mcp/src/reads.ts`, `writes.ts`, `tools.ts` | T1 |
| frontend | `src/api/queries/stacks.ts` (new), `releases.ts`, `keys.ts`, `index.ts`; `features/settings/StacksSettingsPage.tsx` (new), `SettingsSubnav.tsx`, `useSettingsSections.ts`, `RepositoriesSettingsPage.tsx`; `features/tracker/IssueDetailPage.tsx`, `IssueNewPage.tsx`, `StackField.tsx` and `ReleaseField.tsx` (new); `src/lib/labels.ts`; `src/app/router.tsx` (settings route) | FE1 |
| frontend | `features/releases/ReleaseListPage.tsx`, `ReleaseDetailPage.tsx`, `ReleaseNewPage.tsx` (deleted), `RoadmapView.tsx`, `CalendarView.tsx`, `nextRelease.ts`, `releaseBadge.ts`; `features/analytics/BurnUpFigure.tsx`, `exportCsv.ts`; `features/projects/ProjectOverviewPage.tsx`; `src/app/router.tsx` (the `/releases/new` redirect), `CreateMenu.tsx` | FE2 |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running: the
integration suite boots Postgres 17 through Testcontainers. One gate runs at a time.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.Tracker.UnitTests                                 # one project per call (MSB1008)
dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Stacks."
(cd ../frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/releases)
(cd ../packages && npm ci && npm run build && npx vitest run --root cli src/writes.test.ts)
```

**Coverage floor.** coverlet and reportgenerator, ≥ 80% of branches over the task's changed files:

```bash
dotnet test tests/Tcms.Tracker.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*NextVersion.cs;+*StackRules.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**Telemetry.** B2–B4's endpoints take span and metric names from the existing scheme (see
`TrackerTelemetry` — the release publish span `ReleasePublishSpan` is removed with publish; stack
writes add `StackWriteSpan`). G1 runs the telemetry smoke (`deploy/local/smoke.sh`).

**What a halfway stop leaves:** after B1 the schema is new, the new operations answer `501`, and
create, delete and publish of releases are gone, so no release can be made until B2. After B2 stacks
and releases work, issues cannot take a stack until B3. After B3 issues do, but readiness, burn-up,
roadmap and results still read the old counted set until B4. No screen shows any of it until FE1.

## Decisions

**D1 — The spec file is dated, not numbered.** `docs/specs/` names files `YYYY-MM-DD-<name>.md`
(plan 034 D1). Cost: none.

**D2 — Gates run locally.** `CLAUDE.md`'s standing directive since 2026-12-16. Cost: none.

**D3 — Q1 is written in `backend/tests/Tcms.IntegrationTests`** (NUnit, Testcontainers,
`TcmsAppFactory`), as plans 034 and 035. Cost: none.

**D4 — No browser e2e suite; the journeys are RTL journey tests in FE1 and FE2 plus a manual walk in
G1** on the local stack (`docker compose up --build`, `seed-demo-data`). The repository has no
Playwright harness (plan 034 D6). Cost: drag-to-reorder in Settings → Stacks is proven on jsdom events
until G1's walk.

**D5 — The gate task is `fe-react`**, as plans 034 and 035. Cost: a backend failure found in G1 is fixed
by a frontend-specialist session; G1's prompt carries the backend traps.

**D6 — Plan 035 lands first.** It takes `V17` and `V18`; this plan takes `V19` and `V20` (system plan
D19, D28). B1 stops with `PLAN_QUEUE: BLOCKED plan 035 not landed` if
`backend/db/migrations/V18__attachment_project_backfill.sql` does not exist. Cost: F3 is not built
beside F2.

**D7 — Two migrations: `V19` schema, `V20` delete-then-`NOT NULL`.** Schema and data in separate files
(`.claude/rules/data/data-migrations.md`), as plan 035 D9. `V20` deletes every release row (system plan
D5). Cost: none on a rebuilt instance; an instance that kept data loses its releases, by decision.

**D8 — The tracker's release folder is `backend/src/Tcms.Tracker/Releases/`**, and its board folder
`Boards/`, not `Release/` and `Board/` as system plan §3 and §5 wrote before plan 030 had run. Recorded
in the system plan as D28 with §3 and §5 corrected. Cost: none.

**D9 — The release create, delete and publish operations are removed outright, with no deprecation
period.** One deployable; the CLI and MCP ship from the same instance's `/downloads`
(`docs/specs/client-distribution.md`) and change in T1; instances may be rebuilt (D5). Cost: an older
CLI calling `release create` gets `404` until updated.

**D10 — `NextVersion` is a pure static class in `Tcms.Tracker/Releases/`**, so F8's cut calls it
without a service. Cost: none.

**D11 — Readiness and burn-up change their counted set in one task (B4)**, the predicate text kept
identical in `ReadinessService` and `DeliveryFacts` as 020 D-f required, with a test comparing them.
Cost: none.

**D12 — A new project starts with one stack, "Main", and its open release `1.0.0`; `V20` gives every
existing project the same.** The interview first answered "no stacks"; the owner reversed it the same
day (relayed: seed a default that can be changed), and the spec records both. B1 restates
`tcms_seed_project_defaults` in `V19`. Cost: a project with several stacks renames "Main" or archives
it; the empty state remains for a project whose Manager removed every stack.

**D13 — Where C1's contract differs from the spec's sketch (2026-12-20).** Spec reading, then what
is in `openapi.yaml`:
- *`RoadmapView {lanes:[{stack, releases:[{release, epics}]}]}`* → the schema keeps its existing name
  `Roadmap` (there is no `RoadmapView` schema; that is a React component) and its flat
  `RoadmapRelease` (the release's fields beside `epics`), inside a new `RoadmapLane {stack: StackRef,
  releases}`. `RoadmapRelease` gains a required nullable `date`, the day the server draws it on, so
  no client repeats the open/cut/closed rule; `RoadmapEpic.releaseId` is removed (an epic carries no
  release).
- *`ReleaseRef {id, version}` on `Stack.openRelease`* → `ReleaseRef` gains a required `status`, so an
  issue's frozen release is known without a second read (`release-frozen`).
- *`ReadinessSummary.resultsWithoutStack`* → also `ReleaseTests.resultsWithoutStack` (required), the
  detail screen's copy of the same number.
- *`Issue` gains `stackId`, `stack`, `releaseState`* → required and nullable, so they are present on
  every `Issue`; on `IssueSummary` `stack` and `releaseState` are **optional** nullable (a list row,
  and fewer fixtures to touch).
- *"Release detail … its issues"* has no operation in the spec's map → `listIssues` gains a `releaseId`
  filter (issues targeting or in that release). Without it the Targeting / In the release lists
  cannot be drawn. B3 implements it, FE2 reads it.
- *The results input* → `releaseStack` on `IngestionInput`, and also on `TestRunInput` and `TestRun`
  (B4's `RunWriteBody`/`RunWrite` store the column, so a run created by hand carries it too); not on
  the run-clone input.
- `Release` and `ReleaseSummary` carry `cutAt`/`closedAt` as required nullable.
- The issue inputs' `release` replaces `releaseId`: `release-not-open` and `release-wrong-stack` are
  declared (the spec names them) but nothing in `TARGET|NONE` can trigger them; B3 keeps the checks
  for a future caller naming a release.
- `ProjectRepositoryInput.stackId`: absent leaves the stack on a `PATCH`, null clears it (the
  operation was a full replacement of five required values).
Cost: B3, B4, T1, FE1, FE2 read the names above; their blocks say so.

**D14 — The new `release` CHECKs are `NOT VALID` in V19 and validated in V20 (2026-12-20).** Plan reading: V19 adds the CHECKs,
V20 deletes and sets `NOT NULL`. Built: V19 as written would fail on any instance that still holds a `PLANNED` or `RELEASED` row
(neither satisfies `status IN ('OPEN','CUT','CLOSED')` or the cut/closed pairings), so the three CHECKs are added `NOT VALID`
(enforced on every new write from V19 on) and V20 runs `VALIDATE CONSTRAINT` after its delete. V20 also clears `issue_fact`'s
`release_id` and `release_assigned_at`, which carry no FK and would otherwise point at deleted releases. Cost: V20 has two
statements the plan did not list.

**D15 — The stub count is in `Tcms.ContractTests/ContractRouteTableTests.cs`, not `ContractStubEndpointsTests` (2026-12-20).**
Plan reading: "move the stub count in ContractStubEndpointsTests by the nine". That file tests the stub mechanism over a two-operation
fixture and holds no count; the count of real stubs is `Should_AccountForEveryOperation_When_StubbedAndPortedAreCounted`, which B1
moved from 0 to 9 (B2 → 2, B3 → 0). The plan's gate runs `Tcms.Server.UnitTests` only, so `Tcms.ContractTests` stays red for the
other reasons listed in B1's As built until B4. Cost: none.

**D16 — B1 edited readers and views other tasks own, and mapped `issue_fact` (2026-12-20).** Plan reading: B1 touches
`ReleaseEndpoints.cs`, `ReleaseService.cs` and the scaffolded entities only. Built: the regenerated models changed the constructors of
`Roadmap`, `ReadinessSummary`, `ReleaseTests`, `Issue`, `IssueSummary`, `ReleaseRef`, `RepositoryView` and `TestRun`, and the
solution must build for the scaffold and the gate to run, so each reader got the smallest honest change (B1's As built lists them).
`tools/scaffold.sh Tracker … issue_fact` makes `issue_fact` a mapped entity, which it was not. Cost: B2–B4 find stopgaps in the files
their blocks name.

**D17 — TD1 bound rows beyond its listed executors, and found the spec and the contract apart (2026-12-20).** Plan
reading: TD1 binds `qa-api-dotnet`, `be-dotnet` (B2, AC12 only), `tooling-engineer`, `fe-react` and G1. Built: the test plan also
binds `be-dotnet` B3 (TP-049 the issue decision table, TP-056 the projection columns) and B4 (TP-058 the shared predicate), all
of which the plan's own B3 and B4 blocks already name, and binds TP-081 (V20 over releases that issues, runs and `issue_fact`
point at; B1 listed that as built but unverified) to Q1 in `Schema/ReleaseRebuildMigrationTests.cs`, a file Q1's block did not
name. The test plan's §12 records eighteen assumptions; the six that need the owner are `OQ1` (the import report has no
field for unreleased version names), `OQ2` (Azure DevOps brings no versions), `OQ3`, `OQ4`, `OQ5`, `OQ7`. Cost: Q1 builds one
more row outside `Acceptance/Stacks/`; B2 owns the stale `ReleaseEndpointTests.cs:113` (OQ11).

**D18 — TD2 designed J1 for three groups, not the spec's two (2026-12-20).** Spec reading: J1 ends with "Releases shows two groups,
each with its open release" (and TP-002 repeats it). Built: AC4 gives every new project the stack Main, so after adding Backend and
Frontend the list has three groups (Main, Frontend, Backend); `TC-STK-001` asserts three and says why (`Q-1`). The journey text
predates the owner's "seed a default" reversal that the spec records under "Decisions from the interview". Cost: the RTL and walk
rows for J1 (TP-001, TP-002, TP-009) must expect three groups unless the owner wants Main removed first.

**D19 — Q1 wrote the contract's answers, not the test plan's assumptions, where the two differ (2026-12-20).** Plan reading: test plan §12
assumes a foreign or archived `stackId` is `404` or `422 stack-archived` (OQ15, TP-071, TP-046), a reorder naming an unknown id is `404`, and
leaves OQ3, OQ5 and OQ6 to the owner. Built: C1's `openapi.yaml` is more specific, and the contract wins: a `stackId` that is archived or another
project's is **`400` on the field `stackId`** on a repository edit and on createIssue/updateIssue; a reorder with a missing, repeated, archived,
unknown or foreign id is `422 stack-order-incomplete`; unarchiving a stack with no release opens `1.0.0` (OQ3); a description is editable on a Cut or
Closed release (OQ5); a stack name of 0 or 41 characters is `400` on `name` (OQ6). An archived stack set on an *issue* that does not already carry it
stays `422 stack-archived`. Cost: the test plan's rows read differently from the tests; the tests cite the contract in their summaries.

**D20 — B1's release reads answer `500`, so 24 Q1 tests fail for a reason nobody recorded (2026-12-20).** Plan reading: every Q1 test is red on
`501`, a missing refusal or the old counted set, and B1's `ReleaseService` is a working scaffold. Built: `getRelease`, `updateRelease` and `listReleases`
throw on any release that exists. Reproduced by calling `IReleaseService.GetAsync` in a scope: EF Core cannot translate
`ReleaseService.FiguresAsync`' `Where(issue => … releaseIds.Contains(issue.ReleaseId))` over a `Guid?[]` followed by the `GroupBy` on
`ReleaseIncludedAt != null` (`InvalidOperationException: The LINQ expression 'DbSet<Issue>() … could not be translated`). The existing
`ReleaseEndpointTests` PATCH test dies on the same line, which hid behind its own stale `releaseId` (OQ11). Q1 fixes no product code and
leaves the 24 red on `500`; **B2 must repair `FiguresAsync` first** (key the tally on `Guid` with a non-null filter, or group in memory) and then these
turn to their own reasons. Cost: the first B2 run shows 24 tests changing reason, not turning green.

**D21 — Thirty-three Q1 tests are green today, by design (2026-12-20).** Plan reading: each Q1 test is red. Built: some rows assert a
refusal or a fact the code already holds (authentication before the stubs, `404` for another company's release, B1's removal of release create, delete
and publish, B1's roadmap lanes and dates, V20 itself). They stay as guards, named in the As built, because a test that goes red later
for a regression is worth more than one rewritten to fail. The rows that are *only* guards today and have no red twin are TP-034's refused create,
the roadmap's lane and date rows and TP-081.

**D22 — Q1 recorded the rows the spec leaves open as follows (2026-12-20).** TP-035 asserts audit rows about the stack id and `outbox` rows whose
event type reads `StackChanged` (the event's exact name is B2's); TP-056's history arm asserts only that audit rows about the issue increase
after a stack, a target and an include change (the action names are B3's); TP-064 asserts that a *clone* of a run takes no `releaseStack` (the clone
input does not carry one); TP-074 asserts the report's `droppedFields` lists the unreleased version's name (OQ1); an unknown stack in a result
counts for no release and is not in `resultsWithoutStack` (OQ7); a cut release is drawn on the UTC day of `cutAt` (OQ10). B2–B4 change one of these
only by a dated decision.

**D23 — `createStack`'s `Idempotency-Key` is kept in the creation's audit row (2026-12-20).** Plan reading: the operation takes a key and
a replay answers `200` with the first stack; the plan names no column. Built: `stack` has no key column (V19 is landed, `V21` is claimed by plans 037
and 038), so the key is written into the `stack.created` audit row's `changes` (`idempotencyKey`), and a replay is the caller's own
`stack.created` rows of the project, newest 200, whose key matches and whose stack still exists. A same-name request with no or another key is `409
stack-name-taken`; a race between two creates of one key and name answers the replay when the loser can find the winner's row, else `409`. Cost: a lookup
by scan of at most 200 audit rows, only when a key is sent; no column to index. A real column is a later migration if replays ever matter at volume.

**D24 — Imports put the issues of a released version in the Imported stack, "in" the closed release; unreleased versions are dropped fields (2026-12-20).** Plan
reading: "released versions → CLOSED releases in an archived Imported stack; unreleased → no release, names listed in the run report". Built: also
`Issue.Imported` takes `stackId` and sets `release_included_at` to the import time when the issue names a released version (a closed release's issue is shipped,
and a release without a stack would break plan §2's "a release needs a stack"); the report lists each unreleased version as a dropped field of type `version`
(`DroppedFields.Of`, so the preview says the same) with the count of issues naming it, which raises `droppedValueCount` and moved `ImportReportMatchesPreviewTests` from 8 to 12.
An "Imported" stack of any name case and state is reused, so a Manager's own gains no twin (OQ16). Cost: B3's `IssueWriteService` need not know about imports.

**D25 — A reorder records one audit row per stack that moved, an archive lets go of deleted issues, and a Project port carries the stack check (2026-12-20).** Plan
reading: "every stack write ... an audit row". Built: a reorder writes `stack.moved` for each stack whose position changed (the audit helper takes one target) and none when
the order is the one held (200 unchanged); archiving clears `release_id` and `release_included_at` of soft-deleted issues still pointing at the open release
(`ck_issue_release_included` forbids the foreign key's `SET NULL` from leaving the stamp) and records the coalesced `IssuesChanged`; and the repository's `stackId` check
goes through `Tcms.Project.IProjectStacks`, implemented by `StackService`, because `Tcms.Project` may not read a tracker table. Cost: none.

**D26 — B3 left the spec silent on four points; each was decided as follows (2026-12-20).** (1) Moving an issue that is *in* a release to another stack's open release (a stack change)
restamps `release_included_at` with the move's time; the same release again keeps the first stamp. Spec reading: "keeping targeting or in" says nothing of the stamp; a kept stamp would
make the burn-up done line step before the scope line (`release_assigned_at` restamps on a release change). (2) `release: null` or absent is "nothing said", not `NONE`; only `NONE` leaves.
(3) An unknown, deleted or other-project `stackId` is `400` on `stackId` before any rule runs, so an epic given an unknown stack answers `400`, not `epic-has-no-stack`; an archived one the
issue does not already carry is `422 stack-archived` (Q1, D19). (4) `release-not-open` and `release-wrong-stack` are checked in the rules against the open release the service reads, so
they are unreachable through the API (D13) and a missing open release answers `release-not-open`. Cost: none.

**D27 — B4 left the spec silent on six points; each was decided as follows (2026-12-20).** (1) `excludedSpikes` is served as 0 and `inProgress`/`notStarted` split the issues only *targeting* the release
(`notStarted` = status kind `NOT_STARTED`, `inProgress` = any other kind, a finished one not yet moved in included), so `done + inProgress + notStarted = total`. Spec reading: "the count names are unchanged" and the counted set is
every non-epic issue, so no type is left out; the old reading kept spikes out of both numbers. The 030 test `Should_BlockNothing_When_TheOpenIssueIsASpike` asserted the superseded rule and was rewritten
(`Should_BlockOnTheSpike_…`). (2) "Done" is `release_included_at`, not the status kind; a story whose status is Done but is not in the release is a blocker. 030/031 harness helpers that staged "done" by status now also stamp the inclusion.
(3) A version shared by several releases is counted over every release of the project, archived stacks included, so an imported closed release of "2.4.0" and a new open "2.4.0" make a stackless result ambiguous; a result whose run row is
gone counts as stackless (the 030 tests seed `execution_fact` rows with invented run ids), but no run is named for it. (4) `resultsWithoutStack` counts execution rows of the version with no stack, not distinct cases or runs.
(5) An epic is listed under every release a descendant at any depth targets or is in (recursion over `parent_id`); "unscheduled" is an epic with no placement, whatever its dates. (6) The two predicate copies live in
`CountedSet.cs` and `DeliveryFacts.cs` (the only Reporting file naming `issue_fact`), and the test that holds them equal lives in `Tcms.Tracker.UnitTests`, which reads both sources as text. Cost: none.

**D28 — T1 built three things differently from the plan's wording (2026-12-20).** (1) The plan and spec say `tcms issue create|edit --stack` and
`tcms issue edit --release`, but no `issue edit` existed and `issue release` was the only CLI writer of the field. Built: `issue edit` with
exactly `--stack` and `--release` and `issue release` removed. Other reading: a full `issue edit` over every `IssueUpdate` field, rejected because
the surface document §6 keeps the field-by-field update on the MCP side. (2) The spec's `tcms result post … --stack NAME` and "the results tool takes
`stack`" name a command and a tool that do not exist. Built: `run create --stack NAME` and `tcms_write_run` `releaseStack` (the contract's own name,
beside `releaseVersion`). Other reading: a new ingestion command or tool, rejected because `POST /ingestions` is deliberately off the surface. (3) `release`
on an issue is `target | in | none`, with `target` spelled `release: TARGET` followed by `…/release/exclude`, so that an issue already in the release goes
back to targeting; the contract's PATCH alone would leave it in. Other reading: `target` as the PATCH alone, which makes `in` irreversible from this
surface except by `none` and a re-target. Cost of (3): two calls, and an exclude that answers `200` unchanged for an issue that was not in. Also recorded:
`reorderStacks` is on neither surface (the spec's CLI list omits it).

**D29 — FE1 decided five points the plan left open or worded differently (2026-12-20).** (1) The plan names only `useCreateRelease` for deletion; `useDeleteRelease`
and `usePublishRelease` were deleted as well, because both call operations C1 removed and `api/contractOperations.test.ts`, which is in FE1's gate, fails on them. Other
reading: leave them to FE2, which leaves FE1's gate red. (2) The backlog's bulk "Move to release" is **kept**: each option is a stack's open release ("Backend 2.4"),
choosing it sends `{stackId, release: 'TARGET'}` (it sets the stack too, since the release is always the stack's open one), and "— No release —" sends `{release: 'NONE'}`.
The backlog's release *filter* now labels each release `<stack> <version>`. Other reading: remove the control, which takes away the only bulk way to plan. (3) "Delete
shown only when allowed" is `issueCount === 0`: a stack with issues can never be deleted, and the client cannot see history, so an empty stack that has carried issues still
offers Delete and the dialog shows `stack-has-history`. Other reading: ask the server first, which has no operation. (4) Reorder follows the backlog's pattern — a pointer
drag handle and ↑ / ↓ buttons, no `KeyboardSensor` — not `ColumnEditor.tsx`'s, which has no drag and moves a status through a menu. (5) The Repositories page is a list of cards,
so the "Stack column" is a Stack row on each card. Cost of (2): the bulk move can change an issue's stack as a side effect, and an issue already in the release is sent `TARGET`
again (the contract keeps it in).

**D30 — FE2 built six things differently from, or beyond, the plan's wording (2026-12-20).** (1) **An unprefixed `/releases/:releaseId` route was added** (`ReleaseRedirect`: reads the
release, redirects to `/projects/<its project>/releases/<id>`). FE1's issue screens (`ReleaseField`, `TaskPanels`) link to `/releases/:id`, which no route answered — a 404. Other reading:
change FE1's three links to the project-scoped path, which needs the project id each already has only through the issue; the redirect also serves a pasted address. (2) The list filters
**client-side** over the one `useReleases` read instead of passing `stackId`/`status` to the server, so the list, roadmap and calendar share one cache entry as the spec's Rendering plan says.
Other reading: one query per filter combination. (3) The overview's "Next release" panel was **replaced**, not extended, by "Open releases": the panel's meters, no-run text, red
done-but-failing note and the readiness fallback are gone (the release screen carries them), and the line shows the row-level badge. Other reading: keep the single-release body beside the
per-stack lines — a second answer to "which release is next" on one page, against the two-contradictory-numbers rule the file already cites. The tiles stay, over the nearest open release.
(4) CreateMenu's Release entry is **removed**, not redirected: "CreateMenu updated" read as there being nothing to create. (5) The release edit is a **dialog** (`ReleaseEditDialog`), not inline
fields in the header: the header holds a title, meta and actions, and the dialog is the product's existing edit pattern (`StackDialogs`). (6) `windowOf` reads lanes only: an unscheduled
epic's dates still do not widen the window (it was so before). `devFaults.ts` was not in the plan's list; its `release` arms fabricated the pre-C1 shapes and now answer the new ones.

**D31 — The burn-up's "baseline is the import" refusal now applies to a closed release only (2026-12-20, G1).** Plan reading (B4, unchanged from 020): a release whose issues were all assigned after the release row was created answers
`sufficiency.sufficient = false` and no points ("the original-scope baseline is the import, not a plan"). The walk of `TC-STK-002` (one story targeted, moved in, burn-up expected "scope 1, done 1") saw the chart withheld: with this plan every open release exists before its issues, so every new release read as an import
and the burn-up could never draw. Built: `ReleaseBaseline` carries `Closed` (`status = 'CLOSED'`, read in `DeliveryFacts.ReleaseAsync`) and `BurnUpService.SufficiencyOf(counted, addedLate, closed)` refuses on all-late only when `closed`; an open release with late scope draws its scope and done lines and still reports
`scopeAddedAfterCreation`. Other reading: keep the refusal and show an open release's burn-up only after a first issue predates it, which makes the chart unreachable on the plan's main path and contradicts the spec's "burn-up keeps a real scope line". The 020-era
unit test was split (`Should_SayTheBaselineIsTheImport_When_EveryIssueOfAClosedReleaseWasAssignedLate`, `Should_DrawTheChart_When_EveryIssueOfAnOpenReleaseWasAssignedAfterItWasCreated`); no Q1 test named the rule. Cost: a closed release that was not imported, with all scope added after creation, is also refused until F8 gives a cut a baseline of its own.

**D32 — G1's coverage file lists use `df84cf22^`, not the plan file's first commit (2026-12-20, G1).** Plan reading: the changed files are `git diff --name-only $(git log --diff-filter=A --format=%h -1 -- docs/plans/036-…md) HEAD`. Built: on this branch that commit is `5343a3da`, long before C1, and the diff
names 3345 `src` files, so the "plan's files" would have been most of the solution. The lists in G1's As built use C1's parent (`df84cf22^`) and exclude `ContractModels.g.cs` (generated), and for the frontend `schema.d.ts`, with `git diff --relative` (035 G1's finding). Cost: none; DOC1 or a later gate task that reuses the command line should change it too.

**D33 — Releases are documented in two new guides, not in the work guide (2026-12-20, DOC1).** Plan reading: "the work-area guide in `docs/business-model/`" describes stacks, releases and the commands. Built: `areas/releases.md` (AREA-009) and `areas/stacks-setup.md` (AREA-010).
`areas/work.md` is AREA-007, "descriptions, comments and files", at 2,300 of the 2,500 words a guide holds, and its scope line excludes boards, the backlog and statuses; a releases section would have broken both. One guide for the whole feature ran to 3,280 words, so it is split by person
(the guide-shape rule): Managers' set-up in one, everyone else in the other. Other reading: add a section to `work.md` and cut it back, which loses the work guide's description and the content for the cut. Cost: two guide ids, two INDEX lines; F8 and F10 will extend `releases.md`, which is at the limit.

## Answered questions (2026-12-20)

The interview's answers are in the spec's `## Decisions from the interview`; the calls the owner
directed the session to make from standard practice are its `## Engineering calls`. None arose while
writing this plan.

## Open questions

TD1's test plan (`docs/test-plans/036-stacks-and-open-releases.md` §12) lists `OQ1`–`OQ18`, each planned on a stated
assumption so no task waits. Owner decisions wanted: `OQ1` (where the import report lists unreleased versions), `OQ2`
(Azure DevOps and AC25), `OQ3` (unarchive with no release left), `OQ4` (delete after an issue let go of the stack),
`OQ5` (description of a Cut release), `OQ7` (results naming an unknown stack).

## 5. Tasks

### C1 — the contract: stacks, the three release states, issue stack and release, results' stack

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `### Endpoint map`: seven stack
operations, `includeInRelease` and `excludeFromRelease`; `listReleases`' `stackId` and `status`
filters; the changed `Release`, `ReleaseSummary`, `ReleaseStatus` (`OPEN|CUT|CLOSED`), `Issue`,
`IssueInput`/`IssueUpdate` (`stackId`, `release: TARGET|NONE`), `ReadinessSummary`
(`resultsWithoutStack`), `RoadmapView` (lanes by stack), the repository schema (`stackId`) and the
results input (`releaseStack`); the new `Stack`, `StackInput`, `StackUpdate`, `StackOrder` — each with
its `required` array. `createRelease`, `deleteRelease` and `publishRelease` are removed. Both TypeScript
copies are regenerated and both fixture factories build the new shapes.
**Depends on:** —
**Budget:** ~120k. Floor 25k. Skill `tooling:tool-capability-contract` 8k. Spec `## API surface`,
`## Components` 8k; plan §2 3k. `openapi.yaml`'s release, roadmap, burn-up, issue, repository and
ingestion paths and schemas ~25k. Fixtures and `contractBodies.ts` ~8k. Modified YAML 4k; regenerated
copies (diff stat) 2k; fixtures 3k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`.
Do not run the unfiltered suites. The C# models are B1's, so `Tcms.ContractGen.Tests` is red from C1
until B1; record that under As built.

- Descriptions state each operation's key (plan §2) and its refusals (spec `## Error handling`).
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code (B1–B4), call sites (T1, FE1, FE2).

**As built (2026-12-20):**
- `docs/specs/openapi.yaml`: nine new operations (`listStacks`, `createStack`, `updateStack`,
  `reorderStacks`, `archiveStack`, `unarchiveStack`, `deleteStack`, `includeInRelease`,
  `excludeFromRelease`); `listReleases` takes `stackId` and `status`; `createRelease`,
  `deleteRelease`, `publishRelease` and the `ReleaseInput` schema are gone. Each operation's
  description names its key and its refusals with their `type`; `422` is declared inline, as the
  contract already does (no `UnprocessableEntity` component). New schemas `Stack`, `StackRef`,
  `StackInput`, `StackUpdate`, `StackOrder`, `RoadmapLane`, `IssueReleaseState`
  (`TARGETING|IN`), `IssueReleaseIntent` (`TARGET|NONE`); path parameter `StackId`. A walk over every
  changed schema and path found no object without a `required` array (`required: []` where every
  field is optional).
- Regenerated: `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`
  (`openapi-typescript` 7.13.0). Both `fixtures.ts` build the new shapes (`stack`, `stackRef`,
  `stackInput`, `stackUpdate`, `stackOrder`, `roadmapLane`; the `a…` spellings in the frontend);
  `frontend/src/api/types.ts` gained the aliases and lost `ReleaseInput`. Both `contractBodies.ts`
  are **unchanged** (the walker needed nothing), so the marked regions are still byte-identical
  (`contractPairing.test.ts` green).
- `packages/client/src/test/shapesContract.test.ts`: `IssueInput.releaseId` left `UNOFFERED`;
  `IssueInput.stackId`, `IssueInput.release` and `TestRunInput.releaseStack` joined it, each saying T1
  offers it. This file is not in the plan's file list; the check cannot pass without it (D13).
- **Gate green:** `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root
  client src/test/contractPairing.test.ts src/test/shapesContract.test.ts
  src/test/citedFiles.test.ts)` → 3 files, 13 tests passed.
- **Red on purpose, owned by later tasks:** `Tcms.ContractGen.Tests` and the C# models (B1); `tsc -b`
  in `frontend/` — 26 errors in `api/queries/releases.ts`, `features/board/BacklogView.tsx`,
  `features/releases/*` (+ tests), `features/projects/ProjectOverviewPage.test.tsx`, `lib/labels.ts`
  (FE1, FE2); `tsc` in `packages/cli` (16) and `packages/mcp` (8) (T1). No `cli`/`mcp`/frontend suite
  was run. The contract was never run against a server.

### B1 — V19, V20, scaffolded entities, contract models, 501 stubs, removed operations

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V19__stacks.sql` and `V20__release_rebuild.sql` apply on an
empty database after `V18`, per the spec's `### Tables`. `stack` is RLS-forced and passes
`SchemaConventionTests`; `uq_release_open_per_stack` refuses a second `OPEN` row for one stack (a test
in `Schema/`). Entities are re-scaffolded; `Release.Behaviour.cs` has `Status` `Open|Cut|Closed`, no
`Publish`. The C# contract models are regenerated; the nine new operations answer `501` from the
contract stub table; create, delete and publish of releases have no endpoint or service method.
**Depends on:** C1 (the contract the stubs and models follow).
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k. Plan §2, D6, D7, D9 5k;
spec `## Data model` 6k. `V6`, `V3`'s `issue_fact`, `V8`'s `project_repository`, `V1`'s RLS block ~10k;
`Release*.cs`, `ReleaseService.cs`, `ReleaseEndpoints.cs` ~12k; `SchemaConventionTests` ~8k. Migrations
created 5k; scaffold output and `ContractModels.g.cs` (diff stat) 3k; behaviour and removals 5k; one
schema test 2k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy."`,
then the floor over `Release.Behaviour.cs`. Do not run the unfiltered suite.
`Tracker/ReleaseEndpointTests` exercises the removed operations: delete those test methods, name each
in As built, and leave the rest for B2.

- First: if `backend/db/migrations/V18__attachment_project_backfill.sql` is missing, stop with
  `PLAN_QUEUE: BLOCKED plan 035 not landed` (D6).
- V19 per the spec: `stack`; `release.stack_id` (nullable), status `CHECK`, `cut_at`, `closed_at` and
  their `CHECK`s, `released_at` dropped, `uq_release_version` → `uq_release_stack_version`,
  `uq_release_open_per_stack`; `issue.stack_id`, `issue.release_included_at` and its `CHECK`;
  `issue_fact.stack_id`, `issue_fact.release_included_at`; `project_repository.stack_id`;
  `test_run.release_stack`. RLS block and grants as `V1`'s. Comments carry the why, as `V6` does.
  `tcms_seed_project_defaults` restated (`CREATE OR REPLACE`) from its latest definition in the
  directory, with a "Main" stack and its `OPEN` release `1.0.0` added.
- V20: `DELETE FROM release;` (comment cites system plan D5), a "Main" stack and its open release
  `1.0.0` for every project, then `ALTER TABLE release ALTER COLUMN stack_id SET NOT NULL`.
- Entities through `tools/scaffold.sh` (plan 025 D16), never by hand: `Tracker stack release issue
  issue_fact`, `Project project_repository`, `Execution test_run`.
- The ERD (`docs/specs/2026-07-30-tcms-erd.md`) gains `stack` and the changed columns.
- Remove `CreateAsync`, `DeleteAsync`, `PublishAsync` and their endpoints; `ImportReleasesAsync`
  compiles against the new row and is rewritten in B2 (until then it creates nothing: return an empty
  map and say so in As built).
- **Not in B1:** stack behaviour (B2), issue rules (B3), readers (B4).

**As built (2026-12-20):**
- `backend/db/migrations/V19__stacks.sql` and `V20__release_rebuild.sql`. V19 also adds `ix_project_repository_stack` (every
  FK indexed) and restates `tcms_seed_project_defaults` from V13 (V14–V18 do not touch it). The three new `release` CHECKs are
  `NOT VALID` in V19 and validated in V20, and V20 clears `issue_fact.release_id`/`release_assigned_at` (a projection with no
  FK does not follow `ON DELETE SET NULL`): D14. No GRANT: `ALTER DEFAULT PRIVILEGES` gives `tcms_app` its rights
  (`deploy/postgres/initdb/10-tcms-roles.sql`).
- Scaffolded (whole-module table lists, because a partial list drops the FKs to tables outside it; the Tracker, Project and
  Execution lists are `grep ToTable` over each module's `*Configuration.cs`): new `Stack`, `IssueFact` (now a mapped entity,
  still written only by raw SQL in `IssueFactProjection`) and their configurations; changed `Issue`, `Release`, `ProjectRepo`,
  `TestRun`. `ReviewParticipation.cs` changed by one doc comment: the live column comment moved with V16.
- `Release.Behaviour.cs`: `Create(id, companyId, projectId, stackId, version, …)` born `OPEN`, `Rename`, `Revise`; no `Publish`.
  100% branches (2 of 2) over it.
- `ContractModels.g.cs` regenerated. Nine operations answer `501` (`includeInRelease`, `excludeFromRelease` and the seven stack
  ones). The stub count is asserted in `tests/Tcms.ContractTests/ContractRouteTableTests.cs` (now `Has.Count.EqualTo(9)`), not in
  `ContractStubEndpointsTests`, which has no count: D15.
- Removed: `CreateAsync`, `DeleteAsync`, `PublishAsync`, their endpoints, `ReleaseOutcome.Deleted`, `ReleasePublishSpan`, the
  `ReleasesPublished` counter. `ImportReleasesAsync` compiles and returns an empty map: it creates nothing until B2.
- Removed tests: `ReleaseEndpointTests` — `Should_Answer201AndListItNotTested_When_AReleaseIsCreated`,
  `Should_Answer400Naming_TheVersion_And409_When_ItIsBlankOrTaken`, `Should_LetAMemberWriteAndNotCut_When_TheyAskForReleases`,
  `Should_Answer200Then204_When_AReleaseIsPublishedAndDeleted` and the three anonymous-`401` rows for create, delete and publish;
  `ReleaseReadinessTests` — `Should_NotRestampReleasedAt_When_PublishedTwice`, `Should_AnswerDuplicate_When_TheVersionIsTaken`
  (they exercised the same removed operations; not named in the prompt); `ReleaseRowTests` — the two `Publish` tests;
  `ReleaseRouteTests` — the create and delete route tests (publish's became update's); the manager/member/credential reach tests
  lost their publish assertions (`Should_PublishAReleaseAndReadTheAuditTrail…` → `Should_ReadTheAuditTrail…`,
  `Should_Answer403_When_AMemberPublishesAReleaseOrReadsTheAuditTrail` → `…AMemberReadsTheAuditTrail`). B2 owns their replacements.
- To compile against the new contract, B1 made the minimum change in files other tasks own, each marked so that task rewrites it:
  `ReleaseService` list/detail fill `stackName`, `targetingCount`, `includedCount` by a plain tally of the issues naming the
  release (B4: the counted set); `RoadmapService`/`RoadmapLanes` draw a lane per active stack with each release at its date and
  every epic unscheduled (B4); `ReadinessRules`/`ReadinessService` answer `resultsWithoutStack` 0 (B4); `IssueViews` fills
  `stack`, `stackId`, `releaseState`, `ReleaseRef.status` (B3 keeps it); `ProjectRepoService` serves `stackId` (B2 writes it);
  `RunService` serves `releaseStack` (B4 writes it).
- Test harness: `Seed.StackedReleaseAsync` (a stack and an open release written past the API; every seeded project already holds
  "Main" with `1.0.0`), `ReleaseFlow.ReleaseAsync` over it, `ReleaseClient` without create/delete/publish,
  `Seed.BackdateReleasedAtAsync` deleted. `SchemaConventionTests`' policy count 110 → 111; the Tracker unit tests' mapped-table and
  lock lists gained `stack` and `issue_fact`.
- New tests: `Schema/StackReleaseSchemaTests.cs` (second `OPEN` refused with `uq_release_open_per_stack`, version unique per stack
  in any case, cut/closed stamps, old statuses refused, name length and case, "Main" seeded once and not re-seeded after an
  archive) and `Schema/ReleaseRebuildMigrationTests.cs` (V18 → latest over two companies: every old release gone, one Main stack and
  open `1.0.0` per project, `stack_id` NOT NULL, no unvalidated CHECK).
- **Gate green:** ContractGen run + `dotnet build Tcms.slnx` (0 warnings, 0 errors) + `dotnet format Tcms.slnx --verify-no-changes`
  clean; `Tcms.ContractGen.Tests` 23; `Tcms.Server.UnitTests` ContractStub|ContractDocument 4; `Tcms.IntegrationTests`
  `.Schema.|.Tenancy.` 180 passed. Also run, green: `Tcms.Tracker.UnitTests` 602, `Tcms.ArchitectureTests` 153,
  `Tcms.Execution` 539, `Tcms.Project` 172, `Tcms.Work` 26, `Tcms.Reporting` 314, `Tcms.Provisioning` 98 unit tests.
- **Red on purpose, owned by later tasks:** `Tcms.ContractTests` (4: the nine unmapped operations, `GET /issues` `releaseId`,
  `listReleases` `stackId`/`status`, and `IngestionInput.releaseStack`, `IssueInput.release`/`releaseId` shape pairing) — B2–B4;
  the integration tests outside the gate filter that read releases are built but unrun here, and several assert the old counted
  set (B4). Built but unverified: V19/V20 applied only to Testcontainers databases, never to a database that held releases with
  issues pointing at them.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/036-stacks-and-open-releases.md` has a `TP-` scenario for each of
AC1–AC25, each bound to its executor: `qa-api-dotnet` (Q1) for the API-observable ones, `be-dotnet`
(B2) for AC12's table, `tooling-engineer` (T1) for AC23, `fe-react` (FE1, FE2) for AC4's empty state, AC21 and the
journeys, and G1's manual walk for J1–J4. It names the harnesses and the Definition of Ready and Done.
**Depends on:** B1 (the stubs and the schema the harness runs against).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface`
~12k. Plan §2, §4 5k. `backend/tests/Tcms.IntegrationTests/Harness/` and `Tracker/ReleaseEndpointTests.cs`
~8k. Plan created 3k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test plan is a document; the agent's own review (every criterion traced, every
executor resolves) is the check.

- **Not in TD1:** the cases (TD2) and the tests (Q1, B2, T1, FE1, FE2).

**As built (2026-12-20):**
- `docs/test-plans/036-stacks-and-open-releases.md`: 105 scenarios `TP-001`–`TP-105` (every AC1–AC25 has at least one
  row; J1–J4 have an RTL row each and a walk row), a traceability matrix, 18 open questions (`OQ1`–`OQ18`), Definition of
  Ready and Done. Executors: `qa-api-dotnet` (Q1, by class), `be-dotnet` (B2 `NextVersionTests`; B3
  `IssueReleaseRulesTests` and `IssueFactProjectionTests`; B4's predicate comparison), `tooling-engineer` (T1), `fe-react`
  (FE1, FE2, G1). Coverage stamps: 67 `new`, 32 `extend`, 6 `existing` (each cited with `file:line`).
- What TD1 found that later tasks must know (details in the plan's §7 and §12): the import report has **no field for the
  unreleased version names** AC25 promises (`ImportRun`, `openapi.yaml:21885`; OQ1); the Azure DevOps source returns no
  versions (`AzureDevOpsImportSource.cs:166`; OQ2); `ReleaseEndpointTests.cs:113` still posts `releaseId` and is red
  once its class runs (OQ11); unarchiving a stack that has no release left has no "last version" (OQ3); a release
  description's editability differs between the API rule and the screen (OQ5).
- Beyond the task's binding list: TP-049 (the issue decision table, B3), TP-056 and TP-058 (B3, B4 unit rows) and TP-081
  (V20 over releases that issues point at, `Schema/ReleaseRebuildMigrationTests.cs`, owner Q1: D17).
- Built but unverified: no row has run; every `existing` claim was re-read on 2026-12-20, the schema and migration tests by
  their method list, not run.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/036-stacks-and-open-releases.md` holds a case for every one of
AC1–AC25 and a journey case for each of J1–J4, each citing
`docs/specs/2026-12-20-stacks-and-open-releases-design.md AC<k>` and its `TP-` row.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~6k; spec `## Acceptance criteria`, `## Experience`, `## Error
handling` ~12k. Suite created 6k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test-case suite is a document; the agent's review is the check.

- Boundaries and decision tables: names of 1, 40 and 41 characters; "backend" vs "Backend"; the
  issue-rule table over (level × stack set × release state × target); archive with 0 and 1 issue in the
  open release and with a cut release; delete with a deleted issue that once carried the stack; a
  version alone matching 0, 1 and 2 stacks; a story and its task in one release.
- **Not in TD2:** automation.

**As built (2026-12-20):**
- `docs/test-cases/036-stacks-and-open-releases.md`: 109 cases `TC-STK-001`–`109` (journeys 10, rules and calculations 75, states and
  permissions 11, connections 10, field 3), and `docs/test-cases/036-stacks-and-open-releases-basis.md`. Every case's Source cites
  the spec path in full with its `AC<k>` and `TP-` rows; the AC → TC and TP → TC matrices were generated from the Source column
  (AC1–AC25 all covered; 101 of 105 TP rows have a manual case, the other four (TP-058, TP-078, TP-079, TP-105) are
  automated only; TP-021 is folded into `TC-STK-094`). J1–J4 are `001`, `002`, `004`, `005`, each with a TP-008 walk row; seven more actor goals
  (`003`, `006`–`010`) are journeys.
- The boundaries asked for: name 1/40/41 and blank (`107`), "backend" vs "Backend" (`017`, `109`), archive with 0/1/2 issues (`025`–`027`)
  and with a cut release (`028`), delete with a soft-deleted issue that once carried the stack (`036`), a results version matching
  0/1/2 stacks (`069`–`071`), a story and its task counted once (`065`, Worked numbers W-2), NextVersion's table (`043`, `044`).
  The issue-rule decision table D-1 is six cases (`051`–`056`) over eight states (E, N, A0, A1, A2, X, C, K) staged by recipe in Setup.
- Nine questions for the author at the end of the suite (`Q-1`–`Q-9`); the ones that change an expected result: `Q-1` (J1 says two
  groups, a new project holds Main), `Q-2` (import report field, = OQ1), `Q-3` ("last" release for unarchive), `Q-7` (D-1 cells the spec
  does not decide). Built but unverified: nothing has run; Cut and Closed releases exist only through SQL recipes (R-CUT, R-CLOSED).

### Q1 — API acceptance tests for the API-observable criteria

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Stacks/` holds acceptance tests for
AC1–AC11, AC13–AC20, AC22, AC24 and AC25, each citing its `AC<k>` and `TP-` id, each red for
its recorded reason (`501 not-implemented`, a missing refusal, or an old counted set).
**Depends on:** TD1 (its scenarios), B1 (the stubs, the schema).
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows 6k; spec `## Acceptance criteria`,
`## API surface` 12k; plan §2 3k. The harness (`Harness/TcmsAppFactory.cs`, `ApiClient.cs`, `Seed.cs`),
`Tracker/ReleaseEndpointTests.cs`, `Tracker/ReleaseReadinessTests.cs`, `Acceptance/TwoRoles/` as
patterns ~22k. Seven classes created 16k; a shared fixture 2k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Stacks."`;
every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from a
wrong path is a wiring defect to fix here.

- Classes: `StackLifecycleTests` (AC1, AC3, AC4's "Main" on a new project, AC13–AC16), `StackAccessTests` (AC2, AC24 for stacks),
  `OpenReleaseInvariantTests` (AC5, including two parallel `createStack` and `unarchive` calls),
  `IssueStackTests` (AC6–AC8, AC10, a Member, an assistant token and a CI token each),
  `TargetAndIncludeTests` (AC9), `ReleaseEditAndListTests` (AC11, AC17), `ReleaseReadersTests` (AC18,
  AC19 through the ingestion endpoint, AC20's roadmap), `RepositoryStackTests` (AC22),
  `ImportedReleasesTests` (AC25 through the existing Jira import harness), `ReleaseIsolationTests`
  (AC24).
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), AC12's unit table (B2), fixing anything.

**As built (2026-12-20):**
- `backend/tests/Tcms.IntegrationTests/Acceptance/Stacks/`: the ten classes, 227 tests (`StackLifecycleTests` 34, `StackAccessTests` 43,
  `OpenReleaseInvariantTests` 10, `IssueStackTests` 39, `TargetAndIncludeTests` 16, `ReleaseEditAndListTests` 24, `ReleaseReadersTests` 14,
  `RepositoryStackTests` 9, `ImportedReleasesTests` 7, `ReleaseIsolationTests` 31), each `[Category("AC<k>"), Category("TP-0nn")]`, covering
  every TP row bound to Q1 (TP-083 is B2's `NextVersionTests`). Support: `StacksSeeder`, `StacksWorld`, `StacksTest`, `StackFlow`,
  `StackActions`, `StackOrders`, `ForeignReach`, `RepositoryBodies`. Harness: `Clients/StackClient.cs`, `Seed.Stack.cs` (a stack at a chosen name and
  position; OPEN, CUT and CLOSED releases; an issue placed by SQL), `StackProbe.cs` (OPEN releases per stack, placements, audit and outbox rows),
  `ReaderFactsFlow.cs` (issue_fact and execution_fact refreshed before a reader is asked), `VersionedSnapshots.cs`; include and exclude, `releaseId`
  and `stackId` list filters and the roadmap on the existing clients (`ApiClient`, `IssueClient`, `ReleaseClient`, `ProjectRepositoryClient`).
- TP-081: `Schema/ReleaseRebuildMigrationTests.cs` gained a second fixture, `ReleaseRebuildOverReferencedReleasesTests` (4 tests: V20 over an issue,
  a test run and an `issue_fact` row that name a release). It is **green**: B1 landed V20.
- Gate (`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Stacks."`, 2026-12-20): 227 run, 194 red, 33 green. Of the red,
  112 are `501 not-implemented`, 58 are a missing refusal or an old behaviour (the field is ignored, the old counted set, the version-only match, a
  `release-version-taken` answered as `about:blank`), and **24 are `500`: not a recorded reason** (D20). `dotnet build Tcms.slnx` 0 warnings;
  `dotnet format Tcms.slnx --verify-no-changes` clean.
- Green on arrival, kept as guards (D21): the nine anonymous `401`s, the `404` cells of the release operations in `ReleaseIsolationTests`, the three
  `403`s of `RepositoryStackTests`, the three roadmap tests (B1 drew lanes and dates), TP-034's refused release create (its delete and publish arms read the release
  back and so are among the `500`s), three import no-ops, two results matches (a version one stack holds; a version none holds), and an
  absent `stackId` leaving a repository alone.
- Deferred: TP-074's preview arm (the preview and the import must agree on `fixVersions`: no preview field names them, so the row is the run report
  only); TP-049, TP-056's projection columns and TP-058 are unit rows for B3 and B4.
- Built but unverified: no test has run against an implementation; the harness's `StackProbe` and seeds were checked by the red runs only, and the
  tests that must pass after B2 through B4 against the CUT and CLOSED recipes have never seen a release made by a behaviour.


### B2 — stacks, the release lifecycle, `NextVersion`, repositories' stack, imports

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** the seven stack operations, the changed `listReleases`/`getRelease`/`updateRelease`
and the repository `stackId` work per plan §2; `NextVersion` passes AC12's table in
`tests/Tcms.Tracker.UnitTests/NextVersionTests.cs`; imports follow plan §2. Q1's `StackLifecycleTests`,
`StackAccessTests`, `OpenReleaseInvariantTests`, `ReleaseEditAndListTests`, `RepositoryStackTests`
and `ImportedReleasesTests` are green.
**Depends on:** Q1 (the tests it turns green), B1 (schema, entities; same solution).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `be-dotnet-database-code` 8k. Plan §2, D9, D10 4k;
spec `## Components` 6k. `ReleaseService.cs`, `ReleaseRules.cs`, `ReleaseQueries.cs`,
`ReleaseEndpoints.cs`, `ReleaseBody.cs` ~20k; `IProjectRepositories.cs` and its endpoint ~6k; Q1's
classes ~10k. `StackService`, `StackEndpoints`, `StackRules`, `NextVersion` created 14k; changes 8k;
two unit test classes 5k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~NextVersion|FullyQualifiedName~StackRules"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Stacks.StackLifecycle|FullyQualifiedName~.Acceptance.Stacks.StackAccess|FullyQualifiedName~.Acceptance.Stacks.OpenReleaseInvariant|FullyQualifiedName~.Acceptance.Stacks.ReleaseEditAndList|FullyQualifiedName~.Acceptance.Stacks.RepositoryStack|FullyQualifiedName~.Acceptance.Stacks.ImportedReleases|FullyQualifiedName~.Tracker.ReleaseEndpoint|FullyQualifiedName~.Schema."`,
then the floor over `StackService.cs`, `StackRules.cs`, `NextVersion.cs`, `ReleaseService.cs`.

- Every stack write in one transaction with its release change; audit row and `StackChanged` per
  write; the span `StackWriteSpan` in `TrackerTelemetry`.
- "Ever carried": test `issue` rows with `stack_id` including soft-deleted ones (`deleted_at` set), and
  `release` rows of the stack that are not `OPEN` or not empty.
- Reorder takes every active stack exactly once, else `422`.
- **Not in B2:** issue rules (B3), readers (B4).

**As built (2026-12-20):**
- `Tcms.Tracker/Releases/`: `StackService` (list, create with `Idempotency-Key`, rename, reorder, archive, unarchive, delete; also
  `IProjectStacks` and the importer's `ImportedStackAsync`), `StackEndpoints` (`MapStackEndpoints()` in `TcmsApp`), `StackRules`,
  `NextVersion` (`After(previous, taken)`, `Once(previous)`, `First = "1.0.0"`; a blank previous opens `1.0.0`), `StackOutcome`, `StackBody`,
  `StackLock` (`LockStackAsync` FOR UPDATE, `ShareStackAsync` FOR SHARE, `LockStacksOfAsync`), `StackChangedNotice`, `ImportedReleases`;
  `Tcms.Tracker/StackChanged.cs` (`CompanyId, ProjectId, StackId, Change`; event type `tracker.stack_changed`, aggregate `stack`);
  `Persistence/Stack.Behaviour.cs`; `Release.ImportedClosed`; `ReleaseQueries.ReleasesListedAsync` (stack position with archived stacks
  last, then Open/Cut/Closed, then `sort_key` descending, then id). `ReleaseService` list takes `stackId` and `status` (a stackId of
  another project or company is a bodiless 404), update answers `Frozen` for a version or target date of a cut or closed release and
  `Duplicate` within the stack. `Tcms.Project`: `IProjectStacks` (the port), `RepoStackChoice`, `ProjectRepoBody.StackId` as a `JsonElement`
  (absent leaves, `null` clears, an id sets, else `400` on `stackId`). `ProblemResults`: `StackNameTaken`, `StackInUse`, `StackHasHistory`,
  `StackOrderIncomplete`, `ReleaseVersionTaken`, `ReleaseFrozen` (typed, as D19 asked). Span `tracker.stack.write` (`TrackerTelemetry.StackWriteSpan`),
  counter `tcms.tracker.stacks.written{operation}`.
- D20 repaired: `ReleaseService.FiguresAsync` filters on a `Guid[]` and groups by `(ReleaseId, Included)`; the 24 waiting Q1 tests turned green with the rest.
- **Gate green:** `dotnet build Tcms.slnx` (0 warnings), `dotnet format Tcms.slnx --verify-no-changes` clean;
  `Tcms.Tracker.UnitTests` 662; the integration filter 241 passed (StackLifecycle 34, StackAccess 43, OpenReleaseInvariant 10,
  ReleaseEditAndList 24, RepositoryStack 9, ImportedReleases 7, plus `.Tracker.ReleaseEndpoint` and `.Schema.`). Coverage (unit + that
  filtered integration run, OpenCover merged): **83.9% branches (183/218)** over `StackService.cs` 87.4%, `StackRules.cs` 100%, `NextVersion.cs`
  100%, `ReleaseService.cs` 95% lines. One standalone `ImportedReleases` run failed all 7 tests in 18 s; its output was not captured and I did not find the cause
  (the 18 s, against 3 s when green, points at a slow or failed fixture start, not at an assertion). The same command then passed four times in a row.
- Also run green: `.Tracker.|.Project.|SeedDemoData` integration (578), `Tcms.Project`, `Tcms.Provisioning`, `Tcms.Repository`, `Tcms.Execution`,
  `Tcms.Http`, `Tcms.Tenancy`, `Tcms.Server` unit projects, `Tcms.ArchitectureTests` 153. `Tcms.ContractTests` 44 of 47: the stack operations,
  `listReleases` and `listStacks` parameters now pass; the three left are B3's and B4's.
- Stub count in `Tcms.ContractTests/ContractRouteTableTests` is now 2 (include and exclude).
- Tests removed or changed outside Q1's files (none is a Q1 acceptance test): `ReleaseEndpointTests.Should_AnswerAFieldError_When_AnIssueTargetsAReleaseThatIsNotTheProjects`
  deleted (TD1/OQ11; B3 replaces it, TP-048); `ReleaseReadinessTests.Should_OrderVersionsByKey_When_TheyAreListed` deleted (it asserted the old
  ascending release-key order; Q1's `ReleaseEditAndListTests` TP-069 asserts the new order, `2.10` before `2.5` within a state);
  `ImportReportMatchesPreviewTests` expects 12 dropped values, not 8 (D24); B1's leftovers fixed: `MigrateVerbTests` (20 scripts),
  `TcmsMigratorTests` (V1…V20), `TcmsModelTests` (`stack`, `issue_fact` in both lists); `ReleaseFlow.ListAsync`, `ReleaseRouteTests` and
  `ImportRowTests` follow the new signatures. New unit tests: `NextVersionTests`, `StackRulesTests`, `RepoStackChoiceTests`, two `ImportRowTests`, one `ReleaseRulesTests`.
- Built but unverified: TP-019's race holds only from the archive's side. B3's `release: TARGET` must take `db.ShareStackAsync(stackId)` (or `LockStackAsync`)
  and read the stack's `archived_at` after it, in its own transaction; without that an archive deleting the open release `SET NULL`s a concurrent target.
  The `IProjectStacks` port is resolved as `IEnumerable<IProjectStacks>`, so a host that composes Project without Tracker refuses every `stackId` (400).

### B3 — the stack and release on an issue: rules, include and exclude, history, the projection

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `createIssue` and `updateIssue` take `stackId` and `release`; `includeInRelease` and
`excludeFromRelease` work; every rule of plan §2's **Issue** bullet holds with its named `422`;
`IssueReleaseRulesTests` covers the decision table; the issue's history records stack, target and
include changes; `IssueFactProjection` writes `stack_id` and `release_included_at`. Q1's
`IssueStackTests` and `TargetAndIncludeTests` are green.
**Depends on:** B2 (stacks and open releases exist; same solution).
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k. Plan §2 3k; spec `## Components` (Issues) 3k.
`IssueService.cs`, `IssueWriteService.cs`, `IssueEdit.cs`, `IssuePatch.cs`, `IssueBody.cs`,
`IssueUpdateBody.cs`, `IssueViews.cs`, `IssueEndpoints.cs` ~30k; `IssueFactProjection.cs` ~6k; Q1's two
classes ~6k. Changes 15k; one rules class 4k; one test class 5k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~IssueReleaseRules|FullyQualifiedName~NextVersion|FullyQualifiedName~StackRules"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Stacks.|FullyQualifiedName~.Tracker.Issue"`
(Q1's reader tests, AC18–AC20, stay red until B4; record which), then the floor over the files it
changed.

- An epic is any issue whose type's `level` is `EPIC` — never test the type's name.
- The CI credential holds `issue:write` (F1), so it can tag, target, include; it cannot read the
  release list. Do not add a key.
- **Not in B3:** readiness, burn-up, roadmap, results (B4).

**As built (2026-12-20):**
- Pure rules in `Tcms.Tracker/Issues/IssueReleaseRules.cs` (`Edit`, `Include`, `Exclude`, `StackAfter`; the six `422` types as constants, sentences in `ReleaseRefusals`) over
  `IssuePlacement(StackId, ReleaseId, Included)`, `ReleaseSlot`, `StackFacts`, `StackChoice` (Unsaid/Clear/Set) and `PlacementDecision` (`IssuePlacement.cs`). Reads for them:
  `IssuePlacementQueries.StackFactsAsync` (share-locks the stack first when `holding`, TP-019) and `ReleaseSlotAsync`. `IssueEdit` no longer carries a release: `Issue.Create`
  and `Issue.ApplyEdit` take an `IssuePlacement`, and `Issue.Place` is the include/exclude writer (bumps `LockVersion` once). `IssuePatch.Merge` ignores a release.
- `IssueWriteService`: create and update open their transaction before the placement is decided (create: before a key number is allocated, so a refusal burns none), decide through
  `DecidePlacementAsync` (unknown or other-project `stackId` → `IssueWrite.Invalid` on `stackId`; a rule refusal → `IssueWrite.Refused(type, detail)`), then `IncludeAsync`/`ExcludeAsync`
  → `MoveWorkAsync`. An include or exclude that changes nothing writes nothing (no restamp, no audit row). Endpoints: `POST /issues/{key}/release/include|exclude` in `IssueEndpoints`;
  `ProblemResults.PlacementRefused(type, detail)` (new, 422) and the existing `ReleaseFrozen` for `release-frozen`. `listIssues?releaseId` = `IssueFilter.ReleaseId` (now required
  in the record) in `IssueQueries.Filtered`; another project's release narrows to nothing.
- History: beside `issue.updated`, one row per change: `issue.stack_set`, `issue.release_targeted`, `issue.release_left`, `issue.release_included`, `issue.release_excluded` (payload: key,
  ids, the stack's name / the release's version where known). Signals: spans `tracker.issue.include`, `tracker.issue.exclude`; counter `tcms.tracker.issues.placed{change}`
  (`stack|target|leave|include|exclude`), counted after commit.
- `IssueFactProjection` SQL writes `stack_id` and `release_included_at` (copied from the issue; `release_assigned_at` as before). Issue delete does not touch `stack_id`.
- Tests: `Tcms.Tracker.UnitTests/IssueReleaseRulesTests.cs` (53: the TP-049 table incl. `release-not-open` and `release-wrong-stack`; seen failing with the frozen guard weakened: 7
  red), six `IssueRowTests` for `Place`/`Apply`, the six-type refusal mapping in `IssueRefusalTests`; the old fixtures follow the 9-field `IssueEdit`/`IssuePlacement` (`CardWorld`,
  `IssueRows`, `IssuePatchTests` and five more). `IssueFactProjectionTests` +2 (TP-056: stack, `release_assigned_at` kept across include/exclude, `release_included_at` cleared with the stack);
  `TrackerProbe`/`IssueFactRow` read the two columns. `ContractRouteTableTests` now expects an empty stub table.
- **Gate:** `dotnet build Tcms.slnx` 0 warnings, `dotnet format --verify-no-changes` clean. `Tcms.Tracker.UnitTests` 727 green (the filtered three: 109). Integration filter
  `.Acceptance.Stacks.|.Tracker.Issue`: 277 run, 267 green, **10 red, all B4's**: `ReleaseReadersTests` ×9 (readiness/burn-up counted set, results by stack, roadmap epics, and `Should_KeepTheStackAsTextOnARunMadeByHand_…`, which needs `TestRunInput.releaseStack`), `TargetAndIncludeTests.
  Should_ShowTheIssueInReleaseListReadinessAndBurnUp_…` (TP-007: its list, counts and release-detail assertions pass; only readiness `Stories.Done` and burn-up `DoneTotal` read the old counted set). `IssueStackTests`, the rest of `TargetAndIncludeTests`,
  `OpenReleaseInvariantTests` and the `B3` cells of `ReleaseIsolationTests` are green. Wider `.Tracker.|.Work.|SeedDemoData` integration: 392 green. `Tcms.Server.UnitTests` 291,
  `Tcms.ArchitectureTests` 153, `Tcms.ContractTests` 46 of 47 (red: `IngestionInput`/`TestRunInput.releaseStack`, B4's).
- **Coverage** (unit run, `coverlet` + reportgenerator over the files written): **81.7% branches (121/148)**; `IssueReleaseRules.cs` 100%, `IssuePlacement.cs` 100%, `Issue.Behaviour.cs` 96%,
  `IssueWrite.cs` 100%, `IssueEndpoints.cs` 43% (HTTP glue). `IssueWriteService`, `IssuePlacementQueries`, `IssueQueries`, `IssueFactProjection` are database-bound and covered by the integration runs above, not by unit tests.
- Built but unverified: the TP-019 race (a Member's target against an archive) holds by construction (share lock, then read `archived_at`; B2's archive takes `FOR UPDATE`); no test interleaves
  the two. Q1's `OpenReleaseInvariantTests` pass but do not race a target. The two refusals no API input reaches are tested on the rules only.

### B4 — readiness, burn-up, roadmap and results over stacks

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** readiness and burn-up share plan §2's counted set (one predicate text, a test
comparing the two, D11); burn-up's done line steps on `release_included_at`; ingestion stores
`releaseStack` and readiness matches results per plan §2, with `resultsWithoutStack`; the roadmap
answers lanes by stack per the spec. Every Q1 test is green.
**Depends on:** B3 (the projection columns; same solution).
**Budget:** ~140k. Floor 25k; skill `be-dotnet` 8k. Plan §2, D11 3k; spec `## Components` (Readers) 3k.
`ReadinessService.cs`, `ReleaseFacts.cs`, `RoadmapService.cs`, `RoadmapLanes.cs` ~22k;
`DeliveryFacts.cs`, `BurnUpService.cs` ~10k; ingestion and run-write files ~14k; Q1's
`ReleaseReadersTests` ~4k. Changes 18k; the predicate test 2k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Tracker.UnitTests`, `dotnet test tests/Tcms.Reporting.UnitTests`,
`dotnet test tests/Tcms.Execution.UnitTests --filter "FullyQualifiedName~Ingestion"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Stacks.|FullyQualifiedName~.Tracker.Release|FullyQualifiedName~.Reporting.|FullyQualifiedName~.Execution.Ingestion"`,
then the floor over the files it changed.

- `Tcms.Reporting` may not import `Tcms.Tracker` (architecture rules): it reads `issue_fact`, which B3
  extended — never a tracker table.
- Results stay matched on text (`ReleaseFacts`' own comment says why); the stack name is compared
  case-insensitively.
- **Not in B4:** the screens (FE2).

**As built (2026-12-20):**
- The counted set is one predicate text, `backend/src/Tcms.Tracker/Releases/CountedSet.cs` (`Predicate`, between `---- BEGIN/END SHARED COUNTED SET ----`) and
  the same region in `backend/src/Tcms.Reporting/Analytics/DeliveryFacts.cs`: `FROM issue_row c LEFT JOIN issue_row p … WHERE … NOT c.is_epic AND p.id IS NULL`.
  Each side defines its own `issue_row` CTE (`NOT MATERIALIZED`; Tracker over `issue`+type+status+`issue_fact.release_assigned_at`, Reporting over `issue_fact`), so the
  text is table-neutral. `tests/Tcms.Tracker.UnitTests/Releases/CountedSetMirrorsTheBurnUpTests.cs` reads both source files (linked into the test output, as the URL-guard
  mirror is) and fails when the regions differ (seen failing once by editing one copy). `ReadinessService`, `ReleaseService` (`includedCount`/`targetingCount`, now `CountsOfAsync`)
  and the burn-up all read it.
- Readiness: `Stories.Total` = counted rows, `Done` = rows in the release (`release_included_at`), `ExcludedSpikes` = 0, a blocker is a counted issue not yet in the release or in it with an
  unproven case; `ReleaseReadiness.epics` = epics with a descendant in the release (`EpicPlacements`, a recursive CTE over `parent_id`). `scopeAddedAfterCreation` now counts the same rows.
  Burn-up: `ReleaseIssue(AssignedAt, IncludedAt)`; scope steps on `release_assigned_at`, done on `release_included_at`.
- Results: `IngestionBody` and `RunWriteBody` carry `ReleaseStack` (after `ReleaseVersion`), `RunEdit.ReleaseStack` (≤ 40, trimmed, `releaseStack` field error), `TestRun.Create` stores it; a clone,
  a schedule and the demo seed pass none. `ReleaseFacts` matches `execution_fact` joined to `test_run` on `lower(release_stack)` = the release's stack name, or no stack and the version held by
  exactly one release of the project; `ResultsWithoutStackAsync` counts the stackless results of a version held by more than one release. Both are in `ReadinessRules.Tests(…, resultsWithoutStack)`.
- Roadmap: `RoadmapLanes.Of` takes the `EpicPlacement`s; each release lists its epics, `Unscheduled` is the epics with no placement. The cut and closed dates have unit tests (`ImportedClosed` makes a closed row;
  no cut row can be made until F8).
- Tests changed outside Q1's: `ReleaseReadinessTests` (the spike test now says a targeting spike blocks, D27), `ReadinessRulesTests`, `RoadmapLanesTests`, `BurnUpServiceTests`, `RunEditTests` and three more positional
  constructors; harness `ReleaseFlow.DoneStoryAsync` also moves the story in (`Seed.IncludeIssueRowAsync`), `DeliveryIssueRow.ReleaseIncludedAt` (the analytics seeder stamps it where it stamped `DoneAt`).
- Gate: build clean, `dotnet format --verify-no-changes` clean; Tracker.UnitTests 736, Reporting.UnitTests 315, Execution.UnitTests 539, ContractTests 47, ArchitectureTests 153, Server.UnitTests 291 green; the plan's
  integration filter 569 green (the ten B3 reds included); branch coverage 92.8% (195/210) over the changed files that hold logic (unit + integration, OpenCover merge).
- Built but unverified: the burn-up's sufficiency still reads "No story-level issue is targeting this release yet" (wording left for FE2/DOC1), and because every open release now exists before its issues, a release whose
  whole scope arrives after its creation reports "insufficient" (the original-scope baseline is the release row's `created_at`); nobody has judged whether that is the chart wanted.

### T1 — the CLI and the MCP server on stacks and releases

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** the CLI and MCP surface of the spec's `### Command line and MCP` exist with tests;
`release create` and `release publish` and the `create`, `delete`, `publish` actions of
`tcms_write_release` are removed; `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` lists the
change. AC23 is covered by `packages/cli` and `packages/mcp` tests through the contract fixtures.
**Depends on:** C1 (the contract), B4 (the server the surface describes).
**Budget:** ~140k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec section 3k; plan §2
3k. `packages/cli/src/reads.ts` and `writes.ts` release and issue commands ~20k; `packages/mcp/src/reads.ts`
and `writes.ts` release and issue tools ~20k; the surface spec ~6k. Changes 18k; tests 12k. Read-back
8k. Churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp)`,
then the floor over the files it changed.

- `releaseIn` (`packages/mcp/src/reads.ts:1321`) resolves by version alone; it now takes the stack
  and, with no version, the stack's open release. Keep the reason in its comment: a model given a bare
  UUID field invents one.
- **Not in T1:** the web app.

**As built (2026-12-20):** the CLI, the MCP server and the shared core are on stacks; AC23 is covered by the contract
fixtures in both packages. Gate green: `npm run build` (client → cli → mcp), `npm run lint --workspaces` 0, `vitest run --root cli
src/reads.test.ts src/writes.test.ts src/writeConformance.test.ts` (192), `vitest run --root mcp` (318), and, beyond the gate, the whole
client (212) and cli (265) suites and `pack:release` (verified). `npm ci` was not re-run (existing `node_modules`; a coverage provider was
installed `--no-save`). Branch coverage over the changed ranges: cli `reads.ts` 29/33, cli `writes.ts` 35/38, mcp `reads.ts` 15/15, mcp
`writes.ts` 19/20, new `packages/client/src/core/stacks.ts` 34/34 (the whole files measure lower, 44–93%, from commands this task did not touch).
- **What differed.** (1) There was no `tcms issue edit` and no `tcms result post`. `issue edit` is new and carries only `--stack` and
  `--release` (it replaces `issue release`); the stack on a result rides on **`run create --release V --stack NAME`** and MCP
  `tcms_write_run` `releaseStack`, because ingestion is on neither surface (surface doc §3.3). (2) A new core file,
  `packages/client/src/core/stacks.ts`, holds the stack/release resolution and the release words for both adapters (exported from
  `index.ts`). (3) Two catalogue fields in `core/shapes.ts` (`issue.stack`, `issue.release`, plus `run.releaseStack`), which is how both
  adapters get them. (4) `frontend/src/features/help/sections.tsx` — outside T1's tree — had its CLI command lines edited, because
  `guideCopies.test.ts` in both packages (inside this gate's `--root mcp` run) reads it; nothing else in the web app was touched.
  (5) No `Requires` was added to any operation: the conformance tests passed on the existing prose. (6) `release show/edit` take
  `STACK [VERSION]`; `release list` gained `--stack` and `--state`; `stack list` takes `--archived`. (7) `roadmap` prints one lane per stack,
  and says so in words when `lanes` is empty.
- **Ids and names.** `tcms stack list|add|rename|archive|unarchive|delete`; MCP `tcms_read_release {stack, version, readiness, roadmap}`,
  `tcms_write_release {action: update, stack, release, version, description, targetDate}`; the CLI is 103 commands (was 100), the tools stay 51.
  Surface doc: §3.14 and the rows 29 and 30 of §3.
- **Built but unverified.** Nothing ran against a live server; the two-call spellings (`target` = `TARGET` then exclude, `in` = include)
  are checked against the contract through the exchange checker, not against B3's behaviour. `tcms issue show` prints the stack
  and release standing, which no test drives against a real body.
- **Proof.** `packages/client/src/core/stacks.ts`; `packages/cli/src/writes.ts` (`stackAdd` … `issueEdit`); `packages/mcp/src/reads.ts`
  (`releaseIn`, `readRelease`); `packages/mcp/src/writes.ts` (`stackIdFor`, `releasePlanOf`, `writeRelease`); the three `UNOFFERED` lines are
  gone from `shapesContract.test.ts`.

### FE1 — Settings → Stacks, repositories' stack, the issue's stack and release

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Settings → Stacks (S1) for Managers; the Repositories page's Stack column; the Stack
and Release fields on issue detail and new issue, per the spec's `## Experience`. RTL journey tests
prove J1 and J2's issue part, the empty states, and that a Member sees no Stacks page.
**Depends on:** C1 (the contract), B4 (the server; FE runs against it in G1).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 6k. `RepositoriesSettingsPage.tsx`,
`SettingsSubnav.tsx`, `useSettingsSections.ts`, `IssueDetailPage.tsx`, `IssueNewPage.tsx`,
`api/queries/releases.ts`, `keys.ts`, `lib/labels.ts`, `lib/permissions.ts` ~35k; test fixtures 6k. New
page, two fields, the `stacks` query file 20k; changes 10k; tests 15k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/settings src/features/tracker src/api)`,
then the floor over the files it changed.

- Reorder by drag and by keyboard (the board's pattern in `ColumnEditor.tsx`).
- The issue's Stack picker is hidden for epics by the type's level, never its name.
- **Not in FE1:** the release screens, roadmap, calendar, burn-up, overview (FE2).

**As built (2026-12-20):**
- **Built:** Settings → Stacks at `/projects/:projectId/settings/stacks` (`features/settings/StacksSettingsPage.tsx`,
  `StackDialogs.tsx`): the list in order with open release, issue count and state; Add (name, first version defaulting to
  `1.0.0`, a cleared field sent as `null`), Rename (with the CI-results warning), Archive and Delete (each naming the stack,
  the server's `409`/`422` `detail` shown inline), Unarchive from the archived list; reorder by drag handle and by ↑ / ↓ buttons
  (optimistic, rolled back on a refusal). A Member who pastes the URL gets a sentence naming who can manage stacks and no read is
  made; the subnav and the landing card hide it (`SETTINGS_SECTIONS`, gate `project:settings`, plus a `Stacks` fact on the landing).
  `StackField.tsx` (`StackField`, `StackSelect`), `ReleaseField.tsx` (`ReleaseField`, `ReleaseIntentSelect`) and `issueFrozen.ts`
  on issue detail (a "Stack and release" panel, absent for an epic by the type's level) and the new-issue full form (both fields
  absent for an epic; `stackId` + `release` sent only when a stack is picked). The Repositories page: a Stack row per repository card
  with a picker (read-only name without `project:settings`).
- **Queries:** `api/queries/stacks.ts` (`useStacks`, `useCreateStack`, `useRenameStack`, `useReorderStacks`, `useArchiveStack`,
  `useUnarchiveStack`, `useDeleteStack`, `invalidateStackReaders`, `inOrder`), `keys.stacks(p, includeArchived)` and
  `keys.stacksRoot(p)` in the one factory, `useIncludeInRelease` / `useExcludeFromRelease` in `releases.ts`, `lib/refusalText.ts`,
  `releaseStatusLabels` (`OPEN|CUT|CLOSED`) and `issueReleaseStateLabels` in `lib/labels.ts`. `useUpdateIssue` sweeps the release readers and
  the stacks when its input carries `stackId` or `release`.
- **Differences from the plan's wording** are D29. `useDeleteRelease` and `usePublishRelease` were deleted with `useCreateRelease`;
  `features/board/BacklogView.tsx`'s bulk "Move to release" was **kept**, now one option per stack's open release.
- **Files outside the plan's list:** `app/nav.ts`, `app/routeMeta.ts` (its test fails on a route with no breadcrumb), `SettingsLandingPage.tsx`,
  `api/queries/issues.ts`, `features/board/BacklogView.tsx`, `lib/refusalText.ts`, `features/tracker/issueFrozen.ts`.
- **Tests:** `StacksSettingsPage.test.tsx` (J1, the three empty/refused states, rename/archive/unarchive/delete and their refusals, order rollback,
  Member sees no page, 35 with the dialog cases), `IssueStackRelease.test.tsx` (J2's issue half, frozen, no `issue:write`, archived stack, epic),
  new cases in `IssueNewPage`, `RepositoriesSettingsPage`, `BacklogView`, `SettingsSubnav`, `SettingsLandingPage`, and `stacks.test.ts`, `refusalText.test.ts`.
  The superseded "renders no target release" assertion in `IssueNewPage.test.tsx` was rewritten, not deleted.
- **Gate:** `npm run lint` → 0 warnings. `npx vitest run src/features/settings src/features/tracker src/api` (with `src/features/board/BacklogView.test.tsx`,
  `src/lib`, `src/app`) → 72 files green, **2 red in `features/tracker/WorkTablePage.test.tsx`** (`keeps the filter across a view switch`, `renders the roadmap and the
  calendar themselves now…`): `RoadmapView` still reads `roadmap.releases`, the pre-C1 shape — FE2's file. `npm run build` is **red only in FE2's files**
  (`features/releases/*` and their tests, `ProjectOverviewPage.test.tsx`: 25 errors, none in a file FE1 changed). `npm ci` was not run: no `package.json` or lockfile change.
  Branch coverage over the changed files: 86.4% together (`stacks.ts` 87.5, `StackField` 92, `ReleaseField` 94.6, `StacksSettingsPage` 82.8,
  `RepositoriesSettingsPage` 81.6, `StackDialogs` 76.9 on its own — its three uncovered branches are `isPending` disables).
- **Built but unverified:** nothing ran against a server or in a browser; the pointer drag (`@dnd-kit` `PointerSensor`) has no jsdom test, only the ↑ / ↓ route
  (which ends in the same mutation); the screens were never looked at.

### FE2 — the release list and detail, roadmap, calendar, burn-up, overview

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** the release list grouped by stack with filters in the URL; the release detail with
In the release / Targeting and Move in / out; `ReleaseNewPage` deleted and `/releases/new` redirecting
to the list; roadmap lanes by stack; calendar by state's date with the stack's name; the burn-up figure
labelling its done line "In the release"; the project overview's line per stack. RTL tests prove AC4,
AC17, AC20, AC21 and J3, J4.
**Depends on:** FE1 (the queries and labels; same tree).
**Budget:** ~140k. Floor 25k; skill `fe-react` 8k. Spec `## Experience` 6k. `features/releases/*` ~30k,
`BurnUpFigure.tsx`, `exportCsv.ts`, `ProjectOverviewPage.tsx` ~10k, `router.tsx`, `CreateMenu.tsx` ~6k.
Changes 25k; tests 15k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/releases src/features/analytics src/features/projects src/app)`,
then the floor over the files it changed.

- `noVelocity.test.ts` and `routeMeta.test.ts` read routes: update them only where a route really
  changed (`/releases/new`).
- **Not in FE2:** cutting (F8), the board (F4).
- **As built (2026-12-20):** every item of the deliverable is built; differences are D30.
  - *List* (`features/releases/ReleaseListPage.tsx`): groups by stack from the one `useReleases` read plus `useStacks(p, {includeArchived: true})`; open → cut → closed inside a
    group by a stable client sort; archived groups behind an `aria-expanded` toggle ("Archived stacks (n)") at the end; `?stack=<id>&state=OPEN|CUT|CLOSED` in the URL (two
    `NativeSelect`s + "Clear filters", `Releases.Filter.*`); columns Version, State, Target date, Description, In the release (`n in · m targeting` + meter), Tests (`no run yet`, and
    "n results posted without a stack"), Readiness (a dash once closed). No stack → `AddStackHint` (`features/releases/AddStackHint.tsx`, link only with `project:settings`).
    No "New release", no "Mark released".
  - *Detail*: `ReleaseEditDialog.tsx` (version, date, description; Edit is `project:contribute`, absent once cut/closed; the server's `detail` shown in the dialog), `ReleaseIssueLists.tsx`
    (`useReleaseIssues` → `GET /issues?projectId&releaseId&sort=key`, split on `releaseState`; Move in/out `issue:write`, absent once frozen, refusal banner), the state badge and the
    stack name in the header, `resultsWithoutStack` on the evidence panel. `usePublishRelease` and its dialog are gone.
  - *Routes*: `ReleaseNewPage.tsx` and its test deleted; `/projects/:projectId/releases/new` → `ReleaseNewRedirect` (list); CreateMenu lost its Release entry; `AppShell.test` and
    `routeMeta.test` follow (`/releases/new` keeps a trail named "Releases").
  - *Roadmap*: one lane per `roadmap.lanes[]`, each release on `RoadmapRelease.date` (`timelineScale.spanOf/windowOf` now read `date` and lanes), an undated open release is a row with
    "no target date"; test ids carry the stack (`Roadmap.Bar.Release.Backend.2.4`, `Roadmap.Bar.Epic.Backend.2.4.ACME-101`). *Calendar*: `releaseDay.ts` (open → target date, cut → cut day,
    closed → closed day), mark `Calendar.Release.<stack>.<version>` reading "Backend 2.4 target|cut|closed". *Burn-up*: the filled line, legend, subtitle, aria text and the CSV column
    (`in_the_release`) say "In the release". *Overview*: `OpenReleasesPanel` — a line per active stack (`Stack.openRelease` for version/date/link, `useOpenReleases` =
    `listReleases?status=OPEN` for the counts and badge; an em dash, never 0, while the counts are absent); the two tiles read `nextRelease` over the open releases.
  - *Other files touched*: `api/queries/{releases,keys,index}.ts` (`useOpenReleases`, `useReleaseIssues`, `keys.openReleases`, `keys.releaseIssues`; `useUpdateRelease` also sweeps the stacks and
    issue lists), `lib/devFaults.ts` (the `release` fault arms answer the C1 shapes), `features/releases/{releaseBadge,nextRelease}.ts` (CLOSED reads "Closed"; "next" is the earliest OPEN),
    `ReadinessPanels.tsx`, `app/noVelocity.test.ts` and `features/imports/ConnectStep.tsx` (a comment each: `citedFiles.test.ts` fails on a path to a deleted file).
  - *Proof*: gate `npm run build` → built; `npm run lint` → 0; `npx vitest run src/features/releases src/features/analytics src/features/projects src/app src/features/tracker/WorkTablePage.test.tsx`
    → 25 files, 359+ tests green (the two `WorkTablePage` cases FE1 left red pass); `src/lib src/api src/features/tracker src/features/board src/features/settings` → 73 files, 1666 green;
    `packages/client` `citedFiles.test.ts` + `tierClaims.test.ts` green. Branch coverage over the changed files (the gate's include list): 89.3% together; lowest on its own:
    `ReleaseEditDialog` 68.8% before two more cases were added, `BurnUpFigure` 75% (two `describe` branches), `nextRelease` 75%. AC4 → `ReleaseListPage.test` "no active stack" (+ roadmap,
    overview), AC17 → "grouped by stack" and "the filters live in the URL", AC20 → `RoadmapView.test` "one lane per active stack" and `CalendarView.test` "releases by state", AC21 →
    `ProjectOverviewPage.test` "One line per active stack", J3 → `ReleaseDetailPage.test` "the header, editable while open", J4's list half → "collapses archived stacks".
  - **Built but unverified:** nothing ran against a server or in a browser; no screenshot was taken (no stack up). The pointer-free states were proven in jsdom only; the lane/bar layout, the
    archived-group toggle and the edit dialog have never been looked at. `Roadmap.Release.<stack>.<version>` ids assume stack names without surprising characters.

### G1 — the whole set, once, under the lock

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Locally these are green: the .NET solution's build with warnings as errors and every
test project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint,
tests and release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. The
telemetry smoke finds B2–B4's spans. TD1's Definition of Done is checked line by line. J1–J4 are walked
on the local stack, or listed as unverified in `Status:`.
**Depends on:** FE2, T1, B4, TD2.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k and `engineering:verify` 8k. Plan §4, D2–D5 4k.
TD1's Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12) 36k. Fixes ~25k. Churn ×1.2.
**Gate (the last runnable task: the whole set once more across the plan, in run order):**

```bash
cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary" \
  -filefilters:"$(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/036-stacks-and-open-releases.md)" HEAD -- src | sed 's#.*/#+*#' | paste -sd';' -)"
cd ..
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel036)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/036-stacks-and-open-releases.md)" HEAD -- 'src/**/*.ts' 'src/**/*.tsx' | grep -v test | sed 's#^#--coverage.include=#'))
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke:
the local stack up, the acceptance tests once more with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`,
then `deploy/local/smoke.sh` for the spans B2–B4 named. The fix loop: reproduce each failure with the
narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A Q1 test you
believe wrong stays red as a dated `D<n>`.

- The walk: `docker compose up --build`, `docker compose run --rm backend seed-demo-data`, then J1–J4
  as a Manager and as a Member.
- **Not in G1:** feature work, product documentation (DOC1).
- **As built (2026-12-20):** the set ran once, four defects the walk and the full run found were fixed (below), and the set was run again over what they touched.
  - *Backend.* `dotnet build Tcms.slnx` 0 warnings, `dotnet format --verify-no-changes` clean; every project in `backend/tests/` run on its own: 22 of 23 green (`Tcms.Tracker.UnitTests` 736,
    `Tcms.Reporting.UnitTests` 316 after one new test, `Tcms.ArchitectureTests` 153, `Tcms.ContractTests` 47, `Tcms.Execution.UnitTests` 539, …). `Tcms.IntegrationTests` 4598 of 4600, **two red, neither this plan's:**
    `ExportTablesTests.Should_WalkOrExcludeEveryTableAndNeverBoth_When_ACompanyIsExported` (033 D47, the known one) and `TwoRoles/QuarantineRuleTests.Should_Answer403_When_ACiCredentialAddsACaseToAnOrdinarySuite`
    (034 D20: the product has no quarantine rule, the test stays red by that plan's decision). Master's `ff0b35ac` ("clear the integration suite's two allowed reds") is not merged here (see below).
    All 227 tests of `.Acceptance.Stacks.` are green. The plan's `for p in tests/*/ … || break` loop stops at `Tcms.IntegrationTests` on those two, so the projects after it (Project … Work) were run without the `break`.
  - *Coverage.* Backend: **89.0% branches (1289/1448)** over the 80 non-generated `src/**/*.cs` files the plan changed (unit + integration, one reportgenerator merge). The gate's file list (`git log --diff-filter=A … 036-…md`)
    resolves to `5343a3da`, an old commit, and names 3345 files: D32. Frontend: 248 files, 3587 tests green; branch coverage 67.8% (993/1464) over the 41 changed `.ts/.tsx` files taken whole, **82.9% (893/1077) without
    `lib/devFaults.ts` (19%, dev-only, one arm family touched) and `features/imports/ConnectStep.tsx` (a comment)**; the plan's own new files: `stacks.ts` 87.5%, `StackField` 92%, `ReleaseField` 94.6%, the release screens 81–100%.
    The low whole-file figures are old branches in files this plan touched by a few lines (`SettingsLandingPage` 39%, `IssueNewPage` 73%, `BacklogView` 77%, `exportCsv` 50%). Packages: build, `lint --workspaces` 0, tests 265 + 212 + 318,
    `pack:release` verified; **branch coverage not re-measured** (no coverage provider in `packages/`), T1's numbers stand (its As built).
  - *Telemetry.* `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317` over `.Acceptance.Stacks.` (227 green), then `SMOKE_SPANS="tracker.issue.include tracker.issue.exclude tracker.issue.update tracker.release.readiness"
    deploy/local/smoke.sh span:tracker.stack.write tcms.tracker.stacks.written tcms.tracker.issues.placed` → `smoke: OK` (all five spans in Tempo, a trace with its Loki lines, both counters in Prometheus: `stacks_written_total` 14, `issues_placed_total` 9).
  - *The walk* (`docker compose up --build`, project name `tcms036` so the user's `tcms_pgdata` volume was not touched; `seed-demo-data`; Vite on 5173; Chrome through Playwright; Manager `lead@northwind.test`, Member `engineer@northwind.test`):
    **J1** (`TC-STK-001`, PAY): Main → add Backend 2.4.0 → add Frontend (version field shows `1.0.0`) → ↑ on Frontend → the order survives a reload → the list shows three groups Main, Frontend, Backend, each with its open release, no "New release".
    **J2** (`TC-STK-002`, WEB, Member): no Release field before a stack; Stack lists Main and Backend; Backend → "Not in a release. Target Backend 2.5.0" → Targeting → Move in → "In the release"; the release link (`/releases/:id`) lands on the release; the list reads `1 in · 0 targeting`;
    the detail lists the issue under In the release; the burn-up reads "In the release · 1, Total scope · 1" (after fix 4). **J3** (`TC-STK-004`, Member): version 3.0.0 and date 2027-01-15 on the header, the list, the roadmap (lane Backend, bar mid-January) and the calendar
    ("Backend 3.0.0 target" on Fri 15 January 2027). **J4** (`TC-STK-005`, Manager): Archive Frontend → confirm dialog → gone from the New-issue Stack picker and the active groups; its closed `0.9.0` (inserted by SQL, only an import makes one) sits under a collapsed
    "Archived stacks (1)", opens read-only with no Edit. Also seen: the edit dialog, Move in and Move out on the release detail, the roadmap lanes ("no target date" row for an undated open release), the overview's "Open releases" line per stack, and a **drag** reorder of Backend above Main (persisted; the release list follows).
  - *Fixed in G1* (only fix 2's test was seen failing without its fix; 1 is the five red tests themselves, 4 and 5 are pinned by a new test that was not run against the old code, 3 is visual): (1) `TileLabels.test.tsx` mocked only `/releases` and failed five tests on FE2's overview reads (`releases?status=OPEN`, `/stacks`) — the mock answers both. (2) `ReleaseListPage`'s "A version is unique within a stack" banner put text and `<strong>` in separate flex columns
    (`Banner` makes each child a flex item): wrapped in a `<span>`; `ReleaseListPage.test` pins it. (3) `ReleaseIssueLists` inherited `Table`'s `min-w-[680px]`, so in the half-width panel "Move out" sat behind a horizontal scrollbar: `className="min-w-0"` (visual; no jsdom test can see it).
    (4) The release detail's "Burn-up" button linked to `/reports` (Test reports) since before this plan; it now opens `/analytics?release=<id>`; `ReleaseDetailPage.test` pins the href. (5) The burn-up withheld its chart for any release whose issues were all assigned after the release row was created (B4's "built but unverified"), which is every open release
    now that the release exists before its work: D31.
  - *TD1's Definition of Done, line by line.* AC1–AC25 and J1–J4 each have a passing row: Q1's ten classes, the unit and RTL tests, J1–J4 walked; **I did not re-derive the AC → row matrix** (TD2's traceability table is its authority). P1 rows outside the walk are automated and green. No Q1 test is red (227). G1's gate: green but for the two named reds. Branch coverage ≥ 80% in each stack:
    backend 89.0%, frontend 82.9% by the reading above (67.8% whole-file), packages not re-measured. TP-105's spans found. TP-008 and TP-009 walked (Manager and Member). **TP-081 is not ticked:** `ReleaseRebuildMigrationTests` runs V20 over staged releases with issues, runs and facts pointing at them (green), but no real populated instance was upgraded. Readiness and burn-up share one predicate text and
    `CountedSetMirrorsTheBurnUpTests` compares them (green). **Not ticked:** "0 open blocker or major defects; each minor accepted by name" (the minors below await the owner) and "every §12 question is answered or accepted" (OQ1–OQ5 and OQ7 are the owner's and were not answered in this plan).
  - *Minors seen, not fixed (not this plan's or cosmetic):* the shell takes its active project from the `:projectId` route param, so on `/issues/:key` the top bar names the first project in the list and its Releases link goes there (`useActiveProject`, before this plan); the archived group's table columns do not line up with the active groups'; the release header writes the date as `2027-01-15`
    where `TC-STK-001`/`004` write "15 Jan 2027" (the app's date style); an archived stack with no release (an empty one is deleted on archive) has no group, so "Archived stacks" appears only once a closed release exists.
  - **Built but unverified:** a real pointer drag and keyboard-only reorder (the drag ran on synthetic `PointerEvent`s dispatched from the page; reorder was otherwise the ↑ button; no Tab/arrow keys, no screenshot of the drag in flight); `TC-STK-023`'s failed-save rollback; the TP-019 race (a target against an archive); V19/V20 against a populated instance; the closed release in J4 was inserted by SQL, not made by an import; `reorderStacks` is on neither CLI nor MCP (D28).
    **Not done:** Close-out step 6 (merge the default branch). `master` is one commit ahead (`ff0b35ac`, test-only per its subject); a merge needs a commit and Plan Queue commits this task's work, so it was left for the queue or DOC1's session to merge before documenting.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the work-area guide in `docs/business-model/` describe stacks,
open releases, targeting and moving in, the release list, and the CLI and MCP commands.
`docs/deliveries/036-stacks-and-open-releases.md` states what people can do now, what works
differently (no hand-made releases, no "Mark released" until F8's cut, results naming a stack), and
which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~110k. Floor 25k; skills `product:doc-business-model` 8k and `product:business-documentation`
8k. `docs/business-model/INDEX.md` and the work guide ~10k; `docs/features.md` release sections ~10k; the
code at HEAD ~15k. Guides modified 6k; delivery note 3k. Read-back 6k. Churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over
`docs/deliveries/`. No product code runs.

- Glossary rows *Stack*, *Open release*, *Target release* and *In the release* (2026-12-20) gain their
  "Called in code".
- This task deletes the last prompt block, so it files the plan (Close-out step 8).

**As built (2026-12-20):** the default branch was merged first (`20ebedc7`, no conflicts; `master`'s `ff0b35ac` cleared both integration reds: `ExportTablesTests` fixed and `QuarantineRuleTests` deleted),
and the guides, the glossary, `features.md` and the delivery note were written from the code at that commit. No product code ran and no screen was captured (no environment was given).
- **What differed.** The plan says "the work-area guide". `areas/work.md` (AREA-007) covers descriptions, comments and files and is at 2,300 words, so releases did not fit there: **D33**. Built: `areas/releases.md` (AREA-009: Members and build pipelines, 2,440 words) and
  `areas/stacks-setup.md` (AREA-010: Managers, 1,500 words), split by person after the first draft ran to 3,280 words. `docs/features.md` gained a *Stacks and releases* section and corrections in the roles, overview, run, backlog, burn-up, CLI and MCP text; the
  glossary rows *Stack*, *Open release*, *Target release* and *In the release* have their code names and `file:line`, and *Release state* is struck from Planned/Released to Open/Cut/Closed.
- **Found while documenting.** (1) `features.md` said the backlog has no *Move to release*; it has had a bulk one since 2026-09-01, now listing each stack's open release (D29). (2) Only the Jira import carries versions: an Azure DevOps import makes no release
  (`AzureDevOpsImportSource.cs` never calls `Version`), which is TD1's OQ2 answered by the code. (3) `tcms result post --stack` of AC23 is `run create --stack` (D28). (4) A Cut or Closed release still accepts a description (`ReleaseService.cs`, `ApplyUpdateAsync`).
  (5) The date style is `2027-01-15` everywhere (`formatDate`), so G1's note that "the app's date style" is `15 Jan 2027` does not match the code: guide question Q2.
- **Not delivered (delivery note).** AC23's results command, AC25 for Azure DevOps, a burn-up for a Closed release whose issues were all assigned late (D31). Nothing else of AC1–AC25 differed.
- **Built but unverified.** Screenshots (pending in both guides); the guides' statements about screens come from the code at HEAD and G1's walk, not from a running screen. The delivery note's *Not verified* section lists G1's unverified items.
- **Proof.** `docs/business-model/areas/releases.md`, `areas/stacks-setup.md`, `docs/deliveries/036-stacks-and-open-releases.md`; `doc-lint.py --dir docs/business-model` and `--dir docs/deliveries`: 0 errors (the warnings are the pending screenshots and the product name Azure DevOps).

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

Run them in order, one session each; each block is complete on its own. Nothing runs beside anything:
consecutive tasks share the contract, the .NET solution or the frontend tree, and the project's rule is
one agent at a time. Every gate runs locally (plan §4). No task starts before plan 035 has landed. No
prompt may push or deploy.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | — | ~120k |
| B1 | `be` | `be-dotnet` | C1 | — | ~140k |
| TD1 | `qa` | `qa-test-planner` | B1 | — | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | — | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | — | ~150k |
| B2 | `be` | `be-dotnet` | Q1, B1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~140k |
| B4 | `be` | `be-dotnet` | B3 | — | ~140k |
| T1 | `ts` | `tooling-engineer` | C1, B4 | — | ~140k |
| FE1 | `fe` | `fe-react` | C1, B4 | — | ~150k |
| FE2 | `fe` | `fe-react` | FE1 | — | ~140k |
| G1 | `fe` | `fe-react` | FE2, T1, B4, TD2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

Every task has landed and every prompt is deleted; the plan is filed under `implemented/`.
