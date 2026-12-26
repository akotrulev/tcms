# System Overview — TCMS

**Created:** 2026-08-03 · **Last updated:** 2026-12-23 (area 26) · **Owned by:** `be-shared-business-documentation`
**Derived from:** code by `be-documenter` @ `93444b2` on 2026-08-03

## What this system is, for whom

A self-hosted test case management system for an organisation that runs testing services (or
an internal QA function) for **multiple separate client companies from one deployment**. It is
not a test runner (it records results others produce), not a defect tracker (it links out to
one), and not public self-service SaaS (a company only exists because an operator provisioned
it). `#inferred`, matching the framing given at the start of this run and consistent with every
area traced — no self-service signup path exists anywhere in the code (AREA-001, AREA-002).

## The hierarchy

**Instance** (one deployment) → **Company** (a separate client organisation — the hard
isolation boundary) → **Project** (one whole client product or engagement, not a feature) →
suite tree / plans / runs / documentation, all scoped to the project. `#observed`, confirmed by
the `company_id`/RLS pattern referenced throughout every controller read this session and by
`docs/specs/2026-07-30-tcms-erd.md` §0.1 (authoritative, referenced not re-verified line by
line this session).

## The ~~six~~ → ~~fourteen~~ → ~~fifteen~~ → ~~sixteen~~ → ~~seventeen~~ → ~~nineteen~~ → ~~twenty~~ → ~~twenty-one~~ → ~~twenty-three~~ → ~~twenty-five~~ → ~~twenty-six~~ → twenty-seven functional areas

