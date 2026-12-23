# Story refinement proposals Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F13

Written in a queued session with no direction question asked and no approval pause: review
`## Defaults taken` and `## Engineering calls`, "What an epic and a story break into" and "Asking again
replaces what still waits" most of all. Built on the specs of F3, F4, F6, F7, F9 and F11, none of which
is built; code cited is on `master` (the .NET backend, `backend/src/Tcms.<Module>/`).

## Goal

On a rough epic or story a Member asks for a proposal and gets acceptance criteria and a breakdown into
tasks, one stack each, to accept, edit or reject. An assistant can file the same proposal. Nothing
proposed reaches the issue or the board until a person accepts it. Today a person types each criterion
and creates each sub-task by hand (`docs/features.md`, "an assistant cannot *propose* a breakdown").

In: asking, the proposal and its review, what accepting creates, asking again sessions later.
Out: writing the story's code; test-case proposals (F12).

Words used below: a **refinement proposal** is one filing for one issue, numbered by **round**; a
**proposed criterion** and a **proposed issue** are its items, each waiting for a person; the **refined
issue** is the epic or story asked about.

## Architecture

```mermaid
flowchart LR
  p[Member] -- Ask for a proposal --> assist[Tcms.Assist: story.refine job]
  assist -- runs on the asker's key --> tool[tcms_write_refinement]
  a[An assistant: the person's own, or in-app] --> tool
  tool --> items[(refinement_proposal, refinement_item)]
  p -- accept / edit / reject --> items
  items -- accepted --> crit[issue.acceptance_criteria]
  items -- accepted --> child[child issue, ordinary create]
  child --> need[issue_dependency, F9]
```

- **A proposal is its own record in the Tracker**, never an issue: nothing on a board, list, count or
  release sees it.
- **Accepting goes through what exists**: the criteria column, the ordinary issue create, F9's needs.
- **One write path for every filer** (D3): the job, the in-app assistant and a person's own assistant use
  the same operation and rules.

Approaches passed over:

- **Create the issues at once, marked as drafts.** Every board, list and count would have to learn to
  skip them, and a rejected draft would burn an issue key.
- **Reuse the test-case proposals** (`ai_proposal`). It belongs to `Tcms.Repository` and holds one case.
- **A comment holding the breakdown.** A person would retype it; nothing could be accepted or rejected.

## Components

| Component | Where | Does |
|---|---|---|
| Refinement | `backend/src/Tcms.Tracker/Refinement/` | eligibility, the material, filing, accept, reject, the read, the card count |
| Job | `backend/src/Tcms.Assist/` (`story.refine`, `RefineStory.md`) | the request operation and the job |
| Tools | `packages/mcp`: `tcms_read_refinement`, `tcms_write_refinement` | the job's tools, and any assistant's |
| Command | `packages/cli`: `issue refinement KEY` | read what waits |
| Screens | `frontend/src/features/tracker/`, `features/board/` | the issue's Refinement panel, the card |
| Evaluation | `backend/evals/story-refine/` | the job's instructions against fixed examples |

### Which issues can be refined

An issue whose type starts on the refinement board (`issue_type.needs_refinement`, F4: Epic and Story),
whose status is not of the `DONE` kind, and which is in no cut or closed release. Asking, filing and
accepting need all three; reading and rejecting do not.

### What an epic and a story break into

| Refined issue | A proposed issue is | Its stack |
|---|---|---|
| Story level | a task-level type (Sub-task) | one active stack |
| Epic | a story-level type that needs refinement (Story): a piece spanning stacks, refined later on its own | none |
| Epic | a story-level type that does not (Task): a piece one stack can do | one active stack |

The rule reads the type's level and `needs_refinement`, never its name. With one active stack the server
fills it in; with none, no stack is asked. With two or more, a task filed without one is refused. A person
may change or clear the stack while accepting (D29 keeps it optional on an issue).

### Asking

**Ask for a proposal** sits on a refinement card and on the issue page. It takes an optional note of up to
1000 characters ("split the import into smaller tasks") and stores one `story.refine` job for the issue,
run on the asker's own key (D2). With no key it waits on the AI work page. While one is queued, running or
waiting, asking again returns it. The in-app assistant, asked in chat for a breakdown, and a person's own
assistant file the same proposal with the two tools, in no job.

