# 051 — Sprint and testing workspace — plan (2026-12-25)

**Goal:** Today (what do I do next), the Board with its story drawer, the Ship room with its proof map and
the focus runner replace Home, the Work board view and the project Overview, on a stack's open release.
Three computed reads are added: Today's ranked list, a release's proof, a release's changes since yesterday.
Spec: `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`.

**Status:** Nothing is built. C1 runs first, then the backend beside the screens.

**Re-cut lean on 2026-12-25, on the owner's word ("implement it directly with subagents"):** TD1, TD2, Q1,
Q2, Q3 and DOC1 are not run, and the owner opted out of the test-design documents. Each implementation
task writes the tests its block names itself, in the file its `Q` task would have written; B1 runs inside
B2's session; FE5 runs in a worktree of its own beside FE1–FE4. Tasks are started as Sonnet subagents by
the session that wrote this plan, on `master`, at most three at once (D1); the blocks below are what each
is pointed at, and its as-built notes come back in its report. G1 still runs the whole set once.

## Prompts — one per task

One session each, in the table's order; each block is complete on its own, and every gate runs locally,
with Docker running for a task that runs a backend Q project. No prompt starts the app, a browser or a
stack: what no test proves is written in `Status:` as built but unverified.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | TD1 | ~105k |
| B1 | `be` | `be-dotnet` | C1 | TD1, TD2, Q3 | ~85k |
| TD1 | `qa` | `qa-test-planner` | none | C1, B1 | ~90k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | B1, Q1, Q3 | ~100k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | TD2, Q3 | ~110k |
| B2 | `be` | `be-dotnet` | Q1, B1 | Q2, Q3, FE1 | ~150k |
| Q2 | `qa` | `qa-api-dotnet` | TD1, B1 | B2, Q3, FE1 | ~100k |
| B3 | `be` | `be-dotnet` | Q2, B2 | FE1, FE2, FE3, FE4, FE5 | ~125k |
| Q3 | `fe` | `fe-react` | TD1, C1 | B1, TD2, Q1, B2, Q2 | ~145k |
| FE1 | `fe` | `fe-react` | Q3, C1 | B2, Q2, B3 | ~140k |
| FE2 | `fe` | `fe-react` | FE1 | B2, B3 | ~150k |
| FE3 | `fe` | `fe-react` | FE2 | B3 | ~145k |
| FE4 | `fe` | `fe-react` | FE3 | B3 | ~115k |
| FE5 | `fe` | `fe-react` | FE4 | B3 | ~130k |
| G1 | `be` | `be-dotnet` | B3, FE5, TD2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

**What runs together.** C1 runs beside TD1. When both have landed, B1, TD2 and Q3 start side by side
(Q3 needs only TD1 and C1). Q1 starts once B1 has landed; when Q1 has landed, B2 starts and Q2 is written
beside it; when Q2 and B2 have landed, B3 starts. FE1 starts once Q3 has landed, beside any backend task;
FE2, FE3, FE4 and FE5 follow one another. Q3 never runs beside an `fe` task and no two `fe` tasks run
together (`tsc -b` compiles the whole tree); no two `be` tasks run together (one solution). TD2 blocks
only G1. G1 waits for B3, FE5 and TD2, then DOC1.

All sixteen prompts are live; none has landed.

---

### C1 — the contract: the three reads (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/051-sprint-and-testing-workspace.md: put the spec's
three reads into the contract and regenerate both TypeScript copies.

Deliverable: `docs/specs/openapi.yaml` carries the spec's `## API surface`: the operations `getToday`,
`getReleaseProof` and `getReleaseChanges` and their schemas. Both TypeScript copies are regenerated, both
fixture factories build the new shapes, and the web app builds.

Read, in this order:
1. CLAUDE.md ("Working agreement": the contract rules).
2. The spec `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`: `## The rules` and
   `## API surface` only.
3. The plan: §2, §3 (your row), task C1, and "Close-out — every task".
4. In `docs/specs/openapi.yaml`: `getNeedsYou` with `NeedsYouItem`, `NeedsYouKind`, `NeedsYouOwner`,
   `HomeActor`; `getReleaseIssueCases` with `ReleaseIssueCases` and `ReleaseCase`; `getReleaseReadiness`;
   `IssueStatusRole`, `IssueReleaseState`, `ReleaseStatus`, `UserRef`. Search by name; do not read the file whole.
5. `frontend/src/test/fixtures.ts` and `packages/client/src/test/fixtures.ts` around `aNeedsYou` /
   `needsYou`, and `frontend/src/api/types.ts` around `NeedsYouItem`, as the pattern.

Build:
- Three paths: `GET /home/today` (tag `work`, query `projectId`), `GET /releases/{releaseId}/proof` and
  `GET /releases/{releaseId}/changes` (tag `tracker`). Each description names its auth and refusals as §2 does.
