# ENT-006 — Release lifecycle

**Created:** 2026-12-22 · **Owned by:** `product:state-grid`
**Derived from:** code by documenter @ 81092f46 on 2026-12-22
**Last updated:** 2026-12-23 by documenter (plan 045, code @ 4f341750: the runbook runs of a cut release)
**Last updated:** 2026-12-23 by documenter (plan 044, code @ 643e40f7: the sheets of a cut release)
**Last updated:** 2026-12-22 by documenter (plan 042: the needs check on a cut; plan 043, code @ 1dc1f4e7: production mark, smoke test, close)
**Areas:** AREA-009 (Releases), AREA-010 (Stacks), AREA-016 (Cut a release), AREA-017 (Issues that ship together), AREA-018 (Test a cut release), AREA-019 (Production and closing) · **Sources:**
`docs/specs/2026-12-20-stacks-and-open-releases-design.md`, `docs/specs/2026-12-20-cut-a-release-design.md`,
`docs/specs/2026-12-20-issues-that-ship-together-design.md`, `docs/specs/2026-12-20-test-and-close-a-release-design.md`

## States

| State | Initial? | Terminal? |
|---|---|---|
| Open | yes | no |
| Cut | no | no |
| Closed | yes (by import) | yes |

"In production" is not a state: it is `release.production_at` on a Cut release, and it stays on the release once Closed.
`#observed` (`backend/src/Tcms.Tracker/Releases/ReleaseStepRules.cs`)

A stack that is not archived has exactly one Open release. `#observed`
(`backend/src/Tcms.Tracker/Releases/StackService.cs`; index `uq_release_open_per_stack`)

## State × event grid

| State \ event | Cut | Issue targets or is moved in | Edit version or date | Issue of it deleted | Set owner or move part | Archive its stack |
|---|---|---|---|---|---|---|
| Open | Cut (041); the next release opens Open | stays Open (036) | stays Open (036) | stays Open (036) | — (041) | release deleted when empty (036); refused when it holds an issue |
| Cut | — (041) | — (041) | — (036) | — (041) | stays Cut (041) | refused (036) |
| Closed | — (041) | — (036) | — (036) | — (041) | — (041) | stays Closed (036) |

## Steps of a cut release `#observed`

`ReleaseStepRules.cs`, `ReleaseStepService.cs`, `SmokeTestService.cs`. Each is a signed-in person's, with
`project:contribute`, and locks the release.

| State \ event | Mark in production | Undo production | Record smoke test | Close | Record or clear a verdict |
|---|---|---|---|---|---|
| Cut, not in production | Cut, in production | — refused | — refused | — refused | stays |
| Cut, in production | — refused | Cut, not in production; the smoke test stops counting | stays | Closed, when the guards below pass | stays |
| Open | — refused | — refused | — refused | — refused | — refused |
| Closed | — refused | — refused | — refused | — refused | — refused |

Guards of the close (in this order): in production; the newest smoke test since the mark passed; no must-test issue
other than Passed; the keys sent are, as a set, those not Passed; every unmet need acknowledged. Several releases close
together or not at all. Closing moves Failed and Ready to re-test issues, with their tasks, to the stack's Open release:
in it when done, targeting it when not.

## Sheets of a release `#observed`

`backend/src/Tcms.Tracker/Releases/Packs/`. A cut asks for every part's entries (`ReleaseCutService.cs`). Entries and
the tester note are written while the release is Cut, in production or not, and read once it is Cut or Closed
(`PackRules.cs`). A close cancels the release's waiting writing jobs (`ReleaseStepService.cs`). Who may replace an entry:
DEC-004.

## Runbook runs of a release `#observed`

A run is started, reported and finished only while the release is Cut, in production or not; its record is read once it
is Cut or Closed. A close abandons the running runs (`ReleaseStepService.cs`). A held outcome of a run is no verdict, so
the close neither waits for it nor carries the issue. States: ENT-009. `Releases/Runs/RunRules.cs`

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

- ~~**No transition leaves Cut.**~~ → a close leaves it (plan 043); a stack with a Cut release is still not archivable
  until it is closed. `StackRules.InUseDetail`. `#observed`
- **A step compares only which issues are not Passed.** Boundary: a To test issue failed after the close window was read
  is carried although the window said it stays (`ReleaseStepRules.ListRefusal`). `#observed`
- **The fixed list has one open door.** Boundary: a `PATCH` of `parentKey` on a task moves it under or out of a story of
  a Cut release and changes the listed rows (plan 041 D25). `#observed`
