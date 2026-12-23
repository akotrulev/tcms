# ENT-010 — Case suggestion and proposed case lifecycle

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ e12dc2f2 on 2026-12-23
**Area:** AREA-024 (test cases for each issue) · **Source:** `docs/specs/2026-12-20-test-cases-by-area-design.md`,
*Reviewing*

A case suggestion is an existing case put forward for one issue; a proposed case is a new case filed for one issue
(glossary). Both wait for a signed-in person. They are stored apart and share these states.

## States

| State | Initial? | Terminal? |
|---|---|---|
| Waiting (`PENDING`) | yes | no |
| Accepted | no | yes |
| Rejected | no | yes |

## State × event grid

| State \ event | A person accepts | A person rejects | Filed again | Case linked by hand | Case deleted |
|---|---|---|---|---|---|
| Waiting suggestion | Accepted, linked (047) | Rejected (047) | skipped `ALREADY_SUGGESTED` | Waiting, hidden (047) | Waiting, hidden; accept refused (047) |
| Accepted suggestion | Accepted, no change (047) | — (`already-decided`) | skipped | — | — |
| Rejected suggestion | — (`already-decided`) | Rejected, no change (047) | skipped `ALREADY_DECIDED` | Rejected (047) | — |
| Waiting proposed case | Accepted, draft case made and linked (047) | Rejected (047) | refused `already-proposed` | — | — |
| Accepted proposed case | Accepted, same case answered | — (refused) | allowed | — | — |
| Rejected proposed case | — (refused) | Rejected, no change | refused `already-proposed` | — | — |

## Rules

- **R1** Reason a suggestion is not filed, first that applies: not found, deprecated, linked, waiting, decided, 20
  waiting. `backend/src/Tcms.Tracker/Releases/Cases/SuggestionRules.cs:59` `#observed`
- **R2** The 20 counts only waiting suggestions a person can decide (case live and unlinked).
  `backend/src/Tcms.Tracker/Releases/Cases/CaseSuggestionService.cs:135` `#observed`
- **R3** A proposed case is refused on a waiting or rejected title of the issue, or at 10 waiting.
  `backend/src/Tcms.Repository/Proposals/ProposalFiling.cs:79` `#observed`
- **R4** Accepting or rejecting either takes a signed-in person; a token is refused.
  `CaseSuggestionService.cs:102`, `backend/src/Tcms.Repository/Proposals/AiProposalDecisionService.cs:106` `#observed`
- **R5** An accepted proposed case is linked by the web app at once and by a handler on the accepted event for every
  other path. `backend/src/Tcms.Tracker/Releases/Cases/LinkProposedCaseHandler.cs` `#observed`

## Findings

- A waiting suggestion whose case is deprecated after filing stays listed and can be accepted (R1 is judged at
  filing only). `CaseSuggestionService.cs:135` `#observed`
- Unlinking a case can bring its hidden suggestion back and show more than 20 waiting. `#observed`
