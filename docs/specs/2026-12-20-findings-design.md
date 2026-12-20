# Findings verified before they are logged Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F17

Written in a queued session with no direction question asked and no approval pause: review
`## Defaults taken` and `## Engineering calls`, "Verifying is logging", "Only a signed-in person
decides" and "Open findings never stop a close" most of all. Built on the specs of F9, F10, F11 and F16,
none of which is built; code cited is on `master` (the .NET backend, `backend/src/Tcms.<Module>/`).

## Goal

What a run found (a failed test, a known problem that showed, something that works wrong) is listed in
the cut release as a full report. Anyone on the project checks one themselves and, with one
confirmation, turns it into the right thing: a new bug linked to the issue whose test found it, a
failed verdict on that issue when it is itself a bug that still fails, or a link to an open issue that
already describes it. Where nothing written decides what was expected, the finding is a question, ruled
a bug or closed. Today the team keeps this as report files and a hand-built register beside the tracker.

Out: filing a bug by hand (built); sending a bug to an outside tracker (the connections that exist); a
finding from outside a release's run.

## Architecture

A **finding** is its own record, not an issue (D24). It belongs to one run of one cut release, and it is
the link: it names the issue whose test found it and, once logged, the issue it became.

```mermaid
flowchart LR
  a[Tester's assistant] -- writes reports and notes --> api[Tracker API]
  p[Member] -- adds, completes, assigns --> api
  p -- verify and log, rule, close --> api
  api -- new bug --> issues[(issue)]
  api -- still fails: FAIL verdict --> checks[(release_check)]
  api -- already known: comment --> issues
  api --> pages[Release, findings, run and issue pages]
```

Approaches passed over:

- **An unverified issue in a hidden status.** It would sit in searches, counts and boards, and D24 makes
  an issue only after a person has checked it.
- **A finding as a field on a run's test result.** A known problem or something that works wrong has no
  failed test, and one result can find two faults.
- **(Chosen) A record of its own**, pointing at the run, the test result when there is one, and the
  issues.

## Components

| Component | Where | Does |
|---|---|---|
| Findings | `backend/src/Tcms.Tracker/Releases/Findings/` | reports, notes, files, completeness, numbering |
| Logging | same folder | verify and log, close, reopen, similar issues |
| Verdicts | `Releases/TestVerdictService.cs` | records the failed verdict of a returned finding |
| Issue writes | `Issues/IIssueWriteService.cs`, `Comments/` | creates the bug, posts comments |
| Packs | `Releases/Packs/PackPromptBuilder.cs`, `DefaultTestProcedure.md` | the prompt's report step |
| Tools | `packages/mcp`: `tcms_read_findings`, `tcms_write_finding` | what an assistant reports with |
| CLI | `packages/cli`: `release findings`, `finding`, `finding-save`, `finding-note` | the same from a shell |
| Screens | `frontend/src/features/releases/`, `features/tracker/` | findings list, finding, verify dialog, marks |

### A full report

| Part | Holds | Needed to verify |
|---|---|---|
| title | what goes wrong | always, from creation |
| kind | **bug** (something written decides what was expected) or **question** (nothing does) | — |
| severity | Critical, High, Medium (default), Low; becomes the bug's priority | — |
| steps | numbered, with preconditions and record ids | yes |
| expected | the expected result | bug |
| decided by | the criterion, comment, page or ruling that decides it | bug |
| actual | what happened | yes |
| environment | its name (`stage`); taken from the run | yes |
| build | taken from the run | yes |
| account | which test user and record ids, or "no sign-in"; never a password, PIN or token | yes |
| evidence | files, those of the test result it cites included, or why there is none | one of the two |
| found in | the issue of the release whose test found it; none for something outside every issue | no |
| still fails | the found-in issue is a bug and its own expected result still fails | no |
| fix side | the stack the fix lies on, or not sure | no |
| looks like | an issue the reporter thinks already describes it | no |

A report can be saved with parts missing, so nothing is lost mid-run. It reads **Not complete**, naming
them, and cannot be verified.

### States

```mermaid
stateDiagram-v2
  [*] --> OPEN: recorded
  OPEN --> LOGGED: verify and log
  OPEN --> CLOSED: not a bug, cannot reproduce, duplicate
  CLOSED --> OPEN: reopen
  LOGGED --> OPEN: reopen (added to an existing issue, or its issue was deleted)
```

**To verify** is OPEN. Each finding has a number in its release, an **owner** (whoever recorded it,
until a person assigns another) and **notes**, added and never edited. A note may name a later run that
saw the same thing again.

### Verifying is logging

One action, **Verify and log**: the person has checked it themselves and says what it becomes. It records
who and when.

