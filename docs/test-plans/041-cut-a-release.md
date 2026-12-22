# Test Plan — Cut a release (041)

**Covers:** `docs/specs/2026-12-20-cut-a-release-design.md` AC1–AC18 and journeys J1–J3
**Plan version:** 1 · 2026-12-22 (task TD1 of `docs/plans/041-cut-a-release.md`)

## 1. Overview & references

A Manager cuts a stack's open release: its list is fixed, the next release opens in the same transaction,
and testers get the cut release as one page grouped by audience and area, with an owner per area and large
areas split into parts.

Headline risks: **the cut list changing** (a merge racing the cut, a delete, an issue appearing that the
Manager never saw), the cut leaving a stack with no or two open releases, and somebody who may not cut, or
another company, doing it. A cut is not undone.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC18; data flow; error table; J1–J3, S1–S4; endpoint map | the spec | documented |
| Names, the cut's eight steps, the split table, the part rule, the membership lock, task split | plan 041 §2, D1–D14 | documented |
| The five operations, their refusals and required members | `docs/specs/openapi.yaml:11910` on, as C1 landed it | documented |
| Harness and existing coverage | code at `562a0ff2`, cited in §6–§7 | #observed |
| Token roles (OQ4) | `Tcms.Identity/ApiTokenService.cs:145`, roles spec §A2 | #observed |
| Defaults where the spec is silent | §12 | #assumption |

No `docs/business-model/` area covers releases, so cross-feature rows (merges, frozen releases, history,
stacks, the sorting values) come from the spec, plans 036–040 and the code.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/041-cut-a-release-1dd902`, base `562a0ff2` (040 and 050 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Contract | `docs/specs/openapi.yaml` with C1's five operations (landed while this was written, committed by the queue) | detected: plan C1 `As built` |
| Database | this plan adds `V26__release_cut.sql`. `master` already holds `V35__company_modules.sql`; the number is provisional and G1 renumbers it (D8) | detected: `ls backend/db/migrations` |
| Spec | 2026-12-20, sha256 `4262cc4ab1ba` | detected |

**Tested on**

| Platform | Versions | Why |
|---|---|---|
| Database | `postgres:17` (Testcontainers) | detected: `compose.yaml:76`. Row locks, RLS and the `NULLS NOT DISTINCT` index |
| Component tests | jsdom `^28.1.0` | detected: `frontend/package.json:71`. No browser is in the matrix: nothing is driven in one (D10) |
| Node | `>=22.12.0`; 22.23.4 on this machine | detected: `packages/package.json:8`, `node -v` |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md` |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 | detected: `backend/global.json:3` |
| NUnit · RestSharp · Testcontainers.PostgreSql · Mvc.Testing · TimeProvider.Testing | 4.6.1 · 114.1.0 · 4.17.0 · 10.0.16 · 11.1.0 | detected: `backend/Directory.Packages.props:47`–`:58` |
| Vitest · RTL | `^4.1.11` · `^16.3.2` | detected: `frontend/package.json:64`, `:76`; `packages/package.json:23` |

## 3. Scope

**In scope:** AC1–AC18 and J1–J3, each with its scenarios in §10.1; the spec's error table; the racing
merge; what the feature does to existing frozen-release behaviour.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Verdicts and closing (F10), the dependency warning (F9), what to check and the run prompt (F11) | spec "Out" | their plans |
| A notification at the cut | spec "Out" and "Defaults taken" | — |
| A walk of J1–J3, a local stack, a browser e2e suite, a telemetry smoke | D3, D10: nothing is checked by hand | a browser harness exists |
| Performance of a large release | the spec sizes it at hundreds of issues and states no target | a figure is stated |
| A separate security-review lane | no task for one; refusals and isolation are API rows (TP-012–015, TP-029) | — |
| A test of the `release.cut_by` / `release_area` migration by itself | additive, no data to carry; `Schema/SchemaConventionTests.cs:17`, `Schema/SchemaModelTests.cs:11` cover the new table in G1 | — |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| A real merge, include or person's move against a running server while a Manager cuts from the screen | needs a deployed instance | the owner, after the plan |
| Cut racing a stack archive | the spec is silent (OQ5) | spec owner |

