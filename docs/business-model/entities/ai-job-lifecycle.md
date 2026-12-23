# ENT-005 — AI job lifecycle

**Created:** 2026-12-22 · **Owned by:** `product:state-grid`
**Derived from:** code by documenter @ d4cacd93 on 2026-12-22
**Last updated:** 2026-12-23 by documenter (plan 044, code @ 643e40f7: the release writing job, R5 and R6)
**Area:** AREA-013 (Connect AI)

## States

| State | Initial? | Terminal? |
|---|---|---|
| Pending (shown as Queued or Waiting) | yes | no |
| Running | no | no |
| Done | no | yes |
| Failed | no | no |
| Cancelled | no | yes |

Queued or Waiting is computed when read (`backend/src/Tcms.Assist/AiJobStates.cs`): needs a person, no server agent,
agent off, key refused, budget spent, in that order. `#observed`

## State × event grid

| State \ event | Claim | Done | Fail | Retryable failure | Refused key | Lease expired | Cancel | Retry by person |
|---|---|---|---|---|---|---|---|---|
| Pending | Running (039) | — | — | — | — | — | Cancelled (039) | — |
| Running | — (Running once the lease expired, via Pending) | Done (039) | Failed (039) | Pending, or Failed on the third (039) | Pending (039) | Pending, or Failed on the third (039) | Cancelled (039) | — |
| Done | — | — | — | — | — | — | — | — |
| Failed | — | — | — | — | — | — | — | Pending (039) |
| Cancelled | — | — (tokens still counted) | — (tokens still counted) | — (tokens still counted) | — | — | — | — |

Transitions: `backend/src/Tcms.Assist/Persistence/AiJob.Behaviour.cs` `#observed`.

## Rules

- **R1** A claim counts an attempt and takes a 15-minute lease; a refused key gives the attempt back. `AiJob.Behaviour.cs` `#observed`
- **R2** The server agent claims only unattended work whose agent is on, key accepted and budget left
  (`ServerAgentClaim.cs`); a person claims any pending work with `project:contribute` (`AiJobService.cs`). `#observed`
- **R3** A person's run that is retried or whose key is refused returns to Pending still unattended, so the server agent
  may claim it. `ServerAgentClaim.cs`, `AiJobReporting.cs` `#observed` (open: AREA-013 Q2)
- **R4** One open job per project, kind and key; the check's key is its kind (`AssistEndpoints.cs`). `#observed`
- **R5** A release writing job's key is release, area and part (`Jobs/WritePackJob.cs`). A request joins the open one and
  does not change whether it is unattended (`AiJobQueue.cs`), so while one waits for a person, a later automatic request
  for that part waits with it. `#observed`
- **R6** A writing run that ends Done, wrote an entry and leaves some missing or marked asks for another
  (`backend/src/Tcms.Tracker/Releases/Packs/PackWriteContinuation.cs`). A close cancels the Pending ones
  (`Jobs/WritePackCancelledHandler.cs`). `#observed`
