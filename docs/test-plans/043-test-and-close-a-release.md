# Test Plan — Test and close a cut release (043)

**Covers:** `docs/specs/2026-12-20-test-and-close-a-release-design.md` AC1–AC23 and journeys J1–J4
**Plan version:** 1 · 2026-12-22 (task TD1 of `docs/plans/043-test-and-close-a-release.md`)

## 1. Overview & references

A tester records passed, failed or not tested on each issue of a cut release. A failure sends the issue back
to Working. The release is then marked in production, smoke tested and closed, and closing carries what still
fails to the stack's next release.

Headline risks: **a close that goes through when it should refuse, or writes half** (closing is final), and **a
verdict that reads wrong**, because states are derived from a check's time against the issue's status time.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC23; data flow; error table; J1–J4, S1–S6; endpoints and schemas | the spec | documented |
| Names, state, area, blocker, status-effect, close and need tables, task and test split | plan 043 §2, D1–D13 | documented |
| The cut, the areas and the needs this extends | `backend/src/Tcms.Tracker/Releases/{ReleaseAreaService,ReleaseAreaRules,ReleaseMembership,NeedCheck}.cs` | #observed |
| Who may do what | `backend/db/migrations/V16__two_project_roles.sql`, `Tcms.Tracker/ProjectScope.cs`, `docs/specs/openapi.yaml` (`getReleaseContents`, `setReleaseArea`, `listReleases`, `getRelease`: `project:contribute`) | #observed |
| Harness and existing coverage | code at `2083052f`, cited in §6–§7 | #observed |
| Defaults where the spec is silent | §12 | #assumption |

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/043-test-and-close-a-release-71b2f3`, base `2083052f` (042 merged); G1 records the commit it ran, after merging `master` | detected: `git log` |
| Contract | `docs/specs/openapi.yaml` with C1's ten operations, written beside this task and read once it was in the working tree. Area test states are on `ReleaseContents.releaseAreas[]` | detected: `docs/specs/openapi.yaml` (uncommitted at the time of reading) |
| Database | the highest migration on the branch is `V37__issue_dependency.sql`. This plan's migration must be `V38` or higher, **not** the `V28` the plan and spec name (OQ1) | detected: `ls backend/db/migrations` |
| Spec | 2026-12-20, sha256 `ef646ab59463` | detected |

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

**In scope:** AC1–AC23 and J1–J4, each with its scenarios in §10; the spec's error table; the state, area,
blocker, status-effect, carry-over and unmet tables of plan §2.

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| What to check, the run prompt, verdicts by an assistant's run, findings, linked case results, deploying, notifications | spec "Out" (F11, F12, F14, F16, F17) | those features |
| The 100 MB limit, upload, safe serving | F2's, tested in `Acceptance/Media/`. Here: a verdict and a smoke test claim, serve and remove a file | F2 changes |
| A walk of J1–J4, a local stack, a browser e2e suite, a telemetry smoke | D3, D11 | a browser harness exists |
| Performance of contents, board or list with many checks | no target stated; B3 reads the latest checks in one query | a figure is stated |
| A separate security-review lane | no task for one; person-only, isolation and frozen writes are rows (TP-021, TP-022, TP-052–054) | — |

**Deferred**

| Item | Reason | Target |
|---|---|---|
| J1–J4 against a running server | every page test uses fetch doubles | the owner, after the plan |
| Two closes of one release, and two joint steps over the same releases, at the same moment | no Q slot (OQ13); TP-057 races a verdict against a close, TP-073 covers the lock order | plan owner |
| The spans `tracker.release.check`, `.production`, `.close` and counters `tcms.tracker.releases.checks`, `closed`, `carried_over` | D11: asserted where a test exists, else unverified | B2, B4, G1 |

## 4. Risks driving the plan

| ID | Risk | L×I | Mitigation (rows) |
|---|---|---|---|
| R1 | A close or joint step writes before a later check refuses, or carries the wrong issues | M×H | TP-049–051, TP-060, TP-073, TP-076 |
| R2 | A release closes or ships without what should stop it: smoke test, must-test, changed list, unmet need | M×H | TP-044–049, TP-058–061, TP-073–075 |
| R3 | A state reads wrong: Ready to re-test against Failed, or a clear moves an issue somebody else moved | H×M | TP-025–030, TP-071 |
| R4 | A verdict or its evidence is overwritten or lost: two testers, a re-record, a closed release | M×H | TP-014–016, TP-023, TP-052, TP-057 |
| R5 | An assistant or CI credential records, ships, closes or unmarks must-test | L×H | TP-018, TP-033, TP-053 |
| R6 | A release, verdict or file is read across companies or projects | L×H | TP-019, TP-022, TP-024, TP-054, TP-080 |
| R7 | The rules written twice (C#, TypeScript: D6) or a third time (CLI keys) drift | M×M | TP-071–079 |

Pyramid tilt: the rules are pure tables, so they are exhausted as units (TP-071–076); the API rows prove each
rule is wired once and that nothing is written on a refusal.

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API (in-process host, real Postgres) | verdicts, files, must-test, start; the reads; production, smoke, close, needs | yes | `qa-api-dotnet`: Q1, Q2, Q3 |
| Web journey (Vitest + RTL, fetch doubles) | the pages' halves; J1–J4 | yes | `fe-react`: Q4 |
| Package (Vitest, fetch doubles) | the CLI and MCP half of AC21 | yes | `tooling-engineer`: Q5 |
| Unit | state, area, blocker, unmet, stage and carry-over tables | yes | `be-dotnet`: B2, B3, B4 |
| Component and package units | screen states, `testingSummary`, `releaseSteps`, CLI and MCP branches | yes | `fe-react`: FE1, FE2 · `tooling-engineer`: T1 |
| Schema | `release_check`: RLS, CHECKs | yes | `be-dotnet`: B1 |
| Whole set, coverage, contract and schema conformance | what only the set shows | yes | `be-dotnet`: G1 |

## 6. Harness & tooling

Paths are under `backend/tests/Tcms.IntegrationTests/` unless they start elsewhere.

| Level | Framework · runner | Where | Status |
|---|---|---|---|
| API acceptance | NUnit on `SuiteSetup` (`SuiteSetup.cs`), `Harness/ApiTest.cs`, `Harness/Clients/` | `backend/tests/Tcms.Acceptance.043Q{1,2,3}/` until G1 folds them into `Acceptance/Testing/` | harness **detected**; the projects are **proposed** by D11 and `docs/specs/parallel-work-rules.md` |
| Unit | NUnit | `backend/tests/Tcms.Tracker.UnitTests/Releases/` | detected |
| Web | Vitest + RTL, the app's own router | `frontend/src/features/releases/TestingJourneys.test.tsx` | harness detected (`frontend/src/test/`), file proposed |
| Packages | Vitest | `packages/{cli,mcp}/src/releaseTesting.acceptance.test.ts` | harness detected (`src/test/harness.ts` in each), files proposed |
| CI | `ci.yml` runs no integration test; `tests.yml` nightly runs everything | `.github/workflows/` | detected |

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| World with every persona (Manager, Member, their assistants, CI, no grant, another company) | `Acceptance/Stacks/StacksTest.cs`, `StacksSeeder.cs`, `StackFlow.cs` | reuse (public) |
| Areas, audiences, a filed and placed shop, preview, cut, contents, SQL as owner | `Acceptance/Cut/CutTest.cs`, `CutClient.cs`, `CutBodies.cs`, `CutShop.cs` | reuse (public) |
| Three stacks and needs for joint steps | `Acceptance/Needs/JointTest.cs`, `JointNeedClient.cs`, `NeedTest.cs` | reuse (public) |
| Drafts, attachment content and removal | `Harness/Clients/UploadClient.cs:19`, `IssueFileClient.cs:27`, `:31`; `Acceptance/Media/MediaFlow.cs:34` | reuse |
| Issue create, update, agent context | `Harness/Clients/IssueClient.cs:55`, `:101`, `:274` | reuse |
| Board cards | `Harness/Clients/BoardClient.cs:25` | reuse |
| Cut and closed release rows; a status without a release | `Harness/Seed.Stack.cs:37`, `:42`; `Harness/Seed.Issue.cs:106` | reuse |
| Workflow without a move; review-to-close | `Acceptance/Board/BoardStage.cs:236`, `:263` | reuse as the pattern (it takes a `BoardProject`) |
| A merge held for a second person | `Acceptance/PullRequests/PullRequestFlow.cs`, or `issue.merge_waiting` by SQL as `Needs/JointTest.cs` does | reuse |
| Issue history; audit trail | `Acceptance/Sorting/ApplyProbe.cs`; `Harness/Clients/AuditEventClient.cs:27`; `Harness/AccessProbe.cs` | reuse |
| A held row lock, to race two requests | `Harness/RunRowLock.cs:37`, `:50` | reuse |
| Operations of this feature | no client, no seed helper for `release_check` | absent: each Q project writes its own |
| Web journeys as the pattern (router, doubles, test ids) | `frontend/src/features/releases/CutJourneys.test.tsx`; `frontend/src/test/{fixtures,permissions,files}.ts` | reuse; C1 adds the shapes |
| Package acceptance pattern | `packages/{cli,mcp}/src/releaseCut.acceptance.test.ts` | reuse |
| Browser e2e, page objects, BDD | searched `playwright.config.*`, `e2e/`, `*Page.ts`, `*.feature` | none |

**Already covered** (the regression floor; a search for `release_check`, `testState`, the new operation ids and
`mustTest` over `backend/`, `frontend/src`, `packages/*/src` and the contract found nothing):

| Feature surface | Existing test | What it does not cover |
|---|---|---|
| A cut issue's stack and release cannot be changed | `Acceptance/Cut/FrozenListTests.cs:42` | an issue moved back to Working by a fail |
| A cut issue cannot be deleted | `Acceptance/Cut/FrozenListTests.cs:79`; `Tcms.Tracker.UnitTests/Releases/ReleaseMembershipTests.cs:71` | a carried-over one |
| Area owner, name, parts on a cut release | `Acceptance/Cut/ReleaseAreaTests.cs:10`, `:43`, `:62`, `:91` | `started`, test state, the closed release |
| Stage, behind, unmet at a cut | `Tcms.Tracker.UnitTests/Releases/NeedCheckTests.cs:31`, `:50`, `:54` | `PRODUCTION`, failed, a step |
| Cut with needs, joint cut | `Acceptance/Needs/{CutNeedsTests,JointCutTests}.cs` | a failed needed issue |
| Company-owned tables: `company_id`, leading index, forced RLS | `Schema/SchemaConventionTests.cs:33`, `:55`, `:75` | `release_check`'s CHECKs |
| An unimplemented operation answers `501` | `Tcms.Server.UnitTests/ContractStubEndpointsTests.cs:30` | — |

## 8. Environments, test data & oracles

| Environment | Purpose | Accounts | External deps |
|---|---|---|---|
| In-process host + Testcontainers Postgres | Q1–Q3, B1–B4, G1 | seeded per test | none; GitHub deliveries are posted by the test |
| jsdom | Q4, FE1, FE2 | `frontend/src/test/permissions.ts` | fetch doubles |
| Vitest node | Q5, T1 | token in env | fetch doubles |

**Oracles.** Expected values are these literals (or TD2's), never computed by a copy of a rule.

*Test state:* none or cleared → To test · passed → Passed · not tested → Not tested · failed and not done →
Failed · failed, done since before the check → Failed · failed, done entered after the check → Ready to
re-test.

*Area:* every issue Passed, Failed or Not tested → Tested; else started or any check but a clear → In test;
else To do.

*Verdict's status effect:* fail on Done → Working · pass on not-Done → Done · not tested or clear after a
failure that moved it, nothing moved since → Done · a refused move keeps the verdict.

*Close blockers, in order:* `release-not-cut` / `release-frozen` → `release-not-in-production` →
`release-smoke-not-passed` → `release-must-test-unpassed`; then `release-changed`; then
`release-needs-unmet`.

*Carry-over:* Failed and Ready to re-test move to the stack's open release with their tasks (**in** it when
done, **targeting** it when not, no part); Passed, To test and Not tested stay.

*Behind* (row = needing, column = needed; **B** = behind; a failed needed issue is **B** in every cell):

| needing \ needed | none | `OPEN` | `CUT` | `PRODUCTION` | `CLOSED` |
|---|---|---|---|---|---|
| none | **B** | — | — | — | — |
| `OPEN` | **B** | — | — | — | — |
| `CUT` | **B** | **B** | — | — | — |
| `PRODUCTION` | **B** | **B** | **B** | — | — |
| `CLOSED` | **B** | **B** | **B** | **B** | — |

*Unmet at a step:* needed failed → unmet. Else needed in a release taking the step → met. Else unmet when its
stage is below the one taken: at production none, `OPEN`, `CUT`; at close also `PRODUCTION`. At a cut a
failed needed issue is unmet as well.

**Wiring a stub cannot reveal (Q1–Q3):**

- **The harness clock stands still** at `2026-12-16T09:00Z` (`Harness/TcmsAppFactory.cs:26`) and is shared by
  parallel fixtures, so do not advance it. A status changed "after" a verdict would carry the same instant and
  read Failed, not Ready to re-test. Let a minute pass by SQL instead: move `release_check.created_at` and
  `moved_at`, `release.production_at` and the issue's `status_entered_at` one minute back together, then make
  the next request. Do it between a verdict and a later status change, and between a smoke test and a second
  production mark (`created_at >= production_at` would otherwise keep the discarded test current).
- **B2 and B4 write `created_at` from `TimeProvider`**, not the column's `DEFAULT now()`: the database's clock
  is days ahead of the harness's, and every re-test would read Failed.
- **A closed release** for a refusal row is `Seed.ClosedReleaseRowAsync`; one with checks, files and carried
  issues is closed through `closeRelease` (Q3), or by SQL on the status for Q1's file-removal row.
- **A verdict after a clear** names the `CLEARED` row in `replaces` (contract, `TestVerdictInput`).
- **`mustTest` is the issue's own mark** everywhere. A story counts as must-test when it or a `tasks[]` entry
  has it (contract, `ReleaseIssue.mustTest`), which is what `mustTestBlocking` and the pages show.
- **CI holds no `project:contribute`** and still expects `403 person-required` (OQ2). It reads verdicts from
  `GET /issues/{key}`, not from the release reads (OQ5).
- **Another company** calls as `Outsider` with Acme's release ids and keys; both projects use the prefix `STK`.
- **Refusal position in a joint step.** Releases are locked and checked in id order: stage the refusal on the
  lowest and on the highest id, and assert every release unchanged, no carried issue moved and no audit row.
- A cut release is made through `cutRelease`, a verdict, mark and smoke test through their operations, never
  by seeding rows. Rows carry `[Category("AC<k>"), Category("TP-<n>")]`
  (`Acceptance/Cut/CutTests.cs:15`); web and package titles carry the ids.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| This plan | `qa-test-planner` (TD1) | `docs/test-plans/043-test-and-close-a-release.md` |
| Case suite | `qa-test-case-designer` (TD2) | `docs/test-cases/043-test-and-close-a-release.md` |
| API acceptance tests | `qa-api-dotnet` (Q1, Q2, Q3) | the three Q projects, then `Acceptance/Testing/` |
| Journey tests · package tests | `fe-react` (Q4) · `tooling-engineer` (Q5) | §6 |
| Coverage figures, `Status:` of unverified items | `be-dotnet` (G1) | the plan |
| Delivery note | `documenter` (DOC1) | `docs/deliveries/` |

## 10. Scenarios

### 10.1 Every criterion and journey, its executor

A criterion with two halves has one executor per half.

| AC | API half | Page half | CLI / MCP half | Own tests of the implementation task |
|---|---|---|---|---|
| AC1 record a verdict | Q1 TP-011–013, TP-017 | Q4 TP-001 | — | TP-071, TP-077 |
| AC2 evidence | Q1 TP-021–024; Q3 TP-047 | Q4 TP-001 | — | TP-077 |
| AC3 history, never overwritten | Q1 TP-014–016 | Q4 TP-001 | — | TP-077 |
| AC4 person only | Q1 TP-018, TP-033; Q2 TP-040; Q3 TP-053 | — | Q5 TP-070 | — |
| AC5 failed goes back | Q1 TP-025, TP-026, TP-029; Q2 TP-039 | Q4 TP-003 | — | TP-072 |
| AC6 re-test, pass, undo | Q1 TP-025–028, TP-030 | Q4 TP-002 | — | TP-071 |
| AC7 issue page, assistant told | Q2 TP-040, TP-041 | Q4 TP-003 | Q5 TP-069 | TP-078 |
| AC8 counts | Q2 TP-036 | Q4 TP-006 | — | TP-072, TP-077 |
| AC9 filters | — (client side) | Q4 TP-007 | — | TP-077 |
| AC10 area states, start | Q1 TP-035; Q2 TP-037 | Q4 TP-001, TP-008 | Q5 TP-064, TP-067 | TP-072 |
| AC11 copy keys | Q1 TP-031 | Q4 TP-009 | Q5 TP-063 | TP-077 |
| AC12 must-test | Q1 TP-032–034; Q3 TP-048 | Q4 TP-003 | Q5 TP-065, TP-068 | TP-073 |
| AC13 production | Q3 TP-042–045 | Q4 TP-004 | — | TP-078 |
| AC14 smoke test | Q3 TP-042, TP-044, TP-046, TP-047 | Q4 TP-004 | — | TP-073 |
| AC15 close refused | Q3 TP-043, TP-048 | Q4 TP-004 | — | TP-073, TP-078 |
| AC16 list, confirmation, changed | Q3 TP-042, TP-045, TP-049 | Q4 TP-004 | — | TP-078 |
| AC17 carry-over | Q3 TP-050, TP-051 | Q4 TP-004 | — | TP-076 |
| AC18 read-only | Q1 TP-017, TP-023; Q3 TP-043, TP-052, TP-057 | Q4 TP-004 | — | TP-073 |
| AC19 needs at the steps | Q3 TP-058–061 | Q4 TP-005 | — | TP-074, TP-075, TP-078 |
| AC20 release list | Q2 TP-038; Q3 TP-056 | Q4 TP-010 | — | TP-078 |
| AC21 command line, MCP | Q1 TP-031, TP-032, TP-035; Q2 TP-041 | — | Q5 TP-062–070 | TP-079 |
| AC22 isolation | Q1 TP-019, TP-022, TP-024; Q3 TP-047, TP-054 | — | — | TP-080 |
| AC23 history and audit | Q1 TP-020; Q3 TP-055 | — | — | — |

| Journey | Row | Also proven at the API |
|---|---|---|
| J1 test an issue | TP-001 | TP-011, TP-021 |
| J2 fix a failure | TP-002, TP-003 | TP-025, TP-039, TP-040 |
| J3 ship | TP-004 | TP-042 |
| J4 joint close | TP-005 | TP-060 |

### 10.2 The acceptance tests, by class

One method per row (arms of one row are one method carrying its id). These are the counts each Q task's list
shows.

| Task · class | Rows (tests) |
|---|---|
| Q1 `VerdictTests` (10) | TP-011–020 |
| Q1 `VerdictEvidenceTests` (4) | TP-021–024 |
| Q1 `FailedIssueTests` (7) | TP-025–031 |
| Q1 `MustTestAndStartTests` (4) | TP-032–035 |
| Q2 `TestingReadTests` (3) | TP-036–038 |
| Q2 `FailedMarkTests` (3) | TP-039–041 |
| Q3 `ProductionAndCloseTests` (16) | TP-042–057 |
| Q3 `NeedsAtStepTests` (4) | TP-058–061 |
| Q4 `TestingJourneys.test.tsx` (10) | TP-001–010 |
| Q5 `cli` (4) · `mcp` (5) | TP-062–065 · TP-066–070 |

### 10.3 Inventory

Coverage: `new` = a seam must be built first; `extend` = the seam exists, the scenario does not;
`existing` = automated already. P1 = R1–R6 or a criterion's main path.

| ID | Scenario | Layer | Level | Technique | P | Coverage | Exec | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | "J1 …": from **Mine**, **Record**, choose result and screen or API, paste a file, **Save**; the row, area and counts update; **Clear** reads To test and keeps the history; a `check-changed` answer shows the other verdict and keeps what was typed | journey | web | use case | P1 | new | Q4 | J1, AC1–AC3, AC10 |
| TP-002 | "J2 row …": a failed row reads Failed; its merged fix "Fix merged, ready to re-test"; a held one "waiting for a second person"; a refused move "still marked done"; a pass reads Passed | journey | web | state transition | P1 | new | Q4 | J2, AC6 |
| TP-003 | "J2 card and issue …": the card says "Failed in Backend 2.4.0" in words; the issue page's Testing section shows verdicts per release with notes and evidence; the **Must test** switch sends the change | journey | web | use case | P1 | new | Q4 | J2, AC5, AC7, AC12 |
| TP-004 | "J3 …": mark in production after the unpassed list; record the smoke test; close: blockers disable confirm and are named, each unpassed issue says "moves to …" or "stays, unverified", a refusal keeps the dialog open; closed: by and when, **Carried to the next release**, no actions; **Undo production** before the close | journey | web | use case | P1 | new | Q4 | J3, AC13–AC18 |
| TP-005 | "J4 …": the dialog names each unmet pair; **Close Backend 2.5.0 too** adds its list and sends `also`; **Go on without them** sends the pairs shown; `release-changed` and `release-needs-unmet` reload the dialog and untick it | journey | web | use case | P1 | new | Q4 | J4, AC19 |
| TP-006 | "AC8 …": counts in total and per audience and area, areas tested *n* of *m*, per person their areas and what is left; a person's row filters | rule | web | EP | P1 | new | Q4 | AC8 |
| TP-007 | "AC9 …": by owner (mine, nobody, a person), area state, result and must-test beside audience, area and search; all in the address and restored from it | rule | web | pairwise | P1 | new | Q4 | AC9 |
| TP-008 | "AC10 …": chips To do, In test, Tested; **Start testing** only while To do; pressing it shows the person as owner | state | web | state transition | P1 | new | Q4 | AC10 |
| TP-009 | "AC11 …": one press copies the passed keys, the other failed and ready-to-re-test; all the release's keys, not the filtered ones, comma-separated | rule | web | decision table | P1 | new | Q4 | AC11 |
| TP-010 | "AC20 …": the list reads In production; cut and closed rows show passed · failed · left in place of readiness; an open row keeps readiness (data with no re-test, OQ8) | rule | web | EP | P1 | new | Q4 | AC20 |
| TP-011 | A Member records Passed (screen, then API only), Failed with a note and Not tested with a note: the answer carries the test state, the verdict, who and when; a note on Passed is kept | journey | API | decision table | P1 | new | Q1 | AC1 |
| TP-012 | Refused `400`, nothing recorded: Failed or Not tested with no note or a blank one; Passed or Failed without `checked`; Not tested with `checked`; result `CLEARED` | rule | API | decision table | P1 | new | Q1 | AC1 |
| TP-013 | A note of 20000 characters is kept, 20001 is `400` | field | API | BVA 2-value | P3 | new | Q1 | AC1 |
| TP-014 | Record again, then clear: the history lists every check newest first with its note and evidence; the issue reads To test; a verdict after the clear is accepted | state | API | state transition | P1 | new | Q1 | AC3 |
| TP-015 | `409 check-changed`, nothing added: a stale `replaces`; none given when a verdict exists; one given when none exists; clear with nothing to clear, and clear twice | rule | API | decision table | P1 | new | Q1 | AC3, R4 |
| TP-016 | Two testers send the same `replaces` at once: one `200`, one `409 check-changed`, one row added | concurrency | API | state transition | P1 | new | Q1 | AC3, R4 |
| TP-017 | An open release: `422 release-not-cut`; a closed one: `422 release-frozen`; a story's task, an epic and an issue of another release: `422 not-a-release-issue` | state | API | decision table | P1 | new | Q1 | AC1, AC18 |
| TP-018 | Record and clear with the Member's and Manager's assistants and CI: `403 person-required`, nothing changed; the Member's session is `200` | rule | API | role matrix | P1 | new | Q1 | AC4, R5 |
| TP-019 | No grant, and another company: record, clear and history are `404` | rule | API | role matrix | P1 | new | Q1 | AC22, R6 |
| TP-020 | Each record and clear is in the issue's history (`issue.tested`) and the audit trail (`release.verdict_recorded`), naming who | data | API | EP | P1 | new | Q1 | AC23 |
| TP-021 | A note naming the caller's drafts claims them: the verdict lists them, the issue attachment content serves one (and a range), the issue's own file list does not | interaction | API | use case | P1 | new | Q1 | AC2 |
| TP-022 | Another person's draft and a draft of another project named in a note are left as drafts and not served | rule | API | EP | P1 | new | Q1 | AC2, AC22, R6 |
| TP-023 | The uploader and a Manager remove a file (`204`), another Member is `403`; on a closed release `422 release-frozen` and the file is still served; the verdict and note stay | rule | API | role × state | P1 | new | Q1 | AC2, AC18 |
| TP-024 | No grant and another company: a verdict file's content and removal are `404` | rule | API | role matrix | P1 | new | Q1 | AC2, AC22, R6 |
| TP-025 | Fail a Done issue: it moves to Working, stays in the release and reads Failed; moved to Done later it reads Ready to re-test; passed it reads Passed | journey | API | state transition 1-switch | P1 | new | Q1 | AC5, AC6 |
| TP-026 | Fail an issue that is not Done: no move. Fail a Done issue whose workflow has no move to Working: the verdict stands, it stays Done and reads Failed | rule | API | decision table | P1 | new | Q1 | AC5, AC6 |
| TP-027 | Pass an issue that is not Done: it moves to Done in the same release. Under review-to-close by its own assignee: the verdict is kept, the status unchanged | rule | API | decision table | P1 | new | Q1 | AC6 |
| TP-028 | Clear, and Not tested, after a failure that moved it: back to Done. After another status change since: it stays. After two fails: still back to Done | state | API | state transition | P1 | new | Q1 | AC6, R3 |
| TP-029 | A failed issue's stack and release cannot be changed, and include and exclude are refused | state | API | state transition | P1 | extend | Q1 | AC5 |
| TP-030 | A failed issue whose fix merged and waits for a second person: still Failed, and the row's `mergeWaiting` says so | state | API | state transition | P1 | new | Q1 | AC6, R3 |
| TP-031 | Contents carry each issue's status, `mustTest`, test state and latest verdict (without files, with their count), one issue in each of the five states | data | API | EP | P1 | new | Q1 | AC11, AC21 |
| TP-032 | A Member, an assistant and CI mark must-test, and an issue is filed already marked; each change is in the history (`issue.must_test_changed`) and the reads show it | rule | API | role matrix | P1 | new | Q1 | AC12, AC21 |
| TP-033 | On a cut release an assistant and CI unmark: `403 person-required`, still marked; a Member unmarks. On an open release a token may unmark | rule | API | role × state | P1 | new | Q1 | AC4, AC12, R5 |
| TP-034 | A task listed under a story is must-test: the row's `tasks[]` entry says so and the story's own `mustTest` stays false | rule | API | decision table | P1 | new | Q1 | AC12 |
| TP-035 | Start testing on an unowned area sets `startedAt` and makes the caller owner; an owned area keeps its owner; an assistant may; CI is `403`; a closed release is `422 release-frozen` | state | API | role × state | P1 | new | Q1 | AC10, AC21 |
| TP-036 | `testing` counts the five states, Ready to re-test apart from Failed, and lists the must-test keys still blocking (a story for its task's mark); each row gives its area and audience with its state | data | API | EP | P1 | new | Q2 | AC8 |
| TP-037 | Each area and part reads To do; In test once started or with one verdict; Tested when every issue is passed, failed or not tested; a re-test makes it In test; all cleared and never started is To do | state | API | state transition | P1 | new | Q2 | AC10 |
| TP-038 | `listReleases` and `getRelease` carry passed, failed and left counts for a cut release and none for an open one | data | API | EP | P1 | new | Q2 | AC20 |
| TP-039 | The card carries `failedIn` (release, stack, version) while failed and not done; none once done, cleared or re-tested as passed, and none when the move was refused | state | API | state transition | P1 | new | Q2 | AC5 |
| TP-040 | The issue detail's `verdicts` lists each check newest first with note and files, clears included; an assistant and CI read it | data | API | EP | P1 | new | Q2 | AC7, AC4 |
| TP-041 | The agent context carries `failedVerdict` with its note while failed and not done, and none after a pass | state | API | state transition | P1 | new | Q2 | AC7, AC21 |
| TP-042 | Cut, record, mark in production, smoke test passed, close: each answers with who and when; the release reads Closed; the stack's open release is unchanged but for what was carried | journey | API | end to end | P1 | new | Q3 | J3, AC13, AC14, AC16 |
| TP-043 | Each step in each wrong state: open → `release-not-cut`; mark twice → `release-already-in-production`; unmark, smoke or close before the mark → `release-not-in-production`; every step on a closed release → `release-frozen` | state | API | state transition, invalid | P1 | new | Q3 | AC13, AC15, AC18 |
| TP-044 | Mark and undo: `productionAt`/`By` appear and go; the smoke test goes with the undo, and after a new mark a new one is needed before closing | state | API | state transition | P1 | new | Q3 | AC13, AC14 |
| TP-045 | Mark with a failed must-test issue is `200` (it warns, never refuses); with a key missing or extra in `unpassedKeys` it is `409 release-changed`; the same keys in another order are `200` | rule | API | decision table | P1 | new | Q3 | AC13, AC16, R2 |
| TP-046 | Smoke test: Failed with no note and `NOT_TESTED` are `400`; Passed needs none; recording again with `replaces` is current and the history keeps both; a stale or missing `replaces` is `409 check-changed` | rule | API | decision table | P1 | new | Q3 | AC14 |
| TP-047 | A smoke test claims its note's files, its own route serves and removes them; another company's release or check is `404` | interaction | API | use case | P1 | new | Q3 | AC14, AC2, AC22 |
| TP-048 | Close refused: no smoke test or a failed one → `release-smoke-not-passed`; a must-test issue To test, Not tested, Failed or Ready to re-test, or a story by its task → `release-must-test-unpassed` naming the key; after a person unmarks it, closes | rule | API | decision table | P1 | new | Q3 | AC15, AC12, R2 |
| TP-049 | A verdict or clear after the dialog makes close `409 release-changed`; nothing is closed, moved or audited | rule | API | decision table | P1 | new | Q3 | AC16, R1 |
| TP-050 | Close with one Failed, one Ready to re-test, one Passed, one To test, one Not tested: the first two move (done → in, not done → targeting, a story with its tasks, part cleared), three stay; `carried` lists the two with the verdict they left with | rule | API | decision table | P1 | new | Q3 | AC17, R1 |
| TP-051 | A carried issue in the next cut reads To test with no verdict; failed and carried again it is listed on both closed releases | state | API | state transition 1-switch | P1 | new | Q3 | AC17 |
| TP-052 | A closed release refuses verdict, clear, smoke test, unmark, area write, part move and evidence removal (`release-frozen`), and still reads | state | API | state transition, invalid | P1 | new | Q3 | AC18, R4 |
| TP-053 | Mark, unmark, smoke test and close with both assistants and CI: `403 person-required`; the Member's session is `200` | rule | API | role matrix | P1 | new | Q3 | AC4, R5 |
| TP-054 | No grant, another company, and a release of another project in `also`: every step and the smoke list are `404`, nothing changes | rule | API | role matrix | P1 | new | Q3 | AC22, R6 |
| TP-055 | A carry-over is in the issue's history (`issue.carried_over`); the mark, undo, smoke test and close are each in the audit trail, naming who | data | API | EP | P1 | new | Q3 | AC23 |
| TP-056 | `listReleases` and `getRelease` carry `productionAt`/`By` after the mark, not after the undo, and `closedBy` after the close | data | API | EP | P1 | new | Q3 | AC20 |
| TP-057 | A verdict racing a close either lands before it or gets `422 release-frozen`; the closed release never gains a check | concurrency | API | state transition | P1 | new | Q3 | AC18, R4 |
| TP-058 | Mark in production with the needed issue in no release, open, cut or failed: `409 release-needs-unmet` naming the pair; acknowledged: `200`; needed in production or closed: nothing asked | rule | API | decision table | P1 | new | Q3 | AC19, R2 |
| TP-059 | Close with the needed release only in production: `409`; acknowledged: `200`; a need added after the dialog: `409`, nothing closed | rule | API | decision table | P1 | new | Q3 | AC19, R2 |
| TP-060 | Joint mark and joint close take both and ask nothing of the pair; a refusal of either (smoke, list, state) leaves both; the same release twice is `400` | rule | API | decision table | P1 | new | Q3 | J4, AC19, R1 |
| TP-061 | A failed needed issue asks at the cut and reads behind; carried over, its lower stage speaks for it | rule | API | decision table | P1 | new | Q3 | AC19 |
| TP-062 | `tcms release show` prints each issue's state and verdict | interaction | package | EP | P1 | new | Q5 | AC21 |
| TP-063 | `--passed-keys` and `--failed-keys` (failed and re-test) print comma-separated keys in number order, `-9` before `-10` | rule | package | decision table | P1 | new | Q5 | AC21, AC11 |
| TP-064 | `tcms release area … --start` sends `started` and keeps the area's owner and name | interaction | package | EP | P1 | new | Q5 | AC21, AC10 |
| TP-065 | `tcms issue edit --must-test` and `--no-must-test` send `mustTest`; neither sends nothing about it | interaction | package | EP | P1 | new | Q5 | AC21, AC12 |
| TP-066 | `tcms_read_release` shows states, verdicts and the two key lists | interaction | package | EP | P1 | new | Q5 | AC21 |
| TP-067 | `tcms_write_release` `set-area` takes `started` | interaction | package | EP | P1 | new | Q5 | AC21, AC10 |
| TP-068 | `tcms_write_issue` takes `mustTest` | interaction | package | EP | P1 | new | Q5 | AC21, AC12 |
| TP-069 | The agent context shows a failed verdict | interaction | package | EP | P1 | new | Q5 | AC21, AC7 |
| TP-070 | No tool records a verdict, marks production, records a smoke test or closes | rule | package | negative | P1 | new | Q5 | AC4, AC21, spec "Consumers" |
| TP-071 | Test state: the six rows of §8 and the equal instant (Failed); the status effect's table, refused moves included | rule | unit | decision table | P1 | new | B2 | AC1, AC6, R3, R7 |
| TP-072 | Area state over §8's cases, counts per state, the failed mark's condition | rule | unit | decision table | P1 | new | B3 | AC8, AC10, AC5 |
| TP-073 | Blockers in §8's order, each alone and with a later one; must-test by itself or a listed task; releases locked in ascending id; duplicate ids | rule | unit | decision table | P1 | new | B4 | AC12, AC14, AC15, AC18, R1, R2 |
| TP-074 | Unmet at a cut, at production and at close: every needed stage, failed, in the set or not | rule | unit | decision table | P1 | new | B4 | AC19, R2, R7 |
| TP-075 | Stage of an end with `PRODUCTION`; behind: §8's 25 cells and failed | rule | unit | decision table | P1 | new | B4 | AC19, R7 |
| TP-076 | Carry-over: which states move, in or targeting by each moved issue's own status, tasks with their story, part cleared | rule | unit | decision table | P1 | new | B4 | AC17, R1 |
| TP-077 | `testingSummary` counts per audience, area and owner; drawer states (loading history, saving, upload running, refused save rolled back); filters' empty result; a failed read | rule | web | EP | P2 | new | FE1 | AC1–AC3, AC8, AC9, AC11 |
| TP-078 | `releaseSteps` blockers and unmet needs against §8; dialog loading and failed section; closed by import shows no testing summary; no Production or Close action for a state that forbids it | state | web | decision table | P1 | new | FE2 | AC7, AC13–AC20, R7 |
| TP-079 | CLI and MCP branches: no release, not cut, no verdict, empty key list, refusals as messages | rule | package | EP | P2 | new | T1 | AC21 |
| TP-080 | `release_check` is forced-RLS, leads with `company_id`, refuses a fail with no note, a smoke result `NOT_TESTED` and a smoke row with `checked` | data | schema | convention | P1 | extend | B1 | AC22, AC1, R6 |
| TP-081 | Contract conformance over the three generated copies; none of the ten operations answers `501` | interaction | contract | conformance | P1 | existing | G1 | spec API surface |
| TP-082 | The cut, frozen-list, area and needs acceptance tests, unchanged | state | API | regression | P1 | existing | G1 | AC5, AC19 |
| TP-083 | The whole .NET suite with the folded `Acceptance/Testing/` beside it | interaction | all | regression | P1 | extend | G1 | R1, R2 |
| TP-084 | Frontend build, lint, smoke and full Vitest; packages build, lint, tests, pack | interaction | all | regression | P1 | existing | G1 | plan G1 |
| TP-085 | Branch coverage ≥ 80% over the plan's changed files in each stack | data | all | measurement | P1 | extend | G1 | plan §4 |

The next free id is `TP-086`. Of 85 rows: journey 8, rule 37, state 16, data 9, interaction 12,
concurrency 2, field 1 (1%). Coverage: new 78, extend 4, existing 3.

## 11. Definition of Ready and Definition of Done

**Ready — a Q task starts when**
- [ ] This plan exists (TD1). TD2's cases are read if they have landed; nothing waits for them.
- [ ] Q1–Q3: B1 has landed: the `release_testing` migration is numbered above `V37` and applies, the ten operations answer `501`, `Tcms.IntegrationTests` has a build output. Docker runs for the task that first runs them.
- [ ] Q4, Q5: C1 has landed: the contract, both TypeScript copies and both fixture factories hold the new shapes.
- [ ] The spec holds no `[TBD]` in AC1–AC23 (read 2026-12-22: it holds none).

**Done — G1 checks each line**
- [ ] Every P1 row of §10.3 has a test that ran green, or is named in `Status:` as unverified with the reason.
- [ ] Every AC1–AC23 has at least one passing acceptance test, and §10.2's counts are all present: Q1 25, Q2 6, Q3 20, Q4 10, Q5 9.
- [ ] No acceptance test was skipped, ignored or had an assertion changed after its Q task; a test believed wrong is red with a dated `D<n>`.
- [ ] TP-049, TP-059 and TP-060 ran green: a refused close left every release as it was, with nothing moved or audited.
- [ ] `dotnet build` has no warning, `dotnet format --verify-no-changes` is clean; every test project, the frontend build, lint, smoke and Vitest, and the packages build, lint, tests and `pack:release` are green.
- [ ] Branch coverage ≥ 80% over the plan's changed files, per stack.
- [ ] `grep -rn "Acceptance.043Q" backend` finds nothing.
- [ ] `Status:` names as built but unverified: J1–J4 (fetch doubles only, never against the server), each telemetry signal no test asserts, the double-close and overlapping joint-step races.
- [ ] No open blocker or major defect; each minor is accepted by name in `Status:`.
- [ ] Every row of §12 is answered or carried into DOC1's delivery note.

## 12. Assumptions & open questions

| ID | Question or assumption | Planned on | Rows | Who answers |
|---|---|---|---|---|
| OQ1 | **Blocks B1.** `V28__release_testing.sql` (plan D2, spec) sorts before `V36__release_cut.sql`, which creates `release_area`; DbUp runs in number order, so on a fresh database `V28` alters a table that does not exist yet. `V37` is the highest on the branch | B1 numbers it `V38` (plan D14) | TP-080 | B1; G1 renumbers past `master` |
| OQ2 | The spec says CI gets `403 person-required`; CI holds no `project:contribute` (`V16__two_project_roles.sql`), so a permission check made first answers `forbidden` | #assumption: the spec; B2 and B4 check for a person before the permission | TP-018, TP-053 | B2, B4; spec owner |
| OQ3 | "Someone with no `project:contribute` writes → `403`" has no such person: every human role that sees a project holds it, and without a grant the answer is `404` | #observed | TP-019, TP-054 | spec owner |
| OQ4 | After a clear, what does the next verdict send as `replaces`? | **Resolved by C1:** the `CLEARED` row's id | TP-014, TP-015, TP-001 | — |
| OQ5 | AC4 says CI reads verdicts, but `getReleaseContents`, `listReleases`, `getRelease` and the two history operations are `project:contribute` (CI `403`) | #observed: CI reads them on the issue detail; no test asserts CI on a release read | TP-040 | spec owner |
| OQ6 | AC8's counts per audience and area are in no response: `ReleaseTesting` is the release's total. Plan Q2 words them as API counts | the API gives totals and each row's state, area and audience; grouping is the page's (D6) | TP-036, TP-006, TP-077 | plan owner; Q2 asserts no grouped count |
| OQ7 | A refused pass "says why" (spec), and no response member carries the reason | #assumption: only the kept verdict and unchanged status are asserted | TP-027 | spec owner, B2 |
| OQ8 | Does the list's "failed" include Ready to re-test, and "left" what? | #assumption: none asserted; Q4's data has no re-test | TP-010 | FE2 names it in `As built` |
| OQ9 | A status entered at the very instant of the check | #assumption: Failed ("after" is strict) | TP-071 | B2 |
| OQ10 | Is `ReleaseIssue.mustTest` of a story derived from its tasks? | **Resolved by C1:** no, it is the story's own mark; the reader of `tasks[]` derives | TP-034, TP-003 | — |
| OQ11 | `started: true` with `ownerId: null`, and `started: false` | **Resolved by C1:** the caller becomes owner of an area that had none; absent or `false` leaves the start as it is | TP-035, TP-064 | — |
| OQ12 | Does the smoke-test history list checks discarded by undoing production? | **Resolved by C1:** yes (`listSmokeTests`) | TP-046 | — |
| OQ13 | No test slot for two closes, or two overlapping joint steps, at once | unverified unless B4 adds one | — | B4 |
| OQ14 | A carried issue later taken out of every release: `CarriedIssue.releaseId` is required, so the contract cannot list it, while spec §2 keeps its checks on the closed release | #assumption: it leaves `carried`; no test asserts it | — | B3 names it in `As built` |

## 13. Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | The planned migration number fails on a fresh database | blocker | OQ1; plan D14 and B1's prompt |
| 2 | The harness clock stands still, so re-test and undo-production rows would fail against correct code | major | §8's ageing step and `TimeProvider` line |
| 3 | CI would get `forbidden` where the spec says `person-required` | major | OQ2; TP-018, TP-053 |
| 4 | A test for grouped counts in the API cannot be written | major | OQ6 |
| 5 | A refusal staged on one release only can pass a write-as-you-go joint close | major | §8's position rule, TP-060 |
| 6 | Every AC1–AC23 and J1–J4 traces to a row; each half of a split criterion has one executor; executors are the plan's agents and resolve in the library | — | clean |
| 7 | `detected` rows and cited lines read this session; nothing was built or run | — | gate: none |
