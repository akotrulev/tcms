# Parallel work rules

**Work is sequential.** Parallel lanes were tried three times (handoff §37, §41, §45) and
re-authorised once more on 2026-08-02 with a 4-agent cap, then reversed the same day. See
`docs/plans/2026-07-31-parallel-execution-rework.md` §0 for the incident that ended it: two agents in
one tree produced **three silent losses of committed work** — a rebase, an unrelated commit reverting
a doc as collateral, and a stale re-application wiping a later change — with no conflict, no error
and a clean `git status` throughout.

**One subagent at a time — ask before a second.** No agent may have more than one subagent running
concurrently. If a task genuinely needs two or more in parallel, say why it is safe (disjoint files,
no shared build directory, no shared contract or migration numbering) and **get the user's explicit
permission first**. Absent that permission, run them one after another. This is the same failure
mode as the lanes above: concurrent writers in one tree lose committed work silently.

**If a second checkout is ever genuinely needed** — the concurrency-worktree exception to "do not
branch per task" — these still bind, and are still not sufficient:

- **One contract holder.** `openapi.yaml`, `npm run gen:api` and `Tcms.ContractGen` belong to exactly
  one lane; the two `schema` files and `ContractModels.g.cs` are generated and two regenerations do
  not merge. Resolve the *contract*, then regenerate — never hand-merge the output.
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

A second stack for a concurrent browser pass is `cp .env.lane-b.example .env.lane-b`,
`docker compose --env-file .env.lane-b up`, and `npm run dev:lane-b` (Postgres 6432, backend 9080,
Keycloak 9081, SPA 6173). Its `COMPOSE_PROJECT_NAME` gives it its own database and blobs.
