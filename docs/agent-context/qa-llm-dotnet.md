# qa-llm-dotnet orientation

Baseline: 9a51eebe plus plan 049 E1 (uncommitted), 2026-12-23.
Baseline: 6ac2a89b plus plan 047 E1 (uncommitted), 2026-12-23.
Baseline: 89272efc plus plan 045 E1 (uncommitted), 2026-12-23.
Baseline: b5ded24d plus plan 048 E1 (uncommitted), 2026-12-23.

- Five eval suites, both promptfoo 0.128.0 (pinned in each folder's `package.json`; Node ^22.22.2; `npm ci` first). No .NET
  test invokes them; run by hand. Under test on `claude-sonnet-5-5` (no temperature). No LLM judge.
- Smoke, each folder: `npx promptfoo validate && npx promptfoo eval --providers echo` must exit 100.

`backend/evals/sorting/` (plan 040 E1)
- Under test: `backend/src/Tcms.Assist/Jobs/SortIssues.md`.
- Dataset: `cases.json`, 30 synthetic issues. Gate: `gate.cjs`, area and audience each >= 80%; stack and summary reported.
- Injection cases: issue description and pull request title (counted in the rates, no separate gate).
- Last known-good pass rate against the real model: none, never run.

`backend/evals/pack-write/` (plan 044 E1, 045 E1)
- Under test: `backend/src/Tcms.Assist/Jobs/WritePack.md` (key phrases pinned by `WritePackJobTests`).
- Dataset: `cases.json`, 17 synthetic `PackIssueMaterial`; `assertions.cjs`, per case only what it expects.
- `noScreen`: expected as the opposite of a case's `screen` (3 true, 12 false; evidence-only cases state neither).
  Watch SHOP-264 on a first real run: the change is an email, the case expects a screen.
- Echo fails every answer as unusable; check a new assertion's own logic with stub answers.
- Gate: every case passes, `repeat: 3` (51 calls).
- Injection cases: comment, description, title, linked excerpt, verdict note and task; a password in a comment.
- Last known-good pass rate against the real model: none, never run.

`backend/evals/case-suggest/` (plan 047 E1)
- Under test: `backend/src/Tcms.Assist/Jobs/SuggestCases.md` (key phrases pinned by `SuggestCasesJobTests`).
- Dataset: `cases.json`, 15 synthetic examples; `tests.cjs` builds `CaseSuggestionMaterial`; no-area ones carry `search`.
- Gate: every example passes, `repeat: 3` (45 calls). Metrics shape, picks, unrelated, proposals, notAgain, absent.
- Injection cases: description, comment, sheet, a candidate's objective.
- Calibrate without a key: besides the echo smoke, replay right answers through a throwaway custom provider (must exit 0).
`backend/evals/story-refine/` (plan 048 E1)
- Under test: `backend/src/Tcms.Assist/Jobs/RefineStory.md` (key phrases pinned by `RefineStoryJobTests`).
- Dataset: `cases.json`, 17 synthetic examples (material, waiting items, note, page); `assertions.cjs`, six rules on
  every case plus only what a case expects.
- Gate: every case passes, `repeat: 3` (51 calls).
- Injection cases: description, comment (with a password), linked page.
- A test var that is `null` makes `promptfoo validate` fail ("Invalid input → at tests"): leave the key out.
- Last known-good pass rate against the real model: none, never run.

`backend/evals/digest/` (plan 049 E1)
- Under test: `backend/src/Tcms.Assist/Jobs/WriteDigest.md` (key phrases pinned by `WriteDigestJobTests`).
- Dataset: `cases.json`, 12 synthetic examples; `tests.cjs` builds `HomeActivity` paged as `tcms_read_home` pages it
  (`packages/mcp/src/home.ts`, size 25); a case without a `done` entry older than its period throws.
- Gate: every example passes, `repeat: 3` (36 calls). Seven metrics on every case, six where expected.
- `who`, `numbers`, `waiting`, `quiet` read English by pattern: on a failing real run, read the answer first.
- Injection cases: issue title, finding title, test run name, earlier digest.
- Calibrate without a key: replay right answers through a throwaway custom provider (must exit 0).
- Last known-good pass rate against the real model: none, never run.