## 4. Risks driving the plan

| ID | Risk | L×I | Mitigation (rows) |
|---|---|---|---|
| R1 | A merge or another write puts an issue into the release while or after it is cut | M×H | TP-025, TP-028, TP-049 |
| R2 | The Manager confirms one list and testers get another: stale page, or an issue that surfaces only after the cut (D14) | M×H | TP-005, TP-024 |
| R3 | A cut leaves the stack with no open release, two, or a half-moved list | L×H | TP-004, TP-011, TP-024 (every refusal changes nothing) |
| R4 | A Member, an assistant, CI or another company cuts or reads | L×H | TP-012–015, TP-029 |
| R5 | The split puts an issue in no part, two parts, or separates a story that fitted | M×M | TP-042–046, TP-016 |
| R6 | A corrected area or a moved part loses the issue from the page, or its owner | M×M | TP-022, TP-032, TP-048, TP-054 |

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API (in-process host, real Postgres) | the server half of every criterion, the race, refusals, isolation | yes | `qa-api-dotnet`: Q1, Q2 |
| Web journey (Vitest + RTL, fetch doubles) | J1–J3, AC9 and AC10 as the page shows them | yes | `fe-react`: Q3 |
| Package (Vitest, fetch doubles) | AC15 | yes | `tooling-engineer`: Q4 |
| Unit | the split's table, the cut's rules, the part rule, the lock, branches | yes | `be-dotnet`: B2, B3 |
| Component and package units | the screens' states, grouping and filtering, CLI and MCP branches | yes | `fe-react`: FE1, FE2 · `tooling-engineer`: T1 |
| Whole set, coverage, contract and schema conformance | what only the set shows | yes | `be-dotnet`: G1 |

## 6. Harness & tooling

Paths are under `backend/tests/Tcms.IntegrationTests/` unless they start elsewhere.

| Level | Framework · runner | Where | Status |
|---|---|---|---|
| API acceptance | NUnit on `SuiteSetup` (`SuiteSetup.cs:13`), `ApiTest`, `Harness/Clients/` | `backend/tests/Tcms.Acceptance.041Q{1,2}/` until G1 folds them into `Acceptance/Cut/` | harness **detected**; the projects are **proposed** by D10 and `docs/specs/parallel-work-rules.md` |
| Unit | NUnit | `backend/tests/Tcms.Tracker.UnitTests/Releases/` | detected |
| Web | Vitest + RTL | `frontend/src/features/releases/CutJourneys.test.tsx` | harness detected (`frontend/src/test/`), file proposed |
| Packages | Vitest | `packages/{cli,mcp}/src/releaseCut.acceptance.test.ts` | harness detected (`src/test/harness.ts` in each), files proposed |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| World with a stack, open release and every persona (Manager, Member, their assistants, CI, no grant, another company) | `Acceptance/Stacks/StacksTest.cs`, `StacksSeeder.cs`, `StackFlow.cs` | reuse (public) |
| Releases over HTTP; include, exclude, edit | `Harness/Clients/ReleaseClient.cs`, `IssueClient.cs:109`, `:120` | reuse. No client for the five new operations: each Q project writes its own `Cut…` / `Area…` one |
| Release rows no operation can write yet | `Harness/Seed.Stack.cs` (`CutReleaseRowAsync`, `PlaceIssueRowAsync`) | reuse. **No helper writes a `release_area` row** |
| Areas, audiences, sorting marks | `Harness/Clients/ClassificationClient.cs:26`, `:39`; `Acceptance/Sorting/ApplyClient.cs`; columns `area_id`, `audience_id`, `summary`, `*_confirmed`, `proposed_area`, `sort_requested_at` (`V25__issue_sorting.sql:395`–`:404`) | reuse |
| Merged pull requests and the outbox drain | `Acceptance/PullRequests/PullRequestTest.cs`, `PullRequestFlow.cs:32`, `:85`, `:121`, `OutboxDrain.cs:18`; `issue.merge_waiting` (`V23__pull_requests.sql:112`) | reuse (public) |
| Holding a transaction open | `Harness/RunRowLock.cs` (`HoldAsync`, `AwaitWaitersAsync`; any `@run` row, as `Acceptance/TwoRoles/LastManagerTests.cs:14` uses a project) | reuse |
| History and audit | `Harness/Clients/AuditEventClient.cs:24`; `Acceptance/Sorting/ApplyProbe.cs:56` | reuse |
| Project settings | `Harness/Clients/ProjectClient.cs:126` (member by member), `:144` | reuse |
| Web | `frontend/src/test/fixtures.ts`, `TestProviders.tsx`, `queryClient.ts`; `features/releases/ReleaseDetailPage.test.tsx:65` as the pattern | reuse; C1 adds the shapes |
| Browser e2e, page objects, BDD | searched `playwright.config.*`, `e2e/`, `*Page.ts`, `*.feature` | none |