- Schemas, each with its `required` array (inline objects too); a member the spec marks `?` is required
  and nullable: `TodayKind`, `TodayItem`, `Today`, `ProofState`, `ProofVerdict`, `ProofCase`,
  `ProofIssue`, `ProofTotals`, `ReleaseProof`, `ReleaseChangeKind`, `ReleaseChange`, `ReleaseChanges`.
  `ProofCase.outcome` reuses the enum `ReleaseCase.outcome` has (lift it to a named schema if it is
  inline, without changing `ReleaseCase`'s wire shape). `NeedsYouKind` and `getNeedsYou` do not change.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- Fixtures in both `fixtures.ts`: today, today item, release proof, proof issue, proof case, proof
  totals, release changes, release change (the web's with its `a`/`an` naming); lists default empty,
  `nextUp` null. Type aliases in `frontend/src/api/types.ts`.

Traps:
- `required` does not descend: an inline nested object without its own array generates every property optional.
- A `default:` on a query parameter makes the generator mark it required; state defaults in the description.
- `contractBodies.ts` has a region byte-identical across both copies, pinned by `contractPairing.test.ts`: edit one, edit both.
- `Tcms.ContractGen.Tests` is red from now until B1 regenerates the C# models: do not run it; say so under As built.

Not in C1: server code (B1–B3), screens (FE1–FE5), any CLI or MCP tool (D8).

Gate: own tests —
  (cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)
  (cd frontend && npm ci && npm run build && npx vitest run src/api)
Do not run the unfiltered suites.

Commit: `feat(contract): today, release proof and release changes (051 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — contract models, the stubs and the proof interface (be-dotnet, be)

````
Depends on: C1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B1 of docs/plans/051-sprint-and-testing-workspace.md: regenerate the C# contract
models, let the three new operations answer `501`, and declare the interface Work will read proof through.

Deliverable: `ContractModels.g.cs` is regenerated from the contract; `getToday`, `getReleaseProof` and
`getReleaseChanges` answer `501 not-implemented`; `Tcms.Project/IReleaseProofs.cs` is declared and
registered to a class that throws not-implemented; the solution builds with no warning.

Read, in this order:
1. CLAUDE.md ("Backend", "Tenancy").
2. The plan: §2, §3 (your row), D10, task B1, and "Close-out — every task".
3. `backend/src/Tcms.Server/ContractStubEndpoints.cs`, and in `backend/tests/Tcms.ContractTests` the list
   of operations exempt as stubs.
4. `backend/src/Tcms.Project/IProjectStacks.cs` and where Tracker implements and registers it, as the
   pattern for a foundation interface implemented by a module.
5. `backend/tests/Tcms.ArchitectureTests/ModuleRules.cs`.

Build:
- `cd backend && dotnet run --project tools/Tcms.ContractGen`.
- The three operations join the stub exemptions in `Tcms.ContractTests`, named exactly.
- `Tcms.Project/IReleaseProofs.cs`:
  `Task<IReadOnlyList<OpenReleaseProof>> ForOpenReleasesAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)`,
  with the records `OpenReleaseProof(Guid ProjectId, Guid ReleaseId, string StackName, string Version, DateOnly? TargetDate, IReadOnlyList<IssueProof> Issues)`
  and `IssueProof(string IssueKey, string Title, Guid? AssigneeId, bool Built, ProofStateOf State, int CasesToRun, int CasesFailed, int? EstimatedSec, Guid? OpenRunId, DateTimeOffset? DoneAt, DateTimeOffset? FailedAt, IReadOnlyList<Guid> RanBy)`,
  and the enum `ProofStateOf { NoCases, ToTest, Failing, Proven }`.
- In `Tcms.Tracker`, a class `ReleaseProofs : IReleaseProofs` that throws `NotImplementedException`
  naming plan 051 B2, registered where Tracker registers its other foundation interfaces.

Traps:
- A foundation interface holds no module type: only primitives and the records above.
- No migration, entity or scaffold in this task (§2: nothing is stored).

Not in B1: behaviour (B2, B3).

Gate: own tests —
  cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.ContractGen.Tests
  dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"
  dotnet test tests/Tcms.ContractTests
  dotnet test tests/Tcms.ArchitectureTests
Do not run the unfiltered suite.

Commit: `feat(be): contract models, stubs and IReleaseProofs (051 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: none
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/051-sprint-and-testing-workspace.md: write the test
plan for the sprint and testing workspace.

Deliverable: `docs/test-plans/051-sprint-and-testing-workspace.md` has a `TP-` scenario for each of
AC1–AC27 of `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`, each bound to its executor
(the proof and changes criteria to Q1, Today's API criteria to Q2, the screens and journeys J1–J5 to Q3,
the three rule tables to the unit tests of B2 and B3), the harness looked up from the repo, and a
Definition of Ready and of Done.

Read, in this order:
1. CLAUDE.md ("Test-harness rules the suites enforce").
2. The spec: `## The rules`, `## Acceptance criteria`, `## Experience` (journeys and screens),
   `## API surface`.
3. The plan: the header's "Test design", §2, §3, D2, D6, tasks Q1, Q2, Q3, and "Close-out — every task".
4. `docs/test-plans/049-what-happened.md` as the shape, and `docs/specs/parallel-work-rules.md`,
   "Tests one task ahead of the code".
5. The harness: `backend/tests/Tcms.IntegrationTests/Acceptance/Home/` and `…/CaseMapping/` (file names
   and one arranger each), `frontend/src/features/dashboard/HomeJourneys.test.tsx` (the first 80 lines).

Write:
- One scenario per criterion at least. Every row of the three rule tables (proof state, release verdict,
  tiers) and each of the seven change kinds gets its own row, each rule row with its listed and
  left-out case.
- A scenario bound to Q1, Q2 or Q3 names its file: Q1 `ReleaseProofTests.cs`, `ReleaseChangesTests.cs`;
  Q2 `TodayTests.cs`; Q3 the five files of plan §3.
- AC26's 390 px half and the likeness to the design reference are listed as not automatable here (D6).

Traps:
- Bind no scenario to a browser, a manual walk or a tool this repo does not have.
- A verdict (after the cut) is not a case result: scenarios for proof use executions of linked cases.

Not in TD1: cases (TD2) and tests.

Gate: none — a document; your own review (every criterion traced, every executor resolves) is the check.

Commit: `docs(test-plans): sprint and testing workspace (051 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/051-sprint-and-testing-workspace.md: write the
test cases for the sprint and testing workspace.

Deliverable: `docs/test-cases/051-sprint-and-testing-workspace.md` holds a journey case for J1–J5 and a
case for each of AC1–AC27, with worked examples for the proof states, the release verdict, the three
figures sharing one total, the tier order with target dates, and the previous working day on each day of
the week, each citing its `<spec> AC<k>` and its `TP-` row.

Read, in this order:
1. The spec `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`: `## The rules`,
   `## Acceptance criteria`, `## Experience` (journeys).
2. `docs/test-plans/051-sprint-and-testing-workspace.md` (TD1's).
3. The plan: §2, task TD2, and "Close-out — every task".
4. `docs/test-cases/049-what-happened.md`, its first case and one worked-number block, as the shape.

Write:
- Worked examples with literal inputs and expected values, one row per table row, branch and boundary:
  a story with cases passed before its last change (`STALE`) is to test, not proven; a release where every
  story has no case is not tested; Monday's "since yesterday" starts on Friday.
- Dates start at the integration harness clock, 2026-12-16 09:00 UTC, so Q1 and Q2 can copy them.

Traps:
- Expected values are literals in the cases; never a formula a test would re-implement.

Not in TD2: automation.

Gate: none — a document; your own review is the check.

Commit: `docs(test-cases): sprint and testing workspace (051 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests: proof and changes (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q1 of docs/plans/051-sprint-and-testing-workspace.md: write the acceptance
tests for a release's proof and its changes, before the code exists.

Deliverable: `backend/tests/Tcms.Acceptance.051Q1/` (a temporary project) holds `ReleaseProofTests.cs`
and `ReleaseChangesTests.cs` in the namespace `Tcms.IntegrationTests.Acceptance.Workspace`: the four
proof states, the three verdicts, the totals, the ordering, an open, a cut and a closed release, and the
seven change kinds with the window's start on a Monday and a midweek day, covering AC8, AC9, AC17–AC20,
AC22 and AC27 for these two reads, each test citing its `AC<k>` and `TP-` id. They build and list; none
is run and none asserts `501`.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Test-harness rules the suites enforce").
2. `docs/specs/parallel-work-rules.md`, "Tests one task ahead of the code".
3. The spec: `## The rules` (Proof, Changes since yesterday), `## API surface` (`getReleaseProof`,
   `getReleaseChanges`, the schemas).
4. `docs/test-plans/051-sprint-and-testing-workspace.md`: the rows bound to Q1; the matching cases of
   `docs/test-cases/051-sprint-and-testing-workspace.md` if it has landed.
5. The plan: §2, task Q1, and "Close-out — every task".
6. `backend/tests/Tcms.IntegrationTests/Acceptance/CaseMapping/` (how a linked case gets a result for a
   release's version and stack, and how an issue is moved to done) and `…/Acceptance/Home/ActivityTests.cs`
   (the harness clock and a read with a token).

Build:
- The project as parallel-work-rules says: it references `../Tcms.IntegrationTests/Tcms.IntegrationTests.csproj`,
  holds one `QSuiteSetup` (`[SetUpFixture]` calling `new SuiteSetup().StartAsync()` and `StopAsync()`),
  keeps its helpers inside the project named `Proof…`, stays out of `Tcms.slnx`, writes nothing under `Harness/`.
- Arrange through the public API. Each proof state: a case listed and a case left out. `STALE`: a case
  passed, the issue moved out of done and back, then read.
- Expected values are the literals of TD2's cases, or of the spec's tables where TD2 has not landed.

Traps:
- If the harness has no build output yet, build `tests/Tcms.IntegrationTests` once; never `Tcms.slnx`.
- A test asserts behaviour a stub cannot give: never `501`.
- Results match a release by version text and stack name; a run with no stack counts only when one
  release in the project has that version. Give every run its stack.

Not in Q1: Today (Q2), rule-table unit tests (B2), running anything.

Gate: own tests —
  cd backend && dotnet build tests/Tcms.Acceptance.051Q1 --no-dependencies
  dotnet test tests/Tcms.Acceptance.051Q1 --no-build --list-tests
The list shows a test per state, verdict and kind. It runs none.

Commit: `test(acceptance): release proof and changes (051 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — the release's proof and its changes (be-dotnet, be)

````
Depends on: Q1, B1
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B2 of docs/plans/051-sprint-and-testing-workspace.md: build the two release
reads in `Tcms.Tracker`, and the proof interface Work reads.

Deliverable: `GET /releases/{releaseId}/proof` and `GET /releases/{releaseId}/changes` answer as the spec's
`## The rules` and `## API surface` say, for open, cut and closed releases; `ReleaseProofs` implements
`IReleaseProofs`; Q1's tests in `Tcms.Acceptance.051Q1` pass, and `ProofRulesTests` and `WorkingDaysTests`
cover every row of the proof-state and verdict tables and every day of the week.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend").
2. The spec: `## Architecture`, `## The rules` (Proof, Changes since yesterday), `## API surface`.
3. The plan: §1, §2, §3 (your row), D3, D4, D10, task B2, and "Close-out — every task".
4. In `backend/src/Tcms.Tracker/Releases/`: `Cases/CaseResultRules.cs`, `Cases/ReleaseCaseReader.cs`,
   `Cases/ReleaseCaseService.cs` (the `OPEN` refusal and `openRun`), `CountedSet.cs`,
   `ReadinessService.cs` and `ReadinessEndpoints.cs` (the pattern for a release read), `ReleaseFacts.cs`.
5. `backend/src/Tcms.Work/Home/ActivityFacts.cs` and `ActorRules.cs` (how an `audit_event` row becomes a
   `HomeActor`), and the audit action names for release membership and blocking (grep `"issue.release_`,
   `"issue.blocked`).
6. `backend/tests/Tcms.Acceptance.051Q1/` (the tests you turn green).

Build, in `backend/src/Tcms.Tracker/Releases/`:
- `Proof/ProofRules.cs` (pure): the state of an issue from its cases' outcomes and whether it is built;
  the verdict and `ProofTotals` of a release. Unit tests `tests/Tcms.Tracker.UnitTests/Releases/ProofRulesTests.cs`,
  one row per table row, plus: no counted issue, every issue without a case, a blocked issue alone.
- `Proof/ReleaseProofService.cs`: the counted issues (`CountedSet`), their cases through the reader plan
  047 built, now for an `OPEN` release as well, `openRun` per issue, the ordering of the spec.
  `getReleaseIssueCases` keeps refusing an open release.
- `Proof/ReleaseProofs.cs`: `IReleaseProofs` over the open releases of the given projects, from the same
  service, replacing B1's not-implemented class.
- `Changes/WorkingDays.cs` (pure) with `tests/Tcms.Tracker.UnitTests/Releases/WorkingDaysTests.cs`, a
  test per weekday; `Changes/ReleaseChangesService.cs` reading `audit_event` and the executions.
- `Proof/ReleaseProofEndpoints.cs` mapping both routes, `project:read`, a telemetry span each
  (`tracker.release.proof`, `tracker.release.changes`); remove both from the stub exemptions.

Traps:
- One query per release for the cases, not one per issue: a release can hold hundreds of issues.
- The clock is injected (`TimeProvider`); the tests run at 2026-12-16 09:00 UTC.
- A wrong company context throws before SQL; a release of a project the caller cannot read is `404`, not `403`.
- No migration is planned (D4). If a read needs an index, `ls backend/db/migrations` first, add the next
  free number, and record a dated `D<n>`.

Not in B2: Today (B3), screens.

Gate: own tests —
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~ProofRules|FullyQualifiedName~WorkingDays"
  dotnet test tests/Tcms.Acceptance.051Q1
  dotnet test tests/Tcms.ContractTests
  dotnet test tests/Tcms.ArchitectureTests
Docker must be running. Do not run the unfiltered suite.

Commit: `feat(tracker): a release's proof and its changes since yesterday (051 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q2 — API acceptance tests: Today (qa-api-dotnet, qa)

````
Depends on: TD1, B1
Agent: qa-api-dotnet · Stack: qa

You are `qa-api-dotnet`. Task Q2 of docs/plans/051-sprint-and-testing-workspace.md: write the acceptance
tests for Today's read, before the code exists.

Deliverable: `backend/tests/Tcms.Acceptance.051Q2/` (a temporary project) holds `TodayTests.cs` in the
namespace `Tcms.IntegrationTests.Acceptance.Workspace`: the two new kinds with whom each waits on, next up
and its fallback, the order by tier, target date and age, the two lists and their totals, an item gone
once its cause is, the project filter, and what a caller without `project:read` gets, covering AC2–AC6
and AC27 for `getToday`, each test citing its `AC<k>` and `TP-` id. They build and list; none is run and
none asserts `501`.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Test-harness rules the suites enforce").
2. `docs/specs/parallel-work-rules.md`, "Tests one task ahead of the code".
3. The spec: `## The rules` (Proof, Today), `## API surface` (`getToday`, `Today`, `TodayItem`).
4. `docs/test-plans/051-sprint-and-testing-workspace.md`: the rows bound to Q2; the matching cases of
   `docs/test-cases/051-sprint-and-testing-workspace.md` if it has landed.
5. The plan: §2, task Q2, and "Close-out — every task".
6. `backend/tests/Tcms.IntegrationTests/Acceptance/Home/NeedsYouReleaseTests.cs` (arranging a waiting
   item and reading as a second person) and `…/Acceptance/CaseMapping/` (a linked case with a result).

Build:
- The project as parallel-work-rules says (the same shape as `Tcms.Acceptance.051Q1` if it exists): the
  harness reference, one `QSuiteSetup`, helpers inside the project named `Today…`, out of `Tcms.slnx`.
- `CASES_TO_RUN`: listed for the person who ran a case of it for this release, open to anyone when
  nobody did, absent for a third person. `CASES_FAILED`: the assignee's; open to anyone unassigned.
- Order: one item per tier arranged oldest in the lowest tier, so tier and age disagree; two releases
  with target dates that disagree with age; a release with no date last.

Traps:
- Do not share helpers with `Tcms.Acceptance.051Q1` by reference: each Q project is its own compile unit.
- Never assert `501`; never assert `getNeedsYou` changed: it does not.

Not in Q2: proof and changes (Q1), the tier table's unit tests (B3), running anything.

Gate: own tests —
  cd backend && dotnet build tests/Tcms.Acceptance.051Q2 --no-dependencies
  dotnet test tests/Tcms.Acceptance.051Q2 --no-build --list-tests
It runs none.

Commit: `test(acceptance): today (051 Q2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — Today's read (be-dotnet, be)

````
Depends on: Q2, B2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task B3 of docs/plans/051-sprint-and-testing-workspace.md: build `GET /home/today`
in `Tcms.Work`.

Deliverable: `GET /home/today` answers as the spec's `## The rules → Today` and `## API surface` say; Q2's
tests in `Tcms.Acceptance.051Q2` pass, and `TodayRulesTests` covers every kind's tier, the order and next up.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend").
2. The spec: `## The rules` (Today), `## API surface` (`getToday`, `Today`, `TodayItem`).
3. The plan: §2, §3 (your row), task B3 and B2's "As built", and "Close-out — every task".
4. `backend/src/Tcms.Work/Home/`: `HomeEndpoints.cs`, `NeedsYouService.cs`, `HomeRules.cs`
   (`OwnerOf`, `Listed`), `NeedsYouRows.cs`; `backend/src/Tcms.Work/ProjectScope.cs`.
5. `backend/src/Tcms.Project/IReleaseProofs.cs`.
6. `backend/tests/Tcms.Acceptance.051Q2/` (the tests you turn green).

Build, in `backend/src/Tcms.Work/Home/`:
- `TodayRules.cs` (pure): the tier of each of the twenty kinds as a table; the comparison (tier, target
  date with none last, `since`, then `HomeRules`' tie-breakers); next up with its fallback; the caps of 50
  with totals. Unit tests `tests/Tcms.Work.UnitTests/Home/TodayRulesTests.cs`: a row per kind, each
  comparison step, both fallbacks, the cap.
- `TodayService.cs`: the needs-you items (every one, not the capped 200) with their release's stack,
  version and target date; the two new kinds from `IReleaseProofs` over the projects of `ProjectScope`,
  owner by `HomeRules.OwnerOf`; then `TodayRules`.
- The route in `HomeEndpoints.cs`, a span `work.home.today`; remove `getToday` from the stub exemptions.

Traps:
- `Tcms.Work` may not reference `Tcms.Tracker`: proof comes only through `IReleaseProofs`.
- `getNeedsYou` keeps its order, its cap and its eighteen kinds.
- An unknown `projectId` is `ProblemResults.NoSuchProject()`, as the other home reads answer.

Not in B3: screens.

Gate: own tests —
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  dotnet test tests/Tcms.Work.UnitTests --filter "FullyQualifiedName~TodayRules"
  dotnet test tests/Tcms.Acceptance.051Q2
  dotnet test tests/Tcms.ContractTests
  dotnet test tests/Tcms.ArchitectureTests
Docker must be running. Do not run the unfiltered suite.

Commit: `feat(work): today, the ranked list with one next up (051 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q3 — web journey tests: the five screens (fe-react, fe)

````
Depends on: TD1, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task Q3 of docs/plans/051-sprint-and-testing-workspace.md: write the web acceptance
tests for the workspace, before the screens exist.

Deliverable: five Vitest + RTL test files, one per frontend task, each test citing its `AC<k>` or `J<n>`
and its `TP-` id, driving the app through its router with contract-checked fetch doubles:
`frontend/src/features/today/TodayJourneys.test.tsx` (AC1–AC7, J4),
`frontend/src/features/board/SprintBoardJourneys.test.tsx` (AC8–AC13, J2 up to the run being started),
`frontend/src/features/shiproom/ShipRoomJourneys.test.tsx` (AC17–AC22, AC25, J3),
`frontend/src/app/WorkspaceNavJourneys.test.tsx` (AC23, AC24, J5) and
`frontend/src/features/runs/RunnerJourneys.test.tsx` (AC14–AC16, J1 and J2 to their end).
Each file also holds, for its screens, AC26's loading, failed and empty states and keyboard reach.
They compile (`tsc -b`, lint) and list; none is run and none asserts a placeholder.

Read, in this order:
1. CLAUDE.md ("Test-harness rules the suites enforce", "Frontend").
2. The spec: `## Acceptance criteria`, `## Experience` (journeys, screens with their routes and test
   ids, the matrix), `## API surface` (the three response shapes).
3. `docs/test-plans/051-sprint-and-testing-workspace.md`: the rows bound to Q3; the matching cases of
   `docs/test-cases/051-sprint-and-testing-workspace.md` if it has landed.
4. The plan: §2, §3, D2, D7, task Q3, and "Close-out — every task".
5. `frontend/src/features/dashboard/HomeJourneys.test.tsx` (the router render, the path-keyed doubles),
   `frontend/src/test/fixtures.ts` (the shapes C1 added), `frontend/src/test/renderFailures.ts`.

Build:
- Drive the screens through `<AppRouter/>` at the spec's routes and bind only to its test ids, roles and
  the wording of `## Experience`; import no file an FE task creates, so every file compiles now.
- Path-keyed mock arms are anchored (`/^\/releases\/[^/]+\/proof$/`), so a sub-resource is not caught by a prefix.
- A header comment in each file lists the names and links its FE task must match.
- A test that needs two FE tasks built (J1 and J2 end in the runner) lives in the file of the later task.

Traps:
- Never build your own `QueryClient`; a test that drives a failed read calls `drivingAFailedRead()` and says why.
- A redirect test asserts the address and a test id of the landing screen, never a placeholder text.
- You run beside backend tasks, never beside an FE task: `tsc -b` compiles the whole tree.
- jsdom has no layout: do not assert widths or positions (D6).

Not in Q3: component tests (FE1–FE5), the server, running anything.

Gate: own tests —
  (cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/today/TodayJourneys.test.tsx src/features/board/SprintBoardJourneys.test.tsx src/features/shiproom/ShipRoomJourneys.test.tsx src/app/WorkspaceNavJourneys.test.tsx src/features/runs/RunnerJourneys.test.tsx)
It runs none.

Commit: `test(web): workspace journeys, written ahead (051 Q3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — Today and Activity (fe-react, fe)

````
Depends on: Q3, C1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/051-sprint-and-testing-workspace.md: build Today and move the
rest of Home to Activity.

Deliverable: `/` and `/projects/:projectId/today` show Today (spec S1) from `GET /home/today`, with the
sprint pulse on the project route; `/activity` shows Home's Digest, In progress, Done and AI share (S2);
`HomePage` is gone; the launcher's You group reads Today, Activity, My work, Projects; the tests of
`src/features/today/TodayJourneys.test.tsx` pass, and FE1's component tests cover each region's four states.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules the suites enforce").
2. The spec: `## Experience` → Builds on, Navigation, S1, S2, Cross-cutting; `## The rules → Today`;
   `## Defaults taken`.
3. The design reference `docs/prototypes/sprint-and-testing/combined/Main.html` and `TodayPhone.html`:
   layout, hierarchy and wording; the tokens and components are the app's.
4. The plan: §2, §3 (your row), D6, D7, task FE1, and "Close-out — every task".
5. `frontend/src/features/dashboard/`: `HomePage.tsx`, `NeedsYouRegion.tsx`, `homeLinks.ts`,
   `HomeRegion.tsx`; `frontend/src/api/queries/home.ts` and `keys.ts`; `frontend/src/app/nav.ts` (the
   `you` zone), `router.tsx` around `path="/"`, `routeMeta.ts`; `frontend/src/features/releases/useRunCases.ts`.
6. `src/features/today/TodayJourneys.test.tsx`: its header first.

Build:
- `api/queries/today.ts` (`useToday(projectId)`, wrong shape is a failure) and `useReleaseProof(releaseId)`
  in `api/queries/releases.ts`, with keys in `keys.ts` and exports in the barrel; labels for `TodayKind`
  and `ProofState` in `lib/labels.ts`.
- `features/today/`: `TodayPage.tsx`, `NextUpCard.tsx`, `TodayList.tsx`, `SprintPulse.tsx`, `todayLinks.ts`
  (each kind's sentence, action and address; the eighteen old kinds reuse `homeLinks.ts`), each with its
  test. Start testing on a `CASES_TO_RUN` item creates or continues the run through `useRunCases` and
  opens its first case without a result at the execution route with `?mode=focus&from=<this address>`.
- `features/dashboard/ActivityPage.tsx` holding the four regions and both filters; delete `HomePage.tsx`
  and `NeedsYouRegion.tsx` with their tests, moving what still holds into `ActivityPage.test.tsx`.
- Routes `/`, `/activity`, `/projects/:projectId/today` with their `routeMeta` entries; the `you` zone of `nav.ts`.

Traps:
- Styling is Tailwind utilities on the app's tokens (`index.css`); no inline styles copied from the
  reference, no `sx`, no second stylesheet. Text uses `ink`, `ink-2`, `ink-3`; a result is never colour alone.
- Every region goes through `DataRegion`; server state only in TanStack Query; filter state in the URL.
- Older tests that pin Home (`features/dashboard/HomeJourneys.test.tsx`, `app/AppShell.test.tsx`'s
  launcher labels, `app/routeMeta.test.ts`) are updated to what the spec now says, never deleted
  without an assertion that replaces them; name each in `As built` (D7).
- `/projects/:projectId` still opens Overview after this task; FE3 redirects it.

Not in FE1: the Today tab in the project tab bar and its count (FE4), the Board (FE2), the Ship room
(FE3), the runner's look (FE5).

Gate: own tests —
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/today src/features/dashboard src/api/queries src/app/AppShell.test.tsx src/app/routeMeta.test.ts src/app/moduleTagging.test.ts)
Do not run the unfiltered suite.

Commit: `feat(web): Today is the landing page; Home's history moves to Activity (051 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — the Board and the story drawer (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/051-sprint-and-testing-workspace.md: give the board its own
page with the sprint strip, the test mark on cards and the story drawer.

Deliverable: `/projects/:projectId/board` shows the Board (spec S3) with the stack picker, the sprint
strip, the five chips and a proof mark on each story card; opening a card opens the story drawer (S4)
from `?issue=`; `/projects/:projectId/work?view=board` redirects there; Work no longer offers a Board
view; the tests of `src/features/board/SprintBoardJourneys.test.tsx` pass, and FE2's component tests
cover the strip, the mark, the chips and each drawer tab's states.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules the suites enforce").
2. The spec: `## Experience` → S3, S4, J2, Cross-cutting; `## The rules → Proof`; `## Engineering calls`.
3. The design reference `docs/prototypes/sprint-and-testing/combined/Board.html` and `BoardTest.html`.
4. The plan: §2, §3 (your row), D6, D7, task FE2 and FE1's "As built", and "Close-out — every task".
5. `frontend/src/features/tracker/WorkTablePage.tsx` (the view list, `BoardPicker`, the strip),
   `features/board/ProjectBoardView.tsx`, `BoardCardFace.tsx`, `useWorkFilter.ts`, `CutButton.tsx`;
   `features/tracker/LinkedCasesPanel.tsx`, `IssueDescriptionPanel.tsx`, `CommentFeed.tsx`,
   `PullRequestsPanel.tsx`; `features/releases/useRunCases.ts`; `components/ui/dialog.tsx`.
6. `src/features/board/SprintBoardJourneys.test.tsx`: its header first.

Build:
- `features/board/SprintBoardPage.tsx`: the page frame mounting the existing `ProjectBoardView`, the
  board picker, `?stack=` and `?show=` in the URL; `SprintStrip.tsx`; `ProofMark.tsx` on the card face,
  from `useReleaseProof` per open release in view, joined by issue key; `boardChips.ts` (the five filters
  as pure functions with counts).
- `components/ui/sheet.tsx` on the dialog primitive; `features/board/StoryDrawer.tsx` with
  `StoryTests.tsx` (cases, **Run the n to test**, **Continue**, **Run again**, the refusal with **Run
  anyway**, link and suggest as `LinkedCasesPanel` offers them), `StoryDetails.tsx`, `StoryActivity.tsx`.
  A run opens the runner with `?mode=focus&from=<the board address with ?issue=>`.
- Route and `routeMeta` for the Board; the redirect from `?view=board`, keeping `?board=`; the Board
  view leaves `WorkTablePage`'s list; a `Board` entry in the project zone of `nav.ts`, after Work for now.

Traps:
- Do not rewrite moves, keyboard handling, blocking or the cut button: mount what exists (AC13).
- A card on the refinement board still links to the issue page.
- The mark is absent while proof is loading or failed; it never shows a wrong state.
- Four journey files of earlier plans reach the board through `/work?view=board`
  (`releases/CutJourneys`, `releases/TestingJourneys`, `tracker/RefinementJourneys`,
  `tracker/NeedsJourneys`) and `tracker/WorkTablePage.test.tsx` pins the Board view: update each to the
  new address or the redirect, keeping its assertions; name each in `As built` (D7).
- Over budget, the split is inside this stack: the drawer's Details and Activity tabs become FE2b.

Not in FE2: the final tab order and Work's rename to Plan (FE4), the Ship room (FE3), the runner (FE5).

Gate: own tests —
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/board src/components/ui src/features/tracker/WorkTablePage.test.tsx src/features/releases/CutJourneys.test.tsx src/features/releases/TestingJourneys.test.tsx src/features/tracker/RefinementJourneys.test.tsx src/features/tracker/NeedsJourneys.test.tsx src/app/routeMeta.test.ts)
Do not run the unfiltered suite.

Commit: `feat(web): the Board with its sprint strip, test marks and story drawer (051 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE3 — the Ship room, the proof map and Overview's move (fe-react, fe)

````
Depends on: FE2
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE3 of docs/plans/051-sprint-and-testing-workspace.md: build the Ship room and
its proof map, and retire the project Overview.

Deliverable: `/projects/:projectId/ship-room` shows the Ship room (spec S6) and `…/ship-room/proof` the
proof map (S7) with its list view; `/projects/:projectId` redirects to the project's Today; Analytics
shows Epics, Unscheduled backlog, Budget burn, Test health and Test repository; `ProjectOverviewPage` is
gone; the tests of `src/features/shiproom/ShipRoomJourneys.test.tsx` pass, and FE3's component tests
cover each region's states and the obstacle order.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Frontend", "Working agreement": two contradictory percentages on one screen).
2. The spec: `## Experience` → S6, S7, Analytics — changed, J3, Cross-cutting; `## The rules` (Proof,
   Changes since yesterday); `## Defaults taken`; `## Engineering calls`.
3. The design reference `docs/prototypes/sprint-and-testing/combined/ShipRoom.html` and `Proof.html`.
4. The plan: §2, §3 (your row), D6, D7, task FE3 and FE2's "As built", and "Close-out — every task".
5. `frontend/src/features/projects/ProjectOverviewPage.tsx` (the panels that move, by their test ids),
   `features/dashboard/DashboardPage.tsx` (`DashboardBody`), `features/analytics/AnalyticsPage.tsx`,
   `features/board/CutButton.tsx`, `api/queries/releases.ts` (`useOpenReleases`), `stacks.ts`, `home.ts`
   (`useHomeActivity` for the cut releases).
6. `src/features/shiproom/ShipRoomJourneys.test.tsx`: its header first.

Build:
- `useReleaseChanges(releaseId)` in `api/queries/releases.ts`; labels for `ReleaseChangeKind` and
  `ProofVerdict` in `lib/labels.ts`.
- `features/shiproom/`: `ShipRoomPage.tsx`, `VerdictHero.tsx`, `obstacles.ts` (pure: the five obstacles
  from `ProofTotals`, biggest first, zero left out, each with its address), `StageTiles.tsx`,
  `ChangesList.tsx`, `InTesting.tsx`, `ProofMapPage.tsx`, `ProofGrid.tsx`, `ProofList.tsx`,
  `SelectedCase.tsx`, each with its test. Built, Proven and Unblocked all divide by `totals.issues`.
- Move the five panels into `features/analytics/` as files of their own, mounted by `AnalyticsPage`,
  test ids kept; delete `ProjectOverviewPage.tsx`, its tiles and its open-releases panel.
- Routes and `routeMeta` for both screens; `/projects/:projectId` becomes a redirect; a `Ship room`
  entry in `nav.ts`, and Overview leaves it.

Traps:
- Each mark in the proof map is a button named with the case and its result; the result is never colour alone.
- The verdict comes from the proof read, not from `useReadiness`.
- `app/moduleSurfaces.test.tsx` and `features/modules/ModulesJourneys.test.tsx` open `/projects/p1` for
  `ProjectOverview.*` ids, and `projects/ProjectOverviewPage.test.tsx` and `dashboard/TileLabels.test.tsx`
  pin Overview: move their assertions to Analytics where the panel moved, drop only what the spec
  drops (the tiles, the open-releases panel); name each in `As built` (D7).
- The budget panel shows only with the billing module on, as before.

Not in FE3: the final tab order (FE4), the runner (FE5).

Gate: own tests —
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/shiproom src/features/analytics src/features/projects src/features/dashboard src/app/moduleSurfaces.test.tsx src/features/modules/ModulesJourneys.test.tsx src/app/routeMeta.test.ts)
Do not run the unfiltered suite.

