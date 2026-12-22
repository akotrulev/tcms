# Test Plan — Issues that ship together (042)

**Covers:** `docs/specs/2026-12-20-issues-that-ship-together-design.md` AC1–AC16 and journeys J1–J3
**Plan version:** 1 · 2026-12-22 (task TD1 of `docs/plans/042-issues-that-ship-together.md`)

## 1. Overview & references

A Member says that an issue **needs** an issue of another stack. Both issues and their cards show it. A cut
warns when an issue would go to testers while what it needs stays behind, and can cut both stacks' releases
in one confirmation.

Headline risks: **a joint cut that cuts half** (a cut is not undone), and **a cut that goes through with an
unmet need** (held back, added after the preview, carried by a task under a story).

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC16; stages, behind, unmet; error table; J1–J3, S1–S4; endpoints and schemas | the spec | documented |
| Names, stage and unmet tables, adding, the joint cut's order, task and test split | plan 042 §2, D1–D14 | documented |
| The cut this extends | plan 041 §2; `backend/src/Tcms.Tracker/Releases/ReleaseCutService.cs`, `CutRules.cs` | #observed |
| Who sees a project and who may write an issue | `Tcms.Tracker/ProjectScope.cs`, `V16__two_project_roles.sql`, roles spec §A3 | #observed |
| Harness and existing coverage | code at `5c58242a`, cited in §6–§7 | #observed |
| Defaults where the spec is silent | §12 | #assumption |

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/042-issues-that-ship-together-12fb59`, base `5c58242a` (041 and 050 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Contract | `docs/specs/openapi.yaml` with C1's two operations and six schemas (C1 runs beside this task) | stated: plan C1 |
| Database | this plan adds `V27__issue_dependency.sql`. The branch already holds `V35` and `V36`; the number is provisional and G1 renumbers it (D9) | detected: `ls backend/db/migrations` |
| Spec | 2026-12-20, sha256 `4896b598de45` | detected |

**Tested on**

| Platform | Versions | Why |
|---|---|---|
| Database | `postgres:17` (Testcontainers) | detected: `compose.yaml:76`. Row locks, RLS |
| Component tests | jsdom `^28.1.0` | detected: `frontend/package.json`. No browser is in the matrix: nothing is driven in one (D3) |
| Node | `>=22.12.0`; 22.23.4 on this machine | detected: `packages/package.json:8`, `node -v` |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md` |

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 | detected: `backend/global.json` |
| NUnit · RestSharp · Testcontainers.PostgreSql · Mvc.Testing · TimeProvider.Testing | 4.6.1 · 114.1.0 · 4.17.0 · 10.0.16 · 11.1.0 | detected: `backend/Directory.Packages.props` |
| Vitest · RTL | `^4.1.11` · `^16.3.2` | detected: `frontend/package.json`, `packages/package.json` |

## 3. Scope

**In scope:** AC1–AC16 and J1–J3, each with its scenarios in §10; the spec's error table; the stage, behind
and unmet tables.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Closing's warning and the in-production stage | the spec's `## Closing`: F10 builds them | plan F10 |
| Links between issues of one stack; the Blocked mark | spec "Out" | — |
| A notification of a need | spec "Defaults taken" | F14 |
| A walk of J1–J3, a local stack, a browser e2e suite, a telemetry smoke | D3, D11 | a browser harness exists |
| Performance of a board page or a cut with many needs | a few needs per story; no target stated. B2 reads a page's needs in one query | a figure is stated |
| A separate security-review lane | no task for one; refusals and isolation are rows (TP-012, TP-016, TP-039, TP-061) | — |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| J1–J3 against a running server | every page test uses fetch doubles | the owner, after the plan |
| Two Managers cutting overlapping sets at the same moment | no Q slot (OQ8); TP-052 covers the lock order only | plan owner |
| Two adds of one need racing on the primary key | no Q slot (OQ9) | plan owner |
| The counters `tcms.tracker.needs.changed`, `tcms.tracker.releases.cut_without_needs` and the span tag `releases` | D11: asserted where a test exists, else unverified | B2, B3, G1 |

