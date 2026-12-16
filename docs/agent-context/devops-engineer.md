# devops-engineer — orientation cache

Written 2026-12-16 by plan 025 I1. Re-derive any lane whose key file changed (Dockerfiles, `compose.yaml`,
`.github/workflows/*.yml`, `deploy/`).

## Version lane (keyed to: backend/Dockerfile, backend-dotnet/Dockerfile, backend-dotnet/global.json, compose.yaml)

- Java backend (shipped): Spring Boot 3.5.6, Java 21; image `eclipse-temurin:21-jdk-noble` → `21-jre-noble`, UID 10001.
- .NET backend (plan 025 rewrite, not shipped): `net10.0`, SDK from `backend-dotnet/global.json` (10.0.405,
  latestFeature); image `dotnet/sdk:10.0-noble` → `aspnet:10.0-noble`, UID 10001, no HEALTHCHECK (no wget/curl in
  the base). Build context = repo root (embeds `docs/specs/openapi.yaml`); ignore file
  `backend-dotnet/Dockerfile.dockerignore`. No `packages.lock.json` yet.
- Postgres 17 everywhere (`postgres:17`), Keycloak 26.4.

## Stack (confirmed by the repo; no cloud)

- Image: Docker, multi-stage. Orchestrator: none — `docker compose` on single hosts (lab box + a VM).
- IaC: none. Deploy: `.github/workflows/deploy.yml` → GHCR → compose on the target; `deploy/` holds the prod compose.
- CI host: GitHub Actions on self-hosted runners labelled `[self-hosted, tcms-lab]` (declared in
  `.github/actionlint.yaml`); no sudo — setup-dotnet needs `DOTNET_INSTALL_DIR` under the tool cache.
- Config & secrets: compose `${VAR:?}` from an uncommitted `.env` (`.env.example` / `.env.lane-b.example` are
  the templates); on servers a root-owned env file. Identity model: no cloud identity; the DB privilege split
  `tcms_owner` (migrations only) / `tcms_app` (serving, RLS) from `deploy/postgres/initdb/10-tcms-roles.sql`.

## Commands

- Images: `docker build -f backend-dotnet/Dockerfile .`; Java: `docker compose build backend`.
- Stack: `docker compose up --build` (Java: postgres :5432, backend :8080, keycloak :8081);
  `docker compose --profile dotnet up --build` adds postgres-dotnet :5433, migrate-dotnet (one-shot),
  backend-dotnet :8082. Reset: `docker compose --profile dotnet down -v` (plain `down -v` skips profile volumes).
- Gate under a private project name to avoid touching another checkout's volumes: `COMPOSE_PROJECT_NAME=<x>`.
- Pipelines: `actionlint .github/workflows/*.yml` (installed via Homebrew).

## Pipelines

- `ci.yml` (push/PR to master): backend (Java compile only), frontend, packages, backend-dotnet (build + unit +
  port check, gates nothing), `lab` (calls deploy.yml, needs backend/frontend/packages), `public` (publish.sh).
- `tests.yml` (nightly 01:17 UTC): Java full suite, frontend full suite, backend-dotnet whole solution.
- `deploy.yml`: lab on every master push via ci.yml; production dispatch-only with semver.
- Promotion: master → lab (automatic) → production (manual dispatch).

## Public mirror

`scripts/publish-public/strip-paths.txt` strips `.github/`, `deploy/` and host-specific docs;
`forbidden.txt` greps for IPs, hostnames and private paths. `compose.yaml` and both Dockerfiles ARE published.

## #volatile

- Runner state on the lab box (installed SDKs, tool cache) — not read; read the run log.
