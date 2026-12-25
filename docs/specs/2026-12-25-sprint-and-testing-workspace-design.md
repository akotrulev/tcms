# Sprint and testing workspace Design

**Date:** 2026-12-25 · **Written by:** `/product:plan-feature`

Nine direction questions were asked and answered in the session (`## Decisions from the interview`); the
owner asked to be prompted on every open question, so the six-question budget did not apply. Review
`## Defaults taken` and `## Engineering calls`. Code cited here is on `master`.

## Goal

The sprint and testing side of the product becomes three screens that each answer one question.
**Today** tells a tester or an engineer what to do next. The **Board** shows where every story of the
sprint is, with its tests on the card and in a drawer. The **Ship room** tells a manager whether the
sprint can be cut. A tester runs a story's test cases in a **focus runner** with nothing else on screen.

**The sprint is a stack's open release.** No sprint entity is added. During the sprint, testers run the
linked test cases of done stories against the open release; a story is **proven** when every one of them
passed since its last change. The per-issue verdict stays where it is: after the cut, on the release pages.

In: the four screens, on a desktop and a phone; the project tab bar; three new reads (Today's ranked list,
a release's proof, a release's changes since yesterday); where Home, Overview and the Work views go.
Out: verdicts, runbook runs, findings, the cut and the close (unchanged, reached from Releases); the
refinement board's own screens; the command line and MCP tools; the dark theme's two low-contrast tokens.

## Architecture

Three reads are added; nothing is stored.

1. **Proof of a release** (`Tcms.Tracker`). For every issue the release counts, its linked cases with each
   one's result for that release's version and stack, read with the rule plan 047 built for cut releases
   (`CaseResultRules`: the newest result, and a result from before the issue was last done is `STALE`),
   now for an open release too. From those it derives each issue's proof state and the release's verdict.
2. **Changes of a release since yesterday** (`Tcms.Tracker`). Read from `audit_event` and from the
   executions recorded against the release.
3. **Today** (`Tcms.Work`). The needs-you items of plan 049, plus two kinds for testing before the cut,
   ranked, with one item named as next.

