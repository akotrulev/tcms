# 034 — Two project roles — plan (2026-12-12)

**Goal:** A project has a Manager and Members and nothing more. Viewer, Test Engineer, Test Lead and
Project Manager are retired, and the project permission catalogue shrinks from 59 keys to 11. Managers
invite people by email, keep at least one Manager on every project, and issue their project's CI
credentials. An assistant does Member work only, and a CI credential may also create, edit and comment
on issues. Spec: `docs/specs/2026-12-12-two-project-roles-design.md` (system plan 024, F1).

**Status:** Built and documented (2026-12-20): two project roles, the 11 keys, the people and CI-credential
endpoints and screens, the client, CLI and MCP server, the access guide, `docs/features.md` and the delivery note
(`docs/deliveries/034-two-project-roles.md`). The whole set passed once, in G1: all three stacks, the ≥ 80% branch
floor over the plan's code (D44) and the telemetry smoke. **Not delivered:** AC12's clause that confines a CI
credential's new cases to a quarantine folder, since no such folder or rule exists (D20); AC16 under default
settings, where review is off and nothing refuses approving your own work (D21), and with review on the refusal is
against the submitter, not the author; AC11 in part, the assistant's tools not offering approval (D37). Red, and
expected: `QuarantineRuleTests` (D20) and `ExportTablesTests` (D27). Waiting for the owner: the test plan's §12,
OQ1–OQ9, each accepted on its default (D17, D18); D20, D21 and D27; two readings B4 took (D29, D32); whether the
assistant may approve over REST (D37); two on-screen sentences about credential reach (DOC1's As built).
**Unverified:** neither the CLI nor the MCP server was run against a live backend; the new screens were not looked
at in the dark theme; J1–J5 were walked on the local stack, not the lab; the guide's screenshots are pending.
**Still to do outside this plan:** merge `master` into the plan's branch (G1's As built). Existing instances (the lab
included) must be rebuilt or re-seeded (system plan 024 D5; D15). Re-based on the .NET backend on 2026-12-16 (D8;
system plan 024 D25).

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC17. UI journeys J1–J5 are proven by
Vitest + RTL tests in FE2, not by a browser e2e suite: the repository has none, and building one is
not this plan's work (D6).

---

## 1. What already exists, and what is missing

The `Today` column was read in the Java backend on 2026-12-12. The port copied that code class for
class (plan 025 D18), so each class named here is in `backend/src/Tcms.<Module>/` under the same name
once the rewrite has cut over (§4).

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
| ~~Branch coverage measurable for Java~~ → not needed since 2026-12-16 (D8): the .NET solution measures it with coverlet and reportgenerator (§4) | ~~No JaCoCo in `backend/build.gradle.kts`~~ | — |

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
says the old key keeps its C# or TS name only if renaming would touch more than its own file; its
value changes. A comment that names a retired role or key as current is rewritten or struck through
(`~~Test Lead~~ → Manager`), because `packages/client/src/test/tierClaims.test.ts` reads comments.

## 3. The roles and the rules

- **Fixed ids.** B1 assigns fixed UUIDs to Manager and Member in V16 and exposes them as
  `Role.ManagerId` and `Role.MemberId` in `Tcms.Identity`. It removes the constants of Viewer, Test
  Engineer, Test Lead and Project Manager.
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

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"; D8). ~~Every gate runs on shanks
through `~/bin/tcms-remote`~~ → superseded 2026-12-16. Docker must be running: the integration suite
boots Postgres 17 through Testcontainers.

**The backend is the .NET one.** This plan is built after the rewrite has cut over (plan 033), which
deletes the Java tree and renames `backend-dotnet/` to `backend/` (plan 025 §3, row 9). Every
`backend/…` path in this plan is that tree; a task that finds the rename not done reads it as
`backend-dotnet/…` and says so under As built. A Java class this plan names kept its name in the port
(`RoleGrantService`), and a test class took a plural (`SeedDataTest` → `SeedDataTests`): find one with
`grep -rl "class RoleGrantService" backend/src`.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test --no-build tests/Tcms.Identity.UnitTests                     # one project per call (MSB1008)
dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.SeedDataTests"
(cd ../frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/settings)
(cd ../packages && npm ci && npm run build && npx vitest run --root client src/test/matrixCopies.test.ts)
```

One gate runs at a time; this plan runs sequentially (`CLAUDE.md`, "Running work in parallel — don't").

**The inner loop (2026-12-20, D9).** Inside a task, each edit is checked by the narrowest command
that can fail on it, and the task's `Gate:` runs once, whole, at close (`engineering:quality-constraints`
→ "The inner loop", and its `references/inner-loop.md`):

- **.NET:** `dotnet build Tcms.slnx` once, then `dotnet test --no-build tests/<Project> --filter
  "FullyQualifiedName~<Class>"` for the class being changed. A `dotnet test` without `--no-build`
  builds again, which is why every gate in this plan passes it after its build.
- **TypeScript:** `npx vitest related --run <changed source files>` from the workspace being changed
  (in `packages/`, with `--root client`, `--root cli` or `--root mcp`).
- **At close:** the task's `Gate:` exactly as written — whole-solution `dotnet format
  --verify-no-changes`, the filtered suites, the coverage floor. A scoped run never stands in for it.
- **Output goes to a log file, read by its tail, never into a pipe:**
  `dotnet build Tcms.slnx > /tmp/034-<id>-build.log 2>&1; tail -40 /tmp/034-<id>-build.log`. MSBuild
  leaves its worker nodes running for reuse, they inherit the pipe, and `dotnet build … | tail` never
  returns.
- **Integration tests stay filtered by namespace** (`--filter "FullyQualifiedName~…"`), not by the
  `[Category("<area>")]` tag the reference prefers: the suite's fixtures carry no NUnit categories, and
  tagging them is not this plan's work.

**Coverage floor (.NET).** Coverlet and reportgenerator are already in the solution (plan 025 §4):

```bash
dotnet test --no-build tests/Tcms.Identity.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*RoleGrantService.cs;+*Role.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

**TypeScript:** `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**Telemetry.** The .NET backend exports traces, metrics and logs (plan 026 O2). B4's new endpoints
take their span and metric names from plan 026's naming scheme, and G1 runs the telemetry smoke
(`deploy/local/smoke.sh`, plan 026 O1) for them.

**What a halfway stop leaves:** each landed task's own tests green on its files. Between B1 and B3
most backend suites are red, because the seed holds the new keys while check sites still name old ones.
Between B3 and FE1 the web app gates on keys the server no longer serves. The whole suite has not run,
and the Q1 acceptance tests have not run together, until G1.

## Decisions

**D1 — The spec file is dated, not numbered.** `docs/specs/` in this repo names files
`YYYY-MM-DD-<name>.md`; the plugin's `NNN-` default would be the only numbered file there. Cost: none.

**D2 — One migration, `V16__two_project_roles.sql`, drops and re-seeds without carrying grants
over.** System plan 024 D5 allows it. Cost: every instance is rebuilt or re-seeded after B1.

**D3 — The backend's test projects are rewritten in B1 only as far as they must compile.** Removing the
four `Role` constants breaks compilation of the test files that name them, and `dotnet build
Tcms.slnx` compiles every test project (~~about 90 test files; Gradle compiles the test source set
whole~~ → re-based 2026-12-16, D8: count them with `grep -rl` at B1). B1 maps the Test Engineer
constant to `MemberId` and the Test Lead and Project Manager constants to `ManagerId` by script. Each
use of the Viewer constant becomes `MemberId` with a `// 034: was Viewer — B2/B3 decide` marker. B2 and B3 then decide each marked test per module: a refusal moves to a person off
the project or to a Manager-only action, and the marker goes. Cost: tests that asserted a Viewer
refusal are red from B1 until B2 or B3.

**D4 — ~~Gates run on shanks through `~/bin/tcms-remote`, with `TCMS_LOCAL_DIR` set to the worktree.~~**
→ superseded 2026-12-16 (D8): the owner's standing directive changed that day and gates run locally
(`CLAUDE.md`, "Run the gates locally"). The old reasoning, kept: the project's `CLAUDE.md` won over the
plan format's local-gate rule, at the cost of one shared remote tree.

**D5 — Q1 is written in the repository's own API test harness, not a second one.** On .NET that is
`backend/tests/Tcms.IntegrationTests` (NUnit, Testcontainers Postgres 17, `TcmsAppFactory`, `ApiClient`
and `Seed` under `Harness/`, plan 025 D10), which every backend integration test uses (~~JUnit 5 +
`IntegrationTestBase`, not RestAssured + TestNG~~ → re-based 2026-12-16, D8). Cost: none;
`qa-api-dotnet` follows the existing harness.

**D6 — No browser e2e suite is built; the UI journeys are RTL tests in FE2.** The repository has no
Playwright or Selenium harness, and the frontend's convention is Vitest + RTL against contract-checked
fetch doubles (`CLAUDE.md`, "Test-harness rules"). Cost: J1–J5 are not walked in a real browser by an
automated test. G1 records a manual walk on the lab, or lists it as unverified.

**D7 — The gate task is `fe-react`, as plan 023's C1 was.** It runs all three stacks' suites and fixes
what it finds in any of them. Cost: a backend failure found there is fixed by a frontend-specialist
session. G1's prompt carries the backend traps.

**D8 (2026-12-16) — The plan is re-based on the .NET backend; nothing in it is built in Java.** The
owner's call (system plan 024 D25): the Java backend is being replaced (plans 025–033), and a feature
built in Java would be ported at once. What changed here: B1–B4 run as `be-dotnet` and Q1 as
`qa-api-dotnet`; V16 goes to `backend/db/migrations/` and is applied by the migrator, DbUp (plan 025
D5); the C# contract models are a third generated copy, regenerated in B1; the five new operations
need no hand-written stub, because the contract stub table answers them `501`; acceptance tests live
in `Tcms.IntegrationTests`; coverage is coverlet, so the JaCoCo step is gone; gates run locally (D4);
G1 also runs the telemetry smoke. What did not change: the spec, the catalogue and the rules (§2, §3),
the contract, and the TypeScript tasks. Cost: the plan waits for plan 033, and names .NET files by the
class names the port kept, which each backend task confirms against the tree before it edits.

