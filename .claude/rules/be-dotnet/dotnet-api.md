---
paths:
  - "**/*{Controller,Endpoints}.cs"
  - "**/{Controllers,Endpoints}/**/*.cs"
---

<!-- be-dotnet rules v2 (2026-12-10): HTTP API. Installed by /be-dotnet:rules; edit the paths above to where this project maps its endpoints. -->

# ASP.NET Core API standards

Severity tags as in the core .NET rules: **blocker**, **major**, **minor**, **nit**. The codebase wins where it consistently does otherwise.

- An action is transport only: it calls an application service, never the `DbContext`. *major*
- Input is validated at the boundary; blank strings are trimmed once and are not "absent", every range or lookback is bounded at both ends. *major*
- An EF entity is never a request body or a response. *major*
- Errors are `ProblemDetails` from one global handler, carrying a stable error code and the trace id; no `ex.Message` or stack trace reaches the caller. *major*
- Status codes are honest and consistent: one code per meaning across endpoints, no 200 with an error payload, no 500 for bad input. *major*
- Deny by default: `RequireAuthorization()` on the route group or a fallback policy, and every endpoint mapped outside it (hubs included) names its policy. *blocker*
- Authorization is a named policy, never `IsInRole` or claim branching in a handler; permission names are constants. *major*
- Row ownership is enforced in the query the service returns, defined once, before filtering, sorting or paging; another caller's row is a 404 or an empty page, and a test proves a second caller cannot see the first one's rows. *blocker*
- Collection endpoints page with a maximum size and a unique sort key; caller-chosen filters and sorts are on an allow-list the store indexes. *major*
- Exports and bulk reads have a row ceiling and say when they truncate; an empty selector never widens to "everything"; CSV cells are guarded against formula injection. *major*
- A write clients may retry is idempotent (idempotency key or natural-key guard, a unique-violation mapped to 409 or the existing result). *major*
- Long work is queued, never run inside the request. *major*
- Liveness checks only the process; readiness checks dependencies, so an outage fails readiness and never restarts the pod. Both anonymous. *major*
- `[AllowAnonymous]` only on health, metrics and discovery. *major*
- Test-only or fault-injection endpoints are off in production config and still authorized. *blocker*
- The contract is documented with OpenAPI. *minor*