| What it becomes | When offered | What happens |
|---|---|---|
| **A new bug** | always for a bug | A Bug issue is created from the report and linked to the found-in issue through the finding. No verdict is recorded; a button offers it. |
| **<KEY> still fails** | the found-in issue is itself a bug counted for testing and the release is not closed; preselected when the report says it still fails | A **Failed** verdict on it, with screen or API chosen by the person; the card goes back to Working (F10). No second bug. |
| **Already known** | always for a bug | The finding is linked to an open issue the person picks, which gets a comment with the report. No new issue. |

Before the choice, the dialog shows **similar**: open issues logged from findings of the same found-in issue,
the issue the reporter named, open issues with words of the title, and other open findings on the same
issue. It preselects nothing from this list.

**The new bug**: title, priority (from severity), stack (the fix side, else the found-in issue's) and
area (the found-in issue's, else the run's) are shown and editable; the person may leave the stack not
sure. Its description is the report in sections (steps, expected with what decides it, actual,
environment, build and account, evidence) and "Found while testing <KEY> in <stack> <version>". It takes
the found-in story's epic, no assignee and no release (it joins the open release when its fix merges,
D8), and is not must-test. Sorting fills audience and summary (F7).

### Questions and rulings

A question cannot be logged. A Member rules it:

- **It is a bug** — they write the expected result and what now decides it. The finding becomes a bug,
  with who ruled and when, and is then verified like any other.
- **Not a bug** — closed with the reason.

Either ruling is posted as a comment on the found-in issue, so the next cut's sheet writer and the next
tester read it (F11).

### Closing without logging

**Not a bug**, **Cannot reproduce** (both with a note) or **Duplicate** of another finding. A closed
finding can be reopened. Nothing is deleted.

### Only a signed-in person decides

A tester's own assistant records findings on its person's runs, completes their reports, and adds notes to
any finding of the release.
Verifying, ruling, closing, reopening and assigning are refused to every token. The in-app assistant,
the server agent and CI credentials write nothing about findings.

### Open findings never stop a close

A release closes by F10's rules. The close dialog says how many findings are still to verify, with a
link. A finding stays with the release it was seen in; after the close it can still be completed, ruled,
closed or logged, as a new bug or an already-known one. No new finding is recorded on a closed release,
and no verdict (F10). A finding that fails a must-test issue already blocks the close through that
issue's verdict.

### What a finding's files are

Its own, up to 20 of 100 MB each, and, when it cites a test result, that result's files. Nothing is
copied when it is logged: the logged issue serves them, so the bug's description shows them. A file of a
logged finding cannot be removed.

### The prompt

F16's **Report** part, which a stack's own procedure never replaces, gains:

- before recording, read this release's findings and the area's closed ones; the same thing already
  there gets a note "seen again", not a second finding;
- record one finding for each failed test, each known problem that showed and each thing that works
  wrong, complete; where nothing written decides what was expected, record a question;
- never verify, log, rule or close; tell the tester how many findings there are and where.

The default procedure's last step ("Draft bugs for the tester to read") goes.

## Data flow

1. Run 1 of Payments, Backend 2.4.0: test T4 fails. The assistant saves the result with a screenshot and
   records finding 1, citing T4, found in `FI-12`, and a question, finding 2.
2. The release page shows both under `FI-12`; its header reads "2 findings to verify".
3. A Member opens finding 1, reproduces it, presses **Verify and log**, sees no similar issue, and
   confirms a new bug on Backend. `FI-31` is created with the report and the screenshot.
4. The dialog offers **Record a verdict on FI-12**; they record Failed (F10, F16).
5. They rule finding 2 not a bug, with the reason; `FI-12` gets the comment.
6. `FI-31` is fixed, merges into Backend 2.5.0's open release and is tested there.

## Error handling

| Situation | What happens |
|---|---|
| Record a finding on an open release; on a closed one | `422 release-not-cut`; `422 release-frozen` |
| A run that is not this release's | `404` |
| A token records on, or edits a finding of, another person's run | `403` |
| The in-app assistant, the server agent or a CI credential writes | `403` (`assistant-not-allowed`, or no `project:contribute`) |
| A token verifies, rules, changes the kind, closes, reopens or assigns | `403 person-required` |
| Found in an issue that is not of this release | `422 not-a-release-issue` |
| A cited test with no result in the run | `422 not-a-run-result` |
| Verify with parts missing | `422 finding-incomplete`, naming them |
| Verify a question | `422 finding-question` |
| Verify, close or edit a finding that is not open | `422 finding-not-open` |
| Someone changed it since it was read | `409 finding-changed`; the page shows theirs and keeps what was typed |
| "Still fails" where the found-in issue is not a counted bug | `422 not-returnable` |
| "Still fails" on a closed release; a verdict recorded meanwhile | `422 release-frozen`; `409 check-changed` |
| Already known, naming a done issue or an epic | `422 issue-not-open` |
| Already known, naming another project's or an unknown issue | `404` |
| Duplicate of itself, or of a finding closed as duplicate | `422 not-a-duplicate-target` |
| Remove a file of a logged finding; any file after the close | `422 finding-logged`; `422 release-frozen` |
| A draft that is not the caller's | `409 not-your-draft` |
| Over 100 MB; disk nearly full | `413`; `507`, as F2 |
| Too long, over 20 files, close without a required note | `400` |
| Another company's or project's finding or file | `404` |

