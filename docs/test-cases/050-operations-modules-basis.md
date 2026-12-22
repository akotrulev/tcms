# Test Basis — Operations modules a company can switch off (050)

**Sources**: `docs/specs/2026-12-20-operations-modules-design.md` (2026-12-20, sha256 `9d5597057a54`);
`docs/test-plans/050-operations-modules.md` v1; plan 050 §2, D2, D3, D5.
**Scope**: the four switches, what each hides or refuses (web, API, CLI, MCP). Out: a CLI verb or
provisioning flag that changes a switch; permissions and roles.
**Analyzed**: 2026-12-22 · **Status**: draft, open questions below. Nothing was run.

## 1. Summary

A company administrator switches Time, Staffing, Clients and Billing on or off for the company. Off means
refused and not drawn, never deleted. Billing needs Time and Clients. A new company has all four off; a
company that existed at upgrade has all four on.

## 2. Actors

| Actor | What they can do here |
|---|---|
| Company Admin, Instance Admin | hold `company:settings`: see the Modules page and change switches; refused like anyone else by an off module |
| Manager, Member | no `company:settings`: no Modules entry, cannot change a switch |
| API token (CLI, MCP) | its holder's permissions; refused like anyone else by an off module |
| Person with no session | `401`, as before |

## 3. Business rules

| # | Rule | Source | Risk · priority |
|---|---|---|---|
| BR-1 | Billing may be on only when Time and Clients are on (16 combinations: 10 stored, 6 refused) | spec AC4 | high · P1 |
| BR-2 | New company: all four off. Company existing at upgrade: all four on | AC2 | high · P1 |
| BR-3 | Off: every route of the module answers `403` `module-off` to every caller and writes nothing | AC6 | high · P1 |
| BR-4 | The module check answers before the permission check | plan D3 | medium · P2 |
| BR-5 | A body equal to what is stored writes nothing, the audit event included | spec `#### PUT /company/modules` | medium · P2 |
| BR-6 | Each change is audited: who, when, each switch before and after | AC5 | high · P1 |
| BR-7 | Off deletes and changes no record, setting or role | AC13, plan §2 | high · P1 |
| BR-8 | Switching off asks; switching on does not | AC3 | medium · P2 |

**Calculations**: none. No figure is computed by this feature; with Time off, `approvedHours` and
`utilisationPercent` are null (AC11).

## 4. Validations

| # | Action | Rule | On violation | Source |
|---|---|---|---|---|
| V-1 | `PUT /company/modules` | BR-1 | `400`, field `billing`: `Billing needs Time and Clients switched on.` | `## Error handling` |
| V-2 | `PUT /company/modules` | needs `company:settings` | `403` naming the permission | `## Error handling` |
| V-3 | any module route | module on | `403`, `module-off`, title `Switched off`, `<Module> is switched off for this company. A company administrator can switch it on under Administration → Modules.`, no `permission`, no `scope` | `## Error handling` |
| V-4 | `POST /projects` with `clientId` | Clients on | `403` `module-off`, no project created | AC9 |

## 5. Journeys and states

| # | Actor · goal | Path | Outcome | Source |
|---|---|---|---|---|
| J-1 | Company admin · stop using a module | Modules → switch off → confirm | nobody sees it; the API refuses it | J1, AC1, AC3, AC4, AC17 |
| J-2 | Company admin · use it again | Modules → switch on | everything is back as it was | J2, AC13 |
| J-3 | Anyone · understand an old link | a module address | **<Module> is switched off** | J3, AC7–AC10 |

**States**: each switch off ↔ on, freely, within BR-1. Switching Time or Clients off also switches Billing
off (AC4). Web: switches unknown → known (nothing of a module is drawn while unknown).

## 6. Data dictionary

| Field | Type | Required | Range | On violation |
|---|---|---|---|---|
| `time`, `staffing`, `clients`, `billing` | boolean | yes, all four | true, false | `400` (standard validation set) |

## 7. Observable implementation notes

- The web and the MCP server read the switches from `GET /me/permissions`; a refused `module-off` call makes
  the web read them again. A failed read counts as on (spec `## Engineering calls`).
- An MCP session reads the switches on connect and on `tcms_whoami`.
- The company is the session's; no id is accepted.

## 8. Connections

**Built from:** docs only (thin) — `docs/business-model/` holds no events or shared-data file. Ids local.

| Id | Kind | Connection | Source |
|---|---|---|---|
| T1 | chain | switch saved → audit event → permissions reads refreshed → navigation, routes, panels redrawn | `## Data flow` 1–4 |
| T2 | chain | another user's next read or refused call → screens update | AC17 |
| T3 | chain | MCP connect / `tcms_whoami` → tool list | `## Data flow` 5 |
| R1 | relied-on state | Time off while Staffing on → capacity loses approved hours and utilisation | AC11 |
| R2 | relied-on state | Clients off → project reads and creation lose the client | AC9 |
| R3 | relied-on state | Time or Clients off while Billing on → Billing off | AC4 |
| R4 | relied-on state | work in flight (submitted timesheet, draft invoice, allocation) stays through off and on | `## Defaults taken` |
| S1 | shared data | module records stay in the company export and the audit trail while off | "Unchanged and never hidden" |
| S2 | shared data | estimates on issues are read by completion and readiness and are not Time's | `## Defaults taken` |
| S3 | shared data | company A's switches are never read for company B | AC16 |
| I1 | invariant | Billing on implies Time and Clients on, in the database too | `## Data model` |
| I2 | invariant | two administrators saving: the later wins, both audited | `## Defaults taken` |

## Open questions and flags

| # | Question | Assumption designed against |
|---|---|---|
| Q-1 | The confirmation's exact wording is not given (S1 lists only what it says) | assert the four facts, not a literal |
| Q-2 | S2's "one sentence: nothing was deleted" has no literal | the sentence says nothing was deleted |
| Q-3 | The wording for a failed save (J1) is not given | assert that it says the change did not save |
| Q-4 | `GET /clients/{clientId}/billing` is tagged `clients`, served by `Tcms.Billing` (test plan OQ1) | it is Billing's |
| Q-5 | A module route refusing an API token's credential kind before the module filter (test plan OQ4) | every route answers `module-off` to a token |
| Q-6 | Instance administrator with no company open (test plan OQ3) | AC6 holds with the company open |
| Q-7 | With Time off, may APIs outside the four modules still serve logged hours (test plan OQ5)? | yes |
| Q-8 | With Time off and Staffing on, the My work **This period** panel goes, so its capacity figure goes too, although capacity is Staffing's. The timesheet page is Time's and goes as well | intended: capacity stays on Capacity and Directory only |
| Q-9 | The Company audit's label for `company.modules_changed` is not given | assert actor, time and the four values |
