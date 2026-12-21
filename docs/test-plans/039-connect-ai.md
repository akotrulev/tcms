# Test Plan — Connect AI (039)

**Covers:** `docs/specs/2026-12-20-connect-ai-design.md` AC1–AC25 and journeys J1–J4
**Plan version:** 1 · 2026-12-21 (task TD1 of `docs/plans/039-connect-ai.md`)

## 1. Overview & references

A person adds their own model key in the browser and asks an assistant on any screen; it answers with the
product's own tools, as that person, with at most a Member's reach. A Manager gives a project a **server
agent** (its own key, a monthly token budget) for work nobody is at the keyboard for. AI work with no key to
run on waits where people can see it, and any Member runs it on their own key. A person connects an outside
assistant by address, without pasting a token. One new module (`Tcms.Assist`), one new deployable
(`packages/gateway`, Anvil 0.1.0 in front of `packages/mcp`) and five screens carry it. The .NET API never
calls a model.

The headline risk is an AI that does more than its person could, unseen: sees another project or company,
changes settings, deletes, or acts under a person's name in the history (R1, R2, R7). Behind it are the keys
(a person's must reach nothing the product stores; the server agent's is write-only everywhere, R3), the
custody of outside assistants (a session accepted as proof gives the outside app the person's own session,
R4), money (a job run twice, a budget overrun, the wrong month, R5) and jobs that stick or are lost (R6). What
no test in this repository can show: that Anvil runs against a real vendor (H2; T1 installed it and a loopback dry
run passed), that a real outside client connects (go-live), and that the edge hides the gateway's routes (no task
before G1 asserts it, R11).

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC25, journeys J1–J4, screens S1–S6, the endpoint map, the data model, the error table, the defaults and engineering calls | the spec above | documented |
| Config keys, limits, names, the AI token rows, the principal rule; D2–D5 and D8–D10 | plan 039 §2, §4, Decisions | documented |
| The contract and the module as C1 and B1 left them: sixteen operations, fourteen schemas, `V24__assist.sql`, `Tcms.Assist` with `501` stubs and the `404`-when-off switch | `docs/specs/openapi.yaml`, plan C1 and B1 As built | documented |
| What exists today: the harness, the stubs, the MCP host and its consent gate, the account screens, T1's install and live check in `packages/gateway/src/`; **no** gateway code, **no** `features/assistant/`, **no** `Acceptance/Assist/` | code at `0cfa8104`, cited in §7 | #observed |
| Defaults where the spec is silent or two readings exist | §12 | #assumption |

