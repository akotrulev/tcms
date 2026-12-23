# Test Basis — What happened and what needs you (049)

**Sources**: `docs/specs/2026-12-20-what-happened-design.md` (the spec, sha256 50ffe750fbf7); plan
`docs/plans/049-what-happened-and-what-needs-you.md` §2, D6–D17; test plan `docs/test-plans/049-what-happened.md` v1;
`docs/specs/openapi.yaml` as C1 left it (the five operations); code at `b6f61062`, cited `#observed`.
**Scope**: AC1–AC26, J1–J3, the eighteen kinds. Out: spec `## Goal` "Out"; test plan §3.
**Analyzed**: 2026-12-23
**Status**: draft — the open questions below are for the spec and plan owners

## 1. Summary

Opening the product shows Home: what waits on the reader, what is in progress, what was finished and by whom, one
AI-written digest per project and the share of issue changes AI made. All but the digest is computed on read.

## 2. Actors & roles

| Actor | Here |
|---|---|
| Member, Manager | reads Home for projects they can open; a Manager also owns proposed areas, key and budget waits, the digest switch |
| A person's token, an outside assistant (Agent role) | reads what its person reads; never writes a digest or requests one |
| In-app assistant, server agent | writes a digest; its changes count as AI |
| CI, a pull request | their changes count as automatic |

## 3. Business logic & rules

| # | Rule | Source | Risk |
|---|---|---|---|
| BR-1 | An item is listed only when it is yours or open to anyone; what waits on a named other person is not listed | spec `## What waits on whom`; AC2 | P1 |
| BR-2 | Each of the eighteen kinds has the owner and fallback of the spec's table; one item per subject as plan §2 "One item" | spec table; plan §2 | P1 |
| BR-3 | `KEY_REFUSED` and `BUDGET_SPENT` are the Managers' and open to everyone else | plan §2 | P1 |
| BR-4 | Items are listed oldest first by the moment the cause began; at most 200, with the total | spec; plan §2 | P2 |
| BR-5 | An item leaves when its cause is resolved; nothing is dismissed | AC12 | P1 |
| BR-6 | Every read covers only projects the caller holds `project:read` on that are not archived; another `projectId` is `404` | plan §2; AC13 | P1 |
| BR-7 | In progress is now; Done is the period: issues finished (epics left out), releases cut and closed, runbook runs finished, test runs completed, findings logged, AI work by project and kind | spec `## What is in progress and what was done` | P1 |
| BR-8 | Who: server-agent user → `SERVER_AGENT`; purpose `IN_APP_ASSISTANT` or role Agent → `ASSISTANT`; role Automation Service → `CI`; no token and no actor → `PULL_REQUEST`; else `PERSON`; the first that applies | plan §2 "Actor kind" | P1 |
| BR-9 | A finished issue is "with AI" when any change to it, ever, was AI's | spec; AC16 | P1 |
| BR-10 | Settings, people, role and token actions never appear on Home | spec; AC16 | P1 |
| BR-11 | A change is one operation on one issue: distinct (issue, instant, user, token); refused closes and merges left waiting are not counted; a bulk row counts once per issue | spec `## How a change is counted`; plan §2 | P1 |
| BR-12 | A digest is queued daily at the digest hour for a project whose server agent can run, switch on, with an issue or release change in the last 24 hours, not archived, once | spec `## The digest…`; plan B6; test plan OQ9 | P2 |
| BR-13 | Summarise writes on the presser's key; while one is open for the project the same job is returned | spec; AC21 | P2 |
| BR-14 | One digest per project, the newest, plain text ≤ 2 000 characters, "Written by AI" with period and time, hidden after 7 days | spec; AC22 | P1 |
| BR-15 | Only an `IN_APP_ASSISTANT` or `SERVER_AGENT` credential writes a digest | spec; AC23 | P1 |
| BR-16 | The share is per project and summed, never per person | spec; AC18 | P2 |
| BR-17 | The digest's instructions report only the material and follow nothing written inside it | AC26 | P1 |

### Calculations