## 4. Risks driving the plan

| ID | Risk | L×I | Mitigation (rows) |
|---|---|---|---|
| R1 | A joint cut cuts one release and refuses another: the refusal comes after a write | M×H | TP-034–038, TP-052 |
| R2 | A cut goes through with an unmet need: added after the preview, held back, in no release, on a task under a story | M×H | TP-025–029, TP-040, TP-051 |
| R3 | The unmet rule exists in C#, on the cut page and in the CLI, and they drift (OQ6) | M×M | TP-041, TP-051, TP-053, TP-057 |
| R4 | A deleted or epic end still warns, or a need reaches another project or company | L×H | TP-012, TP-016, TP-020, TP-061 |
| R5 | **Behind is mistaken for unmet.** Two open releases are not behind (no mark on the card) and still unmet when only one is cut | M×M | TP-023, TP-025, TP-030 |
| R6 | An assistant removes a need with nobody asked | L×M | TP-046, TP-054 |

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API (in-process host, real Postgres) | needs and their reads; the cut and joint cut | yes | `qa-api-dotnet`: Q1, Q2 |
| Web journey (Vitest + RTL, fetch doubles) | the pages' halves of AC1, AC5, AC7–AC13; J1–J3 | yes | `fe-react`: Q3 |
| Package (Vitest, fetch doubles) | the CLI and MCP halves of AC2 and AC15 | yes | `tooling-engineer`: Q4 |
| Unit | stage, behind, unmet; the joint cut's rules | yes | `be-dotnet`: B2, B3 |
| Component and package units | screen states, `cutNeeds`, CLI and MCP branches | yes | `fe-react`: FE1, FE2 · `tooling-engineer`: T1 |
| Whole set, coverage, contract and schema conformance | what only the set shows | yes | `be-dotnet`: G1 |

## 6. Harness & tooling

Paths are under `backend/tests/Tcms.IntegrationTests/` unless they start elsewhere.

| Level | Framework · runner | Where | Status |
|---|---|---|---|
| API acceptance | NUnit on `SuiteSetup` (`SuiteSetup.cs:13`), `ApiTest`, `Harness/Clients/` | `backend/tests/Tcms.Acceptance.042Q{1,2}/` until G1 folds them into `Acceptance/Needs/` | harness **detected**; the projects are **proposed** by D11 and `docs/specs/parallel-work-rules.md` |
| Unit | NUnit | `backend/tests/Tcms.Tracker.UnitTests/Releases/` | detected |
| Web | Vitest + RTL, the app's own router | `frontend/src/features/tracker/NeedsJourneys.test.tsx` | harness detected (`frontend/src/test/`), file proposed |
| Packages | Vitest | `packages/{cli,mcp}/src/issueNeeds.acceptance.test.ts` | harness detected (`src/test/harness.ts` in each), files proposed |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| World with every persona (Manager, Member, their assistants, CI, no grant, another company) | `Acceptance/Stacks/StacksTest.cs`, `StacksSeeder.cs`, `StackFlow.cs` | reuse (public) |
| Preview, cut, contents; bodies written member by member | `Acceptance/Cut/CutClient.cs`, `CutBodies.cs`, `CutTest.cs`, `CutShop.cs` | reuse (public). `CutBodies.Of` has no `also` or `acknowledgedNeeds`: Q2 adds its own |
| Issues, include, agent context | `Harness/Clients/IssueClient.cs` (`AgentContextAsync` `:274`) | reuse. No needs operation: each Q project writes its own |
| Board cards | `Harness/Clients/BoardClient.cs:18`, `:25` | reuse |
| Placement, release lines | `StackFlow.PlaceAsync` `:83`; `Harness/StackProbe.cs` | reuse |
| Cut and closed release rows; a status without a release | `Harness/Seed.Stack.cs:37`, `:42`; `Harness/Seed.Issue.cs:106` | reuse |
| Issue history; audit trail | `Acceptance/Sorting/ApplyProbe.cs:56`; `Harness/Clients/AuditEventClient.cs:27` | reuse |
| Web cut journeys as the pattern (router, doubles, test ids) | `frontend/src/features/releases/CutJourneys.test.tsx`; `frontend/src/test/{fixtures,permissions}.ts` | reuse; C1 adds the shapes |
| Package acceptance pattern | `packages/{cli,mcp}/src/releaseCut.acceptance.test.ts` | reuse |
| MCP delete consent | `packages/mcp/src/server.test.ts:342`, `:368`; `server.ts:349` | reuse |
| Browser e2e, page objects, BDD | searched `playwright.config.*`, `e2e/`, `*Page.ts`, `*.feature` | none |

