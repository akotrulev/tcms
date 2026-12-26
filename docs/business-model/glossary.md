# Glossary

**Created:** 2026-08-03 · canonical terms for the business model.
Authoritative source for names/scopes: `docs/specs/2026-07-30-tcms-roles-permissions-naming.md`
— referenced here rather than restated in full.

- **Instance** — one deployment of the product, run by an operator.
- **Company** — a separate client organisation; the hard isolation boundary. Never call this a
  "tenant" in business-facing text — the product's own vocabulary is "company."
- **Project** — one whole client product or engagement under test. **Not** a feature area — a
  common misreading the spec explicitly warns against. "Payments" is an Area or a suite
  folder, never a project.
- **Suite** — a folder in a project's test-case tree.
- ~~**Feature (classification)** — a project-owned, hierarchical classification axis~~ → **Area**
  (plan 040): one flat list per project, distinct from a suite folder. See *Area* below.
- **Test Type / Test Level / Execution Phase** — company-wide classification vocabularies,
  shared across a client's projects so they stay comparable to each other.
- **Display key** (`TC-1`, `TS-1`, `TP-1`, `TR-1`, `DOC-1`) — a human-facing, company-scoped
  sequential id. Never appears in an API path (only the UUID does), specifically so it can't be
  used to guess or enumerate content.
- **Lifecycle status** (of a case or a suite) — DRAFT / IN_REVIEW / APPROVED / DEPRECATED. See
  ENT-001.
- **Plan status** — DRAFT / IN_REVIEW / APPROVED / ACTIVE / CLOSED. See ENT-002. Distinct from a
  case/suite's lifecycle status — a plan additionally has an *execution* phase the others don't.
- **Run status** — NOT_STARTED / IN_PROGRESS / COMPLETED / ABORTED. See ENT-003. "Closed" means
  COMPLETED or ABORTED; there is deliberately no separate "CLOSED" value.
- **Review standing** — OUTSIDE_REVIEW / IN_REVIEW / APPROVED; the review record's own read on a
  subject, derived from (not independent of) the subject's own lifecycle/plan status. See
  ENT-004.
- **Grant** — a role assignment to a user or a team, at SYSTEM, COMPANY, or PROJECT scope. See
  DEC-001.
- **Qualifier** (ALL / OWN / PLAN_SCOPE) — restricts *which rows* a held permission covers, not
  whether it's held.
- **Company Member baseline** — the automatic, non-assignable, non-revocable `company:read`
  every member gets on joining a company.
- **Automation Service** — the non-human role attached to a CI/API token, never a person. Shown as
  **CI credential** on screens, except the **API tokens** screen, which shows the code name.
- **Evidence** — a file (typically a screenshot) attached to a recorded execution result.
- **Artifact** — a registered reference to an external document relevant to a project or one
  plan (not a document store in itself — see AREA-006's open question).

## Settled 2026-11-28 — system plan 024 interview

Each term was stated or chosen by the product owner in the `/product:plan-system` interview of
2026-11-28. Built so far: the two project roles (plan 034, 2026-12-20). The rest is not built yet.

- **Manager** — the person on a project who changes its settings and adds or removes its people.
  One of the two project roles. Called `Manager` in code (role; `Role.ManagerId`). Avoid: Project
  Manager, Test Lead, project admin.
- **Member** — anyone on a project. A Member may do everything in the project except what is a
  Manager's. One of the two project roles. Called `Member` in code (role; `Role.MemberId`). Avoid:
  Test Engineer, Viewer, contributor.
- **Area** — one of a project's functional areas (`Payments`, `Onboarding`). One list per project,
  used by issues, test cases and the sections of a cut release, so the three line up. Built (plan 040)
  for issues and test cases; called `area` in code (classification dimension).
  ~~Feature (classification)~~ → Area: the existing case classification becomes this list.
  Avoid: Feature (classification), functional area, component, section.
- **Audience** — who a change reaches: customer facing, operator facing or internal. Carried by an
  issue and used to group a cut release. Built (plan 040); called `audience` in code. Avoid: level.
- **Stack** — one separately released part of a project's product (`Backend`, `Frontend`,
  `Mobile`). A project configures its own list; every buildable issue carries exactly one, and
  each stack has exactly one open release at a time. Avoid: component, platform, track.
- **Release state** — Open (collecting issues as their work merges; on the dev environment) →
  Cut (list fixed; tested on stage) → Closed (in production and its smoke test passed).
  Avoid: Planned, Released. ~~(the two states the code has today)~~ → the code has Open, Cut and Closed (`ReleaseStatus`, plan 036); ~~only Open is reachable until F8 and F10~~ → Open and Cut are reached on the screens (plan 041), ~~Closed only by an import until F10~~ → Closed too, from a cut release in production, or by an import (plan 043).
- **Release cut** — the moment one stack's open release has its list of issues fixed and is handed
  to testing; the stack's next release opens at the same moment.
  ~~The list is the issues assigned beforehand plus the finished ones a person confirms~~ →
  the list is whatever the open release holds, because an issue joins it when its work merges.
  Avoid: release freeze, code freeze. Built (plan 041); called `cut` in code (`cutRelease`, permission `release:cut`, `release.cut_at`, `release.cut_by`). `backend/src/Tcms.Tracker/Releases/ReleaseCutService.cs`, `CutRules.cs`. #observed
- **Ships together** — a dependency between issues of different stacks: one cannot work on an
  environment without the other, so their releases are cut and closed together.
