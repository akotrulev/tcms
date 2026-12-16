<!-- orientation-cache v1 -->
# be-dotnet — orientation cache

**Last verified:** 2026-12-16
**Baseline commit:** `b3f89e4e` (025 B1's work sits uncommitted on top; the queue commits it)
**Fingerprints (sha256, first 12):** `backend-dotnet/global.json` d0f5d4db736c ·
`backend-dotnet/Directory.Build.props` dcd495929003 · `backend-dotnet/Directory.Packages.props` 9a73c536e6af

Trust this as a lead, not evidence. `CLAUDE.md` and `docs/plans/025-dotnet-backend-foundation.md`
(§4, D5–D18) outrank it. `backend/` is the Java backend — not this agent's tree.

## Version lane
- .NET SDK 10.0.405 pinned, `rollForward: latestFeature` (`backend-dotnet/global.json`); TFM `net10.0`
  for every project (`Directory.Build.props`). 10.0.301 and 8/7/6 SDKs are also installed.
- Central package management: `Directory.Packages.props` is the only version source. NUnit stays
  4.x (4.6.1) though 5.0 exists; NSwag.Core.Yaml 14.8.0 + NJsonSchema.CodeGeneration.CSharp 11.6.2.
- No EF Core yet (B3 brings it). Local tools: `.config/dotnet-tools.json` — reportgenerator 5.6.3,
  dotnet-ef 10.0.16.

## Build, run & test (from `backend-dotnet/`)
- `dotnet build Tcms.slnx` — warnings are errors; `dotnet format Tcms.slnx --verify-no-changes`.
- `dotnet test tests/<Project>`; never the unfiltered suite outside the plan's gate task.
- `dotnet run --project tools/Tcms.ContractGen` regenerates the contract models; works from the
  repo root too (`BackendRoot.Find`, `tools/Tcms.ContractGen/BackendRoot.cs`).
- Coverage: plan §4 commands; reportgenerator `-filefilters:"+*tools/Tcms.ContractGen/*"` style.

## Layout
- `src/` one class library per module (D8); `src/Tcms.Server` is the Web SDK composition root
  (`Program.cs` is two lines until B2). `src/Tcms.Http` holds only `Contract/ContractModels.g.cs`.
- `tools/Tcms.ContractGen` (console); `tests/Tcms.ContractGen.Tests`, `tests/Tcms.ArchitectureTests`.
- `backend-dotnet/port/` and `scripts/dotnet-port/` belong to T1 (`tooling-engineer`).

## Seams and conventions
- Analyzers: `.editorconfig` `[*.cs]` rows = both lint tables; `BannedSymbols.txt` (all projects) +
  `BannedSymbols.Tests.txt` (projects whose name ends `Tests`, via `IsTestProject` in
  `Directory.Build.props`; also adds `NUnit.Analyzers`). The test file is the union of the be-dotnet
  and qa-dotnet lists, deduplicated (RS0031 would fire on a repeat).
- Contract models: `ContractModelGenerator.GenerateAsync(yaml, ct)` — native `record`s with a
  `[JsonConstructor]`, `init` properties, STJ attributes, `JsonStringEnumMemberName` enum names
  (`JsonLibraryVersion = 10`), `IReadOnlyList`/`IReadOnlyDictionary`. A schema that lists properties
  is closed (no `JsonExtensionData` bag). 468 types: the 376 component schemas + 92 named inline ones.
- Module rule: `tests/Tcms.ArchitectureTests/ModuleRules.cs` — `FoundationModules` constant,
  `CompositionRoot = "Tcms.Server"`; `ProjectGraph` parses `src/**/*.csproj`.
- Tests: NUnit constraint model, `Should_X_When_Y`, synchronous tests return `void`, async ones `Task`.

## Known unknowns
- No DI modules, `DbContext`, error convention or endpoints yet (B2–B6 create them).

## Session log
- 2026-12-16 · BUILD (025 B1) · created the solution, analyzers, ContractGen and the two test projects.