**D9 (2026-12-20, C1) — `firstManagerId` is on `ProjectInput`.** The spec and task C1 name
`ProjectWriteRequest.firstManagerId`; the contract has no such schema, and the body of `POST
/projects` is `ProjectInput`. Cost: none. B1 and B4 read `ProjectInput.FirstManagerId`.

**D10 (2026-12-20, C1) — `ProjectInvitation` and `CiCredential` are written out, not composed.** The
spec says "`RoleAssignment` plus `status`, `required` on every field" and "`ApiTokenView`'s fields".
`allOf` over `RoleAssignment` left `team`, `projectId` and `projectName` optional in the generated
TypeScript; a bare `allOf` over `ApiToken` would give the generators an alias rather than a type. Cost:
a field added to `RoleAssignment` or `ApiToken` does not reach these two by itself.

**D11 (2026-12-20, C1) — The operation descriptions still name the retired keys; T1 rewrites them.**
C1's list covers the enums, the new schemas and operations, and the Test Lead wording of
`/role-assignments`. About 230 other lines of `openapi.yaml` still say which old key an operation
requires. `packages/mcp/src/writeConformance.test.ts` compares each tool arm's permission with the
`Requires` sentence of the operation it calls, so the prose has to change in the same task as the
tool gates. Cost: until T1 the contract's prose and its `PermissionKey` enum disagree.

**D12 (2026-12-20, S1) — S1 touched `tierClaims.test.ts`.** The plan leaves it to G1. Its role table
is typed by `roleMatrix.ts`'s columns, and S1's gate typechecks it, so renaming the columns made S1
change that table, the tier-phrase subject and three catalogue assertions. It was not run. Cost: G1
checks the new `Manager` / `Member` / `Agent` spellings against real prose, which nothing has done.

