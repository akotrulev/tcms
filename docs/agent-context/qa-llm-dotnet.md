# qa-llm-dotnet orientation

Baseline: 3eb6f533 plus plan 040 E1 (uncommitted), 2026-12-22.

- One eval suite: `backend/evals/sorting/`, spine promptfoo 0.128.0 (pinned in its own `package.json`; Node ^22.22.2). No
  .NET test invokes it; run by hand (plan 040 D4).
- Under test: `backend/src/Tcms.Assist/Jobs/SortIssues.md` on `claude-sonnet-5-5` (no temperature). No LLM judge.
- Dataset: `cases.json`, 30 synthetic issues. Gate: `gate.cjs`, area and audience each >= 80%; stack and summary reported.
- Injection cases: issue description and pull request title (counted in the rates, no separate gate).
- Smoke: `npx promptfoo validate && npx promptfoo eval --providers echo` must exit 100.
- Last known-good pass rate against the real model: none, never run.