- **Verdict** — a tester's pass or fail on one issue in a cut release, with a note and evidence.
  Not an execution result (a test case's outcome in a run) and not release readiness, which the
  code calls `ReleaseVerdict` today.
- **Own key** — a person's own model-account key. AI actions that person triggers run on it.
- **Server agent** — the AI a Manager configures for a project. It does the AI work nobody is at
  the keyboard for. Avoid: bot, system agent.
- **Assistant** — a person's own AI app connected to the product, acting as that person and never
  with more reach than they have; since 2026-12-20 never more than a Member's. Called `Agent` (token
  role) in code. Avoid: agent account, bot user.

## Settled 2026-12-12 — plan 024 F1 interview (two project roles)

Settled by the product owner in the `/product:plan-feature` interview for F1 on 2026-12-12; ~~not built
yet~~ → built by plan 034, read in code on 2026-12-20; spec
`docs/specs/2026-12-12-two-project-roles-design.md`.

- **Manager** (sharpened) — called `Manager` in code. Always a named person, never a team. Every project keeps at least one,
  except when the only Manager is removed from the company.
- **Member on every project** — a Member grant a Company Admin gives a person or a team for every
  project of the company, present and future. Only a Company Admin gives or removes it; a project's
  Manager cannot take that person off their project. There is no "Manager on every project".
  Called a `Member` grant with no project (`projectId` null) in code; shown as **The company** on
  People. Avoid: company-wide role, inherited role.
- **CI credential** — the token a build pipeline uses on one project: it reads the project's cases,
  issues and board, posts results and evidence, adds cases ~~only to the quarantine folder~~ →
  anywhere in the project (no quarantine folder exists, 2026-12-20), and creates, edits, moves and
  comments on issues; it never deletes. A project's Manager or a Company Admin creates it. Called
  `Automation Service` (token role) and `CiCredential` in code. Avoid: automation token, service
  account.

## Settled 2026-12-12 — plan 024 F2 interview (media on issues and comments)

Settled by the product owner in the `/product:plan-feature` interview for F2 on 2026-12-12; ~~not built
yet~~ → built by plan 035, read in code on 2026-12-20; spec
`docs/specs/2026-12-12-media-on-issues-and-comments-design.md`.

- **File** — what a person pastes, drops or picks onto an issue, a comment, a test case, run
  evidence or a doc page: a screenshot, a screen recording or anything else, up to 100 MB. Shown
  inside the text where it was pasted; a file the text no longer shows stays listed under it until
  its uploader or a Manager removes it. Called `Attachment` in code (`Tcms.Storage`; owner types
  `ISSUE`, `ISSUE_COMMENT` and `DRAFT` for one not yet saved). Avoid: media item, asset,
  upload (as a noun).
- **Upload link** — a one-time address, valid 15 minutes, that an assistant on the hosted
  connection sends one file to. It belongs to the person who asked for it and to one issue. ~~Sending
  the file puts it on the issue~~ → the sent file is held unsaved until it is attached, and may be
  attached to any issue of the project (open question). Called `UploadLink` in code
  (`Tcms.Tracker/Attachments`). Avoid: signed URL, presigned link.
- **Edited** (comment) — a comment its author changed after posting; it shows the time of the last
  change and keeps no earlier version. Called `editedAt` (`IssueComment`) in code.

## Settled 2026-12-20 — plan 024 F3 interview (stacks, each with one open release)

Settled in the `/product:plan-feature` session for F3 on 2026-12-20: the stack rule and the start state
by the product owner, the default stack and the rest decided from standard release practice at the
owner's direction ("make it flexible"; "seed a default that can be changed"). ~~Not built yet~~ → built by plan 036 on 2026-12-20 (the open release only; the cut followed in plan 041, the close is F10); spec `docs/specs/2026-12-20-stacks-and-open-releases-design.md`, guides `areas/releases.md` and `areas/stacks-setup.md`.

- **Stack** (sharpened) — an issue *may* carry one and must carry one to be in a release; an epic
  never carries one, so a story split across stacks stays untagged while its tasks carry theirs. A
  project starts with one, "Main", which may be renamed or removed; a Manager adds, renames, reorders and archives them, and deletes one that
  never held an issue. An archived stack takes no new issues and keeps its releases readable. Called `Stack` in code (`stack` table, `stack_id` on `issue`, `release` and `project_repository`; the "Imported" stack is the one an import makes). `backend/src/Tcms.Tracker/Persistence/Stack.cs:10`, `backend/src/Tcms.Tracker/Releases/StackService.cs:273` (archive), `:84` (Imported). #observed
- **Open release** — a stack's one release in state Open. It exists from the moment the stack is
  added; its version is proposed by bumping the stack's previous version (`2.4.0` → `2.5.0`) and any
  Member may change it, its target date and its description until the cut. A version is unique within
  its stack, so `Backend 2.4.0` and `Frontend 2.4.0` are two releases. Called `Release` with `status = 'OPEN'` (`ReleaseStatus.OPEN`); the database holds "one open per stack" as the partial unique index `uq_release_open_per_stack`, and the service holds "at least one". `backend/db/migrations/V19__stacks.sql:110`, `backend/src/Tcms.Tracker/Persistence/Release.cs:36`. #observed
- **Target release** — the open release an issue is planned for before its work is in. It counts as
  the release's scope but not as done; at the cut an issue still only targeting the release moves to
  the stack's next open release. Avoid: fix version, planned release. Called `release_id` on `issue` with `release_included_at` null; on the wire the state `TARGETING` and the intent `TARGET`. `backend/src/Tcms.Tracker/Issues/IssueReleaseRules.cs:121` (`Target`), `backend/src/Tcms.Http/Contract/ContractModels.g.cs:11710`. #observed
