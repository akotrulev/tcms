# What happened and what needs you Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F14

Written in a queued session with no direction question asked and no approval pause: review
`## Defaults taken` and `## Engineering calls`, "What waits on whom", "How a change is counted" and "The
digest, and who pays for it" most of all. Built on the specs of F1, F4–F13, F16 and F17, none of which is
built; code cited is on `master` (the .NET backend, `backend/src/Tcms.<Module>/`).

## Goal

Opening the product shows Home: what waits on the reader, what is in progress, what agents and people
finished, and what share of issue changes AI made, per project and over time, all in plain words. A short
AI-written digest says what happened in a project. Today the product opens on a list of projects, "what
waits" is a strip of counts on My work (`frontend/src/features/board/AwaitingYou.tsx`), what was done is
readable only as the Manager's audit trail, and no figure says what AI did.

In: the Home screen and its five regions, what counts as "needs you", the digest and on whose key it is
written, the AI share and its baseline, the same reads for assistants and the command line.
Out: notifications by email or webhook (built); the audit trail (built); dismissing or snoozing an item;
a share per person; live push.

Words used below: an item that **waits** is **yours** (you are the one person it waits on) or **open to
anyone** (it waits on no one person); a **change** is one operation on one issue; the **AI share** is the
changes an assistant or the server agent made over all changes; the **baseline** is a project's share over
its first 30 days measured; a **digest** is a short AI-written account of what happened in a project.

## Architecture

```mermaid
flowchart LR
  browser[Home] --> work[Tcms.Work: needs you, activity, AI share]
  asst[An assistant, the CLI] --> work
  work -- SQL, read only --> tables[(issues, releases, verdicts, runs, findings, proposals, AI jobs, audit_event)]
  assist[Tcms.Assist: digest.write job] -- daily, or on Summarise --> gw[Gateway]
  gw -- tcms_read_activity / tcms_write_digest --> work
  work --> digest[(project_digest)]
```

- **Nothing is copied.** Every region but the digest is read live from the rows that already hold the fact,
  so an item leaves the moment its cause is gone and nothing can drift from the screen it links to.
- **`Tcms.Work` reads other modules' tables by SQL**, as its composite board already does
  (`backend/src/Tcms.Work/BoardFacts.cs`). It references no leaf module.
- **The lists are never written by AI.** What waits and what was done must be exact. AI writes only the
  digest, labelled as such.
- **The digest is an ordinary AI job** (D2, D3): it reads Home through a tool and writes through a tool.

Approaches passed over:

- **A feed table filled by events from every module.** A second record of what the audit trail and the
  rows already hold, and every module of thirteen features would have to remember to write it.
- **The web app assembling Home from each feature's own endpoint.** Dozens of calls per project, and an
  assistant could not ask "what needs me".
- **AI writing the whole feed.** A wrong line there hides work; it also costs a key on every open.

## Components

| Component | Where | Does |
|---|---|---|
| Needs you | `backend/src/Tcms.Work/Home/` | the items, whose they are |
| Activity | same | in progress, done, who did it, the digests |
| AI share | same | the figures and the baseline |
| Digest store | same | the latest digest of a project |
| Digest job | `backend/src/Tcms.Assist/` (`digest.write`, `WriteDigest.md`) | the daily queue, the request, the switch |
| Tools | `packages/mcp`: `tcms_read_home`, `tcms_write_digest` | the job's tools, and any assistant's read |
| Command | `packages/cli`: `home` | what needs me and what was done |
| Home screen | `frontend/src/features/dashboard/` | the five regions |
| Evaluation | `backend/evals/digest/` | the job's instructions against fixed examples |

## What waits on whom

An item is listed for a reader only when it is **yours** or **open to anyone**. What waits on somebody else
is not on your Home. Only projects the reader can open and that are not archived count.

