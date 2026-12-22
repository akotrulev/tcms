## Test Cases: Operations modules a company can switch off

**Source**: `docs/specs/2026-12-20-operations-modules-design.md` AC1–AC18, J1–J3 — basis `docs/test-cases/050-operations-modules-basis.md`
**Test plan**: `docs/test-plans/050-operations-modules.md` v1; `TP-001`–`TP-056` carried out here
**Coverage**: full
**Techniques applied**: use-case (3 journeys, main + alternates + 1 exception), decision table 16/16
(four switches × the Billing rule), state transition (on ↔ off, unknown → known), role × action,
actor × operation (56 operations), cross-feature (chains T1–T3, foreign state R1–R4, shared data S1–S3,
invariants I1–I2)
**Balance**: journeys 6 · rules and calculations 9 · states and permissions 5 · data, interaction, temporal, concurrency 28 · field 1 (49 cases; field 2 %); P1 28, P2 18, P3 3; positive 29, negative 20
**Generated**: 2026-12-22 (written before the behaviour; nothing was run)

Switches are written `T S C B` (Time, Staffing, Clients, Billing), `1` on, `0` off. `M-Time`, `M-Staffing`,
`M-Clients` and `M-Billing` are these four literal sentences:

- `M-Time`: "Time is switched off for this company. A company administrator can switch it on under Administration → Modules."
- `M-Staffing`: "Staffing is switched off for this company. A company administrator can switch it on under Administration → Modules."
- `M-Clients`: "Clients is switched off for this company. A company administrator can switch it on under Administration → Modules."
- `M-Billing`: "Billing is switched off for this company. A company administrator can switch it on under Administration → Modules."

### Setup (shared preconditions — run once before the suite)

- **Environment**: local stack of the plan branch (`docker compose up --build`); web on `http://localhost:8080`
  or the dev server; `ASYNC_BUDGET = 10 s` `#assumption`.
- **Data seeded**: `docker compose run --rm backend seed-demo-data`. Password for everyone: `tcms-demo-2026`.
  - `northwind`: `admin@northwind.test` (Dana Whitfield, Company Admin), `lead@northwind.test` (Priya Raman,
    Manager), `engineer@northwind.test` (Marco Ferreira, Member); project `WEB`.
  - `vertex`: `admin@vertex.test` (Company Admin), `member@vertex.test`; project `EHR`.
- **Fern**: `provision-company --slug=fern --name="Fern" --admin-email=admin@fern.test --admin-name="F. Admin"`;
  accept the invitation. Do not change its switches before `TC-MOD-012`.
- **Instance admin**: `grant-instance-admin` for one operator account, with `northwind` open.
- **Records `R-DATA`** in `northwind`, made while all four are on (write down each value as entered):
  client `Harbor Co` with contact `Mia Chen`, set as the client of `WEB`; `WEB` → Settings → General
  **Track time on this project** on; epic `EPIC-A` with story `ISSUE-A` (estimate 8 h); Marco: `3.5 h` on
  `ISSUE-A` in last week's timesheet, submitted and approved, and `2 h` this week, submitted and not yet
  decided; Marco allocated to `WEB` at 50 %; rate card `Standard 2026`; `WEB` budget `10000`; one draft
  invoice for `Harbor Co`.
- **Tokens**: `TOK-ADMIN`, an API token of Dana holding every module permission, with `TCMS_URL` and
  `TCMS_TOKEN` set for `tcms` and an MCP client.
- **Environment needs**: two browsers (or profiles); the dev server for `tcmsFaults`; a database migrated to
  the script before `V*__company_modules.sql` (`TC-MOD-013`).
- **Baseline**: before every case, `northwind` is `1111` unless the case says otherwise.

### Cases

