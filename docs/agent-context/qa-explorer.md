<!-- orientation-cache v1 -->
# qa-explorer — orientation cache

**Last verified:** 2026-12-19
**Baseline commit:** `e9930f4d`
**Fingerprints (sha256, first 12):** `frontend/src/app/router.tsx` 32e807eabdd2 · `docs/specs/openapi.yaml` 440606775dce · `compose.yaml` bb8ffe963777

Trust this as a lead, not evidence.

## Running it (#volatile)
- Java: `docker compose up -d --build`, `docker compose run --rm backend seed-demo-data` (8080). Shipped seed needs four runs and leaves clients, billing, staffing, time, board, artifacts, report jobs, channels and tokens empty (plan 033 D20; the Java goes at I1).
- .NET: `docker compose --profile dotnet up -d --build backend-dotnet`, `… run --rm backend-dotnet seed-demo-data` (8082, own Postgres on 5433). `provision-company` and the other owner verbs need `-e ConnectionStrings__Owner=…` (finding W1-02).
- Own compose project (`COMPOSE_PROJECT_NAME=…`) keeps the walk off the default `tcms_pgdata` / `tcms_tcmsblobs` volumes.
- One Vite per backend: `VITE_API_PROXY_TARGET=… VITE_DEV_PORT=… npm run dev`. SPA faults: `window.tcmsFaults` (CLAUDE.md); they fake in the client, so no network request shows.

## Accounts and never-touch
- `seed-demo-data` prints the addresses and shared password. Northwind: `admin@`, `lead@`, `engineer@`, `viewer@northwind.test`; Vertex: `admin@vertex.test`.
- Full mode only on a local seeded stack. The lab and production are look-only. Never touch Docker volumes you did not create.

## Screen map
- Routes: `frontend/src/app/router.tsx`. Login fields `#email`, `#current-password`; button "Sign in".
- 213 screens as Northwind admin: per project (WEB, MOB, LEG, PAY) work, cases, suites, plans, runs, releases, docs, artifacts, reports, analytics, audit, staffing, settings/*; then account/*, admin/{audit,sso,teams,tokens}, clients, billing, staffing, timesheets, directory, org chart, team boards, search, help.
- All checked for Java↔.NET parity on 2026-12-19 (`docs/audits/033-dotnet-parity-walk.md`). No layout, accessibility or viewport pass yet.
- Scripts that walk and diff two backends: `evidence/2026-12-19-parity-walk/` (git-ignored; only in the checkout that ran it): `routes.py`, `walk.cjs`, `compare.py`, `apidiff.py`, `writes.py`, `concurrency.py`, `reports.py`, `ui*.cjs`.

## Open findings (2026-12-19)
- W1-01 Critical .NET case-attachment download 500 on non-ASCII name · W1-02 Major .NET owner verbs · W1-03 Major .NET security/cache headers · W1-04..07 Minor · W1-08..10 Cosmetic · W1-11..16 .NET better.
- Both backends: S1 parallel duplicate names 500 · S2 duplicate provider key 500 · S3 toast count under `tcmsFaults.status(503)` · S4 lockout shown as a connection problem · S5 loopback Slack webhook accepted · S6 release ignores `Idempotency-Key`.

## Glossary
- Company (isolation boundary) → Project (a whole client product) → suites. A suite is flat. Statuses are `#/statuses` rows; a case is `TC-n`, a run `TR-n`.

## Session log
- 2026-12-19 · EXPLORE (033 W1 parity walk) · created.