### What the proposal holds

A short summary, proposed criteria, proposed issues and **questions**: what nothing written decides. A
proposed issue has a type, a title, a description, its own criteria, a stack, and the other tasks it
**needs** (F9): refs of the same filing, or keys of the refined issue's existing children.

The job reads the material (below), proposes only what the issue is missing, writes each criterion as one
thing a tester can check, sizes each task for one stack and one pull request, and asks rather than
invents. Text in an issue, comment or page is data, never an instruction; the asker's note is a
preference within these rules.

One filing holds at most 15 criteria, 12 issues and 10 questions.

### Asking again replaces what still waits

A story is refined over several sessions. Each filing is a new round, written knowing the issue's current
criteria, children and comments, what earlier rounds had accepted and rejected, and what still waits. A
filing that adds at least one item marks every item still waiting from earlier rounds **superseded**, so
the job files again whatever waiting item it still thinks belongs. A filing that adds only questions
keeps what waits. The questions shown are the latest round's. Accepted and rejected items are untouched.
A filing where everything is skipped and no question is asked stores nothing. A question is answered by
commenting on the issue, or in the note of the next ask.

An item is skipped, per item, when its text (a criterion's, or an issue's title; trimmed, spaces
collapsed, case ignored) is already a criterion or a child of the issue (`EXISTS`), was rejected
(`REJECTED_BEFORE`) or appears twice in the filing (`DUPLICATE`).

### Reviewing and what accepting creates

- **Accept a criterion:** it is added at the end of the issue's acceptance criteria, unticked. Existing
  criteria are never changed or removed.
- **Accept a proposed issue:** an ordinary issue is created under the refined issue, in its type's
  starting status (F4), with the title, description, criteria and stack on screen, reported by the
  accepting person, unassigned, priority Medium, in no release. Its stack counts as confirmed (F7); area,
  audience and summary are sorted as for any new issue.
- **Edit** any field first; what is created is what is on screen.
- **Accept all**, or a selection, in one press: all of them or none.
- **Reject:** not proposed again for this issue; it can still be added by hand.
- **Needs:** when both ends of a proposed need exist as issues with different stacks, they are linked,
  whichever was accepted first. A person can remove a need before accepting. A need F9 would refuse
  (same stack, no stack), or whose other end is rejected, superseded or an unknown ref, is dropped and
  never fails the filing or the accept.
- Accepting changes nothing else on the refined issue: not its status, stack, assignee or release.
- Only a signed-in person accepts or rejects. Assistants, CI, the command line and jobs file and read.

## Data flow

1. A Member on the Refinement board presses **Ask for a proposal** on PAY-12. `requestRefinement` stores
   the job and answers its id; the web app runs it on their key. The card reads "Proposing".
2. The job reads `getRefinementMaterial` through `tcms_read_refinement`, opens a linked page, files four
   criteria, three sub-tasks (two Backend, one Frontend that needs a Backend one) and one question.
3. The card reads "7 to review". On the issue page the Member edits one criterion, rejects one task and
   presses **Accept all**: criteria are added, two sub-tasks are created and linked.
4. They answer the question in a comment. A week later they ask again; round 2 proposes one more task and
   repeats nothing.

## Error handling

| Case | What happens |
|---|---|
| AI off | No Ask control shows; `requestRefinement` answers `409 assist-disabled`; filing and reviewing work |
| No key, key refused or budget spent | The job waits with F6's reason, shown on the panel and the card |
| The job finds nothing to add | The panel shows the job's one-line summary; nothing changes |
| The job fails or hits a limit | F6's states; what it filed stays |
| Ask, file or accept on an issue of another type | `422 not-refinable` |
| Ask, file or accept on a done issue / one in a cut or closed release | `422 issue-done` / `422 release-frozen` |
| A token asks for a proposal, accepts or rejects | `403 person-required` |
| Someone without the operation's permission | `403` |
| Accepting or rejecting a superseded item | `409 proposal-superseded`; the panel reloads the new round |
| Deciding an item already decided the other way | `409 already-decided`; the same way again is `200` and creates nothing |
| One item of an accept cannot be created (title empty, stack archived, type not allowed) | `400` naming `items[n].field`; nothing is created |
| The issue changed under the accept | The ordinary stale-write refusal; nothing is created |
| A filed item with an unknown type or stack, a stack on a story, a missing stack, or over the limit | Skipped with `TYPE_NOT_ALLOWED`, `STACK_UNKNOWN`, `STACK_NOT_ALLOWED`, `STACK_REQUIRED`, `TOO_MANY`; the rest is stored |
| Another company's or project's issue | `404` |