`docs/business-model/` has no area for AI; its glossary already defines the four words the spec uses
(**assistant**, **in-app assistant**, **server agent**, **AI job**), read this session. Cross-feature rows come
from the spec, plans 034–038 and the code. The spec's `## Testing` names four lanes (API acceptance, gateway
Vitest, web Vitest, by a person once); this plan keeps those lanes and adds a fifth, the units B2 and B3 own.
The spec's own "no model evaluation suite" (plan D5) is honoured: no row grades an answer.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch `plan-queue/039-connect-ai-1d39f3`, planned against `0cfa8104` (C1 and B1 landed; H1 and T1 landed beside this task, uncommitted when read). G1 records the commit it ran | detected: `git log` |
| Contract | `docs/specs/openapi.yaml`, `info.version` `0.1.0-mock`, as C1 left it | detected: `docs/specs/openapi.yaml:4` |
| Database schema | `V24__assist.sql` (`server_agent`, `ai_job`, `ai_job_lease`, `api_token.purpose`, `app_user.kind`, schema `gateway`); `V23` is the last before it | detected: `backend/db/migrations/` |
| Spec | 2026-12-20 (sha256 `07374cc59a1b`) | detected |
| Operations answering `501` today | all sixteen, with AI on; `404` with it off but `GET /assist` | detected: plan B1 As built; `backend/tests/Tcms.Server.UnitTests/AssistSwitchTests.cs:19` |
| Anvil gateway packages `@akotrulev/*` | `0.1.0`, exact, no range; twelve packages plus `cli` and `testkit` as dev | detected: `packages/gateway/package.json`. Installed and a loopback dry run passed per plan T1 As built (third pass); not re-run here. Never run against a real vendor until H2 |
| Model vendors | no version; a stub on loopback answers in every agent-run row | stated: plan §4 |
| Model list seeded | `claude-sonnet-5-5` (first), `claude-haiku-5-5`, `claude-opus-5-5` in `appsettings.json`; plan §2 adds `gpt-6.2-sol` (OpenAI), `gemini-4-neon` (Google), `openrouter/auto` for B1 to seed (T1 read them from each vendor's docs, unverified live until H2) | detected: `AssistSwitchTests.cs:45` (three seeded today); plan §2, T1 As built |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Database | `postgres:17` | detected: `backend/tests/Tcms.IntegrationTests/Harness/PostgresFixture.cs:67`. RLS, the instance-level lease table, `FOR UPDATE SKIP LOCKED` and the partial unique indexes have no in-memory substitute |
| Component tests | jsdom `^28.1.0`, Vitest `^4.1.11`, `@testing-library/react` `^16.3.2`, React `^19.2.7` | detected: `frontend/package.json` |
| Package and gateway tests | Vitest `^4.1.11`, Node 22 (`engines` `>=22.12.0`) | detected: `packages/package.json`, `packages/mcp/package.json:8` |
| Manual walk (G1) | one current desktop Chrome on the local stack with profile `assist` and the stub vendor | #assumption; the supported-browser matrix is `[TBD — product owner]` (OQ23) |
| Real vendor (H2) | the owner's own key, one vendor | stated: plan H2 |
| Real outside client (go-live) | Claude and one more, on the instance's public `https` address | stated: spec `## Integrations` X3 |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md`, "Run the gates locally" |

Mobile, other locales and screen sizes are not in the matrix: the feature adds a sheet, a form, a list and a
consent page to existing layouts.

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 | detected: `backend/global.json` (sha256 `d0f5d4db736c`) |
| NUnit · RestSharp · Testcontainers.PostgreSql · Mvc.Testing · TimeProvider.Testing | 4.6.1 · 114.1.0 · 4.17.0 · 10.0.16 · 11.1.0 | detected: `backend/Directory.Packages.props` (sha256 `70bbcec95f01`) |
| Node | v22.23.4 on the planning machine | detected: `node -v` |
| The gateway's own tools | Vitest 4.1.12, `@vitest/coverage-v8` 4.1.12, TypeScript 6.0.3, `zod` 4.6.7, `@akotrulev/testkit` 0.1.0; lint `oxlint src scripts` | detected: `packages/gateway/package.json`. `npm ci` works under npm 10.9.9 only from the lockfile npm 11 wrote (T1 As built) |

## 3. Scope

Every testable item is in exactly one of in, out or deferred.

| # | Item | Where | Why |
|---|---|---|---|
| S1 | AC1, AC3 the key in the browser, the no-key panel; the key reaches no request and nothing stored | **in** | component (TP-164–181), gateway, one human row |
| S2 | AC2 a streamed answer from what the person can see, project and page context | **in** | gateway, component. The **answer's quality** is out (S25) |
| S3 | AC4, AC7 the in-app assistant's reach: Member at most, never another project or company | **in** | API with two projects and two companies, gateway |
| S4 | AC5 attribution: who an AI acted as, told apart from the person's click | **in** | API on the audit trail |
| S5 | AC6 no AI deletes: in-app, outside, server agent | **in** | gateway against the real MCP host, three paths |
| S6 | AC8, AC9, AC17 the server agent: Manager-only settings, write-only key, refusal and its clearing | **in** | API, sweeps, component |
| S7 | AC10, AC11 the check, and the agent's reach and identity | **in** | API, gateway job runner |
| S8 | AC12, AC19, AC20 states, reasons, cancel, who triggered and who paid | **in** | API, component |
| S9 | AC13, AC14 a person runs a waiting job; one run only; the lease | **in** | API races, gateway route |
| S10 | AC15, AC16, AC18 budget, run limits, retry ladder, `FAILED` and retry | **in** | API clock rows, gateway limits |
| S11 | AC21, AC22, AC23 an outside assistant: consent, custody, read versus write, revoke, never the session | **in** | gateway, API proof route, component, S1's review |
| S12 | AC24 AI off: no entry point, `404`s, no secrets, the rest unaffected | **in** | API, unit, component, walk |
| S13 | AC25 what is asked and answered is not stored | **in** | gateway stores, browser storage, telemetry sweep |
| S14 | J1–J4 | **in** | RTL journey tests (F1, F2), G1's walk |
| S15 | The error table: no key, vendor refusals, retries, limits, restart, gateway down, double claim, cancel while running, MCP unreachable, access lost | **in** | one or more rows each |
| S16 | Cross-feature: the assistants list and revoke, `api_token`, `app_user`, audit, export, tenancy, the contract | **in** | §TP-230–238 |
| S17 | Telemetry: three spans, two counters, no sensitive attribute | **in** | TP-224, TP-223 |
| S18 | That Anvil installs and runs against a real vendor, and a real outside client connects | **in** | human rows only (H2, go-live), never faked |
| S19 | Any particular automatic job (F7, F11–F14) | out | spec: out; `agent.check` is the only kind built here |
| S20 | Anvil's own internals (OAuth server, chat loop, plugs) beyond how the gateway configures them | out | Anvil's repository tests them; rows here test our configuration |
| S21 | Gateway image, compose profile, proxy routes, CI job, database role | out | O1's deliverable and gate; the two edge assertions G1 adds are row TP-225 |
| S22 | Vendor billing, a price table | out | the product counts tokens only (spec default) |
| S23 | GitHub Packages availability, the licence | out | X2 is a build-time dependency; S1 reads the licence line |
| S24 | Browser end-to-end suite | deferred | plan D2: none exists; J1–J4 are RTL plus G1's walk. Revisit when one lands |
| S25 | Answer quality, prompt injection resistance beyond reach and the delete refusal | deferred | plan D5: F7 and later evaluate where a feature depends on it |
| S26 | Load: the chat limit's behaviour under many principals, claim flood, many companies at scale | deferred | the spec states hundreds of jobs a project a month; TP-081 pins rotation only |
| S27 | More than one gateway instance (shared counters, double polling) | deferred | one gateway is the design; the claim's `SKIP LOCKED` is tested (TP-073) |
| S28 | The `CHECK` literals and column types of `V24` | out | B1's gate and `SchemaModelTests`; behaviour that depends on them is a row |
| S29 | The contract file's own shape | out | `Tcms.ContractTests`, `Tcms.ContractGen.Tests`, `contractPairing`, `shapesContract` (existing, TP-230) |

## 4. Risks driving the plan

Likelihood × impact, ranked. Priorities in §10 follow this: **P1** is a row under R1–R5 or a journey; **P2**
a major behaviour; **P3** a boundary of a field or a nicety.

| # | Risk | L | I | Pyramid tilt | Rows |
|---|---|---|---|---|---|
| R1 | An AI sees or changes more than its person: another project or company, a Manager's credential past Member reach, a server agent outside its project, a tool that takes a project argument or a fixed `TCMS_PROJECT` | M | **H** | API with two projects and two companies (the trap); gateway against the real MCP host; RLS as backstop | TP-007, TP-009, TP-018, TP-021–026, TP-029, TP-036–037, TP-040–042, TP-044, TP-058, TP-061, TP-082, TP-086, TP-094, TP-102, TP-121, TP-123–124, TP-126, TP-141, TP-146, TP-162, TP-191, TP-211, TP-225, TP-234 |
| R2 | Something is deleted by an AI: the gateway offers destructive-hinted tools on purpose and relies on the MCP host's refusal; an injected instruction in card text pushes the model to try | M | **H** | the real host in every gateway test, computed tool list; S1's walk | TP-127–129, TP-161, TP-213 |
| R3 | A key leaks: a person's key to the API, a store, a log, a span or the query cache; the server agent's key in a response, audit row, export, log or at rest in clear; the sealed token in clear | M | **H** | marker-key sweeps at every layer; database probe; export archive; telemetry smoke | TP-001–002, TP-006, TP-010, TP-012–014, TP-095, TP-117, TP-122, TP-133, TP-147, TP-160, TP-163, TP-177–178, TP-183, TP-188, TP-210, TP-212, TP-223–224, TP-232–233 |
| R4 | Custody and credentials: a session accepted as proof (the outside assistant then holds the person's session), a stolen 15-minute credential, an open redirect in consent, a gateway secret reachable at the edge, a revoke that does not stop the next call | M | **H** | actor × route tables at API and gateway; S1's review; the edge check in G1 | TP-027–028, TP-031–033, TP-047–048, TP-050, TP-070, TP-075, TP-085, TP-116, TP-118–119, TP-137–140, TP-142, TP-145, TP-148, TP-200–202, TP-206–209, TP-214, TP-226, TP-229 |
| R5 | Money: a job run twice or paid twice, a budget overrun, the wrong month, a cancelled or failed attempt's tokens not counted, a person's tokens counted against the server agent | M | **H** | race rows, BVA on the budget and the clock, decision table on what counts | TP-062, TP-073, TP-077, TP-097–099, TP-101, TP-104, TP-155 |
| R6 | Jobs stuck or lost: an abandoned lease never recovers, a retry ladder off by one, a refused key that loops or never clears, a cancel that loses to a late result, a company starved by another | M | M | clock-driven API rows, gateway failure table, fairness row | TP-016, TP-043, TP-065, TP-078–079, TP-081, TP-087–088, TP-093, TP-103, TP-154, TP-156–159 |
| R7 | The history lies: an AI's change recorded as the person's click, the payer or trigger wrong on a job | M | M | pairwise with the person's own click; attribution fields | TP-015, TP-030, TP-039, TP-059, TP-080 |
| R8 | AI off is not off: an entry point shows, a route answers, a secret is demanded, or something else breaks | L | M | all 15 operations on the real host; component rows over every entry point | TP-106–107, TP-109, TP-165–166 |
| R9 | What is asked and answered is stored somewhere (gateway store, usage record, browser storage, logs) | M | H | marker sweeps; the stores' column lists; storage inspection | TP-133–134, TP-173 |
| R10 | The gateway is down, slow or refusing and the product degrades badly: a panel that hangs, jobs lost, the rest of the product affected | M | M | the dev-fault seam, failed states, G1's stopped-gateway row | TP-131–132, TP-170–171, TP-222 |
| R11 | What no test here can show: Anvil has never run from a registry or against a real vendor, a real outside client has never connected, the edge rules are nobody's test, the custody review is unsigned | **H** | M | named human rows (H2, go-live), S1, G1's manual rows; none is faked | TP-215, TP-227–228 |
| R12 | The migration breaks what exists: assistant tokens, users, the unique indexes, the gateway grant with and without the role | L | M | a migrate-from-V23 row, two index rows | TP-236–237 |
| R13 | A key is mis-recognised in the browser (`sk-or-` read as OpenAI) and sent to the wrong vendor | M | M | equivalence rows over prefixes and their order | TP-174 |

## 5. Test approach

| Level | What it proves | Rows |
|---|---|---|
| Unit (`be-dotnet`, B2 and B3) | the waiting-reason table, the retry ladder, the month boundary, the credential, `SecretCipher`, the gateway-secret comparison, the public-route list | TP-116–117, TP-112–115, TP-118–119, TP-231 |
| API acceptance (`qa-api-dotnet`, Q1) | every server-visible outcome of AC4, AC5, AC7–AC20, AC23, AC24 over HTTP, with a helper playing the gateway and a test job kind | TP-001–108, TP-224, TP-236–237 |
| Gateway (`tooling-engineer`, T2 and T3) | chat on the person's key, the outside assistant's whole path, every job outcome, the delete refusal, no key or question kept | TP-121–148, TP-149–163 |
| Component and journey (`fe-react`, F1 and F2) | S1–S6, J1–J4 as RTL journey tests over `fetch` doubles checked against `openapi.yaml`, gateway frames pinned by the shared fixture | TP-164–181, TP-182–205 |
| Review (`qa-security`, S1) | custody, the two credentials, the gateway routes, the key's path | TP-206–215 |
| Manual walk and smoke (`be-dotnet`, G1) | J1–J4 on the local stack, the telemetry smoke, the edge | TP-216–223, TP-225–226 |
| Human (H2, go-live) | Anvil against a real vendor; a real outside client; the review's sign-off | TP-227, TP-228–229 |

Techniques at inventory altitude: **decision table** over the waiting reasons (five reasons, their order),
over what counts against the budget and over the key-required rule; **state table** over the job diagram (the
spec says every other transition is `409`); **BVA** on the budget (999 / 1 000 / 1 001), the lease (14:59 /
15:00), the retry delays (59 s / 60 s), the credential's 15 minutes, the chat limit (20 / 21), the step and token
limits, the grant's 90 days and the month boundary in UTC; **actor × operation** and **actor × route** tables
for permissions (Manager, Member, reader, a credential of each kind, the gateway secret); **pairwise with the
person's own click** as the oracle for attribution and reach; **race** for the double claim and the cancel
against a result; **cross-surface sweep** with a unique marker for every "never stored, never logged" claim.

Principles:

- **No scenario calls a real model vendor.** The API never calls one; gateway tests use a stub vendor on
  loopback; the stack walk sets `TCMS_GATEWAY_VENDOR_URL`. Only H2 uses a real key, by a person.
- **The API's gateway helper is the gateway.** Q1 holds the secret, claims and reports; it never starts Node.
  The gateway tests hold a stub API; they never start .NET (plan D3). The two are joined only in G1's walk.
  Each side's contract is the committed `openapi.yaml` and the shared frame fixture.
- **Time moves through `TcmsAppFactory.Time`** (a `FakeTimeProvider`), never a sleep. It does not advance by
  itself, so two rows written "at once" share an instant: ordering rows assert the id tiebreak.
- The expected value of every figure is the **literal of the staged inputs** (999, 1 000, 1 001 tokens; 120 in,
  45 out), never computed by test code.
- A refusal row asserts the status first, then "nothing changed", or it passes vacuously on today's `501`.
  Q1's tests are red on `501` until B2 and B3 land; a compile error or wrong URL is a wiring defect.
- A "never stored" or "never logged" row plants a unique marker (key, question, answer) and sweeps every sink
  it names; a sweep that finds one sink is not the same as one that checks all.
- Read-only is **two** properties: the gateway refuses a write tool on a `read` grant, and the API's reach caps
  every credential. Neither alone proves "cannot change anything"; TP-050 records the boundary.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit + Testcontainers Postgres 17: `TcmsAppFactory`, `ApiClient`, `ApiTest`, `Seed` | `backend/tests/Tcms.IntegrationTests/Acceptance/Assist/` (new, plan Q1) | detected: `Harness/`; folder new |
| Backend unit | NUnit | `backend/tests/Tcms.Assist.UnitTests/` (exists, 42 tests per plan B1), `Tcms.Auth.UnitTests`, `Tcms.Identity.UnitTests`, `Tcms.Integration.UnitTests`, `Tcms.Server.UnitTests` | detected projects; B2 and B3 add files |
| Gateway | Vitest (node environment), real `packages/mcp` host, stub API, stub vendor on loopback | `packages/gateway/src/**/*.test.ts` today (T1: `live-check.test.ts`, `installed.test.ts`); T2's plan names `packages/gateway/test/` (new) | detected: `packages/gateway/vitest.config.ts` (`include: src/**/*.test.ts`) and `package.json`. **That config does not run `test/`, and `lint` covers `src scripts` only** (OQ27) |
| MCP scopes | Vitest | `packages/mcp/src/toolScopes.test.ts` (new, T2), `server.test.ts`, `http.test.ts` | detected: `packages/mcp/src/`; the new file does not exist |
| Component and journey | Vitest + RTL over `fetch` doubles checked against `openapi.yaml` | `frontend/src/features/assistant/` (new), `features/account/`, `features/settings/`, `src/app/` | detected: `frontend/src/test/`; `features/assistant/` does not exist |
| Telemetry smoke | shell | `deploy/local/smoke.sh` (`span:<name>`, `SMOKE_SPANS`) | detected |
| Stack walk | the local stack with profile `assist` and the stub vendor | — | stated: plan D2, G1 |

The suite's tracing convention is `[Test, Category("AC11"), Category("TP-009"), Category("TC-…")]`
(`Acceptance/TwoRoles/CredentialReachTests.cs:30`); Q1 follows it with this plan's `TP-` ids. The frontend and
gateway tests cite `AC<k>` and `TP-<n>` in the test title (`packages/mcp/src/http.test.ts:231` does the same).

Every gate runs locally with Docker running (plan §4); anything under `packages/gateway` needs `NODE_AUTH_TOKEN`
in the environment (H1 is done, but only the owner's interactive shells export it: `PLAN_QUEUE: BLOCKED` otherwise). Q1's gate is
`dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Assist."`.

What Q1 builds on, read this session:

- **A host with the feature on.** `TcmsAppFactory.WithSettings(connectionString, settings)`
  (`Harness/TcmsAppFactory.cs:65`) layers `Tcms:Assist:Enabled`, `…GatewaySecret` (≥ 32 characters) and
  `…SecretKey` (base64 of 32 bytes) over the run's; the clock is `Time` (`:24`), a session is `SessionFor` (`:85`).
  The factory sets neither the `Tcms:Assist` keys nor a capturing logger today.
- **Personas.** `Seed.TrackerCompanyAsync/TrackerProjectAsync/TrackerMemberAsync`, `BoardSeeder`/`BoardWorld`
  (Manager, Member, Peer, a no-grant user, an Umbra company), `RolePersonaSeeder`, `TwoRolesTest`; assistant
  tokens `Seed.ProjectApiTokenAsync(company, owner, RoleIds.Agent, project, name, secret, ct)`
  (`Harness/Seed.Ingestion.cs:38`) and `Api.Assistants(session).ConnectAsync` (`Harness/Clients/AssistantClient.cs:13`);
  CI `ApiTokens.IssueForCiAsync` (`Harness/Clients/ApiTokenClient.cs:31`).
- **Reads.** `AuditEventClient.ProjectTrailAsync` (`Harness/Clients/AuditEventClient.cs:27`) and `AuditRow.ActorUserId`,
  `ActorTokenId` (`Harness/AuditRow.cs:8`); the export harness `ExportFlow.cs`, `ExportArchive.cs`, `ExportCoverage.cs`;
  `ScratchDatabase.MigrateTo` / `MigrateToLatest` (`Harness/ScratchDatabase.cs:20`, `:34`).
- **A race pattern.** `Acceptance/Board/ReleaseMoveTests.cs:516` (two people, one card, `Task.WhenAll`).
- **Draining.** `OutboxBinding.DispatchDueAsync` and `OutboxFlow.DispatchAsync` exist; the job claim does not use
  the outbox, so Q1 needs none of it except for the enqueue-from-an-event path (not built here).

To build in Q1 (each is a `new` seam in the rows above): `ServerAgentClient` (get, save, remove, check; raw and
typed: copy `Harness/Clients/ProjectRepositoryClient.cs`); `AiJobClient` (list, get, cancel, retry, claim) and an
`AssistClient` (`GET /assist`, `POST /assist/sessions`, `GET /me/assistants/current`, `DELETE` on it); the
**gateway helper** (secret, claim, report, with the lease id carried); a host that registers the job kind
`test.work` and an in-process `IAiJobs.EnqueueAsync` caller; probes over `server_agent`, `ai_job`, `ai_job_lease`
and `api_token.purpose`; a capturing `ILoggerProvider` and `ActivityListener`/meter listener (through the
factory's `customize` hook); a three-company seed for the fairness row. For `ServerAgentReachTests` the helper's
claim is also the way to obtain the agent's credential.

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Host, clock, sessions, settings override | `backend/tests/Tcms.IntegrationTests/Harness/TcmsAppFactory.cs` | reusable |
| Persona seeds, assistant and CI tokens | `Harness/Seed.Ingestion.cs:38`, `Seed.Tracker.cs`, `Acceptance/TwoRoles/TwoRolesTest.cs`, `Acceptance/Board/BoardSeeder.cs` | reusable; `ProjectApiTokenAsync` inserts `purpose` by default only |
| Assistant client | `Harness/Clients/AssistantClient.cs` | reusable; has no `current` operations |
| Audit trail and row | `Harness/Clients/AuditEventClient.cs`, `Harness/AuditRow.cs` | reusable; `actorTokenId` is in the contract (`openapi.yaml:1305`), a token's `purpose` is not |
| Export | `Harness/ExportFlow.cs`, `ExportArchive.cs`, `ExportCoverage.cs`, `Provisioning/ExportRedactionSweepTests.cs` | reusable (B1 extended) |
| Migration from an older version | `Harness/ScratchDatabase.cs`, `Schema/ReleaseRebuildMigrationTests.cs`, `TwoProjectRolesMigrationTests.cs` | reusable |
| Frozen clock | `TcmsAppFactory.Time` | reusable |
| Public-route list | `backend/tests/Tcms.Auth.UnitTests/AuthSurfaceTests.cs:16` | reusable |
| Loopback stub vendor and live check | `packages/gateway/src/stub.ts:92`, `:124`; `src/live-check.ts:31`, `:94` | reusable (T1; the T2 and T3 stubs extend it) |
| MCP host harness and consent tests | `packages/mcp/src/test/harness.ts`, `server.test.ts:277`, `http.test.ts:102` | reusable: the gateway's tests run this same host |
| Web doubles and factories | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient,permissions}.ts*` | reusable; C1 added builders for every new schema (`fixtures.ts:1139`, `:1195`) |
| Dev-fault seam | `frontend/src/lib/devFaults.ts`, `src/api/client.ts` | reusable; gateway calls must go through it (F1) |
| Package fixtures and conformance | `packages/client/src/test/fixtures.ts`, `shapesContract.test.ts`, `responseCredentials.test.ts` | reusable; C1 recorded three credential-shaped fields (plan D8) |
| CI lane | `.github/workflows/ci.yml`, `tests.yml` | integration tests only nightly; web CI runs the smoke set (excludes `features/**`) |

Already covered (read this session):

| Feature surface | Existing test | Evidence (file:line) |
|---|---|---|
| Config: AI off needs no secret; a missing, short, `?`/`-`-led gateway secret, a bad secret key, an empty or bad model list refuse start | `AssistOptionsValidatorTests` | `backend/tests/Tcms.Assist.UnitTests/AssistOptionsValidatorTests.cs:22`, `:32`, `:43`, `:53`, `:62`, `:72`, `:90`, `:99`, `:117`, `:126` |
| Which operations the off switch covers; `404` off and `501` on for six operations; the three seeded models; start refused with no secret | `AssistSurfaceTests`, `AssistSwitchTests` | `…/Tcms.Assist.UnitTests/AssistSurfaceTests.cs:13`–`:34`; `backend/tests/Tcms.Server.UnitTests/AssistSwitchTests.cs:19`–`:30`, `:45`, `:57` (partial: six of sixteen operations, only against the stubs) |
| The three tables are mapped; company filter on two, not on the lease | `AssistRegistrationTests` | `…/Tcms.Assist.UnitTests/AssistRegistrationTests.cs:14`, `:27`–`:29` |
| The module may reference only the foundations | `ModuleRules` | `backend/tests/Tcms.ArchitectureTests/ModuleRules.cs:48` |
| Company-owned table counts moved deliberately | `SchemaConventionTests` | `backend/tests/Tcms.IntegrationTests/Schema/SchemaConventionTests.cs:109` (counts only) |
| Export drops `server_agent.key_ciphertext`; token counts kept on purpose | `ExportCoverage`, `ExportRedactionSweepTests` | `backend/tests/Tcms.IntegrationTests/Harness/ExportCoverage.cs:39`–`:42`; `Provisioning/ExportRedactionSweepTests.cs:32` (B1's gate ran them green; not re-run this session) |
| `SecretCipher` round trip, nonce, tag, two seals differ | `CredentialProtectionTests` | `backend/tests/Tcms.Integration.UnitTests/CredentialProtectionTests.cs:18`, `:22`, `:35` (partial: today under `Tcms.Integration`; B2 moves the type) |
| Assistant credentials: a Manager's assistant does Member work; a CI credential and a Member are refused Manager work | `CredentialReachTests` | `backend/tests/Tcms.IntegrationTests/Acceptance/TwoRoles/CredentialReachTests.cs:30`, `:36`, `:277` (pattern; no AI row) |
| The MCP host refuses a delete it cannot ask about, declines, and asks for nothing on a non-delete | `server.test.ts` | `packages/mcp/src/server.test.ts:339`, `:365`, `:409`, `:457` |
| The MCP HTTP host: a credential is required, verified by TCMS, re-checked on every request, one server per caller, the body capped | `http.test.ts` | `packages/mcp/src/http.test.ts:103`, `:114`, `:145`, `:231`, `:327` |
| Account → Assistants: first connection, revoked row kept, last-used wording, project name, revoke through the caller's own endpoint; connect once, secret shown once | `AssistantsPage.test.tsx`, `ConnectAssistantPage.test.tsx` | `frontend/src/features/account/AssistantsPage.test.tsx:40`, `:46`, `:59`, `:65`, `:78`; `ConnectAssistantPage.test.tsx:42`, `:60`, `:85` (partial: nothing about connecting by address or connected apps) |
| The shell: top bar, tabs in `nav.ts` order, More, account and company lists, Administration by key | `AppShell.test.tsx` | `frontend/src/app/AppShell.test.tsx:107`, `:141`, `:164`, `:203`, `:243` (the nav rows extend these) |
| Dev faults reach every request | `queryClient.test.ts` | `frontend/src/app/queryClient.test.ts` (the seam F1's gateway calls must share) |
| The contract pairs with the server and both TypeScript copies; credential-shaped fields recorded | `ContractConventionTests`, `shapesContract`, `responseCredentials` | `backend/tests/Tcms.ContractTests/ContractConventionTests.Pairing.cs:37`; `packages/client/src/test/shapesContract.test.ts:87`; `packages/client/src/test/responseCredentials.test.ts:56`, `:65` |

Uncovered (searched `backend/tests/Tcms.IntegrationTests/**`, `backend/tests/Tcms.*.UnitTests/**`,
`frontend/src/**/*.test.*`, `packages/*/src/**/*.test.ts` for `server_agent`, `ServerAgent`, `ai_job`, `AiJob`,
`assist/sessions`, `assist/gateway`, `at+assist`, `x-model-key`, `x-tcms-project`, `0000000000a1`): the schema and
registration counts above and the C1 fixture builders are the only hits. Uncovered: every behaviour of the
settings, sessions, the credential, the claim, the report, the budget, the limits; the gateway as a whole (T1's
`packages/gateway/src/` holds a live check, a loopback stub vendor and their two test files only: no chat, no OAuth, no job
runner); the panel, the key page, the server-agent page, the AI work page, the consent page
and the connections list. No `Acceptance/Assist/`, no `features/assistant/`, no gateway source beyond T1's, no
`toolScopes.test.ts`. No Playwright or browser e2e config exists (searched `playwright.config.*`, `e2e/`).

## 8. Environments & test data

| Environment | Purpose | Access / accounts | External deps |
|---|---|---|---|
| Testcontainers, in-process host | API acceptance, units | personas seeded per fixture; `Tcms:Assist` settings layered by the fixture | none |
| jsdom | RTL | `fetch` doubles | none |
| Node, loopback | gateway tests | a stub TCMS API, a stub vendor (extend T1's `packages/gateway/src/stub.ts:92` `startStub`, both wire shapes, and `loopbackFetch` `:124`), the real `packages/mcp` host | `NODE_AUTH_TOKEN` at `npm ci` time only (H1 done: the owner's shell exports it, interactive shells only, plan H1 As built) |
| Local stack | G1's walk and the telemetry smoke | `docker compose --profile assist`, `seed-demo-data` accounts, `TCMS_GATEWAY_VENDOR_URL` pointing at the stub | Docker, Postgres, Keycloak |
| An instance on a public address | go-live | the owner's | real vendors, real clients |

Test data: each fixture seeds its own companies and projects. **Two companies and two projects** are the
minimum for every reach row (a project of the same company the person cannot read; another company's project);
three companies for the fairness row. Literals chosen for the boundaries: a budget of 1 000 tokens and reports of
999, 1 000, 1 001; the default 2 000 000 and a used 1 200 000; an `apiKey` of 7, 8, 500 and 501 characters;
budgets 999, 1 000, 1 000 000 000 and 1 000 000 001; clock instants 14:59 and 15:00 after a claim, 59 s and 60 s
after a retry, `2026-12-31T23:59:59Z` and `2027-01-01T00:00:00Z`; 30 and 31 steps, 200 000 and 200 001 tokens;
chat turns 20 and 21; a grant at day 89 and day 90. Key literals: `sk-ant-…WXYZ` (hint `WXYZ`), and per row a
unique marker such as `sk-ant-MARKER-<guid>` so a sweep cannot match by accident. The server agent's user id is
`10000000-0000-4000-8000-0000000000a1`. The stub vendor's token counts are literals (120 in, 45 out).

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Test cases | `qa-test-case-designer` (TD2) | `docs/test-cases/039-connect-ai.md` |
| API acceptance tests | `qa-api-dotnet` (Q1) | `backend/tests/Tcms.IntegrationTests/Acceptance/Assist/` |
| Unit tests | `be-dotnet` (B2, B3) | `backend/tests/Tcms.{Auth,Identity,Integration,Assist}.UnitTests/` |
| Gateway tests, tool-scope test, shared frame fixture | `tooling-engineer` (T2, T3) | `packages/gateway/` tests (location per OQ27), `packages/mcp/src/toolScopes.test.ts`, `packages/gateway/test/fixtures/chat-frames.json` |
| RTL and journey tests | `fe-react` (F1, F2) | `frontend/src/features/{assistant,account,settings}/`, `frontend/src/app/` |
| Custody review and its tests | `qa-security` (S1) | `docs/security/039-custody-review.md` |
| Walk record, unverified list, coverage figures, telemetry smoke | `be-dotnet` (G1) | the plan's As built and `Status:` |
| Live-check and go-live records | the human (H2, go-live) | H2's As built; the delivery note |

## 10. Scenarios

Columns: **Layer** is one of journey · rule · state · data · interaction · temporal · concurrency · field.
**Level** is API (acceptance over HTTP), unit, gateway (Vitest against the real MCP host and stubs), component
(RTL), package, review, manual, human. **Pri** P1 blocker, P2 major, P3 minor. **Stamp** is `existing`
(`file:line`), `extend` (the seam exists, the scenario does not) or `new` (the seam must be built). **Executor**
names the agent and the plan task that owns the row; for `existing` rows it names the suite. **Trace** is the
spec's `AC<k>` or journey, or the plan section where the row has no criterion.

Rows by task (Q1 writes every row bound to it into its prompt block, as the plan's Close-out asks):

| Task | Rows |
|---|---|
| Q1 `qa-api-dotnet` | TP-001–108, TP-224, TP-236–237 |
| B2 `be-dotnet` | TP-116–117 |
| B3 `be-dotnet` | TP-112–115, TP-118–119, TP-231 |
| T2 `tooling-engineer` | TP-121–148 |
| T3 `tooling-engineer` | TP-149–163 |
| F1 `fe-react` | TP-164–181 |
| F2 `fe-react` | TP-182–205 |
| S1 `qa-security` | TP-206–215 |
| G1 `be-dotnet` | TP-216–223, TP-225–226 |
| H2 and go-live (human) | TP-227, TP-228–229 |
| Existing suites (regression floor) | TP-109–111, TP-120, TP-230, TP-232–235, TP-238 |

### 10.1 The server agent's settings (`ServerAgentSettingsTests`) — AC8, AC9, AC17

Q1 binds these to `ServerAgentSettingsTests`. A `ServerAgentClient` (get, save, remove, check; raw and typed) is the one new client: copy `Harness/Clients/ProjectRepositoryClient.cs`.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-001 | A Manager saves a first server agent (`anthropic`, `claude-sonnet-5-5`, a staged key `sk-ant-…WXYZ`, enabled, budget 2 000 000): `200`; `configured` true, `keyHint` `WXYZ`, `tokensThisMonth` 0, `updatedAt` the host clock; the body has no `apiKey` member and the key text is nowhere in it | rule | API | equivalence | P1 | new (`ServerAgentClient`) | qa-api-dotnet (Q1) | AC8 AC9 |
| TP-002 | First save without `apiKey` → `400` and nothing stored; a save that changes `provider` without `apiKey` → `400`, the old agent unchanged; same provider without a key → `200`, key and hint unchanged (3 cases of the key-required table) | rule | API | decision table (first save × provider changed × key sent) | P1 | new | qa-api-dotnet (Q1) | AC8 AC9 |
| TP-003 | `model` not in the list for `provider` (an Anthropic model under `openai`) → `400`; a listed model → `200` | rule | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC8 |
| TP-004 | `apiKey` length 7 / 8 / 500 / 501 → `400` / `200` / `200` / `400` | field | API | BVA 4-value | P3 | new | qa-api-dotnet (Q1) | AC8 |
| TP-005 | `monthlyTokenBudget` 999 / 1000 / 1 000 000 000 / 1 000 000 001 → `400` / `200` / `200` / `400`; absent on first save takes 2 000 000 | field | API | BVA 4-value | P3 | new | qa-api-dotnet (Q1) | AC8 AC15 |
| TP-006 | Editing without a key (model, budget, `enabled` false) keeps the stored key: a later claim decrypts the same staged key | state | API | state table | P1 | new | qa-api-dotnet (Q1) | AC8 AC9 |
| TP-007 | A Member: `PUT`, `DELETE` and `POST …/check` → `403` with nothing changed; `GET` → `200` with `configured` and `enabled` and **no** `keyHint`; a reader with no `project:settings` the same | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC8 AC9 |
| TP-008 | A Member's `GET` of a refused agent shows `keyRefusedCode` ("working" or not) but never the hint; what a Member sees of provider, model and budget is planned as visible (OQ1) | data | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC8 AC17 |
| TP-009 | A Manager's own assistant token, a CI credential and a Manager's in-app credential: each `403` on `PUT` and `POST …/check` (a credential never changes settings) | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC4 AC8 |
| TP-010 | `DELETE` → `204`; `GET` → `configured` false; the agent's token row is revoked; the `server_agent` row and `key_ciphertext` are gone (database probe); pending jobs read `WAITING` `NO_SERVER_AGENT`; a second `DELETE` is `204` (OQ2) | state | API | state table | P1 | new (probe over `server_agent`) | qa-api-dotnet (Q1) | AC8 AC9 |
| TP-011 | Set up again after a remove: one live token row, a new key needed, no stale refusal (partial unique index on live rows only) | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC8 |
| TP-012 | Write-only sweep: after a save with a unique marker key, the marker is absent from every body of the feature (`GET` agent, job list, `getAiJob`), the company and project audit trails, all `audit_event` text of the company, and the company export archive | data | API | cross-surface sweep | P1 | extend (`Harness/ExportFlow.cs`, `ExportArchive.cs`, `Provisioning/ExportRedactionSweepTests.cs`) | qa-api-dotnet (Q1) | AC9 |
| TP-013 | At rest: `key_ciphertext` is not the key and does not contain it; `key_hint` is its last four; it opens with the host's `Tcms:Assist:SecretKey`; a host with another key cannot read it; two saves of one key differ | data | API | equivalence | P1 | new (probe) | qa-api-dotnet (Q1) | AC9 |
| TP-014 | The marker key is in no log line and no span attribute while saving, checking and being claimed (an in-process logger provider and `ActivityListener` on the host) | data | API | cross-surface sweep | P1 | new (capturing provider through `TcmsAppFactory`'s `customize`) | qa-api-dotnet (Q1) | AC9 |
| TP-015 | Save and remove each leave an audit row with the Manager as actor and no key; action names read from B2's As built (OQ12) | rule | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC8 AC9 AC5 |
| TP-016 | Refusal on the settings: after a `KEY_REFUSED` report the `GET` carries `keyRefusedCode`, `enabled` stays true; saving a **new key** clears it; saving a budget change only does not | state | API | state table | P1 | new | qa-api-dotnet (Q1) | AC17 |
| TP-017 | Switched off → the job reads `SERVER_AGENT_OFF` and the gateway claim answers `204`; switched on → `QUEUED` and claimable | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC8 AC12 |
| TP-018 | A Manager of another project and of another company: `GET` and `PUT` on project B's server agent → `404` (no existence leak); the other project's settings are unchanged | rule | API | actor × scope | P1 | new (two projects, two companies; `Seed.TrackerCompanyAsync`) | qa-api-dotnet (Q1) | AC7 AC8 |
| TP-019 | Two Managers save a first agent at once: one row, no `500`; two saves of an existing agent: no `500`, last write wins (`PUT` carries no version, OQ3) | concurrency | API | race (two callers) | P2 | extend (`Acceptance/Board/ReleaseMoveTests.cs:516` pattern) | qa-api-dotnet (Q1) | AC8 |

### 10.2 The in-app credential (`AssistantSessionTests`) — AC4, AC5, AC7

`POST /assist/sessions` and what the credential it returns may do. B2 turns the stub into behaviour; Q1's tests are red on `501` until then (plan B1 As built).

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-020 | A signed-in person opens a session with no project: `200`, `expiresAt` = now + 15 minutes on the host clock, a three-part bearer whose header `typ` is `at+assist` | rule | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC2 AC4 |
| TP-021 | With a project the person can read, the credential is bound to it; unreadable project (no grant), another company's project, an unknown id → `404`; a malformed id → `400` | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC7 |
| TP-022 | Reach, compared with the same Manager's session: `GET /projects` through the credential lists what the person reads (bound: exactly that one); `GET /me/permissions` holds the Member set and no `project:settings`, grant or invite key | rule | API | pairwise with the person's own session | P1 | new | qa-api-dotnet (Q1) | AC4 AC7 |
| TP-023 | A Manager's in-app credential cannot change project settings or people: `PUT /projects/{id}` settings, a role assignment, an invitation, `PUT …/server-agent` → `403`; creating an issue → `201` | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC4 |
| TP-024 | A credential bound to project A, held by a person who also reads B: `GET /projects/B/…` → `404` or `403`; the person's session reads B | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC7 AC4 |
| TP-025 | A reader (no `project:contribute`): the credential cannot create an issue (`403`) — never more than the person | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC4 AC7 |
| TP-026 | Another company's records through the credential → `404` for every read of the feature's sample set (issue, case, run, document) | rule | API | equivalence | P1 | new (two companies) | qa-api-dotnet (Q1) | AC7 |
| TP-027 | Expiry: accepted at 14:59, refused (`401`) at 15:00 and after; a fresh `POST /assist/sessions` gives a new one | temporal | API | BVA on the clock | P2 | new (`TcmsAppFactory.Time` `:24`) | qa-api-dotnet (Q1) | AC4 |
| TP-028 | The two bearers are not interchangeable: the credential on `POST /assist/sessions` (session-only) is refused; a session or an ordinary token offered where the credential is the proof is refused (both directions at the two routes) | rule | API | actor × route | P1 | new | qa-api-dotnet (Q1) | AC23 |
| TP-029 | Access lost (person removed from the project, or the company): the next `POST /assist/sessions` is refused; an already issued credential is refused on its next call (planned: capped per request, OQ4) | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC7 |
| TP-030 | Attribution, compared with the person's own click: an issue created through the credential records the person as actor and the in-app token row as `actor_token_id`, whose `purpose` is `IN_APP_ASSISTANT`; the same call by the person's session has no AI token; `created_by` is the person | rule | API | pairwise with the person's own click | P2 | extend (`AuditRow.ActorUserId/ActorTokenId` `Harness/AuditRow.cs:8`, `AuditEventClient.ProjectTrailAsync`) | qa-api-dotnet (Q1) | AC5 |
| TP-031 | One live in-app token row per person and project (and one for "no project"): three sessions → one row; named `In-app assistant <userId>/<projectId or ->`, role Agent, prefix `ai`, no `expires_at`, **no `api_token_lookup` row** | data | API | equivalence | P2 | extend (`Harness/ApiTokenRow.cs`, `ApiTokenLookupRow.cs`) | qa-api-dotnet (Q1) | AC5 AC23 |
| TP-032 | In-app rows are absent from `GET /me/assistants` and the token list; `DELETE /me/assistants/{id}` of an in-app row id → `404`; the person's ordinary assistants are listed and revocable as before | rule | API | equivalence | P1 | extend (`Harness/Clients/AssistantClient.cs`) | qa-api-dotnet (Q1) | AC5 AC22 |
| TP-033 | The credential cannot mint another: `POST /me/assistants` through it → `403` | rule | API | actor × operation | P1 | extend (`Acceptance/TwoRoles/CredentialReachTests.cs:277` pattern) | qa-api-dotnet (Q1) | AC4 AC23 |
| TP-034 | A CI credential or an ordinary token calling `POST /assist/sessions` → `403`; no credential → `401` | rule | API | actor × operation | P2 | new | qa-api-dotnet (Q1) | AC4 AC23 |
| TP-035 | The token limit covers the credential: calls past the existing per-token limit → `429` (limit read from the host's settings) | interaction | API | equivalence | P3 | extend (`Harness/AuthLimitsBinding.cs`) | qa-api-dotnet (Q1) | AC4 |

### 10.3 The server agent's identity and reach (`ServerAgentReachTests`) — AC5, AC7, AC11

The credential comes from the gateway claim (§10.6), so these rows use the gateway helper.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-036 | `GET /projects` through the server agent's credential lists exactly its own project; a sibling project in the company and another company's project are absent | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC11 AC7 |
| TP-037 | Reach table in its project: create an issue and a comment → `201`; project settings, a role assignment, an invitation, `PUT server-agent` → `403`; project B's issue → `404` | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC11 AC4 |
| TP-038 | It needs no person: the Manager who set it up is removed from the project and the company, and the agent's next claim and tool call still work (no owner grant, no company membership) | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC11 |
| TP-039 | Attribution: a change made by the server agent records actor user `10000000-0000-4000-8000-0000000000a1` and its token row (`purpose` `SERVER_AGENT`); `created_by` is that id; never the Manager | rule | API | pairwise with the person's own click | P2 | extend (`Harness/AuditRow.cs:8`) | qa-api-dotnet (Q1) | AC5 AC11 |
| TP-040 | The server-agent user cannot sign in: password, SSO, social and reset flows for `server-agent@system.invalid` fail with the answer of an unknown user | rule | API | equivalence | P1 | extend (`Harness/Clients/AuthClient.cs`) | qa-api-dotnet (Q1) | AC11 |
| TP-041 | It cannot be invited (a project or company invitation to that address → `4xx`), cannot be granted a role (`4xx`), and is absent from the user list, grantee list, project people and the org chart | rule | API | actor × operation | P1 | extend (`Harness/Clients/GranteeClient.cs`, `RoleAssignmentClient.cs`, `UserClient.cs`, `ProjectInvitationClient.cs`) | qa-api-dotnet (Q1) | AC11 |
| TP-042 | After `DELETE server-agent` the credential issued a minute ago is refused (its token row is revoked) | state | API | state table | P1 | new | qa-api-dotnet (Q1) | AC11 AC8 |
| TP-043 | Project deleted: the agent's settings, token row and unattended jobs go with it (cascade); a credential it held is refused | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC11 |
| TP-044 | Two companies each with an agent: company A's credential on company B's project id → `404`; each token row is pinned to its own project | rule | API | equivalence | P1 | new (two companies) | qa-api-dotnet (Q1) | AC7 AC11 |
| TP-045 | The seeded `app_user` row is the same on every instance (id, email, name, `ACTIVE`, no password, `kind` `SERVER_AGENT`); migrating twice leaves one row; existing users have `kind` `PERSON` | data | API | equivalence | P2 | extend (`Schema/SeedDataTests.cs:48` pattern; `ScratchDatabase.MigrateTo` `Harness/ScratchDatabase.cs:20`) | qa-api-dotnet (Q1) | AC11 |

### 10.4 The outside assistant's proof (`CurrentAssistantTests`) — AC22, AC23

Q1's class list names AC23 only; the revoke half of AC22 is API-observable and planned here (OQ5).

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-046 | `GET /me/assistants/current` with an assistant token issued by `POST /me/assistants` → `200` `{tokenId, name, projectId}` equal to what was issued | rule | API | equivalence | P2 | extend (`AssistantClient.ConnectAsync`; add `CurrentAsync`) | qa-api-dotnet (Q1) | AC23 |
| TP-047 | The same route with a session, a CI credential, an in-app credential and a server-agent credential → `403` each (4 cases); with an unknown, revoked or expired token → `401` | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC23 |
| TP-048 | `DELETE /me/assistants/current` with the assistant token → `204`; its next call → `401`; the person's other assistants are untouched; with a session → `403` and nothing revoked | state | API | state table | P1 | new | qa-api-dotnet (Q1) | AC22 |
| TP-049 | A connection minted pinned to one project reports that project; one minted for every project reports `projectId` null | data | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC21 AC22 |
| TP-050 | A read-only connection is a gateway property: the assistant token itself carries a Member's reach over REST (recorded so S1 reviews the token's custody; no API test can show "cannot change") | rule | API | equivalence | P2 | new (documents the boundary) | qa-api-dotnet (Q1) | AC21 |

### 10.5 AI jobs: states, reasons, cancel, retry (`AiJobListTests`) — AC12, AC19, AC20

The host registers a job kind `test.work` and enqueues through `IAiJobs.EnqueueAsync` in-process; time moves through `TcmsAppFactory.Time`.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-051 | `QUEUED`: an unattended job, the agent configured, enabled, key fine, budget left → `state` `QUEUED`, no `waitingReason` | state | API | decision table | P2 | new (kind `test.work`) | qa-api-dotnet (Q1) | AC12 |
| TP-052 | Each reason alone → `WAITING` with that reason: `NEEDS_A_PERSON` (not unattended), `NO_SERVER_AGENT`, `SERVER_AGENT_OFF`, `KEY_REFUSED`, `BUDGET_SPENT` (5 cases) | state | API | decision table | P1 | new | qa-api-dotnet (Q1) | AC12 |
| TP-053 | Precedence when several hold: not-unattended + no agent → `NEEDS_A_PERSON`; off + refused → `SERVER_AGENT_OFF`; refused + budget spent → `KEY_REFUSED`; all four → `NEEDS_A_PERSON` (4 cases of the order) | state | API | pairwise over the five reasons | P1 | new | qa-api-dotnet (Q1) | AC12 |
| TP-054 | The reason is computed at read time: switching the agent on turns the same job `QUEUED` with no write to the job row (version and `updated` unchanged) | state | API | equivalence | P2 | new (probe over `ai_job`) | qa-api-dotnet (Q1) | AC12 |
| TP-055 | A retry waiting for `next_attempt_at` reads `QUEUED` (not `WAITING`) (OQ6) | temporal | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC12 AC18 |
| TP-056 | `RUNNING`, `DONE`, `FAILED`, `CANCELLED` read as themselves with `waitingReason` null (4 cases) | state | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC20 |
| TP-057 | The list: `?state=` for each of the six shown states; an unknown state → `400`; `page`, `size`, `total`; newest first by `createdAt` then `id` (several rows at one instant on the frozen clock order by id) | data | API | equivalence + ordering | P2 | new | qa-api-dotnet (Q1) | AC20 |
| TP-058 | Who may read: a Member and a reader → `200`; a person with no grant → `404`; another project's `jobId` under project A → `404`; another company's → `404` | rule | API | actor × scope | P1 | new (two projects, two companies) | qa-api-dotnet (Q1) | AC7 AC20 |
| TP-059 | Attribution fields: `requestedBy` a person or null ("Automatic"); `payer` and `paidBy` null while waiting; `SERVER_AGENT` with no `paidBy` after a gateway claim; `PERSON` and that person after a person's claim; `provider`, `model`, token counts as reported | data | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC20 |
| TP-060 | Cancel from a waiting, a queued and a running job → `200` `CANCELLED`; from `DONE`, `FAILED`, `CANCELLED` → `409` (every other transition of the diagram is `409`) | state | API | state table over the diagram | P2 | new | qa-api-dotnet (Q1) | AC19 |
| TP-061 | A person without `project:contribute` cannot cancel or retry (`403`); a Member can | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC19 AC18 |
| TP-062 | A cancelled job never reads `DONE`: cancel a running job, then the gateway reports `DONE` → `409`, the job stays `CANCELLED`, the tokens are still counted, the lease row is gone | state | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC19 |
| TP-063 | A cancelled waiting job is not claimable: gateway claim `204`, person's claim `409` `job-not-claimable` | state | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC19 AC14 |
| TP-064 | Retry: `FAILED` → `200` `PENDING`, `attempts` back to 0, token counts kept; from any other state → `409` | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC18 |
| TP-065 | One open job per `dedupe_key`: a second enqueue while `PENDING` or `RUNNING` makes no row; after `DONE` or `CANCELLED` it makes one; the same key in another project is separate | data | API | equivalence | P2 | new (in-process enqueue) | qa-api-dotnet (Q1) | AC12 |

### 10.6 The check and the claims (`AiJobClaimTests`) — AC10, AC13, AC14

A helper plays the gateway: it holds `Tcms:Assist:GatewaySecret`, claims, and reports. Time never sleeps.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-066 | `POST …/server-agent/check` by a Manager → `202` with an `AiJob` of kind `agent.check`, unattended, `requestedBy` the Manager, `QUEUED`; a second check while one is open returns the same job (one row, OQ7) | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC10 |
| TP-067 | Check with no server agent → `409` `server-agent-not-configured`; a Member → `403`; AI off → `404` | rule | API | actor × operation | P2 | new | qa-api-dotnet (Q1) | AC10 AC8 |
| TP-068 | The claim of an `agent.check` hands over `tools` = [`tcms_whoami`] only, instructions that name the project, `maxSteps` 30, `maxTokens` 200 000 and a `deadline` of claim time + 10 minutes | data | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC10 AC16 AC11 |
| TP-069 | The gateway helper's claim: `200` with provider, model and the staged key in clear, `payer` `SERVER_AGENT`, a credential with `typ` `at+assist` expiring in 15 minutes, a `leaseId`; the job is `RUNNING`, `attempts` 1, `lease_until` = now + 15 minutes, one `ai_job_lease` row | rule | API | equivalence | P1 | new (gateway helper) | qa-api-dotnet (Q1) | AC10 AC14 |
| TP-070 | Gateway routes and their callers: no secret, a wrong secret, a one-character-short secret → `401` and nothing claimed; a session, an ordinary token, a CI credential → refused; the secret opens no other route (`GET /projects` with it → `401`) | rule | API | actor × route | P1 | new | qa-api-dotnet (Q1) | AC14 |
| TP-071 | `204` when nothing may run: no job; not unattended; agent off; key refused; budget spent; no agent; a retry not yet due (6 cases of the table) | state | API | decision table | P2 | new | qa-api-dotnet (Q1) | AC12 AC14 |
| TP-072 | Oldest eligible first: three jobs, the oldest in a project whose budget is spent → the next oldest is claimed | rule | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC14 AC15 |
| TP-073 | A job runs once: eight parallel gateway claims of one eligible job → exactly one `200`, seven `204`; two people claiming at once → one `200`, one `409` `job-not-claimable`; a person against the gateway → one wins | concurrency | API | race (8 workers) | P1 | extend (`Acceptance/Board/ReleaseMoveTests.cs:516`) | qa-api-dotnet (Q1) | AC14 |
| TP-074 | A person claims (`POST …/ai-jobs/{id}/claim`, session, `project:contribute`): `200` `AiJobRun` with **no** `apiKey`, `payer` `PERSON`, `paidBy` that person, a credential that is the caller's own bound to the job's project; the job is `RUNNING` | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC13 |
| TP-075 | Claim refused: no `project:contribute` → `403` and the job stays `PENDING`; no grant → `404`; a token, an assistant credential, a CI credential, a server-agent credential → `403` (5 cases) | rule | API | actor × operation | P1 | new | qa-api-dotnet (Q1) | AC13 AC23 |
| TP-076 | Claimable states: a waiting and a queued job → `200`; `RUNNING`, `DONE`, `FAILED`, `CANCELLED` → `409` (the person's claim of a `FAILED` job is refused until a retry) | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC13 AC14 |
| TP-077 | After a person claims, the gateway's claim skips the job and the server agent does not also run it; the tokens of the person's run are not counted against the budget | rule | API | pairwise with the gateway path | P1 | new | qa-api-dotnet (Q1) | AC13 AC15 |
| TP-078 | Abandoned run: lease 15 minutes — at +14:59 the gateway claim → `204`; at +15:00 the job is claimable again, `attempts` 2, a new lease id; a report on the old lease → `404` | temporal | API | BVA on the clock | P1 | new | qa-api-dotnet (Q1) | AC14 |
| TP-079 | Abandoned three times: the third expiry counts as the third failure and the job reads `FAILED` (`lease-expired`, OQ8) | temporal | API | BVA on the ladder | P2 | new | qa-api-dotnet (Q1) | AC14 AC18 |
| TP-080 | A re-claimed job takes its payer anew: a person's abandoned run re-claimed by the gateway reads `SERVER_AGENT`, `paidBy` null | state | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC13 AC20 |
| TP-081 | Fairness: three companies, one with fifty eligible jobs and two with one each — the two single jobs are claimed within the first three claims (the starting company rotates) | concurrency | API | equivalence | P2 | new (three companies; `Seed.TrackerCompanyAsync`) | qa-api-dotnet (Q1) | AC14 |
| TP-082 | A claim in company B never exposes company A's job or key: the key returned is B's staged key; the lease row names B | rule | API | equivalence | P1 | new (two companies) | qa-api-dotnet (Q1) | AC7 |
| TP-083 | `Tcms:Assist:SecretKey` rotated after a key was stored: the claim does not return garbage, loop or `500` (the stored key cannot be read; the job waits and the refusal is visible, OQ9) | state | API | equivalence | P3 | new | qa-api-dotnet (Q1) | AC9 AC17 |

### 10.7 Results, retries, budget and limits (`AiJobResultTests`) — AC15, AC16, AC17, AC18

Figures are the literals of the staged inputs: a 1 000-token budget, reports of 999, 1 000 and 1 001 tokens.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-084 | `DONE` report → `204`; the job is `DONE`, `finishedAt` set, provider, model and token counts as reported, `summary` stored, the lease row deleted; a second report on the same lease → `404` | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC10 AC20 |
| TP-085 | Unknown, expired and malformed lease ids → `404` / `404` / `400`; no secret → `401` | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC14 |
| TP-086 | The company comes from `ai_job_lease`, never from the body: a report for company B's lease, with an extra `companyId` of A in the body, changes only B's job and B's token count | rule | API | equivalence | P1 | new (two companies) | qa-api-dotnet (Q1) | AC7 |
| TP-087 | Retry ladder: `RETRY` at attempt 1 → `PENDING`, `next_attempt_at` = now + 1 min (claim at +59 s `204`, at +60 s `200`); attempt 2 → + 5 min; attempt 3 → `FAILED` with the reported code; tokens of all three attempts are summed | temporal | API | BVA on the clock + state table | P1 | new | qa-api-dotnet (Q1) | AC18 |
| TP-088 | A `FAILED` job is not retried by itself: a day later the gateway claim is `204` | state | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC18 |
| TP-089 | A Member retries a `FAILED` job; it runs again and ends `DONE` (the whole loop over HTTP) | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC18 |
| TP-090 | `FAILED` reported with `run-limit` or `run-timeout` on a first attempt is final: no ladder, no retry | state | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC16 |
| TP-091 | Outcome × job state: `DONE`, `FAILED`, `RETRY`, `KEY_REFUSED` against `RUNNING` (applied) and `PENDING`, `DONE`, `FAILED`, `CANCELLED` (no live lease → `404`; cancelled while leased → `409`) (≈ 8 cases) | state | API | state table | P2 | new | qa-api-dotnet (Q1) | AC14 AC19 |
| TP-092 | Invalid body: a negative token count, a missing `model`, an unknown `outcome` → `400` and the job is unchanged | field | API | equivalence | P3 | new | qa-api-dotnet (Q1) | AC20 |
| TP-093 | `KEY_REFUSED` on a server-agent run: the job returns to `PENDING`, the agent records `key_refused_at` and the code, `GET` shows the code, every job of that project reads `KEY_REFUSED`, the gateway claim is `204` | state | API | state table | P1 | new | qa-api-dotnet (Q1) | AC17 |
| TP-094 | The refusal marks only its own project: another project's agent in the same company is still claimable | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC17 AC15 |
| TP-095 | `KEY_REFUSED` on a person-paid run: the job returns to `PENDING`, no agent is marked, the person's key is stored nowhere | rule | API | equivalence | P1 | new | qa-api-dotnet (Q1) | AC17 AC13 |
| TP-096 | A new key ends the hold: after the refusal, `PUT` with `apiKey` → the held job reads `QUEUED`, is claimed and runs (end to end) | state | API | state table | P1 | new | qa-api-dotnet (Q1) | AC17 |
| TP-097 | Budget 1 000, tokens used this month 999 / 1 000 / 1 001 → claim `200` / `204` `BUDGET_SPENT` / `204` `BUDGET_SPENT` ("reach" means at the budget) | rule | API | BVA 3-value | P1 | new | qa-api-dotnet (Q1) | AC15 |
| TP-098 | A run that starts at 999 and reports 5 000 tokens ends `DONE` and is counted; the next claim is `204` (the API never cuts a run in the middle) | rule | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC15 |
| TP-099 | Month boundary (UTC): spent at `2026-12-31T23:59:59Z` → `BUDGET_SPENT`; at `2027-01-01T00:00:00Z` the same job is `QUEUED` and runs; tokens reported on 1 Jan for a run claimed on 31 Dec count in December (OQ10) | temporal | API | BVA on the clock | P1 | new | qa-api-dotnet (Q1) | AC15 |
| TP-100 | A higher budget lets the waiting job run: `PUT` budget 2 000 → the same job `QUEUED` | state | API | state table | P1 | new | qa-api-dotnet (Q1) | AC15 |
| TP-101 | What counts: only server-agent-paid tokens; a person-paid run's tokens do not; a cancelled job's reported tokens do; every failed attempt's do | rule | API | decision table | P1 | new | qa-api-dotnet (Q1) | AC15 AC19 |
| TP-102 | The budget is per project: project A spent, project B (same company) claimable; `tokensThisMonth` of each equals the staged sum | data | API | equivalence | P2 | new | qa-api-dotnet (Q1) | AC15 |
| TP-103 | Race: a result and a cancel at once → exactly one wins (`DONE` and cancel `409`, or `CANCELLED` and result `409`); never `DONE` after `CANCELLED` | concurrency | API | race | P1 | extend (`ReleaseMoveTests.cs:516`) | qa-api-dotnet (Q1) | AC19 |
| TP-104 | Two parallel reports of one lease → one `204`, one `404`; N parallel `DONE` reports on N jobs sum the project's tokens exactly | concurrency | API | race | P2 | new | qa-api-dotnet (Q1) | AC14 AC15 |
| TP-105 | The agent removed while a job is running: the late report is accepted without `500` and the job waits `NO_SERVER_AGENT` (OQ11) | state | API | equivalence | P3 | new | qa-api-dotnet (Q1) | AC8 AC14 |

### 10.8 AI switched off, and the module's units — AC24 and what B2 and B3 own

AC24's server half. The unit rows are owned by B2 and B3 (plan B3: waiting-reason table, retry ladder, month boundary).

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-106 | Off (the default): `GET /assist` → `200` `{enabled false, models []}`; every other operation of the endpoint map answers `404` with no body (all 15, per operation, on the real host) | rule | API | equivalence | P1 | extend (`Tcms.Server.UnitTests/AssistSwitchTests.cs:19`–`:30` covers six of them against the stubs; B3 replaces the `501` arms) | qa-api-dotnet (Q1) | AC24 |
| TP-107 | Off: the rest of the product works — sign in, create an issue and a comment, list projects, `GET /me/assistants`, create and revoke an assistant token | rule | API | equivalence | P2 | extend (`Acceptance/TwoRoles/CredentialReachTests.cs:36`, `:277`) | qa-api-dotnet (Q1) | AC24 |
| TP-108 | On: `GET /assist` → `200` `{enabled true, models}` in configured order, first `claude-sonnet-5-5`, each with provider, id, label | rule | API | equivalence | P2 | extend (`AssistSwitchTests.cs:45` seeds the three Anthropic models) | qa-api-dotnet (Q1) | AC1 AC24 |
| TP-109 | Off needs none of the new secrets: the host starts with no `Tcms:Assist:*` setting | rule | unit | equivalence | P2 | existing (`backend/tests/Tcms.Assist.UnitTests/AssistOptionsValidatorTests.cs:22`) | suite `Tcms.Assist.UnitTests` | AC24 |
| TP-110 | On, a missing, short (< 32), `?`/`-`-led gateway secret or a secret key that is not 32 bytes of base64, or no/duplicate/unknown-provider model → the host refuses to start naming the key | rule | unit | equivalence | P2 | existing (`backend/tests/Tcms.Assist.UnitTests/AssistOptionsValidatorTests.cs:32`, `:43`, `:53`, `:62`, `:72`, `:90`, `:99`, `:117`) | suite `Tcms.Assist.UnitTests` | AC24 |
| TP-111 | The switch's operation list: every `/assist/**` operation but `GET /assist`, `/me/assistants/current`, `/projects/{id}/server-agent*` and `/ai-jobs*` is switched; `/me/assistants` and `/projects/{id}` are not | rule | unit | equivalence | P2 | existing (`Tcms.Assist.UnitTests/AssistSurfaceTests.cs:13`–`:28`) | suite `Tcms.Assist.UnitTests` | AC24 |
| TP-112 | Waiting-reason table: all sixteen combinations of (unattended, agent set, agent on, key fine, budget left) give the reason of the spec's order | state | unit | decision table (exhaustive) | P1 | new | be-dotnet (B3) | AC12 |
| TP-113 | Retry ladder: attempt 1 → 1 min, 2 → 5 min, 3 → `FAILED`; a retry resets to 0; a lease expiry counts as an attempt | temporal | unit | state table | P1 | new | be-dotnet (B3) | AC18 AC14 |
| TP-114 | Month boundary: first-of-month in UTC for instants on both sides of midnight, a `-05:00` offset instant that is already next month in UTC, a year end, 29 Feb 2028 | temporal | unit | BVA | P1 | new | be-dotnet (B3) | AC15 |
| TP-115 | `IAiJobs.EnqueueAsync` bounds: title 200 / 201 characters, input 16 384 / 16 385 bytes, an unregistered kind refused; a duplicate kind name refused at start; `agent.check` registers only `tcms_whoami` | field | unit | BVA | P3 | new | be-dotnet (B3) | AC10 |
| TP-116 | The credential's token: `typ` `at+assist`, expiry, a flipped signature, another key, `alg` none, a `typ` of `JWT` → refused; a session refused as a credential and the reverse | rule | unit | equivalence | P1 | new | be-dotnet (B2) | AC23 |
| TP-117 | `SecretCipher` after the move to `Tcms.Tenancy`: round trip under each module's own key; a value sealed before the move still opens in `Tcms.Integration`; a wrong key and a tampered tag fail; two seals differ | data | unit | equivalence | P1 | extend (`backend/tests/Tcms.Integration.UnitTests/CredentialProtectionTests.cs:18`, `:22`, `:35`) | be-dotnet (B2) | AC9 |
| TP-118 | The gateway secret is compared in constant time (a fixed-time comparison, empty and unequal-length handled) | rule | unit | equivalence | P2 | new | be-dotnet (B3) | AC14 |
| TP-119 | The gateway routes are public to the session middleware: `/api/v1/assist/gateway/jobs/claim` true, `/api/v1/assist/gatewayx` false, other-case false | rule | unit | equivalence | P1 | extend (`backend/tests/Tcms.Auth.UnitTests/AuthSurfaceTests.cs:16`) | be-dotnet (B3) | AC14 |
| TP-120 | `Tcms.Assist` may reference only the five foundations, never `Tcms.Integration` | rule | unit | equivalence | P2 | existing (`backend/tests/Tcms.ArchitectureTests/ModuleRules.cs:48`) | suite `Tcms.ArchitectureTests` | AC9 |

### 10.9 The gateway: chat and outside assistants (T2)

Vitest against the real `packages/mcp` host, a stub TCMS API and a stub model vendor on loopback (plan D3). T1 built only an install, a live check and a loopback vendor stub (`packages/gateway/src/`), so almost every row is `new`; no test reaches a real vendor.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-121 | A chat turn on the person's key: the stub vendor streams, the frames equal `packages/gateway/test/fixtures/chat-frames.json`; the gateway first asks `GET /me`, then `POST /assist/sessions`; the tool call to the MCP host carries the assistant credential, not the session and not the gateway secret | journey | gateway | equivalence | P1 | extend (the stub vendor: `packages/gateway/src/stub.ts:92`) | tooling-engineer (T2) | AC2 AC4 |
| TP-122 | The key arrives only as `x-model-key` with `x-model-id`; no header → refused before any vendor or API call (the operator plug refuses, there is no instance key) | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC3 AC1 |
| TP-123 | Inside a project: `x-tcms-project` makes the principal `<userId>:<projectId>` and the session request carries that project; outside one, the principal is `<userId>` and no project; project B's header gets its own tool connection and its own thread | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC2 AC7 |
| TP-124 | A thread id of project A sent with project B's header is not answered from A (unknown thread) | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC7 |
| TP-125 | `page` `{kind, params}` for an issue, a case, a run and a document reaches the model's context (the stub vendor's request holds kind and id); an unknown kind is ignored | data | gateway | equivalence | P2 | new | tooling-engineer (T2) | AC2 |
| TP-126 | A tool call as the person: a read tool's request reaches the stub API with the credential bound to the project; the answer returns to the model; a project the person cannot read is the API's `404`, passed on | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC4 AC7 |
| TP-127 | Delete refused in chat: the stub model calls the delete arm of a write tool; the real MCP host answers "cannot ask for confirmation"; the stub API sees no `DELETE`; the model gets the refusal as a normal result | rule | gateway | equivalence | P1 | extend (`packages/mcp/src/server.test.ts:365`, `:409`; the host refuses, the gateway test drives it through chat) | tooling-engineer (T2) | AC6 |
| TP-128 | The same for every tool that has a delete arm, with the tool list computed from `tools.generated.json` and the MCP definitions, not typed by hand (parametrised) | rule | gateway | equivalence | P1 | extend (`server.test.ts:339`, `:457`) | tooling-engineer (T2) | AC6 |
| TP-129 | `tools.generated.json` marks every write tool; `toolScopes.test.ts` fails when a tool is added without regenerating (a temporary tool added in the test), and read tools stay unmarked | rule | package | equivalence | P1 | new (`packages/mcp/src/toolScopes.test.ts`) | tooling-engineer (T2) | AC6 AC21 |
| TP-130 | Vendor answers on a chat turn: `byo_key_rejected`, `byo_quota_exhausted`, `byo_rate_limited`, `byo_provider_error` each reach the client as its own code; the key is kept and no second key or vendor is tried; the turn is not retried | rule | gateway | decision table | P2 | new | tooling-engineer (T2) | AC1 AC2 |
| TP-131 | Chat limit 20 turns a minute per principal and project: the 20th is answered, the 21st refused; a minute later it is answered; project B and another person count apart | temporal | gateway | BVA on the limit | P2 | new | tooling-engineer (T2) | AC2 |
| TP-132 | MCP host unreachable: the turn ends with `503` "tools could not be reached", not a tool-less answer | state | gateway | equivalence | P2 | new | tooling-engineer (T2) | AC2 AC24 |
| TP-133 | Nothing is kept: with a marker key, question and answer, the captured logs, spans, usage record, counters and OAuth stores hold none of them; the conversation store is in memory and a new gateway instance does not know the thread | data | gateway | cross-surface sweep | P1 | new | tooling-engineer (T2) | AC25 AC1 |
| TP-134 | The usage record holds principal, model and token counts only (column list asserted) | data | gateway | equivalence | P2 | new | tooling-engineer (T2) | AC25 |
| TP-135 | Start-up: each of the seven required variables missing stops the process naming it; `TCMS_GATEWAY_VENDOR_URL` is refused when the environment is `production`; port and concurrency defaults 8787 and 2 (plan §2) | field | gateway | equivalence (parametrised) | P2 | new | tooling-engineer (T2) | Plan §2 |
| TP-136 | The model list comes from `GET /assist/gateway/models` with the secret, retried until the API answers (a first `404` then `200`); a model not in the list → `403` `byo_model_not_allowed` | rule | gateway | equivalence | P2 | new | tooling-engineer (T2) | AC1 AC13 |
| TP-137 | An outside assistant, end to end: register → authorize (redirect to `/assistant/consent?request=<id>`) → `GET /api/authorizations/{id}` shows the client name and return host → approve with an assistant token as `identityProof` → code → token → `/mcp` tool call; the stub API sees the sealed assistant token as the bearer | journey | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC21 |
| TP-138 | The access token the outside client receives is neither the person's session nor the assistant token (not equal, not a substring, not decodable to it) | data | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC23 |
| TP-139 | A session, a CI credential, an in-app credential, an expired and a revoked token offered as `identityProof` → refused (the stub API answers `403`/`401` on `/me/assistants/current`); nothing sealed, no grant (5 cases) | rule | gateway | actor × operation | P1 | new | tooling-engineer (T2) | AC23 |
| TP-140 | A `read` grant: each write tool (computed list) is refused with an insufficient-scope answer and the stub API sees no write; read tools work; a `write` grant passes a write to the stub API | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC21 |
| TP-141 | One project: a tool call naming another project is answered with the API's refusal and returns no data; the grant lists its one project | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC21 AC7 |
| TP-142 | Redirects: an `/authorize` whose `redirect_uri` is not the registered one is refused; a registered loopback URI for a local app is allowed; `javascript:` and `data:` are refused; PKCE is required; `state` returns unchanged | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC21 |
| TP-143 | Deny returns to the app with `error=access_denied`; no token is sealed and `GET /api/grants` is empty. An unknown or expired request id → `404` | rule | gateway | equivalence | P2 | new | tooling-engineer (T2) | AC21 |
| TP-144 | A grant lasts 90 days: usable at day 89, refused at day 90 (fake clock); the refresh grant is refused (`refresh` is `'rejected'`) | temporal | gateway | BVA on the clock | P2 | new | tooling-engineer (T2) | AC21 AC23 |
| TP-145 | Revoke: `DELETE /api/grants/{id}` calls `DELETE /me/assistants/current` with the sealed token; the next `/mcp` call is refused; when the person revokes the token on the API side first, the next call is refused and the grant reads revoked | state | gateway | state table | P1 | new | tooling-engineer (T2) | AC22 |
| TP-146 | `GET /api/grants` lists only the signed-in person's grants, with name, project, may-change and last used | rule | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC22 AC7 |
| TP-147 | The sealed token at rest is ciphertext under `TCMS_GATEWAY_SEALER_KEY`: not the token, not containing it; a wrong sealer key cannot open it | data | gateway | equivalence | P1 | new | tooling-engineer (T2) | AC23 |
| TP-148 | Cross-origin chat from an origin other than `webOrigin` is refused; `/api/chat` with no session → `401`; `/healthz` answers without credentials | rule | gateway | equivalence | P2 | new | tooling-engineer (T2) | AC1 |

### 10.10 The gateway runs jobs (T3) — AC10, AC13, AC14, AC16–AC19

Every outcome of the spec's `## Error handling` table for a job has a row. Fake timers drive the 5-second poll, the lease and the 10-minute deadline.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-149 | Polling: a `204` makes the gateway wait 5 seconds (not 4.9) before the next claim; two runs at most at once (concurrency 2), a third waits for a slot | temporal | gateway | BVA on the clock | P2 | new | tooling-engineer (T3) | AC14 |
| TP-150 | A server-agent job: claim → tools mounted from the real MCP host with the job's credential and narrowed to `tools[]` (a tool the host has but the job does not list is not offered); the key comes from the claim; the report carries `DONE`, the model and the stub vendor's token counts (a literal, e.g. 120 in, 45 out) | rule | gateway | equivalence | P1 | new | tooling-engineer (T3) | AC10 AC11 AC20 |
| TP-151 | `agent.check`: the stub model calls `tcms_whoami` and names the project; the report is `DONE` with a summary | journey | gateway | equivalence | P1 | new | tooling-engineer (T3) | AC10 |
| TP-152 | `POST /api/assist/jobs/{jobId}/run`: claims as the person with the session, answers `202` before the model finishes, runs on the key held in memory, reports with the person's lease; the request being aborted does not stop the run | rule | gateway | equivalence | P2 | new | tooling-engineer (T3) | AC13 |
| TP-153 | The run route's answers: `422` `byo_key_rejected`, `403` `byo_model_not_allowed`, `409` `job-not-claimable`, the API's `401`/`403` passed through, no key → `4xx`; `202` only after the claim succeeded (6 cases) | rule | gateway | equivalence | P2 | new | tooling-engineer (T3) | AC13 AC14 |
| TP-154 | Vendor refusals map to outcomes: `byo_key_rejected` and `byo_quota_exhausted` → `KEY_REFUSED`; `byo_rate_limited` and `byo_provider_error` → `RETRY` (4 cases) | rule | gateway | decision table | P2 | extend (`packages/gateway/src/stub.ts:92`) | tooling-engineer (T3) | AC17 AC18 |
| TP-155 | Limits: 30 steps pass, the 31st tool call stops the run `FAILED` `run-limit`; 200 000 tokens pass, 200 001 `FAILED` `run-limit` (BVA 2 × 2) | rule | gateway | BVA | P1 | new | tooling-engineer (T3) | AC16 |
| TP-156 | Deadline: a vendor call that hangs past the `deadline` (10 minutes on the fake clock) is aborted and reported `FAILED` `run-timeout`; the vendor request was cancelled | temporal | gateway | BVA on the clock | P1 | new | tooling-engineer (T3) | AC16 |
| TP-157 | A restart mid-run: a new gateway instance holds nothing and runs nothing until the API hands the job out again after the lease; the first run's key is gone from memory | state | gateway | equivalence | P2 | new | tooling-engineer (T3) | AC14 |
| TP-158 | Cancelled while running: the result report is answered `409`; the gateway stops without a retry or a crash and logs the outcome; changes already made stay | state | gateway | equivalence | P1 | new | tooling-engineer (T3) | AC19 |
| TP-159 | MCP host unreachable during a job → `RETRY`; the API unreachable when reporting → the report is retried a few times, then dropped and the lease recovers the job (OQ13) | state | gateway | equivalence | P2 | new | tooling-engineer (T3) | AC18 |
| TP-160 | The key lives only in the run's memory: with a marker key, every failure path (vendor refusal that echoes it, timeout, abort) leaves it out of logs, spans, thrown messages and the report body (the report has no key) | data | gateway | cross-surface sweep | P1 | new | tooling-engineer (T3) | AC1 AC9 |
| TP-161 | Delete refused in a job (both payers): a job whose tools include a write tool, the stub model tries its delete arm → refused by the host; the stub API sees no `DELETE` | rule | gateway | equivalence | P1 | new | tooling-engineer (T3) | AC6 |
| TP-162 | A run holds only its own credential: calls to another project's id return the stub API's refusal; no other credential is used | rule | gateway | equivalence | P1 | new | tooling-engineer (T3) | AC7 AC11 |
| TP-163 | Span `gateway.job.run` carries outcome and payer only and is exported when `OTEL_EXPORTER_OTLP_ENDPOINT` is set (in-memory exporter); none carries a key, token, question or answer | data | gateway | equivalence | P2 | new | tooling-engineer (T3) | AC9 AC25 |

### 10.11 The key and the panel (F1) — S1, S2, J1

Vitest + RTL over `fetch` doubles checked against `openapi.yaml`; gateway paths are outside it and pinned by the shared stream fixture. Tests under `features/**` are outside the CI smoke set (nightly and F1's gate only); those under `src/app` run on every push.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-164 | AI on: **Ask** (`Assistant.OpenButton`) shows in the top bar on every signed-in route (five sampled); `Mod+J` opens the panel with focus in `Assistant.Input`; Esc closes | interaction | component | equivalence | P2 | extend (`frontend/src/app/AppShell.test.tsx:107`, `:141`) | fe-react (F1) | AC2 |
| TP-165 | AI off (`getAssist` `enabled` false): no Ask button, no `Mod+J`, no **AI key** in the account menu, no **AI work** under More, no **Server agent** section; the direct routes `/account/ai`, `/projects/:id/ai` and `…/settings/server-agent` show the not-found page (OQ14); no request goes to the gateway | rule | component | equivalence | P1 | extend (`AppShell.test.tsx:141`, `:164`, `:203`) | fe-react (F1) | AC24 |
| TP-166 | `getAssist` loading or failed: nothing shows and nothing is announced; the rest of the screen is unaffected | state | component | state table | P2 | new | fe-react (F1) | AC24 |
| TP-167 | No key: the panel says so with `Assistant.AddKeyLink` to `/account/ai`; sending is impossible and **zero** requests go to any `/api/chat` URL | rule | component | equivalence | P1 | new | fe-react (F1) | AC3 |
| TP-168 | Ready: Enter sends `POST /api/chat` `{text, threadId?, page?}` with `x-model-key`, `x-model-id` and, only inside a project, `x-tcms-project`; the send button is disabled for empty and whitespace-only text | interaction | component | equivalence | P2 | new | fe-react (F1) | AC2 |
| TP-169 | Streaming: the shared frames render as they arrive (the first words before the stream ends), tool activity lines appear, **Stop** aborts the request and keeps the partial answer | interaction | component | equivalence | P2 | new (frames from T2's fixture) | fe-react (F1) | AC2 |
| TP-170 | Failed states, each with its action: key refused, quota spent, rate limited, gateway unavailable (network error and `503`); the key stays in storage in every one and none offers another vendor | state | component | state table | P1 | new | fe-react (F1) | AC1 AC2 |
| TP-171 | The dev-fault seam reaches the gateway calls: `tcmsFaults.hang()` ends in the timeout state, `drift()` reads as failed not empty, `expire()` recovers once | interaction | component | equivalence | P2 | extend (`frontend/src/app/queryClient.test.ts`; `frontend/src/lib/devFaults.ts`) | fe-react (F1) | AC2 |
| TP-172 | `page` per route: issue, case, run, document pages send `{kind, params}` with the ids; other routes send none (OQ15); `x-tcms-project` appears only under `/projects/:id/*`; changing project starts a new conversation | data | component | equivalence per route kind | P2 | new | fe-react (F1) | AC2 AC7 |
| TP-173 | A conversation lasts as long as the tab: **New conversation** clears it; after a remount nothing of the transcript is in `localStorage`, `sessionStorage` or IndexedDB (only the key, and only where chosen) | data | component | cross-surface sweep | P2 | new | fe-react (F1) | AC25 |
| TP-174 | S2 provider by prefix: `sk-ant-` → anthropic, `sk-or-` → openrouter (tested before `sk-`), `sk-` → openai, `AIza` → google, anything else unrecognised; leading and trailing space trimmed (6 cases) | field | component | equivalence over prefixes + order | P2 | new | fe-react (F1) | AC1 |
| TP-175 | The model select offers only the recognised provider's models from `getAssist`, the first by default; when the list cannot be read the page says so with retry | state | component | equivalence | P2 | new | fe-react (F1) | AC1 |
| TP-176 | **Test and save**: `POST /api/chat/key-test` with the key and model; success shows provider, model, last four and where it is kept; a refusal says why and **nothing is saved** (both stores empty) | rule | component | equivalence | P2 | new | fe-react (F1) | AC1 |
| TP-177 | Where kept: `sessionStorage` by default, `localStorage` with `AiKey.RememberCheckbox`; **Forget key** clears both and the panel returns to the no-key state; a second tab does not see a session-only key | state | component | state table | P1 | new | fe-react (F1) | AC1 AC3 |
| TP-178 | The key reaches no API request: across the whole journey, every `fetch` of the double is inspected — the key text appears only as `x-model-key` on gateway URLs; never in an `/api/v1` URL, header or body, the query cache (serialised), an error message, `window.__tcmsErrors` or the console | data | component | cross-surface sweep | P1 | new | fe-react (F1) | AC1 |
| TP-179 | The key field is a password field with autocomplete off; the current-key region shows the last four only | field | component | equivalence | P3 | new | fe-react (F1) | AC1 |
| TP-180 | J1 as a journey test: Ask → no key → Add your key → paste, pick a model, Test and save → back on the screen → type, send, streamed answer (4 steps); the refused-key branch saves nothing | journey | component | journey walk | P1 | new | fe-react (F1) | AC1 AC2 AC3 J1 |
| TP-181 | The panel is a labelled dialog or sheet, reachable by keyboard and returns focus on close; the notice that answers go to the chosen vendor shows once above the composer | interaction | component | equivalence | P3 | extend (`frontend/src/a11y/`) | fe-react (F1) | AC2 |

### 10.12 Server agent, AI work, outside assistants (F2) — S3 to S6, J2 to J4

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-182 | S3 not set up: empty form, **Save** disabled until a key is typed; only a Manager sees the section in the nav; a Member's direct URL shows the forbidden state (OQ14) | rule | component | actor × screen | P2 | extend (`AppShell.test.tsx:164`) | fe-react (F2) | AC8 |
| TP-183 | Save sends `PUT` `{provider, model, apiKey, enabled, monthlyTokenBudget}`; the key field is empty on load with `keyHint` beside it; an edit with an empty key sends no `apiKey`; a provider change requires one (inline) | rule | component | equivalence | P1 | new | fe-react (F2) | AC8 AC9 |
| TP-184 | State region: on, off, key refused (with the code and "save a new key"); this month's use against the budget (1 200 000 of 2 000 000; a full bar at 100 %; over 100 % reads spent) | data | component | equivalence | P2 | new | fe-react (F2) | AC15 AC17 |
| TP-185 | **Check** posts `…/server-agent/check`, the row appears and turns `DONE` with model and tokens; a failure shows its reason; a refused key marks the form | journey | component | equivalence | P1 | new | fe-react (F2) | AC10 AC17 |
| TP-186 | **Remove** asks for confirmation, then the page reads not set up | interaction | component | equivalence | P2 | new | fe-react (F2) | AC8 |
| TP-187 | Budget field 999 / 1000 / 1 000 000 000 / 1 000 000 001 shows the API's limits inline | field | component | BVA 4-value | P3 | new | fe-react (F2) | AC8 |
| TP-188 | After a save the query cache holds the hint but never the key text | data | component | cross-surface sweep | P1 | new | fe-react (F2) | AC9 |
| TP-189 | S4 states: loading skeleton, empty "No AI work yet", loaded, failed; each row shows what, state with the readable reason (five reasons), triggered by (person or "Automatic"), paid by, model, tokens, when | rule | component | state table | P2 | new | fe-react (F2) | AC12 AC20 |
| TP-190 | **Run on my key**: with no key it offers **Add your key**; with one it posts `/api/assist/jobs/{id}/run` `{projectId}` with `x-model-key` and `x-model-id`, a `202` refreshes the row to `RUNNING`, a `409` refreshes it and says it was taken, `422` and `403` show their message | interaction | component | decision table | P1 | new | fe-react (F2) | AC13 AC14 |
| TP-191 | Without `project:contribute` Run, Cancel and Retry are not offered; a reader sees the list | rule | component | actor × operation | P1 | extend (`frontend/src/test/permissions.ts`) | fe-react (F2) | AC13 AC19 |
| TP-192 | Actions per state: Cancel on waiting, queued, running; Retry on failed only; Run on waiting and queued only (6 states × 3 actions) | state | component | decision table | P2 | new | fe-react (F2) | AC18 AC19 |
| TP-193 | Refetch every 5 s while a job is `QUEUED` or `RUNNING` (not at 4.9 s, yes at 5 s), none when nothing is; a failed refetch keeps the rows marked stale | temporal | component | BVA on the clock | P2 | new | fe-react (F2) | AC12 AC20 |
| TP-194 | J2 journey: settings → Server agent → provider, model, key, Save → Check → the job row turns `DONE` (3 steps); failure branch shows the reason | journey | component | journey walk | P1 | new | fe-react (F2) | AC8 AC10 J2 |
| TP-195 | J3 journey: More → AI work → a waiting row → Run on my key → running → done, `paid by` the person (2 steps); no key → Add your key; already taken → the row refreshes | journey | component | journey walk | P1 | new | fe-react (F2) | AC12 AC13 AC20 J3 |
| TP-196 | S5: **Connect by address** shows the MCP address with a copy action beside the existing token path; **Connected apps** lists name, project, may change, last used; empty; failed (gateway down) leaves the token region working | rule | component | state table | P2 | extend (`frontend/src/features/account/AssistantsPage.test.tsx:35`, `:40`, `:65`) | fe-react (F2) | AC21 AC22 |
| TP-197 | **Revoke** calls `DELETE /api/grants/{id}` after confirmation and the row leaves; a failed revoke keeps the row | interaction | component | equivalence | P2 | extend (`AssistantsPage.test.tsx:78`) | fe-react (F2) | AC22 |
| TP-198 | S6 loads `GET /api/authorizations/{id}`: client name and the host it returns to, the project picker (the person's projects), **May also change things** ticked, what it can never do; an unknown or expired request shows the expired state with no **Allow** | rule | component | state table | P2 | new | fe-react (F2) | AC21 |
| TP-199 | **Allow** mints `POST /me/assistants` named `<client> · <person> · <4 characters>`, pinned to the project, then approves with that token as `identityProof`; unticked sends read-only; the page then follows the URL the gateway returned. **Deny** mints nothing | interaction | component | equivalence | P2 | extend (`frontend/src/features/account/ConnectAssistantPage.test.tsx:42`, `:85`) | fe-react (F2) | AC21 AC23 |
| TP-200 | If approve fails the page revokes what it minted; two connects of one client within a minute get different names | state | component | state table | P1 | new | fe-react (F2) | AC21 AC23 |
| TP-201 | `identityProof` is always the freshly minted token — never the session cookie or JWT (the approve body is inspected) | rule | component | equivalence | P1 | new | fe-react (F2) | AC23 |
| TP-202 | Open redirect: the browser goes only to the URL in the gateway's answer, never to a query parameter; `javascript:` and `data:` answers are not followed | rule | component | equivalence | P1 | new | fe-react (F2) | AC21 |
| TP-203 | Signed out: the page sends the person to sign in and returns to the same `/assistant/consent?request=…` | journey | component | equivalence | P1 | new | fe-react (F2) | AC21 |
| TP-204 | J4 journey: copy the address → (the outside app opens S6) → pick a project → Allow → the connection shows → Revoke (4 steps); Deny returns with nothing granted | journey | component | journey walk | P1 | new | fe-react (F2) | AC21 AC22 AC23 J4 |
| TP-205 | Navigation: **AI work** under More, **Server agent** in `SETTINGS_SECTIONS` for `project:settings` holders only, **AI key** in the account menu; all hidden with AI off | rule | component | actor × screen | P2 | extend (`AppShell.test.tsx:141`, `:164`) | fe-react (F2) | AC8 AC24 |

### 10.13 The custody and gateway review (S1) — AC4, AC9, AC21, AC23

`qa-security` starts from this list; each row is a question it answers in `docs/security/039-custody-review.md`, with a test it adds where one can be written.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-206 | A stolen assistant credential (15 minutes): what it reaches (Member reach in one project), that it cannot mint, change settings or be refreshed, and that it dies with its token row | rule | review | threat walk | P1 | new | qa-security (S1) | AC4 AC23 |
| TP-207 | The gateway secret at the edge: `/api/v1/assist/gateway/*` is `404` through the proxy, `/healthz` is not exposed, the secret appears in no client bundle, response, log or span; the rotation steps work | rule | review | threat walk | P1 | new | qa-security (S1) | AC14 |
| TP-208 | An open redirect through consent: exact redirect matching, PKCE, `state`, schemes (the gateway half is in §10.9, the page half in §10.12) | rule | review | threat walk | P1 | new | qa-security (S1) | AC21 |
| TP-209 | A session offered as proof, and a **different person's** assistant token offered by a signed-in person: both must fail or be shown harmless | rule | review | threat walk | P1 | new | qa-security (S1) | AC23 |
| TP-210 | Keys and tokens in logs and spans: the gateway, Anvil's own logging, the API's request tracing (`CLAUDE.md`: a URL can carry a credential), the OTLP exporter | data | review | threat walk | P1 | new | qa-security (S1) | AC9 AC25 |
| TP-211 | A tool that reaches another company or project: each MCP tool's parameters against the credential's reach; `TCMS_PROJECT` unset on the MCP host behind the gateway | rule | review | threat walk | P1 | new | qa-security (S1) | AC7 AC11 |
| TP-212 | The `tcms_gateway` role holds no right on any table outside schema `gateway` (a `SELECT` on `app_user`, `api_token` and `server_agent` as that role is refused) | data | API | equivalence | P1 | new (adds a test in the Schema suite) | qa-security (S1) | AC23 AC9 |
| TP-213 | Instructions inside data: a card title that tells the model to delete or exfiltrate; the limits are the credential's reach and the delete refusal; recorded as accepted risk, no evaluation suite (plan D5) | rule | review | threat walk | P2 | new | qa-security (S1) | AC6 |
| TP-214 | Browser-facing chat: CSRF and CORS on `/api/chat` with a session cookie and custom headers; the spoofed `x-tcms-project` of a project the person cannot read is `404` | rule | review | threat walk | P2 | new | qa-security (S1) | AC1 AC7 |
| TP-215 | Anvil 0.1.0 itself: exact pin without a range, lockfile integrity hashes, what the licence and the security review (`releasing.md`, H10) require before custody serves real users | rule | review | threat walk | P2 | new | qa-security (S1) | AC21 |

### 10.14 The walk, the telemetry, the edge and what only a person can show (G1, H2, go-live)

G1 walks J1 to J4 on the local stack with the stub vendor (`TCMS_GATEWAY_VENDOR_URL`), or lists them unverified in the plan's `Status:`.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-216 | J1 walked: Ask → no key → add a key → ask a question on an issue page; the stub vendor's streamed answer appears, tool activity shows | journey | manual | journey walk | P1 | new | be-dotnet (G1) | AC1 AC2 AC3 J1 |
| TP-217 | J2 walked: set up the server agent, Check, the row turns `DONE`; then make the stub vendor refuse the key: the form is marked, jobs read `KEY_REFUSED`; a new key clears it | journey | manual | journey walk | P1 | new | be-dotnet (G1) | AC8 AC10 AC17 J2 |
| TP-218 | J3 walked: a job that needs a person waits; Run on my key; it is recorded paid by the person; the server agent does not also run it | journey | manual | journey walk | P1 | new | be-dotnet (G1) | AC12 AC13 AC20 J3 |
| TP-219 | J4 walked with a stand-in client (a script or `anvil` tooling playing the outside app, OQ16): connect, allow read-only, a write is refused, revoke, the next call is refused | journey | manual | journey walk | P1 | new | be-dotnet (G1) | AC21 AC22 AC23 J4 |
| TP-220 | A tool-using turn through the real API, gateway and MCP host changes an issue; the audit trail shows the AI actor; the scripted stub vendor attempts a delete and it is refused | journey | manual | equivalence | P1 | new | be-dotnet (G1) | AC2 AC5 AC6 |
| TP-221 | AI off: the stack without profile `assist` and `Tcms:Assist:Enabled` false shows no AI anywhere and everything else works | rule | manual | equivalence | P2 | new | be-dotnet (G1) | AC24 |
| TP-222 | The gateway stopped: the panel says unavailable with retry; AI work still loads; jobs stay pending; the rest of the product works | state | manual | equivalence | P2 | new | be-dotnet (G1) | AC2 AC24 |
| TP-223 | Telemetry smoke: after one check and one chat turn, `assist.job.claim`, `assist.job.result`, `gateway.job.run`, `tcms.assist.jobs` and `tcms.assist.tokens` are found (`deploy/local/smoke.sh`, `SMOKE_SPANS`); no span, log or metric carries a key, token, question or answer (Tempo and Loki queried for the walk's marker) | data | manual | equivalence | P1 | extend (`deploy/local/smoke.sh`) | be-dotnet (G1) | AC9 AC25 |
| TP-224 | Backend spans and counters named in plan §2 exist with their attributes and none sensitive (an in-process `ActivityListener` and meter listener over a claim and a result) | data | API | equivalence | P2 | new (capturing listener) | qa-api-dotnet (Q1) | AC9 AC25 |
| TP-225 | The edge and the profile: `docker compose --profile assist config` renders the `mcp` service without `TCMS_PROJECT`; through the proxy `/api/v1/assist/gateway/*` answers `404` and `/healthz` is not served (no task before G1 asserts either, OQ17) | rule | manual | equivalence | P1 | new | be-dotnet (G1) | AC14 AC11 |
| TP-226 | The old token-over-HTTP use of `/mcp` ends: with the profile on, a `tcms_` bearer at `/mcp` is answered with the gateway's OAuth challenge, not served (spec default; `tcms-mcp` stdio with a token is unchanged) | rule | manual | equivalence | P2 | new | be-dotnet (G1) | AC21 |
| TP-227 | Anvil's live checks against a real vendor and the owner's own key: one key test and one tool-using turn (`live-check`), then the browser example of `own-key.md`. Not run by an agent | journey | human | equivalence | P2 | new | human (H2) | AC1 AC2 |
| TP-228 | A real outside client (Claude and one more) connects to the instance's public `https` address and calls a tool; the person revokes it. Not run by an agent | journey | human | equivalence | P2 | new | human (go-live) | AC21 AC22 |
| TP-229 | Sign-off of S1's review before anyone outside the team is told (Anvil's H10) | rule | human | equivalence | P1 | new | human (go-live) | AC23 |

### 10.15 Cross-cutting: the contract, the schema, the export, the tenancy

Mostly `existing` from B1's and C1's gates (re-read this session, not re-run). The rows that B2 and B3 must change are `extend`.

| ID | Scenario (coverage target) | Layer | Level | Technique | Pri | Stamp | Executor | Trace |
|---|---|---|---|---|---|---|---|---|
| TP-230 | Contract: the sixteen operations and fourteen schemas pair with the server and the generated copies; both TypeScript copies and the C# models agree | rule | unit | equivalence | P2 | existing (`backend/tests/Tcms.ContractTests/ContractConventionTests.Pairing.cs:37`; `packages/client/src/test/shapesContract.test.ts:87`; `frontend`'s `contractPairing`) | suite `Tcms.ContractTests` | AC1 AC2 AC24 |
| TP-231 | After B3 the contract tests' recorded stubs are gone: `StubbedUntilPlan039` has no entry and the route-table count of 16 is unchanged | rule | unit | equivalence | P2 | extend (`ContractConventionTests.Pairing.cs:37`–`:43`, `ContractParameterBindingTests.cs`, `ContractRouteTableTests.cs`) | be-dotnet (B3) | AC8 AC10 AC13 |
| TP-232 | A credential-shaped string reaches a response only by a recorded decision: `AssistantCredential.token`, `CurrentAssistant.tokenId`, `AiJobClaimed.apiKey` (plan D8) | rule | unit | equivalence | P2 | existing (`packages/client/src/test/responseCredentials.test.ts:56`, `:65`) | suite `packages/client` | AC9 AC23 |
| TP-233 | Company export: `server_agent.key_ciphertext` is redacted, `ai_job_lease` is excluded, the token counts are kept on purpose | data | API | equivalence | P1 | existing (`backend/tests/Tcms.IntegrationTests/Provisioning/ExportRedactionSweepTests.cs:32`; `Harness/ExportCoverage.cs:39`–`:42`) | suite `Tcms.IntegrationTests` | AC9 |
| TP-234 | Tenancy: `server_agent` and `ai_job` are company-owned with forced RLS, `ai_job_lease` is instance-level (the ERD §0.1 exception); the table and policy counts moved deliberately | rule | unit | equivalence | P1 | existing (`backend/tests/Tcms.Assist.UnitTests/AssistRegistrationTests.cs:27`–`:29`; `backend/tests/Tcms.IntegrationTests/Schema/SchemaConventionTests.cs:109`) | suite `Tcms.Assist.UnitTests` | AC7 |
| TP-235 | The EF model matches the migrated database for the three tables and the two new columns | data | API | equivalence | P2 | existing (`backend/tests/Tcms.IntegrationTests/Schema/SchemaModelTests.cs`, green in B1's gate) | suite `Tcms.IntegrationTests` | AC9 |
| TP-236 | `V24` on a database at `V23` with existing assistant tokens and users: every token reads `purpose` `API`, every user `kind` `PERSON`, existing assistants still list and revoke; migrating without and with role `tcms_gateway` both succeed and the grant is applied only in the second | data | API | equivalence | P2 | extend (`Schema/ReleaseRebuildMigrationTests.cs:47`, `ScratchDatabase.MigrateTo` `Harness/ScratchDatabase.cs:20`) | qa-api-dotnet (Q1) | AC5 AC22 |
| TP-237 | The two partial unique indexes: a second live in-app row for one person and project, or a second live server-agent row for one project, is refused by the database; a revoked one does not block | data | API | equivalence | P2 | extend (`Schema/IntegrityTriggerTests.cs`, `Harness/ApiTokenRow.cs`) | qa-api-dotnet (Q1) | AC5 AC11 |
| TP-238 | The local suites stay as they are: `Tcms.Assist.UnitTests` (registration, validator, surface) and `Tcms.Server.UnitTests` `AssistSwitchTests` run in G1's per-project loop | rule | unit | equivalence | P3 | existing (`backend/tests/Tcms.Assist.UnitTests/`) | suite `Tcms.Assist.UnitTests` | AC24 |

### Traceability

| Item | Rows | Executors |
|---|---|---|
| AC1 | TP-108, TP-122, TP-130, TP-133, TP-136, TP-148, TP-160, TP-170, TP-174–180, TP-214, TP-216, TP-227, TP-230 | be-dotnet, fe-react, human, qa-api-dotnet, qa-security, suite `Tcms.ContractTests`, tooling-engineer |
| AC2 | TP-020, TP-121, TP-123, TP-125, TP-130–132, TP-164, TP-168–172, TP-180–181, TP-216, TP-220, TP-222, TP-227, TP-230 | be-dotnet, fe-react, human, qa-api-dotnet, suite `Tcms.ContractTests`, tooling-engineer |
| AC3 | TP-122, TP-167, TP-177, TP-180, TP-216 | be-dotnet, fe-react, tooling-engineer |
| AC4 | TP-009, TP-020, TP-022–025, TP-027, TP-033–035, TP-037, TP-121, TP-126, TP-206 | qa-api-dotnet, qa-security, tooling-engineer |
| AC5 | TP-015, TP-030–032, TP-039, TP-220, TP-236–237 | be-dotnet, qa-api-dotnet |
| AC6 | TP-127–129, TP-161, TP-213, TP-220 | be-dotnet, qa-security, tooling-engineer |
| AC7 | TP-018, TP-021–022, TP-024–026, TP-029, TP-036, TP-044, TP-058, TP-082, TP-086, TP-123–124, TP-126, TP-141, TP-146, TP-162, TP-172, TP-211, TP-214, TP-234 | fe-react, qa-api-dotnet, qa-security, suite `Tcms.Assist.UnitTests`, tooling-engineer |
| AC8 | TP-001–011, TP-015, TP-017–019, TP-042, TP-067, TP-105, TP-182–183, TP-186–187, TP-194, TP-205, TP-217, TP-231 | be-dotnet, fe-react, qa-api-dotnet |
| AC9 | TP-001–002, TP-006–007, TP-010, TP-012–015, TP-083, TP-117, TP-120, TP-160, TP-163, TP-183, TP-188, TP-210, TP-212, TP-223–224, TP-232–233, TP-235 | be-dotnet, fe-react, qa-api-dotnet, qa-security, suite `Tcms.ArchitectureTests`, suite `Tcms.IntegrationTests`, suite `packages/client`, tooling-engineer |
| AC10 | TP-066–069, TP-084, TP-115, TP-150–151, TP-185, TP-194, TP-217, TP-231 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC11 | TP-036–045, TP-068, TP-150, TP-162, TP-211, TP-225, TP-237 | be-dotnet, qa-api-dotnet, qa-security, tooling-engineer |
| AC12 | TP-017, TP-051–055, TP-065, TP-071, TP-112, TP-189, TP-193, TP-195, TP-218 | be-dotnet, fe-react, qa-api-dotnet |
| AC13 | TP-074–077, TP-080, TP-095, TP-136, TP-152–153, TP-190–191, TP-195, TP-218, TP-231 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC14 | TP-063, TP-069–073, TP-076, TP-078–079, TP-081, TP-085, TP-091, TP-104–105, TP-113, TP-118–119, TP-149, TP-153, TP-157, TP-190, TP-207, TP-225 | be-dotnet, fe-react, qa-api-dotnet, qa-security, tooling-engineer |
| AC15 | TP-005, TP-072, TP-077, TP-094, TP-097–102, TP-104, TP-114, TP-184 | be-dotnet, fe-react, qa-api-dotnet |
| AC16 | TP-068, TP-090, TP-155–156 | qa-api-dotnet, tooling-engineer |
| AC17 | TP-008, TP-016, TP-083, TP-093–096, TP-154, TP-184–185, TP-217 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC18 | TP-055, TP-061, TP-064, TP-079, TP-087–089, TP-113, TP-154, TP-159, TP-192 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC19 | TP-060–063, TP-091, TP-101, TP-103, TP-158, TP-191–192 | fe-react, qa-api-dotnet, tooling-engineer |
| AC20 | TP-056–059, TP-080, TP-084, TP-092, TP-150, TP-189, TP-193, TP-195, TP-218 | be-dotnet, fe-react, qa-api-dotnet, tooling-engineer |
| AC21 | TP-049–050, TP-129, TP-137, TP-140–144, TP-196, TP-198–200, TP-202–204, TP-208, TP-215, TP-219, TP-226, TP-228 | be-dotnet, fe-react, human, qa-api-dotnet, qa-security, tooling-engineer |
| AC22 | TP-032, TP-048–049, TP-145–146, TP-196–197, TP-204, TP-219, TP-228, TP-236 | be-dotnet, fe-react, human, qa-api-dotnet, tooling-engineer |
| AC23 | TP-028, TP-031, TP-033–034, TP-046–047, TP-075, TP-116, TP-138–139, TP-144, TP-147, TP-199–201, TP-204, TP-206, TP-209, TP-212, TP-219, TP-229, TP-232 | be-dotnet, fe-react, human, qa-api-dotnet, qa-security, suite `packages/client`, tooling-engineer |
| AC24 | TP-106–111, TP-132, TP-165–166, TP-205, TP-221–222, TP-230, TP-238 | be-dotnet, fe-react, qa-api-dotnet, suite `Tcms.Assist.UnitTests`, suite `Tcms.ContractTests`, tooling-engineer |
| AC25 | TP-133–134, TP-163, TP-173, TP-210, TP-223–224 | be-dotnet, fe-react, qa-api-dotnet, qa-security, tooling-engineer |
| J1 | TP-180, TP-216 | be-dotnet, fe-react |
| J2 | TP-194, TP-217 | be-dotnet, fe-react |
| J3 | TP-195, TP-218 | be-dotnet, fe-react |
| J4 | TP-204, TP-219 | be-dotnet, fe-react |

Every acceptance criterion and journey has at least one row. The criteria with the most rows are AC8 (26), AC14 (23), AC9 (23), AC23 (22); the fewest are AC16 (4), AC3 (5), AC6 (6), AC25 (7) (counts of rows tracing to the criterion) — AC6 and AC25 are 'never' claims, so each has one row per sink or path, not one per case. Top risks R1–R13 map to rows in §4.
AC1, AC2, AC3, AC6, AC21 and AC25 are **not API-observable** and have no Q1 row of their own; their evidence is
the gateway, component and walk rows.

## 11. Definition of Ready and Definition of Done

**Definition of Ready** — Q1 starts when each line is true by looking:

- [ ] `docs/test-cases/039-connect-ai.md` exists and every case cites a `TP-` row of this plan (TD2 done).
- [ ] `backend/db/migrations/V24__assist.sql` exists and `backend/Tcms.slnx` builds (B1 done; `git log` shows `4e18e0bd` or later).
- [ ] `docs/specs/openapi.yaml` holds the sixteen operations from `getAssist` to `reportAiJobResult` and `ContractModels.g.cs` has `AiJob`, `AiJobRun`, `AiJobClaimed`, `AssistantCredential`, `ServerAgent`.
- [ ] `Tcms:Assist:Enabled`, `GatewaySecret` (≥ 32 characters) and `SecretKey` (base64 of 32 bytes) are settable by `TcmsAppFactory.WithSettings`, and AI off is the default.
- [ ] §12's OQ1, OQ2, OQ4, OQ6, OQ7, OQ8, OQ10 and OQ20 each have an answer, or Q1 records the assumption it planned on beside the row.
- [ ] OQ5 is answered by the plan owner (does Q1 own the revoke half of AC22, row TP-048); otherwise Q1 builds it as planned and says so.
- [ ] Docker is running.

For B2, B3, T2, T3, F1 and F2: Q1 is merged and every `Acceptance/Assist/` test runs, red for its recorded reason and never for a compile error. For T2 and T3: `NODE_AUTH_TOKEN` is set (H1) and H2's result is written under H2 in the plan. For F1: T2's `chat-frames.json` exists.

**Definition of Done** — G1 checks each line:

- [ ] Every row of §10 whose executor is an agent has its automated test, or is listed as unverified in the plan's `Status:`; every Q1 test cites its `AC<k>` and `TP-` id as a `Category`, and every gateway and frontend test has both in its title.
- [ ] `dotnet build Tcms.slnx` has no warning; `dotnet format Tcms.slnx --verify-no-changes` is clean.
- [ ] `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Assist."` is all green, **no** test skipped or ignored, none edited after Q1 (a test believed wrong stays red as a dated `D<n>`).
- [ ] Every test project of `backend/tests/` is green one at a time, including `Tcms.Assist.UnitTests`, `Tcms.Server.UnitTests` (`AssistSwitchTests` updated by B3 from the `501` arms) and `Tcms.ContractTests`, where `StubbedUntilPlan039` has no entry left.
- [ ] Branch coverage ≥ 80% over the files the plan changed, per stack: backend from `backend/TestResults/coverage/Summary.txt`; `packages/gateway` from `vitest --coverage`; `frontend` over the changed `src/**` files.
- [ ] `packages`: build, lint, all workspaces' tests and `pack:release` are green; `toolScopes.test.ts` is in the run and fails when `tools.generated.json` is stale.
- [ ] `packages/gateway`: `npm ci`, build, lint and `vitest run --coverage` are green with `NODE_AUTH_TOKEN` set; no test reaches a real vendor (the vendor URL is loopback in every run).
- [ ] `frontend`: `npm run build`, `npm run lint` and `npm run test:run` are green.
- [ ] Every AC1–AC25 has at least one test that ran green, or is named in `Status:` as unverified with its reason. AC7's evidence is the two-project, two-company rows (TP-058, TP-026, TP-086); AC9's is the sweep, at-rest and log rows (TP-012, TP-013, TP-014) and the gateway and walk rows.
- [ ] The telemetry smoke finds `assist.job.claim`, `assist.job.result`, `gateway.job.run`, `tcms.assist.jobs` and `tcms.assist.tokens`, and the no-leak check (TP-223) holds.
- [ ] `docker compose --profile assist config -q` is clean and the `mcp` service renders without `TCMS_PROJECT` (TP-225).
- [ ] J1–J4 walked on the local stack with the stub vendor (TP-216–TP-219), or listed unverified in `Status:`.
- [ ] **H2, the go-live checks and S1's sign-off are not part of Done for G1.** They are the owner's. AC1 and AC2 are "built, unverified against a real vendor" until H2 records its result, and AC21–AC23 "built, unverified against a real outside client" until the go-live check does. DOC1's delivery note says so.
- [ ] S1's review exists, and each high or critical finding is fixed or accepted by the owner in the document.
- [ ] No key, token, question or answer appears in a span, metric or log line of either stack; the server agent's key is in no response, audit row, export file or query cache entry; the person's key is in no `/api/v1` request.
- [ ] Every open question of §12 is answered, or recorded in DOC1's delivery note as a criterion not delivered.

## 12. Assumptions & open questions

Every `#assumption` and `[TBD]` of this plan is a row here. The plan went ahead on the stated assumption; the
rows say who answers.

| ID | Question or assumption | Planned on | Row(s) | Who answers |
|---|---|---|---|---|
| OQ1 | `getServerAgent` is `project:read`; AC8 says a Member "sees only whether it is set up and working". Do they also see provider, model and the budget? | #assumption: visible (none is secret); only `keyHint` is withheld, as the schema table says | TP-008 | spec owner (`/product:plan-feature`) |
| OQ2 | `DELETE server-agent` when none exists: `204` or `404` | #assumption: `204`, idempotent | TP-010 | spec owner, `be-dotnet` (B2) |
| OQ3 | `PUT server-agent` carries no version although the table has `lock_version`; concurrent saves | #assumption: last write wins, never `500` | TP-019 | `be-dotnet` (B2) |
| OQ4 | An already issued credential after the person loses access: refused on its next call, or only the next credential (spec: "the next credential is refused") | #assumption: caps are evaluated per request, so refused at once | TP-029 | `be-dotnet` (B2) |
| OQ5 | Q1's class list and AC list omit AC22 (revoke by the assistant stops its next call), which is API-observable | #assumption: Q1 adds it to `CurrentAssistantTests`; listed in Q1's prompt | TP-048 | plan owner |
| OQ6 | A job back in `PENDING` waiting for its retry delay: `QUEUED` or `WAITING`? | #assumption: `QUEUED`, no reason | TP-055 | spec owner |
| OQ7 | A second `POST …/check` while one is open: the same job (spec: "deduplicated") or `409` | #assumption: `202` with the existing job | TP-066 | spec owner |
| OQ8 | Does an expired lease count toward the three attempts (spec: "the attempt counts") so a job abandoned three times ends `FAILED`? | #assumption: yes, `lease-expired` | TP-079 | spec owner, `be-dotnet` (B3) |
| OQ9 | `Tcms:Assist:SecretKey` changed after keys were stored ("strands stored keys") | #assumption: no `500`, no loop; the agent reads as refused | TP-083 | `be-dotnet` (B3) |
| OQ10 | Which month a run's tokens count in when the report arrives after midnight (`server_agent_tokens_month`) | #assumption: the month of the claim | TP-099 | spec owner |
| OQ11 | The agent removed while a job is `RUNNING`: the late report | #assumption: accepted, the job waits `NO_SERVER_AGENT` | TP-105 | `be-dotnet` (B3) |
| OQ12 | Audit action names for saving and removing a server agent are not given | [TBD]: Q1 reads them from B2's As built | TP-015 | `be-dotnet` (B2) |
| OQ13 | What the gateway does when a result report fails to reach the API | #assumption: retried a few times, then dropped; the lease recovers the job | TP-159 | `tooling-engineer` (T3) |
| OQ14 | AI off, or not a Manager: what a direct visit to `/account/ai`, `/projects/:id/ai` or the server-agent settings shows | #assumption: the not-found page when off, the forbidden state for a Member | TP-165, TP-182 | `fe-react` (F1, F2) |
| OQ15 | `page` for a route that is not a card, case, run or document | #assumption: none is sent | TP-172 | spec owner |
| OQ16 | J4 needs an outside client; none is local. What plays it in G1 | #assumption: a script that speaks the gateway's OAuth and `/mcp` | TP-219 | `be-dotnet` (G1) |
| OQ17 | Nothing before G1 asserts the edge rules (the gateway routes `404` at the proxy, `/healthz` not exposed, `mcp` without `TCMS_PROJECT`): O1's gate checks `config`, `healthz` and `anvil doctor` only | #assumption: G1's manual row and S1's review carry it; flagged for O1 | TP-225, TP-207 | plan owner |
| OQ18 | AC25 says what is asked and answered is not stored, but a job stores `summary` (≤ 2000, "what the run says it did") and `input` | #assumption: AC25 means **chat**; a job's summary is stored by design and swept for keys only | TP-133 | spec owner |
| OQ19 | AC5 "can be told apart": the audit response carries `actorTokenId` but no token `purpose` or name; no screen shows AI attribution | #assumption: told apart by joining to `api_token.purpose` in a probe; a reader of the API cannot | TP-030 | spec owner |
| OQ20 | The status for a wrong or missing gateway secret is not named | #assumption: `401` with no detail | TP-070 | `be-dotnet` (B3) |
| OQ21 | T2's stores for OAuth, usage and counters are Postgres; plan D3 names only a stub API and a stub vendor. Does T2's Vitest run have a Postgres | [TBD]: otherwise those sweeps use the in-memory plug and the Postgres store is covered by G1's walk | TP-133, TP-134 | `tooling-engineer` (T2) |
| OQ22 | "Cannot change anything if changing was not allowed" is enforced by the gateway; the assistant token itself writes over REST | #assumption: acceptable while the sealed token never leaves the gateway; S1 reviews the custody | TP-050, TP-206 | spec owner, `qa-security` (S1) |
| OQ23 | The supported-browser matrix is stated nowhere | #assumption: one current desktop Chrome | §2 | product owner |
| OQ24 | Anvil 0.1.0 is installed (T1) and passed a loopback dry run, but has never run against a real vendor (H2) and T2 has not configured it: the gateway rows describe the configuration the plan states, not an observed API | #assumption: Anvil behaves as its guides say; a difference is T2's defect to record and, for a vendor, H2's | §TP-121–148, §TP-149–163 | repository owner (H2), `tooling-engineer` (T2) |
| OQ26 | Q1's class list has no home for three rows: the span and counter names (TP-224) and the two migration rows (TP-236, TP-237) | #assumption: the spans row joins `AiJobResultTests`; Q1 adds `AssistMigrationTests` under `Acceptance/Assist/` for the other two | TP-224, TP-236, TP-237 | plan owner, `qa-api-dotnet` (Q1) |
| OQ25 | The model ids for OpenAI, Google and OpenRouter | **Answered 2026-12-21 by T1:** `gpt-6.2-sol`, `gemini-4-neon`, `openrouter/auto` (plan §2; unverified live until H2). Rows still use the Anthropic three until B1's seed lists the others | TP-108 | closed |
| OQ27 | T1's `vitest.config.ts` runs `src/**/*.test.ts` and `lint` covers `src scripts`; plan T2 and T3 name `packages/gateway/test/` (and `test/fixtures/chat-frames.json`) | #assumption: T2 widens `include` to `test/**` and `lint` to `test`, or puts tests under `src/`; the fixture path is the plan's | §TP-121–148, §TP-149–163 | `tooling-engineer` (T2), plan owner |

## 13. Review

Hostile review of this plan, run on 2026-12-21 against the checklist (scope closed, every version detected,
stated or `[TBD]`, every executor resolves, every `existing`/`detected` claim read this session, every Ready and
Done line checkable, no silent gap).

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | Q1's AC list and class list omit AC22's revoke half, which is API-observable | major | OQ5; planned in `CurrentAssistantTests`; Q1's prompt block names the rows |
| 2 | AC25 reads "what is answered is not stored" while a job stores `summary` and `input` | major | OQ18; planned as chat only; for the spec owner, not edited here |
| 3 | The edge rules (gateway routes `404`, `healthz` hidden, `mcp` without `TCMS_PROJECT`) are asserted by no task before G1 | major | OQ17; a G1 manual row, an S1 row; for the plan owner |
| 4 | "Read only" is enforced only in the gateway; the token behind it can write over REST | major | OQ22; TP-050 documents the boundary; S1 reviews custody |
| 5 | AC5 "told apart" has no reader-facing field (the token's `purpose` is not in a response) | minor | OQ19; planned as a probe |
| 6 | T2 names Postgres stores; D3 names none for the gateway's tests | minor | OQ21 |
| 7 | Anvil is installed but has never run against a real vendor, and T2 has not configured it; every gateway row is `new` and unobservable until T2 | major (known) | OQ24; the human rows are named, never faked |
| 7b | T1's gateway test config would not run `test/`, where T2 and T3's plan puts its tests and fixture, and lint skips it | major | OQ27; for T2 and the plan owner |
| 7c | T1 and H1 landed beside this task (uncommitted `packages/gateway/`, plan edits): §2, §6 and §7 were re-read after they landed and the stale lines ("does not exist", "H1 not done") corrected | minor | clean |
| 8 | `existing` stamps re-read this session: `AssistOptionsValidatorTests.cs` (`:22`–`:126`), `AssistSurfaceTests.cs:13`–`:34`, `AssistSwitchTests.cs:19`–`:57`, `AssistRegistrationTests.cs:27`–`:29`, `ModuleRules.cs:48`, `SchemaConventionTests.cs:109`, `ExportCoverage.cs:39`–`:42`, `ExportRedactionSweepTests.cs:32`, `CredentialProtectionTests.cs:18`/`:22`/`:35`, `CredentialReachTests.cs:30`/`:277`, `server.test.ts:339`/`:365`/`:409`/`:457`, `http.test.ts:103`–`:327`, `AssistantsPage.test.tsx:40`–`:78`, `ConnectAssistantPage.test.tsx:42`–`:85`, `AppShell.test.tsx:107`–`:243`, `ContractConventionTests.Pairing.cs:37`, `shapesContract.test.ts:87`, `responseCredentials.test.ts:56`/`:65`, `AuthSurfaceTests.cs:16`, `Seed.Ingestion.cs:38`, `AssistantClient.cs:13`, `TcmsAppFactory.cs:24`/`:65`/`:85` | — | clean |
| 8b | `ExportRedactionSweepTests`, `Tcms.ContractTests` and the `Schema` suites were read, not run this session; B1's gate output (plan B1 As built) is the evidence | minor | stated in §7 |
| 9 | Every executor name resolves: `qa-api-dotnet`, `tooling-engineer`, `be-dotnet`, `qa-security` (found in the library's agent folders), `fe-react` (the plugin), `qa-test-case-designer` (the chain); `H2` and go-live are human tasks of the plan | — | clean |
| 10 | Field rows are at most a third of the inventory | — | clean: 238 rows; field 8 (3%), rule 109, state 44, data 33, journey 16, temporal 13, interaction 10, concurrency 5. Stamps: new 191, extend 37, existing 10 (the feature has almost no tests yet; the 37 `extend` rows reuse the harness, the race pattern, the export sweep and the shell tests). Priorities: P1 123, P2 104, P3 11 |
| 11 | Scope closed: AC1–AC25 and J1–J4 each in §3 (S1–S18 in), eleven further items out or deferred with reasons | — | clean |
| 12 | No scenario calls a real vendor; no browser e2e suite | — | clean: only H2 uses a real key, run by a person; J1–J4 are RTL plus G1's walk |
| 13 | Every AC1–AC25 and J1–J4 traces to at least one row; every risk R1–R13 has rows | — | the matrix and §4, both generated from §10's columns |
