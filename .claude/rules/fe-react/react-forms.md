---
paths:
  - "frontend/**/*Form*.{tsx,jsx}"
  - "frontend/**/forms/**/*.{ts,tsx}"
  - "frontend/**/*.schema.ts"
  - "frontend/**/*Dialog*.tsx"
  - "frontend/**/*{EditorPage,NewPage}.tsx"
  - "frontend/**/features/auth/*Page.tsx"
  - "frontend/**/features/staffing/*Panel.tsx"
  - "frontend/**/{AiKeyPage,ServerAgentPage}.tsx"
---

<!-- fe-react rules v2 (2026-12-26): forms. Installed by /fe-react:rules; edit the paths above to where this app keeps its forms and their schemas. -->

# React form standards

Severity tags as in the core React rules: **blocker**, **major**, **minor**, **nit**. The codebase wins where it consistently does otherwise.

- React Hook Form + Zod by default; App Router server writes use a Server Action with `useActionState`; a Vite SPA posts to its API. Form state stays in the form: `useState` for at most two inputs, never a global store. *major*
- One Zod schema per form, its type inferred, used on client and server, so a handler repeats no validation. *major*
- Validate `onBlur`; async rules are debounced. Uncontrolled by default, `Controller` for third-party inputs. *minor*
- Every input has `<label htmlFor>`, `aria-invalid` and `aria-describedby`; its error has `role="alert"`; a failed submit focuses the first invalid field. *major*
- Server `ProblemDetails.errors` map onto their fields (`setError` / `state.errors`); a root error only for a failure no field owns. A 422 shows on its fields, not in a toast or banner. *major*
- Submit is disabled and `aria-busy` while pending; a failed submit keeps the user's input: Server Action inputs bind `defaultValue` to the values the action returned, and a `<select>` also `key`. *major*
- The form renders only fields the write path persists; a primary key is read-only; a status changes through an explicit action, not a `<select>`; a full replace carries a concurrency token. *major*
- Multi-step: a schema per step plus a merged final schema, state held in the parent. *minor*
- File inputs guard size and MIME type; large uploads go straight to storage through a signed URL. *major*
