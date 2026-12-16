---
paths:
  - "**/*.{Api,WebApi,Application,Domain,Infrastructure,Persistence,Data,Worker}/**/*.cs"
  - "backend-dotnet/src/**/*.cs"
  - "backend-dotnet/tools/**/*.cs"
---

<!-- be-dotnet rules v2 (2026-12-10): core. Installed by /be-dotnet:rules; edit the paths above to where this project keeps its backend code, re-run to compare with the plugin's copy. -->

# C# / .NET backend code standards

Apply to every backend C# file you write, edit or review. Severity tags: **blocker** ships a bug or breaks security, **major** is a design or correctness problem, **minor** is style, **nit** is preference. Persistence, API, contracts, jobs, tests and appsettings have their own files.

**The codebase wins** where it consistently does otherwise. Detect each project's `<TargetFramework>` first (EF Core's major matches it): never use an API the TFM lacks, never flag a down-level project for lacking one.

## Simplicity and fixes

- The simplest thing that meets the requirement. No interface with one implementer, base class with one subclass, forwarding layer, god service or unset config knob; every added member has a consumer (no `virtual` without an override, no parameter every caller passes the same). *major, fix by inlining*
- One pattern per problem; MediatR/CQRS only for a real read/write asymmetry, cross-cutting concerns in one pipeline behavior. *major*
- A type or mode `switch` repeated across services becomes a strategy selected by key (keyed DI); a decorator has one concern and explicit order. *major*
- A fix removes the cause, one failure mode per change, reusing the idiom already in the file: no hidden default, retry past a bug, relaxed validator or catch that turns a failure into a value. A deliberate workaround is labelled, owned, measured and has a removal condition. *major*
- Cut structure, never correctness: validation, error handling, disposal, cancellation and tests stay.

## Dependency injection

- Constructor injection only; no `new` of a dependency, no `GetRequiredService` outside a factory. *major*
- A singleton never consumes a scoped service (`DbContext` above all). *blocker*
- One `Add<Module>(this IServiceCollection)` per module. *minor*
- Options via `IOptions<T>` + `ValidateOnStart()`, never `IConfiguration["…"]` in business code; `IOptionsMonitor<T>` where a singleton must see changes. *major*
- `HttpClient` only as a typed client from `IHttpClientFactory`, with a timeout and resilience handler; retries only on idempotent calls. *major*

## Async

- No `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, or `async void` outside event handlers. *blocker*
- Every async method takes a `CancellationToken` and passes it to the outermost I/O call. *major*
- No `Task.Run` around I/O, `lock` around `await`, or fire-and-forget without a failure path. *major*
- Shutdown cancellation (`OperationCanceledException` while the token is cancelled) is rethrown before any broad catch, never logged as a failure. *major*

## State, types and values

- No static mutable state; singleton state is synchronised; an in-process cache is never the source of truth. *blocker*
- Nullable on everywhere; no `!` or `#nullable disable` to silence a warning. *major*
- Records for value-shaped data, immutable DTOs, `IReadOnlyList<T>` surfaces; concrete classes `sealed`, implementations `internal`; one type per file. *minor; major for an exposed mutable list*
- Aggregates guard their invariants (factory or guard, no public setters); no `dynamic`/`object` where a type exists. *major*
- A value that changes the result is a required input, never an optional parameter or default; unknown is not zero. *major*
- Money is `decimal` or integer minor units, never `double`/`float`; it is rounded once, by one helper with an explicit `MidpointRounding`, and split parts sum to the whole. *blocker for float money, major otherwise*
- A calendar day is computed in code with an explicit time zone and queried as a half-open UTC range. *major*

## Layering

- `Domain` references no EF Core, `HttpClient` or cloud SDK; infrastructure implements interfaces the application owns. *major*
- A module reaches another only through its public API: no `Internal` namespace, cross-module `Include` or join. *major*
- `DateTime.UtcNow`, `Guid.NewGuid()`, randomness and `Environment.*` are injected (`TimeProvider`, options); no `if (env == "Test")`. *major*

## Errors, events and telemetry

- Catch specific exceptions; never swallow; `throw;`, never `throw ex;`. *major*
- A state change and the event announcing it commit together (outbox), or the event is published after commit with retry; never save-then-publish with no recovery. *major*
- `ILogger<T>` message templates, never interpolation; the exception first, logged once where handled. *major*
- New behaviour ships instrumented: a log per decision point, a span where auto-instrumentation misses, a metric per business event; every silent skip is counted. Correlate by trace id only. *major*
- `ActivitySource` per subsystem `static readonly`, `Meter` from `IMeterFactory`; span names never built from data; error spans `SetStatus(Error)` + the exception. *major*
- Per-record ids are span attributes, never metric tags. *blocker*
- No secret or personal data in logs, spans or tags; no secret, connection string or hard-coded URL in code. *blocker; major for a URL*

## Comments

- No comments inside method bodies (step markers, restatements, commented-out code, `TODO`); extract and name the step. A comment never claims an invariant the code does not enforce. *minor; major when wrong*
- XML doc only where the name cannot carry it: a non-obvious rule, a caller constraint, a deliberate deviation, a contract. *nit*
- `#pragma warning disable` and `[SuppressMessage]` carry a justification. *minor*