## Testing

- **Unit** (`Tcms.Tracker.UnitTests`): completeness, the offer and refusal rules of logging, the
  composed bug text, the state changes, the prompt's report part.
- **Acceptance** (`Tcms.IntegrationTests/Acceptance/Findings/`): every operation and criterion, with a
  session and a scripted assistant token.
- **Packages**: tools and commands through the contract fixtures.
- **Web**: Vitest and Testing Library journey tests J1–J4.
- No test drives a real assistant; the owner's first real release is the go-live check.

## Acceptance criteria

- **AC1** A tester's assistant or a Member records a finding against a run of a cut release: title, bug
  or question, and whatever else of the report it has. It has a number, shows who recorded it and
  whether an assistant did, and the release's findings list and the found-in issue's row show it.
- **AC2** A report shows what is missing to be complete: steps, what happened, environment, build,
  account, evidence or why there is none, and for a bug the expected result and what decides it.
  Environment and build are taken from the run. An incomplete report cannot be verified.
- **AC3** Files up to 100 MB attach to a finding from the web app, the command line and a local or hosted
  assistant; a finding that cites a test result shows that result's files too.
- **AC4** A release's findings are listed and filtered by status, kind, owner, area, stack and found-in
  issue, and each issue shows the findings found in it.
- **AC5** A finding has an owner and notes. It starts with whoever recorded it; a Member can assign it.
  A note can say a later run saw it again; no note is edited or removed.
- **AC6** Verify and log as a new bug creates a Bug issue carrying the report and its evidence, with the
  chosen priority, stack and area, linked to the found-in issue; the finding reads Logged with who
  verified it and when, and both issues' pages show the link.
- **AC7** When the found-in issue is itself a bug that still fails, verifying records a Failed verdict on
  it, with screen or API chosen by the person, sends it back to Working and creates no bug.
- **AC8** Before logging, the person sees issues and findings that may describe the same defect, and can
  link the finding to an open issue instead, which gets a comment with the report and no new issue is
  made.
- **AC9** A question cannot be logged. A Member rules it a bug, writing what now decides it, or closes it
  as not a bug with a reason; the finding shows who ruled, and the found-in issue gets the ruling as a
  comment.
- **AC10** A Member closes a finding as not a bug, cannot reproduce or duplicate of another, and can
  reopen it. Nothing is deleted.
- **AC11** Only a signed-in person verifies, rules, closes, reopens or assigns. An assistant records and
  completes findings only on its person's runs; the in-app assistant, the server agent and CI
  credentials write none.
- **AC12** Two people acting on one finding cannot both win: the second is told and sees the first's
  change, and one finding never creates two bugs.
- **AC13** Open findings do not stop a release from closing; the close dialog says how many there are.
  After the close they can still be completed, ruled, closed and logged, except as a verdict, and no new
  finding is recorded.
- **AC14** The prompt tells the assistant to read existing findings, record what it found as full
  reports and questions, add a note instead of a duplicate, and never verify or log; a stack with its own
  procedure keeps this.
- **AC15** From the command line and MCP an assistant lists and reads findings, records and completes
  them, attaches files and adds notes.
- **AC16** A developer's assistant working a logged bug, or an issue failed by a finding, is given the
  report and can read its files.
- **AC17** The run page shows the run's findings and offers to write one from a failed result, filled
  from the test and what was seen.
- **AC18** Nobody reads or changes a finding or its files of another company, or of a project they hold
  no grant on.

## Data model

**Engine:** PostgreSQL 17, migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner | Defined in | This feature |
|---|---|---|---|
| `runbook_run`, `runbook_run_result` | Tracker | F16 spec | read; a finding names its run and test |
| `release_check` | Tracker | F10, F16 specs | gains `finding_id` |
| `issue`, `issue_comment` | Tracker | `V3__tracker_core.sql` | the bug and the comments |
| `issue_type` | Tracker | `V3__tracker_core.sql` | gains `is_defect` |
| `attachment` | Storage | `V17__issue_media.sql` | gains the owner `FINDING` |

### Conventions

All per §3 of the system plan: `company_id` first with forced RLS, `TimeProvider`, UTC, UUIDv7.

### Entities