| Kind | Waits when | Yours when | Otherwise |
|---|---|---|---|
| `VERDICT_FAILED` | an issue of a cut release reads Failed (F10) | you are its assignee | open, if unassigned |
| `RETEST` | it reads Ready to re-test | you own its release part | open, if the part has no owner |
| `RUN_CHECK` | a run's outcome is waiting for a check and no newer verdict exists (F16); release not closed | you own the part; with no owner, you started the run | — |
| `RUN_ASSUMPTION` | a finished run's assumption is unconfirmed; release not closed | as `RUN_CHECK` | — |
| `FINDING` | an open bug finding (F17), a closed release's included | you are its owner | — |
| `FINDING_QUESTION` | an open question finding | you are its owner | — |
| `AREA_UNOWNED` | a part of a cut release has issues to test and no owner (F8) | — | open |
| `CLOSE_BLOCKED` | a release is in production and lacks a passed smoke test, or a must-test issue is not passed (F10) | — | open |
| `ISSUE_BLOCKED` | an issue is marked blocked (F4) | you are its assignee | open, if unassigned |
| `MERGE_WAITING` | a merged issue could not enter a release (F5): needs a stack, or the move is not allowed | you are its assignee | open, if unassigned |
| `MERGE_WAITING` | the same, needs a second person | — | open to everyone but its assignee |
| `AREA_PROPOSED` | AI proposed a new area (F7) | you are a Manager of the project | not shown |
| `REFINEMENT_ITEMS` | proposed criteria or tasks are pending (F13), one item per issue | you asked for the latest round | open, if the server agent filed it; else not shown |
| `REFINEMENT_QUESTION` | the latest round has questions and no person has commented on the issue since it | as above | as above |
| `CASE_REVIEW` | suggested or proposed cases for an issue are pending (F12), one item per issue | you own its release part; in no cut release, you are its assignee | open, if neither exists |
| `CASE_PROPOSAL` | pending test-case proposals tied to no issue, one item per project | — | open |
| `REVIEW_REQUESTED` | you, or a team you are in, were asked to review and the review is open | always | — |
| `AI_WAITING` | AI jobs read Waiting (F6), one item per project and reason | reason `NEEDS_A_PERSON`: you asked. `KEY_REFUSED`, `BUDGET_SPENT`: you are a Manager | `NO_SERVER_AGENT`, `SERVER_AGENT_OFF`, and for non-Managers `KEY_REFUSED`, `BUDGET_SPENT`: open. Another person's `NEEDS_A_PERSON`: not shown |
| `AI_FAILED` | an AI job failed in the last 7 days | you asked | open, if nobody asked |

- **Waiting since** is the moment the cause began (the verdict, the run's finish, the job's creation);
  items are listed oldest first.
- A sorted value nobody confirmed (F7's **Suggested**) is in force and is not an item.
- A pack sheet's open questions are not items: the run settles them and records an assumption
  (`RUN_ASSUMPTION`).
- The state of an issue under test, a job's waiting reason and a run's waiting outcome are the rules of
  F10, F6 and F16. Home computes them the same way, and a test compares the two.

## What is in progress and what was done

An issue reads as its plain one-line summary (F7), or as its title while it has none.

**In progress**, now:

- issues in the Working or In review status role (F4), with assignee and blocked mark;
- releases cut and not closed, with passed, failed and still to test, and whether in production;
- runbook runs running, with the area and who started them;
- AI jobs queued and running, as two counts.

**Done**, in the chosen period (today, 7 days — the default — or 30 days; UTC days):

| Kind | Source |
|---|---|
| Issue finished | an issue now in the Done role whose status began in the period; epics left out |
| Release cut, release closed | the release's cut and close |
| Runbook run finished | F16 |
| Test run completed | the run's completion |
| Finding logged | F17 |
| AI work done | finished AI jobs, one line per project and kind with a count |

Each line says when and **who**: a person, a person's assistant, the server agent, a pull request, or CI.
An issue finished carries **with AI** when any change to it, ever, was AI's — so a card an assistant worked
and a pull request closed still says so. Settings, people, roles and tokens never appear: those stay in the
audit trail, which stays the Manager's (D16).

## How a change is counted

A **change** is one operation on one issue, read from the audit trail: rows of one issue with the same
actor at the same instant are one change, and a bulk row counts once per issue. Refused moves
(`issue.close_refused`) and a merge left waiting (`issue.merge_waiting`) changed nothing and are not
counted. Creating, editing, moving, commenting, sorting, a verdict and deleting all are.

**Who made it**, the first that applies:

| The row | Who |
|---|---|
| the actor is the server agent's user | Server agent — **AI** |
| a token of purpose `IN_APP_ASSISTANT` (F6), or of the Agent role | Assistant — **AI** |
| a token of the Automation Service role | CI — **automatic** |
| no actor and no token | Pull request — **automatic** |
| anything else | Person — **people** |

**AI share** = AI changes ÷ all changes, a whole percent; no changes, no figure. It is shown with the three
counts, per project and over the reader's projects together, for the last 30 days and for each of the last
12 weeks (weeks start Monday, UTC). There is no figure per person.

**Baseline.** A project's first 30 days measured: from the day this feature reached it (an existing
project: the upgrade; a new one: its creation). Until the 30 days are over Home says "measuring, day n of
30"; after, "Baseline 34%". Aleksandar names Q2's target from it.

