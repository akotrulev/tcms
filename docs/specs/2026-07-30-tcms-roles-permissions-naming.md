# TCMS — Roles, Permissions & Naming Conventions

**Status:** Decided 2026-07-30 · authoritative for the M0/M0.5 seed migration
**Revised:** 2026-12-12 (plan 034, `docs/plans/034-two-project-roles.md`) — Part A describes two project roles, two credential kinds and 11 project keys. Design: `docs/specs/2026-12-12-two-project-roles-design.md`. **Specified ahead of the code:** until migration `V16` and the check-site rewrite land, the server still seeds and enforces the matrix in §A8.

**Source:** `docs/plans/2026-07-30-tcms-high-level-plan.md` §6b (roles), §6s (tenancy), §6t (display keys), §6u (branding & names), §6d (vocabularies)

All decisions in this document were taken on 2026-07-30. Where a decision reverses or corrects the plan, the plan sections listed above need the corresponding edit — tracked in *Plan edits required* at the end.

---

## Part 0 — The hierarchy, stated precisely

Getting this wrong propagates into every example, so it is first:

| Level | What it is | Example |
|---|---|---|
| **Instance** | One deployment, operated by you | — |
| **Company** | **A client organisation.** The isolation boundary. | Acme Corporation |
| **Project** | **A full client project** — an entire product or engagement under test. Not a feature, not a module. | Acme Online Banking · Acme Mobile App · Acme Partner Portal |
| **Suite / folder tree** | Structure *within* one project | `Onboarding` › `KYC checks` |
| **Feature dimension** | The classification axis carrying feature-level meaning (§6d) — hierarchical, project-owned | `Payments` › `Refunds` › `Partial refund` |

So "Payments" is a **Feature** (or a suite folder) inside a project — never a project of its own. A company typically holds a handful of projects, not dozens, which is part of why company-scoped display keys work comfortably.

---

## Part A — Roles & Permissions

### A1. The scope model

Three scopes. A `RoleAssignment` grants one role to a **user or a team** on one target.

| Scope | Target | Who assigns | Notes |
|---|---|---|---|
| `SYSTEM` | The instance | — (bootstrapped) | Instance operator only. |
| `COMPANY` | One company | Instance Admin | Applies to **every project in that company, present and future**. |
| `PROJECT` | One project **or the whole company** | Company Admin, or ~~Test Lead~~ → (2026-12-12) the Manager of that project | The finest boundary. No per-suite or per-case ACLs. Granted with **no project** it is *inherited* — Member only since 2026-12-12, see §A1.1. |

Two gates, both required before any row is visible:

```
1. company filter   →  is this row's company one I'm a member of?   (§6s)
2. project grant    →  do I hold any role on this specific project?  (§6b)
```

**Company membership grants authentication into a company and zero project visibility.** A regular user sees only the projects they hold a grant on — not the company's project list, not names in a picker, not counts on a dashboard. With projects being whole client engagements, this is a confidentiality boundary, not just tidiness.

Effective permissions are a **union of allows with no explicit deny**, gated on company membership —
with exactly one exception, §A1.1.

### A1.1. Inheritance — a PROJECT-scope role held company-wide

**Added 2026-08-02.** ~~A PROJECT-scope role may be granted with **no project**, and then means *this
role, on every project in the company, unless that project says otherwise*.~~
→ **superseded 2026-12-12 (plan 034): Member, and only Member, may be granted with no project.** It
then means *Member on every project in the company, present and future*. One grant staffs a person or
a team that works across the whole portfolio, instead of one grant per project and another for every
project created afterwards. **Manager is never granted company-wide** (`400` keyed on `roleId`), and
only a Company Admin removes a company-wide grant: a project's People screen shows it as coming from
the company and offers no Remove.

~~The four PROJECT-scope roles cannot be granted at COMPANY scope (`RoleGrantService.scopeError`
refuses the mismatch, and it should: Viewer granted company-wide would confer `project:read` and
`case:read` over **every project present and future**, which is exactly the boundary §A1 draws).~~
→ **Superseded.** The consequence described is real and is now the stated intent rather than an
accident. What makes it governable is the override below; the old reasoning assumed a company-wide
grant would be irrevocable across the portfolio, and it is not.

**The rule** — ~~and it is the one place in this model where adding a grant REMOVES a permission~~ →
2026-12-12: the evaluator is unchanged, and a project grant can no longer take anything away, because
the only inheritable role is the smaller of the two a person can hold:

| The caller has | On a project with its own grant | On a project without one |
|---|---|---|
| Member on every project only | — | **Member** (inherited) |
| Member on every project **+ project Manager** | **Manager** — the project grant *replaces* it | **Member** |
| Company Admin **+ project Member** | **Company Admin**, unchanged | Company Admin |
| ~~Company-wide Test Lead only~~ | ~~—~~ | ~~**Test Lead** (inherited)~~ |
| ~~Company-wide Test Lead **+ project Viewer**~~ | ~~**Viewer** — the project grant *replaces* it, downward~~ | ~~**Test Lead**~~ |
| ~~Company Admin **+ project Viewer**~~ | ~~**Company Admin**, unchanged~~ | ~~Company Admin~~ |

The struck rows are the examples before plan 034 (superseded 2026-12-12).

Three properties this depends on, each with a test:

1. **Replace, not union.** A project grant wins outright, including when it confers less. Union is
   still the rule *within* a level — two project grants on one project, or two company-wide ones,
   accumulate as before. Only the boundary between the levels is an override.
2. **COMPANY-scope roles and SYSTEM are never overridden.** Company Admin is authority over the
   company, not a default for its projects. Without this, anyone holding `project:members` could
   neutralise the company's administrator by granting them ~~Viewer~~ → Member on a project — a
   privilege inversion of the §A3 shape.
3. **Inheriting every project is not company-level authority.** `evaluateCompanyWide` reads the
   SYSTEM and COMPANY terms only, so ~~a company-wide Test Lead holds `project:settings`~~ → a
   Member on every project holds `project:contribute` on every project and still cannot create one or
   change company settings. This extends the rule that method
   already stated, rather than adding an exception to it.

The switch is *whether a grant naming the project exists*, never *what it confers* — a check written
as "are there project permissions" would union the two and silently undo every restriction, and a
role granting nothing would fail to override at all.

**Company membership still grants zero project visibility.** Inheritance is something an
administrator does deliberately; joining a company confers only the `Company Member` baseline
(§A2).

### A2. Roles

**2026-12-12 (plan 034): six roles and two credential kinds.** A project has a **Manager** and
**Members** and nothing more. The roles are told apart by the one thing the product needs told apart
inside a project — who runs it (its settings, its people, its releases, its time approvals, its audit
trail) — and everybody else does everything else.

| Role | Scope | Built-in | Assignable to | Holds | Intent |
|---|---|---|---|---|---|
| **Manager** | PROJECT | yes | a **person** only, on one project | all 11 project keys | Runs the project: changes its settings, adds, invites and removes its people, cuts its releases, edits its board columns and workflow, approves its time and staffing, reads its audit trail, issues its CI credentials. Does everything a Member does. |
| **Member** | PROJECT | yes | a person or a team, on one project, or company-wide as **Member on every project** | 6 keys (§A3) | Does the work: cases, suites, plans, runs, results, documents, artifacts, issues, approvals, the backlog, releases short of cutting one, reports, and their own time. **What being added to a project gives.** |
| **Company Admin** | COMPANY | yes | a person or a team | every company key, and all 11 project keys on every project of the company | Everything in the companies they're assigned to; nothing outside. Creates projects, manages teams/members/vocabularies/IdP/tokens. ~~Appoints Test Leads.~~ → Appoints Managers (2026-12-12). |
| **Account Manager** | COMPANY | yes | a person | no project key | Owns the client relationship: clients, their contacts, and who is free to staff them. **Sees no money at all** — Billing is absent from their sidebar rather than refused inside it. |
| **Finance** | COMPANY | yes | a person | no project key | Owns the money: rate cards, budgets, expenses, invoices, margin. Reads clients so an invoice can name one; writes nothing about them. **Holds no project grant**, so a COMPANY-scope role does not become a way to read every project's test content. |
| **Instance Admin** | SYSTEM | yes | a person, by the operator | everything, every company | The operator. Provisions companies, appoints their admins. Reach into client content is audited in *the client's* trail. |

**The two credential kinds** are role rows that nobody is ever *given*. A token carries one, `GET /roles`
lists both, and `assignable = false` on both.

| Credential | Role row | Carried by | Holds |
|---|---|---|---|
| **Assistant** | **Agent** | a person's CLI or MCP token | exactly Member's six keys (§A6a) |
| **CI credential** | **Automation Service** | a pipeline's token | `project:read` · `case:create` (quarantine folder only) · `result:submit` · `issue:write` (§A6) |

**Retired 2026-12-12 (plan 034).** Their grants and tokens are not carried over: instances are rebuilt.

| Retired role | Scope | What it was for |
|---|---|---|
| ~~**Test Lead**~~ | ~~PROJECT~~ | ~~Full control of their project(s): Test Engineer plus giving approvals and adding and managing permission on the project.~~ |
| ~~**Test Engineer**~~ | ~~PROJECT~~ | ~~The working contributor role, granted explicitly and never a default: full CRUD over everything in the project.~~ |
| ~~**Project Manager**~~ | ~~PROJECT~~ | ~~Ran the delivery of a project — issues, board, releases, staffing, timesheets — and authored and approved nothing in the test repository.~~ |
| ~~**Viewer**~~ | ~~PROJECT~~ | ~~Read-only, plus commenting and report export. The default everywhere.~~ |

**Grant rules** (2026-12-12; `RoleGrantService` enforces them):

- **One direct grant per person or team per project.** Member or Manager, never both. Promoting and
  demoting edit that grant (`PATCH /role-assignments/{id}`); granting a different role beside it is
  `409 already-on-project`, and re-granting the identical one changes nothing (`200`). Two partial
  unique indexes on `role_assignment` hold it. A company-wide Member grant coexists with a project
  grant (§A1.1).
- **Manager is a named person on one project.** A team grant or a company-wide grant naming Manager
  is `400` keyed on `roleId`.
- **A project keeps at least one Manager.** Demoting or removing the last direct Manager grant is
  `409 last-manager`, for every caller, Company Admins included. **The one exception:** removing the
  person from the *company* is allowed, the project then has no Manager, and its People screen says so.
- **A new project has a first Manager:** `POST /projects` takes `firstManagerId`, the caller by
  default, who must be an active or invited member of the company (`400` keyed on `firstManagerId`).
- **A Manager adds and invites people.** Existing company people and teams join as Member; an invitation
  by email joins the person to the company and the project as Member in one step, and answers the same
  body whether the address had an account or not.
- **Members see who is on the project and who manages it**, read-only.

### The history of the role set

~~**Naming decided: `Company Admin` (COMPANY) + `Test Lead` (PROJECT).** "Admin" and "Lead" signal different kinds of authority, and Test Lead is the standard TCMS term. No audit line ever needs a scope qualifier.~~
→ superseded 2026-12-12 (plan 034): **`Company Admin` (COMPANY) + `Manager` (PROJECT).** "Admin" and "Manager" still signal
different kinds of authority, so no audit line needs a scope qualifier.

