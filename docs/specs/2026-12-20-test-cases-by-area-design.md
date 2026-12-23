# Test cases mapped to issues by area Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F12

Written in a queued session with no direction question asked and no approval pause: review
`## Defaults taken` and `## Engineering calls`, "Suggestions are asked for, never automatic", "Results
fill the verdict only when pressed" and "Which result counts for a release" most of all. Built on the
specs of F3, F6, F7, F8, F10 and F11, none of which is built; code cited is on `master` (the .NET
backend, `backend/src/Tcms.<Module>/`).

## Goal

For an issue, the product suggests the test cases of its area that cover it and proposes a new one where
none does; a person accepts, edits or rejects each, and an accepted case is linked to the issue. In a
cut release the linked cases and their results for that release stand beside the verdict, can be run
from there, and can fill the verdict in. Today a person links cases by hand, one issue at a time, and
reads their results on another screen.

Cases stay optional: an issue with none is tested by its verdict alone.

In: asking for suggestions, the suggestion and the proposal, accepting and rejecting, the results beside
a verdict, filling it, running the linked cases from the release. Out: authoring cases by hand (built);
a test run generated for a whole release; runbook tests (F16).

Words used below: a **case suggestion** is an existing case put forward for an issue and waiting for a
person; a **proposed case** is a new case filed for an issue and waiting for a person; a **linked case**
is one a person has accepted or linked by hand; a case's **result for a release** is the one that counts
under "Which result counts for a release".

## Architecture

```mermaid
flowchart LR
  p[Member] -- Suggest cases --> assist[Tcms.Assist: case.suggest job]
  assist -- runs on the asker's key --> tool[tcms_write_case_suggestions]
  a[A person's own assistant] --> tool
  tool -- existing cases --> sug[(issue_case_suggestion)]
  tool -- new cases --> prop[(ai_proposal)]
  p -- accept / edit / reject --> sug
  p -- accept / edit / reject --> prop
  sug --> link[(issue_link)]
  prop --> link
  link --> drawer[Verdict drawer]
  runs[(test_execution)] --> drawer
```

- **An existing case** suggested for an issue is a row of its own in the Tracker.
- **A new case** is an ordinary AI proposal, as today, that names the issue. Accepting it creates a draft
  case through the ordinary create path and links it.
- **The link** is the one that exists (`issue_link`, target `TEST_CASE`).
- **Results** are the test runs that exist. Nothing new records a result.

Approaches passed over:

- **Link what the AI picks, no review.** A wrong link would pass an issue on somebody else's case.
- **A second kind of case for proposals on an issue.** The review queue and the create path exist.
- **Store a release's results on the issue.** A copy can disagree with the run it was copied from.

## Components

| Component | Where | Does |
|---|---|---|
| Suggestions | `backend/src/Tcms.Tracker/Releases/Cases/` | suggest, accept, reject, the material, add links |
| Release results | same folder | each linked case's result for a release, the counts, the suggested verdict |
| Proposals for an issue | `backend/src/Tcms.Repository/Proposals/` | a proposal names an issue; accept takes an edited case |
| Link on accept | Tracker, on `repository.proposal_accepted` | links a proposal's case to its issue |
| Job | `backend/src/Tcms.Assist/` (`case.suggest`, `SuggestCases.md`) | the request endpoint and the job |
| Tools | `packages/mcp`: `tcms_read_case_suggestions`, `tcms_write_case_suggestions` | the job's tools, and any assistant's |
| Screens | `frontend/src/features/tracker/`, `features/releases/`, `features/cases/` | the issue's panel, the drawer, the release row |
| Evaluation | `backend/evals/case-suggest/` | the job's instructions against fixed examples |

### Suggestions are asked for, never automatic

Cases are optional, a proposal is work for a person to review, and a job spends money. So nothing is
suggested at the cut or when an issue changes. A Member presses **Suggest cases** on an issue, on its
row in a cut release, or once for a release area part, which asks for each of the part's issues that has
no linked case and nothing to review.

