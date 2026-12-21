# Test basis — Cards follow pull requests (038)

**Spec:** `docs/specs/2026-12-20-cards-follow-pull-requests-design.md` (sha256 `ad4370b510a9`) · **Test plan:** `docs/test-plans/038-cards-follow-pull-requests.md` v1 (sha256 `7353756fccf4`) · **Plan:** `docs/plans/implemented/038-cards-follow-pull-requests.md` §2, D1–D14 · **Suite:** `docs/test-cases/038-cards-follow-pull-requests.md`
**Derived:** 2026-12-21 at `510ab4f3`. Documents only; no live page or code was read for the rules (`#observed` is limited to the test plan's cited harness lines).

## 1. Journeys

| Id | Actor and goal | Source | Cases |
|---|---|---|---|
| J1 | Manager: connect a repository and check it works (3 steps) | spec `## Experience` J1, AC1–AC3 | 001–003 |
| J2 | Member: from issue to release (1 step in the product, then GitHub) | J2, AC4, AC6, AC20 | 004–006 |
| J3 | Member: finish a merge the product could not place (2 steps) | J3, AC13–AC16 | 007–009 |
| J-4 | Assistant: read the branch name and the wait through the CLI | AC20, AC16 | 010 |

## 2. Rules, with risk band (impact × likelihood)

| Condition | Source | Band |
|---|---|---|
| A forged, replayed or misrouted delivery changes nothing; unknown address `404`; rotation and disconnect kill the old way | AC3, `## Error handling`, TP-011–018 | **P1** (anonymous write route, auth) |
| A delivery never changes another project's or company's issue | AC21, TP-026–029 | **P1** (data isolation) |
| Naming: title and branch deliver; description only after a closing word; revert mentions; word boundary | `## Data flow` "How a pull request names its issue", AC4, AC7, AC8 | **P1** (R7) |
| The change table: opened, draft, converted, closed, edited, merged ×2 | `## Data flow`, plan §2, AC4, AC5, AC9–AC12 | **P1** (a card moves wrongly or not at all) |
| Only a change of state moves a card: redelivery, push, repeat and older event do nothing; Done is never taken back | AC11 | **P1** (R3) |
| **Complete**: rules 1–5 in order, stack found is set even when waiting | `## Data flow` Complete, AC6, AC13–AC15, AC17 | **P1** (wrong release, Done outside one) |
| The waiting mark and every path that clears it | AC14–AC16 | P1 |
| Several pull requests: held merge completes once, two last merges at once | AC9, TP-092 | **P1** (R5) |
| Fork: listed, moves nothing until merged, never holds another back | AC19 | P1 |
| The secret: shown once, never read, in no audit row, span, export, cache or URL | AC2, TP-005, TP-133, TP-157, TP-158 | **P1** (R6) |
| Panel, audit with no actor, branch name, CLI and MCP | AC18, AC20 | P2 |
| Assumption-bound rows: `_` boundary, trailing `-`, edit to a mention, mark after a move back, Blocked | OQ5–OQ8, OQ10, OQ12 | P3 |

## 3. Calculations

None numeric. The one formula-like rule is the branch name: key lower-cased, `-`, the title lower-cased with each run outside `a–z0–9` one `-`, trimmed, the whole cut to 60 (worked in suite W-2). Counts of a release are literals of the staged issues.

## 4. Decision and state tables derived

| Table | Dimensions | Suite |
|---|---|---|
| Change × status × second link | 7 changes × 5 statuses (6 for a draft) × second link N / O / OF / D / M / H, 210 cells; the fork's own change 7 rows | W-S1–W-S8, cases 027–034 |
| **Complete** | 8 stack sources × 5 gates = 40 cells; already-Done 4 rows | W-C, W-C2, cases 036, 037 |
| Review to close | on/off × assignee | W-C columns c1–c3, case 008 |
| Reference parsing | where × closing word × case × boundary × revert × several keys | cases 017–023 |
| Role × action | 8 actors × 3 operations | W-7, case 060 |

## 5. Data dictionary (fields and boundaries)

Branch name 59 / 60 / 61 characters and the cut on a dash; request body 5 242 879 / 880 / 881 bytes; title 500 / 501; link 2000 / 2001; `updated_at` −1 s / equal / +1 s; signature header: 8 defects; content type: 4; `body: null`; `head.repo: null`.

## 6. Preconditions shared (Setup)

Local stack with plans 036 and 037 and `V23`; Acme and Umbra; Mara, Milo, Nora, Zed, Uma and the credentials Milo-A, Mara-A, Zed-A, CI-Yard; projects Yard, Solo, Bare, Cold, Mono, Arc, Parse, Twin (both companies) and Fresh(n), each repository connected once; `OUTBOX_BUDGET`; the SEND recipe.

## 7. Postconditions (Cleanup)

Delete the suite's projects and issues, restore review-to-close and the removed transitions, disconnect every repository, empty the outbox.

## 8. Connections (cross-feature)

| Id | Connection | Source | Band | Cases |
|---|---|---|---|---|
| X-1 | The one status mover and F4's release effect: a merge must leave what a person's move leaves | spec Components; plan 037 | P1 | 036, 037, 058, 066, 076 |
| X-2 | The outbox between the receiver and the tracker; retry applies once | spec Architecture | P1 | 016, 079–081 |
| X-3 | `audit_event` with a null actor | `## Data model` | P1 | 063, 078 |
| X-4 | Review-to-close policy (F4 AC11) | `## Defaults taken` | P1 | 008, 036, 037 |
| X-5 | Stacks (036): archived, repository, only active | Complete rule 2 | P1 | 036, 037, 058 |
| X-6 | Hand-reported `prUrl` | S2 | P2 | 064 |
| X-7 | The Blocked mark and the board card | S3, 037 | P2 | 073, 077 |
| X-8 | Repository lifecycle (cascade, disconnect) | `## Data model` | P1 | 003, 012, 082, 083 |
| X-9 | A person's move against automation | AC11 | P1 | 049, 051, 054, 076 |
| X-10 | Company export; demo data | plan B1, B3 | P2 | 089, 091 |
| X-11 | Concurrency: two last merges, two deliveries | AC9, AC11 | P1 | 080, 081 |
| X-12 | Isolation | AC21 | P1 | 075, 084, 085 |
| X-13 | Telemetry | plan §4 | P1 | 090 |

No `docs/business-model/` area covers tracker issues, boards, releases or inbound integrations: §8 is from the spec, the plans and the test plan. KB candidates for `business-analyst`: the receiver → outbox → tracker edge, the instance-level `github_hook_lookup`, the `merge_waiting` mark and its clearing paths.

## 9. Open questions

The suite's `Q-1`–`Q-14` (end of the suite) and the test plan's `OQ1`–`OQ24`. The three the suite most depends on: OQ2 (secret representation), OQ3 (order of refusals), OQ11 (audit action names).
