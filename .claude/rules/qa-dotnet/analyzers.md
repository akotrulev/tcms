---
paths:
  - "**/.editorconfig"
  - "**/BannedSymbols*.txt"
  - "**/Directory.Build.props"
---

<!-- qa-dotnet rules v1 (2026-12-26): analyzers. Ids checked on 2026-12-26 (SDK 10.0, StyleCop.Analyzers 1.3, Threading.Analyzers 18, BannedApiAnalyzers 5, NUnit.Analyzers 4). Installed by /qa-dotnet:rules; edit the paths above to fit this project. -->

# Test-suite analyzer standards

Severity tags as in `automation.md`. This file owns the suite projects only; the application's analyzers belong to its own rules.

- Every row below is on, at `error`, in each suite project. *minor*
- No row is turned off to pass a gate (`engineering:quality-constraints`). *major*
- A suppression is one `[SuppressMessage]` on one member, with its reason in `Justification`. *minor*
- `StyleCop.Analyzers` is pinned to stable 1.3, never 1.1.118 (cannot read C# 8 and later) or a beta. *minor*
- The suite has its own `.editorconfig` and `Directory.Build.props` in the folder above its projects, so no row reaches the application. *minor*
- Off in StyleCop, each with its reason in `.editorconfig`: documentation rules and file headers (the comment rule), `SA1101` (`this.`), `SA1309` (`_field` is the house style). Nothing else goes off without one. *minor*

The packages, the `.editorconfig`, `BannedSymbols.txt` and the known traps are in `api-project-setup`, `references/analyzers.md`.

## Enforced by the build

| Rule (home: `automation.md`) | Id or setting |
|---|---|
| Waits, NUnit constraints only, no `[Order]`, no `[Retry]`, no `Newtonsoft.Json` | `RS0030` with `BannedSymbols.txt` |
| No `.Result`, `.Wait()`, `GetResult()` | `VSTHRD002`; in an async method, `VSTHRD103` |
| No `async void` | `VSTHRD100`; on a test, `NUnit1012` |
| Every task awaited | `CS4014`; in a sync method, `VSTHRD110` |
| A `catch` names one type | `CA1031` |
| Explicit types, no `var` | `IDE0008`, `csharp_style_var_*` = `false:error`, `EnforceCodeStyleInBuild` (without it the build is silent) |
| Layout and one type per file | StyleCop `SA*` with `TreatWarningsAsErrors` |
| Nullable enabled | `<Nullable>enable</Nullable>` |