- **In the release** — an issue whose work is in its stack's open release (merged, or placed there by
  a person or an assistant). It counts as done in the release's burn-up. Avoid: released, shipped. Called `release_included_at` set on `issue` (`Issue.ReleaseIncludedAt`); on the wire the state `IN`; the operations are `include` and `exclude`. `backend/src/Tcms.Tracker/Persistence/Issue.cs:135`, `backend/src/Tcms.Tracker/Issues/IssueReleaseRules.cs:87` (`Include`). #observed

## Settled 2026-12-20 — plan 024 F4 interview (the three-column board)

Settled in the `/product:plan-feature` session for F4 on 2026-12-20, run in the queue: no direction
question was asked, every call follows common board practice or is cheap to change. ~~Not built yet~~ → built by plan 037 and read in code on 2026-12-21; spec `docs/specs/2026-12-20-three-column-board-design.md`, guide `areas/boards.md`.

- **Building board** — a project's default board: To do, In progress (Working, In review) and In
  release. It lists no epics. Avoid: dev board, PM board, QA board (all retired). Called `Board` with `kind = 'BUILDING'` (`BoardKind.BUILDING`), the seeded board named "Board". `backend/src/Tcms.Http/Contract/ContractModels.g.cs:12691`, `backend/src/Tcms.Tracker/Boards/BoardListing.cs:33` (lists everything but epics). #observed
- **Refinement board** — the second board, for rough epics and stories: New, Refining, Ready. Ready is
  the building board's To do. Avoid: backlog (that is the ordered list of unfinished issues). Called `Board` with `kind = 'REFINEMENT'`, and the issue type's `needs_refinement` flag decides what it lists (Epic and Story). `backend/src/Tcms.Tracker/Boards/BoardListing.cs:33`. #observed