Commit: `feat(web): the Ship room and its proof map; Overview's panels move to Analytics (051 FE3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE4 — the project tab bar (fe-react, fe)

````
Depends on: FE3
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE4 of docs/plans/051-sprint-and-testing-workspace.md: give the project its new
tab bar, on a desktop and on a phone.

Deliverable: a project's tabs read Today (with the count of what waits on the reader there), Board, Ship
room, a divider, Test cases, Releases and More; More holds Plan, Test plans, Test runs, Documents, AI
work, Analytics, Test reports, Team and Settings; below 600 px the three main tabs and More are a bar
fixed at the bottom; Work is titled Plan; the tests of `src/app/WorkspaceNavJourneys.test.tsx` pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Frontend").
2. The spec: `## Experience` → Navigation, J5, Work — changed; AC23, AC24.
3. The design reference: the top bar of `docs/prototypes/sprint-and-testing/combined/Main.html` and the
   bottom bar of `TodayPhone.html`.
4. The plan: §2, §3 (your row), D7, task FE4 and FE3's "As built", and "Close-out — every task".
5. `frontend/src/app/nav.ts` (the project zone, `placement`), `ProjectTabs.tsx`, `shellNav.ts`,
   `places.ts`, `TopBar.tsx`, `AppShell.tsx`, `breakpoints.ts`, `routeMeta.ts` (the Work trail).