| Area | File | Covers |
|---|---|---|
| AREA-001 | [Identity & Access](areas/identity-access.md) | Roles, permissions, teams, who is on a project, connecting AI apps with a token and pipelines |
| AREA-002 | [Company & Project Administration](areas/company-project-administration.md) | Provisioning, project creation, vocabularies, review policy settings |
| AREA-003 | [Test Repository](areas/test-repository.md) | Suites, test cases, bulk actions, shared libraries |
| AREA-004 | [Test Execution](areas/test-execution.md) | Plans, runs, results, evidence |
| AREA-005 | [Review & Collaboration](areas/review-collaboration.md) | Peer review, comments, reviewer assignment — across cases, suites, plans |
| AREA-006 | [Documentation](areas/documentation.md) | Project spec pages, artifact register |
| AREA-007 | [Work: descriptions, comments and files](areas/work.md) | Issue descriptions and comments in Markdown, files on them, command line and assistants |
| AREA-008 | [Disk space used by files](areas/storage.md) | What files take on disk, for Company Admins and the Instance Admin; when uploads are refused |
| AREA-009 | [Releases: planning work into each stack's open release](areas/releases.md) | Tagging an issue with a stack, targeting and moving into the open release, the release list, timeline, calendar and burn-up, from the web, command line and assistants |
| AREA-010 | [Stacks: set up and retire](areas/stacks-setup.md) | A Manager's stacks: add, rename, reorder, archive, delete, each with its one open release; imported releases |
| AREA-011 | [Boards: follow the work from To do to In release](areas/boards.md) | The Board and Refinement boards, the six statuses, moving a card into and out of a stack's open release, Blocked, a Manager's workflow and columns, from the web, command line and assistants |
| AREA-012 | [Pull requests: cards follow the code](areas/pull-requests.md) | A Manager connects a GitHub repository; a pull request that names an issue moves its card to In review and into the open release, and a merge that cannot finish the issue marks the card with the reason |
| AREA-013 | [Connect AI](areas/connect-ai.md) | A person's own model key and the assistant, outside apps connecting by address with a sign-in or a pasted token, a Manager's server agent and the list of AI work, for everyone, Members, Managers and operators; off until an operator switches it on |
| AREA-014 | [Operations modules](areas/operations-modules.md) | A Company Admin or Instance Admin switches Time, Staffing, Clients and Billing on or off; a new company has all four off |
| AREA-015 | [Issue sorting](areas/issue-sorting.md) | Every issue gets an area, an audience, a stack and a one-line summary, by hand or by AI; a person confirms, and a Manager decides proposed areas |
| AREA-016 | [Releases: cut a release and share out its testing](areas/release-testing.md) | A Manager cuts a stack's open release and holds issues back; testers get it by audience and area, with an owner for each area and large areas split into parts |
| AREA-017 | [Releases: issues that ship together](areas/release-needs.md) | A Member says an issue needs an issue of another stack; a cut that would leave it behind warns, and the releases of several stacks can be cut together |
| AREA-018 | [Releases: test a cut release](areas/release-verdicts.md) | Testers record passed, failed or not tested on each issue of a cut release; a failure sends it back to Working; areas read To do, In test or Tested |
| AREA-019 | [Releases: put a release into production and close it](areas/release-shipping.md) | A Member marks a release as in production, records its smoke test and closes it; what still fails moves to the next release |
| AREA-020 | [Releases: what to check in each area](areas/release-packs.md) | Each area of a cut release gets a sheet of what to check per issue, written by AI, a person or an assistant, and a prompt that sets a tester's assistant to work on it |
| AREA-021 | [Story refinement](areas/story-refinement.md) | A Member asks for acceptance criteria and a breakdown of an epic or story, or an assistant files them; a person accepts, edits or rejects each item |
| AREA-022 | [Releases: runs of a part, and what waits for you](areas/release-runs.md) | A tester's assistant runs one part of a cut release and reports back; passes are recorded, failures and must-test screens wait for a person |
| AREA-023 | [Runbooks: the tests kept for each area](areas/runbooks.md) | The notes and test scripts an assistant runs for an area, kept from release to release and corrected by Members |
| AREA-024 | [Releases: test cases for each issue](areas/release-cases.md) | Cases are suggested or proposed for an issue and a person decides; a cut release shows how they did and they can be run from it |
| AREA-025 | [Releases: findings from testing](areas/release-findings.md) | What a run found is kept as a full report; a person verifies it into a new bug, a failed result or a link to an open issue, or rules and closes it |
| AREA-026 | [Home: what waits on you and what was done](areas/home.md) | The screen the product opens on: what waits on the reader, what is in progress and done, a daily or requested digest and the share of issue changes AI made; a Manager switches the daily digest off |
| AREA-027 | [Signing in and joining a company](areas/signing-in.md) | Accepting an invitation, signing in and out, passwords and other sessions, and an operator setting up a company |

**Parked, not documented:** ~~the `work` module (kanban board / work items)~~ → its backlog and time (descriptions, comments and files are AREA-007, 2026-12-20; boards, statuses and Blocked are AREA-011, 2026-12-21; pull requests are AREA-012, 2026-12-21) — flagged by
the requester as in-flight/uncommitted on 2026-08-03; and `/reports` — designed but not implemented
(confirmed as dead contract by the orientation cache, not independently re-verified this
session).

## Two rules that cut across every area

1. **Two independent gates, always in this order: is this company yours, then do you hold a
   grant on this specific project.** Company membership alone shows nothing about any project
   (AREA-001). Every area's endpoints re-use the same visibility check rather than each
   inventing its own. `#observed`, repeated verbatim across every controller header read this
   session.
2. **An unreachable target is always 404, never 403, and a permission refusal is always 403,
   never disguised as a 404.** A caller can never learn whether something exists in another
   client's company, or infer anything about a colleague's grants, from the shape of a
   refusal. `#observed`, confirmed in every controller across all six areas.

## Project roles

A project has two roles, Manager and Member (since 2026-12-20). A Member does the project's work; a
Manager also runs its settings, stacks, people, CI credentials, time approval and audit trail. Releases are edited by a Member, and a Manager cuts them (plan 041); a Member verifies and logs what testing found, and rules its questions (plan 046); a Member records test results (a finished runbook run records passes too, plan 045), marks a release as in production and closes it (plan 043). A Member accepts or rejects the test cases suggested or proposed for an issue (plan 047). A Member reads and
writes each area's sheet, and a Manager sets a stack's test procedure (plan 044). An AI
assistant never has more than a Member's reach. See [Identity & Access](areas/identity-access.md).

## Cross-area journeys

- **Onboarding → staffed on a project** — FLOW-001, spans AREA-001 and AREA-002.
- **Author a case, get it reviewed, get it approved** — FLOW-002, spans AREA-003 and AREA-005;
  the identical shape applies to suites, and a close cousin applies to plans (ENT-002).
- **Plan a release, run it, execute, close** — FLOW-003, entirely within AREA-004, but a plan or
  a case can be under review (AREA-005) at any point along the way.

## Shared entities (state machines used by more than one area)

- ENT-001 — Test case / suite authoring lifecycle (AREA-003, driving AREA-005)
- ENT-002 — Test plan lifecycle (AREA-004, driving AREA-005)
- ENT-003 — Test run lifecycle (AREA-004 only)
- ENT-004 — Review record standing (AREA-005, driven by ENT-001/ENT-002)

## Shared decision points

- DEC-001 — Which permission a caller effectively holds on a project (feeds every area's write
  gates)
- DEC-002 — Which permission a review act needs, per subject type (AREA-005)

## Coverage note

This is a full-breadth, moderate-depth first pass across all six confirmed areas — every
controller and its primary service were read; some second- and third-order services (the
dashboard, condition/shared-step validation internals, plan statistics, classification
reconciliation) were traced at the depth the orientation cache already documents rather than
independently re-read line-by-line. Those are flagged `#inferred` with their source in the
relevant area file rather than presented as freshly `#observed`. See `active-context.md` for
the consolidated open-questions list.
