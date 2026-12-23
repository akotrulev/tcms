# Test Basis — Findings verified before they are logged (046)

**Sources**: `docs/specs/2026-12-20-findings-design.md` (spec); `docs/plans/046-findings.md` §2, D1–D17;
`docs/test-plans/046-findings.md` v1 (test plan); `docs/specs/openapi.yaml` (C1, uncommitted when read);
`docs/specs/2026-12-20-cut-a-release-design.md` (counted set).
**Scope**: reports, completeness, files, notes, owner, verify and log, similar, ruling, closing, reopening, the
reads, the prompt, CLI and MCP, the screens. Out: what a real assistant does with the prompt, filing a bug by
hand, outside trackers, performance, a browser suite (test plan §3).
**Analyzed**: 2026-12-23 · **Status**: draft — Q-1…Q-9 below wait for the spec owner.

## 1. Summary

A tester's assistant or a Member records what a run of a cut release found as a full report. A signed-in person
verifies it and turns it, in one confirmation, into a new bug, a failed verdict on the found-in bug, or a comment
on an issue that already describes it. A question (nothing written decides) is ruled a bug or closed first.

Rules, tables, states, fields, errors, endpoints and screens are the spec's sections and plan §2. They are not
copied; the suite's W tables restate the completeness, logging and outcome rules as literals.

## 2. Actors

| Actor | Can here |
|---|---|
| Member, Manager, Company Admin, Instance Admin (session) | record, complete, note, assign, verify, rule, close, reopen |
| A tester's own assistant (token, purpose `API`) | record and complete on its person's runs, note any finding, read |
| In-app assistant, server agent (token) | write nothing about findings |
| CI credential | `403` |
| No grant · another company | `404` |

## 3. Conditions and risk

**H** = P1 (data, auth, irreversible; new and complex). **M** = P2.

| # | Condition | Risk | Source |
|---|---|---|---|
| C-1 | Record: number, recorder, assistant flag, shown in list and on the issue row | H | AC1 |
| C-2 | Missing parts, in order; environment and build from the run; incomplete cannot be verified | H | AC2, plan §2 "Complete" |
| C-3 | Files from web, CLI, MCP; the cited result's files; removal rules | H | AC3 |
| C-4 | List, filters, findings on each issue | M | AC4 |
| C-5 | Owner and notes | M | AC5 |
| C-6 | New bug: type, fields, description, link | H | AC6 |
| C-7 | Still fails: verdict, card back to Working, no bug | H | AC7 |
| C-8 | Similar; already known | H | AC8 |
| C-9 | Questions and rulings | H | AC9 |
| C-10 | Close and reopen; nothing deleted | H | AC10 |
| C-11 | Who decides, who records | H | AC11 |
| C-12 | Two people: one wins; never two bugs | H | AC12 |
| C-13 | After the release closes | H | AC13 |
| C-14 | The prompt | M | AC14 |
| C-15 | CLI and MCP | H | AC15 |
| C-16 | A developer's assistant gets report and files | H | AC16 |
| C-17 | Run page: findings, Write finding | H | AC17 |
| C-18 | Isolation | H | AC18 |
| C-19 | Limits | M | plan §2 "Limits" |

## 4. Calculations

