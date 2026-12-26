---
paths:
  - "**/*Cache*.cs"
  - "**/{Cache,Caching}/**/*.cs"
---

<!-- be-dotnet rules v1 (2026-12-26): caching. Installed by /be-dotnet:rules; edit the paths above to where this project reads, fills or invalidates a cache. -->

# Caching standards

Severity tags as in the core .NET rules: **blocker**, **major**, **minor**, **nit**. The codebase wins where it consistently does otherwise.

- Only a repeated read with a measured cost and an accepted age is cached; a slow query gets its index first. *major*
- `HybridCache` for data; `IMemoryCache` or `IDistributedCache` in new code needs a reason. *minor*
- The key carries the tenant, and the user or culture when the value depends on them: without it, one tenant gets another's data. *blocker*
- The key is built in one place, starts with a version of the value's shape (old and new replicas share Redis) and holds no free text from a request. *major*
- Every entry states its lifetime, and the age it promises stands beside it. *major*
- Invalidation runs after the commit, never inside the transaction, where a reader puts the old value back, on every path that changes the data. *major*
- By key, not by tag, where several replicas run: a tag removal may not reach them before the entry expires. *major*
- A failed invalidation is logged and does not fail the write that succeeded. *major*
- A value that decides a write (balance, stock, price) is read from the database. *blocker*
- Access is checked before the cache is read, because a hit runs no query filter; a cached authorization decision has a short, stated lifetime. *blocker*
- No secret, token, EF entity or failed result in a cache. *major*
- A fill holds no scoped service, `DbContext` or `HttpContext`: it can outlive the request that started it. *major*
- The service answers with Redis down: short timeouts, `AbortOnConnectFail = false`, readiness unaffected. *major*
- Output caching only for a response equal for every caller, placed after authentication and authorization, or it answers anyone, with the query parameters that vary it named. *blocker*
- Each cache counts reads and fills, tagged with the cache's name, never the key. *minor*
- Tests: one fill for concurrent callers, tenants kept apart, a write followed by the new value. *major*