6. `src/app/WorkspaceNavJourneys.test.tsx`: its header first.

Build:
- `nav.ts`: the project zone in the new order; a `primary` mark on the three first tabs replacing the
  hardcoded `'Work'` of `ProjectTabs.tsx`; Work becomes `Plan` (same route), placement `more`.
- `ProjectTabs.tsx`: the divider, the three primary tabs never folding, the count on Today from `useToday`.
- `app/BottomTabs.tsx`: the bar below `sm`, with More opening the same menu; `AppShell` leaves room for it.
- `routeMeta.ts`: the Work trail reads Plan; `PageHeader` of the Work screen reads Plan.

Traps:
- `navTestId` derives ids from labels: `Nav.Link.Today`, `Nav.Link.Board`, `Nav.Link.Shiproom`, `Nav.Link.Plan`.
- `places.ts` is generated from `nav.ts`: the palette must still find Test plans, Test runs and Documents by name.
- `app/AppShell.test.tsx` pins the tab order, `Work` first and Documents in the strip;
  `app/routeMeta.test.ts` pins the `Work` trail; `app/moduleSurfaces.test.tsx` and
  `features/modules/ModulesJourneys.test.tsx` pin More's entries: update each to the spec, keeping what
  they prove (module gates, AI work under More); name each in `As built` (D7).