None numeric. Derived values, restated as literals in the suite: the missing list, the refusal precedence, the
next number (`max + 1` per release), the composed bug text, the similar list, the new bug's defaults
(priority = severity; stack = fix side, else found-in issue's; area = found-in issue's, else run's; epic = the
found-in story's).

## 5. Journeys

| # | Actor · goal | Business outcome, and where it shows | Source |
|---|---|---|---|
| J-1 | Member · verify a new bug | a linked bug with the report; release row and finding read Logged | spec J1 |
| J-2 | Member · a bug that still fails | Failed verdict, card in Working, no second bug | spec J2 |
| J-3 | Member · rule a question | ruled a bug or closed; the found-in issue is told | spec J3 |
| J-4 | Member · write a finding from a failed result | a filled finding on the run | spec J4 |
| J-5 | Assistant then Member · from a run to tested fix | finding → bug → fix in the next release | spec "Data flow" |
| J-6 | Member · link to an already-known issue | comment on the issue, no new issue | AC8 |
| J-7 | Developer's assistant · work the logged bug | the report and files read through the issue | AC16 |
| J-8 | Assistant · record from shell or MCP | the same finding as through the API | AC15 |
| J-9 | Manager and Member · close a release with findings open | release closes; findings stay workable | AC13 |

States: finding `OPEN → LOGGED | CLOSED → OPEN` (spec "States"; reopen only closed, `EXISTING`, or deleted bug).

## 8. Connections

**Built from:** docs and contract (thin): `docs/business-model/` has no release area. Ids `X-n`, `I-n` are local.

### Triggers and chains

| Id | Trigger | Reaction | On failure | Source |
|---|---|---|---|---|
| X-1 | log `NEW_BUG` | issue created (keys, events, sorting), link, history, audit | one transaction: nothing written | plan §2, D5 |
| X-2 | log `RETURNED` | `FAIL` verdict, card moves, release counts | `check-changed`, `release-frozen`: nothing written | plan §2; plan 043 |
| X-3 | log `EXISTING` | comment on the issue | `issue-not-open`: nothing written | plan §2 |
| X-4 | ruling or not-a-bug close of a question | comment on the found-in issue; none without one | with the change | spec "Questions and rulings" |
| X-5 | release closed | no new finding, no verdict; open ones stay workable | — | AC13 |

### States this feature relies on

| Id | Entity · state | Foreign triggers legal here | Source |
|---|---|---|---|
| X-6 | found-in issue in a cut release | verdict recorded, status moved, issue deleted | spec "Error handling"; plan §2 |
| X-7 | logged bug | deleted (finding can reopen), closed Done | AC10 |
| X-8 | run | finished (verdicts written, run issue rows), abandoned | test plan §8 |

### Shared data

| Id | Field / entity | Other writers | Other readers | Source |
|---|---|---|---|---|
| X-9 | finding files | run results (cited) | issue attachment path, agent context, `removeRunFile` | spec "What a finding's files are" |
| X-10 | `release_check.finding_id` | — | verdict history, issue page | spec "Changes" |
| X-11 | `issue_type.is_defect` | project seeding | logging | plan §2 |

### Invariants

| Id | Statement | Threatened by | Enforced? | Source |
|---|---|---|---|---|
| I-1 | One finding never makes two bugs | two logs; log vs log retry | row lock | AC12 |
| I-2 | Only a person decides | tokens of every purpose | refusal | AC11 |
| I-3 | A finding and its files stay inside their company and project | issue attachment path | RLS, grant | AC18 |
| I-4 | A logged bug keeps its evidence | file removal, run file removal | refusals | spec "What a finding's files are" |
| I-5 | Two findings never fail one issue over each other | two returns to one issue at once | `?` (only the finding's row is locked) | test plan §3 Deferred |

### Known interactions · KB candidates

None in the KB. Candidates for `business-analyst`: X-2, X-4, X-9, I-1, I-4.

## Open questions & flags

Test plan §12 OQ1–OQ11 stand; not repeated. New here:

- ❓ **Q-1** The prompt's wording is not specified. Cases assert the substrings the spec and the contract's
  `getPackPrompt` description use (W-P).
- ❓ **Q-2** "Filled from the test and what was seen" (S5/J4) does not say which field takes what.
  `#assumption`: `actual` = what was seen, `title` = the test's title; environment and build = the run's.
- ❓ **Q-3** ⚠️ `FindingMissing` in the contract lists `EXPECTED, DECIDED_BY` second and third; plan §2
  "Complete" orders them last. Cases assert the plan's order.
- ❓ **Q-4** The separators of the composed text, the ruling comment, the returned verdict's note and the
  `EXISTING` comment are given only in outline. `#assumption`: the plan §2 block's blank lines; one file per
  line, oldest upload first; no other separator is asserted.
- ❓ **Q-5** 🚩 TP-038 asks that empty sections be left out, but `logFinding` refuses every report with an empty
  section (`finding-incomplete`). Only the composer's unit test (TP-076) can reach it.
- ❓ **Q-6** The title match takes every word of three letters or more, "the" included, so unrelated titles can
  match. Designed as written (plan §2 "Similar").
- ❓ **Q-7** The order among several `TITLE` matches is `ts_rank`'s; no literal order is asserted among them.
- ❓ **Q-8** `?` I-5: two findings returned to one issue at once. Deferred by the test plan; no case.
- ❓ **Q-9** The CLI's flags and the MCP argument names for `finding-save` are not specified; package cases assert
  the HTTP requests.