**D13 (2026-12-20, S1) — The old project matrix moved to roles spec §A8 instead of being struck
through in §A3.** S1 says superseded text is struck through. Both parsers of §A3 (`roleMatrix.ts`, the
backend's `PermissionDocuments`) read every table between `### A3.` and `### A4.`, struck or not, so
the old tables moved verbatim, under struck headings, outside that span. Cost: a reader follows one
pointer to see the old cells.

**D14 (2026-12-20, B1) — V16 does not delete every token of a retired role.** The spec and task B1
say to delete them. `test_execution.executed_by_token` and `audit_event.actor_token_id` reference
`api_token` without a cascade, so deleting a token that history names would fail the migration on a
used instance, or lose who acted. Such a token is moved to `Automation Service` and revoked, so it
authenticates nobody; the rest are deleted. `invoice_line.role_id`, which the spec does not name, is
set to null, and the line keeps its label and money. Cost: a revoked token shows as
`Automation Service`, not the role it had.

**D15 (2026-12-20, B1) — Two gate lines name tests that are not where they say.** `~DemoSeed`
matches no integration test: the class is `SeedDemoDataTests`. `ContractRouteTableTests` has been in
`Tcms.ContractTests`, not `Tcms.Server.UnitTests`, since 033 C1. B1 ran both where they are.
`SeedDemoDataTests` is red (32 of 37) until B2, because the seeder drives services whose check sites
still name retired keys; on a throwaway copy with §2's mapping applied to `backend/src` it passed 37
of 37. B3's and B4's prompts are corrected. Cost: B1 lands with `seed-demo-data` failing.

**D16 (2026-12-20, B1) — A check on a retired key answers `500`, not `403`.** Task Q1 expects `403`.
`PermissionSet.Has` throws on a key the catalogue does not hold, and `TcmsExceptionHandler` answers
`500`. B1 changes no check site, so Q1 records `500` for those endpoints. `firstManagerId` is not a
`501` either: `POST /projects` accepts it and ignores it. Q1's prompt is corrected. Cost: until B2 a
`500` can hide another defect behind it.

**D17 (2026-12-20, TD1) — B4 also changes what `GET /role-assignments` returns.** The plan and the
spec's endpoint map leave the read as it is, and the spec's screen matrix builds People on it. The code
returns only the grants the caller may administer (`AdminDirectory.ListRoleAssignmentsAsync`), so a
Member gets `[]` and a Manager no company-wide row: AC17 and AC9 cannot be met. It also lists, and plan
§3's count would include, the kept grants of members removed from the company, so AC6 could be bypassed
and AC7's "no Manager" would never show. Default: `project:read` on a project reads its grants,
company-wide grants are read by anyone on at least one project, a removed member's grant is neither
listed nor counted, and writes are gated as before. Cost: the list no longer means "what you may
revoke", so every screen that lists it gates revoke row by row.

**D18 (2026-12-20, TD1) — The last-Manager rule meets the older self-lockout.** `RoleGrantService`
refuses with `400` a revoke that removes the caller's own right to revoke. Plan §3 and J3 need
`409 last-manager` when the only Manager acts on themselves; the spec is silent on a Manager acting on
themselves while another exists. Default: the sole Manager gets `409`; otherwise `DELETE` of one's own
grant stays `400`, as the contract says, and `PATCH` to Member is `200`, the contract listing no
refusal. Only the `409` is tested. Cost: the two verbs differ until the owner decides.

**D19 (2026-12-20, TD1) — AC17 and the people refusals sit in `ManagerReachTests`, not
`MemberReachTests`.** Task Q1 puts AC17 in `MemberReachTests`, which B2 and B3 gate; both need B4 (D17
and the stubs). Cost: the class names follow the gates, not the criteria.

**D20 (2026-12-20, TD2) — There is no quarantine rule in the code.** The spec (`### Roles`, AC12) and
plan §2 say a CI credential's `case:create` is confined to the quarantine folder by a rule in code, left
unchanged. The code has no such rule and no quarantine folder: `CaseCreateService.cs:21-23` says the
qualifier is not enforced, and create, clone and feature import check `case:create` alone, so the
credential adds cases anywhere. Default: no task builds the rule or invents a folder; Q1 writes the
refusal as AC12 states it, in a class of its own that no B gate names, and it stays red. Cost: AC12 is
not fully delivered until the owner says what the quarantine folder is (suite cases `TC-ROLE-046`, `047`).
**Resolved 2026-12-20 by the owner:** the quarantine clause is dropped from AC12, not built. `QuarantineRuleTests`
is deleted; `TC-ROLE-046` and `047` are withdrawn; a CI credential adds a case to any suite.

**D21 (2026-12-20, TD2) — The self-approval refusal needs review switched on.** AC16 says that with the
switch on (the default) a Member cannot approve their own work. The refusal applies to an open review
only (`ReviewService.cs:95-113`), and review of cases, suites and plans is off by default, so under
default settings nothing refuses. Default: Q1 turns review on for the subject type and asserts nothing
about the default settings. Cost: the default-settings reading of AC16 is untested (`TC-ROLE-030`) until
the owner decides.

**D22 (2026-12-20, Q1) — Not every Q1 test is red.** The task says every test runs and fails for its
recorded reason. 15 pass on arrival and a concurrency test passes about one run in three: they assert what
the code already does, or a race it loses only sometimes. Built: they stay as guards, listed under Q1's As
built, and no assertion was bent to redden one. Cost: their passing says nothing about B2–B4. The task
block also expected `501` for `firstManagerId` and `403` for a retired key; the code ignores the first and
answers `500` to the second (B1's note).

**D23 (2026-12-20, B2) — A read-but-not-write refusal is signed in as Automation Service.** D3 and task B2
give a Viewer test three ends: off the project (`404`), a Manager-only refusal, or the Member allowed. None
of the three keeps what most of those tests guard: a write gated like a read answers `403`, not `200`. No
project role reads without contributing except `Automation Service`, so the case, plan, document, suite and
bulk-assign seeders grant the former Viewer that role (`Reader` in the harness) and the `403` tests stand.
`case:create`, `result:submit` and `issue:write` are held by every project role, so a test refusing those now
uses somebody off the project, or was removed where a test already covered that. Cost: no project principal
is refused those three, and `needs case:create` in feature import, "You do not have permission to record
results in this project." and the schedule's lost-grant sentence are reached by no shipped role.

**D24 (2026-12-20, B2) — One key removed distinctions people could see.** The mapping merges edit with
approve, view with export, and suite with library, so B2 removed the code that told them apart rather than
checking `project:contribute` twice: the two "Only a test lead …" bulk sentences and `LifecycleLadder`'s
price of an edge; `BulkCommand.Permission`; the per-subject review keys. A Member may now approve a case,
suite or plan, take an approval back and override the run approval gate. Feature import answers
`needs project:contribute for suite '<name>'` and `… for the Background`; "Ask a test lead …" reads "Ask a
Manager …"; the demo company's two job titles are `QA Lead` and `QA Engineer`. Cost: `openapi.yaml`'s
feature-import prose (T1) and a frontend fixture (FE1) still quote the old sentences.

**D25 (2026-12-20, B2) — The retired-key rule does not read copied comments.** The task says no string in
`backend/src` names a retired key or role. No string does. Comments in `*.g.cs` copy the contract's prose
and comments in scaffolded entities copy the database's column comments; neither may be edited by hand, so
`RetiredPermissionKeysTests` reads only their code. Cost: the contract's are cleared when T1 rewrites the
prose and regenerates (D11); the column comments stay until a migration restates them, which no task does.

**D26 (2026-12-20, B3) — Some tests stage grants that B4's API will refuse.** §3 allows Manager for people on
one project only. `PermissionEvaluatorTests`, `OrgChartEndpointTests` and `ProjectEndpointTests` still write a
company-wide or team Manager row, through `Seed`. One reading: a test stages only what the product can create.
The other, taken: the evaluator and the org chart read whatever rows exist, and with only two project roles
these rows are how the override of one grant by another is observed. Cost: those cases prove behaviour on data
no API call produces after B4.

**D27 (2026-12-20, B3) — One Provisioning test stays red.** B3's deliverable says the Provisioning tests pass.
`ExportTablesTests.Should_WalkOrExcludeEveryTableAndNeverBoth_…` was red before this plan and waits for the
owner's decision (CLAUDE.md "Commands"; plan 033 D47, D60), so B3 left it.

**D28 (2026-12-20, B4) — `Tcms.Project` asks through a port of its own.** Task B4 and its prompt say the
first Manager is granted through `Tcms.Identity`'s public grant service, a reference `Tcms.ArchitectureTests`
allows between foundation projects. `Tcms.Identity` already references `Tcms.Project`, so the reference back
would be a cycle and does not build. `Tcms.Project` declares `IProjectManagers` and `RoleGrantService`
implements it; the grant and its audit row still join the create's transaction.

**D29 (2026-12-20, B4) — A creator who is no member names no first Manager and none is granted.** §3 says
`firstManagerId` defaults to the caller and must be an `ACTIVE` or `INVITED` member, otherwise `400`. An
Instance Admin with no membership creating a project without it is both: read one way it is a `400`, read the
other (`ProjectCreateEndpointTests`, green since plan 026) a `201`. The code answers `201` and grants nobody,
so that project has no Manager until somebody who reaches it grants one. A grant for a non-member would count
for nothing. A named non-member is still `400`. For the owner to overrule.

**D30 (2026-12-20, B4) — The demo seed invites before it creates projects.** No task mentions the seeder.
With `firstManagerId` defaulting to the caller, its admin became Manager of all five demo projects, which
changed the seeded grants and vertex's invoice (3 `SeedDemoDataTests` red). The seeder now invites first and
names the plan's Manager for each project. Its report no longer prints a "Manager on a project" line for
those people: the grant already exists when the grants are made.

**D31 (2026-12-20, B4) — The branch floor is read from unit and integration runs merged.** The prompt asks
for unit tests covering the new branches at ≥ 80%. Most of them are behind a `DbContext`, which the .NET test
rules forbid substituting, and there is no in-memory lane. Unit tests cover the branches that need no
database; the rest are the integration suite's.

**D32 (2026-12-20, B4) — An invitation gives a returning person their old grant back.** §3 has an invitation
return an existing direct grant unchanged, and D17 keeps a removed member's row. Together, inviting somebody
who was removed restores the role they held, Manager included, not Member. The inviter holds
`project:members`, so it gives nothing they could not give. For the owner to overrule.

**D33 (2026-12-20, T1) — The result arm names the key a refused caller lacks.** §2 sends `result:submit`
to itself, and the arm of `tcms_record_result`, `tcms result record` and the `result` shape declared that
key. Since §2 the execution PATCH also costs `project:contribute`, and the one role that lacks that,
Automation Service, holds `result:submit`, so a refusal naming the old arm's key would ask for something
already held. The arm names `project:contribute`; the gate keeps both.

**D34 (2026-12-20, T1) — Two tools have two keys and two audiences.** The task says a tool filtered by two
keys that map to one keeps one. `tcms_write_backlog` (rank, labels) and `tcms_write_release` (edit,
publish) end with two keys that a Member and a Manager split, so an `all` gate would hide ranking and
release edits from every Member. Both are `any` gates that say per credential which actions work.
`tcms_review_verdict` and `tcms_write_issue` are the opposite case: one key, so their narrowing and
`ToolArm.permissionFor` are gone.

**D35 (2026-12-20, T1) — The client now names one role.** Spec §4.5 of the tool surface kept role names out
of refusals, because the catalogue is not readable by a project credential. The task asks for "a Manager
holds it", so `@tcms/client` carries the five keys of roles spec §A4 (`MANAGER_ONLY_PERMISSIONS`), a test
compares them to §A3, and the 403 copy and the MCP server's instructions name the Manager for those keys only.

**D36 (2026-12-20, T1) — Two files may quote retired names.** `retiredKeys.test.ts` reads string, template and
pattern literals through the TypeScript parser. It exempts itself (the list) and `tierClaims.test.ts` (its
reader is tested on the sentences it was written to catch).

**D37 (2026-12-20, T1) — The assistant may approve over REST; the CLI and MCP server still do not offer
it.** Roles spec §A6a gives the assistant's credential `project:contribute`, which approving costs. One
reading: add approve arms and `overrideApprovalGate` now. The one taken: T1 moves keys, not capabilities;
the tools submit and withdraw as before, and their text says "this tool does not approve" instead of
"this credential cannot". For the owner: with *no approving your own work* switched off, nothing else stops
an assistant approving through the API.

**D38 (2026-12-20, FE1) — A disabled reason names no credential.** `askableHoldersOf` left out Instance
Admin only, so it named Automation Service among the people to ask. With `result:submit` it would now name
Agent too. One reading: name every holder. The one taken: a token ceiling cannot be asked, so Agent and
Automation Service are left out, as Instance Admin already was (still named where it is the only holder).

**D39 (2026-12-20, FE1) — One catalogue test stays red on a count of the old catalogue.**
`PermissionCatalogueTests.Should_HoldExactlyTheSpasKeys_When_ComparedWithPermissionsTs` asserts more than 80
keys, as a sign its reader found the map; the catalogue has 41. Its two comparisons with the SPA's map pass.
One reading: the deliverable says the test passes, so lower the bound here. The one taken: it is a backend
file and FE1's stack is `fe`, so it is left for G1, which fixes it.

**D40 (2026-12-20, FE1) — Some refusal tests have no caller left to stage.** "May edit and not approve",
"may write and not publish" and the like are one key now. One reading: keep them on permission sets no role
has. The one taken: each became an allowed case and a refused-reader case, or was removed where its
neighbour already said both, as D23 and D24 did in the backend.

**D41 (2026-12-20, FE2) — A Member sees no People controls at all.** The app's habit is to disable a
refused control and say why. One reading: Add people, Invite by email and the row menu stay, disabled. The one
taken: they are absent, as the spec's "A Member no longer sees the Manager-only controls" and TP-047 say. The
CI credentials page, reached only by address, states the missing permission and reads no list.

**D42 (2026-12-20, FE2) — People reads the grants once, unfiltered.** B4's note has S1 make two reads,
`?projectId=` and the list without it. One reading: both. The one taken: the second already holds every row of
the first, so one read narrowed in the client (`useProjectPeople`) gives the override one snapshot.

**D43 (2026-12-20, FE2) — The role reference is on Teams & roles only, and Add people rarely meets
`already-on-project`.** The old Access & roles page showed the project roles; S1 lists no reference, so People
has none. S2's picker leaves out who the project has already granted, so TP-001's exception reaches the dialog
only when somebody else added them meanwhile; the server's sentence is shown then.

**D44 (2026-12-20, G1) — The floor is read over the code the plan wrote, from C1's parent.** G1's command
filters to every file that changed and counts each whole. Read that way: .NET 83.6%, frontend 73.85%, packages
57.62%, the gap being screens and arms where only a key string or a comment moved. One reading: write tests for
about 840 branches of behaviour the plan did not touch. The one taken: `plan-format` §5's definition of the same
floor, "every file it created, whole, and the methods it changed in files that already existed", generated code
and DTOs left out. The command's base was also wrong: the commit that added this plan file (`af7dff79`) is older
than the .NET cutover and sweeps in plan 033's port, so the base is `842ac55c`, the parent of C1's commit. Cost:
files the plan barely touched keep their low coverage.

**D45 (2026-12-20, G1) — A half-filled expiry issued a credential that never expires.** Found on the walk: a
`datetime-local` with a date and no time answers `''`, both credential forms set `noValidate`, and `''` was
sent as no expiry. Both now refuse it (`lib/dateInput.ts`). `IssueTokenDialog` is older than this plan; one
reading lists it, the one taken fixes it with its twin. Cost: none.

**D46 (2026-12-20, DOC1) — Only the access guide moved to the current guide shape.** The other five area guides
named retired roles as current. One reading: move each into the current shape and re-trace it. The one taken: the
task names the access guide, so their role statements are corrected in place with the old text struck through,
and they stay in the old shape, which `doc-lint.py` does not recognise. Cost: five guides still read as a
developer's notes and cite Java files; a later documenter run has to convert them.

**D47 (2026-12-20, written as D9 on master during the run) — Tasks iterate on the inner loop; every gate builds once and tests with
`--no-build`.** The engineering rules gained an inner loop on 2026-12-19 (skills-library `0d276bd`,
`engineering:quality-constraints`): scoped build and tests while iterating, the whole gate once at close,
long output to a log file. This plan predates it: its prompts named only the close-out gate, every
`dotnet test` after `dotnet build Tcms.slnx` built the solution again, and nothing kept `dotnet` output
out of a pipe, where MSBuild's worker nodes hang it. Now each code prompt carries an "Inner loop"
paragraph, every `dotnet test` in a gate takes `--no-build`, and FE1's backend line builds before it tests.
Kept: what each gate runs and filters, including whole-solution `dotnet format --verify-no-changes`
once per task — a task's gate is its close. Not adopted: the reference's `[Category("<area>")]`
filters; integration filters stay by namespace (§4). Cost: none to what the gates cover. Renumbered at the merge: the run
had already used D9–D46, and it forked before this decision, so no task ran with the inner-loop
paragraph; the prompts it edited were deleted as their tasks landed. Kept as the record.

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
with their 400/403/404/409 responses. Both TypeScript copies are regenerated, and both fixture
factories build the new shapes. The C# copy is B1's (D8).
**Depends on:** —
**Budget:** ~120k. Floor 25k. Skill `tooling:tool-capability-contract` 8k. Spec `## API surface` and
`## Components` 6k; plan §2–§3 4k. `openapi.yaml`'s `PermissionKey`, `Role`, `RoleAssignment*`,
`ApiToken*`, `/users`, `/role-assignments`, `/projects` ~20k. Both fixture factories and
`contractBodies.ts` ~8k. `openapi.yaml` modified 1.5k; two regenerated copies (diff stat only) 2k;
fixtures modified 3k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts)`.
Do not run the unfiltered suites. No backend command runs here: from C1 until B1 the C# contract models
are stale, so `Tcms.ContractGen.Tests` is red and the solution may not compile where C# names a removed
`PermissionKey` member. Record that under As built for B1, and fix none of it here.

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
- **As built (2026-12-20):**
  - `docs/specs/openapi.yaml`: `PermissionKey` has 41 members, 11 of them project keys; `Role.name`
    has the eight names; `RoleAssignmentChange` (`:19360`), `ProjectInvitationInput` (`:19372`),
    `ProjectInvitation` (`:19390`), `CiCredentialInput` (`:18473`), `CiCredential` (`:18494`),
    `IssuedCiCredential` (`:18532`, `allOf` `CiCredential` + `secret`), `ProjectInput.firstManagerId`
    (`:13302`, D9); `POST …/invitations` (`:828`), `…/ci-credentials` (`:870`, `:914`), `PATCH
    /role-assignments/{assignmentId}` (`:8284`).
  - Rules the descriptions add beyond plan §3, for B4: re-granting an identical role is still `200`
    and only a *different* role is `409 already-on-project`; an invitation to somebody who already
    holds a direct grant returns it unchanged; `201` when a link was minted, otherwise `200`;
    revoking a revoked CI credential is `204`; `CiCredentialInput.name` is 1–100 characters and
    `expiresAt` may be null.
  - `ProjectInvitation` and `CiCredential` are written flat, not composed (D10).
  - Both copies regenerated and identical. Fixture factories for the six new schemas in both stacks
    (`aProjectInvitation`, `aCiCredential`, `anIssuedCiCredential`, … / `projectInvitation`,
    `ciCredential`, `issuedCiCredential`, …, plus `role` in `packages/`). `aRole` now defaults to
    `Member`. Type aliases for the six are in `frontend/src/api/types.ts`. `contractBodies.ts` is
    unchanged.
  - `packages/client/src/test/responseCredentials.test.ts` records `IssuedCiCredential.secret` and
    `CiCredential.tokenPrefix` as deliberate.
  - Proof: the gate passed (2 files, 10 tests); with it `responseCredentials`, `matrixCopies`,
    `citedFiles`, `tierClaims` and `schemaFreshness` (6 files and 25 tests in all with
    `shapesContract` and `contractPairing`); `@tcms/client` build and lint. A temporary test put the
    new client factories through the contract walker with no violation, then was removed.
  - **Not run, and expected red:** `npm run build` in `frontend/` fails from here to FE1 (`tsc -b`:
    572 errors, none in `fixtures.ts` or `types.ts`). No `dotnet` command ran. For B1:
    `Tcms.ContractGen.Tests` (stale `ContractModels.g.cs`) and `Tcms.ContractTests` (the route table
    lacks the five operations, and `PermissionKey` no longer matches `PermissionKeys.All`) should be
    red. The solution should still compile until the models are regenerated.
  - **Left naming retired keys:** the operation descriptions (D11).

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
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/matrixCopies.test.ts src/test/citedFiles.test.ts)`.
Do not run the unfiltered suite.

- Roles spec: §A2 gets the six roles plus the two credential kinds. §A3 gets one PROJECT table with
  columns Member · Automation Service · Agent · Manager · Company Admin · Instance Admin over the 11
  keys; the COMPANY and SYSTEM tables stay. §A4 becomes "Member → Manager: five keys". §A6 gives the
  CI credential's four keys and why `issue:write` joined (interview, 2026-12-12). §A6a: Agent equals
  Member. §A7: no project on joining; added to a project = Member; a project CI credential expires
  optionally. §A1.1 keeps inheritance, for Member only. The change log gets a dated row. Old text is
  struck through with "→ superseded 2026-12-12 (plan 034)" rather than deleted (`CLAUDE.md`, "Working
  agreement").
- `docs/specs/permission-matrix-summary.md`, `README.md`: the new tables, in the exact shape
  `matrixCopies.test.ts` parses. Change the test only where its parser needs a new column set, and
  `packages/client/src/test/roleMatrix.ts` to match.
- `CLAUDE.md`'s "Authoritative documents" row text where it names nine roles;
  `docs/specs/2026-07-30-tcms-erd.md` and `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`
  where they name a retired role as current: strike through and point to the roles spec.
- **Not in S1:** `tierClaims.test.ts` (it reads code comments B2, B3, T1 and FE1 rewrite, so G1 runs
  it); `docs/features.md` (DOC1).
- **As built (2026-12-20):**
  - Roles spec (`docs/specs/2026-07-30-tcms-roles-permissions-naming.md`): §A1.1–§A7 rewritten for
    Manager, Member, `Agent`, `Automation Service` and 11 keys; new §A8 holds the old matrix and the old
    → new key map (D13); change-log row dated 2026-12-12; a header line says the spec is ahead of the
    code.
  - **§A3's `PROJECT` table is one table with columns `MEM · AS · AG · MGR · CA · IA · Covers`** (the
    abbreviations are S1's). `COMPANY` and `SYSTEM` tables are unchanged. 41 keys in all.
  - **Follows from the mapping, and is now written in §A6a:** `*:approve` is inside
    `project:contribute`, so the assistant credential can approve. Only the no-self-approval setting
    limits it.
  - **Follows from the code, written in §A3:** documentation and artifact reads are gated by
    `project:read`, so a CI credential can still read pages and the artifact register.
  - Copies: `docs/specs/permission-matrix-summary.md` and `README.md`. `CLAUDE.md`'s row, the ERD and
    the MCP surface spec have the retired roles struck through; the surface spec's gate keys are left
    for T1 behind a dated note at its top.
  - `packages/client/src/test/roleMatrix.ts`: columns as above, `CATALOGUE_SIZE` 41, `MANAGER_ONLY`
    replaces the lead delta, `agentKeys()` reads the `AG` column and requires it to equal `MEM`.
    `matrixCopies.test.ts`: the column map. `tierClaims.test.ts`: D12.
  - Proof: the gate passed (`@tcms/client` build; `matrixCopies` + `citedFiles`, 2 files, 6 tests);
    `npm run lint -w @tcms/client` clean.
  - **Red from here, not fixed:** `processes.test.ts` ('doc:edit' is not in §A3 — T1); `tsc -p
    packages/mcp/tsconfig.json` (`writes.test.ts:1205`, `:1549` name retired columns — T1);
    `SeedDataTests` should be red on §A3 (B1; not run). A push to master would fail `ci.yml`'s packages
    job until T1.

### B1 — V16, the seed, the stubs and a compiling test tree

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V16__two_project_roles.sql` applies on an empty database
through the migrator. `SeedDataTests` proves that the seeded matrix equals S1's §A3 cell by cell, that
Agent equals Member, that Automation Service is exactly its four keys, and that Manager minus Member is
exactly the five Manager keys. The C# contract models are regenerated from C1's contract, the five new
or changed operations answer `501` with a problem body from the contract stub table, and `dotnet build
Tcms.slnx` compiles every source and test project.
**Depends on:** C1 (the contract the stubs answer for), S1 (the §A3 that `SeedDataTests` compares).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k and `data:data-migrations` 8k. Plan §2, §3, §4, D2,
D3, D8 7k. `V2__pm_foundation.sql:397` onward and `V1`'s role tables ~12k. `SeedDataTests.cs` ~15k,
`Role.cs` and `PermissionCatalogue.cs` 5k, the demo seeder ~8k. V16 created 2k; `SeedDataTests`
rewritten 5k; `ContractModels.g.cs` and the stub count (diff stat only) 3k. Scripted rewrite of the test
projects (diff stat only) 3k. Read-back 10k. Churn ×1.2. **Split point if over:** the demo-seed recast
can move to B2's start.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test --no-build tests/Tcms.ContractGen.Tests`, `dotnet test --no-build tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractRouteTable"`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.SeedDataTests|FullyQualifiedName~DemoSeed"`,
then the floor over the hand-written C# it changed (`Role`, `PermissionCatalogue`). Do not run the
unfiltered suite.

- `backend/db/migrations/V16__two_project_roles.sql`, in the order of the spec's
  `### Reference and seed data`:
  1. Delete the grants, role-permissions and tokens of the four retired roles, then the roles.
  2. Delete the retired keys' role-permissions, then the keys.
  3. Insert `issue:write`, `project:contribute` and `release:cut` with their areas (plan §2).
  4. Insert Manager and Member with fixed UUIDs.
  5. Seed Manager, Member, Company Admin and Instance Admin rows.
  6. Seed Agent with `INSERT … SELECT` from Member's rows.
  7. Seed Automation Service with its four keys.
  8. Add the two partial unique indexes on `role_assignment`.
  Comment the why at each step (`V1`'s style). The migrator applies it as `tcms_owner` (plan 025 D5).
  It adds no table and no column, so no entity is re-scaffolded.
- `Role` (`Tcms.Identity`): `ManagerId`, `MemberId`. Remove the four retired constants.
  `PermissionCatalogue`: the 11 PROJECT keys of plan §2 in place of the 59.
- `SeedDataTests` (`backend/tests/Tcms.IntegrationTests/Schema/`): rewrite the §A3 comparison and write
  the derived checks listed in the deliverable in place of the tests that assert the old deltas (Agent
  as Test Engineer minus `company:read`, Test Engineer against Test Lead, Viewer's reach, Automation
  Service's eight keys, nine built-in roles). Keep the qualifier tests, the `company:read` tests, the
  `project:read` precondition test and `Should_MatchTheSpasPermissionAreas_When_TheCatalogueIsSeeded`,
  which reads `frontend/src/lib/permissions.ts`. FE1 changes that file, so that test and the
  catalogue-against-SPA test in `Tcms.Identity.UnitTests` stay red until FE1: record both under As
  built.
- Contract models: `dotnet run --project tools/Tcms.ContractGen` rewrites
  `src/Tcms.Http/Contract/ContractModels.g.cs`, the third copy of the contract, which C1 left stale.
- Stubs: the contract stub table answers any contract operation that has no endpoint with `501`
  (`application/problem+json`, plan 025 D9 and D22), so no handler is written. Confirm these five are
  on it, and move `ContractRouteTableTests`' stubbed count from 0 to 5 with a comment naming this plan:
  - `POST /projects/{projectId}/invitations`
  - `PATCH /role-assignments/{assignmentId}`
  - the three CI-credential operations
  `POST /projects` accepts `firstManagerId` and ignores it until B4. Say so in the endpoint's comment.
- Test projects: a script maps role constants per D3, adding the Viewer marker. Then fix whatever else
  stops `dotnet build Tcms.slnx`. Do not fix behaviour.
- The demo seeder (`DemoSeedPlan`, `DemoCast`; plan 033 ported them): every demo project gets one
  Manager and Members. The Viewer persona goes.
- **Not in B1:** permission check sites (B2, B3); grant rules (B4). From here until B3, most module
  suites are red (plan §4, "halfway stop").
- **As built (2026-12-20):**
  - `backend/db/migrations/V16__two_project_roles.sql`. Manager is
    `10000000-0000-4000-8000-000000000012`, Member `…013` (`Role.ManagerId` / `.MemberId`, harness
    `RoleIds.Manager` / `.Member`). Grants, tokens and invoice lines are handled company by company
    because of forced RLS (D14 for what is not deleted).
  - `Schema/TwoProjectRolesMigrationTests` (new) applies V16 over a populated V15 scratch database of two
    companies, which an empty database does not prove.
  - `PermissionKeys.All` holds 41 keys. `PermissionCatalogue.cs` did not change: the list it serves is in
    `PermissionKeys.cs`.
  - `ContractModels.g.cs` regenerated. `ContractRouteTableTests` names the five stubbed operations in
    `AwaitingPlan034` rather than counting them. `ProjectBody` has no `firstManagerId` member, so the host
    skips it (`ProjectEndpoints.CreateAsync` says so).
  - Test projects scripted per D3; 68 `// 034: was Viewer` markers, 10 of the marked files under
    `IntegrationTests/Harness/`.
  - Demo seed: `lead@northwind.test` is Manager on all four projects, `engineer@` Member on WEB and MOB,
    `tester@` Member on every project; Vertex has a Manager and a Member (`member@vertex.test`) on EHR.
    `viewer@northwind.test` is gone.
  - Proof: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` clean;
    `ContractGen.Tests` 23/23; `ContractRouteTable` 5/5; `SeedDataTests` + the migration tests 30 of 31;
    `Server.UnitTests` 288, `Tenancy` 131, `Auth` 280, `ArchitectureTests` 134, all green;
    `citedFiles` + `tierClaims` 10/10. Branch coverage of the changed hand-written C# 81.2% (13 of 16).
  - **Red from here:** `SeedDataTests`' SPA-areas test and `PermissionCatalogueTests`' SPA-keys test
    (FE1). `PermissionEndpointFilterTests`, 3 tests on the literal `suite:manage` (B3; they compile, so D3
    left them). `SeedDemoDataTests`, 32 of 37 (B2; D15). `Tcms.ContractTests`, 2 of 47: the five
    operations have no handler and `ProjectBody` lacks `firstManagerId` (B4). `ci.yml` runs these on a
    push.
  - **Behaviour until a later task:** an endpoint checking a retired key answers `500` (D16; B2). Granting
    a second, different role to a grantee already on a project answers `500`, because
    `RoleGrantService.DuplicateGrantIndexes` does not list the two new indexes (B4). `seed-demo-data`
    fails (B2), so rebuild no instance, the lab included, before B2.
  - `CLAUDE.md` still says 15 migrations, `V1`–`V15`; it is outside this task.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/034-two-project-roles.md` has a `TP-` scenario for each of AC1–AC17,
each bound to the agent that carries it out (`qa-api-dotnet` for Q1, `fe-react` for FE2's journey tests,
and a manual walk in G1 for J1–J5 in a browser). It names the harness (NUnit + Testcontainers in
`Tcms.IntegrationTests`; Vitest + RTL) and its Definition of Ready and Definition of Done.
**Depends on:** B1 (the stubs and the seed the harness is looked up against).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface`
endpoint map ~10k. Plan §2–§4 6k. `backend/tests/Tcms.IntegrationTests/Harness/` and one endpoint test ~8k.
Test plan created 3k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test plan is a document; the agent's own review (every criterion traced, every
executor resolves) is the check.

- **Not in TD1:** the cases (TD2) and the tests (Q1, FE2).
- **As built (2026-12-20):**
  - `docs/test-plans/034-two-project-roles.md`: 66 rows, `TP-001`–`TP-066` (50 P1; 2 existing, 33
    extend, 31 new), every one of AC1–AC17 traced; Ready and Done in §11; open questions with their
    defaults in §12.
  - Also written: `docs/agent-context/qa-test-planner.md`, the planner's orientation cache.
  - Found while planning: D17–D19; four existing tests that assert the old behaviour (test plan §7);
    the lab serves `master`, so it cannot host G1's walk of this branch (§8).
  - Nothing was run: every coverage verdict comes from reading the cited files.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/034-two-project-roles.md` holds a case for every one of AC1–AC17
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
- **As built (2026-12-20):**
  - `docs/test-cases/034-two-project-roles.md`: 74 cases, `TC-ROLE-001`–`074` (15 journeys, 35 rules,
    10 states, 10 connections, 4 field; 57 P1). AC1–AC17, J1–J5, `TP-001`–`TP-057` and `TP-060` are each
    mapped; the rows with no manual case are listed there.
  - Also written: `docs/test-cases/034-two-project-roles-basis.md` (the test basis) and
    `docs/agent-context/qa-test-case-designer.md`.
  - Found while designing: D20 (no quarantine rule), D21 (self-approval with review off), and an open
    race the test plan does not name: a demotion running while the other Manager is removed from the
    company (`TC-ROLE-069`, basis Q-3).
  - `TP-045` expects `404` throughout; revoking another company's grant id answers `204`, as the
    contract says for an unknown id and `RoleGrantService.cs:87-93` does (`TC-ROLE-066`).
  - No case was executed, and no gate runs for a document.

### Q1 — API acceptance tests for AC1–AC17

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/TwoRoles/` holds acceptance tests for
every API-observable criterion (AC1–AC14, AC16, AC17), each citing its `AC<k>` and `TP-` id. Each is red
for its recorded reason: `501 not-implemented` on the five stubbed operations and on `firstManagerId`,
and `403` where an existing endpoint still checks a retired key.
**Depends on:** TD1 (its scenarios), B1 (the stubs, the seed, the role ids).
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k. TD1's `TP-` rows 6k; spec `## Acceptance criteria`,
`## API surface` 10k. The harness (`Harness/TcmsAppFactory.cs`, `ApiClient.cs`, `Seed.cs`) and
`RoleGrantEndpointTests`, `ApiTokenEndpointTests`, `UserInvitationEndpointTests` under
`tests/Tcms.IntegrationTests/Identity/` as patterns ~20k. Six test classes created 12k; one shared
fixture 2k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.TwoRoles."`;
every test must run and fail for its recorded reason. A test red on a `404`, a compile error or a wrong
URL is a wiring defect to fix here.

- One class per group:
  - `MemberReachTests` (AC1, AC2, AC17)
  - `ManagerReachTests` (AC3, AC4)
  - `LastManagerTests` (AC6, AC7, with a concurrent-demotion case on two tasks)
  - `ProjectInvitationTests` (AC5, AC14, comparing the new-address and existing-address responses field
    by field)
  - `CredentialReachTests` (AC11, AC12, AC13)
  - `CompanyWideMemberTests` (AC9, AC10, AC8, AC15, AC16)
- AC1/AC2 sample at least one endpoint per module: a case edit, a run close, a document publish, a
  report read, an issue delete, a backlog rank, a release edit, a time log; then a settings write, a
  member grant, an audit read, a release publish (cut), a time approval.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE2); fixing anything they find.
- **As built (2026-12-20):** `backend/tests/Tcms.IntegrationTests/Acceptance/TwoRoles/`, 108 tests in eight
  classes: the six above, `MemberReachImportTests` (the import needs its own host) and `QuarantineRuleTests`
  (D20). Harness additions: `ProjectInvitationClient`, `CiCredentialClient`, `RoleAssignments.ChangeAsync`,
  `Issues.RankBeforeRawAsync`, `Seed.JitProvisioningAsync`, `Seed.ExpireApiTokenAsync`. No product file touched.
  - Gate: `dotnet build Tcms.slnx` 0 warnings; `dotnet format --verify-no-changes` clean; the filter gives
    108 run, 92 failed, 16 passed (93/15 when the race goes the other way). No red is a `404`, a compile
    error or a wrong URL. No coverage figure: the task changes no product code.
  - Reds, `501` / `500` / not built / green: `MemberReach` 0/15/0/1 · `MemberReachImport` 0/1/0/0 ·
    `ManagerReach` 6/6/1/2 · `LastManager` 5/0/3/1 · `ProjectInvitation` 15/0/0/3 · `CredentialReach`
    13/6/0/2 · `CompanyWideMember` 4/7/9/7 · `QuarantineRule` 0/0/1/0. Total 43/35/14/16.
  - `501`: every test that calls `PATCH /role-assignments/{id}`, a project invitation or a CI credential.
  - `500`: 34 on a retired key; one (`Should_Answer409AlreadyOnProject_…`) on V16's unique index (B1).
  - Not built (14): a sole Manager's grant is revoked, `204`, or `400` on oneself (2); a removed sole
    Manager's grant is still listed (1); `GET /role-assignments` is `[]` to a Member (1); Manager is given to
    a team or company-wide, `201` (3); `firstManagerId` is ignored, so no Manager grant (3) and no `400` (3);
    the quarantine refusal, `201` (1, D20).
  - Green on arrival (15): the five allowed grant cells; the eight role names; taking back Member on every
    project keeps what else gives access; CI reads cases, issues and board; an assistant loses a project
    with its owner; leaving a granted team ends access; a Manager adds and removes a team; a Member logs
    their own time; the same grant twice at once; an invited or SSO joiner is on no project.
  - The race: `Should_LeaveExactlyOneManager_When_TwoManagersRemoveEachOtherAtOnce` passes about one run in
    three, because today nothing locks the project: both revokes get `204`. With a `FOR UPDATE` on the
    project row and a Manager count added on a throwaway copy it passed 10 of 10.
  - Wiring check, on a throwaway copy with §2's mapping applied to `backend/src`: 34 of the 35 `500`s turn
    green (the 35th is the unique index), and the `501` and not-built reds stay.
  - `401` for the new operations is `Auth/EndpointAccessTests`' sweep over the contract, not repeated here.
  - Cases with no test of their own: `TC-ROLE-002`, `038`–`041`, `056`, `058` are screens (FE2); `001`,
    `003`, `005`–`007`, `009`, `010`, `028`, `057` are covered by tests citing `051`, `034`, `052`, `054`,
    `059`, `033`, `031` and `032`; `030` has none by D21; `042` (demo data) is `SeedDemoDataTests`'; `046`
    has no folder to write to (D20); `069` has no expected result until the test plan's Q-3 is answered.

### B2 — check sites rewritten; the test repository modules green

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** No string in `backend/src` names a retired key or role. The unit and integration tests
of `Repository`, `Execution`, `Documentation` and `Reporting` pass, every `// 034: was Viewer` marker
in them is resolved, and the Q1 tests bound to those modules pass (`MemberReachTests`' case, run,
document and report cases).
**Depends on:** Q1 (the acceptance tests it turns green), B1 (same solution).
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k. Plan §2, D3, D8 5k. A mapping script over
`backend/src` (diff stat plus spot reads, ~10k). The four modules' failing tests (~2.5k average for the
ones that need more than the script) ~45k. Fixes ~15k. Read-back 12k. Churn ×1.2.
**Split point if over:** `Reporting` and `Documentation` move to B3.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`for p in Repository Execution Documentation Reporting; do dotnet test --no-build tests/Tcms.$p.UnitTests || break; done`,
`dotnet test --no-build tests/Tcms.ArchitectureTests`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Repository.|FullyQualifiedName~.Execution.|FullyQualifiedName~.Documentation.|FullyQualifiedName~.Reporting.|FullyQualifiedName~.Schema.SeedDataTests|FullyQualifiedName~.Acceptance.TwoRoles.MemberReach"`,
then the floor over the files it changed. Do not run the unfiltered suite.

- Run plan §2's mapping over the whole of `backend/src` in one go, so later tasks never meet an old
  key. The check sites are `RequirePermission("<key>")` endpoint filters and `IPermissionEvaluator`
  calls (plan 026 B3). Then add a test, `backend/tests/Tcms.ArchitectureTests/RetiredPermissionKeysTests.cs`,
  failing on any retired key string or retired role name in `backend/src` (spec E15).
- Each Viewer-marked test asserts one of three things instead: a person off the project gets `404`, a
  Member is refused a Manager-only action, or the old refusal no longer exists and the test asserts
  the Member is allowed. Leave a one-line comment on which, and why.
- Rewrite comments in these four modules that name a retired role as current (plan §2, last
  paragraph).
- **Not in B2:** the other modules' tests (B3); new behaviour (B4).
- **As built (2026-12-20):** every check site under `backend/src` names one of the 11 keys, and
  `Tcms.ArchitectureTests/RetiredPermissionKeysTests` holds it there (seen failing on a planted `case:edit`).
  Divergences: D23, D24, D25. Gate: build 0 warnings, format clean; unit Repository 672, Execution 539,
  Documentation 267, Reporting 314; ArchitectureTests green; the integration filter plus `~SeedDemoData`
  2298 of 2299, `MemberReach` and `SeedDemoDataTests` green. The one red is
  `SeedDataTests.Should_MatchTheSpasPermissionAreas_…`, which reads `frontend/src/lib/permissions.ts`: FE1.
  Branch coverage over the changed files: 82.6% (2847 of 3445; 14 unit and 1
  integration OpenCover). `Tcms.Identity.UnitTests` keeps the 4 reds B1 recorded (B3, FE1). `tierClaims` and `citedFiles` pass. Harness changes later
  tasks meet: `ProjectRoleChangedAsync` is now `ProjectGrantRemovedAsync`; the report and feature-import
  fixtures add no custom role; `PlanProbe.RolesCreatingPlans*` is gone. Built, not verified: the other
  modules' integration tests did not run (B3).

### B3 — the remaining modules green; the CI credential reaches issues

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** The unit and integration tests of `Identity`, `Auth`, `Project`, `Tracker`, `Work`,
`Integration`, `Time`, `Staffing`, `Crm`, `Billing`, `Provisioning` and the demo-seed tests pass, with
every `// 034: was Viewer` marker resolved. `MemberReachTests`' tracker, board, release and time cases
pass, and so do `CredentialReachTests`' AC11 and AC12 cases (a CI credential creates, edits, moves and
comments on an issue and is refused its delete).
**Depends on:** B2.
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k. Plan §2–§3, D3, D8 7k. The failing test files across
the eleven modules ~55k. Fixes, including the quarantine rule's key rename in `Repository`'s ingestion
path, ~15k. Read-back 12k. Churn ×1.2. **Split point if over:** `Time`, `Staffing`, `Crm` and `Billing`
become B3b.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`for p in Identity Auth Project Tracker Work Integration Time Staffing Crm Billing Provisioning Server; do dotnet test --no-build tests/Tcms.$p.UnitTests || break; done`
(a module with no unit-test project is skipped: name it under As built),
`dotnet test --no-build tests/Tcms.ArchitectureTests`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Identity.|FullyQualifiedName~.Auth.|FullyQualifiedName~.Project.|FullyQualifiedName~.Tracker.|FullyQualifiedName~.Work.|FullyQualifiedName~.Integration.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing.|FullyQualifiedName~.Crm.|FullyQualifiedName~.Billing.|FullyQualifiedName~.Provisioning.|FullyQualifiedName~DemoSeed|FullyQualifiedName~.Schema.SeedDataTests|FullyQualifiedName~.Acceptance.TwoRoles.MemberReach|FullyQualifiedName~.Acceptance.TwoRoles.CredentialReach"`,
then the floor. `CredentialReachTests`' AC13 cases stay red on `501` until B4: expected.

- Identity tests asserting Test Engineer → Test Lead deltas (`EffectiveRoleNamesTests`,
  `PermissionEvaluatorTests`, `RoleGrantEndpointTests`) restate them as Member → Manager.
  `ProjectMemberEndpointTests` and the `GET /roles` tests assert the eight role names.
- Rewrite comments in these modules that name a retired role as current.
- **Not in B3:** grant rules, invitations, first Manager, CI-credential endpoints (B4).
- **As built (2026-12-20):** tests only, plus six comments in scaffolded entities under `backend/src` that
  named a retired role; no product code changed, so the branch floor has no changed branch to measure.
  Every `// 034: was Viewer` marker carries its decision, except `Identity/RoleGrantEndpointTests`, where one
  line in the class remarks replaces the 44 identical per-line markers. A refused reader is an Automation
  Service grant (D23) in the review, import-preview, time-log and timesheet tests. Where no project role
  lacks the key any more (`issue:write`), a test now asserts the Member allowed, or `404` off the project
  (`TrackerIssueRouteTests`), so no test reaches a `403` for that key. Three duplicates went: one in
  `ReviewImpactEndpointTests`, two qualifier cases in `PermissionEvaluatorTests`. Staged states: D26. Gate:
  build 0 warnings, format clean; unit Identity 316 of 317, Auth 280, Project 170, Tracker 499, Work 26,
  Integration 208, Time 94, Staffing 81, Crm 29, Billing 137, Provisioning 98, Server 288 (no module was
  skipped); ArchitectureTests 153; the integration filter 1725 of 1740. `MemberReachTests` is green and so are
  `CredentialReachTests`' AC11 and AC12 cases. The 16 reds: 13 AC13 cases on `501` (B4), the two
  SPA-catalogue tests (FE1), and `ExportTablesTests` (D27). `tierClaims` and `citedFiles` pass. Not done:
  `Does.Not.Contain` assertions on retired keys in the Repository, Execution and Documentation tests (B2's
  modules) can no longer fail.

### B4 — grants, the last Manager, invitations, first Manager, project CI credentials

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** The five stubbed operations and `firstManagerId` behave as plan §3 states, and none of
the five is left on the contract stub table. Every Q1 test passes, and B4's unit tests cover
`RoleGrantService`'s new branches, `ProjectInviteService`, `ProjectCreateService`'s first-Manager path
and the CI-credential service at ≥ 80% of branches.
**Depends on:** B3.
**Budget:** ~145k. Floor 25k; skills `be-dotnet` 8k and `be-dotnet-database-code` 8k. Plan §3, D8 5k; spec
`## Error handling`, `## API surface` 8k. `RoleGrantService` ~15k, `MembershipInviteService` ~10k,
`ApiTokenService` ~10k, `ProjectCreateService` ~5k (read). New: `ProjectInviteService`,
`ProjectInvitationEndpoints`, `ProjectCiCredentialEndpoints` and its service 8k. Modified: three
services, the role-assignment endpoints 6k. Unit tests 8k. Read-back 12k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test --no-build tests/Tcms.Identity.UnitTests`, `dotnet test --no-build tests/Tcms.Project.UnitTests`,
`dotnet test --no-build tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractRouteTable"`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.TwoRoles.|FullyQualifiedName~.Identity.|FullyQualifiedName~.Project.|FullyQualifiedName~.Schema.SeedDataTests"`,
then the floor over the files it created or changed. Do not run the unfiltered suite.

- `RoleGrantService`:
  - one direct grant per grantee per project (`409 already-on-project`, also caught from the unique
    index);
  - Manager for people on a project only (`400` on `roleId`);
  - `Change(assignmentId, roleId)` for `PATCH`, refusing company-wide grants and non-PROJECT roles;
  - the last-Manager lock and count on change and revoke (plan §3), the `FOR UPDATE` as raw SQL inside
    the grant's transaction.
  The problem `type` slugs go through `Tcms.Http`'s existing problem helpers.
- `ProjectInviteService` (`Tcms.Identity`) and `ProjectInvitationEndpoints`. Reuse
  `MembershipInviteService`'s find-or-create by extracting a method both call, not by copying it. Gate
  on `project:members` before reading the body, as `MembershipInviteService` does for its key.
- `ProjectCreateService`: `firstManagerId` (default caller), validated, granted in the create
  transaction through `Tcms.Identity`'s public grant service (a foundation project, so
  `Tcms.ArchitectureTests` allows the reference).
- CI credentials: issue, list and revoke over `ApiTokenService`, role fixed to `Automation Service`,
  `project_id` fixed to the path, owner = caller, optional `expiresAt`.
- Each of the five operations leaves the stub table as its endpoint lands, and
  `ContractRouteTableTests`' stubbed count returns to 0.
- The new endpoints take span and metric names from plan 026's naming scheme (plan §4, "Telemetry").
- **Not in B4:** screens (FE2); CLI and MCP verbs for these endpoints (none are added: the spec names
  no consumer for them there).
- **As built (2026-12-20):** the five operations are mapped and the stub table is empty; `firstManagerId` is
  granted in the create transaction.
  - **Where:** `Tcms.Identity` — `RoleGrantService` (`RoleGrantRules`, `ProjectLock`, `RoleChange`),
    `ProjectInviteService`/`ProjectInvitationEndpoints`, `ProjectCiCredentialService`/`…Endpoints`,
    `MembershipInviteService.FindOrInviteAsync` (the shared find-or-create); `Tcms.Project/IProjectManagers` (D28);
    `AdminReach.MayReadGrant` (D17), described on `GET /role-assignments` in `openapi.yaml`, copies regenerated.
    "`ProjectCreateService`" is `ProjectWriteService` on .NET.
  - **Signals:** spans `identity.role_assignment.write`, `identity.project_invitation.create`,
    `identity.ci_credential.write`; counters `tcms.identity.role_assignment.writes` (`method`, `outcome`),
    `tcms.identity.project_invitation.handled` (`outcome`), and `tcms.identity.api_token.issued` / `.revoked`
    with `surface=project`. None of these was watched arriving at a collector (G1).
  - **Existing tests changed** beyond test plan §7: three more `RoleGrantEndpointTests` revoked a project's only
    Manager (by an admin or the operator) and now stage a second one.
  - **Gate:** build 0 warnings, `dotnet format --verify-no-changes` clean; Identity unit 365 of 366 (the SPA
    catalogue, FE1), Project 172, Server 290, ContractTests 47, Architecture 153; the integration filter 781 of
    783 (`QuarantineRuleTests`, D20; `SeedDataTests.areasMatchTheSpa`, FE1); `.Operator.` with the role-grant and
    project-create classes 170 of 170; `citedFiles` + `tierClaims` 10 of 10.
  - **Coverage** (unit and integration merged, D31): 88.9% of branches over the changed files (637 of 716);
    `RoleGrantService` 88.7, `ProjectInviteService` 92.8, `ProjectWriteService` 83.7,
    `ProjectCiCredentialService` 90.9.
  - **Known gaps:** the gate of a change or revoke is read before the project lock, so a caller demoted in that
    instant can still finish a write on a third person (the project keeps a Manager). Two projects inviting one new
    address at the same moment can answer one `500`, as two `POST /users` can already.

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
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces)`.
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
- **As built (2026-12-20):** Client, CLI and MCP server gate on the 11 keys (D33–D37). Gate green:
  `npm ci`, `npm run build`, lint with no findings, tests `client` 186, `cli` 203, `mcp` 272.
  `packages/client/src/test/retiredKeys.test.ts` finds no retired string under `packages/*/src`;
  `tierClaims.test.ts` and `citedFiles.test.ts` pass, with no finding left for G1. Its one finding on
  the way was a false positive ("the Manager's … and a Member does not hold it"), reworded.
  - New export `MANAGER_ONLY_PERMISSIONS` (`packages/client/src/core/refusal.ts`). The 403 copy reads "A
    Member does not hold it; a project Manager does, so ask a Manager to do this."
  - Fixed on the way: the MCP instructions listed a key the credential held as missing when a tool needed
    two keys and it held one (`missingFrom` in `packages/mcp/src/instructions.ts`).
  - `openapi.yaml` prose names the 11 keys (D11, D24's three feature-import strings included); all three
    copies regenerated, the C# one too. `Tcms.slnx` builds with no warning, `Tcms.ContractGen.Tests` 23
    and `Tcms.ContractTests` 47 pass.
  - The surface spec's gate tables and `Gate:` lines moved; its prose still names the old keys, under the
    dated note at its head.
  - Coverage: every branch on a changed line is taken (9 of 9). Whole-file branch figures are under 80% in
    files where T1 changed mostly literals and comments: `shapes.ts` 30, CLI `reads.ts` 33, MCP
    `reads.ts` 43, CLI `context.ts` 57, `main.ts` 72, `writes.ts` 76, MCP `writes.ts` 79. `@vitest/coverage-v8`
    is not a declared dependency; it was installed with `--no-save` to measure.
  - Unverified: neither the CLI nor the MCP server was run against a live backend (`help` and `format`
    were); the rewritten contract prose is checked only where a tool arm reads its `Requires` sentence, and
    for the run-schedule writes (`result:submit`, read in `RunScheduleService`).

### FE1 — the web app gates on the new keys

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `frontend/src/lib/permissions.ts` lists the 11 PROJECT keys in their areas, and
`SeedDataTests`' SPA-areas test and the catalogue-against-SPA unit test pass against it. Every `useCan` and `PermissionGate` site checks its
new key, a Member is shown no Manager-only control (AC2), and `npm run build`, `npm run lint` and the
affected Vitest files pass.
**Depends on:** C1 (the regenerated schema), B4 (the server the screens call).
**Budget:** ~150k. Floor 25k; skill `fe-react` 8k. Plan §2 3k. `lib/permissions.ts`,
`auth/useCan.ts`, `test/permissions.ts`, `test/fixtures.ts` ~15k. A mapping script over
`frontend/src` (diff stat plus spot reads ~10k). About 200 files changed, most by script (~25k). Test
fixes ~25k. Read-back 12k. Churn ×1.2. **Split point if over:** the test-literal fixes in
`features/{cases,plans,runs}` become FE1b.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/auth src/lib src/features/admin src/features/settings src/features/cases src/features/plans src/features/board src/features/tracker src/features/releases src/features/projects src/app)`;
`(cd backend && dotnet build Tcms.slnx && dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.SeedDataTests" && dotnet test --no-build tests/Tcms.Identity.UnitTests --filter "FullyQualifiedName~Catalogue")`; then the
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

- **As built (2026-12-20):** The web app gates on the 11 keys (D38–D40): 234 files under `frontend/src`
  besides the generated `schema.d.ts`, 136 of them not tests.
  - `lib/permissions.ts`: the 11 keys in V16's areas; `ROLE_NAMES` and `permissionHolders` follow the matrix.
    Two keys that became one left one gate: the `permission` column of the case, suite and plan move tables,
    `ReviewPanel`'s per-subject map and `BulkActionDialog`'s approve gate are gone. Artifact rows still ask
    `canOnScope` for correct and `can` for delete, as `ArtifactWriteService` does.
  - `test/permissions.ts` exports `MEMBER_KEYS`, `MANAGER_KEYS`, `AGENT_KEYS`, `AUTOMATION_KEYS`;
    `lib/permissions.test.ts` holds each to the matrix. New `test/retiredKeys.test.ts` reads strings,
    templates, patterns, JSX text and identifiers, and finds nothing retired.
  - AC2: `SettingsSubnav.test.tsx` lists Notifications, Issue tracker and Project audit for a Manager and
    not for a Member; Imports is both's.
  - Refusal tests whose caller now holds the key sign in without it. Several had passed only because a
    control is also disabled while permissions load; the suite was run once with that state opened to find them.
  - On-screen copy that named a lead or a separate approval permission is rewritten (help, suite list,
    report view, notification events, settings).
  - Gate: `npm ci`, `npm run build`, `npm run lint` (no finding), the whole Vitest suite (226 files, 3188
    tests, then `src/features/settings` again with AC2's two cases: 94). `SeedDataTests` 25 passed.
    `~Catalogue` 6 passed, **1 red**: D39. `tierClaims`, `citedFiles` and `matrixCopies` pass.
  - Coverage: 25 of 29 branches on changed lines; `lib/permissions.ts` 19/20, `auth/useCan.ts` 64/64.
    Whole-file branch figures are under 80% in several screens where only key strings and copy changed
    (between 46% and 77%).
  - Unverified: no screen was opened against a running backend.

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
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/settings src/features/admin src/features/projects src/app)`,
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

- **As built (2026-12-20):** The screens of two project roles (D41–D43).
  - New in `features/settings/`: `PeopleSettingsPage` + `PeopleTable`, `AddPeopleDialog`, `InvitePersonDialog`,
    `CiCredentialsSettingsPage` (with its revoke confirm), `CreateCiCredentialDialog`, `AccessRedirect`,
    `useReturnFocus`. `features/admin/ProjectAccessPage.tsx` is deleted. The partition is
    `roleAccess.ts::projectPeople` / `hasNoManager`; a Manager is told by `project:members`, never by name.
  - Hooks in `api/queries/admin.ts`: the six named, keys `keys.ciCredentials(p)` and `keys.permissionsRoot`
    (a grant write now re-reads the caller's own permissions). `ApiError.problemType` carries the problem's
    `type`, which `describeError.ts` reads for the two refusals; role labels are `lib/labels.ts::roleLabels`
    (`Agent` reads Assistant, `Automation Service` reads CI credential).
  - The spec's test ids as named. Added: `People.Header`, `People.List.*`, `People.Table.Row` (`.Role`,
    `.From`, `.Replaced`, `.Status`, `.Error`), `People.OnlyAdmins`, `People.RowMenu.MakeManager` /
    `.MakeMember` / `.Remove`, `People.Remove` (`.Confirm`, `.Cancel`), `CiCredentials.List.*`,
    `.Refused`, `.Table.Row` (`.Revoke`, `.Revoked`, `.Expired`), `CiCredentials.Revoke` (`.Confirm`,
    `.Cancel`, `.Error`), `AddPeople` / `InvitePerson` / `CiCredential` `.Cancel` and `.Error`,
    `CiCredential.Expires` and `.Submit`, `Settings.Fact.People` and `.CIcredentials`. Gone:
    `Admin.Grant.Scope`, `Project.Access.*`.
  - Gated per row: People rows, and the company screen's Revoke (already so; `RoleAssignmentTable` had no
    test and now has one).
  - TP-001–TP-005, TP-047–TP-052 and TP-057 are covered; the titles cite the ids.
  - Gate: `npm run build` green, `npm run lint` no finding, `vitest run src/features/settings
    src/features/admin src/features/projects src/app` 479/479, `src/test/retiredKeys` 10/10, the whole
    suite 3271/3271 (235 files), `citedFiles` + `tierClaims` 10/10.
  - Coverage: 92% of branches on changed lines; every changed file is at 80% or more, after a test was
    added for `useReturnFocus`, its one short file.
  - Unverified: no screen was run against a live backend, and no journey against a real server. Layout was
    looked at in a browser (light theme, 1360 and 390 px) against a throwaway stub API, not committed.
    Dark theme was not looked at. `ProjectInvitation` says nothing about mail, so S3 cannot either.

### G1 — the whole set, once, under the lock

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Locally, these are green: the .NET solution's build with warnings as errors and every
test project (Q1 included), the frontend build, lint and full Vitest run, and the packages build, lint,
tests and release pack. The branch-coverage floor of ≥ 80% holds over the plan's changed files in each
stack. The telemetry smoke finds the spans of B4's endpoints. TD1's Definition of Done is checked line
by line, and J1–J5 are walked on the lab or listed as unverified in `Status:`.
**Depends on:** FE2, T1, B4, TD2.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k and `engineering:verify` 8k. Plan §4, D3–D8 6k.
TD1's Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12 tasks) 36k. Fixes ~25k.
Churn ×1.2.
**Gate (this is the last runnable task: the whole set once more across the plan, in run order):**

```bash
cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do dotnet test --no-build "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary" \
  -filefilters:"$(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/034-two-project-roles.md)" HEAD -- src | sed 's#.*/#+*#' | paste -sd';' -)"
cd ..
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel034)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/034-two-project-roles.md)" HEAD -- 'src/**/*.ts' 'src/**/*.tsx' | grep -v test | sed 's#^#--coverage.include=#'))
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`, and run the telemetry
smoke: plan 026 O1's local stack up, B4's acceptance tests once more with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh` for the spans B4
named. Use the fix loop: reproduce each failure with the narrowest filter and fix it there, rerun only
what failed, then rerun the whole set once to close. A Q1 test you believe wrong stays red as a dated
`D<n>`.

