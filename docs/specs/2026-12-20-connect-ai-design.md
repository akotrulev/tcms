# Connect AI Design

**Date:** 2026-12-20 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F6

Written in a queued session with no direction question asked: review `## Defaults taken` and
`## Engineering calls`, the first three defaults most of all. Code cited here is on `master` (the .NET
backend, `backend/src/Tcms.<Module>/`). Anvil facts were read from its repository at 0.1.0
(`~/RiderProjects/anvil`, commit `86e71db`).

## Goal

A person adds their own model key and from then on asks an assistant on any screen, which answers
using the product's own tools as that person. A Manager gives a project a server agent for work nobody
is at the keyboard for. AI work that has no key to run on waits where people can see it, and any Member
can run it on their own. A person can also connect an outside assistant by address, without pasting a
token.

In: the Anvil gateway beside the API and how it is deployed; own key; the in-app assistant; the server
agent; AI jobs with who triggered them and who paid; limits on spend; outside assistants through the
gateway. Out: any particular automatic job (F7, F11, F12, F13 and F14 each bring their own). The one
job kind built here is the server-agent check.

Four words used below (`docs/business-model/glossary.md`): the **assistant** is a person's outside AI
app; the **in-app assistant** is the one in the product's screens; the **server agent** is a project's
own; an **AI job** is one piece of stored AI work.

## Architecture

```mermaid
flowchart LR
    spa[Web app] -->|session| api[.NET API]
    spa -->|session + own key| gw[gateway, Node]
    out[Outside assistant] -->|OAuth + MCP| gw
    gw -->|MCP, internal| mcp[packages/mcp]
    mcp -->|REST, assistant credential| api
    gw -->|claim jobs, report results| api
    gw -->|model calls| vendor[Model vendor]
    api --> db[(Postgres)]
    gw --> gwdb[(Postgres, schema gateway)]
```

- **The gateway** is `packages/gateway`: Anvil 0.1.0's gateway placed in front of the existing
  `packages/mcp` HTTP server (D1), plus one route of ours and one job runner. Anvil gives the
  OAuth server, the chat loop, the own-key handling, the usage record, rate and run limits.
- **The .NET API never calls a model.** It stores the server agent's settings and the AI jobs, issues
  the credentials the gateway acts with, and decides what is allowed (D3).
- **Every AI action goes through the MCP tools as somebody**, with at most a Member's reach (D16):
  the person (in the app, or from an outside assistant), or the project's server agent.
- **Nothing is deleted by AI.** `packages/mcp` already refuses a delete from a host that cannot ask the
  person to confirm it (`server.ts`, `withheldConsent`), and the gateway is such a host.
- **Off until switched on.** An instance with `Tcms:Assist:Enabled` false shows no AI anywhere and
  needs none of the new secrets.

## Components

| Component | Where | Does |
|---|---|---|
| `Tcms.Assist` (new module) | `backend/src/Tcms.Assist/` | Server-agent settings, AI jobs, the job-kind registry, the routes the gateway calls |
| Assistant credential | `Tcms.Identity` (the port), `Tcms.Auth` (signs and reads it) | A 15-minute credential with a Member's reach, tied to a token row, so audit can name it |
| Gateway | `packages/gateway/` (its own npm project) | Chat, outside-assistant sign-in, running jobs on the server agent's or a person's key |
| Own key and chat | `frontend/src/features/account/`, `frontend/src/features/assistant/` | The key in the browser, the chat panel, AI work, the consent page |

`Tcms.Assist` references only the foundation modules. A later feature adds a job by registering a kind
in `Tcms.Assist` (`IAiJobKind`: the kind's name, its title, its instructions, the tools it may use,
what happens when it ends) and enqueuing it (`IAiJobs.EnqueueAsync`) from a handler of an outbox
event. An enqueue carries `requestedBy` (the person, or nobody), `unattended` and a `dedupeKey`.

## Data flow

**Asking the in-app assistant.**

1. The panel posts `{text, threadId?, page?}` to `/api/chat` with the session, `x-model-key`,
   `x-model-id` and, inside a project, `x-tcms-project`.
2. The gateway asks the API who this is (`GET /me`), then exchanges the session for an assistant
   credential bound to that project (`POST /assist/sessions`).
3. It runs the model on the person's key with the MCP tools that credential lists, streaming the answer.
4. A change the assistant makes is an ordinary API call: validated, permission-checked and audited
   under the person and the in-app assistant's token row.

**The server agent running a job.**

1. The job is stored `PENDING`. The gateway asks for work every 5 seconds
   (`POST /assist/gateway/jobs/claim`).
2. The API picks the oldest job that may run now: unattended, the project's server agent set up,
   switched on, its key not refused, and this month's budget not spent. It answers the instructions,
   input, tool names, limits, the model and its key, and an assistant credential for the server agent.
3. The gateway runs it and reports the outcome and the token counts
   (`POST /assist/gateway/leases/{leaseId}/result`).

**Running a waiting job on one's own key.** The AI work screen posts to the gateway
(`/api/assist/jobs/{jobId}/run`) with the session and the key. The gateway claims the job as that
person (`POST …/ai-jobs/{jobId}/claim`), answers `202` at once, runs it with the key held only in
memory, and reports the result the same way. The browser may close.

