# 025 — Two project roles — plan (2026-12-12)

**Goal:** A project has a Manager and Members and nothing more. Viewer, Test Engineer, Test Lead and
Project Manager are retired, and the project permission catalogue shrinks from 59 keys to 11. Managers
invite people by email, keep at least one Manager on every project, and issue their project's CI
credentials. An assistant does Member work only, and a CI credential may also create, edit and comment
on issues. Spec: `docs/specs/2026-12-12-two-project-roles-design.md` (system plan 024, F1).

**Status:** Nothing built. Next: C1. Every acceptance test is unwritten. Existing instances (the lab
included) must be rebuilt or re-seeded once B1 lands (system plan 024 D5).

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC17. UI journeys J1–J5 are proven by
Vitest + RTL tests in FE2, not by a browser e2e suite: the repository has none, and building one is
not this plan's work (D6).

---

## 1. What already exists, and what is missing

| Need | Today | Gap |
|---|---|---|
| Two project roles, Manager and Member | Four assignable project roles: Viewer, Test Engineer, Project Manager and Test Lead (`backend/src/main/java/com/tcms/identity/Role.java:77`, `backend/src/main/resources/db/migration/V2__pm_foundation.sql:397`) | V16 retires the four and seeds Manager and Member (B1) |
| A project catalogue of 11 keys | 59 PROJECT keys (`docs/specs/permission-matrix-summary.md`), checked through string constants in 103 backend files, `frontend/src/lib/permissions.ts` and 47 frontend files, and 44 package files | Contract (C1), seed (B1), check sites (B2, B3, T1, FE1) |
| The roles spec and its two copies describe the new model | `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A2–§A7 describe nine roles; the copies are `docs/specs/permission-matrix-summary.md` and `README.md`, compared by `packages/client/src/test/matrixCopies.test.ts` | S1 |
| The seed matches the spec, cell by cell | `backend/src/test/java/com/tcms/schema/SeedDataTest.java:57` asserts the old matrix and the old deltas (`agentIsTestEngineerMinusNothingItCouldUse`, `testEngineerToTestLeadBoundary`) | B1 |
| One direct grant per person or team per project; Manager given to people only | `RoleGrantService` lets one grantee hold several project roles; teams take any role | B4 |
| A project always keeps at least one Manager | Nothing guards the last Test Lead | B4 |
| Promote or demote in place | Only grant and revoke (`docs/specs/openapi.yaml:8094`, `:8157`) | C1 (contract), B4 |
| A Manager invites by email straight onto the project | Invitations need `company:members` (`backend/src/main/java/com/tcms/identity/MembershipInviteService.java:149`), so only a Company Admin can invite | C1, B4 |
| A new project has a first Manager | `ProjectCreateService` grants nothing | C1, B4 |
| A Manager issues the project's CI credentials | `POST /api-tokens` costs company-scope `token:issue` (`backend/src/main/java/com/tcms/identity/ApiTokenService.java`) | C1, B4 |
| The CI credential creates, edits and comments on issues | `Automation Service` holds `issue:read` and `board:read` only (roles spec §A6) | B1 (seed), B3 (check sites) |
| An assistant equals a Member | `Agent` equals Test Engineer minus `company:read` (roles spec §A6a, V52) | B1 |
| Settings → People and Settings → CI credentials | Per-project access lives at `/projects/:projectId/access` (`frontend/src/features/admin/ProjectAccessPage.tsx`, `frontend/src/app/router.tsx:962`); tokens live only on the company screen (`frontend/src/features/admin/ApiTokensPage.tsx`) | FE2 |
| The MCP server, CLI and client speak the new keys | Key strings in `packages/mcp/src/reads.ts`, `packages/mcp/src/writes.ts`, `packages/cli/src/writes.ts`, `packages/client/src/core/*.ts` | T1 |
| Demo data shows Managers and Members | `backend/src/main/java/com/tcms/DemoSeedPlan.java:97` seeds a Viewer persona and the old roles | B1 |
| Branch coverage measurable for Java | No JaCoCo in `backend/build.gradle.kts` | B1 |

## 2. The catalogue and the mapping

The spec's `## Components` holds the full table. The implementation tasks work from this table
alone:

| New key | Area (`permission.area`) | Old PROJECT keys folded into it |
|---|---|---|
| `project:read` | `project` | `project:read`, `case:read`, `issue:read`, `board:read` |
| `case:create` | `repository` | `case:create` |
| `result:submit` | `execution` | `run:create`, `result:submit`, `evidence:attach` |
| `issue:write` | `tracker` | `issue:create`, `issue:edit`, `issue:comment`, `defect:create` |
| `project:contribute` | `project` | `case:edit`, `case:delete`, `case:comment`, `case:review`, `case:approve`, `suite:manage`, `suite:delete`, `suite:review`, `suite:approve`, `library:manage`, `plan:create`, `plan:edit`, `plan:delete`, `plan:review`, `plan:approve`, `run:execute`, `run:close`, `result:amend`, `evidence:delete`, `report:view`, `report:export`, `doc:read`, `doc:edit`, `doc:review`, `doc:publish`, `artifact:read`, `artifact:edit`, `artifact:delete`, `issue:delete`, `issue:import`, `board:rank`, `release:read`, `release:manage` |
| `time:log` | `time` | `time:log` |
| `project:settings` | `project` | `project:settings`, `integration:manage`, `board:configure`, `issue:workflow` |
| `project:members` | `project` | `project:members` |
| `project:audit` | `project` | `project:audit` |
| `release:cut` | `releases` | `release:publish` |
| `time:approve` | `time` | `time:read`, `time:edit`, `time:approve`, `staffing:read`, `staffing:allocate` |
| — | — | `workitem:manage` (deleted; read by nothing) |

Holders:

| Role | Keys |
|---|---|
| Manager (PROJECT, people only) | all 11 |
| Member (PROJECT, people and teams; company-wide = "Member on every project") | `project:read`, `case:create`, `result:submit`, `issue:write`, `project:contribute`, `time:log` |
| Agent (token only) | Member's six, derived in V16 with `INSERT … SELECT` from Member's rows |
| Automation Service (token only) | `project:read`, `case:create` (quarantine rule in code, unchanged), `result:submit`, `issue:write` |
| Company Admin, Instance Admin | all 11, plus their COMPANY/SYSTEM keys as today |
| Account Manager, Finance, Company Member | unchanged; no project keys |

COMPANY- and SYSTEM-scope keys do not change (F15 owns that side).

**Mechanical rewrite rule (B2, B3, T1, FE1).** A check on an old key becomes a check on its new key.
Where one site checked two old keys that now map to one, the duplicate goes. A constant whose name
says the old key keeps its Java or TS name only if renaming would touch more than its own file; its
value changes. A comment that names a retired role or key as current is rewritten or struck through
(`~~Test Lead~~ → Manager`), because `packages/client/src/test/tierClaims.test.ts` reads comments.

## 3. The roles and the rules

- **Fixed ids.** B1 assigns fixed UUIDs to Manager and Member in V16 and exposes them as
  `Role.MANAGER_ID` and `Role.MEMBER_ID`. It removes `VIEWER_ID`, `TEST_ENGINEER_ID`, `TEST_LEAD_ID`
  and `PROJECT_MANAGER_ID`.
- **One direct grant per grantee per project.** Enforced by two partial unique indexes
  (`uq_role_assignment_project_user`, `uq_role_assignment_project_team`, both leading with
  `company_id`) and refused at the API as `409 already-on-project`.
- **Manager is for people on one project only.** A team grant, or a company-wide grant (`projectId`
  null), naming Manager is `400` keyed on `roleId`.
- **The last-Manager rule.** `PATCH` to Member or `DELETE` of a direct, user, Manager grant first
  takes `SELECT id FROM project WHERE id = ? FOR UPDATE`. It then counts the project's other direct
  user Manager grants, and refuses with `409 last-manager` when the count is zero. This holds for
  every caller, Company Admins included. `MembershipRemovalService` (removal from the company) does not
  take this path and may leave a project with no Manager.
- **Project invitation.** `POST /projects/{projectId}/invitations` costs `project:members` on the
  project. It reuses `MembershipInviteService`'s find-or-create and its disclosure rule (identical
  responses for new and existing addresses), then grants Member on the project in the same
  transaction. It is idempotent on the email, like `POST /users`.
- **First Manager.** `POST /projects` takes optional `firstManagerId` (default: the caller). It must
  be an `ACTIVE` or `INVITED` member of the company, otherwise `400` keyed on `firstManagerId`. The
  Manager grant is written in the create transaction.
- **Project CI credentials.** `GET/POST /projects/{projectId}/ci-credentials` and
  `DELETE /projects/{projectId}/ci-credentials/{tokenId}` cost `project:members`. They issue, list and
  revoke `Automation Service` tokens bound to that project, owned by the caller. A token on another
  project, or not `Automation Service`, is `404`. The secret is returned once. `POST /api-tokens`
  (company `token:issue`) is unchanged.
- **Company invite and SSO JIT** confer no project (unchanged in code; AC14 pins it).

## 4. Running the gates

**Every gate runs on shanks** through `~/bin/tcms-remote`, the project's standing directive
(`CLAUDE.md`, "Run the gates on `shanks`, not locally"). This overrides the plan format's
"gates run locally" (D4). `~/bin/tcms-remote` syncs `$TCMS_LOCAL_DIR`, which **defaults to
`~/RiderProjects/tcms`, not this worktree**, so every command in this plan sets it:

```bash
R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.schema.SeedDataTest'"
R frontend "npm ci && npm run build && npm run lint && npx vitest run src/features/settings"
R packages "npm ci && npm run build && npx vitest run --root client src/test/matrixCopies.test.ts"
```

Read `docs/specs/shanks-runner-details.md` first. `Could not write XML test results` with zero
assertion failures is the fd limit (hence `ulimit -n 65535`), not a red suite. The remote build tree is
shared, so only one gate runs at a time; this plan runs sequentially (`CLAUDE.md`, "Running work in
parallel — don't").

**Coverage floor (Java).** B1 adds the `jacoco` plugin with the CSV report on. A task reads
`BRANCH_COVERED ÷ (BRANCH_COVERED + BRANCH_MISSED)` over its changed classes' rows of
`backend/build/reports/jacoco/test/jacocoTestReport.csv` on shanks. Run
`R backend "… ./gradlew test --tests '<filter>' jacocoTestReport && grep -E '<Class1>|<Class2>' build/reports/jacoco/test/jacocoTestReport.csv"`.
**TypeScript:** `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** each landed task's own tests green on its files. Between B1 and B3
most backend suites are red, because the seed holds the new keys while check sites still name old ones.
Between B3 and FE1 the web app gates on keys the server no longer serves. The whole suite has not run,
and the Q1 acceptance tests have not run together, until G1.

## Decisions

**D1 — The spec file is dated, not numbered.** `docs/specs/` in this repo names files
`YYYY-MM-DD-<name>.md`; the plugin's `NNN-` default would be the only numbered file there. Cost: none.

**D2 — One migration, `V16__two_project_roles.sql`, drops and re-seeds without carrying grants
over.** System plan 024 D5 allows it. Cost: every instance is rebuilt or re-seeded after B1.

**D3 — The backend's test tree is rewritten in B1 only as far as it must compile.** Removing the four
`Role` constants breaks compilation of about 90 test files at once, and Gradle compiles the test source
set whole. B1 maps `TEST_ENGINEER_ID` → `MEMBER_ID` and `TEST_LEAD_ID`/`PROJECT_MANAGER_ID` →
`MANAGER_ID` by script. Each `VIEWER_ID` use becomes `MEMBER_ID` with a `// 025: was Viewer — B2/B3
decide` marker. B2 and B3 then decide each marked test per module: a refusal moves to a person off
the project or to a Manager-only action, and the marker goes. Cost: tests that asserted a Viewer
refusal are red from B1 until B2 or B3.

**D4 — Gates run on shanks through `~/bin/tcms-remote`, with `TCMS_LOCAL_DIR` set to the worktree.**
The project's `CLAUDE.md` and the owner's standing directive win over the plan format's local-gate rule
(`.claude/rules/product/plans.md`: "The project wins"). Cost: one shared remote tree, so gates never
overlap.

**D5 — Q1 is written in the repository's JUnit 5 + `IntegrationTestBase` harness, not RestAssured +
TestNG.** The project already has one API test harness, Testcontainers-backed, and every backend test
uses it. Cost: none; `qa-api-java` follows the existing harness.

**D6 — No browser e2e suite is built; the UI journeys are RTL tests in FE2.** The repository has no
Playwright or Selenium harness, and the frontend's convention is Vitest + RTL against contract-checked
fetch doubles (`CLAUDE.md`, "Test-harness rules"). Cost: J1–J5 are not walked in a real browser by an
automated test. G1 records a manual walk on the lab, or lists it as unverified.

**D7 — The gate task is `fe-react`, as plan 023's C1 was.** It runs all three stacks' suites and fixes
what it finds in any of them. Cost: a backend failure found there is fixed by a frontend-specialist
session. G1's prompt carries the backend traps.

## Answered questions (2026-12-12)

The interview's answers are in the spec's `## Decisions from the interview`. None arose while
writing this plan.

## Open questions

None.

## 5. Tasks

### C1 — the contract: 11 keys, eight roles, people and CI-credential endpoints

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the shrunk `PermissionKey`, the new `Role.name` enum,
the schemas `ProjectInvitationInput`, `ProjectInvitation`, `RoleAssignmentChange`, `CiCredentialInput`,
`CiCredential`, `IssuedCiCredential`, `ProjectWriteRequest.firstManagerId`, and the operations
`POST /projects/{projectId}/invitations`, `PATCH /role-assignments/{assignmentId}`,
`GET|POST /projects/{projectId}/ci-credentials`, `DELETE /projects/{projectId}/ci-credentials/{tokenId}`
with their 400/403/404/409 responses. Both generated copies are regenerated, and both fixture
factories build the new shapes.
**Depends on:** —
**Budget:** ~120k. Floor 25k. Skill `tooling:tool-capability-contract` 8k. Spec `## API surface` and
`## Components` 6k; plan §2–§3 4k. `openapi.yaml`'s `PermissionKey`, `Role`, `RoleAssignment*`,
`ApiToken*`, `/users`, `/role-assignments`, `/projects` ~20k. Both fixture factories and
`contractBodies.ts` ~8k. `openapi.yaml` modified 1.5k; two regenerated copies (diff stat only) 2k;
fixtures modified 3k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R packages "npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts"`;
`R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.contract.*'"`. Do not run the
unfiltered suites. The contract tests over enums may go red where backend enums still name old keys;
record each such failure under As built for B1, and fix none of them here.

- `PermissionKey`: remove the 51 retired PROJECT members, add `issue:write`, `project:contribute` and
  `release:cut`, and keep COMPANY/SYSTEM members as they are (plan §2).
- `Role.name`: `Manager`, `Member`, `Company Admin`, `Account Manager`, `Finance`, `Instance Admin`,
  `Agent`, `Automation Service`.
- The new schemas follow the spec's `### Shared schemas`, each with its `required` array, inline objects
  included. `ProjectInvitation.status` takes its value from the membership.
- The operation descriptions state the rules of plan §3: the last-Manager `409` with `type` slug
  `last-manager`, `409 already-on-project`, Manager-to-people-only `400`, and `firstManagerId`
  defaulting to the caller.
- `/role-assignments` POST and DELETE descriptions: replace the Test Lead wording with Manager, and
  add the new 409 responses.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- `frontend/src/test/fixtures.ts` and `packages/client/src/test/fixtures.ts`: factories for the new
  schemas. Edit the byte-identical region of `contractBodies.ts` in both copies, or neither.
- **Not in C1:** any server code (B1 stubs, B4 builds), any frontend or package call site (FE1, FE2,
  T1), and the roles spec (S1). Until B1 lands, the server does not serve the new paths.

### S1 — the roles spec, its copies and the specs that cite the old roles

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** The roles spec's §A1.1–§A7 describe Manager, Member, the two credentials and the 11
keys, with the superseded text struck through and its reversal dated 2026-12-12.
`docs/specs/permission-matrix-summary.md` and `README.md` carry the new matrix, and
`packages/client/src/test/matrixCopies.test.ts` passes against them.
**Depends on:** C1 (same package graph).
**Budget:** ~140k. Floor 25k. Roles spec §A1–§A7 ~40k (read); spec `## Components` 4k; plan §2–§3 4k.
`permission-matrix-summary.md` ~8k, `README.md`'s matrix ~3k, `matrixCopies.test.ts` ~5k,
`packages/client/src/test/roleMatrix.ts` ~3k. Roles spec heavily modified ~10k; copies modified 4k;
the ERD's and the MCP surface spec's role mentions 4k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R packages "npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/matrixCopies.test.ts src/test/citedFiles.test.ts"`.
Do not run the unfiltered suite.

- Roles spec: §A2 gets the six roles plus the two credential kinds. §A3 gets one PROJECT table with
  columns Member · Automation Service · Agent · Manager · Company Admin · Instance Admin over the 11
  keys; the COMPANY and SYSTEM tables stay. §A4 becomes "Member → Manager: five keys". §A6 gives the
  CI credential's four keys and why `issue:write` joined (interview, 2026-12-12). §A6a: Agent equals
  Member. §A7: no project on joining; added to a project = Member; a project CI credential expires
  optionally. §A1.1 keeps inheritance, for Member only. The change log gets a dated row. Old text is
  struck through with "→ superseded 2026-12-12 (plan 025)" rather than deleted (`CLAUDE.md`, "Working
  agreement").
- `docs/specs/permission-matrix-summary.md`, `README.md`: the new tables, in the exact shape
  `matrixCopies.test.ts` parses. Change the test only where its parser needs a new column set, and
  `packages/client/src/test/roleMatrix.ts` to match.
- `CLAUDE.md`'s "Authoritative documents" row text where it names nine roles;
  `docs/specs/2026-07-30-tcms-erd.md` and `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`
  where they name a retired role as current: strike through and point to the roles spec.
- **Not in S1:** `tierClaims.test.ts` (it reads code comments B2, B3, T1 and FE1 rewrite, so G1 runs
  it); `docs/features.md` (DOC1).

### B1 — V16, the seed, the stubs and a compiling test tree

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** `V16__two_project_roles.sql` applies on an empty database. `SeedDataTest` proves that
the seeded matrix equals S1's §A3 cell by cell, that Agent equals Member, that Automation Service is
exactly its four keys, and that Manager minus Member is exactly the five Manager keys. The five new or
changed endpoints answer `501` with a problem body. The backend test tree compiles, and JaCoCo writes
its CSV.
**Depends on:** C1 (the contract the stubs implement), S1 (the §A3 that `SeedDataTest` compares).
**Budget:** ~150k. Floor 25k; skills `be-java` 8k and `data:data-migrations` 8k. Plan §2, §3, §4, D2,
D3 6k. `V2__pm_foundation.sql:397` onward and `V1`'s role tables ~12k. `SeedDataTest.java` ~15k,
`Role.java` 3k, `DemoSeedPlan.java`/`DemoCast.java` ~8k. V16 created 2k; `SeedDataTest` rewritten 5k;
5 stub handlers 5k; `build.gradle.kts` 1k. Scripted rewrite of ~90 test files (diff stat only) 3k.
Read-back 10k. Churn ×1.2. **Split point if over:** the demo-seed recast can move to B2's start.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew compileJava compileTestJava && ./gradlew test --tests 'com.tcms.schema.SeedDataTest' --tests 'com.tcms.DemoSeedReportTest' --tests 'com.tcms.contract.*' jacocoTestReport"`,
then the floor over V16-adjacent Java it changed (`Role`, the stub controllers). Do not run the
unfiltered suite.

- `backend/src/main/resources/db/migration/V16__two_project_roles.sql`, in the order of the spec's
  `### Reference and seed data`:
  1. Delete the grants, role-permissions and tokens of the four retired roles, then the roles.
  2. Delete the retired keys' role-permissions, then the keys.
  3. Insert `issue:write`, `project:contribute` and `release:cut` with their areas (plan §2).
  4. Insert Manager and Member with fixed UUIDs.
  5. Seed Manager, Member, Company Admin and Instance Admin rows.
  6. Seed Agent with `INSERT … SELECT` from Member's rows.
  7. Seed Automation Service with its four keys.
  8. Add the two partial unique indexes on `role_assignment`.
  Comment the why at each step (`V1`'s style).
- `Role.java`: `MANAGER_ID`, `MEMBER_ID`. Remove the four retired constants.
- `SeedDataTest`: rewrite the matrix comparison against §A3 and the derived checks listed in the
  deliverable. Keep `everyQualifierIsAll`, `companyReadIsAlwaysExplicit`,
  `everyProjectScopeRoleHoldsTheVisibilityPrecondition` and `areasMatchTheSpa`, which reads
  `frontend/src/lib/permissions.ts`. FE1 changes that file, so the area check stays red until FE1:
  record it under As built.
- Stubs answering `501` (`application/problem+json`, `type` `.../not-implemented`):
  - `POST /projects/{projectId}/invitations`
  - `PATCH /role-assignments/{assignmentId}`
  - the three CI-credential operations
  `POST /projects` accepts `firstManagerId` and ignores it until B4. Say so in the controller comment.
- Test tree: a script maps role constants per D3, adding the `VIEWER_ID` marker. Then fix whatever
  else stops `compileTestJava`. Do not fix behaviour.
- `DemoSeedPlan`/`DemoCast`: every demo project gets one Manager and Members. The Viewer persona goes.
- `backend/build.gradle.kts`: the `jacoco` plugin, `jacocoTestReport` with `csv.required = true`, and a
  comment on why (plan 025 §4).
- **Not in B1:** permission check sites (B2, B3); grant rules (B4). From here until B3, most module
  suites are red (plan §4, "halfway stop").

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/025-two-project-roles.md` has a `TP-` scenario for each of AC1–AC17,
each bound to the agent that carries it out (`qa-api-java` for Q1, `fe-react` for FE2's journey tests,
and a manual walk in G1 for J1–J5 in a browser). It names the harness (JUnit 5 + Testcontainers;
Vitest + RTL) and its Definition of Ready and Definition of Done.
**Depends on:** B1 (the stubs and the seed the harness is looked up against).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface`
endpoint map ~10k. Plan §2–§4 6k. `IntegrationTestBase.java` and one endpoint test as the harness ~8k.
Test plan created 3k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test plan is a document; the agent's own review (every criterion traced, every
executor resolves) is the check.

- **Not in TD1:** the cases (TD2) and the tests (Q1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/025-two-project-roles.md` holds a case for every one of AC1–AC17
and a journey case for each of J1–J5. Each case cites
`docs/specs/2026-12-12-two-project-roles-design.md AC<k>` and its `TP-` row.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k. TD1's plan ~6k; spec `## Acceptance criteria`, `## Experience`
`### Journeys` and `## Error handling` ~10k. Suite created 6k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test-case suite is a document; the agent's review is the check.

- Cover the boundaries: the last Manager (one, two, two demoting at once); a person who is Member on
  every project and Manager on one; a team that is a Member; a Manager's assistant; a CI credential on
  each of its four keys and on one key it lacks.
- **Not in TD2:** automation.

### Q1 — API acceptance tests for AC1–AC17

**Stack:** `qa` · **Agent:** `qa-api-java`
**Deliverable:** `backend/src/test/java/com/tcms/acceptance/tworoles/` holds acceptance tests for every
API-observable criterion (AC1–AC14, AC16, AC17), each citing its `AC<k>` and `TP-` id. Each is red for
its recorded reason: `501 not-implemented` on the five stubbed operations and on `firstManagerId`, and
`403` where an existing endpoint still checks a retired key.
**Depends on:** TD1 (its scenarios), B1 (the stubs, the seed, the role ids).
**Budget:** ~150k. Floor 25k; skills `qa-java:qa-api-java` 8k and `qa-java:test-first` 8k. TD1's
`TP-` rows 6k; spec `## Acceptance criteria`, `## API surface` 10k. `IntegrationTestBase.java` and
`RoleGrantEndpointTest`, `ApiTokenEndpointTest`, `UserInvitationEndpointTest` as patterns ~20k. Six
test classes created 12k; one shared fixture 2k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.acceptance.tworoles.*'"`;
every test must run and fail for its recorded reason. A test red on a `404`, a compile error or a wrong
URL is a wiring defect to fix here.

- One class per group:
  - `MemberReachTest` (AC1, AC2, AC17)
  - `ManagerReachTest` (AC3, AC4)
  - `LastManagerTest` (AC6, AC7, with a concurrent-demotion case on two threads)
  - `ProjectInvitationTest` (AC5, AC14, comparing the new-address and existing-address responses field
    by field)
  - `CredentialReachTest` (AC11, AC12, AC13)
  - `CompanyWideMemberTest` (AC9, AC10, AC8, AC15, AC16)
- AC1/AC2 sample at least one endpoint per module: a case edit, a run close, a document publish, a
  report read, an issue delete, a backlog rank, a release edit, a time log; then a settings write, a
  member grant, an audit read, a release publish (cut), a time approval.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE2); fixing anything they find.

### B2 — check sites rewritten; the test repository modules green

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** No string in `backend/src/main` names a retired key or role. The suites of
`repository`, `execution`, `documentation` and `reporting` pass, every `// 025: was Viewer` marker in
them is resolved, and the Q1 tests bound to those modules pass (`MemberReachTest`'s case, run,
document and report cases).
**Depends on:** Q1 (the acceptance tests it turns green), B1 (same Gradle build).
**Budget:** ~150k. Floor 25k; skill `be-java` 8k. Plan §2, D3 4k. A mapping script over
`backend/src/main` (diff stat plus spot reads, ~10k). The four modules' failing tests (~50 files,
~2.5k average for the ones that need more than the script) ~45k. Fixes ~15k. Read-back 12k. Churn ×1.2.
**Split point if over:** `reporting` and `documentation` move to B3.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew compileJava && ./gradlew test --tests 'com.tcms.repository.*' --tests 'com.tcms.execution.*' --tests 'com.tcms.documentation.*' --tests 'com.tcms.reporting.*' --tests 'com.tcms.schema.SeedDataTest' --tests 'com.tcms.acceptance.tworoles.MemberReachTest' jacocoTestReport"`,
then the floor over the classes it changed. Do not run the unfiltered suite.

- Run plan §2's mapping over the whole of `backend/src/main` in one go, so later tasks never meet an old
  key. Then add a test, `backend/src/test/java/com/tcms/architecture/RetiredPermissionKeysTest.java`,
  failing on any retired key string or retired role name in `backend/src/main` (spec E15).
- Each Viewer-marked test asserts one of three things instead: a person off the project gets `404`, a
  Member is refused a Manager-only action, or the old refusal no longer exists and the test asserts
  the Member is allowed. Leave a one-line comment on which, and why.
- Rewrite comments in these four modules that name a retired role as current (plan §2, last
  paragraph).
- **Not in B2:** the other modules' tests (B3); new behaviour (B4).

### B3 — the remaining modules green; the CI credential reaches issues

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** The suites of `identity`, `auth`, `project`, `tracker`, `work`, `integration`, `time`,
`staffing`, `crm`, `billing`, `provisioning` and the top-level demo-seed tests pass, with every
`// 025: was Viewer` marker resolved. `MemberReachTest`'s tracker, board, release and time cases pass,
and so do `CredentialReachTest`'s AC11 and AC12 cases (a CI credential creates, edits, moves and
comments on an issue and is refused its delete).
**Depends on:** B2.
**Budget:** ~150k. Floor 25k; skill `be-java` 8k. Plan §2–§3, D3 6k. About 70 failing test files across
the eleven modules ~55k. Fixes, including the quarantine rule's key rename in
`repository`'s ingestion path, ~15k. Read-back 12k. Churn ×1.2. **Split point if over:** `time`,
`staffing`, `crm` and `billing` become B3b.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.identity.*' --tests 'com.tcms.auth.*' --tests 'com.tcms.project.*' --tests 'com.tcms.tracker.*' --tests 'com.tcms.work.*' --tests 'com.tcms.integration.*' --tests 'com.tcms.time.*' --tests 'com.tcms.staffing.*' --tests 'com.tcms.crm.*' --tests 'com.tcms.billing.*' --tests 'com.tcms.provisioning.*' --tests 'com.tcms.DemoSeedReportTest' --tests 'com.tcms.schema.SeedDataTest' --tests 'com.tcms.architecture.*' --tests 'com.tcms.acceptance.tworoles.MemberReachTest' --tests 'com.tcms.acceptance.tworoles.CredentialReachTest' jacocoTestReport"`,
then the floor. `CredentialReachTest`'s AC13 cases stay red on `501` until B4: expected.

- Identity tests asserting Test Engineer → Test Lead deltas (`EffectiveRoleNamesTest`,
  `PermissionEvaluatorTest`, `RoleGrantEndpointTest`) restate them as Member → Manager.
  `ProjectMemberEndpointTest` and the `GET /roles` tests assert the eight role names.
- Rewrite comments in these modules that name a retired role as current.
- **Not in B3:** grant rules, invitations, first Manager, CI-credential endpoints (B4).

### B4 — grants, the last Manager, invitations, first Manager, project CI credentials

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** The five stubbed operations and `firstManagerId` behave as plan §3 states. Every Q1
test passes, and B4's unit tests cover `RoleGrantService`'s new branches, `ProjectInviteService`,
`ProjectCreateService`'s first-Manager path and the CI-credential service at ≥ 80% of branches.
**Depends on:** B3.
**Budget:** ~145k. Floor 25k; skills `be-java` 8k and `be-java-database-code` 8k. Plan §3 4k; spec
`## Error handling`, `## API surface` 8k. `RoleGrantService` ~15k, `MembershipInviteService` ~10k,
`ApiTokenService` ~10k, `ProjectCreateService` ~5k (read). New: `ProjectInviteService`,
`ProjectInvitationController`, `ProjectCiCredentialController` and its service 8k. Modified: three
services, the role-assignment controller 6k. Unit tests 8k. Read-back 12k. Churn ×1.2.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.acceptance.tworoles.*' --tests 'com.tcms.identity.*' --tests 'com.tcms.project.*' --tests 'com.tcms.schema.SeedDataTest' jacocoTestReport"`,
then the floor over the classes it created or changed. Do not run the unfiltered suite.

- `RoleGrantService`:
  - one direct grant per grantee per project (`409 already-on-project`, also caught from the unique
    index);
  - Manager for people on a project only (`400` on `roleId`);
  - `change(assignmentId, roleId)` for `PATCH`, refusing company-wide grants and non-PROJECT roles;
  - the last-Manager lock and count on `change` and `revoke` (plan §3).
  The problem `type` slugs go through `api/Problem.java`'s existing builder.
- `ProjectInviteService` (identity) and `ProjectInvitationController`. Reuse `MembershipInviteService`'s
  find-or-create by extracting a method both call, not by copying it. Gate on `project:members` before
  reading the body, as `MembershipInviteService` does for its key.
- `ProjectCreateService`: `firstManagerId` (default caller), validated, granted in the create
  transaction through `identity`'s public grant service (a foundation module, so ArchUnit allows it).
- CI credentials: issue, list and revoke over `ApiTokenService`, role fixed to `Automation Service`,
  `project_id` fixed to the path, owner = caller, optional `expiresAt`.
- **Not in B4:** screens (FE2); CLI and MCP verbs for these endpoints (none are added: the spec names
  no consumer for them there).

### T1 — the client, CLI and MCP server on the new keys

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** No string under `packages/*/src` names a retired key or role, apart from the struck
history in comments that `tierClaims.test.ts` ignores. `npm run build` and the packages tests pass, and
the MCP server's refusal text and tool filtering name the new keys.
**Depends on:** S1 (same package graph), B4 (the server the tools describe).
**Budget:** ~110k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Plan §2 3k.
`packages/mcp/src/reads.ts`, `writes.ts`, `instructions.ts`, `core/refusal.ts`, `packages/cli/src/writes.ts`,
`packages/client/src/core/processes.ts` and `shapes.ts` ~25k. About 44 files touched, mostly test
literals (~15k). Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R packages "npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces"`.
The packages suite is the project's per-push gate and runs in about a minute, so it is run whole
here; it is not another plan's tests. Then
`npx vitest run --coverage --coverage.reporter=text --coverage.include=<each changed src file>` per
workspace.

