# Test basis — The three-column board (037)

**Requirement version:** spec `docs/specs/2026-12-20-three-column-board-design.md` (2026-12-20, sha256 f0d3e629a662); plan `docs/plans/037-three-column-board.md` §2, D1–D15; test plan `docs/test-plans/037-three-column-board.md` plan version 1 (sha256 b3047338de90); contract as C1 and B1 left it (commit `60c4ad44`). Suite: `docs/test-cases/037-three-column-board.md`.
**Input shape:** a feature spec with its test plan. Written before the behaviour: block, unblock, `stackId` on a move, `statusId` on create and the `blocked` filter answer `501` today. Nothing here is `#observed`; every figure is computed from the spec's seed tables, the plan's release-effect table and the test plan's literals.

## 1. Journeys (spec `## Experience`)

| ID | Goal | Actor | Cases |
|---|---|---|---|
| J1 | Put merged work in its stack's release (drag, menu, keyboard; a refusal) | Member | 001–003 |
| J2 | Put an untagged card in a release when several stacks exist (dialog, without a release, cancel) | Member | 004–006 |
| J3 | Block a card, unblock it; see it in filters and My work | Member | 007, 008 |
| J4 | Refine a rough story until it is ready | Member | 009 |
| J-5 | One story from New to a release in a one-stack project | Member | 010 |
| J-6 | Change names and columns without breaking the groups | Manager | 011 |
| J-7 | Move and block from the CLI as an assistant | Assistant | 012 |

## 2. Rules and calculations

| ID | Rule | Risk | AC |
|---|---|---|---|
| BR-1 | Seed: six statuses with roles, 30 moves, two boards (kinds, columns, claims), type flags | P1 | AC1 |
| BR-2 | Upgrade map: New→New, Refining→Refining, Ready to develop→To do, In progress and Rework→Working, In review→In review, Ready for test, In test, Ready to deploy and Done→Done (no release), Blocked→Working with the mark; per company under RLS | P1 | AC2 |
| BR-3 | Start status: epic and story → first status by position (New); task, bug, spike, sub-task → the `TO_DO`-role status; `statusId` wins; a DONE-kind status → `422 status-not-allowed`; found by role/position, not name | P1 | AC3 |
| BR-4 | Listing by board kind: `BUILDING` no epics; `REFINEMENT` types flagged `needs_refinement` | P1 | AC4 |
| BR-5 | A move takes the column's default status; a claimed status is kept; the workflow still refuses | P1 | AC5 |
| BR-6 | Release effect (plan §2): the decision table D-1 below | P1 | AC6, AC8, AC9 |
| BR-7 | `stackId`: used only for an unstacked issue and a `DONE`-role column; other stack → `422 release-wrong-stack`; archived → `422 stack-archived` | P1 | AC7 |
| BR-8 | No stack into In release: one active stack and not an epic → take it; none or several → done without a release (a person is asked, an assistant or the API is not) | P1 | AC8 |
| BR-9 | Done window: a DONE-kind card is listed when in an open release, or in no release and entered ≤ 14 days ago; cut and closed releases' cards are not listed | P1 | AC9 |
| BR-10 | Include moves the status first (same rules and guard); exclude moves to the `WORKING` role; both only while the release is open | P1 | AC10 |
| BR-11 | Review-to-close binds the assignee on board move, transition, include and assistants | P1 | AC11 |
| BR-12 | Blocked: reason 1–500; re-block replaces; unblock of an unblocked issue is a no-op; DONE-kind refused; entering any DONE-kind status clears; other moves keep | P1 | AC12 |
| BR-13 | An assistant, the CLI and the MCP server act under the owner's rules | P1 | AC13 |
| BR-14 | Card face: fields, conditional parts, removed parts | P2 | AC14 |
| BR-15 | Manager config: rename keeps id and role; a role status is not removable; roles not editable; the DONE-claiming column shows the groups whatever its name | P1 | AC15 |

**D-1 — release effect (decision table).** Rows are the cases' row ids.

| Row | Direction | Issue has a stack | Active stacks | Release of the issue | Epic | Effect |
|---|---|---|---|---|---|---|
| A1 | to `DONE` | yes (Backend) | 2 | none | no | target then include in Backend's open release |
| A2 | to `DONE` | yes (Main) | 1 | none | no | same, Main's open release |
| A3 | to `DONE` | yes | 2 | targeting open | no | include in that release |
| A4 | to `DONE` | yes | 2 | cut | no | nothing |
| A5 | to `DONE` | yes | 2 | closed | no | nothing |
| A6 | to `DONE` | yes, stack archived | 1 | none | no | nothing (OQ14) |
| B1 | to `DONE` | no | 1 | none | no | set the stack, include |
| B2 | to `DONE` | no | 0 | none | no | nothing |
| B3 | to `DONE` | no | 2 | none | no | nothing |
| B4–B6 | to `DONE` | no | 1, 0, 2 | none | yes | nothing, not refused |
| C1–C3 | from `DONE` to To do / Working / In review | yes | 2 | open (in) | no | clear `release_included_at`, keep target |
| C4 | from `DONE` to Working | yes | 2 | cut | no | nothing (stays in) |
| C5 | from `DONE` to Working | yes | 2 | closed | no | nothing (stays in) |
| C6 | from `DONE` to Working | no | any | none | no | nothing |
| W | to or from a DONE-kind status with no role | any | any | any | no | nothing in; out clears the stamp |

