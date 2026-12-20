# Issue Sorting Design — area, audience, stack and plain summary

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F7

Written in a queued session with no direction question asked: review `## Defaults taken` and
`## Engineering calls`, the first three defaults most of all. Code cited here is on `master` (the .NET
backend, `backend/src/Tcms.<Module>/`). Stacks (F3, plan 036), merged pull requests (F5, plan 038) and
AI jobs (F6, plan 039) are not built there yet: this feature builds on their specs.

## Goal

When an issue is created or changes it gets an area, an audience, a stack and one plain line saying what
changed, without anyone typing them. A person or their assistant can set or correct each one by hand,
and a person confirms what they have checked. Where no AI is connected, everything works by hand.

In: the project's one Area list, replacing the Feature classification on test cases; the audience list;
AI sorting new and changed issues; AI proposing a new area for a Manager to accept; the plain summary;
marking what a person has confirmed. Out: grouping a cut release by them (F8); mapping test cases by
area (F12); board filters or card changes; AI suggesting audiences or new stacks.

Words used below (`docs/business-model/glossary.md`): **sorting** is filling these four values;
**suggested** is a value no person has confirmed; a **proposed area** is a name AI offers that is not yet
in the list.

## Architecture

```mermaid
flowchart LR
    person[Person or assistant] -->|create or edit an issue| api[.NET API, Tracker]
    api -->|issue_sort_requested| assist[Tcms.Assist]
    assist -->|one job per project| job[(AI job issues.sort)]
    runner[Gateway: server agent or a Member's key] -->|claims| job
    runner -->|MCP tcms_write_sorting: take, apply| mcp[packages/mcp]
    mcp --> api
    assist -->|issues_sorted| api
```

- **The lists are classification dimensions.** Area is today's per-project Feature dimension renamed and
  made flat; Audience is a second per-project dimension. Both are edited where classification is edited
  today, by a Manager.
- **The issue holds the four values** and, for each, whether a person confirmed it.
- **One AI job per project** sorts whatever is waiting, up to 20 issues a run. With no server agent it
  waits on the AI work page and any Member runs it on their key (D2).
- **AI writes only through one tool** (D3), which refuses to change what it may not change.

## Components

| Unit | Where | Does | Depends on |
|---|---|---|---|
| Lists | `Tcms.Project` | Dimension `area` and `audience`, seeded per project; `appliesTo` says whether a dimension classifies cases, issues or both | `classification_dimension`, `classification_value` |
| Case classification | `Tcms.Repository` | Accepts only dimensions that apply to cases; filters and dashboard say Area | the vocabulary |
| Issue values | `Tcms.Tracker` | Stores area, audience, summary and the confirmed marks; hand edits; confirm; history | `Tcms.Project` |
| Sorting | `Tcms.Tracker` | What is waiting, the batch handed to a run, applying its answers under the rules, area proposals, "sort unsorted issues" | the outbox |
| Job kind `issues.sort` | `Tcms.Assist` | Enqueues one job per project on request; instructions; allowed tool; says when a run ended | `IAiJobs` (F6) |
| Tool `tcms_write_sorting` | `packages/mcp` | `take` and `apply` | the API |
| Screens | `frontend/` | Values and confirm on the issue; lists and proposals in classification settings; "Sort unsorted issues" on AI work | the API |

## Data flow

**An issue is created or changes.**

An issue is **waiting** while `sort_requested_at` is set and fewer than three runs have taken it; that is
what `sortingPending` reports and what counts as remaining.

1. The Tracker saves the issue, sets `sort_requested_at` and, in the same transaction, raises
   `tracker.issue_sort_requested` `{projectId}`. A request comes from: a create; a change of title,
   description, acceptance criteria, type or parent; a delivering pull request merging (F5). A status
   move, a comment or a rank change does not.
2. `Tcms.Assist` handles it: with AI on, it enqueues `issues.sort` (dedupe key `sort`, unattended, asked
   by nobody). One open job per project, however many issues wait.

**A run.**

1. The server agent claims the job, or a Member runs it on their key (F6).
2. The model calls `tcms_write_sorting` `take`: it gets the area names, pending proposal names,
   audience names, stack names, and up to 20 waiting issues (key, revision, type, title, description cut
   at 4,000 characters, acceptance criteria, parent title, delivering pull request titles, and for each
   field whether it may be filled).
