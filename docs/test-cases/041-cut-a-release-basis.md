# Test Basis — Cut a release (041)

**Sources**: `docs/specs/2026-12-20-cut-a-release-design.md` (spec, sha256 `4262cc4ab1ba`); `docs/plans/041-cut-a-release.md`
§2, D1–D14; `docs/test-plans/041-cut-a-release.md` v1; `docs/specs/openapi.yaml` (C1's five operations); code at
`562a0ff2` where tagged `#observed`.
**Scope**: the cut, holding back, the cut release's page, area owners and parts, the limit, CLI and MCP. Out:
verdicts and closing (F10), the dependency warning (F9), run packs (F11), a notification at the cut.
**Analyzed**: 2026-12-22 · **Status**: draft — Q-1…Q-12 below wait for the spec owner.

## 1. Summary

A Manager cuts a stack's open release: its list is fixed, the next release opens in the same step, and testers
get one page grouped by audience and area, each area with an owner, large areas split into parts. A cut is not
undone.

## 2. Actors

| Actor | Can here |
|---|---|
| Manager, Company Admin, Instance Admin | preview and cut (`release:cut`); set the limit (`project:settings`); all a Member does |
| Member | read contents, set owners and part names, move issues between parts (`project:contribute`) |
| A person's assistant | as a Member; never cuts, never reads the preview |
| CI credential | none of the five operations |
| No grant on the project · another company | `404` |

## 3. Business rules

Risk: **H** = money-free but irreversible, data or authorization, likely (new code, silent spec); **M** = the rest.

| # | Rule | Risk | Source |
|---|---|---|---|
| BR-1 | A cut makes the release `CUT` with who and when, and makes one new `OPEN` release for the stack at once | H | AC1, plan §2 |
| BR-2 | It goes in this order: not open → list changed or unshown key held → nothing left → version taken | M | plan §2 steps 1–4 |
| BR-3 | What testing gets = non-epic issues **in** the release whose parent is not in it too; a story's tasks in it are listed under it | H | spec "Data flow", D14 |
| BR-4 | Issues only targeting move to the next release, still targeting | H | spec "Data flow" 3, AC2 |
| BR-5 | A held-back issue, and its tasks in the release, move to the next release, still in it | H | AC3 |
| BR-6 | Confirming is refused when the set of issues changed; a title edit does not | H | AC6 |
| BR-7 | Nothing left to test → no cut | H | AC7 |
| BR-8 | A cut list never changes: nothing joins, leaves or is deleted | H | AC8 |
| BR-9 | No missing area, audience, confirmation or sorting blocks a cut | M | AC5 |
| BR-10 | Waiting = merged issues with a waiting mark, of this stack or of none | M | AC4 |
| BR-11 | An area with more issues than the limit (default 9, 1–100, or none) is split; one story's or epic's issues stay together where they fit | H | AC12, plan §2 |
| BR-12 | An area and part start with the owner of the same area and part in the stack's latest earlier cut or closed release, if still on the project | M | AC11, plan §2 step 7 |
| BR-13 | The next version is proposed (minor + 1, later segments 0; a taken one is bumped again) and editable; no date unless typed | M | AC1, "Defaults taken", `NextVersion.cs` `#observed` |
| BR-14 | Parts are fixed at the cut; a later limit changes nothing already cut | H | AC13 |
| BR-15 | A corrected area or audience moves the issue on the page; the list is the same | M | AC14 |
| BR-16 | An earlier release still in testing does not stop the next cut; the confirmation names it | M | AC18 |
| BR-17 | Every issue's history says what happened to it; the audit trail records the cut with the person | M | AC16 |

### Calculations

| # | Figure | Formula / order | Worked example | Source |
|---|---|---|---|---|
| C-1 | Parts of an area | only issues that stay; order by audience (none last), parent number (none last), number. ≤ limit: one part. Else runs of same audience and parent (no parent = run of one): into the current part if it fits; else a new part if it fits an empty one; else fill the current and continue | limit 9, runs 4 and 11 → 9, 6 | plan §2 |
| C-2 | The part an issue reads as | its stored part while its area is the one it had and that area+part exists; else the area's lowest part; else 1 | — | plan §2 |
| C-3 | Preview counts | total; per audience; per audience+area; `targetingCount` = counted issues only targeting | 7 = 4 + 1 + 2 | AC2 |
| C-4 | Next version | BR-13 | `2.4.0` → `2.5.0`; with `2.5.0` taken → `2.6.0` | `NextVersion.cs` `#observed` |

## 4. Validations and restrictions

| # | Action | Rule | On violation | Source |
|---|---|---|---|---|
| V-1 | preview, cut | `release:cut` | `403` | error table |
| V-2 | preview, cut | release `OPEN` | `422 release-not-open` | error table |
| V-3 | cut | `seenKeys` = the set now | `409 release-changed` | error table |
| V-4 | cut | `holdBack` ⊆ `seenKeys` | `400` | error table |
| V-5 | cut | something left | `422 release-empty` | error table |
| V-6 | cut | next version free in the stack, any case | `409 release-version-taken` | error table, contract |
| V-7 | delete an issue of a cut/closed release | refused | `422 release-frozen` | error table |
| V-8 | change stack, release, or type to epic | refused | `422 release-frozen` | error table |
| V-9 | set owner/name, move part | release `CUT` | open `422 release-not-cut`; closed `422 release-frozen` | error table |
| V-10 | `ownerId` | a person with `project:contribute` | `400` | error table |
| V-11 | `part` | ≤ the area's highest + 1; for set-area, a part or an area with issues | `400` | contract |
| V-12 | move-part | an issue for testing of this release | task under its story `422 not-a-release-issue`; no such key `404` | error table, contract |
| V-13 | any | release of the caller's company and project | `404` | AC17 |

## 5. Journeys, states

| # | Actor · goal | Path | Business outcome, where it shows | Source |
|---|---|---|---|---|
| J1 | Manager · send a release to testing | board or release page → Cut → cut page → Cut release | cut release page, a new open release, history, audit | spec J1 |
| J2 | Tester · find my work | Releases → cut release → Mine | only my areas, in the address | spec J2 |
| J3 | Member · take an area | cut release → owner control → Me | owner shown, carried to the next cut | spec J3, AC11 |
| J4 | Manager · set how large a part may be | Settings → Stacks | the next cut splits by it | spec U4, AC13 |
| J5 | Person at a command line · cut, or read and arrange, a release | `tcms release …`, MCP | same result as the page | AC15, `#assumption` as one journey |

**States**: `OPEN → CUT` (the cut) `→ CLOSED` (F10, by SQL until then). No `CUT → OPEN`.
**Illegal**: cut or preview a `CUT`/`CLOSED` release; owners or parts on `OPEN` or `CLOSED`.

## 6. Data dictionary

| Field | Type | Required | Range | On violation |
|---|---|---|---|---|
| `seenKeys`, `holdBack` | key list | yes (D13) | `holdBack` may be empty | `400` |
| `nextVersion` | string | yes, nullable | 1–40; null = proposed | `400` |
| `nextTargetDate` | date | yes, nullable | — | `400` |
| `name` (part) | string | yes, nullable | 1–60; null clears | `400` |
| `ownerId`, `areaId` | uuid | yes, nullable | null = nobody / No area | `400` |
| `part` | integer | yes | ≥ 1 | `400` |
| `releaseAreaLimit` | integer | optional in update | 1–100; null = never split; absent keeps | `400` |

## 7. Observable implementation notes

- One transaction; a merge or include arriving during it waits and lands in the new release.
- The page reads issues live; counts, filters and search happen in the browser over one response.
- A project with no settings row reads limit 9.
- Sorting treats an issue of a cut or closed release as frozen (`Sorting/SortingService.cs:72`–`:75` `#observed`).
- Delete is refused while an issue has children (`Issues/IssueWriteService.cs:121` `#observed`).

## 8. Connections

**Built from:** docs and code at `562a0ff2` (thin: `docs/business-model/` has no release area). Ids are local.

### Triggers and chains

| Trigger | Reaction (owner) | Effects | Next | Mode | On failure | Source |
|---|---|---|---|---|---|---|
| T1 cut (Tracker) | R1 freeze and open | release `CUT`, new `OPEN` | R2, R3 | same transaction | nothing changes | plan §2 |
| | R2 history, audit | per issue, `release.cut` | — | same transaction | nothing changes | AC16 |
| | R3 `tracker.issues_changed` (Reporting) | burn-up facts move with the issues | — | after commit | `?` (outbox retry) | spec "Data flow" 4 |
| T2 merged delivering pull request (Integration) | R4 issue → Done | into the stack's `OPEN` release | — | after commit | waiting mark | 038, AC8 |
| T3 Classification: retire an area | R5 issues read "No area" | owner no longer shown | — | read-time | — | error table |
| T4 project access removed (Identity) | R6 owner stays named; not carried at the next cut | | | read-time / at cut | — | error table, plan §2 |

### States this feature relies on

| Entity · state | Other owners' triggers legal here | `—` / `?` cells | Source |
|---|---|---|---|
| issue in a `CUT` release | edit title/area/audience/summary, status moves, comment | delete, stack, release, epic: `—`; **change parent: `?`** (Q-2) | error table |
| release `OPEN` while being cut | include, target, merge (wait); **delete, Move out: `?`** (Q-1); **stack archive: `?`** (Q-9) | | plan §2 |
| issue waiting to be sorted, then cut | sorting take/apply: skipped `frozen` | the mark never yields a value (Q-8) | `#observed` |

### Shared data

| Field / entity | Other writers | Other readers | Source |
|---|---|---|---|
| S1 `issue.release_id`, `release_included_at` | include, exclude, board move, merge | readiness, burn-up, release list, roadmap | 036–038 |
| S2 issue area, audience, summary | people, sorting | the cut release page | 040, AC14 |
| S3 `project_settings` | settings screens (Review, General) | the cut | D13, plan FE1 |

### Invariants

| INV | Statement | Threatened by | Enforced? | Source |
|---|---|---|---|---|
| I1 | A stack has exactly one open release | T1, two cuts at once | yes (unique index, row lock) | plan §2 |
| I2 | A cut list does not change | T2, include: yes (lock) · delete, Move out during a cut: `?` | part `?` | AC8, plan §2 |
| I3 | Every issue for testing is in exactly one part | T1 split, move, correction | yes (C-2) | AC12 |

### Known interactions

| CONF | Pair | Boundary | Status |
|---|---|---|---|
| — | None recorded in the KB | — | — |

### KB candidates

Releases, the cut, release areas and parts have no `docs/business-model/` area; rows T1, I1, I2 are candidates for
`business-analyst` (DOC1 writes the release guide).

## Open questions & flags

| Id | Question | Designed against |
|---|---|---|
| Q-1 | AC8 says no issue leaves or is deleted, but plan §2 locks only writes that put in or target. What happens to a delete or **Move out** sent while the cut's transaction is open? | open question (TC-CUT-057) |
| Q-2 | Re-parenting an issue of a cut release (nest one listed issue under another, or lift a task out) changes the rows testers see. Allowed? | open question (TC-CUT-042) |
| Q-3 | `targetingCount`: does a task only targeting, under a story that is in, count? It moves either way | `#assumption`: no (036's counted set over the whole release) |
| Q-4 | Footer "k move to the next release": targeting only, or targeting plus held back? | `#assumption`: targeting only (AC2) |
| Q-5 | After a middle part empties (numbers are not renumbered): what does "part n of m" read for parts 1 and 3, and may an issue be moved to the emptied number? | open question (TC-CUT-047) |
| Q-6 | Does search match a task listed under its story? Do the group counts follow the filters? | open question (TC-CUT-006) |
| Q-7 | AC15: a Manager can mint no token that holds `release:cut`; only a Company Admin can (test plan OQ4) | token minted by Cora |
| Q-8 | An issue waiting to be sorted at the cut is never sorted afterwards (frozen). Should the warning say so? | it stays unsorted |
| Q-9 | A stack archived while it is cut (test plan OQ5) | deferred: no hold point stated; no case |
| Q-10 | No history action is named for a targeting issue that moves on (test plan OQ3) | any new entry that is not `issue.release_cut` |
| Q-11 | A part's name: carried to the next cut with the owner, or not? | `#assumption`: not (only the owner is named) |
| Q-12 | Does "will split into n parts" on the cut page follow the **Hold back** ticks? | `#assumption`: yes |
