# Test Basis — Story refinement proposals (048)

**Sources**: `docs/specs/2026-12-20-story-refinement-design.md` (spec, sha256 `acfd1313b4b1`);
`docs/plans/048-story-refinement-proposals.md` §2, D1–D16; `docs/test-plans/048-story-refinement-proposals.md` v1
(sha256 `cbef90f20ed8`); `docs/specs/openapi.yaml` (C1's operations and schemas, uncommitted when read);
`docs/specs/2026-12-20-issues-that-ship-together-design.md` (need refusals, two-way needs); `#observed` code at
`fc683af9`: `backend/db/migrations/V25__issue_sorting.sql` (seeded types), `backend/src/Tcms.Tracker/Issues/IssueCatalogue.cs:34`
(starting status), `Issues/CloseGuard.cs` (who may move to Done).
**Scope**: asking, filing, reading, material, accept, reject, the job, the card count, the MCP and CLI surfaces, the two screens.
Out: writing the story's code, test-case proposals, performance, telemetry signals.
**Analyzed**: 2026-12-23 · **Status**: draft — the suite's Q-1…Q-14 wait for the spec owner.

## 1. Summary

On an epic or story a Member asks for a proposal; an AI job or an assistant files criteria, child issues and questions;
a person accepts, edits or rejects each; only then does anything reach the issue or the board. The rules, tables, states,
fields, error codes and journeys are the spec's `## Architecture`, `## Error handling`, `## API surface`, `## Data model`,
`## Experience` and plan §2. They are not copied here; the suite's worked examples restate them as literals.

## 2. Actors

| Actor | Can here |
|---|---|
| Member, Manager (session) | ask, file, read, accept, edit, reject |
| A person's assistant, the in-app assistant, the job's run | read, material, file |
| CI credential | read, material, file; no accept, reject or ask |
| No grant · another project · another company | `404` |

## 3. Conditions by risk

| Band | Conditions (spec ACs) |
|---|---|
| **H → P1** | nothing lands unaccepted (AC2, AC17); only a person decides (AC6); all or nothing, once (AC8, AC10); isolation (AC19); done and frozen (AC16); text is not obeyed (AC18); the child-type and stack rule (AC3); no repeat, nothing wanted lost (AC11, AC13); accept creates what was seen (AC7, AC9, AC12, AC14); the record (AC20); the journeys (AC1, AC5, AC15, AC21, AC22) |
| **M → P2** | limits and text lengths (AC23), secondary screen states, convenience reads, a second concurrent filing |
| **L → P3** | error guessing and `#assumption` items |

## 4. Journeys

| # | Actor · goal | Business outcome, and where it shows | Source |
|---|---|---|---|
| J-1 | Member · get a proposal from the board | "n to review" on the card; the panel holds it | spec J1 |
| J-2 | Member · turn a proposal into criteria and tasks | criteria on the story, tasks under it, needs linked | spec J2 |
| J-3 | Member · refine again after deciding | only what is new or still wanted waits | spec J3 |
| J-4 | Member · break an epic down, then its stories | stories and tasks under the epic; sub-tasks under a story | spec "What an epic and a story break into" |
| J-5 | Member · have their own assistant propose | the same review, AI on or off | AC5, AC15 |
| J-6 | Member · refine a story already being built | new items; the story's status and release unchanged | spec "Defaults taken"; AC14 |
| J-7 | Member · ask the in-app assistant for a breakdown | a proposal, no issue | AC5 |

## 5. Calculations

| # | Figure | Formula | Worked example | Where it shows |
|---|---|---|---|---|
| C-1 | waiting count | items `PENDING` on the issue | 7 filed, 1 accepted, 1 rejected → 5 | card, panel |
| C-2 | accepted / rejected counts | items so decided, over all rounds | W-2: 2 and 1 | panel line, read |
| C-3 | what a round stores | per list, the first 15 criteria, 12 issues, 10 questions that are not skipped | 16 new criteria → 15, 1 `TOO_MANY` | outcome |
| C-4 | material cuts | description 8000; newest 30 comments, each 2000 | 31 comments → comments 2–31 | material |

## 6. States

- **Item**: `PENDING → ACCEPTED | REJECTED | SUPERSEDED`; all three are final.
- **Round**: a filing adding ≥ 1 item supersedes what waits; questions alone keep it; neither stores nothing.
- **Issue**: refinable, or blocked by the first of `NOT_REFINABLE`, `DONE`, `RELEASE_FROZEN`; a reopened story is refinable again.
- **Job**: none · waiting (`NEEDS_A_PERSON`) · running · done · failed; one open job per issue.

## 8. Connections

**Built from:** docs only, with `#observed` code for the seeded catalogue (thin) — no `docs/business-model/` area covers
tracker issues. Ids `R<n>` are local to this basis.

| # | Trigger or shared thing | Effects, other owners | Source | Cases |
|---|---|---|---|---|
| R1 | accept an issue item → ordinary issue create | sorting job queued, `issue.created`, board card | spec "Reviewing"; plan D7 | TC-RFN-024, 065, 066 |
| R2 | accept a need → `issue_dependency` | card **Needs** line, cut warning (042) | spec "Needs"; 042 spec | TC-RFN-029, 072 |
| R3 | `issue.acceptance_criteria` — also written by the issue editor | a stale editor save; an accept under an edit | spec "Engineering calls" | TC-RFN-023, 075, 077 |
| R4 | issue status `Done`, release `CUT`/`CLOSED` (041, 043) | ask, file, accept blocked; reject still works | spec "Which issues" | TC-RFN-044, 045, 056 |
| R5 | stack rename, archive, delete (036) | filing names, accept refusal, `stack_id` set null | spec data model | TC-RFN-028, 071 |
| R6 | issue type changed, child deleted or typed by hand | allowed types; `EXISTS` | plan §2 | TC-RFN-018, 071, 077 |
| R7 | `ai_job` (039, 044) | one open job per issue; claim, tools, instructions | spec "Asking"; plan §2 | TC-RFN-049–052, 067, 068 |
| R8 | board card read (037) | `refinementWaiting`; the job list read once | spec S2 | TC-RFN-057, 064 |
| R9 | audit trail | three `issue.refinement_*` events and `issue.created` | plan §2 | TC-RFN-066 |
| R10 | tool registry → the gateway's committed list | chat and outside assistants | plan D16 | TC-RFN-078 |

**Invariants**: nothing reaches an issue or the board without a person (R1, R3) · an item creates at most one issue (R1) ·
no rejected item has an issue (R1) · no row of one company is visible to another. **KB candidates**: the item's lifecycle; R1–R4.

## Open questions

The suite's Q-1–Q-14 and the test plan's §12 (OQ1–OQ11).
