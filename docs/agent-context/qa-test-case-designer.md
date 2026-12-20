<!-- orientation-cache v1 -->
# qa-test-case-designer — orientation cache

**Last verified:** 2026-12-20 (034 TD2)
**Baseline commit:** `ee5de7f8` (034 TD1; TD2's files are uncommitted on top, the queue commits them)
**Fingerprints:** none keyed; a suite is invalidated by a change to its spec or contract (below)

A lead, not evidence. Code claims are `#volatile`: re-read the cited file every run.

## Where things live
- Suites `docs/test-cases/<NNN>-<slug>.md`, bases `<NNN>-<slug>-basis.md`; `NNN` is the implementation
  plan's number. Test plans `docs/test-plans/`, specs `docs/specs/YYYY-MM-DD-*-design.md`.
- Business model `docs/business-model/`: no `events.md`, `shared-data.md`, `invariants.md` or
  `interaction-map.md`, so §8 is built from docs and code.
- Manual environment: `docs/test-plans/034-two-project-roles.md` §8.

## Suites
| Suite | Requirement version | Shape |
|---|---|---|
| `034-two-project-roles.md` (+ basis) | spec `docs/specs/2026-12-12-two-project-roles-design.md`, sha256 cbe68ce42809; plan D1–D21 | Setup → Journeys, Rules, States, Connections, Field → Worked numbers → Cleanup → AC/J/§8/TP matrices; `TC-ROLE-001`–`074` |

## Conventions
- A project's task prompt asks for the spec path in every case's Source, written in full.
- Case paths use the contract's endpoints and permission keys; no class names or SQL (cited `#observed`
  file lines excepted).

## Known unknowns
- 034: basis Q-1–Q-3 and OQ1–OQ6, product owner.

## Session log
- 2026-12-20 · BUILD · 034 two project roles suite (TD2).
