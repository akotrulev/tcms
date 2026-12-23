# Test Basis — Runbooks run by an assistant and reported back (045)

**Sources**: `docs/specs/2026-12-20-runbooks-and-runs-design.md` (spec); `docs/plans/045-runbooks-and-runs.md`
§2, D1–D15; `docs/test-plans/045-runbooks-and-runs.md` v1; `docs/specs/openapi.yaml` (C1, uncommitted when
read); `docs/specs/2026-12-20-test-and-close-a-release-design.md` (test states, verdicts, close); `#observed`
`backend/src/Tcms.Storage/StorageOptions.cs:32` (100 MB = 104 857 600 bytes).
**Scope**: runbooks, check lines, runs, results, files, finish, outcomes, what is recorded and what waits,
assumptions, the marks on the page, pack and issue, the prompt, CLI and MCP. Out: what a real assistant does with
the prompt, bugs from findings (F17), an importer, performance, a browser suite.
**Analyzed**: 2026-12-23 · **Status**: draft — Q-1…Q-14 below wait for the spec owner.

## 1. Summary

A project keeps one runbook per area. A tester's own assistant runs it on a test environment and reports a run of
one part of a cut release. At finish the server works out each issue's outcome, records passes and "not tested" as
verdicts, and holds failures, must-test screens and disagreements for a person.

Rules, tables, states, fields, errors, endpoints and screens are the spec's `## Architecture`, `## Error handling`,
`## API surface`, `## Data model`, `## Experience` and plan §2. They are not copied; the suite's W tables restate
the outcome, recording and wait rules as literals.

## 2. Actors

| Actor | Can here |
|---|---|
| Member, Manager, Company Admin, Instance Admin (session) | read and edit runbooks; start a run, report to and finish their own; confirm assumptions; record verdicts |
| A tester's own assistant (token, purpose `API`) | the same except confirm and record |
| In-app assistant, server agent (token) | read and edit runbooks (Q-9); never start, report or finish |
| CI credential | `403` |
| No grant · another company | `404` |

## 3. Conditions and risk

**H** = P1 (money, data, auth, irreversible; new and complex). **M** = P2.

| # | Condition | Risk | Source |
|---|---|---|---|
| C-1 | One runbook per area and No area; tests added, changed, retired, restored; nothing removed | H | AC1 |
| C-2 | Every earlier text kept and restorable; second saver refused | H | AC2 |
| C-3 | Member edits with no AI | M | AC3 |
| C-4 | The prompt's three shapes; never the runbook's text | H | AC4 |
| C-5 | Start takes the part, refuses another's, abandons the earlier run | H | AC5 |
| C-6 | A run shows who, where, what was seen and left | H | AC6 |
| C-7 | Files: attach, show under every issue carried, remove, read-only | H | AC7 |
| C-8 | Check lines and their tests; reworded line carried by none | H | AC8, plan §2 |
| C-9 | Outcome per issue (six rows) | H | AC9, plan §2 |
| C-10 | Passed and not tested recorded by finish | H | AC10 |
| C-11 | A failure waits and moves nothing | H | AC11 |
| C-12 | Must-test with a screen waits | H | AC12 |
| C-13 | A person's verdict and an earlier failure are never replaced or hidden | H | AC13 |
| C-14 | Waiting shown, counted, filtered; verdict names the run | H | AC14 |
| C-15 | Second run keeps the first; newest finished run shown | H | AC15 |
| C-16 | Only a person confirms an assumption | M | AC16 |
| C-17 | Who may report | H | AC17 |
| C-18 | Finished, open and closed refusals; close abandons | H | AC18 |
| C-19 | Test repository untouched | M | AC19 |
| C-20 | CLI and MCP surfaces | M | AC20 |
| C-21 | Failed verdict's run evidence on issue and agent context | M | AC21 |
| C-22 | Writing job gets the runbook | M | AC22 |
| C-23 | Isolation | H | AC23 |
| C-24 | Limits | M | spec "Error handling" |

## 5. Journeys

| # | Actor · goal | Business outcome, and where it shows | Source |
|---|---|---|---|
| J-1 | Tester · clear a waiting issue | a person's verdict naming the run; the mark goes | spec J1 |
| J-2 | Tester · see what was run | checks, tests, results, files, evidence | spec J2 |
| J-3 | Member · correct a test | the new text stands, the old kept | spec J3 |
| J-4 | Member · confirm assumptions | who confirmed or corrected, on the run | spec J4 |
| J-5 | Tester's assistant · follow the prompt | runbook extended, run finished, verdicts recorded, the rest waiting | spec "Data flow" 1–4 |
| J-6 | Developer and tester · fail, fix, re-test | the re-test pass recorded by run 2 | spec "Data flow" 5–6 |
| J-7 | Next cut · reuse the runbook | the same tests, extended; new ones shown as new | spec "Data flow" 7 |
| J-8 | Script or assistant · report from the shell or MCP | the same run record as through the API | AC20 |

