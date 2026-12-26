# Business Model — TCMS

Read this file first, every session. One line per artifact; read the ones your task touches.
Populated 2026-08-03 by `be-documenter` from the backend implementation at `93444b2` — a FULL,
first-pass documentation run covering 6 confirmed functional areas. `work` (kanban board) and
`/reports` are deliberately parked, not documented. ~~All of `work` parked~~ → its descriptions,
comments and files are documented since 2026-12-20 (AREA-007, AREA-008); boards, statuses and Blocked since 2026-12-21 (AREA-011); the backlog
and time are still not. Stacks and releases are documented since 2026-12-20 (AREA-009, AREA-010); pull requests since 2026-12-21 (AREA-012). Connecting AI is documented since 2026-12-22 (AREA-013). The switches for Time, Staffing, Clients and Billing are
documented since 2026-12-22 (AREA-014); refinement proposals since 2026-12-23 (AREA-021); issue sorting since 2026-12-22 (AREA-015); cutting a release since 2026-12-22 (AREA-016); issues that need each other since 2026-12-22 (AREA-017); testing and closing a cut release since 2026-12-22 (AREA-018, AREA-019); what to check in each area of a cut release since 2026-12-23 (AREA-020); runbooks and runs since 2026-12-23 (AREA-022, AREA-023); test cases for each issue of a release are documented since 2026-12-23 (AREA-024); findings from test runs since 2026-12-23 (AREA-025); connecting an AI app with a token since 2026-12-26 (AREA-001), when signing in and joining a company moved to AREA-027; Home, what waits on whom, the digest and the AI share since 2026-12-23 (AREA-026); what those four modules do is in no guide (see `docs/features.md`).

