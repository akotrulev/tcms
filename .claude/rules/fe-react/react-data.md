---
paths:
  - "frontend/**/app/**/{page,layout,route,error,global-error,loading,not-found,default,template,sitemap,robots,manifest}.{ts,tsx,js,jsx}"
  - "frontend/**/{actions,queries}/**/*.{ts,tsx}"
  - "frontend/**/*.{actions,queries}.{ts,tsx}"
  - "frontend/**/{actions,data}.{ts,tsx}"
  - "frontend/**/features/**/{use*,server}.ts"
  - "frontend/**/api/**/*.ts"
  - "frontend/**/sw.{ts,js}"
---

<!-- fe-react rules v2 (2026-12-26): data. Installed by /fe-react:rules; fit the paths to this app. -->

# React data standards (severity tags as in `react.md`)

- Fetch on the server; TanStack Query when the client owns the request. A data module fetches and throws a typed error; the boundary or query renders it as failed. *major*
- A Server Component calls your own API in-process, from a `server-only` module, not HTTP. *major*
- Independent awaits run in parallel; an optional or slow one streams in its own `<Suspense>`. *major*
- Next caches no `fetch` by default; state each read's choice: `'use cache'` with `cacheLife` / `cacheTag` under `cacheComponents`, else `revalidate` / `tags` / `no-store`. *major*
- After a write, `updateTag(tag)` when the user must see it, else `revalidateTag(tag, 'max')`; one argument is a type error. *major*
- `params`, `searchParams`, `cookies()` and `headers()` are awaited; `redirect()` stays outside `try`, because it throws. *major*
- Every request joins a timeout and the cancel signal (`AbortSignal.any`); an `AbortError` is not a failure. *major*
- The query key holds every parameter; an effect fetch aborts on cleanup. *major*
- Parse responses with the endpoint's Zod schema; a parse failure is failed, not `[]`. An unfilled `{placeholder}` in a URL throws. *major*
- `ProblemDetails` becomes friendly text and the correlation id; the server logs the detail. `error.tsx` is the backstop: a read that can fail has a boundary below the segment. *major*
- Retry only idempotent calls, and no 4xx but 429; honour `Retry-After`, cap tries. A retried write carries an idempotency key; a 409/412 goes to the user; a rollback notifies. *major*
- A 401 runs one shared refresh, one replay, then sign-in in place; a redirect comes last: it loses unsaved work. *blocker*
- Keep `refetchOnWindowFocus` / `refetchOnReconnect` on. *major*
- Logout clears the query cache, persisted stores and service-worker caches; the worker never stores an authenticated response. *blocker*
- A chunk-load failure reloads once, `sessionStorage`-guarded. *blocker*
- Client errors reach the server with the release id. *minor*