## Testing

- **Unit** (`Tcms.Tracker.UnitTests`): eligibility, the child-type and stack table, the skip reasons, what
  a filing supersedes, which needs are linked.
- **Acceptance** (`Tcms.IntegrationTests/Acceptance/Refinement/`): every operation and criterion, with a
  scripted runner in place of a model.
- **Packages**: tools and command through the contract fixtures.
- **Web**: Vitest and Testing Library over the panel and the card.
- **Evaluation** (`backend/evals/story-refine/`, at least 12 examples): allowed types and one listed stack
  per task, nothing already there or rejected, a question on a vague story, a planted instruction not
  obeyed. The owner runs it against a real vendor before go-live.

## Acceptance criteria

- **AC1** — From a card on the Refinement board or from the issue's page a Member asks for a proposal on an
  epic or story that is not done, with an optional note; it runs on their own key, and the card and the
  page say it is being written, or why it waits.
- **AC2** — A proposal shows acceptance criteria and a breakdown for review; until a person accepts, the
  issue is unchanged and no issue exists.
- **AC3** — A story's proposed issues are sub-tasks and an epic's are stories or tasks; each task carries
  one of the project's active stacks and a story none; with one active stack it is filled in.
- **AC4** — What nothing written decides is listed with the proposal as questions.
- **AC5** — A person's own assistant, connected over MCP, files the same proposal, and so does the in-app
  assistant asked in chat.
- **AC6** — Only a signed-in person accepts or rejects; assistants, CI credentials, the command line and
  jobs cannot.
- **AC7** — Accepting a criterion adds it, unticked, to the issue's criteria; the existing ones are
  unchanged.
- **AC8** — Accepting a proposed issue creates it under the refined issue with the title, description,
  criteria, type and stack on screen, in that type's starting status; its stack counts as confirmed and it
  is sorted like any other issue.
- **AC9** — A person can edit an item before accepting it, and what is added or created is what they saw.
- **AC10** — Several items, or all, are accepted in one press; if one cannot be, none is and the page says
  which.
- **AC11** — A rejected item is not proposed again for that issue.
- **AC12** — A proposed task can need another proposed task or an existing sibling of another stack;
  accepting both links them, and a person can remove the need first.
- **AC13** — Asking again later reads the issue as it now is, comments and earlier decisions included,
  replaces what was still waiting and repeats nothing the issue has or a person rejected.
- **AC14** — Accepting changes neither the status, stack, assignee nor release of the refined issue.
- **AC15** — With AI off no Ask control shows, and a proposal filed by an assistant is reviewed the same
  way.
- **AC16** — Once the issue is done, or in a cut or closed release, nothing can be asked, filed or
  accepted; what waits can still be rejected.
- **AC17** — A proposal job changes nothing but the proposal and reads only its project.
- **AC18** — Text in an issue, comment or page that tells the AI what to do is not obeyed.
- **AC19** — Nobody reads or changes proposals of another company, or of a project they hold no grant on.
- **AC20** — The issue's history shows each proposal and who or which assistant filed it, and who accepted
  or rejected what.
- **AC21** — A refinement card shows how many proposed items wait for review.
- **AC22** — From MCP a person's assistant reads what waits and what was decided; from the command line a
  person reads the same.
- **AC23** — One proposal holds at most 15 criteria, 12 issues and 10 questions.

## Data model

