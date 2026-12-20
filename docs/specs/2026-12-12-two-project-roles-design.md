# Two project roles — Design

**Date:** 2026-12-12 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F1

## Goal

A project has a **Manager**, who changes its settings, adds and removes its people, cuts its
releases, edits its board columns and workflow, approves its time and staffing and reads its audit
trail, and **Members**, who do everything else in it. Viewer, Test Engineer, Test Lead and Project
Manager are retired. The company keeps Company Admin, Account Manager and Finance; the instance keeps
Instance Admin. The project permission catalogue shrinks from 59 keys to 11, one per thing the
remaining roles and credentials differ on. An assistant does Member work only, whoever its owner is;
a CI credential stays narrow but may now create, edit and comment on issues. No existing grant is
carried over (system plan D5): instances are rebuilt.

Builds on the system plan's §3 *Auth* and *Role grant*, D4 (two roles; code checks permissions and
never role names) and D5 (rebuild). Out: switching the operations modules off (F15); who may
configure AI (F6 binds to `project:settings`).

## Architecture

No new module, no new process. The change sits in two foundation modules and touches every other
module's permission constants:

- **`identity`** owns the catalogue, the roles, grants (`RoleGrantService`), the last-Manager rule,
  the project invitation and project CI credentials (`ApiTokenService`).
- **`project`** owns project creation, which now names a first Manager.
- **Every module** (`repository`, `execution`, `documentation`, `reporting`, `tracker`, `work`,
  `integration`, `time`, `staffing`, …) checks the new keys instead of the old ones. Nothing checks a
  role name, before or after (D4).
- **Frontend:** `frontend/src/lib/permissions.ts` (the catalogue, derived from the contract),
  every `useCan` / `PermissionGate` site, the project settings rail, the company admin screens.
- **Packages:** `@tcms/client`, `@tcms/cli` and `@tcms/mcp` reference permission keys in their
  refusal and filtering code; they move to the new keys.
- **Docs:** the roles spec `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` is rewritten
  first (its §A2–§A7), then its two copies (`docs/specs/permission-matrix-summary.md`, `README.md`)
  and the tests that compare them to the seed.

The permission evaluator itself does not change: union of grants within a level, a project grant
replacing a company-wide one (roles spec §A1.1), and a token resolving to
`evaluate(owner, project) ∩ permissionsOf(token.role) ∩ [token.project]`.

## Components

### The catalogue — 11 project keys

| Key | Lets the holder | Member | Manager | Assistant (`Agent`) | CI credential (`Automation Service`) |
|---|---|:-:|:-:|:-:|:-:|
| `project:read` | See the project, its test cases, issues and board | ✓ | ✓ | ✓ | ✓ |
| `case:create` | Add a test case | ✓ | ✓ | ✓ | ~~quarantine folder only~~ ✓ (→ superseded 2026-12-20, 034 D20) |
| `result:submit` | Start runs, post results, attach evidence | ✓ | ✓ | ✓ | ✓ |
| `issue:write` | Create, edit, move and comment on issues | ✓ | ✓ | ✓ | ✓ |
| `project:contribute` | Everything else a Member does (the old keys folded into it are listed below) | ✓ | ✓ | ✓ | — |
| `time:log` | Log and see their own time on the project | ✓ | ✓ | ✓ | — |
| `project:settings` | Change project settings: general, classification, review policy, integrations and trackers, repositories, notifications, board columns and workflow, archive | — | ✓ | — | — |
| `project:members` | Add, invite, promote, demote and remove the project's people; create and revoke the project's CI credentials | — | ✓ | — | — |
| `project:audit` | Read the project's audit trail | — | ✓ | — | — |
| `release:cut` | Cut (today: publish) a release | — | ✓ | — | — |
| `time:approve` | See and edit everyone's time on the project, approve timesheets, see and allocate the project's staffing | — | ✓ | — | — |

Company Admin and Instance Admin hold all 11 on every project of their reach, as today. Account
Manager and Finance hold none (unchanged). COMPANY- and SYSTEM-scope keys do not change.

**The rule that produced the list:** a key exists where a role or a credential differs on it. The
CI credential's reach needs `project:read`, `case:create`, `result:submit` and `issue:write` apart
from the rest of a Member's work; `time:log` stays apart because it belongs to an operations module
F15 can switch off. The Manager's powers are one key per subject rather than one `project:manage`,
so each later feature extends exactly the one it needs (F6 → `project:settings`, F8 → `release:cut`,
F15 → `time:approve`).