#### Journeys

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-MOD-001 | An administrator switches Time off and it leaves everybody's screen | P1 | positive | use-case (main), chain T1 | `docs/specs/2026-12-20-operations-modules-design.md` AC1, AC3, AC7, AC17 · J1 · TP-001 | Marco signed in on a second browser | 1. Dana opens **Administration → Modules** → four switches, all on<br>2. She turns **Time** off → a confirmation naming Northwind Retail and Time<br>3. She presses **Switch off** → the Time switch is off; her user menu has no **Timesheets**<br>4. Marco reloads any page<br>5. Dana calls `GET /me/permissions` | Stored `0110`: Billing went off with Time and the confirmation said so (step 2). Marco's user menu has neither **Timesheets** nor **Timesheet approvals**. `modules` = `{time:false, staffing:true, clients:true, billing:false}` | Dana, Marco |
| TC-MOD-002 | A refused save leaves the switches as the server holds them and says so | P1 | negative | use-case (exception) | `docs/specs/2026-12-20-operations-modules-design.md` AC3, AC17 · J1 · TP-001 | dev server; browser console: `tcmsFaults.only('/company/modules')`, `tcmsFaults.status(503)` | 1. Dana turns **Staffing** off and confirms<br>2. `tcmsFaults.off()` and reload | Step 1: the Staffing switch shows on and the page says the change did not save. Step 2: still `1111`; **Capacity** still in the launcher; no new audit event | Dana |
| TC-MOD-003 | Switching a module back on takes one press and restores the entries | P1 | positive | use-case (main) | `docs/specs/2026-12-20-operations-modules-design.md` AC3, AC13 · J2 · TP-002 | `0110` | 1. Dana turns **Time** on → no confirmation, the switch shows on at once<br>2. She opens the user menu | Stored `1110`: Billing stays off until switched on itself. **Timesheets** and **Timesheet approvals** are in the menu; Marco's `/timesheets` shows the same records as before | Dana |
| TC-MOD-004 | Work in flight waits through a switched-off period and comes back | P1 | positive | use-case (long), round trip R4 | `docs/specs/2026-12-20-operations-modules-design.md` AC13 · J2 · TP-022, TP-013 | `R-DATA` | 1. Dana switches Time, Staffing, Clients off (Billing follows) → `0000`<br>2. Marco, Priya and Dana work: create an issue, run no module command<br>3. Dana switches Time, Staffing, Clients, then Billing on → `1111`<br>4. Priya opens **Timesheet approvals**; Dana opens the draft invoice, Capacity and `WEB` settings | The submitted `2 h` week is still waiting and can be approved; last week's `3.5 h` is still approved; the draft invoice for `Harbor Co` is still a draft; Marco is still on `WEB` at 50 %; rate card `Standard 2026`, budget `10000`, contact `Mia Chen`, the client of `WEB` and **Track time** (on) are all unchanged | `R-DATA` |
| TC-MOD-005 | An administrator following an old link learns why and can fix it | P1 | positive | use-case (main) | `docs/specs/2026-12-20-operations-modules-design.md` AC7, AC8, AC9, AC10 · J3 · TP-003 | `0000` | 1. Dana opens each of `/timesheets`, `/staffing`, `/clients`, `/billing`<br>2. On `/clients` she presses **Manage modules** | Each shows "<Module> is switched off" with that module's name (Time, Staffing, Clients, Billing), a sentence that nothing was deleted, and **Manage modules**; step 2 opens `/admin/modules`. No page content of the module appears first | four addresses |
| TC-MOD-006 | A member following an old link is told whom to ask | P1 | positive | use-case (alternate), actor | `docs/specs/2026-12-20-operations-modules-design.md` AC7, AC8, AC9, AC10 · J3 · TP-003 | `0000` | 1. Marco opens `/timesheets`, `/timesheets/approvals`, `/staffing`, `/directory`, `/projects/<WEB>/staffing`, `/clients`, `/clients/<Harbor Co>`, `/billing`, `/billing/invoices/<draft>` | Each shows "<Module> is switched off" and "Ask a company administrator.", with no **Manage modules**; no record of the module is shown | nine addresses |

#### Rules and calculations

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-MOD-007 | The server stores each of the ten allowed combinations | P1 | positive | decision table 10/16 | `docs/specs/2026-12-20-operations-modules-design.md` AC4, AC1 · TP-017, TP-015 | Dana's session | For each row of table DT-1 marked stored: `PUT /company/modules`, then `GET /me/permissions` | `200`; the response and `modules` equal the row's four values | DT-1 |
| TC-MOD-008 | The server refuses each of the six combinations with Billing and no Time or Clients | P1 | negative | decision table 6/16, I1 | `docs/specs/2026-12-20-operations-modules-design.md` AC4 · TP-017 | before each row: stored `0100` | For each row of DT-1 marked refused: `PUT /company/modules` | `400`, field `billing`: "Billing needs Time and Clients switched on."; stored stays `0100`; no new audit event | DT-1 |
| TC-MOD-009 | The screen does not let Billing on without Time and Clients | P1 | negative | decision table, screen | `docs/specs/2026-12-20-operations-modules-design.md` AC4 · TP-006 | per row | On **Modules**, look at the Billing switch: rows `(T,C)` = `(0,0)`, `(0,1)`, `(1,0)`, `(1,1)` | Rows 1–3: the Billing switch is disabled and shows "Rate cards, budgets and invoices. Needs Time and Clients."; row 4: it can be switched on and stores `T=1, C=1, B=1` | four rows |
| TC-MOD-010 | Switching Time or Clients off warns that Billing goes too, and takes it | P1 | positive | state, cascade R3 | `docs/specs/2026-12-20-operations-modules-design.md` AC4, AC3 · TP-006, TP-005 | rows: switch off **Time**; switch off **Clients** (each from `1111`) | 1. Turn the switch off → read the confirmation<br>2. **Switch off** | The confirmation says Billing is switched off too, before anything is saved. Stored: Time row `0110`, Clients row `1100` | two rows |
| TC-MOD-011 | Switching off asks, names what happens, and cancelling changes nothing; switching on never asks | P2 | positive | state | `docs/specs/2026-12-20-operations-modules-design.md` AC3 · TP-005 | rows: each of the four switches from `1111` | 1. Turn it off → confirmation<br>2. Cancel<br>3. Turn it off again and confirm<br>4. Turn it on | Step 1: the dialog names Northwind Retail and the module, says nothing is deleted and that switching it back on shows it again. Step 2: still on, no request saved, no audit event. Step 3: off. Step 4: on with no dialog (Billing row: the other three stay on) | four switches |
| TC-MOD-012 | A newly provisioned company has all four off | P1 | positive | EP (new company) | `docs/specs/2026-12-20-operations-modules-design.md` AC2 · TP-016, TP-063 | Fern untouched | Sign in as `admin@fern.test`; open **Modules**; call `GET /me/permissions` | All four switches off; `modules` all `false`; the launcher has no **Capacity**, **Directory**, **Clients** or **Billing**, the user menu no **Timesheets**; nothing announces the modules | Fern |
| TC-MOD-013 | A company that existed before the upgrade keeps all four on | P1 | positive | EP (upgraded company) | `docs/specs/2026-12-20-operations-modules-design.md` AC2 · TP-016, TP-061 | database at the script before `V*__company_modules.sql` holding company `old-co` | 1. Run `migrate`<br>2. Sign in as its administrator; open **Modules**<br>3. Provision `new-co` on the same database | `old-co` reads `1111` and every module entry is where it was; `new-co` reads `0000` | old-co, new-co |
| TC-MOD-014 | Each change of a switch is in the audit trail with who, when, before and after | P1 | positive | state | `docs/specs/2026-12-20-operations-modules-design.md` AC5 · TP-018 | `1111`; note the time | 1. Dana switches Time off (Billing follows)<br>2. The instance admin, `northwind` open, switches Time on<br>3. Open **Administration → Company audit** | Two new `company.modules_changed` events: (1) Dana, at step 1's time, before `T1 S1 C1 B1`, after `T0 S1 C1 B0`; (2) the instance admin, before `0110`, after `1110` | two actors |
| TC-MOD-015 | Saving what is already stored writes no audit event | P2 | positive | state (no-op) | `docs/specs/2026-12-20-operations-modules-design.md` AC5 · TP-018 | `1111` | `PUT /company/modules` with all four `true`; open the audit trail | `200` with `1111`; no new event | — |

