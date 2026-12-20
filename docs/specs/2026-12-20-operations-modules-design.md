# Operations modules a company can switch off — Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/implemented/024-ai-first-workspace-system.md F15

Code read on `master` at `9f1985d2` (.NET backend, plans 034 and 035 built).

## Goal

A company administrator switches **Time**, **Staffing**, **Clients** and **Billing** on or off for the
company. With one off, nobody in the company sees an entry, a panel or a field of it; nothing is deleted;
switching it back on shows everything again. A small team meets none of the four (journey J15).

## Architecture

A company carries four switches. **Permissions and roles do not change**: a switch says whether the
company has a part of the product, a permission says who may use it.

One rule is enforced in one place per side:

- **API:** every route of `Tcms.Time`, `Tcms.Staffing`, `Tcms.Crm` (Clients) and `Tcms.Billing` carries a
  filter that answers `403` `module-off` when its module is off. A test lists every route of the four and
  fails on one without it.
- **Web:** one hook reads the switches from `GET /me/permissions`; a navigation entry, a route, a panel or
  a field of a module renders only when it says on.
- **MCP:** each tool of a module names it, and the list leaves it out when off.
- **CLI:** prints what the API answers.

## Components

| Unit | Does | Used by | Depends on |
|---|---|---|---|
| `CompanyModule`, `ICompanyModules` (`Tcms.Tenancy`) | Names the four and answers which are on for the scope's company, read once per request scope | the filter, the permissions read, the client directory, project creation, capacity | `company` |
| `RequireModule` (`Tcms.Identity`) | The route filter; lets a request with no company open through to the answer it gets today | the four modules' route maps | `ICompanyModules` |
| `PUT /company/modules` (`Tcms.Identity`) | Sets the four, refuses Billing without Time and Clients, records the change | the Modules page | `company:settings`, the audit trail |
| `useModules()` (web) | The four switches, or "not known yet" | navigation, routes, panels, fields | the permissions query |
| Modules page (`/admin/modules`) | The four switches | company administrators | `PUT /company/modules` |
| Module tag on an MCP tool | Hides the tool, and answers a call with the switched-off sentence | the MCP server, and the gateway that fronts it | the permissions read |

### Where each module shows itself

| Module | Web | CLI | MCP tools | Elsewhere in the API |
|---|---|---|---|---|
| **Time** | user menu **Timesheets** and **Timesheet approvals**; the same two in the command palette; `/timesheets`, `/timesheets/approvals`; My work's **This period** panel and **Timesheet approvals** link; the Time panel on an issue; **Estimate vs actual** on an epic; the work table's **Logged** column and total; Analytics **Estimate accuracy**; Project settings → General → **Track time on this project** | `tcms time …` | `tcms_read_timesheet`, `tcms_write_timesheet`, `tcms_approve_timesheet`, `tcms_read_time_rollup` | Staffing's `approvedHours` and `utilisationPercent` are null |
| **Staffing** | **Capacity** and **Directory** (launcher), **Team** (project); `/staffing`, `/directory`, `/directory/:userId`, `/projects/:projectId/staffing`; the capacity figure and meter on My work and on the timesheet | `tcms staffing …` | `tcms_read_staffing`, `tcms_write_allocation`, `tcms_write_absence` | — |
| **Clients** | **Clients** (launcher); `/clients`, `/clients/:clientId`; the client filter and the client on a project card; the **Client** field in New project; the client on a project's overview; Project settings → General → **Client** | `tcms client …` | `tcms_read_client`, `tcms_write_client` | a project reads `client: null`; creating a project with a client is refused |
| **Billing** | **Billing** (launcher); `/billing`, `/billing/invoices/:invoiceId`; the billing and rate-card panels on a client; the budget meter on a project's overview; the **Budget** row in Project settings → General | `tcms billing …`, `tcms rate-card …` | `tcms_read_billing`, `tcms_write_billing`, `tcms_read_rate_card`, `tcms_write_rate_card` | — |

Every module also leaves **Your access** (`/account/access`) with no line about a hidden entry of it, and
its pages' refusal copy is never shown, because the pages are not reachable.

Unchanged and never hidden: estimates in hours on issues, the org chart, teams, people settings, the role
reference, the audit trail's past entries, the in-app guide, the company export.