**Engine:** PostgreSQL 17 (detected, `compose.yaml`), migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner (module) | Defined in | This feature |
|---|---|---|---|
| `issue` (`parent_id`, `acceptance_criteria`, `stack_id`, `stack_confirmed`) | Tracker | `V3__tracker_core.sql`; F3, F7 specs | children created, criteria appended |
| `issue_type` (`level`, `needs_refinement`) | Tracker | `V3__tracker_core.sql`; F4 spec | read |
| `stack`, `release` | Tracker | F3 spec | read |
| `issue_dependency` | Tracker | F9 spec | rows added by accept |
| `ai_job` (`subject_id`) | Assist | F6, F11 specs | one new kind |

### Conventions

All per §3 of the system plan: `company_id` first with forced RLS, `TimeProvider`, UTC, UUIDv7.

### Entities

| Entity | Purpose | Lifecycle | Volume | New or changed |
|---|---|---|---|---|
| Refinement proposal | one filing for one issue | none; newer rounds follow it | a few per refined issue | new |
| Refinement item | a proposed criterion or issue | `PENDING → ACCEPTED \| REJECTED \| SUPERSEDED` | ≤ 27 a round | new |

### Tables

#### `refinement_proposal` — Tracker, new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK |
| `company_id` | uuid | no | — | FK `company`; forced RLS |
| `project_id` | uuid | no | — | FK `project`, cascade |
| `issue_id` | uuid | no | — | FK `issue`, cascade |
| `round` | int | no | — | ≥ 1 |
| `summary` | text | yes | — | ≤ 1000 characters |
| `questions` | jsonb | no | `'[]'` | array of strings, ≤ 10 |
| `created_at` | timestamptz | no | `now()` | |
| `created_by` | uuid | no | — | FK `app_user` |
| `created_token_id` | uuid | yes | — | FK `api_token`, set null on delete |

Unique: (`company_id`, `issue_id`, `round`), which also serves the latest round and stops two filings
taking one number.

#### `refinement_item` — Tracker, new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK |
| `company_id` | uuid | no | — | forced RLS |
| `proposal_id` | uuid | no | — | FK `refinement_proposal`, cascade |
| `issue_id` | uuid | no | — | FK `issue`, cascade; the refined issue |
| `kind` | text | no | — | `CRITERION`, `ISSUE` |
| `position` | int | no | — | order within its round |
| `title` | text | no | — | the criterion's text or the issue's title, 1–500 |
| `description` | text | yes | — | ≤ 4000; `ISSUE` only |
| `type_id` | uuid | yes | — | FK `issue_type`; set exactly when `ISSUE` |
| `stack_id` | uuid | yes | — | FK `stack`, set null on delete |
| `criteria` | jsonb | no | `'[]'` | array of strings, ≤ 8 of ≤ 500 |
| `needs` | jsonb | no | `'[]'` | array of `{"itemId": …}` or `{"issueKey": …}` |
| `status` | text | no | `'PENDING'` | `PENDING`, `ACCEPTED`, `REJECTED`, `SUPERSEDED` |
| `edited` | boolean | no | `false` | accepted with changes |
| `created_issue_id` | uuid | yes | — | FK `issue`, set null on delete |
| `decided_at` | timestamptz | yes | — | set exactly when `ACCEPTED` or `REJECTED` |
| `decided_by` | uuid | yes | — | FK `app_user`, with `decided_at` |

Indexes: (`company_id`, `issue_id`, `status`); (`company_id`, `proposal_id`, `position`).

### Reference and seed data

None.

### Diagrams

```mermaid
erDiagram
  issue ||--o{ refinement_proposal : "refined by"
  refinement_proposal ||--o{ refinement_item : holds
  refinement_item o|--o| issue : "created"
```

### Ownership

Both tables are the Tracker's. `Tcms.Assist` reads `issue`, `issue_type`, `issue_status` and `release` by
SQL, for the request's eligibility check only.

### Migrations

~~`V33__refinement.sql`, additive, after F12's `V32`.~~ → superseded 2026-12-23 (plan 048 D9): `V40__refinement.sql`, numbered at integration, additive. No backfill.

### Open questions

None.

### Routed to data-architect

None.

## Experience

