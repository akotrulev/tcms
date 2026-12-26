---
paths:
  - "**/*.{Api,WebApi,Worker}/**/appsettings*.json"
  - "backend/src/Tcms.Server/appsettings*.json"
---

<!-- be-dotnet rules v3 (2026-12-26): appsettings. Installed by /be-dotnet:rules; edit the paths above to this project's API and worker host projects. -->

# ASP.NET Core configuration standards

Severity tags as in the core .NET rules: **blocker**, **major**, **minor**, **nit**.

- No secret in any committed `appsettings*.json`: no password, client secret, API key, token or connection string with credentials. Read it from an environment variable or a secret store (Key Vault, Secrets Manager, user-secrets locally): git keeps it for ever, for everyone with the repository. *blocker*
- No `Debug` or `Verbose` as the production minimum level: it writes request data to the logs. *blocker*
- Hosts, URLs and the OTLP endpoint that differ per environment come from environment variables or `appsettings.{Environment}.json`, not one hard-coded value. Public URLs come from configuration, never the request's `Host`, which the caller writes. *major*
- Every section binds to a typed options class validated at startup for shape as well as presence (absolute URL, `https` outside local, ranges), reporting every invalid key at once: a deploy then fails at the start, not at the first request that needs the key. *major*
- Numbers that drive a loop or a limit (intervals, batch sizes, timeouts) are clamped, so zero or negative cannot spin or disable it. *minor*
- A per-developer override file is gitignored and has a tracked `.example` beside it. *minor*
- A new key, secret, flag or permission a change needs is listed per environment in its description. *major*
- Section keys are consistent and namespaced (`Orders:MaxLines`), one spelling across projects. *nit*