**An outside assistant connecting.** The assistant registers and sends the person to
`/assistant/consent`. Signed in, the person picks a project and whether it may change things. The page
mints an ordinary assistant token (`POST /me/assistants`) and hands it to the gateway as the proof of
who they are; the gateway checks that it is an assistant token, seals it, and uses it for that
assistant's calls only.

**Job states.** Stored: `PENDING`, `RUNNING`, `DONE`, `FAILED`, `CANCELLED`. Shown: a `PENDING` job
reads `QUEUED` when the server agent will pick it up, else `WAITING` with one reason, computed at read
time: `NEEDS_A_PERSON` (not unattended), `NO_SERVER_AGENT`, `SERVER_AGENT_OFF`, `KEY_REFUSED`,
`BUDGET_SPENT`, in that order.

## Error handling

| Case | What happens |
|---|---|
| No own key | The panel says so and links to `/account/ai`; no request goes to the gateway |
| Vendor refuses a person's key, or their quota is spent | The panel says which, keeps the key, never switches to another |
| Vendor refuses the server agent's key, or its quota is spent | The job returns to `PENDING`, the agent is marked, jobs wait `KEY_REFUSED`, settings say so; saving a new key clears it |
| Vendor error or rate limit on a job | Tried again after 1 and 5 minutes; the third failure is `FAILED` with its code; a Member can retry |
| Run reaches its step or token limit, or 10 minutes | `FAILED` (`run-limit` or `run-timeout`); no automatic retry |
| Gateway restarts mid-run | The lease (15 minutes) expires and the job is claimable again; the attempt counts |
| Gateway down | The panel says the assistant is unavailable, with retry; jobs stay pending; the rest of the product is unaffected |
| Two claims of one job | The second gets `409` |
| Job cancelled while running | The result is refused (`409`); changes already made stay |
| MCP server unreachable | The panel says the tools could not be reached (`503`); a job is retried |
| Project or company access lost | The next credential is refused; an unattended job of a deleted project goes with it |

## Testing

- **API:** acceptance tests in `backend/tests/Tcms.IntegrationTests/Acceptance/Assist/`, with a test
  job kind registered by the test host and no model anywhere.
- **Gateway:** Vitest against the real `packages/mcp` host, a stub TCMS API and a stub model vendor on
  loopback. No test reaches a real vendor.
- **Web:** Vitest and RTL journey tests, with the dev-fault seam driving gateway failures.
- **By a person, once:** Anvil's live checks against a real vendor before the gateway is built, and a
  real outside client against the public address before anyone outside the team is told.

## Acceptance criteria

1. **AC1** A person adds a model key under Account → AI, sees the provider recognised, picks a model and
   tests it. The key stays in their browser (the tab, or the device if they ask) and reaches no API
   request and nothing the product stores.
2. **AC2** With a key, on any signed-in screen they ask a question and get a streamed answer drawn from
   what they can see; inside a project the assistant acts in that project, and on a card, case, run or
   document page it knows which one they are looking at.
3. **AC3** With no key, the panel offers to add one and no model is called.
4. **AC4** The in-app assistant has at most a Member's reach: a Manager's assistant cannot change
   project settings or people.
5. **AC5** A change made by an AI is recorded under who it acted as, the person or the server agent,
   and can be told apart from the person's own click.
6. **AC6** No AI deletes anything: not the in-app assistant, not an outside assistant connected through
   the gateway, not the server agent.
7. **AC7** An assistant never returns what its person cannot see: another project, another company.
8. **AC8** A Manager sets up, changes, switches off and removes a project's server agent; a Member is
   refused (`403`) and sees only whether it is set up and working.
9. **AC9** The server agent's key is write-only: no response, log, audit row or company export holds it;
   the Manager sees its last four characters.
10. **AC10** A Manager checks the server agent; the job runs on the project's key and ends `DONE` with
    the model and token counts, or says why not.
11. **AC11** The server agent has a Member's reach in its own project and none anywhere else, and needs
    no person's account or grant.
12. **AC12** A job with no key to run on stays listed as waiting, with its reason.
13. **AC13** Any Member runs a waiting job on their own key; it is recorded as paid by them and the
    server agent does not also run it. A person without `project:contribute` cannot.
14. **AC14** A job runs once: a second claim is refused, and an abandoned run becomes claimable after
    its lease.
15. **AC15** When this calendar month's (UTC) server-agent tokens reach the project's budget, no further
    job starts on it; a new month or a higher budget lets waiting jobs run.
16. **AC16** One run stops at its step and token limits.
17. **AC17** A refused key marks the server agent, holds its jobs and tells the Manager; a new key clears
    it.
18. **AC18** A vendor failure is retried twice, then the job reads `FAILED` with its reason, and a
    Member can retry it.
19. **AC19** A Member cancels a waiting or running job; a cancelled job never reads `DONE`.
20. **AC20** Every job shows who triggered it (a person or "Automatic"), who paid (the server agent or a
    person), the model and the tokens.
21. **AC21** An outside assistant connects by address: the person signs in, sees its name and where it
    will send them, picks one project, and allows reading, or reading and changing. It then works as
    them with a Member's reach, and cannot change anything if changing was not allowed.
22. **AC22** The connection is listed under Account → Assistants; revoking it stops the assistant's next
    call.
23. **AC23** Connecting an outside assistant can never give it the person's own session.
24. **AC24** On an instance with AI switched off, no AI entry point shows and everything else works.
25. **AC25** What a person asks and what is answered is not stored by the product.