~~**These six are the complete set of *assignable* roles in v1.**~~ → **superseded 2026-08-08 by `V41`: these six are the complete *role* set, and five of them are assignable.** Automation Service is one of the six and is not one of them — it is a capability set a *credential* carries, which this table has said since M0 and nothing enforced. The two lists were the same list until today, and the sentence `V15` and `V40` were both careful to keep literally true is retired rather than reworded, because the care was spent on the wrong invariant: what mattered was never "the six are assignable" but "no role outside the catalogue is". Seeded, immutable, **not cloneable — no custom roles at all**, not even clone-and-edit. A client needing something between two tiers gets the higher one, or the built-in boundary is drawn wrong and should be fixed. Enforcement is permission-based (nothing checks a role name), so adding a role designer later is additive — phase 3, on evidence of demand.

**→ superseded again 2026-08-30 by `V2` (expansion D3): there are nine roles and eight of them are assignable.** Project Manager (`PROJECT`), Account Manager and Finance (`COMPANY`) are seeded, immutable and grantable like the rest; `Automation Service` remains the one of the nine that is not. Still **no custom roles at all**, not even clone-and-edit, and D3's own note records the role that was considered and refused: there is no Developer role, because the difference between a developer and a Test Engineer is which screens they open and not what they may do. The count in this sentence has now moved three times (`V15`, `V40`, `V2`) and the invariant under it has not: **no role outside the catalogue exists.**

**→ superseded again 2026-12-12 (plan 034): six roles and two credential kinds, six of the eight
assignable.** Still no custom roles, and the Developer refusal above stands for the same reason, one
step further: a developer is a Member. The invariant has not moved: **no role outside the catalogue
exists.** A project needing something between Member and Manager gets one of the two.

### Company Member, and the rows nobody chooses

**One further row exists in `role`** beside the eight above, and it is neither a role nor a credential
kind.

| Role | Scope | Built-in | Assignable | Listed by `GET /roles` | Carried by a token | Intent |
|---|---|---|---|:--:|:--:|---|
| **Company Member** | COMPANY | yes | **no** | no | no | Exactly `company:read`, granted automatically to every member on joining. Never offered, never revocable. Added 2026-08-01 by `V15` — the mechanism §A3's "`company:read` for every member" needed rather than a tier. |

~~| **Agent** | PROJECT | yes | no | yes | yes | Test Engineer entire, minus `company:read` alone (`V40`, `V52`). |~~
→ superseded 2026-12-12 (plan 034): Agent is one of the two credential kinds above, and equals Member.

**`Company Member` is not in the table above because nobody ever *chooses* it**: it is granted by the act of joining, it is filtered out of `GET /roles`, `POST /role-assignments` refuses it, and `GET /role-assignments` does not list its grants — so nothing renders a Revoke whose effect would be to take away a colleague's sight of the company with no repair short of the operator CLI.

**Why `Agent` and `Automation Service` are listed and not assignable.** Nobody is ever *an* Agent —
it is a property of a credential, not of a person — yet the token-issue form is the only place it is
ever chosen, so hiding it there would make the role inert. There are **four** questions — may a person
hold it, may a token carry it, is it listed, may an existing grant be revoked — and `role.assignable`
answers only the first. Refusing a revoke says *removing this does damage the endpoint cannot repair*,
and only `Company Member` qualifies: a grant of a credential role made before the rule existed stays on
`GET /role-assignments` so an administrator can revoke it. Only the grant path reads the flag.

