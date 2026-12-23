# DEC-006 — What a finished run found for one issue

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ 4f341750 on 2026-12-23
**Area:** AREA-022 (Runs of a part) · **Source:** `docs/specs/2026-12-20-runbooks-and-runs-design.md` (F16 AC9, AC12)

**Hit policy: First applicable**, for one counted issue of the run's part that a result's test carries or the finish
names; a story's tasks count for the story.

## Inputs

| Input | Partitions |
|---|---|
| A carrying test failed | yes, no |
| Sheet entry | none, close by evidence, any other |
| Outcome named at the finish | passed, failed, not tested or none given, issue not named |
| Every check line carried by a passed test | yes (or the entry has no line and a carrying test passed), no |
| A carrying test reported not run | yes, no |

## Rule table

| R | Condition | Outcome | Owner | Evidence (`backend/src/Tcms.Tracker/Releases/Runs/RunOutcomeRules.cs`) |
|---|---|---|---|---|
| R1 | A carrying test failed | failed | F16 AC9 | `Of` `#observed` |
| R2 | Entry close by evidence, passed or failed named | the named one, checked Evidence | F16 AC9 | `Of` `#observed` |
| R3 | Entry close by evidence, otherwise | not tested | F16 AC9 | `Of` `#observed` |
| R4 | No sheet entry | not tested, "no sheet" | F16 AC9 | `Of` `#observed` |
| R5 | The finish names the issue | not tested | F16 AC9 | `ByCoverage` `#observed` |
| R6 | A carrying test passed, every check line covered, none reported not run | passed | F16 AC9 | `ByCoverage` `#observed` |
| R7 | Otherwise | not tested, listing uncovered lines and tests not run | F16 AC9 | `ByCoverage` `#observed` |

Passed or failed reads **screen** when a deciding test used one, else API only (`SurfaceOf`). A passed or failed
outcome named for an issue that is not close by evidence is refused (`Refusal`). An issue **has no screen** only when
its entry says none shows it or is close by evidence, and no carrying test of the run used a screen (`HasScreen`).

## Checks

- Completeness: R7 catches every reported issue no other rule matches.
- Overlap: first applicable, in the order the code checks.
- **Gap:** a carrying test nobody reported does not count against R6. Boundary: T1 and T2 both carry one check line, T1
  passes, T2 is never reported; the issue reads passed. F16 AC9 says none is left out. `#observed`
- **Gap:** a test carrying an issue as a whole covers no check line. Boundary: a test given an issue in the web app
  passes and the entry has check lines; the issue reads not tested. `#observed`
