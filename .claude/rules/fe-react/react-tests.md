---
paths:
  - "frontend/**/*.{test,spec}.{tsx,jsx}"
  - "frontend/**/__tests__/**/*.{tsx,jsx}"
  - "frontend/**/*.test.ts"
---

<!-- fe-react rules v3 (2026-12-26): component and logic tests. Installed by /fe-react:rules; add this app's *.test.ts paths above, scoped to the web app. -->

# React component and logic test standards

Severity tags as in the core React rules: **blocker**, **major**, **minor**, **nit**. The codebase wins where it consistently does otherwise.

- Vitest + React Testing Library for what renders; plain Vitest on the function for what does not: a formatter, schema or store needs no `render()`. *major*
- Query by role or label first, `getByTestId` last; a CSS class, tag or `container.querySelector` breaks on a restyle. *major*
- Interactions go through `userEvent.setup()` and are awaited; `fireEvent` only for events a user cannot cause. *major*
- Assert with `jest-dom` matchers, not a markup snapshot. *minor*
- One behaviour per test, named for it; variation is `it.each`, the body has no `if`, loop or `try`. *major*
- Wait with `findBy*` / `waitFor`, not a timer. *major*
- Fakes over mock-everything: mock at the module boundary, MSW for the network, mocks reset between tests. *major*
- A Zod error is asserted on `issues[].path` / `code`; messages get reworded. *major*
- An async Server Component is tested through its extracted fetch, and its page and real navigation end to end. *major*
- Assert what renders and what a handler prop was called with, not internals, state or refs. *major*
- Assert through the DOM, not `result.current` of a rendered component; React and the libraries are already tested. *minor*
- New code ships with tests covering at least 80% of the branches it wrote; only an asserting test counts. *major*
