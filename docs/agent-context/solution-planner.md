<!-- orientation-cache v1 -->
# Agent orientation — solution-planner

**Agent:** solution-planner
**Written:** 2026-11-28
**Last verified:** 2026-11-28
**Baseline commit:** 3fca205142e1dcad72ff145e74479740880677a9
**Fingerprint:** backend/gradle/libs.versions.toml@741e6dfc, frontend/package.json@02494b23, packages/package.json@f23fc481, packages/mcp/package.json@75a0ebf9

> Written and maintained by the `solution-planner` agent per `engineering/agent-orientation-cache`.
> A map of what this code **is** — never findings (`docs/audits/`), plans (`docs/plans/`), or specs (`docs/specs/`).
> Lines are `#confirmed` unless tagged `#inferred` or `#volatile`. Volatile lines are always re-probed.

## Version lane

- Java 21 (`backend/build.gradle.kts:12`), Spring Boot 3.5.6 (`backend/gradle/libs.versions.toml:2`), Spring Modulith (`backend/build.gradle.kts:17`)
- PostgreSQL 17 (`compose.yaml:32`); Flyway head `V15__project_color.sql`, next is `V16`. `CLAUDE.md`'s "exactly one migration" is stale
- React 19.2, Vite 8.2, TypeScript 6.0, Tailwind 4.3 (`frontend/package.json:49`, `:73`, `:72`, `:56`)
- Node 22.12 or later for `packages/` (`packages/package.json:8`); MCP SDK 1.32 (`packages/mcp/package.json:23`)
- No model client anywhere in the build; no tracing library in the backend

## Build, run & test

- Per `CLAUDE.md` "Commands". Gates run on `shanks` through `~/bin/tcms-remote`, never locally. A planner runs none of them.

## Layout

- `docs/plans/` — live plans; `docs/plans/implemented/` — filed ones. High-water mark `024`
- `docs/specs/` — the contract (`openapi.yaml`), the roles spec, the ERD, tenancy
- `docs/business-model/` — KB written 2026-08-03, before the project-management modules; `glossary.md` is a bullet list, not the plugin's table
- `docs/adr/` — does not exist; no ADR has been written
- `backend/src/main/java/com/tcms/<module>/` — one package per Modulith module → Seams
- `frontend/src/features/<area>/` — one folder per screen family; `frontend/src/app/` is the shell
- `packages/{client,cli,mcp}/` — the TypeScript client, command line and MCP server

## Seams to reuse

**System plan** — `docs/plans/024-ai-first-workspace-system.md`: E1–E7, F1–F15, D1–D15, Q1–Q3. No foundation feature.

**Access** — permission catalogue and roles seeded in `V1__initial_schema.sql:4021` and `V2__pm_foundation.sql:397`; evaluation in `identity/PermissionEvaluator.java`; the matrix and its copies in `docs/specs/permission-matrix-summary.md`; SPA copy `frontend/src/lib/permissions.ts`

**Issues and boards** — `tracker/Issue.java:53` (`agentEligible` :151, `prUrl` :163, `releaseId` :140); boards under `tracker/board/`; seeded statuses and boards in `V13__three_boards_and_blocking.sql:233`, `:370`

**Releases** — `tracker/release/Release.java`, `ReleaseStatus.java:17` (PLANNED, RELEASED), readiness `ReadinessController.java:39`, issue-to-case links `VerificationController.java:56`

**Files** — `storage/AttachmentOwner.java:31` (CASE, EXECUTION, STEP_RESULT, DOC_PAGE, ARTIFACT); 10 MB cap `application.yml:79`; local disk `storage/FilesystemAttachmentStore.java:28`

**Assistants** — a person's own token: `identity/MeAssistantsController.java:37`; one-read task context `tracker/agent/AgentContextController.java:24`; tool registry `packages/mcp/src/tools.ts:26`; case proposals `repository/AiProposalController.java:35`

**Areas today** — the `Feature` classification dimension, project-scoped and hierarchical, on test cases: `V13__three_boards_and_blocking.sql:134`

**Repositories** — reference data only: `V8__agent.sql:21`

**Module rule** — cross-module dependencies only on `api`, `tenancy`, `identity`, `project`, `storage`: `backend/src/test/java/com/tcms/architecture/ArchitectureRules.java:57`

**Conventions** — problem envelope `api/Problem.java:14`; list shape `{ items, page, size, total }` `docs/specs/openapi.yaml:31`; stored secrets `integration/SecretCipher.java`

## Conventions observed

- Plans: sequential, one agent at a time; prompts section directly after the task table in implementation plans (user memory); a system plan keeps the format's own order
- Decisions that are reversed stay in the docs struck through with "→ superseded" (`CLAUDE.md`)
- The product owner commits finished work without being asked and never pushes

## Known unknowns

- Anvil (`~/RiderProjects/anvil`, HEAD `f07c4b0` on 2026-11-28) has no release: every package is `0.0.0` and private #volatile
- Whether any instance besides the lab holds data; the owner said rebuilding is fine on 2026-11-28
- `docs/features.md` predates plans 021–023 in places (it still describes MUI in "Platform and Architecture") #inferred

## Session log

- 2026-11-28 · FULL · first orientation; wrote system plan 024 (EXISTING mode), twelve glossary rows, no ADR
