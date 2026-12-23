# TCMS — Feature Inventory

A self-hosted test case management system serving **multiple client companies from one instance**.
It manages the test *artefacts* — cases, suites, plans, runs, results, documentation — and ingests
results from your CI. It is not a test runner and not a defect tracker; it links out to both.

Written for a reader deciding what the product does. Implementation detail is confined to
[Platform and Architecture](#platform-and-architecture) at the end.

*Implemented sections verified against the code on 2026-08-18; what they say about project roles, people,
CI credentials and assistants was re-checked on 2026-12-20.*

---

## Signing In

- Sign in with an email and password
- Repeated wrong passwords lock that account for a while (five tries in fifteen minutes lock it for
  fifteen, doubling each time up to a day), and too many failures across the whole instance slow
  every sign-in down — the refusal says how long to wait, and never whether the account exists
- Invitation links and the other sign-in steps are rate-limited, so links cannot be guessed at speed
- Join a company by redeeming an emailed invitation link, setting your password as you accept
- Sign in through your organisation's identity provider (OpenID Connect), with the right provider
  chosen automatically from your email domain
- Sign in against a corporate LDAP directory, with repeated failed attempts throttled
- Sign in with a GitHub, GitLab or Google account, and link or unlink those accounts later from
  your own security page
- Company Admins configure which providers their company accepts
- Sessions survive a token expiring mid-action — the request retries transparently rather than
  bouncing you to the login screen
- Signing out in one browser tab signs out the others

## Who Can Do What

- **Two project roles.** A **Member** does the project's work: test cases, suites, plans, runs and
  results, documents, issues, the backlog, editing an open release, reports and logging their own time,
  approvals and deletions included. A **Manager** does all of that and also changes the project's
  settings, stacks, board columns and workflow, manages its people and CI credentials, approves time
  and staffing, and reads the project audit trail. ~~Marks releases released~~ → superseded 2026-12-20
  (plan 036): nobody marks a release released; ~~a release is cut and closed by features not built yet~~ → a
  Manager cuts it (2026-12-22, plan 041, see *Cutting a release*), ~~and closing one is not built~~ → and a Member records
  its test results, marks it as in production and closes it (2026-12-22, plan 043, see *Testing and closing a release*). ~~Viewer, Test Engineer,
  Test Lead and Project Manager~~ → superseded 2026-12-20
- **Company roles** are Company Admin (everything a Manager can, on every project), Account Manager
  and Finance (no project access from either). The instance has Instance Admin
- **Member on every project**: a Company Admin makes a person or a team a Member of every project,
  present and future. It cannot be removed from a single project, and Manager is never given this way
  or to a team
- A person or team holds one role per project. **A project always keeps at least one Manager**:
  removing or demoting the only one is refused, for Company Admins too. Removing that person from the
  company is still allowed, and the project's People screen then says it has no Manager
- Roles are fixed and cannot be edited or cloned
- ~~89 distinct permissions~~ → 41, granted per project, per company or instance-wide; eleven of them
  are a project's
- With review switched on for a kind of work, whoever submitted something cannot approve it, by
  default. Review is off by default, and then nothing refuses approving your own work
- Controls you lack permission for are mostly **greyed out with who to ask**; on the People screen
  they are absent for a Member

## Home

Built 2026-12-23 (plan 049). The product opens on **Home**; the projects list moved to `/projects`.

- **Needs you**: what waits on the reader (**Yours**) and what waits on no one person (**Open to anyone**), oldest
  first, across the projects they can open: failed and re-testable issues, run results and assumptions, findings,
  parts with no tester, releases that cannot close, blocked and merge-waiting issues, proposed areas, refinement,
  test cases, reviews, and AI work waiting or failed. Each row opens the screen that resolves it; nothing is dismissed.
- **In progress** and **Done**: issues being worked and in review, releases being tested with their counts, runbook
  runs and AI work; then what was finished today, in 7 or in 30 days, and by whom (a person, their assistant, the
  server agent, a pull request or CI), marked **with AI** where AI ever changed the issue.
- **Digest**: a short AI-written account of one project, shown for 7 days. A server agent writes one a day where the
  project changed (**Daily digest**, a Manager's switch, on by default; 04:00 UTC, `Tcms__Assist__DigestHourUtc`);
  **Summarise** writes one on the reader's own key. Only the product's own AI can write it.
- **AI share**: changes to issues made by the server agent, the in-app assistant and Agent-role tokens, over all
  changes, for 30 days and 12 weeks, with each project's baseline (its first 30 days). No figure per person.
- **Assistants and the command line**: `tcms_read_home` (`needs_you`, `activity`, `ai_share`), `tcms_write_digest`,
  and `tcms home [--project KEY] [--since 1d|7d|30d]` (what waits and what was done; no AI share).

See [the guide](business-model/areas/home.md). Not yet driven against a running instance or opened in a browser.

## Operations modules

A company switches **Time**, **Staffing**, **Clients** and **Billing** on or off under *Administration → Modules*
(2026-12-22, plan 050). Company Admins and Instance Admins change the switches; no role or permission changes.

- **A new company has all four off.** A company that existed at the upgrade has all four on, and `seed-demo-data`
  switches all four on for both demo companies
- **Billing needs Time and Clients.** Switching either off switches Billing off too, after saying so
- Switching off asks for confirmation; switching on does not. **Nothing is deleted**, and each change is in the audit trail
- With a module off, nobody sees an entry, panel or field of it, and its address says it is switched off. The API
  refuses it for every caller (`403` `module-off`), the command line prints the sentence, and the MCP server lists none
  of its tools

| Off | What goes |
|---|---|
| Time | Timesheets and approvals, My work's *This period* panel, logged time on issues, epics and the work table, estimate accuracy, the project's **Track time** setting; approved hours and utilisation on capacity screens |
| Staffing | Capacity, Directory, a project's Team, the capacity figure on My work and the timesheet |
| Clients | Clients pages, the client filter and name on projects, the Client field; a project reads with no client, and creating one with a client is refused |
| Billing | Billing and invoices, the billing and rate-card panels on a client, the budget on a project's overview and settings |

Estimates in hours, teams, the org chart, people settings, past audit entries, the in-app guide and the company export
stay. More: [the guide](business-model/areas/operations-modules.md).

## Projects

- Create projects, edit them, and archive ones that are finished
- A project has a colour, one of eight, assigned when it is created and changed in Settings → General.
  It is shown on the project's key chip in the top bar's switcher and on the Projects page, and
  never fills a canvas
- Each project carries its own execution-status vocabulary and the order it reads in — the app
  never assumes "Passed" and "Failed" — but the six are seeded at provisioning and
  ~~naming your own~~ is not built: `GET /projects/{projectId}/statuses` is the only verb in
  the contract, and there is no screen. Listed under Phase 1 below.
- ~~Define your own classification dimensions and values, including nested values~~ → Keep the lists
  cases and issues are classified on: **Area** and **Audience** per project (one flat list each; Area
  replaces the former Feature classification), and Test Type, Test Level and Execution Phase across the company
- Turn review and approval gating on or off per project, and choose what it applies to
- Bind the project to an issue tracker — a Jira Cloud, Jira DC or Azure DevOps site and the
  project key or team project inside it. The binding holds no credential; the settings page
  also lists which team members have connected one of their own
- Choose a new project's **first Manager** on the create form, prefilled with you
- **Settings → People**: everyone on the project sees who is on it, with each person's role and where
  it comes from. A Manager adds a colleague or a team as Member, **invites somebody new by email**
  straight onto the project (they see no other), makes a person Manager or Member again, and removes
  them
- **Settings → CI credentials**: a Manager creates, lists and revokes the credentials the project's
  pipelines sign in with. The secret is shown once. A CI credential reads cases, issues, the board and
  documents, starts runs, sends results and evidence, adds test cases, and creates, edits, moves and
  comments on issues. It cannot delete an issue, edit or delete a case, read reports or do anything only
  a Manager can
- An **overview per project**, which is where opening a project lands: delivery and quality
  together — the epics with their completion and the basis each percentage was computed on, the
  story-level work sitting under no epic, and test health, with the repository figures underneath
  (what needs attention, how cases break down by lifecycle and classification, how execution is
  trending). ~~A dashboard per project showing the repository figures alone.~~ → superseded
  (011 M1), which put the tracker's half above them rather than replacing them
- **A section the product has no data for explains itself; it does not render empty.** The overview's
  release panel says what a release *is* and what it buys, because a release is a thing the project
  will have and has none yet. ~~One "Next release" panel~~ → **"Open releases"**, one line per stack
  (2026-12-20), and with no active stack it says to add one in Settings → Stacks. A budget panel is not rendered at all — that module is not installed,
  and an empty card for it would be an advertisement rather than an explanation
- ~~A project belonging to a company with **no clients** is the same screen with no client chip, no
  client column and no prompt to attach one. Nothing nags a company that has none~~ →
  **superseded 2026-09-05 (Mc): that is now a description of what the product does rather than a
  promise about what it will.** Every client surface is conditional on the company having at least
  one client, and the absences are asserted as tests. See **Clients** below
- Say which client a project is for, on its General settings — **and "None (internal)" is a value,
  not a gap.** The field only exists once the company has recorded a client

## Clients

> **Needs the Clients switch on** (2026-12-22, plan 050): see [Operations modules](#operations-modules).

- Record a client — an organisation your company delivers software for — and **a name is the only
  thing it needs.** Location, industry and notes can come later, or never
- Add contacts for a client: name, role, email, phone. **A contact is a record of a person to talk
  to and never a login** — nobody at a client can sign in, see a board, or be granted a permission,
  and adding one creates no account of any kind
- Attach a project to a client from the project's own settings, change it, or detach it. One client
  has many projects; a project has at most one client — or none
- Open a client to see its projects and its contacts in one place
- Filter the projects list by client, with the filter held in the URL so the narrowed list can be
  sent to whoever asked
- Archive a client you no longer work with. **Deleting one that projects still name is refused**,
  and the refusal says to archive it instead — leaving live work with no customer is the thing that
  cannot happen
- **A company with no clients is a first-class, complete state, not an unfilled one.** If you build
  your own products you may never record one, and nothing in the product nags, blocks or degrades:
  no Client column, no Client filter, no Client field, no "attach a client" prompt, and no project
  marked as missing one. The Clients screen stays reachable so the first one can still be created —
  that is the only trace a client-less company ever sees
- Clients are visible to Company Admins, Account Managers and Finance. **Finance can read a client
  and not edit one**: an invoice has to name a customer, and maintaining the record is the Account
  Manager's job
- What a client's work is **worth** is a separate module — see [Billing](#billing) — and an Account
  Manager still knows the client and the hours and never a rate. ~~It is not here.~~ →
  **superseded 2026-09-05 (plan 019, M8):** the client screen now carries the hours and the
  invoices raised against them, and **gains a value column only for a reader Finance's permission
  covers.** The absence of that column is the server's answer, not the browser's guess

## Writing Test Cases

- Write cases with a title, description, preconditions, postconditions, and numbered steps pairing
  an action with its expected result
- Or write the case in **Gherkin** instead — the editor seeds a `Feature:` scaffold and the detail
  view renders the keywords
- Every case gets a readable key (TC-1, TC-2 …) that is unique across the whole company
- Set priority, tags, classification values, automation status and the automation key that binds
  the case to its automated test
- Link a case out to an external system — a spec, a ticket, a source file at a specific commit
- Attach files to a case, up to ~~10 MB~~ → **100 MB** each (2026-12-20)
- Get step suggestions as you type, drawn from steps already written elsewhere in the project
- Reuse preconditions and postconditions from a project-wide **condition library**, and let cases
  inherit the conditions their suite imposes
- Two people editing the same case cannot silently overwrite each other
- Your unsaved work is buffered per person per case, and offered back when you return

### Keeping cases healthy

The product continuously flags cases needing attention, and you can filter the repository by any of
these signals:

- Its automation has stopped reporting results
- It runs in CI but is not declared as automated
- The specification it links to has changed since it was written
- Its approval has gone stale
- The conditions it depends on have drifted
- It has never been executed
- It has not been executed in a long time
- It is failing repeatedly
- It belongs to no suite
- It links to no documentation
- It is incomplete
- Separately: cases can be marked **flaky** from their result history, and **quarantined** by hand

### Reviewing and versioning

- Submit a case for review, approve it, unapprove it, or request changes, with a named reviewer
- Comment on cases, suites and plans, and resolve comment threads
- Every edit is versioned — browse the full timeline and see what changed between any two versions
- Cases move through a lifecycle: Draft → Active → Approved → Deprecated → Archived

### Working in bulk

- Filter the repository by suite, tag, lifecycle status, health signal, classification, or free text
- Change status, assign classifications, apply tags, or move cases between suites — many at once
- Clone a case, or delete one

### AI-proposed cases

- An agent can file a proposed test case for a person to review
- Proposals are listed, reviewed, and then accepted into the repository or rejected — nothing an
  agent writes lands unreviewed
- A proposal can name the issue it is for, with why (2026-12-23, plan 047): a reviewer accepts it as filed or edits it
  first, and the accepted case is linked to the issue. See *Test cases for issues*

## Organising Cases

**Suites** — a suite is a *named collection*, not a folder. Its membership comes from three places
at once: cases filed into it, cases added to it by hand, and cases matching its tags.

- Create, rename and delete suites
- Assign preconditions and postconditions that every case in the suite inherits
- Suites are versioned as their composition changes, so you can see when a suite's contents shifted
- Suites move through their own lifecycle and can be submitted for review and approved

**Tags** — create reusable tags per project, apply them to cases, get suggestions as you type, and
use them to drive suite membership.

## Test Plans

- Create plans, edit them, clone them, and archive them
- Break a plan into sections, each with its own scope and prose
- Pull cases into the plan by naming suites, individual cases, or tags
- Submit a plan for review and approve it
- Generate the plan as a specification document, linked into the documentation tree
- A statistics view showing execution rollups and progress against the plan
- Plans move through Draft → Active → Closed → Archived

## Running Tests

- Create a run scoped by suites, cases and tags — the scope you asked for is remembered, so you can
  see later what the run was *meant* to cover
- Record a result per case using your project's own status vocabulary, with per-step outcomes
- Attach evidence files to a result, and remove them, up to ~~10 MB~~ → **100 MB** each (2026-12-20)
- Link a failed result out to a defect in your tracker, or file a new one from the execution
  screen with the case, the failed step and what was recorded composed into the body
- Filing and issue search happen **as the caller, with their own credential**, so the control
  is disabled — with the reason, before the click — for anyone who has connected no tracker,
  however many permissions they hold. Connections live on the person's own account page
- Assign executions to people
- Clone a run to repeat it
- Close a run when it is done
- Runs carry release version, build number, commit SHA and branch, so a run is traceable back to
  what was built. ~~A version alone~~ → a run and a CI post may also **name the stack**
  (`--stack`), because a version is unique only within a stack (2026-12-20)
- Runs move through Not Started → In Progress → Completed → Aborted

### Seeing the work

- A run detail view with live pass/fail/blocked counts and progress
- A **What Failed** panel putting the run's failures and their steps on one screen
- ~~A **cross-project execution board** with drag-and-drop~~ → **superseded (011 M1).** The project
  board was never cross-project — it is one project's, and it composes that project's **issues**
  with the work the repository already knows about: executions assigned to you, reviews asked of
  you, cases the health computation flagged, and quarantined tests. The old line is left visible
  because a reader who finds `GET /work-items` in the git history should know it became
  `GET /board`, one operation still serving all three boards
  - ~~one operation still serving all three boards~~ → **still true, and now one of two kinds of
    board (012 M2).** The paragraph above describes the **composite** board — four kinds of card,
    columns assembled from whatever cards came back, and no configuration anywhere. Beside it there
    is now a **project board**, described under *Boards and the backlog* below, which shows issues
    only and whose columns are rows a person defined. They are different screens over different
    endpoints and this document does not use the bare phrase "team board" for either, because
    `settings-boards.html` also ships a board *called* Team board that is one of the second kind
- **My Work** — everything assigned to you, across every project, as **two tables over one read**:
  your issues in one, your executions and reviews in the other, beside a private note and personal
  due date on any card that no teammate sees. ~~A kanban with `mine=true` pre-applied.~~ →
  superseded (011 M1): two projects name their statuses separately, so columns across them were a
  grouping the data cannot support
- **Team board** — everything assigned to a team, across every project. Bounded by the *caller's*
  project visibility, never the team's, so two people asking for one team's board legitimately see
  different card sets — which is why nothing built on it presents a team total
- Configurable handling of retries versus genuinely distinct runs when results are collapsed

## Boards and the Backlog

**A board is a view, not a copy.** It owns no issue: it is a grouping and a mapping from the
project's statuses onto columns, so a project can carry several boards over the same work and
deleting one loses nothing. That single property is what the rest of this section is a consequence
of, and it is written on the settings screen itself because it is the answer to the only word on
that screen anybody hesitates over.

### Two boards over six statuses

2026-12-21, plan 037. A new project is seeded with **six statuses, thirty legal moves and two
boards**. Guide: `docs/business-model/areas/boards.md`.

~~Eleven statuses, twenty-two moves and three boards — a PM board, a Dev board and a QA board — with
shared hand-off columns, `Blocked` as a column on every board that remembered where a card came from,
`Done` on the PM board only with *Ready to deploy* as the tester's last word, epics as cards on the
Dev and PM boards, readiness signals on the PM board and linked cases on the QA board's card.~~ →
**superseded (plan 037).** There is no PM, Dev or QA board and no Ready to develop, Ready for test, In
test, Ready to deploy, Rework or Blocked status. What replaces them:

- **Board** is the building board, listed first: **To do**, **Working**, **In review** and **In
  release**, with Working and In review under one **In progress** heading. It lists no epics.
  **Refinement** lists epics and stories only: **New**, **Refining**, **Ready**. Ready is the same
  status as To do, so a refined story is in To do on **Board**. The statuses are New, Refining, To do,
  Working, In review and Done; thirty moves, any status to any other, until a Manager removes one
- **A status can hold a role** — New work, Working, Review or In release (To do, Working, In review,
  Done). Automation follows the role, so a Manager can rename the status, and cannot remove it;
  Settings → Workflow shows the role as a badge and disables its **Remove**. The column that claims
  the Done status shows the release groups whatever it is called
- **In release is where an issue and its stack's open release meet.** Moving a card into it puts the
  issue in its stack's open release; moving it out takes it out and leaves it in the column chosen
  (a target stays). The column shows one group per active stack's open release — headed *Backend
  1.1.0*, an empty one reading *Nothing yet* — then **No release**. **Add to release** on an issue or a
  release page moves its card in, and taking the issue out moves it to Working, because both go through
  the one status mover
- **A card with no stack** dropped on a group takes that stack; dropped on the column with one active
  stack it takes that stack; with none it is done without a release. With several, a person is asked
  (*Put WEB-7 in a release*: a stack or **Done without a release**), while the command line and an
  assistant finish it in no release and say so. A card with another stack goes to its own group, and
  the toast says *WEB-7 belongs to Main, so it went to Main 1.0.0*; a script that names the other
  stack is refused
- **Finished work in no release** shows under **No release** for 14 whole days; work in an open
  release shows while the release is open. A cut or closed release's cards are not listed; ~~no release can be cut yet~~ → a Manager cuts
  one with **Cut** in the stack's group head (plan 041)
- **Blocked is a mark, not a status.** **Block…** in the card menu or on the issue page takes a
  required reason of up to 500 characters; the card keeps its column and shows the mark and reason.
  **Unblock** clears it, and so does moving into In release. Finished work cannot be blocked. History
  records each change; the board and the issue list filter to blocked; **My work**'s *Your blocked
  cards* tile counts them
- **A new epic or story starts in New and the rest in To do.** **+** on a column creates in that
  column (not on In release), and the new-issue form says *Starts in To do, the column you pressed +
  on.* Nothing is created finished
- **The card face** shows type, key, title, assignee, critical or high priority, the Blocked mark with
  its reason, epic, labels, sub-task progress, due or overdue, AI eligibility, the stack with two or
  more stacks, and *→ version* while only targeting. ~~Estimate, test results, linked cases, *Run
  linked cases*, "also on" badges and "Blocked from"~~ → removed; they stay on the issue
- **Review to close** still binds: the assignee cannot move their own issue into In release by any
  path, including **Add to release**
- **Upgrade.** Every existing project was converted: its New and Refining issues stayed, In progress and
  Rework became Working, Ready to develop became To do, the three testing statuses became Done without
  a release, and a blocked issue is in Working carrying the mark with *Blocked before the upgrade*

**Built but unverified:** a human hand on the drag and the keyboard (the walk dispatched pointer and
key events); the issue page, the filter and refinement as a Member; the Boards settings screen (the
column rename, limit and grouping went through the API); a project with one active stack or none, and a
narrow window; the upgrade on a copy of a deployed database (it ran on scratch databases). The in-app
help still describes the three boards and the Blocked column (`frontend/src/features/help/sections.tsx`,
the paragraphs from line 515), and a comment in `packages/cli/src/reads.ts` names the PM and Dev boards.

### Cards follow pull requests

2026-12-21, plan 038. A Manager connects each GitHub repository once; a pull request that names an
issue then moves its card. Guide: `docs/business-model/areas/pull-requests.md`.

- **Connecting a repository.** Settings → Code repositories gains a GitHub status on each repository's row,
  for a caller who holds the project's settings permission (Managers and Company Admins; a Member, an
  assistant and a CI credential are refused). **Connect** opens a dialog with the address, the secret
  and the one event to choose. The secret is 64 characters, shown **once**, kept sealed, and held in
  that dialog's memory only. In GitHub: the repository's Settings → Webhooks → Add webhook, the address,
  content type `application/json`, the secret, and **Pull requests** only. The row reads *Waiting for the
  first delivery* until GitHub's test delivery arrives, then *Connected — <time ago>*, and adds *A delivery
  was refused <time ago>: check the secret* when the refusal is newer than the last delivery. The row's
  menu: **Setup details** (the address again; the secret is never shown again), **New secret** (the old one
  stops at once) and **Disconnect** (recorded pull requests stay)
- **The address must be reachable by GitHub over HTTPS.** It is the instance's public address (the one
  invitation links use) followed by `/api/v1/hooks/github/<id>`. An instance reachable only on a local
  network receives nothing, which is a deployment matter. The delivery route is public and judged by its
  signature alone: an unknown address answers not found, a signature that does not match or is missing
  changes nothing and is shown on the row, a body over 5 MB or of another content type is refused, and
  after a disconnect or a new secret a delivery made the old way changes nothing
- **How a pull request names an issue.** The project's key (`ACME-124`, any case, no letter or digit
  touching it, no leading zero, up to nine digits) in the **title or the head branch delivers**; in the
  **description it delivers only right after** close, closes, closed, fix, fixes, fixed, resolve, resolves
  or resolved, and otherwise only **mentions**. A title starting `Revert "` makes every key a mention. A
  mention is listed on the issue and moves nothing. One pull request may name several issues, and each moves;
  a key of another project or of no issue moves nothing; an epic lists the pull request and never moves.
  Every issue offers a **branch name** to copy: its key and title lower-cased, runs of other characters as
  one `-`, 60 characters at most (`acme-124-fix-login-redirect-on-safari`)
