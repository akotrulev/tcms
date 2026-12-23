# DEC-011 — Who made a change to an issue

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ 93956ae9 on 2026-12-23
**Area:** AREA-026 (Home) · **Source:** `docs/specs/2026-12-20-what-happened-design.md` (F14 AC15–AC19)

**Hit policy: First applicable.** A change is one issue, instant, user and token; `issue.close_refused`,
`issue.move_refused` and `issue.merge_waiting` rows are none (`ActorRules.NotChanges`, plan 049 D18). `#observed`

## Rules `#observed` (`ActorRules.KindOf`, `ActorRules.cs`)

| Rule | User is the server agent | Token purpose | Token role | User and token | Who | Counted as | Source |
|---|---|---|---|---|---|---|---|
| R1 | yes | - | - | - | Server agent | AI | F14 AC17 |
| R2 | no | in-app assistant | - | - | Assistant | AI | F14 AC17 |
| R3 | no | other or none | Agent | - | Assistant | AI | F14 AC17 |
| R4 | no | other or none | Automation Service | - | CI | Automatic | F14 AC17 |
| R5 | no | none | none | both absent | Pull request | Automatic | F14 AC17 |
| R6 | no | other or none | other or none | any present | Person | People | F14 AC17 |

## Checks

- Completeness: R6 is the default. `#observed`
- A token of any role other than Agent or Automation Service counts as People, whatever program holds it. `#observed`