- Apply plan §2's mapping. Where a tool was filtered by two keys that now map to one, keep one.
- `instructions.ts`/`core/refusal.ts`: the refusal names the permission the caller lacks and, for a
  Member, says a Manager holds it.
- Add `packages/client/src/test/retiredKeys.test.ts`: it fails on any retired key or role string in
  `packages/*/src` outside comments.
- **Not in T1:** the web app (FE1, FE2).

### FE1 — the web app gates on the new keys

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/lib/permissions.ts` lists the 11 PROJECT keys in their areas, and
`SeedDataTest.areasMatchTheSpa` passes against it. Every `useCan` and `PermissionGate` site checks its
new key, a Member is shown no Manager-only control (AC2), and `npm run build`, `npm run lint` and the
affected Vitest files pass.
**Depends on:** C1 (the regenerated schema), B4 (the server the screens call).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Plan §2 3k. `lib/permissions.ts`,
`auth/useCan.ts`, `test/permissions.ts`, `test/fixtures.ts` ~15k. A mapping script over
`frontend/src` (diff stat plus spot reads ~10k). About 200 files changed, most by script (~25k). Test
fixes ~25k. Read-back 12k. Churn ×1.2. **Split point if over:** the test-literal fixes in
`features/{cases,plans,runs}` become FE1b.
**Gate: own tests** — `R frontend "npm ci && npm run build && npm run lint && npx vitest run src/auth src/lib src/features/admin src/features/settings src/features/cases src/features/plans src/features/board src/features/tracker src/features/releases src/features/projects src/app"`;
`R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.schema.SeedDataTest'"`; then the
Vitest floor over `lib/permissions.ts`, `auth/useCan.ts` and every non-test file it changed by hand.

