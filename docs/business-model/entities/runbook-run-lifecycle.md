# ENT-009 — Runbook run lifecycle

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ 4f341750 on 2026-12-23
**Areas:** AREA-022 (Runs of a part), AREA-023 (Runbooks) · **Source:**
`docs/specs/2026-12-20-runbooks-and-runs-design.md` (F16 AC5, AC6, AC18)

## States

| State | Initial? | Terminal? |
|---|---|---|
| Running | yes | no |
| Finished | no | yes |
| Abandoned | no | yes |

`#observed` (`backend/src/Tcms.Tracker/Releases/Runs/RunService.cs`, `RunFinishService.cs`)

## State × event grid `#observed`

| State \ event | Save a result (starter) | Finish (starter) | A newer run of the part starts | Release closes |
|---|---|---|---|---|
| Running | Running (F16 AC6) | Finished (F16 AC9) | Abandoned (F16 AC5) | Abandoned (F16 AC18) |
| Finished | — refused | — refused | Finished | Finished |
| Abandoned | — refused | — refused | Abandoned | Abandoned |

## Guards

- Start: the release is Cut; the caller is a tester (a person, or their own assistant's token) with
  `project:contribute`; nobody else owns the part. Starting takes an unowned part and sets it In test
  (`RunService.CreateAsync`, `ReleaseAreaService.TakeAsync`). `#observed`
- Save and finish: the starter only, judged before the release's state, then the run's
  (`RunRules.ReportRefusal`). `#observed`
- One Running run per (release, area, part): index `uq_runbook_run_running`. `#observed`
- A person may confirm or correct an assumption in any run state while the release is Cut
  (`RunFinishService.ApplyConfirmationAsync`); a file may be removed until the release is Closed
  (`Attachments/RunFiles.cs`). `#observed`

## Findings

- **An abandoned run's results stay and decide nothing.** Boundary: a second tester, or the same one, starts the part
  again before finishing; the first run's saved results give no outcome. `#observed`