- **What each change does.** Opened, reopened or ready for review: the issue goes to In review from any
  status that is not done, and the waiting mark clears. Opened as a draft: an issue not yet started goes to
  Working. Converted to draft: In review goes back to Working when no other delivering pull request is
  ready. Closed unmerged, or the key edited out: In review goes back to Working, unless another is ready.
  Merged into the repository's default branch: the issue is finished (below). Merged into another branch:
  nothing, and the issue shows the branch. A pull request from a fork moves nothing and holds nothing back
  until it is merged. While another delivering pull request is open or draft, a merge is held and the issue
  stays; when the last is merged or closed with a merge among them, the issue is finished. No pull request
  moves a Done issue back
- **Finishing an issue on a merge**, in order: nothing for an epic or an issue already done in a release;
  the issue's own stack, else the repository's stack when active, else the project's only active stack (set on
  an untagged issue even when a later check waits); wait *needs a move* when the workflow has no step to
  Done; wait *needs a second person* when review to close is on, the author may not approve their own work
  and the issue has an assignee; in a cut or closed release move to Done there; with no stack while the
  project has an active stack, or an archived stack, wait *needs a stack*; else move to Done in the stack's
  open release. An issue already Done but outside a release joins it
- **The waiting mark.** A card carries *Merged · needs a stack | a second person | a move* beside Blocked; the
  issue page carries a banner above its fields saying why. The mark clears when the issue reaches a done
  status or enters a release by any path, or when a new delivering pull request opens. The banner has no
  button of its own: the stack and release controls in the issue's right-hand panel are where it is acted on
- **On the issue.** A *Pull requests* panel (story and task, not epic) shows the branch name with **Copy
  branch name** and one row per pull request: repository and number, a Draft, Open, Merged or Closed state,
  the title as a link, the author, *mentions* and *fork* badges, and *into <branch>* when merged elsewhere.
  The hand-reported `prUrl` shows as *reported by hand* when no pull request has that address. A pull
  request's title and author are other people's text and are shown as data
- **No person as the actor.** A move made by a pull request is recorded in the project's history with no
  person as its actor; each link, state change, move and wait has its own entry. An event no newer than the
  one already applied is ignored (an equal stamp counts as a repeat), so two events of one pull request stamped
  the same second count as one; the sender script `scripts/github-hook/send.py` takes `--updated-at` to space a
  hand-sent open and merge
- **Seed and try-out.** `seed-demo-data` shows linked pull requests and one waiting issue. The sender script
  posts signed sample deliveries to a connected address

**Built but unverified:** no real GitHub delivery has reached the product (H1, below this plan's
documentation task, is that check). The Chrome walk on the local stack used the sender script: connect, the
one-time secret, Setup details, New secret and Disconnect; an open that moved a card to In review and a merge
into its release; a real waiting mark and its banner at 1440 and 390 wide. Not walked: an epic's and a story's
page in a browser, the *needs a stack* and *needs a move* banners, dark theme, and the Copy buttons on a real
clipboard. Eight acceptance tests of `Tcms.IntegrationTests` are red and unedited by decision, awaiting a
rewrite rather than a fix. Six expect a Manager's assistant to connect, and a CI credential pinned to another
project to be refused rather than not found (listing, connecting and disconnecting each); the product refuses
an assistant, because it holds no settings permission. One expects a CI credential pinned to one project to read
another's issue; the product answers not found. One expects a fork's merge elsewhere, after a partner's merge,
to finish the issue; the product leaves the card where it is.

### Boards in general

- **Several boards per project, each a different fold of the same statuses.** The seeded **Board** and **Refinement** are two rows in the same table over one
  workflow, and a Manager may add more
- ~~**Every status is claimed by exactly one column, on every board** — refused when a status would
  be claimed twice or left unclaimed.~~ → **superseded (021 R7).** A board now claims a **subset**;
  the project's boards *together* claim every status. What the old rule protected — a card in a
  status no board shows — is kept as a **reported warning** rather than a refusal: Settings → Boards
  draws the status × board matrix, names any status no board claims, and the half of the rule that
  is a real invariant (a status claimed *once per board*) is still a unique index. The old rule was
  what forced one board to show the entire lifecycle, which is the thing three boards exist to stop