**DT-1 — the sixteen combinations** (BR-1):

| # | Time | Staffing | Clients | Billing | Result |
|---|---|---|---|---|---|
| 1 | 0 | 0 | 0 | 0 | stored |
| 2 | 0 | 0 | 0 | 1 | refused |
| 3 | 0 | 0 | 1 | 0 | stored |
| 4 | 0 | 0 | 1 | 1 | refused |
| 5 | 0 | 1 | 0 | 0 | stored |
| 6 | 0 | 1 | 0 | 1 | refused |
| 7 | 0 | 1 | 1 | 0 | stored |
| 8 | 0 | 1 | 1 | 1 | refused |
| 9 | 1 | 0 | 0 | 0 | stored |
| 10 | 1 | 0 | 0 | 1 | refused |
| 11 | 1 | 0 | 1 | 0 | stored |
| 12 | 1 | 0 | 1 | 1 | stored |
| 13 | 1 | 1 | 0 | 0 | stored |
| 14 | 1 | 1 | 0 | 1 | refused |
| 15 | 1 | 1 | 1 | 0 | stored |
| 16 | 1 | 1 | 1 | 1 | stored |

#### States and permissions

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-MOD-016 | Only a holder of company settings finds Modules | P2 | positive | role × screen | `docs/specs/2026-12-20-operations-modules-design.md` AC1 · TP-004 | rows: Dana; instance admin; Priya (Manager); Marco (Member) | Look in **Administration** and the command palette for **Modules**; open `/admin/modules` | Dana and instance admin: the entry, the palette place, and four rows in the order Time "Timesheets, approvals and hours logged on issues.", Staffing "Directory, capacity, allocations and absences.", Clients "Client companies, their contacts and a project's client.", Billing "Rate cards, budgets and invoices. Needs Time and Clients.", each showing on. Priya and Marco: no entry, no palette place, no switch at the address | four actors |
| TC-MOD-017 | The API refuses a change from somebody without company settings | P1 | negative | role × action | `docs/specs/2026-12-20-operations-modules-design.md` AC1 · TP-015 | rows: Priya; Marco; a token of Marco; no session | `PUT /company/modules` with all four `false` | Priya, Marco, token: `403` naming `company:settings`. No session: `401`. In all rows stored stays `1111` and no audit event | four rows |
| TC-MOD-018 | Every one of the 56 module operations refuses an administrator, an instance administrator and a token while off, and writes nothing | P1 | negative | actor × operation 56 × 3 | `docs/specs/2026-12-20-operations-modules-design.md` AC6 · TP-019, TP-034, TP-038, TP-042, TP-046, TP-053, TP-054, TP-055 | `0000`; note row counts of the module tables; `GET /timesheets/periods/current` not yet called this week for the actor | For each operation of table OP-1, as Dana, as the instance admin with `northwind` open, and with `TOK-ADMIN`: send it with a well-formed body and real ids | `403`, `type` `module-off`, title "Switched off", detail = the row's `M-` sentence; no `permission`, no `scope`. After all calls every module record count is what it was, and no timesheet period was created | OP-1 |
| TC-MOD-019 | The same operations answer as before when their module is on | P2 | positive | state (on) | `docs/specs/2026-12-20-operations-modules-design.md` AC6 · TP-019 | `1111` | Send `GET /timesheets/periods`, `GET /staffing/people`, `GET /clients`, `GET /invoices` as Dana | `200` for each, with `R-DATA` in the body | four reads |
| TC-MOD-020 | Off is said before "you may not", and no session still gets 401 | P2 | negative | decision table (D3) | `docs/specs/2026-12-20-operations-modules-design.md` AC6 · TP-019, TP-059 | `0000`; rows: Marco calls `POST /invoices`; no session calls `GET /clients` | Send the call | Marco: `403` `module-off`, `M-Billing`, no permission named. No session: `401` | two rows |

