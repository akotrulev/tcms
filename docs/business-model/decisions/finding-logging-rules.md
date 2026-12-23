# DEC-009 — What a finding may be logged as

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ e28afccf on 2026-12-23
**Area:** AREA-025 (Findings from testing) · **Source:** `docs/specs/2026-12-20-findings-design.md` (F17 AC2, AC6–AC9)

**Hit policy: First applicable**, in the order the source gives (plan 046 §2, "Logging").

## Inputs

| Input | Type | Partitions | Meaning |
|---|---|---|---|
| Status | state | To verify, Logged, Closed | ENT-011 |
| Version | match | as read, changed | the version the person read |
| Kind | enum | bug, question | whether something written decides the expected result |
| Report | yes/no | complete, parts missing | steps, what happened, environment, build, account, evidence or reason; for a bug expected result and decider |
| Choice | enum | new bug, still fails, already known | what the person picks |
| Returnable | yes/no | yes, no | the found-in issue is a bug counted for testing and the release is not closed |
| Release | state | Cut, Closed | ENT-006 |
| Named issue | enum | open, done or epic | already known only |

## Rules `#observed` (`FindingRules.LogRefusal`, `ReturnRefusal`, `ExistingRefusal`)

| Rule | Status | Version | Kind | Report | Choice | Release | Returnable | Named issue | Result |
|---|---|---|---|---|---|---|---|---|---|
| R1 | Logged or Closed | - | - | - | - | - | - | - | refused: not open (F17 AC12) |
| R2 | To verify | changed | - | - | - | - | - | - | refused: the finding changed (F17 AC12) |
| R3 | To verify | as read | question | - | - | - | - | - | refused: rule it first (F17 AC9) |
| R4 | To verify | as read | bug | missing | - | - | - | - | refused: names the parts (F17 AC2) |
| R5 | To verify | as read | bug | complete | still fails | Closed | - | - | refused: release closed (F17 AC13) |
| R6 | To verify | as read | bug | complete | still fails | Cut | no | - | refused: cannot return an issue (F17 AC7) |
| R7 | To verify | as read | bug | complete | still fails | Cut | yes | - | failed result on the found-in bug (F17 AC7) |
| R8 | To verify | as read | bug | complete | already known | - | - | done or epic | refused: not open (F17 AC8) |
| R9 | To verify | as read | bug | complete | already known | - | - | open | comment on the issue (F17 AC8) |
| R10 | To verify | as read | bug | complete | new bug | - | - | - | a new bug (F17 AC6) |

## Checks

- Completeness: every combination of the inputs matches one rule. A named issue of another project reads not found
  before R8 (`FindingLogService.AddToAsync`). `#observed`
- Overlap: none; the rules are ordered and disjoint.
- A recorded result that changed under the person refuses R7 as well (`TestVerdictService`, "check changed"). `#observed`
