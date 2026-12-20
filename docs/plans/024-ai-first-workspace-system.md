# 024 — AI-first workspace — system plan (2026-11-28)

**Goal:** Turn the product from a traditional tracker with an MCP server beside it into a workspace
where AI does most of the routine work and people see what was done, what is pending and what needs
them. Small teams build on one light board, a release is tested and closed inside the product, and a
project has a Manager and Members and nothing more.

**Status:** **Resumed (033 G1, 2026-12-19).** ~~Building is paused until plan 033's G1 is green (the .NET
cutover; user, 2026-12-16): every feature here changes the backend, and building one in Java would mean
porting it twice.~~ → superseded 2026-12-19: the backend is .NET (033 D12). **Every
feature is planned for the .NET backend** (D25): §3 and §5 were re-based on it on 2026-12-16, and so
were the two plans already written. Specced and planned: F1 (plan 034, built and filed on the default
branch, 2026-12-20), F2 (plan 035), F3 (plan 036, 2026-12-20), F4 (plan
037, 2026-12-20), F5 (plan 038, 2026-12-20), F6 (plan 039, 2026-12-20),
F7 (plan 040, 2026-12-20), F8 (plan 041, 2026-12-20), F9 (plan 042, 2026-12-20), F10 (plan 043, 2026-12-20), F11 (plan 044, 2026-12-20), F16 (plan 045, 2026-12-20). None on hold. Next: F17. Revised 2026-12-16: Q1 and Q3 are answered (D20, D21), and the way the owner's
team tests a release today (a pack and a prompt per area, runbooks run by a tester's assistant,
findings verified before they are logged) is written in as D22–D24, the widened F11 and the new F16 and
F17. One question is left open, Q2, and it blocks no feature. Unverified: of this plan only F1 is
built; Anvil `0.1.0` was never installed from its registry with a read token and never run against a
real model provider (D20). ~~The .NET modules most features touch (`Tcms.Tracker`, `Tcms.Work`) are not ported
yet (plan 030), so their folders in §3 are the Java packages' names~~ → superseded 2026-12-19: both are
in `backend/src/`; the first feature session that reads them confirms §3's folders.

**Mode:** EXISTING — code at `3fca2051` with plans 003–023 all filed in `docs/plans/implemented/`, and
no system plan in `docs/plans/`.

---

## 1. What already exists, and what is missing

There is no foundation feature: the skeleton (API, web app, sign-in, tenancy, CI, the command line and
the MCP tools) is built. Every row below was read in the code on 2026-11-28, in the Java backend. The
.NET rewrite ports that code class for class (plan 025 D18), so each class a row cites is in
`backend/src/Tcms.<Module>/` under the same name once the rewrite has cut over, and each gap is
unchanged by it: the rewrite adds no feature (plan 025 §2).

| Need | Today | Gap |
|---|---|---|
| People sign in, belong to a company, and one company never sees another's data | Built: `backend/src/main/java/com/tcms/auth/CompanyContextFilter.java:55`, `docs/specs/tenancy-invariants.md` | — |
| A project has a Manager and Members, and nothing more | Four project roles a person can be granted (Viewer, Test Engineer, Project Manager, Test Lead) over 89 permission keys: `docs/specs/permission-matrix-summary.md:8`, `backend/src/main/resources/db/migration/V2__pm_foundation.sql:397` | F1 |
| A company keeps its Company Admin, Account Manager and Finance roles | Built: `backend/src/main/resources/db/migration/V2__pm_foundation.sql:397`, the COMPANY table of `docs/specs/permission-matrix-summary.md` | — |
| Screenshots, recordings and files on issues and comments | Files attach to cases, executions, step results, doc pages and artifacts only: `backend/src/main/java/com/tcms/storage/AttachmentOwner.java:31`. The cap is 10 MB: `backend/src/main/resources/application.yml:79` | F2 |
| Files are stored and served | Built, on the local disk: `backend/src/main/java/com/tcms/storage/FilesystemAttachmentStore.java:28` | — |
| Issues with a hierarchy, a key, comments and labels | Built: `backend/src/main/java/com/tcms/tracker/Issue.java:53`, `tracker/CommentController.java:26`, `tracker/board/LabelController.java:82` | — |
| A project's stacks, each with one open release | A release is Planned or Released and belongs to no stack: `backend/src/main/java/com/tcms/tracker/release/ReleaseStatus.java:17`, `tracker/release/Release.java:59`. Repositories exist as reference data: `backend/src/main/resources/db/migration/V8__agent.sql:21` | F3 |
| One three-column board for building, and a board for refining | Eleven statuses and three seeded boards (PM, Dev, QA): `backend/src/main/resources/db/migration/V13__three_boards_and_blocking.sql:233`, `:370`, `:378`, `:385` | F4 |
| A card moves when its pull request opens and merges | A pull request is a link typed onto the issue: `backend/src/main/java/com/tcms/tracker/Issue.java:163`. The only tracker connections are Jira and Azure DevOps: `backend/src/main/java/com/tcms/integration/tracker/TrackerProvider.java:18` | F5 |
| A person's own assistant connects and works a task | Built: `backend/src/main/java/com/tcms/identity/MeAssistantsController.java:37`, `tracker/agent/AgentContextController.java:24`, `packages/mcp/src/tools.ts:26` | — |
| AI inside the product, on a person's own key or the project's server agent | Nothing in the product calls a model: no model client in `backend/build.gradle.kts` or `packages/*/package.json` | F6 |
| Issues carry an area, an audience, a stack and a plain summary without anyone typing them | Areas exist for test cases only, as the Feature classification: `backend/src/main/resources/db/migration/V13__three_boards_and_blocking.sql:134`. Labels are set by hand: `tracker/board/LabelController.java:82` | F7 |
| Cutting a release hands it to testers, grouped by audience and area | A release can only be published: `backend/src/main/java/com/tcms/tracker/release/ReleaseController.java:113` | F8 |
| Issues of different stacks that must ship together | No link from one issue to another exists in `backend/src/main/java/com/tcms/tracker/` | F9 |
| A verdict per issue, then production, a smoke test and closing | One readiness verdict per release, computed from linked cases: `backend/src/main/java/com/tcms/tracker/release/ReadinessController.java:39` | F10 |
| What to check, and the prompt a tester's assistant runs, written for each area of a cut release | Not built | F11 |
| An area's runbook, its runs and their evidence kept in the product | A run records a result per case with evidence files: `backend/src/main/java/com/tcms/execution/EvidenceController.java:62`. Nothing holds a runbook or the record of an assistant's run; the owner's team keeps both as files in a repository | F16 |
| What a run finds, checked by a person before it becomes an issue | A failed result links out to a defect in an outside tracker: `backend/src/main/java/com/tcms/execution/DefectLinkController.java:58`. No list of findings waiting to be verified | F17 |
| Test cases found or proposed for an issue by its area | A person links cases by hand: `backend/src/main/java/com/tcms/tracker/release/VerificationController.java:56`. An assistant can propose a case for review: `backend/src/main/java/com/tcms/repository/AiProposalController.java:35` | F12 |
| The test repository, plans, runs, CI results, documentation and reports | Built: `docs/features.md` ("Writing Test Cases" to "Reports") | — |
| AI proposes acceptance criteria and tasks for a rough story | Named as not built: `docs/features.md:885` | F13 |
| One place that says what was done, what is in progress and what waits on me | An audit trail a person can filter: `backend/src/main/java/com/tcms/identity/AuditLogController.java:51`. An "Awaiting you" strip on My work: `frontend/src/features/board/AwaitingYou.tsx` | F14 |
| Time, Staffing, Clients and Billing for larger organisations, out of a small team's way | Built and always present: `backend/src/main/java/com/tcms/time/`, `staffing/`, `crm/`, `billing/` | F15 |

## 2. Vision and scope

### The ask, verbatim

> "The initial idea of the repo was to have a test case managment system with AI integration. It
> quickly evolved into a full project management system. The problem i'm having is that i feels waaay
> too much like a traditional system with an mcp slapped on top. It should be a place where 90% of the
> work is done by AI and users can visualize what has been done and what is pending. We are missing
> core features like media upload. Other than that the boards themselvs feel very heavy and old school.
> In the age of AI coding it's almost impossible to follow proper scrum, so a kanban board is the way
> to go. I need you to look at what exists and help me figure out how to modernize the system. For
> example, when there is a new release, we build claude artifacts to help us organize our work
> https://claude.ai/artifact/V6DFCMWGAL9iZZJGSQwPu3?sk=W6GsTKw4S5hY_UBiyrglPg - If we could have
> something like this in the first place, it would be great. So during the dev process, tickets are
> automatically categories by AI, when the release cut is made, they go to a new view that is for the
> qa team so we can validate and move to production. On this topic - i think we have waaaay too many
> permissions. Ideally we would have a manager of a project, that can change settings, add/remove
> people and everyone in the project will have access to everything as we are generally working in
> small teams" — Aleksandar Kotrulev, `/product:plan-system`, 2026-11-28

Added on 2026-12-16, with the skills the team uses today named as the model
(`release-packs`, `release-section`, `issue-register` and `issue-to-jira` in the owner's
Quality-Assurance repository):

> "In my current project, once a release is cut, all tasks are assigned a tag, based on that i build
> an artifact to track the work - an agent reads all the stories and classifies them into similar
> buisness domains, then it generates a prompt that we use to build runbooks which AI executes and
> reports back. I want to incorporate this way of structuring the work into tcms, that's the point of
> plan 024. As tickets are being written, they go into their categories, on a release cut the prompts
> are built and we can run them, saving the runbooks in the tcms, any results, evidance, logging
> issues." — Aleksandar Kotrulev, 2026-12-16

### The product, in plain words

A workspace where AI does most of the routine work and people see what was done, what is pending and
what needs them. Work is built on one board with three columns: to do, in progress, in release. Each
part of the product that is released on its own (backend, frontend, mobile) always has one open
release, and an issue joins it when its work is merged. Cutting a release hands it to testers as a
list grouped by audience and area. Each area comes with what to check and a prompt its tester hands
to their own assistant, which writes and runs the area's runbook and reports back: the runbook, the
results, the evidence and what it found are kept in the product, beside a verdict per issue. What a
run found becomes an issue once a person has checked it. After production and a smoke test the
release is closed. Screenshots and recordings go on any issue or comment. A project has a Manager and
Members. It is not a scrum tool, it holds no code, it deploys nothing, and it runs neither
development agents nor tests itself.

| Journey | Who | Does | Ends up with | Features |
|---|---|---|---|---|
| J1 | Manager | Adds and removes people and changes the project's settings | A project where every Member can do everything else | F1 |
| J2 | Member or their assistant | Pastes or drops a screenshot, a recording or a file on an issue or a comment | Media shown on the issue, up to 100 MB a file | F2 |
| J3 | Manager | Says which stacks the project has | One open release per stack, always | F3 |
| J4 | Member | Opens the board | To do, In progress (Working, In review) and In release by stack, on one screen; rough stories on the refinement board beside it | F4 |
| J5 | Member and their assistant | Open a pull request for an issue and merge it | The card in review, then in its stack's open release, with nobody dragging it | F5 |
| J6 | Anyone on a project | Adds their own key; a Manager sets up the project's server agent; asks the assistant on any screen | AI at hand, paid by whoever triggered it | F6 |
| J7 | Nobody | An issue is created or changes | It has an area, an audience, a stack and one plain line saying what changed | F7 |
| J8 | Manager | Cuts a stack's open release | A list for testers grouped by audience and area, and the stack's next release open | F8 |
| J9 | Member | Says a frontend issue needs a backend issue | A warning at the cut when one would ship without the other, and both cut together | F9 |
| J10 | Tester | Records pass or fail with a note and evidence on each issue; marks production and the smoke test | A closed release; failed issues back in progress | F10 |
| J11 | Tester | Opens an area of a cut release | What to check and how, already written, and a prompt to copy for their own assistant | F11 |
| J16 | Tester and their assistant | Takes an area, pastes its prompt, says go | The area's runbook written or extended, run on the test environment, and its results and evidence in the release beside each issue | F16 |
| J17 | Anyone on a project | Checks something a run found and marks it verified | A bug linked to the issue whose test found it, or that issue failed; a question ruled on | F17 |
| J12 | Tester | Accepts the test cases suggested for an issue, or a proposed new one | Cases linked to the issue, their results beside its verdict | F12 |
| J13 | Member | Asks for a proposal on a rough story | Acceptance criteria and tasks to accept, edit or reject | F13 |
| J14 | Anyone on a project | Opens home | What agents and people finished, what is in progress, what waits on them | F14 |
| J15 | Company Admin | Switches Time, Staffing, Clients and Billing on or off | A team that uses none of them sees no trace of them | F15 |

**The decision-maker is asked:** who may do what, what a person sees on the board and in a cut release,
what AI may change on its own and what it only proposes, whose key pays, and what stops a release from
closing. **Feature sessions decide:** how it works inside, listed in each spec's engineering calls for
review.

### Problem and why now

The team builds with AI agents, and the product still assumes people do the work and file it by hand.
Organising a release means building a one-off tracker outside the product every time; evidence lives
in chat because an issue takes no files; the boards model a hand-off between departments a small team
does not have; and nobody can see at a glance what the agents did overnight. Each release repeats the
hand-built tracker, and each new person is granted one of nine roles nobody can explain.

### Actors