| Entity | Purpose | Lifecycle | Volume | New or changed |
|---|---|---|---|---|
| Release finding | one thing a run found | open → logged or closed, reopenable | a few to tens per release | new |
| Finding note | one remark | added only | a few per finding | new |
| Release check | a verdict | as F10 | as F10 | changed |
| Issue type | which type is a bug | — | six per project | changed |

### Tables

#### `release_finding` — new

`id uuid` (PK, UUIDv7), `company_id uuid` (FK `company`, forced RLS), and:

| Column | Type | Null | Constraint / note |
|---|---|---|---|
| `project_id` | uuid | no | FK `project`, cascade |
| `release_id` | uuid | no | FK `release`, cascade |
| `run_id` | uuid | no | FK `runbook_run`, cascade |
| `test_id` | uuid | yes | FK `runbook_test`; the result of this run it cites |
| `number` | int | no | 1, 2, … per release |
| `kind` | text | no | `BUG`, `QUESTION` |
| `severity` | text | no | `CRITICAL`, `HIGH`, `MEDIUM` (default), `LOW` |
| `title` | text | no | 1–200 |
| `steps`, `actual` | text | yes | at most 10 000 |
| `expected` | text | yes | at most 4 000 |
| `decided_by` | text | yes | at most 2 000 |
| `environment` | text | yes | at most 60 |
| `build` | text | yes | at most 100 |
| `account`, `no_file_reason` | text | yes | at most 500 |
| `found_in_issue_id` | uuid | yes | FK `issue`, set null |
| `still_fails` | boolean | no | default false |
| `stack_id` | uuid | yes | FK `stack`, set null; the fix side |
| `same_as_issue_id` | uuid | yes | FK `issue`, set null; the reporter's guess |
| `owner_id` | uuid | yes | FK `app_user` |
| `status` | text | no | `OPEN` (default), `LOGGED`, `CLOSED` |
| `outcome` | text | yes | `NEW_BUG`, `RETURNED`, `EXISTING` |
| `issue_id` | uuid | yes | FK `issue`, no action; what it became |
| `verified_by`, `verified_at` | | yes | |
| `ruled_by`, `ruled_at` | | yes | a question ruled a bug |
| `close_reason` | text | yes | `NOT_A_BUG`, `CANNOT_REPRODUCE`, `DUPLICATE` |
| `close_note` | text | yes | at most 2 000 |
| `duplicate_of_id` | uuid | yes | FK `release_finding` |
| `closed_by`, `closed_at` | | yes | |
| `row_version` | int | no | default 1; raised by every change |
| `created_at`, `created_by`, `updated_at` | | no | |
| `by_token` | boolean | no | recorded by an assistant or a script |
| `created_idempotency_key` | text | yes | |

**Keys & constraints:** unique (`company_id`, `release_id`, `number`); partial unique (`company_id`,
`release_id`, `created_idempotency_key`); CHECKs: `outcome`, `issue_id`, `verified_by` and `verified_at`
set exactly when `LOGGED`; `close_reason`, `closed_by` and `closed_at` set exactly when `CLOSED`;
`duplicate_of_id` set exactly when the reason is `DUPLICATE`.

**Indexes**

| Index | Columns | Serves |
|---|---|---|
| `ix_release_finding_release` | (`company_id`, `release_id`, `status`, `number`) | the release's list and counts |
| `ix_release_finding_project` | (`company_id`, `project_id`, `status`, `id` DESC) | the project list, an area's past findings |
| `ix_release_finding_found_in` | (`company_id`, `found_in_issue_id`) | an issue's page, similar |
| `ix_release_finding_issue` | (`company_id`, `issue_id`) | a logged issue's page and files |

#### `release_finding_note` — new

`id`, `company_id`, and `finding_id` (FK, cascade), `body text` (1–10 000), `run_id` (FK `runbook_run`,
null), `created_at`, `created_by`, `by_token`. Index (`company_id`, `finding_id`, `id`).

#### Changes

- `release_check.finding_id uuid` null FK `release_finding`, set null.
- `issue_type.is_defect boolean NOT NULL DEFAULT false`; set for the seeded `Bug`, and the seeding
  function sets it for a new project.
- `attachment.owner_type` CHECK gains `FINDING`.

### Reference and seed data

`is_defect` above. **Existing data & backfill:** every existing `Bug` type is set; no finding exists
before this feature.

### Diagrams

```mermaid
erDiagram
  runbook_run ||--o{ release_finding : found
  release_finding ||--o{ release_finding_note : has
  issue |o--o{ release_finding : "found in"
  issue |o--o{ release_finding : "became"
  release_finding |o--o{ release_check : "named by"
  release_finding ||--o{ attachment : evidence
```

### Ownership

Tracker owns every new table and column; `attachment` stays Storage's, read through its port.

### Migrations

`V31__findings.sql`, additive. Later features continue from `V32`.