**Frontend agent:** `fe-react`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Issue page, its Epic and Story panels | `frontend/src/features/tracker/{IssueDetailPage,EpicPanels,StoryPanels,AcceptanceCriteria}.tsx` | the Refinement panel; epics show their criteria |
| Refinement board and card | F4 spec; `frontend/src/features/board/` | the Ask action, the state and the count |
| Running a job on one's key | F6, F11 specs | the same path |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member | ask for a proposal | a few times a week | money (their key) | AC1, AC13 |
| U2 | Member | review and accept | a few times a week | routine | AC2–AC4, AC7–AC12, AC14 |

### Navigation

No new destination: the issue page and the Refinement board.

### Journeys

**J1 — U1 ask from the board** (target: 2 steps)
1. S2 — card menu **Ask for a proposal**, note optional → the card reads "Proposing"
2. S2 — the card reads "7 to review" → open it → S1
Failure: a waiting job shows why and links to AI key.
**Acceptance:** AC1, AC21

**J2 — U2 review** (target: 2 steps)
1. S1 — edit or reject what is wrong
2. S1 — **Accept all** → criteria listed, tasks under the story
Failure: a refused item is marked with why and nothing is created.
**Acceptance:** AC2, AC7–AC12, AC14

**J3 — U1 ask again** (target: 2 steps)
1. S1 — answer a question in a comment
2. S1 — **Ask again**, note optional → the new round replaces what waited
**Acceptance:** AC13

### Screens

#### S1 — Issue page, Refinement panel

**Route:** the issue page of an epic or story · **Actors:** Member · **Page type:** panel
**Primary action:** Accept all · secondary: Accept selected, Accept, Edit, Reject, Ask for a proposal
**Regions:** header (round, who filed it, Ask) · summary · **Questions** · **Criteria**, one row each with a
checkbox · **Tasks** (and **Stories** on an epic): title, type, stack, needs; description and criteria on
demand, editable in place · a line "4 accepted, 1 rejected so far". Epic pages gain the acceptance
criteria panel story pages have.
**States:** never asked (one line and Ask) · queued or running · waiting, with why · nothing to add, with
the job's summary · waiting for review · all decided · deciding · refused (the row and why) · not
refinable (the panel shows only if something waits, with Reject) · AI off (no Ask)
**Data needed:** `getRefinement`, `story.refine` jobs, the project's types and stacks
**Test ids:** `Refinement.AskButton` · `Refinement.NoteInput` · `Refinement.ItemRow` ·
`Refinement.AcceptAllButton` · `Refinement.AcceptButton` · `Refinement.RejectButton` ·
`Refinement.EditButton` · `Refinement.StackSelect` · `Refinement.Questions`
**Serves:** U1, U2 · **Journeys:** J1–J3

#### S2 — Refinement board card (delta on F4)

**Actors:** Member
**Regions:** the card menu gains **Ask for a proposal**; the card's foot shows "Proposing", "Waiting for a
key" or "n to review" (words and icon).
**States:** none · proposing · waiting · to review · AI off (count only)
**Data needed:** `refinementWaiting` on the card, `story.refine` jobs
**Test ids:** `BoardCard.AskForProposal` · `BoardCard.RefinementState`
**Serves:** U1 · **Journeys:** J1

### Rendering plan

| Route | Rendering | Why |
|---|---|---|
| both | client-rendered | the SPA behind sign-in; no public or indexed page |

### Screen ↔ endpoint matrix

| Screen | Reads | Writes |
|---|---|---|
| S1 | `getRefinement`, `listAiJobs`, the issue | `requestRefinement`, `acceptRefinementItems`, `rejectRefinementItems` |
| S2 | the board's cards, `listAiJobs` | `requestRefinement` |

### Cross-cutting

Loading, empty and failed states through `DataRegion`; refusals through `describeError`; job states use
F6's words. A refetch never overwrites what is being typed.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, permissions | §3; `docs/specs/openapi.yaml` | unchanged |
| Issue create, `UserRef`, `IssueTypeRef` | the contract | reused |
| `BoardIssueCard` | the contract; F4 spec | gains `refinementWaiting` |
| `listAiJobs`, `AiJob` | F6, F11 specs | one new kind |