## Data model

**Engine:** PostgreSQL 17 (detected, `compose.yaml`), migrations by DbUp (`backend/db/migrations/`).

### Builds on

| Entity | Owner (module · schema) | Defined in | This feature |
|---|---|---|---|
| `api_token` | Identity | `V1__initial_schema.sql`; `docs/specs/2026-12-12-two-project-roles-design.md` | adds `purpose` |
| `app_user` | Identity (instance-level) | `V1__initial_schema.sql` | adds `kind`; one seeded row |
| `audit_event` | Tenancy | `V1__initial_schema.sql` | unchanged; `actor_token_id` now names AI rows too |
| Project | Project | §3 | unchanged |

### Conventions

All per §3: UUIDv7 ids from `IIdGenerator`, `company_id` first with forced RLS, `TimeProvider`, UTC.

### Entities

| Entity | Owning module | Purpose | Lifecycle states | Volume | New or changed |
|---|---|---|---|---|---|
| Server agent | Assist | A project's AI settings and key | enabled, disabled; key refused | ≤ 1 a project | new |
| AI job | Assist | One piece of AI work and its cost | `PENDING → RUNNING → DONE \| FAILED \| CANCELLED` | hundreds a project a month | new |
| AI job lease | Assist (instance-level) | Finds the company of a result report | one per running job | ≤ a few | new |

### Tables

#### `server_agent` — Assist, new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK |
| `company_id` | uuid | no | — | FK `company`; RLS |
| `project_id` | uuid | no | — | FK `project` ON DELETE CASCADE |
| `provider` | text | no | — | `anthropic`, `openai`, `google`, `openrouter` |
| `model` | text | no | — | one of the instance's model list when saved |
| `key_ciphertext` | bytea | no | — | AES-256-GCM |
| `key_hint` | text | no | — | last 4 characters |
| `enabled` | boolean | no | `true` | |
| `monthly_token_budget` | bigint | no | `2000000` | `> 0` |
| `key_refused_at` | timestamptz | yes | — | set on a vendor refusal, cleared by a new key |
| `key_refused_code` | text | yes | — | the refusal's code |
| `created_at`, `updated_at` | timestamptz | no | `now()` | |
| `updated_by` | uuid | no | — | FK `app_user` |
| `lock_version` | bigint | no | `0` | |

UNIQUE (`company_id`, `project_id`), which also serves the lookup by project.

#### `ai_job` — Assist, new

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK |
| `company_id` | uuid | no | — | RLS |
| `project_id` | uuid | no | — | FK `project` ON DELETE CASCADE |
| `kind` | text | no | — | a registered job kind |
| `title` | text | no | — | ≤ 200, fixed at enqueue |
| `input` | jsonb | no | `'{}'` | ids and short values, ≤ 16 kB |
| `dedupe_key` | text | yes | — | one open job per key |
| `status` | text | no | `'PENDING'` | `PENDING`, `RUNNING`, `DONE`, `FAILED`, `CANCELLED` |
| `unattended` | boolean | no | — | whether the server agent may run it |
| `requested_by` | uuid | yes | — | FK `app_user`; null is the product itself |
| `payer` | text | yes | — | `SERVER_AGENT`, `PERSON`; set at claim |
| `paid_by` | uuid | yes | — | FK `app_user`, set when `PERSON` |
| `provider`, `model` | text | yes | — | of the last run |
| `input_tokens`, `output_tokens` | bigint | no | `0` | summed over attempts |
| `server_agent_tokens_month` | date | yes | — | first day of the month the server agent's tokens count in |
| `attempts` | int | no | `0` | |
| `next_attempt_at` | timestamptz | no | `now()` | |
| `lease_until` | timestamptz | yes | — | while `RUNNING` |
| `error_code` | text | yes | — | last failure |
| `summary` | text | yes | — | ≤ 2000, what the run says it did |
| `created_at`, `started_at`, `finished_at` | timestamptz | mixed | | the last two nullable |
| `lock_version` | bigint | no | `0` | |

**Indexes**

| Index | Columns | Serves |
|---|---|---|
| `ai_job_list_idx` | (`company_id`, `project_id`, `created_at` DESC, `id` DESC) | the AI work list |
| `ai_job_claim_idx` | (`company_id`, `next_attempt_at`) WHERE `status IN ('PENDING','RUNNING')` | the claim |
| `ai_job_dedupe_idx` UNIQUE | (`company_id`, `project_id`, `kind`, `dedupe_key`) WHERE `status IN ('PENDING','RUNNING')` | one open job per key |
| `ai_job_month_idx` | (`company_id`, `project_id`, `server_agent_tokens_month`) | the month's spend |

**Retention:** kept with the project; it is the record of who paid.

#### `ai_job_lease` — Assist, instance-level, new

`lease_id uuid PK`, `company_id uuid NOT NULL FK company`, `job_id uuid NOT NULL FK ai_job ON DELETE
CASCADE`, UNIQUE (`job_id`). No RLS: a result report has no session, so this is how its company is
found, as `api_token_lookup` does for a token. It joins the ERD §0.1 exception list.

#### `api_token` — changed

