# ENT-011 — Finding lifecycle

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ e28afccf on 2026-12-23
**Areas:** AREA-025 (Findings from testing) · **Source:**
`docs/specs/2026-12-20-findings-design.md` (F17 AC1, AC6, AC10, AC12, AC13)

## States

| State | Initial? | Terminal? |
|---|---|---|
| To verify | yes | no |
| Logged | no | no |
| Closed | no | no |

`#observed` (`backend/src/Tcms.Tracker/Persistence/ReleaseFinding.Behaviour.cs`)

## State × event grid `#observed`

| State \\ event | Edit the report | Verify and log | Close | Reopen | Add a note | Release closes |
|---|---|---|---|---|---|---|
| To verify | To verify (F17 AC2) | Logged (F17 AC6–AC8) | Closed (F17 AC10) | — refused | To verify (F17 AC5) | To verify (F17 AC13) |
| Logged | — refused | — refused | — refused | To verify, only if added to an existing issue or its issue was deleted | Logged | Logged |
| Closed | — refused | — refused | — refused | To verify (F17 AC10) | Closed | Closed |

## Guards

- Record: the release is Cut; the run is the release's; a person, or their own assistant on a run its person started,
  with `project:contribute` (`FindingRules.RecordRefusal`, `MayWriteOnRun`; `FindingService.CreateAsync`). `#observed`
- Verify and log: a signed-in person with `project:contribute` and `issue:write`; see DEC-009
  (`FindingLogService.LogAsync`). `#observed`
- Close, reopen, assign: a signed-in person (`FindingService.OnReleaseAsync`, `FindingCaller.Person`). `#observed`
- Each change is made on the version the caller read; a note and a file removal do not raise it
  (`FindingRules.OpenRefusal`, `ReopenRefusal`; plan 046 D27 a). `#observed`
- A file is removed only while the finding is not Logged and the release not Closed
  (`FindingRules.RemovalRefusal`). `#observed`

## Findings

- **A finding stays open after its release closes.** Boundary: the release closes with two findings To verify; they can
  still be logged as a new or known bug, never as a failed result, and nobody is told. `#observed`
  (`FindingRules.ReturnRefusal`)
- **A logged new bug is not reopened while its issue exists.** Boundary: a finding logged as the wrong new bug can only
  be reopened after that bug is deleted. `#observed` (`FindingRules.ReopenRefusal`)
