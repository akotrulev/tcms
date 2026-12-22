# Test Basis — Issues that ship together (042)

**Sources**: `docs/specs/2026-12-20-issues-that-ship-together-design.md` (spec, sha256 `4896b598de45`);
`docs/plans/042-issues-that-ship-together.md` §2, D1–D14; `docs/test-plans/042-issues-that-ship-together.md` v1
(sha256 `e446edac4832`); `docs/specs/openapi.yaml` (C1's operations and schemas); code of the 041 cut at `5c58242a`
where tagged `#observed`.
**Scope**: the need link, its marks, behind, unmet at a cut, the joint cut, the cut release page, audit, CLI, MCP.
Out: links within one stack, the Blocked mark, closing's warning (F10), notifications.
**Analyzed**: 2026-12-22 · **Status**: draft — Q-1…Q-13 below wait for the spec owner.

## 1. Summary

A Member says that an issue **needs** an issue of another stack. Both issues and their cards show it. A cut warns when
an issue would go to testers while what it needs stays behind, and can cut both stacks' releases in one confirmation,
all or nothing.

## 2. Actors

| Actor | Can here |
|---|---|
| Member (and Manager, Company Admin) | add and remove a need from either issue; see it on issue, card, release page |
| Manager (`release:cut`) | preview and cut, joint cut, cut without a need |
| A person's assistant (MCP) | add and show; remove only where its app can ask to confirm; never cuts |
| The in-app assistant | add only (it deletes nothing) |
| CI credential | add and remove |
| No grant on the project · another company | `404` |

## 3. Business rules

Risk: **H** = a cut is not undone, data or authorization, new code; **M** = the rest.

| # | Rule | Risk | Source |
|---|---|---|---|
| BR-1 | A need is one directed link: A needs B shows as **Needs** on A and **Needed by** on B | H | AC1, spec "Architecture" |
| BR-2 | Both ends are live issues of one project, both with a stack, stacks differ, not the same issue; checked at adding only | H | AC3, error table |
| BR-3 | Adding an existing need, or removing a missing one, answers `200` and records nothing | M | error table |
| BR-4 | An issue can need several, be needed by several; two can need each other | M | AC4 |
| BR-5 | Stage: `NOT_IN_RELEASE` (no release, only targeting, merged and waiting) < `OPEN` < `CUT` < `CLOSED` | H | plan §2 |
| BR-6 | B is **behind** for A → B when `stage(B) < max(stage(A), OPEN)` | H | AC6, plan §2 |
| BR-7 | **Going** = every non-epic issue in a release being cut and not held back, tasks under a story included | H | plan §2 |
| BR-8 | A → B is **unmet** when A is going, B is not, and `stage(B)` is below `CUT` | H | AC7, plan §2 |
| BR-9 | The page says why and offers: other open release → **Cut … too**; held back → untick; done or merged in no release → **Add to release**; else "not merged yet" or "has no stack", no offer | H | AC7, AC12, spec "Data flow" |
| BR-10 | The needed side (B cut, A open elsewhere and not in the cut) is a note with **Cut … too**, never an acknowledgment | M | AC11 |
| BR-11 | A cut with unmet needs happens only with every unmet pair acknowledged; extra pairs are ignored | H | AC8, plan §2 |
| BR-12 | A joint cut is one transaction: every release passes F8's checks and the need check, or none is cut | H | AC9, plan §2 |
| BR-13 | Checks run in this order: F8's steps for every release, then the need check | M | plan §2 |
| BR-14 | A need of a deleted issue or an epic is not shown and never warns | H | AC16 |
| BR-15 | A need stays when a stack is later cleared or made the same, and is checked like any other | M | error table |
| BR-16 | A need blocks no move, merge or include, sets no Blocked mark, and may be added or removed after a cut | M | spec "Defaults taken", "Data flow" |
| BR-17 | Both issues' histories record an add and a remove; the cut's audit record names the needs cut without | M | AC1, AC14 |

### Calculations

| # | Figure | Formula | Worked example | Where it shows | Source |
|---|---|---|---|---|---|
| C-1 | behind | BR-6 | `CUT` needs `OPEN`: 1 < max(2,1) → behind | issue, card, release page | plan §2 |
| C-2 | unmet pairs of a cut | BR-7, BR-8 over every link | plan §2's five rows | cut page, `409`, CLI | plan §2 |
| C-3 | order of needs | by the other issue's number; preview: needing number, then needed | — | every list | spec "API surface", contract |
| C-4 | next version per release | F8's: minor + 1 | `2.5.0` → `2.6.0` | each section | 041 |

## 4. Validations and restrictions

| # | Action | Rule | On violation | Source |
|---|---|---|---|---|
| V-1 | add, remove | `issue:write` | `403` (unreachable; see Q-1) | error table |
| V-2 | add, remove | both keys live issues of one project the caller sees | `404` | error table, contract |
| V-3 | add | not itself | `422 need-same-issue` | error table |
| V-4 | add | both have a stack (an epic has none) | `422 need-without-stack`, naming which | error table |
| V-5 | add | stacks differ | `422 need-same-stack` | error table |
| V-6 | cut | every unmet pair in `acknowledgedNeeds` | `409 release-needs-unmet`, pairs in `detail` | error table |
| V-7 | joint cut | each release named once | `400` | error table |
| V-8 | joint cut | each release of the same project | `404` | error table |
| V-9 | joint cut | each release passes `release-not-open`, `release-changed`, `release-empty`, `release-version-taken` | F8's refusal naming it | error table |
| V-10 | joint cut | a release's `holdBack` ⊆ its own `seenKeys` | `400` | contract, 041 |

## 5. Journeys, states

| # | Actor · goal | Path | Business outcome, where it shows | Source |
|---|---|---|---|---|
| J1 | Member · say an issue needs another | issue page → Needs → Add → search, pick | both issues and both cards show it; both histories | spec J1, AC1, AC5 |
| J2 | Manager · cut both sides together | cut page → warning → Cut … too → read → Cut releases | both releases `CUT`, each with a next one | spec J2, AC9 |
| J3 | Manager · cut without it | cut page → Cut without them → Cut release | release `CUT`, needed issue stays; audit names it | spec J3, AC14 |
| J4 | Tester · see that what I test needs something not on stage | cut release page | behind mark until the other side catches up | spec U3, AC13 |
| J5 | Person at a command line or an assistant · link and cut | `tcms issue need`, `release cut --with`, MCP | same result as the pages | AC2, AC15, `#assumption` as one journey |

**States of a need**: not there → there → not there (remove), hidden (end deleted or epic). Behind is read live,
never stored: it follows include, exclude, a board move off or onto Done, a merge, a cut and a close.

## 6. Data dictionary

| Field | Type | Required | Range | On violation |
|---|---|---|---|---|
| `key`, `needsKey` (path) | issue key | yes | a live issue of the project | `404` |
| `also[]` | `{releaseId, seenKeys, holdBack, nextVersion, nextTargetDate}` | no; absent or empty = single cut | distinct releases | `400` / `404` |
| `acknowledgedNeeds[]` | `{key, needsKey}` | no | direction matters | ignored when not unmet |

## 7. Observable implementation notes

- The page computes warnings from the previews, so ticks cost no request; the server computes them again (D6).
- A joint cut locks releases in id order; a refusal is raised before any write.
- A board page reads its needs in one query.
- History actions `issue.need_added`, `issue.need_removed`; audit action `release.cut` with `cutWithoutNeeds`.

## 8. Connections

**Built from:** docs and code at `5c58242a` (thin: `docs/business-model/` has no release or need area). Ids are local.

### Triggers and chains

| Trigger | Reaction (owner) | Effects | Next | Mode | On failure | Source |
|---|---|---|---|---|---|---|
| T1 add / remove a need | R1 two history entries | issue, card, release row change on next read | — | same transaction | nothing changes | AC1 |
| T2 cut (Tracker) | R2 need check, then freeze and open (041) | releases `CUT`, stages of their issues `CUT` | R3 | same transaction | nothing is cut | plan §2 |
| | R3 history, audit per release | `cutWithoutNeeds` | — | same transaction | nothing is cut | AC14 |

### States this feature relies on

| Entity · state | Other owners' triggers legal here | `—` / `?` cells | Source |
|---|---|---|---|
| S-A needed issue in an open release | Move out, board move off Done, merge, delete, stack change, epic (SQL only), the other side's cut | **a need added while the cut's transaction is open: `?`** (Q-8) | 036–038, 041 |
| S-B previewed cut | include, hold-back, delete, need add and remove, another cut | stack archive mid-cut: `?` (041 Q-9, not repeated here) | plan §2 |
| S-C cut or closed release | add and remove a need: legal | — | spec "Data flow" |

### Shared data

| Field / entity | Other writers | Other readers | Source |
|---|---|---|---|
| D1 `issue` stack, release, `release_included_at`, `merge_waiting` | include, exclude, board, merge, cut | stage of every need end | plan §2 |
| D2 `issue_link` (test cases) | test-case linking | untouched by needs | Engineering calls |

### Invariants

| INV | Statement | Threatened by | Enforced? | Source |
|---|---|---|---|---|
| I1 | No unacknowledged unmet pair is ever cut | need added between preview and confirm; hold-back | yes (check in the transaction); a need added during it: `?` | AC8 |
| I2 | A joint cut is all or nothing | a refusal of any release, two overlapping cuts | yes (one transaction, id-order locks) | AC9 |
| I3 | One link per ordered pair | two adds at once | yes (primary key) | plan §2 |
| I4 | No need crosses a project or company | a foreign key in the path | yes (`404`, RLS) | AC3 |

### KB candidates

The need link, the stage order, unmet and the joint cut have no `docs/business-model/` area: rows T2, I1, I2 go to
`business-analyst` (DOC1 writes the release guide; the glossary already holds the three words).

## Open questions & flags

| Id | Question | Designed against |
|---|---|---|
| Q-1 | ⚠️ The spec and contract give `403` for "someone without `issue:write`"; every role that sees a project holds it (`V16`, test plan OQ1) | `404` for no grant (`#observed`) |
| Q-2 | Does the `409`'s `detail` name every unmet pair or only the unacknowledged ones? (test plan OQ3) | both keys of every unacknowledged pair; nothing asserted about acknowledged ones |
| Q-3 | The shape of `cutWithoutNeeds`, and which release's audit row holds which pair in a joint cut (test plan OQ4) | the pair appears in the row of the release holding the needing issue (`#assumption`) |
| Q-4 | A needed issue done or merged **and** with no stack: "done, not in a release" with **Add to release**, or "has no stack"? | open question |
| Q-5 | Is there a note for the needed side when the needing issue is in an added release but held back there? It is "in the cut" as a release, not going as an issue | open question |
| Q-6 | Does a **Cut without them** tick survive adding or removing a section, which changes the pairs? The spec unticks it on a reload only | open question; whatever it does, the request holds only the pairs on screen |
| Q-7 | CLI: do `--next-version` and `--next-date` apply to the first stack only? A `--with` release has no flag for its own (AC9 "each with its own") | first only; others proposed version, no date (`#assumption`) |
| Q-8 | A need added after the cut's check but before its commit: refused or a label on a cut issue? | open question; no hold point for a manual case |
| Q-9 | A release with no need at all: does its audit row hold an empty `cutWithoutNeeds` or none? | no key listed; either shape passes |
| Q-10 | Is a need between two issues of an archived stack or of an issue whose stack is archived still shown? | shown (BR-15); no case |
| Q-11 | Which words does the page use for a needed issue that only targets a release of this very cut? | "not merged yet" (`#assumption`, BR-9's last row) |
| Q-12 | Spec `## Experience` J2 is the joint cut and J3 the cut without it; plan Q3 titles them the other way (test plan OQ5) | the spec's numbering |
| Q-13 | AC5 marks "a need that is behind"; spec S2 puts "behind" on **Needs** and says nothing of the **Needed by** mark | "behind" asserted on Needs; nothing asserted on Needed by |
