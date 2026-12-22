# Cut a Release Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F8

Written in a queued session with no direction question asked and no approval pause: review
`## Defaults taken` and `## Engineering calls`, the first three defaults most of all. Code cited here is
on `master` (the .NET backend, `backend/src/Tcms.<Module>/`). Stacks (F3, plan 036), the board (F4,
plan 037), merged pull requests (F5, plan 038) and issue sorting (F7, plan 040) are not built there
yet: this feature builds on their specs.

## Goal

A Manager cuts a stack's open release. Its list of issues is fixed as it stands, the stack's next
release opens at the same moment, and testers get the cut release as one page: issues grouped by
audience and then by area, each with its plain summary, every area with an owner. Before confirming, the
Manager sees what goes, what stays behind and what needs a look, and can push single issues to the next
release. An area with more issues than one tester can take in a session is split into parts.

In: the cut and its confirmation; holding single issues back; the grouped page with counts, filters and
search; an owner per area; issues with no area or audience; large areas. Out: verdicts and closing
(F10); the dependency warning (F9); what to check and the run prompt (F11); a notification at the cut.

Words used below (`docs/business-model/glossary.md`): a **release area** is one area's share of one cut
release, with its owner; a **part** is one share of a release area too large for one tester's session;
an issue is **held back** when the Manager moves it from this cut to the stack's next release.

## Architecture

```mermaid
flowchart LR
    m[Manager] -->|cut preview, cut| api[.NET API, Tracker releases]
    api -->|one transaction| db[(release CUT + next OPEN + release areas)]
    api -->|tracker.issues_changed| facts[issue_fact projection]
    member[Member or assistant] -->|read contents, take an area| api
```

- **The cut is one transaction in the tracker**: freeze the release, open the next one, move what does
  not belong, split the large areas. Nothing else is involved.
- **What testers see is read live from the issues**, not copied: the list is frozen (no issue joins,
  leaves or is deleted), while a person can still correct an issue's area, audience or summary.
- **A release area is a row** (release, area, part) holding an owner and an optional name. F10 adds its
  testing state to it, F11 its pack.

Approaches passed over:

- *Copying the list and its values into a snapshot at the cut* — a wrong area could never be corrected,
  and every later reader (verdicts, packs, readiness) would have two sources for one issue.
- *Grouping in the browser with no stored release area* — an owner and a part need somewhere to live,
  and a part recomputed on each read would move under its owner.
- *A second step that splits areas after the cut* — the testers' first view would be the unsplit one.

## Components

| Unit | Where | Does | Depends on |
|---|---|---|---|
| Cut preview | `Tcms.Tracker/Releases` | What would go, what moves, what waits, what needs a look, the proposed next version | F3's releases, F5's waiting mark, F7's values |
| Cut | `Tcms.Tracker/Releases` | The one transaction | the preview's reading, `NextVersion`, the split |
| Area split | `Tcms.Tracker/Releases` | Pure: (issues of one area, limit) → part per issue | — |
| Release contents | `Tcms.Tracker/Releases` | Reads a release's issues with their values, its release areas and owners | `Tcms.Project` classification |
| Release areas | `Tcms.Tracker/Releases` | Sets an owner and name; moves an issue between parts | `project:contribute` |
| Frozen list | `Tcms.Tracker` | Refuses deleting an issue of a cut release; keeps a racing merge out of it | F3 and F4's membership writes |
| Limit | `Tcms.Project` | `releaseAreaLimit` in project settings, default 9 | `project:settings` |
| Screens | `frontend/` | Cut page, cut release page, the board's Cut button, the limit setting | the contract |
| `packages/cli`, `packages/mcp` | | Cut (CLI only), read contents, set an owner, move a part | the contract |

## Data flow

**The counted set.** What a release holds for testing is F3's counted set: every non-epic issue in the
release whose parent is not in the same release. A story with its own tasks in the release is one issue
for testing, and its tasks are listed under it.

