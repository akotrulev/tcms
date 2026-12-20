# DEC-001 — Which permission a caller effectively holds on a project

**Created:** 2026-08-03 · **Owned by:** `ba-decision-table`
**Derived from:** code by `be-documenter` @ `93444b2` on 2026-08-03
**Last updated:** 2026-12-20 by ba-decision-table (documenter, plan 034)
**Derived from:** code by documenter @ `5639f258` on 2026-12-20 (the rows below)
**Area:** AREA-001 (Identity & Access); consumed by every other area's write gates

**Hit policy: First applicable, with union within a level** (not a simple DMN single-hit
table — the evaluator unions grants *within* a scope level, then lets a PROJECT-level grant
**override downward**, replacing rather than unioning, across levels).
`RoleGrantService.java:380-427` `#observed`; `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A1.1.

## Inputs

- Does the caller hold a SYSTEM-scope grant (Instance Admin)?
- Does the caller hold a COMPANY-scope grant (e.g. Company Admin) in this company?
- Does the caller hold a PROJECT-scope role **granted with no project** (company-wide,
  "inherited")?
- Does the caller hold a PROJECT-scope role **granted on this specific project**?

## Rule table

| R | SYSTEM grant | COMPANY grant | Company-wide PROJECT-scope grant | This-project grant | Effective permission on this project |
|---|:--:|:--:|:--:|:--:|---|
| R1 | ✓ | – | – | – | Everything (SYSTEM term is total) |
| R2 | – | ✓ | – | – | Everything COMPANY confers (e.g. Company Admin sees/edits every project) |
| R3 | – | – | none | none | Nothing (not even project visibility) |
| R4 | – | – | ✓ ~~(e.g. Test Lead)~~ → Member, the only one that can be | none | The inherited role's permissions apply as-is |
| R5 | – | – | ✓ Member | ✓ Manager or Member | **The project-specific grant wins outright — replaces, does not union.** ~~It can grant less~~ → with two roles, and Manager never company-wide, it never grants less |
| R6 | – | ✓ (e.g. Company Admin) | – | ✓ ~~(e.g. Viewer)~~ → Member | COMPANY-scope is **never overridden** downward — still full Company Admin access |

One direct grant per person or team per project, Manager to a person on one project only, and at least
one Manager per project (a removed member's grant is not counted): `#observed`,
`backend/src/Tcms.Identity/RoleGrantService.cs`, `RoleGrantRules.cs`. A token holds the owner's set
capped by the token role's set: `#observed`, `backend/src/Tcms.Identity/PermissionEvaluator.cs`.

`#observed`, `RoleGrantService.java:380-427`, cross-checked against
`docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A1.1's own worked table.

## Notes

- **The switch is "does a grant naming this project exist," never "what does it confer."** A
  role granting *nothing* would otherwise fail to override at all, and a check phrased as "are
  there project permissions" would silently union instead of replace.
  `RoleGrantService.java:415-427` `#observed`.
- **Holding every project through inheritance is not the same as company-level authority.** A
  ~~company-wide Test Lead~~ → Member on every project can read/edit every project's content and still cannot create a
  project or change company settings — those questions are answered from the SYSTEM/COMPANY
  terms only, never derived from "holds this on every project."
  `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A1.1 point 3, referenced directly
  (spec text, not independently re-derived from code line-by-line this session).
- **Company membership by itself (no grant at all) conveys authentication and zero project
  visibility** — R3 above is the default state of an ordinary new member. `#observed`,
  `ProjectMembershipService.java:14-57`.

## Open question

~~Does the override-downward behaviour (R5) need a warning?~~ → closed 2026-12-20: no role can
reduce another's reach.