### Open questions

None.

### Routed to data-architect

None.

## Experience

**Frontend agent:** `fe-react`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Release page | F8, F10, F11, F16 specs | findings under rows, the header count |
| Close dialog | F10 S3 | the count of findings to verify |
| Run page | F16 S4 | its findings, **Write finding** |
| Issue page | F10 S4, F16 | logged-from panel, findings found in it |
| Editor and renderer | F2: `MarkdownEditor.tsx`, `MarkdownText.tsx` | report text, files, notes |
| Issue search | `searchIssues` | picking an already-known issue |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member (tester) | verify a finding and log it | many times a release | a wrong bug wastes a developer; a missed one ships | AC6–AC8 |
| U2 | Member | rule a question | a few a release | decides what the product should do | AC9 |
| U3 | Member | see what was found and what is left to verify | daily while testing | routine | AC1, AC4, AC13 |
| U4 | Member | complete or write a report | weekly | routine | AC2, AC3, AC17 |

### Navigation

No new top-level destination. The findings list is reached from the release page's header; a finding from
the list, a release row, a run or an issue.

### Journeys

**J1 — U1 verify a new bug** (target: 3 steps)
1. S1 — a row's finding → S3
2. S3 — **Verify and log** → S4, **New bug**, confirm
3. S4 — the bug's key, **Record a verdict on <KEY>**
Failure: `finding-changed` → S3 shows the other change; `finding-incomplete` → the missing parts are
named and edited in place.
**Acceptance:** AC2, AC6, AC8, AC12

**J2 — U1 a bug that still fails** (target: 3 steps)
1. S3 — **Verify and log** → S4, **<KEY> still fails**, **Screen checked**, confirm
2. S1 — the row reads Failed
**Acceptance:** AC7

**J3 — U2 rule a question** (target: 2 steps)
1. S3 — **It is a bug** → write expected and what decides it → **Save**; or **Not a bug** → reason
**Acceptance:** AC9

**J4 — U4 write a finding from a failed result** (target: 2 steps)
1. Run page — a failed result's **Write finding** → S3 filled in
2. S3 — add account → **Save**
**Acceptance:** AC17, AC2

### Screens

#### S1 — Release page (delta)

**Regions:** header: **n findings to verify** and **Findings** → S2 · each issue row lists its findings:
number, title, question mark, status or logged key.
**Test ids:** `ReleaseContents.OpenFindingCount` · `ReleaseContents.FindingsLink` ·
`ReleaseContents.IssueFindings`
**Serves:** U3 · **Journeys:** J1

#### S2 — Findings

**Route:** `/projects/:projectId/releases/:releaseId/findings` · **Page type:** list
**Regions:** filters (status, To verify by default; kind; owner: mine, nobody, a person; area; stack), in
the address · row: number, title, kind, severity, found in, fix side, owner, status, **Not complete**,
logged key.
**States:** loading · empty ("Nothing found yet") · nothing matches · error with retry
**Test ids:** `Findings.List` · `Findings.StatusFilter` · `Findings.KindFilter` · `Findings.OwnerFilter` ·
`Findings.AreaFilter` · `Findings.StackFilter`
**Serves:** U3

#### S3 — Finding

**Route:** `/projects/:projectId/releases/:releaseId/findings/:findingId` (`new?runId=&testId=`) · **Page
type:** record
**Regions:** header (number, title, kind, severity, status, owner, release, run link, found in, who
recorded and verified) · **Not complete** naming the parts · the report, read and edited in place · files ·
notes with **Add note** · actions while open: **Verify and log**, or for a question **It is a bug** and
**Not a bug**; **Close** (cannot reproduce, duplicate of, not a bug); **Reopen** when allowed.
**States:** loading · saving · upload in progress (Save disabled) · changed by someone · logged and closed
(report read-only, notes open) · closed release · error with retry
**Test ids:** `Finding.Report` · `Finding.EditButton` · `Finding.SaveButton` · `Finding.MissingList` ·
`Finding.OwnerSelect` · `Finding.Files` · `Finding.NoteEditor` · `Finding.AddNoteButton` ·
`Finding.VerifyButton` · `Finding.RuleBugButton` · `Finding.CloseButton` · `Finding.ReopenButton`
**Serves:** U1, U2, U4 · **Journeys:** J1–J4

#### S4 — Verify and log dialog

**Regions:** similar issues and findings · **New bug** (title, priority, stack with **Not sure**, area) /
**<KEY> still fails** (Screen checked or API only, no default) / **Already known** (similar issue or search)
· confirm · after: the issue's key and **Record a verdict on <KEY>**.
**Test ids:** `VerifyFinding.SimilarList` · `VerifyFinding.OutcomeRadio` · `VerifyFinding.StackSelect` ·
`VerifyFinding.CheckedRadio` · `VerifyFinding.IssuePicker` · `VerifyFinding.ConfirmButton` ·
`VerifyFinding.VerdictButton`
**Serves:** U1 · **Journeys:** J1, J2