**The cut.**

1. The Manager presses **Cut** on a stack's group on the board, or on the open release's page. The cut
   page loads the preview.
2. The Manager ticks issues to hold back, may change the proposed next version and give it a target
   date, and confirms. The request names every issue the page showed.
3. In one transaction, with the release locked: the set is re-read and must equal what was shown; the
   release becomes `CUT` with `cut_at` and `cut_by`; the next `OPEN` release is created; issues only
   targeting move to it, still targeting; held-back issues, with their tasks, move to it, still in it;
   areas over the limit are split; each release area gets the owner of the same area and part in the
   stack's previous cut.
4. Each issue's history records what happened to it, the audit trail records the cut, and the existing
   `tracker.issues_changed` event updates the facts the burn-up reads.

**After the cut.** A merge or an include of this stack's work goes to the new open release. The cut
release's page is read from the issues; a Member sets owners and moves issues between parts.

**Which part an issue is in.** An issue records its part and the area it had when the part was given.
While its area is still that one, it is in that part; if a person has since changed its area, it is in
the first part of its new area.

**Splitting.** At the cut, per area ("No area" included), issues are ordered by audience, then parent,
then number. An area with no more issues than the limit is one part. A larger one is filled part by
part: issues of one parent stay together when they fit in a part; a group larger than the limit is cut
across parts. Parts are fixed at the cut; changing the limit later changes nothing already cut.

## Error handling

| Case | What happens |
|---|---|
| A Member, an assistant or a CI credential cuts or reads the preview | `403` |
| The release is not open (cut already, or a second Manager won) | `422 release-not-open` |
| The release's issues changed since the page loaded | `409 release-changed`; the page reloads the preview and keeps the ticks that still apply |
| Nothing in the release, or every issue held back | `422 release-empty` |
| A held-back key the page did not show | `400` |
| The next version is taken in the stack, or longer than 40 characters | `409 release-version-taken`, `400` |
| A merge or include arrives while the cut runs | It waits for the cut and goes to the new open release |
| Delete an issue in a cut or closed release | `422 release-frozen` |
| Change its stack, its release or its type to epic | `422 release-frozen` (F3) |
| Set an owner or a part on an open release; on a closed one | `422 release-not-cut`; `422 release-frozen` |
| An owner who has no access to the project | `400` |
| A part number more than one above the area's highest | `400` |
| Move a task listed under its story | `422 not-a-release-issue` |
| Another company's or project's release | `404` |
| An area retired after the cut | Its issues show under "No area"; its owner is no longer shown |
| A release area a correction left with no issue | It is not shown |
| An owner who later leaves the project | Stays named until someone else is set |

## Testing

