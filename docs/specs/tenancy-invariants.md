# Tenancy invariants

`company_id UUID NOT NULL` on every company-owned table, including join tables and version tables
(where it is actually forgotten), leading every composite index and every previously-global
uniqueness constraint. Enforcement is mechanical, in three layers:

1. **`SchemaConventionTests`** (`backend/tests/Tcms.IntegrationTests/Schema/`) — asserts the rule over
   every table not on the ERD §0.1 exception list, which it reads from the ERD itself, so a new table
   fails the suite until it complies. Adding to the exception list requires a decision. The suite runs
   nightly and on demand, not per push.
2. **`CompanyContext`** (`backend/src/Tcms.Tenancy/`) — a DI-scoped service, set **once** per scope by
   `EnterCompany(id)` or `EnterInstance()`; a second call throws, so a company cannot change under a
   running unit of work. Deliberately **not** an `AsyncLocal`, which would flow into child tasks.
   Populated from the authenticated session or API token — **never** from a request parameter,
   header, or path segment.
3. **`CompanyConnectionInterceptor`** — sets the `app.current_company` GUC on *every* connection
   `TcmsDbContext` opens, not just for web requests: the scope's company, or `''` for the instance
   scope. Above it, every `ICompanyOwned` entity carries the `company` query filter. Below it,
   Postgres RLS with `FORCE ROW LEVEL SECURITY` is the backstop; the app connects as an unprivileged
   role (`tcms_app`) that owns nothing and holds no `BYPASSRLS`.

**Neither role in the test harness is a superuser either**: `PostgresFixture` runs
`deploy/postgres/initdb/10-tcms-roles.sql` and then migrates as `tcms_owner`, mirroring the
deployment's ordering, and `PrivilegeSplitTests` pins the split. The container's superuser is used
only for ground truth in assertions. A suite that migrated as a superuser proves nothing — the Java
had one, and that is precisely how a zero-rows-in-production defect got past 171 green tests.
**The split is a deployment concern, not a test fixture**: the same script creates both roles for
compose and the hosts, the `migrate` verb and the owner verbs get `ConnectionStrings__Owner`, and the
serving process gets `ConnectionStrings__App` only. Collapsing them into one role is the tempting
simplification and it hands the application `DROP POLICY` on every protected table.

Two RLS traps, both silent when wrong: the owner bypasses plain `ENABLE` (hence `FORCE`), and an
unset GUC must yield **zero** rows, not all rows — `company_id = NULL` is never true. **There are two
spellings of "unset" and only one is NULL:** a GUC that was never set reads NULL, but once
`set_config` has run on a session its reset value is `''` for the rest of that session, so a *pooled*
connection can be in the second state, and the instance scope writes `''` on purpose. The policy
wraps the read in `nullif(…, '')` for exactly this; without it such a query raises
`invalid input syntax for type uuid` instead of returning nothing. `RlsIsolationTests` covers both
spellings and `SchemaConventionTests` pins the one predicate on all 109 policies; a green suite alone
does not.

**What must be answered before a company is known goes through a lookup**: an instance-level table that
holds a key and its `company_id` and nothing else (`api_token_lookup`, `github_hook_lookup`, and since
`V46` the three sign-in lookups). It only chooses which company to open; every other fact is read from
the policed row afterwards. Never loop over the companies in a request: the cost grows with the instance,
and before sign-in anybody can make it pay.

**A query from a scope with no company throws `CompanyContextMissingException`**, before any SQL runs.
The interceptor sets the company when a connection opens, so a read needs no transaction.
`RepositoryTransactionTests` pins both. Code that opens a connection from the data source directly,
without the interceptor, is still fail-closed by RLS: it reads zero rows.

Companies are created by exactly one path: `CompanyProvisioningService` (`Tcms.Provisioning`), driven
by the `provision-company` verb (`docker compose run --rm operator provision-company`). It is
idempotent — re-running is the supported way to top up a company after a release adds a vocabulary or
a display-key counter — and it never *updates*. It is the one caller of
`tcms_seed_company_defaults`; `tcms_seed_project_defaults` is called by it and by
`ProjectWriteService`, when a project is created.