#### S5 — Run page and close dialog (delta)

**Regions:** run page: a failed result's **Write finding**, and the run's findings · close dialog: **n
findings still to verify** with a link.
**Test ids:** `Run.WriteFindingButton` · `Run.Findings` · `ReleaseStep.OpenFindings`
**Serves:** U4, U3 · **Journeys:** J4

#### S6 — Issue page (delta)

**Regions:** on a logged issue, **Found by testing**: each finding with its release, found-in issue and
report link · in **Testing**, the findings found in this issue, and on a verdict made from one, its link.
**Test ids:** `IssueDetail.FoundByTesting` · `IssueDetail.Findings`
**Serves:** U3

### Rendering plan

All `csr`: the product is a Vite SPA behind sign-in.

### Screen ↔ endpoint matrix

| Screen | Reads | Writes |
|---|---|---|
| S1 | `getReleaseContents` | — |
| S2 | `listFindings` | — |
| S3 | `getFinding` | `createFinding`, `updateFinding`, `assignFinding`, `addFindingNote`, `closeFinding`, `reopenFinding`, `removeFindingFile` |
| S4 | `listSimilarToFinding`, `searchIssues` | `logFinding` |
| S5 | `getRunbookRun`, `getReleaseContents` | — |
| S6 | `getIssue` | — |

### Cross-cutting

Status and kind carry text and icon, never colour alone. Every control works by keyboard. A press is
acknowledged within 100 ms; a region still loading at 300 ms shows a skeleton.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, permissions, pagination | §3; `docs/specs/openapi.yaml` | unchanged |
| `ReleaseContents`, `ReleaseIssue`, `TestVerdict` | F8, F10 specs | changed below |
| `getRunbookRun`, `getPackPrompt`, `createProjectUploadLink`, `removeRunFile` | F16 spec | changed below |
| Drafts, issue attachments | F2 spec | finding files are a new owner |

### API-wide contract

Per §3.

### Endpoint map

| Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|
| Findings | GET | `/projects/{projectId}/findings` | `listFindings` | `project:contribute` | 200 |
| Findings | POST | `/releases/{releaseId}/findings` | `createFinding` | `project:contribute`, tester | 201 (200 replay) |
| Finding | GET | `/releases/{releaseId}/findings/{findingId}` | `getFinding` | `project:contribute` | 200 |
| Finding | PUT | `/releases/{releaseId}/findings/{findingId}` | `updateFinding` | `project:contribute`, tester | 200 |
| Owner | PUT | `…/findings/{findingId}/owner` | `assignFinding` | `project:contribute`, person | 200 |
| Note | POST | `…/findings/{findingId}/notes` | `addFindingNote` | `project:contribute`, tester | 201 |
| Similar | GET | `…/findings/{findingId}/similar` | `listSimilarToFinding` | `project:contribute` | 200 |
| Log | POST | `…/findings/{findingId}/log` | `logFinding` | `project:contribute` and `issue:write`, person | 200 |
| Closure | PUT | `…/findings/{findingId}/closure` | `closeFinding` | `project:contribute`, person | 200 |
| Closure | DELETE | `…/findings/{findingId}/closure?rowVersion=` | `reopenFinding` | `project:contribute`, person | 200 |
| File | GET | `…/findings/{findingId}/attachments/{attachmentId}/content` | `getFindingFile` | `project:read` | 200 / 206 |
| File | DELETE | `…/findings/{findingId}/attachments/{attachmentId}` | `removeFindingFile` | uploader or `project:settings` | 204 |

**Tester** and **person** are F16's: a person is a session; a tester is a person or a token whose purpose
is `API`.

**Changed:**

- `ReleaseContents` gains `openFindingCount`; `ReleaseIssue` gains `findings: FindingMark[]`, a story's
  including its tasks'.
- `RunbookRun` gains `findings: FindingMark[]`.
- Issue detail gains `findings: FindingSummary[]` (found in it) and `loggedFrom: FindingSummary[]`;
  `TestVerdict` and its summary gain `findingId?`, `findingNumber?`.
- Agent context `failedVerdict` gains `finding?: Finding`.
- The issue attachment `GET …/content` also resolves the files of findings logged to the issue.
- `removeRunFile` refuses a file of a result a logged finding cites (`422 finding-logged`).
- `getPackPrompt`'s report part (`## Architecture`, "The prompt").

### Shared schemas