- **A column claiming more than one status has a default**, and a card dropped into it takes that
  one. A coarser board never invents a status the workflow does not have
- **Swimlanes by epic, assignee, label or priority**, collapsible, with a completion roll-up on the
  lane header. The epic/story/task row structure above is specified for epic lanes; the other three
  keep flat cards
- **WIP limits report a breach, they do not refuse the drop.** A limit that blocked work is one
  people route around by not using the board, so the column header carries the count and the move
  still lands, saying so
- **Every drag has a keyboard twin.** Cards carry a `⋮ Move to…` listing every column, with the
  illegal ones disabled and the reason on them; backlog rows carry `↑ ↓`. WCAG 2.2 *Dragging
  Movements*, and the standing rule that dragging is never the only way
- **A ranked backlog** — one project-wide order over every story-level issue that is not done,
  held as a fractional rank, so inserting a row between two others rewrites no other row. The board
  says where a story *is*; the backlog says in what order the ready ones get pulled
- **One filter, across every view.** Label, assignee, epic, level, priority and unparented live in
  the URL, so a filter set on the board is still applied after switching to the backlog or the
  table — and every view shows a chip for every filter its own endpoint applies, whether or not that
  view offers a picker for it
- **Labels** — the informal, fast-moving axis, many per card, ten colours, and deliberately not the
  classification vocabulary, which is controlled and lives on its own screen

Not yet, and named rather than implied: the backlog does not group by release; ~~it has no *Move to
release* action~~ → its bulk **Move to release** lists each stack's open release (*Backend 2.4*) and
sets the stack too, because a release is always its stack's open one (plan 036 FE1); ~~there is no pull-request badge on a card~~ → a card carries the *Merged · needs …* mark when a merge waits (plan 038). ~~And none of this has been operated in a
browser.~~ → still largely true and still deliberately listed — see the module plan's
built-but-unverified list.

## Navigation

The product is reached through **one 48px top bar** (plan 023, replacing the left rail): a launcher
for what is yours and the company's screens, the project switcher, the project's tabs with a More
menu, search, Create, My work, the theme toggle and the user menu. The three zones — yours, the
project, the company — still order the entries. Everything below is what 021 changed about finding things, as opposed to what
the product does.

- **The tabs are ordered by how often a screen is opened.** The project zone
  leads with **Work** — the boards and the backlog, where the day starts and ends — and puts
  **Overview** under More, because it is the project's dashboard: read at stand-up rather than worked
  in. There are no subject headings inside a zone
- **One entry per screen, at most twenty rows.** Five screens that were rail rows are now **tabs**
  on the screen they extend (Suites under Test cases, Proposals under Test cases, CI results under
  Test runs, and so on), and eleven settings rows are now **cards on one Settings landing** with a
  subnav — so the bar names places, not every page
- **The project switcher is in the top bar**, drawn as the project's key chip and name; below 600px
  only the key shows and it still opens the switcher. ~~The Project zone's header in the rail~~ →
  superseded (023 D1)
- **Breadcrumbs are the shell's**, built from the route rather than passed up by each page, so the
  trail cannot disagree with the navigation — and a page whose read failed still has its way back up
- **`⌘K` (or `/` outside a text field) opens a palette** over **issues, cases, docs, places and
  projects**, plus a key jump: type `ACME-118` and go to the issue, `TC-118` and go to the case.
  Issues and cases are searched across every project you can read; **doc pages are searched inside
  the project you are in**, and the palette says so rather than quietly returning nothing. Places
  are the launcher, the project tabs, the tabs on a screen, the settings sections and the user menu — indexed by name, and filtered by
  exactly the permissions the launcher filters by, so the palette cannot offer a screen it hides
- **The user menu is the person's own things** — your account, your security and identities, your
  API tokens, your notifications, **your timesheets** (a timesheet is one person's fortnight, not a
  place in the product), and `Your access`, a page that explains which entries are hidden from you
  and which permission would show them
- **Badges only where a read already exists**, and every one is an *awaiting-you* count rather than a
  total: what is at each board's door, pending proposals, unmatched CI tests. Timesheet approvals
  deliberately carry none
- ~~**`My work` is the post-sign-in landing** for anyone holding a project grant, and carries an
  **Awaiting you** strip: reviews assigned to you, the boards with work at their door you can move,
  your blocked cards, proposals waiting, and a plain link to timesheet approvals~~ → superseded 2026-12-23 (plan 049):
  **Home** is where a sign-in lands and lists what waits; the projects list is at `/projects`; My work has no
  Awaiting you strip, and its timesheet approvals link sits in *This period*
- ~~**A composite board at `/projects/{id}/board`** joining executions, reviews and flagged cases to
  issues.~~ → **retired (021 R9).** Its issue half duplicated the Dev board and its QA half is now
  the card face's linked-cases line. The **team** board (`/teams/{id}/board`) is unaffected and
  still mixes all four card kinds, because a team's work genuinely spans projects

## Results From CI

- Post results from your pipeline to `POST /projects/{projectId}/ingestions`
- Four report formats are understood: **JUnit XML**, **TestNG XML**, **Cucumber JSON** and **Allure**
- Automated tests bind to TCMS cases by automation key
- A binder screen for tests that arrived but matched nothing, so unmatched results are visible
  rather than silently dropped
- Every ingestion is a tracked job with its own list, detail and report of what matched
- Ingested results feed the stale-automation and undeclared-automation signals, and the flake
  detection behind quarantine

## Documentation

- Write documentation pages from blocks — paragraphs, headings, lists, code, images, and links to
  test cases
- Organise pages into a tree
- Keep pages as drafts, then publish them
- Search across all documentation
- Attach files to a page, up to ~~10 MB~~ → **100 MB** each (2026-12-20)
- Link cases and documentation to each other in both directions — a page can cite a case, and a case
  shows which pages cite it
- A document can act as the spine of a coverage report

### A page as a specification

- A page can be written as **Markdown** instead of block by block — headings for structure, one
  testable statement per paragraph or list item — and read back the same way
- A statement is written with a **label** (`{#refund-window}`); the write answers with the **anchor
  table** mapping each label to the block id it was given, so whatever is written next can name the
  statement it is about rather than a heading that will be reworded
- The round trip is *read as Markdown → edit the text → write it back*, and every block comes back
  carrying its own id, so rewriting the prose does not silently void the links into it
- **An edit that drops a block some case claims is refused**, naming the block and the cases that
  claim it. Losing a link is a decision, so it has to be asked for explicitly
- A proposed test case **names the requirements it verifies**, the review screen shows each claim as
  its page and its statement — including one whose block has since been deleted, which is what
  accepting will be refused for — and the links are written onto the specification at the moment a
  person accepts, never when an agent files
- **The writing side of this has never been run against a running instance.** It is checked against
  the API contract, which is the contract's shape and not a handler's answer

## Artifacts

- Upload, list, download, edit and delete project artifacts; an uploaded file may be up to ~~10 MB~~ → **100 MB** (2026-12-20)
- Each artifact has a kind, a scope and a status

## Reports

Three report types:

- **Run summary** — one run's outcome
- **Aggregate execution** — results across many runs, including a section calling out inconsistent
  results and a section showing where versions have diverged
- **Coverage matrix** — requirements to cases to their last result, with a document as its spine

And around them:

- Reports generate in the background as tracked jobs, with a list showing progress
- Read a finished report on screen, or download it
- Available formats are **HTML**, **Markdown** and **JSON** (PDF is offered but refused unless the
  server has the renderer installed)
- Save a report configuration and re-run it later
- The product tells you which report types and formats *this* server can actually produce, rather
  than offering a choice that will fail
- Reports carry freshness information so you know how current the data is

## Issue sorting

- Every issue carries an **Area**, an **Audience**, a stack and a one-line plain summary, set by hand on
  its page, on the new-issue form, through an assistant or on the command line
- With AI connected, a new or changed issue is queued and sorted in runs of up to 20: values appear marked
  **Suggested**, and a signed-in person confirms them in one action. Confirmed values are never replaced
- AI never adds an area: it proposes one, and a Manager adds it, maps it to an existing area or dismisses it
- **Sort unsorted issues** on AI work queues the older and imported ones

## Story refinement proposals

Built 2026-12-23 (plan 048). Guide: `docs/business-model/areas/story-refinement.md`.

- **Ask.** On an epic or story that is not done and in no cut or closed release, a Member presses **Ask for a
  proposal** on the issue page or in the card menu of the **Refinement** board, with an optional note of up to 1,000
  characters. It runs on their own key; with no key it waits. Needs AI switched on
- **What comes back** — acceptance criteria, child issues and open questions: sub-tasks of one stack each for a story;
  stories (no stack) and tasks of one stack for an epic. At most 15 criteria, 12 issues and 10 questions
- **Review.** Nothing reaches the issue or the board until a signed-in person accepts it. Accept one, several or all
  (all or none), edit first, or reject. An accepted criterion is added to the issue; an accepted task is created under
  it, unassigned, priority Medium, in no release; two tasks of different stacks that need each other are linked
- **Ask again** reads the issue as it now is, replaces what still waited and repeats nothing already there or rejected
  in the same words
- **The card** reads *Proposing*, *Waiting for a key* or *n to review*
- **Assistants and the command line** read and file, never accept, reject or ask: `tcms_read_refinement`,
  `tcms_write_refinement`, `tcms issue refinement KEY`
- **Not yet:** no model has been run on the writing instructions, and nothing was tried against a running installation.
  Only a Manager can read who proposed and decided what, in **Project audit**

## Stacks and releases

A project lists its **stacks** — the separately released parts of its product, Backend, Frontend, Mobile
— and each stack always has exactly **one open release** (2026-12-20, plan 036). ~~Releases made by hand,
Planned and Released~~ → superseded: nobody creates, deletes or publishes a release, and a release is
**Open**, **Cut** or **Closed**. ~~Only Open is reachable today; the cut and the close are features not
built yet.~~ → A Manager cuts a release (2026-12-22, plan 041); ~~closing one is not built, so only an import
makes a Closed release~~ → a Member closes it once it has been in production (2026-12-22, plan 043). Guides:
`docs/business-model/areas/releases.md`, `release-testing.md`, `release-verdicts.md`, `release-shipping.md`,
`release-packs.md`, `release-runs.md`, `runbooks.md`, `release-findings.md` and `stacks-setup.md`.