**OP-1 — the operations**

| Sentence | Operations |
|---|---|
| `M-Time` (12) | `GET /timesheets/periods/current` · `GET /timesheets/periods` · `GET /timesheets/periods/{periodId}` · `POST /timesheets/entries` · `PATCH /timesheets/entries/{entryId}` · `DELETE /timesheets/entries/{entryId}` · `POST /timesheets/periods/{periodId}/submit` · `GET /timesheets/approvals` · `POST /timesheets/periods/{periodId}/decision` · `GET /time/rollup/issues/{key}` · `GET /time/rollup/issues` · `GET /time/rollup/epics/{key}` |
| `M-Staffing` (15) | `GET /staffing/people` · `GET /staffing/people/{userId}` · `PUT /staffing/people/{userId}/profile` · `PUT /staffing/people/{userId}/skills` · `GET /staffing/people/{userId}/absences` · `POST /staffing/people/{userId}/absences` · `DELETE /staffing/people/{userId}/absences/{absenceId}` · `GET /staffing/skills` · `POST /staffing/skills` · `GET /staffing/capacity` · `GET /staffing/capacity/me` · `GET /projects/{projectId}/staffing` · `POST /projects/{projectId}/allocations` · `PATCH /projects/{projectId}/allocations/{allocationId}` · `DELETE /projects/{projectId}/allocations/{allocationId}` |
| `M-Clients` (10) | `GET /clients` · `POST /clients` · `GET /clients/{clientId}` · `PUT /clients/{clientId}` · `DELETE /clients/{clientId}` · `POST /clients/{clientId}/contacts` · `PUT /clients/{clientId}/contacts/{contactId}` · `DELETE /clients/{clientId}/contacts/{contactId}` · `PUT /projects/{projectId}/client` · `GET /projects/{projectId}/settings/client-options` |
| `M-Billing` (19) | `GET /billing/summary` · `GET /rate-cards` · `POST /rate-cards` · `GET /rate-cards/{rateCardId}` · `PUT /rate-cards/{rateCardId}` · `DELETE /rate-cards/{rateCardId}` · `GET /budgets` · `PUT /projects/{projectId}/budget` · `DELETE /projects/{projectId}/budget` · `GET /projects/{projectId}/budget-burn` · `GET /invoices` · `POST /invoices` · `GET /invoices/{invoiceId}` · `DELETE /invoices/{invoiceId}` · `POST /invoices/{invoiceId}/issue` · `GET /expenses` · `POST /expenses` · `DELETE /expenses/{expenseId}` · `GET /clients/{clientId}/billing` (Q-4) |

