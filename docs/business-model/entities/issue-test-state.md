# ENT-007 — An issue's test state in a cut release

**Created:** 2026-12-22 · **Owned by:** `product:state-grid`
**Derived from:** code by documenter @ 1dc1f4e7 on 2026-12-22
**Last updated:** 2026-12-23 by documenter (plan 045, code @ 4f341750: a finished runbook run records Passed and Not tested)
**Areas:** AREA-018 (Test a cut release), AREA-019 (Production and closing) · **Source:**
`docs/specs/2026-12-20-test-and-close-a-release-design.md` (AC1, AC3, AC6, AC10)

The state is derived from the newest check of (release, issue), the issue's status kind and when it entered it; it is
never stored. `#observed` (`backend/src/Tcms.Tracker/Releases/TestStateRules.cs`)

## States

| State | Initial? | Terminal? |
|---|---|---|
| To test | yes | no |
| Passed | no | no |
| Failed | no | no |
| Ready to re-test | no | no |
| Not tested | no | no |

## State × event grid `#observed`

| State \ event | Record Passed | Record Failed | Record Not tested | Clear | Issue becomes done after a failure | Release closes |
|---|---|---|---|---|---|---|
| To test | Passed | Failed | Not tested | — (nothing to clear) | — (no failure) | stays in the closed release |
| Passed | Passed | Failed | Not tested | To test | — (no failure) | stays |
| Failed | Passed | Failed | Not tested | To test | Ready to re-test | moves to the next release |
| Ready to re-test | Passed | Failed | Not tested | To test | stays Ready to re-test | moves to the next release |
| Not tested | Passed | Failed | Not tested | To test | — (no failure) | stays |

Status effects (`TestStateRules.MoveOf`, through the status mover, a refused move keeping the verdict): Failed on a done
issue → Working; Passed on an issue not done → Done; Not tested or cleared → Done only when a failure's move in this
release gave the issue its status. A status change never moves Passed or Not tested.

## Recorded by a finished runbook run `#observed`

The events *Record Passed* and *Record Not tested* also come from finishing a runbook run (F16), under DEC-007, which
says when a run records and when it waits. A run never records Failed or Clear. A waiting outcome changes no state.
`backend/src/Tcms.Tracker/Releases/TestVerdictService.cs` (`RecordByRunAsync`)

## Area state `#observed`

Over one area or part's issues, in order: **Tested** when it has issues and none is To test or Ready to re-test; else
**In test** when Start testing was pressed, a runbook run of the part was started (F16) or any state is not To test; else **To do** (`TestStateRules.AreaStateOf`).

## Findings

- **A pass survives a move back to Working.** Boundary: a passed issue reopened by a person still reads Passed and
  counts as tested. `#observed`
- **A refused status move is silent.** Boundary: the assignee passes their own In review issue while review-to-close is
  on; the verdict reads Passed and the card does not move (`TestVerdictService.MoveStatusAsync`). `#observed`