- `lib/permissions.ts`: the 11 keys, each with its area and description (plan §2). Its `satisfies`
  clause makes a missed key a compile error.
- Run the mapping over `frontend/src` (not `src/api/schema.d.ts`, which is generated). Then fix the
  build: two gates that now check the same key become one.
- `src/test/permissions.ts` (the role fixtures): Member, Manager, Agent and Automation Service sets.
  Every test that granted a retired role takes the new one, and each Viewer-shaped refusal test is
  decided as B2 decides its backend twin.
- The settings rail (`app/nav.ts:422` onward): `Imports` gates on `project:contribute`; `Notifications`
  and `Issue tracker` gate on `project:settings`.
- Rewrite comments in `frontend/src` that name a retired role as current.
- Add `frontend/src/test/retiredKeys.test.ts` as T1's twin over `frontend/src`.
- **Not in FE1:** the new screens (FE2).

### FE2 — People, CI credentials, first Manager, company grants, role reference

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** These exist and pass RTL tests citing AC4–AC10, AC13 and AC17, including J1–J5 as
journey tests:
- S1 People at `/projects/:projectId/settings/people`, with `/projects/:projectId/access`
  redirecting there;
- S2 Add people, S3 Invite by email;
- S4 CI credentials and S5 Create CI credential;
- the first-Manager picker on the create dialog;
- the trimmed company grant dialog and the six-role reference.
**Depends on:** FE1.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k and `design` rules 4k. Spec `## Experience` 12k.
`ProjectAccessPage.tsx`, `roleAccess.ts`, `GrantRoleDialog.tsx`, `IssueTokenDialog.tsx`,
`ProjectCreateDialog.tsx`, `RoleReference.tsx`, `api/queries/` admin file and `keys.ts` ~30k. Screens
created: two pages and three dialogs, 15k. Hooks 4k. Tests created 12k. Read-back 12k. Churn ×1.2.
**Gate: own tests** — `R frontend "npm run build && npm run lint && npx vitest run src/features/settings src/features/admin src/features/projects src/app"`,
then the Vitest floor over every file it created or changed.

