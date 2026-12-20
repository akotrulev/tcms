# The three-column board Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F4

Written in a queued session with no direction question asked: review `## Defaults taken` and
`## Engineering calls`. Code cited here is on `master` (the .NET backend, `backend/src/Tcms.<Module>/`).

## Goal

A team follows all building work on one board: **To do**, **In progress** (split into **Working** and
**In review**) and **In release**, where each stack's open release lists its issues. Rough epics and
stories are refined on a second board until they are ready to build. Six statuses replace eleven, two
seeded boards replace three, and "Blocked" becomes a mark on a card.

In: the two seeded boards and their workflow; the card's face; moving a card by hand, by keyboard and
by an assistant; Blocked; what a Manager may still change. Out: a pull request moving a card (F5), the
cut button (F8), the dependency mark (F9), proposals on the refinement board (F13).

## Architecture

The board keeps its parts — boards, columns, columns claiming statuses, one operation that moves a
status. Three things are added:

1. **A status can hold a role** (`TO_DO`, `WORKING`, `IN_REVIEW`, `DONE`), one status per role per
   project. Automation finds the status by role, so a Manager renames freely.
2. **The status mover keeps the release in step.** Entering the `DONE`-role status puts the issue in
   its stack's open release; leaving it takes it out. F3's include and exclude go through the same
   mover, so the card and the release cannot disagree.
3. **A board has a kind** (`BUILDING`, `REFINEMENT`) that decides which issue levels it lists.

Approaches passed over:

- *In release as a column read from release membership whatever the status* — two sources of truth; a
  card could be Working and In release at once.
- *Release membership derived from the Done status* — undoes F3's `release_included_at`, and Done work
  with no stack (a spike) would have nowhere to be.

## Components

| Unit | Does | Depends on |
|---|---|---|
| `Workflow/TransitionService` | The only status mover. Applies the release effect, clears Blocked on Done | stacks, releases (F3) |
| `Issues` block/unblock | Sets and clears the Blocked mark, records history | `issue:write` |
| `Releases` include/exclude (F3) | Call the mover, then stamp or clear `release_included_at` | `TransitionService` |
| `Boards/BoardCardService` | Lists a board's cards: levels by board kind, the Done window, the open releases | stacks, releases |
| `Boards/BoardMoveService` | A drop on a column or a stack group | `TransitionService` |
| `Workflow/WorkflowService` | A status with a role can be renamed, not removed | — |
| Seed function, `DemoBoardSeeder` | Six statuses, two boards | — |
| `features/board/**` | The grouped headers, the In release groups, the card face, the two dialogs | the contract |
| `packages/cli`, `packages/mcp` | Block, unblock, stack on a column move, blocked in lists | the contract |

## Data flow

1. A Member drags a card to **Working**: `POST /boards/{boardId}/cards/{key}/move {columnId}` → the
   column's default status → `TransitionService.MoveAsync` → history, outbox, board refetch.
2. A Member drops a card on **In release — Backend 1.1.0**: the same call with `stackId` (only when
   the issue has no stack) → the mover reaches the `DONE`-role status → sets the stack if none →
   targets the stack's open release and stamps `release_included_at` → projection stamps `issue_fact`.
3. **Add to release** on a release or issue page: `POST /issues/{key}/release/include` → the mover
   (when the status is not already the `DONE` role) → stamp.
4. A card is moved from In release back to **Working**: the mover clears `release_included_at` while
   the release is open. The target stays.
5. F8 cuts the release: its included issues stop being listed on the board; the release view owns them.

## Error handling

| What happens | Answer |
|---|---|
| Move into Done while review-to-close binds the mover | today's close-guard refusal, on every path, include too; nothing changes |
| Move not allowed by the Manager's workflow | today's transition refusal, include too |
| Drop with a `stackId` different from the issue's stack | `422 release-wrong-stack` |
| `stackId` archived | `422 stack-archived` |
| Block an issue whose status kind is DONE | `422 issue-done` |
| Block with no reason, or over 500 characters | `400` |
| Create an issue in a DONE-kind status | `422 status-not-allowed` |
| Remove a status that holds a role | `422 status-has-role` |
| Two people move one card at once | today's concurrency behaviour; the last write wins and the board refetches |