#### Data · Interactions · Temporal · Concurrency

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-MOD-021 | With Time off nobody sees any entry, panel or field of Time | P1 | negative | state × surface | `docs/specs/2026-12-20-operations-modules-design.md` AC7 · TP-007, TP-031, TP-070 | `R-DATA`; `0110`; rows: Dana, Priya, Marco | Visit: user menu; command palette; My work; `ISSUE-A`; `EPIC-A`; the `WEB` work table; `WEB` Analytics; `WEB` Settings → General | No **Timesheets** or **Timesheet approvals** in menu or palette; My work has no **This period** panel and no **Timesheet approvals** link; `ISSUE-A` has no Time panel and no **Logged** row; `EPIC-A` no **Estimate vs actual**; the work table no **Logged** column or total; Analytics no **Estimate accuracy**; General no **Track time on this project**. No gap or empty box where each was | 3 actors × 8 places |
| TC-MOD-022 | With Time on each of those is drawn | P1 | positive | state × surface | `docs/specs/2026-12-20-operations-modules-design.md` AC7 · TP-031, TP-070 | `R-DATA`; `1111` | Visit the same places as Priya | Every item of TC-MOD-021 is present; the work table has **Logged** because `WEB` tracks time, and `ISSUE-A` shows `3.5` hours approved. On a project with **Track time** off the column is absent even with Time on | WEB, one project without Track time |
| TC-MOD-023 | With Time off, estimates, completion and stored settings stay | P2 | positive | shared data S2 | `docs/specs/2026-12-20-operations-modules-design.md` AC7 · TP-047 | `0110` | Open `ISSUE-A` and `EPIC-A`; `GET` the `WEB` project settings; save another General field | `ISSUE-A` estimate still `8` h and editable; epic completion and readiness as with Time on; `trackTime` still `true` after the save; **Capacity**, **Directory** and **Clients** still present | ISSUE-A |
| TC-MOD-024 | With Staffing off nobody sees any of Staffing's | P1 | negative | state × surface | `docs/specs/2026-12-20-operations-modules-design.md` AC8 · TP-008, TP-035 | `1011`; rows: Dana, Priya, Marco | Launcher; `WEB` tabs and **More**; command palette; My work; `/timesheets`; open `/staffing`, `/directory`, `/directory/<Marco>`, `/projects/<WEB>/staffing` | No **Capacity**, **Directory** or **Team**; the four addresses show "Staffing is switched off"; My work and the timesheet show no capacity figure or meter | 3 actors |
| TC-MOD-025 | With Staffing on each of those is drawn, and with it off the rest of the company screens stay | P2 | positive | state × surface | `docs/specs/2026-12-20-operations-modules-design.md` AC8 · TP-035, TP-048 | rows: `1111`; `1011` | Visit the places of TC-MOD-024 plus **Org chart**, **Teams & roles**, people settings, `ISSUE-A` | `1111`: every Staffing item present. `1011`: **Org chart**, **Teams & roles** and people settings present; My work **This period** shows **Logged** alone with no gap; `ISSUE-A`'s Time panel and the other `WEB` tabs present | two rows |
| TC-MOD-026 | With Clients off no project screen shows a client, and a project cannot be given one | P1 | negative | state × surface R2 | `docs/specs/2026-12-20-operations-modules-design.md` AC9 · TP-009, TP-039, TP-049 | `R-DATA`; `1100` | Launcher; projects list and filter; `WEB` overview and Settings → General; **New project** dialog, create `Kite` without a client; open `/clients`, `/clients/<Harbor Co>` | No **Clients** entry; no client filter, no `Harbor Co` on any card (and no empty placeholder); no **Client** field in New project, `Kite` is created; no client on overview or General; both addresses show "Clients is switched off"; Time and Staffing screens are unchanged | Kite |
| TC-MOD-027 | With Clients off the API serves no client name and refuses a project created with one | P1 | negative | partition R2 | `docs/specs/2026-12-20-operations-modules-design.md` AC9 · TP-020, TP-042 | `1100` | 1. `GET /projects` and `GET /projects/<WEB>`<br>2. `POST /projects` with `clientId` = `Harbor Co`, key `KIT2`<br>3. The same without `clientId` | 1: `client` is `null` in every project. 2: `403` `module-off`, `M-Clients`, no project `KIT2`. 3: `201`, the project exists | Harbor Co |
| TC-MOD-028 | With Clients on the client is drawn and accepted | P2 | positive | partition | `docs/specs/2026-12-20-operations-modules-design.md` AC9 · TP-039, TP-042 | `1110` | Visit the places of TC-MOD-026; `POST /projects` with `clientId` | The **Clients** entry, filter, card name, New project **Client** field, overview and General client are present and name `Harbor Co`; `GET /projects/<WEB>` returns `client` `Harbor Co`; the project is created with that client | Harbor Co |
| TC-MOD-029 | With Billing off nobody sees any of Billing's, and Clients and Time stay | P1 | negative | state × surface | `docs/specs/2026-12-20-operations-modules-design.md` AC10 · TP-010, TP-043, TP-050 | `R-DATA`; `1110`; rows: Dana, Priya | Launcher; `/billing`, `/billing/invoices/<draft>`; `Harbor Co`'s client page; `WEB` overview; `WEB` Settings → General | No **Billing** entry; both addresses show "Billing is switched off"; the client page has no billing panel and no rate-card panel, but its contacts; the overview has no budget meter; General has no **Budget** row and no budget note, but the Time panel with **Track time** | two actors |
| TC-MOD-030 | With Billing on each of those is drawn | P2 | positive | state × surface | `docs/specs/2026-12-20-operations-modules-design.md` AC10 · TP-043 | `R-DATA`; `1111` | Visit the places of TC-MOD-029 | Every item present; overview and General show budget `10000`; the client page shows both panels | R-DATA |
| TC-MOD-031 | With Time off and Staffing on, capacity shows no approved hours and no utilisation | P2 | positive | foreign state R1 | `docs/specs/2026-12-20-operations-modules-design.md` AC11 · TP-011, TP-021, TP-034 | `R-DATA`; `0110` | 1. Open **Capacity**, **Directory**, Marco's directory page and `WEB` **Team**<br>2. `GET /staffing/people`, `/staffing/people/<Marco>`, `/staffing/capacity`<br>3. Switch Time on and repeat step 2 | 1: no approved hours and no utilisation anywhere, allocation 50 % still shown. 2: `approvedHours` `null` and `utilisationPercent` `null` in all three. 3: both fields hold numbers again | Marco |
| TC-MOD-032 | Your access lists nothing of an off module | P2 | positive | role × screen | `docs/specs/2026-12-20-operations-modules-design.md` AC12 · TP-012 | rows: `0000` and `1111`, each for Dana and Marco | Open `/account/access` | `0000`: no line for any entry of Time, Staffing, Clients or Billing, and none shown as "missing a permission". `1111`: the lines are as before the feature | 4 rows |
| TC-MOD-033 | An administrator holding every permission still sees nothing of an off module | P1 | negative | actor | `docs/specs/2026-12-20-operations-modules-design.md` AC7, AC8, AC9, AC10 · TP-051, TP-052 | `0000`; rows: Dana, instance admin | Launcher, user menu, `WEB` tabs and **More**, command palette | No entry or place of any of the four for either; **Modules** stays; **Manage modules** appears only on a switched-off page | two actors |
| TC-MOD-034 | A screen left open shows the switched-off sentence and updates itself | P1 | negative | temporal T2 | `docs/specs/2026-12-20-operations-modules-design.md` AC17 · TP-014, TP-024 | Marco has **Clients** open; Dana in a second browser | 1. Dana switches Clients off<br>2. Marco, without reloading, opens `Harbor Co` and saves a contact change | Marco sees `M-Clients`; the page then shows Clients as switched off and the **Clients** entry is gone; the contact is unchanged after switching Clients on again | Marco |
| TC-MOD-035 | The change reaches the administrator at once and everyone else by their next page load | P1 | positive | temporal T1, T2 | `docs/specs/2026-12-20-operations-modules-design.md` AC17 · TP-014, TP-024 | Marco has My work open | 1. Dana switches Staffing off<br>2. Dana looks at her launcher without reloading<br>3. Marco reloads<br>4. Call `GET /me/permissions` with and without `projectId=<WEB>` | 2: **Capacity** and **Directory** already gone. 3: gone for Marco. 4: `staffing` `false` both ways | — |
| TC-MOD-036 | No module page or panel flashes before the switches are known | P2 | negative | state (unknown → known) | `docs/specs/2026-12-20-operations-modules-design.md` AC17 · TP-065 | `0110`; browser throttled, `/me/permissions` slowed | Load `/timesheets`; load My work | `/timesheets` shows a loading state, then "Time is switched off": never the timesheet first. My work never draws **This period** and then removes it | — |
| TC-MOD-037 | A gated read is not made when its module is off | P2 | negative | interaction | `docs/specs/2026-12-20-operations-modules-design.md` AC7 · TP-068 | `0000`; Marco has no timesheet period for this week; network panel open | Sign in as Marco; open My work and `ISSUE-A` | No request to `/timesheets`, `/time`, `/staffing`, `/clients` or `/billing`; no period row exists for this week | Marco |
| TC-MOD-038 | One company's switches change nothing for another | P1 | positive | shared data S3 | `docs/specs/2026-12-20-operations-modules-design.md` AC16 · TP-023 | `vertex` `1111` | 1. Dana switches `northwind` to `0000`<br>2. `admin@vertex.test` reloads, opens Modules and `GET /staffing/people`, `GET /clients`<br>3. `member@vertex.test` checks the user menu | `vertex` still `1111`; its reads answer `200` with its own data; **Timesheets** is in the member's menu; no audit event in `vertex` | two companies |
| TC-MOD-039 | The demo companies come with all four on and data in every module | P2 | positive | partition | `docs/specs/2026-12-20-operations-modules-design.md` AC18 · TP-025, TP-063 | empty instance | Run `seed-demo-data`; as each company's admin open **Modules**, **Timesheets**, **Capacity**, **Clients**, **Billing** | Both `northwind` and `vertex` read `1111`; each of the four screens lists at least one record | — |
| TC-MOD-040 | Running the demo seeder again keeps the demo companies all on | P3 | positive | error guessing | `docs/specs/2026-12-20-operations-modules-design.md` AC18 · TP-063 | `#assumption`: a re-run is a top-up; `northwind` `0000` | Run `seed-demo-data` again; open **Modules** | No failure; open question: does a re-run switch an existing demo company back on? | — |
| TC-MOD-041 | With a module off, its `tcms` command prints the sentence and exits as a refusal | P1 | negative | partition | `docs/specs/2026-12-20-operations-modules-design.md` AC14 · TP-026, TP-032, TP-036, TP-040, TP-044, TP-056 | `0000`; `TOK-ADMIN` | Run `tcms time list`; `tcms staffing directory`; `tcms client list`; `tcms billing summary`; `tcms rate-card list` | In order: `M-Time`, `M-Staffing`, `M-Clients`, `M-Billing`, `M-Billing`; each exits with code `4` (`#observed packages/cli/src/main.ts:41-67`); no permission sentence | five commands |
| TC-MOD-042 | Commands of a module that is on, and other commands, behave as before | P2 | positive | partition | `docs/specs/2026-12-20-operations-modules-design.md` AC14 · TP-027 | `0100` | `tcms staffing directory`; one issue read command | Both succeed with exit code `0` and their usual output | — |
| TC-MOD-043 | The MCP server lists no tool of an off module | P1 | negative | partition, 13 tools | `docs/specs/2026-12-20-operations-modules-design.md` AC15 · TP-028, TP-033, TP-037, TP-041, TP-045, TP-056, TP-072 | rows below; `TOK-ADMIN`; new MCP session per row | List tools | Per row, these are absent. `0110`: the four Time tools (`tcms_read_timesheet`, `tcms_write_timesheet`, `tcms_approve_timesheet`, `tcms_read_time_rollup`) and the four Billing tools (`tcms_read_billing`, `tcms_write_billing`, `tcms_read_rate_card`, `tcms_write_rate_card`). `1011`: `tcms_read_staffing`, `tcms_write_allocation`, `tcms_write_absence`. `1100`: `tcms_read_client`, `tcms_write_client` and the four Billing tools. `1110`: the four Billing tools only. `0000`: all 13. Every other of the 13 is listed | rows `0110`, `1011`, `1100`, `1110`, `0000` |
| TC-MOD-044 | Calling a hidden tool by name says the module is switched off | P1 | negative | partition | `docs/specs/2026-12-20-operations-modules-design.md` AC15 · TP-029 | `0000` | Call `tcms_read_timesheet`, `tcms_read_staffing`, `tcms_read_client`, `tcms_read_billing` | Each: `isError`, code `forbidden`, text = that module's `M-` sentence; never "No tool named" | four tools |
| TC-MOD-045 | Tools of a module that is on are still listed and answer | P2 | positive | partition | `docs/specs/2026-12-20-operations-modules-design.md` AC15 · TP-030 | `0100` | List tools; call `tcms_read_staffing` | The three Staffing tools and the non-module tools are listed; the call succeeds | — |
| TC-MOD-046 | An open MCP session follows a change on `tcms_whoami`, and is refused before it | P2 | negative | temporal T3 | `docs/specs/2026-12-20-operations-modules-design.md` AC15, AC17 · TP-073 | session opened at `1111` | 1. Dana switches Clients off<br>2. Call `tcms_read_client`<br>3. Call `tcms_whoami`, then list tools | 2: error with `M-Clients`, nothing returned. 3: `tcms_read_client` and `tcms_write_client` are gone | — |
| TC-MOD-047 | Module records stay in the export and the audit trail while off | P2 | positive | shared data S1 | `docs/specs/2026-12-20-operations-modules-design.md` AC13 · TP-022 | `R-DATA`; `0000` | Run `export-company` for `northwind`; open the company audit | The export holds `Harbor Co`, the time entries, the allocation, the rate card and the draft invoice; audit events written before the switch are still listed | — |
| TC-MOD-048 | Two administrators saving at once: the later wins and both are audited | P3 | positive | concurrency I2 | `docs/specs/2026-12-20-operations-modules-design.md` AC5 · TP-018 | Dana and the instance admin both have **Modules** open at `1111` | 1. Dana switches Staffing off<br>2. The instance admin, without reloading, switches Billing off | Stored is what step 2 sent: `1110` (its page still showed Staffing on); two audit events, the second with before `1011` and after `1110` `#assumption` | two actors |