**Already covered** (the regression floor; no test covers a cut, its preview, contents, areas or parts):

| Feature surface | Existing test | Evidence |
|---|---|---|
| Include and exclude refused on a cut release | `Acceptance/Stacks/TargetAndIncludeTests.cs` | `:220` |
| An issue moved out of Done stays in its cut release | `Acceptance/Board/ReleaseMoveTests.cs` | `:102` |
| Version and date of a cut release cannot be edited | `Acceptance/Stacks/ReleaseEditAndListTests.cs` | `:113` |
| Stack or release change of a frozen issue refused (rule) | `backend/tests/Tcms.Tracker.UnitTests/IssueReleaseRulesTests.cs` | `:269` |
| Stacks and releases of another company answer 404 (the older operations) | `Acceptance/Stacks/ReleaseIsolationTests.cs` | `:33` |

The first four arrange the cut release by writing the row. TP-026 proves the same on a release `cutRelease`
made.

## 8. Environments & test data

| Environment | Purpose | Accounts | External deps |
|---|---|---|---|
| In-process host + Testcontainers Postgres | Q1, Q2, B2, B3, G1 | seeded per test (fresh ids) | none; GitHub is signed deliveries from `PullRequestFlow` |
| jsdom | Q3, FE1, FE2 | permission fixtures (`frontend/src/test/permissions.ts`) | fetch doubles |
| Vitest node | Q4, T1 | token in env | fetch doubles |

Test data rules for Q1 and Q2 (wiring a stub cannot reveal):

- **An earlier cut for TP-006** is seeded, not made: `Seed.CutReleaseRowAsync`, then `release_area` rows
  written through `CompanyTransaction`. `setReleaseArea` is still `501` when B2 runs Q1.
- Waiting marks (TP-009), and `proposed_area` or `sort_requested_at` (TP-010) where no operation reaches
  them, are written the same way.
- Bodies are whole: a cut sends `seenKeys`, `holdBack`, `nextVersion` and `nextTargetDate`, an area sends
  `areaId`, `part`, `ownerId` and `name`, `null` where empty (D13).
- Expected values are literals from the spec, plan §2 or TD2's cases, never computed by a copy of the split.

**Holding the cut's transaction open (TP-028, AC8).** The cut locks the release row first (step 1) and
moves the targeting-only issues later (step 6). So the test stops it between the two:

1. Arrange a release with a done issue, an issue **H** that only targets it, and an issue **M** with an
   open delivering pull request. Drain the outbox.
2. `RunRowLock.HoldAsync(owner, company, H.id, "SELECT id FROM issue WHERE id = @run FOR UPDATE")`.
3. Start `cutRelease` without awaiting it. `AwaitWaitersAsync(1, cut)`: the cut now holds the release
   row and waits on H.
4. Post M's merge delivery (`QueueAsync`), start `DrainAsync` without awaiting it,
   `AwaitWaitersAsync(2, merge)`.
