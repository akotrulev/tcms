---
paths:
  - "frontend/**/eslint.config.{js,mjs,cjs,ts,mts,cts}"
  - "frontend/**/tsconfig*.json"
---

<!-- fe-react rules v2 (2026-12-26): lint. Every row fired on a fixture with ESLint 10.17, typescript-eslint 8.77, TypeScript 5.9 (Next 16.5.3) and 6.0 (Vite). Installed by /fe-react:rules; fit the paths to this app. -->

# React lint standards

Each row is a rule, most of them from another file here, that ESLint or `tsc` detects, so the build catches it before a review does. The rules no stock rule detects stay in those files. The config to paste, for Next.js and Vite, is in the plugin: `frontend/react/skills/project-setup/references/eslint-config.md`; the `fe-react` agent wires it.

## Enforced by the build

| House rule (file) | Tool | Rule id or setting | Level |
|---|---|---|---|
| Hooks at the top level only (`react.md`) | react-hooks | `react-hooks/rules-of-hooks` | error |
| Exhaustive effect deps (`react.md`) | react-hooks | `react-hooks/exhaustive-deps` | error |
| Derived state is not synced by an effect (`react.md`) | react-hooks 7 | `react-hooks/set-state-in-effect` | error |
| Components are defined at module level (`react.md`) | react-hooks 7 | `react-hooks/static-components` | error |
| `key` is never the array index (`react.md`) | react | `react/no-array-index-key` | error |
| **Compiler off only:** a Context `value` is memoized (`react.md`) | react | `react/jsx-no-constructed-context-values` | error |
| `target="_blank"` with `rel="noopener"` (`react.md`) | react | `react/jsx-no-target-blank`, `allowReferrer: true` | error |
| `<button>` for actions, never `<div onClick>` (`react.md`) | jsx-a11y | `jsx-a11y/no-static-element-interactions`, `jsx-a11y/click-events-have-key-events` | error |
| Every image has `alt` (`react.md`) | jsx-a11y | `jsx-a11y/alt-text` | error |
| Every input has a label (`react.md`) | jsx-a11y | `jsx-a11y/label-has-associated-control` | error |
| No `tabIndex` above 0 (`react.md`) | jsx-a11y | `jsx-a11y/tabindex-no-positive` | error |
| No `window.confirm` (`react.md`) | ESLint core | `no-alert` | error |
| No `any` (`react.md`) | typescript-eslint | `@typescript-eslint/no-explicit-any` | error |
| No `any` flows into a typed value (`react.md`) | typescript-eslint | `@typescript-eslint/no-unsafe-assignment`, `no-unsafe-argument`, `no-unsafe-call`, `no-unsafe-member-access`, `no-unsafe-return` | error |
| No `as unknown as X` (`react.md`) | ESLint core | `no-restricted-syntax`, the `as unknown as` selector | error |
| `@ts-expect-error` states its reason, no `@ts-ignore` (`react.md`) | typescript-eslint | `@typescript-eslint/ban-ts-comment`, `ts-expect-error: 'allow-with-description'`, `ts-ignore: true` | error |
| `eslint-disable` states its reason (`react.md`) | eslint-comments | `@eslint-community/eslint-comments/require-description` | error |
| A `switch` covers every variant of a union (`react.md`) | typescript-eslint | `@typescript-eslint/switch-exhaustiveness-check` | error |
| A feature is imported through its `index.ts` or `server.ts`; shared code imports no feature (`react.md`) | ESLint core | `no-restricted-imports`, the feature and shared zones | error |
| No import cycle (`react.md`) | import, or import-x on Vite | `import/no-cycle` or `import-x/no-cycle` | error |
| **TanStack Query only:** the query key holds every parameter (`react-data.md`) | @tanstack/query | `@tanstack/query/exhaustive-deps` | error |
| No async function passed as a plain callback, where its rejection is lost (here) | typescript-eslint | `@typescript-eslint/no-misused-promises`, `checksVoidReturn: { attributes: false }` | error |
| **Next.js only:** images go through `next/image` (`react-performance.md`) | @next/next | `@next/next/no-img-element` | error |
| A test body is linear (`react-tests.md`) | ESLint core | `no-restricted-syntax`, the control-flow selectors, in test files | error |
| No `container.querySelector` (`react-tests.md`) | ESLint core | `no-restricted-syntax`, the `querySelector` selector, in test files | error |
| A test waits on a condition, not a timer (`react-tests.md`) | ESLint core | `no-restricted-globals`, `setTimeout`, in test files | error |
| Every promise is awaited, `userEvent` calls included (`react-tests.md`) | typescript-eslint | `@typescript-eslint/no-floating-promises` | error |
| `strict` is on (`react.md`) | `tsc` | `"strict": true` in `tsconfig.json`; the default from TypeScript 6 | setting |

A row in bold applies only where its condition holds. A row the config does not enforce is *minor*.

Turning a row off to pass a gate is *major* (`engineering:quality-constraints`). A suppression carries its reason after `--`.

typescript-eslint 8.77 refuses TypeScript 7: lint with TypeScript 6.0 until its peer range widens.