- `tierClaims.test.ts` and `citedFiles.test.ts` run in the packages suite. Their failures are comments
  in any tree, so fix them where they are.
- Check that no `// 034: was Viewer` marker remains (`grep -rn "034: was Viewer" backend/tests`).
- Walk J1–J5 on the lab after re-seeding it (`seed-demo-data`), or list each as unverified.
- **Not in G1:** feature work and product documentation (DOC1).
- **As built (2026-12-20):** the whole set is green on `3e64978a` plus this task's changes; the closing run
  repeated every suite after the last fix.
  - **.NET:** build 0 warnings, `dotnet format --verify-no-changes` clean, 23 test projects. Integration 4209
    of 4211: the two reds are `QuarantineRuleTests` (`Should_Answer403_When_ACiCredentialAddsACaseToAnOrdinarySuite`,
    D20) and `ExportTablesTests` (D27). The gate's loop ran without `|| break`, or the first of them would have
    ended it.
  - **TypeScript:** packages build, lint, 665 tests and the release pack; frontend build, lint, 3273 tests.
  - **Branch floor (D44):** .NET 85.26% (931/1092), frontend 82.90% (1527/1842), packages 85.29% (87/102).
  - **Telemetry:** `deploy/local/smoke.sh` found `identity.role_assignment.write`,
    `identity.project_invitation.create` and `identity.ci_credential.write` in Tempo, a log line on the trace,
    and the four counters of B4's As built in Prometheus.
  - **Fixed:** D39's bound (now over 30); the `034: was Viewer` prefix dropped from 40 decision comments, so the
    Definition of Done's `grep` is empty; three CLI tests (`whoami`, `library list`), packages being at 76.47%
    before them; a half-filled expiry (D45).
  - **J1–J5 walked** in a browser against the local stack (compose project `tcms034g1`, so its volumes were not
    the main checkout's `tcms` ones; removed afterwards), `seed-demo-data` accounts: J1 with its
    `already-on-project` exception, J2, J3 and J4 as Manager, J5 as Company Admin with the default and another
    first Manager; then as a Member: People without controls, no Notifications, Issue tracker, CI credentials or
    Project audit in the rail, general, board and workflow settings read-only, CI credentials and audit refused
    by address, `Mark released` disabled and `publish` answering `403`. Not the lab: it serves `master`.
  - **Definition of Done:** met, with these read as follows. TP-053 has no test citing it: its controls are
    asserted in the General, Board, Workflow, release, staffing and settings-rail tests (time approval has no
    client gate; the server refuses). "No open blocker or major" holds; the minors below wait for the owner.
  - **Known and left:** B4's two gaps (a caller demoted mid-write; one `500` when two projects invite one new
    address at once); `RoleGrantService` at 89.8% of branches against the 90% `rules/be-dotnet` asks of
    authorization code; `type="date"` fields elsewhere still read a half-typed date as empty; `backend/Dockerfile`
    fails to publish when the NuGet cache mount is pruned but the restore layer is cached (`NETSDK1064`; built
    here with `--no-cache`); `CLAUDE.md` still counts 15 migrations.
  - **Not done: close-out step 6.** This queue run may not commit, so `master` (`c3dc5d69`, its D9 on the inner
    loop) is not merged. It conflicts in this file only, in two places (`git merge-tree`): keep both decisions,
    `master`'s D9 taking the next free number (D46), since this file's D9 is cited by C1's As built; the
    prompts this branch deleted stay deleted. No code conflicts, so no suite needs a re-run. `master`'s version
    of G1's gate (one build, then `--no-build`) is what the closing run did.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** The access-and-roles guide in `docs/business-model/` and `docs/features.md` describe
