# ENT-008 — Refinement item lifecycle

**Created:** 2026-12-23 · **Owned by:** `product:state-grid`
**Derived from:** code by documenter @ 32caa305 on 2026-12-23
**Area:** AREA-021 (Story refinement) · **Source:** `docs/specs/2026-12-20-story-refinement-design.md`, *Asking again replaces what still waits*

A refinement item is one proposed criterion or proposed issue (glossary).

## States

| State | Initial? | Terminal? |
|---|---|---|
| Waiting (`PENDING`) | yes | no |
| Accepted | no | yes |
| Rejected | no | yes |
| Superseded | no | yes |

## State × event grid

| State \ event | A later round adds an item | A later round asks questions only | A person accepts | A person rejects | Issue done, or release cut or closed |
|---|---|---|---|---|---|
| Waiting | Superseded (048) | Waiting (048) | Accepted (048) | Rejected (048) | Waiting; reject only (048) |
| Accepted | — | — | Accepted, nothing made (048) | — (refused) | — |
| Rejected | — | — | — (refused) | Rejected, nothing changes (048) | — |
| Superseded | — | — | — (refused) | — (refused) | — |

All transitions are in `backend/src/Tcms.Tracker/Refinement/`. `#observed`

## Rules

- **R1** Superseding marks every Waiting item of the issue at once. `RefinementService.cs` (`SupersedeAsync`) `#observed`
- **R2** An accept is one transaction over all named items; one refused item leaves all Waiting. `RefinementAcceptService.cs` `#observed`
- **R3** Accepting or rejecting takes a signed-in person; a token is refused. `RefinementAcceptService.cs`, `RefinementService.cs` `#observed`
- **R4** Eligibility stops asking, filing and accepting, not rejecting. `RefinementRules.cs` (`Blocker`), `RefinementService.cs` `#observed`
- **R5** An accepted item keeps its proposed title; it is marked edited and holds the kept needs. `Persistence/RefinementItem.Behaviour.cs` `#observed`