The UI says each refusal in place and returns the card to its column (today's behaviour).

## Testing

API acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/Board/` cover every endpoint
in `## API surface` and each criterion below with a server-visible outcome; unit tests cover the mover's
release effect and the board's card selection; Vitest covers the board screens, cards and dialogs;
`packages` tests cover the CLI and MCP verbs.

## Acceptance criteria

- **AC1** — A new project has two boards: **Board** (To do, Working, In review, In release), listed
  first, with Working and In review under one **In progress** heading, and **Refinement** (New,
  Refining, Ready). There is no PM, Dev or QA board and no Ready to develop, Ready for test, In test,
  Ready to deploy, Rework or Blocked status.
- **AC2** — An existing project's issues survive the upgrade: each is in New or Refining if it was
  there, otherwise in To do, Working, In review or Done according to what it was; an issue that was
  Blocked is in Working and carries the Blocked mark.
- **AC3** — A new epic or story starts in New; a new task, bug, spike or sub-task starts in To do. The
  **+** on a column creates in that column. No issue can be created as done.
- **AC4** — The Refinement board lists only epics and stories; the building board lists no epics.
- **AC5** — A Member moves a card between To do, Working, In review and In release by dragging, by
  keyboard and from the card's **Move to** menu.
- **AC6** — Moving a card whose issue has a stack into In release puts it in that stack's open release,
  shown under the stack's name and version; moving it out takes it out of the release and leaves it in
  the column chosen.
- **AC7** — In release shows one group per active stack's open release, an empty one included. A card
  with no stack dropped on a group takes that stack; a card with another stack goes to its own group
  and the person is told where it went.
- **AC8** — An issue with no stack moved into In release takes the project's stack when it has one
  active stack. With several, a person on the board is asked for a stack or **Done without a release**,
  and a move by an assistant or the API that names none is done without a release and says so. With no
  active stack it is done without a release.
- **AC9** — Done issues in no release show under **No release** for 14 days. Issues in a cut or closed
  release are not on the board. An issue in a cut release moved back to Working stays in that release.
- **AC10** — Adding an issue to the release (from the issue or the release page) moves its card to In
  release; taking it out moves its card to Working.
- **AC11** — With review-to-close on, the assignee cannot move their own issue into In release by any
  path.
- **AC12** — A Member marks a card Blocked with a reason: it stays in its column with the mark and the
  reason. Unblocking removes the mark, and so does moving into In release. The issue's history records
  each change, the board and the issue list filter to blocked, and My work's Blocked tile counts them.
- **AC13** — An assistant moves a card by status or column name, naming a stack for In release, and
  blocks and unblocks, under the same rules and permissions as its owner.
- **AC14** — A card shows type, key, title, priority when critical or high, assignee, stack (when the
  project has two or more), target release while only targeting, epic, labels, sub-task progress, due
  or overdue, AI eligibility and the Blocked mark. It shows no estimate and no test results.
- **AC15** — A Manager renames, adds, removes and reorders columns and sets work-in-progress limits and
  swimlanes. The statuses To do, Working, In review and Done can be renamed but not removed, and the
  column that claims Done shows the release groups whatever it is called.

## Data model

### Builds on

| Entity | Owner | Defined in | This feature |
|---|---|---|---|
| Issue, Status, Issue type | Work · `Tcms.Tracker` | `backend/db/migrations/V3__tracker_core.sql`, `V13__…` | adds the Blocked mark, a status role, a type flag |
| Board, column, claim | Work · `Tcms.Tracker` | `V5__tracker_board.sql` | adds a board kind |
| Stack, Release, `release_included_at` | Releases · `Tcms.Tracker` | `docs/specs/2026-12-20-stacks-and-open-releases-design.md` | read, and written by the mover |

### Conventions

Inherited: `company_id` first on every unique index, forced RLS, one seed function replaced whole.
Nothing new.

### Entities

No new entity.

### Tables

`issue_status` (changed)

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `role` | text | yes | — | `CHECK (role IN ('TO_DO','WORKING','IN_REVIEW','DONE'))`; unique `(company_id, project_id, role) WHERE role IS NOT NULL` |
| `blocking` | — | — | — | **dropped**, with its partial unique index |

`issue` (changed)

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `blocked_at` | timestamptz | yes | — | null = not blocked |
| `blocked_reason` | text | yes | — | `CHECK ((blocked_at IS NULL) = (blocked_reason IS NULL))`; 1–500 characters |
| `blocked_by` | uuid | yes | — | who marked it |
| `blocked_from_status_id` | — | — | — | **dropped** |

`issue_type` (changed): `needs_refinement boolean NOT NULL DEFAULT false` — the type starts on the
refinement board.

`board` (changed): `kind text NOT NULL DEFAULT 'BUILDING' CHECK (kind IN ('BUILDING','REFINEMENT'))`.

No new index: blocked and Done-window reads are within one project's issues, already indexed.

### Reference and seed data

Statuses (position, name, kind, role): 0 New NOT_STARTED; 1 Refining NOT_STARTED; 2 To do NOT_STARTED
`TO_DO`; 3 Working IN_PROGRESS `WORKING`; 4 In review IN_PROGRESS `IN_REVIEW`; 5 Done DONE `DONE`.

Transitions: every move between two different statuses (30).

Types: `needs_refinement` true for Epic and Story.

Boards, swimlanes `NONE`, no limits:

| Board | Kind | Position | Columns (status) |
|---|---|---|---|
| Board | BUILDING | 0 | To do (To do) · Working (Working) · In review (In review) · In release (Done) |
| Refinement | REFINEMENT | 1 | New (New) · Refining (Refining) · Ready (To do) |

### Diagrams

```
New → Refining → To do → Working ⇄ In review → Done (In release)
                   └─────── any status to any other, unless a Manager removes the move ──────┘
```

### Ownership

Work owns statuses, boards and the Blocked mark. Releases owns membership; the mover writes it through
the Releases module's own operation, not by setting the column from a second place.

### Migrations

After plan 036's `V19`/`V20`:

- **`V21` schema** — the new columns and constraints only. Additive: nothing is dropped, so the code
  builds against it before the behaviour changes.
- **`V22` seed and data** — `tcms_seed_project_defaults` restated (`CREATE OR REPLACE`) from its `V19`
  body with the six statuses, two boards and the type flag. Then, per company under
  `app.current_company` (the loop `V13` and `V15` use; forced RLS makes an unscoped update touch
  nothing): reuse a project's same-named status (New, Refining, In review, Done) and add To do and
  Working; move issues (In progress, Rework → Working; Ready to develop → To do; Ready for test, In
  test, Ready to deploy → Done, without a release; any other status by kind); issues in the blocking
  status go to Working with `blocked_at = status_entered_at` and the reason `Blocked before the
  upgrade`; update `issue_fact`'s status snapshot; flag Epic and Story types; delete the other
  statuses and every board; seed the two boards. Last, drop `blocking` and `blocked_from_status_id`.

### Open questions

None.

### Routed to data-architect

None: additive columns and a data rewrite on instances that may be rebuilt (system plan D5).

## Experience

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Work views strip with board picker (`?board=`) | `frontend/src/features/tracker/WorkTablePage.tsx` | lists Board first, then Refinement |
| Board view, drag and keyboard move, **Move to** menu | `frontend/src/features/board/ProjectBoardView.tsx`, `MoveToMenu.tsx` | changed |
| Stack and release fields on an issue, include and exclude | F3 spec `## Experience` | unchanged screens, new effect on the card |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member | see what is to do, in progress and in each release | many times a day | routine | AC1, AC7, AC9, AC14 |
| U2 | Member | move a card | many times a day | routine | AC5, AC6, AC8, AC11 |
| U3 | Member | say a card is blocked, and unblock it | weekly | routine | AC12 |
| U4 | Member | refine a rough story until it is ready | weekly | routine | AC3, AC4 |
| U5 | Manager | change the columns or status names | rare | routine | AC15 |

### Navigation

No new destination. The work page's board picker lists **Board** (default) and **Refinement**.

### Journeys

**J1 — U2 put merged work in the release** (target: 1 step)
1. S1 — drag the card onto the stack's group (or **Move to → In release — Backend 1.1.0**) →
   `POST /boards/{boardId}/cards/{key}/move`
Failure: refused → the card returns to its column with the reason.
**Acceptance:** AC5, AC6, AC7, AC11

**J2 — U2 an untagged card, several stacks** (target: 2 steps)
1. S1 — drop on the In release column → S3 opens
2. S3 — pick the stack or **Done without a release** → move call
**Acceptance:** AC8

**J3 — U3 block** (target: 3 steps)
1. S1 — card menu **Block…** → S4
2. S4 — write the reason, **Block** → `POST /issues/{key}/block`
3. S1 — the card shows the mark; **Unblock** in the same menu → `POST /issues/{key}/unblock`
**Acceptance:** AC12

**J4 — U4 refine** (target: 2 steps)
1. S2 — **+** on New → new-issue form with the status set → `POST /issues`
2. S2 — drag New → Refining → Ready; it is now in the building board's To do
**Acceptance:** AC3, AC4, AC5

### Screens

#### S1 — Board (delta on `ProjectBoardView`)

**Route:** the work page with `?board=<id>` · **Actors:** Member, Manager · **Page type:** board
**Regions:** filters (adds **Blocked**) · columns, with an **In progress** heading spanning adjacent
columns whose default status is in progress (two or more) · cards
**In release column:** one group per entry of `openReleases`, headed `<stack> <version>` with its card
count, then **No release** when it has cards. Groups work inside swimlane cells too. A card's group is
its stack; a card without a release goes under **No release**. F8 puts the cut button in the group head.
**Card face:** type icon, key, priority (critical, high), assignee · title · Blocked mark with the
reason (one line, full on hover and to screen readers) · epic title, stack chip (two or more stacks,
not inside its own group), `→ <version>` while only targeting, labels, sub-tasks `n/m`, due or overdue,
AI eligible. Removed: estimate, "not in %", linked-cases row, result bar, **Run linked cases**, "also
on" badges, "Blocked from".
**States:** loaded · loading · failed · stale (today's `DataRegion`) · empty group ("Nothing yet")
**Data needed:** `GET /boards/{boardId}/cards` with `openReleases`
**Test ids:** `ProjectBoard.Column.<id>` · `ProjectBoard.Group.<stackId>` · `ProjectBoard.Group.none` ·
`ProjectBoard.Card.<key>.Blocked`

#### S2 — Refinement board

S1's component on the `REFINEMENT` board: three columns, epics and stories only. Readiness signals show
(today's rule: two or more not-started columns), which the building board no longer triggers.

#### S3 — Pick a release stack

**Route:** dialog over S1 · **Page type:** choice · **Primary action:** **Put in release** · secondary:
**Cancel**
**Regions:** one radio per active stack with its open version, then **Done without a release**
**Test ids:** `PickStack.Dialog` · `PickStack.ConfirmButton`

#### S4 — Block (delta on `BlockDialog`)

A required reason of up to 500 characters; **Block** calls the block endpoint. It no longer posts a
comment or changes status.
**Test ids:** `BlockDialog.ReasonInput` · `BlockDialog.ConfirmButton`

#### S5 — Issue page (delta)

A Blocked banner with the reason, who and when, and **Unblock**; the status menu offers **Block…**.

#### S6 — Settings → Workflow (delta)

The blocking switch goes. A status with a role shows a badge naming it ("New work", "Working", "Review",
"In release") and its remove button is disabled with the reason.

### Rendering plan

All client-rendered: the product is a Vite SPA behind sign-in, with no server rendering (CLAUDE.md).

### Screen ↔ endpoint matrix

| Screen | Read | Write |
|---|---|---|
| S1, S2 | `GET /projects/{id}/boards`, `GET /boards/{boardId}/cards` | `POST /boards/{boardId}/cards/{key}/move`, block, unblock |
| S3 | the board's `openReleases` | `POST /boards/{boardId}/cards/{key}/move` |
| S4, S5 | `GET /issues/{key}` | `POST /issues/{key}/block`, `/unblock` |
| S6 | `GET /projects/{id}/workflow` | `PUT /projects/{id}/workflow` |
| New issue | `GET /projects/{id}/workflow` | `POST /issues` |

### Cross-cutting

Every drag has a keyboard and a menu equivalent. The Blocked mark carries text, never colour alone.
The stack move notice (AC7) is a toast.

### Open questions

None.

## API surface

### Builds on

Board, card, move, workflow, issue and release endpoints in `docs/specs/openapi.yaml`; F3's include and
exclude.

### API-wide contract

Unchanged: problem details with a `type`, `404` for what a caller may not see, `issue:write` for
working an issue, `project:settings` for boards and workflow.

### Endpoint map

| Method | Path | Name | Change | Auth |
|---|---|---|---|---|
| GET | `/projects/{projectId}/boards`, `/boards/{boardId}` | listBoards, getBoard | `kind` | as today |
| GET | `/boards/{boardId}/cards` | getBoardCards | levels by kind, Done window, `openReleases`, card fields, `blocked` filter | as today |
| POST | `/boards/{boardId}/cards/{key}/move` | moveBoardCard | optional `stackId`; release effect | `issue:write` |
| POST | `/issues/{key}/transitions` | transitionIssue | release effect, clears Blocked | `issue:write` |
| POST | `/issues/{key}/release/include`, `/exclude` | includeInRelease, excludeFromRelease | move the status too | `issue:write` |
| POST | `/issues/{key}/block` | blockIssue | **new** | `issue:write` |
| POST | `/issues/{key}/unblock` | unblockIssue | **new** | `issue:write` |
| POST | `/issues` | createIssue | optional `statusId`; default by type | `issue:write` |
| GET | `/issues` | listIssues | `blocked` filter | as today |
| GET, PUT | `/projects/{projectId}/workflow` | getWorkflow, replaceWorkflow | `role`; no `blocking` | as today |

### Shared schemas

- `IssueBlock` (nullable on issue reads and board cards): `reason` string, `since` date-time, `by`
  `UserRef` or null. All required.
- `BlockInput`: `reason` string, 1–500, required.
- `BoardOpenRelease`: `stackId`, `stackName`, `releaseId`, `version`. All required.
- `IssueStatusRole`: `TO_DO | WORKING | IN_REVIEW | DONE`; `IssueStatusRef.role` nullable.
- `BoardKind`: `BUILDING | REFINEMENT`.
- Board card gains `stack` (`{id, name}` or null), `releaseState` (`TARGETING | IN` or null),
  `releaseVersion` (or null), `epicTitle` (or null), `blocked`.
- Removed: `IssueStatusRef.blocking`, `blockedFromStatus` (issue and card), the workflow input's
  `blocking`.

### Validation & error contract

The error table under `## Error handling`, over the existing catalogue.

### Endpoints

#### POST `/issues/{key}/block`

`BlockInput` → `200` issue detail. On an issue already blocked, replaces the reason. `422 issue-done`.
History `issue.blocked`.

#### POST `/issues/{key}/unblock`

No body → `200` issue detail. On an issue not blocked, changes nothing and records nothing. History
`issue.unblocked`.

#### POST `/boards/{boardId}/cards/{key}/move` (delta)

`stackId` (uuid, optional): used only when the issue has no stack and the column's default status is the
`DONE` role. Different from the issue's stack → `422 release-wrong-stack`.

#### Release effect (every status change)

| From → to | Effect |
|---|---|
| any → `DONE` role, issue has a stack | include in the stack's open release (targeting it first); already targeting or in a cut or closed release, or the stack is archived: nothing |
| any → `DONE` role, no stack, one active stack, level not epic | set that stack, then include |
| any → `DONE` role, no stack, none or several active stacks | nothing |
| `DONE` role → any other, release open | clear `release_included_at`, keep the target |
| `DONE` role → any other, release cut or closed | nothing |

include: when the status is not the `DONE` role, move to it first under the same transition rules and
close guard. exclude: when the status is the `DONE` role, move to the `WORKING`-role status.

#### POST `/issues` (delta)

`statusId` (uuid, optional). Absent: the first status by position for a type that needs refinement,
otherwise the `TO_DO`-role status. A DONE-kind status → `422 status-not-allowed`.

#### GET `/boards/{boardId}/cards` (delta)

A `BUILDING` board lists non-epic issues; a `REFINEMENT` board lists issues whose type needs refinement.
A card in a DONE-kind status is listed when it is in an open release, or is in no release and entered
that status in the last 14 days. `openReleases` holds each active stack's open release, in stack order,
and is empty unless a column claims the `DONE`-role status.

### Pagination, filtering & sorting

Unchanged; `blocked=true|false` added to the two lists. Cards sort by rank.

### Versioning & deprecation

Removing `blocking` and `blockedFromStatus` breaks old clients. Instances are rebuilt (D5) and the SPA,
CLI and MCP ship with the server.

### Outbound webhooks

None.

### Consumers

SPA board, issue page, My work, workflow settings; CLI `issue block|unblock`, `issue list --blocked`,
`board move --stack`, `board show`, `issue queue`; MCP `tcms_write_issue` actions `block`, `unblock`,
`move-card` with `stack`, and `move`; `tcms_read_board` and `tcms_read_issue` showing blocked and the
release.

### Open questions

None.

## Decisions from the interview

None asked: every open call had a common answer in comparable boards or is cheap to change.

## Defaults taken

- Blocked is a mark on the card, not a column — Jira's flag and Linear's blocked state; the card keeps
  its place in the flow.
- A reason is required — a blocker nobody can read cannot be cleared by anyone else.
- Moving into In release clears Blocked — finished work is not blocked.
- Epics are not cards on the building board — comparable boards treat an epic as a grouping.
- Epics and stories start in New; tasks, bugs, spikes and sub-tasks start in To do — the brief refines
  "rough stories and epics".
- A column's **+** creates in that column; nothing is created as done.
- With one stack, an untagged issue that is done joins its release — a one-product team should never
  have to tag; with several, a person is asked and nothing is guessed for an assistant.
- A card with a stack goes to its own stack's group wherever it is dropped — a drop never retags.
- Taking an issue out of the release returns it to Working — it is being worked again.
- Done work in no release stays visible 14 days — Kanban tools age out finished cards.
- Issues of a cut release leave the board — the release view holds them.
- Every move between statuses is allowed by default — a small team's Kanban; a Manager can restrict.
- No work-in-progress limits or swimlanes by default, readiness marks only on the refinement board —
  system plan assumption 6.
- The card drops estimate and test results — testing left the workflow (D6); both stay on the issue.
- The status is called **Done** and its column **In release** — Done work with no release is still done.
- A Manager adds and deletes boards as today.

## Engineering calls

- A status role is what automation binds to (F5 moves to the `IN_REVIEW` role on a pull request), so a
  rename breaks nothing; a role status cannot be removed, and roles are not editable.
- Only the `DONE`-role status puts work in a release. A Manager's "Won't do" status of kind DONE ships
  nothing.
- The release effect lives in the one status mover, so the board, the issue page, the CLI, the MCP
  server and F5 cannot diverge.
- The workflow's allowed moves and review-to-close apply to include as to any move; F5 decides what a
  refused merge records.
- "Needs refinement" is a flag on the issue type, seeded; issue types have no editor today and none is
  added.
- The **In progress** heading is derived from adjacent in-progress columns, not stored.
- Block and unblock are actions with their own history entry, under `issue:write`; no new permission.
- The reason lives on the issue and in history; no comment is posted.
- Two migrations: additive schema, then the seed, the data conversion and the drops (as plan 036 D7).
