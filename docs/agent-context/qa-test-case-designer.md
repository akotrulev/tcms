<!-- orientation-cache v1 -->
# qa-test-case-designer — orientation cache

**Last verified:** 2026-12-20 (035 TD2)
**Baseline commit:** `b8ef248a` (035 TD1; TD2's files are uncommitted on top, the queue commits them)
**Fingerprints:** none keyed; a suite is invalidated by a change to its spec or contract (below)

A lead, not evidence. Code claims are `#volatile`: re-read the cited file every run.

## Where things live
- Suites `docs/test-cases/<NNN>-<slug>.md`, bases `<NNN>-<slug>-basis.md`; `NNN` is the implementation
  plan's number. Test plans `docs/test-plans/`, specs `docs/specs/YYYY-MM-DD-*-design.md`.
- Business model `docs/business-model/`: no `events.md`, `shared-data.md`, `invariants.md` or
  `interaction-map.md`, so §8 is built from docs and code.
- Manual environment: each suite's Setup, from its test plan's §8 (`docs/test-plans/`).

## Suites
| Suite | Requirement version | Shape |
|---|---|---|
| `034-two-project-roles.md` (+ basis) | spec `docs/specs/2026-12-12-two-project-roles-design.md`, sha256 cbe68ce42809; plan D1–D21 | Setup → Journeys, Rules, States, Connections, Field → Worked numbers → Cleanup → AC/J/§8/TP matrices; `TC-ROLE-001`–`074` |
| `035-media-on-issues-and-comments.md` (+ basis) | spec `docs/specs/2026-12-12-media-on-issues-and-comments-design.md`, sha256 7ea3c9847361; plan D1–D29 | Setup → Journeys, Rules, States, Connections, Field → Worked numbers → Cleanup → AC/J/§8/TP matrices; `TC-MEDIA-001`–`092` |

## Conventions
- A project's task prompt asks for the spec path in every case's Source, written in full.
- Case paths use the contract's endpoints and permission keys; no class names or SQL (cited `#observed`
  file lines excepted).

## Known unknowns
- 034: basis Q-1–Q-3 and OQ1–OQ6, product owner.
- 035: basis Q-1–Q-11 and test plan OQ1–OQ10, owner.
- 035: written before the behaviour (ten operations answer 501); expected results are from documents.

## Session log
- 2026-12-20 · BUILD · 035 media on issues and comments suite (TD2).
- 2026-12-20 · BUILD · 034 two project roles suite (TD2).