5. `CommitAsync` the holder, await both.

The class that holds this test derives from `PullRequestTest`, whose world has the delivery flow; M and H
are stacked issues of one of its projects, and nothing (review to close, a second stack to pick) may leave
M's merge waiting.

Expected: the cut answers `200`; M is done, in the **new** open release; the cut release's issues are the
ones the preview showed. Without B3's lock the merge still waits (on the foreign key) and then lands in
the cut release, so the test is red for the right reason.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/041-cut-a-release.md` |
| Case suite | `qa-test-case-designer` (TD2) | `docs/test-cases/041-cut-a-release.md` |
| API acceptance tests | `qa-api-dotnet` (Q1, Q2) | the two Q projects, then `Acceptance/Cut/` |
| Journey tests · package tests | `fe-react` (Q3) · `tooling-engineer` (Q4) | §6 |
| Coverage figures, `Status:` of unverified items | `be-dotnet` (G1) | the plan |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/` |

## 10. Scenarios

### 10.1 Every criterion and journey, its executor

| AC | Acceptance tests (rows) | Own tests of the implementation task |
|---|---|---|
| AC1 cut, and who may | Q1 TP-004, TP-012–014 · Q3 TP-001, TP-018 | TP-047 (B2), TP-053 (FE1) |
| AC2 what the Manager sees first | Q1 TP-008 · Q3 TP-001 | TP-052 (FE1) |
| AC3 hold back | Q1 TP-005 · Q3 TP-001 | TP-047 (B2) |
| AC4 waiting outside | Q1 TP-009 | TP-052 (FE1) |
| AC5 needs a look | Q1 TP-010 | TP-052 (FE1) |
| AC6 changed while looking | Q1 TP-024 · Q3 TP-001 | TP-047, TP-052 |
| AC7 nothing to cut | Q1 TP-011 | TP-047, TP-052, TP-053 |
| AC8 frozen list | **Q2** TP-025–028 · existing TP-055–058 | TP-049 (B3) |
| AC9 grouped page | Q1 TP-021 · **Q3** TP-019 | TP-054 (FE2) |
| AC10 counts, filters, search, address | **Q3** TP-020, TP-002 | TP-054 (FE2) |
| AC11 owners | Q1 TP-006 (carried) · Q2 TP-029, TP-030 · Q3 TP-003 | TP-050 (B3), TP-054 |
| AC12 split | Q1 TP-016 · **B2's unit table** TP-042–046 | — |
| AC13 parts and the limit | Q1 TP-017 · Q2 TP-031, TP-032 · Q3 TP-003 | TP-050, TP-053 |
| AC14 correction moves it | Q1 TP-022 | TP-048 (B2), TP-054 |
| AC15 CLI and MCP | **Q4** TP-033–041 | TP-051 (T1) |
| AC16 history and audit | Q1 TP-023 | — |
| AC17 isolation | Q1 TP-015 · Q2 TP-029 | existing floor, §7 |
| AC18 earlier cut still in testing | Q1 TP-007 | — |
| J1 · J2 · J3 | **Q3** TP-001 · TP-002 · TP-003 | — |

No criterion rests on G1 alone.

### 10.2 The acceptance tests, by class

One method per row, except where a row names several asserts. These are the counts each Q task's list shows.

| Task · class | Rows (tests) |
|---|---|
| Q1 `CutTests` (9) | TP-004, TP-005, TP-006, TP-007, TP-011, TP-012, TP-013, TP-014, TP-024 |
| Q1 `CutPreviewTests` (3) | TP-008, TP-009, TP-010 |
| Q1 `ReleaseContentsTests` (4) | TP-015, TP-021, TP-022, TP-023 |
| Q1 `AreaSplitTests` (2) | TP-016, TP-017 |
| Q2 `FrozenListTests` (4) | TP-025, TP-026, TP-027, TP-028 |
| Q2 `ReleaseAreaTests` (4) | TP-029, TP-030, TP-031, TP-032 |
| Q3 `CutJourneys.test.tsx` (6) | TP-001 "J1 …", TP-018 "Member sees no Cut button", TP-019 "AC9 …", TP-020 "AC10 …", TP-002 "J2 …", TP-003 "J3 …" |
| Q4 `cli` (5) · `mcp` (4) | TP-033–037 · TP-038–041 |

