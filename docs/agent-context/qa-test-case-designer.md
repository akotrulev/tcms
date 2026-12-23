<!-- orientation-cache v1 -->
# qa-test-case-designer — orientation cache

**Last verified:** 2026-12-23 (049 TD2; gate: DELTA — new suite, earlier suites' rows carried forward unchecked)
**Baseline commit:** `b6f61062` (049's plan branch; C1, B1, Q6 and TD files uncommitted on top, the queue commits them)
**Also verified:** 2026-12-23 (047 TD2; gate: DELTA — new suite, earlier suites' rows carried forward unchecked)
**Baseline commit:** `fc683af9` (047's plan branch; C1, B1 and TD files uncommitted on top, the queue commits them)
**Last verified:** 2026-12-23 (048 TD2; gate: DELTA — new suite, earlier suites' rows carried forward unchecked)
**Baseline commit:** `fc683af9` (048's plan branch; C1, B1, Q4 and TD files uncommitted on top, the queue commits them)
**Last verified:** 2026-12-23 (045 TD2; gate: DELTA — new suite, earlier suites' rows carried forward unchecked)
**Baseline commit:** `fc683af9` (045's plan branch; C1, TD1 and TD2 files uncommitted on top, the queue commits them)
**Also verified:** 2026-12-23 (048 TD2; gate: DELTA — new suite, earlier suites' rows carried forward unchecked)
**Also baseline:** `fc683af9` (048's plan branch; C1, B1, Q4 and TD files uncommitted on top, the queue commits them)
**Fingerprints:** none keyed; a suite is invalidated by a change to its spec or contract (below)

A lead, not evidence. Code claims are `#volatile`: re-read the cited file every run.

**Also verified:** 2026-12-23 (046 TD2; gate: DELTA — new suite, earlier suites' rows carried forward unchecked)
**Also baseline:** `41f73439` (046's plan branch; C1 and TD files uncommitted on top, the queue commits them)

## Where things live
- Suites `docs/test-cases/<NNN>-<slug>.md`, bases `<NNN>-<slug>-basis.md`; `NNN` is the implementation
  plan's number. Test plans `docs/test-plans/`, specs `docs/specs/YYYY-MM-DD-*-design.md`.
- Business model `docs/business-model/`: no `events.md`, `shared-data.md`, `invariants.md` or
  `interaction-map.md`, so §8 is built from docs and code.
- Manual environment: each suite's Setup, from its test plan's §8 (`docs/test-plans/`).

## Suites
| Suite | Requirement version | Shape |
|---|---|---|
| `034-two-project-roles.md` (+ basis) | spec `docs/specs/2026-12-12-two-project-roles-design.md`, sha256 cbe68ce42809; plan D1–D21 | Setup → Journeys, Rules, States, Connections, Field → Worked numbers → Cleanup → AC/J/§8/TP matrices; `TC-ROLE-001`–`074` |
| `035-media-on-issues-and-comments.md` (+ basis) | spec `docs/specs/2026-12-12-media-on-issues-and-comments-design.md`, sha256 7ea3c9847361; plan D1–D29 | Setup → Journeys, Rules, States, Connections, Field → Worked numbers → Cleanup → AC/J/§8/TP matrices; `TC-MEDIA-001`–`092` |
| `036-stacks-and-open-releases.md` (+ basis) | spec `docs/specs/2026-12-20-stacks-and-open-releases-design.md` (2026-12-20); plan D1–D17; test plan v1 | Setup (R-recipes, issue states E/N/A0/A1/A2/X/C/K) → Journeys, Rules, States, Connections, Field → Worked numbers → Cleanup → AC/J/§8/TP matrices (generated from the Source column); `TC-STK-001`–`109` |
| `037-three-column-board.md` (+ basis) | spec `docs/specs/2026-12-20-three-column-board-design.md` (2026-12-20), sha256 f0d3e629a662; plan §2, D1–D15; test plan v1 (sha256 b3047338de90) | Setup (R-recipes incl. R-AGE, issue states, projects Yard/Solo/Bare/Cold) → Journeys, Rules, States, Connections, Field → Worked numbers → Cleanup → AC/TP/J/§8 matrices (generated from the Source column); `TC-BRD-001`–`092` |
| `038-cards-follow-pull-requests.md` (+ basis) | spec `docs/specs/2026-12-20-cards-follow-pull-requests-design.md` (2026-12-20), sha256 ad4370b510a9; plan §2, D1–D14; test plan v1 (sha256 7353756fccf4) | Setup (SEND recipe, R-recipes, projects Yard/Solo/Bare/Cold/Mono/Arc/Parse/Twin, issue states) → Journeys, Rules, States (+ screens), Connections, Field → Worked numbers (W-1…W-9, state grids W-S1–W-S8, Complete grids W-C, W-C2) → Cleanup → AC/J/TP/§8 matrices (generated from the Source column); `TC-PRS-001`–`100` |
| `039-connect-ai.md` (+ basis) | spec `docs/specs/2026-12-20-connect-ai-design.md` (2026-12-20), sha256 07374cc59a1b; plan §2; test plan v1 | Setup (stub-vendor modes, R-GWCLAIM/R-JOB/R-SPEND/R-AGE, companies Acme/Umbra) → Journeys, Rules, States, Data, Interactions, Temporal, Concurrency, Field → Worked numbers → Cleanup → AC/J/§8/TP matrices; `TC-AI-001`–`100` |
| `040-issue-sorting.md` (+ basis) | spec `docs/specs/2026-12-20-issue-sorting-design.md` (2026-12-20), sha256 1b27b9ccbb71; plan §2, D1–D14; test plan v1 | Setup (S1/S-OFF stacks, R-RUN plays the model) → Journeys, Rules, States, Connections+evaluation, Field → Worked numbers → Cleanup → AC/J/write-table/§8/TP matrices; `TC-SORT-001`–`080` |
| `050-operations-modules.md` (+ basis) | spec `docs/specs/2026-12-20-operations-modules-design.md` (2026-12-20), sha256 9d5597057a54; plan §2, D2, D3, D5; test plan v1 | Setup (R-DATA, companies northwind/vertex/fern) → Journeys, Rules (DT-1 16 rows), States (OP-1 56 operations), Data/Interactions, Field → Worked numbers → Cleanup → AC/J, connections, TP matrices; `TC-MOD-001`–`049` |
| `041-cut-a-release.md` (+ basis) | spec `docs/specs/2026-12-20-cut-a-release-design.md` (2026-12-20), sha256 4262cc4ab1ba; plan §2, D1–D14; test plan v1 (sha256 e67b3e5c575b) | Setup (project SHOP per case, data set R-SHOP, E-HOLD/E-MARK/E-CLOSED) → Journeys, Rules, States, Data/Interactions, Field → Worked numbers → Cleanup → AC/J/TP/§8 matrices (generated from the Source column) → Review; `TC-CUT-001`–`065` |
| `042-issues-that-ship-together.md` (+ basis) | spec `docs/specs/2026-12-20-issues-that-ship-together-design.md` (2026-12-20), sha256 4896b598de45; plan §2, D1–D14; test plan v1 (sha256 e446edac4832) | Setup (project DEP per case: stacks Backend/Frontend/Mobile, data set R-NEEDS, notation `5→2`, R-STAGES, E-EPIC/E-HOLD/E-DUP/E-CLOSED) → Journeys, Rules, States, Data/Interactions, Field → Worked numbers → Cleanup → AC/J/TP/§8 matrices → Review; `TC-NEED-001`–`056` |
| `043-test-and-close-a-release.md` (+ basis) | spec `docs/specs/2026-12-20-test-and-close-a-release-design.md` (2026-12-20), sha256 ef646ab59463; plan §2, D1–D16; test plan v1 (sha256 c35a83e874e1) | Setup (data set SHIP: project STK per case, R-CUT, V-PLAIN/V-STATES, E-MERGE/E-NOMOVE/E-REVIEW/E-HOLD) → Journeys, Rules, States, Data/Interactions, Field → Worked numbers W-1…W-9 → Cleanup → J/AC/TP/§8 matrices (generated from the Source column) → Review; `TC-CLOSE-001`–`060` |
| `044-area-packs.md` (+ basis) | spec `docs/specs/2026-12-20-area-packs-design.md` (2026-12-20), sha256 e18457ed04a7; plan §2, D1–D14; test plan v1 (sha256 a501d8949034) | Setup (project PAK per case, releaseAreaLimit 2, R-CUT/R-DRAFT/R-HELD/R-ASK/R-RUN, AI-AGENT/NOAGENT/OFF) → Journeys, Rules, States, Data/Interactions, Field → Worked examples W-1…W-7, W-P1…W-P5 → Cleanup → J/AC/§8/TP matrices (generated from the Source column) → Review; `TC-PACK-001`–`079` |
| `047-test-cases-by-area.md` (+ basis) | spec `docs/specs/2026-12-20-test-cases-by-area-design.md` (2026-12-20), sha256 5569cf92f67e; plan §2, D1–D14; test plan v1 (sha256 0f44d346ff68) | Setup (project PAY, data set W-1, R-LINK/R-CUT/R-RESULT/R-RUN, AI-KEY/NOKEY/AGENT/OFF) → Journeys, Rules, States, Data/Interactions, Field → Worked examples W-1…W-9 → Cleanup → J/AC/§8/TP matrices (generated from the Source column) → Review; `TC-CASEMAP-001`–`084` |
| `045-runbooks-and-runs.md` (+ basis) | spec `docs/specs/2026-12-20-runbooks-and-runs-design.md` (2026-12-20); plan §2, D1–D15; test plan v1 | Setup (project DPT per case, stacks Backend/Frontend, CUT/BOOK/RUN1/CLOSE, tokens incl. purpose set by SQL) → Journeys, Rules, States, Data/Interactions, Field → Worked examples W-CL (literal `checkId`s), W-RUN1, W-O, W-R, W-HS, W-W, W-RA, W-P, W-L → Cleanup → J/AC/connection/TP matrices (generated from the Source column) → Review; `TC-RB-001`–`085` |
| `048-story-refinement-proposals.md` (+ basis) | spec `docs/specs/2026-12-20-story-refinement-design.md` (2026-12-20), sha256 acfd1313b4b1; plan §2, D1–D18; test plan v1 (sha256 cbef90f20ed8) | Setup (project PAY per case, stack sets K0/K1/K2, filing F1, R-F1/R-RUN, E-DONE/E-FROZEN) → Journeys, Rules, States, Data/Interactions, Field → Worked examples W-1…W-15 → Cleanup → J/AC/§8/TP matrices (generated from the Source column) → Review; `TC-RFN-001`–`083` |
| `046-findings.md` (+ basis) | spec `docs/specs/2026-12-20-findings-design.md` (2026-12-20); plan §2, D1–D17; test plan v1 | Setup (project FI per case, CUT/RUN1, findings F1–F4, credentials incl. purpose set by SQL) → Journeys, Rules, States, Data/Interactions, Field → Package arms → Worked numbers W-C1…3, W-L, W-NB, W-T1/2 (composed bug text), W-S, W-F, W-P, W-B → Cleanup → J/AC/TP/§8 matrices (generated from the Source column) → Review; `TC-FND-001`–`076` |
| `049-what-happened.md` (+ basis) | spec `docs/specs/2026-12-20-what-happened-design.md` (2026-12-20), sha256 50ffe750fbf7; plan §2, D1–D18; test plan v1 (sha256 fefe85eb756f) | Setup (clock T0 = 2026-12-16 09:00 UTC, credentials incl. Nora-A/P/APP, SRV, CI) → Journeys, Rules, States, Data/Interactions, Field → Worked numbers W-SPLIT…W-DG → Cleanup → AC/J/§8/TP matrices (generated from the Source column) → Review; `TC-HOME-001`–`096` |

## Conventions
- A project's task prompt asks for the spec path in every case's Source, written in full (write a placeholder, expand it with a script; build the AC and TP matrices from the Source column the same way).
- Case paths use the contract's endpoints and permission keys; no class names or SQL (cited `#observed`
  file lines excepted).

## Known unknowns
- 034: basis Q-1–Q-3 and OQ1–OQ6, product owner.
- 035: basis Q-1–Q-11 and test plan OQ1–OQ10, owner.
- 036: basis Q-1–Q-9 and test plan OQ1–OQ18, owner; Q-1 (J1 "two groups" vs default Main) designed as three.
- 036: written before the behaviour (nine operations answer 501); Cut and Closed releases only by SQL recipes.
- 035: written before the behaviour (ten operations answer 501); expected results are from documents.
- 037: basis Q-1–Q-12 and test plan OQ1–OQ22, owner; written before the behaviour (block, unblock, `stackId`, `statusId`, `blocked` answer 501); cut/closed releases by SQL recipes; upgrade cases need a V21 database copy (E-V21DB).
- 038: basis Q-1–Q-14 and test plan OQ1–OQ24, owner; written before the behaviour (connect, disconnect, the receiver answer 501); state and Complete tables are parameterised cases (grid cells, not one case per cell); H1's real delivery is not in the suite.

- 039: basis/suite Q-1–Q-9 and test plan OQ1–OQ27, owner; written before the behaviour; no role reads a project without `project:contribute`; a needs-a-person job exists only by SQL.
- 040: basis/suite Q-1–Q-10 and test plan OQ1–OQ10, owner; written before the behaviour. Q-3, Q-4 (who may call `apply`, on what) are the open majors.
- 041: basis Q-1–Q-12 and test plan OQ1–OQ8, owner; written before the behaviour. Q-1 (delete or Move out racing a cut) and Q-2 (re-parenting in a cut release) are the open majors.
- 042: basis Q-1–Q-13 and test plan OQ1–OQ10, owner; written before the behaviour. Q-7 (no CLI next version or date for a `--with` release) is the open major.
- 050: basis Q-1–Q-9 and test plan OQ1–OQ8, owner; written before the behaviour.
- 043: basis Q-1–Q-12 and test plan OQ1–OQ14, owner; written before the behaviour. Q-12 (a verdict changes what a close does without changing the keys the dialog sent) and Q-5 (a closed release counts 0 failed after carry-over) are the open majors.
- 044: basis Q-1–Q-18 and test plan OQ1–OQ8, owner; written before the behaviour. Q-5 (a carried issue's sheet after a close) and Q-9 (AC19 held by the tool list only) are the open majors; the prompt's wording is unspecified, so it is asserted by substrings.
- 047: suite Q-1–Q-12 and test plan OQ1–OQ10, owner; written before the behaviour. Q-1 (stale result after a cleared failure) and Q-2 (hidden suggestions in `toReview` and the 20 cap) are the open majors.

## Session log
- 2026-12-23 · BUILD · 047 test cases by area suite (TD2).
- 045: basis Q-1–Q-14 and test plan OQ1–OQ13, owner; written before the behaviour. Q-10 (a waiting failure at close is carried by nothing) is the open major; Q-2 (a failed re-test) is designed to the spec's states.
- 048: basis/suite Q-1–Q-14 and test plan OQ1–OQ11, owner; written before the behaviour. Q-5 (a need to a superseded item is dropped), Q-13 (a Member cannot read AC20's history) and Q-14 (no screen row for Accept all) are the open majors.

- 046: basis Q-1–Q-9 and test plan OQ1–OQ11, owner; written before the behaviour. Q-1 (prompt wording) is asserted by substrings; Q-8 (two returns to one issue at once) is the open major.
- 049: basis Q-1–Q-5 and test plan OQ1–OQ12, spec and plan owners; written before the behaviour. Q-1 (`issue.move_refused` counted or not, plan D18) and OQ7 are the open majors.

## Session log
- 2026-12-23 · BUILD · 049 what happened and what needs you suite (TD2).
- 2026-12-23 · BUILD · 046 findings suite (TD2).
- 2026-12-23 · BUILD · 045 runbooks and runs suite (TD2).
- 2026-12-23 · BUILD · 048 story refinement proposals suite (TD2).
- 2026-12-22 · BUILD · 044 area packs suite (TD2).
- 2026-12-22 · BUILD · 043 test and close a release suite (TD2).
- 2026-12-22 · BUILD · 042 issues that ship together suite (TD2).
- 2026-12-22 · BUILD · 041 cut a release suite (TD2).
- 2026-12-22 · BUILD · 050 operations modules suite (TD2).
- 2026-12-22 · BUILD · 040 issue sorting suite (TD2).
- 2026-12-21 · BUILD · 039 connect AI suite (TD2).
