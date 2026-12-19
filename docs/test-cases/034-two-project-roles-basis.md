# Test Basis — Two project roles (034)

**Sources**: `docs/specs/2026-12-12-two-project-roles-design.md` (spec) · `docs/test-plans/034-two-project-roles.md` (plan rows `TP-`, defaults §12) · plan `docs/plans/034-two-project-roles.md` §2–§3 · `docs/specs/openapi.yaml` · roles spec `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A3, §A6, §A6a, §A7 · code at `ee5de7f8` where cited `#observed`
**Scope**: AC1–AC17 and J1–J5. Out: what the test plan §3 lists as out of scope or deferred.
**Analyzed**: 2026-12-20
**Status**: draft — the flagged items await the product owner

## 1. Summary

A project has two roles. A **Manager** runs it (settings, people, release cut, time approval, audit, CI credentials). A **Member** does everything else in it. A person's assistant does Member work only. A CI credential is narrow, and may now create, edit and comment on issues.

## 2. Actors

| Actor | May |
|---|---|
| Manager | all 11 project keys, on that project |
| Member (direct, team, or Member on every project) | `project:read`, `case:create`, `result:submit`, `issue:write`, `project:contribute`, `time:log` |
| Company Admin, Instance Admin | all 11 on every project of their reach, no grant needed |
| Assistant | Member's six, capped by its owner |
| CI credential | `project:read`, `case:create` (quarantine folder only), `result:submit`, `issue:write`, capped by its owner |
| Company member on no project | nothing in any project |

## 3. Business rules

| # | Rule | Source |
|---|---|---|
| BR-1 | A person or team holds at most one direct role per project; a second, different one is `409 already-on-project`, the same one again is `200` unchanged | spec `### Roles`, contract |
| BR-2 | Manager goes to a person only, on one project; to a team or company-wide it is `400` on `roleId` | spec AC10 |
| BR-3 | A project keeps at least one direct person Manager: demoting or removing the last is `409 last-manager`, for every caller | spec AC6, plan §3 |
| BR-4 | Removing a person from the company is allowed even when it leaves a project with no Manager; their grant is then neither counted nor listed | spec AC7; `#assumption` OQ2 |
| BR-5 | A project grant replaces the company-wide one on that project; grants at the same level add up | roles spec §A1.1, DEC-001 |
| BR-6 | A new project's first Manager is `firstManagerId` (default: the creator), an active or invited member of the company | spec AC8 |
| BR-7 | A project invitation grants Member; an existing direct grant is returned unchanged; new and existing addresses get identical responses; `201` when a link was minted, else `200` | contract, spec AC5 |
| BR-8 | Joining a company (invitation or SSO) gives no project | spec AC14 |
| BR-9 | A token's reach = owner's keys on the project ∩ its role's keys ∩ its own project | spec `## Architecture` |
| BR-10 | With "no approving your own work" on, whoever submitted a review may not approve it | spec AC16; `#assumption` OQ4 |
| BR-11 | A CI credential's secret is returned once; revoking again is `204` and keeps the first revocation time; a token of another project or another role is `404` | spec AC13, contract |

### Calculations

| # | Figure | Formula | Worked example |
|---|---|---|---|
| C-1 | A token's reach | owner keys ∩ role keys | Manager's assistant: 11 ∩ 6 = 6. Manager's CI credential: 11 ∩ 4 = 4; owner now Member: 6 ∩ 4 = 4; owner off the project: 0 ∩ 4 = 0 |
| C-2 | Managers left after a change | direct person Managers who are still company members, minus the one changed | 2 − 1 = 1 allowed; 1 − 1 = 0 refused |

## 4. Restrictions

| # | Action | Rule | On violation |
|---|---|---|---|
| V-1 | Manager-only action by a Member | refused, control not offered | `403`, nothing changed |
| V-2 | Any action on a project the caller is not on | invisible | `404` |
| V-3 | Change a grant's role | `roleId` is Manager or Member; the grant is a project grant | `400` on `roleId` |

## 5. Journeys and states

| # | Actor · goal | Business outcome | Source |
|---|---|---|---|
| J1 | Manager adds a person and makes them Manager | that person can run the project | spec `### Journeys` |
| J2 | Manager invites a new person by email | the person is a Member of this project only | spec |
| J3 | Manager demotes the only Manager | refused; the project keeps its Manager | spec |
| J4 | Manager creates and revokes a CI credential | a pipeline can post, then cannot | spec |
| J5 | Company Admin creates a project | it has a Manager from the start | spec |
| J-6 | Member does project work | work recorded, nothing Manager-only offered | AC1, AC2 |
| J-7 | Company Admin makes a person or team Member on every project | they work on every project, old and new | AC9 |
| J-8 | Company Admin offboards a sole Manager | the project says it has none until one is named | AC7 |
| J-9 | A pipeline posts results and opens an issue | the failure is tracked | AC12, AC13 |
| J-10 | A person works through their assistant | Member work done, nothing more | AC11 |
| J-11 | Member checks who is on the project and who manages it | the list, read-only | AC17 |

