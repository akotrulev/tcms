# Test basis — Stacks, each with one open release (036)

**Requirement version:** spec `docs/specs/2026-12-20-stacks-and-open-releases-design.md` (2026-12-20); plan `docs/plans/036-stacks-and-open-releases.md` D1–D17; test plan `docs/test-plans/036-stacks-and-open-releases.md` plan version 1; contract as C1 and B1 left it (commit `ae7be6dd`). Suite: `docs/test-cases/036-stacks-and-open-releases.md`.
**Input shape:** a feature spec with its test plan. Written before the behaviour: nine operations answer `501`. Nothing here is `#observed` except where a `file:line` is cited by the test plan.

## 1. Journeys (spec `## Experience`)

| ID | Goal | Actor | Cases |
|---|---|---|---|
| J1 | Set up stacks, order them, see their open releases | Manager | 001 (023) |
| J2 | Tag, plan, move in; release and burn-up show it | Member | 002, 003, 007 |
| J3 | Keep the open release's version and date right | Member | 004 |
| J4 | Retire a stack | Manager | 005, 006 |
| J-5 | Post results and move an issue in from CI | CI credential | 008 |
| J-6 | Do the same from an assistant and the CLI | Assistant, Manager | 009 |
| J-7 | Bring Jira history in | Manager | 010 |

## 2. Rules and calculations (plan §2, spec `## Components`)

| ID | Rule | Risk | AC |
|---|---|---|---|
| BR-1 | Stack name 1–40 chars, unique per project in any case; Manager only | P1 | AC2, AC3 |
| BR-2 | Add makes the stack and its open release in one transaction; first version default `1.0.0` | P1 | AC1 |
| BR-3 | New project: Main with `1.0.0` | P1 | AC4 |
| BR-4 | Each active stack has exactly one open release, an archived one none (index holds "at most one", service "at least one") | P1 | AC5 |
| BR-5 | Archive refused while open release holds any issue (targeting counts) or a release is Cut; deletes the empty open release | P1 | AC14 |
| BR-6 | Unarchive opens `NextVersion(last)` | P1 | AC15, AC12 |
| BR-7 | Delete refused once any issue (deleted too) or release (cut, closed) has the stack | P1 | AC16 |
| BR-8 | Issue rules D-1 (epic, archived, needs stack, only open release, frozen, stack change moves release, clear clears) | P1 | AC6–AC10 |
| BR-9 | Include sets `release_included_at` (targeting first if none); exclude clears it | P1 | AC9 |
| BR-10 | Version unique per stack in any case; edit version and date only while Open | P1 | AC11 |
| BR-11 | `NextVersion` table | P1 | AC12 |
| C-1 | Counted set: non-epic issues with `release_id` = release and parent not in same release; scope = targeting + in, done = in | P1 | AC18 |
| BR-12 | Results: (stack, version) exact, stack name any case; version alone only when exactly one stack has it; `resultsWithoutStack` | P1 | AC19 |
| BR-13 | Roadmap lanes by active stack; epics by descendants; Cut at `cut_at`, Closed at `closed_at`; undated open listed without date | P1 | AC20 |
| BR-14 | Overview line per active stack | P2 | AC21 |
| BR-15 | Repository stack hint, Manager only | P2 | AC22 |
| BR-16 | Import: released versions → Closed releases in archived "Imported"; unreleased → nothing, reported | P1 | AC25 |

## 3. States

Stack: active ⇄ archived (archive, unarchive), deleted from active or archived while it never had history. Release: Open → Cut / Closed (made past the API in F3; frozen). Issue: no stack → stack, no release → targeting ⇄ in (D-1 states E, N, A0, A1, A2, X, C, K).

## 4. Data dictionary

Stack name 1–40 chars (case-insensitive unique, trimmed first `#assumption` OQ6); first version text (default `1.0.0`; limits unstated, Q-8); release version text unique per stack; target date date or null; position integer from 0; `releaseState` `TARGETING | IN | null`; `releaseStack` text on a run.

## 5. §8 Connections

| ID | Connection | Source | Rank |
|---|---|---|---|
| X-1 | V20 deletes releases that issues, runs and `issue_fact` point at | spec `## Data model`, plan D5, D14 | P1 |
| X-2 | `issue_fact` projection fills burn-up and readiness after `IssuesChanged` | spec Data flow 2–3 | P1 |
| X-3 | Results text ↔ release by (stack, version); a rename breaks it | spec Components, Engineering calls | P1 |
| X-4 | Repository `stack_id` ON DELETE SET NULL; stack delete and archive | spec Data model | P2 |
| X-5 | Imports ↔ releases and the Imported stack | spec Components | P1 |
| X-6 | Audit row and `StackChanged` per change | spec Components | P2 |
| X-7 | RLS and the two-gate rule for stacks, releases, issues | spec AC24 | P1 |
| X-8 | Concurrency: parallel adds, unarchives, archive against target | spec Error handling | P1 |
| X-9 | Calendar day of `cut_at` / `closed_at` (UTC, OQ10) | spec Components | P3 |

No `docs/business-model/` area covers tracker issues or releases, so the rows are from the spec and the test plan; KB candidates: the release lifecycle (Open, Cut, Closed), the stack's invariant "exactly one open release", and the counted set.

## 6. Open questions

`Q-1`–`Q-9` are listed at the end of the suite; `OQ1`–`OQ18` in the test plan §12.