- Hooks in `src/api/queries/` (the admin domain file):
  - `useProjectPeople`
  - `useChangeGrant` (`PATCH`)
  - `useInviteToProject`
  - `useProjectCiCredentials`, `useCreateCiCredential`, `useRevokeCiCredential`
  Keys go in `keys.ts`, and each call carries a timeout budget.
- S1 builds on `ProjectAccessPage`'s partition (`roleAccess.ts`). The regions are direct, team, "from
  the company" (Member on every project) and Company Admins. Row actions are Make Manager, Make Member
  and Remove; there are none on company rows. A no-Manager banner shows when no direct user Manager
  grant exists. `409 last-manager` is shown inline in the row (spec J3), through `describeError.ts`.
- Error copy for `last-manager` and `already-on-project` goes in `lib/describeError.ts`. Role labels
  go in `lib/labels.ts`.
- S4 and S5 reuse `IssueTokenDialog`'s secret-shown-once pattern.
- The project create dialog gets a first-Manager picker from the company people list, prefilled with
  the caller.
- The company grant dialog offers only Member (on every project) and the company roles; Manager is
  not offered anywhere company-wide (AC10).
- The role reference shows the six roles and two credential kinds, from the catalogue.
- Settings rail: People for everyone on the project; CI credentials gated on `project:members`.
- **Not in FE2:** a browser e2e suite (D6).