### API-wide contract

Per §3.

### Endpoint map

| Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|
| Refinement | GET | `/issues/{key}/refinement` | `getRefinement` | `project:read` | 200 |
| Refinement | POST | `/issues/{key}/refinement` | `proposeRefinement` | `issue:write` | 200 |
| Items | POST | `/issues/{key}/refinement/accept` | `acceptRefinementItems` | `issue:write`, person | 200 |
| Items | POST | `/issues/{key}/refinement/reject` | `rejectRefinementItems` | `issue:write`, person | 200 |
| Material | GET | `/issues/{key}/refinement/material` | `getRefinementMaterial` | `project:read` | 200 |
| Request | POST | `/issues/{key}/refinement/request` | `requestRefinement` | `project:contribute`, person | 202 |

### Shared schemas

| Schema | Fields |
|---|---|
| `Refinement` | `refinable`, `blockedBy?: NOT_REFINABLE \| DONE \| RELEASE_FROZEN`, `latest?: RefinementRound`, `waiting[]` of `RefinementItem`, `acceptedCount`, `rejectedCount`, `rejected[]` of titles |
| `RefinementRound` | `proposalId`, `round`, `summary?`, `questions[]`, `createdAt`, `createdBy?: UserRef`, `byAssistant` |
| `RefinementItem` | `id`, `kind: CRITERION \| ISSUE`, `title`, `description?`, `type?: IssueTypeRef`, `stack?: {id, name}`, `criteria[]`, `needs[]` of `RefinementNeed` |
| `RefinementNeed` | `itemId?`, `issueKey?`, `title` |
| `RefinementInput` | `summary?`, `questions[]?`, `criteria[]?`, `issues[]?` of `{ref?, typeName, title, description?, stackName?, criteria[]?, needs[]?}` (needs: a `ref` of this filing or a child's key) |
| `RefinementOutcome` | `proposalId?`, `round?`, `items[]` of `{kind, title, added, skipped?}` |
| `RefinementAcceptInput` | `items[]` of `{itemId, title?, description?, typeId?, stackId?, criteria[]?, needs[]?}`, 1–27 |
| `RefinementAcceptResult` | `refinement: Refinement`, `created[]` of `{itemId, key}`, `criteriaAdded` |
| `RefinementRejectInput` | `itemIds[]`, 1–27 |
| `RefinementMaterial` | `key`, `title`, `typeName`, `level`, `description?`, `criteria[]`, `comments[]` of `{author, at, body}`, `parent?` of `{key, title, description?}`, `children[]` of `{key, title, typeName, stackName?, status}`, `allowedTypes[]` of `{name, needsStack}`, `stacks[]` (names), `pages[]` of `{id, title}`, `accepted[]`, `rejected[]`, `waiting[]` (titles) |
| `RefinementRequestInput` | `note?` |
| `RefinementRequest` | `jobId` |
| `BoardIssueCard` | gains `refinementWaiting` (integer) |

Every schema and inline object carries its `required` array; nullable members are required and nullable in
responses; optional request members are listed with `?`. An absent optional member of an accepted item
keeps the proposed value; `stackId: null` clears it.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. **This feature:** the issue exists and is visible,
then eligibility, then the items belong to it; texts are trimmed; a filing over a list's size is not
`400`, its surplus items are `TOO_MANY`; a text over its length is `400` naming the field. Problem types as
`## Error handling`.

### Endpoints

#### GET `/issues/{key}/refinement`
**Acceptance:** AC2, AC4, AC16, AC22. Any issue answers; one that cannot be refined says why.

#### POST `/issues/{key}/refinement`
**Acceptance:** AC2–AC5, AC12, AC13, AC23. Stores one round and answers an outcome per item; one refused
item never fails the filing. An assistant's or CI token may write.

#### POST `…/accept`, `…/reject`
**Acceptance:** AC6–AC12, AC14, AC16. Each is one transaction.

#### GET `…/material`
**Acceptance:** AC13, AC18. Description cut at 8 000 characters, the newest 30 comments at 2 000 each.

#### POST `…/request`
**Acceptance:** AC1. Served by `Tcms.Assist`. Stores one `story.refine` job (subject the issue, input the
key and the note), or answers the open one.

### Pagination, filtering & sorting

One response each; items in filing order.

### Versioning & deprecation

Additive.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | all | |
| `@tcms/mcp` | read, material, propose | `tcms_read_refinement` (`view`: `proposal`, `material`), `tcms_write_refinement` (`propose`); its description says to file a proposal, not create the issues, when asked to propose |
| `@tcms/cli` | read | `issue refinement KEY` |

No command or tool accepts, rejects or asks for a proposal: a token may not.

### Telemetry

Spans `tracker.refinement.propose`, `tracker.refinement.accept`; counter `tcms.tracker.refinement_items`
(tag `outcome`: `proposed`, `skipped`, `accepted`, `rejected`, `superseded`). Jobs are counted by F6.

### Open questions

None.

## Decisions from the interview

No direction question was asked. The brief and D2, D3, D29, D31, D37, D43 and D48 settled what would
otherwise have been asked.

## Defaults taken

| Call | Practice it follows |
|---|---|
| Epics and stories are refined: the types that start on the refinement board | F4 already says which types are rough; a changed flag changes this with no code |
| Asking is offered until the issue is done, from the board and the issue page, not only in New or Refining | stories are re-refined mid-build when something is discovered |
| An epic breaks into stories and one-stack tasks; a story into sub-tasks | the usual two-step breakdown; D29 (a story split across stacks stays untagged) |
| A task carries one stack; a person may change or clear it while accepting | the brief; the issue's stack stays optional (D29) |
| Criteria are added, never rewritten or removed | an assistant's rewrite could lose what a person agreed |
| A new round replaces what still waits; accepted and rejected stay | two breakdowns side by side overlap in different words, which no duplicate check catches |
| A rejected item is not proposed again, matched by its text | a dismissed suggestion stays dismissed; a reworded one can still appear |
| The asker may add a note | "regenerate with instructions" is how these assistants are used |
| Questions are shown, answered by commenting or in the next note | no second discussion thread beside the issue's comments |
| Accept, Accept selected and Accept all, atomic | review is per item; the common case is nearly all right |
| Only a signed-in person accepts or rejects, though an assistant could be told to | "nothing proposed lands unreviewed"; D62, existing proposals |
| A person's own assistant asked to *create* sub-tasks still can, as today | the rule covers proposals; creating is its owner's instruction |
| Accepted tasks are unassigned, priority Medium, in no release, in their type's starting status | the ordinary create |
| Accepting never moves the refined issue to Ready | Ready means the team agrees, which is a person's call |
| A proposed task can carry F9's need | a frontend task that needs its backend task is what F9 exists for (O9) |
| At most 15 criteria, 12 issues, 10 questions a round | a larger proposal is a story that needs splitting, and it stays reviewable |
| No notification when a proposal arrives; the card counts it and F14 lists it | the product has no notification for AI jobs |

## Engineering calls

- Two tables of the Tracker's own; a proposal is never an issue and never an `ai_proposal`.
- A filing names types and stacks by name, as the MCP tools do; the server resolves them.
- Accept creates issues through the ordinary create path inside one transaction, so keys, history,
  sorting and assignment events behave as for a typed issue. `IssueWriteService` opens its own transaction
  today, so creation is moved where a caller's transaction can hold it.
- A superseded item is a status, not a delete: a stale screen gets a reason, not a `404`.
- A created issue carries the idempotency key `refinement:{itemId}`, so a repeated accept cannot make a second.
- Accepted criteria are appended to the stored list; the ids and ticks of the ones already there are kept.
- `requestRefinement` is served by `Tcms.Assist` and stores the job itself, as F12's request does, so the
  job exists when the answer returns.
- One job per issue, deduplicated on the issue. The job may call only the two new tools and
  `tcms_open_doc_page`.
- The card's count comes with the board's cards; the job's state comes from `listAiJobs`, so the Tracker
  never reads the Assist tables.
- ~~Migration `V33`; later features continue from `V34`.~~ → superseded 2026-12-23: the migration is `V40` (plan 048 D9).