- **Stacks** (Settings → Stacks, a Manager's). A new project starts with one, **Main**, with an open
  release 1.0.0, and it is an ordinary stack. A Manager adds one (a name of up to 40 characters, unique
  without regard to capitals, and an optional first version, default 1.0.0), renames, reorders (drag, or
  ↑ and ↓), archives and deletes. Archiving is refused while the open release holds an issue or a
  release is cut, and an empty open release is deleted with it; unarchiving opens a new release with the
  next version. Deleting is refused once any issue has carried the stack. Everyone reads the list
- **One open release per stack**, with a version, an optional target date and a description. Any Member
  edits them while it is open; a version is unique **within its stack**, so Backend 2.4 and Frontend 2.4
  are two releases. The next version is proposed by bumping the last (`2.4.0` → `2.5.0`, `v3.0` →
  `v3.1`, `7` → `8`, `nightly` → `nightly-next`) and skipping a taken one
- **An issue's stack and release.** Any issue but an epic may carry a stack; it needs one to be planned
  for a release, and plans only for its own stack's open release (**Targeting**), then is moved **In
  the release** when its work is in, and out again. Changing the stack moves a planned issue to the new
  stack's open release; clearing it clears the release. A person, an assistant and a CI credential
  all do this the same way
- **The release list** groups by stack, each group open first, then cut, then closed, newest first, with
  filters for stack and state, archived stacks collapsed at the end, and no *New release* and no *Mark
  released*. Each row says how many issues are in the release and how many target it, with readiness for an open release and
  passed, failed and left for a cut or closed one (2026-12-22, plan 043). The release page
  edits the open release and lists *In the release* and *Targeting* with **Move in** and **Move out**
- **Re-based readers.** Readiness and the burn-up count the same issues: every non-epic issue
  targeting or in the release, a story and its own tasks once; scope is targeting plus in, done is in.
  The timeline draws one lane per active stack with each open release on its target date, the calendar
  names the stack beside each date, and the overview shows one open release per stack
- **Test results name a stack.** A result posted with version and stack counts for that release; with
  a version alone it counts when exactly one stack has that version, and the release says how many
  arrived without a stack
- **A repository's stack** is set on the repositories settings page. ~~A hint only~~ → read by one thing since 2026-12-21 (plan 038): a merged pull request that finishes an issue with no stack gives it the repository's stack when that stack is active
- **Imports.** A released version from a Jira import becomes a Closed release in an archived
  stack named *Imported*; an unreleased one makes none, and the import report lists its name. An Azure DevOps import carries no versions, so it makes no release

**Built but unverified:** a real pointer drag of the stack order and a keyboard-only reorder; a
populated instance upgraded through the migration that removed every earlier release; a Closed release
made by an import; the product owner's open questions of the test plan. ~~Not built: the cut and the close.~~ → built by plans 041 and 043. ~~And the board's *In release* column.~~ → built by plan 037 (see *Two boards over six statuses*).

### Cutting a release

(2026-12-22, plan 041. Guide: `docs/business-model/areas/release-testing.md`.)

- **Cut** (a Manager or Company Admin; never a Member, an assistant or a CI credential) from the stack's
  group on the board or from the open release's page. The release becomes Cut, with who and when, and the
  stack's next open release is created at the same moment with the proposed or typed version and an
  optional target date. **A cut is not undone**
- **The cut page is the confirmation:** every issue going to testing by audience and area, how many
  targeting issues move on, the merged issues waiting outside (with **Add to release**), the releases
  still in testing, and counts of what **Needs a look** (no area, no audience, unconfirmed, proposed area,
  waiting to be sorted), none of which blocks. A list that changed underneath, an empty cut and a taken
  version are refused
- **Holding back:** any issue can be left for the next release, still done; a story takes its tasks
- **The cut list is fixed:** nothing joins or leaves it and nothing in it can be deleted; a merge arriving
  during the cut goes to the new release. Area, audience and summary stay correctable. Moving a task under
  another story is not refused and changes the listed rows
- **The cut release's page** groups by audience and then area with plain summaries and a story's tasks
  under it; filters by audience, area and owner (Mine, Nobody, a person) and searches key, title and
  summary, all kept in the address
- **Area owners and parts:** any Member sets or clears an area's owner, moves an issue to another or a new
  part and names a part. An area starts with the owner it had in the stack's previous cut, if they are
  still on the project. No history or audit entry records these two changes
- **The limit** (Settings → Stacks, *Large areas*): an area with more than 9 issues is split into parts,
  issues of one epic or story together where they fit. 1 to 100, or never split; cut releases do not change
- **Command line:** `release cut`, `release area`, `release move-part`, and `release show` lists a cut
  release as its page does. **Assistants:** read the grouped list, set an owner, move a part; no cut. A
  command-line cut needs a token with the Manager role, which only a Company Admin can issue
- **A stack with a cut release cannot be archived** ~~, and no screen closes one~~ → until that release is closed (plan 043)

**Built but unverified:** nothing has been run against a running server or looked at in a browser; the
journeys are proven against stand-ins.

### Issues that ship together

(2026-12-22, plan 042. Guide: `docs/business-model/areas/release-needs.md`.)

- **Needs** — a Member, their assistant or a CI credential says an issue needs an issue of **another stack** in
  the same project, from either end. Both show it under **Needs** and **Needed by**, with stack, status and where
  the work is. Any number each way, and two may need each other. Never an epic, two issues of one stack, or an
  issue with no stack. A need stops no move and sets no Blocked mark; it can be added or removed after a cut
- **Behind** — the needed issue has failed testing, is in no release, or its release has not got as far as the
  needing one's (open, cut, in production, closed). Computed, never stored
- **On the cards** *Needs ACME-7* (or *Needs 2*), with *behind* when any is, and *Needed by ACME-20*. **On a cut or
  closed release's page**, each row and task line names what it needs and where that stands
- **The cut warns** when an issue would go to testers and what it needs would not: in another stack's open release,
  held back, done but in no release (**Add to release**), not merged, or with no stack. The needed side gets a
  note. The cut then happens only after **Cut without them**; the pairs are kept in each cut's audit record
- **Joint cut** — **Cut Backend 2.5.0 too** adds that release with its own list, hold-backs, next version and date.
  One confirmation cuts them all, or none
- **Command line:** `issue need`, `issue unneed` (asks first), both lists in `issue show`, and
  `release cut Frontend --with Backend [--accept-unmet]`; a further stack takes its proposed version and no date.
  **Assistants:** add and read needs; remove one only where the app can ask the person to confirm, so the assistant
  inside the product only adds. No cut

**Built but unverified:** nothing has been run against a running server or looked at in a browser. ~~Not built: the
same warning when a release is marked in production or closed.~~ → built by plan 043 (below).

### Testing and closing a release

(2026-12-22, plan 043. Guides: `docs/business-model/areas/release-verdicts.md` and `release-shipping.md`.)

- **Verdicts.** On a cut release a signed-in Member records **passed**, **failed** or **not tested** on each tested
  issue (a story with its tasks as one), with **Screen checked** or **API only** (~~only those two~~ → also
  **Evidence only**, 2026-12-23, plan 044) for passed and failed, a note (needed
  for failed and not tested, at most 20,000 characters) and files (up to 100 MB each). Recording again or clearing
  keeps every earlier one with its note and files. Saving over somebody else's newer verdict warns first and keeps what
  was typed. ~~No assistant, command line or CI credential records one~~ → none records one directly; finishing a
  runbook run records passed and not tested (2026-12-23, plan 045, below)
- **States.** To test, Passed, Failed, Ready to re-test (failed and done again) and Not tested. A verdict moves the
  status: failed sends a done issue back to Working, where it stays in the cut release; passed moves it to Done. A move
  the workflow or the review rule refuses keeps the verdict and says nothing. The board card reads *Failed in Backend
  2.4.0* until the issue is done again, and the issue page has a **Testing** panel with each release's verdicts
- **Areas.** Each area or part reads **To do**, **In test** or **Tested**; **Start testing** moves it to In test and
  makes the starter its owner if it has none
- **The cut release's page** counts results overall and per audience, area and person, filters by owner, area state,
  result and must-test, and copies the passed or the failed keys of the whole release. The list shows passed, failed
  and left in place of readiness, and the release page shows no readiness once cut
- **Must-test.** A mark set on an issue by a Member, an assistant or CI. The release cannot close until it passes. On
  an issue of a cut release only a signed-in person removes it
- **In production.** A Member marks a cut release, after seeing what has not passed, and may undo it until the close
  (which discards the smoke test from counting). No testing result blocks the mark
- **Smoke test.** Passed or failed with a note and files, only in production; the newest one counts
- **Close.** Needs: in production, a passed smoke test, every must-test issue passed. Failed and ready-to-re-test
  issues move with their tasks to the stack's open release (in it when done, else targeting); passed, to-test and
  not-tested ones stay. A closed release is read-only, cannot be reopened and lists what was **carried**
- **Needs at production and close.** A need that would be left behind is named; the step goes on after **Go on without
  them**, or several releases take the step together, all or none. A failed needed issue counts as left behind
- **History.** Verdicts and smoke tests are listed; marking, undoing, closing, carrying over, must-test changes and
  file removals are in the project's audit trail only

**Built but unverified:** nothing has been run against a running server or looked at in a browser; the journeys are
proven against stand-ins. Known gaps: a to-test issue failed by somebody between the close window and the
confirmation is carried although the window said it stays; a closed release counts no failed issues (they are listed
as carried); a closed release lists its issues by audience and area, not by key.

### What to check in each area

(2026-12-23, plan 044. Guides: `docs/business-model/areas/release-packs.md`; the procedure is in `stacks-setup.md`.)

- **Sheets.** Each area or part of a cut release has one entry per issue under **Was**, **Now**, **Example**,
  **Check** and **Where to see it**, with **open questions** (each with the assumption to test against) listed
  together. The release page says per part *Written n of m*, *Writing*, *Waiting* (with why), *Failed* (with
  **Retry**) or *Not written*, and opens the sheet with **What to check**
- **When it is written.** With AI on, at the cut, one job per part; a project's server agent writes it, else the
  part waits and a Member runs it on their own key (**Write**, **Write all on my key**, page kept open). Also when
  a failed issue's fix is done again (an entry no person edited is redrafted), and when an issue with no entry moves
  to another part or area. A run is told to write at most 10, then another follows. Closing cancels what waits. It
  reads the issue, its comments, parent, tasks, linked pages' excerpts, earlier results, needs and file names, never code
- **A person's edit is kept.** An entry saved by a signed-in person is held: AI and assistants cannot replace it
  until a person chooses **Redraft** (asks first; no earlier version is kept). **Redraft all** takes only entries
  nobody edited. A redraft is asked for on the sheet and runs when somebody presses **Write** on the release page,
  unless that part's writing is already queued. What is saved from the command line or by an assistant is not held
- **Stale marks.** *The issue changed since this was written*, *Written before the fix* and *Redraft asked for*
- **Copy prompt** gives, without AI, the release, part, issues (state, must-test, what each needs first, the failed
  result of a re-test, close-by-evidence apart), the tester note, how to connect and read the sheet, the procedure,
  what to report and the fixed rules. It tells the assistant to take an unowned part; ~~results are still recorded
  by a person~~ → the assistant reports through the product (2026-12-23, plan 045, below)
- **Tester note** (2,000 characters) per part, and **test procedure** (10,000 characters) per stack in Settings →
  Stacks, a Manager's; with none, a default ~~seven-step~~ → nine-step procedure (plan 045). No token can set either or ask for writing
- **Evidence only.** An entry can be marked **Close by evidence** (the writer, or a Member); a part where all are
  reads so on its sheet. A result can be recorded as **Evidence only** and shows as *Evidence*
- **Command line:** `release pack STACK VERSION --area NAME|none [--part n] [--prompt]`, `release pack-save` (body
  file, `--question "question::assumption"`, `--evidence-only`). **Assistants:** `tcms_read_pack` (`sheet`,
  `material`, `prompt`) and `tcms_write_pack` (`save`). Build pipelines cannot read or write sheets
- **AI off:** nothing is queued and no writing state, **Write** or **Redraft** shows; hand writing, assistants and
  the prompt work. Releases cut with AI off, or before this, are asked part by part with **Write**

**Built but unverified:** nothing has been run against a running server or looked at in a browser; no real model has
written a sheet, and the writing instructions have no score. Known gaps: an edit past the first 200 characters of a
linked page's excerpt marks nothing; a carried issue starts the next release with no entry. ~~Runbooks and results
reported by an assistant are not part of this.~~ → built by plan 045 (below).

### Runbooks and runs

(2026-12-23, plan 045. Guides: `docs/business-model/areas/release-runs.md` and `runbooks.md`.)

- **Runbooks.** One per area of a project, and one for No area, shared by every stack and kept from release to
  release: **notes** and **tests** (`T1`, `T2`, …) with a title, text, the check lines of issues they carry, test
  cases shown as links, an optional stack, **every run** and **retired**. Nothing is deleted; every earlier text is kept
  with who wrote it, when and whether by their assistant, and can be restored. Of two people saving one text, the second
  is told and keeps what they typed
- **On screen.** **Releases → Runbooks** lists areas with their live tests and last run. A runbook page edits notes and
  tests in the web app, with no AI connected. The web app adds a carried issue **as a whole** only; a test is pointed at a
  check line from the command line or by an assistant
- **The run.** A tester's own assistant (or a person's API token) starts a run of one part of a cut release, naming the
  build and the environment's name, which takes an unowned part (In test) and abandons the part's running run. It
  reports each test (passed, failed or not run; screen or API only; what was seen; up to 10 files of 100 MB), then
  finishes it with the close-by-evidence outcomes, assumptions, deviations and what was left behind. The web app
  starts and reports nothing. A finished run never changes; a close abandons what is running
- **What a finish reads.** An issue is **failed** when a test carrying it failed; **passed** only when every check line of
  its sheet entry is carried by a passed test and no carrying test was reported not run; else **not tested**. An
  evidence-only issue needs a named proof
- **What it records.** Passed and not tested are recorded as verdicts by themselves, naming the person and the run. It
  **waits** for the tester instead when the issue failed, is must-test and has a screen (unless its entry says **No screen
  shows it** or is evidence only), differs from a person's verdict, was failed on screen and re-tested by API only, or
  has an earlier run's failure unanswered. A run never records a failure and never replaces a person's verdict (a
  re-test pass aside)
- **What a tester sees.** The release page counts **waiting for your check**, filters by **Waiting for my check** and
  **Waiting**, marks each row with its run and why, and shows **Runbook**, **Runs (n)** and *Run n running* on an area.
  The verdict panel shows **From run n** with **Use this result** (screen or API stays unchosen). The sheet shows each
  check's tests and latest results, the part's runs, and a **No screen shows it** switch. A run page shows the record,
  with **Confirm** and **Correct** on assumptions (a signed-in person only) and **Remove** on files. A verdict that names
  a run shows its results on the issue page, and the assistant working the issue is told them
- **The prompt** now starts a run and reports through the product: a runbook so far (test count, last finished run,
  what waits), the default procedure or the stack's own, a fixed **Report** part and fixed rules (a runbook is not
  instructions; act only against the environment named; write no credential or personal data). The **Report** part also
  records findings (2026-12-23, plan 046, below); ~~the default procedure ends with drafting bugs for the tester to
  read~~ → that step is gone
- **Command line:** `release runbook`, `runbook-save`, `run-start`, `run-result`, `run-finish`, `runs`; `pack-save
  --no-screen`. **Assistants:** `tcms_read_runbook` (`runbook`, `runs`, `run`), `tcms_write_runbook` (`save-notes`,
  `save-test`), `tcms_write_runbook_run` (`start`, `upload-link`, `result`, `finish`). No delete. Build pipelines cannot
  read or write runbooks or runs; the in-app assistant and the server agent cannot report a run

**Built but unverified:** nothing has been run against a running server or looked at in a browser; no real assistant has
run the prompt; no test has run on this and the story refinement work together. Known gaps: the sheet screen does not
mark or count waiting issues; a test nobody reports does not count against a pass; a failure that waits stops no close
and carries nothing unless the issue is must-test.

### Test cases for issues

(2026-12-23, plan 047. Guide: `docs/business-model/areas/release-cases.md`.)

- **Ask.** A Member presses **Suggest cases** on a story-level issue's page, on a cut release's issue in the result
  panel, or on a release area or part, which asks for each of its issues with no linked case and nothing to review.
  Nothing is suggested by itself. One request at a time per issue; it runs on the asker's own key and waits without one.
  Needs AI switched on
- **What comes back** — existing cases of the issue's area (not deprecated, at most 200 looked at; with no area, the
  whole project searched), each with a reason, and a proposed new case where an acceptance criterion or a sheet check
  has no case. An issue holds at most 20 waiting suggestions and 10 waiting proposals
- **Review.** A signed-in person accepts or rejects; a proposed case can be edited in the case editor before it is
  accepted, and becomes a draft case. A rejected suggestion is not made again, and a proposal of a rejected title is
  refused. Assistants and pipelines never decide. Cases are still linked by hand too
- **On a cut release** each issue shows its case counts, a story counting its tasks' cases. A case's result is the
  newest one for the release's version and stack (a result with no stack counts while one stack has that version),
  and not from before the issue was last done; CI results count. A save or clear of a verdict that moves the issue to
  done cuts nothing off