## Data flow

1. A company administrator changes a switch on `/admin/modules`; the web sends all four.
2. The API checks `company:settings` and the Billing rule, writes the four columns and one audit event
   in one transaction.
3. The web drops its cached permissions reads, so the administrator's screens change at once.
4. Anyone else gets the new switches with their next permissions read. A call they make meanwhile to an
   off module is refused with the sentence, and the web re-reads permissions on seeing `module-off`.
5. An assistant's MCP session reads the switches when it connects and again on `tcms_whoami`; a call
   between the two is refused by the API.

## Error handling

| Case | Answer |
|---|---|
| A call to an off module | `403`, `type: "module-off"`, title **Switched off**, detail `<Module> is switched off for this company. A company administrator can switch it on under Administration → Modules.` No `permission`, no `scope`. Nothing is written. |
| The same, unauthenticated | `401`, as today |
| `PUT /company/modules` with Billing on and Time or Clients off | `400`, field `billing`: `Billing needs Time and Clients switched on.` |
| `PUT /company/modules` without `company:settings` | `403` naming the permission |
| The web opens a route of an off module | a page: **<Module> is switched off**, with **Manage modules** for a holder of `company:settings`, else "Ask a company administrator." |
| The web does not yet know the switches | module entries and panels are not drawn; a module route shows its loading state, never "switched off" |
| A CLI command of an off module | the detail above; the exit code of a refusal |
| An MCP call of a tool of an off module | `isError`, code `forbidden`, the detail above |

## Testing

- **Unit:** the Billing rule; the filter's on, off and no-company cases; `useModules` while loading;
  the client's refusal copy for `module-off`; `isListed` with a module off.
- **API acceptance:** one refusal per route of the four modules, the switch endpoint, the audit event, the
  company boundary, a new and an upgraded company, null approved hours, `client: null`, switching back on.
- **Computed checks:** every route of the four modules carries the filter; every navigation entry and
  place whose route is a module's names that module.
- **Web and tools:** each surface in the table drawn with its module on and absent with it off; the MCP
  list and the CLI sentence.

## Acceptance criteria

- **AC1** — A company administrator finds **Modules** under Administration with four switches, Time,
  Staffing, Clients and Billing, showing what is on. A person without company settings sees no such entry
  and the API refuses their change.
- **AC2** — A company created from now on has all four off. A company that existed before has all four on.
- **AC3** — Switching a module off asks for confirmation and says nothing is deleted; switching one on
  does not ask.
- **AC4** — Billing can be on only with Time and Clients on: the screen does not let it be switched on
  otherwise, switching Time or Clients off switches Billing off too and says so before it does, and the
  API refuses the combination.
- **AC5** — Each change of a switch is in the company's audit trail with who, when, and what each switch
  was and became.
- **AC6** — With a module off, every request to its own endpoints answers `403` `module-off` naming the
  module, for every caller, a company administrator, an instance administrator and an API token included,
  and writes nothing.
- **AC7** — With Time off, nobody in the company sees any of Time's entries, panels or fields listed
  under "Where each module shows itself", and `/timesheets` says Time is switched off. Estimates on issues
  stay.
- **AC8** — With Staffing off, nobody sees any of Staffing's: no Capacity, Directory or Team entry, their
  addresses say switched off, and no capacity figure is on My work or the timesheet.
- **AC9** — With Clients off, nobody sees any of Clients': no Clients entry or page, no client filter,
  name or field on any project screen; a project reads with no client; creating a project with a client is
  refused.
- **AC10** — With Billing off, nobody sees any of Billing's: no Billing entry or page, no billing or rate
  card panel on a client, no budget on a project's overview or settings.
- **AC11** — With Time off and Staffing on, capacity screens show no approved hours and no utilisation,
  and the API serves neither.
- **AC12** — With a module off, **Your access** lists no hidden entry of it.
- **AC13** — Switching a module back on shows everything as it was: every record, each project's Track
  time setting and its client, unchanged.
- **AC14** — With a module off, a `tcms` command of that module prints that it is switched off and who can
  switch it on, and exits as a refusal.
- **AC15** — With a module off, the MCP server lists none of its tools, and a call to one answers that the
  module is switched off.
