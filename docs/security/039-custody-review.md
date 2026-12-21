# 039 — Connect AI: custody and gateway security review (2026-12-22)

Task S1 of `docs/plans/039-connect-ai.md`; Anvil's H10 review. Scope: custody, the assistant credential and
the gateway secret, the gateway's routes, the edge, and the path of a person's and a project's model key.
Questions: `docs/test-plans/039-connect-ai.md` §10.13, `TP-206`–`TP-215`, and its OQ17, OQ19, OQ22.

**Verdict:** two high findings, both fixed here and proved. No critical. **No high or critical is open, so
none waits for the owner's acceptance.** The owner's sign-off of this review (`TP-229`) is still to come.

**Authorization:** none needed or used. Local containers, Testcontainers and stubs only; no vendor, no
public address, no deployed box.

## Findings

| # | Severity | OWASP | Finding | State |
|---|---|---|---|---|
| F1 | **High** | A09:2025, API8:2023 | The edge wrote a person's model key to its log | **Fixed** |
| F2 | **High** | A01:2025, API5:2023 (WSTG-ATHZ-03) | A token could mint itself a wider token that survived its revocation | **Fixed** |
| F3 | Medium | A06:2025 | "Read only" and "never deletes" hold in the gateway and MCP server, not in the API | Open, by design |
| F4 | Medium | A01:2025 | For an app's own URL scheme the consent page shows a host the app chose | Open |
| F5 | Medium | A04:2025 | The gateway secret opens every company's waiting job and its key | Open, by design |
| F6 | Medium | A07:2025 | Signing out everywhere or changing the password leaves AI credentials alive | Open |
| F7 | Medium | A02:2025 | The web app sends no Content-Security-Policy, and the model key is in browser storage | Open |
| F8 | Medium | LLM01 (accepted, plan D5) | Text in the product can instruct the model | Accepted by D5 |
| F9 | Low | A02:2025 | The rotation table said "restart", which keeps the old secret under Compose | **Fixed** |
| F10 | Low | A01:2025 | A token can still revoke its owner's other assistants (`DELETE /me/assistants/{id}`) | Open |
| F11 | Low | A06:2025 | The gateway accepts an assistant token bound to no project as consent proof | Open |

### F1 — the model key in the proxy's log (fixed)

Caddy logs a request's headers with every upstream error and redacts `Authorization` and `Cookie` only.
With the gateway unreachable, on `caddy:2.11.4` with `deploy/shanks/Caddyfile` and `TCMS_ASSIST_ROUTES=on`,
`POST /api/chat`, `/api/chat/key-test`, `/api/assist/jobs/{id}/run` and `/token` each answered `502` and
logged `"X-Model-Key":["<the key>"]`: 4 lines with the marker key. On the lab box that is the journal. It
breaks AC1.

**Fix:** a `log default` filter deleting `request>headers>X-Model-Key`. Same probe after it: 4 error lines,
0 with the key; `caddy validate` passes. `deploy/README.md` now says another proxy must do the same.
**Held by:** `packages/gateway/src/edge.test.ts` (a text check, not a running Caddy).

- A box gets the fix only when `deploy/shanks/install-caddy.sh` installs this file.
- A `log` block added to the site (access logs) needs the same filter, or it brings the key back.
- No key is known to have leaked: AI has not been switched on anywhere (plan O1).

### F2 — a token minting a wider token (fixed)

`POST /me/assistants` asked for authentication only and never looked at the calling token's project. A
token bound to one project, and a CI credential, got `201` for a new 90-day assistant token bound to none.
It reached everything its owner could at a Member's level, and revoking the parent did not stop it. The CI
credential is the realistic leak. It predates plan 039 (D16, "still open"); the plan makes assistant tokens
a thing people create for outside apps.

**Fix:** the operation needs a signed-in session (`RequireSession`); the contract declares `403`. The web
app, the consent page included, calls it with a session; the CLI, MCP server and gateway do not call it.
**Held by:** `CustodyReviewTests` (red before: `201` for both assistant tokens and CI).