### G1 — the whole set, once, under the lock

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** On shanks, these are green: the full backend build (compile with `-Werror` plus every
test, Q1 included), the frontend build, lint and full Vitest run, and the packages build, lint, tests
and release pack. The branch-coverage floor of ≥ 80% holds over the plan's changed files in each
stack. TD1's Definition of Done is checked line by line, and J1–J5 are walked on the lab or listed as
unverified in `Status:`.
**Depends on:** FE2, T1, B4, TD2.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k and `engineering:verify` 8k. Plan §4, D3–D7 6k.
TD1's Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12 tasks) 36k. Fixes ~25k.
Churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
R backend "ulimit -n 65535; ./gradlew build jacocoTestReport"
R packages "npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel025"
R frontend "npm ci && npm run build && npm run lint && npm run test:run"
R frontend "npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/025-two-project-roles.md)" HEAD -- 'frontend/src/**/*.ts' 'frontend/src/**/*.tsx' | grep -v test | sed 's#^frontend/#--coverage.include=#')"
```

Then read the JaCoCo CSV rows for the changed Java classes. Use the fix loop: reproduce each failure
with the narrowest filter and fix it there, rerun only what failed, then rerun the whole set once to
close. A Q1 test you believe wrong stays red as a dated `D<n>`.

- `tierClaims.test.ts` and `citedFiles.test.ts` run in the packages suite. Their failures are comments
  in any tree, so fix them where they are.
- Check that no `// 025: was Viewer` marker remains (`grep -rn "025: was Viewer" backend/src/test`).
- Walk J1–J5 on the lab after re-seeding it (`seed-demo-data`), or list each as unverified.
- **Not in G1:** feature work and product documentation (DOC1).

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** The access-and-roles guide in `docs/business-model/` and `docs/features.md` describe
what this plan landed: two project roles, Member on every project, the last-Manager rule, inviting onto
a project, the assistant and CI credential reach, People and CI credentials under Settings.
`docs/deliveries/025-two-project-roles.md` states what people can do now, what works differently and
which acceptance criteria were not delivered.
**Depends on:** G1.
**Budget:** ~120k. Floor 25k; skills `product:doc-business-model` 8k and `product:business-documentation`
8k. `docs/business-model/INDEX.md` and the access area guide ~10k; `docs/features.md`'s roles and
admin sections ~10k. The code at HEAD for the identity and settings screens ~20k. Guides modified 6k;
delivery note 3k. Read-back 6k. Churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over
`docs/deliveries/`. No product code runs.

- Screenshots come from the lab (non-production). Test logins are where the owner keeps them, in
  their password manager, never in the repo. Without the lab, mark `**Screenshots:** pending` and say
  so in `Status:`.
- Glossary rows from 2026-12-12 gain their "Called in code" once the code exists.
- This task deletes the last prompt block, so it files the plan (Close-out step 8).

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
every task shares the contract, the Gradle build or the frontend tree with the one before it, and the
project's rule is one agent at a time. Every gate runs on shanks through `~/bin/tcms-remote` with
`TCMS_LOCAL_DIR` set to the worktree (plan §4). No prompt may push, deploy, or re-seed the lab, except
G1's walk, which re-seeds the lab only.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | — | ~120k |
| S1 | `ts` | `tooling-engineer` | C1 | — | ~140k |
| B1 | `be` | `be-java` | C1, S1 | — | ~150k |
| TD1 | `qa` | `qa-test-planner` | B1 | — | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | — | ~90k |
| Q1 | `qa` | `qa-api-java` | TD1, B1 | — | ~150k |
| B2 | `be` | `be-java` | Q1, B1 | — | ~150k |
| B3 | `be` | `be-java` | B2 | — | ~150k |
| B4 | `be` | `be-java` | B3 | — | ~145k |
| T1 | `ts` | `tooling-engineer` | S1, B4 | — | ~110k |
| FE1 | `fe` | `fe-react` | C1, B4 | — | ~150k |
| FE2 | `fe` | `fe-react` | FE1 | — | ~150k |
| G1 | `fe` | `fe-react` | FE2, T1, B4, TD2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~120k |

All prompts are live; none has landed.

---

### C1 — the contract: 11 keys, eight roles, people and CI-credential endpoints (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/025-two-project-roles.md: put plan 025's contract
into docs/specs/openapi.yaml and regenerate both copies.

Deliverable: docs/specs/openapi.yaml carries the shrunk `PermissionKey`, the new `Role.name` enum,
the schemas ProjectInvitationInput, ProjectInvitation, RoleAssignmentChange, CiCredentialInput,
CiCredential, IssuedCiCredential, ProjectWriteRequest.firstManagerId, and the operations
POST /projects/{projectId}/invitations, PATCH /role-assignments/{assignmentId},
GET|POST /projects/{projectId}/ci-credentials, DELETE /projects/{projectId}/ci-credentials/{tokenId}
with their 400/403/404/409 responses; both generated copies are regenerated; both fixture factories
build the new shapes.

Read, in this order:
1. CLAUDE.md ("Working agreement", "Test-harness rules the suites enforce").
2. The plan: §2 (the catalogue and the mapping), §3 (the rules), §4 (running the gates), task C1, and
   "Close-out — every task".
3. docs/specs/2026-12-12-two-project-roles-design.md: `## API surface` (`### Shared schemas`,
   `### Validation & error contract`) only.
4. docs/specs/openapi.yaml: `PermissionKey` (~line 18992), `Role` (~18850), `/role-assignments`
   (~8094, ~8157), `/users` POST (~7494), `/api-tokens` (~7619), `/projects` POST.

Do:
- PermissionKey: remove the 51 retired PROJECT members, add issue:write, project:contribute,
  release:cut; COMPANY/SYSTEM members unchanged.
- Role.name: Manager, Member, Company Admin, Account Manager, Finance, Instance Admin, Agent,
  Automation Service.
- New schemas per the spec, each with its `required` array (inline objects too).
- Operation descriptions state plan §3's rules: 409 last-manager, 409 already-on-project, Manager to
  people only (400 on roleId), firstManagerId defaulting to the caller. Replace "Test Lead" wording in
  /role-assignments with Manager.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- Factories in frontend/src/test/fixtures.ts and packages/client/src/test/fixtures.ts.

Traps:
- `required` does not descend: every inline object needs its own.
- contractBodies.ts has a byte-identical region across both copies (contractPairing.test.ts): edit
  both or neither.
- `~/bin/tcms-remote` syncs ~/RiderProjects/tcms unless TCMS_LOCAL_DIR is set — always set it to
  `$(git rev-parse --show-toplevel)`.
- Backend contract tests over enums may go red where Java still names old keys: record them under As
  built for B1; fix none.

Not in C1: server code (B1, B4), frontend/package call sites (FE1, FE2, T1), the roles spec (S1).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R packages "npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts"
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.contract.*'"
Do not run the unfiltered suites.

Commit: `feat(contract): two project roles — keys, roles, people and CI-credential endpoints (025 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### S1 — the roles spec, its copies and the specs that cite the old roles (tooling-engineer, ts)

````
Depends on: C1
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task S1 of docs/plans/025-two-project-roles.md: rewrite the authoritative
roles spec and its two matrix copies for Manager and Member.

Deliverable: the roles spec's §A1.1–§A7 describe Manager, Member, the two credentials and the 11 keys,
with superseded text struck through and its reversal dated 2026-12-12;
docs/specs/permission-matrix-summary.md and README.md carry the new matrix, and
packages/client/src/test/matrixCopies.test.ts passes against them.

Read, in this order:
1. CLAUDE.md ("Authoritative documents", "Working agreement" — superseded decisions are struck through,
   not deleted).
2. The plan: §2, §3, §4, task S1, and "Close-out — every task".
3. docs/specs/2026-12-12-two-project-roles-design.md: `## Components` (`### The catalogue`,
   `### Roles`) and `## Decisions from the interview`.