- **AC16** — One company's switches change nothing for another company.
- **AC17** — A change applies to the administrator who made it at once and to anyone else by their next
  page load; a screen still open that calls a module now off shows the switched-off sentence and updates.
- **AC18** — After `seed-demo-data`, both demo companies have all four on and their module screens hold
  data.

## Data model

**Engine:** PostgreSQL 17 (detected).

### Builds on

| Entity | Owner (module · schema) | Defined in | This feature |
|---|---|---|---|
| Company | `Tcms.Tenancy` · `public` | `backend/db/migrations/V1__initial_schema.sql:53` | adds four columns |
| Audit event | `Tcms.Tenancy` | same file | writes the action `company.modules_changed` |

### Conventions

All per §3. `company` is instance-level with no row-level security (ERD §0.1), so the only company a
request may write is the one its session is in: the id comes from the company context, never from the
request.

### Entities

| Entity | Owning area · schema | Purpose | Lifecycle states | Volume / growth | New or changed |
|---|---|---|---|---|---|
| Company | Shared surface · `public` | A client organisation, now with its four switches | each switch on or off | tens of rows | changed |

### Tables

#### `company` — defined in `V1__initial_schema.sql:53`, changed

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `time_enabled` | boolean | no | `false` | rows that exist when the migration runs get `true` |
| `staffing_enabled` | boolean | no | `false` | same |
| `clients_enabled` | boolean | no | `false` | same |
| `billing_enabled` | boolean | no | `false` | same |

**Keys & constraints:** CHECK `ck_company_billing_needs`: `billing_enabled` implies `time_enabled` and
`clients_enabled`.
**Indexes:** none; the row is read by its primary key.
**Retention:** with the company.

### Reference and seed data

None. The column default is what a new company gets. `seed-demo-data` switches all four on for its
companies before it fills them.

**Existing data & backfill:** every company that exists when the migration runs has all four on; the
migration does it, and nothing else is imported.

### Diagrams

No relationship changes. Each switch moves freely between on and off, within the Billing rule; no
transition touches a record of the module.

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `company` | `Tcms.Tenancy` | `Tcms.Identity`, `Tcms.Project`, the four modules | `ICompanyModules` |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | `V35__company_modules.sql` | the four columns, added with `true` and then defaulting to `false`, and the check | `V34` (D71) | yes |

### Open questions

None.

### Routed to `data-architect`

None: four boolean columns and one check on a table of tens of rows.

## Experience

**Frontend agent:** `fe-react`.

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Shell, launcher, Administration folder | `frontend/src/app/nav.ts` | adds **Modules**; entries gain a module tag |
| My work, issue, work table, analytics, project settings, projects, client screens | their features | each hides its module parts |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Company administrator | switch a module on or off | rare | changes what everyone sees | AC1–AC5 |
| U2 | Anyone | work without meeting a module the company does not use | many times a day | routine | AC7–AC12 |
| U3 | Anyone | understand why an old link to a module opens nothing | rare | routine | AC7–AC10, AC17 |

### Navigation

**Shell:** per §3 (the 48 px top bar with launcher and project tabs). Added: **Modules** under Company →
Administration, gated on `company:settings`, hidden without it. Removed while a module is off: its rows in
the launcher, the project tabs' **More**, the user menu and the command palette.

### Journeys

**J1 — U1 switch a module off** (target: 3 steps)
1. S1 Modules — turn the Time switch off → S1's confirmation
2. Confirmation — **Switch off** → `PUT /company/modules`
3. S1 — the switches show the new state; the user menu no longer lists Timesheets
Failure: the save is refused → the switches show what the server holds and say the change did not save
**Acceptance:** AC1, AC3, AC4, AC17

**J2 — U1 switch it back on** (target: 1 step)
1. S1 Modules — turn the switch on → `PUT /company/modules`
**Acceptance:** AC3, AC13

**J3 — U3 follow an old link** (target: 1 step)
1. Any module address → S2 **<Module> is switched off**, with **Manage modules** or "Ask a company
   administrator."
**Acceptance:** AC7–AC10

### Screens

#### S1 — Modules

