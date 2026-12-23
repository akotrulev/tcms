# DEC-005 — What becomes of one filed item

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ 32caa305 on 2026-12-23
**Area:** AREA-021 (Story refinement) · **Source:** `docs/specs/2026-12-20-story-refinement-design.md`, *Error handling*

**Hit policy: First applicable**, for one item of one filing. The filing itself is refused first when the issue cannot be refined, or a text is blank or over its length.

## Inputs

| Input | Partitions |
|---|---|
| Kind | criterion, issue |
| Type (issue) | one the refined issue may have, another |
| Stack named (issue) | none, an active stack, unknown |
| Type needs a stack | yes, no |
| Active stacks in the project | 0, 1, 2 or more |
| Text | on the issue or a child's title; rejected before (same kind); earlier in this filing (same kind); new |
| Items of this kind already taken | under the limit, at it (15 criteria, 12 issues) |

## Rule table

| R | Condition | Outcome | Evidence (`backend/src/Tcms.Tracker/Refinement/RefinementRules.cs`) |
|---|---|---|---|
| R1 | Issue, type not allowed | skipped, `TYPE_NOT_ALLOWED` | `SkippedByPlace` `#observed` |
| R2 | Issue, stack name unknown | skipped, `STACK_UNKNOWN` | `SkippedByPlace` `#observed` |
| R3 | Issue, stack named, type takes none | skipped, `STACK_NOT_ALLOWED` | `SkippedByPlace` `#observed` |
| R4 | Issue, stack needed, none named, 2 or more | skipped, `STACK_REQUIRED` | `SkippedByPlace` `#observed` |
| R5 | Text on the issue or a child's title | skipped, `EXISTS` | `SkippedByText` `#observed` |
| R6 | Same kind and text rejected before | skipped, `REJECTED_BEFORE` | `SkippedByText` `#observed` |
| R7 | Same kind and text earlier in this filing | skipped, `DUPLICATE` | `SkippedByText` `#observed` |
| R8 | Limit of its kind reached | skipped, `TOO_MANY` | `SkippedByText` `#observed` |
| R9 | Otherwise | added; with 1 active stack it is filled in, with 0 it has none | `SkippedByPlace` `#observed` |

Texts are compared trimmed, spaces collapsed, case ignored (`TextKey`).

## Checks

- Completeness: R9 catches every item no skip rule matches.
- Overlap: first applicable, in the order the code checks.