**Old → new.** Every key of today's PROJECT scope maps to exactly one new key:

| New key | Old keys folded into it |
|---|---|
| `project:read` | `project:read`, `case:read`, `issue:read`, `board:read` |
| `case:create` | `case:create` |
| `result:submit` | `run:create`, `result:submit`, `evidence:attach` |
| `issue:write` | `issue:create`, `issue:edit`, `issue:comment`, `defect:create` |
| `project:contribute` | `case:edit`, `case:delete`, `case:comment`, `case:review`, `case:approve`, `suite:manage`, `suite:delete`, `suite:review`, `suite:approve`, `library:manage`, `plan:create`, `plan:edit`, `plan:delete`, `plan:review`, `plan:approve`, `run:execute`, `run:close`, `result:amend`, `evidence:delete`, `report:view`, `report:export`, `doc:read`, `doc:edit`, `doc:review`, `doc:publish`, `artifact:read`, `artifact:edit`, `artifact:delete`, `issue:delete`, `issue:import`, `board:rank`, `release:read`, `release:manage` |
| `time:log` | `time:log` |
| `project:settings` | `project:settings`, `integration:manage`, `board:configure`, `issue:workflow` |
| `project:members` | `project:members` |
| `project:audit` | `project:audit` |
| `release:cut` | `release:publish` |
| `time:approve` | `time:read`, `time:edit`, `time:approve`, `staffing:read`, `staffing:allocate` |
| — (deleted) | `workitem:manage` (read by nothing since 2026-08-30) |

The mapping is the implementation plan's checklist: a check site naming an old key is rewritten to
its new key, and a test greps the trees for any old key left.

### Roles

