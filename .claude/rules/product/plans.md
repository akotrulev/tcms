---
paths:
  - "docs/plans/*.md"
  - "docs/plans/implemented/*.md"
---

<!-- product rules v8 (2026-12-26): plans. Installed by /product:rules; edit to fit this project, re-run to compare with the plugin's copy. -->

# Plan document standards

Apply to every plan you write, edit, run a task from, or review. Severity: **blocker** makes a session or the queue act wrongly, **major** misleads or loses the record, **minor** is shape. The full format is the `product` plugin's `writing-plans/references/plan-format.md`.

**The project wins.** Where the project's `CLAUDE.md`, a `docs/plans/README.md` or the plan itself states its own plan rules, follow the project and do not flag it. A plan's own `## Close-out — every task` is the close-out its tasks run.

## The document

- One self-contained file: context, decisions, tasks and one prompt per task; no companion file. *major*
- `docs/plans/NNN-<slug>.md`. `NNN` is zero-padded and its high-water mark spans `docs/plans/` and `docs/plans/implemented/`; never reused, never renumbered. *blocker*
- Title `# NNN — <Title> — plan (YYYY-MM-DD)`, `**Goal:**`, then `**Status:**`: built, next, built but unverified (never just "in progress"). *major*
- Narrative first, tasks last, in the order of plan-format §2, ending in `## Close-out — every task` and `## Prompts — one per task`. *major*
- One flat ordered list of **tasks**: no phases, slices, stages or milestones. "Step" names only a task's internal actions. *minor*
- No `TODO`, "handle edge cases", "similar to B2", or an undefined type, file or command. An unknown is `[TBD — <who decides, by when>]` plus an open question. *major*
- A system plan (`docs/plans/*-system.md`) follows `system-plans.md` for its feature blocks and prompts: its features carry no `Stack`, `Agent`, `Budget` or `Gate`, and Plan Queue runs them one at a time, each a `/product:plan-feature` interview. *major*

## Tasks