## 3. Calculations

| ID | Figure | Formula | AC |
|---|---|---|---|
| C-1 | Done window | listed ⇔ whole days since `status_entered_at` ≤ 14 (13 and 14 listed, 15 not; OQ7) | AC9 |
| C-2 | Reason length | accepted ⇔ 1 ≤ length ≤ 500 | AC12 |
| C-3 | Upgrade counts | 11 issues per project × 2 projects = 22 before and after; Done 4 + 4, Working 3 + 3 | AC2 |
| C-4 | Group counts | a group's heading count = the cards under it | AC7 |

## 4. States

- Issue × release: none → targeting → in (open); in → targeting (move out, open); in (cut, closed) frozen.
- Issue × Blocked: not blocked ⇄ blocked; blocked → not blocked on any DONE-kind entry; block refused on DONE-kind.
- Status role: set, renamable, not removable, not editable.

## 5. Data dictionary

| Field | Type / limit | Valid | Invalid |
|---|---|---|---|
| `BlockInput.reason` | string | 1–500 characters | 0, 501 |
| `CardMoveInput.toColumnId` | uuid, required | a column of the board | missing |
| `CardMoveInput.stackId` | uuid, optional | active stack of the project (unstacked issue, Done column) | other stack, archived, unknown/foreign (OQ8), column not Done (OQ9) |
| `IssueInput.statusId` | uuid, optional | TO_DO, WORKING, IN_REVIEW, NOT_STARTED status of the project | DONE-kind; another project's (OQ10) |
| `blocked` filter | boolean | `true`, `false`, absent | — |
| `Board.kind` | `BUILDING` \| `REFINEMENT` | read-only | — |

## 6. Numbered conditions and risk (carried onto every case)

P1: BR-1–BR-13 and BR-15 (card ↔ release agreement, upgrade, frozen releases, retag-on-drop, guard on every path, Blocked, assistant parity, role statuses). P2: BR-14, the Done window's secondary reads, config reads. P3: every `#assumption` that the case is (OQ6, OQ8, OQ9, OQ10, OQ11, OQ12, OQ13, OQ14, OQ15, OQ3, OQ4).

## 7. Connections (§8) — docs only, thin

No `docs/business-model/` area covers tracker issues, boards or releases; rows are from the spec and the test plan.

| # | Trigger → chain | Shared data and its other writers/readers | Risk | Case type |
|---|---|---|---|---|
| X-1 | Board move, transition, include, exclude, CLI, MCP → `TransitionService` → release membership | `issue.status_id`, `release_id`, `release_included_at` (036 include/exclude write the same; burn-up and readiness read) | P1 | interaction, data |
| X-2 | Entering a DONE-kind status → clears the Blocked mark | `blocked_at`, `blocked_reason`, `blocked_by` (block/unblock write; board filter, issue list, My work read) | P1 | interaction |
| X-3 | Block / move → history entry and `IssuesChanged` outbox event → `issue_fact` | history, outbox, `issue_fact` status snapshot and stamp (projection) | P2 | data |
| X-4 | Review-to-close policy (project setting) → every status mover | `close guard` setting (Settings writes; mover reads) | P1 | interaction |
| X-5 | Include/exclude from the issue or release page → mover → board cards query invalidated | board query cache (FE) | P1 | interaction |
| X-6 | F3 stack archive/unarchive → `openReleases` and the groups | stack, release rows (036 writes; board reads) | P1 | interaction |
| X-7 | Release cut (F8, seeded by SQL) → cards leave the board | `release.status`, `cut_at` | P1 | state |
| X-8 | My work Blocked tile ← card `blocked` | board cards read | P1 | interaction |
| X-9 | Two writers on one card (two moves; two blocks) | `issue` row | P1 | concurrency |
| X-10 | Manager edits workflow/columns → groups, start status, role immutability | `issue_status.role`, board columns | P1 | interaction |
| X-11 | Upgrade (V22) → every status, board, `issue_fact` row of every company | all of the above, under forced RLS | P1 | data |

KB candidates for `business-analyst`: tracker issue lifecycle, the status–release agreement (X-1), Blocked as a mark (X-2), the board's listing rule (BR-9).

## 8. Open questions (Q-1…Q-12)

See the suite's *Questions for the author*; the test plan's OQ1–OQ22 stand as its §12 states them, and a case that rests on one names it.