| Role | Scope | Assignable | Holds |
|---|---|:-:|---|
| **Manager** | PROJECT | to a **person** only, on one project | all 11 |
| **Member** | PROJECT | to a person or a team, on one project, or company-wide as **Member on every project** | the six Member keys |
| **Agent** (an assistant's credential) | PROJECT | no — token only | exactly Member's set, derived from Member's rows in the migration |
| **Automation Service** (a CI credential) | PROJECT | no — token only | `project:read`, `case:create` (~~quarantine only~~ → superseded 2026-12-20, 034 D20), `result:submit`, `issue:write` |
| Company Admin, Account Manager, Finance, Company Member, Instance Admin | as today | as today | as today |

- **One direct grant per grantee per project.** A person or team holds Member or Manager on a
  project, never both; promoting or demoting edits that grant. A company-wide Member grant and a
  project grant can coexist (§A1.1): a project Manager grant on top of Member on every project makes
  the person Manager there.
- **Manager is never granted to a team and never company-wide.** Both are refused at the grant path.
- ~~**The quarantine rule** for the CI credential's `case:create` stays a rule in code, as today, not a
  qualifier.~~ → superseded 2026-12-20 (034 D20): there was never such a rule or folder, and the owner
  dropped the clause. A CI credential adds a case to any suite.
- **The ownership qualifier mechanism** (`OWN`, `PLAN_SCOPE`) stays, unpopulated, as today.
- **The "no approving your own work" switch** stays a per-project setting, on by default; approving
  costs `project:contribute`.
- **Agent token expiry** stays required (90 days on the assistant surface); the consent prompt on
  delete tools in `packages/mcp` stays.

### Services

- **`RoleGrantService`** — grant, change and revoke. Enforces: Manager to people only and only on a
  project; one direct grant per grantee per project; the **last-Manager rule** on revoke and on
  Manager → Member, for every caller including Company Admins. The rule locks the project row
  (`SELECT … FOR UPDATE`) before counting direct Manager grants, so two Managers demoting each other
  at once cannot both succeed.
- **`ProjectInviteService`** (new, `identity`) — `project:members` on the project. Finds or creates
  the account and the company membership exactly as `MembershipInviteService` does (same disclosure
  rule, same idempotency), then grants Member on the project in the same transaction. The invitee
  joins as Member always; a Manager promotes them afterwards.
- **`ProjectCreateService`** — takes `firstManagerId` (default: the caller); refuses a person who is
  not an active or invited member of the company; grants Manager in the same transaction as the
  create.
- **`ApiTokenService`** — a caller holding `project:members` on a project may issue and revoke
  `Automation Service` tokens bound to that project, and list them. Company Admin's company-wide
  `token:issue` is unchanged. A project CI credential is owned by the person who created it, so it
  stops working when they lose access to the project (the existing intersection).
- **`MembershipRemovalService`** — unchanged: removing a person from the company is allowed even if
  it leaves a project with no Manager.
- **Company invitation and SSO JIT provisioning** — confer no project, as today; nothing defaults to a
  project role.

## Data flow

1. A Manager opens Settings → People, invites `dana@acme.test`. `POST /projects/{id}/invitations`
   checks `project:members`, finds or creates Dana's account and `INVITED` company membership, grants
   Member on the project, sends the invitation, and answers the same body whether Dana existed or not.
2. Dana accepts; `InvitationService.accept` grants the `Company Member` baseline as today. Dana sees
   this project and no other.
3. The Manager clicks **Make Manager** on Dana: `PATCH /role-assignments/{id}` `{ roleId: Manager }`.
4. Dana's assistant calls the API with its `Agent` token: effective =
   Dana's Manager set ∩ Member's set ∩ [the token's project] = Member's set. It can edit cases and
   move issues; `PATCH /projects/{id}/settings` answers 403.
5. The Manager creates a CI credential: `POST /projects/{id}/ci-credentials` returns the secret once.
   The pipeline posts results and opens an issue for a new failure; a `DELETE` on that issue answers
   403.

## Error handling

All refusals are `application/problem+json` (§3 convention).

| Situation | Status | `type` slug | Shown as |
|---|---|---|---|
| Revoking or demoting the project's last Manager | 409 | `last-manager` | "<Name> is this project's only Manager. Make someone else Manager first." |
| Granting Manager to a team, or Manager company-wide | 400 keyed on `roleId` | — (validation) | field error on the role picker (never reachable from the screens, which do not offer it) |
| A second direct grant for the same grantee on the same project | 409 | `already-on-project` | "Already on this project as <role>." |
| A Member calling a Manager-only endpoint | 403 | as today | the control is absent for a Member; a direct call answers 403 |
| `firstManagerId` not a member of the company | 400 keyed on `firstManagerId` | — | field error on the picker |
| Invitation email malformed or too long | 400 keyed on `email` | — | field error |
| A CI credential on another project, or by a non-Manager | 403 / 404 | as today | — |

## Testing

- **`SeedDataTest`** (backend) is rewritten around the new matrix: the spec's §A3 compared with the
  seeded rows cell by cell, both ways; `Agent` equals Member's set exactly (derived, both directions);
  `Automation Service` is exactly its four keys; Manager ⊇ Member and Manager − Member is exactly the
  five Manager keys; every PROJECT-scope role holds `project:read`; no row anywhere names a retired
  role or key; every qualifier is `ALL`.
- **Endpoint access tests** (`qa-api-java`): for each controller, a Member is allowed on Member work
  and refused on every Manager-only endpoint; a Manager is allowed; a CI credential is allowed on its
  four keys and refused on the rest; an assistant of a Manager is refused on Manager-only endpoints.
- **Last Manager:** demote and revoke refused with `409 last-manager` for a Manager and for a Company
  Admin; two concurrent demotions leave exactly one Manager; company removal still succeeds and the
  project reports no Manager.
- **Invitation:** new and existing addresses produce field-identical responses; the invitee lands as
  Member and sees only this project.
- **Contract and copies:** both generated schema copies regenerated; `matrixCopies.test.ts`,
  `tierClaims.test.ts`, `citedFiles.test.ts` and `contractPairing.test.ts` green; a sweep removes
  comments that name a retired role as current.
- **Old keys gone:** a test fails if any retired key string appears in `backend/src/main`,
  `frontend/src` (outside generated files) or `packages/*/src`.
- **Frontend** (Vitest + RTL): People renders read-only for a Member and with actions for a Manager;
  the no-Manager banner; the last-Manager refusal shown inline; the first-Manager picker; CI
  credentials list, create (secret shown once) and revoke.
- **UI journeys** (`qa-ui-java`): J1–J5 below.

## Acceptance criteria

- **AC1** — A Member can create, edit and delete test cases, suites, plans, runs, results, documents,
  artifacts and issues, approve cases, suites and plans, order the backlog, edit releases, import
  issues, read reports and log their own time.
- **AC2** — A Member cannot change project settings, board columns or workflow, add or remove people,
  cut a release, see or approve other people's time, allocate staff, or read the audit trail: the
  controls are not offered to them, and the API refuses each with 403.
- **AC3** — A Manager can do everything in AC1 and everything AC2 withholds from a Member.
- **AC4** — A Manager adds an existing company person or team to the project as Member, makes a
  person Manager, makes a Manager a Member again, and removes a person or team from the project.
- **AC5** — A Manager invites a new person by email from the project; the person joins the company and
  the project as Member and, after accepting, sees no other project. The response does not reveal
  whether the address already had an account.
- **AC6** — Removing or demoting a project's only Manager is refused with a message saying to make
  someone else Manager first, whoever tries, Company Admins included.
- **AC7** — A Company Admin can remove from the company a person who is some project's only Manager;
  that project's People screen then says it has no Manager.
- **AC8** — Creating a project asks for its first Manager, prefilled with the creator, and the new
  project has that person as Manager.
- **AC9** — A Company Admin makes a person or team Member on every project; they are Member on every
  existing and every new project, shown on each project's People screen as coming from the company
  and not removable there. A Manager can still make such a person Manager on their project.
- **AC10** — Manager cannot be given to a team or on every project; nowhere offers it.
- **AC11** — A person's assistant can do exactly what a Member can on the projects its owner is on:
  a Manager's assistant is refused every Manager-only action, and a person removed from a project
  finds their assistant refused there at once.
- **AC12** — A CI credential can read the project's cases, issues and board, start runs, post results
  and evidence, add cases ~~to the quarantine folder only~~ (→ superseded 2026-12-20, 034 D20: to any
  suite), and create, edit, move and comment on
  issues; it is refused deleting an issue, editing or deleting a case, reading reports, and every
  Manager-only action.
- **AC13** — A Manager creates a CI credential for their project, sees its secret once, sees the
  project's CI credentials listed, and revokes one; they cannot do so for a project they do not
  manage. A Company Admin can for any project.
- **AC14** — Joining a company by invitation or single sign-on puts a person on no project.
- **AC15** — The only roles offered anywhere are Manager and Member on a project and Company Admin,
  Account Manager and Finance on the company (Instance Admin by the operator); Viewer, Test Engineer,
  Test Lead and Project Manager appear on no screen, in no response and in no seeded row.
- **AC16** — With the project's "no approving your own work" switch on (the default), a Member cannot
  approve a case, suite or plan they authored; with it off, they can.
- **AC17** — Members can see the project's People screen and each person's role, read-only.

## Data model

### Builds on

| Entity | Owner (module · schema) | Defined in | This feature |
|---|---|---|---|
| Role grant (`role_assignment`) | `identity` · public | §3 *Role grant*; `backend/src/main/resources/db/migration/V1__initial_schema.sql:377` | deletes old grants; adds one-grant-per-grantee-per-project uniqueness |
| `role`, `permission`, `role_permission` | `identity` · public | `V1__initial_schema.sql:229`, `:244`, `:274`; `V2__pm_foundation.sql:397` | replaces project roles and keys |
| API token (`api_token`) | `identity` · public | `V1__initial_schema.sql:459` | deletes tokens carrying retired roles |
| Project (`project`) | `project` · public | `V1__initial_schema.sql` | none (the first Manager is a grant) |

### Conventions

Inherited from §3 (tenancy, UUIDs, UTC). No deviation.

### Entities

No new entity. `role` gains two rows (Manager, Member) and loses four. `permission` holds 11 PROJECT
keys instead of 59; COMPANY and SYSTEM keys are untouched.

### Tables

#### `role_assignment` — changed (`V1__initial_schema.sql:377`)

| Change | Detail |
|---|---|
| New partial unique index `uq_role_assignment_project_user` | `(company_id, project_id, user_id)` where `project_id IS NOT NULL AND user_id IS NOT NULL` |
| New partial unique index `uq_role_assignment_project_team` | `(company_id, project_id, team_id)` where `project_id IS NOT NULL AND team_id IS NOT NULL` |

Manager-to-a-person-only and Manager-never-company-wide are enforced in `RoleGrantService`; a check
constraint would have to name a role id, which the schema avoids.

### Reference and seed data

`V16__two_project_roles.sql`:

1. Delete `role_assignment`, `role_permission` and `api_token` rows for Viewer, Test Engineer, Test
   Lead and Project Manager; delete the four `role` rows.
2. Delete every `role_permission` row naming a retired PROJECT key, then the retired `permission`
   rows. Of today's 59 PROJECT keys, 8 stay as they are (`project:read`, `case:create`,
   `result:submit`, `time:log`, `project:settings`, `project:members`, `project:audit`,
   `time:approve`) and 51 are deleted; 3 are added (`issue:write`, `project:contribute`,
   `release:cut`), giving the 11 above.
3. Insert Manager and Member with fixed UUIDs and their `role_permission` rows.
4. Re-seed Company Admin's and Instance Admin's project rows to all 11.
5. Re-seed `Agent` as `SELECT` of Member's rows, and `Automation Service` to its four keys.
6. Update `permission.area` for the new keys (compared with `frontend/src/lib/permissions.ts` by
   `SeedDataTest.areasMatchTheSpa`).

The demo seed (`seed-demo-data`, the `DemoSeedPlan` class; ~~`backend/src/main/java/com/tcms/DemoSeedPlan.java`~~ →
the .NET port of it, 2026-12-16, plan 034 D8) is recast:
every project has a Manager and Members; the Viewer persona is removed.

### Diagrams

None: no lifecycle changes.

### Ownership

All in `identity`; the first-Manager grant is written by `project` through `identity`'s existing
public grant service (a foundation module, so the architecture test allows it; ~~the ArchUnit rule~~ →
`Tcms.ArchitectureTests` on .NET, 2026-12-16).

### Migrations

One forward migration, `V16`. D5 allows it to drop rows without carrying them over; instances are
rebuilt or re-seeded after it lands. No down migration (this repository's convention; the migrator is
DbUp since the .NET rewrite, ~~Flyway~~ → 2026-12-16).

### Open questions

None.

### Routed to data-architect

None.

## Experience

### Builds on

The app shell (`frontend/src/app/TopBar.tsx`, §3); the project settings rail
(`frontend/src/app/nav.ts:422`); the per-project access page
(`frontend/src/features/admin/ProjectAccessPage.tsx`, route `/projects/:projectId/access`); the
company Teams & roles screen (`frontend/src/features/admin/TeamsPage.tsx`); the API tokens screen
(`frontend/src/features/admin/ApiTokensPage.tsx`); the project create dialog
(`frontend/src/features/projects/ProjectCreateDialog.tsx`); the role reference
(`frontend/src/features/admin/RoleReference.tsx`).

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Manager | add a company person or team to the project | weekly | routine | AC4 |
| U2 | Manager | invite a new person by email onto the project | weekly | routine | AC5 |
| U3 | Manager | make someone Manager, or Member again, or remove them | rare | routine | AC4, AC6 |
| U4 | Manager | create or revoke a CI credential | rare | compliance | AC13 |
| U5 | Company Admin | create a project with its first Manager | rare | routine | AC8 |
| U6 | Company Admin | make a person or team Member on every project | rare | routine | AC9, AC10 |
| U7 | Member | see who is on the project and who manages it | weekly | routine | AC17 |

### Navigation

Shell unchanged. Changes:

- **Settings → People** (`/projects/:projectId/settings/people`) replaces the rail's "Access &
  roles" entry (`/projects/:projectId/access`, which redirects here). Listed for everyone on the
  project; actions only with `project:members`.
- **Settings → CI credentials** (`/projects/:projectId/settings/ci-credentials`), listed with
  `project:members`.
- Settings sections that change settings stay listed for readers, as today
  (`useSettingsSections.ts`); their write controls gate on `project:settings`.

### Journeys

**J1 — U1/U3 Add a person and make them Manager** (target: 4 steps)
1. S1 People — **Add people** → S2
2. S2 — pick a person → **Add** → `POST /role-assignments` (Member)
3. S1 — the row shows Member; row menu **Make Manager** → `PATCH /role-assignments/{id}`
4. S1 — the row shows Manager
Failure: `already-on-project` → S2 shows "Already on this project as <role>".
**Acceptance:** AC4, AC3

**J2 — U2 Invite by email** (target: 3 steps)
1. S1 — **Invite by email** → S3
2. S3 — email, name → **Send invitation** → `POST /projects/{id}/invitations`
3. S1 — the row shows Member, "Invited"
**Acceptance:** AC5

**J3 — U3 Demote the last Manager** (target: 2 steps)
1. S1 — the only Manager's row → **Make Member** → `PATCH /role-assignments/{id}`
2. Refused: S1 shows inline "<Name> is this project's only Manager. Make someone else Manager first."
**Acceptance:** AC6

**J4 — U4 CI credential** (target: 4 steps)
1. S4 CI credentials — **Create credential** → S5
2. S5 — name, optional expiry → **Create** → `POST /projects/{id}/ci-credentials`
3. S5 — secret shown once with **Copy**; **Done**
4. S4 — row listed; **Revoke** → confirm → `DELETE /projects/{id}/ci-credentials/{tokenId}`
**Acceptance:** AC13

**J5 — U5 Create a project** (target: 2 steps)
1. Projects → **New project** → dialog with **First Manager** prefilled with the creator
2. **Create** → `POST /projects` → the new project's People lists that person as Manager
**Acceptance:** AC8

### Screens

#### S1 — People

**Route:** `/projects/:projectId/settings/people` · **Actors:** Member (read), Manager, Company Admin
**Page type:** list · **Primary action:** Add people · secondary: Invite by email
**Regions:** no-Manager banner (when no direct Manager grant exists: "This project has no Manager. A
Company Admin can make someone Manager.") · people table: name, role (Manager / Member), from
(direct · team <name> · the company, for Member on every project · Company Admin), status (Invited),
row menu (Make Manager · Make Member · Remove; not on rows from the company or Company Admin rows)
**States:** loading · loaded · empty (only Company Admins) · failed · stale
**Data needed:** the project's grants with grantee names, the company-wide Member grants, the Company
Admins, `project:members` for the caller
**Test ids:** `People.Table` · `People.AddButton` · `People.InviteButton` · `People.NoManagerBanner` ·
`People.RowMenu`
**Serves:** U1, U2, U3, U7 · **Journeys:** J1, J2, J3

#### S2 — Add people (dialog)

Company person-or-team picker (`GET /permissions/{permission}/grantees` style lookup of company
people and teams not yet on the project) · **Add** · role fixed to Member · failed state inline.
**Test ids:** `AddPeople.Picker` · `AddPeople.Submit`

#### S3 — Invite by email (dialog)

Email, display name · **Send invitation** · field errors inline · role fixed to Member.
**Test ids:** `InvitePerson.Email` · `InvitePerson.Name` · `InvitePerson.Submit`

#### S4 — CI credentials

**Route:** `/projects/:projectId/settings/ci-credentials` · **Actors:** Manager, Company Admin
Table: name, created by, created, expires, last used, **Revoke**. Empty state explains what a CI
credential can do (AC12's list, in plain words). **Test ids:** `CiCredentials.Table` ·
`CiCredentials.CreateButton`

#### S5 — Create CI credential (dialog)

Name, optional expiry · **Create** → secret shown once with **Copy** and a warning that it will not be
shown again. **Test ids:** `CiCredential.Name` · `CiCredential.Secret` · `CiCredential.Done`

#### Delta — Project create dialog

Adds **First Manager**: a company-person picker, prefilled with the caller. **Test id:**
`ProjectCreate.FirstManager`

#### Delta — Teams & roles (company)

The grant dialog offers Member on every project, and the company roles; it no longer offers any
project role per project (that is S1's job). **Test id:** unchanged.

#### Delta — Role reference

Shows the six roles (Manager, Member, Company Admin, Account Manager, Finance, Instance Admin) and the
two credential kinds (Assistant, CI credential), each with what it can do in plain words, derived from
the catalogue.

#### Delta — every gated control

Each `useCan` / `PermissionGate` site moves to its new key per the old → new table. A Member no longer
sees the Manager-only controls; nothing else a Member sees changes.

### Rendering plan

All screens are client-rendered React routes inside the existing shell, data through TanStack Query
hooks in `src/api/queries/` (one new file section for people, invitations and CI credentials, keys in
`keys.ts`), states through `DataRegion`. No new component outside `src/components/kit/`.

### Screen ↔ endpoint matrix

| Screen | Endpoints |
|---|---|
| S1 | `GET /role-assignments?projectId=`, `GET /role-assignments` (company-wide rows), `PATCH /role-assignments/{id}`, `DELETE /role-assignments/{id}`, `GET /me/permissions` |
| S2 | `GET /permissions/{permission}/grantees` (existing lookup), `POST /role-assignments` |
| S3 | `POST /projects/{projectId}/invitations` |
| S4, S5 | `GET`, `POST /projects/{projectId}/ci-credentials`, `DELETE /projects/{projectId}/ci-credentials/{tokenId}` |
| Project create | `POST /projects` |

### Cross-cutting

Copy uses the glossary's terms (Manager, Member, Member on every project, CI credential). Errors go
through `lib/describeError.ts`; role labels through `lib/labels.ts`.

### Open questions

None.

## API surface

### Builds on

`docs/specs/openapi.yaml`: `/role-assignments` (`:8094`), `/role-assignments/{assignmentId}`
(`:8157`), `/roles` (`:8080`), `/api-tokens` (`:7619`), `/users` (`:7494`), `/projects`, the
`PermissionKey` (`:18992`) and `Role` (`:18850`) schemas. Error envelope, ids, pagination and auth are
§3's.

### API-wide contract

Inherited unchanged.

### Endpoint map

| Service | Resource | Method | Path | Name | Auth | Success |
|---|---|---|---|---|---|---|
| identity | Project invitations | POST | `/api/v1/projects/{projectId}/invitations` | Invite onto project | `project:members` on the project | 201 new link · 200 already pending |
| identity | Role assignments | PATCH | `/api/v1/role-assignments/{assignmentId}` | Change a project grant's role | `project:members` on its project | 200 |
| identity | Role assignments | POST | `/api/v1/role-assignments` (changed) | Grant | as today; new refusals | 201 / 200 |
| identity | Role assignments | DELETE | `/api/v1/role-assignments/{assignmentId}` (changed) | Revoke | as today; new 409 | 204 |
| identity | CI credentials | GET | `/api/v1/projects/{projectId}/ci-credentials` | List | `project:members` | 200 |
| identity | CI credentials | POST | `/api/v1/projects/{projectId}/ci-credentials` | Create | `project:members` | 201 (secret once) |
| identity | CI credentials | DELETE | `/api/v1/projects/{projectId}/ci-credentials/{tokenId}` | Revoke | `project:members` | 204 |
| project | Projects | POST | `/api/v1/projects` (changed) | Create | `project:create` (company) | 201 |
| identity | Roles | GET | `/api/v1/roles` (changed) | List roles | as today | 200 |

Default sort: CI credentials by `createdAt` descending (as `/api-tokens`).

### Shared schemas

- **`PermissionKey`** — PROJECT members become the 11 keys; COMPANY and SYSTEM members unchanged.
- **`Role.name`** — `Manager`, `Member`, `Company Admin`, `Account Manager`, `Finance`,
  `Instance Admin`, `Agent`, `Automation Service`.
- **`ProjectInvitationInput`** — `{ email: string (≤ 320), displayName: string (1–200) }`, both
  required.
- **`ProjectInvitation`** — the created or existing `RoleAssignment` plus `{ status: 'INVITED' |
  'ACTIVE' }` taken from the membership (never revealing another company's state), `required` on
  every field.
- **`RoleAssignmentChange`** — `{ roleId: uuid }`, required.
- **`CiCredentialInput`** — `{ name: string (1–100), expiresAt?: date-time }`.
- **`CiCredential`** — `ApiTokenView`'s fields; **`IssuedCiCredential`** adds `secret`, once.
- **`ProjectWriteRequest`** — adds optional `firstManagerId: uuid` (default: caller) on create.
- Every new schema carries its `required` array, inline objects included.

### Validation & error contract

| Endpoint | Rule | Status |
|---|---|---|
| POST, PATCH `/role-assignments` | Manager with `teamId`, or Manager with no `projectId` | 400 on `roleId` |
| POST `/role-assignments` | grantee already holds a direct grant on the project | 409 `already-on-project` |
| PATCH, DELETE `/role-assignments/{id}` | would leave the project with no direct Manager | 409 `last-manager` |
| PATCH `/role-assignments/{id}` | `roleId` not a PROJECT-scope assignable role, or the grant is company-wide | 400 on `roleId` |
| POST `/projects/{id}/invitations` | malformed email / name length | 400 on the field |
| POST `/projects` | `firstManagerId` not a member of the company | 400 on `firstManagerId` |
| CI credentials | token not on this project, or not `Automation Service` | 404 |

### Endpoints

Per-endpoint blocks follow the table above; the implementation plan's contract task writes them into
`openapi.yaml` with stubs answering `501`.

### Pagination, filtering & sorting

Lists in this feature are small and unpaged, like `/role-assignments` today.

### Versioning & deprecation

`/api/v1` unchanged. Removing enum members from `PermissionKey` and `Role.name` is breaking for any
outside client; acceptable under D5 (instances rebuilt) and because the only clients are the web app
and `@tcms/*`, which ship with the instance (`docs/specs/client-distribution.md`).

### Outbound webhooks

None.

### Consumers

The web app (S1–S5, deltas); `@tcms/client` (regenerated schema); `@tcms/cli` and `@tcms/mcp`
(permission-key references in refusals and tool filtering).

### Open questions

None.

## Decisions from the interview

- Framing → confirmed as the system plan's brief.
- Manager-only, besides settings and people → cutting a release, board columns and workflow, approving
  timesheets and allocating staff, reading the audit trail → closes *the Member/Manager line*.
- An assistant's reach → Member work only, whoever its owner is → closes *assistant reach*.
- A role on every project → keep Member on every project → opens *exclusion*, *who grants it*.
- Invite by email → always as Member; the Manager promotes afterwards → closes *invite role*.
- Last Manager → every project keeps at least one Manager → opens *first Manager*, *leaver*.
- Member on every project on one project → only a Company Admin removes it; a Manager can still make
  them Manager there → closes *exclusion*.
- CI credential → stays narrow and may also create issues → opens *CI on issues*.
- First Manager → asked on the create form, prefilled with the creator → closes *first Manager*.
- Leaver who is the only Manager → removal from the company is allowed; the project then has none →
  closes *leaver* (the one exception to the last-Manager rule).
- CI on issues → create, comment and edit (including moving), never delete → closes *CI on issues*.
- Who creates CI credentials → a project's Manager too, for their project → closes *CI creator*.
- Approach → shrink the catalogue to what the roles tell apart (approach A of three) → closes
  *catalogue size*.
- Team as Manager → no: Manager is always a named person; teams can be Members → closes *team grants*.

## Engineering calls

- **E1** The project catalogue is the 11 keys above (estimated ~17 at the interview; the derivation
  gives 11); COMPANY and SYSTEM keys unchanged, since F15 owns that side.
- **E2** The assistant credential holds exactly Member's set, derived from Member's rows in the
  migration; its owner still caps it; required expiry and the MCP delete prompt stay.
- **E3** `project:settings` covers integrations, trackers, repositories, notifications, archive,
  board columns and workflow; everyone keeps logging and seeing their own time.
- **E4** Members delete and import issues, order the backlog, edit releases (not cut them) and
  approve; the no-self-approval switch stays, default on.
- **E5** Joining a company (invite or SSO) gives no project; being added to a project makes a person
  a Member; there is no Viewer default.
- **E6** Teams can be made Member of a project or Member on every project; Manager on every project
  is not offered.
- **E7** One migration (`V16`) retires the four roles and their grants and tokens and seeds the new
  ones; instances are rebuilt (D5); demo data is recast.
- **E8** A Manager's invite is one step: company invitation plus project Member grant, same
  disclosure rule as today; existing company people are added from a picker as Member.
- **E9** The last-Manager rule is enforced at the API for every caller, under a project-row lock; a
  project with no Manager says so on People.
- **E10** People and CI credentials live under the project's Settings; `/projects/:projectId/access`
  redirects to People; the company Teams & roles screen keeps company-wide grants.
- **E11** The roles spec, both matrix copies and the comparing tests are rewritten in the same plan,
  spec first.
- **E12** Removing a person from a project stops their assistants there at once (existing token
  intersection).
- **E13** One direct grant per grantee per project, enforced by two partial unique indexes; promote
  and demote edit that grant (`PATCH`) rather than revoke-and-grant, so the last-Manager check is one
  transaction.
- **E14** A project CI credential is an `Automation Service` token bound to the project and owned by
  its creator; project-scoped endpoints rather than widening `/api-tokens`, so a Manager never sees
  the company's other tokens.
- **E15** A test fails if a retired key or role name appears in the source trees, so no check site is
  left on an old key.
- **E16** The spec file follows this repo's dated naming (`docs/specs/YYYY-MM-DD-<name>.md`) rather
  than an `NNN-` prefix.
