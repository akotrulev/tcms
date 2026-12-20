# Cards follow pull requests Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F5

Written in a queued session with no direction question asked: review `## Defaults taken` and
`## Engineering calls`, the first default most of all. Code cited here is on `master` (the .NET
backend, `backend/src/Tcms.<Module>/`).

## Goal

A pull request that names an issue moves its card: to **In review** when it opens, and into the
issue's stack's open release (**In release**) when it merges, even when the assistant that did the work
forgets to report. A Manager connects each GitHub repository of the project once. The issue shows its
pull requests and offers the branch name that links them. A merge that cannot put the issue in a
release leaves the card where it is, marked with what a person has to do.

In: connecting a project's GitHub repositories; how a pull request names its issue; what a draft,
closed, reopened or merged pull request does; what the issue shows and its history records; the stack
hint a repository gives. Out: other git hosts (deferred, system plan D8); reading code, diffs, commits
or review comments; writing anything back to GitHub; a notification or home-feed entry for a waiting
merge (F14).

## Architecture

GitHub calls the product; the product never calls GitHub. No token, no GitHub App, so GitHub Enterprise
Server works the same way.

```
GitHub repository ── pull_request webhook ──▶ POST /api/v1/hooks/github/{hookId}      (Tcms.Integration)
                                              find the company, verify the signature,
                                              read title · branch · description for issue keys
                                              └─ outbox: integration.pull_request_changed
                                                       └─▶ link the issue, decide, move   (Tcms.Tracker)
                                                           through the status mover (F4)
```

The two modules meet only at the outbox, as the module rules require. A card moves within one outbox
interval (one minute by default), and a failed move is retried.

Approaches passed over:

- *A GitHub App* — one install instead of one webhook per repository, but every instance would have to
  register its own App and keep a private key. The system plan already chose webhooks (§3).
- *Polling GitHub* — needs a stored token per project, and the brief asks for no more than the events.
- *Moving the card inside the webhook request* — the receiving module may not call the tracker, and a
  failure would lose the event.

## Components

| Unit | Does | Depends on |
|---|---|---|
| `Integration/GitHub/GitHubConnectionService` | Connect, show, new secret, disconnect; one per repository | `project:settings`, `SecretCipher`, `Tcms.Project` repositories |
| `Integration/GitHub/GitHubDeliveryReceiver` | Finds the company by hook id, checks the signature over the raw body, records the event | the lookup table, `ChildScopes`, `IOutbox` |
| `Integration/GitHub/PullRequestReferences` | Pure: which issue keys of the project the pull request names, and whether it delivers or only mentions each | the project's key |
| `Tracker/PullRequests/PullRequestHandler` | Keeps the links, decides the effect of each change, applies it | the status mover, releases, stacks |
| `Tracker/PullRequests/PullRequestRules` | Pure: (link change, issue state) → effect | — |
| `Tracker/Workflow/TransitionService` | Gains an automation path: the same moves and release effect, no permission check, no person as actor; clears the waiting mark | F4 |
| `features/settings`, `features/tracker`, `features/board` | Connect a repository; pull requests, branch name and banner on the issue; the mark on a card | the contract |
| `packages/cli`, `packages/mcp` | Show branch name, pull requests and the waiting mark | the contract |

## Data flow

1. A Manager presses **Connect** on a repository → the product makes a secret, shows it once with the
   address → the Manager adds the webhook in GitHub → GitHub's `ping` marks the repository Connected.
2. A Member copies the branch name `acme-124-fix-login` from the issue, pushes and opens a pull request
   → GitHub posts `opened` → the receiver verifies and records it → the tracker links it to ACME-124 and
   moves it to the `IN_REVIEW`-role status.