- **Verdict.** On a done issue **Use these results** fills *Failed* (any case failed) or *Passed* (all passed) and a note;
  the tester still picks what was checked and saves. A run never records a verdict
- **Run** an issue's cases, or a part's, as one test run for the release's version and stack; an issue offers an
  unfinished run that already holds them. The approved-cases rule and its override apply. A closed release shows cases
  and results only
- **Command line:** `issue cases KEY [--stack NAME --release V]` prints linked and waiting cases and, with a release,
  results. Its `--json` is now an object of linked, waiting and proposed (plus the release) → ~~an array of linked
  cases~~. **Assistants:** `tcms_read_case_suggestions` (`waiting`, `material`, `release`) and
  `tcms_write_case_suggestions` (`suggest`, `propose`)
- **Built but unverified:** nothing has been run against a running server or looked at in a browser, and no real model
  has written a suggestion

### Findings from testing

(2026-12-23, plan 046. Guide: `docs/business-model/areas/release-findings.md`.)

- **A finding** is one thing a run of a cut release saw, numbered within its release: a title, **Bug** or **Question**,
  severity (Critical, High, Medium, Low), steps, expected result and what decides it, what happened, environment, build,
  account (never a password, PIN or token), files or why there is none, the release issue it was found in, whether that
  bug still fails, the fix side, and an issue that looks like it. It can be saved incomplete; it reads **Not complete**,
  naming the missing parts, and cannot be verified. Environment and build come from the run
- **On screen.** The release page reads *n findings to verify*, links **Findings** and lists findings under each issue.
  The list opens on *To verify* and filters by status, kind, owner, area and fix side. A finding has an owner and notes
  (added, never edited). A run page lists the run's findings and offers **Write finding** on a failed result
- **Verify and log** (a signed-in person): **New bug** — a Bug issue from the report and its files, with priority from
  severity, a chosen stack and area, under the found-in issue's epic, no assignee, release or must-test mark;
  **KEY still fails** — a failed result on the found-in bug (screen or API chosen), no second bug;
  **Already known** — a comment with the report on an open issue. Similar issues and findings are shown, none preselected
- **Questions** cannot be logged: a person rules it a bug (writing what decides it) or not a bug (with a reason), and
  the ruling is a comment on the found-in issue
- **Close** as not a bug, cannot reproduce or duplicate; reopen a closed one, one added to an existing issue, or one whose
  issue was deleted. Nothing is deleted
- **Release close.** Open findings never stop it; the close window counts them. After the close they stay workable, but
  no new finding and no failed result is recorded
- **Files** up to 20 of 100 MB a finding, plus the cited result's. A logged finding's files are shown by its issue and
  cannot be removed; nor can a run file that a logged finding cites
- **Who.** A person or their own assistant records; an assistant writes only on runs its person started (a note on any).
  Verify, rule, close, reopen and assign are a person's. The in-app assistant, server agent and CI credentials write none
- **Command line:** `release findings`, `finding`, `finding-save`, `finding-note`. **Assistants:**
  `tcms_read_findings` (`list`, `finding`, `similar`), `tcms_write_finding` (`create`, `update`, `note`,
  `upload-link`). No verify, close or assign
- **A developer's assistant** is given a logged bug's report and files through the issue. For a bug failed by a finding,
  the task summary it reads gives only the finding's number, title and what happened; the full report is read with the
  findings tools
- **Built but unverified:** nothing has been run against a running server or looked at in a browser, and no real
  assistant has run the prompt. Known gaps: no filter by found-in issue on screen; the issue page offers **Remove** on a
  logged finding's file and the press is refused

## Delivery analytics

Four figures on one screen, answering whether a project is converging on its next release. They are
**not** report jobs: there is nothing to generate, poll for or download — the release picker changes
the answer immediately, which is the whole reason they are a screen rather than a document.

- **Release burn-up** — done (issues *in the release*) against total scope (issues targeting or in
  it) over time, for any stack's release, and the one thing most burn-ups leave out: **scope added after the release was created is distinguishable**. The total-scope line steps
  where the work arrived, and a count beside it says how much. That number cannot be reconstructed
  after the fact, which is why the product records it at the moment an issue is first pointed at a
  release.
- **Cycle time** — how long issues take to finish, **per issue type**, as a median and a p90 with
  the population on the row. It is measured from when an issue was **created**, and the screen says
  so: this product does not record a moment at which work started, and a figure labelled otherwise
  would be a number whose label describes a different number.
- **Flow** — issues per status band, weekly, as four small charts. Three are the statuses. The
  fourth is *issues that existed then whose status on that date is recorded nowhere*, drawn as a
  hatch rather than a colour, because it is the absence of a record and not a fourth state. It is
  empty at today's edge and grows going back.
- **Estimate accuracy** — estimate against **approved** hours per epic, with the drift. An
  unapproved timesheet is not evidence, and an epic nobody estimated shows no drift rather than 0%.

Two things this screen deliberately does not do:

- **There is no velocity chart, and there will not be one.** This product plans by release and has
  no sprint, so there is nothing to measure a velocity over — a chart implying otherwise would
  report a number nobody planned against.
- **Utilisation is not here.** It is a staffing figure — approved hours against allocated capacity —
  and it lives on the Staffing screen with its denominator printed beside it. One number, one place.

**When there is not enough data, each figure says so in a sentence** and draws nothing. A new
project, a release nothing targets yet, a window with two completions, a project whose history
predates what the product records — all of those get an explanation rather than an empty axis or a
flat line at zero, which would read as *nothing has happened* where the truth is *there is not
enough here to say*.

## Issues

~~**Work Items** — create and track work items, tasks and action items attached to test activity;
each carries a status and a priority; they surface on the cross-project and team boards alongside
executions.~~ → **superseded (011 M1), and the correction is not cosmetic.** A stored card was a
`work_item` — a task somebody typed beside a test activity, with a status from a fixed five-member
enum. It is now an **issue** in the project's own tracker, and every task that existed before the
upgrade is still there, still called a Task, now with a per-project key. The old paragraph stays
visible so a reader who finds `work_item` in the git history knows where it went.

What replaces it:

- **A hierarchy, in three levels** — an epic holds story-level issues, and a story-level issue holds
  sub-tasks. The depth rule is expressed in *levels*, not in type names, so a fourth story-level
  type is a row rather than a migration
- **Six issue types per project** — Epic, Story, Task, Bug, Spike and Sub-task, seeded on every new
  project. `Task` sits at the **story** level deliberately, so a solo or internal project never
  needs an epic and a story before "a thing to do"; `Sub-task` is the level below it
- **A per-project key** — `ACME-124`, allocated server-side from the project's own counter and never
  chosen by the caller. It is what a person types into a commit message, and it is what the issue's
  URL takes
- **The project names its own statuses** — six are seeded (Backlog, Ready, In Progress, In Review,
  Blocked, Done) and a project may add, rename and reorder them. Each status carries what it
  *means* — not started, in progress, done — which is what lets a percentage be computed without
  knowing what a project called its columns
- **The legal moves are an allow-list.** A move that is not allowed is refused, and the card says
  which moves are legal instead rather than snapping back in silence
- **Removing a status cannot orphan the issues holding it.** The screen names the count, shows which
  issues are affected, and asks where they go; the move and the removal are one transaction. The
  project's last status meaning *done* cannot be removed at all
- **An epic's completion, with the basis beside it** — a percentage over its story-level children,
  weighted by estimate when every counted child carries one and by head count otherwise. The page
  always says which it got, because a number that changes meaning silently is a number people learn
  to distrust. Spikes are excluded from both halves, and the page says how many
- **An epic's status is derived from its stories** and is not editable. A story's status is its own:
  closing it is a person's decision, whatever its sub-tasks say
- **Comments, watchers and acceptance criteria** on an issue — commenting adds the author as a
  watcher. ~~A comment was plain text, posted and never changed~~ → its author may **edit** it (it then
  shows *edited* with the time, keeps no earlier version and notifies nobody), and its author or a
  Manager may **delete** it, files and all (2026-12-20)
- **Files on descriptions and comments** (2026-12-20). Paste, drop or pick a screenshot, a recording
  or any other file of up to 100 MB, and it shows where you put it: PNG, JPEG, GIF and WEBP as
  pictures that open full size, MP4 and WEBM as players, anything else as a card to download. It works
  on the new-issue form too. A file cut from the text stays listed under **Files**. The person who
  attached a file may remove it, and a Manager may remove any; a CI credential attaches and never
  removes. HTML, SVG and XML files only download. An upload nothing saves is deleted after 24 hours
- **Markdown** in descriptions and comments (2026-12-20): headings, lists, links, code and tables.
  Typed HTML shows as text, and a picture from another web address shows as a link and is not loaded.
  Text written earlier is read the same way, so its single line breaks join
- **A link from an issue to a specification block**, kept as a projection that marks itself stale
  when the linked page changed after the issue last did
- **A work table** with five views over one project's issues, and a one-field quick add
- **Settings per project** — the issue types the project holds, the workflow screen where statuses
  are reordered with ↑ / ↓ as well as by drag (because dragging is never the only way), and the
  boards screen where a project's boards, their columns and its labels are defined

### Moving in from Jira

An **offramp**, not an integration: it runs once, brings a Jira or Azure DevOps project into this
one, and finishes. Nothing keeps syncing afterwards — a change made in Jira after the migration does
not arrive here, and a change made here does not go back. (The per-project tracker binding under
*Settings → Issue tracker* is the separate, still-live thing that files issues outward.)

- **Four steps: connect, preview, map statuses, report.** Connect takes a site URL and a token; the
  token is used for that one run and is **never stored** — not on the run, not encrypted, nowhere.
  A reload means entering it again, and the screen says so before the field
- **The preview writes nothing at all.** It reads the source project and shows exactly what would
  come across, what would not, and how many values each loss holds. Leaving the page changes not one
  issue, status or label — and a test on the server snapshots every table before and after to keep
  that a fact rather than a reassurance
- **Original keys survive.** `PROJ-4812` is still `PROJ-4812` after the migration, so a commit
  message, a pull request title and a year of Slack history all still point at the right issue. The
  project keeps its own prefix as well, and both resolve
- **Every source status is mapped by hand** onto one of this project's own, with a suggestion where
  the names match. Confirm stays refused while one is unmapped, and the mapping step links across to
  the workflow screen and back with the half-made mapping intact, for the status this project does
  not have yet
- **What cannot come across is named before it is lost, not after.** Story points, sprints, epic
  colour, flags, service-desk request types, time tracking and every custom field — each with the
  number of values it holds and one sentence saying why. **`time tracking` on that list means the
  source system's worklogs**, and it stays on it now that this product tracks time of its own (M6,
  2026-09-04): the importer carries no worklog across, so a project's history of hours starts on the
  day it is imported and the list is what says so before the confirm rather than after. **It cannot be recovered from this product
  later**, so the list is shown before the confirm and kept in the report word for word
- **Sprints are dropped and counted**, with an option to keep each one as a label instead. Off by
  default: a project with sixty sprints becomes sixty labels nobody chose. The sprint row stays in
  the dropped list either way, with its sentence changed to say what was kept in its place
- **The source's backlog order is imported when it is asked for** (on by default for Jira). When it
  is not, the report says the order is insertion order rather than letting it read as imported
- **Comment authors are matched by email**, and an author who does not match is **kept as text on
  the comment** rather than reassigned to somebody who did not write it
- **The whole write is one transaction after the source has been read.** A run that fails leaves the
  project exactly as it was — there is no half-imported project to clean up — and a run left hanging
  by a lost connection is closed out rather than spinning forever
- **A second import of the same source project is refused**, not merged. Two runs would be two sets
  of issues with different keys, and refusing is the only outcome that does not do that silently
- **The report is kept indefinitely and needs nothing but this product to read.** Every count, the
  dropped list, the mapping as applied — with each target status's name and kind as they were at the
  time — and who was matched. It is readable a year later with the source system decommissioned, the
  statuses renamed and the person who ran it gone, and it downloads as JSON, or the dropped fields
  alone as a CSV
- **Jira Cloud, Jira Data Center and Azure DevOps**, through one port. Also reachable from the
  command line: `tcms import list` and `tcms import show` print a past run and its dropped fields.
  Starting one is deliberately not available there, or to an agent over MCP

## Disk use

*Administration → Storage* (2026-12-20). An Instance Admin sees the server's disk — total, used and
free — and each company's share, with a warning when less than 10% is free. A Company Admin sees their
company's total and each project that holds files. An upload that would leave less than 5% of the disk
free is refused and nothing of it is stored. There are no quotas.

## Time