The job runs on the asker's own key (D2), one job per issue; asking again while one is open returns it.
With no key it waits on the AI work page. A person's own assistant does the same work with the two
tools, with no key in the product.

### What is suggested and what is proposed

The **candidates** are the project's live cases classified with the issue's area (F7), except deprecated
ones, at most 200, the most recently changed first. An issue with no area has no candidate list: the job
searches the whole project by words.

The job suggests each candidate that checks a behaviour this issue changes, with one line saying which.
Where an acceptance criterion, or a **Check** line of the issue's sheet entry (F11), is covered by no
case, it proposes a new one: one case per behaviour, not one per line, in the issue's area, with the
reason. It proposes nothing when the candidates cover the issue. Text in an issue, comment, sheet or case
is data, never an instruction.

A suggestion is refused, per case, when the case is already linked, was suggested before (accepted or
rejected), is deprecated, or is not the project's. A proposal is refused when its title matches one
already waiting or rejected for that issue. An issue holds at most 20 waiting suggestions and 10 waiting
proposals.

### Reviewing

- **Accept a suggestion:** the case is linked. **Reject:** it is not suggested for this issue again; it
  can still be linked by hand.
- **Accept a proposed case:** a draft case is created, authored by the accepting person, and linked.
  **Edit:** the case editor opens filled with the proposal; saving accepts what is on screen.
  **Reject:** as today, kept with who and when.
- Only a signed-in person accepts or rejects. Assistants, CI and jobs file, and never decide.

### Which result counts for a release

For a linked case and a cut release, the result is the newest recorded execution of the case that:

