# DEC-007 — What a finished run records, and what waits for a person

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ 4f341750 on 2026-12-23
**Area:** AREA-022 (Runs of a part) · **Source:** `docs/specs/2026-12-20-runbooks-and-runs-design.md` (F16 AC10–AC13)

**Hit policy: First applicable**, for one outcome of DEC-006 at the finish.

## Inputs

| Input | Partitions |
|---|---|
| Outcome | passed, failed, not tested |
| Surface | screen, API only, evidence, none (not tested) |
| Test state in the release | ENT-007 |
| Newest verdict | none or cleared, a person's, a run's |
| Must-test | yes, no |
| Has a screen | yes, no |
| An earlier run's held failure still waits | yes, no |

## Rule table

| R | Condition | Result | Owner | Evidence (`backend/src/Tcms.Tracker/Releases/Runs/RunRecordingRules.cs`) |
|---|---|---|---|---|
| R1 | Earlier failure waits, outcome not failed | waits: earlier failure | F16 AC13 | `Of` `#observed` |
| R2 | Test state equals the outcome, and the verdict is a person's or a run's on the same surface | nothing | F16 AC15 | `AlreadyReads` `#observed` |
| R3 | A verdict stands, outcome not tested | nothing | F16 AC15 | `Of` `#observed` |
| R4 | Must-test with a screen | waits: must test | F16 AC12 | `Of` `#observed` |
| R5 | Failed | waits: failed | F16 AC11 | `Of` `#observed` |
| R6 | Ready to re-test, newest verdict checked screen, outcome API only | waits: re-test on screen | F16 AC13 | `Of` `#observed` |
| R7 | Ready to re-test | recorded | F16 AC13 | `Of` `#observed` |
| R8 | Passed, newest verdict a person's failed or not tested | waits: a person's verdict | F16 AC13 | `Of` `#observed` |
| R9 | Otherwise | recorded | F16 AC10 | `Of` `#observed` |

A recorded verdict goes through the same service as a person's (card move, history, audit), marked as by a run, with
the starter as its author (`TestVerdictService.RecordByRunAsync`). A wait ends when a person records or clears after
the run's finish, or, for anything but a held failure, when a newer finished run passes or fails the issue; a held
failure also ends when a newer run fails it again (`IsResolved`).

## Checks

- Completeness: R9 catches every outcome no other rule matches.
- Overlap: first applicable, in the order the code checks.
- **Gap:** a held failure is no verdict, so it is outside the close's guards and carry-over (ENT-006). Boundary: a run
  fails an issue that is not must-test, nobody records it, and the release closes; the issue stays in the closed
  release. `#observed`