- The count never blocks the bar: no number while it loads or fails.

Not in FE4: any screen's content.

Gate: own tests —
  (cd frontend && npm run build && npm run lint && npx vitest run src/app src/features/modules/ModulesJourneys.test.tsx src/features/tracker/WorkTablePage.test.tsx)
Do not run the unfiltered suite.

Commit: `feat(web): Today, Board and Ship room lead the project tabs; a bottom bar on phones (051 FE4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE5 — the focus runner (fe-react, fe)

````
Depends on: FE4
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE5 of docs/plans/051-sprint-and-testing-workspace.md: redraw the execution
page's focus mode as the focus runner.

Deliverable: the execution route opens in focus mode by default, with no top bar (spec S5): the back
link, the position, the case, its steps, the four results and This run; recording a result opens the
next case without one, and after the last returns to `?from=`, or to the run page without it; below
600 px the results are fixed at the bottom; split and grid stay on the mode switch; the tests of
`src/features/runs/RunnerJourneys.test.tsx` pass.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. Yours is their first run, so a test that never reaches your code (a compile error, a fixture that does not start, a path or a setup call the contract does not have) has a wiring defect: repair that and nothing else, and name the test and the repair in `As built`. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Read, in this order:
1. CLAUDE.md ("Frontend").
2. The spec: `## Experience` → S5, J1, J2; AC14–AC16; `## Engineering calls` (the route-level flag).
3. The design reference `docs/prototypes/sprint-and-testing/combined/Runner.html` and `RunnerPhone.html`.
4. The plan: §2, §3 (your row), D6, D7, task FE5 and FE1's and FE2's "As built" (who sends `?from=`),
   and "Close-out — every task".
5. `frontend/src/features/runs/`: `ExecutionPage.tsx` (the focus branch, `moveBy`, what a recorded
   verdict does), `executionMode.ts`, `executionKeys.ts`, `queueOrder.ts`, `ExecutionQueue.tsx`;
   `frontend/src/app/AppShell.tsx`, `router.tsx` around the execution route, `components/PageStrip.tsx`.
6. `src/features/runs/RunnerJourneys.test.tsx`: its header first.

Build:
- `features/runs/FocusRunner.tsx` and `RunQueue.tsx`, mounted by `ExecutionPage` in focus mode and reusing
  its reads, writes, evidence, defect and blocked flows; `nextWithoutResult` in `queueOrder.ts` (pure,
  tested); `executionMode.ts` defaults to `focus`.
- A route-level flag the shell reads to hide the top bar and the bottom tabs for this route in focus mode.
- `from` is accepted only when it is an address inside this app (starts with `/`, not `//`).

Traps:
- Unsaved work still refuses a move, as `moveBy` does today.
- Blocked still opens its checklist and a first Failed still asks for a description.
- `features/runs/ExecutionPage.test.tsx` pins the split default and the move to the run page after a
  verdict: update to the spec, keeping its coverage of split and grid; name the changes in `As built` (D7).
- `PageStrip` is `sticky top-12` and assumes the bar: the runner does not use it.

Not in FE5: anything outside `features/runs` and the shell flag.

Gate: own tests —
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/runs src/app/AppShell.test.tsx)
Do not run the unfiltered suite.

Commit: `feat(web): the focus runner, one case on the screen (051 FE5)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once (be-dotnet, be)

````
Depends on: B3, FE5, TD2
Agent: be-dotnet · Stack: be

You are `be-dotnet`. Task G1 of docs/plans/051-sprint-and-testing-workspace.md: fold the acceptance
projects in, run everything this plan wrote together for the first time, and fix what it finds.

Deliverable: `Tcms.Acceptance.051Q1` and `…Q2` are folded into
`backend/tests/Tcms.IntegrationTests/Acceptance/Workspace/`; locally these are green: the .NET solution's
build with warnings as errors and every test project, the frontend build, lint, smoke suite and full
Vitest run, the packages build, lint and tests; branch coverage is at least 80% over the plan's changed
files in .NET and in the web app; TD1's Definition of Done is checked line by line; `Status:` records
what is built but unverified.

Read, in this order:
1. CLAUDE.md ("Commands", "Run the gates locally").
2. The plan: the header, §3, §4, every task's "As built", `## Decisions`, task G1, and "Close-out — every task".
3. `docs/test-plans/051-sprint-and-testing-workspace.md`: its Definition of Done.
4. `docs/specs/parallel-work-rules.md`, "Tests one task ahead of the code" (the fold).

Gate (this is the last runnable task: the whole set once more across the plan, in run order):

```bash
BASE=$(git log --diff-filter=A --format=%h -1 -- docs/plans/051-sprint-and-testing-workspace.md)
(cd backend && mkdir -p tests/Tcms.IntegrationTests/Acceptance/Workspace && for n in 1 2; do
  for f in $(find tests/Tcms.Acceptance.051Q$n -name '*.cs' ! -name QSuiteSetup.cs ! -path '*/obj/*' ! -path '*/bin/*'); do
    git mv "$f" tests/Tcms.IntegrationTests/Acceptance/Workspace/; done
  git rm -rf -q tests/Tcms.Acceptance.051Q$n && rm -rf tests/Tcms.Acceptance.051Q$n; done)
(cd backend && dotnet run --project tools/Tcms.ContractGen && git diff --exit-code src/Tcms.Http/Contract)
(cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes)
(cd backend && for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done)
(cd backend && dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary;Html" \
  -filefilters:"$(git diff --relative --name-only "$BASE" HEAD -- src | grep '\.cs$' | grep -v 'Contract' | sed 's#.*/#+*#' | paste -sd';' -)")
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:smoke && npm run test:run)
(cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --relative --name-only "$BASE" HEAD -- src | grep -E '\.tsx?$' | grep -vE 'test|fixtures|schema\.d' | sed 's#^#--coverage.include=#'))
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`. The fix loop: reproduce each
failure with the narrowest filter, fix it there, rerun only what failed, then the whole set once to close.
A failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried
until green. In a Q test (folded or not) you repair wiring only, named in `As built`; a test you believe
wrong stays red as a dated `D<n>` with both readings, and the user resolves it.

Traps:
- The fold is a move with no assertion change; a helper-name clash is a rename, never a merge of two
  bodies; after it, `grep -rn "Acceptance.051Q" backend` finds nothing.
- One `dotnet test` per project (MSB1008 on two). `Tcms.IntegrationTests` needs Docker and takes about
  an hour: run it once, then only what failed.
- A test red before this plan (it fails the same way on `git stash`-free `git worktree` of `$BASE`) is
  named in `Status:` for the owner, not fixed here.
- Coverage below the floor is closed by writing the missing unit tests, never by excluding a file with logic.

Not in G1: feature work, product documentation (DOC1), any hand check: nothing here starts the app, a
browser or a stack.

Commit: `test: fold the workspace acceptance tests and close the whole set (051 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/051-sprint-and-testing-workspace.md: document what this
plan landed, from the code.

Deliverable: `docs/features.md` and the guides in `docs/business-model/` describe Today, Activity, the
Board with its story drawer, the Ship room with its proof map, the focus runner and the new project
tabs as the code at HEAD does (`areas/home.md` and `areas/boards.md` updated, a new guide for the Ship
room, `areas/test-execution.md` for the runner); `docs/deliveries/051-sprint-and-testing-workspace.md`
states what people can do now, what works differently and which acceptance criteria were not delivered.

Read, in this order:
1. CLAUDE.md ("Authoritative documents").
2. The plan: the header's `Status:`, every task's "As built", `## Decisions`, task DOC1, and "Close-out —
   every task".
3. The spec `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`: `## Goal`,
   `## Acceptance criteria` (the purpose, never the evidence).
4. `docs/business-model/areas/home.md`, `boards.md`, `test-execution.md` and `INDEX.md`;
   `docs/deliveries/049-what-happened-and-what-needs-you.md` as the note's shape.
5. The code as landed: `frontend/src/features/{today,shiproom}`, `features/board/SprintBoardPage.tsx`
   and `StoryDrawer.tsx`, `features/runs/FocusRunner.tsx`, `frontend/src/app/nav.ts`;
   `backend/src/Tcms.Tracker/Releases/{Proof,Changes}`, `backend/src/Tcms.Work/Home/Today*.cs`.

Write:
- The guides from the code, never from the plan; what the plan intended and did not build goes in the
  note's *Not delivered* table.
- The glossary rows settled on 2026-12-25 gain their "Called in code".
- Screenshots: none can be taken here; the guides land with `**Screenshots:** pending`.

Traps:
- "Proven" is not a verdict and "ready to test" is not "ready to re-test": use the glossary's words.
- Home's guide stays as the record of plan 049 where it still holds; what moved says where it went.

Not in DOC1: code.

Gate: own tests — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

