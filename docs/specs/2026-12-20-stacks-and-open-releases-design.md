# Stacks, each with one open release — Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F3

## Goal

A new project starts with one stack, "Main", and its open release `1.0.0`, so a single-product team
works straight away. A project's Manager renames it and says which separately released parts its product has — Backend, Frontend,
Mobile, whatever the project needs. Each of these **stacks** always has exactly one **open release**,
with a version the product proposes and any Member can change, an optional target date and a
description. A person, an assistant or a CI credential tags an issue with a stack, plans it for its
stack's open release ahead of time (its **target release**), and places it **in the release** when its
work is in. The release list shows every stack's open release first, then its cut and closed ones.
The roadmap, the release calendar and the release burn-up keep working, re-based on the new model
(system plan D21). Today's two states, Planned and Released, are replaced by Open, Cut and Closed;
this feature builds Open, and the cut (F8) and closing (F10) add the other two transitions.

**Out:** the board and its In release column (F4); a merged pull request placing an issue (F5); AI
choosing the stack (F7); cutting (F8); shipping together (F9); testing and closing (F10). Hotfix or
parallel release lines beside the one open release are not modelled (system plan D7); a hotfix is the
open release cut early with the issues it needs (F8's "push single issues to the next release").

**Builds on:** F1 (plan 034): `project:settings` (Manager) manages stacks; `issue:write` (Members,
assistants, CI credentials) sets an issue's stack and release; `project:contribute` (Members,
assistants) reads and edits releases and reads the roadmap, calendar and burn-up; `project:read`
(everyone on the project, CI included) reads the stack list. F2 (plan 035) is untouched. System plan
§3's Stack, Release and Repository; D5 (rebuild: no release row is carried over), D7, D21, D25 (.NET).

## Architecture

Nothing new at the system level: stacks and releases live in the tracker module's release folder
(`Tcms.Tracker`, `Release/`), the repository's stack hint in `Tcms.Project`, burn-up in
`Tcms.Reporting`, result ingestion in `Tcms.Execution`. Cross-module reads keep going through the
existing projections (`issue_fact`, `ReleaseFacts`, `DeliveryFacts`) and `CompanyScopedEvent`s; no new
foundation dependency.

**Approach chosen.** Three were weighed:

1. **(Chosen) Stack as its own table; the release keeps one row per version with a `stack_id`; an
   issue keeps one `release_id` and gains `release_included_at`** — null while the issue only targets
   the release, set once it is in. One column answers "which release", one answers "planned or in",
   and every existing reader of `issue.release_id` keeps a meaning (scope) without change.
2. Stack as a classification value (the existing project classification lists). Rejected: a stack
   owns releases, a version sequence and repositories; a label list cannot carry an invariant like
   "exactly one open release".
3. A join table `release_issue` with a state column. Rejected: an issue is in at most one release at
   a time (system plan D7), so the table models a many-to-many that does not exist, and every reader
   of `issue.release_id` would move to a join.

## Components

### Stacks (`Tcms.Tracker` `Release/`)