**Already covered** (the regression floor; nothing covers a need):

| Feature surface | Existing test | Evidence |
|---|---|---|
| A single cut, what is held back, carried owners | `Acceptance/Cut/CutTests.cs` | `:16`, `:65`, `:121` |
| A cut release's list does not change; a racing merge | `Acceptance/Cut/FrozenListTests.cs` | `:20`, `:42`, `:79`, `:107` |
| Company-owned tables carry `company_id`, indexes lead with it | `Schema/SchemaConventionTests.cs` | `:33`, `:55` |
| A delete over MCP asks, and refuses a client that cannot | `packages/mcp/src/server.test.ts` | `:342`, `:368` |

## 8. Environments, test data & oracles

| Environment | Purpose | Accounts | External deps |
|---|---|---|---|
| In-process host + Testcontainers Postgres | Q1, Q2, B2, B3, G1 | seeded per test | none |
| jsdom | Q3, FE1, FE2 | `frontend/src/test/permissions.ts` | fetch doubles |
| Vitest node | Q4, T1 | token in env | fetch doubles |

**Oracles.** Expected values are these literals (or TD2's), never computed by a copy of a rule.

*Stage:* no release → `NOT_IN_RELEASE`; targeting only → `NOT_IN_RELEASE`; merged and waiting →
`NOT_IN_RELEASE`; in a release → `OPEN`, `CUT` or `CLOSED`, the release's status.

*Behind* (row = needing, column = needed; **B** = behind):

| needing \ needed | `NOT_IN_RELEASE` | `OPEN` | `CUT` | `CLOSED` |
|---|---|---|---|---|
| `NOT_IN_RELEASE` | **B** | — | — | — |
| `OPEN` | **B** | — | — | — |
| `CUT` | **B** | **B** | — | — |
| `CLOSED` | **B** | **B** | **B** | — |

*Unmet at a cut:* plan §2's table, plus: needed in `CUT` or `CLOSED` → met; needing only targeting → not
going, met; needed only targeting a release of this cut → unmet; needing a task under a going story → going;
a held-back story holds its tasks on either end; an acknowledged pair that is not unmet is ignored.

**Wiring a stub cannot reveal (Q1, Q2):**

- **A held-back needed issue exists only in a joint cut.** The two ends are in different stacks, so the
  needed one can be held back only from an `also` section (or after a stack was cleared).
- **No operation turns an issue into an epic**: `IssueUpdateBody` has no type and a type's level is fixed
  (`WorkflowService.ApplyTypesAsync`). AC16's epic end is written by SQL (`type_id` = the project's Epic
  type, stack and release cleared), as `CutTest.SqlAsync` does.
- **Umbra's project has Acme's key prefix `STK`** (`StacksSeeder.cs`). An Umbra key of a low number also
  names an Acme issue. For the other-company `404`, call as `Outsider` with Acme's keys, or use a number
  Acme does not have. The other project of Acme is `STO`.
- **Refusal position in a joint cut.** Releases are locked and checked in id order. Sort the ids and stage
  the refusal on the lowest and on the highest, or a write-as-you-go implementation passes.
