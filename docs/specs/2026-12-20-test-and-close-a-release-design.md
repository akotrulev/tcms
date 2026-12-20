# Test and close a cut release Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F10

Written in a queued session with no direction question asked and no approval pause: review
`## Defaults taken` and `## Engineering calls`, the first four defaults most of all. Code cited here is
on `master` (the .NET backend, `backend/src/Tcms.<Module>/`). Media (F2, plan 035) is built there.
Stacks (F3, plan 036), the board (F4, plan 037), merged pull requests (F5, plan 038), issue sorting
(F7, plan 040), the cut (F8, plan 041) and needs between stacks (F9, plan 042) are not: this feature
builds on their specs.

## Goal

A tester works through a cut release on stage and records, on each issue for testing, passed, failed
or not tested, with a note, evidence and whether a screen was checked. A failed issue goes back to
Working and stays in the release until its fix is merged and it passes. When testing is done, someone
marks the release **in production**, records one **smoke test**, and **closes** the release. A
must-test issue that has not passed stops the close.

In: verdicts and who gave them, re-recording and clearing one, the history; screen checked or API
only; not tested and why; must-test issues; area states (To do, In test, Tested); counts, and filters
by person, area state and result; copying the passed and the failed keys; the production mark; the
smoke test; closing and what it does with issues that did not pass; needs between stacks at production
and closing (F9's rule). Out: what to check and the run prompt (F11); a verdict recorded by an
assistant's run (F16); findings (F17); linked case results beside a verdict (F12); deploying anything;
notifications (F14 shows what waits on a person).

Words used below (`docs/business-model/glossary.md`): a **verdict** is a tester's passed, failed or
not tested on one issue of a cut release; an issue is **ready to re-test** when its latest verdict is
failed and it is done again; **must-test** marks an issue the release cannot close without passing;
an issue is **carried over** when closing moves it, still not passed, to the stack's next release.

## Architecture

```mermaid
flowchart LR
    t[Tester] -->|verdict, area started| api[.NET API, Tracker releases]
    t -->|production, smoke test, close| api
    api -->|one transaction| db[(release_check, release, issue)]
    api -->|fail or pass| mover[status mover, F4]
    api -->|evidence| files[attachment, F2]
    member[Member or assistant] -->|read contents, states, keys| api
```

- **One record of what a person checked** (`release_check`): a verdict on an issue, or the release's
  smoke test. Rows are only added; the latest is current. Nothing overwrites a failure or its evidence.
- **States are derived, not stored**: an issue's test state from its latest check and its status, an
  area's from its issues.
- **The production mark is a time on a cut release**, not a fourth release state (system plan D7 keeps
  Open, Cut, Closed).
- **Closing is one transaction**: refuse or close, and carry over what did not pass.

Approaches passed over:

- *A verdict column on the issue* — a second cut of the same issue (carried over) would overwrite the
  first release's record.
- *Deciding the area state by a tester's own switch* — "Tested" with untested issues would be
  possible; derived, it cannot lie.
- *Refusing the production mark while a must-test issue is failed* — the product deploys nothing, so
  refusing to record what happened only makes the record wrong. It warns; closing is what refuses.
- *Leaving a failed issue in the closed release* — its fix, merged later, would be recorded as part of
  a release that shipped without it.

## Components

| Unit | Where | Does | Depends on |
|---|---|---|---|
| Test state | `Tcms.Tracker/Releases` | Pure: (latest check, status kind, when entered) → issue state; issue states → area state; blockers | — |
| Verdicts | `Tcms.Tracker/Releases` | Records, clears, lists; moves the issue | status mover (F4), files (F2) |
| Check files | `Tcms.Tracker/Attachments` | Claims drafts for a check, serves and removes them | storage |
| Production, smoke, close | `Tcms.Tracker/Releases` | The three steps, their refusals, joint steps, carry-over | test state, need check (F9) |
| Need check (F9) | `Tcms.Tracker/Releases` | Gains the In production stage and "failed counts as behind" | — |
| Reads | release contents, release list, issue detail, board card, agent context | Carry verdicts and states | test state |
| Frozen closed release | `Tcms.Tracker` | Refuses every write to a closed release's checks, files and areas | — |
| Screens | `frontend/` | The release page, verdict and smoke-test drawers, step dialogs, list, issue page, card | the contract |
| `packages/cli`, `packages/mcp` | | Read states and keys, mark must-test, start an area | the contract |

## Data flow

**An issue's test state.** Only issues for testing (F8's counted set) have one; a story's tasks are
covered by the story's.

