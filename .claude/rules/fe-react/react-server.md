---
paths:
  - "frontend/**/actions.{ts,tsx}"
  - "frontend/**/*.actions.{ts,tsx}"
  - "frontend/**/actions/**/*.{ts,tsx}"
  - "frontend/**/{proxy,middleware,route,instrumentation,env,auth0}.{ts,js}"
  - "frontend/**/next.config.*"
---

<!-- fe-react rules v1 (2026-12-26): server entry points and browser security. Installed by /fe-react:rules; edit the paths above to where this app keeps its Server Actions. -->

# React server and security standards

Severity tags as in the core React rules.

- Every Server Action and Route Handler, in this order: authenticate, parse the input with Zod, authorize this user for this record, write, invalidate, return a typed result. It is a public endpoint whoever renders the form; only the client-report endpoint asks for no session. *blocker*
- A validation error returns the submitted values with the errors; multi-value fields are read with `formData.getAll`. *major*
- One `proxy.ts` with a scoped `matcher`: locale, then session, then redirect. It is never the only authorization: a path the matcher skips skips its actions too. A `middleware` file is renamed to it. *blocker; the name minor*
- `/api` answers a missing session with a 401 in JSON, never a redirect. *major*
- A return path is followed only when, parsed as a URL, it keeps this origin: `/<tab>/evil.example` passes a check of its first characters. *blocker*
- One CSP for the app: a `next.config` header by default, or a nonce from `proxy.ts` everywhere, which makes every page dynamic. *major*
- Also sent: `frame-ancestors`, `Referrer-Policy`, `Permissions-Policy`, HSTS. *major*
- Behind a proxy that changes the host, list the public one in `experimental.serverActions.allowedOrigins`. *major*
- Env is Zod-parsed once at startup; a missing variable stops the boot. *major*
- `instrumentation.ts` registers OpenTelemetry; outgoing calls carry the trace. *minor*
- Set `deploymentId`, so a client on an old build reloads instead of mixing versions. *major*