- A refused cut is asserted on **every** release: the release lines unchanged (`StackProbe`), no next
  release, no `issue.release_cut` history, no `release.cut` audit row.
- A merged-and-waiting issue is arranged through `issue.merge_waiting` (SQL); a cut or closed release
  through `Seed.CutReleaseRowAsync` / `ClosedReleaseRowAsync`.
- Bodies are whole: each `CutRef` sends `releaseId`, `seenKeys`, `holdBack`, `nextVersion`,
  `nextTargetDate`, `null` where empty.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/042-issues-that-ship-together.md` |
| Case suite | `qa-test-case-designer` (TD2) | `docs/test-cases/042-issues-that-ship-together.md` |
| API acceptance tests | `qa-api-dotnet` (Q1, Q2) | the two Q projects, then `Acceptance/Needs/` |
| Journey tests · package tests | `fe-react` (Q3) · `tooling-engineer` (Q4) | §6 |
| Coverage figures, `Status:` of unverified items | `be-dotnet` (G1) | the plan |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/` |

## 10. Scenarios

### 10.1 Every criterion and journey, its executor

A criterion with two halves has one executor per half.

| AC | API half | Page half | CLI / MCP half | Own tests of the implementation task |
|---|---|---|---|---|
| AC1 add, remove, show, history | Q1 TP-009, TP-010 | Q3 TP-001 | — | TP-055 |
| AC2 who may | Q1 TP-011, TP-012 | — | Q4 TP-042, TP-043, TP-046, TP-047 | TP-054 |
| AC3 refusals, twice | Q1 TP-013–017 | — | — | — |
| AC4 several, mutual | Q1 TP-018, TP-019 | — | — | — |
| AC5 card | Q1 TP-021 | Q3 TP-004 | — | TP-055 |
| AC6 behind | Q1 TP-022, TP-023 | — | — | TP-049, TP-050 (B2) |
| AC7 warns, why | Q2 TP-025–027 | Q3 TP-002 | — | TP-051, TP-057 |
| AC8 acknowledge; added since | Q2 TP-028, TP-029 | Q3 TP-002 | — | TP-052 |
| AC9 cut both, all or none | Q2 TP-033–039 | Q3 TP-003 | — | TP-052, TP-057 |
| AC10 warnings follow | Q2 TP-040 | Q3 TP-005 | — | TP-051, TP-057 |
| AC11 the needed side | Q2 TP-030 | Q3 TP-006 | — | TP-051, TP-057 |
| AC12 offers the add | Q2 TP-031 | Q3 TP-007 | — | TP-057 |
| AC13 marks on the release page | Q1 TP-024 | Q3 TP-008 | — | TP-056 |
| AC14 audit | Q2 TP-032 | — | — | TP-052 |
| AC15 command line | Q2 TP-041 | — | Q4 TP-044, TP-045, TP-048 | TP-053 |
| AC16 deleted or epic | Q1 TP-020 | — | — | TP-049 |