| # | Figure | Formula | Rounding / order | Worked example | Where it shows | Source |
|---|---|---|---|---|---|---|
| C-1 | AI share | `100 × ai ÷ (ai + people + automatic)` | whole percent, half up; null with no change | 1 of 8 = 12.5 → 13 | Home AI share, `getAiShare`, `tcms_read_home` | plan §2 "Shares" |
| C-2 | Last 30 days | changes since now − 30 × 24 h | exact-instant inclusivity not stated (Q-3) | read 2027-01-20 09:00 → from 2026-12-21 09:00 | same | plan §2 |
| C-3 | Weeks | 12 ISO weeks ending with the current one, Monday 00:00 UTC | oldest first | read 2026-12-23 → 2026-10-05 … 2026-12-21 | weekly bars | plan §2 |
| C-4 | Baseline | changes in [`ai_share_from`, `ai_share_from` + 30 days) | `day` = today − from + 1 while inside | from 2026-12-16: day 30 is 2027-01-14 | "measuring, day n of 30" / "Baseline n%" | plan §2; AC19 |
| C-5 | Done period | `1d` since 00:00 today; `7d`, `30d` since 00:00 six and twenty-nine days ago | UTC | today 2027-01-20 → 01-20, 01-14, 2026-12-22 | Done, AI work | plan §2 |
| C-6 | Totals | sum of the projects' counts, then C-1 | never an average of percents | 1/6/1 + 3/1/0 = 4/7/1 → 33 | totals | contract `AiShare` |

## 4. Validations & restrictions

| # | Field / action | Rule | On violation | Source |
|---|---|---|---|---|
| V-1 | `projectId` | one the caller can read, not archived | `404` | spec `## Error handling` |
| V-2 | `writeDigest` | AI credential and `project:contribute` | `403 ai-credential-required` | spec `## API surface` |
| V-3 | `requestDigest` | a person's session, `project:contribute` | token `403 person-required` | spec |
| V-4 | `requestDigest`, daily queue | AI on for the instance | `409 assist-disabled`; nothing queued; button hidden | spec `## Error handling` |

## 5. Journeys, workflow & states

| # | Actor · goal | Path | Business outcome, where it shows | Source |
|---|---|---|---|---|
| J-1 | anyone · clear what waits | Home → row → the screen that resolves it → Home | the cause is resolved; the row is gone | spec J1 |
| J-2 | anyone · ask what happened | Home → Summarise → key → job → digest | a digest everyone on the project reads | spec J2 |
| J-3 | anyone · look back | Home → period, project filter | Done and AI share for that scope | spec J3 |
| J-4 | anyone · open the product | `/` → Home; Projects one click away | lands on Home | AC1 |
| J-5 | Manager · switch the daily digest off | Server agent settings → next digest hour | no digest queued, no key spent | spec U5; AC24 |
| J-6 | anyone · read today's digest | a day's work → 04:00 queue → server agent → Home | yesterday in words, then hidden after 7 days | AC20, AC22 |
| J-7 | a person's assistant or shell · read Home | `tcms home`, `tcms_read_home` | the person's own lists and figures | AC25 |

### States

- **Item**: listed ↔ gone, driven wholly by its cause (§8 T-1…T-10).
- **Digest**: none → shown (≤ 7 days) → hidden; a new write replaces it in any state.
- **Digest job**: queued or waiting → running → done | failed (the old digest stays).
- **Baseline**: measuring (day 1–30) → measured (with a figure | with none).

## 6. Data dictionary

| Field | Type | Required | Range / format | On violation | Notes |
|---|---|---|---|---|---|
| `projectId` | uuid | no | a readable project | `400` not a UUID; `404` | all three reads |
| `since` | enum | no | `1d`, `7d`, `30d` | `400` | default `7d`; activity and request |
| `body` | string | yes | 1–2 000 after trim | `400` | plain text |
| `periodFrom`, `periodTo` | date-time | yes | from < to ≤ now | `400` | `writeDigest` |
| `dailyDigest` | boolean | no | absent keeps | — | served `true` by default |

## 7. Implementation notes (observable only)

- Three reads, three regions; each loads and fails alone (spec `## Engineering calls`).
- The reads carry at most 200 items, 100 issues in progress, 200 done items, each with its total (plan §2).
- The daily queue is a background job; its hour is `Tcms:Assist:DigestHourUtc`, default 4 (plan D17).
- A pull request's link rows target the pull request, not the issue (`backend/src/Tcms.Tracker/PullRequests/PullRequestHandler.cs`, `RecordLink`), so they are no change `#observed`.
- A personal API token may carry the Agent role (an assistant, counted AI) or another role (counted as a person) `#observed backend/src/Tcms.Identity/Persistence/ApiToken.Behaviour.cs`.

## 8. Connections

**Built from:** docs (the spec, plan §2) and code at `b6f61062`. Ids `T`, `R`, `S`, `I` are local to this basis.

### Triggers and chains

