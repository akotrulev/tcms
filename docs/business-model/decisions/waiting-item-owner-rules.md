# DEC-010 — Whose a waiting item is

**Created:** 2026-12-23 · **Owned by:** `documenter`
**Derived from:** code by documenter @ 93956ae9 on 2026-12-23
**Area:** AREA-026 (Home) · **Source:** `docs/specs/2026-12-20-what-happened-design.md` (F14 AC2–AC11)

**Hit policy: Unique** by item kind. "Owner" below is who the item waits on; the outcome is then R0.

## The reader `#observed` (`HomeRules.OwnerOf`, `HomeRules.cs:49`)

| Rule | Owners of the item | Reader | Result | Source |
|---|---|---|---|---|
| R0a | none | any | listed, Open to anyone | F14 AC2 |
| R0b | one or more | among them | listed, Yours | F14 AC2 |
| R0c | one or more | not among them | not listed | F14 AC2 |

## The owner by kind `#observed` (`NeedsYouService.cs`, `NeedsYouFacts.cs`, `HomeRules.cs`)

| Rule | Item | Case | Owner | Source |
|---|---|---|---|---|
| R1 | Failed issue of a cut release | reads Failed | assignee, else none | F14 AC3 |
| R2 | Failed issue of a cut release | ready to re-test | owner of its release part, else none | F14 AC3 |
| R3 | Run result to check; unconfirmed run assumption (release still cut) | part has an owner / none | part owner / who started the run | F14 AC4 |
| R4 | Open finding (bug or question), closed releases included | — | finding owner, else none | F14 AC5 |
| R5 | Release part with issues to test or re-test and no owner | — | none | F14 AC6 |
| R6 | Release in production: no passed smoke test since, or a must-test issue not passed | — | none | F14 AC6 |
| R7 | Blocked issue | — | assignee, else none | F14 AC7 |
| R8 | Merge waiting | needs a second person | none, but not listed to the assignee | F14 AC7 |
| R9 | Merge waiting | any other reason | assignee, else none | F14 AC7 |
| R10 | Proposed area | reader is a Manager / is not | reader / not listed | F14 AC8 |
| R11 | Proposed criteria and tasks; unanswered proposal questions | latest round filed by the server agent / by anyone else | none / who filed it | F14 AC9 |
| R12 | Suggested or proposed cases for an issue | issue counted in a cut release / not | part owner, else none / assignee, else none | F14 AC10 |
| R13 | Proposed cases tied to no issue | — | none | F14 AC10 |
| R14 | Review of a test case, suite or plan, in review, reader has not taken part | — | the reviewer, or each direct member of the assigned team | F14 AC10 |
| R15 | Waiting AI work | only a person can run it | who asked (others' is not read) | F14 AC11 |
| R16 | Waiting AI work | key refused or budget spent | a Manager reads it as Yours, others as Open to anyone | F14 AC11 |
| R17 | Waiting AI work | no server agent, or it is off | none | F14 AC11 |
| R18 | AI work failed in the last 7 days | — | who asked, else none | F14 AC11 |

A question is answered by a comment made without a token after the latest round
(`NeedsYouFacts.RefinementQuestionsAsync`). `#observed`

## Checks

- Completeness: the eighteen item kinds of the spec are covered. R16 is the one case where "not among the owners"
  still lists the item. `#observed` (`HomeRules.WaitingOwnerOf`)
- R14 leaves documentation page reviews out (`BoardFacts.PendingReviewsAsync`), which differs from the source's
  "a requested review waits on the reviewer" (AC10). `#observed`