The web app gets four screens and a changed shell; three existing screens go away (Home, the Work board
view's frame, Overview) and their parts move.

Approaches passed over:

- *Rank and derive in the browser from `needs-you`, `readiness` and the board's cards* — the owner chose
  server reads; and the board's linked-case counts are the latest result anywhere, not for the release.
- *The Ship room's verdict from the existing readiness read* — readiness counts a result from before the
  story's last change, so it would call a release ready that the proof beside it calls untested.
- *Work re-stating the proof rule in SQL* (as plan 049 D6 did for other rules) — the rule would have two
  places; `Tcms.Tracker` serves it to `Tcms.Work` through an interface `Tcms.Project` declares.
- *A new board engine* — the Board keeps today's columns, moves, keyboard, blocking and cut button and
  changes only its frame, its card face and what opening a card does.

## Components

| Unit | Does | Depends on |
|---|---|---|
| `ReleaseProofService` (Tracker) | builds `ReleaseProof` for one release | `CountedSet`, `ReleaseCaseReader`, `CaseResultRules` |
| `ProofRules` (Tracker, pure) | proof state of an issue; verdict and totals of a release | nothing |
| `ReleaseChangesService` (Tracker) | builds `ReleaseChanges` for one release | `audit_event`, executions |
| `WorkingDays` (Tracker, pure) | the start of the previous working day | nothing |
| `IReleaseProofs` (declared in `Tcms.Project`, implemented in Tracker) | per-issue proof for the open releases of given projects | `ReleaseProofService` |
| `TodayService`, `TodayRules` (Work) | the two new kinds, the tiers, the order, next up | `NeedsYouService`, `IReleaseProofs` |
| Today, Activity, Board frame, Story drawer, Ship room, Proof map, focus runner (web) | the screens of `## Experience` | the three reads, existing hooks |

## The rules

### Proof

**Counted issues** are the ones release readiness counts (`CountedSet`): non-epic issues targeting or in
the release, spikes left out. An issue is **built** when it is in the release (`releaseState` `IN`).

A case's **outcome** for the release is plan 047's: `PASSED`, `FAILED`, `BLOCKED_OR_SKIPPED`, `NOT_RUN`,
or `STALE` (its newest result is older than the issue's last move to done). A story's cases include those
of the tasks listed under it, as plan 047 reads them.

| Proof state | When |
|---|---|
| `NO_CASES` | the issue has no linked case |
| `FAILING` | at least one case is `FAILED` |
| `PROVEN` | the issue is built, has at least one case, and every case is `PASSED` |
| `TO_TEST` | everything else |

| Release verdict | When |
|---|---|
| `NOT_TESTED` | no counted issue, or no case of any counted issue is `PASSED`, `FAILED` or `BLOCKED_OR_SKIPPED` |
| `READY` | otherwise, when every counted issue is built, none is blocked, none is `FAILING` and none is `TO_TEST` |
| `NOT_READY` | otherwise |

An issue with no case does not stand in the way of `READY`; it is counted and listed as "no test case".

### Changes since yesterday

`from` is 00:00 UTC of the previous working day: on Tuesday to Friday, yesterday; on Saturday, Sunday and
Monday, Friday. `to` is now.

| Kind | What happened in the window |
|---|---|
| `ISSUE_ADDED` | an issue was targeted at the release |
| `ISSUE_BUILT` | an issue's work entered the release |
| `ISSUE_REMOVED` | an issue left the release, or stopped targeting it |
| `ISSUE_BLOCKED`, `ISSUE_UNBLOCKED` | a counted issue was marked blocked, or the mark was removed |
| `CASE_FAILED`, `CASE_PASSED` | a linked case of a counted issue got that result for the release; one item per case, its newest result in the window |

Newest first, at most 100; `total` counts all.

### Today

Two kinds are added to the eighteen of plan 049; both concern **open** releases only.

| Kind | Listed when | Waits on |
|---|---|---|
| `CASES_TO_RUN` | a built issue's proof state is `TO_TEST` | whoever ran one of its cases for this release before; nobody did → anyone |
| `CASES_FAILED` | an issue's proof state is `FAILING` | its assignee; none → anyone |

`count` is the cases to run, or the cases that failed. `since` is when the issue was last done, or when
the newest failing result was recorded.

| Tier | Meaning | Kinds |
|---|---|---|
| 1 | somebody waits on you | `RETEST`, `CASES_TO_RUN`, `REVIEW_REQUESTED`, `RUN_CHECK`, `RUN_ASSUMPTION`, `FINDING_QUESTION`, `REFINEMENT_QUESTION` |
| 2 | your own work is stuck | `VERDICT_FAILED`, `CASES_FAILED`, `ISSUE_BLOCKED`, `MERGE_WAITING`, `FINDING`, `AI_WAITING`, `AI_FAILED` |
| 3 | to pick up | `CASE_REVIEW`, `REFINEMENT_ITEMS`, `AREA_PROPOSED`, `CASE_PROPOSAL`, `AREA_UNOWNED`, `CLOSE_BLOCKED` |

**Order:** tier; then the target date of the item's release, soonest first, none last; then `since`,
oldest first; then plan 049's tie-breakers (project key, kind, issue key, title). The items that wait on
the reader and the items open to anyone are two lists in that order. **Next up** is the first of the
reader's; when the reader has none, the first of those open to anyone; none → nothing is next.

## Data flow

A tester opens Today → `GET /home/today` → next up is a story ready to test → **Start testing** creates a
test run of the cases to run (`POST /projects/{projectId}/runs`, version and stack of the open release,
as plan 047's "Run cases" does) or continues the unfinished one → the runner records each result
(`PATCH` on the execution) → back on Today the item is gone and the story's card on the Board reads proven.
A manager opens the Ship room → `GET /releases/{releaseId}/proof` and `…/changes` → the verdict, the three
figures and the list of what stands in the way; **Cut release** links to plan 041's page when ready.

## Error handling

Each region reads on its own and fails on its own with a retry (`DataRegion`); a failed proof never reads
as "nothing to test", and a wrong-shaped answer is a failure. A run that is refused because a case is not
approved is offered again with the override, as today (`useRunCases`). Starting a run the reader may not
start shows the control disabled with the reason. An unknown `?issue=` on the Board says the story is not
on this board and offers to open the issue page. A project with no stack shows the existing "add a
stack" route to settings in place of the sprint.

## Testing

API criteria are integration tests against Postgres (temporary `Tcms.Acceptance.051Q<n>` projects, folded
into `Tcms.IntegrationTests` by the gate task); the three rule tables are unit tests with one row per
table row; the screens and journeys are Vitest + RTL tests on contract-checked fetch doubles. Nothing is
driven in a browser by a task; what no test proves is recorded as built but unverified.

## Acceptance criteria

- **AC1** — Opening the product shows Today. What Home showed about what happened (digest, in progress,
  done, AI share) is on Activity, one click from Today.
- **AC2** — Today names one thing to do next with its reason and one main action, then lists everything
  else that waits on me, then what is open to anyone.
- **AC3** — Next is chosen in this order: something another person waits on me for, then my own work that
  is stuck, then work to pick up; within each, the release with the nearest target date first, then the
  oldest item.
- **AC4** — A done story in an open release whose linked test cases have not all been run since its last
  change is listed as ready to test: for whoever ran one of its cases for that release before, otherwise
  open to anyone.
- **AC5** — A story in an open release with a failed case waits on its assignee; once it is done again it
  reads ready to test for the person who ran it.
- **AC6** — An item leaves Today once its cause is gone; nothing is dismissed by hand. Nothing of a
  project I cannot open, or of an archived one, appears.
- **AC7** — Inside a project, Today lists only that project and shows a pulse of each stack's open
  release: target date, built, proven and failing, with links to the Board and the Ship room.
- **AC8** — The Board shows the building board's columns and cards. A stack picker limits it to one stack
  and shows that stack's open release: version, target date and its cases' results.
- **AC9** — Each card of a story shows where its tests stand for its open release: proven, failing, to
  test, or no test case.
- **AC10** — Chips narrow the Board to mine, ready to test, failing, blocked and no test case; each shows
  its count, and the choice is in the address.
- **AC11** — Opening a card shows the story in a drawer without leaving the Board: its test cases with
  each one's result for the open release, its details and its activity. The address names the story, and
  closing returns to the same Board.
- **AC12** — From the drawer a Member starts a run of the story's cases that still need running,
  continues an unfinished run, or runs one case again. A person who may not run tests sees why.
- **AC13** — Moving a card, blocking one, the refinement board and cutting work as they did.
- **AC14** — Starting a run opens the first case without a result alone on the screen: its steps, what
  actually happened, and Passed, Failed, Blocked and Skipped. There is no navigation bar, and one way back.
- **AC15** — Recording a result moves to the next case without one. After the last, the tester is returned
  to where they started, which shows the new results.
- **AC16** — The runner shows the position in the run and lists the run's cases with their results; the
  keyboard shortcuts work as before.
- **AC17** — The Ship room says, for one stack's open release, ready to cut, not ready to cut, or nothing
  tested yet, and counts what stands in the way.
- **AC18** — Built, Proven and Unblocked each read n of the same total of stories. A story is proven only
  when it is done and every linked case passed since its last change; an older result does not count.
- **AC19** — What stands in the way is listed biggest first: blocked, failing, to test, no test case, not
  built. Each opens the stories it counts.
- **AC20** — Since yesterday lists what changed in the release since the start of the previous working
  day: stories added, built and removed, blocked and unblocked, cases failed and passed, with who and when.
- **AC21** — The stack's cut releases still being tested are listed with passed, failed and to test, each
  opening its release page.
- **AC22** — The proof map shows one row per story and one mark per linked case, failing stories first.
  Picking a case shows its result, who ran it and when, with run again and open the story. A list gives
  the same facts as text.
- **AC23** — A project's tabs read Today, Board, Ship room, then Test cases, Releases and More. Plan
  (Backlog, Table, Timeline, Calendar), Test plans, Test runs and Documents are under More. On a phone the
  three main tabs and More are a bar at the bottom.
- **AC24** — Old addresses still land: a project's own address opens its Today, the Work board view opens
  the Board, and Home's address is Today.
- **AC25** — Epics with completion, the unscheduled backlog, budget burn, test health and the test
  repository figures are on Analytics. Nothing else of Overview remains.
- **AC26** — Every region of the new screens loads, fails and is empty on its own, and each screen works
  at 390 px wide and by keyboard alone.
- **AC27** — An assistant or a token with `project:read` reads Today's list, a release's proof and its
  changes; a project it cannot read answers not found.

## Experience

**Frontend agent:** `fe-react` · **Design reference:** `docs/prototypes/sprint-and-testing/combined/`
(eight screens as approved: `Main.html` Today, `Runner.html`, `TodayPhone.html`, `RunnerPhone.html`,
`Board.html`, `BoardTest.html` the drawer, `ShipRoom.html`, `Proof.html`). The reference fixes layout,
hierarchy and wording; the tokens, kit and components are the app's own (`frontend/src/index.css`,
`components/kit`, `components/ui`). Where the reference and this section differ, this section wins: it
is the reference mapped onto what the product has (`## Defaults taken`).

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Top bar, launcher, project tabs | `frontend/src/app/{TopBar,ProjectTabs,nav}` | new tab order, a divider, a bottom bar on phones |
| Home and its regions | plan 049 spec S1 | the page is removed; Needs you becomes Today; the other four regions move to Activity unchanged |
| Building board, cards, moves | plan 037 spec; `features/board/ProjectBoardView.tsx` | new frame and card mark; opening a card opens the drawer |
| Work views | `features/tracker/WorkTablePage.tsx` | loses the board view; is listed as **Plan** under More |
| Execution page, focus mode | `features/runs/ExecutionPage.tsx` (`?mode=focus`) | focus becomes the default and is redrawn; split and grid stay |
| Linked cases, suggestions | plan 047 spec; `LinkedCasesPanel`, `CasesToReview` | reused inside the drawer |
| Run over linked cases | `features/releases/useRunCases.ts` | reused; opens the runner, not the run page |
| Overview | `features/projects/ProjectOverviewPage.tsx` | removed; five panels move to Analytics |
| Cut a release | plan 041 spec | linked from the Ship room |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | tester, engineer | see what to do next and start it | many times a day | routine | AC1–AC7 |
| U2 | tester | run a story's test cases | many times a day | routine | AC12, AC14–AC16 |
| U3 | anyone on the project | see where every story and its tests stand | daily | routine | AC8–AC11, AC13 |
| U4 | manager | decide whether the sprint can be cut | daily | irreversible (the cut) | AC17–AC22 |
| U5 | anyone | reach what moved | weekly | routine | AC23–AC25 |

### Navigation

**Shell:** the top bar with the project's tabs (plan 023). Project tabs become **Today · Board · Ship
room**, a divider, **Test cases · Releases**, then **More**: Plan, Test plans, Test runs, Documents, AI
work, Analytics, Test reports, Team, Settings. The three first tabs never fold into More; below 600 px
they and More are a bar fixed at the bottom. The Today tab carries the count of what waits on the reader
in that project. The launcher's You group reads Today (`/`), Activity, My work, Projects. Every top task
is one click from the shell; the drawer and the proof map are two.

### Journeys

**J1 — U1, U2 Test what is next** (target: 3 steps to the first case)
1. S1 Today — next up reads "Ready to test", the story, n cases, about m minutes → **Start testing** →
   `POST /projects/{projectId}/runs`
2. S5 Runner — steps, **Passed** → `PATCH` the execution → the next case without a result
3. S5 after the last case → back to S1; the item is gone
Failure: the run is refused (a case is not approved) → S1 shows the reason on the card with **Run anyway**.
**Acceptance:** AC2, AC4, AC12, AC14, AC15

**J2 — U3, U2 Test a story from the Board** (target: 3 steps)
1. S3 Board — open a card → S4 drawer, Tests tab
2. S4 — **Run the n to test** (or **Continue**, or **Run again** on one case) → S5
3. S5 → after the last case, back to S4 on the same Board; the card reads proven
Failure: the reader may not start a run → the button is disabled with the reason.
**Acceptance:** AC9, AC11, AC12, AC15

**J3 — U4 Can we cut?** (target: 2 steps)
1. S6 Ship room — the verdict, three figures, what stands in the way
2. open an obstacle → S3 with that chip on, or S7 with the failing stories first
Failure: the proof read fails → the verdict region says so with a retry; the other regions still read.
**Acceptance:** AC17–AC22

**J4 — U1 A failed case comes back** (target: 2 steps)
1. S1 — the engineer's next up reads "Failed in testing" → opens S4 for the story
2. the story is done again → the tester's Today reads ready to test for the same story
**Acceptance:** AC3, AC5, AC6

**J5 — U5 Find what moved** (target: 1 step each)
`/projects/{id}` → S1 for the project; `/projects/{id}/work?view=board` → S3; More → Plan → the Work views.
**Acceptance:** AC23, AC24, AC25

### Screens

#### S1 — Today

**Routes:** `/` (`?project=<id>`) and `/projects/:projectId/today` · **Actors:** everyone
**Page type:** overview · **Primary action:** the next-up item's action · secondary: open a row, Activity
**Regions:** 1. **Next up** — one card: what it is in plain words, the story or subject, why it is next,
for a story to test the number of cases and "about n min" when every case has an estimate, one main
button, **Open** as the second. 2. **Waiting on you (n)** — a row per item with its one action.
3. **Open to anyone (n)**. 4. **Sprint pulse** (project route only) — per stack's open release: version,
target date or "No target date", built n of m, proven n of m, failing n; **Open the board**, **Can we
cut?**. 5. A link **What happened** to S2.
**States:** each region loaded, loading (skeleton), failed (retry), empty ("Nothing waits on you").
**Data needed:** the ranked items in their two lists and the next one; per open release its proof totals.
**Test ids:** `Today.NextUp` · `Today.NextUp.Action` · `Today.NextUp.Open` · `Today.Yours` · `Today.Row` ·
`Today.Open` · `Today.Pulse` · `Today.Pulse.BoardLink` · `Today.Pulse.ShipRoomLink` · `Today.ActivityLink` ·
`Today.ProjectFilter`
**Serves:** U1 · **Journeys:** J1, J4

#### S2 — Activity

**Route:** `/activity` (`?project=<id>`, `?since=1d|7d|30d`) · **Page type:** overview
**Regions:** plan 049's Digest, In progress, Done and AI share, unchanged, with its two filters.
**Test ids:** `Activity.Header`; the regions keep their `Home.*` ids. **Serves:** U5

#### S3 — Board

**Route:** `/projects/:projectId/board` (`?board=`, `?stack=`, `?show=mine|to-test|failing|blocked|no-case`,
`?issue=<key>`, and the board filter of `useWorkFilter`) · **Page type:** board
**Primary action:** open a card · secondary: move a card, the chips, the stack picker, **Cut**
**Regions:** 1. **Sprint strip** (one stack picked, or the project has one stack) — stack and version,
target date, a result bar of the release's cases, the chips with counts. 2. **Columns** — as today;
each story card adds one mark: Proven, n failing, n to test, No test case, and "Ready to test" on a built
story with cases to run. 3. The board picker (building, refinement) as today.
**States:** the strip and the columns load and fail on their own; the marks are absent, not wrong, while
the proof is loading or failed.
**Data needed:** the board's cards; the open releases; per open release its proof.
**Test ids:** `Board.StackPicker` · `Board.Sprint` · `Board.Chip.Mine` · `Board.Chip.ToTest` ·
`Board.Chip.Failing` · `Board.Chip.Blocked` · `Board.Chip.NoCase` · `Board.Card.Proof`
**Serves:** U3 · **Journeys:** J2, J3

#### S4 — Story drawer

**Route:** none: a side sheet over S3, opened by `?issue=<key>` · **Surface:** drawer (the board stays
in view; the story is read and tested without losing the place)
**Primary action:** **Run the n to test** / **Continue** · secondary: **Run again** on a case, link or
suggest cases, **Open the issue**, close
**Regions:** header (key, title, status, stack and version, assignee, blocked mark) · tabs **Tests (n)**,
**Details**, **Activity (n)**. Tests: the proof state in words, the run button, then a row per case: key,
title, result for this release, who and when, the build when the run names one. Details: description,
acceptance criteria, pull requests. Activity: the comments, with the box to add one.
**States:** each tab loaded, loading, failed, empty ("No test case yet" with link and suggest).
**Data needed:** the story's proof entry; the issue; its comments.
**Test ids:** `StoryDrawer` · `StoryDrawer.Close` · `StoryDrawer.OpenIssue` · `StoryDrawer.Tab.Tests` ·
`StoryDrawer.Tab.Details` · `StoryDrawer.Tab.Activity` · `StoryDrawer.Proof` · `StoryDrawer.RunButton` ·
`StoryDrawer.ContinueButton` · `StoryDrawer.Case` · `StoryDrawer.RerunButton` · `StoryDrawer.RunRefused`
**Serves:** U2, U3 · **Journeys:** J2, J4

#### S5 — Focus runner (plan 023 execution page — changed)

**Route:** `/projects/:projectId/runs/:runId/executions/:executionId` (`?mode=focus|split|grid`, default
now `focus`; `?from=<address>` names where to return) · **Page type:** focused task, no top bar
**Changed:** focus mode hides the shell's bar and shows: a back link, the story or run name, "Case n of
m" with a dot per case; the case title, why it exists, before you start, the steps with their marks, what
actually happened, the four results, attach evidence, report a defect, and "Next: <case>"; beside it
**This run**, the run's cases with their results. Recording a result goes to the next case without one;
after the last, to `from`, or to the run page when there is none. Below 600 px the results are fixed at
the bottom and This run is behind the position line.
**Test ids:** `Runner.Back` · `Runner.Position` · `Runner.Verdict.Passed` · `Runner.Verdict.Failed` ·
`Runner.Verdict.Blocked` · `Runner.Verdict.Skipped` · `Runner.Queue` · `Runner.Next` · `Runner.ModeSwitch`
**Serves:** U2 · **Journeys:** J1, J2

#### S6 — Ship room

**Route:** `/projects/:projectId/ship-room` (`?stack=<id>`, default the first stack) · **Page type:** overview
**Primary action:** open the biggest obstacle · secondary: **Cut release** when ready and allowed, the
stack picker
**Regions:** 1. **Verdict** — "Ready to cut", "Not ready to cut" or "Nothing tested yet", the release,
its target date and working days left, "n things stand in the way", and Built, Proven, Unblocked as n of
m. 2. **What stands in the way** — a row per obstacle with its count, biggest first. 3. **Where the work
is** — To do, Working, In review, In release. 4. **Since yesterday**. 5. **Being tested on stage** — the
stack's cut releases that are not closed.
**States:** each region on its own; a project with no stack shows the route to add one.
**Data needed:** the release's proof with totals and verdict; its changes; the cut releases with their counts.
**Test ids:** `ShipRoom.StackPicker` · `ShipRoom.Verdict` · `ShipRoom.Gauge.Built` · `ShipRoom.Gauge.Proven` ·
`ShipRoom.Gauge.Unblocked` · `ShipRoom.Obstacles` · `ShipRoom.Obstacle` · `ShipRoom.Stages` ·
`ShipRoom.Changes` · `ShipRoom.InTesting` · `ShipRoom.CutLink` · `ShipRoom.ProofLink`
**Serves:** U4 · **Journeys:** J3

#### S7 — Proof map

**Route:** `/projects/:projectId/ship-room/proof` (`?stack=`, `?case=<caseId>`, `?as=list`) · **Page type:** detail
**Regions:** a result bar with its legend; one row per story, failing first, one mark per case, each mark
a button named with the case and its result; **Selected case**: key, title, result, who, when, build,
**Run again**, **Open the story**; the **List** view is a table of the same rows.
**Test ids:** `ProofMap.ViewSwitch` · `ProofMap.Row` · `ProofMap.Case` · `ProofMap.Selected` ·
`ProofMap.RerunButton` · `ProofMap.OpenStory` · `ProofMap.Back`
**Serves:** U4 · **Journeys:** J3

#### Analytics — changed

Gains, below its figures: Epics, Unscheduled backlog, Budget burn (billing module only), Test health and
Test repository, each as it was on Overview, with its `ProjectOverview.*` and `Dashboard.*` test ids kept.

#### Work — changed; Home and Overview — removed

Work is titled **Plan**, without the Board view (`?view=board` redirects to S3 with `?board=` kept).
`HomePage` and `ProjectOverviewPage` are deleted; Overview's tiles and its open-releases panel are dropped.

### Rendering plan

**Pattern:** all csr — a signed-in working tool.

```yaml
rendering_plan:
  stack: vite-spa
  routes:
    - {path: "/", mode: csr, signals: [signed-in, long-session], cache: "query cache; refetch on focus"}
    - {path: "/activity", mode: csr, signals: [signed-in], cache: "as Home today"}
    - {path: "/projects/:projectId/today", mode: csr, signals: [signed-in, long-session], cache: "as /"}
    - {path: "/projects/:projectId/board", mode: csr, signals: [signed-in, long-session], cache: "as the board today"}
    - {path: "/projects/:projectId/ship-room", mode: csr, signals: [signed-in], cache: "query cache; refetch on focus"}
    - {path: "/projects/:projectId/ship-room/proof", mode: csr, signals: [signed-in], cache: "shares the proof query"}
    - {path: "/projects/:projectId", mode: csr, signals: [redirect], cache: "none"}
  acceptance:
    - "each region of Today, the Board, the Ship room and the proof map loads and fails on its own"
```

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose on this screen |
|---|---|---|
| S1, the Today tab | `GET /home/today` | the ranked lists, next up, the tab's count |
| S1, S3, S4, S6, S7 | `GET /releases/{releaseId}/proof` | pulse, card marks, drawer cases, figures, the map |
| S6 | `GET /releases/{releaseId}/changes` | Since yesterday |
| S6 | `GET /home/activity` (plan 049) | cut releases being tested |
| S1, S4, S7 | `POST /projects/{projectId}/runs` (existing) | start or re-run |
| S2 | plan 049's three reads | unchanged |

### Cross-cutting

**Density:** Today and the Ship room are roomy (one question each); the Board keeps today's density.
**Accelerators:** the runner's keys as today; no new one. **Notification surface:** the count on the
Today tab; no toast. **First run:** with no project, Today says so and links to Projects, as Home did.
**Text colour:** `ink`, `ink-2` and `ink-3` only on the new screens; a result is never colour alone.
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
| Errors, auth, casing, dates | `docs/specs/validation-catalog.md`; the contract's conventions | unchanged |
| `NeedsYouItem`, `NeedsYouOwner`, `HomeActor` | plan 049 spec | reused; `getNeedsYou` is unchanged |
| `ReleaseCase`'s outcome, `CaseResultRules` | plan 047 spec | the same outcome, now read for an open release too |
| `createRun` | the contract | used as it is |

### Endpoint map

| Service | Resource | Method | Path | Name | Auth | Success |
|---|---|---|---|---|---|---|
| Work | Home | GET | `/home/today` | `getToday` | any signed-in user or token; results need `project:read` | 200 |
| Tracker | Release | GET | `/releases/{releaseId}/proof` | `getReleaseProof` | `project:read` | 200 |
| Tracker | Release | GET | `/releases/{releaseId}/changes` | `getReleaseChanges` | `project:read` | 200 |

### Shared schemas

| Schema | Fields |
|---|---|
| `TodayKind` | plan 049's eighteen kinds, `CASES_TO_RUN`, `CASES_FAILED` |
| `TodayItem` | `NeedsYouItem`'s thirteen fields with `kind: TodayKind`; `tier` (1–3); `stackName?`, `releaseVersion?`, `targetDate?` (set when `releaseId` is); `casesToRun?`, `estimatedSec?` (the sum for the cases to run when every one has an estimate), `testRunId?` (an unfinished run holding every case to run) |
| `Today` | `nextUp?: TodayItem`, `yours: TodayItem[]` (≤ 50, without `nextUp`), `open: TodayItem[]` (≤ 50, without `nextUp`), `yoursTotal`, `openTotal` (all, `nextUp` included) |
| `ProofState` | `NO_CASES`, `TO_TEST`, `FAILING`, `PROVEN` |
| `ProofVerdict` | `READY`, `NOT_READY`, `NOT_TESTED` |
| `ProofCase` | `caseId`, `caseKey`, `title`, `lifecycleStatus`, `outcome` (as `ReleaseCase`), `runId?`, `runKey?`, `executionId?`, `build?`, `executedBy?: UserRef`, `executedAt?`, `estimatedDurationSec?` |
| `ProofIssue` | `key`, `title`, `typeName`, `statusName`, `statusRole?: IssueStatusRole`, `assignee?: UserRef`, `blocked`, `releaseState: IssueReleaseState`, `proof: ProofState`, `cases: ProofCase[]` (by case key), `openRun?: {runId, runKey}` |
| `ProofTotals` | `issues`, `built`, `proven`, `failing`, `toTest`, `noCases`, `blocked`, `cases: {total, passed, failed, blockedOrSkipped, notRun, stale}` |
| `ReleaseProof` | `releaseId`, `projectId`, `stackId`, `stackName`, `version`, `status: ReleaseStatus`, `targetDate?`, `openedAt`, `verdict: ProofVerdict`, `totals: ProofTotals`, `issues: ProofIssue[]` |
| `ReleaseChangeKind` | the seven kinds of "Changes since yesterday" |
| `ReleaseChange` | `kind`, `at`, `by: HomeActor`, `issueKey?`, `caseKey?`, `title` |
| `ReleaseChanges` | `from`, `to`, `items: ReleaseChange[]` (newest first, ≤ 100), `total` |

`?` marks a member that is required and nullable. Every schema and inline object carries its `required`.

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`, applied to every endpoint below.
**This feature's instantiation:** `projectId` and `releaseId` exist → visible to the caller → else `404`;
a `projectId` that is not a UUID is `400`. No state rule, no uniqueness rule, no new rate limit.

### Endpoints

#### GET `/home/today` — What the caller does next
**Auth:** signed in; projects without `project:read`, and archived ones, are left out.
**Acceptance:** AC2–AC6, AC27
**Query:** `projectId?`.
**Response 200:** `Today`. All server-computed, in the order of "The rules → Today".

#### GET `/releases/{releaseId}/proof` — How a release's stories stand against their test cases
**Auth:** `project:read`. An `OPEN`, `CUT` or `CLOSED` release.
**Acceptance:** AC7–AC9, AC17–AC19, AC22, AC27
**Response 200:** `ReleaseProof`. `issues` holds every counted issue, ordered `FAILING`, `TO_TEST`,
`NO_CASES`, `PROVEN`, then by key; one response, no paging. `totals.issues` is the one total the three
figures share. Reading records nothing.

#### GET `/releases/{releaseId}/changes` — What changed in a release since yesterday
**Auth:** `project:read`.
**Acceptance:** AC20, AC27
**Response 200:** `ReleaseChanges`, per "The rules → Changes since yesterday".

### Pagination, filtering & sorting

No paging: the caps above, with totals beside them. Sorting is fixed and stated per read.

### Versioning & deprecation

Additive. `getReleaseReadiness` stays and is no longer read by the web's Overview (removed); the release
page still shows it.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web | all three | the screens above |
| Assistants, tokens | all three, through the HTTP API | no new MCP tool or CLI command in this plan |

### Open questions

None.

## Decisions from the interview

- What is the sprint → the stack's open release, with a stack picker → closes *sprint entity*; opens *where testing happens*
- Where does Today live → it takes over the landing page; a project's Today tab is the same page for that project; Home's other regions move to Activity → closes *Home*
- How far does the build go where data is missing → add the backend it needs → opens *the three reads*
- How do the screens arrive → replace in place; old addresses redirect → closes *rollout*; opens *where Overview's panels and Work's views go*
- Which tab bar → as drawn: Today · Board · Ship room, then Test cases · Releases · More → closes *tabs*
- Where do Overview's panels go → Analytics → closes *Overview*
- What happens to Work's other views → one **Plan** entry under More → closes *Work views*
- How much plan process → the full format → closes *process*
- How does testing inside the sprint work, when a verdict needs a cut release → linked cases are run against the open release before the cut; proven means all of a done story's cases passed since its last change; verdicts stay after the cut → closes *where testing happens*

## Defaults taken

- Today's third list is **Open to anyone**, not the drawn "Later this sprint" — the product already sorts what waits into yours and anyone's (plan 049), and "later" has no data behind it
- Next up falls back to the first item open to anyone when nothing waits on the reader — a tester with an empty list still gets something to start
- A story ready to test waits on whoever ran its cases for that release before, else anyone — nobody is assigned as tester before the cut; common practice is that the person who failed it re-tests it
- A failed case waits on the story's assignee — as a failed verdict does after the cut
- "About n min" shows only when every case to run has an estimate — a partial sum would read as the whole
- The target date is the release's existing optional date; without one the screens say "No target date" and show no time bar — no date is invented
- "Since yesterday" starts at 00:00 UTC of the previous working day, Monday to Friday, and the word "stand-up" is dropped — the product has no stand-up and no company calendar
- An issue with no test case does not block "ready to cut"; it is counted and listed — as release readiness treats it today
- The Ship room also lists the stack's cut releases still being tested, linking to their pages — "can we ship" does not end at the cut
- The drawer starts, continues and re-runs; results are recorded in the runner only — the drawn in-drawer verdict bar would be a second place to record a result
- The proof map's selected case shows its newest result, not the drawn last five runs or the failing step — the result page it links to holds both
- The proof map has no Smoke row — the smoke test belongs to a release in production
- The pulse on Today shows inside a project only — across projects there is no one sprint to show
- Overview's three tiles and its open-releases panel are dropped — the Ship room and Releases show the same
- The Test repository figures move to Analytics with the four panels the owner named — Overview was their only screen
- The command line and assistants keep `needs-you` as it is; the two new kinds are on Today only — cheap to add later
- Focus becomes the runner's default mode; split and grid stay on its mode switch — nothing a tester uses is removed
- The refinement board opens the issue page, not the drawer — its cards are not tested

## Engineering calls

- The proof rule lives in `Tcms.Tracker` and reaches `Tcms.Work` through an interface declared in `Tcms.Project`: one place decides what proven means
- The Ship room's verdict comes from the proof read, not from release readiness: readiness counts results from before a story's last change, so on an open release its panel on the release page can read ready while the Ship room reads not ready. The release page is left as it is; say if it should follow
- No table, column or migration is added: all three reads are computed
- The drawer is a side sheet built on the dialog primitive (`components/ui/dialog`), opened from `?issue=`: the address restores it and the browser's back closes it
- The Board page mounts the existing board view; the new work is the frame, the card mark and the drawer: moves, keyboard, blocking and the cut button are not rewritten
- The runner hides the top bar through a route-level flag the shell reads, the first such route inside the signed-in shell
- The Today tab's count is the same query as the page, so one read serves both
- Proof for the Board is one read per open release in view, joined to cards by issue key in the browser

## Prototype

Five concepts were drawn (`docs/prototypes/sprint-and-testing/index.html`); the owner took A + B + D:
Today for the person, the Story board with its test drawer for the team, the Ship room for the manager,
because C and E add density, the complaint this started from. The combined screens are in
`docs/prototypes/sprint-and-testing/combined/`.