#### Field validation

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-MOD-049 | A change that does not carry four booleans is refused | P3 | negative | EP | `docs/specs/2026-12-20-operations-modules-design.md` AC4 · `#assumption` (standard validation set) | `1111` | `PUT /company/modules` with each body | `400` for each; stored stays `1111`; no audit event | `{}` · body without `billing` · `"time": "yes"` · `"staffing": null` · malformed JSON |

### Worked numbers

No figure is computed by this feature. The literals are counts: 16 combinations = 2⁴; Billing on in 8,
of which Time and Clients are both on in 2 (rows 12, 16), so 6 refused and 10 stored. Operations: 12 + 15 +
10 + 19 = 56 (the contract's `clients` tag holds 11, one of them `GET /clients/{clientId}/billing`, counted
under Billing).

### Cleanup (always runs — restore starting state)

- Switch `northwind` and `vertex` to `1111`; `tcmsFaults.off()`; remove the throttling.
- Revoke `TOK-ADMIN` and the instance-admin grant; end MCP sessions.
- Or, on a local stack, `docker compose down -v`, which drops every company, `fern` and `old-co` included.

## Coverage Summary

### Journeys and criteria

| Line | Cases | Covered? |
|---|---|---|
| J1 | TC-MOD-001, TC-MOD-002 | ✅ |
| J2 | TC-MOD-003, TC-MOD-004 | ✅ |
| J3 | TC-MOD-005, TC-MOD-006 | ✅ |
| AC1 | TC-MOD-001, TC-MOD-007, TC-MOD-016, TC-MOD-017 | ✅ |
| AC2 | TC-MOD-012, TC-MOD-013 | ✅ |
| AC3 | TC-MOD-001, TC-MOD-002, TC-MOD-003, TC-MOD-010, TC-MOD-011 | ✅ |
| AC4 | TC-MOD-007, TC-MOD-008, TC-MOD-009, TC-MOD-010, TC-MOD-049 | ✅ |
| AC5 | TC-MOD-014, TC-MOD-015, TC-MOD-048 | ✅ |
| AC6 | TC-MOD-018, TC-MOD-019, TC-MOD-020 | ✅ |
| AC7 | TC-MOD-001, TC-MOD-005, TC-MOD-006, TC-MOD-021, TC-MOD-022, TC-MOD-023, TC-MOD-033, TC-MOD-037 | ✅ |
| AC8 | TC-MOD-005, TC-MOD-006, TC-MOD-024, TC-MOD-025, TC-MOD-033 | ✅ |
| AC9 | TC-MOD-005, TC-MOD-006, TC-MOD-026, TC-MOD-027, TC-MOD-028, TC-MOD-033 | ✅ |
| AC10 | TC-MOD-005, TC-MOD-006, TC-MOD-029, TC-MOD-030, TC-MOD-033 | ✅ |
| AC11 | TC-MOD-031 | ✅ |
| AC12 | TC-MOD-032 | ✅ |
| AC13 | TC-MOD-003, TC-MOD-004, TC-MOD-047 | ✅ |
| AC14 | TC-MOD-041, TC-MOD-042 | ✅ |
| AC15 | TC-MOD-043, TC-MOD-044, TC-MOD-045, TC-MOD-046 | ✅ |
| AC16 | TC-MOD-038 | ✅ |
| AC17 | TC-MOD-001, TC-MOD-002, TC-MOD-034, TC-MOD-035, TC-MOD-036, TC-MOD-046 | ✅ |
| AC18 | TC-MOD-039, TC-MOD-040 | ✅ |

