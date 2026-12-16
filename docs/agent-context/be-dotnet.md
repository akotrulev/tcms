<!-- orientation-cache v1 -->
# be-dotnet — orientation cache

**Last verified:** 2026-12-16
**Baseline commit:** `dc6d14b4` (025 B2's work sits uncommitted on top; the queue commits it)
**Fingerprints (sha256, first 12):** `backend-dotnet/global.json` d0f5d4db736c ·
`backend-dotnet/Directory.Build.props` dcd495929003 · `backend-dotnet/Directory.Packages.props` 2b81c055f4b9

Trust this as a lead, not evidence. `CLAUDE.md` and `docs/plans/025-dotnet-backend-foundation.md`
(§4, D5–D18) outrank it. `backend/` is the Java backend — not this agent's tree.

## Version lane
- .NET SDK 10.0.405 pinned, `rollForward: latestFeature` (`backend-dotnet/global.json`); TFM `net10.0`
  for every project (`Directory.Build.props`). 10.0.301 and 8/7/6 SDKs are also installed.
- Central package management: `Directory.Packages.props` is the only version source. NUnit stays
  4.x (4.6.1) though 5.0 exists; NSwag.Core.Yaml 14.8.0 + NJsonSchema.CodeGeneration.CSharp 11.6.2.
- No EF Core yet (B3 brings it). B2 pinned YamlDotNet 18.1.1 (Tcms.Server reads the contract) and
  Microsoft.Extensions.TimeProvider.Testing 11.1.0 (tests). Microsoft.OpenApi's YAML reader cannot
  read openapi.yaml (plan D23) — do not reach for it. Local tools: `.config/dotnet-tools.json` — reportgenerator 5.6.3,
  dotnet-ef 10.0.16.

## Build, run & test (from `backend-dotnet/`)
- `dotnet build Tcms.slnx` — warnings are errors; `dotnet format Tcms.slnx --verify-no-changes`.
- `dotnet test tests/<Project>`; never the unfiltered suite outside the plan's gate task.
- `dotnet run --project tools/Tcms.ContractGen` regenerates the contract models; works from the
  repo root too (`BackendRoot.Find`, `tools/Tcms.ContractGen/BackendRoot.cs`).
- Coverage: plan §4 commands; reportgenerator `-filefilters:"+*tools/Tcms.ContractGen/*"` style.

## Layout
- `src/` one class library per module (D8). `src/Tcms.Server` is the Web SDK host: `Program.cs`
  dispatches `OperatorVerbs` then calls `TcmsApp.BuildAsync(args, ct)` — the composition root, which
  returns the built, unstarted `WebApplication` (tests read its endpoint table from it).
- `src/Tcms.Http` (has `FrameworkReference Microsoft.AspNetCore.App`): `Contract/ContractModels.g.cs`,
  `ProblemResult`/`ProblemResults`/`ContainerProblems`, `TcmsJson`, `UtcInstantJsonConverter`,
  `IIdGenerator`/`UuidV7IdGenerator`, `AddTcmsHttp()`, and the Java `api` ports.
- `tools/Tcms.ContractGen` (console); tests: `Tcms.ContractGen.Tests`, `Tcms.ArchitectureTests`,
  `Tcms.Http.UnitTests`, `Tcms.Server.UnitTests`.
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

- Errors: every refusal is a `ProblemResult` (`application/problem+json`, `TcmsJson.Options`). The stable
  code is `type` (`about:blank` except `not-implemented` and the gherkin four; D22). One
  `TcmsExceptionHandler : IExceptionHandler` (500 names the trace id in `detail`; `BadHttpRequestException`
  → `ContainerProblems.For(status)`); `ContainerProblemPages` bodies only refusals no `RouteEndpoint` made.
  No `AddProblemDetails()` — it would be a second envelope writer.
- JSON: `TcmsJson.Apply` is on the framework's `JsonOptions`; nulls are written, except `Problem`'s
  optional members (found by nullability on the generated record).
- Endpoints: modules map into `app.MapGroup(TcmsApp.ApiPrefix)` **before** `MapContractStubs`, which skips
  any operation already mapped (`RouteKey`: method + path, parameters as `{}`). Health:
  `HealthEndpoint.MapTcmsHealth()`, GET/HEAD only; add checks with `AddHealthChecks().AddCheck…`.
- DI: `AddTcmsHttp()` registers `TimeProvider.System` and `IIdGenerator` with `TryAddSingleton`.
- Operator verbs: `OperatorVerb` delegate `(IReadOnlyList<string>, CancellationToken) → Task<int>`,
  registered in `Program.cs`'s dictionary; none yet (B3 adds `migrate`).

## Known unknowns
- No `DbContext`, company context or auth yet (B3–B6, plan 2).
- `WebApplicationFactory<Program>` over this `Program` is untried (Q1).

## Session log
- 2026-12-16 · BUILD (025 B1) · created the solution, analyzers, ContractGen and the two test projects.
- 2026-12-16 · BUILD (025 B2) · error envelope, JSON, ids, health, verbs, 310 contract stubs; two test projects.