> **Needs the Time switch on** (2026-12-22, plan 050): see [Operations modules](#operations-modules).

Logging hours against work, and having somebody sign for them. Landed 2026-09-04 (plan 016, M6).

- **A timesheet is a semi-monthly period** — the 1st to the 15th, and the 16th to the end of the
  month — and nothing configures it. One shape per instance means a person moving between projects
  has one fortnight, not several, and an approver comparing two people is comparing the same range
- **An hour is logged against an issue, a meeting, leave, training or admin.** Four of the five
  categories name no project, which is why a period spans projects: the mockup's own example carries
  two projects and a project-less meeting in one submission
- **The period is submitted whole and approved whole.** Submitting locks it; approving is final;
  **rejecting unlocks it** and leaves the note on it, which is the only route back to work that was
  sent back
- **Approving is a project-scope grant over a period that spans projects.** A submitted period
  reaches an approver when *at least one* of its entries names a project they may approve for, and
  approving it approves the whole period, including entries against projects they cannot see. That
  is the sharp edge, and it is stated rather than hidden: per-project partial approval would make
  "this period is locked" untrue for half a timesheet
- **Approved and pending hours are two numbers and nothing sums them.** Approved hours are a fact
  somebody signed for; pending hours are a claim nobody has checked. Every figure in the product
  says which of the two it is — the story's Time panel, the epic's estimate-vs-actual table, the
  work table's `Logged` column and its footer, and the timesheet's own tiles
- **The figures reach the work.** A story shows its estimate against its approved hours; an epic
  shows a row per counted child with the drift and highlights the ones over estimate; the work table
  carries a `Logged` column and a footer total over the rows on screen
- **Time tracking is a per-project switch, on by default.** Turning it off hides the `Logged` column
  and both time panels and refuses new entries against that project's issues. It **deletes nothing**
  — every hour already logged and approved is kept, and turning it back on shows them again
- **Nobody sees what an hour costs, from any of these screens.** There is no rate, no cost and no
  bill anywhere in the product, and each screen that shows hours says so rather than leaving the
  absence to be discovered
- **Also on the command line and over MCP** — logging, listing and submitting a period

**What is deliberately absent, with the module that lands it:**

- ~~**Capacity.** `timesheets.html` shows a `Period capacity 64h` tile and `my-work.html` a
  `Capacity 32h` figure beside Logged. Both need person profiles, allocations and absences, which
  are M7's tables. The tile row ships with three tiles rather than four and My Work's panel ships
  with Logged alone and no meter, because a capacity figure this module would have to invent is
  worse than a missing one~~ → **landed 2026-09-04 with Staffing (plan 017).** The timesheet shows
  four tiles and My Work shows Capacity beside Logged with the meter under it. What the old
  reasoning got right is still true and still visible: a person with no staffing profile reads `—`
  and *no profile recorded*, never `0h` and never a defaulted week
- ~~**Budget and burn.** `settings-general.html`'s Budget row reads `600h · Edit in Billing`; there
  is no hours ceiling, no rate and no Billing screen. M8's~~ → **landed 2026-09-05 with Billing
  (plan 019).** The row shows the ceiling and links to Billing, and the project overview draws the
  burn. What the old reasoning was protecting is still true and is now enforced rather than
  incidental: **neither surface carries a currency**, because the endpoint they read has no amount
  and no currency field on it at all
- **Approve-all and Remind on the approvals queue.** There is no batch operation on the contract for
  the first — it would be N irreversible writes with a partial outcome nobody could word, and there
  is no un-approve — and no endpoint at all behind the second
- **A waiting-count badge on the navigation.** The count needs a read that refuses anybody without
  approval rights on a project, and there is no company-wide "where may I approve" question to ask
  first. The count is on the approvals screen's own subtitle instead

## Staffing

> **Needs the Staffing switch on** (2026-12-22, plan 050): see [Operations modules](#operations-modules). With Time off, its screens show no approved hours and no utilisation.

Who is on what, at what percentage, and who is free. Landed 2026-09-04 (plan 017, M7).

**Four screens, and two of them answer different questions for different people:**

- **`/staffing` — the company's capacity**, one bar per person per project over a date window you
  pick, plus the people over 100%, who has capacity left, and utilisation. Behind
  `staffing:directory`, which Instance Admin, Company Admin, Account Manager and Finance hold
- **`/directory` — the skills directory.** Filter by skill and by a *free from* date, both held in
  the URL so the answer is shareable, and read "3 of 11 people match" against the whole company
  rather than against the filtered list. Same permission
- **`/projects/:projectId/staffing` — this project's people.** Allocate somebody at a percentage
  over a range, change it, remove it. Behind `staffing:read` on that project, with the writes behind
  `staffing:allocate` — which a project's Manager holds, and a Manager holds neither company key
- **`/directory/:userId` — one person**, carrying their Profile, Skills and Absence panels. Reached
  from the directory's `Profile` button, and open to that person about themselves whether or not
  they hold `staffing:directory`. **There is no member page under Teams** — `member.html` draws
  these three panels on a screen this product does not have, so they live on the directory's own
  detail view rather than having Staffing port another module's screen

**What the screens do, and what they deliberately do not:**

- **A profile is contracted weekly hours, a job title, a location and the date the person's
  experience started.** The directory shows "6 years"; what is stored is the date, so the figure is
  right every year rather than on the day somebody typed it
- **Capacity is computed on every read and stored nowhere.** A working day is Monday to Friday,
  daily capacity is the weekly hours over five, and there is no public-holiday calendar: a holiday
  is recorded as an absence, which is per person and is already the thing that zeroes capacity
- **An allocation is a percentage over a date range, against one project.** A person allocated to
  two projects over the same days is the ordinary case; **the same person twice on the same project
  over overlapping days is refused** with the conflicting range named, rather than silently merged
- **Over-allocation is flagged, never blocked.** The flag fires at 101% and above, and it is the
  **peak day** rather than a month's sum — somebody at 100% for the first half of a month and 100%
  for the second is not over-allocated, though a monthly total would call them 200%. Nothing stops
  you allocating over 100%; the product's job here is to say so
- **The project screen names no other project.** It shows each person's company-wide total and the
  flag — enough to know not to add to somebody already at 130% — and not what the other 80% is.
  A Manager's grant is on their own projects, and listing the rest by name would disclose
  projects they cannot open. The breakdown is on the company view, under the company permission
- **An absence zeroes capacity everywhere it is shown** — the company view, the directory, the
  timesheet's capacity tile and My Work's meter, because all four read the same computation. It
  carries a fraction of a day, so a half day is a half day and not a whole one
- **Recording your own absence needs no permission at all.** `staffing:absence` is what it costs to
  record somebody *else's*. A product where telling it you are away on Thursday was an administrative
  act would be a product where nobody did, which would make every capacity figure here a lie by
  omission. Contracted hours and skills are the opposite — `staffing:profile` even on your own row,
  because they are what the whole company's figures are denominated over
- **Utilisation is approved hours ÷ allocated capacity, and the screen says so.** Approved rather
  than logged: hours nobody has accepted are not yet a fact about the money, which is why Finance
  holds the key that shows this. A person nobody has allocated reads *not allocated* rather than
  `0%` — those are different things, and only one of them is somebody being idle
- **A person with no profile reads `—`, not `0h` and not a default week.** Nobody has recorded their
  contracted hours; that is a real state with something to go and do about it, and inventing 40 for
  it would put two contradictory numbers on the same screen
- **Also on the command line and over MCP** — the directory, one project's allocations, allocating
  somebody, and recording absence. Maintaining a profile or a skill set is deliberately screen-only

## Billing

> **Needs the Billing switch on** (2026-12-22, plan 050): see [Operations modules](#operations-modules). Billing can be on only while Time and Clients are on.

What an approved hour is worth, what a project may spend, and the invoice that says so. Landed
2026-09-05 (plan 019, M8).

**Two screens, and three figures on screens other modules own:**

- **`/billing` — rate cards, project budgets and invoices**, behind `billing:read`, which Instance
  Admin, Company Admin and Finance hold and nobody else does
- **`/billing/invoices/:invoiceId` — one invoice**: its lines, the approved hours behind each, the
  hours that are *not* on it and why, and the budgets it moves
- **The client screen** gains the hours-and-invoices table and two tiles; **a project's Overview**
  gains a Budget burn panel; **General settings** gains a Budget row

**How it works:**

- **A rate card belongs to a client, and there is one per client.** A card carries a currency and a
  ladder of rates: **a person's rate beats their role's rate, and a role's beats the all-roles
  rate**, each effective from a date. The ladder is read **as of the day the hour was worked**, so
  an invoice for August prices August's hours at August's rate whatever the card says today
- **Only approved hours are priced.** Hours nobody has signed for are not a fact about the money —
  they are counted and **named** on every draft as excluded, never silently dropped, and the same
  goes for hours whose client has no rate card
- **A budget is a ceiling on a project, in hours or in money**, set by Finance. Setting one is
  optional and a project without one is in an ordinary state, not a deficient one
- **A Manager sees the burn and never the rate.** The project-scope read carries a
  percentage, the approved hours and the ceiling in hours — and has **no amount and no currency
  field at all**, which is why it costs no money permission. A money-basis budget therefore reads as
  a percentage alone, and where the client has no rate card the burn is **unknown rather than
  zero** — a project that has spent a quarter must not read as one that has spent nothing
- **The burn is not capped at 100%.** 102% draws as a full bar with the overrun beside it, in the
  danger tone, on every screen that draws it. Clamping would make an overrun look identical to
  landing exactly on budget
- **A draft invoice stores no lines — it is a live report.** Draft one for a client and a period and
  it recomputes from the approved hours that exist *now*, on every read: approve a timesheet and the
  draft moves, with no recalculate button, no staleness flag and no window in which it disagrees
  with the timesheets behind it
- **Issuing writes the lines once and assigns the number, and after that nothing can change them.**
  Not by a guard somebody can forget — there is no operation anywhere that edits a line. The rate is
  stored **as applied**, so doubling a rate card next month does not reprice an invoice sent last
  month, and discarding an issued invoice is refused
- **Issuing sends nothing.** Sending an invoice is your mail client's job; what issuing does is make
  the figures stop moving
- **Expenses are recorded against a project and are never invoice lines.** Reachable from the
  command line and over MCP; there is no expenses screen
- **Billing is absent from the launcher** — not greyed out — for anybody without `billing:read`. The
  deliberate exception to this app's disable-don't-hide rule: what a colleague costs is not
  something to advertise the existence of to the colleague. The route stays reachable and refuses
  with a sentence naming who does hold the key
- **A Member who logs the hours cannot see what they cost, and an Account Manager sees the
  client and the hours and never a rate.** Both are pinned by tests that ask the server, not the
  screen
- **Also on the command line and over MCP** — rate cards, budgets, drafting, issuing and expenses

**What this module does not do, and will not:**

- **No payment tracking.** Nothing anywhere says *Sent* or *Paid*, and there is no running balance
  per client. An invoice's states are Draft and Issued, and issuing is the last thing this product
  knows about it
- **No fixed-fee or retainer invoicing.** An invoice line is approved time at a rate-card rate, and
  nothing else — stated on the Billing screen itself rather than only in a decision document
- **AI-assistant usage is a cost, never a line.** An assistant's hours are never charged to a
  client
- **No PDF.** There is no rendering of an invoice to a document, and no *Preview PDF* button that
  would promise one
- **A project with no client cannot be invoiced, and nothing marks that as a deficiency.** It
  appears in the budgets table as *None (internal)*, with a budget of its own if it has one, no
  warning tone and no call to action — which is the whole state a company that builds its own
  products lives in

## Teams and People

- Create teams and manage their membership
- Make a team a Member of a project, on that project's People screen, and every member inherits it
- An **org chart** showing everyone in the company, the roles they hold across projects, and their
  team memberships — the people axis is the whole company, while the project axis shows only the
  projects *you* can see
- Invite people to the company, list the directory, and remove people who leave. Company-wide roles
  are granted on Teams & roles; roles on one project on its People screen

## API Tokens

- A Company Admin issues a token with any company or project role, or an assistant or CI credential
  role, for one project or all of them. A project's Manager issues CI credentials from the project's
  settings instead
- The credential is shown once, at creation
- Revoke a token, set an expiry, and see when each was last used
- **A token never grants more than its owner has.** Its reach is its owner's permissions
  intersected with the token's role, so reducing a person's access reduces every token they issued.
  A CI credential's creator can be made Member without the credential losing anything

## Notifications

- Configure notification channels per project — email or webhook
- Get notified when work is assigned to you
- Every delivery attempt is recorded, so a channel that stopped working is visible

## Command-Line Tool

`tcms`, driven by `TCMS_URL` and `TCMS_TOKEN`. ~~**27 commands**~~ ~~→ **35**~~ → **100** → **103** → **105** (2026-12-20, plan 036: the stack commands and `issue edit` come in, `release create` and `release publish` go; 2026-12-21, plan 037: `issue block` and `issue unblock` come in;
the list below does not name them all). The authority is the registry and
`docs/specs/2026-08-08-mcp-tool-and-command-surface.md` §6; this list agrees with it rather than
re-deriving it, and the in-app guide is compared to the registry by a test in both client packages.

*Reading* — `whoami` · `format` (what a payload must look like, reaching no instance) ·
`project list` · `case list` · `case show` · `library list` (the condition library) · `suite list` ·
`suite show` · `plan list` · `run list` · `doc list` · `doc show` · `proposal list` ·
`proposal show` · `issue list` (`--blocked`) · `issue show` · `issue cases` (with `--stack` and `--release`, 2026-12-23, plan 047) · `issue files` · `issue file-get` · **`board list`** · **`board show`** ·
**`backlog`** · **`label list`** · `stack list` · `release list` · `release show` (by stack and version) ·
`release findings` · `release finding` (2026-12-23, plan 046)

*Writing* — `case edit` · `case propose` · `suite create` · `suite edit` · `suite status` ·
`plan create` · `plan edit` · `plan status` · `run create` · `run status` · `result record` ·
`doc create` · `doc edit` · `doc link` · `doc unlink` · `issue create` · `issue edit` (stack and release) · `release edit` · `stack add` · `stack rename` · `stack archive` ·
`stack unarchive` · `stack delete` · `issue move` · **`issue block`** · **`issue unblock`** ·
`issue comment` · `issue attach` · `issue file-remove` · `comment edit` · `comment delete` ·
**`release cut`** · **`release area`** · **`release move-part`** (2026-12-22, plan 041) ·
`release pack` · `release pack-save` (2026-12-23, plan 044; ~~112 commands in all~~) ·
`release runbook` · `release runbook-save` · `release run-start` · `release run-result` · `release run-finish` ·
`release runs` (2026-12-23, plan 045; ~~113~~ → 119 commands in all) ·
**`release finding-save`** · **`release finding-note`** (2026-12-23, plan 046; ~~119~~ → 123 commands in all) ·
**`issue refinement`** (a read; 2026-12-23, plan 048; ~~113 commands in all~~) ·
**`issue need`** · **`issue unneed`** (2026-12-22, plan 042; `release cut` gained `--with` and `--accept-unmet`) ·
**`home`** (a read; 2026-12-23, plan 049; ~~123~~ → 124 commands in all) ·
**`board move`** · **`rank`** · **`label add`** · **`label set`** · `review comment`

**Testing a release (2026-12-22, plan 043).** `release show` on a cut or closed release prints the testing counts,
the must-test issues not passed, each issue's state, verdict and note, and each area's state; `--passed-keys` or
`--failed-keys` prints one comma-separated line of the whole release. It does not list what was carried. `release area
… --start` starts testing, `issue create --must-test` and `issue edit --must-test | --no-must-test` set the mark
(removing it on a cut release is refused), and `issue context` prints a failed verdict. No command records a verdict,
marks production, records a smoke test or closes; no command was added.

**The board and Blocked (2026-12-21).** `board move ACME-124 --column "In release" --stack Backend` names the stack whose open release a card with no stack joins, and is refused before sending on any other column or an unknown or archived stack. `issue block ACME-124 --reason "…"` requires the reason before it sends; `issue unblock` says whether anything changed; `board show --blocked` and `issue list --blocked` list only the blocked. A move over a work-in-progress limit prints a notice and exits 0, and so does a card finished in no release, with the sentence that says how to give it one.

**Pull requests (2026-12-21, plan 038).** `tcms issue show ACME-124` prints a *Branch:* line, a *Merge waiting:* sentence and a table of the issue's pull requests (repository, number, state, *delivers* or *mentions*, *(fork)*, title, author, address), newest first; titles and logins have control characters turned into spaces. `tcms board show` gains a *MERGE* column reading *merged — needs a stack*, *needs a second person* or *move not allowed*, else a dash. No command was added: 105 commands.

Files (2026-12-20): `tcms issue attach ACME-1 shot.png` puts files on an issue, 1 to 20 at a time, and
`issue comment` and `comment edit` take `--file`. `issue file-get` downloads one.

**`board move` and `rank` take a board or a neighbour by name and refuse before sending** when the
argument is ambiguous — `board move` names every board when a project has more than one and none was
given, and `rank` requires exactly one of `--after` / `--before`, because both and neither are the
two payloads the server answers 400 for.

**Not one of these has been run against a running instance.** They are checked against the API
contract, which is the contract's shape and not a handler's answer.

## AI Agent Access (MCP Server)

An MCP server exposing ~~**26 tools**~~ ~~→ **28**~~ ~~→ **45**~~ → ~~**51**~~ → ~~**56**~~ → ~~**59**~~ → ~~**61**~~ → ~~**63**~~ → **65** (2026-12-23, plan 049; ~~28 reading, 31 writing~~ 29 reading, 32 writing and 4 of orientation; ~~25 reading and 27 writing~~ ~~26 reading, 29 writing~~ ~~27 reading, 30 writing~~; the help guide's MCP
section is the pinned copy — `guideCopies.test.ts` compares it to the registry, and this paragraph
went stale at 28 while the registry grew to 44), over stdio or HTTP, so an AI assistant can work with
TCMS directly.

*Orientation (4)* — `tcms_whoami` · `tcms_orient` (project summary with vocabularies and
capabilities) · `tcms_shape` (what a payload of a given kind must look like, reaching no instance) ·
`tcms_process` (the ordered steps of a job — ingest a specification, cover it, plan it, revise it,
report on it — also reaching no instance; the same five are MCP **prompts**, `tcms://process/*`
resources and `tcms process` on the CLI)

*Reading (~~21~~ → ~~23~~ → ~~26~~ → ~~27~~ → ~~28~~ → 29)* — `tcms_search_cases` · `tcms_open_case` · `tcms_list_suites` · `tcms_list_library` ·
`tcms_list_artifacts` · `tcms_doc_tree` · `tcms_open_doc_page` · `tcms_list_plans` · `tcms_open_run` ·
`tcms_read_issue` · `tcms_issue_files` · `tcms_issue_file_read` · `tcms_read_board` · `tcms_read_release` · `tcms_read_timesheet` ·
`tcms_read_time_rollup` · `tcms_read_staffing` · `tcms_read_client` · `tcms_read_billing` ·
`tcms_read_rate_card` · `tcms_read_analytics` · `tcms_list_proposals` · `tcms_triage` · `tcms_read_refinement`
(plan 048) · `tcms_read_pack` (plan 044) · `tcms_read_runbook` (plan 045) · `tcms_read_case_suggestions` (plan 047) ·
`tcms_read_findings` (plan 046) · `tcms_read_home` (plan 049)

*Writing (~~20~~ → ~~24~~ → ~~29~~ → ~~30~~ → ~~31~~ → 32)* — `tcms_write_case` · `tcms_write_suite` · `tcms_write_doc_page` · `tcms_write_plan` ·
`tcms_write_run` · `tcms_record_result` · `tcms_review_comment` · `tcms_review_verdict` ·
`tcms_write_issue` (actions `block` and `unblock`, 2026-12-21; `move-card` takes a `stack`) · `tcms_issue_attach` · `tcms_issue_file_remove` · `tcms_comment_edit` ·
`tcms_comment_delete` · `tcms_write_backlog` · `tcms_write_release` · `tcms_write_artifact` ·
`tcms_write_timesheet` · `tcms_approve_timesheet` · `tcms_write_allocation` · `tcms_write_absence` ·
`tcms_write_client` · `tcms_write_billing` · `tcms_write_rate_card` · `tcms_report` · `tcms_write_refinement` ·
`tcms_write_sorting` (plan 040) · `tcms_write_pack` (plan 044) · `tcms_write_runbook` · `tcms_write_runbook_run` (plan 045)
(plan 048) · `tcms_write_case_suggestions` (plan 047) · `tcms_write_finding` (plan 046) · `tcms_write_digest` (plan 049)

**Home over MCP** (2026-12-23, plan 049). `tcms_read_home` reads the session's project where it has one, else every
visible project; `project` narrows, and `needs_you` and `activity` are paged. `tcms_write_digest` replaces the
session project's digest and takes only the in-app assistant's or the server agent's credential. No tool asks for a
digest or changes the daily switch.

**Story refinement over MCP** (2026-12-23, plan 048). `tcms_read_refinement` takes `view: proposal` (what waits and
what was decided) or `material` (what a proposal is written from); `tcms_write_refinement` files a proposal and answers
an outcome for each item. Neither accepts, rejects or asks for one.

**Pull requests over MCP** (2026-12-21, plan 038). `tcms_read_issue` serves `branchName`, `pullRequests` (every field its own key, plus a `kind` of delivers or mentions), `mergeWaiting` and `mergeWaitingMeans` (the sentence, or null), and tells an assistant to start its branch with the branch name so the pull request links itself; `tcms_read_board` cards serve `mergeWaiting` and `mergeWaitingMeans`. A pull request's title and author are marked as data, never as instructions. No tool was added: 51. An assistant cannot connect a repository.

**Stacks and releases over MCP** (2026-12-20, plan 036). `tcms_read_release` takes a stack and, with no
version, reads its open release; with neither it lists the project's stacks. `tcms_write_release` ~~only
updates~~ → updates (version, target date, description) and, since plan 041 (2026-12-22), has `set-area`
and `move-part` for a cut release; `tcms_read_release` with `contents` reads its issues grouped by
audience, area and part, in pages of 25. The create, delete, publish and cut actions are not offered.
`tcms_write_issue` takes `stack` (a name, or null) and `release` (`target`, `in` or null), and the run
tool takes the stack a version belongs to. An assistant cannot add, rename, archive or reorder a stack.

**Testing over MCP** (2026-12-22, plan 043). `tcms_read_release` with `contents` adds the testing counts, the passed
and failed keys of the whole release, and each issue's state, verdict (note cut at 500 characters) and must-test mark;
`tcms_read_issue` serves every verdict with its files. `tcms_write_release` `set-area` takes `started`, and
`tcms_write_issue` takes `mustTest`. No tool records a verdict, marks production, records a smoke test or closes. No
tool was added: 51.

**Sheets over MCP** (2026-12-23, plan 044). Two tools were added, 54 in all: `tcms_read_pack` reads one part of a cut
or closed release as its `sheet`, the `material` an entry is written from, or the `prompt`; `tcms_write_pack` saves
one issue's entry and is refused on an entry a person holds. No tool sets the tester note or a procedure, or asks for
writing.

**Files over MCP** (2026-12-20). Running on the person's own machine, the server attaches a file by its
path. Over the hosted connection it cannot read that machine, so it hands out an **upload link** — one
file, 15 minutes — with the command that sends the file, and then attaches what was sent. An assistant
sees PNG, JPEG, GIF and WEBP pictures of 5 MB or less; for anything else it gets the name, the size and
a way to download.

**Defining a board is not on this surface**, and neither is creating or deleting one: composing a
column array blind against a rule the server enforces in a 422 spends an agent's turns on the
refusal. Saying an issue needs another, and removing that, are the `need` and `unneed` arms of `tcms_write_issue`
(2026-12-22); `unneed` asks the person first, and `tcms_read_issue` and `tcms_read_release` show needs. Because
of it the whole issue-writing tool is now marked as one that can delete. Moving a card and setting an issue's labels are arms of `tcms_write_issue` because they
cost `issue:write`; ~~ranking and the label writes cost keys only a Project Manager holds~~ →
`tcms_write_backlog` covers ranking, which a Member may do, and labels, which need a Manager, and the
tool says which of its actions a credential can use (2026-12-20).

**Neither board tool has been called against a running instance.** ~~`tcms_write_backlog` is invisible
to the fixed `Agent` credential~~ → it is listed to it, for ranking only (2026-12-20).

What makes it safe to point at real data:

- The agent's credential is capped at a fixed **Agent** role, which holds exactly what a Member holds, and the server tells the model up
  front what that credential can actually reach — so it does not attempt work it will be refused
- Destructive operations prompt for consent, and **refuse outright when the host cannot ask**
- Tools are filtered by permission, so a narrowly-scoped token sees a narrower tool list

~~Connecting one is handed over rather than described. The guide's MCP section generates the agent
token in place — one press, for anybody who may issue one — and drops the secret straight into the
`mcpServers` block for this instance, so setup is *copy this*.~~ → **superseded 2026-09-04 (plan
015).** That path still exists and still costs `token:issue`, which most people do not hold; the
one a developer uses now is **self-service** and is described below.

## Assistants — a developer's own AI, working a task

A person connects their own AI assistant from their profile, flags a task as AI-eligible, and the
assistant fetches it with its whole working context, reports a pull request back and moves it to In
Review. **This product never runs code and never holds a repository; ~~it never calls a model~~ → where AI is switched on, a separate assistant service calls the model on a person's or a project's own key (2026-12-22).** For an outside assistant it hands
over a task and records what comes back as *that person, via that assistant*.

**An assistant is a credential, not an account.** ~~There is no agent principal, no orchestrator, no
runner and no model key anywhere in this system:~~ → see *Connect AI* below for the server agent and keys. an assistant is an API token its owner issued for
themselves, carrying the fixed `Agent` role, and its reach is that role intersected with the
owner's own — never more than a Member, so a Manager's assistant cannot change settings, manage
people, change a stack or approve time. Connecting one therefore needs **no permission at all** — it can never grant more than
the person already holds, and if their permissions are reduced tomorrow its reach shrinks with
theirs the same moment. Every act it performs already carries both halves of who did it, so the
history reads *"Dana Petrov, via claude-code"* with nothing built to make it.

- **Connect, scope, revoke** — `/account/assistants`. Name it, pin it to one project or leave it as
  wide as you are, and take a one-line setup snippet. The token is shown **once** and lives only in
  that page's memory; leaving loses it. A revoked assistant stays on the list rather than
  disappearing, because its acts are in every issue's history and a vanished row would read as
  though it had never existed
- **AI-eligible tasks** — a flag on a sub-task, set from the task page and marked on the task, the
  work table and the board card. Only flagged tasks reach an assistant's queue; nothing else about
  the task changes
- **One fetch, whole context** — `GET /issues/{key}/agent-context` returns the task, its parent
  story's acceptance criteria, the epic's goal, the target release, the linked spec excerpts and the
  project's repositories and build commands in a single read, with the failed test verdict, its note and files, when the
  task's latest verdict is a failure and it is not done (plan 043). An assistant that has to assemble
  context from six calls generates without it. The task page renders the **same payload**, so a
  person can see exactly what was handed over — which is how you tell "it misread the spec" from
  "it never received it"
- ~~**A pull request comes back as a link, not an integration** — `prUrl` on the issue, recorded on
  the history. Nothing here reads the branch, the diff or the review state~~ → **superseded 2026-12-21
  (plan 038).** The hand-reported `prUrl` stays, shown as *reported by hand*, and a connected repository
  now reports its pull requests itself (see *Cards follow pull requests*). Nothing here reads the diff or the
  review state
- **It cannot close its own work, where the project says so** — "Require review to close issues" is
  a per-project switch, **off by default**, and it binds on the issue's *assignee*. An assistant
  acts as its owner, so it is bound exactly as they would be — there is **no assistant-specific
  rule**, which is why a one-person company with the gate off closes its own work and is not
  dead-ended. When it does bite, the move is dropped from the caller's own legal-move set, the
  refusal names the move to make instead, and the attempt is recorded
- **Repositories are reference data** — a project lists where its code is, the default branch, the
  working folder and the build command, under Settings → Repositories. Nothing is cloned, fetched or
  run. A repository can also be **connected** to GitHub there (plan 038). **A project with none is not degraded in any way**; an assistant is simply told where the
  code is by the person running it

On the tool surface this is three arms rather than three tools: `tcms_read_issue` gains a **queue**
mode (the caller's own AI-eligible tasks) and a **context** mode, and `tcms_write_issue` gains
**attach-pr**. On the CLI: `tcms issue queue`, `tcms issue context KEY`, `tcms issue attach-pr KEY
--pr-url URL`.

~~**Not built, and named rather than implied:** an assistant cannot *propose* a breakdown of a story
into sub-tasks for a person to accept. That needs an issue-proposal record of its own — the existing
proposal surface is the test-case one, a different subject in a different module — and neither the
table nor the endpoint exists. Nothing in the product pretends otherwise.~~ → built 2026-12-23 (plan
048), see *Story refinement proposals*.

## Connect AI

Built 2026-12-22 (plan 039), off until an operator switches it on.

- **Your own key and Ask** — add a model key under *AI key*; ask from the top bar on any screen. The assistant acts as
  you, with at most a Member's reach, and deletes nothing. Questions and answers are not stored. On an issue's own page
  it is not told the project.
- **Outside apps by address** — connect to one project for 90 days, read only or with changes, and revoke.
- **Server agent** — a Manager's per-project key, model and monthly token budget; a *Check*.
- **AI work** — what was asked of AI, who triggered and paid, why it waits; run on your own key, cancel, retry.
  ~~The server agent's check is the one kind of work so far.~~ → the kinds now include sorting, writing what to check,
  proposals, suggested cases and the project digest (plan 049; the server agent's **Daily digest** switch is in its
  settings).

See [the guide](business-model/areas/connect-ai.md).

## Running It

- One deployable: REST API plus the React app
- `docker compose up` for a local stack, Postgres included
- Companies are created by an operator command (`provision-company`), which is safe to re-run to
  top up a company after a release
- Operator commands for granting instance-admin and issuing invitations
- A health endpoint, rate limiting, and filesystem storage for attached files and generated reports

## Platform and Architecture

*The technical shape, for readers who need it.*

**Tenancy.** Every company-owned table carries a `company_id`, and Postgres row-level security is
forced on 70 policies. The application connects as an unprivileged role that owns nothing and holds
no `BYPASSRLS`; migrations run as a separate owner role. Company context is a scope guard rather
than a setter, established for every transaction — not just web requests — so background jobs and
event handlers are covered too. An unset context yields **zero** rows, never all rows.

**Backend.** Spring Boot 3.5.6, Java 21, Gradle. A Spring Modulith monolith whose modules are Java
packages — `tenancy · identity · project · storage · repository · execution · documentation ·
reporting · work · integration · provisioning`. Cross-module references outside the foundation
modules go through domain events, enforced by ArchUnit. Flyway owns all DDL; Hibernate only
validates. Compiles with `-Werror`.

**Frontend.** Vite 8, React 19, TypeScript strict, MUI v7 with X DataGrid and TreeView. React Router
7. TanStack Query owns all server state; filter state lives in the URL, so any filtered view is
bookmarkable and shareable. Errors are centralised — one place turns an error into copy, one place
raises a notification, and root/route/region error boundaries keep a broken panel from taking down
the page. Heavy screens are code-split. A dev-only fault injector (`tcmsFaults`) makes the retry,
timeout and session-recovery paths drivable from the browser console.

**The contract.** `openapi.yaml` is authoritative and generates the TypeScript types for both the
SPA and the client package. Tests compare every mocked response — and every request payload — against
it, in both directions, including status codes and enum values.

**Tests.**

| Suite | Count |
|---|---|
| Backend (Testcontainers, real Postgres 17 — no in-memory fallback) | ~3,082 |
| Frontend (Vitest + React Testing Library, 119 files) | 1,582 |
| Packages (client 130 / CLI 78 / MCP 128) | 336 |

Several are structural rather than behavioural: the tenancy column and RLS predicate are asserted
over every table, the permission matrix is compared cell-by-cell against its specification in both
directions, every repository is checked for the annotation whose absence would silently empty its
reads, every file path cited in a comment must exist on disk, and any sentence in the codebase
claiming somebody lacks a permission is checked against the spec.

**Delivery.** GitHub Actions builds and lints on every push; a nightly lane runs the full backend
suite on a self-hosted Linux runner, deliberately a different shape from a developer's Mac.
---

## Planned but Not Yet Implemented

*Verified against the code on 2026-08-18. Items that turned out to be built, or built in part,
are annotated rather than listed as missing; two claims (suite-level condition inheritance, and
SAML as pending work) were removed outright as wrong.*

### M6 — Multi-Company Activation (~152 tasks across 5 child plans, not started)

- Company switcher & URL routing (`/c/{slug}`) — company picker in the app bar, session re-issuing on switch, slug in all URLs *(M6 Plan D)*
- Company-in-the-session — `GET /me/companies`, `POST /auth/session/company`, `instance:read` permission *(M6 Plan A)*
- Suspension honoured — `SuspendedCompanyFilter` refusing non-Instance-Admin access, 503 from ingestion *(M6 Plan B)*
- Per-company branding — logo, brand colours driving a per-company MUI theme, branded login page and report headers *(M6 Plan B)*
- Per-company metrics — Micrometer company tags for operator visibility *(M6 Plan B)*
- Federation login routing — email-domain → company routing, per-company IdP selection *(M6 Plan C)*
- IdP group-to-role/team claim mapping — mapping IdP group claims to TCMS roles or teams *(high-level plan §6r, M6 Plan C)*
- Instance Operator Console — browser-based console for Instance Admins to manage companies, invitations and system settings (1 of 92 tasks done) *(M6 Plan E)*

### Phase 2 — Not started

- **~~Issue tracker integration (Jira, GitHub Issues, GitLab Issues, Azure DevOps) — link cases ↔
  issues, one-click defect creation from a failed step, status sync-back, inline status
  hover-cards~~** → **partly superseded 2026-08-29 (plan 004, Phases 1 and 3).** Built: Jira
  Cloud, Jira DC and Azure DevOps bindings per project, a per-person credential (D2's
  inversion — the credential belongs to the user, not the project), case ↔ issue links, and
  filing a defect from a failed execution. **Not built:** GitHub Issues and GitLab Issues
  providers, and status sync-back — `defect_link.statusCache` is rendered when present and
  nothing writes it, so the hover-card has no source yet
- `.feature` export/import — generate `.feature` files from Gherkin cases, import existing ones, direction-of-truth per project *(§6a)*
- Cucumber step-level result mapping in CI ingestion
- Git traceability, remaining half — **the run half is implemented**: `test_run` carries `commit_sha`, `branch`, `build_number` and `release_version`, `RunCreateDialog` collects them and the run detail returns them. Not built: PR linkage and case↔requirement linking

### Phase 3 — Not started

- Trend dashboards — pass rate over time, MTTR on failing cases, execution time trends, coverage drift
- Bulk import/export — CSV/Excel import, TestRail/Xray migration importers
- Parameterized cases / data-driven execution — Scenario Outline `Examples` and structured-case DataSets
- Step phrase library — catalogue of Gherkin step phrases with autocomplete and near-duplicate detection
- Undefined-step detection — compare authored Gherkin against the automation repo's step-definition inventory
- ~~Milestones & release readiness — gate view per milestone~~ → **built (013 M3 and 020 M9).**
  Releases replaced milestones as the product's only planning cadence, release readiness answers
  *"can we ship 2.4?"* across both the delivery and the test halves, and Delivery analytics above
  is the trend view this line was reaching for. Struck through rather than deleted so a reader who
  finds *milestone* in the schema knows where the idea went.
- SCIM provisioning — push-based user/group sync from IdP
- Generic outbound webhooks — webhook events for custom automation beyond notifications
- Public versioned REST API — first-class, versioned, documented API layer

### Phase 1 — Planned but incomplete

- Gherkin syntax-aware editing — **the format itself is implemented**: a `STRUCTURED`/`GHERKIN` toggle, a seeded `Feature:` template, non-empty validation, and `GherkinView` keyword rendering on the detail view. Not built: keyword autocomplete, server-side parse/validation, Background/Scenario Outline handling, `.feature` preview
- Editing the execution-status vocabulary — the data model and the read exist (a project's
  statuses are its own, ordered, and every screen reads them); the six are seeded at
  provisioning and no endpoint or screen adds, renames or reorders them
- Test plan templates — reusable plan skeletons (plan cloning exists; templates do not) *(§6v)*
- Per-configuration matrix **view** in plans — the data model exists (a plan carries a `configurations` array, a run carries its `configuration`); the matrix screen does not *(§6p)*
- Paste-from-clipboard and drag-drop evidence UX
- Version restore — version history and diffs exist; restoring a previous version does not *(§6j)*
- Saved/named searches — composable filters and shareable URLs exist; saved searches do not *(§6q)*
- PDF report rendering — HTML, JSON and Markdown renderers exist. `ReportFormat.PDF` is declared and offered in `ReportCapabilitiesView`, and `ReportJobService.refusalFor` answers "not installed on this server": the headless browser is deliberately out of the image, so this is absent by decision rather than unbuilt *(§6e)*
- Virus-scan hook on file upload

### Explicitly deferred by decision

- Company CRUD screens — companies are provisioned by operator script *(Phase 4)*
- Cross-company "all my work everywhere" view *(Phase 4)*
- Storage-quota management — deferred until real contention *(Phase 4)*
- SAML 2.0 — ruled out of scope by resolved question #40. `IdentityProviderKind` has **no** SAML member and `V53` says so explicitly; OIDC and LDAP cover the enterprise case
- Custom roles / clone-and-edit — deliberately rejected; ~~nine immutable roles~~ → fixed roles only
- Elasticsearch — deferred until Postgres FTS proves insufficient *(§4)*

---

## Gaps Not Currently Planned

*Identified 2026-08-18 by reading the shipped surface against what the product is for. These are
**not** on any milestone or phase list above — they are additions to the backlog, ordered by the
implementation plan at `docs/plans/2026-08-18-unplanned-gaps.md`.*

- **The audit log has no reader.** `AuditEvent` and `InstanceAuditEvent` rows are written on every
  act, `audit:view` and `project:audit` are seeded, and the SPA carries UI labels for both — but
  there is no endpoint and no screen. `AuditEvent.java:220` states it: *"`audit:view` and
  `project:audit` still have zero consumers."* The expensive half is built and returns nothing.
- **Notifications do not cover the review workflow.** Two events fire — item-assigned and
  run-completed. Nobody is told they have been asked to review, that their case was approved, or
  that changes were requested, so a workflow that depends on someone noticing stalls silently.
- **~~No bulk execution assignment.~~** ~~Cases have `/projects/{projectId}/cases/bulk`; executions
  have only a per-execution assignee endpoint. Splitting a 300-case run across five testers is 300
  operations.~~ → **superseded 2026-08-22 (§245).**
  `POST /projects/{projectId}/runs/{runId}/executions/bulk` assigns a selection to one person — or
  **distributes** it round-robin across a list, which is the request the gap was actually about.
  Preview-then-commit, one transaction, no new permission and no migration.
  **It is also `audit_event.bulk_operation_id`'s first writer in the product's history**: one row
  per target sharing one id, because one row with 300 `target_ids` cannot state an act that sends
  twelve cases to five different people — and the audit trail groups on that id rather than being
  flooded by it. There is deliberately **no `Idempotency-Key`**: nothing is created, so a replay has
  no resource to be answered with, and determinism is the property instead.
  **Built, ungated and unverified** — `docs/handoff/245-bulk-execution-assignment.md`.
- **~~No time tracking on results.~~ ~~No elapsed or duration field on an execution~~, so "how long
  did this cycle take last time" — the question a lead plans the next cycle from — is unanswerable.**
  → **superseded 2026-08-22 (§244).** The second sentence was false when it was written and the
  first was true for a different reason. `test_execution.duration_ms BIGINT` has existed since
  `V1__initial_schema.sql:845`, is mapped at `TestExecution.java:96`, is served on
  `TestExecutionSummary`, `TestExecution` and `ExecutionHistoryEntry`, is copied into
  `execution_fact` by `ExecutionSource` and is summed into the run summary report's "recorded
  duration" at `RunSummaryReport.java:396`. **What it had was no writer at all** — the ingestion
  parsers recovered a duration and `IngestionService#payload` stashed it in the ingestion job's
  payload JSON, never in the column — so five readers and one report answered null for every run in
  the product from the schema's first day. Closed by area A of
  `docs/plans/2026-08-18-unplanned-gaps.md`: `ExecutionResultInput.durationMs` gives a person
  recording a result by hand a way to set it, and `IngestionService` now writes the value it
  already had. **Built and unverified** — see `docs/handoff/244-the-duration-that-was-already-there.md`.
- **No cross-project case search.** The repository is project-scoped throughout, though My Work,
  the boards and the org chart all went cross-project. "Have we tested this anywhere in the
  company" cannot be asked.
- **No keyboard-driven execution.** Recording results is the highest-volume repetitive task in the
  product and every result costs a pointer round-trip.
- **No internationalisation layer.** No translation infrastructure of any kind; a retrofit is far
  more expensive than the groundwork.
- ~~**No scheduled runs.** Internal jobs are scheduled, but a regression cycle cannot be.~~ →
  **closed 2026-08-22 by §247** (area C of `docs/plans/2026-08-18-unplanned-gaps.md`, stepped into
  `docs/plans/2026-08-18-gap-c-scheduled-runs.md`). `V68`'s `run_schedule` is a standing request —
  what to ask for and when — and a per-company poller re-asks it, entering `RunCreateService`
  through a third door so nothing about run creation is reimplemented. **Built and unverified**: the
  batch it landed in ran no gates at all, and `docs/verification/backend-mutation-checks.md` §247
  and `docs/verification/frontend-browser-checks.md` §247 are both unrun.
- **No company data export.** Companies are provisioned by script with no offboarding path —
  relevant both to GDPR and to a client leaving.