Commit: `docs: the sprint and testing workspace, and its delivery note (051 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop. Yours is the last block: its
deletion files the plan.
````

## 1. What already exists, and what is missing

| Need | Today | Gap |
|---|---|---|
| One thing to do next, ranked | `GET /home/needs-you`, oldest first, cap 200 (`backend/src/Tcms.Work/Home/NeedsYouService.cs:28`, `HomeRules.cs:130`) | no ranking, no next item, nothing about open releases |
| Testing work before the cut on that list | every testing kind reads `CUT` releases only (`NeedsYouFacts.cs`) | two kinds for open releases |
| A story's cases with results for its release | `GET /releases/{releaseId}/issues/{key}/cases` refuses an open release (`Releases/Cases/ReleaseCaseService.cs:57`) | a read for an open release, for every issue at once |
| Whether a story is proven | `CaseResultRules.SuggestedOf` (`Releases/Cases/CaseResultRules.cs:73`), per issue of a cut release | a proof state per counted issue and a verdict per release |
| Whether a release can be cut | `GET /releases/{releaseId}/readiness` (`ReadinessService.cs:26`): counts results from before a story's last change | a verdict from proof |
| What changed since yesterday | `GET /home/activity?since=1d` is today from 00:00 UTC, per project (`HomeRules.cs:34`) | a per-release feed from the previous working day |
| Start a run of a story's cases | `useRunCases` (`frontend/src/features/releases/useRunCases.ts:19`) lands on the run page, from a cut release only | used from Today, the drawer and the map; lands in the runner |
| Landing page | `HomePage` at `/` (`frontend/src/features/dashboard/HomePage.tsx`) | Today; Activity for the rest |
| The board | a view of Work (`features/tracker/WorkTablePage.tsx:114`, default `table`); a card links to `/issues/:key` and shows no test fact (`features/board/BoardCardFace.tsx`) | its own page, the strip, the mark, the chips, the drawer |
| Can we ship | `ProjectOverviewPage` tiles (`features/projects/ProjectOverviewPage.tsx:294`) | the Ship room and the proof map |
| Focused execution | `?mode=focus`, default `split`, with the top bar; a verdict returns to the run page (`features/runs/ExecutionPage.tsx:706`) | focus by default, no bar, next case, return to `from` |
| Project tabs | Work, Test cases, Test plans, Test runs, Releases, Documents (`app/nav.ts:229`); `'Work'` hardcoded as the tab that never folds (`app/ProjectTabs.tsx:36`); no bottom bar | the new order, the divider, the bottom bar |
| A side sheet | — (`components/ui` has none) | `components/ui/sheet.tsx` |

## 2. What the tasks implement

The spec decides the behaviour; this section holds what the tasks share beyond it.

**The rules** are the spec's `## The rules`: proof state, release verdict, changes since yesterday, the two
new kinds, the three tiers and the order. Each table is a pure class with a unit test per row.

**Auth and refusals.** `getToday`: any signed-in user or token; projects without `project:read` and
archived ones are left out; a `projectId` that is not a UUID is `400`, one the caller cannot read `404`.
`getReleaseProof`, `getReleaseChanges`: `project:read`; a release that does not exist or whose project the
caller cannot read is `404`. No operation records anything.

**Where the code goes.**

| Piece | Place |
|---|---|
| Proof rule, proof read, `IReleaseProofs` | `backend/src/Tcms.Tracker/Releases/Proof/` |
| Changes read, working days | `backend/src/Tcms.Tracker/Releases/Changes/` |
| Today | `backend/src/Tcms.Work/Home/Today*.cs` |
| The interface and its records | `backend/src/Tcms.Project/IReleaseProofs.cs` |
| Web queries | `frontend/src/api/queries/today.ts`, `releases.ts` |
| Screens | `frontend/src/features/today/`, `features/board/`, `features/shiproom/`, `features/runs/`, `features/dashboard/ActivityPage.tsx` |
| Shell | `frontend/src/app/{nav.ts,ProjectTabs.tsx,BottomTabs.tsx,router.tsx,routeMeta.ts}` |

**Routes.** `/` Today · `/activity` · `/projects/:projectId` → `/projects/:projectId/today` ·
`/projects/:projectId/board` (`?board`, `?stack`, `?show`, `?issue`) · `/projects/:projectId/work`
(`?view=board` → the Board) · `/projects/:projectId/ship-room` (`?stack`) ·
`/projects/:projectId/ship-room/proof` (`?stack`, `?case`, `?as=list`) · the execution route
(`?mode`, `?from`). All `csr`, as every route of this Vite app.

**The design reference** is `docs/prototypes/sprint-and-testing/combined/` (eight HTML files with inline
styles). It fixes layout, hierarchy and wording. The app's tokens, kit and components are used as they
are; where the reference and the spec differ, the spec wins (`## Defaults taken`).

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, `frontend/src/api/types.ts`, both `contractBodies.ts` if a shared region needs it |
| B1 | `backend/src/Tcms.Http/Contract/ContractModels.g.cs`, the stub exemptions in `backend/tests/Tcms.ContractTests`, `backend/src/Tcms.Project/IReleaseProofs.cs`, `Tcms.Tracker/Releases/Proof/ReleaseProofs.cs` (not implemented) and its registration |
| TD1, TD2 | `docs/test-plans/051-sprint-and-testing-workspace.md`, `docs/test-cases/051-sprint-and-testing-workspace.md` |
| Q1 | `backend/tests/Tcms.Acceptance.051Q1/` (project file, `QSuiteSetup.cs`, `ReleaseProofTests.cs`, `ReleaseChangesTests.cs`, helpers named `Proof…`); nothing outside it |
| B2 | `Tcms.Tracker/Releases/Proof/`, `Releases/Changes/`, their registration and telemetry; `tests/Tcms.Tracker.UnitTests/Releases/{ProofRulesTests,WorkingDaysTests}.cs`; the stub exemptions |
| Q2 | `backend/tests/Tcms.Acceptance.051Q2/` (project file, `QSuiteSetup.cs`, `TodayTests.cs`, helpers named `Today…`); nothing outside it |
| B3 | `Tcms.Work/Home/{TodayRules,TodayService}.cs`, `HomeEndpoints.cs`, `WorkTelemetry.cs`; `tests/Tcms.Work.UnitTests/Home/TodayRulesTests.cs`; the stub exemptions |
| Q3 | the five journey files (new; read-only to FE1–FE5) |
| FE1 | `api/queries/{today,releases,keys,index}.ts`, `lib/labels.ts`, `features/today/`, `features/dashboard/` (Activity; `HomePage` and `NeedsYouRegion` deleted), `app/{router,nav,routeMeta}`, the older tests D7 names |
| FE2 | `features/board/{SprintBoardPage,SprintStrip,ProofMark,boardChips,StoryDrawer,StoryTests,StoryDetails,StoryActivity}`, `BoardCardFace.tsx`, `components/ui/sheet.tsx`, `features/tracker/WorkTablePage.tsx`, `app/{router,nav,routeMeta}`, the older tests D7 names |
| FE3 | `api/queries/releases.ts`, `lib/labels.ts`, `features/shiproom/`, `features/analytics/` (the moved panels), `features/projects/ProjectOverviewPage.tsx` deleted, `app/{router,nav,routeMeta}`, the older tests D7 names |
| FE4 | `app/{nav.ts,ProjectTabs.tsx,BottomTabs.tsx,AppShell.tsx,shellNav.ts,routeMeta.ts}`, the Work screen's title, the older tests D7 names |
| FE5 | `features/runs/{FocusRunner,RunQueue,ExecutionPage,executionMode,queueOrder}`, the shell flag in `app/`, `features/runs/ExecutionPage.test.tsx` |
| G1 | moves `backend/tests/Tcms.Acceptance.051Q1/` and `…Q2/` into `backend/tests/Tcms.IntegrationTests/Acceptance/Workspace/`; fixes of what the whole set finds |
| DOC1 | `docs/features.md`, `docs/business-model/`, `docs/deliveries/051-sprint-and-testing-workspace.md` |

`frontend/src/app/{router,nav,routeMeta}` are written by FE1 to FE4 in turn, which is why they follow
one another.

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"). Docker must be running for a task
that runs a backend Q project or `Tcms.IntegrationTests`.

**Every task gates its own work** (plan format §5): it builds what it touched and runs the tests it wrote
or changed itself, filtered, the acceptance tests bound to its deliverable (turned green) and the static
checks over its files. Never a coverage measurement, the smoke suite, another plan's tests or an
unfiltered suite: those are G1's, once. No task starts the app, drives a browser or calls an endpoint by hand.

```bash
# A backend Q task (Q1, Q2): builds its own project against the harness's last build, lists, runs none
cd backend
dotnet build tests/Tcms.Acceptance.051Q<n> --no-dependencies
dotnet test  tests/Tcms.Acceptance.051Q<n> --no-build --list-tests

# A backend implementation task (B2, B3): its own tests, then its own Q project, now green
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test tests/Tcms.<Module>.UnitTests --filter "<its own test classes>"   # one project per call (MSB1008)
dotnet test tests/Tcms.Acceptance.051Q<n>                                 # needs Docker
dotnet test tests/Tcms.ArchitectureTests                                  # static: module references

# The web Q task (Q3): compiles and lists, runs none
(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list <its five files>)
# A web implementation task (FE1–FE5): build, lint, the folders it touched (its journey file among them)
(cd frontend && npm run build && npm run lint && npx vitest run <its folders and the older tests it updated>)
```

**Coverage floor.** At least 80% of branches over the plan's code, measured once, in G1, from the commit
that added this plan (D5). A task designs its unit tests branch by branch against that floor and measures
nothing.

**What a halfway stop leaves:** each landed task's own tests and its bound acceptance tests are green,
and nothing has run them together: until G1 the whole suite, the smoke suite, the folded acceptance tests
beside the rest of `Tcms.IntegrationTests` and the other plans' tests have not run, the web has met the
contract's fetch doubles and never the server, and coverage has not been measured. After B1 the three
operations answer `501`. After B2 proof and changes answer; after B3 Today. After FE1 the landing page is
Today while the project tabs still read as before; each FE task after it leaves a working app with one
more screen replaced, and only FE4 gives the tab bar its final order.

## Decisions