`purpose text NOT NULL DEFAULT 'API'`, one of `API`, `IN_APP_ASSISTANT`, `SERVER_AGENT`. The last two
have no `api_token_lookup` row, so no secret opens them, and are left out of every token list.
UNIQUE NULLS NOT DISTINCT (`company_id`, `owner_id`, `project_id`) WHERE `purpose =
'IN_APP_ASSISTANT' AND revoked_at IS NULL`; UNIQUE (`company_id`, `project_id`) WHERE `purpose =
'SERVER_AGENT' AND revoked_at IS NULL`.

#### `app_user` — changed

`kind text NOT NULL DEFAULT 'PERSON'`, one of `PERSON`, `SERVER_AGENT`.

### Reference and seed data

One `app_user` row, the same on every instance: id `10000000-0000-4000-8000-0000000000a1`, email
`server-agent@system.invalid`, name `Server agent`, `ACTIVE`, no password, `kind = 'SERVER_AGENT'`.
It is nobody's account: it cannot sign in, be invited or be granted anything. **Existing data &
backfill:** none.

### Diagrams

```mermaid
stateDiagram-v2
    [*] --> PENDING
    PENDING --> RUNNING: claim
    RUNNING --> DONE: result
    RUNNING --> FAILED: limit, or third failure
    RUNNING --> PENDING: retryable failure, refused key, lease expired
    FAILED --> PENDING: retry
    PENDING --> CANCELLED: cancel
    RUNNING --> CANCELLED: cancel
```

