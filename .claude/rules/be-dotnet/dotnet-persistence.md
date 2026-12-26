---
paths:
  - "**/*{DbContext,Repository}.cs"
  - "**/{Persistence,Data,Entities,Configurations,Migrations}/**/*.cs"
  - "**/*.{Persistence,Data}/**/*.cs"
---

<!-- be-dotnet rules v3 (2026-12-26): persistence. Installed by /be-dotnet:rules; edit the paths above to where this project keeps its DbContext, entities and migrations. -->

# EF Core persistence standards

Severity tags as in `dotnet.md`. The codebase wins where it consistently does otherwise.

- `DbContext` is scoped, one per bounded context, one provider, never shared across threads or `Task.WhenAll`: it runs one operation at a time. *blocker*
- One `IEntityTypeConfiguration<T>` per entity, `OnModelCreating` only applies them; explicit column and index names. *minor*
- Entities: private constructor plus factory, `required`/`init` members, collections behind `IReadOnlyList<T>`. *major*
- A concurrency token on every aggregate several actors write, matching the provider (`rowversion`, Npgsql `xmin`); the conflict is handled, never swallowed. *major*
- A unique violation is caught by constraint name and mapped (re-read or 409), never a bare `catch (DbUpdateException)`. *major*
- Lazy loading off: it hides a query in a property. Reads use `AsNoTracking()` and `Select` to a DTO; aggregates run in SQL; no `ToList` before `Where`, no N+1. *major*
- A new query names the index that serves it, and a missing one is added in the same change; an index no query needs is not added, as it only slows writes. *major*
- Every list has a limit in the query; an export is bounded by a period and streamed or paged. *major*
- An `OrderBy` feeding paging or first/last ends in a unique key, or equal rows repeat or vanish between pages. *major*
- No `SaveChangesAsync` in a loop; bulk changes use `ExecuteUpdateAsync`/`ExecuteDeleteAsync`. *major*
- Raw SQL is parameterized. *blocker*
- Transactions only where writes must commit together, never around an HTTP call, which holds locks and a connection. *major*
- A `FindAsync`/`FirstOrDefaultAsync` result is null-checked before it is changed. *major*
- Migrations: source-controlled, one change each, one tool per project, forward-only in production, applied by the pipeline (no `Database.Migrate()` or `EnsureCreated()` at startup); each runs against the previous release's code (add nullable or defaulted, drop a release later). *major*
- A repository that mirrors `DbSet<T>` is the `DbSet` again. *major*
