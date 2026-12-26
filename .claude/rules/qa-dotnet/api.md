---
paths:
  - "**/*{ApiTests,IntegrationTests}/**/*.cs"
  - "**/TestCore/**/{Http,Clients}/**/*.cs"
  - "**/*Tests/**/{Actions,Pocos}/**/*.cs"
  - "**/*Tests/**/*{Actions,Poco}.cs"
  - "backend/tests/Tcms.IntegrationTests/**/*.cs"
---

<!-- qa-dotnet rules v3 (2026-12-26): API tests. Installed by /qa-dotnet:rules; edit the paths above to where this project keeps its API suites. -->

# .NET API test standards (RestSharp, Playwright APIRequest)

Severity tags, explicit types and "the codebase wins" as in `automation.md`.

- Every request goes through a typed `{Resource}Client` on the suite's base client: no `new RestClient`, `HttpClient` or raw `context.GetAsync` in a test; one HTTP stack per suite. *major*
- A client takes its token or key by constructor (empty: anonymous), never mints one; tokens are cached per fixture. *major*
- An endpoint with a body has a raw overload (no deserializing) and a typed one (`HttpStatusCode expected`) that calls it, asserts and returns the DTO. Bodies are DTOs, not `object`; neither overload catches. *major*
- DTOs: one per file, `[JsonPropertyName]` on each property, defaults over nullable, `DateTimeOffset` dates, no methods. *minor*
- The exact status is asserted first as an `HttpStatusCode`: never `response.Ok`, "any 4xx" or a raw integer. *major; minor for the integer*
- Access is one route walk per API: `RouteAccessProbe` calls every path and verb of the OpenAPI document, and one test per kind of caller asserts no route is open (`test-shapes`). No `401` or `403` test per endpoint. *major*
- A refusal test is written for a rule, not a field: the raw overload, the body attached, the `ProblemDetails` asserted, the state read back unchanged. *major*
- A success path calls the typed overload, does not re-assert the status, and reads back what the rule set. *major*
- Bodies are read as DTOs through the client's `Deserialize<T>`, never `JsonSerializer`, `JsonNode` or dictionaries in a test. It sets `JsonUnmappedMemberHandling.Disallow`; a failure names the property path, target type and body, attached. *major*
- Playwright `APIRequest`: one lifecycle (`BasePlaywrightApiTest`, `ParallelScope.Self`), identity on the context, contexts disposed by the base, `FailOnStatusCode` off. *major*
- GraphQL: the client returns the envelope, never throws; assert `errors` by code and path; variables are never interpolated. gRPC: assert the `StatusCode` and rich error details, never an HTTP status. *major*
- A client variable is named for its type (`orderClient`), never `client`. *minor*