| Spec journey | Row | Test title in Q3 |
|---|---|---|
| J1 link | TP-001 | "J1 …" |
| J2 joint cut | TP-003 | "J3 …" (plan's numbering, OQ5) |
| J3 cut without it | TP-002 | "J2 …" |

### 10.2 The acceptance tests, by class

One method per row, except TP-034–039, which are the arms of one method (it carries all six ids). These are
the counts each Q task's list shows.

| Task · class | Rows (tests) |
|---|---|
| Q1 `NeedLinkTests` (12) | TP-009–020 |
| Q1 `NeedReadTests` (4) | TP-021–024 |
| Q2 `CutNeedsTests` (8) | TP-025–032 |
| Q2 `JointCutTests` (4) | TP-033 · TP-034–039 · TP-040 · TP-041 |
| Q3 `NeedsJourneys.test.tsx` (8) | TP-001–008 |
| Q4 `cli` (4) · `mcp` (3) | TP-042–045 · TP-046–048 |

### 10.3 Inventory

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not;
`existing` = automated already. P1 = R1, R2, R4 or a criterion's main path.

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: a Member adds a need with **Add** and the search, sees it under Needs, sees it under Needed by on the other issue, adds one from the Needed-by side and removes it; a refused add leaves the picker open with why | journey | web | use case | P1 | new | Q3 | J1, AC1, AC3 |
| TP-002 | Cut without it: the page lists each unmet need with why and the needed side's notes; confirm is disabled until **Cut without them**; a `release-needs-unmet` answer reloads, keeps the ticks, unticks the acknowledgment; the second confirm sends every pair shown | journey | web | use case | P1 | new | Q3 | spec J3, AC7, AC8 |
| TP-003 | Joint cut: **Cut Backend … too** adds a section with its own list, hold-backs, version and date; one **Cut releases** sends `also`; a section can be removed | journey | web | use case | P1 | new | Q3 | spec J2, AC9 |
| TP-004 | A card names what it needs and what needs it (one key, or a count with the keys in the accessible name) and says "behind" in words | rule | web | EP | P1 | new | Q3 | AC5 |
| TP-005 | Adding the other release clears the warnings; holding back a needed issue brings one back | state | web | state transition | P1 | new | Q3 | AC10 |
| TP-006 | Cutting the needed side shows the note "… needs … and is in Frontend …" with **Cut … too**; nothing to acknowledge | rule | web | decision table | P1 | new | Q3 | AC11 |
| TP-007 | A done or merged needed issue in no release offers **Add to release**; after it, the offer is **Cut … too** | state | web | state transition | P1 | new | Q3 | AC12 |
| TP-008 | A cut release's rows and a story's task lines show needs; a behind one is marked in words; the mark is gone once the other release caught up | state | web | state transition | P1 | new | Q3 | AC13 |
| TP-009 | A need added from one issue: `200` with that issue's detail; `needs` there and `neededBy` on the other carry key, title, stack, status, stage, release, version; both histories say `issue.need_added` with who | journey | API | end to end | P1 | new | Q1 | AC1 |
| TP-010 | Removing it empties both lists and both histories say `issue.need_removed`; removing it again is `200` and records nothing | state | API | state transition | P1 | new | Q1 | AC1 |
| TP-011 | A CI credential adds and removes a need. A Member's assistant adds one, and its agent context shows it | rule | API | role matrix | P1 | new | Q1 | AC2 |
| TP-012 | A person with no grant on the project: `PUT` and `DELETE` are `404` and nothing changes (OQ1: not `403`) | rule | API | role matrix | P1 | new | Q1 | AC2, R4 |
| TP-013 | An issue on itself: `422 need-same-issue`, nothing recorded | rule | API | negative | P1 | new | Q1 | AC3 |
| TP-014 | Two issues of one stack: `422 need-same-stack` | rule | API | negative | P1 | new | Q1 | AC3 |
| TP-015 | The needing end has no stack, the needed end has none, an epic as either: `422 need-without-stack`, naming which | rule | API | decision table | P1 | new | Q1 | AC3 |
| TP-016 | The other key is of another project, of another company, unknown or deleted: `404`, nothing changes | rule | API | EP | P1 | new | Q1 | AC3, R4 |
| TP-017 | The same need twice: the second is `200`, one link, one history entry on each | state | API | state transition | P1 | new | Q1 | AC3 |
| TP-018 | One issue needs two and is needed by two; each list is ordered by the other issue's number, whatever order they were added in | data | API | EP | P1 | new | Q1 | AC4 |
| TP-019 | Two issues need each other: both adds are `200` and each shows the other in both lists | data | API | EP | P1 | new | Q1 | AC4 |
| TP-020 | With the other end deleted, and with it turned epic, the need is in no `needs` or `neededBy` (issue, card, release row, preview) and a cut needs no acknowledgment; a need whose ends now share a stack still shows | state | API | decision table | P1 | new | Q1 | AC16, R4 |
| TP-021 | Cards carry `needs` and `neededBy` as `{key, behind}`, several in number order, empty when none | data | API | EP | P1 | new | Q1 | AC5 |
| TP-022 | `behind` is true on both ends' lists and on the card: needed in no release, only targeting, merged and waiting; needed `OPEN` with needing `CUT`; needed `CUT` with needing `CLOSED` | rule | API | decision table | P1 | new | Q1 | AC6 |
| TP-023 | `behind` is false: needed `OPEN` with needing in no release or `OPEN`; needed `CUT` or `CLOSED` further along | rule | API | decision table | P1 | new | Q1 | AC6, R5 |
| TP-024 | A cut release's contents, and a closed one's, carry needs on the issue and on a story's task; `behind` turns false when the needed stack is cut; a need added after the cut is `200` | state | API | state transition | P1 | new | Q1 | AC13 |
| TP-025 | Needed in another stack's open release: the preview lists the link; the cut is `409 release-needs-unmet` naming both keys; nothing is cut | rule | API | decision table | P1 | new | Q2 | AC7, R2 |
| TP-026 | Needed held back from its `also` section, once as an issue and once as a task under a held story: `409` | rule | API | decision table | P1 | new | Q2 | AC7, R2 |
| TP-027 | Needed in no release: only targeting, merged and waiting, done and never merged: `409` for each | rule | API | EP | P1 | new | Q2 | AC7, R2 |
| TP-028 | With two unmet pairs and one acknowledged: `409` naming the other. With both and one extra pair that is not unmet: `200`, cut | rule | API | decision table | P1 | new | Q2 | AC8 |
| TP-029 | A need added after the preview, the old acknowledgments sent: `409`, no release cut, no next release | concurrency | API | state transition | P1 | new | Q2 | AC8, R2 |
| TP-030 | Cutting only the needed stack while the needing issue waits in its open release: the preview lists the link with both ends; the cut is `200` with no acknowledgment | rule | API | decision table | P1 | new | Q2 | AC11, R5 |
| TP-031 | Needed done or merged but in no release: the preview gives its stage, status and waiting reason; after `include` it is `OPEN` in its stack's release, and the joint cut needs no acknowledgment | state | API | state transition | P1 | new | Q2 | AC12 |
| TP-032 | A cut without two needs: its `release.cut` audit row holds `cutWithoutNeeds` with those keys and not an extra acknowledged pair | data | API | EP | P1 | new | Q2 | AC14 |
| TP-033 | Three stacks in a chain cut in one request, each with its own hold-back, next version and date: all `CUT`, each with its next release; `also` in the result; no acknowledgment | journey | API | end to end | P1 | new | Q2 | AC9 |
| TP-034 | An `also` release already cut: `422 release-not-open`, naming it; nothing is cut | state | API | state transition | P1 | new | Q2 | AC9, R1 |
| TP-035 | An `also` release with an issue included since its preview: `409 release-changed`, naming it | state | API | state transition | P1 | new | Q2 | AC9, R1 |
| TP-036 | An `also` release with everything held back: `422 release-empty`, naming it | rule | API | BVA 0 | P1 | new | Q2 | AC9, R1 |
| TP-037 | An `also` release asked for a version its stack has: `409 release-version-taken`, naming it | rule | API | negative | P1 | new | Q2 | AC9, R1 |
| TP-038 | The path release refuses while the others are sound; and the refusing release at the lowest id and at the highest | state | API | decision table | P1 | new | Q2 | AC9, R1 |
| TP-039 | The same release twice: `400`. An `also` release of another project or company: `404` | rule | API | negative | P1 | new | Q2 | AC9, R4 |
| TP-040 | The needing release alone: `409`. Both with the needed issue held back: `409`. Both with nothing held: `200` with no acknowledgment | state | API | state transition | P1 | new | Q2 | AC10 |
| TP-041 | A joint request with unmet needs from two sections: the `409` names every pair and nothing is cut; the same request acknowledging them is `200` | rule | API | decision table | P1 | new | Q2 | AC15, R3 |
| TP-042 | `tcms issue need` and `issue unneed` send `PUT` and `DELETE` on the two keys | interaction | package | EP | P1 | new | Q4 | AC2 |
| TP-043 | `tcms issue show` prints Needs and Needed by | interaction | package | EP | P1 | new | Q4 | AC2 |
| TP-044 | `tcms release cut Frontend --with Backend` with an unmet need and no `--accept-unmet` prints it and sends no cut, with `--yes` or without | rule | package | decision table | P1 | new | Q4 | AC15 |
| TP-045 | With `--accept-unmet` it sends one cut with `also` and `acknowledgedNeeds` of the printed pairs | journey | package | use case | P1 | new | Q4 | AC15 |
| TP-046 | `tcms_write_issue` `need` sends and asks nothing; `unneed` sends after a yes, and sends nothing from a client that cannot be asked | rule | package | decision table | P1 | new | Q4 | AC2, R6 |
| TP-047 | `tcms_read_issue` shows both lists | interaction | package | EP | P1 | new | Q4 | AC2 |
| TP-048 | MCP offers no cut action | rule | package | negative | P1 | new | Q4 | AC15, spec "Consumers" |
| TP-049 | Stage of an end (§8's six inputs); a deleted or epic end is no link | rule | unit | decision table | P1 | new | B2 | AC6, AC16 |
| TP-050 | Behind: all 16 cells of §8 | rule | unit | decision table | P1 | new | B2 | AC6 |
| TP-051 | Unmet: plan §2's five rows and §8's additions | rule | unit | decision table | P1 | new | B2 | AC7, AC10, AC11, R2 |
| TP-052 | Joint cut rules: lock order is ascending id whatever the request's order; duplicate ids; empty `also` is a single cut with an empty `also` result; missing pair refuses, extra ignored; a refusal names its stack and version | rule | unit | decision table | P1 | new | B3 | AC8, AC9, AC14, R1 |
| TP-053 | CLI: unmet against plan §2's table, held tasks included; `--hold` across sections; unknown `--with` stack; refusals as messages; `release show` marks behind | rule | package | decision table | P2 | new | T1 | AC15, R3 |
| TP-054 | MCP: `unneed` is a delete arm, its confirmation names both keys; `tcms_read_release` shows needs | interaction | package | EP | P2 | new | T1 | AC2, R6 |
| TP-055 | Needs panel loading, failed, "Nothing"; **Add** disabled with "Give this issue a stack first"; the search offers no same-stack issue, epic or itself; card with none, one, two | field | web | EP | P2 | new | FE1 | AC1, AC5 |
| TP-056 | Release rows and task lines with no need, one and several; a release read with `behind` false shows no mark | data | web | EP | P2 | new | FE1 | AC13 |
| TP-057 | `cutNeeds` against plan §2's unmet table; a section loading or failed disables confirm; "not merged yet" and "has no stack" offer nothing; ticks and sections survive a reload | state | web | decision table | P1 | new | FE2 | AC7, AC9–AC12, R3 |
| TP-058 | A single cut and what it holds back, unchanged | state | API | regression | P1 | existing | G1 | AC9 |
| TP-059 | A cut release's list does not change, a racing merge included | state | API | regression | P2 | existing | G1 | AC13 |
| TP-060 | Contract conformance, the three generated copies; neither needs operation answers `501` | interaction | contract | conformance | P1 | existing | G1 | spec API surface |
| TP-061 | `issue_dependency` is forced-RLS, leads with `company_id`, refuses a row on itself | data | schema | convention | P1 | extend | B1, G1 | AC3, R4 |
| TP-062 | The whole .NET suite, the folded `Acceptance/Needs/` beside it | interaction | all | regression | P1 | extend | G1 | R1, R2 |
| TP-063 | Frontend build, lint, smoke and full Vitest; packages build, lint, tests, pack | interaction | all | regression | P1 | existing | G1 | plan G1 |
| TP-064 | Branch coverage ≥ 80% over the plan's changed files in each stack | data | all | measurement | P1 | extend | G1 | plan §4 |

The next free id is `TP-065`. Of 64 rows: journey 6, rule 27, state 15, data 7, interaction 7,
concurrency 1, field 1 (2%). Coverage: new 57, extend 3, existing 4.

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1, Q2: B1 has landed: the migration `V*__issue_dependency.sql` exists, both needs operations and a cut with `also` answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first runs them.
- [ ] Q3, Q4: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC16 (read 2026-12-22: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row of §10.3 whose executor is a task has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] Every AC1–AC16 has at least one passing acceptance test, and §10.2's counts are all present: Q1 16, Q2 12, Q3 8, Q4 7.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong is red with a dated `D<n>`.
- [ ] TP-034–038 ran green: a refused joint cut left every release `OPEN` with no next release.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the frontend build, lint, smoke and Vitest, and the packages build, lint, tests and `pack:release` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.042Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J3 (fetch doubles only, never against the server), each telemetry signal no test asserts, the overlapping-cut race and the double-add race.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | The spec's `403` for "someone without `issue:write`" is unreachable: every role that sees a project holds `issue:write` (`V16__two_project_roles.sql`), and visibility is decided first (`ProjectScope.cs`) | #observed: a person with no grant gets `404`, as `Acceptance/Stacks/TargetAndIncludeTests.cs:156` shows for include | TP-012 | spec owner |
| OQ2 | AC16's "became an epic" cannot happen through any operation today | arranged by SQL | TP-015, TP-020 | spec owner (no action needed to build) |
| OQ3 | Does the `409`'s `detail` name every unmet pair, or only the unacknowledged ones, and in what words | #assumption: it holds both keys of every unacknowledged pair; no test asserts an acknowledged pair is absent | TP-025–029, TP-041 | B3 names it in `As built` |
| OQ4 | The shape of `cutWithoutNeeds`, and which release's audit row holds which pair in a joint cut | #assumption: the keys appear in the row of a single cut; no shape asserted | TP-032 | B3 |
| OQ5 | Plan Q3 titles the warnings test "J2" and the joint-cut test "J3"; the spec's J2 is the joint cut and J3 the cut without it | the plan's titles, which FE2's gate filters by; §10.1 maps them | TP-002, TP-003 | plan owner |
| OQ6 | D6 says the unmet rule is written twice. The CLI sends the acknowledged pairs, so it computes them too: a third copy | TP-053 tests it against plan §2's table | TP-044, TP-045, TP-053 | T1, plan owner |
| OQ7 | T1 adds two MCP write arms, and its gate runs neither `mcp/src/writeConformance.test.ts` nor `server.test.ts` | #assumption: G1 catches it; T1 had better run both | TP-054 | plan owner, T1 |
| OQ8 | "Two Managers cut overlapping sets at once … the second gets `422 release-not-open`" has no test slot | the lock order only | TP-052 | plan owner |
| OQ9 | Two adds racing on the primary key answer `200` (plan §2) with no test slot | unverified unless B2 adds one | — | B2 |
| OQ10 | The in-app assistant deletes nothing, so it can add a need and not remove one; no 042 test asserts the gateway's tool list | unverified | TP-046 | T1 |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | A `403` asserted for a person with no grant would stay red for ever | major | TP-012 plans `404`; OQ1 |
| 2 | A held-back needed issue cannot be staged with one release | major | §8, TP-026 |
| 3 | A refusal staged on one release only can pass a write-as-you-go cut | major | TP-034–038 and §8's position rule |
| 4 | An epic end has no operation behind it | minor | §8, OQ2 |
| 5 | Every AC1–AC16 and J1–J3 traces to a row; each half of a split criterion has one executor Q; executors are the plan's tasks with library agents | — | clean |
| 6 | `detected` rows and cited lines read this session | — | §6–§7 |
| 7 | Nothing was built or run for this plan | — | gate: none |