**D1 — The plan runs on `master`, in the one working tree, started task by task from the session that
wrote it.** The owner asked for Sonnet subagents now, and `CLAUDE.md` says to work on the current branch.
It costs the isolation Plan Queue's worktree gives: a task that has another beside it does not commit,
stash, reset or check out, and the starting session commits its files by path when it reports, as the
queue would. At most three tasks at once (the owner's standing rule).

**D2 — One web `Q` task, five files.** `docs/specs/parallel-work-rules.md`: `tsc -b` compiles everything
under `frontend/src/`, so a web test task never runs beside an `fe` task. Q3 writes one file per FE task,
so each FE task turns its own file green. It costs a large Q3 (~145k).

**D3 — B2 holds both Tracker reads.** They share the counted set, the release lookup and the endpoint
file, and one deliverable names both. Splitting them would add two sessions that reload the same files.

**D4 — No migration.** All three reads are computed. An index a read turns out to need is added by the
task that finds it, with the next free number, as a dated decision.

**D5 — Coverage is measured from the commit that added this plan**, not through `scripts/plan-integrate.sh`:
that script integrates a plan branch, and this plan has none (D1).

**D6 — Layout is not tested.** There is no browser e2e suite, and jsdom has no layout: AC26's 390 px
half and the likeness to the design reference are built but unverified until a person looks. The
keyboard half and every region's states are tested.

**D7 — An older plan's test that pins what this plan changes is updated by the FE task that changes it.**
It is rewritten to the spec's new fact and keeps what else it proves; it is deleted only with the screen
it tests, when the spec drops that screen's content. Each is named in the task's `As built`. This is not
the read-only rule: that rule protects this plan's `Q` tests.

**D8 — No CLI or MCP task.** The spec leaves `needs-you` as it is and adds no tool; `packages/client`'s
schema is regenerated by C1 because the contract changed.

**D9 — TD2 blocks only G1.** A `Q` task reads TD2's cases if they have landed, and the spec's tables otherwise.

**D10 — `IReleaseProofs` is a new interface in `Tcms.Project`, not a sixth foundation project.**
`ModuleRules` already lets Work and Tracker reference `Tcms.Project`; no row changes.

## Answered questions (2026-12-25)

**O1 — What is the sprint: the stack's open release.**
**O2 — Where does Today live: it takes over the landing page; Home's other regions move to Activity.**
**O3 — How far does the build go where data is missing: add the backend it needs.**
**O4 — How do the screens arrive: replace in place, old addresses redirect.**
**O5 — Which tab bar: Today · Board · Ship room, then Test cases · Releases · More.**
**O6 — Where do Overview's panels go: Analytics.**
**O7 — What happens to Work's other views: one Plan entry under More.**
**O8 — How much process: the full plan format.**
**O9 — How does testing inside the sprint work: linked cases are run against the open release before the cut; verdicts stay after it.**

## Open questions

None.

## 5. Tasks

### C1 — the contract: the three reads

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the spec's `## API surface`: the operations `getToday`, `getReleaseProof` and `getReleaseChanges` and their schemas. Both TypeScript copies are regenerated, both fixture factories build the new shapes, and the web app builds.
**Depends on:** —.
**Budget:** ~105k — floor 25k, spec and plan sections 12k, the contract's home, release-case and readiness blocks 22k, fixtures and types 16k, writes 18k, build and test output 12k.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`, `(cd frontend && npm ci && npm run build && npx vitest run src/api)`. Do not run the unfiltered suites.

- Three paths and twelve schemas, each with its `required` array; `?` members required and nullable.
- `ProofCase.outcome` reuses `ReleaseCase`'s outcome enum; `NeedsYouKind` and `getNeedsYou` do not change.
- Both `gen:api` runs; fixtures in both `fixtures.ts`; aliases in `frontend/src/api/types.ts`.
- **Not in C1:** server code (B1–B3), screens (FE1–FE5), any CLI or MCP tool (D8).

### B1 — contract models, the stubs and the proof interface

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `ContractModels.g.cs` is regenerated from the contract; `getToday`, `getReleaseProof` and `getReleaseChanges` answer `501 not-implemented`; `Tcms.Project/IReleaseProofs.cs` is declared and registered to a class that throws not-implemented; the solution builds with no warning.
**Depends on:** C1 (the contract).
**Budget:** ~85k — floor 25k, plan sections 8k, the stub table, `IProjectStacks` and `ModuleRules` 18k, writes 10k, generator, build and test output 24k.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.ContractGen.Tests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`, `dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.ArchitectureTests`.

- `IReleaseProofs.ForOpenReleasesAsync(projectIds, cancellationToken)` returning `OpenReleaseProof` records with their `IssueProof` rows and the enum `ProofStateOf`.
- `Tcms.Tracker`'s `ReleaseProofs` throws `NotImplementedException` naming plan 051 B2.
- **Not in B1:** behaviour (B2, B3); any migration (D4).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/051-sprint-and-testing-workspace.md` has a `TP-` scenario for each of AC1–AC27, each bound to its executor (the proof and changes criteria to Q1, Today's API criteria to Q2, the screens and journeys J1–J5 to Q3, the three rule tables to the unit tests of B2 and B3), the harness looked up from the repo, and a Definition of Ready and of Done.
**Depends on:** none.
**Budget:** ~90k — floor 25k, spec 22k, harness survey 18k, writes 18k, review 7k.
**Gate: none** — a document; the agent's own review (every criterion traced, every executor resolves) is the check.

- Every row of the three rule tables and each change kind gets its own scenario.
- AC26's 390 px half is listed as not automatable here (D6).
- **Not in TD1:** cases (TD2) and tests.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/051-sprint-and-testing-workspace.md` holds a journey case for J1–J5 and a case for each of AC1–AC27, with worked examples for the proof states, the release verdict, the three figures sharing one total, the tier order with target dates, and the previous working day on each day of the week, each citing its `<spec> AC<k>` and its `TP-` row.
**Depends on:** TD1 (the scenarios). Only G1 depends on TD2 (D9).
**Budget:** ~100k — floor 25k, spec and test plan 28k, writes 38k, review 9k.
**Gate: none** — a document; the agent's own review is the check.

- **Not in TD2:** automation.

### Q1 — API acceptance tests: proof and changes

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.051Q1/` (a temporary project) holds `ReleaseProofTests.cs` and `ReleaseChangesTests.cs` in the namespace `Tcms.IntegrationTests.Acceptance.Workspace`: the four proof states, the three verdicts, the totals, the ordering, an open, a cut and a closed release, and the seven change kinds with the window's start on a Monday and a midweek day, covering AC8, AC9, AC17–AC20, AC22 and AC27 for these two reads, each test citing its `AC<k>` and `TP-` id. They build and list; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the models).
**Budget:** ~110k — floor 25k, TD1's rows 6k, spec sections 12k, harness and the CaseMapping and Home arrangers 32k, project and shim 3k, writes 24k, read-back 8k.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.051Q1 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.051Q1 --no-build --list-tests`. It runs none.

- **Read-only from here:** B2 treats these tests as the spec and repairs wiring only.
- **Not in Q1:** Today (Q2), rule-table unit tests (B2), running anything.

### B2 — the release's proof and its changes

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `GET /releases/{releaseId}/proof` and `GET /releases/{releaseId}/changes` answer as the spec's `## The rules` and `## API surface` say, for open, cut and closed releases; `ReleaseProofs` implements `IReleaseProofs`; Q1's tests in `Tcms.Acceptance.051Q1` pass, and `ProofRulesTests` and `WorkingDaysTests` cover every row of the proof-state and verdict tables and every day of the week.
**Depends on:** Q1 (its tests), B1 (same solution).
**Budget:** ~150k — floor 25k, spec and plan sections 14k, `CaseResultRules`, `ReleaseCaseReader`, `ReleaseCaseService`, `CountedSet`, `ReadinessService` 30k, `ActivityFacts` and `ActorRules` 10k, Q1's tests 12k, 9 files written 22k, build and test output 14k, churn. One deliverable (D3); over budget, the changes read is the split.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Tracker.UnitTests --filter "FullyQualifiedName~ProofRules|FullyQualifiedName~WorkingDays"`, `dotnet test tests/Tcms.Acceptance.051Q1`, `dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.ArchitectureTests`. Do not run the unfiltered suite.

- `ProofRules` and `WorkingDays` are pure, each with a unit test per table row and per weekday.
- The case reader of plan 047 serves an open release here; `getReleaseIssueCases` keeps its refusal.
- **Not in B2:** Today (B3), screens.

### Q2 — API acceptance tests: Today

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.Acceptance.051Q2/` (a temporary project) holds `TodayTests.cs` in the namespace `Tcms.IntegrationTests.Acceptance.Workspace`: the two new kinds with whom each waits on, next up and its fallback, the order by tier, target date and age, the two lists and their totals, an item gone once its cause is, the project filter, and what a caller without `project:read` gets, covering AC2–AC6 and AC27 for `getToday`, each test citing its `AC<k>` and `TP-` id. They build and list; none is run and none asserts `501`.
**Depends on:** TD1 (the scenarios), B1 (the stubs, the models).
**Budget:** ~100k — floor 25k, TD1's rows 5k, spec sections 10k, `NeedsYouReleaseTests` and the CaseMapping arrangers 30k, project and shim 3k, writes 20k, read-back 7k.
**Gate: own tests** — `cd backend && dotnet build tests/Tcms.Acceptance.051Q2 --no-dependencies`, then `dotnet test tests/Tcms.Acceptance.051Q2 --no-build --list-tests`. It runs none.

- **Read-only from here:** B3 treats these tests as the spec and repairs wiring only.
- **Not in Q2:** proof and changes (Q1), the tier table's unit tests (B3), running anything.

### B3 — Today's read

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `GET /home/today` answers as the spec's `## The rules → Today` and `## API surface` say; Q2's tests in `Tcms.Acceptance.051Q2` pass, and `TodayRulesTests` covers every kind's tier, the order and next up.
**Depends on:** Q2 (its tests), B2 (`IReleaseProofs` implemented; same solution).
**Budget:** ~125k — floor 25k, spec and plan sections 10k, `NeedsYouService`, `HomeRules`, `NeedsYouRows`, `HomeEndpoints`, `ProjectScope` 28k, Q2's tests 10k, 4 files written 12k, build and test output 14k, churn.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`, `dotnet test tests/Tcms.Work.UnitTests --filter "FullyQualifiedName~TodayRules"`, `dotnet test tests/Tcms.Acceptance.051Q2`, `dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.ArchitectureTests`. Do not run the unfiltered suite.

- `TodayRules` is pure: the tier table over twenty kinds, the comparison, next up, the caps.
- `getNeedsYou` is not changed.
- **Not in B3:** screens.

### Q3 — web journey tests: the five screens

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** five Vitest + RTL test files, one per frontend task, each test citing its `AC<k>` or `J<n>` and its `TP-` id, driving the app through its router with contract-checked fetch doubles: `frontend/src/features/today/TodayJourneys.test.tsx` (AC1–AC7, J4), `frontend/src/features/board/SprintBoardJourneys.test.tsx` (AC8–AC13, J2 up to the run being started), `frontend/src/features/shiproom/ShipRoomJourneys.test.tsx` (AC17–AC22, AC25, J3), `frontend/src/app/WorkspaceNavJourneys.test.tsx` (AC23, AC24, J5) and `frontend/src/features/runs/RunnerJourneys.test.tsx` (AC14–AC16, J1 and J2 to their end). Each file also holds, for its screens, AC26's loading, failed and empty states and keyboard reach. They compile (`tsc -b`, lint) and list; none is run and none asserts a placeholder.
**Depends on:** TD1 (the scenarios), C1 (the contract and its fixtures).
**Budget:** ~145k — floor 25k, TD1's rows 6k, spec `## Experience` and criteria 16k, `HomeJourneys.test.tsx`, `fixtures.ts` and `renderFailures.ts` as patterns 24k, five files 36k, read-back and build output 14k, churn. Over budget, the split is by file: `RunnerJourneys` and `WorkspaceNavJourneys` become Q3b, still before FE1.
**Gate: own tests** — `(cd frontend && npm ci && npx tsc -b && npm run lint && npx vitest list src/features/today/TodayJourneys.test.tsx src/features/board/SprintBoardJourneys.test.tsx src/features/shiproom/ShipRoomJourneys.test.tsx src/app/WorkspaceNavJourneys.test.tsx src/features/runs/RunnerJourneys.test.tsx)`. It runs none.

- It runs beside backend tasks, never beside an `fe` task (D2).
- **Read-only from here:** FE1–FE5 treat these tests as the spec and repair wiring only.
- **Not in Q3:** component tests (FE1–FE5), the server, running anything.

### FE1 — Today and Activity

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `/` and `/projects/:projectId/today` show Today (spec S1) from `GET /home/today`, with the sprint pulse on the project route; `/activity` shows Home's Digest, In progress, Done and AI share (S2); `HomePage` is gone; the launcher's You group reads Today, Activity, My work, Projects; the tests of `src/features/today/TodayJourneys.test.tsx` pass, and FE1's component tests cover each region's four states.
**Depends on:** Q3 (its tests; same tree), C1 (the contract).
**Budget:** ~140k — floor 25k, 2 skills 16k, spec and plan sections 12k, the two reference files 11k, `features/dashboard` and `home.ts` 18k, shell files 14k, the journey file 8k, 12 files written 30k, build and test output 12k, churn.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/today src/features/dashboard src/api/queries src/app/AppShell.test.tsx src/app/routeMeta.test.ts src/app/moduleTagging.test.ts)`. Do not run the unfiltered suite.

- `useToday`, `useReleaseProof`; Today's four regions and its link to Activity; start testing from next up.
- `ActivityPage` holds the four regions unchanged; `HomePage` and `NeedsYouRegion` are deleted.
- **Not in FE1:** the Today tab and its count (FE4), the Board (FE2), the Ship room (FE3), the runner's look (FE5).

### FE2 — the Board and the story drawer

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `/projects/:projectId/board` shows the Board (spec S3) with the stack picker, the sprint strip, the five chips and a proof mark on each story card; opening a card opens the story drawer (S4) from `?issue=`; `/projects/:projectId/work?view=board` redirects there; Work no longer offers a Board view; the tests of `src/features/board/SprintBoardJourneys.test.tsx` pass, and FE2's component tests cover the strip, the mark, the chips and each drawer tab's states.
**Depends on:** FE1 (same tree; `useReleaseProof`).
**Budget:** ~150k — floor 25k, 2 skills 16k, spec and plan sections 12k, the two reference files 16k (read by section), `ProjectBoardView`, `BoardCardFace`, `WorkTablePage` 26k, the issue panels and `useRunCases` 10k, the journey file 8k, 12 files written 30k, the five older test files touched 8k, output 12k. Over budget, the drawer's Details and Activity tabs are the split (FE2b).
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/board src/components/ui src/features/tracker/WorkTablePage.test.tsx src/features/releases/CutJourneys.test.tsx src/features/releases/TestingJourneys.test.tsx src/features/tracker/RefinementJourneys.test.tsx src/features/tracker/NeedsJourneys.test.tsx src/app/routeMeta.test.ts)`. Do not run the unfiltered suite.

- The page mounts the existing board view: moves, keyboard, blocking and the cut button are not rewritten.
- `components/ui/sheet.tsx` is the drawer's primitive.
- **Not in FE2:** the final tab order and Work's rename (FE4), the Ship room (FE3), the runner (FE5).

### FE3 — the Ship room, the proof map and Overview's move

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `/projects/:projectId/ship-room` shows the Ship room (spec S6) and `…/ship-room/proof` the proof map (S7) with its list view; `/projects/:projectId` redirects to the project's Today; Analytics shows Epics, Unscheduled backlog, Budget burn, Test health and Test repository; `ProjectOverviewPage` is gone; the tests of `src/features/shiproom/ShipRoomJourneys.test.tsx` pass, and FE3's component tests cover each region's states and the obstacle order.
**Depends on:** FE2 (same tree).
**Budget:** ~145k — floor 25k, 2 skills 16k, spec and plan sections 12k, the two reference files 14k (read by section), `ProjectOverviewPage` and `AnalyticsPage` 22k, the journey file 8k, 14 files written 32k, the four older test files touched 8k, output 12k. Over budget, Overview's move to Analytics is the split (FE3b).
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/shiproom src/features/analytics src/features/projects src/features/dashboard src/app/moduleSurfaces.test.tsx src/features/modules/ModulesJourneys.test.tsx src/app/routeMeta.test.ts)`. Do not run the unfiltered suite.

- Built, Proven and Unblocked divide by `totals.issues`; the verdict is the proof read's.
- The five panels move with their test ids; the tiles and the open-releases panel are dropped.
- **Not in FE3:** the final tab order (FE4), the runner (FE5).

### FE4 — the project tab bar

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** a project's tabs read Today (with the count of what waits on the reader there), Board, Ship room, a divider, Test cases, Releases and More; More holds Plan, Test plans, Test runs, Documents, AI work, Analytics, Test reports, Team and Settings; below 600 px the three main tabs and More are a bar fixed at the bottom; Work is titled Plan; the tests of `src/app/WorkspaceNavJourneys.test.tsx` pass.
**Depends on:** FE3 (same tree; every destination exists).
**Budget:** ~115k — floor 25k, 2 skills 16k, spec and plan sections 8k, the shell files 20k, the journey file 6k, 4 files written and 6 modified 17k, the four older test files touched 10k, output 12k.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/app src/features/modules/ModulesJourneys.test.tsx src/features/tracker/WorkTablePage.test.tsx)`. Do not run the unfiltered suite.