B2's unit tests put TP-042–046 in `AreaSplitTests.cs` and TP-047, TP-048 in `CutRulesTests.cs`. That
`AreaSplitTests` is the unit class in `Tcms.Tracker.UnitTests`; Q1's class of the same name lives in the
`Acceptance.Cut` namespace.

### 10.3 Inventory

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not;
`existing` = automated already. Priority P1 = R1–R4 or a criterion's main path. Agents are in §5.

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: a Manager presses Cut on the board's In release group, reads the summary, holds one issue back, confirms; the first confirm answers `release-changed`, the page reloads with a notice and the tick kept; the second lands on the cut release | journey | web | use case | P1 | new | Q3 | J1, AC1–AC3, AC6 |
| TP-002 | J2: from the release, a tester picks **Mine** and sees only the areas they own, with the choice in the address | journey | web | use case | P1 | new | Q3 | J2, AC10 |
| TP-003 | J3: a Member takes an area with **Me**; a refused save shows the previous owner and why | journey | web | use case | P1 | new | Q3 | J3, AC11, AC13 |
| TP-004 | A Manager cuts: the release reads `CUT` with who and when, one new `OPEN` release exists with the proposed version and no date; a second stack cut with a typed version and date gets both; issues only targeting are in the new one, still targeting; a version the stack holds is `409 release-version-taken` and changes nothing; a second cut of the same release is `422 release-not-open` | journey | API | end to end + state | P1 | new | Q1 | AC1, R3 |
| TP-005 | A held-back issue and a held-back story with its tasks are in the new release, still done, not in the cut one. A done task under a story that only targets is listed on its own in the preview and stays in the cut release (D14); a targeting task under an included story moves. After the cut the release holds exactly what the preview showed minus what was held back | rule | API | decision table | P1 | new | Q1 | AC3, AC6, R2 |
| TP-006 | An area starts with the owner it had in the stack's previous cut release; none when that person left the project, and none for a new area | rule | API | decision table | P1 | new | Q1 | AC11 |
| TP-007 | A stack with an earlier cut release still in testing is cut again; the preview names it in `inTesting` | rule | API | state | P1 | new | Q1 | AC18 |
| TP-008 | The preview holds every issue that will go, with its area and audience, `targetingCount` for those that only target, and the proposed next version | rule | API | EP | P1 | new | Q1 | AC2 |
| TP-009 | `waiting` holds this stack's merged issues and those with no stack, each with why, not another stack's; one added by include is then in the preview | rule | API | decision table | P1 | new | Q1 | AC4 |
| TP-010 | Issues with no area, no audience, unconfirmed values, a proposed area or waiting to be sorted carry that in the preview, and the cut goes through with all five | rule | API | EP | P1 | new | Q1 | AC5 |
| TP-011 | A release with no issue, and one with every issue held back, is `422 release-empty` and unchanged; one issue cuts | rule | API | BVA 0 · 1 | P1 | new | Q1 | AC7 |
| TP-012 | A Member's preview and cut are `403`; nothing changes | rule | API | role matrix | P1 | new | Q1 | AC1, R4 |
| TP-013 | The same with a **Manager's** assistant token | rule | API | role matrix | P1 | new | Q1 | AC1, R4 |
| TP-014 | The same with a CI credential | rule | API | role matrix | P1 | new | Q1 | AC1, R4 |
| TP-015 | Preview, cut and contents of another company's release, and of a project with no grant, are `404`; nothing changes | rule | API | negative | P1 | new | Q1 | AC17, R4 |
| TP-016 | With no settings row the limit is 9: an area of 10 is cut into parts of at most 9 with a story's issues together, an area of 9 is not split, every issue is in exactly one part, "No area" included | rule | API | BVA 9 · 10 | P1 | new | Q1 | AC12, R5 |
| TP-017 | A Manager sets the limit and the next cut splits by it; `null` turns splitting off; an update without the field keeps it; `0` and `101` are `400`; a Member cannot; an already cut release does not change | rule | API | BVA + role | P1 | new | Q1 | AC13 |
| TP-018 | A Member sees no **Cut** on the board or the release page | rule | web | role matrix | P1 | new | Q3 | AC1 |
| TP-019 | The cut release's page groups by audience then area, each issue with its summary where it has one, tasks under their story, **No audience** after the audiences and **No area** last in each | rule | web | checklist | P1 | new | Q3 | AC9 |
| TP-020 | Totals and per-audience and per-area counts; filters by audience, area and owner (mine, nobody, a person); search over key, title and summary; all of it in the address | rule | web | EP | P1 | new | Q3 | AC10 |
| TP-021 | Contents list the counted set of the issues **in** the release (none that only target it, D14), ordered by audience, area, part, number, a story's tasks under it with the story's area and audience; an open release has no release areas and every issue in part 1 | data | API | EP | P1 | new | Q1 | AC9 |
| TP-022 | Correcting an issue's area or audience after the cut moves it in the contents to the first part of its new area; the keys are unchanged; an area left empty is not listed; a retired area's issues read as No area | data | API | state transition | P1 | new | Q1 | AC14, R6 |
| TP-023 | Each issue's history says it was cut, held back or moved to the next (OQ3); the audit trail has `release.cut` with the person | data | API | EP | P1 | new | Q1 | AC16 |
| TP-024 | An issue added to the release after the preview: the cut is `409 release-changed` and nothing changes; a title edit does not refuse it; a held key that was not shown is `400` | state | API | state transition | P1 | new | Q1 | AC6, R2 |
| TP-025 | After the cut, including a done issue of the stack puts it in the new release; the cut release's keys are unchanged | state | API | state transition | P1 | new | Q2 | AC8 |
| TP-026 | An issue of the cut release: changing its stack, its release, or its type to epic is `422 release-frozen` | state | API | state table | P1 | extend | Q2 | AC8 |
| TP-027 | Deleting it is `422 release-frozen` and the issue stays on the page | state | API | state table | P1 | new | Q2 | AC8 |
| TP-028 | A merge delivered while the cut's transaction is open (§8) waits and goes to the new release | concurrency | API | concurrent pair | P1 | new | Q2 | AC8, R1 |
| TP-029 | A Member takes an area. A non-project owner is `400`; the same call on the open release is `422 release-not-cut`; another company's or no-grant caller is `404` | state | API | decision table | P1 | new | Q2 | AC11, AC17 |
| TP-030 | A Member clears an area's owner; the contents show none | state | API | state transition | P2 | new | Q2 | AC11 |
| TP-031 | A Member names a part (60 characters kept, 61 `400`); the name shows in the contents | data | API | BVA | P2 | new | Q2 | AC13 |
| TP-032 | A Member moves an issue to another part and to a new one; a number above highest + 1 is `400`; a task listed under its story is `422 not-a-release-issue`; an emptied part is gone with its name and owner | state | API | state transition | P1 | new | Q2 | AC13, R6 |
| TP-033 | `tcms release show` groups a cut release as the page does | interaction | package | EP | P1 | new | Q4 | AC15 |
| TP-034 | `tcms release cut … --yes` sends the cut body | interaction | package | EP | P1 | new | Q4 | AC15 |
| TP-035 | `release cut` with no `--yes` and no terminal refuses and sends no cut | interaction | package | negative | P1 | new | Q4 | AC15, plan T1 |
| TP-036 | `tcms release area` sets an owner and name | interaction | package | EP | P1 | new | Q4 | AC15 |
| TP-037 | `tcms release move-part` moves an issue | interaction | package | EP | P1 | new | Q4 | AC15 |
| TP-038 | `tcms_read_release` returns the contents | interaction | package | EP | P1 | new | Q4 | AC15 |
| TP-039 | `tcms_write_release` `set-area` | interaction | package | EP | P1 | new | Q4 | AC15 |
| TP-040 | `tcms_write_release` `move-part` | interaction | package | EP | P1 | new | Q4 | AC15 |
| TP-041 | MCP offers no cut action | rule | package | negative | P1 | new | Q4 | AC15, spec "Consumers" |
| TP-042 | Limit 9, twelve issues without a parent: 9 and 3 | rule | unit | calculation | P1 | new | B2 | AC12, plan §2 |
| TP-043 | Limit 9, runs of 5, 5 and 2 loose: 5 and 7 | rule | unit | calculation | P1 | new | B2 | AC12 |
| TP-044 | Limit 9, runs of 4 and 11: 9 and 6 | rule | unit | calculation | P1 | new | B2 | AC12 |
| TP-045 | Limit 9 with 9 issues: one part; no limit with 30: one part | rule | unit | BVA | P1 | new | B2 | AC12, AC13 |
| TP-046 | Order is audience, parent, number, none last; 10 gives 9 and 1; 19 gives 9, 9 and 1; limits 1 and 100 | rule | unit | BVA | P2 | new | B2 | AC12, R5 |
| TP-047 | Cut rules: release not open; keys compared as a set; held keys a subset; nothing left; next version taken, or 40 against 41 characters | rule | unit | decision table | P1 | new | B2 | AC1, AC3, AC6, AC7 |
| TP-048 | The part an issue reads as: its stored part while its area is the same and the row exists, else the area's lowest part, else 1; area "none" compares as equal to "none" | data | unit | decision table | P1 | new | B2 | AC14, plan §2 |
| TP-049 | The locking read that finds its release no longer open reads once more and finds the new one | concurrency | unit | state transition | P1 | new | B3 | AC8, R1 |
| TP-050 | Area and part refusals: closed release `release-frozen`, part gap, no such area with issues, owner without access, name length | rule | unit | decision table | P2 | new | B3 | AC11, AC13 |
| TP-051 | CLI and MCP branches: `--hold`, `--next-version`, `--next-date`, `release-changed`, `release-empty` as messages | interaction | package | EP | P2 | new | T1 | AC15 |
| TP-052 | Cut page: nothing to cut (confirm disabled); add a waiting issue, with a stack choice where it has none; the five warning counts and their filter; ticks kept for keys still listed | state | web | checklist | P1 | new | FE1 | AC2, AC4–AC7 |
| TP-053 | Board's Cut is disabled "Nothing to cut" on an empty group; Settings → Stacks sets the limit and **Never split** | field | web | EP | P2 | new | FE1 | AC7, AC13 |
| TP-054 | Grouping and filtering: one area under two audiences shows one owner; a cut release with no release areas reads as one part per area; a closed one offers no owner control; a corrected area moves the row | data | web | decision table | P1 | new | FE2 | AC9–AC11, AC14 |
| TP-055 | Include and exclude refused on a cut release | state | API | state table | P2 | existing | G1 | AC8 |
| TP-056 | Moved out of Done, an issue stays in its cut release | state | API | state transition | P2 | existing | G1 | AC8 |
| TP-057 | A cut release's version and date cannot be edited | state | API | state table | P2 | existing | G1 | AC8 |
| TP-058 | The placement rules refuse a change to a frozen issue | state | unit | state table | P2 | existing | G1 | AC8 |
| TP-059 | The whole .NET suite, the folded `Acceptance/Cut/` beside it | interaction | all | regression | P1 | extend | G1 | R3 |
| TP-060 | Contract conformance, the three generated copies, schema conventions and EF model; none of the five operations answers `501` | interaction | contract | conformance | P1 | existing | G1 | spec API surface |
| TP-061 | Frontend build, lint, smoke and full Vitest; packages build, lint, tests, pack | interaction | all | regression | P1 | existing | G1 | plan G1 |
| TP-062 | Branch coverage ≥ 80% over the plan's changed files in each stack | data | all | measurement | P1 | extend | G1 | plan §4 |

