# ENT-006 — Release lifecycle

**Created:** 2026-12-22 · **Owned by:** `product:state-grid`
**Derived from:** code by documenter @ 81092f46 on 2026-12-22
**Last updated:** 2026-12-22 by documenter (plan 042: the needs check on a cut)
**Areas:** AREA-009 (Releases), AREA-010 (Stacks), AREA-016 (Cut a release), AREA-017 (Issues that ship together) · **Sources:**
`docs/specs/2026-12-20-stacks-and-open-releases-design.md`, `docs/specs/2026-12-20-cut-a-release-design.md`,
`docs/specs/2026-12-20-issues-that-ship-together-design.md`

## States

| State | Initial? | Terminal? |
|---|---|---|
| Open | yes | no |
| Cut | no | ? — no transition leaves it today |
| Closed | yes (import only) | yes |

A stack that is not archived has exactly one Open release. `#observed`
(`backend/src/Tcms.Tracker/Releases/StackService.cs`; index `uq_release_open_per_stack`)

## State × event grid

| State \ event | Cut | Issue targets or is moved in | Edit version or date | Issue of it deleted | Set owner or move part | Archive its stack |
|---|---|---|---|---|---|---|
| Open | Cut (041); the next release opens Open | stays Open (036) | stays Open (036) | stays Open (036) | — (041) | release deleted when empty (036); refused when it holds an issue |
| Cut | — (041) | — (041) | — (036) | — (041) | stays Cut (041) | — (036) |
| Closed | — (041) | — (036) | — (036) | — (041) | — (041) | stays Closed (036) |

## Guards of the cut `#observed`

`backend/src/Tcms.Tracker/Releases/CutRules.cs`, `ReleaseCutService.cs`:

- The caller holds `release:cut` (Manager, Company Admin, Instance Admin) (041, AC1).
- The release is Open; the keys sent are the keys it holds now; something is left after holding back; the next version is
  free in the stack and 1 to 40 characters (041, AC6, AC7).
- ~~One transaction: the stack is locked for share, the release row for update, then its issues.~~ → one transaction over every release being cut: stacks locked for share, release rows for update in release id order, then their issues (042). All are cut or none.
- A need left behind (the needing issue goes, the needed one does not and is not cut or closed) refuses the cut unless that pair is acknowledged (042, AC8). `NeedCheck.Unmet`, `CutRules.Unacknowledged`.

## What a cut does with each issue of the release `#observed`

`CutRules.MoveOf`:

| Issue | Goes to |
|---|---|
| Only targeting | the next release, still targeting |
| In, and held back itself or through its story | the next release, still in |
| In, otherwise | stays in the cut release |

## Findings

- **No transition leaves Cut.** Boundary: a stack that has been cut once can never be archived, because archiving is
  refused while a release is Cut and nothing closes one. `StackRules.InUseDetail`. `#observed`
- **The fixed list has one open door.** Boundary: a `PATCH` of `parentKey` on a task moves it under or out of a story of
  a Cut release and changes the listed rows (plan 041 D25). `#observed`
