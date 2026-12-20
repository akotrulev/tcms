# Active Context

## Session log (newest first)

- **2026-12-20 · `documenter` · 035 DOC1.** New guides [work](areas/work.md) (AREA-007) and
  [storage](areas/storage.md) (AREA-008); upload limit corrected in test-execution, CI credential in
  identity-access; glossary *File*, *Upload link*, *Edited* named in code. Open for the owner: the
  comment box says watchers are notified and nothing sends a notice for a comment; no screen deletes
  an issue; a pipeline or assistant may edit its creator's comments (each guide holds its questions).

- **2026-12-20 · `documenter` · plan 034 DOC1 (two project roles) @ `5639f258`.** Identity & Access
  guide moved into the current guide shape and re-traced for the role changes; role statements corrected
  in the other five guides, DEC-001, FLOW-001 and two flow diagrams. Those five guides are still in the
  old shape and were not otherwise re-traced. Screenshots pending. Found, for `code-auditor`: the CI
  credential box says it works while you can manage people, and it outlives a demotion
  (`PermissionEvaluator.cs`, `CreateCiCredentialDialog.tsx`); the assistant screens say its reach is
  "exactly what you can do", a Manager's is a Member's.

- **2026-12-12 · `product:plan-feature` · plan 024 F2 interview.** Glossary rows *File*, *Upload
  link* and *Edited* (comment) added. Issue descriptions and comments become Markdown with files
  shown inline; comments become editable and deletable (author; a Manager may delete). Spec
  `docs/specs/2026-12-12-media-on-issues-and-comments-design.md`. Nothing built.

- **2026-08-03 · `be-documenter` · FULL, first documentation run.** Initialized
  `docs/business-model/` from the backend implementation at `93444b2`. Confirmed 6-area split
  with the requester before tracing: Identity & Access, Company & Project Administration, Test
  Repository, Test Execution, Review & Collaboration, Documentation. Traced every controller in
  those six areas' modules (`auth`, `identity`, `project`, `repository`, `execution`,
  `documentation`) and their primary services, plus the shared lifecycle classes
  (`LifecycleLadder`, `PlanLifecycle`, `RunLifecycle`, `ReviewStanding`). Wrote 6 area files, 4
  entity state grids, 3 process flows, 2 decision tables, system overview, glossary, this file,
  and INDEX.md. The `work` module (kanban board, uncommitted in-flight code) and `/reports`
  (designed, no server implementation) were deliberately left undocumented per the requester's
  instruction. No `#confirmed` statements were written; every `#inferred` intent below is also
  an open question here.

## Open questions for the business (consolidated)

### Identity & Access
2. Is there an intended self-service "forgot my password" flow? `areas/identity-access.md`

Q4–Q12 of `areas/identity-access.md` (CI credential reach and lifetime, self-approval, returning
people, a project with no Manager, assistant reach and wording) are held in the guide. Former 1 and 3
were answered by the product: **Security** has "Sign out everywhere else" and "Change your password".

### Company & Project Administration
4. Is there ever a supported way to deprovision/merge companies, or is "suspend, never delete"
   the complete lifecycle? `areas/company-project-administration.md`
5. Should a Company Admin ever be able to rename/re-key a project after creation? No such path
   was found — confirm this is deliberate. `areas/company-project-administration.md`

### Test Repository
6. Should a Test Engineer be able to retire (deprecate) their own draft case without lead
   involvement, the way they can already delete it? Named in the code as a deliberate future
   step, not yet built. `areas/test-repository.md`
7. Is the current uniform 404 acceptable for a bulk action over a selection spanning
   partially-visible cases? Not independently traced. `areas/test-repository.md`

### Test Execution
8. Is the `/reports` module (execution facts reporting) still wanted as designed? Confirmed
   dead contract by the orientation cache, not independently re-verified this session.
   `areas/test-execution.md`
9. Should adding a case to a run, or starting a plan, ever require the case/plan to be
   APPROVED first? Named in the design as intentionally powerful/obstructive and left unbuilt.
   `areas/test-execution.md`
10. Does closing a plan need to check its runs are also closed, or vice versa? No cross-check
    was found between the two lifecycles. `flows/plan-run-execute-close.md`

### Review & Collaboration
11. Is a "my reviews" / review inbox a near-term priority? The endpoint shape today
    deliberately cannot answer "all reviews assigned to me" across artifact types.
    `areas/review-collaboration.md`
12. Should review events (assigned, commented, resolved, approved) trigger any notification
    channel? None exists today. `areas/review-collaboration.md`
13. Should the "every reviewer is also a commenter" invariant ever be allowed to break (e.g., a
    review-only, non-conversational role)? Currently enforced as a hard rule.
    `decisions/review-tier-gate.md`

### Documentation
14. Is the artifact register meant to eventually store the referenced files, or stay a
    pointer/register permanently? `areas/documentation.md`

### Cross-cutting
15. Is the override-downward permission rule (DEC-001, a project-specific grant replacing an
    inherited one even when it grants *less*) intuitive enough for administrators without a UI
    warning when it reduces someone's access? Frontend behaviour not traced.
    `decisions/permission-scope-resolution.md`

### Work: descriptions, comments and files (2026-12-20)
Q1–Q10 of `areas/work.md` (size wording, "File removed", older text, what only downloads, upload links,
what a pipeline or assistant may edit, the "watchers are notified" text, deleting an issue, recordings) and
Q1–Q2 of `areas/storage.md` (unsaved uploads in the totals, copied cases) are held in the guides.

## Known gaps in this pass (not open questions — just not re-derived from code this session)

- Dashboard (`DashboardController`), plan statistics, and the internals of classification-value
  reconciliation were described using the orientation cache's prior findings rather than
  independently re-read line-by-line. Flagged `#inferred` with their source in each area file.
- No cross-area conflict sweep (`interaction-map.md`) has been produced — that's
  `business-analyst`'s pass, not this one.
- ~~`work` module~~ → the boards, backlog, statuses and time of `work`, and `/reports`, are undocumented by design
  (see system-overview.md).
