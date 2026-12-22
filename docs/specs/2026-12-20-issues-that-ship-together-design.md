# Issues that ship together Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F9

Written in a queued session with no direction question asked and no approval pause: review
`## Defaults taken` and `## Engineering calls`, the first three defaults most of all. Code cited here is
on `master` (the .NET backend, `backend/src/Tcms.<Module>/`). Stacks (F3, plan 036), the board (F4, plan
037), pull requests (F5, plan 038) and the cut (F8, plan 041) are not built there yet: this feature builds
on their specs.

## Goal

A Member says that an issue **needs** an issue of another stack, such as a frontend task that cannot work
until its backend task is on the environment. Both issues and their board cards show the link. A cut warns
when an issue would go to testers while what it needs stays behind, and offers to cut the other stack's
release in the same confirmation.

In: the link and who sets it, an assistant setting it, what "at least as far along" means, the warning
and the joint cut, the mark on a cut release's page, and the rule closing follows. Out: links between
issues of one stack; the Blocked mark (F4); the closing screens themselves (F10 builds closing and applies
the rule under `## Closing`).

Words used below (`docs/business-model/glossary.md`): issue A **needs** issue B when A cannot work on an
environment without B; B is **needed by** A. A need is **behind** when B is not at least as far along as
A. A **joint cut** cuts several stacks' open releases in one confirmation.

## Architecture

```mermaid
flowchart LR
    member[Member or assistant] -->|add, remove| api[.NET API, Tracker]
    api --> db[(issue_dependency)]
    api -->|needs on issue, card, release row| web[web, CLI, MCP]
    m[Manager] -->|preview of each release, joint cut| api
```

- **One directed link**, stored once. "Needs" and "Needed by" are the two ends of it.
- **Whether a need is behind is computed**, from where each issue's release stands. Nothing stores it.
- **The warning is the cut's**: the preview lists the needs, the page works out which are behind for the
  releases and hold-backs chosen, and the cut checks again inside its transaction.
- **A joint cut is F8's cut, run over several releases in one transaction**: all cut or none.

Approaches passed over:

- *A symmetric "ships together" group* — it cannot say that the backend may go first, which is how
  deployments work, and it would warn on every ordinary backend cut.
- *Cutting the second release as a separate step after the first* — a cut is not undone (D46), so a second
  step that fails or is forgotten leaves exactly the release this feature exists to prevent.
- *Refusing the cut* — the brief says warn; a Manager may know the missing piece is harmless.

## Components

| Unit | Where | Does | Depends on |
|---|---|---|---|
| Needs | `Tcms.Tracker/Issues` | Adds and removes a need, records history | `issue:write`, the issue's stack |
| Need reader | `Tcms.Tracker/Issues` | For a set of issues, both ends of every need with where each stands | releases |
| Need check | `Tcms.Tracker/Releases` | Pure: stage of an end, behind or not, unmet for a set of releases going | — |
| Cut (F8) | `Tcms.Tracker/Releases` | Takes further releases and acknowledged needs; refuses an unmet one not acknowledged | need check |
| Reads | issue, board cards, release contents, cut preview, agent context | Carry the needs | need reader |
| Screens | `frontend/` | The issue's needs section, the card mark, the release row, the cut page's warning and joint cut | the contract |
| `packages/cli`, `packages/mcp` | | Add, remove, show; a joint cut (CLI only) | the contract |

## Data flow

**Where an issue stands** (its *stage*), lowest first:

| Stage | Meaning |
|---|---|
| `NOT_IN_RELEASE` | Its work is in no release: not merged, only targeting one, or merged and waiting (D34) |
| `OPEN` | In its stack's open release (on dev) |
| `CUT` | In a cut release (in testing) |
| `CLOSED` | In a closed release (in production) |

**Behind.** For a need A → B: B is behind when B's stage is below A's, or B is `NOT_IN_RELEASE`. Said once:
`stage(B) < max(stage(A), OPEN)`.