4. docs/specs/2026-07-30-tcms-roles-permissions-naming.md §A1–§A7 and the change log.
5. packages/client/src/test/matrixCopies.test.ts and roleMatrix.ts — the parser shape the copies must
   keep.

Do:
- §A2: six roles + two credential kinds. §A3: one PROJECT table, columns Member · Automation Service ·
  Agent · Manager · Company Admin · Instance Admin, over the 11 keys; COMPANY/SYSTEM tables unchanged.
  §A4: Member → Manager is five keys. §A6: the CI credential's four keys and why issue:write joined.
  §A6a: Agent = Member. §A7: no project on joining; added to a project = Member. §A1.1: inheritance
  for Member only. A dated change-log row.
- Copies in docs/specs/permission-matrix-summary.md and README.md, in the parser's shape; adapt the
  test/roleMatrix.ts only where the column set requires it.
- CLAUDE.md's row naming nine roles; docs/specs/2026-07-30-tcms-erd.md and
  docs/specs/2026-08-08-mcp-tool-and-command-surface.md where they name a retired role as current.

Traps:
- Strike through and date; never delete the reasoning (§A5, §A6a carry objections later readers need).
- tierClaims.test.ts reads code comments other tasks have not rewritten yet — do not run it here.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in S1: tierClaims (G1), docs/features.md (DOC1).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R packages "npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/matrixCopies.test.ts src/test/citedFiles.test.ts"

Commit: `docs(specs): roles spec for two project roles, with its copies (025 S1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V16, the seed, the stubs and a compiling test tree (be-java, be)

````
Depends on: C1, S1
Agent: be-java · Stack: be

You are `be-java`. Task B1 of docs/plans/025-two-project-roles.md: the migration that retires four
roles and seeds Manager and Member, the seed test, 501 stubs, and a backend test tree that compiles.

Deliverable: V16__two_project_roles.sql applies on an empty database; SeedDataTest proves the seeded
matrix equals S1's §A3 cell by cell, Agent = Member, Automation Service = its four keys, Manager −
Member = the five Manager keys; the five new or changed endpoints answer 501 with a problem body; the
backend test tree compiles; JaCoCo writes its CSV.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend", "Commands", "Run the gates on shanks").
2. docs/specs/shanks-runner-details.md.
3. The plan: §2, §3, §4, D2, D3, task B1, and "Close-out — every task".
4. docs/specs/2026-12-12-two-project-roles-design.md: `## Data model` (`### Tables`,
   `### Reference and seed data`).
5. The roles spec §A3 as S1 left it.
6. backend/src/main/resources/db/migration/V1__initial_schema.sql lines 229–470 (role tables, api_token)
   and V2__pm_foundation.sql from line 397; backend/src/test/java/com/tcms/schema/SeedDataTest.java;
   backend/src/main/java/com/tcms/identity/Role.java; DemoSeedPlan.java and DemoCast.java.

Do:
- V16, in the order of plan task B1's first bullet; comment each step's why.
- Role.MANAGER_ID, Role.MEMBER_ID; remove VIEWER_ID, TEST_ENGINEER_ID, TEST_LEAD_ID, PROJECT_MANAGER_ID.
- SeedDataTest rewritten (keep everyQualifierIsAll, companyReadIsAlwaysExplicit,
  everyProjectScopeRoleHoldsTheVisibilityPrecondition, areasMatchTheSpa — the last stays red until FE1;
  record it).
- 501 stubs: POST /projects/{projectId}/invitations, PATCH /role-assignments/{assignmentId}, the three
  /projects/{projectId}/ci-credentials operations. POST /projects accepts firstManagerId and ignores it
  until B4 (say so in a comment).
- Script the test tree per D3: TEST_ENGINEER_ID→MEMBER_ID, TEST_LEAD_ID/PROJECT_MANAGER_ID→MANAGER_ID,
  VIEWER_ID→MEMBER_ID with `// 025: was Viewer — B2/B3 decide`. Fix only what stops compileTestJava.
- Demo seed: each demo project has a Manager and Members; no Viewer persona.
- build.gradle.kts: jacoco plugin, jacocoTestReport with csv.required = true.

Traps:
- Booting the context validates entities (ddl-auto: validate) — a removed column or constraint
  mismatch fails every test at startup.
- Postgres RLS: a count of 0 as tcms_owner is fail-closed RLS, not missing rows.
- `-Werror`: an unused import left by the script fails compileJava.
- ls the migration directory first: the next migration must be V16, and CLAUDE.md's "exactly one
  migration" line is stale.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in B1: check sites (B2, B3), grant rules (B4). Most module suites are red after B1; that is plan §4's
halfway stop.

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew compileJava compileTestJava && ./gradlew test --tests 'com.tcms.schema.SeedDataTest' --tests 'com.tcms.DemoSeedReportTest' --tests 'com.tcms.contract.*' jacocoTestReport"
Then the branch floor over the Java classes you changed (plan §4). Do not run the unfiltered suite.

Commit: `feat(identity): V16 two project roles, seed test and 501 stubs (025 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: B1
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/025-two-project-roles.md: the test plan for two
project roles.

Deliverable: docs/test-plans/025-two-project-roles.md with a TP- scenario per AC1–AC17, each bound
to its executor (qa-api-java for Q1; fe-react for FE2's journey tests; a manual walk in G1 for J1–J5
in a browser), the harness (JUnit 5 + Testcontainers via IntegrationTestBase; Vitest + RTL with
contract-checked fetch doubles), the Definition of Ready and the Definition of Done.

Read, in this order:
1. CLAUDE.md ("Test-harness rules the suites enforce").
2. The plan: §3, §4, D5, D6, task TD1, and "Close-out — every task".
3. docs/specs/2026-12-12-two-project-roles-design.md: `## Acceptance criteria`, `## Testing`,
   `## API surface` (`### Endpoint map`), `## Experience` (`### Journeys`).
4. backend/src/test/java/com/tcms/IntegrationTestBase.java and identity/RoleGrantEndpointTest.java as
   the harness.

Traps:
- No browser e2e harness exists (D6): do not plan one; bind journeys to FE2's RTL tests plus G1's
  manual walk.
- Gates for later tasks run on shanks via tcms-remote (plan §4); name that in the harness section.

Not in TD1: cases (TD2), tests (Q1, FE2).

Gate: none — a test plan is a document; your own review (every criterion traced, every executor
resolves) is the check.

Commit: `docs(test-plans): two project roles (025 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/025-two-project-roles.md: the test-case suite
for two project roles.

Deliverable: docs/test-cases/025-two-project-roles.md holds a case for every AC1–AC17 and a journey
case for each of J1–J5, each citing `docs/specs/2026-12-12-two-project-roles-design.md AC<k>` and its
TP- row.

Read, in this order:
1. The plan: §3, task TD2, and "Close-out — every task".
2. docs/test-plans/025-two-project-roles.md (TD1).
3. docs/specs/2026-12-12-two-project-roles-design.md: `## Acceptance criteria`, `## Error handling`,
   `## Experience` (`### Journeys`, `### Screens`).

Cover the boundaries: last Manager with one, two, and two demoting at once; a person who is Member on
every project and Manager on one; a team Member; a Manager's assistant; a CI credential on each of its
four keys and on one it lacks.

Traps:
- Cases are implementation-agnostic: no class names, no SQL.
- "Member on every project" and "CI credential" are glossary terms (docs/business-model/glossary.md,
  2026-12-12 section): use them.

Gate: none — a test-case suite is a document; your review is the check.

Commit: `docs(test-cases): two project roles (025 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests for AC1–AC17 (qa-api-java, qa)

````
Depends on: TD1, B1
Agent: qa-api-java · Stack: qa

You are `qa-api-java`. Task Q1 of docs/plans/025-two-project-roles.md: the API acceptance tests, written
before the behaviour, red for their recorded reasons.

Deliverable: backend/src/test/java/com/tcms/acceptance/tworoles/ holds acceptance tests for every
API-observable criterion (AC1–AC14, AC16, AC17), each citing its AC<k> and TP- id, each red for its
recorded reason: 501 not-implemented on the five stubbed operations and firstManagerId, 403 where an
existing endpoint still checks a retired key.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Test-harness rules", "Run the gates on shanks").
2. The plan: §2, §3, §4, D5, task Q1, and "Close-out — every task".
3. docs/test-plans/025-two-project-roles.md — the TP- rows bound to qa-api-java.
4. docs/specs/2026-12-12-two-project-roles-design.md: `## Acceptance criteria`, `## API surface`
   (`### Endpoint map`, `### Validation & error contract`).
5. backend/src/test/java/com/tcms/IntegrationTestBase.java; identity/RoleGrantEndpointTest.java,
   ApiTokenEndpointTest.java, UserInvitationEndpointTest.java as patterns.