- **In release** (column) — the building board's last column: one group per stack's open release, plus
  **No release** for work done outside one. An issue's status there is **Done**. Called the column that claims the status with role `DONE`; its groups are `openReleases` of a board's cards and the group with no stack is "No release" in the screen. `backend/src/Tcms.Tracker/Boards/BoardListing.cs:47` (`OpenReleases`), `backend/src/Tcms.Tracker/Boards/StackDrop.cs:31` (a drop's stack), `frontend/src/lib/labels.ts:237` (role label). #observed
- **Blocked** — a mark on an issue, with a required reason, that leaves it in its column. Not a status
  and not a column; finishing the issue clears it. Called `blocked_at`, `blocked_reason` and `blocked_by` on `issue` (`Issue.BlockedAt`, `BlockedReason`); the old blocking status and `blocked_from_status_id` are dropped. `backend/src/Tcms.Tracker/Persistence/Issue.cs:135`, `backend/src/Tcms.Tracker/Issues/IssueBlockService.cs:54` (block), `backend/src/Tcms.Tracker/Workflow/TransitionService.cs:160` (finishing clears it). #observed
- **Status role** — which of To do, Working, In review or Done a status *is*, whatever it is called.
  Automation follows the role; the status can be renamed and not removed. Called `role` on `issue_status` (`IssueStatusRole`: `TO_DO`, `WORKING`, `IN_REVIEW`, `DONE`); the screen says New work, Working, Review and In release. `backend/src/Tcms.Tracker/Persistence/IssueStatus.cs:36`, `backend/src/Tcms.Tracker/Issues/IssueCatalogue.cs:47` (`RoleOf`), `frontend/src/lib/labels.ts:233`. #observed

## Settled 2026-12-20 — plan 024 F5 interview (cards follow pull requests)

Settled in the `/product:plan-feature` session for F5 on 2026-12-20, run in the queue: no direction
question was asked. Built 2026-12-21 (plan 038); spec `docs/specs/2026-12-20-cards-follow-pull-requests-design.md`. No real GitHub delivery has yet reached the product.

- **Connected repository** — a project's repository whose pull request events reach the product through a
  GitHub webhook with its own secret. Avoid: integration, linked repo. Called `github_connection` (`GithubConnection`), one row per repository, its secret sealed; `github_hook_lookup` finds the company from the address before any session. `backend/src/Tcms.Integration/GitHub/GitHubConnectionService.cs:61` (connect or new secret), `backend/src/Tcms.Integration/GitHub/GitHubDeliveryReceiver.cs` (the signed delivery). #observed
- **Delivering pull request** — one that carries an issue's work: its title or branch names the key, or
  its description names it after a closing word. Only these move a card. Avoid: linked pull request
  (which also covers a mention). Called `issue_pull_request.delivers = true`; the key is found by `PullRequestReferences.Of`. `backend/src/Tcms.Integration/GitHub/PullRequestReferences.cs:24`, `backend/src/Tcms.Tracker/Persistence/IssuePullRequest.cs:43`. #observed
- **Mention** — a pull request that only names an issue in its description, or a revert: listed on the
  issue, moves nothing. Called `issue_pull_request.delivers = false`. `backend/src/Tcms.Integration/GitHub/PullRequestReferences.cs:24`. #observed
- **Merged, waiting** — an issue whose delivering pull request merged while the product could not put it
  in a release; it carries the reason: needs a stack, needs a second person, or move not allowed. Avoid:
  stuck, blocked (**Blocked** is the mark a person sets). Called `merge_waiting` on `issue` (`Issue.MergeWaiting`; `MergeWaitingReason`: `NEEDS_STACK`, `NEEDS_SECOND_PERSON`, `MOVE_NOT_ALLOWED`); the card's mark reads “Merged · needs a stack | a second person | a move”. `backend/src/Tcms.Tracker/Persistence/Issue.cs:150`, `backend/src/Tcms.Tracker/PullRequests/PullRequestRules.cs` (`Complete`). #observed
- **Branch name** — the key and title of an issue as a branch name to copy, so a pull request links itself. Called `branchName` on an issue, derived on every read. `backend/src/Tcms.Tracker/PullRequests/BranchName.cs:14`. #observed

## Settled 2026-12-20 — plan 024 F6 interview (connect AI)

Settled in the `/product:plan-feature` session for F6 on 2026-12-20, run in the queue: no direction
question was asked. ~~Not built yet~~ → built 2026-12-22 (plan 039); spec `docs/specs/2026-12-20-connect-ai-design.md`. Screen labels:
**Ask** (the in-app assistant), **AI work** (AI jobs), **Server agent**, **AI key** (own key), **Connect by address**.
Called in code: `Tcms.Assist` (`ServerAgent`, `AiJob`), `packages/gateway`.

- **In-app assistant** — the assistant in the product's own screens. It runs on the person's own key and
  acts as them with at most a Member's reach. Avoid: chatbot, copilot, and plain "assistant" where the
  outside app could be meant.
- **AI job** — one piece of stored AI work, with who triggered it, who paid and how it ended. Avoid:
  task (a work item), run (a test run).
- **Waiting** — an AI job that no key can run right now, with its reason: needs a person, no server
  agent, server agent off, key refused, or budget spent. Avoid: blocked.
- **Unattended** — AI work nobody asked for at the keyboard, which the server agent may run. Work a
  person triggered is not, and runs on their key.
- **Gateway** — the service beside the API that connects the model and outside assistants to the
  product's tools. Avoid: proxy, AI server.

## Named 2026-12-26 — plan 052 (the address with a token)

- **Tools service** — the service an AI app reaches at the product's address followed by `/mcp`, with a token; the
  gateway (in guides, the assistant service) calls it too. Called `mcp` (`packages/mcp`, `deploy/compose.prod.yaml`).
  Avoid: MCP server in guides. #observed

## Settled 2026-12-20 — plan 024 F7 (issue sorting)

Built by plan 040. Called in code: *Sorting* `Tcms.Tracker/Sorting`, job `issues.sort`; *Summary* `summary`;
*Suggested* and *Confirmed* `suggested` and the `*_confirmed` columns; *Proposed area* `proposedArea`.

- **Sorting** — giving an issue its area, audience, stack and summary, by AI. Avoid: triage, tagging,
  classification (that is a test case's).
- **Summary** — one plain line saying what an issue changed, for a tester or customer to read. Avoid:
  title, description, release note.
- **Suggested** — a sorted value no person has confirmed; it is in force and can be corrected. Avoid:
  draft, pending.
- **Confirmed** — a value a signed-in person set or agreed to; sorting never changes it. An assistant
  acting for a person does not confirm. Avoid: locked, approved.
- **Proposed area** — a name AI offers that is not in the project's Area list; a Manager adds it, maps it
  to an existing area or dismisses it. Avoid: suggested area (suggested values are already in force).

## Settled 2026-12-20 — plan 024 F8 (cut a release)

Settled in the `/product:plan-feature` session for F8 on 2026-12-20, run in the queue: no direction
question was asked. ~~Not built yet~~ → built by plan 041 and read in code on 2026-12-22; spec `docs/specs/2026-12-20-cut-a-release-design.md`, guide `areas/release-testing.md`.

- **Release area** — one area's share of one cut release, "No area" included, with its owner. An
  **Area** is the project's lasting list entry; a release area belongs to one release. Avoid: section,
  bucket. Called in code `ReleaseArea` (`release_area` table, one row for each area and part; null `area_id` is "No area"). `backend/src/Tcms.Tracker/Releases/ReleaseAreaService.cs`, `ReleaseContentsReader.cs`. #observed
- **Part** — one share of a release area with more issues than one tester takes in a session; each has
  its own owner and may be named. Avoid: batch, chunk, sub-area. Called in code `part` (`release_area.part`, `issue.release_part` and `release_part_area_id`; the split is `AreaSplit`; the limit is `release_area_limit`, `releaseAreaLimit` on the project settings, default 9). `backend/src/Tcms.Tracker/Releases/AreaSplit.cs`. #observed
- **Area owner** — the person responsible for testing a release area or one part of it. Avoid: assignee
  (who built an issue). Called in code `owner` (`release_area.owner_id`, set through `setReleaseArea`). `backend/src/Tcms.Tracker/Releases/ReleaseAreaService.cs`. #observed
- **Held back** — an issue the Manager moved from a cut to the stack's next release before confirming.
  It stays done. Avoid: deferred, descoped. Called in code `holdBack` (the cut's input) and `issue.release_held_back` (history); the move is `CutMove.HeldBack`. `backend/src/Tcms.Tracker/Releases/CutRules.cs`. #observed

## Settled 2026-12-20 — plan 024 F9 (issues that ship together)

Settled in the `/product:plan-feature` session for F9 on 2026-12-20, run in the queue: no direction
question was asked. ~~Not built yet~~ → built by plan 042 and read in code on 2026-12-22; spec `docs/specs/2026-12-20-issues-that-ship-together-design.md`, guide `areas/release-needs.md`.

- **Needs** / **Needed by** — issue A needs issue B, of another stack, when A cannot work on an environment
  without B. One link with two ends: B is needed by A. It sharpens **Ships together**: the link has a
  direction, so B may go ahead of A and A may not go ahead of B. Avoid: depends on, blocked by
  (**Blocked** is the mark a person sets), related. Called in code a *need* (`issue_dependency` table: `issue_id` needs `needs_issue_id`; `needs` and `neededBy` on the issue and the board card; `addIssueNeed`, `removeIssueNeed`). `backend/src/Tcms.Tracker/Issues/IssueNeedService.cs`, `IssueNeedReader.cs`. #observed
- **Behind** (of a need) — the needed issue has failed testing, is in no release, or its release has not got as far
  as the needing issue's: open, then cut, then in production, then closed. Avoid: unmet in business text, late. Called in code `behind` (computed, never stored; stages `NeedStage`: `NOT_IN_RELEASE`, `OPEN`, `CUT`, `PRODUCTION`, `CLOSED`). A cut's narrower check is `NeedCheck.Unmet` and the refusal `release-needs-unmet`. `backend/src/Tcms.Tracker/Releases/NeedCheck.cs`. #observed
- **Joint cut** — one confirmation that cuts several stacks' open releases, all of them or none. Avoid:
  bulk cut, combined release. Called in code `also` (the further releases in `cutRelease`'s input and result; `acknowledgedNeeds` names what may be left behind); `release cut --with` on the command line. `backend/src/Tcms.Tracker/Releases/ReleaseCutService.cs`, `CutRules.ChoicesOf`. #observed


## Settled 2026-12-20 — plan 024 F10 (test and close a cut release)

Settled in the `/product:plan-feature` session for F10 on 2026-12-20, run in the queue: no direction
question was asked. ~~Not built yet~~ → built by plan 043 and read in code on 2026-12-22; spec `docs/specs/2026-12-20-test-and-close-a-release-design.md`, guides `areas/release-verdicts.md` and `areas/release-shipping.md`.

- **Verdict** (sharpened) — a tester's **passed**, **failed** or **not tested** on one issue of a cut
  release, with a note, evidence and whether a screen or only the API was checked. Recording again keeps
  the earlier ones. Avoid: sign-off, approval, result (a test case's). The screens label it **Result**. Called in code a *check* (`release_check` table, `TestVerdictResult` `PASS`/`FAIL`/`NOT_TESTED`/`CLEARED`, `CheckedSurface`; `recordTestVerdict`, `clearTestVerdict`, `listTestVerdicts`; not `ReleaseVerdict`, which is readiness). `backend/src/Tcms.Tracker/Releases/TestVerdictService.cs:51`. #observed
- **Ready to re-test** — a failed issue that is done again. Avoid: reopened, fixed. Called in code the test state `RETEST` (`IssueTestState`, derived and never stored). `backend/src/Tcms.Tracker/Releases/TestStateRules.cs:16`. #observed
- **Must-test** — a mark on an issue: the release does not close until it passes. Avoid: mandatory,
  critical (a priority). Called in code `mustTest` (`issue.must_test`, history `issue.must_test_changed`). `backend/src/Tcms.Tracker/Issues/IssueWriteService.cs:312`. #observed
- **In production** — a cut release somebody has marked as deployed there; still Cut, not yet Closed.
  Avoid: released, shipped, live. Called in code `production_at` and `production_by` on `release` (not a release status; `markInProduction`, `unmarkInProduction`; need stage `PRODUCTION`). `backend/src/Tcms.Tracker/Releases/ReleaseStepService.cs:40`. #observed
- **Smoke test** — the one check of a release in production, passed or failed, needed to close it. Called in code a `release_check` with no issue (`recordSmokeTest`, `listSmokeTests`); the current one is the newest since `production_at`. `backend/src/Tcms.Tracker/Releases/SmokeTestService.cs:47`. #observed
- **Carried over** — an issue closing moved, still not passed, to the stack's next release. Avoid:
  rolled over, deferred. Called in code `carried` on a release's contents and the history `issue.carried_over`; the move is `Issue.CarryOver`, at `closeRelease`. `backend/src/Tcms.Tracker/Releases/ReleaseStepService.cs:246`. #observed

## Settled 2026-12-20 — plan 024 F11 (what to check and a run prompt for each area)

Settled in the `/product:plan-feature` session for F11 on 2026-12-20, run in the queue: no direction
question was asked. ~~Not built yet~~ → built by plan 044; spec `docs/specs/2026-12-20-area-packs-design.md`.

- **Pack** (sharpened) — what a tester takes for one release area, or one part of a split one: its sheet,
  the tester note and the prompt. Avoid: handoff, test plan (a saved set of cases). Called in code a *pack* (`ReleasePack`, `getReleasePack`; a part is addressed by `areaId` and `part`). `backend/src/Tcms.Tracker/Releases/Packs/PackReader.cs`. #observed
- **Sheet** — the pack's entries, one per issue: was, now, example, check, where to see it, and the open
  questions. Avoid: spec (a feature's design), checklist. Called in code the `release_pack_entry` rows of a part (`PackEntry`, `savePackEntry`; `tcms_read_pack` `view: sheet`; web *What to check*). `backend/src/Tcms.Tracker/Releases/Packs/PackService.cs`. #observed
- **Open question** (of a sheet entry) — what nothing written decides, with the assumption to test
  against. Avoid: blocker, clarification. Called in code `questions`, each `{question, assume}` (`release_pack_entry.questions`, `PackQuestion`). `backend/src/Tcms.Tracker/Releases/Packs/PackRules.cs:10`. #observed
- **Held entry** — a sheet entry a signed-in person edited; no job or assistant changes it unless a person
  asks to redraft it. Avoid: locked. Called in code `held` (`release_pack_entry.edited_by_id` is set; the refusal `entry-held`). `backend/src/Tcms.Tracker/Releases/Packs/PackRules.cs:43`. #observed
- **Evidence only** — an issue with nothing to run, such as tooling or tests; also how a verdict on it was
  reached, beside screen checked and API only. A part whose issues are all evidence only is **Close by
  evidence**. Avoid: skipped, not applicable. Called in code `evidenceOnly` (an entry's flag, `ReleasePack.evidenceOnly`) and `CheckedSurface` `EVIDENCE` (a verdict's). `backend/src/Tcms.Tracker/Releases/Packs/PackRules.cs:125`. #observed
- **Tester note** — what a Member writes to whoever tests an area. Avoid: comment (an issue's), verdict note. Called in code `note` (`release_area.note`, `setPackNote`). `backend/src/Tcms.Tracker/Releases/Packs/PackService.cs:97`. #observed
- **Test procedure** — a stack's standing instructions that every prompt of that stack carries. Avoid:
  runbook (an area's test script), skill. Called in code `testProcedure` (`stack.test_procedure`, `updateStack`; the default is `Releases/Packs/DefaultTestProcedure.md`). `backend/src/Tcms.Tracker/Releases/StackService.cs:61`. #observed

## Settled 2026-12-20 — plan 024 F16 (runbooks run by an assistant)

Settled in the `/product:plan-feature` session for F16 on 2026-12-20, run in the queue: one direction
question (which results a run records itself). ~~Not built yet~~ → built by plan 045; spec
`docs/specs/2026-12-20-runbooks-and-runs-design.md`.

- **Runbook** (sharpened) — an area's notes and runbook tests, kept from release to release and extended
  at each cut. Avoid: test plan, suite, test procedure (a stack's). Called in code a *runbook* (`runbook`, `getRunbook`, `tcms_read_runbook`), one per (project, `areaId`). `backend/src/Tcms.Tracker/Releases/Runbooks/RunbookService.cs`. #observed
- **Runbook test** — one script in a runbook (`T3`): what to arrange, do and expect. Avoid: test case
  (the repository's), step. Called in code `RunbookTest` (`runbook_test`, its key `T1`; every text is a `runbook_revision`). `backend/src/Tcms.Tracker/Releases/Runbooks/RunbookService.cs`. #observed
- **Check** (of a sheet entry) — one condition line under its Check heading; runbook tests carry it.
  Avoid: criterion (an issue's acceptance criterion is one source of a check). Called in code `checkId` and `checkText`, read from the entry's Check heading. `backend/src/Tcms.Tracker/Releases/Runbooks/CheckLines.cs`. #observed
- **Runbook run** — one run of an area's runbook for one part of one cut release; its **run record** is
  what it keeps. Avoid: test run (the repository's), session. Called in code `RunbookRun` (`runbook_run`, `startRunbookRun`, `tcms_write_runbook_run`; status `RunbookRunStatus`). `backend/src/Tcms.Tracker/Releases/Runs/RunService.cs`. #observed
- **Outcome** (of a run, per issue) — passed, failed or not tested as the run found it; a verdict only
  once recorded. Avoid: verdict, result (one test's). Called in code `RunIssue.result` (`RunIssueResult`; `runbook_run_issue`). `backend/src/Tcms.Tracker/Releases/Runs/RunOutcomeRules.cs`. #observed
- **Waiting for your check** — an outcome the run may not record: a failure, a must-test issue with a
  screen, or one that differs from a person's verdict. Avoid: pending, unconfirmed. Called in code `waiting` (`RunWaitingReason`, `RunMark.waiting`, `waitingCount`). `backend/src/Tcms.Tracker/Releases/Runs/RunRecordingRules.cs`. #observed

## Settled 2026-12-20 — plan 024 F17 (findings verified before they are logged)

Built by plan 046 and read in code on 2026-12-23; guide `areas/release-findings.md`.

- **Finding** — something a test run of a cut release saw go wrong, kept as a full report until a person
  has checked it. It is not an issue: it has its own number in the release, an owner and notes, and is *To
  verify*, *Logged* or *Closed*. Avoid: bug (before it is logged), defect report, ticket. Called in code
  `ReleaseFinding` (`release_finding`, `release_finding_note`; `createFinding`; `FindingStatus`; tools
  `tcms_read_findings`, `tcms_write_finding`). `backend/src/Tcms.Tracker/Releases/Findings/FindingService.cs`. #observed
- **Question** (of a run) — a finding where nothing written decides what was expected. A person rules it a
  bug, writing what now decides it, or closes it as not a bug. Avoid: open question (a sheet's, asked
  before anything is tested), ambiguity. Called in code `FindingKind.QUESTION`; a ruling a bug is
  `ruled_by`/`ruled_at`, a ruling not a bug a close as `NOT_A_BUG`. `backend/src/Tcms.Tracker/Releases/Findings/FindingRules.cs`. #observed
- **Complete report** — a finding holding its steps, what happened, environment, build, account, evidence
  or why there is none, and for a bug the expected result and what decides it. Only a complete one can be
  verified.
- **Verify and log** — a person's one confirmation that they checked a finding themselves and what it
  becomes: a new bug, a failed verdict (*Returned*) or a link to an issue already open (*Already known*).
  Avoid: triage, approve, sign-off. Called in code `logFinding` (`FindingOutcome`: `NEW_BUG`, `RETURNED`,
  `EXISTING`; audit `release.finding_logged`). `backend/src/Tcms.Tracker/Releases/Findings/FindingLogService.cs`. #observed
- **Returned** — a finding whose found-in issue is itself a bug that still fails: that issue gets a Failed
  verdict and no second bug is made. Avoid: reopened. Called in code outcome `RETURNED` (offered by
  `returnable`; `release_check.finding_id`). `backend/src/Tcms.Tracker/Releases/Findings/FindingRules.cs`. #observed
- **Already known** — a finding linked to an open issue that already describes the defect, which gets a
  comment. Avoid: duplicate (a finding closed because another finding says the same). Called in code
  outcome `EXISTING` (`FindingLog.issueKey`). `backend/src/Tcms.Tracker/Releases/Findings/FindingLogService.cs`. #observed
- **Found in** — the issue of the release whose test found a finding. Avoid: source, parent, blocks (that
  is *Needs*).

## Settled 2026-12-20 — plan 024 F12 (test cases mapped to issues by area)

Built by plan 047 and read in code on 2026-12-23; guide `areas/release-cases.md`.

- **Linked case** — a test case a person has accepted for an issue, or linked by hand. Avoid: mapped
  case, coverage. Called in code an `issue_link` row with target `TEST_CASE` (`IssueTestCase`; `listIssueTestCases`,
  `putIssueTestCases`, `addIssueTestCases`). `backend/src/Tcms.Tracker/Releases/Cases/IssueCaseLinks.cs`. #observed
- **Case suggestion** — an existing test case put forward for an issue, waiting for a person to accept or
  reject it. Avoid: suggested (that is a sorted value nobody has confirmed). Called in code `CaseSuggestion`
  (`issue_case_suggestion` table; `PENDING`, `ACCEPTED`, `REJECTED`; `suggestCases`, `acceptCaseSuggestion`,
  `rejectCaseSuggestion`; tools `tcms_read_case_suggestions`, `tcms_write_case_suggestions`; job `case.suggest`,
  titled *Suggest test cases for an issue*). `backend/src/Tcms.Tracker/Releases/Cases/CaseSuggestionService.cs`. #observed
- **Proposed case** — a new test case filed for an issue, waiting for a person; not a test case until
  accepted. Avoid: draft (an accepted case's first lifecycle state), generated case. Called in code an AI proposal
  that names an issue (`ai_proposal.issue_id` and `reason`; `issueKey` on `fileAiProposal` and `listAiProposals`);
  the screens list them under **Proposals**. `backend/src/Tcms.Repository/Proposals/AiProposalService.cs`. #observed
- **Result for a release** — what a linked case last did against that release's version and stack since
  the issue was last done. It can fill a verdict in and is never one. Avoid: case verdict. Called in code
  `ReleaseCase` with its `outcome`, and `suggestedResult` (`getReleaseIssueCases`; `CaseCounts` on a release issue).
  `backend/src/Tcms.Tracker/Releases/Cases/CaseResultRules.cs`. #observed
- **Before the last change** — a result older than the issue's last move to done; shown, not counted.
  Avoid: stale (on screen). Called in code the outcome `STALE`; the cut-off is `CaseResultRules.CutOffOf`, from the
  issue's status time and `release_check.moved_at`. `backend/src/Tcms.Tracker/Releases/Cases/CaseResultRules.cs:33`. #observed

## Settled 2026-12-20 — plan 024 F13 (story refinement proposals)

Built by plan 048 and read in code on 2026-12-23; spec `docs/specs/2026-12-20-story-refinement-design.md`, guide `areas/story-refinement.md`. The screens head the panel **Refinement**.

- **Refinement proposal** — acceptance criteria, a breakdown and open questions filed for one epic or
  story, waiting for a person. Avoid: proposal on its own (that is a proposed test case), draft story. Called in code `RefinementProposal` (`refinement_proposal` table; `getRefinement`, `proposeRefinement`; job `story.refine`, titled *Propose criteria and tasks*; tools `tcms_read_refinement`, `tcms_write_refinement`; `issue refinement KEY`). `backend/src/Tcms.Tracker/Refinement/RefinementService.cs`, `backend/src/Tcms.Assist/Jobs/RefineStoryJob.cs`. #observed
- **Round** — one filing of a refinement proposal; a later round replaces what still waits. Avoid: version,
  iteration (iterations were removed). Called in code `round` (`refinement_proposal.round`, `RefinementRound`; one number per issue); an item a later round replaces is `SUPERSEDED`. `backend/src/Tcms.Tracker/Refinement/RefinementService.cs`. #observed
- **Proposed criterion / proposed issue** — one item of a refinement proposal; neither a criterion nor an
  issue until accepted. Avoid: suggested (that is a sorted value nobody has confirmed). Called in code `RefinementItem` (`refinement_item` table; `kind` `CRITERION` or `ISSUE`; status `PENDING`, `ACCEPTED`, `REJECTED`, `SUPERSEDED`; `acceptRefinementItems`, `rejectRefinementItems`). ENT-008. `backend/src/Tcms.Tracker/Refinement/RefinementAcceptService.cs`. #observed

## Settled 2026-12-20 — plan 024 F14 (what happened and what needs you)

Settled in the `/product:plan-feature` session for F14 on 2026-12-20, run in the queue: no direction
question was asked. ~~Not built yet~~ → built (plan 049); spec `docs/specs/2026-12-20-what-happened-design.md`.

- **Home** — the screen the product opens on: what waits, what is in progress, what was done and what share
  AI made. Avoid: dashboard (the project's overview), inbox, feed. Called in code `HomePage` at `/` (the projects list moved to `/projects`), `Tcms.Work/Home/` (`getNeedsYou`, `getActivity`, `getAiShare`), `tcms home`, `tcms_read_home`. `frontend/src/features/dashboard/HomePage.tsx:27`. #observed
- **Needs you** — the items on Home that wait on a person. **Yours** waits on you alone; **Open to anyone**
  waits on no one person. Avoid: notification (the product's email and webhook messages), task, to-do. Called in code `NeedsYouItem` (`NeedsYouKind`, eighteen kinds; `owner` `YOU` or `ANYONE`), `NeedsYouService`. `backend/src/Tcms.Work/Home/NeedsYouService.cs:28`. #observed
- **Change** (of an issue) — one operation on one issue, as its history records it. Avoid: event, activity. Called in code `IssueChange` (`ActorRules.Changes` over `audit_event` rows with `target_type = 'issue'`; `ActorRules.NotChanges` leaves out the refused and waiting rows). `backend/src/Tcms.Work/Home/ActorRules.cs:51`. #observed
- **AI share** — the changes an assistant or the server agent made over all changes. Avoid: automation rate,
  AI score. Called in code `AiShare`, `ChangeCounts` (`ai`, `people`, `automatic`, `percent`), `ShareRules.Percent`. `backend/src/Tcms.Work/Home/ShareRules.cs:47`. #observed
- **Automatic** (change) — made by a pull request or CI: neither a person nor AI. Avoid: system. Called in code `HomeActorKind` `PULL_REQUEST` and `CI`. `backend/src/Tcms.Work/Home/ActorRules.cs:33`. #observed
- **Baseline** (of the AI share) — a project's share over its first 30 days measured. Avoid: target (Q2,
  named from it). Called in code `Baseline` (`day` or `counts`), `project.ai_share_from`, `ShareRules.BaselineOf`. `backend/src/Tcms.Work/Home/ShareRules.cs:62`. #observed
- **Digest** — a short AI-written account of what happened in one project over one period. Avoid: summary
  (that is an issue's one line), report (test reports). Called in code `Digest`, `project_digest` (`writeDigest`, `requestDigest`; job `digest.write`, titled *Digest — KEY*; `tcms_write_digest`; the switch is `server_agent.daily_digest`). `backend/src/Tcms.Work/Home/DigestRules.cs:12`, `backend/src/Tcms.Assist/Jobs/WriteDigestJob.cs`. #observed

## Settled 2026-12-20 — plan 024 F15 (operations modules a company can switch off)

Settled in the `/product:plan-feature` session for F15 on 2026-12-20, run in the queue: no direction
question was asked. ~~Not built yet~~ → built (plan 050); spec `docs/specs/2026-12-20-operations-modules-design.md`.

- **Operations module** — Time, Staffing, Clients or Billing: a part of the product a company switches on
  or off for everybody in it. Called `CompanyModule` in code (`backend/src/Tcms.Tenancy/CompanyModules.cs`); the four
  switches are `time_enabled`, `staffing_enabled`, `clients_enabled` and `billing_enabled` on `company`, `modules` on the wire. Not a code module (`Tcms.<Module>`). Avoid:
  feature (that is the classification), add-on, plan.
- **Switched off** (an operations module) — nobody in the company sees or uses it, and nothing it holds is
  deleted. Avoid: removed, uninstalled, disabled for a user (that is a permission). Called `module-off` (the refusal's
  type), `ModuleEndpointFilter` on the server and `useModules().isOn` in the web app.

## Settled 2026-12-25 — the sprint and testing workspace interview

Settled in the `/product:plan-feature` session of 2026-12-25 with the product owner, who answered every
direction question. Not built yet; spec `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`.

- **Sprint** — not a thing of its own: a stack's **open release**, from its opening to its cut. The screens
  name the stack and the version (`Web 2.4.0`). Avoid: iteration, timebox (no such entity exists).
- **Today** — the landing screen: one thing to do next, then what waits on the reader, then what is open to
  anyone. It replaces Home's *Needs you*. Avoid: inbox, queue, dashboard.
- **Next up** — the one item Today names first, chosen by tier, target date and age. Avoid: top task.
- **Activity** — the screen holding what Home showed about what happened: digest, in progress, done and
  the AI share. Avoid: Home (retired as a screen name), feed.
- **Proven** — a story that is in its open release and whose linked cases all passed for that release
  since its last change. Not a verdict, which a tester records after the cut. Avoid: verified, passed (a
  verdict's or a case's), covered.
- **Proof** (of a release) — every counted issue of a release with its linked cases' results for it, and
  what they add up to: proven, failing, to test or no test case. Avoid: coverage, readiness (the older
  read on the release page, which counts results from before a story's last change).
- **Ready to test** — a story in an open release with linked cases that still need running. Not *ready to
  re-test*, which is a failed issue of a cut release that is done again.
- **Ship room** — the screen that says whether a stack's open release can be cut, and what stands in the
  way. It replaces the project Overview. Avoid: release dashboard, war room.
- **Proof map** — the Ship room's view with one row per story and one mark per linked case.
- **Focus runner** — the execution screen's focus mode: one case, no navigation bar. Avoid: test player.
- **Story drawer** — the side sheet a board card opens: the story's tests, details and activity.
- **Plan** (under More) — the Work screen's Backlog, Table, Timeline and Calendar views. Not a *test plan*
  and not an implementation plan in `docs/plans/`. Avoid: Work (retired as the entry's name).