### Connections → cases

| Basis line | Cases |
|---|---|
| T1 save → audit → redraw | TC-MOD-001, 014, 035 |
| T2 other user, open screen | TC-MOD-034, 035 |
| T3 MCP session | TC-MOD-046 |
| R1 capacity without Time | TC-MOD-031 |
| R2 project without client | TC-MOD-026, 027, 028 |
| R3 Billing follows Time or Clients | TC-MOD-010 |
| R4 work in flight | TC-MOD-004 |
| S1 export and audit | TC-MOD-047 |
| S2 estimates | TC-MOD-023 |
| S3 another company | TC-MOD-038 |
| I1 Billing rule | TC-MOD-008 (the database check itself: TP-061, B1's test) |
| I2 two administrators | TC-MOD-048 |

### Test-plan rows

| TP | Cases (`TC-MOD-`) |
|---|---|
| TP-001 | 001, 002 |
| TP-002 | 003 |
| TP-003 | 005, 006 |
| TP-004 | 016 |
| TP-005 | 010, 011 |
| TP-006 | 009, 010 |
| TP-007 | 021 |
| TP-008 | 024 |
| TP-009 | 026 |
| TP-010 | 029 |
| TP-011 | 031 |
| TP-012 | 032 |
| TP-013 | 004 |
| TP-014 | 034, 035 |
| TP-015 | 007, 017 |
| TP-016 | 012, 013 |
| TP-017 | 007, 008 |
| TP-018 | 014, 015, 048 |
| TP-019 | 018, 019, 020 |
| TP-020 | 027 |
| TP-021 | 031 |
| TP-022 | 004, 047 |
| TP-023 | 038 |
| TP-024 | 034, 035 |
| TP-025 | 039 |
| TP-026 | 041 |
| TP-027 | 042 |
| TP-028 | 043 |
| TP-029 | 044 |
| TP-030 | 045 |
| TP-031 | 021, 022 |
| TP-032 | 041 |
| TP-033 | 043 |
| TP-034 | 018, 031 |
| TP-035 | 024, 025 |
| TP-036 | 041 |
| TP-037 | 043 |
| TP-038 | 018 |
| TP-039 | 026, 028 |
| TP-040 | 041 |
| TP-041 | 043 |
| TP-042 | 018, 027, 028 |
| TP-043 | 029, 030 |
| TP-044 | 041 |
| TP-045 | 043 |
| TP-046 | 018 |
| TP-047 | 023 |
| TP-048 | 025 |
| TP-049 | 026 |
| TP-050 | 029 |
| TP-051 | 033 |
| TP-052 | 033 |
| TP-053 | 018 |
| TP-054 | 018 |
| TP-055 | 018 |
| TP-056 | 041, 043 |

`TP-057`–`TP-075` are the implementation tasks' own automated tests. Manual cases touch 059 (TC-MOD-020),
061 (013), 063 (012, 039, 040), 065 (036), 068 (037), 070 (021, 022), 072 and 073 (043, 046). The computed
checks, unit branches, gateway list and telemetry (057, 058, 060, 062, 064, 066, 067, 069, 071, 074, 075)
have no manual case.

### Questions for the author

Q-1–Q-9 in the basis, plus: does a re-run of `seed-demo-data` switch an existing demo company back on
(TC-MOD-040)?