~~**The six are still the whole of what an administrator can do**, in the sense that no seventh tier exists; five of them are what an administrator can *give somebody*. `openapi.yaml`'s `Role.name` enum gains `Agent` (it is on the wire) and keeps excluding `Company Member` (it is not).~~
→ superseded 2026-12-12 (plan 034): `openapi.yaml`'s `Role.name` carries the eight names above and still excludes `Company
Member`; a `Role` carries `assignable`, so a grant picker can tell "cannot be granted to anyone" from
"wrong scope for this grant".

~~**Why it had to be a new role rather than a reuse.**~~ **Why `Company Member` is its own role.** A
company-wide ~~Viewer~~ → (2026-12-12) Member reads every project, and `Company Member` must convey
nothing about any project, so the two cannot be one role. Company Admin confers everything.
`Company Member` is **not** a "company-wide read-only stakeholder": that one would read every project;
this one grants nothing about any project, which is what makes it safe to hold universally.

~~**Viewer is the default at every entry point:** accepting a company invitation, SSO JIT provisioning, and project assignment. One rule at both levels — the cost of an unintended Viewer is nothing; the cost of an unintended contributor is edits to a client's test assets.~~
→ superseded 2026-12-12 (plan 034): **there is no default project role.** Joining a company (invitation or SSO) confers no
project; being added to a project makes a person a Member (§A7). The reasoning that chose Viewer —
the cost of an unintended contributor is edits to a client's test assets — is answered by the first
half: nobody lands on a project that somebody did not put them on.

### A3. Permission matrix

`✓` granted · `—` not granted · anything else is a qualifier that narrows the grant. **Every row of
`role_permission.qualifier` is `'ALL'`** (§A5); the one narrowed cell is the CI credential's
`case:create`, which is narrowed by a *rule* and not by the qualifier column.

**MEM** Member · **AS** Automation Service (CI credential) · **AG** Agent (assistant) · **MGR** Manager ·
**CA** Company Admin · **IA** Instance Admin — and, in the `COMPANY` tables, **AM** Account Manager ·
**FIN** Finance

#### Project

**2026-12-12 (plan 034): 11 keys, one per thing the roles and credentials differ on.** ~~59 keys, one
per verb and resource~~ → superseded 2026-12-12 (plan 034); the old matrix, its argument and the key-by-key mapping are in §A8.

| Permission | MEM | AS | AG | MGR | CA | IA | Covers |
|---|:--:|:--:|:--:|:--:|:--:|:--:|---|
| `project:read` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | See the project, its test cases, issues and board |
| `case:create` | ✓ | quarantine only | ✓ | ✓ | ✓ | ✓ | Add a test case |
| `result:submit` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | Start runs, post results, attach evidence |
| `issue:write` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | Create, edit, move and comment on issues; file defects |
| `project:contribute` | ✓ | — | ✓ | ✓ | ✓ | ✓ | Everything else a Member does: edit and delete cases, suites, plans and evidence; the shared library; comment, review and approve; run and close; documents, artifacts and reports; delete and import issues; order the backlog; edit releases |
| `time:log` | ✓ | — | ✓ | ✓ | ✓ | ✓ | Log and see their own time on the project |
| `project:settings` | — | — | — | ✓ | ✓ | ✓ | General, classification, review policy, integrations and trackers, repositories, notifications, board columns and workflow, archive |
| `project:members` | — | — | — | ✓ | ✓ | ✓ | Add, invite, promote, demote and remove the project's people; create and revoke its CI credentials |
| `project:audit` | — | — | — | ✓ | ✓ | ✓ | Read the project's audit trail |
| `release:cut` | — | — | — | ✓ | ✓ | ✓ | Cut (today: publish) a release |
| `time:approve` | — | — | — | ✓ | ✓ | ✓ | See and edit everyone's time, approve timesheets, see and allocate the project's staffing |

**The rule that produced the list:** a key exists where a role or a credential differs on it. The CI
credential's reach needs `project:read`, `case:create`, `result:submit` and `issue:write` apart from
the rest of a Member's work; `time:log` stays apart because it belongs to an operations module that can
be switched off. The Manager's powers are one key per subject rather than one `project:manage`, so a
later feature extends exactly the one it needs.

**Three things the table does not show:**

- **The quarantine rule** is a rule in code. The CI credential's `case:create` adds cases to the
  quarantine folder only.
- **Approving is `project:contribute`**, so a Member approves. What stops self-approval is the
  per-project *no approving your own work* setting, on by default.
- **Documentation and artifact reads are checked by the project read gate** (`project:read`), as
  `doc:read` and `artifact:read` were (§A8). The `—` under AS for `project:contribute` therefore does not
  stop a CI credential reading a project's pages and artifact register. Writing them, and reading
  reports, are refused.

#### Company — `COMPANY` scope

| Permission | IA | CA | AM | FIN | Every member | Covers |
|---|:--:|:--:|:--:|:--:|:--:|---|
| `company:read` | ✓ | ✓ | ✓ | ✓ | ✓ | Company profile, name, slug, branding, plus the settings view |
| `company:settings` | ✓ | ✓ | — | — | — | Branding, policies, defaults |
| `company:members` | ✓ | ✓ | — | — | — | Invite, remove, set membership display names |
| `company:teams` | ✓ | ✓ | — | — | — | Teams, nesting, leads, org-chart structure |
| `company:vocabulary` | ✓ | ✓ | — | — | — | Test Type / Level / Phase values |
| `company:idp` | ✓ | ✓ | — | — | — | Identity providers, claim→role mappings |
| `project:create` | ✓ | ✓ | — | — | — | Create projects in the company |
| `token:issue` | ✓ | ✓ | — | — | — | API / CI tokens |
| `audit:view` | ✓ | ✓ | — | — | — | The company-wide audit log |

**`company:read` is granted to every company member explicitly**, rather than being implicit in membership — one uniform mechanism, and every check is a real permission check.

**How "every member" is actually delivered — corrected 2026-08-01.** ~~It is seeded onto five of the six built-in roles, so holding any of them holds it.~~ → **superseded.** That is what `V3` did, and it did not work: four of those five roles are **PROJECT-scope**, while a company-level question is answered from the SYSTEM and COMPANY terms only (`PermissionEvaluator.evaluateCompanyWide`, deliberately — see below). So the permission this table says every member holds was **unreachable at company scope for everyone below Company Admin**, which is the defect handoff §39 found and §43 repaired. The per-role grants above are unchanged and still correct; what carries the permission company-wide is the **Company Member** baseline of §A2, granted on joining.

**The repair that was rejected, so it is not re-proposed:** letting the evaluator answer "held anywhere in this company". It fixes `company:read` and breaks the scope model — `case:delete` held on one project would then read true for the whole company, and every company-scope gate in the product would be answering a question about one project. Scope is what makes a ~~Test Lead the lead~~ → (2026-12-12) Manager the manager of *one* project. ~~`case:delete`~~ → `project:contribute` is today's name for the key in that example.

#### Clients — `COMPANY` scope

| Permission | IA | CA | AM | FIN | Every member | Covers |
|---|:--:|:--:|:--:|:--:|:--:|---|
| `client:read` | ✓ | ✓ | ✓ | ✓ | — | Client organisations, their contacts, and the projects attached to them |
| `client:create` | ✓ | ✓ | ✓ | — | — | Record a new client organisation |
| `client:edit` | ✓ | ✓ | ✓ | — | — | Edit a client and its contacts |
| `client:delete` | ✓ | ✓ | ✓ | — | — | Delete a client |

**Finance reads clients and writes none of them.** An invoice has to name a client, so the read is
structural; editing the record is the Account Manager's job under their own login.

**~~A Project Manager~~ → (2026-12-12) A Manager is `PROJECT` scope and therefore holds no
`client:*` key at all** — a company-wide grant would be an unreachable row for them (§43). The project form's client picker is
served from the project-settings endpoint under `project:settings`, which is plan 010's D-M0-9 and
is module Mc's to build.

#### Staffing — `COMPANY` scope

| Permission | IA | CA | AM | FIN | Every member | Covers |
|---|:--:|:--:|:--:|:--:|:--:|---|
| `staffing:directory` | ✓ | ✓ | ✓ | ✓ | — | The company-wide capacity view and the skills directory — who has a skill and when they are free |
| `staffing:profile` | ✓ | ✓ | ✓ | — | — | Maintain people's skills and staffing profiles |
| `staffing:absence` | ✓ | ✓ | ✓ | — | — | Record absence on somebody else's behalf |

The per-project half — ~~`staffing:read` and `staffing:allocate`~~ → `time:approve` (2026-12-12) —
is in the `PROJECT`-scope table above, and the split is the point: "who is on *this* project" is a
project question ~~a Project Manager~~ → a Manager answers, and "who in the company has this skill" is a company one.
Finance holds `staffing:directory` because utilisation is a money question as much as a staffing
one.

#### Money — `COMPANY` scope

| Permission | IA | CA | AM | FIN | Every member | Covers |
|---|:--:|:--:|:--:|:--:|:--:|---|
| `ratecard:read` | ✓ | ✓ | — | ✓ | — | Rate cards, and what an hour is charged at |
| `ratecard:manage` | ✓ | ✓ | — | ✓ | — | Create and edit rate cards |
| `billing:read` | ✓ | ✓ | — | ✓ | — | Budgets, invoices and margin |
| `billing:budget` | ✓ | ✓ | — | ✓ | — | Set and edit a project's budget |
| `billing:expense` | ✓ | ✓ | — | ✓ | — | Record an expense against a project |
| `billing:invoice` | ✓ | ✓ | — | ✓ | — | Draft and edit an invoice |
| `billing:issue` | ✓ | ✓ | — | ✓ | — | Issue an invoice, locking its lines |

**The sharpest boundary in the catalogue.** These seven keys are held by Finance, Company Admin and
Instance Admin and by **nobody else** — not by an Account Manager, who owns the client relationship
and never sees its price, and not by ~~a Project Manager~~ → a Manager, whose budget view is a percentage on the
project overview rather than a number in a currency. That needs a test asserting the negative, not a
careful reading of this table, and `SeedDataTest.moneyIsFinanceAndAdminsOnly` is it.

**Account Manager and Finance hold no `project:read` and no ~~`report:view`~~ → `project:contribute`
(2026-12-12), deliberately.** Both are `COMPANY` scope, so either key would open **every project in the company, present and future** —
the boundary §A1 draws and the reason `Company Member` exists. A Finance user pricing approved hours
reads `time_entry` under `billing:invoice`; a client page listing its projects is served from the
client aggregate under `client:read`.

#### System — `SYSTEM` scope

| Permission | IA | Covers |
|---|:--:|---|
| `company:create` | ✓ | Provision a company (script-driven, §6s) |
| `company:delete` | ✓ | Purge — policy is *suspend, never delete* |
| `company:suspend` | ✓ | Suspend / resume |
| `user:manage` | ✓ | Global user directory across all companies |
| `role:manage` | ✓ | The role catalogue |
| `system:settings` | ✓ | Instance settings |
| `instance:audit` | ✓ | Instance-wide audit log |

**`user:manage` reads are audited as operator access**, same as content access — a cross-client directory listing is client-adjacent data even though it isn't test content.

### A4. What separates the tiers

**Member → Manager: five keys** (2026-12-12, plan 034), a closed set:

| What a Manager may do that a Member may not | Key |
|---|---|
| Change the project's settings, integrations, board columns and workflow | `project:settings` |
| Add, invite, promote, demote and remove its people; manage its CI credentials | `project:members` |
| Read its audit trail | `project:audit` |
| Cut a release | `release:cut` |
| See, edit and approve everyone's time; allocate its staffing | `time:approve` |

Nothing else, asserted exactly in both directions against the seeded rows: a key leaving the list is a
capability handed to every Member and a key joining it is one taken away, and either needs this table
edited first. **Approvals are no longer on the line**: a Member approves, and the *no approving your own
work* setting is what keeps a sign-off a second person's.

**Manager → Company Admin** — same powers, wider target, plus company configuration and project
creation.

**Company Admin → Instance Admin** — company lifecycle, the global user directory, the role catalogue,
instance settings. Crosses the client boundary; nothing below it does.

#### ~~Test Engineer → Test Lead~~ → superseded 2026-12-12 (plan 034)

Kept for its argument, chiefly why a principle restated twice gave way to a tier.

**Test Engineer → Test Lead**, ~~three lines~~ → **two, since `V52` (2026-08-15, §210)**, and they are a **closed set of ~~seven~~ ten keys** rather than three descriptions:

| What a Test Lead may do that a Test Engineer may not | Keys |
|---|---|
| **Give approvals** | `case:approve` · `suite:approve` · `plan:approve` |
| **Add and manage permission on the project** | `project:members` · `project:settings` · `project:audit` · `integration:manage` |
| **And manage its issues** | `issue:delete` · `issue:workflow` · `issue:import` |

~~Test Lead minus Test Engineer is exactly seven keys.~~ → **superseded 2026-08-30 (`V2`, plan 010): it is ten.** D3 of the project-management expansion gives Test Lead `issue:*` and Test Engineer `issue:create`/`issue:edit`/`issue:comment`, so `issue:delete`, `issue:workflow` and `issue:import` join the delta. **The line itself did not move** — it is still approvals and project configuration:

    case:approve · suite:approve · plan:approve            giving approvals
    project:members · project:settings · project:audit     managing the project
    integration:manage                                     and its integrations
    issue:delete · issue:workflow · issue:import           and its issues

Deleting an issue and configuring the project's workflow are the second clause, not a third category. The seven were not wrong; there are three more of the same kind.

Nothing else. `SeedDataTest.testEngineerToTestLeadBoundary` asserts that delta **exactly, in both directions**, so a key leaving the list is a capability handed to contributors and a key joining it is one taken away — either needs this table edited first. The previous shape asserted the keys somebody thought to name and said nothing about a key nobody did.

1. ~~**Creative vs destructive** — a Test Engineer is never blocked from *producing*, only from unmaking **someone else's** work: `case:delete` and `evidence:delete` are `OWN`-qualified, and `suite:delete`, `plan:delete`, `run:close`, `result:amend` are Lead-only.~~
   ~~**→ rewritten 2026-08-14 (`V51`, §207). Content vs shared structure and judgement** — a Test Engineer has full CRUD over the *content* of the repository, **including content somebody else authored**: cases, their steps, plans and evidence, created, edited and deleted without regard to who wrote them. What stays Lead-only is not "destruction" and is certainly not authorship: `suite:delete` and `artifact:delete` — **shared structure**; `run:close` and `result:amend` — **judgements about the work**, not CRUD on an artifact.~~

   **→ REMOVED 2026-08-15 (`V52`, §210). There is no line here at all.** A Test Engineer creates, edits and deletes everything in the project: cases, steps, suites, plans, runs, results, evidence, documents and artifacts, whoever authored them and whatever kind of thing they are.

   **This is the second rewrite of this principle in six weeks, and the third statement of it, which is the argument for deleting it rather than narrowing it again.** `V3`/`V12` called it *creative vs destructive* and policed it with an authorship qualifier; `V51` called it *content vs shared structure and judgement* and policed it with a tier; each rewrite kept the intuition and moved the boundary. What both had in common is that the line was legible to whoever wrote it and not to the contributor standing in front of a greyed-out button on a colleague's abandoned duplicate — and each time, the case that broke it was an ordinary one, not an edge case. A principle that has to be restated every time it meets the workflow is not the principle; the tier is.

   What replaces it as the safety story: **soft delete on every one of these tables**, the audit trail, and the fact that a contributor is an *explicit* grant and never a default (§A7).
2. **Review vs approve** — anyone can comment, contributors can review, only Lead+ signs off. **This is now one of the two lines rather than one of three**, and it is untouched by `V52`.

   **What `*:approve` buys, stated once (2026-08-15, §208):** granting a sign-off, and moving an artifact that *currently has one* — wherever it is going. It does **not** buy the authoring ladder's other rungs. A case or suite that nobody signed off is moved by its edit key (`case:edit` / `suite:manage`) in every direction the ladder has, **including `DEPRECATED`, and including back out of it**. This is principle 1's rewrite applied to a gate rather than to a grant: retiring unsigned content is content work, and it had been costing `*:approve` on an argument — *"retiring is the soft form of a delete, and the delete is Lead-only"* — that `V51` deleted the premise of on a case and that never held on a suite, where `suite:delete` **removes** the folder while deprecating keeps it, keeps its members, and can be undone. No permission moved and no grant changed; the catalogue was the same 55 keys and the same rows (89 since `V2`, and that change moved no `*:approve` row either). See `LifecycleLadder.permissionFor`, which is the one place the rule is written.
3. **Content vs configuration** — project settings, members, integrations and the audit trail are Lead-only. **Renumbered to line 2 of two by `V52`; the content is unchanged**, and it is the half of the requirement that says *"adding and managing permission on the project"*. All four keys stay, including `project:audit` — reading who changed what is part of administering access, not part of doing the work.

**Test Lead → Company Admin** — same powers, wider target, plus company configuration and project creation.

**Company Admin → Instance Admin** — company lifecycle, the global user directory, the role catalogue, instance settings. Crosses the client boundary; nothing below it does.

### A5. The ownership qualifier

**2026-12-12 (plan 034): nothing here changes.** Every grant is unqualified and the mechanism stays,
unpopulated. The keys named below (`case:delete`, `evidence:delete`, `artifact:edit`) are now part of
`project:contribute` and the roles named below are retired; the history stays because it is the
argument for keeping the mechanism.

~~`case:edit`,~~ `case:delete` and `evidence:delete` are `OWN`-qualified for Test Engineer: they apply to content the caller authored, in any state. Implemented as an `OWN` qualifier resolved against `createdBy` — **not** as separate `case:edit:own` permissions.

**→ superseded 2026-07-31: `case:edit` is *not* `OWN`-qualified.** This line was the only place it was, and it contradicted both the permission table above (plain ✓ for Test Engineer) and §A3's own principle one screen up — *"a Test Engineer is never blocked from producing, only from unmaking **someone else's** work"* — which names `case:delete` and `evidence:delete` and deliberately not this. The failure the old reading produces is not theoretical: a Test Engineer who spots a wrong expected result in a colleague's case could not fix it, in a product whose entire subject is a **shared** test repository. Editing is producing; deleting is unmaking. The qualifier stays exactly where the principle puts it, and is still owed to `case:delete` (unimplemented as of backend M1 slice 7, which gates `case:edit` unqualified).

**→ superseded 2026-08-14 (`V51`, handoff §207): NO grant is `OWN`-qualified. The section title is now historical.**

`case:delete` and `evidence:delete` are plain ✓ for Test Engineer, and the population of the qualifier is **zero rows**. The 2026-07-31 note above got the *direction* right and drew the line one key too early: "editing is producing; deleting is unmaking" reads well and does not survive the case a colleague duplicated and abandoned. Both keys are now decided by the role alone.

**The mechanism is deliberately kept, unpopulated.** `OWN` remains a legal value of `role_permission.qualifier`, a `PermissionQualifier` member, and a live arm of `IdentityProjectAccess.canDoOnAuthored`; `CaseDeleteService` still routes through the authorship gate and still carries the distinct "you can only delete test cases you created" refusal. Three reasons, in order of weight:

1. **The qualifier is data.** Deleting the arm is what would make a future `OWN` grant fail *open* at whichever gate forgot it. Keeping it means a grant means what the row says.
2. ~~`PLAN_SCOPE` (`V19`) is the same mechanism and *is* populated, so the column, the enum and the resolution seam are earning their keep regardless. What removal would save is one enum member and one switch arm.~~ **→ EXPIRED 2026-08-15 (`V52`, §210).** See below.
3. Rebuilding "only what you wrote" later costs a migration, a gate change and a contract change; keeping it costs a comment.

**Read the empty population as a decision, not a seeding bug** — that is exactly what `SeedDataTest.ownIsCarriedByNoGrant` asserts, in both directions, and it is the check that fails if a later migration quietly reintroduces authorship-scoped CRUD.

#### `PLAN_SCOPE` is now empty too — 2026-08-15 (`V52`, §210)

`artifact:edit` was the **only key in the catalogue that ever carried `PLAN_SCOPE`**: Test Engineer's grant (`V19`) and Agent's copy of it (`V40`). `V52` de-qualified both, because a contributor edits unqualified. So **every row of `role_permission.qualifier` is now `'ALL'`**, and *neither* restrictive value is reachable from seeded data.

**Reason 2 above was load-bearing and it is gone.** It is struck through rather than quietly dropped because it was the only one of the three that claimed the mechanism was *in use*; the other two are both arguments from future cost. The mechanism is still kept — `PermissionQualifier`'s two restrictive members, `IdentityProjectAccess.canDoOnAuthored`, the plan-scope resolution arm — on reasons 1 and 3 alone, and that is a weaker footing recorded as such.

`SeedDataTest.everyQualifierIsAll` pins the column in both directions, the way `ownIsCarriedByNoGrant` pinned one value. **If a later slice proposes deleting the mechanism, this is the paragraph to read first**: the argument for keeping it was already down to two reasons, and neither of them is "it is in use".

### A6. Automation Service — the exact grant

Deliberately the smallest role in the product, because a leaked CI token is the realistic breach.
~~Eight keys~~ → **four keys since 2026-12-12 (plan 034)**:

```
project:read      ✓  see the project, its cases, issues and board
case:create       ✓  restricted to the quarantine folder
result:submit     ✓  start runs, post results, attach evidence
issue:write       ✓  create, edit, move and comment on issues
```

Everything else denied. A leaked token can post results, add quarantine stubs and create or change
issues; it cannot delete an issue, edit or delete a case, close a run, read reports, or do anything a
Manager does.

**`issue:write` joined on 2026-12-12** (the owner's call in plan 034's interview: the credential stays
narrow and may also create issues — create, comment and edit, moving included, never delete). A
pipeline that finds a new failure opens the issue for it and keeps it current. ~~`issue:create` was
considered and refused — a pipeline that can open work items is a pipeline that can fill somebody's
backlog from a loop.~~ → superseded 2026-12-12 (plan 034). **The objection is still true** and is now a cost carried: a looping or
leaked pipeline can fill a backlog, and what answers it is that it cannot delete, that every write is
audited, and Revoke.

**Two ways to issue one.** A Manager creates, lists and revokes their own project's CI credentials
(`/projects/{projectId}/ci-credentials`, `project:members`); the secret is shown once. A Company Admin
also issues one through `POST /api-tokens` (`token:issue`). Either is bound to one project and owned by
whoever created it, so it stops working when that person loses the project (the intersection in §A6a).
Expiry is optional (§A7).

**Nobody holds it**: `assignable = false`, so `POST /role-assignments` refuses it. `project:read` is in
the grant because every project-scoped path asks for it first; without it the other three are
unreachable, which is how this role was inert from `V3` to `V16` (history below).

#### ~~The grant before plan 034~~ → superseded 2026-12-12 (plan 034)

Deliberately the smallest role in the product, because a leaked CI token is the realistic breach. ~~Six keys~~ → **eight since `V2` (2026-08-30)**:

```
case:read         ✓
run:create        ✓
result:submit     ✓
evidence:attach   ✓
case:create       ✓  restricted to the quarantine folder
project:read      ✓  visibility precondition, not a capability — see below
issue:read        ✓  V2, 2026-08-30
board:read        ✓  V2, 2026-08-30
```

Everything else denied. A leaked token can post results and add quarantine stubs; it cannot edit or delete a real case, close a run, or read reports.

**`issue:read` and `board:read` joined on 2026-08-30 (`V2`, expansion D3) and are the whole of what the expansion gives this role.** A CI job that posts a result and can say which story the failure belongs to is the case D3 names; nothing about it is a write, and `issue:create` was considered and refused — a pipeline that can open work items is a pipeline that can fill somebody's backlog from a loop. The paragraph above is unchanged in substance: two more reads on a credential that already reads the project's cases.

**Nobody holds it. `V41` (2026-08-08) made it `assignable = false`**, so `POST /role-assignments` refuses it and the grant pickers drop it — it is chosen in the token-issue form and nowhere else, exactly like `Agent` (§A6a). The grant above is unchanged, and so is everything about issuing it: this is the smallest role in the product and it is the one every CI credential carries. **Grants that already existed are kept and stay revocable** — see `V41` §1 for why that is a *different* rule from assignability, and §A2 for the sentence about "the six" that it retired.

**`project:read` was missing until `V16`, and its absence made the other five unreachable.** It is
not a sixth capability: it is the permission `ProjectAccess.canView` asks, and every project-scoped
endpoint asks `canView` first so that a project in another company and a project you hold no grant
on are the same 404 (§6t). A PROJECT-scope role without it therefore does not lose the project list
— it 404s on **every** project-scoped path, so a role that looks correct in this spec, in the seed
and on the roles screen is inert over HTTP. Automation Service was in that state from `V3` until
`V16`, which means the role M3's ingestion depends on could not post a result.

The repair grants the precondition rather than weakening what `canView` asks — the same choice made
for `company:read` (handoff §43), and for the same reason: loosening a gate to reach a permission is
how a gate stops meaning anything. This does not widen the paragraph above, which is about what a
stolen token can *do*; a token that may read the project's cases can hardly be prevented from
knowing the project exists.

**The rule is now machine-checked**, not restated here and hoped for:
`SeedDataTest.everyProjectScopeRoleHoldsTheVisibilityPrecondition` derives from the catalogue that
no PROJECT-scope role holds permissions without `project:read`.

### A6a. Agent — the exact grant

**Token-only, PROJECT scope.** The role an AI assistant — a CLI or an MCP server — carries when acting
through the REST API for the person who issued the token.

**2026-12-12 (plan 034): Agent equals Member.** Exactly Member's six keys, **derived from Member's rows
in the migration** (`INSERT … SELECT`) so the two cannot drift, and asserted in both directions.
~~Test Engineer entire, minus `company:read`~~ → superseded 2026-12-12 (plan 034).

```
effective = evaluate(ownerId, projectId) ∩ permissionsOf(Agent) ∩ [the token's project]
```

- **An assistant does Member work only, whoever its owner is.** A Manager's assistant is refused every
  Manager-only action (`project:settings`, `project:members`, `project:audit`, `release:cut`,
  `time:approve`).
- **It never exceeds its owner.** Removing a person from a project stops their assistants there at once.
- **It gains approval, which it did not have.** `case:approve`, `suite:approve` and `plan:approve` are
  inside `project:contribute`, so the credential can approve over REST what a Member can. ~~An agent that
  generates cases must not approve them~~ → superseded 2026-12-12 (plan 034): what is left of that protection is the *no approving
  your own work* setting, since the assistant's work is its owner's. Switched off, an assistant can
  approve what it wrote.
- **`expiresAt` is required** (90 days on the assistant surface), and the consent prompt on delete tools
  in `packages/mcp` stays.
- `company:read` is not among the six, so nothing has to be subtracted for it: a token has no membership
  row and could not answer it anyway.
- **`Agent` does not subsume `Automation Service` and CI must not carry it**: a leaked CI token still
  cannot edit or delete a case.

**The objection below about deletes still applies, unchanged in substance.** A consent prompt lives in
the MCP server, and the credential does not have to be presented through it: a leaked assistant token
can delete everything a Member can, with no consent step in the path. The mitigations are soft delete,
the required expiry, the audit trail and Revoke.

#### ~~The grant before plan 034~~ → superseded 2026-12-12 (plan 034)

**Token-only, PROJECT scope, seeded by `V40`.** The role an AI agent — a CLI or an MCP server — carries when acting through the REST API on behalf of the person who issued the token.

> **Rewritten 2026-08-15 (`V52`, §210). This role is no longer a ceiling.** It is **Test Engineer entire**, minus one key it could not use. What used to be withheld by the catalogue — the three deletes and `library:manage` — is now gated by a **user-consent prompt in the MCP tool definitions** instead.
>
> **The objection, raised before the change and overruled, is recorded here because the SQL cannot carry it.** This section's own closing argument was that the ceiling had to be *data*: *"a ceiling enforced by omitting a tool controls what an agent reaches **for**, not what it can **do** — the `tcms_` bearer authenticates against `/api/*` and can be used with `curl`."* That argument is untouched and now cuts the other way. **A consent prompt lives in the MCP server, and the credential does not have to be presented through the MCP server.** An agent token that is leaked, or driven by any other client, can delete every case, plan, suite, artifact and evidence row its owner can, with no consent step in the path.
>
> **What still holds:** the token intersection below is unchanged, so an agent never exceeds *the person who issued it* — a Viewer's agent token is still a Viewer. What is lost is the ceiling **below** the owner. The remaining mitigations are soft delete on every affected table, the **required** `expiresAt` (§A7), the audit trail, and Revoke.
>
> **`Automation Service` deliberately does not follow**, and is named in the requirement as staying put. The property "a leaked token cannot edit or delete a real case" now belongs to it alone.

~~Twenty-three keys, and it is~~ ~~**Test Engineer minus four**~~ ~~→ **Test Engineer minus five since `V51`**~~ — the historical grant, kept for readers arriving from `V40`:

```
suite:manage      ✓                   case:comment      ✓
case:read         ✓                   case:review       ✓
case:create       ✓                   suite:review      ✓
case:edit         ✓  ALL, not OWN     plan:review       ✓
plan:create       ✓                   report:view       ✓
plan:edit         ✓                   report:export     ✓
run:create        ✓                   doc:read          ✓
run:execute       ✓                   doc:edit          ✓
result:submit     ✓                   artifact:read     ✓
evidence:attach   ✓                   artifact:edit     ✓  plan scope only
defect:create     ✓                   project:read      ✓  visibility precondition (§A6)
workitem:manage   ✓
```

`workitem:manage` in that listing is **superseded 2026-08-30 by `issue:*` (009 module M1)**, on §A3's terms above: the row stays in the catalogue and in this historical grant, and nothing reads it.

**What the consent prompt actually covers, measured rather than assumed — §211.** The paragraph
above says the withheld acts are "gated by a user-consent prompt in the MCP tool definitions", and
when it was written **no delete tool existed on that surface at all**, so the sentence described an
intention. It now describes three arms — `case:delete`, `suite:delete`, `plan:delete`, each on the
tool that already owns the resource, each raising an elicitation the server **refuses to skip** when
the client cannot be asked. `artifact:delete` and `evidence:delete` are still unreachable there and
for stated reasons (surface spec §3.3), and `library:manage` remains off the surface on the
impact-modal argument, which `V52` did not touch. **None of this changes the objection above**: the
prompt binds the MCP transport, the bearer does not.

**The grant since `V52` is Test Engineer's, derived from it in the data** (`V52` statement 3 selects Agent's rows *from* Test Engineer's) so the two cannot drift. `SeedDataTest.agentIsTestEngineerMinusNothingItCouldUse` asserts the delta is exactly `company:read`, **in both directions** — the equality is the invariant, and a subset check would stay green while a future migration widened the contributor role and left the credential behind.

**One key is still withheld, and it is not part of any ceiling.** `company:read` — for the reachability reason of §A6, pointing the other way. A PROJECT-scope role's `company:read` is unanswerable by `PermissionEvaluator.evaluateCompanyWide`, which reads the SYSTEM and COMPANY terms only. A *human* Test Engineer holds the key twice — inertly at project scope, and reachably through the `Company Member` baseline `V15` grants on joining (§43) — so the inert row is harmless for them. **A token has no membership row and therefore no baseline**, so that row would be its only source and nothing could ever answer it: a company surface advertised on the roles screen and permanently false at the gate. `Automation Service` is excluded for the identical reason.

This was **not** reasoned out in advance — `SeedDataTest.companyReadIsAlwaysExplicit` reddened on `V52`'s first run, which is a rule written in §43 catching a migration written today.

~~**Dropped from Test Engineer** — ~~three~~ → **five since `V51` (§207)**, each for its own reason:~~ **→ the whole table below is historical as of `V52`. None of these is dropped any more**; the reasons are kept because three of them are the argument the MCP consent prompt now has to carry:

| Dropped | Why |
|---|---|
| `library:manage` | §A3 gates it by an **impact modal, not by permission** — editing a shared condition or step propagates to every referencing case, and the control is *informed consent* via a confirmation listing them. **An API caller never sees that modal.** Removing the permission is the only fix that also holds for raw REST; rebuilding consent at the tool layer could not. |
| `case:delete` | ~~`OWN` for Test Engineer, and `OWN` resolves against `created_by` while a token's owner is `api_token.owner_id` — so the agent would delete cases **the human authored**. No qualifier expresses "only what this credential made", so the key is withheld rather than narrowed.~~ **→ re-based 2026-08-14.** `V51` removed the qualifier, so that argument has no premise left. The exclusion stands on the plainer rule that was always underneath it: **agent access creates, reads and edits; it does not delete.** |
| `evidence:delete` | Same, and re-based the same way. |
| **`plan:delete`** | **New to this table at `V51`, and it did not move — Test Engineer moved.** It sat in the "never held, inherited" list below, which excluded it only for as long as the contributor role did not hold the key. The moment Test Engineer gained it, the inheritance stopped excluding anything and it had to become an explicit drop. Same rule as the two above: an agent does not delete. |
| `company:read` | A token is not a member: it has no membership row and therefore no `V15` baseline grant, and a PROJECT-scope role's `company:read` is unreachable from `evaluateCompanyWide` anyway. `Automation Service`, the other token-only role, does not hold it either. |

**This is why `SeedDataTest` computes the delta instead of enumerating the ceiling.** `V40` enumerates Agent's 23 keys, so no agent gained anything in the *data* when Test Engineer gained `plan:delete` — but a subset check would have stayed green while the spec's stated reason for the exclusion silently evaporated. `agentIsTestEngineerMinusFive` is the assertion that forced this row to be written. **The test's shape survives `V52` for the same reason it was built**: only the expected delta changed.

~~**Never held, inherited from Test Engineer's own boundary**~~ → **`V52`: `run:close`, `result:amend`, `doc:publish`, `suite:delete` and `artifact:delete` are all held now**, because Test Engineer holds them. What an agent still cannot do is what a **contributor** cannot do, and it is the §A4 tier and nothing agent-specific: `case:approve` · `suite:approve` · `plan:approve` (author-cannot-approve-own-work defaults on, and an agent that generates cases must not approve them — that reason now rests on the *tier* rather than on this role) · `project:settings` · `project:members` · `project:audit` · `integration:manage`.

**Which means the tier line is load-bearing for credentials in a way it was not before.** Every outstanding agent token gains whatever a future migration gives Test Engineer. `agentIsTestEngineerMinusNothingItCouldUse` asserts the seven-key absence as well as the delta, so a change to §A4 fails in the test named after the credential too.

**It never exceeds the person who issued the token.** The token intersection (plan §6p, Decision C) is unchanged and is the only narrowing point:

```
effective = evaluate(ownerId, projectId) ∩ permissionsOf(Agent) ∩ [the token's project]
```

so a Viewer's agent token resolves to Viewer's set with no branching anywhere, and demoting a person shrinks every token they issued. **`Agent` does not subsume `Automation Service` and CI must not carry it**: a leaked CI token still cannot edit or delete a real case, and that property is independent of how results arrive.

~~**The ceiling is data, not code**, which is the reason it is a role at all: it appears in this spec, `SeedDataTest.agentIsTestEngineerMinusThree` derives the delta from the catalogue rather than transcribing it, and the boundary therefore holds on raw REST as well as through any tool list. A ceiling enforced by omitting a tool controls what an agent reaches *for*, not what it can *do* — the `tcms_` bearer authenticates against `/api/*` and can be used with `curl`.~~

**→ superseded 2026-08-15 (`V52`, §210) — and this paragraph is the objection to the change, not merely its casualty.** Every sentence in it is still true. What changed is the decision: the delete gate moved from the catalogue to a consent prompt in the MCP tool definitions, which is exactly the "enforced by omitting a tool" shape this paragraph was written to refuse. **It is struck through as superseded, not as wrong.** If an agent token is ever found to have deleted content nobody consented to, this is the paragraph that predicted it and the change log row below records who decided otherwise.

**What the role still buys, and it is not nothing:** it is a distinct, revocable, mandatorily-expiring credential kind that shows up as `Agent` in the audit trail and on the token list, and it still cannot approve or administer a project. The token intersection below is what keeps it under its owner.

**`expiresAt` is required for an `Agent` token** and optional for every other role — see §A7's note.

### A7. Defaults & visibility

| Situation | Result |
|---|---|
| Accepting a company invitation | **No project** — the `Company Member` baseline only. ~~Viewer~~ (superseded 2026-12-12) |
| SSO JIT provisioning (where enabled) | **No project**, the same — SSO is not a side door to more than the invite flow grants. ~~Viewer~~ (superseded 2026-12-12) |
| Added to a project, or invited onto it | **Member** on that project; Manager is a promotion. ~~**Viewer** on that project; Test Engineer and above are explicit grants~~ (superseded 2026-12-12) |
| A new project | `firstManagerId`, the creator by default, is its **Manager** (2026-12-12) |
| A project CI credential's expiry | **Optional**, like any `Automation Service` token (2026-12-12; the reason is in the last row) |
| Company Admin's project visibility | **Every project in their company**, present and future, no per-project grant needed |
| Instance Admin's visibility | Everything, every company; access into client content audited in the client's own trail |
| An API token's expiry | **Optional for every role except `Agent`, where it is required** and the form pre-fills 90 days. Open-ended is the default because a CI credential that dies mid-release without anybody deciding to withdraw it is an outage, and the withdrawal that *is* a decision is Revoke. An agent token inverts that: it lives on somebody's machine rather than in a pipeline, so the realistic end is that nobody revokes it because nobody remembers it — and an optional field is a field nobody fills in. Enforced in `ApiTokenService`, not in the form: the bearer authenticates against `/api/*`, so a rule a client holds is a rule `curl` does not. |

**Nothing is open.** All roles, permissions and naming decisions are settled as of 2026-07-30.

**Corrected 2026-08-01.** The sentence above is about *decisions*, and it held. What did not hold is
the assumption that a settled decision is a delivered one: on 2026-08-01 two grants this document
states as facts turned out to be **unreachable in the running system** — `company:read` at company
scope (§A3, repaired by `V15`) and the whole of Automation Service's grant (§A6, repaired by `V16`).
Both were correct in the seed and correct here; both were defeated by the scope or ordering of the
gate that asks them, and neither was visible until a test asked as that role. See the change log.
The lesson is recorded where it can act: the two rules are now **derived from the catalogue by
`SeedDataTest`** rather than asserted in prose here.

### A8. Superseded 2026-12-12 (plan 034) — the matrix before two project roles

**Nothing in this section is current.** It is kept because the notes under the tables carry the
arguments for decisions the two-role model inherits or reverses. Until migration `V16` and the
check-site rewrite land, it is also what a running server enforces.

#### Where each old key went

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
| — (deleted) | `workitem:manage`, read by nothing since 2026-08-30 |

#### ~~Legend~~

`✓` granted · `—` not granted · ~~`OWN` only for content the caller authored~~ → **no grant in the
catalogue is `OWN`-qualified as of 2026-08-14 (`V51`, §207)**; the notation and the mechanism survive
for a future key that needs it ~~and the qualifier still in play is `PLAN_SCOPE` (Artifacts, `V19`)~~
→ **`V52` (2026-08-15, §210) emptied that one too**, so **both** qualifiers are carried by zero rows
and every cell below is `✓` or `—` — the one exception being Automation Service's `case:create`,
which is narrowed by a *rule* and not by the qualifier column (§A5)

**IA** Instance Admin · **CA** Company Admin · **PM** Project Manager · **TL** Test Lead ·
**TE** Test Engineer · **AS** Automation Service · **V** Viewer — and, in the `COMPANY` tables,
**AM** Account Manager · **FIN** Finance

#### ~~Repository~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `suite:manage` *(create, rename, move, reorder)* | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `suite:delete` *(the collection, not its cases)* | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `case:read` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `case:create` | ✓ | ✓ | — | ✓ | ✓ | quarantine only | — |
| `case:edit` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `case:delete` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `library:manage` *(shared conditions & steps)* | ✓ | ✓ | — | ✓ | ✓ | — | — |

~~**`suite:delete` split out** — a suite is a flat named *collection* (§98), so deleting one destroys the grouping rather than the cases in it. That makes it a decision about shared structure, which is where the lead line now sits.~~ ~~deleting a subtree is the most destructive repository action, so it sits with leads while contributors keep organising the tree freely~~ → the subtree it named stopped existing at §98; the grant did not move, but the reason had to.

**→ superseded 2026-08-15 (`V52`, §210): `suite:delete` is a plain ✓ for Test Engineer.** The key stays split from `suite:manage` — deleting a collection and renaming one are still different acts and a company that wants them separated has the keys to do it — but the *tier* line between them is gone. See §A4, where the whole "shared structure" principle is retired rather than narrowed a third time.

~~**`case:delete` is `OWN` for Test Engineer, in any state** — authorship confers full control of that case. Soft delete everywhere keeps this recoverable.~~

**→ superseded 2026-08-14 (`V51`, handoff §207): `case:delete` is a plain ✓ for Test Engineer.**
**CRUD on test plans, cases and steps may be done by any user who is not a Viewer, no matter who first created the row.** The `OWN` qualifier is removed from this key and from `evidence:delete`, and `plan:delete` is granted to Test Engineer — after which nothing in the catalogue carries `OWN`.

The old reasoning is not being called wrong, it is being overruled for this surface, on exactly the ground §A5 already used to de-qualify `case:edit` on 2026-07-31: **this product's subject is a *shared* test repository, and a repository whose rows answer to their author is a set of private notebooks in one table.** That reversal stopped at editing because editing is producing and deleting is unmaking. The distinction does not survive contact with the workflow — the duplicate a colleague left behind last quarter is precisely the row somebody else has to remove, and routing every such cleanup through a lead is the friction §A3.5 exists to avoid. Soft delete, which every one of these tables has, is what keeps it recoverable; the qualifier was the wrong instrument for that job.

**Steps have no key of their own** and never did: a step is part of its case, written through `CaseUpdateService` and gated by `case:edit`, which Test Engineer has held unqualified since `V3`. Nothing was granted for them because there is nothing to grant.

**`library:manage` is Test Engineer+, gated by an impact modal, not by permission.** Editing a shared condition or step propagates to every case referencing it, so the control is *informed consent*: the editor sees a confirmation listing the affected cases before the change commits. A permission gate here would just route routine maintenance through a lead.

#### ~~Review~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `case:comment` | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ |
| `case:review` · `suite:review` · `plan:review` · `doc:review` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `case:approve` · `suite:approve` · `plan:approve` | ✓ | ✓ | — | ✓ | — | — | — |

**`doc:review` is the 56th key (2026-08-28, `V71`, plan 005 S9b):** a documentation page joins the
three reviewable artifacts (`ReviewSubjectType.DOC`, gated by `ProjectSettings.reviewEnabledDoc`), and
it costs what reviewing a plan costs — the same row, deliberately. There is no `doc:approve`: a page
is *published* (`doc:publish`), which is the state move a page has, and review on a page is advisory
the way `*:review` is everywhere. `SeedDataTest.docReviewIsHeldWherePlanReviewIs` pins the row.

Three tiers now, not two:

1. **`case:comment`** — a Viewer may leave comments. Built for the case where the *client* reviews test coverage themselves without gaining any write access. **It is ONE key covering all three reviewable artifacts** — a case, a suite *and* a plan — decided 2026-08-02 when `review_comment` got its first writer (handoff §79). The row above is a tier, not a per-artifact judgement: it is spelled *"read **an item** in full and leave threaded comments"* while `*:review` and `*:approve` are spelled per type, and adding `suite:comment`/`plan:comment` would seed two keys granted to **nobody**, making a comment on a folder a 403 no administrator can grant their way out of. What must hold for this to be sound is that the tiers are a **ladder** — every role holding any `*:review` also holds `case:comment` — which `SeedDataTest.everyReviewerIsAlsoACommenter` derives from the catalogue rather than assuming. **Resolving a thread is not commenting**: it costs the subject's `*:review`, because declaring a point dealt with is a statement about the review's progress.
2. **`*:review`** — Test Engineer and up: LGTM, request changes, formal review participation. Advisory and recorded.
3. **`*:approve`** — Lead and up: the single gate that moves an item to APPROVED.

Author-cannot-approve-own-work defaults on.

#### ~~Execution~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `plan:create` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `plan:edit` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `plan:delete` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `run:create` | ✓ | ✓ | — | ✓ | ✓ | ✓ | — |
| `run:execute` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `run:close` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `result:submit` | ✓ | ✓ | — | ✓ | ✓ | ✓ | — |
| `result:amend` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `evidence:attach` | ✓ | ✓ | — | ✓ | ✓ | ✓ | — |
| `evidence:delete` | ✓ | ✓ | — | ✓ | ✓ | — | — |

**`plan:delete` and `evidence:delete` moved on 2026-08-14** (`V51`, §207) — see §A3's `case:delete` note for the argument. `plan:delete` was the *tier* half of it: Test Engineer never held the key at all, so there was no qualifier to remove, and a contributor who may create and edit a plan may now retire one. `evidence:delete` moves for consistency rather than because the requirement names evidence — leaving one `OWN` row behind would have kept the qualifier populated by an exception nobody decided.

~~**`run:close` and `result:amend` stay Lead-only**, and that is not an oversight of the same pass: they are judgements about *the work* — whether a cycle is finished, whether a recorded outcome should be overwritten — not CRUD on an artifact somebody authored.~~

**→ superseded 2026-08-15 (`V52`, §210): both are ✓ for Test Engineer.** The judgement/CRUD distinction was real and is not the line this product draws any more — the tier is approvals and project configuration, and closing a cycle you ran is neither. `result:amend` remains a *separate key* from `result:submit`, so overwriting a recorded outcome is still a distinct, separately auditable act; what changed is who may perform it.

#### ~~Defects & work items~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `defect:create` | ✓ | ✓ | ✓ | ✓ | ✓ | — | — |
| `workitem:manage` | ✓ | ✓ | ✓ | ✓ | ✓ | — | — |

Both new — the plan described the features (defect filing from a failed step; the kanban board, §6l) without permissions to govern them.

~~`workitem:manage` governs the board's stored tasks.~~ **→ superseded 2026-08-30 by `issue:*` (009 module M1).** `work_item` is gone: every stored card is an `issue`, so creating one costs `issue:create` and moving one costs `issue:edit`. **There is no `board:move`** — dragging a card changes the issue's status, and a second key for the same act would be a permission somebody could hold without being able to use it.

The key and its five grants are **kept in the catalogue rather than deleted**. Nothing reads it; removing seeded rows would be a migration whose only effect is to make three documents that pin this matrix disagree with the database. It is inert, and it is a record of what the board used to be.

#### ~~Tracker~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `issue:read` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `issue:create` | ✓ | ✓ | ✓ | ✓ | ✓ | — | — |
| `issue:edit` | ✓ | ✓ | ✓ | ✓ | ✓ | — | — |
| `issue:delete` | ✓ | ✓ | ✓ | ✓ | — | — | — |
| `issue:comment` | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ |
| `issue:workflow` *(types, statuses, transitions)* | ✓ | ✓ | ✓ | ✓ | — | — | — |
| `issue:import` *(from an external tracker)* | ✓ | ✓ | ✓ | ✓ | — | — | — |

**Test Engineer holds `issue:create`, not only `issue:edit` — D28.** D3 gave it edit alone, and D3
also says a developer *is* a Test Engineer while D10 says the assignee breaks a Story into Tasks. A
developer who cannot create an issue cannot file a bug or do that breakdown.

**`issue:comment` is the `case:comment` row, one table over**, and it is here for that row's reason:
a Viewer — often the client — may say something about the work without gaining any write access to
it. A comment key held by nobody who lacks `issue:edit` would buy nothing, which is the argument
this section already used to refuse `suite:comment` and `plan:comment`.

**Test Lead holds `issue:*` and no other new key** (D3, taken literally on 2026-08-30). See §A4: the
Lead-minus-Engineer delta is ten keys now, not seven, and `issue:delete`, `issue:workflow` and
`issue:import` are the three that joined.

#### ~~Board & backlog~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `board:read` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `board:rank` *(order the backlog)* | ✓ | ✓ | ✓ | — | — | — | — |
| `board:configure` *(columns, swimlanes, WIP limits)* | ✓ | ✓ | ✓ | — | — | — | — |

**There is no `board:move`.** Dragging a card between columns changes the issue's status and costs
`issue:edit`, which is the key that already governs that field. A separate key would be granted to
exactly the roles holding `issue:edit` and would make the board and the issue screen disagree about
who may do the same thing. **Ordering the backlog is different** and does earn its own key:
prioritisation is a decision about what the team does next, and story B4 asks for it as a Project
Manager.

#### ~~Releases~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `release:read` *(and the roadmap)* | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ |
| `release:manage` | ✓ | ✓ | ✓ | — | — | — | — |
| `release:publish` | ✓ | ✓ | ✓ | — | — | — | — |

`release:publish` is separate from `release:manage` for the reason `doc:publish` is separate from
`doc:edit`: publishing moves a state, and it is its own gate and its own audit row.

#### ~~Time~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `time:log` *(your own hours)* | ✓ | ✓ | ✓ | ✓ | ✓ | — | — |
| `time:read` *(other people's)* | ✓ | ✓ | ✓ | — | — | — | — |
| `time:edit` *(amend somebody else's entry)* | ✓ | ✓ | ✓ | — | — | — | — |
| `time:approve` | ✓ | ✓ | ✓ | — | — | — | — |

**Logging time and knowing what it costs are different questions and different keys.** A Test
Engineer holds `time:log` and no `ratecard:read`, so they record their day and never see its price
(story T1). That negative is asserted by a test rather than read off this table.

#### ~~Staffing~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `staffing:read` *(this project's allocations)* | ✓ | ✓ | ✓ | — | — | — | — |
| `staffing:allocate` | ✓ | ✓ | ✓ | — | — | — | — |

The company-wide half of staffing — the directory, profiles and absences — is under
**Staffing — `COMPANY` scope** below. The split is not cosmetic: a key that is only ever *asked*
company-wide, granted to a `PROJECT`-scope role, is an unreachable row, which is the defect §43
repaired for `company:read`.

#### ~~Reporting~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `report:view` | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ |
| `report:export` | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ |

**Decided: if you can view it, you can export it.** The two permissions stay separate in the catalogue so a company can clone a role that drops export, but the built-ins grant them together. §6e's note about export leaving the access-control boundary stands as documentation, not as a default restriction.

#### ~~Documentation~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `doc:read` | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ |
| `doc:edit` | ✓ | ✓ | ✓ | ✓ | ✓ | — | — |
| `doc:publish` | ✓ | ✓ | ✓ | ✓ | ✓ | — | — |

**`doc:publish` moved 2026-08-15** (`V52`, §210). It was Lead-only as *the human's signal that a document is ready*; it is a contributor's now, because publishing a page is not an approval and the tier draws no other line. The key stays separate from `doc:edit` — publishing still moves a state and is still its own gate and its own audit row.

**`doc:read` is checked by the project read gate, not evaluated as its own key** (annotated 2026-08-16, flow audit C8 — a decision, not a defect; a matrix sweep finding "no evaluation site" for this key is finding this paragraph). `DocPageService` gates every documentation read on `ProjectAccess.canView` — `project:read` — with the reasoning in its header: when that was decided, every role that could reach a project held `doc:read`, so a second gate would never have answered differently. Since `V16` there is one exception: **Automation Service holds `project:read` (the §A6 visibility precondition) and no `doc:read`, so its `—` in the table above is not enforced** — an AS credential that can see the project can read its pages. Accepted: the key's own evaluation site arrives when a company can define roles, and until then a permission check no reachable caller can drive is one nobody can tell is inverted.

#### ~~Artifacts~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `artifact:read` | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ |
| `artifact:edit` | ✓ | ✓ | — | ✓ | ✓ | — | — |
| `artifact:delete` | ✓ | ✓ | — | ✓ | ✓ | — | — |

~~Project-scope artifact edit is Lead-only; sign-off artifacts are write-once.~~

**→ superseded 2026-08-15 (`V52`, §210): `artifact:edit` is unqualified for Test Engineer and `artifact:delete` is granted to it.** This is the one row of the change with a consequence beyond its own tier: `artifact:edit` was the **only key in the catalogue that ever carried `PLAN_SCOPE`**, so de-qualifying it leaves **both** restrictive qualifiers carried by zero rows — see §A5, which is where the argument for keeping the mechanism now stands on two reasons instead of three.

**`artifact:read` is checked by the project read gate — the same annotation as `doc:read`** (2026-08-16, flow audit C8): `ArtifactService` gates the register's reads on project visibility, its header records why, and the Automation Service `—` above is likewise unenforced since `V16`. One decision covering two keys, recorded under each so neither sweep re-litigates it alone.

**Sign-off artifacts are still write-once.** That is a property of the artifact kind enforced by `ArtifactWriteService`, not of the permission, and nothing here touches it. What a contributor gains is the *project-scope* artifact every plan inherits read-only (plan §6n) — a real widening, and the reason `SeedDataTest.artifactEditIsUnqualifiedEverywhere` was inverted rather than deleted: a gate written against the old data stops narrowing **silently**, with no 403 and no 500 anywhere.

#### ~~Project~~

| Permission | IA | CA | PM | TL | TE | AS | V |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| `project:read` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `project:audit` | ✓ | ✓ | ✓ | ✓ | — | — | — |
| `project:settings` | ✓ | ✓ | ✓ | ✓ | — | — | — |
| `project:members` | ✓ | ✓ | ✓ | ✓ | — | — | — |
| `integration:manage` | ✓ | ✓ | ✓ | ✓ | — | — | — |

**`project:audit` is new.** Without it a Test Lead could not read their own project's history — `audit:view` exists only at company scope, which was an oversight.

---

## Part B — Naming Conventions

### B1. The identity model

| | **`id`** | **`displayKey`** |
|---|---|---|
| Form | UUID | `TC-1` |
| Used by | Every FK, every API path, every join | Humans only — UI, commit messages, Jira tickets, spreadsheets |
| Unique | Globally | **Per company** |
| Mutable | Never | Never |
| Guessable | No | Trivially — which is why it never appears in an API path |

### B2. Display keys are company-scoped

**Decided: numbers run from 1 per company, unique across all of that company's projects.** Acme has exactly one `TC-1`, and it lives in whichever project created it.

| Entity | Prefix | Example |
|---|---|---|
| Test case | `TC` | `TC-1` |
| Test plan | `TP` | `TP-1` |
| Test suite | `TS` | `TS-1` |
| Test run | `TR` | `TR-1` |
| Documentation page | `DOC` | `DOC-1` |

**No key** for conditions, shared steps, defects (Jira owns those), review requests, artifacts, milestones or configurations — each is reached from its parent or chosen from a typeahead, and every extra prefix is another counter row plus another ambiguous token in search.

**No automation prefix.** `automationStatus` (§6c) carries that, and it is designed to change over a case's life; an immutable key that encodes automation state starts lying the day the case gets automated.

#### What company scoping buys

`TC-1` is unambiguous everywhere inside a company, which removes an entire class of design problem:

- **One form, everywhere.** No short-vs-qualified distinction — reports, search results, kanban cards, notifications and Jira defect bodies all render `TC-1`. (Showing the owning project alongside it is a display nicety, not a disambiguation requirement.)
- **Search is trivial.** A key pattern in the query short-circuits straight to the item. No project context needed, no ambiguous-match list.
- **Moving a case between projects is a non-event.** The key travels with it and cannot collide, because the namespace is the company. Cross-company moves don't exist (§6s).

#### What it costs

- **The counter is a company-wide row** per `(company, entityType)`, incremented with `UPDATE … RETURNING`. All case creation in a company serialises on one row — microseconds, but **bulk import and CI quarantine auto-create must reserve N numbers in one batch**, not one round trip per item.
- **Numbers get large** for a busy client. Expected and harmless.
- **A minor inference channel:** because the sequence is company-wide, a user granted one project can infer the company's total case volume from key numbers, and could try `TC-N` for a case in a project they can't see. This is precisely why unauthorised or unresolvable keys must return **not found** rather than forbidden, and why display keys never appear in API paths (§6b, §6t).

### B3. Other identifiers & their uniqueness scope

| Identifier | Format | Unique within | Mutable | Notes |
|---|---|---|---|---|
| Company slug | lowercase kebab | Instance | **no** | In every URL: `/c/{slug}`, `/{slug}/login` |
| Company display name | free text | — | yes | Branding (§6u) |
| Project key | **2–10 uppercase alphanumerics** | Company | **no** | Suggested from the project name. Used in URLs and project labels — no longer inside case keys. |
| Project name | free text | Company | yes | A full client project: "Acme Online Banking" |
| Team name | free text | Company | yes | |
| Membership display name | free text | — | yes | Per company, per user (§6u) |
| `automationKey` | free text (FQCN#method, scenario URI) | **Company** | yes | The CI join key (§6c) — company-scoped, matching display keys |
| `automationTag` | free text, multi-valued | — | yes | Selection, not matching (`@smoke`) |
| Release version | free text + parsed sort key | Project | yes | Sort-key scheme still open (plan Q35) |
| Condition title | free text | **Project** | yes | Duplicate warning at creation (§6h) |
| Shared step | free text | **Project** | yes | |
| Execution status name | free text | **Project** | yes | Seeded, extensible per project |
| Test Type / Level / Phase value | controlled | **Company** | rename propagates | §6d — consistent across the client's projects |
| Feature value | path in a tree | **Project** | rename propagates | `Payments › Refunds › Partial refund` |
| Free tag | free text | Project | yes | The escape hatch |

**`automationKey` is company-scoped**, so a CI job posts results without needing to know which project owns the case, and a case moving project doesn't change where its key resolves.

**Conditions, shared steps and statuses are project-scoped**; Test Type / Level / Phase are company-scoped. This resolves the plan's internal contradiction (§6f said project, §6s implied company). It reads correctly now that a project is a whole product: two different client products legitimately have different login flows and different status vocabularies, while "what counts as a Performance test" should be consistent across the client.

---

## Plan edits — applied 2026-07-30

All of these are now reflected in `docs/plans/2026-07-30-tcms-high-level-plan.md`:

| § | Edit | Done |
|---|---|:--:|
| §6t | Rewritten for **company-scoped** keys — short-vs-qualified form section and ambiguity handling deleted; counter is `(company, entityType)` with batch reservation; moved-case collision discussion collapsed; key-inference channel documented. | ✓ |
| §6b | Added `suite:delete`, `project:audit`, `case:comment`, `defect:create`, `workitem:manage`, `library:manage`; `case:delete` is `OWN` for Test Engineer; `report:export` granted to Viewer+; `company:read` to all members; review table now three tiers; Automation Service grant spelled out; project examples corrected. | ✓ |
| §6c | `automationKey` unique per **company**. | ✓ |
| §6f | Conditions confirmed project-scoped; impact modal on library edits documented. | ✓ |
| §6m | `displayKey` unique per company; `automationKey` per company. | ✓ |
| §6q | Search simplified — no qualified-key resolution, no ambiguous-match list; query-syntax example de-feature-ised. | ✓ |
| §6s | Uniqueness list corrected (project-scoped vs company-scoped identifiers separated); display-key counter and `automationKey` added. | ✓ |
| §7 | M0 line: per-company display-key allocation with batch reservation. | ✓ |
| §8 | 13 decisions recorded in the resolved table; Q12, Q20 struck through as resolved; obsolete questions removed and renumbered. | ✓ |
| §9 | Next-steps list now points here as authoritative for the seed migration; ERD pass includes the counter table. | ✓ |

**Outstanding in the plan:** none in this document's scope. The four remaining questions were answered 2026-07-30 — Viewer as the universal default, Company Admin sees all projects in their company, client-facing isolation evidence deferred to a nice-to-have, and no custom roles in v1. Plan §8 questions 1–42 remain, of which 1, 4, 5, 7, 8 and 9 affect the M1/M2 design.

**Downstream artifacts — all aligned as of 2026-07-30:**

| Artifact | State |
|---|---|
| `docs/specs/2026-07-30-tcms-erd.md` | `company_id` throughout, `company`/`company_membership` modelled, display-key counter per company, granted-projects rule, RLS |
| `V1__initial_schema.sql` | Regenerated — 63 tables, statically validated, **never executed** |
| `docs/specs/openapi.yaml` | `PermissionKey` as a ~~55~~ 56-member enum (`V71`), six roles, `COMPANY` scope, `TC-1` keys |
| `frontend/` | `lib/permissions.ts` derives the catalogue from the contract union; six roles in fixtures; Viewer default |

~~**Still to do:** the permission catalogue as a seed migration~~ → **done 2026-07-30** as `V3__seed_permissions_and_roles.sql` (the seed split out of `V2`, which holds triggers and the per-company seed functions — schema and data are separate migrations). Part A is its source: 55 permissions, the six roles, and the grants exactly as tabulated above.

**This document is now transcribed in three places, and that is the risk to manage.** The spec (here, authoritative) → `docs/specs/openapi.yaml` `PermissionKey` (what the frontend generates types from) → `V3` (what the running system actually enforces). Prose cannot keep three copies aligned, so `SeedDataTest` compares the seed to the contract mechanically in both directions and asserts the boundary properties Part A states as sentences — ~~the Test Engineer → Test Lead lines, Company Admin holding no SYSTEM permission, Automation Service being exactly five, Viewer holding no write.~~ → (2026-12-12) Member → Manager being exactly five keys, Agent equalling Member, Automation Service being exactly four, Company Admin holding no SYSTEM permission. The frontend holds the third corner with `satisfies Record<PermissionKey, Area>` in `lib/permissions.ts`, which is a compile error on drift.

**Instance Admin's grant is derived** (`SELECT role_id, key FROM permission`), never enumerated and certainly never a `'*'` row — a sentinel cannot distinguish complete coverage from a value that happens to be present, so a later permission it did not hold would still have read as full coverage.

**Adding a permission after this point touches four places in one commit:** this table, `openapi.yaml` (regenerate `schema.d.ts`), `lib/permissions.ts`, and a *new corrective migration* — never an edit to `V3`, which has shipped. `SeedDataTest` fails until all four agree.

---

## Change log

| Date | Change |
|---|---|
| 2026-07-30 | Initial snapshot from the high-level plan |
| 2026-07-30 | All 17 decisions taken; display keys and `automationKey` moved to company scope; Project clarified as a full client project, not a feature area |
| 2026-07-30 | Final four: Viewer is the default at every entry point (was Test Engineer on project assignment) · Company Admin sees all projects in their company · client-facing isolation evidence deferred · **no custom roles in v1, clone-and-edit removed** |
| 2026-08-01 | **`company:read` reaches company scope.** A7's promise that every member holds it was true of the seed and false of the evaluator, because four of the five roles holding it are PROJECT-scope. Added the non-assignable **Company Member** baseline (§A2), granted on joining by `V15` and backfilled for existing members; recorded the rejected "held anywhere in this company" evaluator change (§A3). No permission was added, removed or moved between roles, so `openapi.yaml` and `lib/permissions.ts` are unchanged. Handoff §43. |
| 2026-08-03 | **Asking somebody to review costs the subject's `*:review`** — recorded when reviewer assignment was built (`review_assignment`, `V25`). **No permission was added**, and that is the decision: a new `*:assign` key would be seeded to nobody, so on every existing instance it is a 403 no administrator can grant their way out of — §67's argument against `evidence:read` and §79's against `suite:comment`. Of the three existing candidates, `case:comment` would let a **Viewer** put work on a contributor's queue (the one thing the bottom tier is defined not to do) and `*:approve` would confine the request to the people whose sign-off it exists to *prepare*; asking is a statement about the review's progress, which is the row above's argument for resolving a thread. `V3`, `openapi.yaml` and `lib/permissions.ts` are unchanged. Separately: the **assignee** is validated on project *visibility*, not company membership, because a colleague with no grant cannot open the artifact — the bar §A3's `project:read` sets. Handoff §80. |
| 2026-08-02 | **`case:comment` is read as the commenting TIER, covering cases, suites and plans alike** — recorded when `review_comment` got its first writer. No permission was added, removed or moved between roles, so `V3`, `openapi.yaml` and `lib/permissions.ts` are unchanged; what changed is that the key finally has a consumer, and the reading is now written down beside the table rather than implied by it. The ladder it depends on is a computed check. Handoff §79. |
| 2026-08-01 | **Automation Service gets `project:read` (§A6), and the rule becomes a computed check.** The same shape as the row above, found the same day by the first test that asked as that role: `V3` seeded the five §A6 capabilities and no `project:read`, but every project-scoped path asks `ProjectAccess.canView` — which *is* `project:read` — before asking the permission. So all five were unreachable and the role was inert over HTTP, which would have blocked M3 ingestion. `V16` grants the precondition rather than weakening `canView`, matching the row above. `SeedDataTest.everyProjectScopeRoleHoldsTheVisibilityPrecondition` now derives the rule from the catalogue so a third instance cannot ship. `V16` also corrects `role`'s table comment, which still said "exactly six built-ins" after `V15` added the seventh. No permission was added to the catalogue, so `openapi.yaml` and `lib/permissions.ts` are unchanged. Handoff §42, §45. |
| 2026-08-08 | **Automation Service becomes non-assignable (§A6, §A2), and the revoke axis leaves the flag.** `V41` sets `assignable = false` on the role this spec has called "attached to API tokens, never people" since M0 — no permission moved, no role added, nothing about issuing it changed, so `lib/permissions.ts` and `Role.name`'s enum are untouched and only two description blocks in `openapi.yaml` changed. **§A2's "these six are the complete set of assignable roles" is retired**: five of the six are. The load-bearing half is that `RoleGrantService.revoke` **stops** reading `assignable` and goes back to naming the membership baseline — refusing a revoke is about a consequence of removal, not about who may hold the role, and reading the flag there would strand every pre-existing grant behind a Revoke button that 403s while the row stayed on the screen. Existing grants are kept, listed and revocable; the migration deletes nothing. No frontend code changed — the pickers have filtered on `assignable` since §133. Handoff §134. |
| 2026-08-08 | **The `Agent` role (§A6a) and the `assignable` flag (§A2).** `V40` seeds an eighth `role` row — token-only, PROJECT scope, Test Engineer minus `library:manage`, `case:delete`, `evidence:delete` and `company:read` — as the capability ceiling for agent access to the repository (CLI and MCP server, `docs/plans/2026-08-08-mcp-server-wip-plan.md` §2). **No permission was added, removed or moved between the existing roles**, so `lib/permissions.ts` is unchanged; `openapi.yaml` gains `Agent` in `Role.name`'s enum and an `assignable` field, because the role is on the wire where `Company Member` is not. `PermissionEvaluator` is unchanged — the token intersection that already caps a credential is the only narrowing point, which is the reason the ceiling is a role rather than validation code. `role.assignable` replaces the two hardcoded `COMPANY_MEMBER_ID` comparisons in `RoleGrantService`; the three other comparisons **must not** be converted, because assignability, issuability and listedness are three questions that coincided while there was one non-assignable role (`V40` §2). Handoff §133. |
| 2026-08-14 | **CRUD on plans, cases and steps stops being authorship-scoped (§A3, §A3.5, §A5, §A6a).** Stated as a product requirement, not derived from a defect: *any user who is not a Viewer may create, read, update and delete test plans, cases and steps, no matter who first created them.* `V51` drops the `OWN` qualifier from Test Engineer's `case:delete` and `evidence:delete` and grants it `plan:delete` — three grants, **no new permission**, so the catalogue is still 55 keys and `openapi.yaml` and `lib/permissions.ts` are unchanged. **After it, `OWN` is carried by zero rows.** The mechanism is kept unpopulated on purpose (§A5): the qualifier is *data*, so deleting the arm is what would make a future `OWN` grant fail **open**, and `PLAN_SCOPE` keeps the same column and seam populated anyway. `SeedDataTest.ownIsCarriedByNoGrant` pins the emptiness in both directions so it reads as a decision rather than a seeding bug. Two things did **not** move and each has a reason on the row: `suite:delete` / `artifact:delete` are shared *structure* rather than authored content, and `run:close` / `result:amend` are judgements about the work — §A3.5's "creative vs destructive" principle is rewritten as "content vs shared structure and judgement", because the old framing collapsed *unmaking a colleague* (the qualifier's job) with *unmaking shared structure* (the tier's job) and removing the first read as abandoning the second. **Author-cannot-approve-own-work is untouched** — approving is not CRUD. The `Agent` ceiling gains nothing and becomes Test Engineer **minus five**: `V40` justified dropping the two deletes by `OWN` colliding with `api_token.owner_id`, an argument this migration deletes the premise of, and `plan:delete` had to be promoted from "never held, inherited from Test Engineer's boundary" into an explicit drop the moment the contributor role held it. That promotion was **forced by a test rather than noticed** — `agentIsTestEngineerMinusFive` computes the delta instead of checking a subset, exactly so a permission added to Test Engineer cannot land silently in a credential's ceiling. `V12`, `V40` and `V3` still argue the old position in their headers and are **not edited**: an applied migration is immutable here, so they are history the way `V1`'s `suite_condition` comment is after `V49`. Handoff §207. |
| 2026-08-15 | **Retiring an artifact is decided on its own terms (§A4 principle 2).** The follow-up §207 named and deliberately left: `LifecycleLadder.permissionFor` charged `*:approve` for the move to `DEPRECATED` from *every* state, on the argument *"retiring is the soft form of a delete, and the delete is Lead-only"* — and `V51` had just made `case:delete` a plain contributor grant, leaving the stronger act (delete a colleague's case) cheaper than the weaker one (retire it). **No permission was added, removed or moved between roles** — this is a *gate placement* change, not a catalogue change, so `V3`/`V51`, `openapi.yaml`'s `Permission` enum and `lib/permissions.ts` are all unchanged and no migration was written. The new rule: `*:approve` buys **granting a sign-off, and moving an artifact that currently has one, wherever it is going**; the edit key (`case:edit` / `suite:manage`) buys every edge of an artifact nobody signed off, **including `DEPRECATED` and including back out of it**. The suite half was re-argued rather than inherited: `suite:delete` *removes* a folder while deprecating keeps it, keeps its members and can be undone, and it is the only way out of a folder that cannot be deleted while it holds cases — so the retire routes around nothing, and `suite:manage` is already the key for creating, renaming and filing. **Reviving is symmetric by decision**, at the user's direction: the ladder sees only the pair, `DEPRECATED` already stands `OUTSIDE_REVIEW`, and gating the way back at `*:approve` would make retiring a one-way door for exactly the caller who may now walk through it. Handoff §208. |
| 2026-08-15 | **The Test Engineer / Test Lead line is redrawn to approvals and project configuration, and `Agent` stops being a ceiling (§A2, §A3, §A4, §A5, §A6a).** Stated as a product requirement: *Viewer sees everything; Test Engineer and up adds create, edit and delete; Test Lead adds giving approvals and adding and managing permission on the project; Company Admin anything in the company; Instance Admin anything in any company; Automation Service unchanged.* `V52` grants Test Engineer **five keys** — `suite:delete`, `artifact:delete`, `run:close`, `result:amend`, `doc:publish` — and de-qualifies its `artifact:edit` from `PLAN_SCOPE` to `ALL`. **No new permission**, so the catalogue is still 55 keys and `openapi.yaml` and `lib/permissions.ts` are unchanged. Three of the five requirement rows needed **no change at all** and that is recorded rather than assumed: Instance Admin has been derived from the whole catalogue since `V3`, Company Admin enumerates every project key plus company configuration, and Viewer already read every readable surface. **§A4 principle 1 is deleted, not narrowed** — *creative vs destructive* (`V3`/`V12`), then *content vs shared structure and judgement* (`V51`, eight days earlier); a principle restated twice in six weeks because an ordinary workflow case broke it each time is not the boundary, and the tier is. The lead's exclusive set is now a **closed seven keys** asserted exactly in both directions, replacing three `contains`/`doesNotContain` lines that pinned only the keys somebody thought to name. **`PLAN_SCOPE` joins `OWN` at zero rows** — `artifact:edit` was the only key that ever carried it — which **expires reason 2 of `V51`'s three** for keeping the qualifier mechanism, the only one that claimed it was in use; the mechanism is kept on the two remaining arguments-from-future-cost and `SeedDataTest.everyQualifierIsAll` pins the column. **`Agent` becomes Test Engineer entire**, derived from it in the data so the two cannot drift, with the deletes gated by **user consent in the MCP tool definitions** instead of by the catalogue — **decided over a recorded objection**: §A6a's own argument is that the `tcms_` bearer works with `curl`, so a consent prompt in the MCP server controls what an agent reaches *for*, not what the credential can *do*. A leaked agent token can now delete everything its owner can. `Automation Service` does not follow and keeps that property alone. One key is still withheld from `Agent` and it is **not** a ceiling: `company:read`, unreachable for a credential with no membership row — caught by `SeedDataTest.companyReadIsAlwaysExplicit` reddening on the migration's first run, a §43 rule catching a §210 migration. Handoff §210. |
| 2026-08-28 | **`doc:review` — the 56th catalogue key, and documentation pages become reviewable (§A3 Review).** Plan 005 S9b (N8): `ReviewSubjectType` gains `DOC`, `project_settings.review_enabled_doc` is the fourth §6g opt-in, and the key is seeded by `V71` to exactly the holders of `plan:review` — Company Admin, Test Lead, Test Engineer, plus Instance Admin and Agent, both of which are *derived* roles whose derivation ran at `V3` / `V52` time and so needed an explicit row. 005 said "no migration"; 006's batching corrected it — `V3` seeded the 55 by `INSERT` and nothing adds a key without one. `openapi.yaml`'s `PermissionKey`, `lib/permissions.ts`, this table and both convenience copies all move to 56 in one commit; `roleMatrix.ts`'s `CATALOGUE_SIZE` with them. Handoff: build batch B2. |
| 2026-12-12 | **Two project roles: Manager and Member (§A1.1–§A7, plan 034).** ~~Viewer, Test Engineer, Test Lead, Project Manager~~ are retired; six roles and two credential kinds remain. The project catalogue goes from **59 keys to 11**, one per thing the remaining roles and credentials differ on; `issue:write`, `project:contribute` and `release:cut` are new, `workitem:manage` is deleted, COMPANY and SYSTEM keys are untouched (41 keys in all). Member → Manager is five keys; **approvals move to Member**, guarded by the no-self-approval setting. `Agent` equals Member, so an assistant does Member work only and gains approval. The CI credential gets **four** keys and may now create, edit and comment on issues. Manager is for a named person on one project, every project keeps at least one (except when its only Manager leaves the company), and Member is the only role inherited company-wide. **No default project role**: joining confers none, being added confers Member. No grant is carried over. **The reason:** the finer tiers told apart things nobody needed told apart; the one line a project needs is who runs it. The old matrix is §A8. Spec ahead of code: `V16` (plan 034 B1) seeds it. |
