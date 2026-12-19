# devops-engineer — orientation cache

Written 2026-12-16 by plan 025 I1; rewritten 2026-12-19 by plan 033 I1, updated the same day by I3. Re-derive any lane whose key file changed
(`backend/Dockerfile`, `compose.yaml`, `.github/workflows/*.yml`, `deploy/`).

## Version lane (keyed to: backend/Dockerfile, backend/global.json, compose.yaml)

- One backend: .NET, `net10.0`, SDK from `backend/global.json` (10.0.405, latestFeature). Java is deleted (033 I1).
- Image: `dotnet/sdk:10.0-noble` → `aspnet:10.0-noble`, UID 10001, exec-form `HEALTHCHECK` through the `health` verb
  (the base has no wget/curl). Build context = repo root (embeds `docs/specs/openapi.yaml`); ignore file
  `backend/Dockerfile.dockerignore`. No `packages.lock.json`.
- Postgres 17 everywhere (`postgres:17`), Keycloak 26.4.

## Stack (confirmed by the repo; no cloud)

- Image: Docker, multi-stage. Orchestrator: none — `docker compose` on single hosts (lab box + a VM).
- IaC: none. Deploy: `.github/workflows/deploy.yml` → GHCR → compose on the target; `deploy/` holds the prod compose.
- CI host: GitHub Actions on self-hosted runners labelled `[self-hosted, tcms-lab]` (declared in
  `.github/actionlint.yaml`); no sudo — setup-dotnet needs `DOTNET_INSTALL_DIR` under the tool cache.
- Config & secrets: compose `${VAR:?}` from an uncommitted `.env` (`.env.example` / `.env.lane-b.example` are
  the templates); on servers a root-owned env file. Compose maps the env names to .NET keys (`Tcms__…`,
  `ConnectionStrings__…`). Identity model: no cloud identity; the DB privilege split `tcms_owner` (`migrate` and the
  owner verbs) / `tcms_app` (serving, RLS) from `deploy/postgres/initdb/10-tcms-roles.sql`.

## Required settings (from the code, 2026-12-19)

- No default, refused at start: `ConnectionStrings:App` (server, `seed-demo-data`, `migrate-gherkin-source`),
  `ConnectionStrings:Owner` (`migrate` and the four owner verbs), `Tcms:Auth:Jwt:Secret`,
  `Tcms:Auth:ProviderSecretKey`, `Tcms:Integration:SecretKey`.
- Traps: an **empty** `Tcms:Auth:Social:Gitlab:BaseUrl` is refused at start (default it to `https://gitlab.com`);
  `Tcms:Mail` has `Host` and `Port` only — no SMTP AUTH or STARTTLS (026 D37, 033 D52).

## Commands

- Image: `docker build -f backend/Dockerfile .`
- Stack: `docker compose up --build` → postgres :5432, migrate (one shot), backend :8080, keycloak :8081.
  Verbs: `docker compose run --rm backend <verb>`; owner verbs (`provision-company`, `issue-invitation`,
  `grant-instance-admin`, `export-company`) `docker compose run --rm operator <verb>`. Reset: `docker compose down -v`.
- Gate under a private project name to avoid touching another checkout's volumes: `COMPOSE_PROJECT_NAME=<x>`.
- Pipelines: `actionlint .github/workflows/*.yml`; `shellcheck deploy/*.sh deploy/shanks/provision-host.sh` (both via
  Homebrew). Neither looks inside a heredoc sent over `ssh`.
- Prod compose check: `docker compose -f deploy/compose.prod.yaml --env-file <scratch env> config -q`.
- Prod rehearsal on the Mac: compose.yaml's `postgres` under one project, then compose.prod.yaml under another with a
  scratch override (never committed): pinned subnet `!override` (172.28 is taken here), `extra_hosts` →
  `host-gateway` `!override`, blob mounts → scratch dirs; image tagged `ghcr.io/akotrulev/tcms-backend:<x>`.

## Pipelines and deploy (`ci.yml`, `tests.yml` still Java-shaped until 033 I2)

- `ci.yml` (push/PR to master): `backend` (Gradle), `frontend`, `packages`, `backend-dotnet` (names the old folder and
  `check.py`), `lab` (calls deploy.yml), `public` (publish.sh). I2 replaces the two backend jobs.
- `tests.yml` (nightly 01:17 UTC): backend suites and frontend. I2.
- `deploy.yml`: image from `context: .` / `backend/Dockerfile`; lab on every master push, production dispatch-only with
  semver. `deploy/deploy.sh` is the same sequence by hand: **change both**.
- `deploy/compose.prod.yaml`: `migrate` (owner string) → `backend` (app string, pool 20,
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED`); `operator` (profile, owner string). A failed `migrate` makes `up -d` exit 1
  **after** the old backend container is replaced: an outage, and each deploy path prints `logs migrate backend`.
- Box env file: D9's names (`SMTP_*`, `OTEL_*`, `TCMS_ENVIRONMENT`; no `SPRING_*`, no `TCMS_JAVA_OPTS`). Cutover
  runbook: `deploy/README.md`.
- Promotion: master → lab (automatic) → production (manual dispatch). **Nothing is pushed until H1 wipes the lab (D11).**
- Known gaps: no SMTP AUTH/STARTTLS (D52); the image does not stamp `VERSION` into the assembly; actions are pinned by
  major, not SHA; no SBOM or image scan.

## Public mirror

`scripts/publish-public/strip-paths.txt` strips `.github/`, `deploy/` and host-specific docs;
`forbidden.txt` greps for IPs, hostnames and private paths. `compose.yaml` and the Dockerfile ARE published.

## #volatile

- Runner state on the lab box (installed SDKs, tool cache) — not read; read the run log.