Every other transition is a `409`.

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `server_agent`, `ai_job`, `ai_job_lease` | Assist | — | — |
| `api_token`, `app_user` | Identity | Assist, Auth | Identity's public services |
| schema `gateway` | the gateway (Anvil's own tables: OAuth, usage record, counters) | nobody else | role `tcms_gateway`, which holds no right on any other table |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | `V24__assist.sql` | the three tables, the two columns and indexes, the seeded row, schema `gateway` with its grants when role `tcms_gateway` exists | `V1`, `V16`; applies after whatever F3–F5 landed (`V19`–`V23`) | yes: new tables, columns with constant defaults |

### Open questions

None.

### Routed to `data-architect`

None.

## Experience

**Frontend agent:** `fe-react` · **Discipline:** `design:app-structure`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Top bar, launcher, project tabs | `frontend/src/app/{TopBar,ProjectTabs,nav}` | adds the assistant button and one project destination |
| Project settings sections | `frontend/src/app/nav.ts` (`SETTINGS_SECTIONS`) | adds Server agent |
| Account → Assistants | `frontend/src/features/account/{AssistantsPage,ConnectAssistantPage}.tsx` | adds connecting by address and its connections |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | anyone signed in | ask the assistant about what is on screen | many times a day | routine | AC2–AC7 |
| U2 | Member | see AI work and run what waits on their key | weekly | money | AC12–AC14, AC19, AC20 |
| U3 | anyone signed in | add, test or forget their key | rare | money | AC1 |
| U4 | Manager | set up and check the server agent | rare | money | AC8–AC10, AC15, AC17 |
| U5 | anyone signed in | connect an outside assistant and revoke it | rare | access | AC21–AC23 |

### Navigation

**Shell:** the existing 48px top bar. New: an **Ask** button in the top bar on every signed-in screen
(opens the panel, one click); **AI work** under the project's More; **Server agent** in project
settings (Manager); **AI key** in the account menu. All hidden when AI is off.

### Journeys

**J1 — U3 then U1** (target 4 steps): Ask → panel says no key → **Add your key** (S2) → paste, pick a
model, **Test and save** → back on the screen, type, send (`POST /api/chat`). Failure: the test says
why the key was refused and nothing is saved. **Acceptance:** AC1, AC2, AC3.

**J2 — U4** (target 3): settings → Server agent (S3) → provider, model, key, **Save**
(`PUT server-agent`) → **Check** (`POST server-agent/check`) → the job row turns `DONE`. Failure: the
row says why; a refused key marks the form. **Acceptance:** AC8, AC9, AC10, AC17.

**J3 — U2** (target 2): More → AI work (S4) → a waiting row's **Run on my key**
(`POST /api/assist/jobs/{id}/run`). Failure: no key → **Add your key**; already taken → the row
refreshes. **Acceptance:** AC12, AC13, AC14, AC20.

**J4 — U5** (target 4): copy the address from S5 into the outside app → it opens S6 → pick project,
**Allow** → the connection shows on S5 → **Revoke**. Failure: **Deny** returns to the app with nothing
granted. **Acceptance:** AC21, AC22, AC23.

### Screens

#### S1 — Assistant panel

**Route:** none, a side sheet over any signed-in screen · **Actors:** all
**Page type:** conversation · **Surface:** sheet (it must sit beside what is being asked about)
**Primary action:** Send · secondary: Stop, New conversation
**Regions:** header (project in scope, model) · transcript with tool activity · composer
**States:** no key · ready · answering (Stop) · failed (key, quota, rate, unavailable), each with its action
**Data needed:** whether AI is on · the current project and record · the person's key summary
**Test ids:** `Assistant.OpenButton` · `Assistant.Panel` · `Assistant.Input` · `Assistant.SendButton` · `Assistant.StopButton` · `Assistant.Transcript` · `Assistant.AddKeyLink`
**Serves:** U1 · **Journeys:** J1

The panel says once, above the composer, that answers go to the chosen vendor under the person's own
account. A conversation lasts as long as the tab.

#### S2 — AI key

**Route:** `/account/ai` · **Actors:** all · **Page type:** settings form
**Primary action:** Test and save · secondary: Forget key
**Regions:** current key (provider, model, last 4, where kept) · form (key, model, remember on this device)
**States:** none · testing · saved · refused (why) · list of models unavailable (retry)
**Data needed:** the instance's model list
**Test ids:** `AiKey.KeyInput` · `AiKey.ModelSelect` · `AiKey.RememberCheckbox` · `AiKey.SaveButton` · `AiKey.ForgetButton`
**Serves:** U3 · **Journeys:** J1

#### S3 — Server agent

**Route:** `/projects/:projectId/settings/server-agent` · **Actors:** Manager (others reach AI work, not this)
**Page type:** settings form · **Primary action:** Save · secondary: Check, Remove
**Regions:** state (on, off, key refused) · form (provider and model, key write-only, switched on, monthly token budget) · this month's use against the budget
**States:** loading · not set up · loaded · failed · saving
**Data needed:** settings without the key, its last 4, tokens used this month, the refusal
**Test ids:** `ServerAgent.ModelSelect` · `ServerAgent.KeyInput` · `ServerAgent.EnabledSwitch` · `ServerAgent.BudgetInput` · `ServerAgent.SaveButton` · `ServerAgent.CheckButton` · `ServerAgent.RemoveButton`
**Serves:** U4 · **Journeys:** J2

#### S4 — AI work

**Route:** `/projects/:projectId/ai` · **Actors:** anyone with `project:read`; actions need `project:contribute`
**Page type:** list · **Primary action:** Run on my key (per waiting row) · secondary: Cancel, Retry
**Regions:** server-agent state line · list (what, state and reason, triggered by, paid by, model, tokens, when)
**States:** loading · empty ("No AI work yet") · loaded · failed. Refreshes while anything is running or queued
**Data needed:** jobs with their states and reasons, newest first
**Test ids:** `AiWork.List` · `AiWork.Row` · `AiWork.RunButton` · `AiWork.CancelButton` · `AiWork.RetryButton`
**Serves:** U2 · **Journeys:** J3

#### S5 — Account → Assistants — changed

Adds **Connect by address** (the MCP address with copy) beside the existing token path, and a
**Connected apps** region: name, project, may change, last used, **Revoke**. States: loading, empty,
failed (the gateway is down: the token region still works).
**Test ids:** `Assistants.McpAddress` · `Assistants.ConnectionList` · `Assistants.RevokeButton`
**Serves:** U5 · **Journeys:** J4

#### S6 — Allow an assistant

**Route:** `/assistant/consent?request=<id>` · **Actors:** all, signed in (sign-in returns here)
**Page type:** confirmation · **Primary action:** Allow · secondary: Deny
**Regions:** who asks (name, the host it returns to) · project picker · "May also change things" (on) · what it can never do (delete, settings, people)
**States:** loading · loaded · expired or unknown request · failed
**Data needed:** the pending request, the person's projects
**Test ids:** `Consent.ProjectSelect` · `Consent.WriteCheckbox` · `Consent.AllowButton` · `Consent.DenyButton`
**Serves:** U5 · **Journeys:** J4

### Rendering plan

**Pattern:** all csr — signed-in working tool, a Vite SPA.

```yaml
rendering_plan:
  stack: vite-spa
  routes:
    - { route: /account/ai, mode: csr, signals: [signed-in, form], cache: none }
    - { route: /projects/:projectId/settings/server-agent, mode: csr, signals: [signed-in, form], cache: none }
    - { route: /projects/:projectId/ai, mode: csr, signals: [signed-in, live-list], cache: query-client }
    - { route: /account/assistants, mode: csr, signals: [signed-in], cache: query-client }
    - { route: /assistant/consent, mode: csr, signals: [signed-in, one-off], cache: none }
  acceptance: ["no route needs server rendering or search indexing"]
```

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose on this screen |
|---|---|---|
| all | `GET /api/v1/assist` | whether AI shows; the model list |
| S1 | `POST /api/chat` (gateway) | ask and stream |
| S2 | `POST /api/chat/key-test` (gateway) | test the key |
| S3 | `GET`, `PUT`, `DELETE …/server-agent`, `POST …/server-agent/check` | settings |
| S4 | `GET …/ai-jobs`, `…/cancel`, `…/retry`, `POST /api/assist/jobs/{id}/run` (gateway) | list and act |
| S5 | `GET`, `DELETE /api/grants` (gateway) | connections |
| S6 | `GET /api/authorizations/{id}`, `…/approve`, `…/deny` (gateway), `POST /api/v1/me/assistants` | consent |

### Cross-cutting

**Density:** the list's, on S4 · **Accelerators:** `Mod+J` opens the panel; Enter sends ·
**Notification surface:** inline; a job's outcome is on its row, no notification centre ·
**First run:** the panel's no-key state is the introduction.
**Responsiveness budget:** every press acknowledged ≤ 100 ms · a loading region shows a skeleton at
300 ms and says so at ~4 s, failing with retry · no layout shift when the panel opens · the first words
of an answer are shown as they arrive.

### Open questions

None.

## API surface

### Builds on

| What | Defined in | This feature |
|---|---|---|
| `/api/v1`, problem+json, `{items,page,size,total}`, session and `tcms_` bearer | §3; `docs/specs/openapi.yaml` | unchanged |
| `GET /me`, `GET /me/permissions`, `GET /projects` | `openapi.yaml` | answer an assistant credential as they answer a token |
| `POST /me/assistants`, `DELETE /me/assistants/{id}` | `openapi.yaml`, `Tcms.Identity/AssistantService.cs` | used by the consent page and by revoke |

### API-wide contract

Per §3 and `openapi.yaml`. New here: two callers that are not a session or a token.
**The assistant credential** is a signed bearer of 15 minutes (`typ` `at+assist`), accepted wherever a
token is and capped like one. **The gateway secret** is a bearer that opens only
`/api/v1/assist/gateway/**`, which the reverse proxy does not expose.

### Endpoint map

| Service | Resource | Method | Path (under `/api/v1`) | Name | Auth | Success |
|---|---|---|---|---|---|---|
| Assist | Assist | GET | `/assist` | `getAssist` | any signed-in | 200 |
| Assist | Server agent | GET | `/projects/{projectId}/server-agent` | `getServerAgent` | `project:read` | 200 |
| Assist | Server agent | PUT | `/projects/{projectId}/server-agent` | `saveServerAgent` | `project:settings` | 200 |
| Assist | Server agent | DELETE | `/projects/{projectId}/server-agent` | `removeServerAgent` | `project:settings` | 204 |
| Assist | Server agent | POST | `/projects/{projectId}/server-agent/check` | `checkServerAgent` | `project:settings` | 202 |
| Assist | AI jobs | GET | `/projects/{projectId}/ai-jobs` | `listAiJobs` | `project:read` | 200 |
| Assist | AI jobs | GET | `/projects/{projectId}/ai-jobs/{jobId}` | `getAiJob` | `project:read` | 200 |
| Assist | AI jobs | POST | `…/ai-jobs/{jobId}/cancel` | `cancelAiJob` | `project:contribute` | 200 |
| Assist | AI jobs | POST | `…/ai-jobs/{jobId}/retry` | `retryAiJob` | `project:contribute` | 200 |
| Assist | AI jobs | POST | `…/ai-jobs/{jobId}/claim` | `claimAiJob` | session, `project:contribute` | 200 |
| Assist | Sessions | POST | `/assist/sessions` | `openAssistantSession` | session only | 200 |
| Identity | Assistants | GET | `/me/assistants/current` | `getCurrentAssistant` | an assistant token | 200 |
| Identity | Assistants | DELETE | `/me/assistants/current` | `revokeCurrentAssistant` | an assistant token | 204 |
| Assist | Gateway | GET | `/assist/gateway/models` | `listGatewayModels` | gateway secret | 200 |
| Assist | Gateway | POST | `/assist/gateway/jobs/claim` | `claimNextAiJob` | gateway secret | 200, 204 |
| Assist | Gateway | POST | `/assist/gateway/leases/{leaseId}/result` | `reportAiJobResult` | gateway secret | 204 |

On an instance with AI off, everything above but `GET /assist` answers `404`.

### Shared schemas

| Schema | Fields |
|---|---|
| `AssistModel` | `provider`, `id`, `label` |
| `ServerAgent` | `configured`, `enabled`, `provider?`, `model?`, `keyHint?` (only with `project:settings`), `monthlyTokenBudget`, `tokensThisMonth`, `keyRefusedCode?`, `updatedAt?` |
| `AiJob` | `id`, `kind`, `title`, `state` (`QUEUED`, `WAITING`, `RUNNING`, `DONE`, `FAILED`, `CANCELLED`), `waitingReason?`, `requestedBy?` (user ref), `payer?`, `paidBy?` (user ref), `provider?`, `model?`, `inputTokens`, `outputTokens`, `errorCode?`, `summary?`, `createdAt`, `startedAt?`, `finishedAt?` |
| `AiJobRun` | `leaseId`, `jobId`, `kind`, `instructions`, `input`, `tools[]`, `credential`, `maxSteps`, `maxTokens`, `deadline` |
| `AssistantCredential` | `token`, `expiresAt` |

### Validation & error contract

**Standard set:** `docs/specs/validation-catalog.md`. Referential integrity: `projectId`, then
`jobId` inside it (another project's job is `404`). State transitions: the diagram above; anything else
is `409`. Rate limiting: the existing token limit covers the assistant credential.

### Endpoints

**`getAssist`** — `{enabled, models: AssistModel[]}`; `models` is empty when off. **Acceptance:** AC1, AC24.

**`saveServerAgent`** — body `{provider, model, apiKey?, enabled, monthlyTokenBudget}`; `apiKey`
(8–500 characters) is required the first time and when `provider` changes; `model` must be in the
model list for `provider` (`400`); budget `1000`–`1000000000`. A new key clears the refusal. Creates
the server agent's token row. **Acceptance:** AC8, AC9, AC17.

**`getServerAgent`**, **`removeServerAgent`** — `200` with `configured: false` when none. Remove deletes
the settings and the key and revokes its token row; pending jobs then wait. **Acceptance:** AC8, AC9.

**`checkServerAgent`** — enqueues `agent.check` (unattended, deduplicated); `409`
`server-agent-not-configured` when none. The check asks the model to call `tcms_whoami` and name the
project. **Acceptance:** AC10, AC11.

**`listAiJobs`**, **`getAiJob`** — `?state=&page=&size=`, newest first. **Acceptance:** AC12, AC20.

**`cancelAiJob`**, **`retryAiJob`** — cancel from `PENDING` or `RUNNING`; retry from `FAILED`, resetting
the attempts. **Acceptance:** AC18, AC19.

**`claimAiJob`** — a `PENDING` job, waiting or queued; marks `RUNNING`, `payer: PERSON`; the credential
is the caller's own, bound to the job's project; `409` `job-not-claimable` otherwise. A token or an
assistant credential is `403`. **Acceptance:** AC13, AC14.

**`claimNextAiJob`** — adds `{provider, model, apiKey}` to `AiJobRun`; `payer: SERVER_AGENT`, the
credential is the server agent's. `204` when nothing may run. **Acceptance:** AC10, AC14, AC15, AC16.

**`reportAiJobResult`** — `{outcome: DONE|FAILED|RETRY|KEY_REFUSED, errorCode?, summary?, model,
inputTokens, outputTokens}`. `RETRY` returns the job to `PENDING` with `next_attempt_at` 1 or 5 minutes
on, and becomes `FAILED` on the third; `KEY_REFUSED` returns it to `PENDING` and, for the server agent,
records the refusal. Unknown or expired lease `404`; cancelled job `409`, but the tokens are still
counted. **Acceptance:** AC10, AC15, AC17, AC18.

**`openAssistantSession`** — `{projectId?}`; `404` for a project the caller cannot read.
**Acceptance:** AC2, AC4, AC5, AC7.

**`getCurrentAssistant`**, **`revokeCurrentAssistant`** — `{tokenId, name, projectId?}`; `403` for a
session, a CI credential or an assistant credential. **Acceptance:** AC22, AC23.

### The gateway's own routes

Not in `openapi.yaml`: Anvil's (`/mcp`, `/.well-known/oauth-*`, `/authorize`, `/token`, `/register`,
`/revoke`, `/api/chat`, `/api/chat/key-test`, `/api/authorizations/*`, `/api/grants*`, `/healthz`) and
one of ours, `POST /api/assist/jobs/{jobId}/run` `{projectId}` with the session, `x-model-key` and
`x-model-id`: `202`; `422` `byo_key_rejected`, `403` `byo_model_not_allowed`, `409`
`job-not-claimable`, `401`/`403` as the API answered the claim. **Acceptance:** AC13.

### Pagination, filtering & sorting

Per §3; `ai-jobs` sorts by `createdAt` descending, then `id`.

### Versioning & deprecation

Additive only.

### Outbound webhooks

None.

### Consumers

| Consumer | Resources used | Notes |
|---|---|---|
| Web app | assist, server agent, AI jobs | |
| Gateway | sessions, claims, results, current assistant | |
| `@tcms/client` | the generated types | no new CLI or MCP command in this feature |

### Open questions

None.

## Integrations

### Builds on

| Dependency | Defined in | This feature |
|---|---|---|
| Postgres | §3 | a second role and schema for the gateway |
| `@tcms/mcp` HTTP server | `packages/mcp`, `deploy/compose.prod.yaml` (profile `mcp`) | runs inside the network, behind the gateway |

### Register

| # | System | What it does for us | Direction | Protocol | Criticality | Account owner | Status |
|---|---|---|---|---|---|---|---|
| X1 | Model vendors (Anthropic, OpenAI, Google, OpenRouter) | answers and job runs | outbound | HTTPS | degraded | each person; each project's Manager | keys are theirs `#confirmed` |
| X2 | GitHub Packages | serves Anvil 0.1.0 at build time | outbound | npm | critical for builds only | the repository owner | read token to be issued (plan 039 H1) |
| X3 | Outside assistant apps | connect by address | both | OAuth 2.1 + MCP | optional | each person | real clients unverified |

### Dependencies

#### X1 — Model vendors

Reached only by the gateway, through Anvil's model plugs. The key travels per request in a header and
is never stored or logged by the gateway. Timeout: the run's 10 minutes; a key test 20 s. Retries: a
job's, above; a chat turn is not retried. Data crossing: the question, page context and what the tools
return, under the account of whoever pays. **Acceptance:** AC1, AC2, AC10, AC17, AC18.

#### X2 — GitHub Packages

`@akotrulev/*` pinned to `0.1.0` with no range; `.npmrc` names the registry and reads
`NODE_AUTH_TOKEN`. Only `packages/gateway` depends on it, so the web app, the CLI and the public copy of
the repository build without a token. Licence: PolyForm Noncommercial; commercial use needs the
owner's paid licence, which is theirs to grant.

#### X3 — Outside assistant apps

The gateway must be reachable on the instance's public `https` address for cloud apps (Claude,
ChatGPT); a local app works on a local one. Sign-in is the custody shape: the gateway keeps one sealed
assistant token per connection. Anvil requires a security review before custody serves real users.
**Acceptance:** AC21–AC23.