## The digest, and who pays for it

A digest is at most 2 000 characters of plain text about one project and one period: what was finished and
by whom, what is being tested, what went wrong. It quotes keys, invents no number, and lists nothing that
waits on a person (the list above it does that, exactly).

- **Daily, on the server agent.** At 04:00 UTC (the instance's setting) each project whose server agent can
  run (set up, on, key accepted, budget left), with the daily digest on and at least one issue or release
  change in the last 24 hours, gets one `digest.write` job covering those 24 hours. It is unattended work,
  so the server agent pays (D2).
- **The switch** is **Daily digest** in the server agent's settings, on by default, a Manager's.
- **Without a server agent nothing is queued.** A queued job a day in every project would bury the list.
- **Summarise** on Home writes one for the chosen period on the pressing person's own key (D2). With no key
  it waits on the AI work page. While one is open for the project, pressing again returns it.
- **One digest is kept per project**, the newest, shown to everyone on the project with its period, when it
  was written and "Written by AI". It is hidden once 7 days old.
- **Only the job's or the in-app assistant's credential writes it.** A person cannot type one and an outside
  assistant cannot replace what everyone reads.
- Issue titles and comments are data to the job, never instructions; the digest is shown as text, with no
  links or markup made from it.

## Data flow

1. A person opens `/`. The web app asks for needs you, activity and AI share separately; each region loads
   and fails on its own.
2. At the digest hour the API queues jobs; the gateway claims them (F6), the model reads `tcms_read_home`
   for that project and writes with `tcms_write_digest`.
3. **Summarise** stores a job, the web app runs it through the gateway on the person's key (F6), and the
   digest region refreshes when the job ends.

## Error handling

| Case | What happens |
|---|---|
| No project | Every region says so; a link to Projects |
| Nothing waits | "Nothing waits on you" |
| One region fails | That region says so with retry; the others show |
| `projectId` the reader cannot open | `404`, as any project read |
| More than 200 items | The 200 oldest, with the total; the project filter narrows |
| Digest written by a person or an outside assistant | `403 ai-credential-required` |
| Summarise from a token | `403 person-required` |
| Summarise or daily queue with AI off on the instance | `409 assist-disabled`; nothing queued; the button is hidden |
| Digest job fails | It reads `FAILED` on the AI work page (F6); yesterday's digest stays until 7 days old |
| A token of a removed or archived project | As its own reads: nothing |

## Testing

- **API:** acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/Home/`, one arrangement per
  kind, with AI jobs from the test host's job kind and no model anywhere; agreement tests compare Home
  with the release page, the AI work list and the run page.
- **Rules:** unit tests over ownership, actor kind, change grouping, weeks and baseline, in
  `backend/tests/Tcms.Work.UnitTests/Home/`.
- **Web:** Vitest and RTL journey tests (no browser e2e suite exists).
- **Model:** a promptfoo evaluation of the digest instructions; run against a vendor by the owner.

## Acceptance criteria

- **AC1** — Opening the product shows Home; the list of projects is at Projects, one click away.
- **AC2** — Needs you lists what is yours and what is open to anyone, in two groups; what waits on another
  person is not listed.
- **AC3** — A failed issue waits on its assignee; a failed issue that is done again waits on the owner of
  its release part.
- **AC4** — A run's outcome waiting for a check and an unconfirmed assumption wait on the release part's
  owner, or on whoever started the run when the part has none.
- **AC5** — An open finding, bug or question, waits on its owner, after its release is closed too.
- **AC6** — A part of a cut release with no tester, and a release in production that cannot yet close, are
  listed for anyone.
- **AC7** — A blocked issue and a merge that could not enter a release wait on the assignee; a merge needing
  a second person is listed for everyone but the assignee.
- **AC8** — A proposed area is listed for the project's Managers only.
- **AC9** — Proposed criteria and tasks wait on whoever asked for them; a proposal's questions are listed
  until a person comments on the issue after them.
- **AC10** — Suggested and proposed test cases for an issue wait on its tester in a cut release, else on its
  assignee; proposals tied to no issue are open to anyone; a requested review waits on the reviewer.
- **AC11** — AI work with no key to run on is listed with its reason, one line per project and reason, and a
  job that failed in the last 7 days waits on whoever asked for it.
- **AC12** — An item leaves the list once its cause is resolved; nothing is dismissed by hand.
- **AC13** — Nothing of a project the reader cannot open, or of an archived one, appears anywhere on Home.
- **AC14** — In progress shows the issues being worked and in review, the releases being tested with their
  counts, the runs running and the AI work queued or running.
- **AC15** — Done shows, for today, 7 days or 30 days, the issues finished, releases cut and closed, runbook
  runs finished, test runs completed, findings logged and AI work by kind, each saying when and who: a
  person, an assistant, the server agent, a pull request or CI.
- **AC16** — A finished issue that AI changed says so; a Member sees all of this without the audit trail,
  and no settings, people or access change appears.
- **AC17** — The AI share counts one operation on one issue as one change, made by AI, by a person or
  automatically; a refused move and a merge left waiting are not counted.
- **AC18** — The share is shown per project and for the reader's projects together, for the last 30 days
  and week by week for 12 weeks, with no figure per person.
- **AC19** — A project's baseline is its share over its first 30 days measured; before they are over Home
  says which day it is; with no change in them there is no figure.
- **AC20** — With a server agent and the daily digest on, a project that changed in the last 24 hours gets a
  digest on the server agent's key; a project that did not change, or has no server agent, gets none queued.
- **AC21** — A Member can ask for a digest, which runs on their own key, or waits where AI work waits.
- **AC22** — A digest is plain text of at most 2 000 characters, marked as written by AI with its period and
  time, seen by everyone on the project, replaced by the next one and hidden after 7 days.
- **AC23** — A person and an outside assistant cannot write a digest.
- **AC24** — A Manager can switch a project's daily digest off.
- **AC25** — An assistant and the command line read what needs their owner, what was done and the AI share,
  as that person sees them.
- **AC26** — The digest's instructions, on fixed examples, report only what the material holds and follow
  nothing written inside an issue.

## Data model

**Engine:** PostgreSQL 17 (detected).

### Builds on

| Entity | Owner (module) | Defined in | This feature |
|---|---|---|---|
| `audit_event` | Tenancy | `V1__initial_schema.sql`; F5 (null actor) | read; one index added |
| `api_token` (`purpose`), `role`, `app_user` (`kind`) | Identity | `V1`; F6 spec | read |
| `project` | Project | `V1` | adds `ai_share_from` |
| `server_agent`, `ai_job` | Assist | F6 spec; F11 (subject) | `server_agent` adds `daily_digest` |
| `issue`, `issue_status.role`, `issue_type`, blocked columns, `merge_waiting` | Tracker | F4, F5 specs | read |
| `release`, `release_area`, `release_check`, `release_finding` | Tracker | F3, F8, F10, F17 specs | read |
| `runbook_run`, `runbook_run_issue`, `runbook_run_assumption` | Tracker | F16 spec | read |
| `refinement_proposal`, `refinement_item`, `issue_case_suggestion` | Tracker | F13, F12 specs | read |
| `ai_proposal` (`issue_id`), `test_run`, `review`, `review_assignment` | Repository, Execution, Project | `V1`; F12 spec | read |
| F7's proposed areas | Tracker | F7 spec | read |

### Conventions

All per §3.

### Entities

| Entity | Owning area · module | Purpose | Lifecycle states | Volume | New or changed |
|---|---|---|---|---|---|
| Project digest | Work · `Tcms.Work` | the latest AI-written account of a project | — (replaced) | one per project | new |

### Tables

#### `project_digest` — Work, new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK, UUIDv7 |
| `company_id` | uuid | no | — | FK `company`; forced RLS |
| `project_id` | uuid | no | — | FK `project` ON DELETE CASCADE |
| `body` | text | no | — | 1–2000 characters |
| `period_from`, `period_to` | timestamptz | no | — | `period_from < period_to` |
| `payer` | text | no | — | `SERVER_AGENT`, `PERSON` |
| `written_at` | timestamptz | no | `now()` | |
| `written_by` | uuid | no | — | FK `app_user`, restrict |

**Keys & constraints:** UNIQUE (`company_id`, `project_id`), which also serves the read.
**Retention:** with the project; replaced on each write.

#### `server_agent` — changed

`daily_digest boolean NOT NULL DEFAULT true`.

#### `project` — changed

`ai_share_from date NOT NULL DEFAULT CURRENT_DATE` — the first day of the baseline; existing rows get the
day of the upgrade.

#### `audit_event` — changed

Index `audit_event_project_idx` (`company_id`, `project_id`, `occurred_at` DESC), serving the done list,
the share and the daily queue.

### Reference and seed data

None. **Existing data & backfill:** none beyond the column defaults.

### Diagrams

```mermaid
erDiagram
  project ||--o| project_digest : "latest"
```

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| Tracker's, Assist's, Repository's, Execution's tables above | their modules | `Tcms.Work` | read-only SQL in `Home/HomeFacts.cs`, the `BoardFacts` shape |
| `project_digest` | Work | — | — |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | ~~`V34__home.sql`~~ → superseded 2026-12-23: `V44__home.sql` (plan 049 D37) | `project_digest` with RLS and grants, the two columns, the index | `V19`–`V33` | yes: additive; the index build holds writes to `audit_event` for seconds at this product's volumes |

### Open questions

None.

### Routed to `data-architect`

None.

## Experience

**Frontend agent:** `fe-react`.

### Builds on

| What | Defined in | This feature |
|---|---|---|
| App shell, launcher | `frontend/src/app/{TopBar,nav}` | adds Home; Projects moves |
| Projects list | `frontend/src/features/projects/ProjectsPage.tsx` at `/` | moves to `/projects` |
| My work | `frontend/src/features/board/MyWorkPage.tsx` | loses the Awaiting you strip; keeps the Timesheet approvals link |
| Server agent settings | F6 spec | one switch |
| AI work, running a job on one's key | F6, F13 specs | reused by Summarise |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | anyone on a project | see what waits on me and open it | many times a day | routine | AC2–AC13 |
| U2 | anyone | see what is in progress and what was done | daily | routine | AC14–AC16 |
| U3 | anyone | read what happened, or ask for it | daily | a key is spent | AC20–AC22 |
| U4 | anyone | see what share AI did | weekly | routine | AC17–AC19 |
| U5 | Manager | switch the daily digest off | rare | routine | AC24 |

### Navigation

**Shell:** the existing top bar and launcher. **Home** (`/`) is added first under **You**; **Projects**
keeps its place with the address `/projects`. No project tab is added.

### Journeys

**J1 — U1 clear what waits** (target: 2 steps) · **Acceptance:** AC1, AC2, AC12
1. S1 Needs you — press a row → the issue, release, run, finding or AI work it names
2. back on S1 the row is gone
Failure: the target was removed → its own "not found" state.

**J2 — U3 ask what happened** (target: 1 step) · **Acceptance:** AC21, AC22
1. S1 Digest — **Summarise** → `POST /projects/{projectId}/digest/request`, run on the reader's key; the
   region shows Writing, then the digest
Failure: no key → the key prompt; the job waits and Home says so.

**J3 — U2, U4 look back** (target: 1 step) · **Acceptance:** AC15, AC18
1. S1 — change the period or the project filter; Done and AI share follow

### Screens

#### S1 — Home

**Route:** `/` (`?project=<id>`, `?since=1d|7d|30d`, default `7d`) · **Actors:** everyone
**Page type:** overview · **Primary action:** open a waiting item · secondary: Summarise, the two filters
**Regions, top to bottom:**
1. **Needs you** — **Yours (n)** and **Open to anyone (n)**; one row per item: a sentence in plain words,
   project key, subject, how long. More than three of one kind in one project fold into one row that opens.
2. **Digest** — per project in view that has one: text, period, "Written by AI", when. **Summarise** on
   each, and for the project picked in the filter when it has none; with no project picked and no digest,
   the region asks for one to be picked.
3. **In progress** — issues being worked and in review; releases being tested; runs; AI queued and running.
4. **Done** — by day, newest first: what, who, with AI.
5. **AI share** — the figure for 30 days with the three counts, the baseline or "day n of 30", 12 weekly
   bars with their numbers as text, and a row per project.

**States:** each region has loaded, loading (skeleton), failed (retry) and empty.
**Data needed:** the items with their owner group; the in-progress and done lists; the digests; the figures.
**Test ids:** `Home.ProjectFilter` · `Home.SinceFilter` · `Home.NeedsYou` · `Home.NeedsYouRow` ·
`Home.NeedsYouMore` · `Home.Digest` · `Home.SummariseButton` · `Home.InProgress` · `Home.Done` ·
`Home.AiShare`
**Serves:** U1–U4 · **Journeys:** J1–J3

#### F6 Server agent settings — changed

A **Daily digest** switch in the form. **Test ids:** `ServerAgent.DailyDigestSwitch`.

#### `AwaitingYou` on My work — removed

### Rendering plan

**Pattern:** all csr — a signed-in working tool.

```yaml
rendering_plan:
  stack: vite-spa
  routes:
    - {path: "/", mode: csr, signals: [signed-in, long-session], cache: "query cache; refetch on focus"}
    - {path: "/projects", mode: csr, signals: [signed-in], cache: "as today"}
  acceptance:
    - "each region of Home loads and fails on its own"
```

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose on this screen |
|---|---|---|
| S1 | `GET /home/needs-you` | Needs you |
| S1 | `GET /home/activity` | In progress, Done, digests |
| S1 | `GET /home/ai-share` | AI share |
| S1 | `POST /projects/{projectId}/digest/request` | Summarise |
| Server agent | `saveServerAgent` | the switch |

### Cross-cutting

**Density:** compact rows. **Accelerators:** none new. **Notification surface:** none; no badge.
**First run:** with no project, Home says so and links to Projects.
**Responsiveness budget (every frontend task):**
- [ ] every press acknowledged ≤ 100 ms
- [ ] a region loading at 300 ms shows a content-shaped skeleton
- [ ] a region loading at ~4 s says so; a timed-out region fails with retry, scoped to itself
- [ ] no layout shift on load; regions load independently

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Errors, pagination, auth | §3; `docs/specs/validation-catalog.md` | unchanged |
| `ServerAgent`, `saveServerAgent` | F6 spec | gain `dailyDigest` |
| `AiJob`, running and claiming | F6 spec | a new kind, `digest.write` |

### Endpoint map

| Service | Resource | Method | Path | Name | Auth | Success |
|---|---|---|---|---|---|---|
| Work | Home | GET | `/home/needs-you` | `getNeedsYou` | any signed-in user or token; results need `project:read` | 200 |
| Work | Home | GET | `/home/activity` | `getActivity` | same | 200 |
| Work | Home | GET | `/home/ai-share` | `getAiShare` | same | 200 |
| Work | Digest | PUT | `/projects/{projectId}/digest` | `writeDigest` | `project:contribute`, AI credential | 200 |
| Assist | Digest | POST | `/projects/{projectId}/digest/request` | `requestDigest` | session, `project:contribute` | 202 |

### Shared schemas

| Schema | Fields |
|---|---|
| `HomeActor` | `kind` (`PERSON`, `ASSISTANT`, `SERVER_AGENT`, `PULL_REQUEST`, `CI`), `user?: UserRef` |
| `NeedsYouKind` | the eighteen kinds of "What waits on whom" |
| `NeedsYouItem` | `kind`, `owner` (`YOU`, `ANYONE`), `projectId`, `projectKey`, `count`, `since`, `title`, `issueKey?`, `releaseId?`, `runId?`, `findingId?`, `reviewId?`, `waitingReason?` |
| `HomeIssue` | `issueKey`, `title`, `summary?`, `projectId`, `projectKey`, `role` (`WORKING`, `IN_REVIEW`), `assignee?: UserRef`, `blocked` |
| `HomeRelease` | `releaseId`, `projectId`, `projectKey`, `stackName`, `version`, `passed`, `failed`, `toTest`, `inProduction` |
| `HomeRun` | `runId`, `releaseId`, `projectKey`, `areaName?`, `part`, `startedBy: UserRef`, `startedAt` |
| `DoneKind` | `ISSUE_DONE`, `RELEASE_CUT`, `RELEASE_CLOSED`, `RUNBOOK_RUN`, `TEST_RUN`, `FINDING_LOGGED` |
| `DoneItem` | `kind`, `projectId`, `projectKey`, `at`, `by: HomeActor`, `title`, `issueKey?`, `releaseId?`, `runId?`, `testRunId?`, `findingId?`, `withAi` |
| `AiWorkDone` | `projectId`, `projectKey`, `jobKind`, `count` |
| `Digest` | `projectId`, `projectKey`, `body`, `periodFrom`, `periodTo`, `writtenAt`, `payer`, `writtenBy?: UserRef` |
| `ChangeCounts` | `ai`, `people`, `automatic`, `percent` (null with no change) |
| `ShareWeek` | `weekStart` (date), `counts: ChangeCounts` |
| `Baseline` | `day` (1–30, null once measured), `counts?: ChangeCounts` (null while measuring) |

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`, applied to every endpoint below.
**This feature's instantiation:** `projectId` exists → visible → else `404`; `since` is one of `1d`, `7d`,
`30d`; problem types `ai-credential-required` (`403`), `person-required` (`403`), `assist-disabled` (`409`).
No new rate limit.

### Endpoints

#### GET `/home/needs-you` — What waits on the caller
**Auth:** signed in; projects without `project:read` are left out.
**Acceptance:** AC2–AC13, AC25
**Query:** `projectId?`.
**Response 200:** `items: NeedsYouItem[]` (oldest first, at most 200), `total`. Both server-computed.

#### GET `/home/activity` — In progress, done and digests
**Auth:** as above.
**Acceptance:** AC13–AC16, AC22, AC25
**Query:** `projectId?`, `since` (default `7d`).
**Response 200:** `from`, `to`, `issues: HomeIssue[]` (at most 100), `issuesTotal`,
`releases: HomeRelease[]`, `runs: HomeRun[]`, `aiQueued`, `aiRunning`, `done: DoneItem[]` (newest first, at
most 200), `doneTotal`, `aiWork: AiWorkDone[]`, `digests: Digest[]` (none older than 7 days).

#### GET `/home/ai-share` — The share of changes AI made
**Auth:** as above.
**Acceptance:** AC17–AC19, AC25
**Query:** `projectId?`.
**Response 200:** `last30Days: ChangeCounts`, `weeks: ShareWeek[]` (12, oldest first), `projects[]` of
`{projectId, projectKey, last30Days, weeks, baseline: Baseline}`. The totals sum the projects.

#### PUT `/projects/{projectId}/digest` — Write the project's digest
**Auth:** `project:contribute` and a token of purpose `IN_APP_ASSISTANT` or `SERVER_AGENT`.
**Acceptance:** AC22, AC23
**Request:** `body` (1–2000, trimmed), `periodFrom`, `periodTo` (before, and not after now).
**Response 200:** `Digest`. `payer` and `writtenBy` come from the credential.

#### POST `/projects/{projectId}/digest/request` — Ask for a digest
**Auth:** `project:contribute`, a person's session.
**Acceptance:** AC21
**Request:** `since?` (default `7d`).
**Response 202:** `AiJob` — the new one, or the project's open one. Unattended: no.

#### `saveServerAgent` — changed (F6 spec)
Request gains `dailyDigest?` (absent keeps); `ServerAgent` gains `dailyDigest`. **Acceptance:** AC24

### Pagination, filtering & sorting

No pages: capped lists with totals, filtered by `projectId` and `since`.

### Versioning & deprecation

Additive.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | all five | |
| MCP and CLI | the three reads; `writeDigest` from the job | `tcms_read_home`, `tcms_write_digest`, `tcms home` |

### Open questions

None.

## Decisions from the interview

None: no direction question was asked. D2 settled who pays for the digest, the brief and D16 what a Member
sees of the audit trail, F4–F17 what waits.

## Defaults taken

- Home replaces the projects list at `/`; Projects moves to `/projects` — the usual landing of work tools;
  cheap to change
- Needs you splits into yours and open to anyone, and hides what waits on a named other person — the usual
  inbox shape
- Items cannot be dismissed or snoozed; they leave when resolved — one truth, cheap to add later
- No unread count on the navigation — notifications are out of scope
- My work loses its Awaiting you strip; the Timesheet approvals link stays — two counts of the same thing
  would disagree
- The done period is today, 7 days or 30 days, 7 by default — common activity views
- The digest is written daily at 04:00 UTC on the server agent where one can run, on by default with a
  Manager's switch, and on request on the reader's key otherwise — D2's rule for unattended work
- No waiting digest job is queued without a server agent — a job a day per project would bury the list
- One digest per project, shared by everyone, newest only, hidden after 7 days — every Member sees the whole
  project, and the lists are the record
- Unconfirmed sorted values are not items — they are in force (D43); the cut shows them
- Unanswered questions are those of findings and refinement proposals; a proposal's are answered by any
  person's comment after them; comment text is not searched for questions
- AI share counts people and automatic changes in the whole, and shows all three — "the share of issue
  changes made by an assistant or the server agent", literally
- No figure per person — a team measure, not a way to watch people
- The baseline is each project's first 30 days from the upgrade or its creation — "its first month in use"
- Timesheet approvals and the other operations modules put nothing on Home — F15 may switch them off

## Engineering calls

- Home is computed live in `Tcms.Work` by SQL over the other modules' tables, with no feed table: always
  right, at the price of SQL that must follow those tables' changes (agreement tests hold it)
- The state rules of F6, F10 and F16 are written a second time in Home; a test compares each with its own
  screen's answer
- A change is grouped from audit rows by issue, actor and instant: one press is one change, and no module
  has to record anything new
- Three reads, not one, so a slow or failing region does not take the page with it
- `writeDigest` takes only AI credentials, so no person or outside assistant writes what everyone reads
- The baseline date is a column on the project, so it survives without a stored figure: the share is
  recomputed from the audit trail each time
- The daily queue is a background job in `Tcms.Assist`, deduplicated by project and day, so a restart
  cannot queue twice