## Areas
- [Identity & Access](areas/identity-access.md) — AREA-001 · Everyone signed in, Members, Managers, Company Admins · Staff projects, connect AI apps and pipelines · @ `97d662e7`
- [Signing in and joining a company](areas/signing-in.md) — AREA-027 · Invited people, Everyone, Operators · Invitations, passwords, company setup · @ `b4ecdae7`
- [Company & Project Administration](areas/company-project-administration.md) — AREA-002; provisioning, project creation, vocabularies, review policy settings · derived from code
- [Test Repository](areas/test-repository.md) — AREA-003; suite tree, test cases, bulk actions, shared condition/step libraries · derived from code
- [Test Execution](areas/test-execution.md) — AREA-004; plans, runs, results, evidence · derived from code
- [Review & Collaboration](areas/review-collaboration.md) — AREA-005; peer review, comments, reviewer assignment across cases/suites/plans · derived from code
- [Documentation](areas/documentation.md) — AREA-006; project spec pages, artifact register · derived from code
- [Work: descriptions, comments and files](areas/work.md) — AREA-007 · Members, Managers, Build pipelines · Write issue descriptions and comments, and attach, open and remove files · @ `b4ecdae7`
- [Disk space used by files](areas/storage.md) — AREA-008 · Company Admins, Instance Admins · See what attached files take on disk and when uploads are refused · @ `b4ecdae7`
- [Releases: planning work into each stack's open release](areas/releases.md) — AREA-009 · Members, Build pipelines · Plan issues into a stack's open release, move them in, edit it and read the release list · @ `1dc1f4e7`
- [Stacks: set up and retire](areas/stacks-setup.md) — AREA-010 · Managers · Add, rename, reorder, archive and delete a project's stacks, each with its open release · @ `efbc4415`
- [Boards: follow the work from To do to In release](areas/boards.md) — AREA-011 · Members, Managers, Build pipelines · Move cards into a stack's open release, block and unblock, refine stories, shape the workflow · @ `81092f46`
- [Pull requests: cards follow the code](areas/pull-requests.md) — AREA-012 · Managers, Members · Connect GitHub, name an issue in a pull request, read what each change does · @ `2e535040`
- [Connect AI: the assistant, your key and the server agent](areas/connect-ai.md) — AREA-013 · Everyone, Members, Managers, Operators · Own key, assistant, outside apps, server agent and AI work · @ `97d662e7`
- [Operations modules: switch Time, Staffing, Clients and Billing on or off](areas/operations-modules.md) — AREA-014 · Company Admins, Instance Admins, Everyone · Switch the four modules, and what each hides while off · @ `116487d2`
- [Issue sorting: area, audience, stack and a plain summary](areas/issue-sorting.md) — AREA-015 · Members, Managers · Set, confirm and queue the four values, keep the lists, decide proposed areas · @ `f642756d`
- [Releases: cut a release and share out its testing](areas/release-testing.md) — AREA-016 · Managers, Members · Cut a release, hold issues back, take areas and split them into parts · @ `1dc1f4e7`
- [Releases: issues that ship together](areas/release-needs.md) — AREA-017 · Members, Managers, Build pipelines · Say one issue needs another, and cut their releases together · @ `1dc1f4e7`
- [Releases: test a cut release](areas/release-verdicts.md) — AREA-018 · Members, Managers, Build pipelines · Record passed, failed or not tested, mark must-test and see where testing stands · @ `1dc1f4e7`
- [Releases: put a release into production and close it](areas/release-shipping.md) — AREA-019 · Members, Managers · Mark production, record the smoke test and close, carrying failures to the next release · @ `1dc1f4e7`
- [Releases: what to check in each area](areas/release-packs.md) — AREA-020 · Members · Read and write what to check, and copy a prompt for your assistant · @ `643e40f7`
- [Story refinement](areas/story-refinement.md) — AREA-021 · Members, Managers, Build pipelines · Ask for criteria and tasks, review them, accept or reject · @ `32caa305`
- [Releases: runs of a part, and what waits for you](areas/release-runs.md) — AREA-022 · Members, Managers · Have your assistant run a part, settle what waits and read runs · @ `4f341750`
- [Runbooks: the tests kept for each area](areas/runbooks.md) — AREA-023 · Members · Read and correct the notes and tests an assistant runs · @ `4f341750`
- [Releases: test cases for each issue](areas/release-cases.md) — AREA-024 · Members, Build pipelines · Accept suggested or proposed cases, read their results, run them · @ `e12dc2f2`
- [Releases: findings from testing](areas/release-findings.md) — AREA-025 · Members · Record what a run found, verify and log it, rule questions · @ `e28afccf`
- [Home: what waits on you and what was done](areas/home.md) — AREA-026 · Everyone on a project, Managers, Operators · Clear what waits, follow the work, read the digest and AI share · @ `93956ae9`

## Entities
- [Case/suite authoring lifecycle](entities/case-and-suite-lifecycle.md) — ENT-001; DRAFT→IN_REVIEW→APPROVED→DEPRECATED; owners: Test Repository, Review
- [Test plan lifecycle](entities/test-plan-lifecycle.md) — ENT-002; DRAFT→IN_REVIEW→APPROVED→ACTIVE→CLOSED; owner: Test Execution
- [Test run lifecycle](entities/test-run-lifecycle.md) — ENT-003; NOT_STARTED→IN_PROGRESS→COMPLETED/ABORTED; owner: Test Execution
- [Review record standing](entities/review-record.md) — ENT-004; OUTSIDE_REVIEW/IN_REVIEW/APPROVED, driven by ENT-001/ENT-002; owner: Review & Collaboration

- [AI job lifecycle](entities/ai-job-lifecycle.md) — ENT-005; Pending→Running→Done/Failed/Cancelled; owner: Connect AI
- [Release lifecycle](entities/release-lifecycle.md) — ENT-006; Open→Cut→(in production)→Closed, with the needs check on each step; owners: Releases, Stacks, Cut a release, Issues that ship together, Test a cut release, Production and closing
- [An issue's test state in a release](entities/issue-test-state.md) — ENT-007; To test/Passed/Failed/Ready to re-test/Not tested, and area states; owner: Test a cut release
- [Refinement item lifecycle](entities/refinement-item-lifecycle.md) — ENT-008; Waiting→Accepted/Rejected/Superseded; owner: Story refinement
- [Runbook run lifecycle](entities/runbook-run-lifecycle.md) — ENT-009; Running→Finished/Abandoned; owner: Runs of a part
- [Case suggestion and proposed case lifecycle](entities/case-suggestion-lifecycle.md) — ENT-010; Waiting→Accepted/Rejected; owner: Test cases for each issue
- [Finding lifecycle](entities/finding-lifecycle.md) — ENT-011; To verify→Logged/Closed, reopenable; owner: Findings from testing

## Flows
- [Onboarding and access](flows/onboarding-and-access.md) — FLOW-001; provision → invite → accept → get staffed
- [Author, review, approve a case](flows/author-review-approve-a-case.md) — FLOW-002; happy path + send-back/retire branches
- [Plan, run, execute, close](flows/plan-run-execute-close.md) — FLOW-003; happy path + abort/reopen branches

## Decisions
- [Permission scope resolution](decisions/permission-scope-resolution.md) — DEC-001; hit policy first-applicable-with-override; contributed by all six areas' write gates
- [Review tier gate](decisions/review-tier-gate.md) — DEC-002; hit policy first-applicable; contributed by Review & Collaboration
- [What a sorting run may write](decisions/sorting-write-rules.md) — DEC-003; hit policy first-applicable; contributed by Issue sorting
- [Who may replace a sheet entry](decisions/sheet-write-rules.md) — DEC-004; hit policy first-applicable; contributed by What to check in each area
- [What becomes of one filed item](decisions/refinement-filing-rules.md) — DEC-005; hit policy first-applicable; contributed by Story refinement
- [What a finished run found for one issue](decisions/run-outcome-rules.md) — DEC-006; hit policy first-applicable; contributed by Runs of a part
- [What a finished run records, and what waits](decisions/run-recording-rules.md) — DEC-007; hit policy first-applicable; contributed by Runs of a part
- [How a linked case reads for a release](decisions/linked-case-result-rules.md) — DEC-008; hit policy first-applicable; contributed by Test cases for each issue
- [What a finding may be logged as](decisions/finding-logging-rules.md) — DEC-009; hit policy first-applicable; contributed by Findings from testing
- [Whose a waiting item is](decisions/waiting-item-owner-rules.md) — DEC-010; hit policy unique by kind; contributed by Home
- [Who made a change to an issue](decisions/change-actor-rules.md) — DEC-011; hit policy first-applicable; contributed by Home

## Cross-cutting
- [Glossary](glossary.md) — canonical terms; "project" ≠ "feature," "company" not "tenant"
- [System overview](system-overview.md) — 27 areas documented; parked: the backlog and time of `work`, and `/reports`
- [Active context](active-context.md) — last touched 2026-12-23 (plan 049); open questions in one list, plus each guide's own

No `interaction-map.md` yet — no cross-area conflict sweep has been run against this model
(that is `business-analyst`'s job, not this documentation pass's).
