---
paths:
  - "frontend/**/*.tsx"
  - "frontend/**/*.jsx"
  - "frontend/**/use*.ts"
  - "frontend/**/hooks/**/*.ts"
  - "frontend/**/stores/**/*.ts"
  - "frontend/**/features/*/index.ts"
  - "frontend/src/api/queries/**/*.ts"
  - "frontend/src/app/shell*.ts"
  - "frontend/src/features/**/{keyStore,blockActions,boardFrame,refinementCards,findingPageState}.ts"
---

<!-- fe-react rules v2 (2026-12-26): core. Installed by /fe-react:rules; edit to fit this project. -->

# React / Next.js code standards

The tag after a rule is the severity a review reports: **blocker** ships a bug or breaks a security rule, **major** is a design or correctness problem, **minor** is style, **nit** is preference. Data, server, performance, form, test, styling and lint rules load with their own files.

**The codebase wins.** Where this project consistently does otherwise, follow it and do not flag it. First read the React and Next majors and whether the React Compiler is on. Next 16 is the target; report an older one. A React 18 Vite app keeps to 18's APIs; `forwardRef` is a finding only on 19.

**A main session delegates React work** to the `fe-react` agent; a person types `/fe-react`.

## Simplicity

- Write the simplest thing that meets the requirement: a wrapper, store, context, base component or abstraction is earned on its second real need. *major, fix by inlining*
- Cut structure, never correctness: validation, error states, accessibility, cleanup and tests stay.
- Feature folders hold their own hooks; a component or hook goes shared (`src/components/`, `src/hooks/`) on its second consumer. *minor*
- A feature imports another only through its `index.ts`, or `server.ts` for `server-only` reads, which break a client importer of the index. Shared code imports no feature; nothing imports in a cycle. *major*

## Server and client boundary (App Router)

- Server Components by default; `'use client'` on the smallest interactive leaf, never on a route or layout for one leaf. *major*
- Server Components fetch, Client Components interact: data crosses as serializable props; server output enters a Client Component as `children`, not by import. *major*
- No `await` in a Client Component body: it breaks the component. Read a passed promise with `use()`, or query. *blocker*
- No secret, `server-only` module or DB dependency reachable from a `'use client'` file; no `NEXT_PUBLIC_` or `VITE_` on a secret. *blocker*
- Stored or model HTML is sanitised before `dangerouslySetInnerHTML`; a link from data is `https:`, `mailto:` or a same-origin path. *blocker*
- `window`, `localStorage`, `Date.now()` and `Math.random()` are read in an effect: in render, server and client differ. *major*
- Mutable module state lives only in a browser store: on the server, requests share it. *blocker*

## Hooks and effects

- Hooks at the top level only (`use()` excepted); custom hooks are named `use*`. *blocker*
- No fetch or promise started in the render body. *blocker*
- Effect deps are exhaustive; an `eslint-disable` states its reason. *major*
- Cleanup tears down every subscription, timer, listener and channel. *major*
- Derived state is computed in render, or reset with `key`, not synced by an effect. *major*

## Rendering and state

- `key` is a stable domain id, never the array index. *major*
- Compiler on: nothing is memoized by hand, Context values included. Compiler off: a Context `value` is memoized, and `useMemo` / `useCallback` / `React.memo` go only where a memoized consumer skips work. *major*
- One context or store per concern; read and write contexts split under churn. *major*
- Components are defined at module level: a nested one remounts on every render. *major*
- Server data lives in RSC or TanStack Query only: a copy in a store, Context or `useState` goes stale. *major*
- Client state: local first, lifted as needed; bookmarkable filters, paging and sort live in the URL. *major*
- Storage access is guarded and degrades to memory; no token, PII or server data persisted. *major*

## Components and types

- `strict` TypeScript, without `any` or `as unknown as`; `@ts-expect-error` states its reason, `@ts-ignore` is not used. *major*
- Variant props are discriminated unions, and a `switch` covers every variant. *major*
- An input is controlled or uncontrolled, not both; logic sits in hooks or services. *major*

## Markup, accessibility and navigation

- Semantic HTML before ARIA: `<button>` for actions, never `<div onClick>`. *major*
- In-app navigation is a `<Link href>`, never `onClick` + `router.push`. `target="_blank"` only with `rel="noopener"` and an "opens in new tab" cue. *major*
- Every input has a label, every icon-only button an `aria-label`, every image `alt` (`""` when decorative); state is never shown by colour alone. *major*
- Dialogs trap and restore focus; a client route change focuses `<main>` or the `<h1>`. Composite widgets come from the component library. No `tabIndex > 0`. *major*
- Every route sets a title (`metadata` / `generateMetadata`). *minor*

## Data regions and UI correctness

- Every data region renders loading, loaded and failed; a failure never reads as blank or "no data". Only the response-fed subtree fails: search, filters and toolbars keep rendering. Show friendly text, the correlation id and a retry, never `error.message`. *major*
- Every surfaced failure also raises the persistent top-right notification: no auto-dismiss, closed only by its close button. A failed refetch keeps its data, marked stale. *major*
- Enums humanized, names instead of ids, one shared `Intl` formatter per type; lists sort with a unique tiebreaker. *minor*
- A destructive action confirms in a dialog that names the object, with a verb-labelled danger button, not `window.confirm`. *major*

## Test ids

- `data-testid` on every interactive element, list or grid container and data-region state, named `Page.Element[.Qualifier]` in PascalCase; row locators are static, never an index, id, GUID or state value. No wrapper component just to carry one. *minor; major for a collision or a dynamic row locator*

## Comments

- A body has no comments: extract and name the step. TSDoc only for a contract the props cannot express. *minor; major when wrong*
