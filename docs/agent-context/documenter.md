<!-- orientation-cache v1 -->
# documenter — orientation cache

**Last verified:** 2026-12-20 (035 DOC1) · **Baseline commit:** `b4ecdae7` (035 G1; DOC1's work committed on top by the queue)

Trust this as a lead, not evidence; `CLAUDE.md` outranks it.

## Stack
- `backend/` .NET 10 (ASP.NET Core minimal APIs, EF Core 10, DbUp, one project per module), `frontend/` React 19,
  `packages/` `@tcms/client` · `cli` · `mcp`. Postgres 17 with forced RLS. The Java is deleted (033 I1).
- Routing and composition: `backend/src/Tcms.Server/TcmsApp.cs`; verbs: `Program.cs`; contract: `docs/specs/openapi.yaml`.

## Knowledge base
- `docs/business-model/INDEX.md`: 6 areas, reverse-engineered before the .NET port. Area map: AREA-001 identity-access,
  002 company-project-administration, 003 test-repository, 004 test-execution, 005 review-collaboration,
  006 documentation, 007 work (issue descriptions, comments, files), 008 storage (disk use). Id high water:
  AREA-008, FLOW-003, ENT-004, DEC-002; questions: identity-access Q12, work Q10, storage Q2.
- Coverage: AREA-001 is in the current guide shape, re-traced for the 034 role changes only (SSO, LDAP, social
  sign-in not described). 002–006 are in the old shape, role statements corrected, not re-traced; `doc-lint.py`
  does not recognise them. 007 and 008 are in the current shape; boards, backlog, statuses and time are in no guide.
- Screenshots: pending; the lab serves `master`, so it shows a plan's screens only after the merge.
- `product` plugin skills sit under `<plugin cache>/product/skills/`; area guides hold at most 2500 words
  (identity-access is at the limit: any addition there needs a cut).
- The lint's jargon rule reads "api" inside an address; put operator addresses in a fenced block.

## Documents that describe the backend (033 DOC1)
- `CLAUDE.md`, `README.md`, `docs/specs/tenancy-invariants.md`, `parallel-work-rules.md`, `docs/agent-context/*.md`.
- Left to DOC2: `docs/features.md`, `deploy/README.md`, `docs/business-model/`, the delivery note.
- `doc-lint.py` lints guides and delivery notes only: over these documents it has nothing to check.

## Public copy
- `scripts/publish-public/public.patch` rewrites `CLAUDE.md`'s CI section and drops its `shanks` lines. An edit there
  needs the patch re-anchored; check with `publish.sh --out` from a scratch clone whose `master` holds the change.

## Session log
- 2026-12-19 · 033 DOC1 · documents moved to the .NET backend; no guide written; no screenshots (no screen).
- 2026-12-20 · 035 DOC1 · guides work + storage (new), features.md, delivery note 035; screenshots pending; plan filed.
- 2026-12-20 · 034 DOC1 · access guide, role statements, features.md, delivery note 034; screenshots pending; plan filed.