- Ids are a family letter and a number (`C1`, `B2`, `Q1`, `F3`, `H1`), in execution order, never renumbered. An unnecessary task is marked with why, never deleted. *blocker*
- Exactly one `**Stack:**` (plan-format §4's list) and one exact catalog `**Agent:**`; a `human` task names its `**Owner:**`. A task touching the API tree and the web tree is two tasks, at any size. *blocker*
- One `**Deliverable:**`: a checkable result, not an activity. Done means it exists, not that the bullets ran. *major*
- `**Depends on:**` points backwards only and names every earlier task whose files overlap or that builds the same tree. *blocker*
- `**Budget:**` is `~<n>k` with its drivers itemized; over ~150k it names a split inside its own stack. *minor*
- `**Gate: own tests**` names filtered commands that build what the task touched and run the tests it wrote itself, the acceptance tests bound to its own deliverable (usually one to three files, turned green) and the static checks over its files, on a small core budget, on ports of its own, under no machine-wide lock; a `Q` task's build its test project and list its tests, running none; `**Gate: none**` says why. A task never runs another task's tests, a coverage measurement, another plan's tests, the smoke suite or the unfiltered suite (plan-format §5). *major*
- No task checks its work by hand: no launching the app, driving a browser, simulator or emulator, calling an endpoint, dry run, screenshot read back, telemetry query or checklist walk, in a gate line, a bullet or a prompt. What needs proving is a test; the rest is `built but unverified` in `Status:`. *major*
- The gate task is the plan's one run under the project's test lock: the smoke suite plus every test the plan wrote, the first time they run together, then the ≥ 80% branch floor over the plan's code, measured there once; it fixes what it finds and holds no feature work. A runbook run plan says `Gate task: none — <why>` in its header instead (plan-format §5). The project's whole e2e suite runs in its nightly CI run; each test red there goes on the project's tracked list with an owner and comes off it only when a nightly run is green for it. *major*
- The last task's gate carries the fix loop of plan-format §5. Never a full run to check one fix; a failure that moves between runs is an isolation or scheduling defect fixed in the code, never retried until green. In a `Q` test or fixture the task that runs it first repairs wiring only, named in `As built`; what a test asserts is a `D<n>`, the test left as it is. *major*
- Order is plan-format §4's: human prerequisites first, then the contract and stubs answering `501 not-implemented`, each carrying its endpoint's authorization, then `TD`, then the tests one task ahead of the code: every implementation task with a rule or an access decision to prove has its own `Q` task and depends on it, never on a later one (`Q1`, then `B1` beside `Q2`, then `B2` beside `Q3`); a `Q` task never waits for an implementation task and writes a compile unit of its own; a client task never waits for its server task. *major*
- An acceptance test proves a business rule or an access decision; who may call each route is one route walk per API, never a `401` or `403` test per endpoint. A criterion that is only a field's own rule (required, length, format, an unknown id) is a unit test, named with its `AC<k>` in a bullet of the implementation task; a task with only such criteria has no `Q` task and says so (plan-format §4). *major*
- The plan's last task is `DOC1`, stack `docs`, agent `documenter` or `feature-documenter`, depending on the gate task (plan-format §5); the gate task writes no product documentation. Left out only with `Documentation task: none — <why>`. *major*
- A plan that delivers a feature plans its testing: `TD` tasks (the test plan, then the test cases) keyed to the feature spec's `## Acceptance criteria`, each case citing `<spec> AC<k>`, before the `Q` tasks (plan-format §4). A plan built from a story backlog qualifies the same way, citing `US<n> AC<k>`. One with acceptance criteria and no `TD` tasks says in its header who opted out and why. *major*
- A test task asserts each computed figure as the literal of its case's worked example on staged inputs. Its prompt never asks for a calculator, formula copy or rate table that derives expected values, nor a coverage floor over one (plan-format §4). *major*
- `**Not in <id>:**` names what belongs elsewhere. A stack-cut task that cannot be demonstrated says so; never a fake success or an empty list. *major*
- Acceptance tests a `Q` task wrote are read-only to every later task: wiring may be repaired by the task that runs them first, never an assertion, data or a timeout. A test you believe wrong stays red, recorded as a dated `D<n>` with both readings. *blocker*

## Prompts

- One block per unlanded task, in order, under the table (`# · Stack · Agent · Depends on · Runs beside · Budget`) and a "what runs together" line. *major*
- Heading `### <id> — <title> (<agent>, <stack>)`: id first, no `Prompt`/`Task` prefix, no other trailing parenthetical. The body (fenced or blockquote) follows after one blank line, nothing between. No other `###` inside `## Prompts`. *blocker*
- Body line 1 `Depends on: <ids>` or `Depends on: none`, this plan's ids only (`114 B1` reads as `B1`); line 2 `Agent: <agent> · Stack: <stack>`. *blocker*
- A block copies the task's deliverable, files and gate, adds the reading order (sections, never whole artifacts) and the task's traps, and never says "see the task". Gates run locally: never `ssh`, push before a gate, or copy the tree. *major*
- Every block reads `## Close-out — every task` last and ends `Close out per the plan's "Close-out — every task" before you stop.` That section is copied verbatim from plan-format §7. *blocker*
- A block that cannot be written yet is `**Blocked on <id>** — <id> writes this prompt when it lands, from …`; that task writes it before it stops, in another plan too. Never guess it. *major*

## Running a task: the close-out

The steps are plan-format §7's and the plan's own `## Close-out — every task`. The constraints:

- Commit on the current branch, your own files by path, never `git add -A`; never check out the default branch. With other tasks of the plan running beside you under Plan Queue, do not commit, stash, reset or check out. *blocker*
- Re-read the plan just before the close-out edits; touch only your task block, your prompt block and the landed line. *blocker*
- Delete your prompt only after the work is committed (under Plan Queue with tasks beside you, as your last edit); a stopped or blocked task keeps it, with `Picking up from:` or the blocker and its owner. *blocker*
- `As built` is dated and append-only; a divergence is a dated `D<n>`, never absorbed. *major*
- A plan is never edited after it moves to `docs/plans/implemented/`. *major*