| A (needs) | B (needed) | Behind |
|---|---|---|
| not merged | not merged | yes |
| not merged | in an open release | no |
| in an open release | in an open release | no |
| in testing | in an open release | yes |
| in an open release | in testing or closed | no |
| closed | in testing | yes |

**Unmet at a cut.** For the set of releases being cut, *going* is every non-epic issue included in one of
them and not held back, tasks listed under a story included. A need A → B with A going is **unmet** unless
B is going too, or B's stage is already `CUT` or `CLOSED`. Why it is unmet decides what the page offers:

| B | The page says | Offers |
|---|---|---|
| In another stack's open release, not in this cut | "in Backend 2.5.0, not in this cut" | **Cut Backend 2.5.0 too** |
| Held back from this cut | "held back" | untick its **Hold back** |
| Done or merged, but in no release | "done, not in a release" | **Add to release** (F8's action), after which the first row applies |
| Anything else in no release | "not merged yet" or "has no stack" | nothing: hold A back, or cut without it |

**A joint cut.**

1. The cut page of one release shows its unmet needs. **Cut Backend 2.5.0 too** adds that release: the page
   loads its preview as a second section, with its own list, hold-backs, next version and target date.
   Its needs may bring in a third.
2. The warnings are recomputed in the browser as sections and ticks change.
3. The Manager confirms once. With needs still unmet, **Cut release** is enabled only after ticking **Cut
   without them**.
4. In one transaction the releases are locked in id order, F8's checks run for each, the unmet needs are
   computed again, and only then is anything written. Any refusal cuts nothing.

**The needed side.** Cutting B's stack while A is in another stack's open release and not in the cut is not
unmet: B going ahead breaks nothing. The page lists it as a note — "WEB-12 needs API-7 and is in Frontend
3.1.0" — with **Cut Frontend 3.1.0 too**. Nothing has to be acknowledged.

**After the cut.** A need can still be added to or removed from an issue of a cut release: it is a label,
not the list (D46). The release page marks a behind need until the other release catches up.

## Closing

F9 sets the rule; F10 builds closing and applies it. A release is about to go further — marked as in
production, or closed — while an issue in it needs one that is not at least as far along: the step warns,
names both, and needs the same acknowledgment as the cut. Where the other release is itself ready to take
the same step, it offers to take both. A needed issue that failed its test counts as not far enough,
whatever release it is in. F10 adds the in-production stage between `CUT` and `CLOSED`.

## Error handling

| Case | What happens |
|---|---|
| Add a need of an issue on itself | `422 need-same-issue` |
| Either issue has no stack (an epic never has one) | `422 need-without-stack`, naming which |
| Both issues have the same stack | `422 need-same-stack` |
| The other key is no live issue of this project, or of another company | `404` |
| The need exists already; removing one that does not exist | `200`, nothing changes, no history |
| Someone without `issue:write` adds or removes | `403` |
| An issue's stack is later cleared or made the same as the other's | The need stays and is checked like any other |
| Either end is deleted, or becomes an epic | The need is not shown and never warns |
| Cut with an unmet need that was not acknowledged, or added since the page loaded | `409 release-needs-unmet`, naming the pairs; nothing is cut; the page reloads |
| Joint cut naming the same release twice | `400` |
| Joint cut naming a release of another project | `404` |
| Any release of a joint cut not open, changed, empty or with a taken version | F8's refusal, naming the release; nothing is cut |
| Two Managers cut overlapping sets at once | Locks in id order; the second gets `422 release-not-open` |

## Testing

- **API:** acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/Needs/`.
- **Rules:** unit tests over the stage, behind and unmet tables above.
- **Web:** Vitest and RTL journey tests; **CLI and MCP:** package tests through the contract fixtures.
- No browser e2e suite exists; the gate task walks J1–J3 by hand.

## Acceptance criteria

- **AC1** — A Member says on an issue that it needs an issue of another stack in the project: one shows it
  under **Needs**, the other under **Needed by**, each with the other's key, title, stack, status and where
  it is. It can be added and removed from either issue, and both histories record it.
- **AC2** — A person's assistant and the command line add and show needs and can remove one, an assistant
  only where its app can ask the person to confirm; a CI credential can add and remove them. Someone who
  may not edit the issue cannot.
- **AC3** — A need is refused between an issue and itself, between issues of one stack, when either has no
  stack (an epic included), and with an issue of another project or company. Adding it twice changes
  nothing.
- **AC4** — An issue can need several issues and be needed by several, and two issues can need each other.
- **AC5** — A board card names what it needs and what needs it, and marks a need that is behind, in words
  and not by colour alone.
- **AC6** — A need is behind when the needed issue is in no release, or its release has not got as far as
  the needing issue's (open, then cut, then closed). A needed issue further along is not behind.
- **AC7** — The cut confirmation warns of every issue going to testers whose need stays behind, naming both
  and why: in another stack's open release, held back, or in no release.
- **AC8** — A cut with unmet needs happens only after the Manager says to cut without them. A cut that
  meets a need added since the page was loaded is refused, and nothing is cut.
- **AC9** — The confirmation offers to cut the other stack's release too. Both lists show, each with its
  own hold-backs, next version and target date; one confirmation cuts them all, or none of them.
- **AC10** — Warnings follow what is chosen: adding the other release clears them, and holding back a
  needed issue brings one back.
- **AC11** — Cutting the needed issue's stack while the issue that needs it waits in its own open release
  says so and offers to cut that too; nothing has to be acknowledged.
- **AC12** — Where the needed issue is done or merged but in no release, the confirmation offers to add it
  to its stack's release.
- **AC13** — A cut or closed release's page shows each issue's needs, a story's tasks' included, and marks
  those behind; the mark goes when the other release catches up.
- **AC14** — The audit record of a cut names the needs it was cut without.
- **AC15** — From the command line a Manager cuts several stacks at once and is told the same unmet needs
  before anything is cut.
- **AC16** — A need whose other end was deleted or became an epic is not shown and never warns.

## Data model

**Engine:** PostgreSQL 17 (detected, `compose.yaml`), migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner (module) | Defined in | This feature |
|---|---|---|---|
| `issue` | Tracker | `V3__tracker_core.sql`; F3, F5 specs | read: stack, release, `release_included_at`, `merge_waiting` |
| `release` | Tracker | F3 and F8 specs | read: status |
| `issue_link` | Tracker | `V3__tracker_core.sql` | untouched: see Engineering calls |

### Conventions

All per §3 of the system plan: `company_id` first with forced RLS, `TimeProvider`, UTC.

### Entities

| Entity | Owning module | Purpose | Lifecycle states | Volume | New or changed |
|---|---|---|---|---|---|
| Issue dependency | Tracker | One issue needing another | — (added, removed) | a few per cross-stack story | new |

### Tables

#### `issue_dependency` — new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `company_id` | uuid | no | — | FK `company`; forced RLS |
| `issue_id` | uuid | no | — | the needing issue; FK `issue`, cascade |
| `needs_issue_id` | uuid | no | — | the needed issue; FK `issue`, cascade |
| `created_at` | timestamptz | no | `now()` | |
| `created_by` | uuid | no | — | FK `app_user`, restrict |

**Keys & constraints:** PK (`company_id`, `issue_id`, `needs_issue_id`); CHECK
`issue_id <> needs_issue_id`.
**Indexes**

| Index | Columns | Serves |
|---|---|---|
| the PK | (`company_id`, `issue_id`, …) | what these issues need |
| `ix_issue_dependency_needs` | (`company_id`, `needs_issue_id`, `issue_id`) | what needs these issues |

**Retention:** with either issue; a soft-deleted issue keeps its rows and reads hide them.

### Reference and seed data

None. **Existing data & backfill:** none.

### Diagrams

```mermaid
erDiagram
    issue ||--o{ issue_dependency : needs
    issue ||--o{ issue_dependency : "is needed by"
```

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `issue_dependency` | Tracker | Tracker | the need reader |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | ~~`V27__issue_dependency.sql`~~ → `V37__issue_dependency.sql` (renumbered at integration, 2026-12-22) | the table with RLS, grants and the index | ~~`V19`–`V26`~~ → `company`, `issue`, `app_user` | yes: additive |

### Open questions

None.

### Routed to `data-architect`

None.

## Experience

**Frontend agent:** `fe-react`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Issue page | `frontend/src/features/tracker/IssueDetailPage.tsx` | gains the needs section |
| Board card face | F4 spec S1 | gains the need marks, beside the Blocked mark |
| Cut page | F8 spec S1 | gains warnings, notes and further releases |
| Cut release page | F8 spec S2 | rows gain needs |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member | say an issue needs another, and see what it needs | weekly | routine | AC1–AC5 |
| U2 | Manager | cut without leaving a needed change behind | weekly | irreversible | AC7–AC12 |
| U3 | Member (tester) | see that what I am testing needs something not on stage | weekly | routine | AC13 |

### Navigation

No new destination.

### Journeys

**J1 — U1 link** (target: 2 steps)
1. S1 — **Needs → Add**, search, pick → `PUT /issues/{key}/needs/{needsKey}`
2. S1, S2 — both issues and both cards show it
Failure: refused → the picker stays open with why.
**Acceptance:** AC1, AC3, AC5

**J2 — U2 joint cut** (target: 3 steps)
1. S3 — the warning; **Cut Backend 2.5.0 too** → `GET …/cut-preview`
2. S3 — read both sections
3. S3 — **Cut releases** → `POST /releases/{releaseId}/cut`
Failure: `release-needs-unmet` or `release-changed` → S3 reloads, keeping the sections and ticks that still
apply.
**Acceptance:** AC7, AC9, AC10

**J3 — U2 cut without it** (target: 2 steps)
1. S3 — tick **Cut without them**
2. S3 — **Cut release**
**Acceptance:** AC8, AC14

### Screens

#### S1 — Issue page: needs (delta)

**Route:** the issue page · **Actors:** Member, Manager
**Regions:** **Needs** and **Needed by**, each a list of key, title, stack, status and where it is
("Not in a release", "In Backend 2.5.0", "In testing in Backend 2.4.0", "Released in Backend 2.3.0"),
behind ones marked with an icon and words; **Add** on each (a search of the project's issues, other stacks
only) and **Remove** per row. The section shows for every non-epic issue; with no stack, **Add** is
disabled with "Give this issue a stack first".
**States:** loaded · loading · failed · empty ("Nothing")
**Data needed:** both lists with where each issue stands
**Test ids:** `Needs.NeedsList` · `Needs.NeededByList` · `Needs.AddNeedButton` · `Needs.AddNeededByButton`
· `Needs.IssueSearchInput` · `Needs.RemoveButton`
**Serves:** U1 · **Journeys:** J1

#### S2 — Board card (delta)

"Needs API-7" (or "Needs 2"), with an icon and "behind" when any is; "Needed by WEB-12" (or "Needed by 2").
The full keys are in the tooltip and the accessible name.
**Test ids:** `ProjectBoard.Card.<key>.Needs` · `ProjectBoard.Card.<key>.NeededBy`
**Serves:** U1 · **Journeys:** J1

#### S3 — Cut release (delta on F8 S1)

**Regions:** above the list, **Needs something not in this cut** (needing, needed, why, the offer) and the
notes of the needed side; a section per release in the cut, each F8's header, waiting list, warnings and
grouped list, with **Remove from this cut** on added ones; **Cut without them** beside the confirm button
while any need is unmet. With two or more the button reads **Cut releases** and each footer keeps its
counts.
**States:** as F8, plus a section loading or failed on its own; confirm is disabled while any is.
**Data needed:** each release's preview with its needs
**Test ids:** `CutRelease.NeedsList` · `CutRelease.NeedNotesList` · `CutRelease.CutAlsoButton` ·
`CutRelease.ReleaseSection` · `CutRelease.RemoveReleaseButton` · `CutRelease.WithoutNeedsCheckbox`
**Serves:** U2 · **Journeys:** J2, J3

#### S4 — Cut release page (delta on F8 S2)

A row with needs shows "Needs API-7" under its summary, with where it is, marked when behind; a story's
tasks' needs show on the task lines.
**Test ids:** `ReleaseContents.NeedMark`
**Serves:** U3

### Rendering plan

All `csr`: the product is a Vite SPA behind sign-in (CLAUDE.md). No new route.

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose |
|---|---|---|
| S1 | `GET /issues/{key}` | the two lists |
| S1 | `PUT`, `DELETE /issues/{key}/needs/{needsKey}` | add, remove |
| S1 | `GET /issues` | the search |
| S2 | `GET /boards/{boardId}/cards` | the marks |
| S3 | `GET /releases/{releaseId}/cut-preview` | one per release in the cut |
| S3 | `POST /releases/{releaseId}/cut` | the joint cut |
| S3 | `POST /issues/{key}/release/include` | add a needed issue |
| S4 | `GET /releases/{releaseId}/contents` | the marks |

### Cross-cutting

Marks carry text, never colour alone. Every control works by keyboard.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, permissions | §3; `docs/specs/openapi.yaml` | unchanged |
| `getCutPreview`, `cutRelease`, `getReleaseContents`, `CutInput`, `CutResult` | F8 spec | changed below |
| Issue read, board cards, agent context | `openapi.yaml`; F4, F5 specs | gain the needs |
| `includeInRelease` | F3 spec | unchanged |

### API-wide contract

Per §3.

### Endpoint map

| Service | Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|---|
| Tracker | Issue needs | PUT | `/issues/{key}/needs/{needsKey}` | `addIssueNeed` | `issue:write` | 200 |
| Tracker | Issue needs | DELETE | `/issues/{key}/needs/{needsKey}` | `removeIssueNeed` | `issue:write` | 200 |

**Changed:** the issue detail (`needs`, `neededBy`); board cards (`needs`, `neededBy`);
`getReleaseContents` (`needs` on each issue and task); `getCutPreview` (`needs`); `cutRelease` (`also`,
`acknowledgedNeeds`); the agent context (`needs`).

### Shared schemas

| Schema | Fields |
|---|---|
| `NeedStage` | `NOT_IN_RELEASE \| OPEN \| CUT \| CLOSED` |
| `NeedLink` | `key`, `title`, `stack?: {id, name}`, `status: IssueStatusRef`, `stage: NeedStage`, `releaseId?`, `version?`, `mergeWaiting?: MergeWaitingReason`, `behind` (boolean: the needed end of this link is behind) |
| `CardNeed` | `key`, `behind` |
| `IssueNeed` | `issue: NeedLink`, `needs: NeedLink` — one link with both ends |
| `CutRef` | `releaseId`, `seenKeys[]`, `holdBack[]`, `nextVersion?`, `nextTargetDate?` |
| `NeedPair` | `key`, `needsKey` |

The issue detail's `needs` and `neededBy` are `NeedLink[]`; a card's are `CardNeed[]`;
`ReleaseIssue.needs` and each of its `tasks[].needs` are `NeedLink[]`; `CutPreview.needs` is
`IssueNeed[]`, every live link with an end among the release's issues; `CutInput.also?` is `CutRef[]`,
`CutInput.acknowledgedNeeds?` is `NeedPair[]`; `CutResult.also` is `{contents, next}[]`, empty for a
single cut. Every schema and inline object carries its `required` array; nullable members are required and
nullable; the two new `CutInput` members are optional.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. **This feature:** both keys resolve to live issues
of one project the caller may see, then the rules of `## Error handling`; the primary key is the
concurrency backstop for two adds at once (the second answers `200`).

### Endpoints

#### PUT `/issues/{key}/needs/{needsKey}`
**Auth:** `issue:write`. **Acceptance:** AC1–AC4.
No body → `200` the issue detail of `{key}`. History `issue.need_added` on both issues.
Errors, beyond the standard set: `422 need-same-issue`, `need-without-stack`, `need-same-stack`.

#### DELETE `/issues/{key}/needs/{needsKey}`
**Auth:** `issue:write`. **Acceptance:** AC1, AC2.
`200` the issue detail. History `issue.need_removed` on both issues.

#### GET `/releases/{releaseId}/cut-preview` (delta)
**Acceptance:** AC7, AC11, AC12.
`needs` added. The page computes unmet and notes from it and from the previews of the releases chosen.

#### POST `/releases/{releaseId}/cut` (delta)
**Auth:** `release:cut`. **Acceptance:** AC8, AC9, AC14, AC15.
`also` names further open releases of the same project, each with what F8 asks of the first.
`acknowledgedNeeds` must hold every unmet pair at the moment of the cut; extra pairs are ignored. Errors,
beyond F8's: `409 release-needs-unmet` (the unmet pairs in `detail`). F8's refusals name the release.

### Pagination, filtering & sorting

No new list. Needs are ordered by the other issue's number.

### Versioning & deprecation

Additive.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | all | |
| `@tcms/cli` | add, remove, issue detail, preview, cut | `issue need`, `issue unneed`, `issue show`; `release cut --with STACK… --accept-unmet` |
| `@tcms/mcp` | add, remove, issue detail, contents, agent context | `tcms_write_issue` actions `need`, `unneed`; `tcms_read_issue` shows needs. No cut |

### Open questions

None.

## Decisions from the interview

None: no direction question was open. Settled by the system plan and used as given: D11 (an issue needs an
issue of another stack; a cut warns and offers to cut both), D29 (stacks), D34 (a merge can wait outside a
release), D46 (a cut is not undone; its list is fixed, its labels are not).

## Defaults taken

| Call | Practice it follows |
|---|---|
| The link has a direction: the needed issue may go ahead, the needing one may not. Cutting the needed side alone says so and offers both, without asking for an acknowledgment | Deployment order: a backend change ships before the screen that uses it |
| A cut with unmet needs is allowed after an explicit **Cut without them**, recorded in the audit trail | A cut is not undone, and release tools warn and leave the call to the release manager |
| A joint cut is one confirmation that cuts all or nothing | The same: half a joint cut cannot be taken back |
| Both ends need a stack, and they differ | The brief's "an issue of another stack" |
| Any Member, assistant or CI credential sets and removes the link, from either end | It is an edit of an issue; F1's Member does everything but settings |
| Two issues may need each other; longer chains are followed one link at a time, as releases are added | A contract change that breaks both sides until both ship |
| A need blocks no move, merge or include, and sets no Blocked mark | Trackers' dependency links inform; F4's Blocked is a person's mark |
| A need can be added after a cut | It is a label, not the release's list (D46) |
| The assistant that works an issue is told what it needs | It is the fact most likely to change how the work is tested |
| Closing warns the same way, at the production mark and at closing | Production is where a missing backend breaks users |
| No notification is sent | F14 shows what waits on a person |

## Engineering calls

- **A table of its own, not `issue_link`**: `issue_link` points across modules with no foreign key and is
  replaced wholesale by the test-case link; both ends here are issues, so keys and a reverse index are free.
- **The stage is computed from the issue's release**, never stored.
- **The preview carries the links and the browser computes the warnings**, so ticks and added releases cost
  no round trip; the cut computes them again inside its transaction with the same rule.
- **One pure need check** serves the cut and, later, F10's closing.
- **A joint cut extends `cutRelease`** with `also`, keeping one operation and F8's single cut unchanged.
- **The acknowledgment names pairs, not a yes**: a need added after the page loaded is not covered by it.
- **Releases of a joint cut are locked in id order**, so two overlapping cuts cannot deadlock.
- **Removing a need over MCP is a delete arm**, as unlinking a document page is, so it asks for
  confirmation and the in-app assistant, which deletes nothing (D37), can only add.
- **No new permission key**: `issue:write` and `release:cut`.
- **One migration, `V27`**; later features continue from `V28`.