- **API:** acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/Cut/`, the racing merge
  included.
- **Rules:** unit tests over the split and over what moves at a cut.
- **Web:** Vitest and RTL journey tests; **CLI and MCP:** package tests through the contract fixtures.
- No browser e2e suite exists; the gate task walks J1–J3 by hand.

## Acceptance criteria

- **AC1** — A Manager cuts a stack's open release from the board's In release group or from the release's
  page: the release shows as Cut with who cut it and when, and the stack has a new open release at once,
  with the proposed next version or the one the Manager typed, and the target date they gave or none. A
  Member, an assistant and a CI credential cannot.
- **AC2** — Before confirming, the Manager sees every issue that will go to testing, grouped by audience
  and area with counts, and how many issues only targeting the release will move to the next one.
- **AC3** — The Manager holds back single issues before confirming: they are in the new open release,
  still done, and not in the cut one. Holding back a story holds back its tasks in the release.
- **AC4** — The confirmation names the merged issues waiting outside the release — this stack's and those
  with no stack — with why each waits, and the Manager can add one to the release from there.
- **AC5** — The confirmation says how many issues have no area, no audience, values nobody confirmed, a
  proposed area, or are still waiting to be sorted, and leads to them. None of these blocks the cut.
- **AC6** — If the release's issues change while the Manager is looking, confirming is refused and the
  page shows the new list.
- **AC7** — A release with nothing in it, or with everything held back, cannot be cut.
- **AC8** — A cut release's list does not change: no issue joins it (a merge goes to the new open
  release, also one arriving during the cut), leaves it or can be deleted.
- **AC9** — The cut release's page groups its issues by audience and then by area, each with its plain
  summary where it has one, a story's tasks under it. Issues with no audience are in a **No audience**
  group after the audiences, and issues with no area in a **No area** group last within each audience.
- **AC10** — The page shows counts in total and per audience and area; filters by audience, area and
  owner (mine, nobody, a person); searches key, title and summary; and keeps all of this in the address.
- **AC11** — Every Member can set or clear the owner of each area of a cut release, taking it themselves
  included. At the cut an area starts with the owner it had in the stack's previous cut release, if that
  person is still on the project.
- **AC12** — An area with more issues than the project's limit, 9 unless changed, is split into parts of
  at most that many, issues of one story or epic together where they fit, each part with its own owner.
  An area at or under the limit is not split.
- **AC13** — A Member moves an issue to another part or a new one and can name a part. A Manager changes
  the limit or turns splitting off; releases already cut do not change.
- **AC14** — Correcting an issue's area or audience after the cut moves it on the page; the list is the
  same.
- **AC15** — From the command line and MCP a person's assistant reads a cut release grouped as the page
  is, sets an area's owner and moves an issue between parts; a Manager's command line cuts a release.
- **AC16** — Each issue's history says it was cut into a release, held back from it or moved to the next,
  and the audit trail records the cut.
- **AC17** — Nobody reads or cuts a release of another company, or of a project they hold no grant on.
- **AC18** — A stack can be cut while an earlier cut release of it is still in testing; the confirmation
  names it.

## Data model

**Engine:** PostgreSQL 17 (detected, `compose.yaml`), migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner (module) | Defined in | This feature |
|---|---|---|---|
| `release` | Tracker | `docs/specs/2026-12-20-stacks-and-open-releases-design.md` | adds `cut_by`; first writer of `CUT` and `cut_at` |
| `issue` | Tracker | `V3__tracker_core.sql`; F3, F4, F5, F7 specs | adds the part |
| `project_settings` | Project | `V1__initial_schema.sql` | adds the limit |
| Area, Audience | Project | `docs/specs/2026-12-20-issue-sorting-design.md` | read |

### Conventions

All per §3 of the system plan: `company_id` first with forced RLS, `TimeProvider`, UTC, `lock_version`.

### Entities

| Entity | Owning module | Purpose | Lifecycle states | Volume | New or changed |
|---|---|---|---|---|---|
| Release area | Tracker | One area (or one part of it) of one cut release, with its owner | — (F10 adds To do, In test, Tested) | tens a release | new |
| Release | Tracker | As F3; now reaches Cut | Open → Cut | as F3 | changed |
| Issue | Tracker | Records its part | — | as today | changed |

### Tables

#### `release_area` — new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK, UUIDv7 |
| `company_id` | uuid | no | — | FK `company`; forced RLS |
| `release_id` | uuid | no | — | FK `release`, cascade |
| `area_id` | uuid | yes | — | FK `classification_value`, restrict; null is "No area" |
| `part` | smallint | no | — | `>= 1` |
| `name` | text | yes | — | 1–60 characters |
| `owner_id` | uuid | yes | — | FK `app_user`, restrict |
| `created_at`, `created_by`, `updated_at`, `updated_by`, `lock_version` | | | | as `release` |

**Keys & constraints:** UNIQUE `NULLS NOT DISTINCT` (`company_id`, `release_id`, `area_id`, `part`), one
row a part, "No area" included.
**Indexes:** the unique index serves every read, all by release.
**Retention:** with the release.

#### `release` — changed

`cut_by uuid` null, FK `app_user`.

#### `issue` — changed

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `release_part` | smallint | yes | — | `>= 1`; the part it was given |
| `release_part_area_id` | uuid | yes | — | the area it had then; no FK, it is compared and never joined |

#### `project_settings` — changed

`release_area_limit smallint` null `DEFAULT 9`, `CHECK (release_area_limit BETWEEN 1 AND 100)`; null
means never split. A project with no settings row has 9.

### Reference and seed data

None. **Existing data & backfill:** none: no release is cut before this feature; imported closed releases
have no release areas and read as one part per area with no owner.

### Diagrams

```mermaid
erDiagram
    release ||--o{ release_area : has
    release ||--o{ issue : holds
    classification_value |o--o{ release_area : "area of"
```

```mermaid
stateDiagram-v2
    [*] --> OPEN
    OPEN --> CUT: cut
    CUT --> CLOSED: F10
```

There is no `CUT → OPEN`.

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `release_area`, `release`, `issue` | Tracker | — | — |
| `project_settings` | Project | Tracker | Project's public settings reader |
| `classification_value` | Project | Tracker | `IProjectClassification` |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | ~~`V26__release_cut.sql`~~ → `V36__release_cut.sql` (renumbered 2026-12-22 past 050's `V35`, plan 041 D8) | `release_area` with RLS and grants, `release.cut_by`, the two `issue` columns, the limit | `V19`–`V25` | yes: additive |

### Open questions

None.

### Routed to `data-architect`

None.

## Experience

**Frontend agent:** `fe-react`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Release list and release page | F3 spec `## Experience`; `frontend/src/features/releases/` | the page of a cut or closed release is replaced; the open one gains **Cut** |
| Board's In release column | F4 spec S1 | **Cut** in a stack group's head |
| Settings → Stacks | F3 spec S1 | the limit |
| Issue values and suggested marks | F7 spec S1 | shown on rows |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Manager | cut a stack's release, knowing what goes and what does not | weekly | irreversible | AC1–AC7, AC18 |
| U2 | Member (tester) | find my areas and what is in them | many times a day while testing | routine | AC9, AC10, AC14 |
| U3 | Member | take or give an area; rearrange a split one | weekly | routine | AC11–AC13 |
| U4 | Manager | set how large a part may be | rare | routine | AC13 |

### Navigation

One new route, the cut page, reached from the board and the open release. No navigation entry.

### Journeys

**J1 — U1 cut** (target: 3 steps)
1. S3 board or the release page — **Cut** → S1, `GET …/cut-preview`
2. S1 — read the summary; optionally tick **Hold back**, add waiting issues
3. S1 — **Cut release** → `POST …/cut` → S2
Failure: `release-changed` → S1 reloads with a notice and the ticks that still apply.
**Acceptance:** AC1–AC7, AC18

**J2 — U2 find my work** (target: 2 steps)
1. Releases → the cut release → S2
2. S2 — **Mine**
**Acceptance:** AC9, AC10

**J3 — U3 take an area** (target: 1 step)
1. S2 — the area's owner control → **Me** → `PUT …/areas`
Failure: refused → the previous owner shows, with why.
**Acceptance:** AC11, AC13

### Screens

#### S1 — Cut release

**Route:** `/projects/:projectId/releases/:releaseId/cut` · **Actors:** Manager · **Page type:** review
and confirm
**Primary action:** **Cut release** · secondary: **Cancel**
**Regions:** header (stack, version, next version — editable, proposed — and target date; "Backend 2.4.0
is still in testing") · **Waiting outside this release** (key, title, why, **Add to release**, with a
stack choice where it has none) · **Needs a look** (counts of no area, no audience, unconfirmed,
proposed area, waiting to be sorted; each filters the list) · the list grouped by audience and area with
counts, **Hold back** per issue, "will split into n parts" on a large area · footer: "n go to testing, m
held back, k move to the next release"
**States:** loading · loaded · failed · empty ("Nothing to cut") · submitting · changed (notice)
**Data needed:** the release's issues with values; the waiting issues; the next version; the limit
**Test ids:** `CutRelease.NextVersionInput` · `CutRelease.TargetDateInput` · `CutRelease.WaitingList` ·
`CutRelease.AddWaitingButton` · `CutRelease.WarningList` · `CutRelease.IssueList` ·
`CutRelease.HoldBackCheckbox` · `CutRelease.ConfirmButton`
**Serves:** U1 · **Journeys:** J1

#### S2 — Release page, cut or closed (delta on F3's release page)

**Route:** `/projects/:projectId/releases/:releaseId` · **Actors:** Member, Manager · **Page type:**
grouped list
**Regions:** header (version, stack, state, cut by and when; readiness as F3) · filters (audience, area,
owner: Mine / Nobody / a person, search) with the total · one section per audience with its count; inside
it one group per release area with its count, "part n of m", its name and owner · rows: key, type,
title, the summary under it, assignee, suggested and proposed-area marks, tasks collapsed
**States:** loading · loaded · failed · stale · filtered to nothing ("No issue matches", **Clear**)
**Data needed:** the release's contents
**Test ids:** `ReleaseContents.AudienceFilter` · `ReleaseContents.AreaFilter` ·
`ReleaseContents.OwnerFilter` · `ReleaseContents.SearchInput` · `ReleaseContents.AreaGroup` ·
`ReleaseContents.OwnerSelect` · `ReleaseContents.PartNameInput` · `ReleaseContents.IssueRow` ·
`ReleaseContents.MoveToPartMenu`
**Serves:** U2, U3 · **Journeys:** J2, J3

An open release's page is F3's, with **Cut** for a Manager.

#### S3 — Board (delta on F4 S1)

**Cut** in the head of each stack's group in In release, for a Manager; disabled with "Nothing to cut"
when the group is empty.
**Test ids:** `ProjectBoard.CutButton`
**Serves:** U1 · **Journeys:** J1

#### S4 — Settings → Stacks (delta on F3 S1)

"Split an area with more than [9] issues" with **Never split**.
**Test ids:** `Stacks.AreaLimitInput` · `Stacks.NeverSplitCheckbox`
**Serves:** U4

### Rendering plan

All `csr`: the product is a Vite SPA behind sign-in (CLAUDE.md). The new cut route is `csr`.

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose |
|---|---|---|
| S1 | `GET /releases/{releaseId}/cut-preview` | the page |
| S1 | `POST /releases/{releaseId}/cut` | primary action |
| S1 | `POST /issues/{key}/release/include`, `PATCH /issues/{key}` | add a waiting issue |
| S2 | `GET /releases/{releaseId}/contents` | the page |
| S2 | `PUT /releases/{releaseId}/areas` | owner, part name |
| S2 | `PUT /releases/{releaseId}/issues/{key}/part` | move between parts |
| S4 | `GET`, `PUT /projects/{projectId}/settings` | the limit |

### Cross-cutting

**Density:** compact rows; a release of 100 issues is one scroll with collapsible audiences. Every
control works by keyboard. **Notification surface:** inline and toast. **Responsiveness:** a press is
acknowledged within 100 ms; a region still loading at 300 ms shows a skeleton.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, permissions | §3; `docs/specs/openapi.yaml` | unchanged |
| `Release`, `includeInRelease`, `updateIssue` | F3 spec | `Release` and `ReleaseSummary` gain `cutBy` |
| `SortingField`, the issue's values | F7 spec | read |
| `getProjectSettings`, `updateProjectSettings` | `openapi.yaml` | gain `releaseAreaLimit` |

### API-wide contract

Per §3.

### Endpoint map

| Service | Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|---|
| Tracker | Release cut | GET | `/releases/{releaseId}/cut-preview` | `getCutPreview` | `release:cut` | 200 |
| Tracker | Release cut | POST | `/releases/{releaseId}/cut` | `cutRelease` | `release:cut` | 200 |
| Tracker | Release contents | GET | `/releases/{releaseId}/contents` | `getReleaseContents` | `project:contribute` | 200 |
| Tracker | Release areas | PUT | `/releases/{releaseId}/areas` | `setReleaseArea` | `project:contribute` | 200 |
| Tracker | Release parts | PUT | `/releases/{releaseId}/issues/{key}/part` | `moveReleaseIssue` | `project:contribute` | 200 |

**Changed:** `Release`, `ReleaseSummary` (`cutBy`); `ProjectSettings`, `ProjectSettingsUpdate`
(`releaseAreaLimit`, integer 1–100 or null; optional in the update, where absent keeps the stored value
and null turns splitting off); `deleteIssue` (`422 release-frozen`).

### Shared schemas

| Schema | Fields |
|---|---|
| `ReleaseContents` | `releaseId`, `stackId`, `stackName`, `version`, `status`, `cutAt?`, `cutBy?: UserRef`, `areaLimit?`, `audiences[]` of `{id, name}` and `areas[]` of `{id, name}` (those present, in list order), `releaseAreas: ReleaseArea[]` (empty while open), `issues: ReleaseIssue[]` |
| `ReleaseArea` | `areaId?`, `part`, `name?`, `owner?: UserRef` |
| `ReleaseIssue` | `key`, `title`, `type: IssueTypeRef`, `priority`, `summary?`, `assignee?: UserRef`, `areaId?`, `audienceId?`, `part` (1 while open), `suggested: SortingField[]`, `proposedArea?`, `sortingPending`, `tasks[]` of `{key, title, type}` |
| `CutPreview` | `contents: ReleaseContents`, `nextVersion`, `targetingCount`, `waiting[]` of `{key, title, reason: MergeWaitingReason, stackId?}`, `inTesting[]` of `{releaseId, version}` |
| `CutInput` | `seenKeys[]`, `holdBack[]`, `nextVersion?`, `nextTargetDate?` |
| `CutResult` | `contents: ReleaseContents`, `next: Release` |
| `ReleaseAreaInput` | `areaId?`, `part`, `ownerId?`, `name?` — the owner and the name as they should now be |
| `ReleasePartInput` | `part` |

Every schema and inline object carries its `required` array; nullable members are required and nullable.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. **This feature:** `releaseId` exists, is visible,
then is in the right state (`## Error handling`); `ownerId` is a person with `project:contribute` on the
project; `areaId` with `part` names a part the release has, or for `setReleaseArea` an area with issues
in it; `name` is 1–60 characters or null; the unique part index is the concurrency backstop.

### Endpoints

#### GET `/releases/{releaseId}/cut-preview`
**Auth:** `release:cut`. **Acceptance:** AC2, AC4, AC5, AC18.
An open release only (`422 release-not-open`). `waiting` holds the project's live issues with a
`merge_waiting` mark whose stack is this one or none.

#### POST `/releases/{releaseId}/cut`
**Auth:** `release:cut`. **Acceptance:** AC1, AC3, AC6–AC8, AC11, AC12, AC16.
`CutInput` → `CutResult`. `seenKeys` are the keys of `contents.issues`; `holdBack` is a subset.
Errors, beyond the standard set: `409 release-changed`, `409 release-version-taken`,
`422 release-not-open`, `422 release-empty`.

#### GET `/releases/{releaseId}/contents`
**Auth:** `project:contribute`. **Acceptance:** AC9, AC10, AC14, AC17.
Any state. The issues are the counted set, ordered by audience, area, part, then number.

#### PUT `/releases/{releaseId}/areas`
**Auth:** `project:contribute`. **Acceptance:** AC11, AC13.
`ReleaseAreaInput` → `ReleaseArea`. A cut release only.

#### PUT `/releases/{releaseId}/issues/{key}/part`
**Auth:** `project:contribute`. **Acceptance:** AC13.
`ReleasePartInput` → `ReleaseContents`. A cut release only; `part` is a part of the issue's area or one
above its highest. A part left with no issue is removed with its name and owner.

### Pagination, filtering & sorting

A release's contents are one response: tens to a few hundred issues, filtered and counted by the client.

### Versioning & deprecation

Additive.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | all five | |
| `@tcms/cli` | all five | `release cut`, `release show`, `release area`, `release move-part` |
| `@tcms/mcp` | contents, areas, parts | `tcms_read_release` returns contents; `tcms_write_release` gains `set-area`, `move-part`. No cut: an assistant holds no `release:cut` |

### Open questions

None.

## Decisions from the interview

None: no direction question was open. Settled by the system plan and used as given: D7 (one open release
a stack; Open, Cut, Closed), D9 (cutting takes the open release as it stands), D10 (one Area list),
D16 (assistants do Member work), D22 (a release is tested area by area), D29 (versions freeze at the
cut), D34 (a merge can wait outside a release), D43 (a sorted value can be unconfirmed).

## Defaults taken

| Call | Practice it follows |
|---|---|
| An area over 9 issues is split into parts, each with an owner; the number is the project's and can be turned off. The system plan's assumption 15 left this to be asked here; it was decided because the team's own packs answer it and both the number and the parts can be changed | The team's release packs: at most nine tickets a section |
| A cut is not undone. The confirmation is the guard; a wrong cut is tested or, from F10, closed | The system plan's Open → Cut → Closed has no way back; reopening would have to merge two releases |
| Nothing missing blocks a cut: no area, no audience, unconfirmed values and unsorted issues are shown and counted | Release tools warn and let the release manager decide |
| An area starts with the owner it had in the stack's previous cut | Testers keep their areas; one click changes it |
| Any Member sets any area's owner | Small team; F1's Member does everything but settings |
| A held-back issue stays done, in the next release | Its code is merged; only the testing and shipping moves |
| A story and its tasks in one release are one issue to test, grouped by the story's area and audience | F3's counted set, so counts match readiness and burn-up |
| A cut release refuses deleting its issues | "The list is fixed" |
| Area, audience and summary stay correctable after the cut | Fixing a label is not changing what ships |
| The confirmation offers to add a waiting issue | The Manager is where the decision is needed |
| An empty cut, and a cut of a list that changed underneath, are refused | A tester should get what the Manager saw |
| The next version is proposed and editable at the cut; no target date unless typed | F3's proposal; D21's date is optional |
| A stack may have several releases in testing | Fixes land while the previous version is still tested |
| Audiences and areas are ordered as their lists are; issues by number | The lists are the team's own order |
| No notification is sent at the cut | Not asked; a channel event can be added, and F14 shows what waits on a person |

## Engineering calls

- **The list is frozen by F3's rules plus a refused delete; the page is read live**, not from a snapshot.
- **The cut locks the release row for update, and every write that puts an issue into an open release
  locks it for share and looks again once if it stopped being open**: a merge arriving during a cut
  lands in the new release, never in the cut one.
- **The request names the issues it showed (`seenKeys`)** instead of a version number: what matters is
  the set, and a title edit must not refuse a cut.
- **The old release is saved as `CUT` before the next is inserted**, inside one transaction, because the
  one-open-release index is checked row by row.
- **A part is stored on the issue beside the area it was given in**, so a corrected area needs no hook in
  the issue's writers.
- **The split is a pure function** of the issues and the limit.
- **Counts, filters and search happen in the browser** over one response.
- **The limit is a column of `project_settings`**, edited through the existing settings endpoint.
- **No new permission key**: `release:cut` (seeded, Manager) cuts; `project:contribute` does the rest.
- **One migration, `V26`**, additive; later features continue from `V27`.
