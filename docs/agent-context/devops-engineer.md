# devops-engineer — orientation cache

Written 2026-12-16 by plan 025 I1; rewritten 2026-12-19 by plan 033 I1, updated the same day by I3 and I2. Re-derive any lane whose key file changed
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
  `Tcms:Mail` has `Host`, `Port`, `Security` (compose default `StartTls`), `Username`, `Password`; a username over
  `None`/`StartTlsWhenAvailable` is refused at start. ~~`Host` and `Port` only — no SMTP AUTH or STARTTLS (026 D37, 033
  D52)~~ → superseded 2026-12-20.
- Logs: `Microsoft.AspNetCore` is held at `Warning`, so there is no per-request line (a URL can be a credential,
  033 D59); read requests from traces. OTLP export only when `OTEL_EXPORTER_OTLP_ENDPOINT` is non-empty.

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

## Pipelines and deploy

- `ci.yml` (push/PR to master): `backend` (build, `dotnet format --verify-no-changes`, one `dotnet test` per
  `*.UnitTests`, ArchitectureTests, ContractGen.Tests, ContractTests), `frontend`, `packages`, `lab` (calls
  deploy.yml), `public` (publish.sh). `lab` and `public` need the first three.
- `tests.yml` (nightly 01:17 UTC): `backend` = `dotnet test Tcms.slnx` with Testcontainers, and `frontend`.
- `deploy.yml`: image from `context: .` / `backend/Dockerfile`; lab on every master push, production dispatch-only with
  semver. `deploy/deploy.sh` is the same sequence by hand: **change both**.
- `deploy/compose.prod.yaml`: `migrate` (owner string) → `backend` (app string, pool 20,
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED`); `operator` (profile, owner string). A failed `migrate` makes `up -d` exit 1
  **after** the old backend container is replaced: an outage, and each deploy path prints `logs migrate backend`.
- Box env file: D9's names (`SMTP_*`, `OTEL_*`, `TCMS_ENVIRONMENT`; no `SPRING_*`, no `TCMS_JAVA_OPTS`). Cutover
  runbook: `deploy/README.md`.
- Promotion: master → lab (automatic) → production (manual dispatch). **Nothing is pushed until H1 wipes the lab (D11).**
- Known gaps: ~~no SMTP AUTH/STARTTLS (D52)~~ (built 2026-12-20); the image does not stamp `VERSION` into the assembly; actions are pinned by
  major, not SHA; no SBOM or image scan.

## Lab proxy (keyed to: deploy/shanks/Caddyfile; 2026-12-20, plan 035 I1)

- `deploy/shanks/Caddyfile` is installed by hand (`install-caddy.sh`), not by the pipeline. The lab runs Caddy 2.11.4.
- Bodies under `/api`: multipart POST and `PUT /api/v1/upload-links/*` 105MB (decimal) with `read_timeout 5m`; the
  rest 2MB under the server's `read_body 30s`. The three matchers stay mutually exclusive.
- Validate off the lab host: self-signed pair (with a SAN) named as the `tls` line's files, then
  `docker run --rm -v "$PWD/deploy/shanks:/c:ro" -v <scratch>:/etc/caddy/tls:ro caddy:2.8.4 caddy validate --config /c/Caddyfile --adapter caddyfile`.
- Behaviour test of the unmodified file: `caddy run` in a container, a stub and curl joined with
  `--network container:<it>`, curl with `--haproxy-protocol --resolve <site>:443:127.0.0.1`.
- Production's proxy is not in this repository (035 D6).

## Public mirror

`scripts/publish-public/strip-paths.txt` strips `.github/`, `deploy/` and host-specific docs; `forbidden.txt` greps for
IPs, hostnames and private paths. `compose.yaml` and the Dockerfile ARE published. `overlay/` is the public `ci.yml`
(ubuntu-latest, whole solution). `public.patch`: `CLAUDE.md`, `citedFiles.test.ts` excuses for stripped files, and
`[Ignore]` on each .NET test reading `deploy/` (find them:
`grep -rlnE 'deploy/(compose\.prod|deploy\.sh|README|shanks)' backend/tests`).

- Regenerate the patch: run publish.sh, let it fail at the apply, edit the copy it left, `git diff > public.patch`.
- `publish.sh` clones local **`master`**, committed only. On another branch, run it from a scratch clone:
  `git clone --no-local --branch <branch> . <scratch>/src && git -C <scratch>/src branch -f master HEAD`, then
  `<scratch>/src/scripts/publish-public/publish.sh --out <fresh dir>`.
- Its gitleaks line reads 16 (test fixtures and env templates) as of 2026-12-19.

## Assist: `mcp` + `gateway` (keyed to: packages/gateway/Dockerfile, compose*.yaml, Caddyfile; 2026-12-21, plan 039 O1)

- Profile `assist` in both compose files; also needs `TCMS_ASSIST_ENABLED=true` or the gateway never listens. Gateway
  8787; image `packages/gateway/Dockerfile` (context: that folder; BuildKit secret `node_auth_token`, from
  `NODE_AUTH_TOKEN` locally, in the login shell, and `ANVIL_READ_TOKEN` in CI).
- Gate: `docker compose config -q && docker compose --profile assist config -q`; `up --build -d`; `/healthz`;
  `npx anvil doctor http://127.0.0.1:8787` from `packages/gateway` with `TCMS_BASE_URL` set to that URL (only `site-*` fail).
- DB role `tcms_gateway`: initdb script (NOLOGIN without `TCMS_GATEWAY_DB_PASSWORD`), schema `gateway` granted by V24.
- Edge: Caddy `(gateway_path)`, one path matcher per `handle`; on with `TCMS_ASSIST_ROUTES=on` on the caddy service.
  `/mcp` is its own `handle` (plan 052): `Bearer tcms_…` → `mcp` :8081 in both states, anything else → the gateway
  once the routes are on, else `mcp` too. The lab runs `COMPOSE_PROFILES=mcp` (2026-12-26).
- A test under `packages/` (not `gateway`) that reads `deploy/shanks/` must skip when it is absent: the public copy
  runs that suite. Do not name the folder in a comment there (`citedFiles.test.ts` goes red on the public copy).
- CI: `ci.yml` `gateway` (private repo only); `deploy.yml` `gateway-image`. Both gate the lab delivery.
- New env names in prod compose use `:-`, never `:?`: a profile's services are interpolated with the profile off.

## #volatile

- 2026-12-21: this Mac's Docker address pools can be exhausted; pin a subnet in a scratch override (`COMPOSE_FILE`).

- Runner state on the lab box (installed SDKs, tool cache) — not read; read the run log.
- 2026-12-19: both `tcms-lab` runners (`shanks`, `shanks-2`) offline; scheduled `tests` runs cancelled unclaimed. Probe:
  `gh api repos/{owner}/{repo}/actions/runners`.