Work outside a request is the other half. A new DI scope starts with **no** company, so work that
forgets one fails loudly. A job visits companies through `CompanyJobScope` (a fresh scope per
company, one at a time); the outbox dispatcher runs each message's handlers that way, under the
`CompanyId` of its envelope (`ICompanyScopedEvent`). Code that needs a second scope of its own opens it
through `ChildScopes`, already entered in a company or the instance: a read before authentication
(federated sign-in, invitation redemption), or one firing of a run schedule. A request gives its own
connection back before either opens a scope. `AsyncCompanyContextTests`
covers child tasks and the all-companies sweep.

## How long a connection is held

**An authenticated request keeps one pooled connection for its queries** (`RequestConnection`,
`backend/src/Tcms.Tenancy/Persistence/`). ~~The context opened and closed a connection around every
query outside a transaction, so each query cost a `set_config` and a pool reset of its own~~ →
superseded 2026-12-26. Isolation does not rest on the lifetime: the connection still opens through the
interceptor, a scope's company never changes, and Npgsql resets the session when the connection goes
back (`No Reset On Close` stays off). An anonymous request keeps nothing. Child scopes, jobs, the
outbox and the operator verbs open a connection per query, as before.

It is taken at the request's first command, not before, and **given back before anything slow that is
not the database**, after which the next command takes one again. The pool is 20 in production.

| Before this | Who releases |
|---|---|
| A call through `IHttpClientFactory` | a handler `AddTcmsTenancy` puts on every client |
| A read of the request body | the request's body stream |
| The response, a download included | `Response.OnStarting` |
| A child scope (`ChildScopes`, `CompanyJobScope`), which needs a second connection | the two classes |
| A DNS lookup, an LDAP bind, an SMTP session | `OutboundUrlGuard`, `ImportUrlGuard`, `LdapDirectory`, `SmtpRelay` |

No endpoint says anything, so there is nothing to forget on a new one. **A new way of waiting** (another
socket client, another `CreateScope`) calls `RequestConnection.ReleaseAsync()`;
`RequestConnectionSeamTests` fails on the constructions it knows.

**A transaction holds its connection whatever is released**, so a slow call inside one still holds it.
Two do: filing a tracker issue (`TrackerIssueService.FileAsync`, on purpose: a second request with the
same key waits on the first's row) and the invitation mail, sent after the commit and before the
transaction is disposed (`InvitationService`). `RequestConnectionTests` pins the rest over pools of one
and two connections.

## What this replaced

Superseded 2026-12-19 by the .NET backend (plan 033), struck through so the next reader does not think
it was never considered:

- ~~`SchemaConventionTest` · a `ThreadLocal` `CompanyContext` used as a scope guard, not
  `InheritableThreadLocal` · `CompanyAwareTransactionManager`, hooking `doBegin` so that the Hibernate
  filter and the GUC were set for every transaction~~ → the three layers above.
- ~~`IntegrationTestBase` created `tcms_owner` before Flyway from
  `src/test/resources/db/testinit/tcms-roles.sql`; `application.yml` gave Flyway its own
  `DB_MIGRATION_USER`~~ → `PostgresFixture` and the two connection strings.
- ~~`V4` added the `nullif(…, '')`~~ → it is part of `V1`'s policy loop.
- ~~**A repository interface must carry `@Transactional(readOnly = true)`**, because Spring Data gives
  a transaction only to inherited CRUD methods, and a method declared on the interface otherwise ran
  with no company and silently read zero rows~~ → there is no transaction to forget.
- ~~`java -jar tcms.jar provision-company`; only the provisioning service may call the two seed
  functions~~ → see the provisioning paragraph.
- ~~`CompanyContextTaskDecorator` cleared the context on every task and `CompanyScopedEvent` was the
  only thing a handler might re-establish from (`AsyncCompanyContextTest`)~~ → DI scopes.