3. It calls `apply` with one answer per issue. The API applies each field under the rules below and
   answers what it set, proposed and skipped, with the reason.
4. When the run ends `DONE`, `Tcms.Assist` raises `assist.issues_sorted` `{projectId}`; if issues still
   wait, the Tracker raises `issue_sort_requested` again.

**What sorting may write.**

| Field | Filled when | Never when |
|---|---|---|
| Area | no person confirmed it; a live area name matches | the name matches none: it becomes `proposedArea` and the area stays as it was |
| Audience | no person confirmed it; the name is a live audience | |
| Stack | the issue has none, no person cleared it, it is not an epic | a stack is already set, by anyone |
| Summary | no person confirmed it | |
| Any | | the issue is in a cut or closed release, or deleted |

Sorting never puts an issue into a release: a merge waiting for a stack (F5, `NEEDS_STACK`) stays
waiting after sorting gives it one.

**By hand.** `PATCH /issues/{key}` takes `areaId`, `audienceId`, `summary` (and F3's `stackId`). The
same value or a new one, sent by a signed-in person, marks that field confirmed; sent with any token
(an assistant, CI, a command line) it marks it suggested. A value a person clears is confirmed empty, so
sorting leaves it empty. An explicit edit may change a confirmed value; sorting may not. **Confirm** marks all of an issue's suggested values confirmed, for a signed-in person
only.

**A proposed area.** It stays on the issue and in the project's proposals list until a Manager accepts
it (adding the area, under that name or a corrected one, or choosing an existing area) or dismisses it.
Accepting sets the area on every issue carrying the same name (compared without case); they stay
suggested. Anyone on the project may instead give one issue an existing area, which clears its proposal.

## Error handling

| Case | What happens |
|---|---|
| No server agent, or its key refused or budget spent | The job waits with F6's reason; issues say "Waiting to be sorted" |
| AI off on the instance | Nothing is enqueued and nothing on screen mentions sorting; every value is set by hand |
| A run fails | F6's retries, then `FAILED`; an issue keeps waiting until three runs have taken it; a change or **Sort unsorted issues** starts it again |
| The model leaves an issue out, three runs running | The issue stops waiting until it changes or **Sort unsorted issues** is used |
| An issue changes while a run is sorting it | `apply` writes what it may and the issue stays waiting, because its revision moved |
| A value is retired after it was set | The issue reads as having none, unconfirmed; sorting may fill it again |
| `apply` names an unknown audience or stack, an epic's stack, a confirmed field, a frozen or missing issue | That field or issue is skipped with its reason; the rest is applied |
| `apply` with more than 20 answers, or a summary over 200 characters | `400`, nothing applied |
| Confirm sent with a token | `403` |
| Accepting a proposal nobody carries any more | `404` |

## Testing

- **API:** acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/Sorting/`, with the model
  played by calls to `take` and `apply`.
- **Rules:** unit tests over the "what sorting may write" table.
- **Web:** Vitest and RTL journey tests.
- **Answer quality:** an evaluation suite over 30 issues with known areas, audiences and stacks, run by a
  person against a real model (`backend/evals/sorting/`). No test in CI reaches a vendor.

## Acceptance criteria

1. **AC1** In a project with a server agent, a new issue gets an area or a proposed area, an audience, a
   one-line plain summary and, where the project has stacks, a stack, without anyone typing them.
2. **AC2** Changing an issue's title, description, acceptance criteria, type or parent, or merging its
   pull request, sorts it again; moving it or commenting on it does not.
3. **AC3** With no server agent, AI work lists one waiting entry for the project's sorting, and a Member
   who runs it on their key sorts the waiting issues.
4. **AC4** With AI off, all four values are set and changed by hand and no screen mentions sorting.
5. **AC5** Anyone on a project sets or corrects area, audience, stack and summary on the issue's page,
   and an assistant does the same over MCP and the command line.
6. **AC6** A value set by sorting or by an assistant shows as suggested; a value a signed-in person sets
   or confirms does not.
7. **AC7** A person confirms an issue's suggested values in one action; a token cannot confirm.
8. **AC8** Sorting never changes a value a person confirmed.
9. **AC9** Sorting never changes a stack that is already set, never puts an issue in a release, and gives
   an epic no stack.
10. **AC10** Sorting changes nothing on an issue in a cut or closed release.
11. **AC11** When no area fits, the issue shows a proposed new area, has no area, and the project's list
    is unchanged.
12. **AC12** A Manager accepts a proposal as it is, renamed or as an existing area, and every issue
    carrying it gets that area; or dismisses it and they lose it. A Member cannot do either, and can
    still give one issue an existing area.
13. **AC13** A Manager adds, renames and retires areas and audiences. A new project starts with the
    audiences Customer facing, Operator facing and Internal, and no areas. A retired value no longer
    shows on an issue or a test case.
14. **AC14** Test cases are classified by Area where they were classified by Feature: the case form, the
    case filters, the dashboard and the reports say Area, and existing values survive as one flat list.
15. **AC15** An issue has at most one area and one audience; a test case may have several areas and no
    audience.
16. **AC16** A Member queues every issue that is missing a value, those from before AI was connected and
    imported ones included, except issues in a cut or closed release.
17. **AC17** One run sorts up to 20 issues and the rest are sorted by further runs.
18. **AC18** An issue changed while it was being sorted is sorted again.
19. **AC19** The issue's history shows what sorting and each person changed, and who sorting acted as.
20. **AC20** A sorting run reads and writes only its own project's issues and can use no other tool.
21. **AC21** On the 30 evaluation issues the sorting instructions choose the right area and the right
    audience at least 80% of the time each.

## Data model

**Engine:** PostgreSQL 17 (detected, `compose.yaml`), migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner (module · schema) | Defined in | This feature |
|---|---|---|---|
| `issue` | Tracker | `V3__tracker_core.sql`; `stack_id` from `docs/specs/2026-12-20-stacks-and-open-releases-design.md` | adds the values and marks |
| `classification_dimension`, `classification_value` | Project | `V1__initial_schema.sql` | adds `applies_to`; renames Feature to Area; adds Audience |
| `case_classification` | Repository | `V1__initial_schema.sql` | unchanged |
| `execution_fact` | Reporting | `V1__initial_schema.sql` | `feature_ids` renamed `area_ids` |
| AI job | Assist | `docs/specs/2026-12-20-connect-ai-design.md` | unchanged; one new kind |

### Conventions

All per §3 of the system plan: `company_id` first with forced RLS, `TimeProvider`, UTC.

### Entities

| Entity | Owning module | Purpose | Lifecycle states | Volume | New or changed |
|---|---|---|---|---|---|
| Area | Project | One of a project's functional areas | live, retired | tens a project | changed (was Feature) |
| Audience | Project | Who a change reaches | live, retired | a few a project | new values of an existing entity |
| Issue | Tracker | Carries the four values | per value: empty, suggested, confirmed | as today | changed |

A proposed area is not an entity: it is a name on the issues that carry it.

### Tables

#### `classification_dimension` — changed

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `applies_to` | text | no | `'CASE'` | `CASE`, `ISSUE`, `BOTH` |

The per-project `feature` row becomes `key 'area'`, `name 'Area'`, `hierarchical false`,
`applies_to 'BOTH'`. A new per-project row `audience`: `SINGLE`, controlled, not hierarchical, not
locked, `applies_to 'ISSUE'`.

#### `issue` — changed

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `area_id` | uuid | yes | — | FK `classification_value`, restrict (values are retired, not deleted) |
| `audience_id` | uuid | yes | — | FK `classification_value`, restrict |
| `summary` | text | yes | — | one line, ≤ 200 characters |
| `proposed_area` | text | yes | — | ≤ 100 characters |
| `area_confirmed` | boolean | no | `false` | |
| `audience_confirmed` | boolean | no | `false` | |
| `stack_confirmed` | boolean | no | `false` | |
| `summary_confirmed` | boolean | no | `false` | |
| `sort_requested_at` | timestamptz | yes | — | set while it waits; also the revision `apply` echoes |
| `sort_attempts` | smallint | no | `0` | runs that took it without answering; reset by a new request |

**Keys & constraints:** the two FKs; `CHECK char_length` on `summary` and `proposed_area`.

**Indexes**

| Index | Columns | Serves |
|---|---|---|
| `ix_issue_sort_queue` | (`company_id`, `project_id`, `sort_requested_at`) WHERE `sort_requested_at IS NOT NULL` | `take` and the remaining count |
| `ix_issue_proposed_area` | (`company_id`, `project_id`, lower(`proposed_area`)) WHERE `proposed_area IS NOT NULL` | the proposals list, accept and dismiss |

**Retention:** with the issue.

### Reference and seed data

Every project, existing and new (`tcms_seed_project_defaults`): the Area dimension with no values, and
the Audience dimension with `Customer facing`, `Operator facing`, `Internal`. The values belong to the
project from then on.

**Existing data & backfill:** Feature values become Area values. A child value is flattened: its name
becomes its full path (`Payments › Refunds`), it loses its parent, and its case assignments are kept.
Existing issues are not queued for sorting; a Member queues them (AC16).

### Diagrams

```mermaid
stateDiagram-v2
    [*] --> Empty
    Empty --> Suggested: sorting, or a token
    Empty --> Confirmed: a signed-in person
    Suggested --> Suggested: sorting, or a token
    Suggested --> Confirmed: confirm, or a person's edit
    Confirmed --> Confirmed: a person's edit
    Confirmed --> Suggested: a token's explicit edit
    Suggested --> Empty: value retired
    Confirmed --> Empty: value retired
```

There is no `Confirmed → Suggested` by sorting.

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `issue` | Tracker | — | — |
| `classification_*` | Project | Tracker, Repository | `IProjectClassification`; accepting a proposal writes through Project's `IClassificationValueWriteService` |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | `V25__issue_sorting.sql` | `applies_to`, the rename and flatten, the audience seed and seed function, the `issue` columns and indexes, `execution_fact.area_ids` | `V19`–`V20` (stacks), `V23`, `V24` | no: renames a column in use; rebuild is allowed (D5) |

### Open questions

None.

### Routed to `data-architect`

None.

## Experience

**Frontend agent:** `fe-react`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Issue page and its details | F2, F3, F5 specs; `frontend/src/features/tracker/` | adds Area, Audience, Summary, the suggested marks and Confirm |
| Classification settings | `frontend/src/features/settings/ClassificationSettingsPage.tsx` | Feature reads Area; adds Audience; adds proposed areas |
| AI work | `docs/specs/2026-12-20-connect-ai-design.md` S4 | adds "Sort unsorted issues" |
| Case form, case filters, report dialog | `frontend/src/features/cases/`, `reports/` | Feature reads Area; flat list |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member | check and correct how an issue was sorted | many times a week | routine | AC5–AC7 |
| U2 | Manager | decide proposed areas and keep the lists | weekly | shapes every release view | AC11–AC13 |
| U3 | Member | queue unsorted issues and run sorting | rare | own key's money | AC3, AC16 |

### Navigation

No new route and no new navigation entry.

### Journeys

**J1 — U1** (target 2 steps): open an issue → read the four values → **Confirm** (all right), or pick a
different one (saved and confirmed). Failure: the save is refused and the value shows as it was, with
why. **Acceptance:** AC5, AC6, AC7.

**J2 — U2** (target 3): Settings → Classification → a proposed area with its issue count → **Add**, or
**Use existing**, or **Dismiss**. Failure: the proposal was already decided → the list refreshes.
**Acceptance:** AC11, AC12, AC13.

**J3 — U3** (target 3): AI work → **Sort unsorted issues** → the waiting row → **Run on my key**.
Failure: no key → **Add your key** (F6). **Acceptance:** AC3, AC16.

### Screens

#### S1 — Issue page — changed

**Primary action:** unchanged. **Added:** the summary line under the title (edit in place); Area,
Audience and Stack in the details, each with a **Suggested** mark while unconfirmed; **Confirm** shown
while anything is suggested; a proposed area shown as "Proposed new area: <name>" with **Add** for a
Manager; "Waiting to be sorted" with a link to AI work while it waits and AI is on.
The create form gains optional Area and Audience.
**States:** as the page's; a value saving; a save refused.
**Test ids:** `Issue.Summary` · `Issue.AreaSelect` · `Issue.AudienceSelect` · `Issue.ConfirmSortingButton`
· `Issue.ProposedArea` · `Issue.AddProposedAreaButton` · `Issue.SortingPending`
**Serves:** U1 · **Journeys:** J1

#### S2 — Settings → Classification — changed

**Added:** a **Proposed areas** region above the lists (name, issue count, **Add**, **Use existing**,
**Dismiss**), read-only for a Member; the Audience list beside the Area list.
**States:** none proposed (region absent) · loaded · failed (the lists still work) · deciding
**Test ids:** `Classification.ProposalList` · `Classification.ProposalAcceptButton` ·
`Classification.ProposalMapSelect` · `Classification.ProposalDismissButton`
**Serves:** U2 · **Journeys:** J2

#### S3 — AI work — changed

**Added:** **Sort unsorted issues** (needs `project:contribute`); it answers how many were queued, or
that none needed it.
**Test ids:** `AiWork.SortUnsortedButton`
**Serves:** U3 · **Journeys:** J3

### Rendering plan

Unchanged: every route here is `csr` in the Vite SPA.

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose |
|---|---|---|
| S1 | `GET`, `PATCH /issues/{key}`; `POST …/sorting/confirm`; `GET …/classification` | read, set, confirm |
| S1, S2 | `GET …/area-proposals`; `POST …/area-proposals/accept`, `/dismiss` | proposals |
| S3 | `POST …/sorting/request` | queue unsorted |

### Cross-cutting

A saved value is acknowledged within 100 ms; a refused save restores what was there.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, permissions | §3; `docs/specs/openapi.yaml` | unchanged |
| `createIssue`, `updateIssue`, `getIssue` | F3 spec | gain fields |
| `getProjectClassification` and value writes | `openapi.yaml` | `ClassificationDimension` gains `appliesTo` |

### API-wide contract

Per §3. New: a signed-in session is what confirms; a request carrying any token never does.

### Endpoint map

| Service | Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|---|
| Tracker | Issue sorting | POST | `/issues/{key}/sorting/confirm` | `confirmIssueSorting` | session, `issue:write` | 200 |
| Tracker | Sorting | POST | `/projects/{projectId}/sorting/take` | `takeSortingBatch` | `issue:write` | 200 |
| Tracker | Sorting | POST | `/projects/{projectId}/sorting/apply` | `applySorting` | `issue:write` | 200 |
| Tracker | Sorting | POST | `/projects/{projectId}/sorting/request` | `requestSorting` | `project:contribute` | 202 |
| Tracker | Area proposals | GET | `/projects/{projectId}/area-proposals` | `listAreaProposals` | `project:read` | 200 |
| Tracker | Area proposals | POST | `/projects/{projectId}/area-proposals/accept` | `acceptAreaProposal` | `project:settings` | 200 |
| Tracker | Area proposals | POST | `/projects/{projectId}/area-proposals/dismiss` | `dismissAreaProposal` | `project:settings` | 204 |

**Changed:** `Issue` gains `area: {id, name}?`, `audience: {id, name}?`, `summary?`, `proposedArea?`,
`suggested: SortingField[]`, `sortingPending: boolean`. `IssueInput` and `IssueUpdate` gain `areaId?`,
`audienceId?`, `summary?` (all nullable). `listCases`' `featureId` becomes `areaId`; report parameters'
`featureIds` becomes `areaIds`.

### Shared schemas

| Schema | Fields |
|---|---|
| `SortingField` | `AREA`, `AUDIENCE`, `STACK`, `SUMMARY` |
| `SortingBatch` | `areas[]`, `proposedAreas[]`, `audiences[]`, `stacks[]`, `remaining`, `issues[]` of `{key, revision, type, title, description?, acceptanceCriteria[], parentTitle?, pullRequestTitles[], fillable: SortingField[], area?, audience?, stack?, summary?}` |
| `SortingAnswers` | `results[]` (1–20) of `{key, revision?, area?, audience?, stack?, summary?}`, values by name |
| `SortingOutcome` | `results[]` of `{key, set: SortingField[], proposedArea?, skipped[] of {field?, reason}}`; reasons `confirmed`, `already-set`, `frozen`, `unknown-value`, `epic`, `not-found` |
| `AreaProposal` | `name`, `issueCount`, `issueKeys[]` (first 20) |
| `AreaProposalDecision` | accept: `{name, areaId?, newName?}` (at most one of the last two); dismiss: `{name}` |

Every schema and inline object carries its `required` array.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. `areaId` and `audienceId` must be a live value of
this project's matching list (`400`); `summary` is one line of at most 200 characters; a case write
naming a value of a list that does not apply to cases is `400`. An accept's `newName` follows the
classification value name rules; a name already live is used, not duplicated.

### Endpoints

**`takeSortingBatch`** — `{limit?}` 1–20, default 20, longest waiting first; counts an attempt on what it
hands out; an issue at three attempts or deleted is not handed out, and one in a cut or closed release, or
with nothing left to fill, stops waiting. **Acceptance:** AC17, AC20.

**`applySorting`** — as *What sorting may write*; an answer for an issue of another project is
`not-found`. An answer clears the wait when its `revision` is absent or unchanged.
**Acceptance:** AC1, AC8–AC11, AC18, AC19.

**`requestSorting`** — marks every live issue of the project missing a value a run may fill, outside cut
and closed releases; answers `{queued}`. **Acceptance:** AC16.

**`confirmIssueSorting`** — confirms every suggested value; `403` for a token. **Acceptance:** AC7.

**`listAreaProposals`**, **`acceptAreaProposal`**, **`dismissAreaProposal`** — grouped by name without
case; `404` when no issue carries the name. **Acceptance:** AC11, AC12.

### Pagination, filtering & sorting

The proposals list is not paged (names, not issues); newest first.

### Versioning & deprecation

`featureId` and `featureIds` are renamed outright: the web app is their only consumer.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | issue fields, confirm, proposals, request | |
| `@tcms/mcp` | take, apply; issue fields | tool `tcms_write_sorting`; `tcms_write_issue` gains the fields |
| `@tcms/cli` | issue fields | |

### Open questions

None.

## Decisions from the interview

None: no direction question was open. Settled by the system plan and used as given: D2 (whoever triggers
pays, so automatic sorting never spends a person's key unasked), D3 (REST and tools only), D10 (one Area
list; AI proposes, a person confirms), D16 (assistants do Member work), D29 (a stack is optional until a
release), D31 (a release is entered by a status change), D34 (a merge with no stack waits), D37 (AI
deletes nothing).

## Defaults taken

| Call | Practice it follows |
|---|---|
| The Area and Audience lists are changed, and proposals decided, by a Manager; a Member picks from them | They are project settings (F1), and the Feature list is a Manager's today |
| Only a signed-in person's own action confirms; anything done with a token, an assistant's included, stays suggested | "Confirmed" has to mean a person looked |
| Sorting applies its values at once, marked suggested; only a new area waits for a decision | The system plan's "without anyone typing them"; automatic triage in trackers works this way |
| Sorting never overwrites a confirmed value; a person or their assistant asking to change it can | Automation never undoes a person |
| Sorting fills an empty stack and never changes a set one | A stack decides which release the work ships in |
| The Area list is flat; an existing Feature tree is flattened to path names | One list of areas, and a section of a release is one area; a tree can be added later |
| An issue has one area and one audience; a case may have several areas | A release section needs one home per issue; cases cover several areas today |
| Sorting runs on create, on a change of the text, type or parent, and on merge | Those are the changes that can alter the answer |
| The summary is one line of at most 200 characters, in plain words, in the issue's language, with no keys or code names | Release-note practice; testers and customers read it |
| Issues in a cut or closed release are never re-sorted | A release handed to testers does not move under them |
| Epics are sorted but get no stack | D29 |
| Imported and pre-existing issues are not queued until a Member asks | An import of thousands must not spend a month's budget unasked |
| A run sorts up to 20 issues; an issue a run fails to answer three times is left until it changes | A bounded run, and no loop that burns budget |
| The evaluation passes at 80% for area and for audience | A starting bar; raise it from real use |
| Board cards and backlog rows are unchanged | The board stays light; F8 groups by these values |

## Engineering calls

- **Area and Audience are classification dimensions** with a new `applies_to`, so their editor, soft
  retire, ordering and audit are the existing ones. Passed over: two new tables.
- **One job per project, batched**, instead of a job per issue: one waiting row, and the list of areas is
  sent once a run, not once an issue.
- **One MCP tool, `tcms_write_sorting`**, with `take` and `apply`; `take` is a write because it counts an
  attempt.
- **The Tracker and `Tcms.Assist` talk by events** (`tracker.issue_sort_requested`,
  `assist.issues_sorted`): leaf modules may not reference each other, and Assist reads no tracker table.
- **A token is what makes a change "suggested"** (`ITokenContext.Token` is null for a session), so no
  caller can claim to be a person.
- **The API, not the model, enforces what may be written**: issue text is untrusted, and the worst a
  hostile description can do is a wrong suggested value on its own project's issues.
- **The instructions are a text file in `Tcms.Assist`**, read by the job kind and by the evaluation, so
  what is evaluated is what runs.
- **`execution_fact.feature_ids` and the `feature` parameters are renamed**, not aliased (rebuild
  allowed, D5).