| Id | Trigger | Reaction (owner) → effect on Home | Mode | On failure | Source |
|---|---|---|---|---|---|
| T-1 | verdict recorded or cleared (test and close) | failed, re-test, run check, close blocked appear or leave | on read | — | spec table |
| T-2 | release cut, step recorded, closed | release in progress; area, close and run items; finding items stay after close | on read | — | spec table |
| T-3 | run started, finished, assumption confirmed | runs; run check, assumption | on read | — | spec table |
| T-4 | finding recorded, logged, closed, ruled | finding items; Done "finding logged" | on read | — | spec table |
| T-5 | issue blocked, assigned, moved, deleted; merge left waiting | issue items; in progress; Done | on read | — | spec table |
| T-6 | proposal or suggestion filed, decided; area proposed; review asked | the proposal, case, area, review items | on read | — | spec table |
| T-7 | AI job queued, waits, fails, finishes | AI waiting, failed; counts; AI work done | on read | — | spec table |
| T-8 | digest hour (schedule) | R-1: job → claim → `tcms_read_home` → `tcms_write_digest` → digest | after commit | job `FAILED` on AI work; old digest stays | spec `## Data flow` |
| T-9 | Summarise pressed | R-2: job on the presser's key → the same write | after commit | waits on AI work; `FAILED` | spec |
| T-10 | project archived or grant removed | everything of it leaves all three reads | on read | — | AC13 |

### States this feature relies on (rules written a second time, D6)

| Id | Entity · state | Owner's rule Home must match | Source |
|---|---|---|---|
| S-1 | issue · Failed, Ready to re-test | done status entered after the failing verdict = re-test (`TestStateRules`) | plan D17a |
| S-2 | run outcome · waiting | a later verdict or newer run ends it; a failure only by a newer failure (`RunRecordingRules.IsResolved`) | test plan §8 |
| S-3 | AI job · waiting reason | the first of `NEEDS_A_PERSON`, `NO_SERVER_AGENT`, `SERVER_AGENT_OFF`, `KEY_REFUSED`, `BUDGET_SPENT` | contract `AiJobWaitingReason` |
| S-4 | release · cannot close | smoke test not passed, or a must-test issue not passed | spec table |
| S-5 | open finding | listed on its release until logged or closed | spec table |

### Shared data

| Id | Field / entity | Writers | Home reads it for | Source |
|---|---|---|---|---|
| S-6 | `audit_event` | every module | done actor, share, daily qualification | spec `## Data model` |
| S-7 | `project_digest` | `writeDigest` (server agent, in-app assistant) | digests | spec |
| S-8 | `ai_job` | Assist | waiting, failed, queued, running, done work | spec |

### Invariants

| Id | Statement | Threatened by | Enforced? |
|---|---|---|---|
| I-1 | Nothing of an unreadable, archived or foreign project reaches a reader | all three reads, the digest | BR-6; RLS |
| I-2 | Home agrees with the screen it links to | S-1…S-5 written twice | agreement tests |
| I-3 | No person or outside assistant writes what everyone reads | `writeDigest` | BR-15 |
| I-4 | One digest per project; one daily job per project and day | restart, two hosts, a person's open job | unique key, dedupe |
| I-5 | No figure per person | share, totals | BR-16 |
| I-6 | Text inside an issue is data | digest job | BR-17 |

### KB candidates

`docs/business-model/` holds nothing about Home: T-1…T-10 and I-1…I-6 are all candidates for `business-analyst` once the
feature lands.

## Open questions & flags

| # | Question | Designed on | Who |
|---|---|---|---|
| Q-1 | ⚠️ A pull request's move the workflow refuses is recorded as `issue.move_refused` (`PullRequestHandler.cs` `MoveAsync`) `#observed`. AC17 says a refused move is not counted; the spec's counting section and plan §2 name only `issue.close_refused` and `issue.merge_waiting` | AC17: it is not counted (plan D18) | plan owner |
| Q-2 | The sentence of a row per kind, waiting reason, actor and done kind is not written, nor the `title` of an item that is not about an issue | rows are asserted by subject, key, group and count; never by wording | spec owner |
| Q-3 | Exact-instant edges: a change exactly 30 × 24 h old; a job failed exactly 7 days ago; a digest exactly 7 days old (OQ6) | not asserted; one side each way | spec owner |
| Q-4 | A requested digest's `periodTo` is not stated | #assumption: the moment of the request | spec owner |
| Q-5 | What the AI share region says for a measured project with no change in its first 30 days | no percent and no `0%` | spec owner |
| — | Test plan §12 OQ1–OQ12 | as planned there | see §12 |