**Route:** `/admin/modules` · **Actors:** holders of `company:settings`
**Page type:** settings · **Primary action:** the four switches, saved on change
**Regions:** four rows, each the name, one line of what it covers, and the switch —
Time: "Timesheets, approvals and hours logged on issues."; Staffing: "Directory, capacity, allocations and
absences."; Clients: "Client companies, their contacts and a project's client."; Billing: "Rate cards,
budgets and invoices. Needs Time and Clients." The Billing switch is disabled with that reason while Time
or Clients is off.
**Confirmation** (switching off): names the company and the module, says nothing is deleted and that
switching it back on shows it again, and, when Billing goes with it, says so.
**States:** loading · loaded · saving (switches disabled) · failed (says so, shows the server's state)
**Data needed:** the four switches
**Test ids:** `Modules.Page` · `Modules.Time.Switch` · `Modules.Staffing.Switch` · `Modules.Clients.Switch` ·
`Modules.Billing.Switch` · `Modules.Confirm.Dialog` · `Modules.Confirm.Button`
**Serves:** U1 · **Journeys:** J1, J2

#### S2 — Switched off

**Route:** every route of an off module · **Actors:** everyone
**Page type:** empty state · **Primary action:** **Manage modules** (holders of `company:settings` only)
**Regions:** heading "<Module> is switched off" and one sentence: nothing was deleted
**States:** loaded
**Data needed:** the four switches; the reader's company settings permission
**Test ids:** `ModuleOff.Page` · `ModuleOff.Manage`
**Serves:** U3 · **Journeys:** J3

#### Changed screens

Every screen in "Where each module shows itself" drops the named entry, panel, column or field while the
module is off and lays out what is left with no gap or empty placeholder. My work without Time has no
**This period** panel; with Time and without Staffing the panel has **Logged** alone. Project settings →
General has no Time panel with Time off; with Billing off the panel has no Budget row and no budget note.

### Rendering plan

**Pattern:** all csr — the app is a signed-in Vite SPA.

```yaml
rendering_plan:
  stack: vite-spa
  routes:
    - route: /admin/modules
      mode: csr
      cache: none
  acceptance:
    - a module route never flashes its page before "switched off"
```

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose on this screen |
|---|---|---|
| S1 | `GET /me/permissions` | the four switches |
| S1 | `PUT /company/modules` | save |
| S2, every changed screen | `GET /me/permissions` | whether to draw |

### Cross-cutting

**Density:** as the other administration pages. **Accelerators:** **Modules** is a command palette place
for its holders. **Notification surface:** inline on S1. **First run:** a new company has the four off and
nothing announces them.
**Responsiveness budget (acceptance criteria for every frontend task):**
- [ ] every press acknowledged ≤ 100 ms (a switch shows saving at once)
- [ ] a region still loading at 300 ms shows a content-shaped skeleton, never a blank or page-centre spinner
- [ ] a region still loading at ~4 s says so; a timed-out region fails with retry, scoped to itself
- [ ] no layout shift on load: a module panel is not drawn before the switches are known

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Effective permissions | `docs/specs/openapi.yaml` `/me/permissions` | adds `modules` |
| Problem envelope and codes | `Tcms.Http`, `docs/specs/validation-catalog.md` | adds the `module-off` type |
| The four modules' operations | `docs/specs/openapi.yaml`, tags `time`, `staffing`, `clients`, `billing` | each gains `403` |

### API-wide contract

Per §3 and the existing contract.

### Endpoint map

| Service | Resource | Method | Path | Name | Description | Auth | Idempotent | Success |
|---|---|---|---|---|---|---|---|---|
| API | Company | PUT | `/company/modules` | `setCompanyModules` | Sets the four switches of the caller's company | `company:settings` | yes | 200 |
| API | Permissions | GET | `/me/permissions` | changed | Adds the company's switches | any signed-in user | — | 200 |
| API | Time, Staffing, Clients, Billing | all | every path of the four tags | changed | `403` `module-off` when off | unchanged | unchanged | unchanged |
| API | Projects | POST | `/projects` | changed | refuses a `clientId` while Clients is off | unchanged | unchanged | unchanged |

### Shared schemas

`CompanyModules` — required `time`, `staffing`, `clients`, `billing`, all boolean.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`, applied to every endpoint below.
**This feature's instantiation:** no ids are accepted; the company is the session's. The Billing rule is
a `400` on field `billing`. Every operation of the four tags, and `POST /projects` with a `clientId`, can
answer `403` `module-off`; the module check runs before the permission check.

### Endpoints

#### PUT `/company/modules` — Set the company's modules

**Purpose:** replaces the four switches.
**Auth:** `company:settings`; the company comes from the session.
**Acceptance:** AC1, AC2, AC4, AC5, AC16

**Request body:** `CompanyModules`; all four required.

**Response 200:** `CompanyModules` as stored.

**Errors:** standard set, plus —

| Status | Condition | `type` slug |
|---|---|---|
| 400 | `billing` true while `time` or `clients` is false | field error on `billing` |

A body equal to what is stored writes nothing, the audit event included.

#### GET `/me/permissions` — delta

**Acceptance:** AC7–AC10, AC15, AC16, AC17
Response gains required `modules: CompanyModules`: the open company's switches, the same with or without
`projectId`; all false when no company is open.

#### Every operation tagged `time`, `staffing`, `clients` or `billing` — delta

**Acceptance:** AC6, AC11
Adds `403` with `type` `module-off`. `GET /staffing/people`, `GET /staffing/people/{userId}` and
`GET /staffing/capacity` serve `approvedHours` and `utilisationPercent` as `null` while Time is off; both
are already nullable.

#### Project reads and `POST /projects` — delta

**Acceptance:** AC9, AC13
While Clients is off, `client` is `null` in every project read and `POST /projects` with a non-null
`clientId` answers `403` `module-off`. The stored client of a project is not changed.

### Pagination, filtering & sorting

Nothing is listed by the new operation.

### Versioning & deprecation

Additive: one operation, one required response field, one status on existing operations.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | both | |
| `@tcms/mcp` | `GET /me/permissions` | tool list |
| `@tcms/cli` | the refusal | prints the detail |

### Open questions

None.

## Decisions from the interview

None: no direction question was asked. The brief fixes what a switch does and what is out; D12 keeps the
four modules as built; every other call below is one common practice or the code already settles.

## Defaults taken

- A new company has all four off; a company that exists at upgrade keeps all four on — E7's "a small team
  never meets them", and nothing disappears from anybody on upgrade
- Billing needs Time and Clients — an invoice is drafted from approved hours for a client; loosening it
  later is one task
- A company administrator or instance administrator switches them in the web app only; no CLI verb and no
  provisioning flag — `company:settings` already means this
- Switching off asks for confirmation; switching on does not — common practice for a change that removes
  things from everyone's screen
- Estimates in hours stay with Time off — they are part of an issue (completion and readiness use them), and
  the existing per-project **Track time** switch keeps them too
- **Directory** is part of Staffing and goes with it; the org chart, teams and people settings stay
- An old link to an off module opens a "switched off" page, not a redirect or a 404 — the reader learns why
- Work in flight stays as it is and comes back: submitted timesheets, draft invoices, allocations
- The audit trail keeps its past entries, the in-app guide keeps its text, the company export includes
  everything, and the role reference still lists the modules' permissions (roles kept as built)
- Two administrators saving at once: the later save wins — four switches, both changes audited

## Engineering calls

- The switches are four columns on `company` with a database check for Billing, not the free-form
  `settings` field: a bad combination cannot be stored
- A route filter enforces them; permissions are not taken away: a refusal can say what is wrong, and roles
  stay as built
- A test lists every route of the four modules and fails on one without the filter, so a route added later
  cannot slip past
- The refusal is `403` with type `module-off`, not `404`: a script and a person can tell it from a missing
  record
- The web and the MCP server read the switches from the permissions read they already make
- Staffing serves `null` for approved hours and utilisation with Time off, using the nulls the contract
  already has
- With Clients off the client directory answers no names, so every project read drops the client at one
  point
- A project's stored `trackTime` stays in its settings reads and writes: it belongs to the project, not to
  the Time module, and the web stops drawing it
- If the web's read of the switches **fails** (not merely still loading), it draws the modules as on and
  lets the API refuse, as it already does for permissions (added with the plan, after the spec's approval)
