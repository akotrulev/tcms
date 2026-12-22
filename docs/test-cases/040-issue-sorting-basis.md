# Test basis — Issue sorting (040)

From `docs/specs/2026-12-20-issue-sorting-design.md` (sha256 1b27b9ccbb71), plan `docs/plans/040-issue-sorting.md` §2 and
`docs/test-plans/040-issue-sorting.md` v1. Input shape: feature spec with test plan. Depth: full.
Risk: **H** = money, data, auth or isolation, or an irreversible rewrite; new rule. Suite: `040-issue-sorting.md`.

## Journeys and actors

| Id | Actor | Goal | Lines | Risk |
|---|---|---|---|---|
| J1 | Member | check and correct how an issue was sorted | AC5–AC7 | H |
| J2 | Manager | decide proposed areas, keep the lists | AC11–AC13 | H |
| J3 | Member | queue unsorted issues and run sorting on own key | AC3, AC16 | H |

Also: an assistant (MCP, CLI), a server agent, a CI token. No calculations beyond counts and limits.
Shared preconditions: the suite's Setup. Postconditions: each case's expected result.

## Conditions

| Id | Condition | Source | Risk |
|---|---|---|---|
| BR-1…BR-4 | area, audience, stack, summary write rules | spec "What sorting may write"; AC8, AC9 | H |
| BR-5 | confirmed empty stays empty; a token's clear does not confirm | "By hand"; AC8 | H |
| BR-6 | frozen or deleted issues never change or wait | AC10; endpoint `take` | H |
| BR-7, BR-8 | proposals; accept, dismiss, roles | AC11, AC12 | H |
| BR-9, BR-10 | lists, retirement, seed; one area and audience per issue | AC13, AC15 | M |
| BR-11 | Feature becomes Area; data kept and flat | AC14 | H |
| BR-12 | what "sort unsorted" queues | AC16 | M |
| BR-13 | batch 20; three attempts | AC17; error table | M |
| BR-14, BR-15 | session confirms, token suggests; confirm | AC6, AC7 | H |
| BR-16, BR-17 | triggers; change during a run | AC2, AC18 | M |
| BR-18 | isolation, one tool, hostile text | AC20 | H |
| V-1 | `areaId`, `audienceId` live value of the matching list | "Validation & error contract" | H |
| V-2 | summary one line, ≤ 200 | same | M |
| V-3 | `apply` 1–20 results, summary ≤ 200, else nothing applied | error table | M |
| V-4 | 80% area and audience on 30 issues | AC21 | M |

## States and events

Value: Empty · Suggested · Confirmed (spec state diagram; no Confirmed → Suggested by sorting).
Waiting: `sort_requested_at` set and attempts < 3; ends on an answer with the same or no revision,
freeze, nothing fillable or three takes. Events `tracker.issue_sort_requested`, `assist.issues_sorted`.

## Data dictionary

`summary` ≤ 200, one line · `proposedArea` ≤ 100 · batch `limit` 1–20 · description cut 4,000 ·
proposal `issueKeys` first 20.

## §8 Connections (from docs and the test plan; no `docs/business-model/` area covers this — thin)

| Id | Connection | Source | Risk |
|---|---|---|---|
| X-1 | F5 merge queues a sort; `NEEDS_STACK` wait unaffected | spec "What sorting may write"; AC2 | H |
| X-2 | releases (036) freeze sorting | AC10 | H |
| X-3 | other projects and companies | AC20 | H |
| X-4 | plan 039 jobs: dedupe, retries, payer, tool list | "Data flow", error table | M |
| X-5 | case classification, filters, dashboard, `execution_fact.area_ids`, reports | AC14 | H |
| X-6 | import (no queueing; picked up by AC16) | "Defaults taken" | M |
| X-7 | list retirement read by issues and cases | error table | M |
| X-8 | audit history | AC19 | M |
| X-9 | company export, EF model | "Data model" | M |

## Open questions

Q-1…Q-10, at the end of the suite.