Write: MemberReachTest (AC1, AC2, AC17), ManagerReachTest (AC3, AC4), LastManagerTest (AC6, AC7, with a
two-thread concurrent demotion), ProjectInvitationTest (AC5, AC14; new vs existing address compared field
by field), CredentialReachTest (AC11, AC12, AC13), CompanyWideMemberTest (AC8, AC9, AC10, AC15, AC16).
AC1/AC2 sample one endpoint per module (case edit, run close, document publish, report read, issue
delete, backlog rank, release edit, time log; then settings write, member grant, audit read, release
publish, time approval).

Traps:
- Use the existing JUnit 5 + IntegrationTestBase harness (D5), not RestAssured/TestNG.
- A test red on 404, a compile error or a wrong URL is a wiring defect: fix it here.
- Role ids: Role.MANAGER_ID / Role.MEMBER_ID (B1).
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in Q1: UI tests (FE2); fixing what the tests find. From here, these tests are read-only to every
later task except G1.

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.acceptance.tworoles.*'"
Every test must run and fail for its recorded reason; record the reasons under As built.

Commit: `test(acceptance): two project roles, red on stubs and retired keys (025 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — check sites rewritten; the test repository modules green (be-java, be)

````
Depends on: Q1, B1
Agent: be-java · Stack: be

You are `be-java`. Task B2 of docs/plans/025-two-project-roles.md: move every backend permission check
to the 11 keys, and turn the test-repository modules green.

Deliverable: no string in backend/src/main names a retired key or role; the suites of repository,
execution, documentation and reporting pass with every `// 025: was Viewer` marker in them resolved,
and the Q1 tests bound to them (MemberReachTest's case, run, document and report cases) pass.

Read, in this order:
1. CLAUDE.md ("Backend", "Run the gates on shanks").
2. The plan: §2 (the mapping and the rewrite rule), §4, D3, task B2, and "Close-out — every task".
3. backend/src/test/java/com/tcms/acceptance/tworoles/MemberReachTest.java (read-only).

Do:
- Script plan §2's mapping over all of backend/src/main at once; then make it compile.
- Add backend/src/test/java/com/tcms/architecture/RetiredPermissionKeysTest.java: fails on any retired
  key or retired role name string in backend/src/main.
- Resolve each Viewer marker in the four modules: a person off the project gets 404, or a Member is
  refused a Manager-only action, or the refusal is gone and the Member is allowed. One comment saying
  which.
- Rewrite comments in the four modules that name a retired role as current.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- Two constants collapsing onto one key can leave a now-redundant `||` check; -Werror does not catch
  that, read the diff.
- The quarantine rule for Automation Service's case:create is code, not a qualifier — keep it.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in B2: other modules' tests (B3), new behaviour (B4).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew compileJava && ./gradlew test --tests 'com.tcms.repository.*' --tests 'com.tcms.execution.*' --tests 'com.tcms.documentation.*' --tests 'com.tcms.reporting.*' --tests 'com.tcms.schema.SeedDataTest' --tests 'com.tcms.architecture.*' --tests 'com.tcms.acceptance.tworoles.MemberReachTest' jacocoTestReport"
Then the branch floor over the classes you changed. Do not run the unfiltered suite.

Commit: `refactor(permissions): check sites on the 11 project keys; test repository green (025 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — the remaining modules green; the CI credential reaches issues (be-java, be)

````
Depends on: B2
Agent: be-java · Stack: be

You are `be-java`. Task B3 of docs/plans/025-two-project-roles.md: turn every remaining module green on
the new roles, including the CI credential's issue reach.

Deliverable: the suites of identity, auth, project, tracker, work, integration, time, staffing, crm,
billing, provisioning and the top-level demo-seed tests pass with every `// 025: was Viewer` marker
resolved; MemberReachTest's tracker, board, release and time cases and CredentialReachTest's AC11 and
AC12 cases pass.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend", "Run the gates on shanks").
2. The plan: §2, §3, §4, D3, task B3, and "Close-out — every task".
3. backend/src/test/java/com/tcms/acceptance/tworoles/MemberReachTest.java and CredentialReachTest.java
   (read-only).

Do:
- Fix each failing test in the eleven modules on the new roles; resolve Viewer markers as B2 did.
- Identity tests asserting Test Engineer → Test Lead deltas (EffectiveRoleNamesTest,
  PermissionEvaluatorTest, RoleGrantEndpointTest) restate Member → Manager; ProjectMemberEndpointTest
  and GET /roles tests assert the eight role names.
- Rewrite comments in these modules naming a retired role as current.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- A repository interface needs @Transactional(readOnly = true) or RLS reads return zero rows silently.
- CredentialReachTest's AC13 cases stay red on 501 until B4 — expected.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in B3: grant rules, invitations, first Manager, CI-credential endpoints (B4).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.identity.*' --tests 'com.tcms.auth.*' --tests 'com.tcms.project.*' --tests 'com.tcms.tracker.*' --tests 'com.tcms.work.*' --tests 'com.tcms.integration.*' --tests 'com.tcms.time.*' --tests 'com.tcms.staffing.*' --tests 'com.tcms.crm.*' --tests 'com.tcms.billing.*' --tests 'com.tcms.provisioning.*' --tests 'com.tcms.DemoSeedReportTest' --tests 'com.tcms.schema.SeedDataTest' --tests 'com.tcms.architecture.*' --tests 'com.tcms.acceptance.tworoles.MemberReachTest' --tests 'com.tcms.acceptance.tworoles.CredentialReachTest' jacocoTestReport"
Then the branch floor over the classes you changed. Do not run the unfiltered suite.

Commit: `refactor(permissions): remaining modules on two project roles (025 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — grants, the last Manager, invitations, first Manager, project CI credentials (be-java, be)

````
Depends on: B3
Agent: be-java · Stack: be

You are `be-java`. Task B4 of docs/plans/025-two-project-roles.md: build the new behaviour behind the
five stubs and firstManagerId.

Deliverable: the five stubbed operations and firstManagerId behave as plan §3 states; every Q1 test
passes; B4's unit tests cover RoleGrantService's new branches, ProjectInviteService,
ProjectCreateService's first-Manager path and the CI-credential service at ≥ 80% of branches.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend", "Run the gates on shanks").
2. The plan: §3 (every bullet), §4, task B4, and "Close-out — every task".
3. docs/specs/2026-12-12-two-project-roles-design.md: `## Error handling`, `## API surface`
   (`### Validation & error contract`).
4. backend/src/main/java/com/tcms/identity/RoleGrantService.java, MembershipInviteService.java,
   ApiTokenService.java, AssistantService.java (the fixed-role issuing pattern);
   backend/src/main/java/com/tcms/project/ProjectCreateService.java; api/Problem.java.
5. backend/src/test/java/com/tcms/acceptance/tworoles/*.java (read-only).

Do:
- RoleGrantService: one direct grant per grantee per project (409 already-on-project, also mapped from
  the unique index); Manager to people on a project only (400 on roleId); change(assignmentId, roleId)
  for PATCH; the last-Manager lock (SELECT … FOR UPDATE on the project row) and count on change and
  revoke, for every caller.
- ProjectInviteService + ProjectInvitationController: extract MembershipInviteService's find-or-create
  into a method both call; gate on project:members before reading the body; grant Member in the same
  transaction; identical responses for new and existing addresses.
- ProjectCreateService: firstManagerId (default caller), validated as an ACTIVE or INVITED company
  member, granted in the create transaction through identity's grant service.
- CI credentials: issue/list/revoke Automation Service tokens bound to the path's project, owner =
  caller, optional expiresAt, secret once; another project's or a non-Automation-Service token is 404.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- MembershipRemovalService must NOT go through the last-Manager check (AC7).
- The disclosure rule: the invitation response may not differ for an address that exists in another
  company (UserInvitationEndpointTest.Disclosure is the pattern).
- project → identity calls are allowed (identity is a foundation module); the reverse is not.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in B4: screens (FE2); CLI/MCP verbs for these endpoints (none are added).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.acceptance.tworoles.*' --tests 'com.tcms.identity.*' --tests 'com.tcms.project.*' --tests 'com.tcms.schema.SeedDataTest' --tests 'com.tcms.architecture.*' jacocoTestReport"
Then the branch floor over the classes you created or changed. Do not run the unfiltered suite.

Commit: `feat(identity): last Manager, project invitations, first Manager, project CI credentials (025 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the client, CLI and MCP server on the new keys (tooling-engineer, ts)

````
Depends on: S1, B4
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/025-two-project-roles.md: move @tcms/client,
@tcms/cli and @tcms/mcp onto the 11 keys and the new role names.

Deliverable: no string under packages/*/src names a retired key or role (struck history in comments
aside); npm run build and the packages tests pass; the MCP server's refusal text and tool filtering
name the new keys.

Read, in this order:
1. CLAUDE.md (the packages commands; "Test-harness rules").
2. The plan: §2, §4, task T1, and "Close-out — every task".
3. packages/mcp/src/reads.ts, writes.ts, instructions.ts, core/refusal.ts; packages/cli/src/writes.ts;
   packages/client/src/core/processes.ts and shapes.ts.

Do:
- Apply plan §2's mapping; where a tool was filtered by two keys now mapped to one, keep one.
- The refusal names the missing permission and, for a Member, says a Manager holds it.
- Add packages/client/src/test/retiredKeys.test.ts: fails on any retired key or role string in
  packages/*/src outside comments.
- Rewrite comments naming a retired role as current (tierClaims.test.ts reads them).

Traps:
- `npm run build` from packages/ (not --workspaces): the order client → cli → mcp matters.
- The schema copy in packages/client was regenerated by C1; do not hand-edit it.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in T1: the web app (FE1, FE2).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R packages "npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces"
Then `npx vitest run --coverage --coverage.reporter=text --coverage.include=<each changed src file>` per
workspace.

Commit: `refactor(packages): client, CLI and MCP on two project roles (025 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — the web app gates on the new keys (fe-react, fe)

````
Depends on: C1, B4
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/025-two-project-roles.md: every permission gate in the web
app checks the 11 keys.

Deliverable: frontend/src/lib/permissions.ts lists the 11 PROJECT keys in their areas and
SeedDataTest.areasMatchTheSpa passes against it; every useCan and PermissionGate site checks its new key;
a Member is shown no Manager-only control (AC2); npm run build, npm run lint and the affected Vitest
files pass.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules", the frontend commands).
2. The plan: §2, §4, task FE1, and "Close-out — every task".
3. frontend/src/lib/permissions.ts, src/auth/useCan.ts, src/test/permissions.ts, src/test/fixtures.ts,
   src/app/nav.ts from line 400.

Do:
- lib/permissions.ts: the 11 keys with area and description (its `satisfies` makes a miss a compile
  error).
- Script the mapping over frontend/src (never src/api/schema.d.ts); fix the build; collapse duplicate
  gates.
- src/test/permissions.ts: Member, Manager, Agent, Automation Service sets; tests on retired roles take
  the new ones; Viewer-shaped refusal tests decided as their backend twins were in B2/B3.
- Settings rail: Imports on project:contribute; Notifications and Issue tracker on project:settings.
- Add frontend/src/test/retiredKeys.test.ts (T1's twin over frontend/src).
- Rewrite comments naming a retired role as current.

Traps:
- THE gate is `npm run build` (tsc -b), not `tsc --noEmit`.
- Never build your own QueryClient in a test; use createTestQueryClient.
- A test whose render trips an error boundary fails unless it says why.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in FE1: the new screens (FE2).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R frontend "npm ci && npm run build && npm run lint && npx vitest run src/auth src/lib src/features/admin src/features/settings src/features/cases src/features/plans src/features/board src/features/tracker src/features/releases src/features/projects src/app"
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.schema.SeedDataTest'"
Then the Vitest branch floor over lib/permissions.ts, auth/useCan.ts and each file you changed by hand.

Commit: `refactor(web): gates on the 11 project keys (025 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — People, CI credentials, first Manager, company grants, role reference (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/025-two-project-roles.md: the screens of two project roles.

Deliverable: S1 People at /projects/:projectId/settings/people (with /projects/:projectId/access
redirecting there), S2 Add people, S3 Invite by email, S4 CI credentials, S5 Create CI credential, the
first-Manager picker on the create dialog, the trimmed company grant dialog and the six-role reference
exist and pass RTL tests citing AC4–AC10, AC13 and AC17, including J1–J5 as journey tests.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules").
2. The plan: §3, §4, D6, task FE2, and "Close-out — every task".
3. docs/specs/2026-12-12-two-project-roles-design.md: `## Experience` (all subsections).
4. frontend/src/features/admin/ProjectAccessPage.tsx, roleAccess.ts, GrantRoleDialog.tsx,
   IssueTokenDialog.tsx, RoleReference.tsx; frontend/src/features/projects/ProjectCreateDialog.tsx;
   the admin file in src/api/queries/ and keys.ts.

Do:
- Hooks: useProjectPeople, useChangeGrant (PATCH), useInviteToProject, useProjectCiCredentials,
  useCreateCiCredential, useRevokeCiCredential — keys in keys.ts, timeout budget on each.
- S1 on roleAccess.ts's partition: direct, team, from the company (Member on every project), Company
  Admins; Make Manager / Make Member / Remove (none on company rows); no-Manager banner; 409
  last-manager inline on the row via describeError.ts.
- Copy for last-manager and already-on-project in lib/describeError.ts; role labels in lib/labels.ts.
- S4/S5 reuse IssueTokenDialog's secret-shown-once pattern.
- Create dialog: first-Manager picker prefilled with the caller.
- Company grant dialog: Member (on every project) and company roles only; no Manager company-wide.
- Role reference: six roles + Assistant + CI credential, derived from the catalogue.
- Settings rail: People for everyone; CI credentials on project:members.
- Test ids exactly as the spec's `### Screens` name them.

Traps:
- Every fetch double is checked against openapi.yaml; anchor path-keyed mock arms
  (/^\/projects\/[^/]+\/ci-credentials$/) so a sub-resource isn't caught by a prefix.
- No sx, no CSS-in-JS, no second stylesheet; components from src/components/kit and ui.
- Set TCMS_LOCAL_DIR for tcms-remote (plan §4).

Not in FE2: a browser e2e suite (D6).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R frontend "npm run build && npm run lint && npx vitest run src/features/settings src/features/admin src/features/projects src/app"
Then the Vitest branch floor over every file you created or changed.

Commit: `feat(web): People, CI credentials and first Manager (025 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (fe-react, fe)

````
Depends on: FE2, T1, B4, TD2
Agent: fe-react · Stack: fe

You are `fe-react`, running plan 025's gate task: the whole set once across all three stacks, fixing
what it finds in any of them.

Deliverable: on shanks, the full backend build (compile with -Werror + every test, Q1 included), the
frontend build, lint and full Vitest run, and the packages build, lint, tests and release pack are
green; the ≥ 80% branch floor holds over the plan's changed files in each stack; TD1's Definition of Done
is checked line by line; J1–J5 are walked on the lab or listed as unverified in Status:.

Read, in this order:
1. CLAUDE.md (all of "Commands", "What CI does and does not run", "Test-harness rules").
2. docs/specs/shanks-runner-details.md.
3. The plan: §4, D3–D7, every task's As built note, task G1, and "Close-out — every task".
4. docs/test-plans/025-two-project-roles.md — its Definition of Done.

Gate (this is the last runnable task, so it runs the whole set once more across the plan, in run order):
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew build jacocoTestReport"
  R packages "npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel025"
  R frontend "npm ci && npm run build && npm run lint && npm run test:run"
Then the coverage floor: JaCoCo CSV rows for the changed Java classes; Vitest --coverage with one
--coverage.include per changed frontend and packages source file. The changed list is
  git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/025-two-project-roles.md)" HEAD
Fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then
the whole set once to close. Never rerun the whole set to check one fix.

Also:
- tierClaims.test.ts and citedFiles.test.ts failures are comments in any tree: fix them where they are.
- `grep -rn "025: was Viewer" backend/src/test` must print nothing.
- Re-seed the lab (`seed-demo-data`) and walk J1–J5, or list each as unverified.

The acceptance tests a `Q` task wrote are the spec, and they are **read-only** to every later task except the gate. Never edit, skip, delete or weaken one: not its assertion, its data or its timeout. A test you believe is wrong is a dated `D<n>` with both readings, and it stays red; the gate task resolves it with the user.

Traps:
- `BUILD FAILED` with "Could not write XML test results" and zero assertion failures is the fd limit,
  not a red suite.
- A failure that moves between runs is an isolation defect — fix it, never retry until green.
- Backend fixes: repository interfaces need @Transactional(readOnly = true); -Werror is on.

Not in G1: feature work; product documentation (DOC1).

Commit: `test: plan 025 whole-set gate green (025 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/025-two-project-roles.md: document what plan 025 landed,
from the code, and file the plan.

Deliverable: the access-and-roles guide in docs/business-model/ and docs/features.md describe what this
plan landed — two project roles, Member on every project, the last-Manager rule, inviting onto a
project, the assistant's and the CI credential's reach, People and CI credentials under Settings — and
docs/deliveries/025-two-project-roles.md states what people can do now, what works differently and which
acceptance criteria were not delivered.

Read, in this order:
1. CLAUDE.md.
2. The plan: every task's As built note, task DOC1, and "Close-out — every task".
3. docs/specs/2026-12-12-two-project-roles-design.md: `## Goal`, `## Acceptance criteria` (purpose,
   not evidence).
4. docs/business-model/INDEX.md, the access area guide it names, docs/business-model/glossary.md
   (2026-12-12 section), docs/features.md's roles and admin sections.
5. The code at HEAD: backend/src/main/java/com/tcms/identity/, frontend/src/features/settings/ and
   features/admin/.

Do:
- Update the guides in place from the code; what the plan intended and did not build goes in the
  delivery note's Not delivered table.
- Fill the glossary's "Called in code" for the 2026-12-12 terms.
- Screenshots from the lab (non-production; logins are in the owner's password manager, never in the
  repo); without the lab, `**Screenshots:** pending` and say so in Status:.

Traps:
- Guides carry no tags, file:line or code names (rules/product/business-model.md).
- You delete the last prompt block, so you file the plan (Close-out step 8).

Gate: own tests — the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: two project roles — guides and delivery note (025 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