- `Stack` entity: name (1–40 chars, unique per project case-insensitively), position, archived time.
- **Default:** every new project is created with one stack "Main" and its open release `1.0.0`
  (seeded with the project's other defaults); every existing project gets the same in the migration.
  It is an ordinary stack: renamed, archived or deleted like any other.
- `StackService`: add (with an optional first version, default `1.0.0`; opens the first release in
  the same transaction), rename, reorder, archive, unarchive, delete. Archive is refused while the open
  release holds any issue or any release of the stack is Cut; archiving deletes the empty open release,
  unarchiving opens a new one with the next version. Delete is refused once any issue has ever carried
  the stack (it is tested against issues and releases, deleted ones included) — the Manager archives
  instead.
- Every change records an audit row and raises `StackChanged` (`CompanyScopedEvent`).

### Releases (`Tcms.Tracker` `Release/`)

- `Release` gains `StackId`, `Status` ∈ {Open, Cut, Closed}, `CutAt`, `ClosedAt`; loses `ReleasedAt`.
  The publish operation is removed (F8 adds the cut with `release:cut`).
- `ReleaseService.Update`: version, target date, description; version and target date only while
  Open (a cut release's version is what testers and CI were told). Version stays unique within the
  stack.
- `NextVersion` (pure function, F8 reuses it at the cut): a dotted numeric version
  (`MAJOR.MINOR[.PATCH…]`, an optional `v` prefix and pre-release/build suffix) becomes
  `MAJOR.(MINOR+1).0…` with the same segment count and prefix and without the suffix; a single number
  `7` becomes `8`; anything else becomes `<previous>-next`. When the result is already taken in the
  stack it bumps again.
- Releases are no longer created or deleted by hand: a stack's open release exists from the stack's
  creation (create and delete operations are removed from the contract).
- `ImportReleasesAsync` (Jira and Azure DevOps imports): a released source version becomes a Closed
  release (`closed_at` = import time) in the project's archived stack "Imported", created on first
  need; an unreleased one creates no release, its issues arrive with no stack and no release, and the
  import run's report lists the version names.

### Issues (`Tcms.Tracker`)

- `Issue` gains `StackId` (nullable) and `ReleaseIncludedAt`.
- Rules, all enforced in `IssueService` and refused with `422` and a named `type`:
  - an Epic-level issue carries no stack and no release (`epic-has-no-stack`);
  - an archived stack cannot be set (`stack-archived`);
  - a release can be set only when the issue has a stack, and only that stack's **open** release
    (`release-needs-stack`, `release-not-open`, `release-wrong-stack`);
  - an issue in a Cut or Closed release cannot change its stack or release (`release-frozen`) — F10
    owns what a failed issue does;
  - changing the stack of an issue that targets or is in an open release moves it to the new stack's
    open release, keeping target or in; clearing the stack clears the release.
- Placing in the release: `include` sets `ReleaseIncludedAt` (and the target release to the stack's
  open release when it had none); `exclude` clears it and keeps the target. Both are `issue:write`, so
  a person, an assistant or a CI credential can do them; F5 calls the same operation at merge.
- The issue's history records each stack, target and include change, as today's field changes.

### Repositories (`Tcms.Project`)

- `project_repository` gains an optional `stack_id`: the stack its code ships in. A hint only (system
  plan assumption 13): F5 and F7 read it; the issue's stack is what counts. Set on the existing
  Repositories settings page.

### Readers re-based (D21)

- **Readiness** (until F10 replaces it) and **burn-up** share one counted set: every non-epic issue
  whose `release_id` is the release and whose parent is not in the same release (a story and its own
  tasks in one release count once). Scope = targeting + in; done = in. Burn-up's scope line steps on
  `release_assigned_at` as today; its done line steps on `release_included_at`.
- **Test results** find their release by version text as today (`ReleaseFacts`), plus an optional
  stack name posted with the result. A result naming stack and version counts for that release; a
  result naming only a version counts for the one release of that version when exactly one stack has
  it, and for none when several do — the release's readiness then shows "results posted without a
  stack" with their count, so the team adds `--stack` to its CI.
- **Roadmap**: one lane per active stack, each release drawn at its date — Open at its target date
  (a point with no bar; absent when it has none), Cut at its cut time, Closed at its closed time. Each
  release lists the epics with at least one descendant issue targeting or in it. "Unscheduled" holds
  epics none of whose issues targets or is in any release, plus epics with no dates, as today.
- **Release calendar**: an open release on its target date, a cut release on its cut day, a closed
  release on its closed day, each marked with its stack's name.
- **Project overview**: "Next release" becomes one line per active stack: its open release's
  version, target date and in / targeting counts.

### Web app

- **Settings → Stacks** (new; Manager): list in order with drag or keyboard reorder, add (name and
  first version), rename, archive / unarchive, delete (offered only when allowed).
- **Settings → Repositories**: a Stack column and picker.
- **Releases** (list): grouped by stack in stack order; each group shows the open release first
  (version, target date, description, in / targeting counts, readiness meter), then Cut, then Closed
  newest first. Filters: stack, state. Archived stacks are shown collapsed at the end. With no stack,
  an empty state says "Add your first stack in Settings → Stacks" (a link for a Manager; the sentence
  alone for others) — reached only after a Manager removes the default. "New release" and "Mark released" are gone.
- **Release detail**: edit version, target date, description while Open (`project:contribute`); two
  lists — In the release, Targeting — with "Move in" / "Move out" per issue (`issue:write`); readiness
  as today.
- **Issue detail and new issue**: a Stack picker (hidden for epics; active stacks only; "None"); a
  Release field showing the stack's open release with "Targeting" or "In the release" and the action to
  switch, or the frozen release's name read-only.
- **Roadmap, calendar, burn-up, project overview**: as above. Labels for the three states live in
  `lib/labels.ts`.

### Command line and MCP

- CLI: `tcms stack list`; `tcms stack add|rename|archive|unarchive|delete` (Manager);
  `tcms issue create|edit --stack NAME|none`; `tcms issue edit --release target|in|none`;
  `tcms release list [--stack NAME] [--state open|cut|closed]`; `tcms release show STACK VERSION` (and
  `STACK` alone for its open release); `tcms release edit STACK [VERSION] --version|--date|--description`;
  `tcms result post … --stack NAME`. `release create` and `release publish` are removed.
- MCP: `tcms_read_release` takes `stack` (and `version`, defaulting to the open release) and lists the
  project's stacks when called with neither; `tcms_write_release` keeps only `update`;
  `tcms_write_issue` takes `stack` (name or null) and `release` (`target`, `in` or null); the results
  tool takes `stack`. An assistant setting a stack or release is the same `issue:write` call a person's
  is.

## Data flow

1. **A Manager adds a stack** → `POST /projects/{id}/stacks {name, firstVersion?}` → one transaction
   inserts the stack and its open release (`OPEN`, version `firstVersion ?? 1.0.0`) → `201` with both.
2. **A Member tags and plans an issue** → `PATCH /issues/{key} {stackId, release: "TARGET"}` → service
   resolves the stack's open release → `issue.release_id` set, `release_included_at` null →
   `IssuesChanged` → `IssueFactProjection` stamps `release_assigned_at`.
3. **Work lands** → a person or assistant `POST /issues/{key}/release/include` (F5's merge will call
   the same operation) → `release_included_at = now` → projection stamps it → burn-up's done line and
   readiness count it.
4. **CI posts results** → `POST …/results {releaseVersion, releaseStack?}` → stored as text on the run
   → readiness matches on (stack, version) or on a version unique across stacks.
5. **The cut (F8, later)** → the release becomes `CUT` with `cut_at`; issues only targeting move to the
   next open release made with `NextVersion`. F3 builds the columns, the partial unique index and
   `NextVersion`, not the transition.

## Error handling

| Case | Answer |
|---|---|
| Stack name taken in the project (any case) | `409 stack-name-taken` |
| Version taken in the stack | `409 release-version-taken` |
| Archive with issues in the open release, or a cut release | `409 stack-in-use`, naming the count / the cut version |
| Delete a stack that ever carried an issue | `409 stack-has-history`; the message says to archive |
| Stack on an epic; archived stack; release without stack; release not open; release of another stack | `422` with the `type` named under Components |
| Change an issue's stack or release while it is in a cut or closed release | `422 release-frozen` |
| Edit version or target date of a cut or closed release | `422 release-frozen` |
| Two people add the same stack name at once | the unique index refuses the second with `409` |
| Two open releases for one stack (any path) | the partial unique index refuses; a `500` here is a defect |
| A Member (not Manager) manages stacks; a CI credential edits a release | `403` |
| A stack or release of another project or company | `404` |

## Testing

- **API acceptance tests** (`backend/tests/Tcms.IntegrationTests`, `Acceptance/Stacks/`): every AC the
  API can observe, against Postgres through Testcontainers, with each role and credential.
- **Unit tests**: `NextVersion` over its table of inputs; the issue rules as a decision table.
- **Schema**: `SchemaConventionTests` covers `stack` (company first, forced RLS); a test proves the
  partial unique index refuses a second open release.
- **Web**: Vitest + RTL journey tests for Settings → Stacks, the issue's stack and release fields, the
  release list and detail, roadmap and calendar; contract conformance through the fixtures.
- **Packages**: CLI and MCP tests for the new and changed commands and tools.
- No browser e2e suite exists in the repository; the gate task walks J1–J4 by hand on a local stack.

## Acceptance criteria

- **AC1** — A Manager adds a stack named "Backend"; it appears in Settings → Stacks and on the release
  list with an open release `1.0.0`. Adding it with first version `4.2.0` gives an open release
  `4.2.0` instead.
- **AC2** — A Member, an assistant and a CI credential cannot add, rename, reorder, archive or delete a
  stack (refused); a Manager can.
- **AC3** — Adding a stack whose name differs from an existing one only in capitals is refused, and no
  second stack appears.
- **AC4** — A new project has one stack, "Main", with an open release `1.0.0`. When a project has no
  active stack (its Manager deleted or archived them all), its release list says to add one in
  Settings → Stacks.
- **AC5** — Every active stack has exactly one open release at every moment: after adding, renaming,
  reordering, unarchiving, and when two requests race to add releases.
- **AC6** — A Member sets the stack of a story, task, bug, spike or sub-task, and clears it; setting a
  stack on an epic is refused.
- **AC7** — An assistant and a CI credential set and clear an issue's stack the same way a Member does.
- **AC8** — An issue with no stack cannot be given a release; an issue with a stack can target only
  its stack's open release.
- **AC9** — An issue targeting Backend's open release shows "Targeting" on the issue and is listed
  under Targeting on the release; moving it in shows "In the release" and lists it under In the
  release; moving it out returns it to Targeting.
- **AC10** — Changing a targeting or included issue's stack from Backend to Frontend moves it to
  Frontend's open release, keeping Targeting or In; clearing its stack removes it from the release.
- **AC11** — A Member edits the open release's version, target date and description; the version
  `2.4.0` is refused when Backend already has `2.4.0`, and accepted when only Frontend does.
- **AC12** — `NextVersion` proposes `2.5.0` after `2.4.0`, `v3.1` after `v3.0`, `2.5.0` after
  `2.4.1-rc.1`, `8` after `7`, `nightly-next` after `nightly`, and skips a version already taken in the
  stack.
- **AC13** — A Manager renames a stack; its releases, issues and repositories keep it under the new
  name.
- **AC14** — A Manager archives a stack whose open release is empty and none of whose releases is cut;
  it disappears from issue pickers and the release list's main groups, its
  releases stay readable, and issues still tagged with it keep showing it. Archiving while the open
  release holds an issue is refused with the count.
- **AC15** — Unarchiving a stack opens a new release with the version after its last one.
- **AC16** — A stack that never carried an issue can be deleted with its empty open release; deleting
  one that did is refused and the Manager is told to archive it.
- **AC17** — The release list shows each stack with its open release first, then cut, then closed
  releases newest first, filters by stack and by state, and offers no "New release" or "Mark
  released".
- **AC18** — A release's readiness and burn-up count every non-epic issue targeting or in it, once
  per story even when the story's own tasks are in the same release; burn-up's done line rises when an
  issue is moved in.
- **AC19** — CI posts results for `--stack Backend --release 2.4.0`; they count for Backend 2.4.0 and
  not for Frontend 2.4.0. Results naming only `2.4.0` count when one stack has that version and, when
  two do, count for neither and the readiness shows how many arrived without a stack.
- **AC20** — The roadmap shows one lane per active stack with each open release at its target date and
  the epics whose issues target or are in it; an open release with no target date is listed in its
  lane without a date. The calendar shows open releases on their target dates, each with its stack's
  name.
- **AC21** — The project overview shows, for each active stack, its open release's version, target
  date and how many issues are in it and targeting it.
- **AC22** — A Manager sets a repository's stack on the Repositories page; the repository shows it.
- **AC23** — From the CLI and MCP, a person's assistant lists stacks, sets an issue's stack, targets
  the open release, moves an issue in, and reads a release by stack and version; a Manager's CLI adds
  and archives a stack.
- **AC24** — No stack, release or issue of another company, or of a project the caller holds no grant
  on, can be read or changed (`404`).
- **AC25** — Importing from Jira or Azure DevOps puts every released version into an archived stack
  named "Imported" as a closed release holding its issues; issues of unreleased versions arrive with
  no stack and no release, and the import's report lists those versions.

## Data model

### Builds on

`release` (`V6`), `issue.release_id` (`V6`), `issue_fact` (`V3`), `project_repository` (`V8`),
`test_run.release_version` (`V1`), in the .NET tree's `backend/db/migrations/`. F1 takes `V16`, F2
`V17`–`V18` (system plan D17, D19); this feature takes **`V19`** (schema) and **`V20`** (data, then
`NOT NULL`).

### Conventions

`company_id` first on every table, index and uniqueness constraint; forced RLS with the exact
predicate of `V1`; UUIDv7 ids; `created_at/by`, `updated_at/by`, `lock_version` as `release` has.
Entities re-scaffolded from the migrated database, never hand-edited (plan 025 D16).

### Tables

#### `stack` — new

| Column | Type | Rule |
|---|---|---|
| `id` | `uuid` PK | |
| `company_id` | `uuid` NOT NULL FK `company` | RLS |
| `project_id` | `uuid` NOT NULL FK `project` ON DELETE CASCADE | |
| `name` | `text` NOT NULL | 1–40 chars, `CHECK` |
| `position` | `integer` NOT NULL | order in the project, from 0 |
| `archived_at` | `timestamptz` | null = active |
| audit columns, `lock_version` | | as `release` |

`uq_stack_name (company_id, project_id, lower(name))`; `ix_stack_project (company_id, project_id,
position)`. `ENABLE` + `FORCE ROW LEVEL SECURITY`, policy as `V1`'s; grants to `tcms_app` as `V1`'s.

#### `release` — changed

- `stack_id uuid` FK `stack` ON DELETE CASCADE — nullable in `V19`, `NOT NULL` in `V20`.
- `status` `CHECK` becomes `('OPEN','CUT','CLOSED')`, default `'OPEN'`.
- `released_at` dropped; `cut_at`, `closed_at timestamptz` added, with
  `CHECK ((status = 'OPEN') = (cut_at IS NULL))` and `CHECK ((status = 'CLOSED') = (closed_at IS NOT NULL))`.
- `uq_release_version` replaced by `uq_release_stack_version (company_id, stack_id, lower(version))`.
- `uq_release_open_per_stack (company_id, stack_id) WHERE status = 'OPEN'` — the "exactly one" half
  the database can hold; "at least one" is the service's, tested by AC5.

#### `issue` — changed

- `stack_id uuid` FK `stack` ON DELETE RESTRICT, nullable; `ix_issue_stack (company_id, project_id, stack_id)`.
- `release_included_at timestamptz`: null with a `release_id` = targeting; set = in the release.
  `CHECK (release_included_at IS NULL OR release_id IS NOT NULL)`.

#### `issue_fact` — changed

- `stack_id uuid`, `release_included_at timestamptz` — projected by `IssueFactProjection`, the one
  writer.

#### `project_repository` — changed

- `stack_id uuid` FK `stack` ON DELETE SET NULL, nullable.

#### `test_run` — changed

- `release_stack text`, nullable: the stack name CI posted, kept as text like `release_version`.

### Migrations

- **`V19__stacks.sql`** — `stack`; `tcms_seed_project_defaults` restated from its latest definition
  with the "Main" stack and its open release added; the nullable columns above; the new `CHECK`s and indexes; the old
  `release` status `CHECK`, `released_at` and its `CHECK`, and `uq_release_version` dropped.
- **`V20__release_rebuild.sql`** — `DELETE FROM release` (D5: no release is carried over; issues fall
  to no release by `ON DELETE SET NULL`, test runs keep their version text), a "Main" stack and its
  open release `1.0.0` for every existing project, then `ALTER COLUMN stack_id SET NOT NULL`. Comment cites system plan D5.

### Ownership

`stack`, `release` and `issue`'s new columns: tracker. `issue_fact`: tracker writes, reporting reads.
`project_repository.stack_id`: project. `test_run.release_stack`: execution.

### Routed to data-architect

The two migrations, the partial unique index, and the RLS block for `stack`.

## Experience

### Actors and tasks

- **Manager**: sets up and maintains the stack list; sets repositories' stacks.
- **Member and assistant**: tag issues, plan them, move them in, keep the open release's version and
  date right, read the release list, roadmap, calendar and burn-up.
- **CI credential**: tags issues it files, moves an issue in, posts results naming stack and version.

### Journeys

- **J1 — Set up stacks.** Manager → Settings → Stacks → Add "Backend" (first version 2.4.0) → Add
  "Frontend" → drag Frontend above Backend → Releases shows two groups, each with its open release.
- **J2 — Plan and land work.** Member opens an issue → Stack: Backend → Release: Targeting Backend 2.5.0
  → later "Move in" → release detail lists it under In the release; burn-up's done line rises.
- **J3 — Keep the open release right.** Member opens Backend's open release → changes version to 3.0.0
  and sets a target date → roadmap and calendar show it on that date.
- **J4 — Retire a stack.** Manager archives "Mobile" with an empty open release → it leaves pickers and
  the main release groups; its old releases stay under "Archived stacks".

### Screens

- **S1 — Settings → Stacks** (new, Manager): ordered list (name, open release version, issue count,
  state); Add dialog (name, first version, default `1.0.0`); row menu: Rename, Archive / Unarchive,
  Delete (shown only when allowed). Rename warns that CI results naming the old name stop matching
  until CI is changed. Non-Managers do not see the page in the subnav.
- **Delta — Repositories settings**: Stack column with a picker (active stacks, "None").
- **Delta — Release list**: groups by stack as above; empty state per AC4.
- **Delta — Release detail**: editable header while Open; In the release / Targeting lists with
  Move in / Move out; read-only once Cut or Closed.
- **Delta — Issue detail, new issue**: Stack picker; Release field and its action.
- **Delta — Roadmap, calendar, burn-up figure, project overview**: as in Components.
- Removed: `/projects/:projectId/releases/new` (redirects to the list) and the "Mark released" button.

### Rendering plan

All screens stay client-rendered React routes inside the existing shell, data through TanStack Query
hooks in `src/api/queries/` with keys from the one `keys.ts` factory; the release list, roadmap and
calendar read the same `releases` and `stacks` queries, so an edit in one invalidates all. Filters
(stack, state) live in the URL. Each region renders through `DataRegion`; labels for `ReleaseStatus`
in `lib/labels.ts`. Permission-dependent controls read `lib/permissions.ts`.

### Screen ↔ endpoint matrix

| Screen | Reads | Writes |
|---|---|---|
| Settings → Stacks | `GET /projects/{id}/stacks?includeArchived=true` | stacks `POST`, `PATCH`, `DELETE`, `PUT …/order`, `POST …/archive`, `…/unarchive` |
| Repositories | repositories, stacks | `PATCH` repository `stackId` |
| Release list | `GET /projects/{id}/releases`, stacks | — |
| Release detail | `GET /releases/{id}`, its issues, readiness | `PATCH /releases/{id}`; `POST /issues/{key}/release/include`, `…/exclude` |
| Issue detail / new | issue, stacks, the stack's open release | `POST /issues`, `PATCH /issues/{key}` |
| Roadmap, calendar, overview, burn-up | roadmap, releases, burn-up | — |

## API surface

### Endpoint map

| Operation | Method and path | Key | Notes |
|---|---|---|---|
| listStacks | `GET /projects/{projectId}/stacks` | `project:read` | `?includeArchived`; each with its open release (`id`, `version`) |
| createStack | `POST /projects/{projectId}/stacks` | `project:settings` | `{name, firstVersion?}`; `201` stack with open release; `Idempotency-Key` |
| updateStack | `PATCH /stacks/{stackId}` | `project:settings` | `{name}` |
| reorderStacks | `PUT /projects/{projectId}/stacks/order` | `project:settings` | `{stackIds: [...]}`, every active stack once |
| archiveStack | `POST /stacks/{stackId}/archive` | `project:settings` | `409 stack-in-use` |
| unarchiveStack | `POST /stacks/{stackId}/unarchive` | `project:settings` | opens the next release |
| deleteStack | `DELETE /stacks/{stackId}` | `project:settings` | `409 stack-has-history` |
| listReleases (changed) | `GET /projects/{projectId}/releases` | `project:contribute` | `?stackId`, `?status`; ordered by stack position, then Open, Cut, Closed, newest first |
| getRelease / updateRelease (changed) | `GET`, `PATCH /releases/{releaseId}` | `project:contribute` | `PATCH` takes `version`, `targetDate`, `description`; `422 release-frozen` |
| includeInRelease | `POST /issues/{key}/release/include` | `issue:write` | sets in; targets the open release first if none |
| excludeFromRelease | `POST /issues/{key}/release/exclude` | `issue:write` | back to targeting |
| createIssue / updateIssue (changed) | `POST /issues`, `PATCH /issues/{key}` | `issue:write` | `stackId` (nullable), `release: TARGET \| NONE` (in is the include operation) |
| updateRepository (changed) | `PATCH` repository | `project:settings` | `stackId` (nullable) |
| postResults (changed) | the results ingestion operation | `result:submit` | `releaseStack` (nullable text) |
| getRoadmap, getBurnUp (changed) | as today | as today | shapes below |
| — removed | `POST /projects/{projectId}/releases`, `DELETE /releases/{releaseId}`, `POST /releases/{releaseId}/publish` | | create and delete are automatic; publish becomes F8's cut |

### Shared schemas

- `Stack {id, projectId, name, position, archivedAt?, openRelease: ReleaseRef?, issueCount}` —
  `openRelease` null only while archived.
- `ReleaseStatus` enum becomes `OPEN | CUT | CLOSED`.
- `Release` and `ReleaseSummary` gain `stackId`, `stackName`, `cutAt`, `closedAt`, `includedCount`,
  `targetingCount`; lose `releasedAt`.
- `Issue` gains `stackId`, `stack: {id, name}?`, `releaseState: TARGETING | IN | null`.
- `ReadinessSummary` gains `resultsWithoutStack: integer`.
- `RoadmapView` becomes `{lanes: [{stack, releases: [{release, epics}]}], unscheduled}`.

Every new schema and every inline object carries its `required` array.

### Validation & error contract

`application/problem+json` with the `type` values in Error handling; `409` and `422` carry the
conflicting name, version or count in `detail`.

## Decisions from the interview

- Scope of F3 as framed → confirmed by the owner → closes *scope*.
- Which issues carry a stack → optional on every non-epic issue, required to be in a release; epics
  never → closes *who carries a stack*; opens *what an untagged issue does in a release* (refused).
- How a new project starts → ~~**no stacks**; the Manager adds the first~~ → superseded 2026-12-20 by
  the owner (relayed): never ask "a default, or configurable?" — seed a default that can be changed. A
  new project starts with one stack "Main" and its open release `1.0.0` → closes *seed*; the empty state
  stays for a project whose Manager removed every stack.
- How an open release gets its version → proposed by bumping the previous one, editable by Members
  until the cut → closes *naming*; opens *uniqueness across stacks*.
- What the roadmap, calendar and burn-up do → re-based on the open release's optional target date
  (system plan D21, answered 2026-12-16 as Q3) → given.
- The owner then directed (2026-12-20) that every remaining question — scope before merge, version
  uniqueness, removing a stack, the release list — follow standard release practice and stay flexible,
  decided by the session; they are the first five calls below.

## Engineering calls — made without asking, for review

- **An issue can target its stack's open release before its work is in** (a fix version, in common
  tracker terms): it counts as scope, not done, and the burn-up keeps a real scope line. At the cut an
  issue still only targeting moves to the next open release (F8 implements it).
- **A version is unique within its stack, not across the project**: Backend and Frontend both start at
  `1.0.0` without friction. CI may name the stack with its results; a version alone still works while
  only one stack has it.
- **A stack is renamed freely, deleted only if it never carried an issue, archived otherwise**:
  nothing that shipped is ever lost, and an unused stack leaves every picker.
- **The release list is one page grouped by stack**, open release first, then cut, then closed,
  filterable by stack and state: each stack's present state is visible at a glance.
- **Release versions and target dates freeze at the cut**: testers and CI were told that version; F10
  decides what a failed issue may change.
- **The counted set is every non-epic issue in or targeting the release, once per story**: tasks
  carry the stacks now, so the old story-level-only rule would count nothing in a stack's release.
- **Moving an issue to another stack moves its release with it**, keeping targeting or in; it never
  leaves an issue in a release of a stack it no longer has.
- **"In the release" is a timestamp on the issue, not a status**: F4 maps its In release column onto
  it and F5 sets it at merge, so the board's workflow and the release's membership cannot disagree.
- **Releases are no longer created, deleted or published by hand**: each stack's open release is made
  with the stack, and publish becomes F8's cut. Between F3 landing and F8 landing, an open release
  cannot advance — accepted because the features are built in sequence and nothing ships before F8.
- **Imported versions land in an archived "Imported" stack, closed**: an import cannot know which
  stack a Jira version belongs to, and an unreleased one would be a second open release. Released
  history is kept and readable; unreleased work is listed for a person to tag.
- **Existing release rows are deleted by the migration** (system plan D5): issues lose their release,
  test runs keep their version text.
- **Two migrations, `V19` schema and `V20` delete-then-`NOT NULL`**, as plan 035 D9 split schema and
  data; later features continue from `V21`.
- **Test results stay matched on text** (version, plus stack name when given), as `ReleaseFacts`
  decided: CI passes strings and always will. Renaming a stack therefore stops matching results that
  named the old name — shown by the "without a stack / unmatched" count, and the reason a rename warns.
- **A new project gets one stack, "Main", with open release `1.0.0`** (owner, relayed 2026-12-20:
  seed a default that can be changed): it works at once for a single-product team, and a Manager
  renames it or adds Backend, Frontend, Mobile.
- **A stack name is at most 40 characters and unique per project in any case**: it is shown in lane
  headers, pickers and CLI arguments.
- **Stack management is `project:settings`; tagging, targeting and moving in are `issue:write`;
  reading and editing releases is `project:contribute`; reading the stack list is `project:read`** —
  F1's keys, so a CI credential can tag the issues it files but cannot read the release plan.