The next free id is `TP-063`. Of 62 rows: journey 4, rule 24, state 12, data 7, interaction 12,
concurrency 2, field 1 (2%). Coverage: new 53, extend 3, existing 6.

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] Plans 036, 037, 038 and 040 are on the plan branch (true since `562a0ff2`).
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1, Q2: B1 has landed: `V26__release_cut.sql` exists, the five operations answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first runs them.
- [ ] Q3, Q4: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC18 (read 2026-12-22: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row of §10.3 whose executor is a task has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] Every AC1–AC18 has at least one passing acceptance test, and §10.2's counts are all present: Q1 18, Q2 8, Q3 6, Q4 9.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong is red with a dated `D<n>`.
- [ ] TP-028 ran green, and every write that puts an issue into an open release or targets it goes through B3's one locking method: include, create and edit with a target, stack change, transition and board move, the pull-request handler (a `grep` of the callers, listed in B3's `As built`).
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the frontend build, lint, smoke and Vitest, and the packages build, lint, tests and `pack:release` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.041Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J3 (fetch doubles only, never against the server), the span `tracker.release.cut`, the counter `tcms.tracker.releases.cut` and the log line unless a test asserts them, and OQ4 until it is answered.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | **Answered 2026-12-22 by plan D14** (C1, while this was written): contents, the preview's `contents.issues` and `seenKeys` hold only issues **in** the release, although 036's predicate (`Releases/CountedSet.cs`) also holds targeting ones | D14 | TP-005, TP-008, TP-011, TP-021 | — |
| OQ2 | **Answered 2026-12-22 by plan D14:** a done task under a story that only targets is listed on its own, so it cannot surface after the cut unannounced. B2 must filter to `IN` **before** the parent rule, not after it | D14 | TP-005 | — |
| OQ3 | AC16 names "moved to the next"; plan §2 names history actions only for cut (`issue.release_cut`) and held back (`issue.release_held_back`) | #assumption: a moved targeting issue gets a new history entry that is not `issue.release_cut`; Q1 asserts that and no name | TP-023 | B2 names it in `As built` |
| OQ4 | AC15 says a Manager's command line cuts. The two credential kinds, assistant and CI, hold no `release:cut`, and `/me/assistants` mints only the first. `POST /api-tokens` (`token:issue`) accepts any non-system role id (`ApiTokenService.cs:145`), so only a Company Admin can mint a token that cuts | #assumption: Q4 proves the request with a fetch double; that a plain Manager can do it is **unverified** | TP-034 | spec owner |
| OQ5 | A stack archived while it is cut: archive locks the stack and deletes the open release, the cut locks the release and inserts one referencing the stack. A deadlock (`500`) looks possible | not asserted | — | spec owner, B2 |
| OQ6 | **Answered by the contract:** `getCutPreview`'s one refusal is `release-not-open`, so an empty release previews as `200` with no issues (S1's "Nothing to cut") | `openapi.yaml:11910` on | TP-011, TP-052 | — |
| OQ7 | Only the merge path is raced; a person's move, include or target during a cut is covered by the one locking method, not by its own race | accepted; the Done `grep` line | TP-028, TP-049 | — |
| OQ8 | No test asserts the span, the counter or the log line (D10) | listed unverified unless B2 adds one | — | B2, G1 |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | AC15's "a Manager's command line cuts" has no credential a Manager can mint | major | OQ4, for the spec owner; named in the Done list |
| 2 | A done task under a targeting story would reach the cut page without having been shown | major | closed by D14 (C1); TP-005 asserts it |
| 3 | Q1 cannot arrange an earlier cut's owners through the API | minor | §8; Q1's prompt amended |
| 4 | Every AC1–AC18 and J1–J3 traces to a row; executors are plan tasks with library agents | — | clean |
| 5 | `detected` rows and cited lines read this session | — | §6–§7 |
| 6 | Nothing was built or run for this plan | — | gate: none |
