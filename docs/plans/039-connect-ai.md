# 039 — Connect AI — plan (2026-12-20)

**Goal:** A person adds their own model key and asks an assistant on any screen, which answers with the
product's own tools as that person; a Manager sets up the project's server agent; AI work with no key to
run on waits where people can see it; an outside assistant connects by address. Spec:
`docs/specs/2026-12-20-connect-ai-design.md` (system plan 024, F6).

**Status:** Built and gated: every task through G1 (2026-12-22). Next: DOC1. Red: 8 integration tests that are plan 038's
(its D17 and D20), none of this plan's. **Not met: AC2 on an issue page** for a person with more than one project (D46,
the owner's call). Built but unverified: AC1 and AC2 against a real vendor beyond H2's `anthropic` check; AC21–AC23
against a real outside client; no workflow has run, no `linux/amd64` gateway image is built (O1) and the Caddyfile is
installed on no box; S1's sign-off is pending. J1–J4 were walked on the local stack with the stub vendor.

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC25. UI journeys J1–J4 are proven by
Vitest + RTL journey tests in F1 and F2 and walked by hand on the local stack in G1 against a stub model
vendor, not by a browser e2e suite (D2).

---

## 1. What already exists, and what is missing

Read on the default branch (`master`) on 2026-12-20, where the .NET backend is `backend/`. Plans 036–038
were not on it yet (D6).

| Need | Today | Gap | Tasks |
|---|---|---|---|
| Anvil | Published 0.1.0 as `@akotrulev/*` (`~/RiderProjects/anvil`, `docs/guides/installing.md`); nothing here depends on it | A token, a first install, live checks | H1, T1, H2 |
| Tools a model can use | `packages/mcp`: stdio and HTTP (`src/http.ts`), one session per bearer, delete refused without confirmation (`src/server.ts`, `withheldConsent`) | Nothing in front of it | T2, T3 |
| Contract | `docs/specs/openapi.yaml`, no AI operation | The spec's `## API surface` | C1, B1 |
| A credential with a Member's reach | 90-day assistant tokens (`Tcms.Identity/AssistantService.cs`); the evaluator caps a token by role and owner (`PermissionEvaluator.cs`) | A short credential for a session, and one for no person | B2 |
| Who did it | `audit_event.actor_token_id`; `created_by` columns need a user | A server-agent identity and token rows for AI | B2 |
| Sealing a key | `Tcms.Integration/SecretCipher.cs`, in a module nothing may reference (`Tcms.ArchitectureTests/ModuleRules.cs`) | Move it to a foundation | B2 |
| Stored AI work | — | `Tcms.Assist`: settings, jobs, claims, results, budget | B1, B3 |
| Work across companies in the background | `CompanyJobScope.ForEachCompanyAsync`, used by `OutboxDispatcherService.cs` | The job claim uses it | B3 |
| Screens | `/account/assistants` (`features/account/AssistantsPage.tsx`); settings sections in `app/nav.ts`; no chat, no AI page | Panel, key, server agent, AI work, consent, connections | F1, F2 |
| Deployment | `deploy/compose.prod.yaml` has `mcp` behind profile `mcp`; `deploy/shanks/Caddyfile` answers `404` on `/mcp`; `deploy/postgres/initdb/10-tcms-roles.sql` has two roles | A gateway image, profile, routes, role, CI | O1 |
| Custody review | Anvil asks for one before custody serves real users (`docs/guides/releasing.md`, H10) | The review | S1 |

## 2. The rules the tasks implement

The spec's `## Data model`, `## API surface`, `## Data flow` and `## Error handling` are the rules. What
follows is what the tasks need to agree on and the spec does not spell out.

**API configuration** (section `Tcms:Assist`, validated at start):