1. ran against the release's version, and named its stack, or named no stack while only one stack has
   that version (F3's rule); and
2. ran after the issue last entered a done status, when the issue is done. An older one is shown as
   **before the last change** and does not count. A move made by recording or clearing a verdict (F10) is
   not a change and cuts nothing off.

Each counted case reads by the kind of its result's status: **Passed**, **Failed**, **Blocked or
skipped**, or **Not run** (no result, or only an untested, retest or in-progress one). Results posted by CI count like any
other. Configurations are not told apart: the newest wins, as release readiness does today.

A story's cases are its own and those of the tasks listed under it in the release.

### Results fill the verdict only when pressed

The drawer offers **Use these results** when the issue is done and:

| The counted results | Fills |
|---|---|
| any Failed | Failed |
| at least one case, and every case Passed | Passed |
| anything else | nothing is offered |

It sets the result and, when the note is empty, writes one line per case with its result and run.
**Screen checked** or **API only** stays the person's choice. Nothing is recorded until they save, and
the verdict is theirs (D52). A run never records a verdict by itself.

### Running the linked cases

**Run cases** on an issue, or on a release area part, creates an ordinary test run holding those cases
for the release's version and stack, named after the issue or the part, and opens it. In an issue's
drawer, an unfinished run of that release that already holds all its cases is offered beside it as
**Continue TR-n**. Where the project refuses unapproved cases in a run,
the refusal shows with the existing override. A proposed case just accepted is a draft, so that project
setting bites it.

## Data flow

1. A Member opens PAY-12 and presses **Suggest cases**. `requestCaseSuggestions` stores a `case.suggest`
   job and answers its id; the web app runs it on their key.
2. The job reads the issue's material, opens the candidates it needs, files two suggestions and one
   proposed case.
3. The Member accepts one suggestion, rejects the other, opens the proposal, fixes a step and saves.
   Both cases are linked.
4. The release is cut. PAY-12's row reads "2 cases · 2 not run". The tester presses **Run cases**, records
   two results in the run, returns, presses **Use these results**, picks **Screen checked**, saves.
5. One case had failed: the verdict is Failed, the issue goes back to Working (F10). After the fix merges,
   the old results read "before the last change" and the cases are run again.

## Error handling

| Case | What happens |
|---|---|
| AI off | No Suggest control shows; `requestCaseSuggestions` answers `409 assist-disabled`; everything else works |
| No key, key refused or budget spent | The job waits with F6's reason, shown on the panel |
| The job finds nothing | The panel shows the job's one-line summary |
| The job fails or hits a limit | F6's states; what it filed stays |
| A token asks for suggestions, or accepts or rejects | `403 person-required` |
| Someone without the operation's permission writes | `403` |
| Deciding a suggestion already decided the other way | `409 already-decided`; the same way again is `200` |
| A suggested case was deleted | The suggestion is not listed |
| A suggested case was linked by hand | The suggestion is not listed |
| Accepting a proposal whose case no longer validates | `400` with the field errors, as today; edit it |
| A duplicate or surplus proposal | `409 already-proposed`; `409 too-many-proposals` |
| A proposal naming an issue of another project or a deleted one | `400` on `issueKey` |
| Run refused for an unapproved case | As today, with the override |
| Release open | No results by release: `422 release-not-cut` |
| Release closed | Cases and results show; nothing to suggest, run or fill |
| Another company's or project's issue, case or release | `404` |

## Testing

- **Unit** (`Tcms.Tracker.UnitTests`): the result and suggested-verdict tables, the refusal reasons.
- **Acceptance** (`Tcms.IntegrationTests/Acceptance/CaseMapping/`): every operation and criterion, with a
  scripted runner in place of a model.
- **Packages**: tools and commands through the contract fixtures.
- **Web**: Vitest and Testing Library over the panel, the drawer and the release row.
- **Evaluation** (`backend/evals/case-suggest/`, at least 12 examples): the covering case is picked, an
  unrelated one is not, a proposal is filed only where nothing covers, a planted instruction is not
  obeyed. The owner runs it against a real vendor before go-live.

## Acceptance criteria

- **AC1** — A Member asks for suggestions from an issue's page or its row in a cut release; existing cases
  of the issue's area that cover it are listed for review, each with a reason. With no area they come from
  the whole project.
- **AC2** — Where no existing case covers a behaviour the issue changes, a new case is proposed for the
  issue with why; it is not a test case until a person accepts it.
- **AC3** — Asking runs on the asker's own key; with none it waits and says why. An assistant connected
  over MCP files the same suggestions and proposals. With AI off no Suggest control shows, and linking,
  results, running and filling still work.
- **AC4** — Accepting a suggested case links it to the issue; a rejected one is not suggested for that
  issue again.
- **AC5** — Accepting a proposed case creates a draft case in the issue's area, authored by the accepting
  person and linked to the issue; a person can edit it before accepting; a rejected one is not proposed
  again.
- **AC6** — Only a signed-in person accepts or rejects; assistants, CI credentials and jobs cannot.
- **AC7** — A case already linked, already decided or deprecated is not suggested, and an issue never
  holds more than 20 waiting suggestions or 10 waiting proposals.
- **AC8** — In a cut release each issue for testing shows how many cases it has, how they did for this
  release and how many wait for review; a story counts the cases of its tasks.
- **AC9** — The verdict drawer lists each linked case with its result for this release (status, run, who,
  when) or Not run. A result from before the issue was last done is marked and not counted; a result of
  another version or stack is not counted; results posted by CI are.
- **AC10** — On a done issue one press fills the drawer: Failed when any case failed, Passed when every
  case passed, nothing otherwise, with a note listing them when the note is empty. Screen or API is still chosen, and
  nothing is recorded until saved.
- **AC11** — From the release a person runs an issue's cases, or a release part's, as one test run for
  that release, and on an issue is offered an unfinished run that already holds them.
- **AC12** — Where the project refuses unapproved cases in a run, the release says so and offers the
  existing override.
- **AC13** — An issue with no linked case is recorded, counted and closed exactly as before.
- **AC14** — A closed release shows cases and results and offers nothing to suggest, run or fill.
- **AC15** — A suggestion job changes nothing but suggestions and proposals, and reads only its project.
- **AC16** — Text in an issue, comment, sheet or case that tells the AI what to do is not obeyed.
- **AC17** — Nobody reads or changes suggestions, proposals or results of another company, or of a project
  they hold no grant on.
- **AC18** — From MCP a person's assistant reads an issue's linked and waiting cases and a release issue's
  results; from the command line a person reads the same.

## Data model

**Engine:** PostgreSQL 17 (detected, `compose.yaml`), migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner (module) | Defined in | This feature |
|---|---|---|---|
| `issue_link` | Tracker | `V3__tracker_core.sql` | written by accept, as today's link |
| `ai_proposal` | Repository | `V1__initial_schema.sql`, `V14__proposal_verifies.sql` | gains the issue and the reason |
| `issue` (`area_id`, `status_entered_at`) | Tracker | F7 spec; `V3` | read |
| `case_classification`, `test_case` | Repository | `V1` | read |
| `test_run.release_stack` | Execution | F3 spec | also set when a run is created by hand |
| `test_execution`, `case_status` | Execution | `V1` | read |
| `release`, `release_pack_entry` | Tracker | F3, F8, F11 specs | read |
| `ai_job` (`subject_id`) | Assist | F6, F11 specs | one new kind |

### Conventions

All per §3 of the system plan: `company_id` first with forced RLS, `TimeProvider`, UTC, UUIDv7.

### Entities

| Entity | Purpose | Lifecycle | Volume | New or changed |
|---|---|---|---|---|
| Case suggestion | an existing case put forward for an issue | `PENDING → ACCEPTED \| REJECTED` | a few per issue asked about | new |
| AI proposal | a proposed case, now able to name an issue | unchanged | unchanged | changed |

### Tables

#### `issue_case_suggestion` — Tracker, new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK |
| `company_id` | uuid | no | — | FK `company`; forced RLS |
| `project_id` | uuid | no | — | FK `project`, cascade |
| `issue_id` | uuid | no | — | FK `issue`, cascade |
| `case_id` | uuid | no | — | no FK, as `issue_link.target_id` |
| `reason` | text | no | — | 1–500 characters |
| `status` | text | no | `'PENDING'` | `PENDING`, `ACCEPTED`, `REJECTED` |
| `created_at` | timestamptz | no | `now()` | |
| `created_by` | uuid | no | — | FK `app_user` |
| `created_token_id` | uuid | yes | — | FK `api_token`, set null on delete |
| `decided_at` | timestamptz | yes | — | set exactly when not `PENDING` |
| `decided_by` | uuid | yes | — | FK `app_user`, set exactly when not `PENDING` |

Unique: (`company_id`, `issue_id`, `case_id`), which also serves the lookup by issue.

#### `ai_proposal` — changed

`issue_id uuid` null FK `issue` ON DELETE SET NULL; `reason text` null, at most 500. Index
(`company_id`, `issue_id`, `status`) WHERE `issue_id IS NOT NULL`.

### Reference and seed data

None.

### Diagrams

```mermaid
erDiagram
  issue ||--o{ issue_case_suggestion : "suggested for"
  issue ||--o{ ai_proposal : "proposed for"
  issue ||--o{ issue_link : "proven by"
```

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `issue_case_suggestion`, `issue_link` | Tracker | — | — |
| `ai_proposal` | Repository | Tracker | counts and titles, by SQL, as `ReleaseFacts` reads cases |
| `test_case`, `case_classification`, `test_run`, `test_execution` | Repository, Execution | Tracker | the same way |
| `issue` | Tracker | Repository, Assist | existence and area, by SQL |

### Migrations

~~`V32__case_suggestions.sql`~~ → `V42__case_suggestions.sql` (renumbered 2026-12-23 at plan 047's integration), additive. No backfill: links made by hand stay as they are.

### Open questions

None.

### Routed to data-architect

None.

## Experience

**Frontend agent:** `fe-react`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Linked test cases panel | `frontend/src/features/tracker/LinkedCasesPanel.tsx` | Suggest, the review list |
| Case editor | `frontend/src/features/cases/CaseEditorPage.tsx` | opens filled from a proposal |
| Generated case page | `frontend/src/features/proposals/ProposalPage.tsx` | says which issue it is for |
| Cut release page and verdict drawer | F8, F10, F11 specs; `features/releases/` | counts, Test cases section, Suggest and Run |
| Running a job on one's key | F6, F11 specs | the same path |
| Run pages | `frontend/src/features/runs/` | where Run cases lands |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member (tester, developer) | get and review cases for an issue | weekly | routine | AC1–AC7 |
| U2 | Member (tester) | see what the cases say and record the verdict | many times a day while testing | routine | AC8–AC10, AC13 |
| U3 | Member (tester) | run the linked cases | daily while testing | routine | AC11, AC12 |

### Navigation

No new destination: the issue page, the release page and its drawer, the case editor.

### Journeys

**J1 — U1 review cases for an issue** (target: 3 steps)
1. S1 — **Suggest cases** → the panel reads "Looking for test cases", then lists what waits
2. S1 — **Accept** or **Reject** each
3. S1 — on a proposed case, **Edit** → S2 → **Accept case** → back on S1, linked
Failure: a waiting job shows why and links to AI key.
**Acceptance:** AC1–AC7

**J2 — U2 verdict from results** (target: 3 steps)
1. S3 — a row's **Record** → S4, cases and results
2. **Use these results**, pick Screen checked or API only
3. **Save**
**Acceptance:** AC9, AC10

**J3 — U3 run from the release** (target: 2 steps)
1. S4 — **Run cases** → the run
2. Record results in the run → back on the release, the row counts them
Failure: an unapproved case refuses with **Run anyway**.
**Acceptance:** AC11, AC12

**J4 — U1 cases for a whole part** (target: 2 steps)
1. S3 — an area header's **Suggest cases** → rows read "Looking", then "n to review"
2. A row → S4 → review
**Acceptance:** AC1, AC3, AC8

### Screens

#### S1 — Issue page, linked test cases (delta)

**Route:** the issue page · **Actors:** Member · **Page type:** panel
**Regions:** header with **Suggest cases** and **Link test cases**; **To review**: suggested cases (key,
title, reason, Accept, Reject) and proposed cases (title, reason, steps on demand, Accept, Edit, Reject);
the linked cases table as today.
**States:** as today, plus looking (job queued or running) · waiting, with why · nothing found, with the
job's summary · deciding a row · AI off (no Suggest)
**Data needed:** linked cases, `listCaseSuggestions`, `listAiProposals?issueKey=`, `getAiProposal` for a
proposal's steps, `case.suggest` jobs
**Test ids:** `Story.LinkedCases.Suggest` · `Story.LinkedCases.Looking` · `Story.LinkedCases.ReviewRow` ·
`Story.LinkedCases.Accept` · `Story.LinkedCases.Reject` · `Story.LinkedCases.Edit`
**Serves:** U1 · **Journeys:** J1

#### S2 — Case editor, from a proposal

**Route:** `/projects/:projectId/cases/new?proposal=<id>` · **Actors:** Member · **Page type:** editor
**Regions:** as today, a banner naming the issue; the primary action reads **Accept case** and returns to
where the person came from.
**States:** as today, plus proposal unreadable or already decided (says so, links back)
**Test ids:** `CaseEditor.FromProposal` · `CaseEditor.AcceptProposal`
**Serves:** U1 · **Journeys:** J1

#### S3 — Cut release page (delta)

**Route:** `/projects/:projectId/releases/:releaseId` · **Actors:** Member
**Regions:** per issue row a cases chip ("3 cases · 2 passed, 1 failed", "2 to review", icon and words);
per area or part header **Suggest cases** and **Run cases**.
**States:** no cases (no chip) · looking · AI off · closed (chips only)
**Test ids:** `ReleaseContents.CasesChip` · `ReleaseContents.SuggestCasesButton` ·
`ReleaseContents.RunCasesButton`
**Serves:** U1, U2, U3 · **Journeys:** J4

#### S4 — Verdict drawer, Test cases section (delta on F10 S2)

**Regions:** above the result: each linked case (key, title, result for this release, run, who, when, or
"Not run"; "before the last change"); **Use these results**; **Run cases** or **Continue TR-n**;
**Suggest cases**, **Link test cases**; what waits for review, as S1.
**States:** loading · no cases (one line and the two buttons) · results offered or not · refused run ·
closed (list only)
**Data needed:** `getReleaseIssueCases`
**Test ids:** `Verdict.CaseRow` · `Verdict.UseResultsButton` · `Verdict.RunCasesButton` ·
`Verdict.ContinueRunLink` · `Verdict.RunAnywayButton`
**Serves:** U2, U3 · **Journeys:** J2, J3

### Rendering plan

| Route | Rendering | Why |
|---|---|---|
| all of the above | client-rendered | the SPA behind sign-in; no public or indexed page |

### Screen ↔ endpoint matrix

| Screen | Reads | Writes |
|---|---|---|
| S1 | `listIssueTestCases`, `listCaseSuggestions`, `listAiProposals`, `getAiProposal`, `listAiJobs` | `requestCaseSuggestions`, `acceptCaseSuggestion`, `rejectCaseSuggestion`, `acceptAiProposal`, `rejectAiProposal`, `addIssueTestCases` |
| S2 | `getAiProposal` | `acceptAiProposal`, `addIssueTestCases` |
| S3 | `getReleaseContents` | `requestCaseSuggestions`, `createRun` |
| S4 | `getReleaseIssueCases`, `listCaseSuggestions`, `listAiProposals` | as S1, `createRun` |

### Cross-cutting

Loading, empty and failed states through `DataRegion`; refusals through `describeError`; job states use
F6's words. Status is icon and words, never colour alone. A drawer refetch never overwrites what is typed.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, permissions | §3; `docs/specs/openapi.yaml` | unchanged |
| `listIssueTestCases`, `putIssueTestCases` | the contract | a `POST` that adds |
| `listAiProposals`, `getAiProposal`, `fileAiProposal`, `acceptAiProposal`, `rejectAiProposal` | the contract | the issue, the reason, an edited case |
| `getReleaseContents` | F8, F10, F11 specs | case counts per issue |
| the run create operation, `TestRunInput` | the contract; F3 spec | gains `releaseStack` |
| `listAiJobs`, `AiJob` | F6, F11 specs | one new kind |

### API-wide contract

Per §3.

### Endpoint map

| Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|
| Suggestions | GET | `/issues/{key}/case-suggestions` | `listCaseSuggestions` | `project:read` | 200 |
| Suggestions | POST | `/issues/{key}/case-suggestions` | `suggestCases` | `issue:write` | 200 |
| Suggestion | POST | `/issues/{key}/case-suggestions/{suggestionId}/accept` | `acceptCaseSuggestion` | `issue:write`, person | 200 |
| Suggestion | POST | `/issues/{key}/case-suggestions/{suggestionId}/reject` | `rejectCaseSuggestion` | `issue:write`, person | 200 |
| Material | GET | `/issues/{key}/case-suggestions/material` | `getCaseSuggestionMaterial` | `project:contribute` | 200 |
| Request | POST | `/issues/{key}/case-suggestions/request` | `requestCaseSuggestions` | `project:contribute`, person | 202 |
| Links | POST | `/issues/{key}/test-cases` | `addIssueTestCases` | `issue:write` | 200 |
| Release results | GET | `/releases/{releaseId}/issues/{key}/cases` | `getReleaseIssueCases` | `project:read` | 200 |

### Shared schemas

| Schema | Fields |
|---|---|
| `CaseSuggestion` | `id`, `caseId`, `caseKey`, `caseTitle`, `reason`, `createdAt`, `createdBy?: UserRef` |
| `CaseSuggestionsInput` | `suggestions[]` of `{caseKey, reason}`, 1–20 |
| `CaseSuggestionsOutcome` | `items[]` of `{caseKey, added, skipped?: NOT_FOUND \| DEPRECATED \| ALREADY_LINKED \| ALREADY_SUGGESTED \| ALREADY_DECIDED \| TOO_MANY}` |
| `CaseSuggestionMaterial` | `key`, `title`, `type`, `summary?`, `description?`, `acceptanceCriteria[]`, `comments[]` of `{author, at, body}`, `parent?`, `tasks[]`, `sheet?` of `{body, questions[]}`, `areaId?`, `areaName?`, `candidates[]` of `{key, title, objective?, priority, lifecycleStatus, tags[]}`, `candidatesTruncated`, `linked[]`, `decided[]` (keys), `proposedTitles[]` |
| `CaseSuggestionRequest` | `jobId` |
| `ReleaseIssueCases` | `cases[]` of `ReleaseCase`, `suggestedResult?: PASS \| FAIL`, `openRun?` of `{runId, runKey}` |
| `ReleaseCase` | `caseId`, `caseKey`, `title`, `lifecycleStatus`, `outcome: PASSED \| FAILED \| BLOCKED_OR_SKIPPED \| NOT_RUN \| STALE`, `statusKind?`, `runId?`, `runKey?`, `executedBy?: UserRef`, `executedAt?` |
| `CaseCounts` | `linked`, `passed`, `failed`, `blockedOrSkipped`, `notRun`, `stale`, `toReview`, `caseIds[]` (the linked cases, for running a whole part) |
| `ReleaseIssue` | gains `cases: CaseCounts` |
| `AiProposalInput` | gains `issueKey?`, `reason?` |
| `AiProposal`, `AiProposalSummary` | gain `issueKey?`, `reason?` |
| `AiProposalAcceptInput` | `testCase?: TestCaseInput`; the body is optional |
| `TestRunInput` | gains `releaseStack?` |

Every schema and inline object carries its `required` array; nullable members are required and nullable in
responses; optional request members are listed with `?`.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. **This feature:** the issue exists and is visible,
then the suggestion belongs to it; a reason is trimmed, 1–500; `suggestions` 1–20; problem types as
`## Error handling`.

### Endpoints

#### GET and POST `/issues/{key}/case-suggestions`
**Acceptance:** AC1, AC4, AC7. The read lists waiting suggestions whose case is live and not linked. The
write answers one outcome per case and never fails for one refused case. An assistant's or CI token may
write.

#### POST `…/{suggestionId}/accept`, `…/reject`
**Acceptance:** AC4, AC6. Answers the issue's linked cases. Accepting links in the same transaction.

#### GET `…/material`
**Acceptance:** AC1, AC2, AC16. Description cut at 8 000 characters, the newest 30 comments at 2 000
each, candidates at most 200.

#### POST `…/request`
**Acceptance:** AC1, AC3. Served by `Tcms.Assist`. Stores one `case.suggest` job (subject the issue), or
answers the open one. `409 assist-disabled`.

#### POST `/issues/{key}/test-cases`
**Acceptance:** AC5. `IssueTestCasesInput`, added to what is linked; a case already linked is kept.

#### GET `/releases/{releaseId}/issues/{key}/cases`
**Acceptance:** AC8–AC11, AC14. `422 release-not-cut`, `not-a-release-issue`.

#### Proposals
**Acceptance:** AC2, AC5, AC7. `fileAiProposal` takes `issueKey` and `reason`, refusing
`409 already-proposed` and `too-many-proposals`. A case naming no area takes the issue's. `listAiProposals` takes `?issueKey=`.
`acceptAiProposal` with a `testCase` creates that case; the audit row says it was edited. The accepted
event carries the issue.

### Pagination, filtering & sorting

Suggestions and release cases are one response each, ordered by case key.

### Versioning & deprecation

Additive.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | all | |
| `@tcms/mcp` | suggestions, material, proposals, release results | `tcms_read_case_suggestions` (`view`: `waiting`, `material`, `release`), `tcms_write_case_suggestions` (`suggest`, `propose`) |
| `@tcms/cli` | linked and waiting cases, release results | `issue cases KEY [--stack NAME --release V]` |

No command or tool accepts, rejects or asks for suggestions: a token may not.

### Telemetry

Spans `tracker.cases.suggest`, `tracker.cases.release_read`; counter `tcms.tracker.case_suggestions`
(tag `outcome`: `added`, `skipped`, `accepted`, `rejected`). Jobs are counted by F6, proposals by the
repository module.

### Open questions

None.

## Decisions from the interview

No direction question was asked. The brief and D2, D10, D37, D42, D52 and D60 settled what would
otherwise have been asked.

## Defaults taken

| Call | Practice it follows |
|---|---|
| Suggestions are asked for, never automatic | test tools generate cases on request; optional work is not queued for people unasked, and a key is not spent unasked. Adding automation later moves nothing stored |
| One press asks for every issue of a release part that has nothing yet | a batch action for a per-item queue |
| Candidates are the issue's area; with no area, the whole project | D10 makes the area the shared index |
| Deprecated cases are never suggested; drafts and cases in review are | a retired case proves nothing; a draft is often the newest cover |
| A proposed case lands as a draft, in the issue's area, in no suite | every generated case lands for review; filing is a later choice |
| Accepting and rejecting are a signed-in person's | existing proposals; D52 |
| A rejected suggestion is not made again | a dismissed suggestion stays dismissed |
| Results fill the verdict only on a press, and screen or API is still chosen | a prefilled result saved unread is the failure to avoid (D52) |
| Failed if any case failed; Passed only when all passed | one failing proof fails; partial proof does not pass |
| A result counts only for this version and stack, after the issue was last done | an earlier run did not include the change |
| The newest result wins across configurations | release readiness does this today |
| A story counts its tasks' cases | the verdict is on the story (F8) |
| Run per issue or per release part, never the whole release | the unit one tester takes (D45); the brief rules out the whole release |
| A closed release shows today's links and results, with no snapshot | the verdict's note records what filled it |
| At most 20 waiting suggestions and 10 waiting proposals an issue | keeps a runaway job reviewable |

## Engineering calls

- A table of its own for suggested existing cases; proposed cases reuse `ai_proposal` with the issue and a
  reason. The server puts the issue's area on a proposed case that names none.
- A proposal's case is linked twice over: the web app adds the link as soon as accept answers, and a
  handler on the accepted event links it for every other path. The outbox delivers once a minute, too slow
  for a screen.
- `requestCaseSuggestions` is served by `Tcms.Assist` and stores the job itself, as the server-agent check
  does, so the job exists when the answer returns.
- One job per issue, deduplicated on the issue.
- The job may call only the two new tools, case search and case open, so it can change nothing else.
- Results are read from the executions themselves, not the reporting projection, which lags.
- The suggested verdict is computed by the server, so the web app and an assistant read one answer.
- `acceptAiProposal` takes an optional case; **Edit** reuses the case editor.
- A run made by hand can name its stack (`releaseStack`), as CI results do.
- Migration ~~`V32`; later features continue from `V33`~~ → `V42` (renumbered 2026-12-23 at plan 047's integration).