### Secrets

| Secret | Store | Environments | Provisioned by | Needed by | Rotation | Status |
|---|---|---|---|---|---|---|
| `TCMS_ASSIST_SECRET_KEY` | `.env` / `/etc/tcms/tcms.env` | local, lab, prod | operator | API: seals server-agent keys | strands stored keys | new |
| `TCMS_GATEWAY_SECRET` | same | same | operator | API and gateway | restart both | new |
| `TCMS_GATEWAY_SEALER_KEY` | same | same | operator | gateway: seals assistant tokens | people reconnect | new |
| `TCMS_GATEWAY_DB_PASSWORD` | same | same | operator | gateway | restart | new |
| `NODE_AUTH_TOKEN` (CI: `ANVIL_READ_TOKEN`) | developer's shell, repository secret | build only | repository owner | `npm ci` of the gateway | on expiry | plan 039 H1 |

### Failure matrix

| System | If it is slow | If it is down | If it returns garbage | User-visible effect |
|---|---|---|---|---|
| Vendor | the answer streams late; a job ends at 10 minutes | chat says so; job retried, then `FAILED` | refused as a provider error | AI only |
| GitHub Packages | the build waits | the gateway image cannot be built | `npm ci` fails on the integrity check | nothing running is affected |
| Outside app | its own | its own | the gateway refuses the request | that connection only |