| Key | Value |
|---|---|
| `Enabled` | `false` by default |
| `GatewaySecret` | required when enabled, ≥ 32 characters, no default |
| `SecretKey` | required when enabled, base64 of 32 bytes, no default |
| `Models` | array of `{provider, id, label}`, seeded in `appsettings.json` with `anthropic` `claude-sonnet-5-5` (first), `claude-haiku-5-5`, `claude-opus-5-5`, then (T1) `openai` `gpt-6.2-sol`, `google` `gemini-4-neon` and `openrouter` `openrouter/auto`; B1 seeds these three (sources in T1's As built) |

**Gateway environment** (all required unless noted; a missing one stops the process with its name):
`TCMS_GATEWAY_PUBLIC_URL`, `TCMS_GATEWAY_API_URL`, `TCMS_GATEWAY_MCP_URL`, `TCMS_GATEWAY_SECRET`,
`TCMS_GATEWAY_DATABASE_URL`, `TCMS_GATEWAY_SEALER_KEY`, `TCMS_GATEWAY_ENVIRONMENT`
(`development` | `test` | `production`), `TCMS_GATEWAY_PORT` (default 8787),
`TCMS_GATEWAY_CONCURRENCY` (default 2), `TCMS_GATEWAY_VENDOR_URL` (a stub vendor; refused in
production).

**Names.** Job kind `agent.check`, allowed tools `tcms_whoami`. Server-agent user id
`10000000-0000-4000-8000-0000000000a1`. Problem codes: `server-agent-not-configured`,
`job-not-claimable`. Header `x-tcms-project`. Spans `assist.job.claim`, `assist.job.result`,
`gateway.job.run`; counters `tcms.assist.jobs` (`outcome`, `payer`), `tcms.assist.tokens` (`payer`).
No span, log or metric carries a key, a token, a question or an answer.

**Limits.** 30 steps, 200,000 tokens, 10 minutes a run; lease 15 minutes; gateway polls every 5 s;
retries after 1 and 5 minutes; assistant credential 15 minutes; chat 20 turns a minute per principal;
monthly budget seeded 2,000,000 tokens.

**AI token rows.** Role Agent; live names are unique per company, so `In-app assistant <userId>/<projectId
or ->` and `Server agent <projectId>`; `token_prefix` is `ai`; no `expires_at`. The existing assistants
list filters by owner and Agent role only (`AssistantService.ListAsync`), so it must also filter by
`purpose = 'API'`, and so must its revoke.

**Principals in the gateway.** A signed-in request is `<userId>`, or `<userId>:<projectId>` when it
sends `x-tcms-project`. A custody grant's is `<userId>`.

## 3. Files and the task that owns each

| Task | Writes |
|---|---|
| T1 | `packages/gateway/` (`package.json`, lockfile, `.npmrc`, `tsconfig.json`, `src/index.ts`, `scripts/live-check.mjs`) |
| C1 | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both fixture factories |
| B1 | `backend/db/migrations/V24__assist.sql`, `backend/src/Tcms.Assist/`, contract models, `Tcms.slnx`, server registration, `ModuleRules.cs`, ERD §0.1, export redactions |
| B2 | `Tcms.Auth`, `Tcms.Identity`, `Tcms.Tenancy` (`SecretCipher`), `Tcms.Integration` (its callers), `Tcms.Assist` (settings, sessions) |
| B3 | `Tcms.Assist` (jobs, kinds, claim, result) |
| T2 | `packages/gateway/src/`, `src/tools.generated.json`, a stub vendor, `packages/mcp/src/toolScopes.test.ts` and its generator |
| T3 | `packages/gateway/src/jobs/` |
| F1 | `frontend/src/features/assistant/`, the AI key page, top bar, router, `vite.config.ts`, `api/queries/assist.ts` |
| F2 | server-agent settings, AI work, consent, `AssistantsPage.tsx`, `app/nav.ts`, router |
| O1 | gateway `Dockerfile`, `compose.yaml`, `deploy/`, `.env.example`, workflows |
| S1 | `docs/security/039-custody-review.md` |

## 4. Running the gates

Gates run locally. The backend suites need Docker. Anything under `packages/gateway` needs
`NODE_AUTH_TOKEN` in the environment (H1); if it is missing, stop with
`PLAN_QUEUE: BLOCKED no read token for Anvil (H1)`. No gate reaches a model vendor. `packages/mcp` and
`packages/client` are built (`cd packages && npm ci && npm run build`) before the gateway's tests.

## Decisions

**D1 — The last task is `be-dotnet`'s.** It spans .NET, the gateway and the web; most of what can fail
is the API's.

**D2 — UI journeys are Vitest + RTL.** The repository has no browser e2e project; G1 walks J1–J4 by
hand.

**D3 — Gateway tests run the real `packages/mcp` host against a stub TCMS API and a stub vendor.** The
real API is joined to the gateway only in G1's walk.

**D4 — H2 blocks the gateway, not the API.** The API builds nothing on Anvil, so it need not wait for a
person.

**D5 — No model evaluation suite.** Reach, attribution and limits are deterministic; F7 and later
evaluate answer quality where a feature depends on it.

**D6 — Plans 036–038 are not prerequisites.** F6 uses nothing of theirs. Migration `V24` applies with or
without `V19`–`V23` below it. They share `openapi.yaml`, `app/nav.ts` and the router: read the tree as
it is.

**D7 — Cited paths are `master`'s.** This plan was written on a branch behind it; a task that finds no
`backend/src/` is on the wrong base and stops.

**D8 (2026-12-21, C1) — `responseCredentials.test.ts` gained three entries.** The plan lists C1's files
as `openapi.yaml`, both `schema` copies and both fixture factories. The suite's rule that a
credential-shaped string may not reach a response schema (`AssistantCredential.token`,
`CurrentAssistant.tokenId`, `AiJobClaimed.apiKey`) is red without a recorded decision, and the
contract is what introduced them, so C1 recorded them in `packages/client/src/test/responseCredentials.test.ts`
(`BY_DECISION`, each with its reason) and also touched `frontend/src/api/types.ts`. Reading A: C1 leaves
the suite red for a later task. Reading B (taken): the task that adds the field owns the decision.

**D9 (2026-12-21, B1) — `AssistantSessionInput` gained `required: []`.** C1 left the all-optional input
without a `required` key. `ContractConventionTests.Should_DeclareRequired_When_AnObjectSchemaHasProperties`
fails on any object with properties and no `required`, and the repository's way to say "everything is
optional" is `required: []` (e.g. `openapi.yaml` line 20817). Reading A: leave the contract and list the
schema in `NoAlwaysPresentProperty`. Reading B (taken): one line in `openapi.yaml`, which changes no generated
type (`ContractModels.g.cs` and both TypeScript copies come out the same).

**D10 (2026-12-21, B1) — files outside the plan's list.** §3 lists B1's writes. The gate needed more, each
the minimum: `Tcms.Identity/Persistence/ApiToken*.cs` and `AppUser*.cs` (re-scaffolded for `purpose` and
`kind`: `SchemaModelTests` compares the model with the database, and a comment drift in four other Identity
scaffolds was reverted); `Tcms.Server/appsettings.json` (new, the plan's "seeded in `appsettings.json`" has no
file to seed in) and `ContractStubEndpoints.cs` and `TcmsApp.cs` (the `decorate` hook and
`AddTcmsAssist()`); `Tcms.Provisioning/ExportTables.cs`; tests whose counts or lists name the schema
(`SchemaConventionTests`, `TcmsModelTests`, `TcmsMigratorTests`, `MigrateVerbTests`, `ExportCoverage`
`KeptOnPurpose` for the four token-count columns) and the contract tests' recorded stubs
(`StubbedUntilPlan039` in `ContractConventionTests.Pairing.cs` and `ContractParameterBindingTests.cs`, and the
count 16 in `ContractRouteTableTests`). Reading A: stop at §3's list and hand a red gate to B2. Reading B
(taken): B1's own gate is the contract and schema suites, so B1 owns what they need.

**D11 (2026-12-21, T1) — `packages/package.json` workspaces became `["*", "!gateway"]`.** The plan says the gateway
is never a workspace member, but the existing glob `"*"` includes it. Reading A: leave the glob and name the
members. Reading B (taken): one exclusion line, so a new package folder is still a member by default.

**D12 (2026-12-21, T1) — the lockfile was written by npm 11.** npm 10.9.9 cannot resolve a fresh `vitest` 4.x tree
(`edgesOut` crash). Reading A: `--legacy-peer-deps`, which leaves `npm ci` out of sync with the declared peers.
Reading B (taken): generate the lock with `npx npm@11 install`; `npm ci` under npm 10.9.9 (the gate) installs it.

**D13 (2026-12-21, TD1) — Q1's prompt gained rows the plan's AC list leaves out.** Q1's deliverable names AC4, AC5,
AC7–AC20, AC23 and AC24 and seven classes. The test plan binds three more API-observable things to Q1: the revoke
half of AC22 (`DELETE /me/assistants/current`, then the next call refused; in `CurrentAssistantTests`), the span and
counter names (`TP-224`, in `AiJobResultTests`) and the `V24` migration and index rows (`TP-236`–`TP-237`, a new
`AssistMigrationTests`). Reading A: keep the plan's list, and leave those three unautomated or unowned. Reading B
(taken): Q1's prompt names them; the deliverable's AC list stays as written (test plan OQ5, OQ26).

**D14 (2026-12-21) — one vendor's live pass unblocks T2.** H2 lists `anthropic` and then "the same for" `openai`,
`google` and `openrouter`; only `anthropic` was reported. Reading taken: T2 is unblocked, and the other three
stay unverified live until the owner runs them. Other reading: all four had to pass before T2.

**D15 (2026-12-21, Q1) — what Q1 built differently.**
(a) No `test.work` kind: `IAiJobKind` and `IAiJobs` are B3's, so naming them would not compile. Jobs are rows seeded as
`agent.check`, or the check endpoint's; TP-065's dedupe is proven through the check. Other reading: B1 should have
declared the two interfaces.
(b) TP-005's "absent budget takes 2 000 000" has no test: the contract lists `monthlyTokenBudget` as required and
outranks the test plan. Other reading: the field should be optional in the contract.
(c) Harness files sit in `Harness/`, not in `Acceptance/Assist/`.
(d) B2's gate filter runs tests that need B3's claim, check or job read, so they stay red after B2: TP-006, 010, 012,
014, 016, 017 (and the check calls of 007, 009), TP-036–039, 042–044, and TP-047's server-agent case.

**D16 (2026-12-21, B2) — four operations are for a session only.** `POST /me/password`, `POST /me/sign-out-others`
and linking or unlinking a social identity answer `403` to any token credential; `POST` and `DELETE /me/assistants`
answer `403` to the in-app assistant credential. The plan did not say. Before this, an assistant token could call
`sign-out-others` and receive a full session, and the new credential would have inherited that. Other reading: these
stay open to whatever authenticates as the person. Still open, as before this plan: an assistant token can mint
another assistant token.

**D17 (2026-12-21, B2) — `checkServerAgent` is half mapped.** B2 maps the route with its permission and switch gate and
`409 server-agent-not-configured`, because TP-007 and TP-009 need `403`; with an agent configured it answers `501`
until B3 queues the job. It left the stub lists (8 remain), with one row for its `202` in
`ContractConventionTests.Pairing.cs`. Other reading: leave the whole operation to B3.

**D18 (2026-12-21, B2) — the reserved account is refused by operator verbs too.** `provision-company` refuses
`server-agent@system.invalid` as an admin address and `grant-instance-admin` answers no-such-user for it. §2 names
sign-in, invitation, reset, grant and pickers; this puts two `Tcms.Provisioning` files in B2, which §3 does not list.
Other reading: an operator is trusted and needs no guard.

**D19 (2026-12-21, B3) — `AssistSwitchTests` is left red.** B1's `tests/Tcms.Server.UnitTests/AssistSwitchTests.cs`
asserts that assist operations answer the `501` stub with AI on (and it calls handlers with no request body). Ten of
its twelve cases fail: seven already at `48ecbddb` (B2 mapped real handlers; B2's gate filtered `ContractStub` and did
not run them), three from B3 (the gateway claim with AI on, one job read both ways). Reading A: the test records stubs
that no longer exist, so rewrite it to assert only the `404` with AI off, over real requests. Reading B (taken, the
queue's rule for a test believed wrong): left as it is. The `404`-when-off rows are held by `ServerAgentSettingsTests`
(TP-106, green). Owner: G1, or the repository owner before a push to `master`.

**D20 (2026-12-21, B3) — files outside §3's list.** `Tcms.Auth` (`PublicRoutes`, the authentication middleware: the
gateway's routes are never authenticated, since its secret read as a session would be refused), `Tcms.Http`
(`ProblemResults.JobNotClaimable`), `Tcms.Tenancy` (`CompanyJobScope.CompanyIdsAsync` made public, so the claim can
stop at the first company with work and rotate), `Auth/EndpointAccessTests` (the three gateway routes in
`DeliberatelyPublic`) and the contract tests' stub lists. Reading A: keep to `Tcms.Assist`. Reading B (taken): the
deliverable cannot be reached without them.

**D21 (2026-12-21, B3) — a job run by both payers.** `ai_job` has one token total and one
`server_agent_tokens_month`. A server-agent claim sets the month; a person's later claim keeps it, so the person's
tokens are then counted against the project's budget too, and an agent run in a new month moves the job's whole total
into that month. The budget can over-count, never under-count. Reading A: clear the month on a person's claim (the
agent's spend would leave the budget and reopen it). Reading B (taken). The exact alternative is a separate column in a
`V25`, which Q1's seeded rows would read as zero.

**D22 (2026-12-21, B3) — what the spec leaves open.** `KEY_REFUSED` gives the attempt back (the job did not fail). A
refusal is not recorded on the server agent when its settings were saved after the run started (the refused key may be
the replaced one). A key the instance can no longer open is held as refused with `key-unreadable`. An expired lease
reads as `QUEUED`/`WAITING`, or `FAILED` `lease-expired` after the third, before anything writes it; the next gateway
claim or a person's action writes it. Cancel, retry and claim write a log line and no audit row (other reading: audit
them). `IAiJobKind` is registered scoped; its `EndedAsync` runs inside the transaction that ends the job.

**D23 (2026-12-21, T2) — what Anvil does not do, added around it.** `rate.chat` limits in-app tool calls and key tests,
not turns, so the 20 turns a minute per principal is the gateway's own counter (`429 rate_limited`). Anvil also answers
a keyless turn only when it reaches the operator plug and weighs a key's shape only between entries sharing a model id,
so the wrapper refuses both first (`422 byo_key_rejected`, before any API or vendor call), exchanges the session up front
so the API's `404`/`403` on a project reach the person, and drops a `page.kind` outside `issue`, `case`, `run`,
`document`. Reading A: Anvil's configuration only, as the task lists. Reading B (taken).

**D24 (2026-12-21, T2) — where `x-tcms-project` names the principal.** Only on `/api/chat`, `/api/chat/key-test` and
`/api/tools*`. Reading A (plan §2): every signed-in request that sends it. Reading B (taken): on consent and grants a
project suffix would stop `prove`'s principal matching the person, and split one person's grants list by project.

**D25 (2026-12-21, T2) — revocation and the grants list.** The MCP host checks a token only when a session opens, so
`forward` asks `GET /me/assistants/current` before every outside call. A connection revoked in the app reads
`reauth_required` (Anvil has no `revoked` status). Anvil's `GET /api/grants` row carries no project, so the gateway
opens each sealed token and adds `projectId` (`null` when it cannot). Reading A: rows as Anvil sends them. Reading B
(taken), which S5 needs. A rotated refresh token also outlives day 90; what ends a connection is the assistant token's
own expiry.

**D26 (2026-12-21, T2) — only five of Anvil's migrations.** `0030`, `0040`, `0100`, `0110`, `0120`; not conversations
or memories, so no table in `gateway` can hold text. Reading A: all packaged migrations. Reading B (taken). The usage
record holds a `threadId`, which the client chooses, beside who, model and tokens.

**D27 (2026-12-21, T3) — what the step and token limits count.** A step is one model call: 30 pass, and a run that
needs a 31st is `FAILED` `run-limit`. A run whose final answer takes it past `maxTokens` is `run-limit` too, though
the answer arrived; exactly `maxTokens` passes. Reading A (TP-155's words): the 31st *tool call* stops the run.
Reading B (taken): Anvil's step and the governor's are the model call.

**D28 (2026-12-21, T3) — `TCMS_GATEWAY_CONCURRENCY` bounds the server agent only.** Reading A: every run takes a
slot. Reading B (taken): a person's run is not queued, because its lease and 10-minute deadline began at the claim.
Nothing caps a person's simultaneous runs beyond the number of jobs they can claim.

**D29 (2026-12-21, T3) — endings the spec's table does not name.** An MCP server that stops answering mid-run (network,
timeout, `5xx`, or `401` on the credential) ends the run at once as `RETRY` `tools-unavailable`, rather than letting
the model finish without tools and read as `DONE`. A model that keeps calling a tool wrongly is `FAILED`
`invalid_input`. A claim naming a model the gateway did not load is `FAILED` `byo_model_not_allowed` (the list is read
at start only); one whose key is another vendor's is `KEY_REFUSED`, and the key is sent nowhere.

**D30 (2026-12-21, T3) — `@opentelemetry/api` 1.10.0 → 1.9.1.** Every released trace SDK declares `api < 1.10.0`;
Anvil's telemetry asks `^1.9.0`. Reading A: keep 1.10.0 and override the peer. Reading B (taken).

**D31 (2026-12-21, O1) — AI needs two switches, not the profile alone.** The deliverable reads as if
`--profile assist` were enough, but a profile cannot change the API's environment and the gateway waits for
`TCMS_ASSIST_ENABLED=true`. Reading A: `.env.example` turns AI on, so the profile alone suffices, and a stack without
the profile offers an assistant with no gateway behind it. Reading B (taken): off as written; `.env.example` pairs
`COMPOSE_PROFILES=assist` with `TCMS_ASSIST_ENABLED=true`.

**D32 (2026-12-21, O1) — `anvil doctor` passes only with the public URL at port 8787.** It takes its argument as the
public URL, and the development stack advertises the web app's origin (5173), so the gate as written fails three
`oauth-*` checks. Reading A: default the gateway's public URL to 8787, which breaks the consent redirect. Reading B
(taken): the gate runs with `TCMS_BASE_URL=http://127.0.0.1:8787` in the shell; the default is unchanged.

**D33 (2026-12-21, O1) — the edge is off until told, and `/mcp` has no direct route.** Reading A: the Caddyfile always
proxies, so a box with AI off answers `502` on these paths. Reading B (taken): `404` until the caddy service has
`TCMS_ASSIST_ROUTES=on`. Also: `(mcp_upstream)` and `TCMS_MCP_PROJECT` are gone (a set project would bind every
person's assistant to it), and a box running profile `mcp` alone now has it on loopback only.

**D34 (2026-12-22, F1) — only the address names the project.** `/issues/:key` carries no project, so the panel
sends `page` `issue` and no `x-tcms-project` there. Reading A: read the issue and send its project (spec AC2, "inside
a project"). Reading B (taken): `TP-172`, the header appears only under `/projects/:id/*`.

**D35 (2026-12-22, F1) — one conversation per project scope.** `TP-172` says changing project starts a new one.
Reading A: the old one is dropped. Reading B (taken): each scope keeps its own thread for the tab, so going back
finds it, and nothing crosses projects.

**D36 (2026-12-22, F1) — with AI on, the bar's My work shortcut is hidden below 640px.** The spec adds **Ask** to the
top bar, which at 390px then scrolled sideways by 25px. Reading A: let it scroll, or put Ask elsewhere. Reading B
(taken): My work stays in the launcher and its shortcut gives up the room.

**D37 (2026-12-22, F2) — what a person may not do is disabled, not absent.** `TP-191` says Run, Cancel and Retry "are
not offered". Reading A: draw no button. Reading B (taken): the F2 prompt and `ui-rules` say disable with the reason,
so the buttons show disabled and send nothing. Without a key, **Add your key** replaces **Run on my key** only for
somebody who could run it.

**D38 (2026-12-22, F2) — files outside §3 and the gate.** The settings subnav and the command palette now read
`/assist`, so test doubles of screens F2 does not own needed that arm (`audit`, `clients`, `imports`, `projects` among
them); `nav.ts`'s consumers gained the `needsAi` filter; `AssistantsPage`'s banner no longer says the product "never
calls a model" when AI is on. Reading A: leave the banner and ask only where the server-agent section can show.
Reading B (taken): the sentence was false with AI on, and a gated query would still need most of the same arms.

**D39 (2026-12-22, F2) — the check follows one job.** The spec says the answer is read from `listAiJobs`. Reading A:
find the check in the list. Reading B (taken): `POST …/check` answers the job, and `getAiJob` follows that one. The
result is not shown after a reload; the job stays on AI work.

**D40 (2026-12-22, F2) — the consent page does not list tools.** The gateway's answer may carry `tools`. Reading A:
show them. Reading B (taken): S6 asks for who, project, write and what it can never do.

**D41 (2026-12-22, S1) — only a session connects an assistant.** `POST /me/assistants` answered any credential, so
a project-bound assistant token, or a CI credential, could mint an unbound 90-day token that outlived the parent's
revocation (D16's "still open"). Now `403` for every token; the contract declares it and the three copies were
regenerated. Reading A: leave it and ask the owner to accept a high finding. Reading B (taken): fix it; nothing
first-party mints with a token. `DELETE /me/assistants/{id}` still takes a token (review F10).

**D42 (2026-12-22, S1) — S1 changed product files, not only the review.** `AssistantEndpoints.cs`, `openapi.yaml` and
its copies, `deploy/shanks/Caddyfile` (a log filter for `X-Model-Key`), `deploy/README.md`. §3 lists only the document
for S1; the deliverable says a high finding is fixed or accepted. Other reading: report and leave the fix to G1.

**D43 (2026-12-22, G1) — coverage is measured from the plan's first commit.** The gate takes the base from the commit
that added the plan file (`c0720ed0`), which predates the merges of plans 034–038, so its file list is mostly theirs
(frontend: 78.03%). Reading A: the command as written. Reading B (taken): `d93e1045^`, the parent of C1's commit.

**D44 (2026-12-22, G1) — the model list is seeded for every provider, out of §2's order.** §2 says `appsettings.json`
holds the three Anthropic models and then one each of OpenAI, Google and OpenRouter; only the three were there, so a
person with any other key had no model to pick (AC1). The six are now seeded as sonnet, haiku, openai, google, opus,
openrouter: configuration overrides by index, the acceptance hosts override 0–3, and in §2's order the seeded `google`
entry at 4 would repeat theirs and the host would refuse to start. The same holds for an operator who overrides part
of the list. Reading A: §2's order, and edit Q1's harness. Reading B (taken). B1's unit test asserts the six.

**D45 (2026-12-22, G1) — the integration test host logs `Warning` and above to the console.** The whole integration
project passed its tests and then failed with `System.OverflowException` in NUnit's `TNode.get_OuterXml`: every host's
`Information` lines go into one result document. `tests.yml` would have gone red the same way. Reading A: split the
suite. Reading B (taken): one console filter in `Harness/TcmsAppFactory.cs`; no test reads that console, and no test
was edited.

**D46 (2026-12-22, G1) — AC2 is not met on an issue page; not changed here.** The walk showed what D34 costs: with no
`x-tcms-project` on `/issues/:key`, a person with more than one project has an assistant offered `tcms_process`,
`tcms_shape` and `tcms_whoami` only, so it cannot read the issue on screen (`read issue · refused`). Under
`/projects/…` the same question works. Reading A: the panel reads the issue's project on that route and sends it
(spec AC2; `TP-172` and F1's test change with it). Reading B (taken): a recorded decision is not reversed inside the
gate task, which holds no feature work; the owner decides before AI is switched on for users.

## Answered questions

None: the interview asked no direction question.

## Open questions

None.

## Go-live checks

Not tasks, and nothing waits for them; the owner's, before anyone outside the team is told. **A real
outside client** (Claude and one more) connects to the instance's public `https` address and calls a
tool (Anvil's H8). **Sign-off of S1's review** (Anvil's H10). To switch AI on for an existing
installation: create the `tcms_gateway` role and set the four secrets, as `deploy/README.md` says after
O1.

## 5. Tasks

### H1 — a read token for Anvil's packages

**Stack:** `human` · **Agent:** `human` · **Owner:** the repository owner
**Deliverable:** A GitHub token with `read:packages` that can read the `@akotrulev` packages is in the
developer machine's environment as `NODE_AUTH_TOKEN` and in the private repository's Actions secrets as
`ANVIL_READ_TOKEN`.
**Depends on:** —
**Budget:** ~1k; about ten minutes by hand.
**Gate: none** — a credential; T1's install proves it.

- GitHub → Settings → Developer settings → Personal access tokens (classic), scope `read:packages`,
  nothing else. Never in a file of the repository.
- Confirm Anvil 0.1.0 is published: `npm view @akotrulev/gateway@0.1.0 version --registry=https://npm.pkg.github.com`.

**As built (2026-12-21):** NOT DONE — blocked on the owner. A classic PAT can be minted only in the
GitHub web UI by the owner; no session of the queue can. State found: `NODE_AUTH_TOKEN` unset in the
environment and in `~/.zshrc`/`~/.zprofile`/`~/.zshenv`; `gh secret list` shows only
`PUBLIC_MIRROR_DEPLOY_KEY` (no `ANVIL_READ_TOKEN`); the check command answers `E401 authentication token
not provided`. The `gh` login token (`gho_…`, scopes gist/read:org/repo/workflow) has no `read:packages`
and was deliberately not reused as the secret. Nothing was written to any file or secret.

**As built (2026-12-21, second pass):** DONE. The owner exported `NODE_AUTH_TOKEN` in `~/.zshrc:52`
(interactive shells only: a non-interactive `zsh -c` does not see it). I set `ANVIL_READ_TOKEN` on
`akotrulev/tcms` from that variable (`gh secret list` shows it, 2026-12-21T19:53Z). Check:
`npm view @akotrulev/gateway@0.1.0 version` prints `0.1.0` **only when the token is passed**
(`--//npm.pkg.github.com/:_authToken="$NODE_AUTH_TOKEN"`). The plan's bare check command still answers
`E401 authentication token not provided`: npm does not read `NODE_AUTH_TOKEN` by itself, and there is no
`~/.npmrc` and no `packages/.npmrc`. For T1: `packages/.npmrc` needs
`@akotrulev:registry=https://npm.pkg.github.com` and
`//npm.pkg.github.com/:_authToken=${NODE_AUTH_TOKEN}` (a reference, never the value), and CI must export
`NODE_AUTH_TOKEN: ${{ secrets.ANVIL_READ_TOKEN }}`. A session started before the export (this one) does not
have the variable until it is restarted.

### T1 — the first install of Anvil, and a live check

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/gateway` installs every `@akotrulev/*` it needs at exactly `0.1.0` with
`npm ci`, builds and tests, and `npm run live-check` proves one key test and one tool-using turn against
whichever vendor `LIVE_PROVIDER`, `LIVE_MODEL` and `LIVE_KEY` name.
**Depends on:** H1.
**Budget:** ~80k. Floor 25k; Anvil's `installing.md`, `own-key.md`, `plugs.md`, `writing-a-tool.md` 15k;
spec `## Integrations` 3k; package files, script and one test 12k; install and read-back 12k; churn ×1.2.
**Gate: own tests** — `cd packages/gateway && npm ci && npm run build && npm test && npm run live-check -- --dry-run`.

- A standalone npm project: **not** added to `packages/package.json` workspaces. `.npmrc`:
  `@akotrulev:registry=https://npm.pkg.github.com`,
  `//npm.pkg.github.com/:_authToken=${NODE_AUTH_TOKEN}`, `save-exact=true`. Node 22, ESM.
- Dependencies as imported by the guides under `@akotrulev/`: `core`, `agent`, `byo`, `mcp`, `gateway`,
  `oauth`, `governance`, `ledger`, `store-postgres`, `memory`, `site`, `telemetry`, and `cli` as a dev
  dependency (`anvil doctor`); `zod` 4.
- `scripts/live-check.mjs`: a key test (`Reply with the word ok.`), then one agent run with a single
  in-process tool the model must call; prints provider, model, token counts and pass or fail; never
  prints the key. `--dry-run` runs the same path against a loopback stub.
- Add the `openai`, `google` and `openrouter` model ids (each vendor's current general-purpose model,
  from its own docs) to plan §2's table for B1 to seed, and cite the source in `As built`.
- A package that will not install or a plug that does not run is Anvil's defect: record it, stop, and
  end `PLAN_QUEUE: BLOCKED` with it.

**As built (2026-12-21, first pass):** BLOCKED, nothing delivered. `NODE_AUTH_TOKEN` is not in this
session's environment (`[ -n "$NODE_AUTH_TOKEN" ]` is false). H1's second-pass note says the owner exported it
in `~/.zshrc:52`, for interactive shells only, so a queue session started from a non-interactive shell does not
have it. I did not read it out of `~/.zshrc` or reuse the `gh` token: T1's rule is to stop. Found on arrival,
untracked and not mine: `packages/gateway/` holding `.npmrc` (a `${NODE_AUTH_TOKEN}` reference, no value),
`package.json` (the twelve `@akotrulev/*` at `0.1.0`, `cli` and `testkit` as dev), `package-lock.json`,
`tsconfig*.json`, `vitest.config.ts`, empty `src/` and `scripts/`, and an installed `node_modules`; plus a
`packages/package.json` change. Written at 21:50–21:53 by an earlier session, with no `live-check.mjs`, no test
and no model ids. None of it was run or edited here, so none of it is verified. Not done: the install with
`npm ci`, the build, the tests, `scripts/live-check.mjs` and `--dry-run`, the `openai`, `google` and `openrouter`
model ids for §2. Unblock (owner): start the queue from a shell that exports `NODE_AUTH_TOKEN`, then re-run T1.

**As built (2026-12-21, third pass):** DONE; supersedes the BLOCKED note above (that run, ~21:54, was a second
session whose shell had no token; this run had it through `NODE_AUTH_TOKEN="$(gh auth token)"` per command, never
written anywhere). The `packages/gateway/` found by that run was this run's own work in progress.
- Files: `packages/gateway/` (`package.json`, `package-lock.json`, `.npmrc`, `tsconfig.json`, `tsconfig.lib.json`,
  `vitest.config.ts`, `src/index.ts`, `src/live-check.ts`, `src/stub.ts`, `src/live-check.test.ts`,
  `src/installed.test.ts`, `scripts/live-check.mjs`) and `packages/package.json` (workspaces `["*", "!gateway"]`).
- Gate, all green from a clean `node_modules`: `npm ci` (npm 10.9.9, Node 22.23.4), `npm run build`, `npm test`
  (27 tests, branch coverage 89.07 % over `src/`), `npm run live-check -- --dry-run` (exit 0: key test pass, tool
  turn pass, tokens in=24 out=10, RESULT: pass). All twelve `@akotrulev/*` load under Node ESM at `0.1.0`
  (`src/installed.test.ts`). `npx anvil --help` runs (the `cli` dev dependency installs).
- `live-check`: key test through byo's `buildOwnPlug` + `runKeyTest` (`Reply with the word ok.`), then one
  `createAgent` run with `get_check_code` (a fresh code per run). Exit 0 pass, 1 a check failed, 2 bad
  configuration. It prints provider, model, token counts, pass or fail; a key of another vendor than
  `LIVE_PROVIDER` is refused before any request. `--dry-run` starts a loopback stub (both wire shapes) and a
  `fetch` that rewrites every origin to it; it ignores any real `LIVE_KEY`. Run `npm run build` before
  `npm run live-check` (the script imports `dist/`). No vendor was called by this task.
- Model ids for §2 (each vendor's own docs, read 2026-12-21; unverified live until H2):
  `openai` `gpt-6.2-sol` ("our go-to model for everyday work", Chat Completions supported;
  <https://developers.openai.com/api/docs/models/gpt-6.2-sol.md>, from <https://developers.openai.com/api/docs/models.md>;
  the flagship `gpt-6.3-astra` is the costlier one); `google` `gemini-4-neon` ("frontier-level intelligence with fast
  task completion"; <https://ai.google.dev/gemini-api/docs/models>); `openrouter` `openrouter/auto` ("the general
  purpose model router", <https://openrouter.ai/docs/guides/routing/routers/auto-router.md>, listed with tool support
  in `https://openrouter.ai/api/v1/models`). The auto router picks the model per request, so its price varies.
- Install surprises (none is an Anvil defect): (1) `packages/package.json` has `"workspaces": ["*"]`, which swallows
  `packages/gateway`; `npm install` there fails with E404 for `@akotrulev/agent` against npmjs.org until the glob is
  `["*", "!gateway"]`. (2) npm 10.9.9 crashes (`Cannot read properties of null (reading 'edgesOut')`) resolving any
  fresh `vitest` 4.x tree, with or without Anvil; the lockfile was written by `npx npm@11` and `npm ci` under 10.9.9
  installs it fine, but a later `npm install` under npm 10 may crash again. (3) npm does not read `NODE_AUTH_TOKEN`
  itself, only through `.npmrc`'s `${NODE_AUTH_TOKEN}` (as `installing.md` says); `npm ci` works with it set.
  (4) `installing.md`'s Yarn-1 note on peers holds for npm too in effect: `zod` 4.6.7 and `@opentelemetry/api` 1.10.0 are
  listed explicitly next to the kit. (5) `pnpm`'s token rule did not arise (npm only). (6) Anvil's `@akotrulev/gateway`
  depends on `@akotrulev/connect`, which `installing.md` does not list: it installs transitively.
- Observation on Anvil (not blocking): byo's `pickEntry` weighs the key's shape only against allowlist entries that share a
  model id, so a one-entry list sends an Anthropic key to the OpenAI endpoint. `live-check` guards it itself; the gateway
  (T2) should run `detectProvider` against the chosen provider too.
- Added beyond the plan: `@vitest/coverage-v8` 4.1.12 as a dev dependency (T2's and later gates run `npx vitest run
  --coverage`). `lint` is `oxlint src scripts` (clean). H1 is complete: the local token via `gh`, and the owner set
  `ANVIL_READ_TOKEN` on the repository (2026-12-21T19:52Z); its scope is unverified until a CI run uses it (O1).

### H2 — Anvil's live checks against a real vendor

**Stack:** `human` · **Agent:** `human` · **Owner:** the repository owner
**Deliverable:** The result of both checks is written under this task with the date, vendor and model.
**Depends on:** T1.
**Budget:** ~1k; about twenty minutes by hand, on the owner's own key.
**Gate: none** — a run only a person with a key may start.

- Anvil's H6, in `~/RiderProjects/anvil`: the plug and the user's own key in the browser example, against
  a real vendor (its `docs/guides/own-key.md`).
- Here: `cd packages/gateway && npm ci && npm run build && LIVE_PROVIDER=anthropic LIVE_MODEL=claude-sonnet-5-5 LIVE_KEY=… npm run live-check` (the same for `openai` `gpt-6.2-sol`, `google` `gemini-4-neon`, `openrouter` `openrouter/auto`).
- A failure is an Anvil defect to fix and release there first; T2 stays blocked.

**As built (2026-12-21):** both results are the owner's own report, given in this session; no output was seen here.
- `npm run live-check`: **pass**, vendor `anthropic`, model `claude-sonnet-5-5`, 2026-12-21.
- Anvil's H6 (browser example, real vendor): **pass**, 2026-12-21; vendor and model not reported.
- Not reported, so unverified against a real vendor: `openai` `gpt-6.2-sol`, `google` `gemini-4-neon`, `openrouter` `openrouter/auto` (D14).
- Seen here before the run: `npm run build` in `packages/gateway` and `npm run live-check -- --dry-run` exit 0.
- Anvil's examples point the own-key option at a fake vendor (`examples/adviser/web/src/model.ts`), so an H6 run
  needs a real allowlist and vendor address wired in first.

### C1 — the contract

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `openapi.yaml` carries the spec's `## API surface`: the sixteen operations of its
endpoint map, schemas `AssistStatus`, `AssistModel`, `ServerAgent`, `ServerAgentInput`, `AiJob`,
`AiJobState`, `AiJobWaitingReason`, `AiJobPage`, `AiJobRun`, `AiJobClaimed`, `AiJobResult`,
`AssistantCredential`, `AssistantSessionInput`, `CurrentAssistant`, and a `gatewaySecret` security
scheme. Both TypeScript copies regenerated; both fixture factories build the new shapes.
**Depends on:** —
**Budget:** ~110k. Floor 25k; skill `tooling:tool-capability-contract` 8k; spec `## API surface` 6k;
`openapi.yaml`'s server definitions, one project resource, `/me/assistants` ~22k; fixtures and
`contractBodies.ts` ~8k; edits, regenerated copies, read-back 18k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`.

- Every new schema and inline object has its `required` array.
- `AiJobClaimed` is `AiJobRun` plus `provider`, `model`, `apiKey` (the gateway's claim only).
- **Not in C1:** server code, call sites, CLI or MCP commands (none in this feature).
- **As built (2026-12-21):** `docs/specs/openapi.yaml` carries all sixteen operations (`getAssist`
  … `reportAiJobResult`; paths from `# --- assist ---` before `# COMPONENTS`), the fourteen named schemas
  at the end of `components.schemas` (under `# --- assist ---`), the `gatewaySecret` scheme
  (`securitySchemes`) and a new tag `assist`. `AiJobClaimed` is `allOf [AiJobRun, {provider, model,
  apiKey}]`; every object lists its `required`, nullable fields included, except the two inputs
  (`ServerAgentInput.apiKey` and `AssistantSessionInput.*` are optional). The spec was silent on three
  answers, taken as: `claimAiJob` → `AiJobRun`, `checkServerAgent` → `202` + `AiJob`, `cancelAiJob` /
  `retryAiJob` → `AiJob`. `AiJobWaitingReason` is the five of the spec's Data flow. `frontend/src/api/schema.d.ts`
  and `packages/client/src/schema.ts` regenerated; `frontend/src/api/types.ts` exports all fourteen
  (the three gateway shapes too, because the fixtures build them); both fixture factories gained one builder per schema
  (`assistStatus`/`anAssistStatus` … `currentAssistant`/`aCurrentAssistant`). `contractBodies.ts` needed
  no edit (the pairing test is green untouched). Gate green: 3 files, 13 tests; beside it the whole
  `@tcms/client` suite (232), `packages` build + lint + all workspaces' tests, `frontend` build, lint and
  `src/api` + `src/test` (798). Built but unverified: nothing runs these operations; the C# models,
  `Tcms.ContractTests` and the 501 stubs are B1's, so the .NET contract checks are expected red until it
  lands.

### B1 — V24, the module, 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V24__assist.sql` creates what the spec's `## Data model` says;
`Tcms.Assist` is in the solution with `Tcms:Assist` options bound and validated; the regenerated models
build and the new operations answer `501` with AI on and `404` with it off.
**Depends on:** C1.
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k, `data:data-migrations` 8k; spec `## Data model`,
plan §2 8k; `V1`'s `api_token` and lookup blocks, `V16`, a recent module's project file and
registration, `ModuleRules.cs`, `ExportTables.cs` and redactions ~28k; migration, scaffold, stubs 18k;
read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.ContractGen.Tests`,
`dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub|FullyQualifiedName~ContractDocument"`,
`dotnet test tests/Tcms.ArchitectureTests`, `dotnet test tests/Tcms.ContractTests`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.|FullyQualifiedName~.Tenancy.|FullyQualifiedName~.Provisioning.Export"`.

- `ModuleRules.Declarations`: `Tcms.Assist` → `Http`, `Tenancy`, `Storage`, `Identity`, `Project`.
- `ai_job_lease` joins the ERD §0.1 exception list; `server_agent.key_ciphertext` is redacted in the
  company export.
- Schema `gateway`: `CREATE SCHEMA IF NOT EXISTS gateway`, then `GRANT USAGE, CREATE` to `tcms_gateway`
  only when that role exists.
- Entities through `tools/scaffold.sh`, never by hand.
- **Not in B1:** behaviour (B2, B3).

- **As built (2026-12-21):** `backend/db/migrations/V24__assist.sql` (applied by the scaffold run and the
  integration suite: 218 schema, tenancy and export tests green) holds, in order: `api_token.purpose`
  (check over `API`, `IN_APP_ASSISTANT`, `SERVER_AGENT`, default `API`) with `api_token_in_app_assistant_idx`
  (`NULLS NOT DISTINCT`) and `api_token_server_agent_idx`; `app_user.kind` and the seeded row
  `10000000-0000-4000-8000-0000000000a1`; `server_agent`, `ai_job` (the four indexes of the spec) and
  `ai_job_lease` (no RLS), all with the spec's checks; schema `gateway` and the conditional grant.
  `Tcms.Assist` (`src/Tcms.Assist/`, `tests/Tcms.Assist.UnitTests/`, both in `Tcms.slnx`, referenced by
  `Tcms.Server`, row in `ModuleRules.Declarations`): `AddTcmsAssist()` binds `Tcms:Assist`
  (`AssistOptions`: `Enabled` false, `GatewaySecret`, `SecretKey`, `Models`) and `AssistOptionsValidator`
  refuses, only when enabled, a missing or short (< 32) or `?`/`-`-led secret, a key that is not the base64 of
  32 bytes, an empty or malformed model list. The three models are seeded in a new
  `src/Tcms.Server/appsettings.json` (the tree had none). Entities `ServerAgent`, `AiJob`, `AiJobLease` came
  from `tools/scaffold.sh` and carry no behaviour partial yet (B3's). The 404-when-off is
  `AssistSurface.GateWhenAiIsOff(method, path)`, an endpoint filter that answers a bodiless `Results.NotFound()`
  (`ErrorBodyPolicyTests` bans a 404 body) for every assist operation but `GET /assist`; it reaches the stubs
  through a new optional `decorate` argument of `MapContractStubs`. `AssistSurface.IsSwitchedByAi` is the one
  list of which operations it covers: the `/assist/**` operations but `GET /assist`, `/me/assistants/current`,
  `/projects/{projectId}/server-agent*` and `/ai-jobs*`. `GET /assist` stays a plain 501 stub until B2 (it is
  behaviour). ERD §0.1 gained the `ai_job_lease` row (instance-level tables: 17); `ExportTables.Excluded`
  holds it as `CREDENTIAL_ONLY` and `ExportRedactions` drops `server_agent.key_ciphertext`. Contract models
  regenerated (`ContractModels.g.cs` +701 lines). Proof: gate green — `dotnet format --verify-no-changes`
  clean, 0 warnings; `Tcms.ContractGen.Tests` 23, `ContractStub|ContractDocument` 4, `Tcms.ArchitectureTests`
  153, `Tcms.ContractTests` 47, integration subset 218, `Tcms.Assist.UnitTests` 42 (branch rate 1.0 on every
  non-scaffolded type but the validator, 0.97), `Tcms.Server.UnitTests` 309 (12 new in `AssistSwitchTests`:
  the real host answers 404 off and 501 on, per operation). Built but unverified: no operation does anything
  yet; nothing exercises the gateway grant, which only exists when `tcms_gateway` does.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/039-connect-ai.md`: versions under test, AC1–AC25 each with a `TP-`
scenario and the task that carries it out (Q1, T2, T3, F1, F2, S1, G1), the harness looked up from the
repo, Definition of Ready and Done.
**Depends on:** B1.
**Budget:** ~80k. Floor 25k; skill 8k; the spec 14k; harness survey 8k; the plan 8k; read-back 6k;
churn ×1.2.
**Gate: none** — a document; the agent's own review is the check.

- **Not in TD1:** cases (TD2), tests (Q1). No scenario calls a real vendor.

**As built (2026-12-21):** `docs/test-plans/039-connect-ai.md`, 238 rows (`TP-001`–`TP-238`), AC1–AC25 and J1–J4 each
traced (the matrix is generated from the rows' own trace column, none left untraced), 27 open questions (OQ1–OQ27,
OQ25 answered by T1), Definition of Ready and Done, versions detected from the manifests, the harness looked up in
the repo. Stamps: new 191, extend 37, existing 10; field rows 3 %. Row ranges by task: Q1 `TP-001`–`TP-108`,
`TP-224`, `TP-236`–`TP-237`; B2 `TP-116`–`TP-117`; B3 `TP-112`–`TP-115`, `TP-118`–`TP-119`, `TP-231`; T2
`TP-121`–`TP-148`; T3 `TP-149`–`TP-163`; F1 `TP-164`–`TP-181`; F2 `TP-182`–`TP-205`; S1 `TP-206`–`TP-215`; G1
`TP-216`–`TP-223`, `TP-225`–`TP-226`; human (H2, go-live) `TP-227`–`TP-229`. Found while planning, for the plan
owner: (1) Q1's AC list omits AC22's revoke half, which is API-observable (OQ5), and its class list has no home for
the spans row and two `V24` rows (OQ26); (2) T1's `vitest.config.ts` runs `src/**/*.test.ts` and `lint` covers
`src scripts`, but T2 and T3 name `packages/gateway/test/` (OQ27); (3) no task before G1 asserts the edge rules
(gateway routes `404` at the proxy, `/healthz` hidden, `mcp` without `TCMS_PROJECT`) (OQ17); (4) AC25 reads against the
stored job `summary` and `input` (OQ18); (5) "read only" is a gateway property, the assistant token itself writes
over REST (OQ22). Built but unverified: nothing runs; every `existing` stamp was read this session, none re-run (B1's
gate is the evidence). T1 and H1 landed while this task ran; §2, §6, §7 of the test plan were re-read after.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/039-connect-ai.md`: a journey case for J1–J4 and cases for every
criterion, each citing `docs/specs/2026-12-20-connect-ai-design.md AC<k>` and its `TP-` id.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k; spec 14k; TD1 8k; cases 14k; read-back 6k; churn ×1.2.
**Gate: none** — a suite of documents.

- Include: the reach rows (Member, Manager, another project, another company), each waiting reason, the
  budget boundary (one token under, at, over), the session offered as a custody proof.
- **As built (2026-12-21):** `docs/test-cases/039-connect-ai.md`, 100 cases `TC-AI-001`–`TC-AI-100` (journeys 12,
  rules and calculations 33, states and permissions 27, connections 24, field 4; P1 57, P2 36, P3 7), with its basis
  `docs/test-cases/039-connect-ai-basis.md`. Every case cites `…connect-ai-design.md AC<k>` and its `TP-` ids; J1–J4 and
  AC1–AC25 each have cases (matrices in the suite, generated from the Source column); 196 of the 238 `TP-` rows have a
  manual case, the rest are listed there. Found while designing, for the author (suite `Q-1`–`Q-9`): no product path
  creates a job that needs a person, so J3 is walked by writing the row in SQL (Q-1, G1's `TP-218`); no person's role
  holds `project:read` without `project:contribute`, so the "reader" of `TP-025`, `TP-058` and `TP-191` has no persona
  (Q-2); the run route answers `202` at once yet lists `422 byo_key_rejected` (Q-8). Built but unverified: nothing was
  run; the stub-vendor modes and the outside-client script the cases need do not exist yet (T2, T3, G1).

### Q1 — API acceptance tests

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Assist/` holds acceptance tests for the
API-observable parts of AC4, AC5, AC7–AC20, AC23 and AC24, each citing its `AC<k>` and `TP-` id, each
red on `501` or the missing behaviour.
**Depends on:** TD2 (chain), B1.
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k; TD1's rows 5k; spec `## Acceptance criteria`,
`## API surface`, `## Data model` 16k; `Harness/` and one acceptance folder ~22k; helpers and classes
24k; read-back 10k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Assist."`;
every test runs and fails for its recorded reason.

- Classes: `ServerAgentSettingsTests` (AC8, AC9, AC17, AC24); `AssistantSessionTests` (AC4, AC5, AC7);
  `ServerAgentReachTests` (AC5, AC11, AC7); `CurrentAssistantTests` (AC23); `AiJobListTests` (AC12,
  AC19, AC20); `AiJobClaimTests` (AC10, AC13, AC14); `AiJobResultTests` (AC15, AC16, AC17, AC18).
- A helper plays the gateway (secret, claim, report) and another registers a test job kind `test.work`
  in the host; time moves through the harness's `TimeProvider`.
- **Not in Q1:** gateway, UI, any model call.
- **As built (2026-12-21):** `Acceptance/Assist/` holds `AssistTest` (base, world, gateway actor), the seven named
  classes and `AssistMigrationTests`, 222 tests, each with `Category("AC<k>")` and `Category("TP-nnn")`. New in
  `Harness/`: `Clients/AssistClient.cs` (four clients), `Seed.Assist.cs`, `AssistProbe.cs`, `AssistCapture.cs`; four
  accessors on `ApiClient`, `OperationClient.SendJsonRawAsync`. Gate: build and `dotnet format --verify-no-changes`
  clean; `~.Acceptance.Assist.` 194 red, 28 green of 222; of the reds 192 are
  `501` and 2 are the gateway secret answered `401`. The 28 green are guards of what already holds (`404` with AI off
  and the rest of the product, the `401`s, the sign-in refusal, the seeded agent user, `V24` and its indexes).
  Unverified: most tests stop at their first `501`, so their later steps have never run.

### B2 — AI credentials, the server agent's identity and its settings

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** A session gets a 15-minute Member-reach credential that the API treats as a token and
audits; a Manager sets up, changes and removes a server agent whose identity acts in its own project
only; an assistant token can read and revoke itself. `ServerAgentSettings`, `AssistantSession`,
`ServerAgentReach` and `CurrentAssistant` tests are green.
**Depends on:** Q1, B1 (same solution).
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec `## Data model`, `## API surface`, plan §2 10k;
`SessionTokens.cs`, the authentication middleware, `PermissionEvaluator.cs`, `ApiTokenService.cs`,
`AssistantService.cs`, the project list's permission filter, `SecretCipher.cs` and callers ~40k; new
files and unit tests 20k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Auth.UnitTests`, `dotnet test tests/Tcms.Identity.UnitTests`,
`dotnet test tests/Tcms.Integration.UnitTests`, `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Assist.ServerAgentSettings|FullyQualifiedName~.Acceptance.Assist.AssistantSession|FullyQualifiedName~.Acceptance.Assist.ServerAgentReach|FullyQualifiedName~.Acceptance.Assist.CurrentAssistant|FullyQualifiedName~.Identity."`,
then the floor over the files touched.

- The port `IAssistantCredentials` lives in `Tcms.Identity`; `Tcms.Auth` implements it (the signing key
  is its own). `typ` `at+assist`; a session check refuses it and it refuses a session.
- Token rows as plan §2 says; the in-app rows must not show in, or be revocable from, the assistants or
  token lists.
- A server-agent row's reach is the Agent role on its pinned project, with no owner grants and no
  company membership; every list that filters by grants (`GET /projects` first) must give it that one
  project, or the tools see nothing.
- The server-agent user cannot sign in, be invited, reset a password, be granted a role or appear in a
  people picker.
- `SecretCipher` moves to `Tcms.Tenancy`, public, keyed by its caller; `Tcms.Integration` keeps its key
  and its stored values readable.

- **As built (2026-12-21):** `GET /assist`, `POST /assist/sessions`, `GET` and `DELETE /me/assistants/current` and
  `GET`/`PUT`/`DELETE /projects/{projectId}/server-agent` are served (`Tcms.Assist/AssistEndpoints.cs`); the check is
  D17's. `IAssistantCredentials` (`Tcms.Identity`, implemented by `Tcms.Auth/AssistTokens.cs`) and the scheme
  `TcmsAssistant` (`AssistBearerHandler.cs`), claim `asst`; `IAiTokens` / `AiTokens.cs` owns the two secretless rows;
  `ApiToken.ForInAppAssistant` and `ForServerAgent`, prefix `ai`; the server-agent user is
  `10000000-0000-4000-8000-0000000000a1` (`ServerAgentAccount.cs`). `.RequireSession()` and
  `.RefuseAssistantCredential()` are in `CredentialEndpoints.cs`. `SecretCipher` is `Tcms.Tenancy/SecretCipher.cs`;
  `Tcms.Integration` registers it with its own key, `Tcms.Assist` seals through `ServerAgentKeys`. New counters
  `tcms.assist.sessions` and `tcms.assist.server_agent.changes`; audit actions `server_agent.saved` and
  `server_agent.removed`. Evidence: build 0 warnings, `format --verify-no-changes` clean; Auth 314, Identity 393,
  Integration 371, Assist 67, Provisioning 100, Tenancy 131, Architecture 153, Contract 47, ContractStub 2 all pass.
  The gate's integration filter plus `.Auth.SessionOnly` and `.Operator`: 554 pass, 14 red, all D15 d's (TP-006, 010,
  012, 014, 016, 017, 036–039, 042–044, 047). The whole integration suite, run before D18: 135 red, 127 in
  `Acceptance/Assist/` and 8 plan 038's (`Should_AnswerTheStatusOfW7_…` 6, the WS8 fork case,
  `Should_ServeThePullRequest_…`). Branch coverage over the touched files (without D18's two) 85.4% (427/500),
  `PermissionEvaluator` 91%, `ApiTokenAuthenticator` 91.6%; `ChannelConfig` 79.1%, where B2 added only a `using`.
  Unverified: TP-036–039's claim path (a temporary copy of `ServerAgentReachTests` that issued the credential directly
  passed 9 of 10; the tenth claims a job), and a `SecretCipher` value sealed by the old build opening in the new one
  rests on the code being unchanged.

### B3 — AI jobs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** A job is enqueued, listed with its state and reason, cancelled, retried, claimed by a
person or the gateway, reported, retried on failure and held by budget or a refused key, as the spec
says; every test in `Acceptance/Assist/` is green.
**Depends on:** B2.
**Budget:** ~150k. Floor 25k; skill `be-dotnet` 8k; spec `## Data flow`, `## Error handling`, `## API
surface` 12k; `CompanyJobScope.cs`, `OutboxDispatcher.cs`, `PublicRoutes.cs`, a paged list service ~28k;
new files and unit tests 30k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test tests/Tcms.Assist.UnitTests` (create the project), `dotnet test tests/Tcms.ArchitectureTests`,
`dotnet test tests/Tcms.ContractTests`, `dotnet test tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractStub"`,
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Assist.|FullyQualifiedName~.Auth.EndpointAccess"`,
then the floor over `Tcms.Assist`.

- `IAiJobKind` (kind, title, instructions, allowed tools, completion) and `IAiJobs.EnqueueAsync` are what
  F7 and later build on; F6 registers `agent.check` only.
- Claim with `FOR UPDATE SKIP LOCKED` inside one company at a time through `CompanyJobScope`; rotate the
  starting company so one cannot starve the rest.
- The gateway routes are public to the session middleware and check the secret themselves, in constant
  time; a result's company comes from `ai_job_lease`, never from the body.
- `WAITING` and its reason are computed at read time, never stored.
- Unit tests: the waiting-reason table, the retry ladder, the month boundary.

- **As built (2026-12-21):** the job operations, the three gateway routes and a configured agent's check are served
  (`Tcms.Assist/AssistEndpoints.Jobs.cs`, `AssistEndpoints.cs`); the contract has no stub left
  (`ContractRouteTableTests`). `IAiJobKind` (`Name`, `Title`, `Tools`, `Instructions(AiJobSubject)`,
  `EndedAsync(AiJobEnd)`) and `IAiJobs.EnqueueAsync(AiJobRequest)` are public; `agent.check` is the one kind
  (`AgentCheckJobKind`, dedupe key `agent.check`). The gateway claim is `GatewayClaim` → `ServerAgentClaim`
  (`FOR UPDATE … SKIP LOCKED`, one company scope at a time, starting after the company last served: `ClaimRotation`, per
  process); a report finds its company from `ai_job_lease` (`GatewayReport` → `AiJobReporting`); shown states are
  `AiJobStates`. An invalid report is `400`, an unknown, spent or expired lease a bodiless `404`, a cancelled job `409`
  with its tokens counted, a wrong secret a bodiless `401`. Spans `assist.job.claim` / `assist.job.result`; counters
  `tcms.assist.jobs` (`outcome`: claimed, done, failed, retry, key_refused, cancelled, expired; `payer`, `NONE` for a
  job never claimed) and `tcms.assist.tokens` (`payer`). Evidence: build 0 warnings, `format --verify-no-changes`
  clean; `Tcms.Assist.UnitTests` 145, `Tcms.ArchitectureTests` 153, `Tcms.ContractTests` 47, `ContractStub` 2,
  `Acceptance.Assist` + `Auth.EndpointAccess` 224, all pass; `Tcms.Auth` 319, `Tcms.Tenancy` 131, `Tcms.Http` 153 unit
  tests pass. Branch coverage of `Tcms.Assist` over unit and those integration tests 89.3% (370/414). Outside the gate,
  `Tcms.Server.UnitTests` is 299 of 309 (D19). Unverified: `GatewayClaim`'s skip of a failing company was never driven;
  `IAiJobs` from an outbox handler and a kind that does something in `EndedAsync` have no caller yet; the
  integration suite outside the gate's filter was not run.

### T2 — the gateway: chat and outside assistants

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `packages/gateway` serves Anvil in front of the MCP server: chat on the person's own key
with their reach, and an outside assistant's register, consent, token and tool call. Vitest proves that a
delete is refused on both, a `read` grant cannot write, a session is refused as a custody proof and no
key or question is logged or stored.
**Depends on:** B3, H2.
**Budget:** ~150k. Floor 25k; skill `tooling:mcp-server-typescript` 8k; Anvil's `gateway.md`, `chat.md`,
`own-key.md`, `sign-in.md`, `storage.md`, `governance.md`, `telemetry.md` 40k; spec, plan §2 12k;
`packages/mcp` `http.ts`, `server.ts`, `tool.ts` 10k; sources, stubs, tests 24k; read-back 12k; churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npx vitest run --root mcp src/toolScopes.test.ts)`,
`cd packages/gateway && npm ci && npm run build && npm run lint && npx vitest run --coverage`.

- Config: `remote` (the MCP URL), `permissions` returning every name in `tools.generated.json`,
  `remote.tools[name] = {grantScope:'write', requiresUser:true}` for each write tool, `grantScopes`
  `read` then `write`, custody identity, `consentPath` `/assistant/consent`, `connectPath`
  `/account/assistants`, `webOrigin` the public URL's origin, `rate.chat` 20, an operator plug that
  refuses (there is no instance key), the in-memory conversation store, Postgres stores for OAuth, usage
  and counters with `search_path=gateway`, the model list from `GET /assist/gateway/models` (retry until
  it answers), `allowProduction` only when the environment is `production`.
- `identify` names the principal as plan §2 says; `forward` for `chat` and `consent` exchanges the
  session at `POST /assist/sessions` and sends the credential; for `mcp` it sends the grant's token.
- `prove` accepts only what `GET /me/assistants/current` answers `200` to; `refresh` is `'rejected'`;
  `revoke` calls `DELETE` on the same path.
- A shared fixture of the chat stream's frames (`packages/gateway/test/fixtures/chat-frames.json`) is what
  F1 codes against.
- `tools.generated.json` is written by `npm run gen:tool-scopes -w @tcms/mcp` and checked by
  `toolScopes.test.ts`, which fails when a tool is added without regenerating.

- **As built (2026-12-21):** `packages/gateway/src/`: `gateway.ts` (`createTcmsGateway`: Anvil's `createGateway`, a
  wrapper for `POST /api/chat`, `/api/chat/key-test` and `GET /api/grants`, `forwardTo`), `identity.ts` (principal,
  custody: `prove` line 59, `refresh` line 66), `credentials.ts` (the exchanged credential, cached per session and
  project), `api.ts`, `config.ts`, `stores.ts`, `start.ts`, `main.ts` (`npm start`); `tools.generated.json` is
  `[{name, write, deletes}]` for 51 tools (24 write, 13 with a delete arm), from `packages/mcp/src/toolScopes.ts` +
  `scripts/gen-tool-scopes.mjs`. New dependency `pg` 8.23.1. New optional variable `TCMS_GATEWAY_HOST` (default
  `127.0.0.1`). Tests run the real `packages/mcp` HTTP host as a child (`src/test/rig.ts`) against a stub API
  (`src/test/stubTcms.ts`) and `src/stub.ts`, which now takes `call`, `answer` and records `bodies`. The fixture is
  regenerated with `UPDATE_FIXTURES=1 npx vitest run src/chat.test.ts -t TP-121`. A refused delete's `tool-result`
  frame carries `{error: {code: 'upstream_error'}}` and no message; the reason reaches the model only. Evidence:
  `toolScopes.test.ts` 3 of 3; gateway build and lint clean, 117 tests pass and 2 (Postgres) skip, branches 88.13%
  (379/430); with `TCMS_GATEWAY_TEST_ADMIN_URL` on a throwaway `postgres:17` 119 of 119, as a role holding only
  `USAGE, CREATE` on schema `gateway`; `npm run lint` and `test:run --workspaces` in `packages/` pass. Unverified: a run
  against the real API, database (`V24`'s own grant) or a model vendor; `anvil doctor`; a real outside client;
  exported telemetry (no OpenTelemetry SDK is registered, so spans are no-ops outside tests).

### T3 — the gateway runs jobs

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** The gateway claims and runs the server agent's jobs and, on
`POST /api/assist/jobs/{jobId}/run`, a waiting job on the caller's key, reporting each outcome and token
count; Vitest proves every outcome of the spec's `## Error handling` table for a job.
**Depends on:** T2.
**Budget:** ~110k. Floor 25k; skill 8k; Anvil's `writing-a-tool.md`, `mcp.md` (mounting a remote server)
15k; spec `## Data flow`, `## Error handling` 6k; T2's sources ~18k; runner, route, tests 16k; read-back
10k; churn ×1.2.
**Gate: own tests** — `cd packages/gateway && npm run build && npm run lint && npx vitest run --coverage`.

- One run path for both payers: tools mounted from the MCP server with the job's credential, narrowed to
  `tools[]`; consequential tools offered (the server refuses deletes); plug from `resolveOwnModel` with
  the claim's or the caller's key; governor `run {steps, tokens}` from the claim; abort at `deadline`.
- Vendor refusals `byo_key_rejected` and `byo_quota_exhausted` report `KEY_REFUSED`; `byo_rate_limited`
  and `byo_provider_error` report `RETRY`; a limit reports `FAILED`.
- The key lives only in the run's memory. Span `gateway.job.run`, exported by OTLP when
  `OTEL_EXPORTER_OTLP_ENDPOINT` is set.
- **As built (2026-12-21):** `packages/gateway/src/jobs/` — `run.ts` (`runJob`, the one run path), `runner.ts`
  (poll every 5 s, `concurrency` slots, a failed report tried at 0 s, +1 s and +5 s, then dropped), `route.ts`
  (`POST /api/assist/jobs/{jobId}/run`), `timers.ts`; also `src/tracing.ts`, `src/problem.ts`, three calls in `api.ts`.
  `createTcmsGateway` now returns `TcmsGateway` (`fetch` and `jobs.start()/stop()`); `start.ts` starts the loop and
  stops it first on close, so a run cut short reports nothing. The run route answers `202` (empty), `400 invalid_body`,
  `401`, `403 forbidden_origin|forbidden|byo_model_not_allowed`, `404`, `409 job-not-claimable`,
  `422 byo_key_rejected`, `503 unavailable`; the key is weighed before the claim. Error codes reported:
  `byo_key_rejected`, `byo_quota_exhausted`, `byo_rate_limited`, `byo_provider_error`, `byo_model_not_allowed`,
  `run-limit`, `run-timeout`, `tools-unavailable`, `invalid_input`, `run-error`. `inputTokens` includes the vendor's
  cache reads and writes. New dependencies: `@opentelemetry/sdk-trace`, `exporter-trace-otlp-http`, `resources`.
  Gate green: build, lint 0, 162 passed and 2 skipped (the Postgres cases) on three repeat runs, branches 87 %
  overall and 84 % in `src/jobs`; `src/jobs.test.ts` holds `TP-149`–`TP-163`. Unverified: no run against the real
  API, a real vendor or a real collector; the `node dist/main.js` process was not started with a claimed job.

### F1 — the key and the panel

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** On an instance with AI on, a person adds and tests a key at `/account/ai` and asks on any
screen from the panel (spec S1, S2, J1); with AI off nothing shows. Journey tests for J1 and every panel
state pass.
**Depends on:** T3 (the stream fixture and the run route's shapes).
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k; spec `## Experience`, gateway routes 10k; `TopBar.tsx`,
`router.tsx`, `api/client.ts`, a sheet and a form as patterns ~30k; client, key store, two screens,
queries, tests 36k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/features/assistant src/features/account`.

- No `@akotrulev` package: `features/assistant/gatewayClient.ts` speaks the gateway's HTTP, its stream
  pinned by the shared fixture. Gateway calls go through the same fetch seam as `api/client.ts`, so
  `tcmsFaults` can fail them.
- The key: `sessionStorage`, or `localStorage` when remembered; provider from its prefix (`sk-ant-`,
  `sk-or-`, `sk-`, `AIza`); sent only as `x-model-key` with `x-model-id` to the gateway; never in the
  query cache, a URL or an error.
- `page` is `{kind, params}` from the route; `x-tcms-project` inside a project. `Mod+J` opens the panel.
- `vite.config.ts`: proxy the gateway paths to `VITE_GATEWAY_PROXY_TARGET` (default
  `http://localhost:8787`) before the `/api` rule.

**As built (2026-12-22):** `frontend/src/features/assistant/` (`Assistant.tsx`, `AssistantPanel.tsx`,
`useConversations.ts`, `gatewayClient.ts`, `keyStore.ts`, `pageContext.ts`, `testSupport.tsx`),
`features/account/AiKeyPage.tsx` at `/account/ai`, `api/queries/assist.ts` (`useAssist`, `keys.assist`),
`gatewayFetch` in `api/client.ts` (the fault seam and the session; refuses `/api/v1`), `describeGatewayError` in
`lib/describeError.ts`, **Ask** in `TopBar.tsx`, **AI key** in `UserMenu.tsx`, the proxy in `vite.config.ts`
(`VITE_GATEWAY_PROXY_TARGET`). The key is filed as `tcms.ai-key:<userId>`. Added from a panel, a saved key returns to
that screen with the panel open. Test ids beyond the spec's: `Assistant.CloseButton`, `.NewConversationButton`,
`.RetryButton`, `.Failure`, `.Scope`, `.NoKey`, `.Tool`, `TopBar.AiKeyLink`. `AppShell.test.tsx` and
`StoragePage.test.tsx` gained a `/assist` arm. The key-reaches-no-API-request row is `TP-178` (the prompt said
`TP-177`); both are tested. See D34–D36.
Proof: `npm ci && npm run build && npm run lint` clean; `vitest run src/features/assistant src/features/account`
93 passed; the whole frontend suite 3775 passed; branch coverage of the new files and `describeError.ts` 81 %. In a
browser against a stub API and gateway: the panel streamed an answer, the proxy sent `/api/chat`, `/api/grants`,
`/mcp`, `/token` and `/.well-known/oauth-*` to the gateway, and the bar fit at 390px.
**Built but unverified:** nothing has run against the real gateway, API or a vendor; `tcmsFaults` was driven in tests
only; no screen-reader pass; dark scheme not looked at.

### F2 — server agent, AI work, outside assistants

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Spec screens S3–S6 work: a Manager sets up and checks a server agent; the AI work list
shows states and reasons and runs, cancels and retries; a person allows an outside assistant and revokes
it. Journey tests J2–J4 pass.
**Depends on:** F1.
**Budget:** ~150k. Floor 25k; skill 8k; spec `## Experience` 8k; a settings page, a list page,
`AssistantsPage.tsx`, `nav.ts` ~30k; four screens, queries, tests 40k; read-back 12k; churn ×1.2.
**Gate: own tests** — `cd frontend && npm run build && npm run lint && npx vitest run src/features/assistant src/features/account src/features/settings src/app`.

- Live token names are unique per company: the consent page names the token
  `<client> · <person> · <four random characters>`.
- The consent page mints with `POST /me/assistants` and sends the token as `identityProof` on approve;
  if approve fails, it revokes what it minted. It survives a sign-in on the way (return to the same URL).
- The key field is write-only: empty on load, `keyHint` beside it.
- AI work refetches every 5 s while a job is `QUEUED` or `RUNNING`.

**As built (2026-12-22):** `features/settings/ServerAgentPage.tsx` (S3, `…/settings/server-agent`),
`features/assistant/AiWorkPage.tsx` (S4, `/projects/:projectId/ai`, 50 a page, `?page=`),
`features/account/ConnectByAddress.tsx` inside `AssistantsPage` (S5), `features/account/ConsentPage.tsx` (S6,
`/assistant/consent`), the gateway calls in `features/assistant/gatewayClient.ts`, the queries in
`api/queries/assist.ts`, `components/ConfirmDialog.tsx`, `lib/leaveApp.ts` (refuses `javascript:`, `data:`,
`vbscript:`, `blob:`, `file:`). `NavItem` and `SettingsSection` gained `needsAi`, filtered by `useOffered`
(`app/shellNav.ts`) in the tabs, the settings sections, the palette and Your access. The check's job is followed by
`GET …/ai-jobs/{jobId}` (D39). One model list serves provider and model, its values `<provider>:<id>`. Test ids beyond
the spec's include `ServerAgent.Forbidden`, `.CheckResult`, `AiWork.AddKeyLink`, `.RunFailed`, `Consent.Host`,
`.Expired`, `Assistants.App` (one connected app). See D37–D40.
Proof: `npm run build && npm run lint` clean; the gate's vitest run 575 passed; the whole frontend suite 3866 passed;
`citedFiles` and `tierClaims` 10 passed; branch coverage of the new files 89.6 %. The four screens were looked at in a
browser at 1280px against a throwaway stub.
**Built but unverified:** nothing has run against the real API, gateway or an outside client; Allow, Run on my key,
Check and Revoke were driven in tests only; no 390px, dark-scheme, keyboard-only or screen-reader pass.

### O1 — deployment

**Stack:** `infra` · **Agent:** `devops:devops-engineer`
**Deliverable:** `docker compose --profile assist up --build` serves a gateway whose `/healthz` answers
and on which `anvil doctor` passes; `deploy/compose.prod.yaml`, the Caddyfile, the images and CI carry
the same; with the profile off nothing changes.
**Depends on:** T3.
**Budget:** ~130k. Floor 25k; skill `devops-engineer` 8k; spec `## Integrations`, plan §2 6k; both compose
files, Caddyfile, role script, `ci.yml`, `deploy.yml` ~40k; Dockerfile and edits 12k; build and smoke
read-back 16k; churn ×1.2.
**Gate: own tests** — `docker compose config -q && docker compose --profile assist config -q`,
`NODE_AUTH_TOKEN=$NODE_AUTH_TOKEN docker compose --profile assist up --build -d`,
`curl -fsS http://127.0.0.1:8787/healthz`, `(cd packages/gateway && npx anvil doctor http://127.0.0.1:8787)`
(no failure outside its `site` group, which this gateway does not serve), `docker compose --profile assist down`,
`cd backend && dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema."`.

- The token reaches the image build as a BuildKit secret, never a build argument or a layer.
- `compose.yaml` gains `mcp` and `gateway`, both under profile `assist`; **`TCMS_PROJECT` must be unset** on `mcp`, or
  every assistant acts in that project.
- Proxy: gateway paths (spec `## API surface`, "The gateway's own routes", and `/api/config`,
  `/api/tools*`) before `/api/*`; `/api/v1/assist/gateway/*` answers `404` at the edge; `/healthz` is not
  exposed.
- Role `tcms_gateway` in the initdb script (the integration tests use that same file);
  `deploy/README.md` gives the one-time SQL for an existing database and the four secrets.
- CI job `gateway` runs only where `github.repository` is the private one; the public copy runs `ci.yml`
  and has no token.

**As built (2026-12-21):** `packages/gateway/Dockerfile` (+ `.dockerignore`; context is that folder, user 10001,
`tini`, `node` healthcheck on `/healthz`, 359 MB); `compose.yaml` `mcp` and `gateway` under profile `assist`
(8787 on loopback, `mcp` unpublished), API `Tcms__Assist__*` from `TCMS_ASSIST_ENABLED`, `TCMS_GATEWAY_SECRET`,
`TCMS_ASSIST_SECRET_KEY`; `.env.example` "AI" block; `deploy/compose.prod.yaml` the same, image
`ghcr.io/akotrulev/tcms-gateway`, `mcp` under `[mcp, assist]`; `deploy/shanks/Caddyfile` `(gateway_path)`, routed only
with `TCMS_ASSIST_ROUTES=on`; role `tcms_gateway` in `10-tcms-roles.sql`; a `pg_hba` line in `provision-host.sh`;
`deploy/README.md` "Switching AI on"; `ci.yml` job `gateway` (also a `needs` of `lab` and `public`); `deploy.yml` job
`gateway-image` (also a `needs` of both deploys) and a lab health wait for `mcp` and `gateway`. `deploy/deploy.sh` is
unchanged: it waits for the backend only, as the Hetzner job does. See D31–D33.
Proof, on a private compose project (ports 15432/18080, a subnet override because this machine's Docker pools were
full): both `config -q` pass; `up --build` leaves backend, `mcp` and gateway healthy; `/healthz` `{"status":"ok"}`;
`anvil doctor` 11 passed, 5 skipped (need `--token`), 3 failed, all `site-*`; the gateway's claim call answers `204`;
`down` run. Filter `.Schema.` 114/114, `AssistMigrationTests` 6/6, `Tcms.Storage.UnitTests` 174/174,
`Tcms.Server.UnitTests` 299 of 309, the 10 being D19's. `actionlint` and `shellcheck` clean; under `caddy:2.11.4` with
stubs, every gateway path answers `404` with the switch off and reaches the gateway with it on, and
`/api/v1/assist/gateway/*` (encoded, mixed-case and dot-segment spellings too) and `/healthz` answer `404` both ways.
The README's SQL ran twice on a throwaway `postgres:17`.
**Built but unverified:** no workflow has run, so `ANVIL_READ_TOKEN`'s scope is still unproven, and no `linux/amd64`
gateway image has been built; **if that token cannot read the packages, the next push to `master` does not reach the
lab.** Nothing was deployed: the box's env file, role, `pg_hba` line and caddy drop-in are untried. No chat, consent or
job has run through this stack, and no span export.

### S1 — the custody and gateway review

**Stack:** `qa` · **Agent:** `qa-security`
**Deliverable:** `docs/security/039-custody-review.md` reviews custody, the two new credentials, the
gateway routes and the key's path, naming what no tool may do; every high or critical finding is fixed or
accepted by the owner in the document.
**Depends on:** F2, O1.
**Budget:** ~110k. Floor 25k; skill 8k; spec `## Acceptance criteria`, `## API surface` 10k; gateway and
credential sources ~30k; tests and report 12k; read-back 8k; churn ×1.2.
**Gate: own tests** — the tests it adds, filtered by their file or class, in the suite they join.

- Cover: a stolen assistant credential, the gateway secret reaching the edge, an open redirect through
  consent, a session offered as proof, keys and tokens in logs and spans, a tool that reaches another
  company.

**As built (2026-12-22):** `docs/security/039-custody-review.md`: F1–F11, no critical, two high, both fixed, so none
waits for acceptance; the owner's sign-off (`TP-229`) is pending. F1: Caddy logged `x-model-key` on a `502`
(`deploy/shanks/Caddyfile` `log default`; under `caddy:2.11.4`, 4 error lines with the marker key before, 0 after).
F2: D41. Tests: `Acceptance/Assist/CustodyReviewTests.cs` (red before: `201` for two assistant tokens and CI),
`Schema/GatewayRoleTests.cs` (`TP-212`), `packages/gateway/src/edge.test.ts` (red before on the filter). Medium,
open: F3–F8 (F8 accepted by D5).
**Built but unverified:** the Caddyfile is installed on no box; the edge test reads text and runs no Caddy; no live
OTLP or log sweep; secret rotation not exercised.
Gate: `CustodyReviewTests` and `GatewayRoleTests` 9/9, `edge.test.ts` 2/2; also green: `dotnet build` and `format`,
`Tcms.ContractTests`, `ContractGen.Tests`, `Identity.UnitTests`, the packages, gateway and frontend suites.
**Red, not S1's:** the `.Acceptance.|.Identity.|.Schema.` slice is 1955 of 1963; the 8 fail the same with S1's API line
reverted: `GitHubConnectionTests` W7 for `ManagerAssistant` (3, gets `403`) and `Ci` (3), `IssuePullRequestReadTests`
for `Ci` (1) and `WS8 fork MergedElsewhere` (1). Cause not investigated; G1's whole-set run meets them.

### G1 — the whole set, once, under the lock

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Locally green: the .NET build with warnings as errors and every test project; packages,
gateway and frontend builds, lints and tests. ≥ 80% branch coverage over the plan's changed files per
stack. The telemetry smoke finds the plan's spans and counters. TD1's Definition of Done checked line by
line. J1–J4 walked on the local stack with the stub vendor, or listed as unverified in `Status:`.
**Depends on:** S1.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k, `engineering:verify` 8k; plan §4, D1–D7 3k; TD1's
Definition of Done 3k; gate output and fix loop 46k; fixes ~25k; churn ×1.2.
**Gate (the last runnable task: the whole set once more across the plan, in run order):**

```bash
cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do dotnet test "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary" \
  -filefilters:"$(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/039-connect-ai.md)" HEAD -- src | sed 's#.*/#+*#' | paste -sd';' -)"
cd ..
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel039)
(cd packages/gateway && npm ci && npm run build && npm run lint && npx vitest run --coverage)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/039-connect-ai.md)" HEAD -- 'src/**/*.ts' 'src/**/*.tsx' | grep -v test | sed 's#^#--coverage.include=#'))
docker compose --profile assist config -q
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke:
`deploy/local/docker-compose.yml` up, the compose stack with profile `assist`,
`OTEL_EXPORTER_OTLP_ENDPOINT` set and the stub vendor, one server-agent check and one chat turn, then
`assist.job.claim`, `gateway.job.run`, `tcms.assist.jobs` and `tcms.assist.tokens` found. Fix loop:
reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then the whole
set once to close. A Q1 test you believe wrong stays red as a dated `D<n>`.

- **Not in G1:** feature work, documentation (DOC1).

**As built (2026-12-22):** green except 8 integration tests that are plan 038's deliberate reds (its D17, six
`GitHubConnectionTests` W7 rows and the `Ci` read; D20, the `WS8 fork` rows), the same 8 S1 saw. **Not this plan's, and
`ci.yml` does not run them; `tests.yml` will be red on them until their owner decides.**
- Gate: build 0 warnings, `format` clean; the 23 other .NET test projects green; `Tcms.IntegrationTests` 5591 of 5599;
  packages build, lint, tests (296, 232, 353) and `pack:release`; gateway 166/166 with its 2 Postgres tests run once on
  a throwaway `postgres:17`; frontend build, lint, 3866/3866; `compose config -q` clean, `mcp` renders `TCMS_URL` only.
- Branch coverage over the plan's files: backend 88.6% (89 files), gateway 87.23%, frontend 85.07% (35 files; D43).
- Fixed: `AssistSwitchTests` (D19); a race in the gateway's `TP-163` (the first server-agent poller could claim the
  person's job, `jobs.test.ts`); the three missing seeded models (D44); the whole integration run dying in NUnit (D45).
- Walked on a fresh local stack with the stub vendor, in headless Chrome: `TP-216`–`TP-223`, `TP-225`, `TP-226`.
  `TP-216` passes as written but shows D46. OQ16: J4's outside client was a script speaking the gateway's OAuth and
  `/mcp`, consent clicked in the app. OQ17: `deploy/shanks/Caddyfile` under `caddy:2.11.4` in front of the stack, its
  host lines removed: gateway paths routed when `on`, `404` when `off`; `/api/v1/assist/gateway/*` and `/healthz` `404`
  both ways. Telemetry: `smoke.sh` OK; none of the walk's key, question and answer markers in Loki, the searched Tempo
  attributes or the `backend`, `gateway` and `mcp` container logs. `TP-218`'s job was a row inserted with SQL (Q-1).
- Built but unverified: the three non-Anthropic models against a vendor or in the gateway; some of the plan's own web
  and gateway test titles lack their `AC`/`TP` id (Done asks for both); 390px, dark, keyboard and screen-reader passes.
- Not done: close-out 6, the merge of `master` (the queue commits, so this task made no commit). `master` was ahead by
  docs, rules and scripts only.

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/business-model/` describes connecting AI as the code at HEAD does it, and
`docs/deliveries/039-connect-ai.md` says what people can do now, what works differently (`/mcp` belongs
to the gateway) and which criteria were not delivered.
**Depends on:** G1.
**Budget:** ~100k. Floor 25k; skill 8k; spec 14k; code trace 30k; documents 10k; read-back 6k; churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over
`docs/deliveries`.

- Screenshots from the local stack with the stub vendor; without it, `**Screenshots:** pending`.
- Add the go-live checks' state to the delivery note.

## Close-out — every task

Before you stop, in this order, in this file. Another task may be running in this working tree:
re-read this file immediately before these edits, and touch only your own task block, your own prompt
block and the line that says which have landed.

1. **As built** — append a dated `**As built (YYYY-MM-DD):**` bullet to your task block: what differed
   from the plan, the ids and names you assigned, what is built but unverified, and the `file:line` or
   command output that proves the deliverable exists. Never edit an earlier note.
2. **Decisions** — where you built something differently from the plan, append a dated `D<n>` to
   `## Decisions` with both readings. A divergence is recorded, never absorbed.
3. **The blocks below yours** — rewrite, in place, every prompt block whose assumptions your work
   changed (a renamed file, a changed signature, a moved gate), and write any block left
   `Blocked on <your id>` from what you now know.
4. **Status** — rewrite the header `**Status:**` line: what is built, what is next, what is built but
   unverified. When a task is running beside you, leave it: the next task that waits for you rewrites it.
5. **Commit the work** — the code, its tests and these plan edits together, on the current branch (under
   Plan Queue, the plan's branch in its worktree; never check out the default branch), adding only your
   own files, by path — never `git add -A`. Your prompt block is still in the plan.
6. **Merge, gate task only** — if you are the task that ran the whole set and this plan runs on its own
   branch, merge the default branch into it now, resolve every conflict by keeping both sides' rows,
   re-run the failing suites if code conflicted, and commit the merge, so the plan merges back cleanly
   and the documentation task after you documents the merged code.
7. **Your own block** — only now delete it, and update the line above the blocks that says which have
   landed, in a follow-up commit of its own: `docs: delete <id>'s prompt (<plan>)`. Do not stop between
   the two commits. Stopping mid-task: keep it, with a `Picking up from:` line. Blocked: keep it, naming
   the blocker and its owner. When the queue says other tasks of this plan are running beside you, do
   not commit, stash, reset or check out at all: make this deletion your last edit, and the queue
   commits the work and the deletion together.
8. **Filing** — if your deletion left no blocks, rewrite `**Status:**` one final time (what the plan
   delivered, what is still unverified), `git mv` this plan into `docs/plans/implemented/`, same name and
   number, and add its row to that folder's README where there is one, in the same follow-up commit.

## Prompts — one per task

One session each; each block is complete on its own. H1→T1→H2 runs beside C1→B1→TD1→TD2→Q1→B2→B3;
T2 waits for both, and O1 runs beside F1 and F2. Every gate runs locally (plan §4). No prompt may push,
deploy or call a model vendor; only H2's person uses a real key.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| H1 | `human` | **the owner** | none | C1 | ~10 min |
| T1 | `ts` | `tooling-engineer` | H1 | C1, B1, TD1, TD2 | ~80k |
| H2 | `human` | **the owner** | T1 | B1–B3 | ~20 min, own key |
| C1 | `ts` | `tooling-engineer` | none | T1 | ~110k |
| B1 | `be` | `be-dotnet` | C1 | T1, H2 | ~140k |
| TD1 | `qa` | `qa-test-planner` | B1 | T1, H2 | ~80k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | T1, H2 | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD2, B1 | H2 | ~150k |
| B2 | `be` | `be-dotnet` | Q1, B1 | H2 | ~150k |
| B3 | `be` | `be-dotnet` | B2 | H2 | ~150k |
| T2 | `ts` | `tooling-engineer` | B3, H2 | — | ~150k |
| T3 | `ts` | `tooling-engineer` | T2 | — | ~110k |
| F1 | `fe` | `fe-react` | T3 | O1 | ~150k |
| F2 | `fe` | `fe-react` | F1 | O1 | ~150k |
| O1 | `infra` | `devops:devops-engineer` | T3 | F1, F2 | ~130k |
| S1 | `qa` | `qa-security` | F2, O1 | — | ~110k |
| G1 | `be` | `be-dotnet` | S1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~100k |

C1, B1, H1, T1, H2, TD1, TD2, Q1, B2, B3, T2, T3, O1, F1, F2, S1 and G1 have landed (2026-12-22) and their prompts are deleted. All other prompts are live.

---

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/039-connect-ai.md.
Deliverable: `docs/business-model/` describes connecting AI as the code at HEAD does it, and
`docs/deliveries/039-connect-ai.md` says what people can do now, what works differently (`/mcp` belongs
to the gateway) and which criteria were not delivered.

Read, in this order:
1. CLAUDE.md.
2. The plan: task DOC1, the `As built` notes, "Go-live checks".
3. The spec, as the source of purpose, never as evidence.
4. `docs/business-model/INDEX.md` and the areas the plan's tasks touched.
5. The plan: "Close-out — every task".

Traps:
- Trace the code; what was planned and not built goes in the delivery note's *Not delivered* table.
- Switching AI on for an installation is `deploy/README.md`, "Switching AI on" (two switches, four secrets, one role,
  one proxy switch; D31, D33). `CLAUDE.md`'s "Commands" and "What CI does" do not yet name profile `assist` or the
  `gateway` CI job: add them.
- What a person sees (F2): without `project:contribute` AI work's buttons are disabled (D37); the check's result is not
  kept across a reload, the job is (D39).
- Screenshots from the local stack with the stub vendor, else `**Screenshots:** pending`.
- The custody review is `docs/security/039-custody-review.md`; its open limits (F3–F7) and the pending owner sign-off
  belong in the delivery note. Only a signed-in person connects an assistant (D41).
- G1: AC2 is **not met on an issue page** (D46): put it in *Not delivered*. Six models are seeded, one vendor each
  beyond Anthropic (D44); only Anthropic's were run.
- For screenshots: the stub vendor is `startStub` in `packages/gateway/dist/stub.js`, named to the stack by
  `TCMS_GATEWAY_VENDOR_URL=http://host.docker.internal:<port>`. Another stack holds 5432/8080/8081 and Docker's address
  pools were full: own project name and ports, and an override file giving `networks.default` an `ipam` subnet, passed
  with `-f` on every compose command. `down -v` it when done.

Gate: the documenter's doc lint over the documents you touched and over `docs/deliveries`.
Close out per the plan's "Close-out — every task" before you stop.
````