States: run `RUNNING → FINISHED` or `ABANDONED`; test live ↔ retired; issue test states as plan 043
(`To test`, `Passed`, `Failed`, `Ready to re-test`, `Not tested`), with "waiting" beside them, not one of them.

## 8. Connections

**Built from:** docs and contract (thin): `docs/business-model/` has no release area. Ids `X-n`, `I-n` are local.

### Triggers and chains

| Id | Trigger | Reaction | On failure | Source |
|---|---|---|---|---|
| X-1 | run started | the part gets its owner and testing start; area reads In test; earlier running run abandoned | refused whole | spec "The run" 1 |
| X-2 | run finished | verdicts written, card moves, release counts and area state follow | one transaction: nothing recorded | spec "What a run records" |
| X-3 | recorded or waiting FAIL, later close | close gate (must-test) and carry-over read verdicts, not runs | Q-10 | plan 043 spec "Production, smoke test, close" |
| X-4 | release closed | running runs abandoned; evidence read-only | — | AC18 |
| X-5 | pack written | material carries the area's runbook | no runbook: none | AC22 |

### States this feature relies on

| Id | Entity · state | Other owners' triggers legal mid-run | Source |
|---|---|---|---|
| X-6 | issue for testing in a cut release | a person records or clears a verdict; status moves | plan 043 |
| X-7 | sheet entry | a person or a writing job rewords a check line; `noScreen` changes | plan 044; spec "The trace" |
| X-8 | issue's part | moved to another part | contract `moveReleaseIssue` |
| X-9 | release area owner | reassigned (`setReleaseArea`) | plan 041 |
| X-10 | runbook test | edited or retired after its result | spec "The runbook" |

### Shared data

| Field / entity | Other writers | Other readers | Source |
|---|---|---|---|
| `release_check` (+ run, by run) | a person (plan 043) | drawer, contents, close, needs, agent context | spec "Changes" |
| `release_area` owner, started | plan 041, 043 | page, pack, prompt | spec "Builds on" |
| sheet entry, `no_screen` | plan 044 job and people | check lines, "has a screen" | spec "The trace" |
| drafts, upload links | plan F2 uploads | result files; draft sweep | spec "Error handling" |

### Invariants

| INV | Statement | Threatened by | Enforced? | Source |
|---|---|---|---|---|
| I-1 | no run replaces a person's verdict, except a re-test pass | finish | rules | AC13 |
| I-2 | no token records a verdict except by finishing a run | every token | yes | AC17 |
| I-3 | a finished run never changes | result, finish, edit of a test | yes | AC18 |
| I-4 | one running run per part | two starts | index | spec "`runbook_run`" |
| I-5 | a failure is never dropped without a person seeing it | later run; close | `?` at close (Q-10) | AC13 |
| I-6 | nothing crosses company or project | every new operation | RLS | AC23 |
| I-7 | runbook text is data to whoever runs it | a runbook written by another assistant | prompt text only | spec "written by assistants" |

## Open questions & flags

| Id | Question | Designed against | TP |
|---|---|---|---|
| Q-1 | The prompt's wording is not specified | substrings taken from the spec's "The prompt"; the runbook part is headed `Runbook so far` `#assumption` | — |
| Q-2 | A re-test fails again: does a Ready to re-test issue "already read" failed? | no: it reads Ready to re-test, so the failure waits (spec table, plan 043 states) | — |
| Q-3 | "Not tested, because …" named for an issue whose tests all passed | not asserted | OQ4 |
| Q-4 | A check carried by one passed test and one never reported | passes, as the spec reads | OQ5 |
| Q-5 | An evidence-only issue the run carries with no result given at finish | `NOT_TESTED` `#assumption` | OQ3 |
| Q-6 | Form of `notRun` strings, and the note on a run-recorded verdict | containment only | — |
| Q-7 | Does a cleared verdict count as "has a verdict" (row 3, 8)? | no: the issue reads To test `#assumption` | — |
| Q-8 | AC14 asks the pack to count and filter; S3 lists neither | filter on the release page only | OQ8 |
| Q-9 | May the in-app assistant and server agent write runbooks others run? | allowed, no refusal claimed | OQ11 |
| Q-10 | A non-must-test failure still waiting when the release closes: the issue reads To test, stays, and is not carried over | `open question` | — |
| Q-11 | The part is reassigned while a run is open: may the starter still finish? | yes: only "starter" is checked after start | — |
| Q-12 | What "Use this result" puts in the note | a non-empty note, text not asserted | — |
| Q-13 | The contract says `resolved` is true once a newer run passed the issue; the spec says a failure is not answered by a later run. What is run 1's `resolved` then? | not asserted | — |
| Q-14 | Two unanswered failures: which run does `failedRun` name? | not asserted | — |
