# Parallel work rules

Two agents in one tree once produced **three silent losses of committed work** — a rebase, an
unrelated commit reverting a doc as collateral, and a stale re-application wiping a later change — with
no conflict, no error and a clean `git status` throughout
(`docs/plans/2026-07-31-parallel-execution-rework.md` §0). Concurrent work in one tree takes disjoint
files.

**In a second checkout** — the concurrency-worktree exception to "do not branch per task", and what
Plan Queue gives each plan — these bind:

- **Resolve the contract, then regenerate.** Each lane may change `openapi.yaml`; the two `schema`
  files and `ContractModels.g.cs` are generated, and two regenerations do not merge. At integration,
  resolve the *contract* keeping both sides, then regenerate all three — never hand-merge the output.
  ~~**One contract holder**: `openapi.yaml`, `npm run gen:api` and `Tcms.ContractGen` belong to
  exactly one lane~~ → superseded 2026-12-21: plans 040–050 run in parallel, each with its own
  contract change, integrated as below.
- **Pre-assign migration numbers, renumber at integration in landing order.** DbUp applies every
  `V<n>__*.sql` its journal does not hold, so a `V16` landing after a `V17` **runs without complaint
  on an already-migrated database**, in a different order from a fresh one. Testcontainers cannot see
  this — it migrates a fresh container every time. Two files with the same number fail the run, so two
  lanes that each add one find out at integration, not before. ~~`out-of-order` is unset, so Flyway
  refused the late number, and two `V20__*.sql` produced no conflict at all~~ → superseded 2026-12-19
  (plan 033).
- ~~**Pre-assign the fixture UUID prefix space.** Hand-managed, no check behind it, collided five
  times (§19 … §62). Two lanes take the same prefix and merge clean; `project_pkey` fails at
  runtime.~~ → superseded 2026-12-19: the .NET fixtures mint their ids from a generator.
- **One writer for `docs/agent-context/*.md`.** Two agents of the same type write the same file.

## Plans in parallel (2026-12-21)

Plan Queue runs each plan on its own branch in its own worktree, and a plan starts when the plans its
`**Runs after:**` line names have merged. Plans 040–050 name only what they really build on, so
several run at once. What keeps that safe:

- **G1 integrates first.** The plan's whole-set task starts with `scripts/plan-integrate.sh <NNN> start`:
  it records the plan's own diff as `refs/plan-queue/<NNN>/base..head` (coverage is measured over
  those files, not over everything the merge brought), merges `master` into the plan branch, and
  renumbers the plan's migrations past the highest one `master` holds. Then the whole set runs on the
  integrated tree — every merged plan's tests included — and `scripts/plan-integrate.sh <NNN> done`
  ends it.
- **Only the compose stack is locked.** The walk and the telemetry smoke bring the compose stack up on
  fixed ports, so they run after `scripts/plan-integrate.sh <NNN> lock`, which takes the machine-wide
  stack lock (`<git common dir>/plan-queue-stack.lock`); `done` releases it. The test runs need no
  lock — Testcontainers takes free ports — so two plans' G1s test at once. A lock whose holder's
  worktree is gone, or older than 8 h, is taken over. ~~One whole set at a time, under a whole-set
  lock~~ → superseded 2026-12-21, the same day: only the fixed ports collide.
- **Test design runs beside the contract.** TD1 and TD2 read the spec, the plan and the harness,
  nothing C1 or B1 writes, so they start with the plan; Q1 still waits for TD2 and B1, and the code
  for Q1.
- **Migrations are named, not numbered, across plans.** A plan checks for another plan's migration as
  `V*__<name>.sql`, since its number can change at integration. Renumbering is safe only before the
  file reaches `master`: the lab applies `master`, and DbUp journals names.
- **DOC1 merges `master` again** before writing, so docs conflicts between plans resolve there, not
  in Plan Queue's final merge (which aborts on a conflict and leaves the branch for you).
- **What it does not cover:** a plan merging between another plan's G1 and that plan's own merge
  lands untested together with it. The next plan's G1, and the nightly `tests.yml`, test the
  combination.

A second stack for a concurrent browser pass is `cp .env.lane-b.example .env.lane-b`,
`docker compose --env-file .env.lane-b up`, and `npm run dev:lane-b` (Postgres 6432, backend 9080,
Keycloak 9081, SPA 6173). Its `COMPOSE_PROJECT_NAME` gives it its own database and blobs.