**Check an installation that ran before this,** as a Postgres superuser (the app role sees no row without a
company). Every row is a token minted by a token; revoke what nobody recognises.

```sql
SELECT occurred_at, company_id, actor_user_id, actor_token_id, target_ids
  FROM audit_event WHERE action = 'api_token.issued' AND actor_token_id IS NOT NULL ORDER BY occurred_at;
```

### F3 — two limits that live in front of the API

The assistant token and the `at+assist` credential can write and delete over REST what a Member may (a
Manager's assistant deletes an issue: `CredentialReachTests`). "May only read" is the gateway's scope on
each tool; "never deletes" is the MCP server refusing a delete nobody can confirm. Both hold while the
credential stays where it is put: sealed in the gateway, sent only to the MCP server. An outside client
and a model never receive it (`TP-138`). A compromised gateway or MCP host is not held by either limit.
Closing it means scopes on the token row: a schema change, not this plan's.

### F4 — the host on the consent page

The redirect must match a registered one exactly, and PKCE `S256` is required, so a code cannot be sent to
an address the client did not register. Registration is open, though, and Anvil accepts any app scheme:
`evil://claude.ai/callback` shows as "claude.ai". Only an app installed on the person's machine can receive
it. Fix later by showing the scheme beside the host for anything but `https`. The page follows every scheme
but `javascript:`, `data:`, `vbscript:`, `blob:` and `file:` (`frontend/src/lib/leaveApp.ts`).

### F5 — what the gateway secret is worth

`POST /api/v1/assist/gateway/jobs/claim` answers a project's model key in clear and a server-agent
credential, for whichever company has work. The secret is therefore as sensitive as the database. It is
compared in constant time, has no default, is at least 32 characters and is not routed at the edge. The hop
is plain HTTP inside the compose network, and the backend is published on the host's loopback only. After a
suspected leak: change `TCMS_GATEWAY_SECRET` **and** have each Manager replace the project's key.

### F6 — what "sign out everywhere" does not reach

An `at+assist` credential is checked against its token row and its owner being active, not against the
session epoch, and its row is in no list. A stolen one lasts to the end of its 15 minutes; only
deactivating the account stops it sooner. An outside assistant's connection likewise survives a password
change until it is revoked under Account → Assistants.

### F7, F8, F10, F11

- **F7:** the key is in `sessionStorage`, or `localStorage` when asked (spec), readable by any script on the
  origin, and no CSP is sent. Answers render as text, so a model's output is not a route to it.
- **F8:** a card title can tell the model to read and repeat, or to change things. The limits are the
  credential's reach, the delete refusal, no write tool for `agent.check`, and answers rendered as text (no
  image or link that fetches). No evaluation suite (plan D5).
- **F10:** an availability nuisance, no new reach.
- **F11:** the consent page always picks a project; only the person themselves, scripting the approval, can
  connect their own outside app with a token that has none. That breaks AC21's "picks one project" for
  nobody but them.

## What no tool may do

Anvil's custody asks the host to state this. The gateway holds an assistant token with its owner's
Member-level rights, and no tool behind it may:

| No tool may | Held by |
|---|---|
| delete anything | the MCP server's refusal (F3) |
| write at all under a read-only grant | the gateway's `write` scope (F3) |
| mint a credential or open a session | API: `RequireSession` on `/me/assistants` (F2) and `/assist/sessions`; no tool exists |
| change a password, a sign-in method or end sessions | API: `RequireSession`; no tool exists |
| claim an AI job or set up a server agent | API: `RequireSession` on claim, `project:settings` on the agent; no tool exists |
| change project settings or people, read the audit trail, approve time | API: the token is capped at Member's keys |
| read or change billing, rate cards or the staffing directory | API: the same cap (the tools exist and answer `403`) |
| reach another project (project-bound) or another company | API: the token's project pin, company context and RLS |
| hand the client the session or the assistant token | the gateway issues its own opaque tokens |