### Blocking unknowns

| # | Unknown | Owner | Needed by | Blocks |
|---|---|---|---|---|
| 1 | A read token for Anvil's packages | repository owner | the gateway | plan 039 H1 |
| 2 | Whether Anvil installs from the registry and runs against a real vendor | repository owner | the gateway | plan 039 T1, H2 |

### Local development

The API and the web app run with AI off and need nothing new. Building the gateway needs the read
token. Running it locally needs no vendor account: a stub vendor on loopback answers, chosen by a
setting the gateway refuses in production.

### Routed to `devops-engineer`

| Need | Why |
|---|---|
| Gateway image, compose profile `assist`, proxy routes, CI job, database role | it is a second deployable |

## Decisions from the interview

None: no direction question was open. Settled by the system plan and used as given: D1 (the gateway in
front of `packages/mcp`), D2 (whoever triggers pays), D3 (REST and tools only), D16 (an assistant does
Member work), D20 (Anvil from GitHub Packages, exact), D25 (.NET), D27 (`tooling-engineer`).

## Defaults taken

| Call | Practice it follows |
|---|---|
| No AI deletes anything | Destructive actions need a person who can be asked; the MCP server already refuses otherwise |
| Conversations are not stored: they last as long as the tab (and are gone on a gateway restart) | The least data kept, with no retention rule to get wrong |
| The assistant may create and edit, not only read, without a confirmation step | It acts with the person's own reach and every change is audited under them |
| Server-agent budget is in tokens, per project per calendar month (UTC), seeded at 2,000,000 and editable | Vendors bill tokens; the product has no price table |
| A run is limited to 30 steps, 200,000 tokens and 10 minutes | Agent runners' usual guard against loops |
| A person's spend has no monthly limit in the product; their vendor console sets it | It is their account |
| Chat is limited to 20 turns a minute per person per project | Ordinary abuse guard |
| AI is off on an instance until the operator switches it on | A new outbound dependency is opt-in |
| Members see that a server agent exists and whether it works; only Managers see its settings' key hint | Least needed to understand why work waits |
| Any Member may cancel, retry or run a waiting job | They share the project's work |
| An outside connection is for one project, lasts 90 days, may change things unless unticked | Matches today's assistant tokens |
| Model list: `claude-sonnet-5-5` (first), `claude-haiku-5-5`, `claude-opus-5-5`, one current model each for OpenAI, Google and OpenRouter; the operator edits it in configuration | A seeded default that can be changed |
| The key is kept for the tab unless "Remember on this device" is ticked | Anvil's own default, and the safer one |
| AI work is a page under the project's More, not a tab | Read weekly, not daily |
| Cloud apps are sent to `/mcp` on the instance; the old token-over-HTTP use of `/mcp` ends (the `tcms-mcp` stdio path with a token is unchanged) | One public MCP address; the HTTP token path was never switched on for the lab |

