---
paths:
  - "frontend/**/*.{css,scss}"
  - "frontend/**/tailwind.config.{js,ts,mjs,cjs}"
  - "frontend/**/theme/**/*.{ts,tsx}"
  - "frontend/**/{theme,breakpoints}.{ts,tsx}"
---

<!-- fe-react rules v2 (2026-12-26): styling. Installed by /fe-react:rules; edit to fit this project. -->

# React styling standards

Severity tags as in the core React rules: **blocker**, **major**, **minor**, **nit**. The codebase wins where it consistently does otherwise.

- One styling authority: Tailwind on the shadcn/ui lane, the library theme on MUI / Mantine / Chakra, CSS Modules for hand-written CSS. A CSS-in-JS project stays on its library, without Tailwind on top. *minor*
- `globals.css` holds only tokens and a minimal reset. *minor*
- Tokens are CSS custom properties, named by purpose (`--color-danger`), bridged to one source with the library theme; a module or `sx` reads the token, not a hex value. *minor*
- Share styles through `composes` or a `className` prop; a descendant selector into a child breaks when the child changes. *minor*
- Type sizes come from one scale of tokens, display sizes fluid with `clamp()`. *minor*
- Dark mode is an authored second palette swapped by `next-themes` or the library toggle, contrast re-checked, not `filter: invert()`. *major*
- Mobile-first `min-width` queries on one breakpoint set; intrinsic layout and container queries before media queries. *minor*
- DOM order is the reading and focus order, whatever the layout shows. Logical properties, not `left` / `right`, so RTL needs no second sheet. *major*
- Motion respects `prefers-reduced-motion` (opt in under `no-preference`) and animates only `opacity` and `transform`. *major*
- A removed focus outline always gets a visible replacement. *major*
