# Test Basis — Test cases mapped to issues by area (047)

**Sources**: `docs/specs/2026-12-20-test-cases-by-area-design.md` (spec, sha256 `5569cf92f67e`);
`docs/plans/047-test-cases-by-area.md` §2, D1–D14; `docs/test-plans/047-test-cases-by-area.md` v1 (sha256 `0f44d346ff68`);
`docs/specs/openapi.yaml` (C1's operations and schemas, uncommitted when read); `#observed` code:
`backend/src/Tcms.Execution/Runs/RunCreateService.cs:252` (the approval refusal), `frontend/src/features/releases/VerdictDrawer.tsx:185`.
**Scope**: the spec's "In". Out: authoring cases by hand, a run for a whole release, runbook tests, performance, telemetry.
**Analyzed**: 2026-12-23 · **Status**: draft — Q-1…Q-12 of the suite wait for the spec owner.

## 1. Summary

For an issue, existing cases of its area are suggested and a new one is proposed where none covers it; a person
accepts, edits or rejects; in a cut release the linked cases' results stand beside the verdict, can fill it and can
be run. The rules, tables, error codes and journeys are the spec's `## Architecture`, `## Error handling`,
`## API surface`, `## Data model`, `## Experience` and plan §2; the suite's Worked examples W-1…W-9 restate the
tables as literals.

## 2. Actors

| Actor | Can here |
|---|---|
| Member, Manager, Company Admin (session) | read; file, accept, reject, link, request suggestions; run cases; record verdicts |
| A person's assistant, the suggestion job | read, file suggestions and proposals, read material; never accept, reject or request |
| CI credential | file suggestions, post results; `403` on the material; `person-required` on decisions |
| No grant · another company | `404` |

## 3. Journeys

| # | Actor · goal | Outcome, and where it shows | Source |
|---|---|---|---|
| J1 | Member · get and review cases for an issue | accepted cases in the issue's linked table | spec J1 |
| J2 | Tester · record a verdict from results | verdict on the release row; FAIL moves the issue to Working | spec J2, Data flow 5 |
| J3 | Tester · run the linked cases from the release | a run; the row counts its results | spec J3 |
| J4 | Member · cases for a whole part | rows read "n to review" | spec J4 |
| J5 | Team with AI off · the same without suggestions | link, run, fill | AC3 |
| J6 | Team with no linked case · test and close as before | release closes unchanged | AC13 |
| J7 | Anybody · read a closed release | chips, cases, results; no action | AC14 |

## 4. States

- **Suggestion**: `PENDING → ACCEPTED | REJECTED`; same decision again `200`, the other `409 already-decided`.
- **Proposal**: as today (`PENDING`, accepted, rejected); at most 10 waiting per issue.
- **Job**: one open `case.suggest` per issue.
- **Release**: results are read on `CUT` and `CLOSED`; suggest, run and fill are offered on `CUT` only.
- **Outcome of a linked case**: `PASSED`, `FAILED`, `BLOCKED_OR_SKIPPED`, `NOT_RUN`, `STALE` (plan §2).

## 5. Data dictionary

| Field | Rule | On violation |
|---|---|---|
| `suggestions` | 1–20 items | `400` |
| suggestion `reason` | trimmed, 1–500 | `400` |
| proposal `reason` | trimmed, 1–500, optional | `400` |
| proposal `issueKey` | a live issue of the project, optional | `400` on `issueKey` |
| proposal title | unique per issue among waiting and rejected, trimmed, case ignored | `409 already-proposed` |

## 8. Connections

**Built from:** docs only (thin) — `docs/business-model/` has no area for releases or tracker issues; rows cite the
spec, plan §2 and D6, D14. The X and I ids are local to this basis.

| Id | Trigger or shared data | Reaction, readers, writers | Source |
|---|---|---|---|
| X-1 | suggestion request | job → suggestions, proposals; what it filed stays on failure | spec Data flow, Error handling |
| X-2 | proposal accepted | case created; linked by the web app at once and by the event handler | spec Engineering calls; D6 |
| X-3 | accepted event | the existing Documentation consumer still links `verifies` | TP-066 |
| X-4 | run or CI result | read by the release, not the reporting projection | spec Engineering calls |
| X-5 | verdict recorded or cleared | moves the issue; must not move the cut-off | spec "Which result counts"; D14 |
| X-6 | issue done again | earlier results `STALE` | spec Data flow 5 |
| X-7 | case deleted or linked by hand | suggestion not listed; counting unsaid (Q-2) | spec Error handling |
| X-8 | waiting proposals | counted in `toReview` | spec Shared schemas |
| X-9 | release close and carry-over | links stay; the next version has no result | AC9 |
| X-10 | case classification and change time | candidate list and its order | spec "What is suggested" |
| X-11 | AI switched off | request refused, controls hidden | spec Error handling |
| X-12 | reporting projection lag | not read | spec Engineering calls |
| X-13 | a second stack takes the version | results naming no stack stop counting | spec "Which result counts" |

| INV | Statement | Threatened by | Enforced |
|---|---|---|---|
| I-1 | nothing links, rejects or records a verdict without a person | tools, job, drawer | token refusal |
| I-2 | one suggestion per (issue, case), a case linked once | two writers | unique index (spec Tables) |
| I-3 | at most 20 waiting suggestions and 10 proposals | bulk and concurrent writes | `?` check then write (Q-5) |
| I-4 | isolation by company and project | every operation | RLS, grants |
| I-5 | a job changes only suggestions and proposals | planted text | tool list only (Q-6) |
| I-6 | only a result of the version, stack and after the last done counts | new runs, other stacks | rules of plan §2 |

## Open questions & flags

Q-1…Q-12 in the suite's "Assumptions and questions" table, not repeated here.
