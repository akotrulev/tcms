---
paths:
  - "frontend/**/*.{tsx,jsx}"
  - "frontend/**/i18n/**/*.ts"
  - "frontend/**/next.config.*"
  - "frontend/**/vite.config.*"
---

<!-- fe-react rules v1 (2026-12-26): performance. Installed by /fe-react:rules; the numbers are starting values, edit them to this project's budgets. -->

# React performance standards

Severity tags as in the core React rules. **Heavy** is 30 KB gzipped or more; an editor, chart, map, PDF viewer or spreadsheet library is heavy without measuring.

- A route ships at most 150 KB gzipped of JavaScript on first load. In a Vite SPA every route except the first one shown is `lazy`. *major*
- A heavy widget loads when needed: below the fold near the viewport, a modal, tab or drawer body on open, a handler-only library (export, PDF, zip) by `await import()` in the handler. *major*
- Load eagerly the largest above-the-fold element, navigation, what every visit renders, and a component under about 10 KB: splitting those only adds a request. *major*
- Every lazy piece has a fallback of its final size and an error boundary, since a chunk can fail after a deploy; one opened by a click preloads on `pointerenter` and `focus`. *major*
- `ssr: false` sits in a `'use client'` file: in a Server Component it is an error. *blocker*
- Virtualize past 200 rendered rows, counted after paging. *major*
- Images carry `width`, `height` and `sizes` (`next/image` on Next.js), at most 200 KB each; only the largest above-the-fold one is eager with `fetchPriority="high"`. *major*
- At most two font families, subset `woff2`, self-hosted or through `next/font`. *minor*
- Each third-party script has a named owner and never blocks rendering. *major*
- Load only the active locale's messages. *major*
- A Client Component receives the fields it renders, never the whole record: props are serialized into the page. *major*
- A provider only one route needs sits in that route, not the root layout. *minor*
- A store selector returns a stable value (`useShallow` for an object); an infinite query sets `maxPages`. *major*
- An urgent input stays responsive through `useTransition`; pure computation past 50 ms moves to a web worker. *minor*
- Targets: LCP 2.5 s, CLS 0.1, TBT 200 ms in CI; INP 200 ms and TTFB 0.8 s at p75 from field data only. *major*