| Latest check on (release, issue) | Issue now | State |
|---|---|---|
| none, or cleared | any | **To test** |
| passed | any | **Passed** |
| not tested | any | **Not tested** |
| failed | not done, or done since before the check | **Failed** |
| failed | done, entered after the check | **Ready to re-test** |

**Recording a verdict** (a cut or in-production release, a signed-in person):

1. The request names the result, whether a screen was checked (passed and failed), the note, and the
   verdict it replaces (none for the first).
2. In one transaction: the release is locked and not closed; the latest check is still the one named;
   the row is added; files the note names are claimed for it.
3. **Failed** on a done issue: the status mover moves it to the Working status. It stays in this release
   (F4, D31). Where the move is refused by the project's workflow, the verdict stands and the row says
   the issue is still marked done.
4. **Passed** on an issue that is not done: the mover moves it to Done, in this release. A refusal
   (review-to-close) leaves the verdict and says why.
5. **Not tested** or **cleared** after a failure that moved the issue: it returns to Done, only if
   nothing changed its status since that move (an earlier failure's move in this release counts).

**The fix.** Its pull request moves the card as F5 says: In review, then Done in the same release, and
the issue reads **Ready to re-test**. A merge held by review-to-close reads "Fix merged, waiting for a
second person".

**An area's state** (per release area, and per part): **To do** — no verdict on any of its issues and
nobody has started it; **In test** — started, or at least one verdict, and not Tested; **Tested** —
every issue is passed, failed or not tested (none to test, none ready to re-test). **Start testing**
on an area nobody owns also makes the person its owner.

**Production, smoke test, close.**

1. **Mark in production.** A signed-in person. The dialog lists every issue that has not passed, by
   state, and the needs that would be left behind; confirming records who and when. It can be undone
   while the release is not closed; the smoke test goes with it.
2. **Smoke test.** One per release, passed or failed, with a note and evidence. Recording again
   replaces it; the history keeps both. A failed one blocks closing.
3. **Close.** Refused while the release is not in production, the smoke test has not passed, or a
   must-test issue is not passed. The dialog lists every other issue that has not passed and what will
   happen to it. In one transaction:
   - the release becomes Closed, with who and when;
   - every issue that is **Failed** or **Ready to re-test** moves to the stack's open release with its
     tasks: **in** it when done, **targeting** it when not (F3), so the fix is tested at the next cut
     (there always is one: F3 refuses to archive a stack with a cut release);
   - issues **To test** or **Not tested** stay: they shipped unverified, and the record says so;
   - history records each move; the audit trail records the close.

**Needs** (F9's rule, D48–D49). The stages are now not in a release, open, cut, in production, closed.
An issue **has failed** when its latest verdict in the release it is in now is failed (Failed or Ready
to re-test); such an issue counts as behind, at the cut as well. A carried-over issue has no verdict in
its new release, and its lower stage speaks for it. At the production
mark and at closing, a need of an issue in the release is **unmet** when the needed issue failed, or is
not taking the same step and its stage is below the one being taken. The dialog names each pair; the
step goes on only after the person says so. Where the needed issue's release is ready for the same step
(cut and not yet in production; or closable), the dialog offers to take both, all or nothing.

**After closing** the release is read-only. Its page lists its issues and, under **Carried to the next
release**, those that moved, with the verdict they left with.

## Error handling

| Case | What happens |
|---|---|
| An assistant or CI credential records or clears a verdict, marks or unmarks production, records a smoke test, closes, or clears must-test on an issue of a cut release | `403 person-required` |
| Someone with no `project:contribute` writes | `403` |
| Verdict or step on an open release; on a closed one | `422 release-not-cut`; `422 release-frozen` |
| Verdict on an issue that is not one for testing in this release | `422 not-a-release-issue` |
| Failed or not tested with no note; passed or failed without screen or API; `checked` or note where not allowed | `400` |
| Someone else recorded since the page loaded | `409 check-changed`; the drawer shows theirs |
| Clear when there is no current verdict | `409 check-changed` |
| Mark production twice; unmark or smoke test when not in production | `422 release-already-in-production`; `422 release-not-in-production` |
| Close without a passing smoke test; with a must-test issue not passed | `422 release-smoke-not-passed`; `422 release-must-test-unpassed`, naming the keys |
| The issues that have not passed differ from those the dialog showed | `409 release-changed`; the dialog reloads |
| An unmet need not acknowledged, or added since | `409 release-needs-unmet`, naming the pairs |
| Joint step naming a release twice; of another project | `400`; `404` |
| Any release of a joint step refused | Its refusal, naming the release; nothing happens |
| A verdict arrives while the release closes | It waits, then gets `422 release-frozen` |
| Removing evidence of a closed release | `422 release-frozen` |
| Deleting a carried-over issue | Allowed, as for any issue in no cut or closed release (F8); its checks and evidence stay with the closed release, hidden with the issue |
| Another company's or project's release, check or file | `404` |

## Testing

- **API:** acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/Testing/`, the racing
  verdict and close included.
- **Rules:** unit tests over the state, blocker, carry-over and need tables.
- **Web:** Vitest and RTL journey tests; **CLI and MCP:** package tests through the contract fixtures.
- No browser e2e suite exists; the gate task walks J1–J4 by hand.

## Acceptance criteria

- **AC1** — A Member records passed, failed or not tested on an issue of a cut release, saying for
  passed and failed whether a screen was checked or the API only; the release shows the result, who
  gave it and when. Failed and not tested need a note.
- **AC2** — Screenshots, recordings and files pasted, dropped or picked into the note show where they
  were put, up to 100 MB each, and can be removed by their uploader or a Manager while the release is
  not closed.
- **AC3** — Recording again or clearing keeps every earlier verdict with its note and evidence in the
  issue's history for that release; a cleared issue reads To test. A verdict recorded by someone else
  in the meantime is not overwritten: the person is told and sees it.
- **AC4** — Only a signed-in person with access to the project records or clears verdicts, marks or
  unmarks production, records a smoke test or closes. Assistants and CI credentials read them.
- **AC5** — A failed issue goes back to Working, stays in the release, and its board card says it
  failed in that release until it is done again. Its stack and release cannot be changed.
- **AC6** — When the failed issue is done again (its fix merged, or moved by hand) it reads Ready to
  re-test; a fix held for a second person says so. Passing it reads Passed. Passing an issue that is
  not done moves it to Done in the same release. A failure cleared or changed to not tested returns the
  issue to Done when nothing else moved it since.
- **AC7** — The issue's own page shows its verdicts per release with notes and evidence, and the
  assistant working the issue is told why it failed.
- **AC8** — The release page shows how many issues are to test, passed, failed, ready to re-test and
  not tested, in total and per audience and area, how many areas are tested, and per person their
  areas and what is left.
- **AC9** — The page filters by person (area owner: mine, nobody, a person), area state, result and
  must-test, beside audience, area and search, and keeps all of this in the address.
- **AC10** — Each area, or part, reads To do, In test or Tested as `## Data flow` says; Start testing on
  an unowned area makes the person its owner.
- **AC11** — One press copies the passed issues' keys, another the failed and ready-to-re-test ones.
- **AC12** — Any Member marks an issue must-test, on the issue or the release page; an assistant and a
  CI credential may mark it and may not unmark it on a cut release. Each change is in the issue's
  history. A story is must-test when it or a task listed under it is.
- **AC13** — A Member marks the release in production after seeing what has not passed; the release
  shows who and when. It can be undone while the release is not closed.
- **AC14** — Once in production, one smoke test, passed or failed with a note and evidence, is
  recorded; a failed one needs a note; recording again replaces it; undoing production discards it.
- **AC15** — Closing is refused while the release is not in production, the smoke test has not passed,
  or a must-test issue has not passed, and the page says which.
- **AC16** — Closing first lists every issue that has not passed and what happens to it, needs a
  confirmation, and is refused if that list changed meanwhile. The release shows Closed, by whom and
  when.
- **AC17** — At closing, failed and ready-to-re-test issues move to the stack's next open release
  (in it when done, targeting it when not) and are listed on the closed release as carried over; issues
  to test or not tested stay in it.
- **AC18** — A closed release is read-only: no verdict, smoke test, production, evidence or area change.
- **AC19** — The production mark and closing name every need that would be left behind or whose needed
  issue failed, require a confirmation, and offer to take the other release the same step when it is
  ready, all or nothing. A failed needed issue also counts at the cut.
- **AC20** — The release list shows In production, and for cut and closed releases how many passed,
  failed and are left, in place of the readiness meter.
- **AC21** — From the command line and MCP a person's assistant reads a cut release with each issue's
  result and state and the passed and failed keys, marks an issue must-test and starts an area.
- **AC22** — Nobody reads or changes a release, verdict or evidence of another company, or of a project
  they hold no grant on.
- **AC23** — The history of each issue records its verdicts and a carry-over; the audit trail records
  the verdicts, the production mark, the smoke test and the close, naming who.

## Data model

**Engine:** PostgreSQL 17 (detected, `compose.yaml`), migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner (module) | Defined in | This feature |
|---|---|---|---|
| `release` | Tracker | F3, F8 specs | gains the production mark and `closed_by`; first writer of `CLOSED` and `closed_at` |
| `release_area` | Tracker | F8 spec | gains the started mark |
| `issue` | Tracker | `V3__tracker_core.sql`; F3, F4, F8 specs | gains `must_test` |
| `attachment` | Storage | `V17__issue_media.sql` | gains the owner `RELEASE_CHECK` |
| `issue_dependency` | Tracker | F9 spec | read |

### Conventions

All per §3 of the system plan: `company_id` first with forced RLS, `TimeProvider`, UTC, UUIDv7.

### Entities

| Entity | Owning module | Purpose | Lifecycle | Volume | New or changed |
|---|---|---|---|---|---|
| Release check | Tracker | One verdict or smoke test a person recorded | added only; never edited | one or a few per issue per release | new |
| Release | Tracker | As F8 | Open → Cut → (in production) → Closed | as F3 | changed |
| Release area | Tracker | As F8 | started or not | as F8 | changed |
| Issue | Tracker | Must-test mark | — | as today | changed |

### Tables

#### `release_check` — new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK, UUIDv7; newest id is the current row |
| `company_id` | uuid | no | — | FK `company`; forced RLS |
| `release_id` | uuid | no | — | FK `release`, cascade |
| `issue_id` | uuid | yes | — | FK `issue`, cascade; null is the smoke test |
| `result` | text | no | — | `PASS`, `FAIL`, `NOT_TESTED`, `CLEARED`; smoke: `PASS`, `FAIL` |
| `checked` | text | yes | — | `SCREEN`, `API_ONLY`; set exactly for an issue's `PASS` and `FAIL` |
| `note` | text | yes | — | at most 20 000; required for `FAIL` and `NOT_TESTED` |
| `moved_at` | timestamptz | yes | — | the status time a `FAIL` gave the issue when it moved it |
| `created_at` | timestamptz | no | `now()` | |
| `created_by` | uuid | no | — | FK `app_user`, restrict |

**Keys & constraints:** CHECKs for the result, `checked` and note rules above.
**Indexes**

| Index | Columns | Serves |
|---|---|---|
| `ix_release_check_current` | (`company_id`, `release_id`, `issue_id`, `id` DESC) | current and history, one release |
| `ix_release_check_issue` | (`company_id`, `issue_id`, `id` DESC) | an issue's verdicts, board marks |

**Retention:** with the release.

#### `release` — changed

`production_at timestamptz` null, `production_by uuid` null FK `app_user`, `closed_by uuid` null FK
`app_user`; CHECK `production_at IS NULL OR status <> 'OPEN'`. A release closed by import has no
production mark.

#### `release_area` — changed

`testing_started_at timestamptz` null.

#### `issue` — changed

`must_test boolean NOT NULL DEFAULT false`.

#### `attachment` — changed

`owner_type` CHECK gains `RELEASE_CHECK`.

### Reference and seed data

None. **Existing data & backfill:** none: nothing was cut or tested before this feature.

### Diagrams

```mermaid
erDiagram
    release ||--o{ release_check : "checked in"
    issue |o--o{ release_check : "verdict on"
    release_check ||--o{ attachment : evidence
```

```mermaid
stateDiagram-v2
    Cut --> InProduction: mark in production
    InProduction --> Cut: undo
    InProduction --> Closed: smoke passed, must-test passed
```

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `release_check`, `release`, `release_area`, `issue` | Tracker | — | — |
| `attachment` | Storage | Tracker | the existing storage port |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | `V28__release_testing.sql` | `release_check` with RLS and grants, the `release`, `release_area`, `issue` columns, the widened owner check | `V19`–`V27` | yes: additive |

### Open questions

None.

### Routed to `data-architect`

None.

## Experience

**Frontend agent:** `fe-react`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Cut release page | F8 spec S2; `frontend/src/features/releases/` | verdicts, states, steps |
| Editor and renderer | F2: `frontend/src/components/MarkdownEditor.tsx`, `MarkdownText.tsx` | note and evidence |
| Release list | F3 spec | testing counts, In production |
| Issue page | `frontend/src/features/tracker/IssueDetailPage.tsx`; F9 needs section | testing section, must-test |
| Board card face | F4 spec S1; F9 marks | failed mark |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member (tester) | record a result on each issue of my areas | many times a day while testing | routine | AC1–AC3, AC10 |
| U2 | Member | see where the release stands, by person and area | daily | routine | AC8, AC9, AC11 |
| U3 | Member (developer) | see what failed and why, and fix it | weekly | routine | AC5–AC7 |
| U4 | Member | mark production, smoke test, close | weekly | irreversible | AC13–AC19 |

### Navigation

No new destination: everything is on the release page, the issue page, the board and the release list.

### Journeys

**J1 — U1 test an issue** (target: 3 steps)
1. S1 — **Mine** → `GET …/contents`
2. S1 — a row's **Record** → S2, choose result and screen or API, paste a screenshot, **Save** →
   `PUT …/verdict`
3. S1 — the row, the area and the counts update
Failure: `check-changed` → S2 shows the other verdict, keeps what was typed.
**Acceptance:** AC1–AC3, AC10

**J2 — U3 fix a failure** (target: 2 steps)
1. S5 board card "Failed in Backend 2.4.0" → S4 issue page: note and evidence
2. Fix merged → S1 the row reads Ready to re-test
**Acceptance:** AC5–AC7

**J3 — U4 ship** (target: 3 steps)
1. S1 — **Mark in production** → S3 dialog → confirm
2. S1 — **Record smoke test** → S2 (smoke) → save
3. S1 — **Close release** → S3 dialog → confirm
Failure: a refusal keeps the dialog open with why; `release-changed` reloads its list.
**Acceptance:** AC13–AC18

**J4 — U4 joint close** (target: 1 added step)
1. S3 — **Close Backend 2.5.0 too** → its list joins the dialog → confirm
**Acceptance:** AC19

### Screens

#### S1 — Release page, cut, in production or closed (delta on F8 S2)

**Route:** `/projects/:projectId/releases/:releaseId` · **Actors:** Member, Manager · **Page type:**
grouped list
**Regions:**
- header: state (**Cut**, **In production** since/by, **Closed** by/when), the counts by test state,
  areas tested *n* of *m*, the smoke test, must-test issues still blocking (linked), and the one primary
  action for the state (**Mark in production** → **Record smoke test** → **Close release**);
  **Undo production** and **Copy passed** / **Copy failed** beside it. This replaces the readiness panel
  on cut and closed releases.
- **By person:** per owner, areas by state and issues passed, failed, left; a row is a filter.
- filters: F8's, plus area state, result, must-test.
- area group header: state chip; **Start testing** while To do.
- row: F8's row plus a result chip (icon and words) with screen or API, who and when; "Fix merged,
  ready to re-test" / "waiting for a second person" / "still marked done"; **Must test** mark and
  toggle; **Record**; needs (F9) with "failed testing".
- closed: **Carried to the next release** list; no actions.
**States:** as F8, plus saving a row · a step refused · closed by import (no production mark and no
checks: no testing summary)
**Data needed:** contents with verdicts, areas with state, carried, smoke test
**Test ids:** `ReleaseContents.Counts` · `ReleaseContents.ByPerson` · `ReleaseContents.StateFilter` ·
`ReleaseContents.ResultFilter` · `ReleaseContents.MustTestFilter` · `ReleaseContents.AreaStateChip` ·
`ReleaseContents.StartTestingButton` · `ReleaseContents.ResultChip` · `ReleaseContents.RecordButton` ·
`ReleaseContents.MustTestToggle` · `ReleaseContents.CopyPassedButton` ·
`ReleaseContents.CopyFailedButton` · `ReleaseContents.ProductionButton` ·
`ReleaseContents.SmokeTestButton` · `ReleaseContents.CloseButton` ·
`ReleaseContents.UndoProductionButton` · `ReleaseContents.CarriedList`
**Serves:** U1, U2, U4 · **Journeys:** J1, J3

#### S2 — Verdict and smoke test drawer

**Regions:** issue key, title, summary; result (**Passed**, **Failed**, **Not tested**; smoke: two) ;
**Screen checked** / **API only** (no default); note with paste, drop and pick; **Save**, **Clear**;
history below, newest first, with notes and evidence.
**States:** loaded · loading history · saving · upload in progress (Save disabled) · changed by someone
**Test ids:** `Verdict.ResultRadio` · `Verdict.CheckedRadio` · `Verdict.NoteEditor` · `Verdict.SaveButton`
· `Verdict.ClearButton` · `Verdict.History`
**Serves:** U1 · **Journeys:** J1, J3

#### S3 — Production and close dialog

**Regions:** what will happen; **Stops closing** (close only, confirm disabled while any); **Not
passed** grouped by state with "moves to Backend 2.5.0" or "stays, unverified"; **Needs** pairs with
"Close Backend 2.5.0 too" and **Go on without them**; confirm.
**Test ids:** `ReleaseStep.Blockers` · `ReleaseStep.UnpassedList` · `ReleaseStep.NeedsList` ·
`ReleaseStep.AlsoButton` · `ReleaseStep.WithoutNeedsCheckbox` · `ReleaseStep.ConfirmButton`
**Serves:** U4 · **Journeys:** J3, J4

#### S4 — Issue page (delta)

**Testing** section: per release, newest first, the latest verdict with note and evidence, and the
history. A **Must test** switch beside the other fields.
**Test ids:** `IssueDetail.TestingSection` · `IssueDetail.MustTestSwitch`
**Serves:** U3

#### S5 — Board card (delta)

"Failed in Backend 2.4.0", icon and words, while the issue is not done and its latest verdict is failed,
a carried-over one included.
**Test ids:** `ProjectBoard.Card.<key>.Failed`
**Serves:** U3

#### S6 — Release list (delta on F3)

A cut release reads **Cut** or **In production**; cut and closed rows show passed · failed · left in place
of readiness.
**Test ids:** `Releases.TestingCounts`
**Serves:** U2

### Rendering plan

All `csr`: the product is a Vite SPA behind sign-in (CLAUDE.md). No new route.

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose |
|---|---|---|
| S1 | `GET /releases/{releaseId}/contents` | the page |
| S1 | `PUT /releases/{releaseId}/areas` | start testing, owner |
| S1, S4 | `PATCH /issues/{key}` | must-test |
| S2 | `PUT`, `DELETE /releases/{releaseId}/issues/{key}/verdict`; `GET …/verdicts` | verdict |
| S2 | `GET`, `POST /releases/{releaseId}/smoke-tests` | smoke test |
| S3 | `PUT`, `DELETE /releases/{releaseId}/production`; `POST …/close`; `GET …/contents` | steps |
| S4 | `GET /issues/{key}` | verdicts |
| S5 | `GET /boards/{boardId}/cards` | failed mark |
| S6 | `GET /projects/{projectId}/releases` | counts |

### Cross-cutting

Results carry text and icon, never colour alone. Every control works by keyboard. A press is
acknowledged within 100 ms; a region still loading at 300 ms shows a skeleton. A saved verdict updates
the row at once and rolls back if refused.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, permissions | §3; `docs/specs/openapi.yaml` | unchanged |
| `getReleaseContents`, `setReleaseArea`, `ReleaseContents`, `ReleaseArea`, `ReleaseIssue` | F8 spec | changed below |
| `Release`, `ReleaseSummary`, `listReleases` | F3, F8 specs | gain production and testing |
| `NeedStage`, `NeedLink`, `NeedPair` | F9 spec | `NeedStage` gains `PRODUCTION`; `NeedLink` gains `failed` |
| Drafts, issue attachments | F2 spec | check files are a new owner |
| Issue read, create, update; board cards; agent context | `openapi.yaml`; F4, F5 specs | gain the fields below |

### API-wide contract

Per §3.

### Endpoint map

| Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|
| Verdict | PUT | `/releases/{releaseId}/issues/{key}/verdict` | `recordTestVerdict` | `project:contribute`, person | 200 |
| Verdict | DELETE | `/releases/{releaseId}/issues/{key}/verdict?replaces=` | `clearTestVerdict` | `project:contribute`, person | 200 |
| Verdict | GET | `/releases/{releaseId}/issues/{key}/verdicts` | `listTestVerdicts` | `project:contribute` | 200 |
| Smoke test | GET | `/releases/{releaseId}/smoke-tests` | `listSmokeTests` | `project:contribute` | 200 |
| Smoke test | POST | `/releases/{releaseId}/smoke-tests` | `recordSmokeTest` | `project:contribute`, person | 201 |
| Smoke test files | GET | `/releases/{releaseId}/smoke-tests/{checkId}/attachments/{attachmentId}/content` | `getSmokeTestFile` | `project:read` | 200 / 206 |
| Smoke test files | DELETE | `…/smoke-tests/{checkId}/attachments/{attachmentId}` | `removeSmokeTestFile` | uploader or `project:settings` | 204 |
| Production | PUT | `/releases/{releaseId}/production` | `markInProduction` | `project:contribute`, person | 200 |
| Production | DELETE | `/releases/{releaseId}/production` | `unmarkInProduction` | `project:contribute`, person | 200 |
| Close | POST | `/releases/{releaseId}/close` | `closeRelease` | `project:contribute`, person | 200 |

**Person** means a signed-in session: a request made with an API token (an assistant's or CI's) is
refused `403 person-required`.

**Changed:**
- `ReleaseContents`: `productionAt?`, `productionBy?`, `closedAt?`, `closedBy?`, `smokeTest?`,
  `testing`, `carried[]`.
- `ReleaseArea`: `startedAt?`, `testState`; one entry per area and part that has issues.
- `ReleaseIssue`: `status`, `mustTest`, `testState`, `verdict?` (the latest, without files),
  `mergeWaiting?`; its `tasks[]` gain `mustTest`.
- `ReleaseAreaInput`: `started?` (boolean).
- `Release`, `ReleaseSummary`: `productionAt?`, `productionBy?`, `closedBy?`, `testing?` (cut and closed).
- Issue detail: `mustTest`, `verdicts[]`; issue create and update: `mustTest?`.
- Board card: `failedIn?`; agent context: `failedVerdict?`.
- The issue attachment paths, `GET …/content` and `DELETE /issues/{key}/attachments/{id}`, also resolve a
  verdict's files; `DELETE` is refused once the release is closed. They are not listed among the issue's
  own files.

### Shared schemas

| Schema | Fields |
|---|---|
| `TestVerdictResult` | `PASS \| FAIL \| NOT_TESTED \| CLEARED` |
| `CheckedSurface` | `SCREEN \| API_ONLY` |
| `IssueTestState` | `TO_TEST \| PASSED \| FAILED \| RETEST \| NOT_TESTED` |
| `AreaTestState` | `TO_DO \| IN_TEST \| TESTED` |
| `TestVerdict` | `id`, `releaseId`, `stackName`, `version`, `result`, `checked?`, `note?`, `recordedBy: UserRef`, `recordedAt`, `attachments: Attachment[]` |
| `TestVerdictSummary` | `TestVerdict` without `attachments`, with `fileCount` |
| `TestVerdictInput` | `result` (`PASS`, `FAIL`, `NOT_TESTED`), `checked?`, `note?`, `replaces?: uuid` |
| `SmokeTest` | `id`, `result`, `note?`, `recordedBy`, `recordedAt`, `attachments` |
| `SmokeTestInput` | `result` (`PASS`, `FAIL`), `note?`, `replaces?: uuid` |
| `ReleaseTesting` | `toTest`, `passed`, `failed`, `retest`, `notTested` (integers), `mustTestBlocking: string[]` |
| `CarriedIssue` | `key`, `title`, `releaseId`, `version`, `verdict: TestVerdictSummary` |
| `ReleaseStepInput` | `unpassedKeys[]`, `acknowledgedNeeds?: NeedPair[]`, `also?: {releaseId, unpassedKeys[]}[]` |
| `ReleaseStepResult` | `releases: ReleaseContents[]` |
| `FailedIn` | `releaseId`, `stackName`, `version` |

`unpassedKeys` are the keys whose `testState` is not `PASSED`. Every schema and inline object carries its
`required` array; nullable members are required and nullable in responses; optional request members are
listed with `?`.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. **This feature:** ids exist, are visible, then are in
the right state (`## Error handling`); `note` trimmed, at most 20 000 characters; a note's file references
are claimed only when they are the caller's drafts in this project; `replaces` is the current row's id or
absent when there is none.

### Endpoints

#### PUT `/releases/{releaseId}/issues/{key}/verdict`
**Auth:** `project:contribute`, person. **Acceptance:** AC1–AC6.
`TestVerdictInput` → the `ReleaseIssue` as it now reads. Errors, beyond the standard set:
`409 check-changed`, `422 release-not-cut`, `release-frozen`, `not-a-release-issue`.

#### DELETE `/releases/{releaseId}/issues/{key}/verdict`
**Acceptance:** AC3, AC6. Records `CLEARED` → the `ReleaseIssue`.

#### PUT, DELETE `/releases/{releaseId}/production`
**Acceptance:** AC13, AC14, AC19. `PUT` takes `ReleaseStepInput` → `ReleaseStepResult`; `DELETE` →
`ReleaseContents`.

#### POST `/releases/{releaseId}/smoke-tests`
**Acceptance:** AC14. `SmokeTestInput` → `201 SmokeTest`. Errors: `422 release-not-in-production`,
`409 check-changed`.

#### POST `/releases/{releaseId}/close`
**Acceptance:** AC15–AC19, AC23. `ReleaseStepInput` → `ReleaseStepResult`. Errors:
`422 release-not-cut`, `release-frozen`, `release-not-in-production`, `release-smoke-not-passed`,
`release-must-test-unpassed`; `409 release-changed`, `release-needs-unmet`.

### Pagination, filtering & sorting

Verdict histories are small and unpaged, newest first. Contents stay one response (F8).

### Versioning & deprecation

Additive.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | all | |
| `@tcms/cli` | contents, issue detail, areas, issue update | `release show` with results, `--passed-keys`, `--failed-keys`; `release area … --start`; `issue edit --must-test/--no-must-test` |
| `@tcms/mcp` | contents, issue detail, areas, issue update, agent context | `tcms_read_release` shows states, verdicts and keys; `tcms_write_release` `set-area` takes `started`; `tcms_write_issue` takes `mustTest`. No verdict, production, smoke test or close: F16 adds verdicts with a run |

### Open questions

None.

## Decisions from the interview

None: no direction question was open. Settled by the system plan and used as given: D7 (Open, Cut,
Closed), D9 (a failed issue stays in the cut release), D18 (files), D22 (a verdict names who gave it and
whether a screen was checked), D31 and D32 (status roles, Blocked), D45–D46 (parts; a cut list does not
change), D48–D49 (needs, warned at production and closing); §2's "a release closes after production and a
recorded smoke test, and not while a must-test issue is failed or untested"; assumption 10 (one smoke
test).

## Defaults taken

| Call | Practice it follows |
|---|---|
| At closing, issues still failed or ready to re-test move to the stack's next release; to-test and not-tested ones stay. This fills what D9 and D46 leave open once a release stops being cut | Trackers move unresolved issues to the next version when one is released; a fix is then tested at the next cut |
| Only a failed smoke test, no production mark and a must-test issue not passed stop a close; every other unpassed issue is listed and confirmed | The system plan's rule; the release manager decides about the rest |
| Any Member marks production, records the smoke test and closes; cutting stays the Manager's | The system plan's journey J10 gives them to the tester; F1's Member does everything but settings |
| Assistants and CI record no verdict yet; F16 adds an assistant's verdict together with the run it must name | D22: every verdict names its run and evidence |
| Screen or API must be chosen for passed and failed, with no default | A preselected "screen checked" would claim what nobody did |
| Failed and not tested need a note; passed does not; evidence is optional | Test tools require a reason for anything but a pass |
| Must-test is off, set per issue by any Member; only a person removes it on a cut release, and removing it is how a must-test issue is let through | The team's "validation mandatory" label |
| Anyone on the project records on any issue, not only the area's owner | Small team |
| Passing an issue moves it to Done, failing to Working; a cleared failure moves it back when nothing else did | A tester's result is what the board shows |
| The production mark warns and never refuses; it can be undone until the close | The product records, deploys nothing |
| Closing is final: no reopen | A shipped release is history; the next one takes fixes |
| The smoke test is replaced by recording again; undoing production discards it | It tests that production deployment |
| Area state is derived from verdicts, plus Start testing | A "Tested" nobody can set by hand |
| Copy gives all the release's keys, not the filtered ones, comma-separated | The team's tracker |
| No notification is sent for a failure | F14 shows what waits on a person |
| The readiness panel leaves cut and closed release pages; the open release keeps it | F3: "until F10 replaces it" |

## Engineering calls

- **The production mark is `release.production_at`**, not a status, so Open, Cut, Closed and every reader of
  them stay.
- **One append-only table `release_check`** holds verdicts and smoke tests; the newest id is current; a
  clear is a row. F16 adds the run a verdict came from as a column.
- **A current smoke test is the newest one recorded after `production_at`**, so undoing production needs no
  second write.
- **Test and area states are computed** from the latest check, the issue's status and when it entered it.
- **`replaces` names the verdict the person saw**; a release row lock and it together stop two testers
  overwriting each other.
- **The steps name the keys the dialog showed**, F8's `seenKeys` pattern.
- **A verdict's files are served through the issue's attachment endpoint**, as a comment's are, so the CLI
  and MCP read them with what they have; smoke-test files have their own route.
- **Names avoid `ReleaseVerdict`**, which is readiness in code and contract.
- **A person is a request with no API token** (`ITokenContext.Token` null, as F7 confirms values).
- **No new permission key.** **One migration, `V28`**; later features continue from `V29`.