## Engineering calls

- **The assistant credential is a short signed bearer tied to an `api_token` row**, not a minted token
  per turn: no table of secrets, one stable actor in audit, revocable. Passed over: minting an
  `api_token` per session; a gateway secret that may act as anyone.
- **The server agent is one instance-wide `app_user` plus a token row per project**, so every
  `created_by` and audit column keeps working. Passed over: acting as the Manager who set it up.
- **Outside assistants use Anvil's custody shape** with an ordinary assistant token as the proof;
  `session` shape would need the gateway trusted to act as anyone.
- **The in-app conversation id carries the project**: the gateway names the principal
  `<userId>:<projectId>` when `x-tcms-project` is sent, so tool connections and limits never cross
  projects.
- **The write tools are told apart by a generated file** (`packages/gateway/src/tools.generated.json`,
  from `packages/mcp`'s definitions, checked by a test there); write tools need the `write` scope.
- **The gateway offers destructive-hinted tools to its models** through Anvil's permissions hook,
  because most write tools also hold a delete arm; the MCP server refuses the delete itself.
- **The web app takes no Anvil package.** It speaks the gateway's HTTP answers with its own small
  client, so `frontend/` and the public copy build with no token and keep one styling system. A fixture
  shared with the gateway's tests pins the stream's shapes.
- **`packages/gateway` is its own npm project**, outside the `packages/` workspace, for the same reason.
- **Jobs are pulled, not pushed**: the gateway polls, holds nothing between runs, and a lease covers a
  restart.
- **`SecretCipher` moves to `Tcms.Tenancy`** so `Tcms.Assist` can seal with its own key; `Tcms.Assist`
  may not reference `Tcms.Integration`.
- **The model list lives in the API's configuration**; the web and the gateway read it from there.
- **No model evaluation suite in this feature.** Reach, attribution and limits are deterministic and
  tested; answer quality is evaluated where a feature depends on it (F7 on).
