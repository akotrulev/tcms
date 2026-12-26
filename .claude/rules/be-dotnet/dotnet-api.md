---
paths:
  - "**/*{Controller,Endpoints}.cs"
  - "**/{Controllers,Endpoints}/**/*.cs"
  - "**/*Endpoints.*.cs"
  - "backend/src/Tcms.Server/TcmsApp.cs"
---

<!-- be-dotnet rules v3 (2026-12-26): HTTP API. Installed by /be-dotnet:rules; fit the paths above to this project. -->

# ASP.NET Core API standards

Severity tags as in `dotnet.md`. The codebase wins where it is consistent.

- An action is transport only: it calls an application service, never the `DbContext`. *major*
- Input is validated at the boundary; blank strings are trimmed once and are not "absent", every range and list is bounded. *major*
- An EF entity is never a request body or a response: a new column would go public. *major*
- Errors are `ProblemDetails` from one global handler, carrying a stable error code and the trace id; no `ex.Message` or stack trace. *major*
- One status code per meaning across endpoints; no 200 with an error payload, no 500 for bad input. *major*
- Deny by default: `RequireAuthorization()` on the route group or a fallback policy, and every endpoint mapped outside it (hubs included) names its policy. *blocker*
- Authorization is a named policy, never `IsInRole` or claim branching in a handler; permission names are constants. *major*
- Row ownership is enforced in the query the service returns, defined once, before filtering, sorting or paging; another caller's row is a 404 or an empty page (a 403 confirms it exists), proved by a test with a second caller. *blocker*
- Collection endpoints page with a maximum size and a unique sort key; caller-chosen filters and sorts are on an allow-list the store indexes. *major*
- Exports and bulk reads have a row ceiling and say when they truncate; an empty selector never widens to "everything"; CSV cells are guarded against formulas. *major*
- A write clients may retry is idempotent (idempotency key or natural key, a duplicate answered with 409 or the existing result). *major*
- Long work is queued, never run inside the request. *major*
- Every caller has a rate limit, every request a size and a time limit; CORS names its origins. *major*
- An outgoing URL, file name, upload or webhook is checked as in the `api` skill, `secure-coding.md`. *blocker*
- Liveness checks only the process; readiness only what the service needs to work: else every replica drops out. *major*
- `[AllowAnonymous]` only on health, metrics, discovery and signed webhooks. *major*
- Test-only endpoints are off in production and still authorized. *blocker*
- The OpenAPI document is generated from the code. *minor*