3. The pull request merges → `closed` with `merged: true` → the tracker picks the stack (the issue's,
   else the repository's, else the only active one), moves ACME-124 to the `DONE`-role status, and F4's
   release effect puts it in that stack's open release.
4. Where the merge cannot do that, the card stays, `issue.merge_waiting` says why, and a person finishes
   it with **Add to release** or by dragging the card.

### How a pull request names its issue

A key of the connected project (`ACME-124`, any case, not inside a longer word):

| Where | Means |
|---|---|
| Title or head branch name | **delivers** the issue |
| Description, right after `close`, `closes`, `closed`, `fix`, `fixes`, `fixed`, `resolve`, `resolves` or `resolved` (an optional `:`) | **delivers** |
| Description otherwise | **mentions**: listed on the issue, moves nothing |
| Anywhere, when the title starts with `Revert "` | **mentions** |

Several issues may be named. A key of another project or one that no issue has is ignored. An epic is
listed, never moved.

### What a change to a delivering pull request does

Only a change moves a card: a new link, a new state, a link removed. A repeated delivery, a push, or an
edit that changes no reference does nothing, so a card a person has moved stays moved.

| Change | Effect on each issue it delivers |
|---|---|
| Opened, reopened or marked ready | Status not of kind DONE → the `IN_REVIEW`-role status; the waiting mark goes |
| Opened or reopened as a draft | Status of kind NOT_STARTED → the `WORKING`-role status; the waiting mark goes |
| Converted to draft | In the `IN_REVIEW` status and no other delivering pull request is ready → `WORKING` |
| Closed unmerged, or edited so it no longer names the issue | Nothing while another delivering one is ready. Else, if a merge is held and none is open or draft → **complete**. Else, in `IN_REVIEW` → `WORKING` |
| Merged into the repository's default branch | While another delivering one is open or draft, nothing: the merge is **held**. Else **complete** |
| Merged into any other branch | If a merge is held and none is open or draft → **complete**. Else nothing; the link shows the branch |

A **held** merge is one that waited for another pull request; completing clears it. A merge that has had
its effect never finishes the issue a second time, so abandoning a later fix leaves a returned issue where
it is. A merged pull request keeps its link when the key is edited out.

The **default branch** is the one set on the repository in the product. A pull request from a fork (its
head repository is not its base repository) is listed and moves nothing until it is merged; an open one from a fork never
holds another back.

### Complete

In this order:

1. An epic, an issue already in a release and in the `DONE` status, or one in another DONE-kind status
   (a "Won't do"): nothing.
2. **Stack:** the issue's own; else the repository's, when it is active; else the project's only active
   stack. A stack found for an untagged issue is set on it, even if a later rule makes it wait.
3. **Move allowed:** the workflow lists the move to `DONE`, else wait: `MOVE_NOT_ALLOWED`.
4. **Review to close:** when it is on, the author may not approve their own work, and the issue has an
   assignee, wait: `NEEDS_SECOND_PERSON`.
5. **Release:** the issue is in a cut or closed release → move to `DONE`, it stays there. No stack and
   the project has active stacks, or the issue's stack is archived → wait: `NEEDS_STACK`. Otherwise move
   to `DONE`, and F4's release effect places it in the stack's open release (no release when the project
   has no active stack).

Rules 3 and 4 apply only when the issue is not already in the `DONE` status; an issue a person moved
there without a release just joins one. "Wait" leaves the status as it is and sets the mark.

## Error handling

| What happens | Answer |
|---|---|
| Unknown or disconnected hook address | `404`; nothing is read from the body |
| Missing or wrong `X-Hub-Signature-256` | `401`; the repository records the refusal time |
| Body over 5 MB | `413` |
| Content type not `application/json` | `415`; the setup panel says to choose JSON |
| Signed but not JSON, or a `pull_request` event without the fields read | `400` |
| Any other event or action; an archived project | `202`, ignored |
| An older event than the one already applied (`updated_at`) | ignored |
| A move the workflow forbids on opening or closing | the card stays; history records `issue.move_refused` |
| The handler fails | the outbox retries; a repeat applies once |
| Connect on a repository of another project | `404` |

## Testing

API acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/PullRequests/` post signed
payloads and drain the outbox, and cover every criterion with a server-visible outcome. Unit tests cover
the reference parser, the signature check and the rules table. Vitest covers the three screens.
`packages` tests cover the CLI and MCP output. One real delivery from a real repository is a human step:
no test in the repository can prove GitHub reaches an instance.

## Acceptance criteria

- **AC1** — A Manager connects a repository on Settings → Repositories and is shown the address, the
  secret (once) and the event to choose; after GitHub's test delivery the repository shows Connected
  with the time of the last delivery.
- **AC2** — Only a Manager connects, gets a new secret or disconnects; a Member, an assistant and a CI
  credential are refused. The secret cannot be read again.
- **AC3** — A delivery with a wrong or missing signature changes nothing and the repository shows that
  one was refused. An unknown address answers not found. After a disconnect or a new secret, deliveries
  made the old way change nothing.
- **AC4** — A pull request that is ready for review and names ACME-124 in its title, branch or with a
  closing word moves ACME-124 to In review from New, Refining, To do or Working, and the issue lists it.
- **AC5** — A draft pull request moves a not-started issue to Working; marking it ready moves it to In
  review; converting it back to draft moves it to Working.
- **AC6** — Merging it into the default branch set on the repository moves the issue to In release, in its
  stack's open release.
- **AC7** — A key only mentioned in the description, and any key of a revert pull request, lists the
  pull request on the issue and moves nothing.
- **AC8** — A pull request naming several issues moves each. A key of another project or of no issue
  moves nothing. An epic lists the pull request and does not move.
- **AC9** — While a second delivering pull request for an issue is open or draft, merging the first
  leaves the issue where it is; when the last one is merged or closed, with at least one merged, the
  issue goes into the release. A merge that already had its effect never finishes the issue again: closing
  a later, abandoned pull request leaves a returned issue where it is.
- **AC10** — Closing the only delivering pull request unmerged returns an In review card to Working and
  reopening it moves it to In review again. Removing the key from an open pull request does the same and
  takes it off the issue.
- **AC11** — No pull request moves a Done issue back. A repeated delivery, a push to the branch, an edit
  that changes no reference and an event older than one already applied never undo a person's move.
- **AC12** — A merge into a branch other than the repository's default moves nothing, and the issue
  shows the branch it merged into.
- **AC13** — A merged issue with no stack takes the repository's stack, else the project's only active
  one, and joins that release; with several and no repository stack it stays where it is, marked
  **Merged — needs a stack**. An issue's own stack wins over the repository's.
- **AC14** — With review-to-close on, a merge leaves an assigned issue where it is, marked **Merged —
  needs a second person**; somebody else puts it in the release. An unassigned issue goes straight in.
- **AC15** — Where the Manager's workflow forbids the move, the card stays; a merge marks it **Merged —
  move not allowed**.
- **AC16** — The mark leaves when the issue reaches a done status or enters a release by any path, or a
  new delivering pull request opens.
- **AC17** — An issue of a cut release that was moved back to Working returns to Done in that same
  release when its fix merges.
- **AC18** — Anyone who can read the issue sees each pull request's repository, number, title, state,
  author and link; the project's audit trail records each link, state change, move and wait with no
  person as its actor.
- **AC19** — A pull request from a fork moves nothing until it is merged.
- **AC20** — An issue offers a branch name carrying its key, to copy; `tcms issue show` and the MCP
  issue read give the branch name, the pull requests and the waiting mark.
- **AC21** — A repository's deliveries never change an issue of another project or company.

## Data model

### Builds on

| Entity | Owner | Defined in | This feature |
|---|---|---|---|
| Repository (`project_repository`, with `stack_id`, `default_branch`) | Access and project setup · `Tcms.Project` | `V8`, F3 spec | read: the stack hint and the default branch |
| Issue, Status with a `role` | Work · `Tcms.Tracker` | `V3`, F4 spec | adds the waiting mark |
| Stack, Release, `release_included_at` | Releases · `Tcms.Tracker` | F3 spec | read, and written only through the mover |
| `audit_event` with a null actor | Tenancy | `V1` | the history of an automated move |

### Conventions

Inherited: `company_id` first on every unique index, forced RLS, UUIDv7, secrets sealed with
`SecretCipher`. One deviation, decided the way `api_token_lookup` was: an instance-level lookup table,
because a delivery arrives before any company is known.

### Tables

`github_connection` (new, Integration)

| Column | Type | Null | Constraint / note |
|---|---|---|---|
| `id` | uuid | no | PK; also the hook id in the address |
| `company_id` | uuid | no | FK → `company` |
| `project_id` | uuid | no | FK → `project` ON DELETE CASCADE |
| `repository_id` | uuid | no | FK → `project_repository` ON DELETE CASCADE; unique `(company_id, repository_id)` |
| `secret` | bytea | no | AES-GCM through `SecretCipher` |
| `repository_full_name` | text | yes | `owner/name` as the last delivery said |
| `last_delivery_at`, `last_refused_at` | timestamptz | yes | — |
| `created_at`, `created_by`, `updated_at`, `updated_by` | — | — | as sibling tables |

`github_hook_lookup` (new, instance-level, on the ERD §0.1 exception list)

| Column | Type | Null | Constraint / note |
|---|---|---|---|
| `hook_id` | uuid | no | PK, FK → `github_connection` ON DELETE CASCADE |
| `company_id` | uuid | no | FK → `company`; a target, never a discriminator. Nothing else |

`issue_pull_request` (new, Tracker)

| Column | Type | Null | Constraint / note |
|---|---|---|---|
| `id` | uuid | no | PK |
| `company_id`, `project_id`, `issue_id` | uuid | no | `issue_id` FK ON DELETE CASCADE |
| `url` | text | no | ≤ 2000; unique `(company_id, issue_id, url)`; index `(company_id, project_id, url)` |
| `repository_name`, `number`, `title`, `base_branch`, `author_login` | text, int | no | title cut to 500 |
| `state` | text | no | `CHECK IN ('DRAFT','OPEN','CLOSED','MERGED')` |
| `delivers`, `into_default`, `from_fork` | boolean | no | — |
| `merge_held` | boolean | no | merged while another delivering one was open; cleared on completing |
| `github_updated_at` | timestamptz | no | the stale-event check |
| `created_at`, `updated_at` | timestamptz | no | — |

No foreign key to the connection: disconnecting a repository keeps what already happened.

`issue` (changed): `merge_waiting text NULL CHECK (merge_waiting IN
('NEEDS_STACK','NEEDS_SECOND_PERSON','MOVE_NOT_ALLOWED'))`.

### Reference and seed data

None. No existing row changes.

### Ownership

Integration owns the connection and the lookup. Work owns the links and the mark. Release membership is
still written by the Releases module's own operation, through the mover.

### Migrations

After plan 037's `V21`/`V22`: **`V23__pull_requests.sql`**, additive: the three tables, their policies
and grants, and `issue.merge_waiting`. Later features continue from `V24`.

### Open questions

None.

### Routed to data-architect

None: additive tables.

## Experience

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Settings → Repositories | `frontend/src/features/settings/RepositoriesSettingsPage.tsx`, F3 (stack column) | a GitHub cell and a setup dialog |
| Issue page's pull request panel | `frontend/src/features/tracker/TaskPanels.tsx` | a list of linked pull requests, a branch name, a banner |
| Board card face | F4 spec S1 | one mark |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Manager | connect a repository, check it works | once per repository | routine | AC1–AC3 |
| U2 | Member | get the branch name, see the pull request on the issue | many times a day | routine | AC4, AC18, AC20 |
| U3 | Member | finish a merge the product could not place | weekly | routine | AC13–AC16 |

### Navigation

No new destination.

### Journeys

**J1 — U1 connect** (target: 3 steps in the product)
1. S1 — **Connect** on the repository's row → `POST …/github-connection` → the dialog with address and
   secret
2. In GitHub: Settings → Webhooks → Add: the address, `application/json`, the secret, **Pull requests**
3. S1 — the row shows **Connected** and the last delivery
**Acceptance:** AC1

**J2 — U2 from issue to release** (target: 1 step in the product)
1. S2 — **Copy branch name**
2. Outside: push, open, merge
3. S3 — the card is in In review, then in its stack's group
**Acceptance:** AC4, AC6, AC20

**J3 — U3 a waiting merge** (target: 2 steps)
1. S3 — the card shows the mark; open it
2. S2 — the banner says why; **Add to release** (after picking a stack for `NEEDS_STACK`)
Failure: the assignee under review-to-close is refused with today's message.
**Acceptance:** AC13, AC14, AC16

### Screens

#### S1 — Settings → Repositories (delta)

**Actors:** Manager · each row gains **GitHub**: *Not connected* + **Connect** · *Waiting for the first
delivery* · *Connected — <time ago>*, with *A delivery was refused <time ago>: check the secret* when
the refusal is the newer one. Row menu: **Setup details**, **New secret** (confirm: the old one stops
working), **Disconnect** (confirm).
**Dialog:** address with copy, secret with copy and "shown once", content type, the one event.
**States:** loaded · loading · failed (`DataRegion`) · not a Manager: the cell shows state only if the
list is readable, else nothing.
**Test ids:** `Repositories.GitHub.<repositoryId>` · `GitHubSetup.Dialog` · `GitHubSetup.Secret`

#### S2 — Issue page (delta)

**Branch** field with **Copy branch name**. **Pull requests** panel: one row per link — repository `#n`,
title (external link), state badge (Draft, Open, Merged, Closed), author, "into <branch>" when merged
elsewhere, "mentions" when it does not deliver. The hand-reported `prUrl` shows as a row of its own when
no link has that address. **Merge banner** when waiting:

| Reason | Text |
|---|---|
| `NEEDS_STACK` | Merged, but not in a release: choose a stack, then add it to the release. |
| `NEEDS_SECOND_PERSON` | Merged, but not in a release: somebody other than the assignee has to add it. |
| `MOVE_NOT_ALLOWED` | Merged, but the workflow does not allow this status to move to Done. |

**Test ids:** `IssueDetail.BranchName` · `IssueDetail.PullRequests` · `IssueDetail.MergeWaiting`

#### S3 — Board card (delta)

A mark **Merged · needs a stack / a second person / a move**, text and icon, beside the Blocked mark.
**Test id:** `ProjectBoard.Card.<key>.MergeWaiting`

### Rendering plan

All client-rendered: a Vite SPA behind sign-in (CLAUDE.md).

### Screen ↔ endpoint matrix

| Screen | Read | Write |
|---|---|---|
| S1 | `GET /projects/{id}/repositories`, `GET /projects/{id}/github-connections` | `POST`, `DELETE …/repositories/{repositoryId}/github-connection` |
| S2 | `GET /issues/{key}` | include, `PATCH /issues/{key}` (F3, unchanged) |
| S3 | `GET /boards/{boardId}/cards` | — |

### Cross-cutting

The secret is never kept in the query cache or in the URL. State and reason are words, never colour
alone.

### Open questions

None.

## API surface

### Builds on

Repository, issue and board endpoints of `docs/specs/openapi.yaml`; F3's include; F4's move.

### API-wide contract

Unchanged: problem details with a `type`, `404` for what a caller may not see. **One exception to the
401 rule:** the delivery endpoint takes no session or token; its signature is its credential.

### Endpoint map

| Method | Path | Name | Change | Auth |
|---|---|---|---|---|
| GET | `/projects/{projectId}/github-connections` | listGithubConnections | **new** | `project:settings` |
| POST | `/projects/{projectId}/repositories/{repositoryId}/github-connection` | connectGithub | **new** | `project:settings` |
| DELETE | the same | disconnectGithub | **new** | `project:settings` |
| POST | `/hooks/github/{hookId}` | receiveGithubDelivery | **new** | signature, `security: []` |
| GET | `/issues/{key}` | getIssue | `pullRequests`, `branchName`, `mergeWaiting` | as today |
| GET | `/boards/{boardId}/cards` | getBoardCards | `mergeWaiting` on a card | as today |

### Shared schemas

- `GithubConnection`: `repositoryId`, `hookUrl`, `fullName` (nullable), `createdAt`, `lastDeliveryAt`,
  `lastRefusedAt` (nullable). All required.
- `GithubConnectionSecret`: `connection`, `secret`. Both required. Only `connectGithub` returns it.
- `IssuePullRequest`: `repository`, `number`, `title`, `url`, `state`, `baseBranch`,
  `intoDefaultBranch`, `delivers`, `fromFork`, `authorLogin`, `updatedAt`. All required.
- `PullRequestState`: `DRAFT | OPEN | CLOSED | MERGED`.
- `MergeWaitingReason`: `NEEDS_STACK | NEEDS_SECOND_PERSON | MOVE_NOT_ALLOWED`.
- `Issue`: `pullRequests` (array, required), `branchName` (required), `mergeWaiting` (nullable,
  required). Board card: `mergeWaiting` (nullable, required).

### Validation & error contract

The table under `## Error handling`.

### Endpoints

#### POST `…/repositories/{repositoryId}/github-connection`

No body. `201` the first time, `200` after: a new 32-byte random secret replaces the old one, the
address stays. Audit `repository.github_connected` or `…_secret_rotated`, never the secret.

#### POST `/hooks/github/{hookId}`

Headers `X-GitHub-Event`, `X-Hub-Signature-256: sha256=<hex HMAC of the raw body>`, compared in constant
time. `200` for `ping`; `202` for `pull_request` actions `opened`, `reopened`, `edited`,
`ready_for_review`, `converted_to_draft`, `closed`, and for everything ignored.

#### `branchName`

The key in lower case, `-`, the title in lower case with every run of characters outside `a–z0–9` as one
`-`, trimmed, the whole cut to 60 characters. Key alone when the title leaves nothing.

### Pagination, filtering & sorting

The connection list is unpaged (as repositories are). An issue's pull requests are ordered newest
`updatedAt` first.

### Versioning & deprecation

Additive. `prUrl` stays.

### Outbound webhooks

None.

### Consumers

SPA settings, issue and board; CLI `issue show`; MCP `tcms_read_issue`, `tcms_read_board`; GitHub.

### Open questions

None.

## Integrations

### Builds on

| Dependency | Defined in | This feature |
|---|---|---|
| `SecretCipher`, `Tcms:Integration:SecretKey` | plan 029 | seals the webhook secret |
| The instance's public address, `Tcms:Invitation:BaseUrl` | `Tcms.Auth/Oidc/OidcOptions.cs` | the webhook address is built from it |
| The outbox | `Tcms.Tenancy/Outbox/` | one new event type |

### Register

| # | System | What it does for us | Direction | Protocol | Criticality | Account owner | Status |
|---|---|---|---|---|---|---|---|
| X1 | GitHub | says what happened to a pull request | inbound | webhook over HTTPS | **degraded** — cards are moved by hand or by assistants | each repository's admin | per repository, set up by a person |

### Dependencies

#### X1 — GitHub (webhooks)

**Purpose:** pull request events for connected repositories.
**Direction:** inbound · **Criticality:** degraded
**Docs:** https://docs.github.com/en/webhooks/webhook-events-and-payloads#pull_request ·
**API version pinned to:** none exists for webhook payloads; only the fields named here are read
**Acceptance:** AC1, AC3–AC6

**Auth** — HMAC-SHA256 with the per-repository secret; rotated by **New secret**.
**Configuration** — none new per environment; the secret is per repository, in the database.
**Environments** — each instance has its own webhooks; nothing is shared.
**Limits & budget:** GitHub gives a delivery 10 seconds and caps a payload at 25 MB · tens of events a
day per repository · the receiver does one lookup, one HMAC and one insert.
**Resilience** — GitHub does **not** redeliver by itself: a lost delivery is redelivered from the
webhook's **Recent Deliveries**, and applying it twice is harmless. Nothing is polled or backfilled: a
pull request opened before connecting is picked up at its next change.
**Inbound webhook** — `POST /api/v1/hooks/github/{hookId}`; replay changes nothing (only a change of
state acts); ordering by the pull request's `updated_at`; fast answer, work through the outbox.
**Data crossing the boundary:** title, branch names, description (read for keys, not stored), state,
author's login, address. No code.
**Local dev & test** — `scripts/github-hook/send.py` signs and posts sample payloads at a local stack;
tests post the same way. No GitHub account is needed.
**Open questions:** none

### Secrets

| Secret | Store | Environments | Provisioned by | Needed by | Rotation | Status |
|---|---|---|---|---|---|---|
| webhook secret, one per repository | `github_connection.secret`, sealed | each instance | the product, shown to a Manager once | the receiver | **New secret** | made on connect |

### Failure matrix

| System | If it is slow | If it is down | If it returns garbage | User-visible effect |
|---|---|---|---|---|
| GitHub | a card moves late | nothing arrives; cards move by hand | `400`, nothing changes; the delivery shows red in GitHub | the card does not move; the last delivery time on the repository is old |

### Blocking unknowns

None for the build. A real delivery needs an instance GitHub can reach over HTTPS; a LAN-only instance
receives nothing. That is checked by the plan's human task.

### Local development

Everything runs with nothing provisioned: the sender script stands in for GitHub.

### Routed to `devops-engineer`

| Need | Why |
|---|---|
| The reverse proxy passes `POST /api/v1/hooks/github/*` with bodies to 5 MB, on a public HTTPS address | GitHub has to reach it |

## Decisions from the interview

None asked: every open call follows common practice in comparable trackers, follows from F3's and F4's
specs, or is cheap to change.

## Defaults taken

- **Review-to-close holds on a merge**: an assigned issue waits for a second person and says so — F4
  says the rule applies to every path into the release (AC11 there), and a self-merge is that path. It is
  off by default; letting a merge through instead is one condition.
- A merge the product cannot place keeps the card where it is, marked, rather than moving it to Done
  outside a release, where it would leave the board after 14 days and no tester would see it.
- A pull request delivers an issue by its title or branch, or by a closing word in the description; a
  bare mention in the description moves nothing — GitHub's closing words, Linear's branch rule.
- An issue with several pull requests is complete when the last one is, not the first — a release should
  not list half a change.
- Only a merge into the repository's default branch counts — how GitHub's closing words behave.
- A draft pull request means Working, not In review — nobody is asked to review a draft.
- A closed pull request returns an In review card to Working; automation never takes a card out of Done.
- A revert pull request moves nothing; a person takes the issue out of the release.
- A fork's pull request moves nothing until a maintainer merges it — a stranger must not move cards.
- A follow-up merged for an issue already in a cut release changes nothing but the issue's list: an
  issue is in one release at a time.
- A repository moves only its own project's issues; two projects sharing a repository add two webhooks.
- Only a Manager connects a repository, like every project setting.
- The issue offers a branch name to copy — Linear and Jira do, and it is how linking becomes automatic.
- The card shows a mark only when a person is needed; pull requests are listed on the issue.
- Epics are listed against a pull request and never moved (F4: epics are not cards on the board).

## Engineering calls

- One webhook per repository with its own secret; the product holds no GitHub token and calls nothing.
- The company is found through an instance-level table holding only the hook id and the company, the
  `api_token_lookup` decision again; putting the company in the address would let a request choose it.
  Nothing in the body is read before the signature is checked.
- The receiver and the tracker meet through the outbox, so a card moves within about a minute and a
  failure is retried instead of lost.
- Cards move on a change of the stored pull request, not on each delivery: redelivery needs no dedupe
  table and never fights a person's move.
- Automation goes through the one status mover, so the workflow, the release effect and history are the
  same as for a person; it records no user, and the permission it rests on is the Manager's connect.
- The waiting mark is a column on the issue, cleared by the mover, so no path can leave it stale.
- The issue keeps its hand-reported `prUrl`; linked pull requests are a separate list, because a link a
  person typed may be on any host.
- A request body is capped at 5 MB.