**Grant states**: none → Member ⇄ Manager → none. **Illegal**: the last Manager → Member or none (company removal excepted); a team or company-wide grant → Manager.
**CI credential states**: live → revoked, or live → expired. Neither comes back.

## 6. Data dictionary

| Field | Required | Range / format | On violation |
|---|---|---|---|
| Invitation email | yes | email, ≤ 320 characters | `400` on `email` |
| Invitation display name | yes | 1–200 characters | `400` on `displayName` |
| CI credential name | yes | 1–100 characters; not the name of another live token in the company | `400` on `name` |
| CI credential expiry | no | in the future; absent means never | `400` on `expiresAt` |
| `firstManagerId` | no | active or invited member of this company | `400` on `firstManagerId` |
| `roleId` on change | yes | Manager or Member | `400` on `roleId` |

## 7. Observable implementation notes

- A change of role, grant, team membership or company membership takes effect on the next request.
- Refusals are `application/problem+json`. A refused caller gets `403` before the body is judged.
- With no mail relay the activation link is shown on screen.
- A project's review of cases, suites and plans is **off by default** (`#observed` `openapi.yaml`, `ReviewPolicySettings`).

## 8. Connections

**Built from:** docs and code at `ee5de7f8` (thin): `docs/business-model/` has no `events.md`, `shared-data.md`, `invariants.md` or `interaction-map.md`. Ids `T`, `S`, `I` are local to this basis.

| Id | Connection | Effect to test | Band |
|---|---|---|---|
| T1 | Company removal → grants become inert | Manager count, People list, banner, their CI credentials and assistant | P1 |
| T2 | Demotion or removal of a credential's owner | the CI credential and assistant re-capped at once | P1 |
| T3 | Leaving a team that holds a grant | access goes on the next request, unless another grant remains | P2 |
| T4 | Company-wide grant removed | access goes on projects with no direct grant | P2 |
| T5 | Demotion running while the other Manager is removed from the company | the removal does not wait on the last-Manager rule | P1, open (Q-3) |
| S1 | `role_assignment` rows, written by grant, invite, project create, company removal | one direct grant per grantee; concurrent writers | P1 |
| S2 | The review policy, written by settings, read by approval | self-approval refusal depends on review being on | P1, open (Q-2) |
| I1 | A project has at least one Manager | threatened by demote, remove, race, company removal | P1 |
| I2 | No credential exceeds its owner | threatened by demotion, removal, expiry | P1 |
| I3 | A company's data is invisible to another | the new endpoints | P1 |

**KB candidates**: T1–T5 and I1–I2 are not in `docs/business-model/`; DEC-001 and AREA-001 still describe the four retired roles.

## 9. Conditions and risk

| Band | Criteria |
|---|---|
| P1 | AC1–AC14, AC16, AC17 (access, money of a leaked credential, a project nobody can run) |
| P2 | AC15's role list and screens (a retired name shows an unswept site) |

## Open questions and flags

| # | Item | Default the suite follows |
|---|---|---|
| Q-1 | ⚠️ **Conflict.** AC12 confines a CI credential's new cases to "the quarantine folder". The product has no quarantine folder (suites are flat) and no rule enforces it: `CaseCreateService.cs:21-23` `#observed` says so, and the create path checks `case:create` only. Plan §2 calls it "unchanged". No task builds it. Which suite, if any, is the quarantine folder, and who enforces the rule? | AC12 as written; the two cases are blocked or fail |
| Q-2 | ⚠️ **Conflict.** AC16 says a Member cannot approve their own work with the switch on (the default). The refusal applies only to an **open review** (`ReviewService.cs:95-113` `#observed`), and review is off by default, so under default settings nothing refuses. Is that intended? | Cases turn review on; the default-settings case waits for the answer |
| Q-3 | ❓ One Manager is demoted while the other is being removed from the company. May the project end with none? | none; the case records what happens |
| OQ1 | Who reads a project's grants (plan D17) | anyone on the project `#assumption` |
| OQ2 | Is a removed member's kept grant counted or listed | neither `#assumption` |
| OQ3 | A Manager acting on their own grant while another Manager exists | not tested (plan D18) |
| OQ4 | AC16 says "authored", the rule refuses the submitter | one person is both |
| OQ5 | A removed person who returns gets old grants back | not tested |
| OQ6 | Does an invited or deactivated person count as Manager | invited counts `#assumption`; deactivated not tested |