- A `primary` mark in `nav.ts` replaces the hardcoded `'Work'` of `ProjectTabs.tsx`.
- `BottomTabs.tsx` below `sm`; the palette still finds every moved place by name.
- **Not in FE4:** any screen's content.

### FE5 — the focus runner

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** the execution route opens in focus mode by default, with no top bar (spec S5): the back link, the position, the case, its steps, the four results and This run; recording a result opens the next case without one, and after the last returns to `?from=`, or to the run page without it; below 600 px the results are fixed at the bottom; split and grid stay on the mode switch; the tests of `src/features/runs/RunnerJourneys.test.tsx` pass.
**Depends on:** FE4 (same tree; the shell it hides).
**Budget:** ~130k — floor 25k, 2 skills 16k, spec and plan sections 8k, the two reference files 9k, `ExecutionPage.tsx` 20k (read by region), the smaller run files 8k, the journey file 8k, 3 files written and 5 modified 14k, output 12k.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/runs src/app/AppShell.test.tsx)`. Do not run the unfiltered suite.

- `FocusRunner` reuses the execution page's reads, writes, evidence, defect and blocked flows.
- `from` is accepted only as an address inside the app.
- **Not in FE5:** anything outside `features/runs` and the shell flag.

### G1 — the whole set, once

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `Tcms.Acceptance.051Q1` and `…Q2` are folded into `backend/tests/Tcms.IntegrationTests/Acceptance/Workspace/`; locally these are green: the .NET solution's build with warnings as errors and every test project, the frontend build, lint, smoke suite and full Vitest run, the packages build, lint and tests; branch coverage is at least 80% over the plan's changed files in .NET and in the web app; TD1's Definition of Done is checked line by line; `Status:` records what is built but unverified.
**Depends on:** B3, FE5, TD2.
**Budget:** ~150k — floor 25k, plan and As built notes 30k, test plan 8k, the fold 6k, gate output and the fix loop 50k, fixes 30k. One run of the whole set; nothing to split.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):** the commands of its prompt block: the fold, the generator's no-diff check, the solution build and format, every test project with coverage, the packages build, lint and tests, the web build, lint, smoke and full run, then coverage over the files changed since the commit that added this plan (D5).

- The fix loop of plan format §5: the narrowest reproduction, fix, rerun what failed, the whole set once to close.
- **Not in G1:** feature work, product documentation (DOC1), any hand check.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the guides in `docs/business-model/` describe Today, Activity, the Board with its story drawer, the Ship room with its proof map, the focus runner and the new project tabs as the code at HEAD does (`areas/home.md` and `areas/boards.md` updated, a new guide for the Ship room, `areas/test-execution.md` for the runner); `docs/deliveries/051-sprint-and-testing-workspace.md` states what people can do now, what works differently and which acceptance criteria were not delivered.
**Depends on:** G1 (the code it documents).
**Budget:** ~110k — floor 25k, the guides 28k, the code as landed 28k, writes 22k, lint 4k.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries/`.

- The glossary rows settled on 2026-12-25 gain their "Called in code".
- Guides land with `**Screenshots:** pending`; no environment is driven here.
- **It files the plan:** its block is the last, so its deletion moves this file to `docs/plans/implemented/`.
- **Not in DOC1:** code.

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