what this plan landed: two project roles, Member on every project, the last-Manager rule, inviting onto
a project, the assistant and CI credential reach, People and CI credentials under Settings.
`docs/deliveries/034-two-project-roles.md` states what people can do now, what works differently and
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
- **As built (2026-12-20):** read from `5639f258`.
  - `docs/business-model/areas/identity-access.md` moved into the current guide shape and re-traced for the role
    changes; `docs/features.md`'s roles, people, token and assistant passages; `docs/deliveries/034-two-project-roles.md`
    (new); glossary, DEC-001, FLOW-001, two flow diagrams, system overview, index and active context. Role
    statements corrected in the other five area guides (D46).
  - Proof: `doc-lint.py --dir docs/business-model` 0 errors, 1 warning (screenshots pending);
    `--dir docs/deliveries` 0 errors, 0 warnings. No product code changed or ran.
  - **Not delivered**, as the delivery note states: AC12's quarantine clause (D20); AC16 twice over (D21, and the
    refusal is against whoever *submitted* the work, not its author: `backend/src/Tcms.Project/ReviewPolicy.cs:61`);
    AC11 in part (D37).
  - **Screenshots pending:** the lab serves `master`, which does not hold this plan's code.
  - **Found, for the owner:** `CreateCiCredentialDialog` says a credential "works while you can manage this project's
    people", but a creator made Member keeps it working, Member holding all four of its keys
    (`backend/src/Tcms.Identity/PermissionEvaluator.cs`, `CappedToTokenAsync`). The assistant screens say its reach is
    "exactly what you can do"; a Manager's is a Member's (`frontend/src/features/account/ConnectAssistantPage.tsx`).
  - Not committed here: the queue commits. The merge of `master` (`c3dc5d69`) G1 left is still to do; this file has
    moved, and `master`'s D9, which G1 numbered D46, now takes D47.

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
every task shares the contract, the .NET solution or the frontend tree with the one before it, and the
project's rule is one agent at a time. Every gate runs locally (plan §4). No task starts before the
.NET rewrite has cut over (plan 033). No prompt may push, deploy, or re-seed the lab, except
G1's walk, which re-seeds the lab only.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | — | ~120k |
| S1 | `ts` | `tooling-engineer` | C1 | — | ~140k |
| B1 | `be` | `be-dotnet` | C1, S1 | — | ~150k |
| TD1 | `qa` | `qa-test-planner` | B1 | — | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | — | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | — | ~150k |
| B2 | `be` | `be-dotnet` | Q1, B1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~150k |
| B4 | `be` | `be-dotnet` | B3 | — | ~145k |
| T1 | `ts` | `tooling-engineer` | S1, B4 | — | ~110k |
| FE1 | `fe` | `fe-react` | C1, B4 | — | ~150k |
| FE2 | `fe` | `fe-react` | FE1 | — | ~150k |
| G1 | `fe` | `fe-react` | FE2, T1, B4, TD2 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~120k |

Landed: C1, S1, B1, TD1, TD2, Q1, B2, B3, B4, T1, FE1, FE2, G1, DOC1 (2026-12-20). No prompt is left.
