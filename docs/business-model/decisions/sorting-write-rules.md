# DEC-003 — What a sorting run may write

**Created:** 2026-12-22 · **Owned by:** `documenter`
**Derived from:** code by documenter @ f642756d on 2026-12-22
**Area:** AREA-015 (Issue sorting) · **Source:** `docs/specs/2026-12-20-issue-sorting-design.md`, *What sorting may write*

**Hit policy: First applicable**, read per field of one issue.

## Inputs

| Input | Partitions |
|---|---|
| Issue | missing, in a cut or closed release, other |
| Field | area, audience, stack, summary |
| Current value | confirmed (empty included; a retired area or audience is not), suggested, empty |
| Issue level | epic, other |
| Answered name | in the live list, not in it, none |

## Rule table

| R | Condition | Outcome | Source | Evidence (`backend/src/Tcms.Tracker/Sorting/`) |
|---|---|---|---|---|
| R1 | Issue not found in the project | nothing, `not-found` | AC20 | `SortingService.cs` `WriteAsync` `#observed` |
| R2 | Release cut or closed | nothing, `frozen`; stops waiting | AC10 | `SortingService.cs` `WriteAsync` `#observed` |
| R3 | No name answered for the field | left alone | AC1 | `SortingRules.cs` `Decide` `#observed` |
| R4 | Area, audience or summary confirmed | skipped, `confirmed` | AC8 | `SortingRules.cs` `Refusal` `#observed` |
| R5 | Stack, epic | skipped, `epic` | AC9 | `SortingRules.cs` `Refusal` `#observed` |
| R6 | Stack already set | skipped, `already-set` | AC9 | `SortingRules.cs` `Refusal` `#observed` |
| R7 | Stack cleared by a person | skipped, `confirmed` | AC8 | `SortingRules.cs` `Refusal` `#observed` |
| R8 | Area name not in the list | becomes the proposed area; area unchanged | AC11 | `SortingRules.cs` `Decide` `#observed` |
| R9 | Audience or stack name not in the list | skipped, `unknown-value` | AC1 | `SortingRules.cs` `Decide` `#observed` |
| R10 | Otherwise | written as suggested | AC6 | `SortingRules.cs` `Decide` `#observed` |

R1 and R2 are checked in `SortingService.cs`; the lock on the issue makes them hold while the run writes.

## Checks

- Completeness: R10 catches every combination the earlier rows do not.
- Overlap: first applicable, in the order the code checks.