| Schema | Fields |
|---|---|
| `FindingKind`, `FindingStatus`, `FindingOutcome`, `FindingCloseReason` | the values of `## Data model` |
| `FindingMissing` | `STEPS`, `EXPECTED`, `DECIDED_BY`, `ACTUAL`, `ENVIRONMENT`, `BUILD`, `ACCOUNT`, `EVIDENCE` |
| `FindingMark` | `id`, `number`, `releaseId`, `title`, `kind`, `status`, `issueKey?` |
| `FindingSummary` | `FindingMark` plus `severity`, `missing: FindingMissing[]`, `outcome?`, `closeReason?`, `foundInKey?`, `stackId?`, `areaId?`, `areaName?`, `owner?: UserRef`, `runId`, `runNumber`, `stackName`, `version` (of the release), `createdAt`, `byAssistant` |
| `Finding` | `FindingSummary` plus `steps?`, `expected?`, `decidedBy?`, `actual?`, `environment?`, `build?`, `account?`, `noFileReason?`, `testId?`, `testKey?`, `stillFails`, `sameAsKey?`, `attachments: Attachment[]`, `notes: FindingNote[]`, `createdBy`, `verifiedBy?`, `verifiedAt?`, `ruledBy?`, `ruledAt?`, `closedBy?`, `closedAt?`, `closeNote?`, `duplicateOf?: FindingMark`, `returnable`, `rowVersion` |
| `FindingReport` | `title`, `kind`, `severity?`, `steps?`, `expected?`, `decidedBy?`, `actual?`, `environment?`, `build?`, `account?`, `noFileReason?`, `foundInKey?`, `testId?`, `stillFails?`, `stackId?`, `sameAsKey?`, `draftIds?` (at most 20) |
| `FindingInput` | `FindingReport` plus `runId` |
| `FindingUpdate` | `FindingReport` plus `rowVersion` |
| `FindingNote` | `id`, `body`, `runId?`, `runNumber?`, `createdBy`, `createdAt`, `byAssistant` |
| `FindingAssign` | `ownerId?`, `rowVersion` |
| `FindingLog` | `rowVersion`, `outcome`, `title?`, `priority?`, `stackId?`, `areaId?`, `checked?`, `replaces?`, `issueKey?` |
| `FindingClosure` | `rowVersion`, `reason`, `note?`, `duplicateOfId?` |
| `SimilarToFinding` | `issues[]` of `{key, title, statusName, reason}`, `findings: FindingSummary[]` |

`reason` in `SimilarToFinding` is `SAME_SOURCE | REPORTER | TITLE`. `version` is the release's version
string on these shapes, so the concurrency number is `rowVersion`. `updateFinding` replaces the whole
report: an optional member left out is cleared, except `severity`, which then stays. `draftIds` adds
files. Every schema and inline object carries its `required` array; nullable members are required and
nullable in responses.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. **This feature:** ids exist, are visible, then the
record is in the right state, then `rowVersion`; texts are trimmed and an empty one is absent;
changing a question into a bug needs `expected` and `decidedBy`; `foundInKey` an issue of the release; `testId` a test with a result in the run; `stackId` a stack of the
project; `sameAsKey` and `issueKey` issues of the project; `draftIds` the caller's drafts in the project;
`log` takes `checked` exactly for `RETURNED` and `issueKey` exactly for `EXISTING`; `note` required for
`NOT_A_BUG` and `CANNOT_REPRODUCE`; `duplicateOfId` exactly for `DUPLICATE`.

### Endpoints

#### GET `/projects/{projectId}/findings`
**Acceptance:** AC4, AC14. Query: `releaseId`, `areaId`, `noArea`, `status`, `kind`, `ownerId`,
`unowned`, `stackId`, `issueKey` (found in), `page`, `size`. `{items: FindingSummary[], page, size,
total}`, newest first; with `releaseId`, by number.

#### POST `/releases/{releaseId}/findings`
**Acceptance:** AC1–AC3, AC11, AC13. `Idempotency-Key` as `createIssue`. `FindingInput` → `Finding`.
`environment` and `build` absent are taken from the run.

#### GET, PUT `/releases/{releaseId}/findings/{findingId}`
**Acceptance:** AC1–AC3, AC9, AC11, AC12. A session that changes `kind` from `QUESTION` to `BUG` with
`expected` and `decidedBy` is a ruling: it is recorded and commented on the found-in issue. Errors:
`409 finding-changed`; `422 finding-not-open`; `403 person-required`.

#### PUT `…/owner`, POST `…/notes`
**Acceptance:** AC5. A note is allowed in every state.

#### GET `…/similar`
**Acceptance:** AC8. At most 5 issues and 5 open findings.

#### POST `…/log`
**Acceptance:** AC6–AC9, AC12, AC13, AC16. `FindingLog` → `Finding` with `issueKey`. Errors:
`422 finding-incomplete`, `finding-question`, `finding-not-open`, `not-returnable`, `issue-not-open`,
`release-frozen`; `409 finding-changed`, `check-changed`.

