# DEC-004 — Who may replace a sheet entry

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ 643e40f7 on 2026-12-23
**Area:** AREA-020 (What to check in each area) · **Source:** `docs/specs/2026-12-20-area-packs-design.md`, *A redraft never overwrites a person's edit*

**Hit policy: First applicable**, for one save of one issue's entry in one release.

## Inputs

| Input | Partitions |
|---|---|
| Release | open, cut (in production included), closed |
| Writer | a signed-in session, an API token (command line, assistant, writing job) |
| Entry | none, not held, held, held with a redraft asked |
| Version sent | none, current, stale |

## Rule table

| R | Condition | Outcome | Evidence (`backend/src/Tcms.Tracker/Releases/Packs/`) |
|---|---|---|---|
| R1 | Release open | refused, `release-not-cut` | `PackRules.cs:29` `#observed` |
| R2 | Release closed | refused, `release-frozen` | `PackRules.cs:29` `#observed` |
| R3 | Token, held, no redraft asked | refused, `entry-held` | `PackRules.cs:43` `#observed` |
| R4 | A version is sent and is not the stored one | refused, `entry-changed` | `PackRules.cs:43` `#observed` |
| R5 | Person, entry exists, no version sent | refused, `entry-changed` | `PackRules.cs:43` `#observed` |
| R6 | Person | saved; held; any redraft request ends | `Persistence/ReleasePackEntry.Behaviour.cs` `#observed` |
| R7 | Token | saved; not held; any redraft request ends | `Persistence/ReleasePackEntry.Behaviour.cs` `#observed` |

A save with no `materialVersion` is stored as written from the issue as it is at the save (`PackService.cs`), so the
*issue changed* mark goes, a switch of *Close by evidence* included. `#observed`

## Checks

- Completeness: R6 and R7 catch every save the refusals do not.
- Overlap: first applicable, in the order the code checks.