## The test plan's questions

| Row | Answer |
|---|---|
| `TP-206` stolen 15-minute credential | Member reach in its project (all the person's projects when opened outside one). Cannot mint, open or refresh a session, claim a job or change settings. Dies with its row, its expiry or its owner's deactivation; not with a sign-out (F6). Can delete over REST (F3). |
| `TP-207` gateway secret at the edge | `/api/v1/assist/gateway/*` answers `404` with routes on and off: double slashes, mixed case, percent-encoding, `%2F`, dot segments, query. `;x`, `%5C`, `%00` and the bare prefix reach the API, where no route matches them. `/healthz` `404`. No client source names the secret. Rotation by restart was not exercised (F9). |
| `TP-208` open redirect | Exact match, `redirect_uri` repeated at `/token`, `S256` only, `state` returned, `javascript:`/`data:`/`file:` refused at registration and again by the page. F4. |
| `TP-209` session or another person's token as proof | Both refused, nothing sealed (`TP-139`): `prove` accepts only what `/me/assistants/current` accepts, and it must name the signed-in person. |
| `TP-210` keys and tokens in logs and spans | Edge: F1. Gateway: its logger gets codes and ids, its spans carry `payer` and `outcome`; the run's summary has the key scrubbed. API: no secret is in a URL of this feature; claim responses are not logged. Not checked here: a live OTLP export (G1's `TP-223`). An upload link's secret is in its path and Caddy logs paths on errors (plan 035, not this plan's). |
| `TP-211` another company or project | 51 tools; only `tcms_read_staffing`, `tcms_read_billing`, `tcms_write_billing` take `project`, and a Member's keys open none of them. Ids of another project are refused by the API. `TCMS_PROJECT` is unset in both compose files. |
| `TP-212` the gateway's database role | No privilege on any table, view or definer function outside `gateway` (`GatewayRoleTests`, on the migrated schema). |
| `TP-213` instructions inside data | F8, F3. |
| `TP-214` browser-facing chat | No cookie authenticates: the session is a bearer the page attaches, so there is no CSRF. CORS answers the web origin only and another `Origin` is `403`. A project the person cannot read is `404`. The 20-a-minute count is per person **and** project, so someone in several projects gets 20 in each. |
| `TP-215` Anvil 0.1.0 | 17 `@akotrulev/*` entries, all `0.1.0` exactly, all with `sha512` integrity from GitHub Packages; `npm audit --omit=dev` reports 0. One install script in the tree (`fsevents`, macOS), so little can read the build token. Licence PolyForm Noncommercial: commercial use needs the owner's grant. Custody has met no real upstream (Anvil's own note); this review is the H10 it asks for. |

## The test plan's open questions

- **OQ17, the edge rules:** run here under Caddy (above), with stubs on 8080 and 8787. The `404`s and the log
  filter are now also held by `edge.test.ts`; that the gateway's paths are routed is still only G1's walk.
- **OQ19, telling an AI row apart:** AC5 holds: a person's own click has no `actorTokenId`, an AI's has one.
  *Which* kind of token it was is not in the audit response (`api_token.purpose` only), and claim, cancel and
  retry write no audit row (plan D22). Not a security defect.
- **OQ22, read only is the gateway's:** yes, and so is never deleting (F3). Acceptable while the token stays in
  the gateway and MCP host; say so to whoever operates them.

## Not covered

No active scan or penetration test; no real vendor, real outside client or deployed box; no running OTLP or
Loki sweep; Anvil's internals were read only where a route's behaviour was in question; a Hetzner-style proxy
other than `deploy/shanks/Caddyfile` does not exist in the repository and was not reviewed.

## Sign-off

| Who | What | Date |
|---|---|---|
| `qa-security` (S1) | reviewed; F1, F2, F9 fixed | 2026-12-22 |
| Owner | _pending (`TP-229`)_ | |
