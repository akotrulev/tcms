# DEC-008 — How a linked case reads for a release, and what the cases suggest

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ e12dc2f2 on 2026-12-23
**Area:** AREA-024 (test cases for each issue) · **Source:** `docs/specs/2026-12-20-test-cases-by-area-design.md`,
*Which result counts for a release* (F12 AC9, AC10)

**Hit policy: F (first applicable)**, for one linked case of one issue of a cut or closed release. The order is the
spec's: a result from before the issue was last done is not counted, whatever it says (F12 AC9).

## Inputs

| Input | Partitions |
|---|---|
| Counted result: newest execution of the case for the release's version whose run names its stack, or names none while one stack has that version | none, one |
| Cut-off: the issue is done and a verdict's own move is not what put it there | none, a time |
| Status kind of the counted result | passed, failed, blocked, skipped, untested, retest, WIP |

## Rule table

| R | Condition | Outcome | Owner | Evidence (`backend/src/Tcms.Tracker/Releases/Cases/CaseResultRules.cs`) |
|---|---|---|---|---|
| R1 | No counted result | Not run | F12 AC9 | `:37` `#observed` |
| R2 | Result older than the cut-off | Before the last change | F12 AC9 | `:33`, `:37` `#observed` |
| R3 | Passed | Passed | F12 AC9 | `:37` `#observed` |
| R4 | Failed | Failed | F12 AC9 | `:37` `#observed` |
| R5 | Blocked or skipped | Blocked or skipped | F12 AC9 | `:37` `#observed` |
| R6 | Untested, retest or WIP | Not run | F12 AC9 | `:37` `#observed` |

**The suggested verdict**, over an issue's linked cases, only when the issue is done (`:63` `#observed`):

| R | Condition | Suggested | Owner |
|---|---|---|---|
| S1 | Any case Failed | failed | F12 AC10 |
| S2 | At least one case, all Passed | passed | F12 AC10 |
| S3 | Otherwise | nothing | F12 AC10 |

It fills the form only; recording is a person's (F10).

## Checks

- Completeness: R1–R6 cover every status kind; S3 catches the rest.
- Overlap: first applicable, in the order the code checks.
- **Finding:** every verdict's own card move writes `release_check.moved_at`
  (`backend/src/Tcms.Tracker/Releases/TestVerdictService.cs:309`), so after such a move to done nothing is cut off,
  a result from before the last real done included. Boundary: done, a pass recorded in a run, reopened, done by hand,
  failed and then cleared: the old pass counts again. Plan 047 D29 (test plan OQ1). `#observed`
- A move made before plan 047 has no `moved_at` and still cuts off. `#observed`