| Actor | What they are trying to get done | Role |
|---|---|---|
| Aleksandar Kotrulev, product owner | A product his own teams run releases in without side tools | decision-maker |
| Manager | Keep the project's people and settings right, cut releases | primary user |
| Member (developer, tester, analyst) | Refine, build, test and see what needs them | primary user |
| Assistant (a person's own AI app) | Work an issue as its owner and report back | contributor |
| Server agent (a project's AI) | Do the routine work nobody is at the keyboard for | contributor |
| Company Admin | Create projects, invite people, decide which operations modules the company uses | contributor |
| Account Manager, Finance | Run clients, staffing and billing in a larger organisation | informed |

### What it must do

- A project has two roles. A Manager changes its settings and adds or removes its people; a Member
  does everything else in it. A company keeps Company Admin, Account Manager and Finance.
- A person or their assistant attaches screenshots, recordings and files to any issue or comment.
- Quality target: one attached file may be up to 100 MB — stated by Aleksandar, 2026-11-28.
- A project names its stacks. Each stack has exactly one open release at a time.
- Building work is followed on one board: To do, In progress (Working, In review), In release. Rough
  stories are refined on a second board.
- A card moves to In review when its pull request opens, and into its stack's open release when it
  merges. A person or an assistant can always move it by hand.
- A person runs AI on their own key for what they trigger. A Manager can set up a server agent for
  work nobody is at the keyboard for. With neither, the work waits where people can see it.
- An issue gets its area, audience, stack and a one-line plain summary without anyone typing them, and
  a person can correct each one. A project has one list of areas, shared by issues, test cases and
  the sections of a cut release.
- A release goes Open, Cut, Closed. Cutting fixes its list as it stands, hands it to testers grouped
  by audience and area, and opens the stack's next release.
- An issue can need an issue of another stack. A cut says so when one would ship without the other.
- A tester records pass or fail with a note and evidence on each issue of a cut release. A failed
  issue goes back to In progress and stays in that release. A release closes after production and a
  recorded smoke test, and not while a must-test issue is failed or untested.
- Each area of a cut release comes with what to check and how, and with the prompt a tester hands to
  their own assistant to test it.
- An area keeps one runbook from release to release. A tester's assistant extends it at each cut,
  runs it and reports back; the runbook, each run's record, its evidence per issue and the verdicts
  it reached are kept in the product. The product runs no test itself.
- What a run finds is listed in full with its evidence. It becomes an issue only after a person has
  checked it themselves: a new bug linked to the issue whose test found it, or that issue failed when
  it is itself a bug that still fails.
- A verdict says who gave it, from which run, and whether a screen was checked or the API only.
- For an issue, existing test cases of its area are suggested and missing ones proposed; a person
  accepts them. Test cases stay optional.
- A rough story gets proposed acceptance criteria and tasks; nothing AI proposes lands unreviewed.
- Anyone on a project sees what was done, what is in progress and what waits on them, and what share
  of issue changes AI made.
- A Company Admin switches Time, Staffing, Clients and Billing on or off for the company.

### Constraints

- The product stays self-hosted and serves several companies from one instance, isolated from each
  other — stated by the project's `CLAUDE.md`.
- AI is built on the Anvil project (`~/RiderProjects/anvil`) — stated by Aleksandar, 2026-11-28.
- Existing instances may be rebuilt; no stored grant, status or board has to be carried over — stated
  by Aleksandar, 2026-11-28.
- Work is sequential, one agent at a time — stated by the project's `CLAUDE.md`. ~~The gates run on
  `shanks`~~ → superseded 2026-12-16: the gates run locally (`CLAUDE.md`, "Run the gates locally").
- The stack is inherited as detected; no version is upgraded by this plan.
- The backend is the .NET one. No feature is planned or built against the Java backend — stated by
  Aleksandar, 2026-12-16 (D25).

### Success

- The first real release goes from cut to closed inside the product, grouped, summarised, tested and
  with its verdicts recorded, and nobody builds a tracker for it by hand; its runbooks, results,
  evidence and findings are in the product and not in a side repository (added 2026-12-16).
  Qualitative; Aleksandar judges it on the first release run this way.
- The share of issue changes made by an assistant or the server agent: baseline measured by F14 over
  its first month in use, target `[TBD - Aleksandar, once the baseline exists]` (Q2).

### Scope

| In scope | Out of scope (refused) | Deferred (follow-up) |
|---|---|---|
| Two project roles; media on issues and comments; stacks and their open releases; the three-column board and the refinement board; cards following pull requests on GitHub; AI on a person's own key and a project's server agent; automatic area, audience, stack and summary; cutting, testing and closing a release; issues that ship together; drafted test conditions and a run prompt per area; runbooks, their runs and evidence kept per area; findings verified before they become issues; test cases mapped by area; refinement proposals; the home feed; switching the operations modules | Sprints and velocity; the product running development agents or a runbook itself, holding a repository or deploying to an environment; a read-only project role; custom or editable roles; removing Time, Staffing, Clients or Billing | From the release skill used today: the deploy checklist, the list of affected endpoints and the static code audit against each ticket. Git hosts other than GitHub. Storage quotas and storage beyond the local disk. Live push of board changes. Sharing a release view with a client who has no account |

### Assumptions

1. No read-only role: a stakeholder who should only look is not supported.
2. Any Member may approve test cases, suites and plans; the per-project switch that stops a person
   approving their own work stays.
3. A Manager can invite a new person by email straight onto their project.
4. A failed verdict sends the issue back to In progress and keeps it in the cut release; its fix
   rejoins that release when merged, not the open one.
5. Audience starts as customer facing, operator facing and internal, and a project can edit the list.
6. A Manager can still edit the boards' columns; work-in-progress limits, swimlane choices and
   readiness marks come off the default board.
7. The product keeps saying "Issue"; "ticket" is the owner's shorthand for the same thing.
8. Cutting takes the open release as it stands; before confirming, a person can push single issues to
   the stack's next release.
9. Dev, stage and production are where a release is said to be. The product records it and deploys
   nothing.
10. The smoke test is one recorded check per release (pass or fail, a note, evidence), not one per
    issue.
11. An issue with no pull request can be moved into the open release by hand or by an assistant.
12. An assistant keeps acting as its owner and never with more reach than they have; a CI credential
    stays narrower than a Member.
13. The repository an issue's pull request lives in is a hint for its stack; the stack tag on the
    issue is what counts.
14. Operations modules stay as built behind their company roles; the switch only decides whether a
    company sees them at all.
15. A section of a cut release is an area (D10). Today's packs hold at most nine tickets a section
    and split a larger area by flow; what the product does with an area too large for one tester's
    session is asked in F8 (added 2026-12-16).
16. What to check is drafted from what the product holds: the area's issues, their acceptance
    criteria and comments, linked specification pages, and the area's runbook from earlier releases.
    Today's packs also read the code that ships; that stays with the tester's assistant, which has
    the repository, and the product still holds no code (added 2026-12-16).
17. The product's own issues take Jira's place in this flow: the comment a passed ticket gets today
    is the verdict's note, and a logged bug is an issue of the product. A project that mirrors to an
    outside tracker uses the connection that exists (added 2026-12-16).
18. Stage users, device sign-ins and database access stay on the tester's machine. The product
    stores a run's record and evidence, never a credential (added 2026-12-16).

### Risks

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| ~~Anvil is pre-release, unpublished, and was never run against a real model provider~~ → 2026-12-16 (D20): Anvil `0.1.0` is published, and was still never installed from its registry with a read token nor run against a real model provider | M | H | F6's plan makes the first install and runs Anvil's own live checks first; every AI feature waits on F6 |
| An assistant reports a run that did not happen as written, or a verdict reached through the API alone hides a broken screen (added 2026-12-16) | M | H | Every verdict names its run record and evidence and says whether a screen was checked; a finding is an issue only after a person verified it (D24); F16 asks which verdicts wait for the tester's own check |
| The release flow (F8 to F12, F16, F17) sits behind F6 and F7, so a slip in Anvil delays the headline journey | M | H | F7's area, audience and stack can be set by hand and by an assistant; if Anvil slips, F7's fields are split from its AI so F8 to F10 can go ahead |
| Collapsing the roles breaks the checks that compare the permission spec, its copies and the seeded rows | H | M | F1 rewrites the roles spec first and changes the seed and the comparison tests in the same plan |
| Automatic work silently does not happen in a project with no server agent | M | M | Waiting work is shown as waiting, and any Member can run it on their own key (D2); F14 lists it |
| AI sorts an issue into the wrong area or audience and a tester misses it in the cut release | M | M | Every value is correctable; a new area needs a person's confirmation; the cut shows what was never confirmed |
| A person's own key is spent on work they did not expect | M | M | AI runs on a person's key only for what that person triggered; usage is recorded per person |
| A frontend release is cut without the backend change it needs | M | H | F9 warns at the cut and offers to cut both |
| 100 MB files fill the instance's disk | M | M | F2 states the limit and shows usage; quotas are deferred and named |
| Seventeen features for one owner to interview | H | M | The order gives something usable after each feature; the operations switch is last |

## 3. The skeleton

### Stack and versions

| Dimension | Choice | Version | Why | Evidence |
|---|---|---|---|---|
| Backend runtime | .NET, C#, one solution (`Tcms.slnx`) | SDK 10.0.405, `net10.0` | The owner's rewrite of the Java backend (plans 025–033); ~~Java 21, Gradle~~ → superseded 2026-12-16 (D25) | detected — `backend-dotnet/global.json:3`, `backend-dotnet/Directory.Build.props:3` |
| Backend framework | ASP.NET Core minimal APIs, EF Core on Npgsql, one class library per module | EF Core provider 10.0.4 | As above; ~~Spring Boot 3.5.6, Spring Modulith~~ → superseded 2026-12-16 (D25) | detected — `backend-dotnet/Directory.Packages.props:17`, `backend-dotnet/tests/Tcms.ArchitectureTests/ModuleRules.cs:14` |
| Datastore | PostgreSQL; plain SQL migrations applied by DbUp through the `migrate` verb, as `tcms_owner` | 17, migrations at `V15`; DbUp 7.0.1 | Inherited; row-level security has no substitute. ~~Flyway owns the schema~~ → superseded 2026-12-16 (D25): the same SQL files, another runner | detected — `compose.yaml:32`, `backend-dotnet/db/migrations/V15__project_color.sql`, `backend-dotnet/Directory.Packages.props:18` |
| Frontend | React, Vite, TypeScript, Tailwind, TanStack Query, React Router | 19.2, 8.2, 6.0, 4.3, 5, 7 | Inherited | detected — `frontend/package.json:49`, `:73`, `:72`, `:56`, `:42`, `:53` |
| Agent tooling | `@tcms/client`, `@tcms/cli`, `@tcms/mcp` on Node | Node 22.12 or later, MCP SDK 1.32 | Inherited | detected — `packages/package.json:8`, `packages/mcp/package.json:23` |
| Sign-in | The product's own sessions and API tokens; OpenID Connect, LDAP and social providers beside them | — | Inherited; ported unchanged by plan 026 | detected in the Java backend — `backend/src/main/java/com/tcms/auth/JwtConfiguration.java:48`, `auth/ApiTokenAuthenticationFilter.java:84`; stated for .NET — plan 026 §1 |
| File storage | The instance's local disk | — | Inherited | detected — `backend-dotnet/src/Tcms.Storage/FilesystemAttachmentStore.cs` |
| AI runtime | Anvil gateway, a Node process beside the API | Anvil 0.1.0, pinned exactly, from GitHub Packages as `@akotrulev/*` (D20); Node 22 | The owner's own agent runtime: own-key chat, budgets and a usage record come with it | stated — Aleksandar, 2026-11-28; `proposed → approved` for the placement (D1); the release detected 2026-12-16 — `~/RiderProjects/anvil/docs/guides/releasing.md:30` |
| Model access | Through Anvil's model plug, on a person's own key or the project's server-agent key | — | No key of the instance's own is needed | stated — Aleksandar, 2026-11-28 (D2) |
| Git host | GitHub, by inbound webhooks per project | — | Where the owner's teams keep code | `proposed → approved` (D8) |
| CI | GitHub Actions on a self-hosted runner; ~~gates on `shanks`~~ → gates run locally since 2026-12-16 | — | Inherited | detected — `.github/workflows/ci.yml`, `CLAUDE.md` ("Run the gates locally") |
| Observability | OpenTelemetry traces, metrics and logs over OTLP, and the health endpoint | — | Plan 026 gives the .NET backend a telemetry base. ~~The health endpoint only~~ → superseded 2026-12-16 (D25) | stated — user, 2026-12-16 (plan 026 §1, tasks O1 and O2); not built on that date |

**Version lane:** .NET 10 with EF Core 10, Postgres 17, React 19, Node 22 (~~Java 21 with Spring Boot
3.5~~ → superseded 2026-12-16, D25). Nothing is upgraded by this plan. The one new runtime dependency
is Anvil, at one exact version across all its packages.

**Where the backend is.** Until the rewrite cuts over, the .NET tree is `backend-dotnet/` and `backend/`
is Java. The cutover (plan 033) deletes the Java tree and renames `backend-dotnet/` to `backend/` (plan
025 §3, row 9). No feature is built before then, so every tree below is written `backend/…` and means
the .NET tree.

### Architecture

**Style:** a modular monolith (one class library per module, `Tcms.<Module>`, their references checked
by an architecture test) with one gateway process beside it for AI. The monolith is what exists; the
gateway is earned because Anvil is TypeScript and the API is .NET, and because the product already
ships a Node MCP server the gateway can front.

**Rejected:** calling a model from the backend (a second agent runtime to write and no own-key
chat); the product running development agents itself (needs runners, repository access and cost
controls it has none of); rewriting the 45 MCP tools into the gateway's process (the gateway fronts
the existing server instead).

**Patterns in play:**

- Events between modules, delivered per company through the outbox — inherited; a project reference
  from one module to another outside the foundation projects is refused by
  `backend-dotnet/tests/Tcms.ArchitectureTests/ModuleRules.cs:37`.
- AI work as stored jobs — earned because unattended work has to survive a gateway restart and be
  visible while it waits for a key (D2).
- AI reaches data only through the REST API and the existing tools, as the person who triggered it or
  as the server agent — earned because tenancy and permissions are enforced there and nowhere else (D3).

**Modules:** the existing ones are unchanged. One is added:

| Module | Schema | Owning area | Public surface | Split trigger |
|---|---|---|---|---|
| `Tcms.Assist` (new) | Its own tables in the one database, `company_id` first like every other | Assistant | AI jobs and a project's server-agent settings, over the REST API; reacts to events from `Tcms.Tracker` | None met |

**Repository layout:** one repo: `backend/`, `frontend/`, `packages/` (`client`, `cli`, `mcp`, and the
new `gateway`, its own npm project outside the workspace, D38), `deploy/`, `docs/`.

```mermaid
flowchart LR
  P[Person in the browser] --> SPA[Web app]
  SPA --> API[API, ASP.NET Core]
  SPA --> GW[Assistant gateway, Anvil]
  A[A person's own assistant] --> GW
  GW --> MCP[MCP tools, packages/mcp]
  MCP --> API
  GW --> M[Model provider]
  GH[GitHub] -- webhooks --> API
  API --> DB[(PostgreSQL 17)]
  API --> FS[(Files on disk)]
  API -- AI jobs --> GW
```

### Areas

| Area | Purpose | Serves | Trees | Agents |
|---|---|---|---|---|
| Shared surface | The contract, the schema, storage, the app shell, the command line and tools, deployment | all | `docs/specs/openapi.yaml`, `frontend/src/api/**`, `packages/client/**`, `packages/cli/**`, `packages/mcp/**`, `backend/db/migrations/**`, `backend/src/Tcms.Storage/**`, `frontend/src/app/**`, `frontend/src/components/**`, `frontend/src/lib/**`, `compose.yaml`, `deploy/**`, `.github/workflows/**`, `docs/features.md` | `tooling-engineer`, `data-architect`, `be-dotnet`, `fe-react`, `devops-engineer` |
| Access and project setup | Who may do what, and a project's own settings and lists | E1 | `backend/src/Tcms.Identity/**`, `backend/src/Tcms.Auth/**`, `backend/src/Tcms.Project/**`, `frontend/src/features/settings/**`, `frontend/src/features/admin/**`, `frontend/src/features/projects/**`, `docs/specs/2026-07-30-tcms-roles-permissions-naming.md`, `docs/specs/permission-matrix-summary.md` | `be-dotnet`, `data-architect`, `fe-react`, `qa-api-dotnet`, `qa-security` |
| Work | Issues, their comments and the boards | E2, E4 | `backend/src/Tcms.Tracker/*.cs`, `backend/src/Tcms.Tracker/Boards/**`, `backend/src/Tcms.Work/**`, `frontend/src/features/tracker/**`, `frontend/src/features/board/**` | `be-dotnet`, `data-architect`, `fe-react`, `qa-api-dotnet`, `qa-ui-dotnet` |
| Releases | Stacks, a release from open to closed, verdicts, and each area's pack, runbook, runs and findings (D22–D24) | E5 | `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**` | `be-dotnet`, `data-architect`, `fe-react`, `qa-api-dotnet`, `qa-ui-dotnet` |
| Assistant | AI in the product: keys, the server agent, jobs, the in-app assistant | E3 | `packages/gateway/**` (new), `backend/src/Tcms.Assist/**` (new), `backend/src/Tcms.Tracker/Agent/**`, `frontend/src/features/assistant/**` (new), `frontend/src/features/account/**` | `tooling-engineer` (the gateway, `packages/gateway/**`), `be-dotnet`, `fe-react`, `devops-engineer`, `qa-llm-dotnet` |
| Test repository | Test cases, their areas and proposals | E5 | `backend/src/Tcms.Repository/**`, `frontend/src/features/cases/**`, `frontend/src/features/proposals/**` | `be-dotnet`, `fe-react`, `qa-api-dotnet` |
| Integrations | Connections to outside systems, notifications | E4 | `backend/src/Tcms.Integration/**` | `be-dotnet`, `qa-api-dotnet`, `qa-security` |
| Home and operations | The home feed; Time, Staffing, Clients and Billing | E6, E7 | `frontend/src/features/dashboard/**`, `backend/src/Tcms.Time/**`, `backend/src/Tcms.Staffing/**`, `backend/src/Tcms.Crm/**`, `backend/src/Tcms.Billing/**`, `frontend/src/features/time/**`, `frontend/src/features/staffing/**`, `frontend/src/features/clients/**`, `frontend/src/features/billing/**` | `be-dotnet`, `fe-react`, `qa-api-dotnet`, `qa-ui-dotnet` |

Test design for every area is `qa-test-planner` and `qa-test-case-designer`; documentation is
`documenter` or `feature-documenter`. Every backend tree is .NET (D25): a feature's plan carries
`be-dotnet` tasks, `data-architect` where the schema changes, and `qa-api-dotnet` for its API
acceptance tests, written in `backend/tests/Tcms.IntegrationTests`. ~~`be-java`, `qa-api-java`,
`qa-ui-java`, `qa-llm-java`~~ → superseded 2026-12-16: those plugins were removed from the project
that day. The gateway is `tooling-engineer`'s (D27); ~~`be-node`~~ → superseded 2026-12-16: no agent
of that name is in the catalogue.

~~`Tcms.Tracker`'s folders `Board/`, `Release/` and `Agent/` are the Java sub-packages' names. Plan 030,
which ports that module, had not run on 2026-12-16, so the first feature session to plan against one
confirms the folder in the tree and corrects this table and §5 with a dated `D<n>` if it differs.~~ →
confirmed 2026-12-20 by F3 (D28): the ported folders are `Releases/`, `Boards/` and `Agent/`, and this
table and §5 name them.

**Capabilities with no agent:** ~~publishing Anvil's first release (Q1) is the owner's own step in the
Anvil repository~~ → done 2026-11-28 (D20); issuing the read token this repository, its CI and the lab
install Anvil with is the owner's step, written into F6's plan as a human task. Creating the GitHub webhook and its secret in each repository is a person's step,
written into F5's plan as a human task.

### Auth

The product signs people in itself (password, OpenID Connect, LDAP, social providers) and issues its
own session; an assistant or a CI pipeline carries an API token whose reach is its owner's, never
more. GitHub's pull request deliveries are the one request with no session or token: each is checked by
its repository's signature (D35). Roles after F1: **Manager** and **Member** on a project; **Company Admin**, **Account Manager**
and **Finance** on a company; **Instance Admin** on the instance. Code checks permissions and never
role names, and the catalogue shrinks to what those roles can tell apart. Every check is enforced at
the API, with row-level security in the database behind it; a person reads nothing of a project they
hold no grant on and nothing of another company. The gateway learns who the user is from the
product's own session and calls the API as that person, or as the project's server agent, through a
short credential at a Member's reach (D37); an outside assistant's connection holds a sealed assistant
token (D38).

### Shared entities

| Entity | Owner area | One line |
|---|---|---|
| Role grant | Access and project setup | A person holding Manager, or a person or team holding Member, on a project; a Member grant on every project of the company; or a company role (D16) |
| Issue | Work | A unit of work with a key, a status, at most one stack (never on an epic; required to be in a release, D29), at most one area and one audience and a plain summary, each suggested until a person confirms it (D43); Blocked is a mark on it, not a status (D32), and so is a merge that could not put it in a release (D34) |
| Status role | Work | Which of To do, Working, In review or Done a status is, whatever it is called; what automation binds to (D31) |
| Issue dependency | Work | One issue needing another of another stack, one way: the needed one may go ahead, and a cut or close that would leave it behind is warned about (D48) |
| Attachment | Shared surface | A stored file hanging off an issue, a comment, a verdict or any earlier owner; a draft until the text naming it is saved (D18) |
| Repository | Access and project setup | Where a project's code is; a hint for an issue's stack and the target of a webhook |
| Stack | Releases | One separately released part of a project's product, with exactly one open release; a new project starts with one, "Main" (D29) |
| Release | Releases | A stack's set of issues, Open, then Cut, then Closed; an issue targets it before its work is in and is in it after (D29); a cut is not undone and its list does not change while it is tested (D46); in production is a mark on a cut release, not a state, and closing moves what still fails to the stack's next release (D51) |
| Release area | Releases | One area of one cut release, or one part of a large one, with its owner (D45); To do, In test or Tested (D52) |
| Verdict | Releases | A person's passed, failed or not tested on one issue of a cut release, with a note and evidence; it says whether a screen or only the API was checked, or the issue was closed by evidence (D55), and, from F16, the run it came from (D22); added, never edited, and the smoke test is kept the same way (D52); a finished run records passed and not tested itself, and a failure or a must-test screen waits for the tester (D58) |
| Area | Access and project setup | One of a project's functional areas; one flat list for issues, test cases and release sections, and what a runbook belongs to (D23, D42) |
| Audience | Access and project setup | Who a change reaches; a project's editable list, starting with customer facing, operator facing and internal (D42) |
| Pack | Releases | For one area of one cut release, or one part of it: what to check, one sheet entry per issue, with a tester note, and the prompt a tester's assistant runs (D22, D54) |
| Runbook | Releases | An area's notes and runbook tests, one per area, kept from release to release and extended at each cut; written and run by assistants, every earlier text kept (D23, D59, D60) |
| Run record | Releases | One run of an area's runbook for one part of one cut release: who ran it, on which build, each test's result and evidence, each issue's outcome and whether it was recorded or waits, assumptions and what was left behind; final once finished (D23, D58) |
| Finding | Releases | Something a run saw go wrong, as a full report; a bug or a question, and an issue only once a person verified it (D24) |
| AI job | Assistant | One piece of AI work, with who triggered it, whose key it runs on and whether it is waiting |
| Server agent | Assistant | A project's own AI configuration, set by a Manager |

### Cross-cutting conventions

| Concern | Convention |
|---|---|
| Contract | `docs/specs/openapi.yaml` first, all three generated copies regenerated (the two TypeScript ones and the C# models, `dotnet run --project tools/Tcms.ContractGen`), every side adapted in one commit (`CLAUDE.md`, "Working agreement"). A contract operation with no endpoint answers `501` from the contract stub table, so a plan's stub task writes no handler (plan 025 D9) |
| Error envelope | `application/problem+json` on every refusal, through `Tcms.Http`'s problem helpers (plan 025 §6); ~~`backend/src/main/java/com/tcms/api/Problem.java:14`~~ → the Java class it ports |
| Ids | UUID in every path and foreign key, UUIDv7 from the injected `IIdGenerator` (plan 025 D11); a per-project key (`ACME-124`) is what people type |
| Pagination | `{ items, page, size, total }`: `docs/specs/openapi.yaml:31` |
| Dates and time zones | Instants in UTC; calendar dates as dates with no time; the clock is the injected `TimeProvider`, never `DateTime.UtcNow` (plan 025 D11) |
| Tenancy | `company_id` first on every company-owned table, forced row-level security, company taken from the session only: `docs/specs/tenancy-invariants.md`. ~~The gateway holds no data of its own outside it~~ → superseded 2026-12-20 (D40): its OAuth grants, usage record and counters live in schema `gateway`, under a role that reads nothing else |
| Config and secrets | Options classes bound from configuration and validated at start; a required value has no default and its absence stops the host. ~~A required property is `${VAR}` with no colon~~ → that was Spring's trap and does not apply to .NET. A stored secret goes through the ported `SecretCipher` (~~`Tcms.Integration`, plan 029~~ → `Tcms.Tenancy`, D39; each module with its own key); a person's own model key is never stored by the product |
| Migrations | Plain SQL files in `backend/db/migrations/`, applied by DbUp as `tcms_owner`; an entity is re-scaffolded from the migrated database, never hand-edited (plan 025 D5, D16). Continue from `V24`; F1 takes `V16` (D17), F2 takes `V17`–`V18` (D19), F3 takes `V19`–`V20` (D30), F4 takes `V21`–`V22` (D33), F5 takes `V23` (D36), F6 takes `V24` (D41), F7 takes `V25` (D44), F8 takes `V26` (D47), F9 takes `V27` (D50), F10 takes `V28` (D53), F11 takes `V29` (D57), F16 takes `V30` (D61), so the rest continue from `V31`. Rebuild is allowed (D5): a migration may drop or replace seeded roles, statuses and boards without carrying rows over |
| Telemetry base | OpenTelemetry traces, metrics and logs in the .NET backend, one naming scheme (plan 026 §4). A feature whose plan adds or changes service behaviour names its spans and metrics, and its gate task runs the telemetry smoke. ~~None in the backend today and none added by this plan~~ → superseded 2026-12-16 (D25). AI usage is recorded by Anvil's own usage record, per person and per project, and each AI job keeps its own payer and tokens (D40) |
| App shell | The 48px top bar with launcher, project switcher and project tabs: `frontend/src/app/TopBar.tsx`. New screens are tabs or launcher entries, never a second shell |

## 4. Epics

| Epic | Goal | In plain English | Features |
|---|---|---|---|
| E1 | When this is done, **a project's Manager** can **add and remove people and change settings while every Member does everything else** so that **the roles a project grants fall from four to two** | You are on a project or you are not; one person looks after its people and settings | F1 |
| E2 | When this is done, **members and their assistants** can **put screenshots, recordings and files of up to 100 MB on any issue or comment** so that **an issue's evidence is on the issue, where today an issue takes no file at all** | Paste the screenshot where the conversation is | F2 |
| E3 | When this is done, **anyone on a project** can **have AI sort, summarise and draft for them on their own key or the project's server agent** so that **the share of issue changes made by AI rises from the baseline F14 measures to `[TBD - Aleksandar]` (Q2)** | The routine typing is done before you look | F6, F7, F13 |
| E4 | When this is done, **a team** can **follow all building work on one three-column board that moves with its pull requests** so that **a project's boards fall from three to two and no card is moved by hand for a merge** | One board you watch, not three you maintain | F4, F5 |
| E5 | When this is done, **a team** can **take each stack's release from open through cut to closed with a verdict on every issue** so that **the first real release needs no tracker built by hand (Aleksandar judges)** | Testers test the release in the product and close it there | F3, F8, F9, F10, F11, F16, F17, F12 |
| E6 | When this is done, **anyone on a project** can **see what was done, what is in progress and what waits on them** so that **the share of work AI did is a number on screen, where today there is none** | Open the product and know where things stand | F14 |
| E7 | When this is done, **a Company Admin** can **switch Time, Staffing, Clients and Billing on or off** so that **a company using none of them sees zero entries, panels or fields for them** | Larger organisations keep them; a small team never meets them | F15 |

## 5. Features side by side

| Feature | Epic | Areas and trees | Depends on | Refined beside | Built beside |
|---|---|---|---|---|---|
| F1 Two project roles | E1 | Access and project setup: `backend/src/Tcms.Identity/**`, `backend/src/Tcms.Auth/**`, `frontend/src/features/settings/**`, `docs/specs/2026-07-30-tcms-roles-permissions-naming.md`, `docs/specs/permission-matrix-summary.md`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `frontend/src/lib/**`, `packages/mcp/**` | — | — | — |
| F2 Media on issues and comments | E2 | Work: `backend/src/Tcms.Tracker/*.cs`, `frontend/src/features/tracker/**`. Shared surface: `backend/src/Tcms.Storage/**`, `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**`, `packages/cli/**` | F1 — who may attach and delete | F3, F4, F5, F6, F15 | — |
| F3 Stacks, each with one open release | E5 | Releases: `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**`. Access and project setup: `backend/src/Tcms.Project/**`, `frontend/src/features/settings/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**` | F1 — a Manager configures stacks | F2, F6, F15 | — |
| F4 The three-column board | E4 | Work: `backend/src/Tcms.Tracker/Boards/**`, `backend/src/Tcms.Work/**`, `frontend/src/features/board/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**` | F3 — the Stack and the open release the third column shows | F2, F6, F15 | — |
| F5 Cards follow pull requests | E4 | Integrations: `backend/src/Tcms.Integration/**`. Work: `backend/src/Tcms.Tracker/*.cs`. Access and project setup: `frontend/src/features/settings/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**` | F4 — the statuses a pull request moves a card between | F2, F6, F15 | — |
| F6 Connect AI | E3 | Assistant: `packages/gateway/**`, `backend/src/Tcms.Assist/**`, `frontend/src/features/assistant/**`, `frontend/src/features/account/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `frontend/src/app/**`, `compose.yaml`, `deploy/**` | F1 — a Manager sets up the server agent, and the roles the tools are filtered by | F2, F3, F4, F5, F15 | — |
| F7 Area, audience and stack sorted automatically | E3 | Work: `backend/src/Tcms.Tracker/*.cs`, `frontend/src/features/tracker/**`. Access and project setup: `backend/src/Tcms.Project/**`. Test repository: `backend/src/Tcms.Repository/**`. Assistant: `backend/src/Tcms.Assist/**`, `packages/gateway/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**` | F6 — AI jobs and whose key they run on; F3 — the Stack an issue is tagged with | F15 | — |
| F8 Cut a release | E5 | Releases: `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**`. Work: `frontend/src/features/board/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**` | F4 — the In release column the cut is made from; F7 — the area and audience a cut release is grouped by | F15 | — |
| F9 Issues that ship together | E5 | Work: `backend/src/Tcms.Tracker/*.cs`, `frontend/src/features/tracker/**`, `frontend/src/features/board/**`. Releases: `backend/src/Tcms.Tracker/Releases/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**` | F8 — the cut that warns | F15 | — |
| F10 Test and close a cut release | E5 | Releases: `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**`. Shared surface: `backend/src/Tcms.Storage/**`, `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**` | F8 — a cut release to test; F2 — media as a verdict's evidence | F15 | — |
| F11 What to check and a run prompt for each area at the cut | E5 | Releases: `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**`. Assistant: `backend/src/Tcms.Assist/**`, `packages/gateway/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**` | F10 — the tester's view the conditions appear in; F6 — AI jobs | F15 | — |
| F16 Runbooks run by an assistant and reported back | E5 | Releases: `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**`. Shared surface: `backend/src/Tcms.Storage/**`, `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**`, `packages/cli/**`, `packages/client/**` | F11 — the pack and the prompt a run starts from; F10 — the verdicts and evidence a run fills in | F15 | — |
| F17 Findings verified before they are logged | E5 | Releases: `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**`. Work: `backend/src/Tcms.Tracker/*.cs`, `frontend/src/features/tracker/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**` | F16 — the run record and evidence a finding comes from | F15 | — |
| F12 Test cases mapped to issues by area | E5 | Test repository: `backend/src/Tcms.Repository/**`, `frontend/src/features/cases/**`, `frontend/src/features/proposals/**`. Releases: `backend/src/Tcms.Tracker/Releases/**`, `frontend/src/features/releases/**`. Assistant: `backend/src/Tcms.Assist/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**` | F7 — the shared Area list; F10 — the verdict a case result sits beside | F15 | — |
| F13 Story refinement proposals | E3 | Work: `backend/src/Tcms.Tracker/*.cs`, `frontend/src/features/tracker/**`, `frontend/src/features/board/**`. Assistant: `backend/src/Tcms.Assist/**`, `packages/gateway/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `packages/mcp/**` | F4 — the refinement board; F6 — AI jobs | F15 | — |
| F14 What happened and what needs you | E6 | Home and operations: `frontend/src/features/dashboard/**`. Work: `frontend/src/features/board/**`. Assistant: `backend/src/Tcms.Assist/**`. Shared surface: `docs/specs/openapi.yaml`, `frontend/src/app/**`, `packages/mcp/**` | F10 — failed verdicts that wait on a person; F13 — proposals that wait on a person; F17 — findings that wait to be verified | F15 | — |
| F15 Operations modules a company can switch off | E7 | Home and operations: `backend/src/Tcms.Time/**`, `backend/src/Tcms.Staffing/**`, `backend/src/Tcms.Crm/**`, `backend/src/Tcms.Billing/**`, `frontend/src/features/time/**`, `frontend/src/features/staffing/**`, `frontend/src/features/clients/**`, `frontend/src/features/billing/**`. Shared surface: `docs/specs/openapi.yaml`, `backend/db/migrations/**`, `frontend/src/app/**` | F1 — the company roles the switch sits behind | F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F16, F17, F12, F13, F14 | — |

Nothing is built beside anything: every feature edits `docs/specs/openapi.yaml` and adds to
`backend/db/migrations/**`, where two plans at once would collide on the next
migration number, and the project's own rule is one agent at a time. Once F1 is specced, F2 and F6 can
each be refined beside F3, F4 and F5, since media and AI bind only to what §3 and F1 fix. F3, F4 and
F5 are not refined beside each other: F4 draws the Stack F3 defines, and F5 moves cards between the
statuses F4 settles. F15 touches nothing the others decide.

The longest chain is F1, F6, F7, F8, F10, F11, F16, F17, F14 (2026-12-16; it was F1, F6, F7, F8, F10,
F12 before F16 and F17). The edge that would shorten it most is F8 waiting on F7: a cut release
grouped by area and audience set by hand would free the release flow up to F10 from F6. F11's prompt
needs no AI either, only its written conditions do, so F16 and F17 could follow the same way.

## Decisions

**D1 — AI runs in an Anvil gateway process beside the API; the Java backend never calls a model.**
The gateway fronts the existing `packages/mcp` server, so no tool is rewritten. Cost: a second runtime
to deploy and watch, an extra hop on every tool call, and a dependency on a kit with no release yet.

**D2 — Whoever triggers AI pays for it.** A person's action runs on that person's own key, held in
their browser. Work nobody is at the keyboard for runs on the project's server agent, which a Manager
sets up. With neither, the work waits where people can see it and any Member can run it. Cost:
automatic sorting and drafting do not happen in a project that has no server agent until somebody
runs them.

**D3 — AI reaches data only through the REST API and the existing tools, as the triggering person or
as the server agent.** Cost: no direct database reads for speed; a tool the AI needs that does not
exist is built as a tool first.

**D4 — A project has two roles, Manager and Member; a company keeps Company Admin, Account Manager and
Finance; Viewer, Test Engineer, Test Lead and Project Manager go.** Code still checks permissions and
never role names. Cost: no read-only stakeholder; the roles spec, its two copies, the seeded rows and
the tests that compare them are rewritten; approvals are no longer a tier, only a per-project switch.

**D5 — Existing instances may be rebuilt.** No migration carries an old grant, status or board over.
Cost: the lab and any other instance is re-seeded when F1, F3 and F4 land.

**D6 — Building work is one board: To do, In progress (Working, In review), In release. Refinement
keeps its own board. Testing leaves the issue workflow.** Cost: the three seeded boards, the QA board
and the statuses Ready for test, In test and Ready to deploy are retired; what the QA board's card
showed (linked cases and their results) moves to the cut release.

**D7 — Every buildable issue has one stack; every stack has exactly one open release; a release is
Open, then Cut, then Closed.** Cost: a release is no longer planned ahead as a dated version, so the
roadmap, the calendar and the release burn-up, which read planned releases, have to be re-based or
retired (Q3).

**D8 — An issue joins its stack's open release when its pull request merges; GitHub is the only host
connected.** Cost: a project on another host moves cards by hand or by its assistants.

**D9 — Cutting takes the open release as it stands; a failed issue stays in the cut release.** Cost:
there is no way to assemble a release from hand-picked issues beyond pushing single ones to the next.

**D10 — A project has one list of areas, shared by issues, test cases and the sections of a cut
release; it replaces the Feature classification on test cases.** Cost: the classification screens and
the case filters that name "Feature" change; AI may propose a new area but a person confirms it.

**D11 — An issue can need an issue of another stack, and the two ship together.** A cut warns when
one would go without the other and offers to cut both. Cost: a new kind of link between issues, shown
on the board and enforced at the cut and at closing.

**D12 — Time, Staffing, Clients and Billing stay as built; a company can switch each off.** Cost: every
screen, panel and field of the four has to honour the switch.

**D13 — One attached file may be up to 100 MB.** Cost: ten times today's cap on the instance's local
disk, with quotas deferred.

**D14 — Success is judged twice:** the first release run without a hand-built tracker, and the share
of issue changes AI made, with its target set once a baseline exists (Q2).

**D15 — Three decision records were offered on 2026-11-28 (for D1, D4, and D6 with D7) and the
approval did not take them up, so none is written.** The decisions stand here. Cost: a reader of the
code finds the reasons in this plan and not in `docs/adr/`.

**D16 (2026-12-12, F1) — Manager is always a named person; teams and "Member on every project" are
Member only; every project keeps at least one Manager, except when its only Manager leaves the
company.** The project catalogue is 11 keys; an assistant holds Member's set whoever its owner is; a CI
credential reads, posts results, adds quarantine cases and creates, edits and comments on issues, and a
project's Manager issues it. Cost: a team cannot manage a project; a project can be left without a
Manager by a company removal; a leaked CI credential can now edit issues. Spec
`docs/specs/2026-12-12-two-project-roles-design.md`, plan `docs/plans/034-two-project-roles.md`.

**D17 (2026-12-12, F1) — F1's plan takes migration `V16`; later features continue from `V17`.** Cost:
none; it fixes the numbering two plans could otherwise both claim.

**D18 (2026-12-12, F2) — Issue descriptions and comments are Markdown, with files shown where they were
pasted; comments are editable by their author and deletable by their author or a Manager; a file is
removed by its uploader or a Manager; the 100 MB limit holds wherever files attach; uploads stop below
5% free disk.** Every paste is uploaded at once as a draft and claimed when its text is saved; the
hosted MCP attaches through one-time upload links. Cost: comments are no longer a fixed record (an
"edited" mark, no history); the existing case, evidence and doc-page uploads change to streaming in the
same plan; production's proxy limit is an operator step outside the repository. Spec
`docs/specs/2026-12-12-media-on-issues-and-comments-design.md`, plan
`docs/plans/035-media-on-issues-and-comments.md`.

**D19 (2026-12-12, F2) — F2's plan takes migrations `V17` and `V18`; later features continue from
`V19`.** Cost: none.

**D20 (2026-12-16) — Anvil is installed from GitHub Packages at one exact version.** Answers Q1 with
its option A, which had already happened: `v0.1.0` was published on 2026-11-28, 26 packages under the
owner's scope `@akotrulev/*` (Anvil's own D153, `docs/guides/releasing.md` there). §3's AI runtime row
and its "Capabilities with no agent" line are corrected. Cost: this repository, its CI and the lab each
need a read token for that scope; nobody has yet installed the release from the registry with one, and
Anvil has still not been run against a real model provider, so F6's plan does both first.

**D21 (2026-12-16) — The open release keeps an optional target date, and the roadmap, the release
calendar and the release burn-up are re-based on it.** Answers Q3 with its option A (Aleksandar). It
narrows D7's cost: none of the three is retired. Cost: a date somebody keeps; an open release with
none is absent from the roadmap and the calendar; and because an issue joins a release only when it
merges (D8), F3 has to say what each of the three counts as that release's scope before the merge.

**D22 (2026-12-16) — A cut release is tested area by area, by a tester's own assistant, from a prompt
the product builds.** At the cut each area gets a pack: what to check, and the prompt its owner pastes
into their own assistant, which writes and runs the area's runbook on the test environment and
reports back through the product's tools. The product runs no test and reaches no test environment.
This is how the owner's team works today (`release-packs` and `release-section` in the
Quality-Assurance repository), and it follows O1 and D3. Cost: an area is tested this way only by
someone with an assistant that can reach the environment; the product cannot tell that a run happened
as reported, so every verdict names its run and evidence and says whether a screen was checked.

**D23 (2026-12-16) — A runbook belongs to an area and is kept from release to release; the product
stores it, each run's record and the run's evidence per issue.** A cut extends the area's runbook
and never starts one again, which is why an area keeps its identity across releases (D10). Cost: three
stored things beside the test repository's cases and runs, so F16 has to say how they relate; and a
run's evidence lands on the instance's disk at up to 100 MB a file (D13).

**D24 (2026-12-16) — What a run finds is a finding first, and an issue only after a person has checked
it themselves.** A finding is a bug when something written decides what was expected, and a question
when nothing does. A verified bug becomes a new bug linked to the issue whose test found it; when
that issue is itself a bug that still fails, it gets a fail verdict and no second bug is made. A
question is ruled a bug or closed. This is today's `issue-register` and `issue-to-jira`, with the
product's own issues in Jira's place. Cost: a list of findings with its own states, a second kind of
link between issues beside D11's, and a person's step between every run and the tracker.

**D25 (2026-12-16) — Every feature of this plan is planned and built on the .NET backend; none is
built in Java.** The owner's call. The Java backend is being replaced (plans 025–033), and its tree is
deleted at the cutover. §3's stack, architecture, areas and conventions and §5's trees are re-based on
the .NET solution, and each feature's implementation plan carries `be-dotnet` and `qa-api-dotnet`
tasks over `backend/src/Tcms.<Module>/` and `backend/tests/`. The two plans written against Java on
2026-12-12 were re-based the same day (plan 034 D8, plan 035 D13). The interviews and the specs are not
affected: a spec says what a person can do, and the contract, the schema design and the web app are
the rewrite's fixed points (plan 025 §2). Cost: no feature is built before plan 033 lands; a plan
written before plan 030 has ported the tracker names files that do not exist yet, by the class names
the port keeps, and its first backend task confirms them against the tree.

**D26 (2026-12-16) — F1's and F2's plans are 034 and 035.** They were written as 025 and 026 on
2026-12-12, on a branch that was then parked; the .NET rewrite took 025 to 033 on the default branch in
the meantime, and a plan number is never used twice. The files, every reference to them and their
commit messages' task ids from here on use 034 and 035. D17's and D19's migration numbers are
unchanged. Cost: the two plans' commits before 2026-12-16 name the old numbers.

**D27 (2026-12-16) — The gateway (`packages/gateway/**`) is built by `tooling-engineer`.** The owner's
call. §3's Assistant row named `be-node`, which is not an agent in the catalogue, so F6's plan could
not have bound a task to it. The gateway is a Node process in the `packages/` workspace that fronts
the MCP server `tooling-engineer` already owns. Cost: none; a gateway task takes stack `ts`, like the
other `packages/` tasks.

**D28 (2026-12-20, F3) — The tracker's ported folders are `backend/src/Tcms.Tracker/Releases/` and
`Boards/`.** §3 and §5 named `Release/` and `Board/`, the Java sub-packages, before plan 030 ran; F3 read
the tree on the default branch and corrected both (plan 036 D8). Cost: none.

**D29 (2026-12-20, F3) — A stack is optional on every non-epic issue and required to be in a release;
an epic never has one. A new project starts with one stack, "Main", and its open release `1.0.0`. An
issue targets its stack's open release before its work is in and is in it after; versions are unique
per stack and proposed by bumping the previous one; a stack is archived, or deleted only if it never
carried an issue; versions and target dates freeze at the cut; releases are no longer created,
deleted or published by hand.** It refines D7's "every buildable issue has one stack". Standard
release practice decided at the owner's direction, listed for review in the spec. Cost: between F3
and F8 an open release cannot advance; CI should name the stack with its results once two stacks share
a version; imported versions land closed in an archived "Imported" stack. Spec
`docs/specs/2026-12-20-stacks-and-open-releases-design.md`, plan `docs/plans/036-stacks-and-open-releases.md`.

**D30 (2026-12-20, F3) — F3's plan takes migrations `V19` and `V20`; later features continue from
`V21`.** Cost: none.

**D31 (2026-12-20, F4) — A status can hold one of four roles (To do, Working, In review, Done), one
status each per project, and automation binds to the role, never the name.** A status with a role is
renamed, not removed. The default workflow is New, Refining, To do, Working, In review, Done with every
move allowed; the two boards are "Board" (the building board) and "Refinement"; epics are not cards on
the building board, and epics and stories start in New. Entering the Done role puts the issue in its
stack's open release (a project with one active stack tags an untagged issue with it) and leaving it
takes it out of a release that is still open; F3's include and exclude move the status the same way.
Cost: only the Done-role status ships work, so a Manager's other done statuses ship nothing. Spec
`docs/specs/2026-12-20-three-column-board-design.md`, plan `docs/plans/037-three-column-board.md`.

**D32 (2026-12-20, F4) — Blocked is a mark on an issue with a required reason, not a status or a
column; finishing the issue clears it.** Cost: the blocking status, "return to where it came from" and
their contract fields are removed outright.

**D33 (2026-12-20, F4) — F4's plan takes migrations `V21` and `V22`; later features continue from
`V23`.** Cost: none.

**D34 (2026-12-20, F5) — A merge the product cannot put in a release leaves the card where it is, marked
with what a person has to do: choose a stack, have a second person add it, or allow the move.**
Review-to-close holds on a merge as on any path into a release. This qualifies D8 and J5's "nobody
dragging it": a person is needed only where the project's own settings leave the product no answer.
Cost: with review-to-close on, every assigned issue's merge waits for somebody else, and merged work can
be outside the release at a cut unless F8 names it.

**D35 (2026-12-20, F5) — GitHub calls the product and the product never calls GitHub: one webhook per
connected repository with its own secret, no token and no GitHub App.** The delivery address is the one
anonymous write in the API, and the signature is its credential. Cost: a Manager adds each webhook by
hand, the instance must be reachable from GitHub over HTTPS, and a pull request opened before connecting
is picked up only at its next change. Spec
`docs/specs/2026-12-20-cards-follow-pull-requests-design.md`, plan
`docs/plans/038-cards-follow-pull-requests.md`.

**D36 (2026-12-20, F5) — F5's plan takes migration `V23`; later features continue from `V24`.** Cost:
none.

**D37 (2026-12-20, F6) — AI acts through credentials of its own, at a Member's reach, and deletes
nothing.** The in-app assistant holds a 15-minute credential tied to an `api_token` row of the person;
the server agent is one instance-wide `app_user` that nobody can sign in as, plus one token row per
project. The row's `purpose` says which, so audit names it. No AI path deletes: the MCP server refuses a
delete from a host that cannot ask for confirmation, and the gateway is one. Cost: a person asks the
assistant to remove something and has to do it by hand.

**D38 (2026-12-20, F6) — The public `/mcp` belongs to the gateway, and nothing but the gateway depends
on Anvil.** An outside assistant connects by address and the gateway keeps a sealed assistant token for
it (Anvil's custody sign-in). `packages/gateway` is its own npm project and the web app speaks the
gateway's HTTP with its own client, so the rest of the repository and its public copy build without a
read token. Cost: the token-over-HTTP use of `/mcp` ends (stdio with a token stays); the web app's
client has to follow Anvil's wire shapes by hand; custody needs a security review before real users.

**D39 (2026-12-20, F6) — `SecretCipher` moves from `Tcms.Integration` to `Tcms.Tenancy`.**
`Tcms.Assist` seals the server agent's key and may not reference another leaf module. Cost: a
foundation project gains a second concern.

**D40 (2026-12-20, F6) — The gateway keeps its own records, in its own schema.** Anvil's OAuth grants,
usage record and counters live in schema `gateway` under role `tcms_gateway`, which can read no other
table; they are not company-isolated by row-level security. Each AI job keeps its own payer and token
counts in the API. Conversations are not stored. Cost: a second database role to set up, and spend is
read in two places.

**D41 (2026-12-20, F6) — F6's plan takes migration `V24`; later features continue from `V25`.** Cost:
none.

**D42 (2026-12-20, F7) — Area and audience are a project's classification lists, and the Area list is
flat.** Area is the Feature dimension renamed (D10); audience is a second one; each says whether it
classifies cases, issues or both. A Manager edits them. Cost: an existing Feature tree is flattened into
path names, and grouping areas under one another waits for a later need.

**D43 (2026-12-20, F7) — A sorted value is suggested until a signed-in person sets or confirms it.**
Sorting applies its values at once and never overwrites a confirmed one; anything done with a token, an
assistant's included, stays suggested; only a proposed new area waits, for a Manager (qualifies D10's "a
person confirms"). Cost: a Member cannot add an area, and a release can be cut with values nobody looked
at.

**D44 (2026-12-20, F7) — F7's plan takes migration `V25`; later features continue from `V26`.** Cost:
none.

**D45 (2026-12-20, F8) — A large area is split into parts at the cut.** An area with more issues in a cut
release than the project's limit, 9 unless a Manager changes it or turns splitting off, becomes parts of
at most that many, issues of one story or epic together where they fit; each part has its own owner, and a
Member can rearrange them. Answers assumption 15. Cost: an area is no longer the unit one tester takes, so
later features work per part, and two testers can share one area.

**D46 (2026-12-20, F8) — A cut is not undone, and its list is fixed while its labels are not.** No issue
joins or leaves a cut release or can be deleted; area, audience and summary stay correctable and the page
follows them. Cost: a wrong cut is tested or closed, never reopened, and a tester's area can gain or lose
an issue through a correction.

**D47 (2026-12-20, F8) — F8's plan takes migration `V26`; later features continue from `V27`.** Cost:
none.

**D48 (2026-12-20, F9) — The link is "needs", and it has a direction.** A needed issue is behind when it
is in no release, or its release has not got as far as the needing issue's: open, cut, closed. A cut that
would leave one behind warns, and goes on only after the Manager says to cut without it; cutting the needed
side alone only says so. Either way the other stack can be cut in the same confirmation, all or nothing.
Both ends need a stack, and any Member, assistant or CI credential links them. It sharpens D11's "the two
ship together". Cost: a warning can be overridden, so a release can still reach testers without what it
needs. Spec `docs/specs/2026-12-20-issues-that-ship-together-design.md`, plan
`docs/plans/042-issues-that-ship-together.md`.

**D49 (2026-12-20, F9) — F9 fixes the rule for closing, and F10 builds it.** There is no closing until
F10, so F10 warns by D48's rule at the production mark and at closing. Cost: F9's brief is met for closing
only once F10 is built.

**D50 (2026-12-20, F9) — F9's plan takes migration `V27`; later features continue from `V28`.** Cost:
none.

**D51 (2026-12-20, F10) — Closing moves what still fails to the stack's next release.** An issue failed,
or fixed and not yet re-tested, leaves with its tasks when the release closes: in the open release when
it is done, targeting it when not. Issues nobody tested stay, shipped unverified and recorded so. D9 and
D46 hold while the release is being tested. Only a must-test issue not passed, a missing production mark
and a smoke test not passed stop a close; closing is final. Cost: a closed release's list is shorter
than the cut one, and its page lists what was carried over beside it.

**D52 (2026-12-20, F10) — A verdict is a signed-in person's, and nothing overwrites one.** Verdicts, the
production mark, the smoke test and closing take `project:contribute` and a session, never an API token;
F16 adds an assistant's verdict together with the run it names. Re-recording and clearing add rows, so
every failure keeps its note and evidence. An area's state is derived from its verdicts and a Start
testing mark. Cost: until F16 an assistant only reads.

**D53 (2026-12-20, F10) — F10's plan takes migration `V28`; later features continue from `V29`.** Cost:
none.

**D54 (2026-12-20, F11) — A pack is one sheet entry per issue, and a person's edit is held.** Entries
are kept per release and issue, so they follow an issue between parts; an AI job writes them at the cut on
the server agent, or waits for a Member's key, and a fix that rejoins redrafts its entry. No job or
assistant overwrites an entry a signed-in person edited unless that person asks. An AI job now carries what
it is about. Cost: there is no area-wide document and no version history; without a server agent somebody
presses a button after each cut.

**D55 (2026-12-20, F11) — A verdict can be reached by evidence only.** `checked` takes a third value
beside screen and API only, so tooling and test work is closed without claiming a call was made (qualifies
D52). Cost: a Member can record it on any issue.

**D56 (2026-12-20, F11) — Only a signed-in person writes what testers' assistants obey.** A stack's test
procedure (a Manager) and an area's tester note (a Member) are refused from every API token. Cost: neither
can be kept up to date from a repository by script.

**D57 (2026-12-20, F11) — F11's plan takes migration `V29`; later features continue from `V30`.** Cost:
none.

**D58 (2026-12-20, F16) — A run records passes; failures and must-test screens wait for the tester.**
When an assistant finishes a run the product records passed and not tested itself, naming the person and
the run. A failure, a must-test issue that has a screen, a result that differs from a person's and a pass
after an unanswered failure wait, and move no card until a person records them. Aleksandar chose this over
recording everything or nothing. Qualifies D52: a verdict may now come from a run. Cost: a tester still
answers every failure by hand, and a wrong pass on an issue that is not must-test stands unless somebody
looks.

**D59 (2026-12-20, F16) — A runbook is written and run by assistants, and is data, not instructions.**
Unlike a stack's procedure and the tester note (D56), any assistant may change it: the prompt limits what
a runbook step may make an assistant do, the tester is shown new and changed tests before they run, and
every earlier text is kept with its author. Cost: one tester's assistant runs text another's wrote.

**D60 (2026-12-20, F16) — Runbooks and runs stand beside test cases and test runs.** Runbook tests are not
in the case list and runs not in Runs; a test may name the cases it carries out. Answers D23's open half.
Cost: two kinds of test script to explain.

**D61 (2026-12-20, F16) — F16's plan takes migration `V30`; later features continue from `V31`.** Cost:
none.

## Answered questions (2026-11-28)

- **O1 — Who does the AI work:** both; the product runs small automatic jobs itself and development
  work stays with each person's own assistant.
- **O2 — Which AI runtime:** Anvil. A person's own key by default; a server agent where the project's
  Manager has set one up.
- **O3 — Which roles:** Manager and Member on a project; the company's operations roles (Account
  Manager, Finance) stay.
- **O4 — What happens to Time, Staffing, Clients and Billing:** they stay, for larger organisations,
  and are not the focus.
- **O5 — Which boards:** the refinement board stays, the building board is the default, and the QA
  board becomes a list of releases testers work through.
- **O6 — What the building board looks like:** three columns, To do, In progress and In release, with
  In progress split into Working and In review.
- **O7 — What "Ready to deploy" was for:** nothing; after the merge the issue is in the release.
- **O8 — How an issue belongs to a stack:** a tag on the issue, with its repository as a hint.
- **O9 — What about work across stacks:** a frontend task needs its backend task on the environment,
  so they are released together.
- **O10 — What a release goes through:** merged work is on dev in the open release; the cut moves it
  to stage where testers test; then production and a smoke test; then it is closed. Open, Cut, Closed.
- **O11 — What a tester records:** a verdict per issue. Test cases are optional, with a workflow to
  create them and map existing ones to issues by the area AI sorted them into.
- **O12 — Which AI jobs come first:** sorting and summarising issues, drafting test conditions at the
  cut, the home feed, and refining rough stories.
- **O13 — Is an issue's area the same as a test case's Feature:** yes, one shared list called Area.
- **O14 — How cards move:** agents report and people can drag, and cards also follow pull requests.
- **O15 — How success is judged:** both the release signal and the agent share.
- **O16 — How large a file may be:** 100 MB.
- **O17 — What happens to existing instances:** rebuilding is fine.

Answered on 2026-12-16:

- **O18 — How this repository gets Anvil (was Q1): from GitHub Packages, pinned to one exact version.**
  The first release, `v0.1.0`, was published on 2026-11-28 as `@akotrulev/*` (D20).
- **O19 — What happens to the roadmap, the release calendar and the release burn-up (was Q3): the open
  release keeps an optional target date and the three are re-based on it.** Aleksandar's choice of
  option A (D21).
- **O20 — How a cut release is tested: area by area, by the tester's own assistant, from a prompt the
  product builds at the cut.** Each area has an owner and is To do, In test or Tested (D22).
- **O21 — Where runbooks, results and evidence live: in the product.** One runbook per area, kept and
  extended from release to release, with a record and evidence for each run (D23).
- **O22 — How what a run finds reaches the tracker: as a finding a person verifies first.** Then a
  bug linked to the issue whose test found it, or that issue failed (D24).
- **O23 — Which backend the features are planned for: .NET.** The plans already written are updated,
  and every later one is written for it (D25).

## Open questions

| # | Question | Options | Blocks | Owner |
|---|---|---|---|---|
| Q2 | What share of issue changes should AI make? | A number named after F14 has measured a month's baseline | — (it is E3's target; no feature waits on it) | Aleksandar |

Q1 and Q3 were answered on 2026-12-16 and are O18 and O19 above.

## 6. Features

### F1 — Two project roles

**Epic:** E1 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** —
**Brief:** A project has a Manager, who changes its settings and adds or removes its people, and
Members, who do everything else in it; a Manager can invite a new person by email straight onto the
project. The company keeps Company Admin, Account Manager and Finance, and the instance its Instance
Admin. In: the two roles replacing Viewer, Test Engineer, Test Lead and Project Manager; the
permission catalogue shrunk to what the remaining roles can tell apart; the people and roles screens;
what an assistant's or a CI credential's reach becomes; the rewritten roles spec and its copies. Out:
switching the operations modules (F15); who may configure AI (F6 binds to Manager). Builds on §3's
Auth and Role grant, and on D4 and D5: code checks permissions and never role names, and no existing
grant is carried over.
**As built (2026-12-12):** spec `docs/specs/2026-12-12-two-project-roles-design.md`, plan
`docs/plans/034-two-project-roles.md`. Decisions D16 and D17; §3's Role grant and Migrations lines
corrected. The briefs and prompts of F2, F6, F8, F14 and F15 name the F1 keys they bind to.
**As built (2026-12-16):** the plan is `docs/plans/034-two-project-roles.md` (D26) and was re-based on
the .NET backend that day (its D8; D25 here). The spec is unchanged.

### F2 — Media on issues and comments

**Epic:** E2 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F1 (who may attach and delete).
**Brief:** A person pastes or drops a screenshot, a screen recording or any file onto an issue or a
comment and it is shown there, images and video inline; an assistant attaches the same way from the
command line and over MCP. In: files of up to 100 MB on issues and comments, pasting and dropping,
inline display, removing a file, what the instance's disk usage shows. Out: evidence on a verdict
(F10 reuses this); quotas and storage beyond the local disk (deferred). Builds on §3's Attachment and
the existing file storage, and on D13. F1 (plan 034) gives two keys to bind to: `issue:write`
(Members, assistants and CI credentials) and `project:contribute` (Members and assistants, not CI).
**As built (2026-12-12):** spec `docs/specs/2026-12-12-media-on-issues-and-comments-design.md`, plan
`docs/plans/035-media-on-issues-and-comments.md`. Decisions D18 and D19; §3's Attachment and Migrations
lines corrected. The briefs and prompts of F10 and F11 name what they reuse.
**As built (2026-12-16):** the plan is `docs/plans/035-media-on-issues-and-comments.md` (D26) and was
re-based on the .NET backend that day (its D13; D25 here). The spec is unchanged.

### F3 — Stacks, each with one open release

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F1 (a Manager configures stacks).
**Brief:** A Manager says which separately released parts the project's product has (Backend,
Frontend, Mobile, as the project needs); every buildable issue carries one stack, and every stack
always has exactly one open release that a finished issue can be placed in. A release is Open, then
Cut, then Closed. In: the project's stack list, the stack on an issue set by a person or an assistant,
the open release per stack and how its name or version is given, its optional target date and what
the roadmap, the release calendar and the release burn-up read from it, the release list, and what
replaces today's Planned and Released states. Out: the board that shows it (F4); a merge placing an
issue (F5); AI setting the stack (F7); cutting (F8); testing and closing (F10). Builds on §3's Stack,
Release and Repository, and on D5, D7 and D21: the three screens are re-based, none is retired. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.
**As built (2026-12-20):** spec `docs/specs/2026-12-20-stacks-and-open-releases-design.md`, plan
`docs/plans/036-stacks-and-open-releases.md`. Decisions D28–D30; §3's Areas note, Issue, Stack, Release
and Migrations lines and §5's trees corrected. The briefs and prompts of F4, F5, F7, F8 and F10 name what
they bind to.

### F4 — The three-column board

**Epic:** E4 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F3 (the Stack and the open release the third column shows).
**Brief:** A team follows all building work on one board: To do, In progress split into Working and In
review, and In release, where each stack's open release lists its issues. Rough stories and epics are
refined on a second board until they are ready to build. In: the two seeded boards and their short
workflow replacing the three boards and eleven statuses; the card's face; moving a card by hand, by
keyboard and by an assistant; Blocked; what a Manager may still change about the columns. Out: a pull
request moving a card (F5); the cut button's behaviour (F8); the dependency mark on a card (F9);
proposals on the refinement board (F13). Builds on §3's Issue, Stack and Release, and on D5 and D6:
testing states leave the workflow. F3 (plan 036): an issue is *in* its stack's open release when `release_included_at` is set and only *targets* it while that is null, so the In release column shows the issues in each stack's open release, moving a card there is F3's include operation (`POST /issues/{key}/release/include`), and an issue targeting a release stays in To do or In progress; an epic has no stack; a new project starts with the stack "Main". Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.
**As built (2026-12-20):** spec `docs/specs/2026-12-20-three-column-board-design.md`, plan
`docs/plans/037-three-column-board.md`. Decisions D31–D33; §3's Issue and Migrations rows corrected and
a Status role row added. No direction question was asked; the spec lists the calls for review.

### F5 — Cards follow pull requests

**Epic:** E4 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F4 (the statuses a pull request moves a card between).
**Brief:** A pull request that names an issue moves its card to In review when it opens and into the
issue's stack's open release when it merges, even when the assistant that did the work forgets to
report. In: connecting a project's GitHub repositories, how a pull request names its issue, what a
closed or reopened pull request does, what the issue's history records, and the hint a repository
gives about an issue's stack. Out: other git hosts (deferred); reading code, diffs or review
comments. Builds on §3's Repository, Issue and Release, and on D8. F3 (plan 036): a merge calls F3's include operation (`POST /issues/{key}/release/include`, `issue:write`), which targets the stack's open release first; an issue with no stack cannot enter a release, so a merge on an untagged issue takes the repository's stack (`project_repository.stack_id`, set by a Manager) or waits for a person. F4 (plan 037, D31): a pull request opening moves the issue to the status with the `IN_REVIEW` role; include now moves the status to the `DONE` role under the workflow's moves and review-to-close, so F5 decides what a refused merge records; a one-stack project tags an untagged issue by itself. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

**As built (2026-12-20):** spec `docs/specs/2026-12-20-cards-follow-pull-requests-design.md`, plan
`docs/plans/038-cards-follow-pull-requests.md`. Decisions D34–D36; §3's Auth, Issue and Migrations lines
corrected. No direction question was asked; the spec lists the calls for review. The plan's H1, a real
repository moving a real card, is the owner's step and needs a deployed instance GitHub can reach.

### F6 — Connect AI

**Epic:** E3 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F1 (a Manager sets up the server agent, and the roles the tools are filtered by).
**Brief:** A person adds their own model key and from then on asks an assistant on any screen, which
answers using the product's own tools as that person; a Manager sets up the project's server agent
for work nobody is at the keyboard for; AI work that has no key to run on waits where people can see
it. In: the Anvil gateway beside the API and how it is deployed, own key and server agent, the in-app
assistant, AI jobs with who triggered them and who paid, limits on spend, and connecting an outside
assistant through the gateway. Out: any particular automatic job (F7, F11, F12, F13, F14 each bring
their own). Builds on §3's AI job and Server agent and on D1, D2, D3 and D20. F1 (plan 034): setting up
the server agent costs `project:settings` (Manager only), and a person's assistant does Member work
only, whoever its owner is. Anvil `0.1.0` comes from GitHub Packages at one exact version, and this
feature's plan makes the first install with a read token and runs Anvil's own live checks against a
real model provider before anything is built on it. The gateway's tasks are `tooling-engineer`'s (D27). Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

**As built (2026-12-20):** spec `docs/specs/2026-12-20-connect-ai-design.md`, plan
`docs/plans/039-connect-ai.md`. Decisions D37–D41; §3's Auth, Migrations, Repository layout, Tenancy,
Config and secrets, and Telemetry lines corrected.

### F7 — Area, audience and stack sorted automatically

**Epic:** E3 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F6 (AI jobs and whose key they run on); F3 (the Stack an issue is tagged with).
**Brief:** When an issue is created or changes it gets an area, an audience, a stack and one plain
line saying what changed, without anyone typing them; a person or an assistant can set or correct
each by hand, and everything works by hand where no AI is connected. In: the project's one Area list
replacing the Feature classification on test cases, the audience list (customer facing, operator
facing, internal to start), AI proposing a new area for a person to confirm, the plain summary, and
marking what a person has confirmed. Out: grouping a cut release by them (F8); mapping test cases by
area (F12). Builds on §3's Area, Issue and AI job, and on D2 and D10. F3 (plan 036): a stack is optional on every non-epic issue and required to be in a release; AI sets it through the issue's `stackId` (`issue:write`); a repository's `stack_id` is a hint. F5 (plan 038, D34): a merge that finds no stack leaves the issue marked `NEEDS_STACK` and out of the release; setting a stack later does not by itself put it in. F4 (plan 037, D31): an issue joins a release only when its status changes, so a stack set on an issue already done does not put it in one. F6 (plan 039): a job is a kind registered in `Tcms.Assist` (`IAiJobKind`) and enqueued with `IAiJobs` from an outbox handler, with who asked, a dedupe key and whether it is unattended; only an unattended job runs on the server agent, and any other waits until a Member runs it on their key. It runs with a Member's reach and deletes nothing (D37). F6 ships one kind, `agent.check`, and no model evaluation; a feature whose output quality matters brings its own. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

**As built (2026-12-20):** spec `docs/specs/2026-12-20-issue-sorting-design.md`, plan
`docs/plans/040-issue-sorting.md`. Decisions D42–D44; §3's Issue, Area, Audience and Migrations lines
corrected.

### F8 — Cut a release

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F4 (the In release column the cut is made from); F7 (the area and audience a cut release is grouped by).
**Brief:** A Manager cuts a stack's open release: its list of issues is fixed as it stands, it is
handed to testers as a view grouped by audience and then by area, each issue with its plain summary,
and the stack's next release opens at the same moment. In: the cut and its confirmation, pushing
single issues to the next release before confirming, the grouped view with its counts, filters and
search, an owner per area, what an issue with no area or audience looks like at the cut, and what
happens to an area too large for one tester's session (today's packs hold at most nine tickets and
split a larger area by flow). Out: recording verdicts and closing (F10); the dependency warning (F9);
what to check and the run prompt (F11). Builds on §3's Release, Stack, Area and Issue, and on D7, D9
and D22. F1 (plan 034): cutting costs `release:cut`, Manager only; editing a release is any
Member's. F3 (plan 036): `OPEN`, `CUT`, `CLOSED`, `cut_at` and one open release per stack exist; the cut sets `CUT`, opens the next release with `NextVersion` (`backend/src/Tcms.Tracker/Releases/NextVersion.cs`) and moves issues that only target the release to it; version and target date freeze at the cut; F3 removed hand-made create, delete and publish. F4 (plan 037): the cut button belongs in the head of a stack's group in the board's In release column; issues of a cut release leave the board; done work in no release shows there under "No release" for 14 days. F5 (plan 038, D34): a merged issue can wait outside the release, in whatever status it had, with `issue.merge_waiting` saying why (`NEEDS_STACK`, `NEEDS_SECOND_PERSON`, `MOVE_NOT_ALLOWED`); the cut confirmation names the stack's waiting issues and those with no stack, or a cut leaves merged work out unseen. F7 (plan 040, D42–D43): an issue has at most one `area`, one `audience` and a `summary`, from flat per-project lists; `suggested` names the values no person confirmed and `proposedArea` a name waiting on a Manager, so the cut confirmation shows both; sorting changes nothing on an issue in a cut or closed release; F7 added no board or backlog filter by area or audience. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

**As built (2026-12-20):** spec `docs/specs/2026-12-20-cut-a-release-design.md`, plan
`docs/plans/041-cut-a-release.md`. Decisions D45–D47; §3's Release and Migrations lines corrected and a
Release area line added. No direction question was asked; the spec lists the calls for review, the split
of a large area first (D45, which answers assumption 15). Its plan waits for plans 036, 037, 038 and 040.

### F9 — Issues that ship together

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F8 (the cut that warns).
**Brief:** A Member says that an issue needs an issue of another stack, such as a frontend task that
cannot work until its backend task is on the environment; the board and the issue show the link, a
cut warns when one would go to testers without the other and offers to cut both stacks' releases, and
the same holds when a release is closed. In: the link and who may set it, an assistant setting it,
the warning and the joint cut, what "at least as far along" means between two releases. Out: links
between issues of the same stack; the Blocked mark (F4). Builds on §3's Issue dependency
and Release, and on D11. F4 (plan 037, D32): the card already carries the Blocked mark; the dependency mark sits beside it. F8 (plan 041, D46): the cut is `cutRelease` behind its preview (`getCutPreview`) and one cut page that names what goes and what needs a look; the warning and the joint cut belong there, and since a cut is not undone they come before it. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

**As built (2026-12-20):** spec `docs/specs/2026-12-20-issues-that-ship-together-design.md`, plan
`docs/plans/042-issues-that-ship-together.md`. Decisions D48–D50; §3's Issue dependency and Migrations
lines corrected. No direction question was asked; the spec lists the calls for review, the one-way
direction of the link first. Its plan waits for plan 041.

### F10 — Test and close a cut release

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F8 (a cut release to test); F2 (media as a verdict's evidence).
**Brief:** A tester works through a cut release on stage and records pass or fail on each issue with a
note and evidence; an area is To do, In test or Tested (its owner is F8's); a failed issue goes back to
In progress and stays in this release until its fix is merged and it passes. When testing is done the
release is marked as in production, one smoke test is recorded, and the release is closed. In:
verdicts and who gave them, whether a screen was checked or the API only, an issue left untested and
why, clearing a verdict, must-test issues and what stops a release from closing, the counts and
filters by person, area state and result, copying the passed and the failed issues' keys, the
production mark, the smoke test, closing. Out: what to check and the run prompt (F11); a verdict
filled in by an assistant's run (F16); what a run found (F17); case results beside a verdict (F12);
deploying anything. Builds on §3's Verdict, Release and Attachment, and on D7, D9 and D22. F2
(plan 035) gives evidence its mechanism: a verdict is one more owner of the file record, filled by
paste, drop or pick through F2's draft-and-claim path and shown by its Markdown renderer, with the
100 MB limit and the disk floor already in force (D18). F3 (plan 036): `CLOSED` and `closed_at` exist; an issue in a cut or closed release cannot change its stack or release (`422 release-frozen`), and F10 decides what a failed issue may change. F4 (plan 037, D31): moving a failed issue to the `WORKING`-role status keeps it in its cut release (only an open release lets go), and it returns to Done in the same release. F5 (plan 038): a fix's merged pull request does that return by itself; review-to-close can hold it, marked (D34). F8 (plan 041, D45–D46): the cut release's page and `getReleaseContents` are the tester's view; a release area (`release_area`: release, area, part) holds the owner, so the To do, In test or Tested state goes on it, per part where an area is split; what takes a verdict is an issue for testing (a story with its tasks listed under it is one); a cut release's issue cannot be deleted and a cut is not undone. F9 (plan 042, D48–D49): an issue can need one of another stack (`issue_dependency`), and `getReleaseContents` carries each need with where the needed issue stands. F10 warns, by the same `NeedCheck` rule, at the production mark and at closing when a needed issue is not at least as far along: the same acknowledgment as the cut, an offer to take both releases when the other is ready, an in-production stage between `CUT` and `CLOSED`, and a needed issue that failed counts as behind. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

**As built (2026-12-20):** spec `docs/specs/2026-12-20-test-and-close-a-release-design.md`, plan
`docs/plans/043-test-and-close-a-release.md`. Decisions D51–D53; §3's Release, Release area, Verdict
and Migrations lines corrected. No direction question was asked; the spec lists the calls for review,
carrying failed issues over at closing first. Its plan waits for plans 036–042.

### F11 — What to check and a run prompt for each area at the cut

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F10 (the tester's view the conditions appear in); F6 (AI jobs).
**Brief:** When a release is cut, each of its areas gets a pack: a written sheet of what to check and
how, drawn from its issues' descriptions, acceptance criteria, comments and linked specifications
and from the area's runbook of earlier releases, and the prompt a tester copies into their own
assistant to test the area. The sheet says, per issue, how it was, how it is now, an example and
where to see it, and lists what nothing written decides. In: when the drafting runs and on whose key,
what a tester sees while it waits, editing and regenerating the sheet, the prompt and what it carries
(the release, the area, its issues, where to report back), the prompt built with no AI connected,
where the procedure the prompt follows lives (today a skill in the tester's own repository), an area
with nothing to run that is closed by evidence (tests, tooling), and what changes in a pack when a
fix rejoins the cut release. Out: storing and running the runbook (F16); what a run found (F17);
turning conditions into test cases (F12); reading the code that ships, which stays with the tester's
assistant. Builds on §3's Pack, AI job, Release and Area, and on D2 and D22. The sheet is Markdown,
shown by F2's renderer (plan 035, D18). F6 (plan 039): drafting is an AI job kind in `Tcms.Assist` (D37: a Member's reach, deletes nothing); unattended runs on the server agent, anything else waits for a Member to run it on their key; a waiting job carries its reason. A tester's assistant connects by address through the gateway or by stdio with a token (D38). F7 (plan 040, D42): an area is a value of the project's flat Area list, an issue has at most one and may have none, and it carries a plain `summary`. F7 set the pattern for an AI job that writes: instructions in a file embedded in `Tcms.Assist`, one MCP tool it writes through under rules the API enforces, and an evaluation under `backend/evals/`. F8 (plan 041, D45): what a tester takes is a release area or one part of a split one, so a pack and its prompt are per part; `getReleaseContents` (`tcms_read_release`) gives the issues, their summaries and the owners; a corrected area moves an issue to that area after the cut (D46). F9 (plan 042, D48): `getReleaseContents` carries each issue's needs with where the needed one stands, so a pack says what must be on stage before an issue can be tested. F10 (plan 043, D51–D52): a release area or part is To do, In test or Tested, derived from its verdicts and a Start testing mark (`setReleaseArea` `started`, which also takes an unowned area); each issue of `getReleaseContents` carries `testState`, `mustTest` and its latest verdict, so a fix that rejoins reads Ready to re-test (`RETEST`); verdicts are recorded in the web app by a person, never by a token. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.
**As built (2026-12-20):** spec `docs/specs/2026-12-20-area-packs-design.md`, plan `docs/plans/044-area-packs.md`

### F16 — Runbooks run by an assistant and reported back

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F11 (the pack and the prompt a run starts from); F10 (the verdicts and evidence a run fills in).
**Brief:** A tester takes an area of a cut release, pastes its prompt into their own assistant and
says go; the assistant writes the area's runbook, or extends the one kept from earlier releases, runs
it on the test environment and reports back, and the release then shows, per issue, what was run, the
result, the evidence and the verdict it reached. In: the runbook kept per area and extended at each
cut, taking an area (its owner, In test, Tested), the run record and what it holds (who ran it, the
build, each test's result, what was assumed and what the tester confirmed), evidence filed per issue,
which verdicts a run records itself and which wait for the tester's own check (today a must-test
issue with a screen waits), the trace from each issue's acceptance criteria to the tests that carry
them, the tools an assistant reports with over MCP and the command line, how a runbook's cases and a
run record relate to the test cases and runs that exist, and a second run of the same area. Out: the
product running a runbook or reaching a test environment itself (refused, D22); the pack and its
prompt (F11); what a run found (F17); turning a runbook into automated tests. Builds on §3's Runbook,
Run record, Pack, Verdict, Attachment and Area, and on D3, D13, D22 and D23. F6 (plan 039, D37–D38): an assistant connects by address through the gateway, for one project, or by stdio with a token; it has a Member's reach and through the gateway it is refused every delete, so a runbook is extended by editing, never by removing and re-creating. F7 (plan 040, D42): an area is a value of the project's flat Area list; renaming keeps its id and retiring hides it, so a runbook binds to the id. F8 (plan 041, D45): a large area is split into parts, each with an owner (`set-area` and `move-part` on `tcms_write_release`); the runbook stays per area (D23), so a run may cover one part of it. F10 (plan 043, D52): a verdict is a row of `release_check`, added and never edited, with `result` passed, failed or not tested and `checked` screen or API only; its files are attachments of the owner `RELEASE_CHECK`. Today `recordTestVerdict` refuses every API token (`403 person-required`): this feature adds the run a verdict names and decides which an assistant records itself. Must-test is `issue.must_test`; taking an area is `setReleaseArea` with `ownerId` and `started`, which a token may call. F11 (plan 044, D54–D56): a pack is one `release_pack_entry` per issue, the area's tester note and a prompt built from data by `getPackPrompt`; the procedure the prompt follows is `stack.test_procedure` or a built-in default whose report step hands results to the tester, which this feature rewrites; assistants read and write sheets with `tcms_read_pack` and `tcms_write_pack`; the runbook of earlier releases is left to this feature to add to the writing job's material (`Releases/Packs/PackMaterialReader.cs`); an entry's Check lines are what a runbook's tests trace to; `checked` also takes `EVIDENCE`, and an entry marked evidence only has nothing to run. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

**As built (2026-12-20):** spec `docs/specs/2026-12-20-runbooks-and-runs-design.md`, plan
`docs/plans/045-runbooks-and-runs.md`. Decisions D58–D61; §3's Verdict, Runbook, Run record and Migrations
lines corrected. One direction question was asked (which results a run records itself, D58); the spec
lists the other calls for review, the outcome and recording rules most of all.

### F17 — Findings verified before they are logged

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F16 (the run record and evidence a finding comes from).
**Brief:** What a run found (a failed test, a known problem that showed, something that works
wrong) is listed in the cut release as a full report: steps, what was expected and what decides it,
what happened, the environment, the build, the account and the evidence; anyone on the project checks
one themselves and marks it verified. A verified bug becomes a new bug linked to the issue whose test
found it, or a fail verdict on that issue when it is itself a bug that still fails; a question, where
nothing written decides what was expected, is ruled a bug or closed as not a bug. In: the findings
list of a release and the findings under each issue, an owner, a status and notes on a finding, what
makes a report complete, verifying and who did, logging and the link it creates, which stack the fix
lies on, questions and rulings, and an open issue that already describes the same defect. Out: filing
a bug by hand (built); sending a bug to an outside tracker (the connections that exist); a finding
from outside a release's run. Builds on §3's Finding, Run record, Issue, Verdict and Attachment, and
on D9 and D24. F9 (plan 042): D11's link is `issue_dependency` (one issue needs another of another stack); the bug-to-issue link of D24 is a separate thing and does not reuse it. F10 (plan 043, D51–D52): failing an issue is `recordTestVerdict` by a signed-in person, with a required note and `checked`; it moves a done issue to Working, and at closing a still-failed issue moves to the stack's next release, so a finding stays with the closed release it was seen in. F11 (plan 044, D54–D55): a sheet entry names what decides each condition and lists apart the open questions with the assumption to test against (`release_pack_entry.questions`), which a question finding may come from; `checked` also takes `EVIDENCE`. F16 (plan 045, D58–D60): a run is `runbook_run` for one part of an area, with each test's result (passed, failed, not run; what was seen; files of the attachment owner `RUN_RESULT`), each issue's outcome and why it waits (`runbook_run_issue`), deviations, what was left on the environment, an environment name and a build; it keeps no address, account or credential, so a finding's account is this feature's to ask for. An assistant reports with `tcms_write_runbook_run`, and the prompt's last step, which drafts bugs for the tester to read and logs nothing, is this feature's to rewrite. A failed outcome waits until a person records a verdict (`recordTestVerdict` with `runId`). A runbook's notes hold its known problems. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

### F12 — Test cases mapped to issues by area

**Epic:** E5 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F7 (the shared Area list); F10 (the verdict a case result sits beside).
**Brief:** For an issue, the existing test cases of its area are suggested and a new case is proposed
where none fits; a person accepts, edits or rejects each, and an accepted case is linked to the issue.
In a cut release an issue's linked cases and their latest results are shown beside its verdict and can
fill it in. Test cases stay optional: an issue with none is tested by its verdict alone. In: the
suggestion and the proposal, accepting them, the results beside a verdict, running the linked cases
from the release. Out: authoring cases by hand (built); a test run generated for a whole release.
Builds on §3's Area, Verdict and AI job, and on the case proposals and issue-to-case links that
exist; on D10. F6 (plan 039): a suggestion is an AI job kind in `Tcms.Assist`, run with a Member's reach and deleting nothing (D37). F7 (plan 040, D42): Area is the classification dimension `area`, flat; a case may have several areas (`case_classification`) and an issue has at most one (`issue.area_id`). F10 (plan 043, D52): a verdict is a person's row in `release_check`, recorded from the release page's drawer with a result and `checked` screen or API only; a linked case's result may prefill the drawer and never records by itself. F16 (plan 045, D58, D60): a verdict may also be recorded by an assistant's run (`release_check.run_id`, `by_run`); runbook tests are not test cases, and a runbook test may name the cases it carries out (`case_keys`). F11 (plan 044, D54–D55): what to check for an issue of a cut release is its sheet entry, Markdown in `release_pack_entry` whose Check lines are the conditions a proposed case can start from; `checked` also takes `EVIDENCE`. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

### F13 — Story refinement proposals

**Epic:** E3 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F4 (the refinement board); F6 (AI jobs).
**Brief:** On the refinement board a Member asks for a proposal on a rough story or epic and gets
acceptance criteria and a breakdown into tasks, one stack each, to accept, edit or reject; an
assistant can file the same proposal over MCP. Nothing proposed lands unreviewed. In: asking, the
proposal and its review, what accepting creates, proposals several sessions apart on the same story.
Out: writing the story's code; test-case proposals (F12). Builds on §3's Issue, Stack and AI job, and
on D2. F4 (plan 037, D31): the refinement board has kind `REFINEMENT` and lists epics and stories (`needs_refinement` types); they start in New and are ready in the `TO_DO`-role status. F6 (plan 039): asking is an AI job kind in `Tcms.Assist` that is not unattended, so it runs on a Member's key from the AI work list, or it is a turn of the in-app assistant; either deletes nothing (D37). F7 (plan 040, D43): issues a proposal creates are sorted like any other, and what an assistant sets stays suggested. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

### F14 — What happened and what needs you

**Epic:** E6 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F10 (failed verdicts that wait on a person); F13 (proposals that wait on a person); F17 (findings that wait to be verified).
**Brief:** Opening the product shows, in plain language, what agents and people finished, what is in
progress, and what waits on the reader: failed verdicts, proposals to review, findings to verify, a
run's assumptions to confirm, AI work with no key to run on, questions left unanswered. It also shows what share of issue changes AI made, per project and
over time. In: the home feed and what counts as "needs you", the plain-language digest and on whose
key it is written, the agent-share figure and its baseline. Out: notifications by email or webhook
(built); the audit trail (built). Builds on §3's AI job, Issue, Verdict, Run record, Finding and
Release, and on D2, D14 and D24; Q2's target is named from this feature's baseline. F1 (plan 034)
made a project's audit trail Manager-only (`project:audit`), so the feed shows Members what was done
without opening it. F4 (plan 037, D32): a blocked issue carries a reason and may wait on the reader. F5 (plan 038, D34): a merged issue marked `merge_waiting` waits on a person too, and a move a pull request made has no person as its actor, so the feed says the pull request did it. F6 (plan 039): AI work and why it waits are on the AI work page and in `listAiJobs` (`WAITING` with a reason); a change an AI made is told apart by the `purpose` of its audit row's token (D37), which the agent-share figure can count. F7 (plan 040, D43): proposed areas wait on a Manager (`listAreaProposals`), and a value no person confirmed is listed in `Issue.suggested`. F8 (plan 041): a release area has an owner or none (`release_area.owner_id`), so an unowned one in a cut release can wait on a person, and an owned one is that person's to do. F10 (plan 043, D52): an issue reading `FAILED` waits on its developer and `RETEST` on a tester; a must-test issue not passed, or a smoke test missing on a release in production (`release.production_at`), stops a close and waits on a person. F11 (plan 044, D54): sheets waiting for a key are `pack.write` jobs in `listAiJobs` whose subject is the release. F16 (plan 045, D58): an issue whose newest finished run left it waiting waits on a tester (`runbook_run_issue.waiting` with no newer verdict; `ReleaseContents.waitingCount`), a run's assumption with no `confirmed_at` waits on a person, and a running run is `ReleaseArea.running`. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

### F15 — Operations modules a company can switch off

**Epic:** E7 · **Command:** `/product:plan-feature`
**Deliverable:** an approved spec in `docs/specs/` and its implementation plan in `docs/plans/`, no question left open, both committed.
**Depends on:** F1 (the company roles the switch sits behind).
**Brief:** A Company Admin switches Time, Staffing, Clients and Billing on or off for the company; with
one off, nobody in that company sees an entry, a panel or a field for it, nothing is deleted, and
switching it back on shows everything again. In: the four switches and their defaults for a new
company, every place each module shows itself, what the command line and the MCP tools answer for a
module that is off. Out: changing what the four modules do; the Account Manager and Finance roles
(kept as built). Builds on §3's Auth and on D12. F1 (plan 034) kept `time:log` (Members) and
`time:approve` (Manager: time and staffing on a project) as keys of their own, so the switch can hide them. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

## Close-out — every feature

The session that `/product:plan-feature` runs for one feature does this before it stops, in this file.
Another feature session may be running beside you: re-read this file immediately before these edits,
and touch only your feature's task block and prompt block, the briefs and prompt blocks of later
features, `## Decisions`, §3 lines a decision changes, the `## Open questions` rows that block your
feature, `**Status:**`, the prompt table and the line above the blocks.

**When the implementation plan is written and committed.** It is written only when no question about
your feature is open: every row of `## Open questions` naming it under `Blocks` was put to the user and
answered, and the plan's own `## Open questions` is empty. A question the user cannot answer now puts
the feature on hold instead.

1. **As built** — append `**As built (YYYY-MM-DD):** spec <path>, plan <path>` to your feature's task
   block. Add any decision the spec made that changes §3, and append each one to `## Decisions` as a
   dated `D<n>`, correcting the §3 line it changes and citing the `D<n>`. Move each `## Open questions`
   row the interview answered to `## Answered questions` as `**O<n> — <question>: <answer>.**`, dated.
   Never edit an earlier note.
2. **Later features** — rewrite, in place, the brief and the prompt block of every later feature whose
   assumptions your spec changed. If the interview split your feature, give the second half the next
   free `F` id, its own task block, its rows in §5 and in the prompt table, and its own prompt block,
   each placed where the feature is to be built in the order of implementation.
3. **Status** — rewrite the header `**Status:**` line: the features specced and planned, the features
   on hold, the next feature to run. Set your row's `State` to `specced (plan <NNN>)`.
4. **Commit, then delete your prompt** — commit these edits with the spec and the plan, on the current
   branch, by path. Then delete your feature's prompt block and update the line above the blocks, in a
   follow-up commit `docs: delete F<n>'s prompt (<system plan>)`. If that leaves no block, rewrite
   `**Status:**` one last time and `git mv` this file into `docs/plans/implemented/`, same name, in the
   same commit, adding its row to that folder's README where there is one. When a queue says other
   tasks of this plan are running beside you, do not commit at all: make the deletion your last edit,
   and the queue commits everything together.

**When the user puts the feature on hold:**

1. **Draft** — write the answers so far into the spec draft in `docs/specs/`, with `**Status:** on hold`
   and the open question that stopped it.
2. **On hold** — append `**On hold (YYYY-MM-DD):** <reason> — spec draft <path>` to your feature's task
   block, set your row's `State` to `on hold`, and rewrite `**Status:**`. A question still open goes
   into `## Open questions` with your feature under `Blocks` and its owner.
3. **Keep the prompt** — leave the prompt block as it is, and commit the draft and these edits
   together. Running the prompt again resumes from the draft. When a queue runs this session, end
   with the line `PLAN_QUEUE: BLOCKED F<n> on hold: <reason>`, so the queue stops at your block
   instead of marking it done.

## Prompts — one per feature

Plan Queue runs one block at a time, top to bottom: the order of implementation. A block pasted into a
fresh session runs the same way. F17 is next; no feature waits on an open question. F16 and F17 were
added on 2026-12-16 and run after F11. Every interview plans for the .NET backend (D25): a session
that finds itself writing a Gradle command, a Java path or a `be-java` task has read a stale line and
stops to correct it. ~~Every interview asks every round and settles nothing itself~~ → superseded
2026-12-20 (user): most of this plan is standard practice to structure, not reinvent; a session decides
what a senior PM or release engineer would answer the same way and asks only the real product calls.

| # | Feature | Epic | Depends on | Refined beside | State |
|---|---|---|---|---|---|
| F1 | Two project roles | E1 | none | — | specced (plan 034) |
| F2 | Media on issues and comments | E2 | F1 | F3, F4, F5, F6, F15 | specced (plan 035) |
| F3 | Stacks, each with one open release | E5 | F1 | F2, F6, F15 | specced (plan 036) |
| F4 | The three-column board | E4 | F3 | F2, F6, F15 | specced (plan 037) |
| F5 | Cards follow pull requests | E4 | F4 | F2, F6, F15 | specced (plan 038) |
| F6 | Connect AI | E3 | F1 | F2, F3, F4, F5, F15 | specced (plan 039) |
| F7 | Area, audience and stack sorted automatically | E3 | F6, F3 | F15 | specced (plan 040) |
| F8 | Cut a release | E5 | F4, F7 | F15 | specced (plan 041) |
| F9 | Issues that ship together | E5 | F8 | F15 | specced (plan 042) |
| F10 | Test and close a cut release | E5 | F8, F2 | F15 | specced (plan 043) |
| F11 | What to check and a run prompt for each area at the cut | E5 | F10, F6 | F15 | specced (plan 044) |
| F16 | Runbooks run by an assistant and reported back | E5 | F11, F10 | F15 | specced (plan 045) |
| F17 | Findings verified before they are logged | E5 | F16 | F15 | live |
| F12 | Test cases mapped to issues by area | E5 | F7, F10 | F15 | live |
| F13 | Story refinement proposals | E3 | F4, F6 | F15 | live |
| F14 | What happened and what needs you | E6 | F10, F13, F17 | F15 | live |
| F15 | Operations modules a company can switch off | E7 | F1 | F2–F14, F16, F17 | live |

F1 (plan 034), F2 (plan 035), F3 (plan 036), F4 (plan 037), F5 (plan 038), F6 (plan 039), F7 (plan 040), F8 (plan 041), F9 (plan 042), F10 (plan 043), F11 (plan 044) and F16 (plan 045) are specced and their prompts are deleted.

---

### F17 — Findings verified before they are logged

````
Depends on: F16
Skill: /product:plan-feature F17 of docs/plans/024-ai-first-workspace-system.md — Findings verified before they are logged

Run the `product:plan-feature` skill for F17 of this system plan: load it with the Skill tool and follow
it in SYSTEM mode. Structure the brief; do not reinvent what common practice settles. Decide those calls
yourself, flexibly, list them in the spec for review. Ask only difficult calls you cannot reasonably make
(never "a default, or configurable?": seed a default that can be changed).

What a run found (a failed test, a known problem that showed, something that works
wrong) is listed in the cut release as a full report: steps, what was expected and what decides it,
what happened, the environment, the build, the account and the evidence; anyone on the project checks
one themselves and marks it verified. A verified bug becomes a new bug linked to the issue whose test
found it, or a fail verdict on that issue when it is itself a bug that still fails; a question, where
nothing written decides what was expected, is ruled a bug or closed as not a bug. In: the findings
list of a release and the findings under each issue, an owner, a status and notes on a finding, what
makes a report complete, verifying and who did, logging and the link it creates, which stack the fix
lies on, questions and rulings, and an open issue that already describes the same defect. Out: filing
a bug by hand (built); sending a bug to an outside tracker (the connections that exist); a finding
from outside a release's run. Builds on §3's Finding, Run record, Issue, Verdict and Attachment, and
on D9 and D24. F9 (plan 042): D11's link is `issue_dependency` (one issue needs another of another stack); the bug-to-issue link of D24 is a separate thing and does not reuse it. F10 (plan 043, D51–D52): failing an issue is `recordTestVerdict` by a signed-in person, with a required note and `checked`; it moves a done issue to Working, and at closing a still-failed issue moves to the stack's next release, so a finding stays with the closed release it was seen in. F11 (plan 044, D54–D55): a sheet entry names what decides each condition and lists apart the open questions with the assumption to test against (`release_pack_entry.questions`), which a question finding may come from; `checked` also takes `EVIDENCE`. F16 (plan 045, D58–D60): a run is `runbook_run` for one part of an area, with each test's result (passed, failed, not run; what was seen; files of the attachment owner `RUN_RESULT`), each issue's outcome and why it waits (`runbook_run_issue`), deviations, what was left on the environment, an environment name and a build; it keeps no address, account or credential, so a finding's account is this feature's to ask for. An assistant reports with `tcms_write_runbook_run`, and the prompt's last step, which drafts bugs for the tester to read and logs nothing, is this feature's to rewrite. A failed outcome waits until a person records a verdict (`recordTestVerdict` with `runId`). A runbook's notes hold its known problems. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

Read the system plan's §2, §3, §5, D1–D27, the open questions that block F17 and task F17 first. Close
out per its "Close-out — every feature" when the plan is written, or when the user puts F17 on hold.
````

### F12 — Test cases mapped to issues by area

````
Depends on: F17
Skill: /product:plan-feature F12 of docs/plans/024-ai-first-workspace-system.md — Test cases mapped to issues by area

Run the `product:plan-feature` skill for F12 of this system plan: load it with the Skill tool and follow
it in SYSTEM mode. Structure the brief; do not reinvent what common practice settles. Decide those calls
yourself, flexibly, list them in the spec for review. Ask only difficult calls you cannot reasonably make
(never "a default, or configurable?": seed a default that can be changed).

For an issue, the existing test cases of its area are suggested and a new case is proposed
where none fits; a person accepts, edits or rejects each, and an accepted case is linked to the issue.
In a cut release an issue's linked cases and their latest results are shown beside its verdict and can
fill it in. Test cases stay optional: an issue with none is tested by its verdict alone. In: the
suggestion and the proposal, accepting them, the results beside a verdict, running the linked cases
from the release. Out: authoring cases by hand (built); a test run generated for a whole release.
Builds on §3's Area, Verdict and AI job, and on the case proposals and issue-to-case links that
exist; on D10. F6 (plan 039): a suggestion is an AI job kind in `Tcms.Assist`, run with a Member's reach and deleting nothing (D37). F7 (plan 040, D42): Area is the classification dimension `area`, flat; a case may have several areas (`case_classification`) and an issue has at most one (`issue.area_id`). F10 (plan 043, D52): a verdict is a person's row in `release_check`, recorded from the release page's drawer with a result and `checked` screen or API only; a linked case's result may prefill the drawer and never records by itself. F16 (plan 045, D58, D60): a verdict may also be recorded by an assistant's run (`release_check.run_id`, `by_run`); runbook tests are not test cases, and a runbook test may name the cases it carries out (`case_keys`). F11 (plan 044, D54–D55): what to check for an issue of a cut release is its sheet entry, Markdown in `release_pack_entry` whose Check lines are the conditions a proposed case can start from; `checked` also takes `EVIDENCE`. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

Read the system plan's §2, §3, §5, D1–D27, the open questions that block F12 and task F12 first. Close
out per its "Close-out — every feature" when the plan is written, or when the user puts F12 on hold.
````

### F13 — Story refinement proposals

````
Depends on: F12
Skill: /product:plan-feature F13 of docs/plans/024-ai-first-workspace-system.md — Story refinement proposals

Run the `product:plan-feature` skill for F13 of this system plan: load it with the Skill tool and follow
it in SYSTEM mode. Structure the brief; do not reinvent what common practice settles. Decide those calls
yourself, flexibly, list them in the spec for review. Ask only difficult calls you cannot reasonably make
(never "a default, or configurable?": seed a default that can be changed).

On the refinement board a Member asks for a proposal on a rough story or epic and gets
acceptance criteria and a breakdown into tasks, one stack each, to accept, edit or reject; an
assistant can file the same proposal over MCP. Nothing proposed lands unreviewed. In: asking, the
proposal and its review, what accepting creates, proposals several sessions apart on the same story.
Out: writing the story's code; test-case proposals (F12). Builds on §3's Issue, Stack and AI job, and
on D2. F4 (plan 037, D31): the refinement board has kind `REFINEMENT` and lists epics and stories (`needs_refinement` types); they start in New and are ready in the `TO_DO`-role status. F6 (plan 039): asking is an AI job kind in `Tcms.Assist` that is not unattended, so it runs on a Member's key from the AI work list, or it is a turn of the in-app assistant; either deletes nothing (D37). F7 (plan 040, D43): issues a proposal creates are sorted like any other, and what an assistant sets stays suggested. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

Read the system plan's §2, §3, §5, D1–D27, the open questions that block F13 and task F13 first. Close
out per its "Close-out — every feature" when the plan is written, or when the user puts F13 on hold.
````

### F14 — What happened and what needs you

````
Depends on: F13
Skill: /product:plan-feature F14 of docs/plans/024-ai-first-workspace-system.md — What happened and what needs you

Run the `product:plan-feature` skill for F14 of this system plan: load it with the Skill tool and follow
it in SYSTEM mode. Structure the brief; do not reinvent what common practice settles. Decide those calls
yourself, flexibly, list them in the spec for review. Ask only difficult calls you cannot reasonably make
(never "a default, or configurable?": seed a default that can be changed).

Opening the product shows, in plain language, what agents and people finished, what is in
progress, and what waits on the reader: failed verdicts, proposals to review, findings to verify, a
run's assumptions to confirm, AI work with no key to run on, questions left unanswered. It also shows what share of issue changes AI made, per project and
over time. In: the home feed and what counts as "needs you", the plain-language digest and on whose
key it is written, the agent-share figure and its baseline. Out: notifications by email or webhook
(built); the audit trail (built). Builds on §3's AI job, Issue, Verdict, Run record, Finding and
Release, and on D2, D14 and D24; Q2's target is named from this feature's baseline. F1 (plan 034)
made a project's audit trail Manager-only (`project:audit`), so the feed shows Members what was done
without opening it. F4 (plan 037, D32): a blocked issue carries a reason and may wait on the reader. F5 (plan 038, D34): a merged issue marked `merge_waiting` waits on a person too, and a move a pull request made has no person as its actor, so the feed says the pull request did it. F6 (plan 039): AI work and why it waits are on the AI work page and in `listAiJobs` (`WAITING` with a reason); a change an AI made is told apart by the `purpose` of its audit row's token (D37), which the agent-share figure can count. F7 (plan 040, D43): proposed areas wait on a Manager (`listAreaProposals`), and a value no person confirmed is listed in `Issue.suggested`. F8 (plan 041): a release area has an owner or none (`release_area.owner_id`), so an unowned one in a cut release can wait on a person, and an owned one is that person's to do. F10 (plan 043, D52): an issue reading `FAILED` waits on its developer and `RETEST` on a tester; a must-test issue not passed, or a smoke test missing on a release in production (`release.production_at`), stops a close and waits on a person. F11 (plan 044, D54): sheets waiting for a key are `pack.write` jobs in `listAiJobs` whose subject is the release. F16 (plan 045, D58): an issue whose newest finished run left it waiting waits on a tester (`runbook_run_issue.waiting` with no newer verdict; `ReleaseContents.waitingCount`), a run's assumption with no `confirmed_at` waits on a person, and a running run is `ReleaseArea.running`. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

Read the system plan's §2, §3, §5, D1–D27, the open questions that block F14 and task F14 first. Close
out per its "Close-out — every feature" when the plan is written, or when the user puts F14 on hold.
````

### F15 — Operations modules a company can switch off

````
Depends on: F14
Skill: /product:plan-feature F15 of docs/plans/024-ai-first-workspace-system.md — Operations modules a company can switch off

Run the `product:plan-feature` skill for F15 of this system plan: load it with the Skill tool and follow
it in SYSTEM mode. Structure the brief; do not reinvent what common practice settles. Decide those calls
yourself, flexibly, list them in the spec for review. Ask only difficult calls you cannot reasonably make
(never "a default, or configurable?": seed a default that can be changed).

A Company Admin switches Time, Staffing, Clients and Billing on or off for the company; with
one off, nobody in that company sees an entry, a panel or a field for it, nothing is deleted, and
switching it back on shows everything again. In: the four switches and their defaults for a new
company, every place each module shows itself, what the command line and the MCP tools answer for a
module that is off. Out: changing what the four modules do; the Account Manager and Finance roles
(kept as built). Builds on §3's Auth and on D12. F1 (plan 034) kept `time:log` (Members) and
`time:approve` (Manager: time and staffing on a project) as keys of their own, so the switch can hide them. Its plan is written for the .NET backend (§3, D25): `be-dotnet` and `qa-api-dotnet` tasks over
`backend/src/Tcms.<Module>/` and `backend/tests/`, and nothing in Java.

Read the system plan's §2, §3, §5, D1–D27, the open questions that block F15 and task F15 first. Close
out per its "Close-out — every feature" when the plan is written, or when the user puts F15 on hold.
````
