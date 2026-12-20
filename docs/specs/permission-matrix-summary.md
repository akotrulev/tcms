# Permission matrix — convenience copy

**Authoritative source is `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A3** — this is a
convenience copy, also in `README.md`. If they disagree the spec wins and the copies are the bug.
~~55 permissions~~ ~~56~~ ~~89~~ → **41 permissions since 2026-12-12 (plan 034), 11 of them
project keys.** The copies here and in `README.md` are compared with the spec's §A3, cell by cell and
both ways, by `packages/client/src/test/matrixCopies.test.ts`; the spec is compared with the seeded
rows by the backend's seed-data tests.

Roles are ordered least-permissioned first; rows run broadest-held to narrowest. `✓` granted ·
`—` not granted · anything else is a qualifier that narrows the grant.

`PROJECT` scope:

| Permission | Automation Service | Agent | Member | Manager | Company Admin | Instance Admin |
|---|:--:|:--:|:--:|:--:|:--:|:--:|
| `project:read` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `case:create` | quarantine only | ✓ | ✓ | ✓ | ✓ | ✓ |
| `result:submit` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `issue:write` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `project:contribute` | — | ✓ | ✓ | ✓ | ✓ | ✓ |
| `time:log` | — | ✓ | ✓ | ✓ | ✓ | ✓ |
| `project:settings` | — | — | — | ✓ | ✓ | ✓ |
| `project:members` | — | — | — | ✓ | ✓ | ✓ |
| `project:audit` | — | — | — | ✓ | ✓ | ✓ |
| `release:cut` | — | — | — | ✓ | ✓ | ✓ |
| `time:approve` | — | — | — | ✓ | ✓ | ✓ |

**A Manager is a Member plus five keys** — `project:settings`, `project:members`, `project:audit`,
`release:cut` and `time:approve`. **Agent equals Member**, so an assistant does Member work only,
whoever its owner is. The CI credential reaches four keys and nothing else; its `case:create` adds to
the quarantine folder only. What each key covers is in the roles spec §A3.

~~89 keys under Viewer, Test Engineer, Project Manager and Test Lead~~ → superseded 2026-12-12
(plan 034): 41 keys, 11 of them project keys, under Manager and Member. The old matrix and where each
old key went are in the roles spec §A8. Until plan 034's migration lands, a running server still
enforces the old matrix.

`COMPANY` scope — answered from the SYSTEM + COMPANY terms only, so a PROJECT-scope role contributes
nothing here. `company:read` reaches every member through the non-assignable **Company Member**
baseline role (`V15`), not through the per-role grants. **Account Manager and Finance** are
`COMPANY`-scope roles that hold no project key, deliberately: at this scope one would open every
project in the company, present and future.

| Permission | Every member | Account Manager | Finance | Company Admin | Instance Admin |
|---|:--:|:--:|:--:|:--:|:--:|
| `company:read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `client:read` | — | ✓ | ✓ | ✓ | ✓ |
| `staffing:directory` | — | ✓ | ✓ | ✓ | ✓ |
| `client:create` · `client:edit` · `client:delete` · `staffing:profile` · `staffing:absence` | — | ✓ | — | ✓ | ✓ |
| `ratecard:read` · `ratecard:manage` · `billing:read` · `billing:budget` · `billing:expense` · `billing:invoice` · `billing:issue` | — | — | ✓ | ✓ | ✓ |
| `company:settings` · `company:members` · `company:teams` · `company:vocabulary` · `company:idp` | — | — | — | ✓ | ✓ |
| `project:create` · `token:issue` · `audit:view` | — | — | — | ✓ | ✓ |

`SYSTEM` scope, Instance Admin only: `company:create` · `company:delete` · `company:suspend` ·
`user:manage` · `role:manage` · `system:settings` · `instance:audit`.

What changes how the tables read:

- ~~**The six are the complete role set**~~ ~~→ **nine since `V2` (2026-08-30)**~~ → **six roles and
  two credential kinds since 2026-12-12 (plan 034)**: Manager, Member, Company Admin, Account Manager,
  Finance and Instance Admin, plus `Agent` (an assistant's token) and `Automation Service` (a CI
  token). Seeded and immutable — **no custom roles, not even clone-and-edit**.
- **`Company Member` is a row that is none of those**: exactly `company:read`, granted automatically
  on joining, filtered out of `GET /roles`, refused by `POST /role-assignments`.
- **The two credential roles are `assignable = false`** and are listed by `GET /roles` and carried by
  tokens. An `Agent` token must carry an expiry. **Non-assignable is not "non-revocable"**:
  `RoleGrantService` refuses a revoke for `Company Member` alone, and only the grant path reads the
  flag.
- **Grant rules:** one direct grant per person or team per project; Manager goes to a person on one
  project only; a project keeps at least one Manager (removal from the company excepted); Member is the
  only role held company-wide, as Member on every project. There is no default project role.
- **An API token never confers its own permissions.** It *caps* its owner's:
  `evaluate(ownerId, projectId) ∩ permissionsOf(token.roleId) ∩ [the token's project]` — intersection,
  never union, so a token can exceed neither its role nor its owner, and demoting a person shrinks
  every token they issued.
- **No grant carries any qualifier** — every row of `role_permission.qualifier` is `'ALL'`. The
  mechanism is kept deliberately unpopulated: the qualifier is *data*, so deleting it would make a
  future qualified grant fail **open**. Read roles spec §A5 before proposing deletion.
- **A delete by an assistant is gated by a consent prompt in the MCP server**, which binds that
  transport only; the same token deletes over `curl` with nobody to ask (roles spec §A6a).
- ~~**`case:comment` is one key covering cases, suites and plans**, and resolving a thread costs the
  subject's `*:review`~~ → superseded 2026-12-12: commenting, reviewing and approving are all
  `project:contribute`.
- **Author-cannot-approve-own-work defaults on**, and since Members approve it is what keeps a sign-off
  a second person's.