#### PUT, DELETE `…/closure`
**Acceptance:** AC9, AC10. `PUT` takes `FindingClosure`. Closing a question as `NOT_A_BUG` comments on the
found-in issue. `DELETE` reopens a closed finding, a logged one that was added to an existing issue, or
one whose issue was deleted. Errors: `422 finding-not-open`, `not-a-duplicate-target`.

### Pagination, filtering & sorting

As the list endpoint; other reads are one response.

### Versioning & deprecation

Additive.

### Outbound webhooks

None. The issue created raises what `createIssue` raises.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | all | |
| `@tcms/mcp` | list, get, create, update, note, upload link | `tcms_read_findings` (`view`: `list`, `finding`, `similar`), `tcms_write_finding` (`create`, `update`, `note`, `upload-link`). No log, close or assign arm |
| `@tcms/cli` | the same | `release findings STACK [VERSION]`, `release finding STACK [VERSION] N`, `finding-save`, `finding-note` |

### Telemetry

Spans `tracker.release.finding.create`, `tracker.release.finding.log`; counter
`tcms.tracker.releases.findings` tagged `event` (`recorded`, `logged`, `closed`, `reopened`) and `as`
(`new_bug`, `returned`, `existing`, `not_a_bug`, `cannot_reproduce`, `duplicate`).

### Open questions

None.

## Decisions from the interview

None: no direction question was open. Settled by the system plan and used as given: D24 (a finding first,
a bug or a question, an issue only after a person checked it, the link or the failed verdict), D9 and D46
(a cut list does not change), D11 (its link is another thing), D51–D52 (verdicts), D54–D55 (what decides a
condition), D56 and D59 (who writes what assistants obey), D58 (what a run records).

## Defaults taken

| Call | Practice it follows |
|---|---|
| Verifying and logging are one action: no "verified, not yet logged" state | triage confirms a report and files it in one step |
| Only a signed-in person verifies, rules, closes, reopens and assigns; assistants write and complete reports | D24's "a person has checked it themselves" |
| Anyone on the project may verify, the person whose run found it included, and may rule a question | a small team; D4's Member does everything but settings |
| An incomplete report can be saved and cannot be verified; the parts are those the team already requires | a bug nobody can reproduce wastes the developer |
| The account is the test user and record ids, never a sign-in value | system plan assumption 18 |
| Open findings never stop a close; the dialog counts them | the system plan names what stops a close; a failing must-test issue already does |
| A finding stays workable after its release closes; no new one is recorded, and "still fails" is then not offered (log a new bug) | a fault that shipped still needs a ticket; a closed release's verdicts are frozen |
| A new bug records no verdict on the found-in issue; the dialog offers one | whether a side fault fails the story is the tester's call |
| The new bug takes severity as priority, the fix side or the found-in issue's stack, its area and epic; no assignee, release or must-test mark | the team's own logging rules leave triage to the team |
| "Still fails" is preselected from the report and chosen by the person, only for a found-in bug | D24 |
| Already known needs an open issue, which gets a comment; a done one is a new bug | a regression is a new ticket |
| Similar issues are shown and none is preselected | only a person knows two faults are one |
| Closed as not a bug, cannot reproduce or duplicate, each reopenable; nothing deleted | common triage states |
| A ruling on a question is posted on the found-in issue | the next sheet and tester read the issue |
| The owner is whoever recorded it until assigned | the person who saw it checks it first |
| An assistant adds "seen again" instead of a second finding | one defect, one record |
| A finding is added to any run by a Member, and by an assistant only to its person's runs | as a run's results (F16) |
| A report can be edited while open; no version history | it is checked once and then becomes an issue |
| Severity starts at Medium | as an issue's priority |
| No notification | F14 shows what waits on a person |

## Engineering calls

- **The finding row is the link**: `found_in_issue_id` and `issue_id`. No issue-to-issue link table, and
  F9's `issue_dependency` is untouched.
- **The bug is created through the issue create service**, so keys, defaults, events and sorting apply.
- **Logging is one transaction** holding the finding's row, the issue or verdict or comment, and the
  finding's state, so a double press creates one bug.
- **Files are not copied**: the logged issue's attachment path resolves the files of findings logged to
  it, the cited result's included.
- **The failed verdict goes through `TestVerdictService`**, and `release_check.finding_id` names the
  finding; it names the run too when that run reported on the issue.
- **`issue_type.is_defect`** says which type is a bug, not its name.
- **`rowVersion` guards every change** to a finding; its `version` member is taken by the release's.
- **Similar issues are a word match on titles** in the database, with no model.
- **Numbers are given under the release's row lock.**
- **No new permission key.** **Migration `V31`**; later features continue from `V32`.
