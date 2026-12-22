# Test basis — Connect AI (039)

**Spec:** `docs/specs/2026-12-20-connect-ai-design.md` (sha256 `07374cc59a1b`) · **Test plan:** `docs/test-plans/039-connect-ai.md` v1 (2026-12-21) · **Plan:** `docs/plans/039-connect-ai.md` §2 · **Contract:** `docs/specs/openapi.yaml` (the `assist` tag) · **Suite:** `docs/test-cases/039-connect-ai.md`
**Derived:** 2026-12-21 at `a1921ddd`. Documents only: the behaviour is not built. The one `#observed` line is the loopback stub (`packages/gateway/src/stub.ts:18`, `:92`).

## 1. Summary
A person asks an assistant on any screen with their own model key; it acts with the product's tools as that person, at Member reach at most. A Manager gives a project a server agent for unattended work. Work with no key waits, and a Member can run it on their own. An outside assistant connects by address.

## 2. Actors
| Actor | Can |
|---|---|
| Anyone signed in | add a key, ask, connect an outside assistant to a project they read |
| Member (`project:read`, `project:contribute`) | list, run, cancel, retry AI work |
| Manager (also `project:settings`) | set up, check, switch off, remove the server agent |
| Server agent | Member reach in its own project only; no person's account |
| Gateway | holds the gateway secret; claims and reports |

No person's role holds `project:read` without `project:contribute` (roles spec §A3); only the CI credential does (Q-2).

## 3. Journeys
| Id | Actor and goal | Source |
|---|---|---|
| J1 | Anyone: add a key, then ask about what is on screen | `## Experience` J1, AC1–AC3 |
| J2 | Manager: set up the server agent and see it work | J2, AC8–AC10, AC17 |
| J3 | Member: see waiting AI work and run it on their key | J3, AC12–AC14, AC20 |
| J4 | Anyone: connect an outside assistant and revoke it | J4, AC21–AC23 |

## 4. Rules, with risk band (impact × likelihood)
| Id | Condition | Source | Band |
|---|---|---|---|
| BR-1 | An AI never sees or changes more than its person (server agent: its project) | AC4, AC7, AC11 | **P1** |
| BR-2 | No AI deletes anything | AC6 | **P1** |
| BR-3 | A person's key reaches no API request or store; the server agent's is write-only | AC1, AC9, AC25 | **P1** |
| BR-4 | An outside assistant never holds the person's session; revoke stops the next call | AC22, AC23 | **P1** |
| BR-5 | A job runs once and is paid once; budget by UTC month | AC13–AC15 | **P1** |
| BR-6 | Waiting reason, in order: needs a person, no agent, agent off, key refused, budget spent | `## Data flow` | **P1** |
| BR-7 | Retry after 1 and 5 minutes, third failure `FAILED`; run limits 30 steps, 200 000 tokens, 10 minutes; lease 15 minutes | `## Error handling`, plan §2 | P1 |
| BR-8 | Refused key holds the project's jobs; a new key clears it | AC17 | P1 |
| BR-9 | AI off: no entry point, `404`, nothing else changes | AC24 | P1 |
| BR-10 | Who triggered, who paid, model and tokens on every job; AI changes attributed | AC5, AC20 | P2 |

## 5. Calculations
| Id | Figure | Formula | Source |
|---|---|---|---|
| C-1 | Month's spend | Σ (input + output tokens) of jobs paid by the server agent whose month is the current UTC month; `spent ⇔ sum ≥ budget`. Input + output is `#assumption` (Q-4) | AC15, `## Data model` |
| C-2 | Job tokens | Σ over all attempts | `## Data model` |
| C-3 | Key hint | the last 4 characters | AC9 |

## 6. Data dictionary
| Field | Range | On violation |
|---|---|---|
| `apiKey` | 8–500 characters; required first time and on provider change | `400` |
| `model` | in the instance list for `provider` | `400` |
| `monthlyTokenBudget` | 1 000 – 1 000 000 000; default 2 000 000 | `400` |
| key prefix (browser) | `sk-ant-` Anthropic; `sk-or-` OpenRouter (before `sk-`); `sk-` OpenAI; `AIza` Google | unrecognised |
| chat | 20 turns a minute per person per project | refused |
| grant | 90 days, no refresh | refused |
| assistant credential | 15 minutes | `401` |

## 7. States
Stored `PENDING`, `RUNNING`, `DONE`, `FAILED`, `CANCELLED`; shown `PENDING` as `QUEUED` or `WAITING`. Allowed: claim, result, limit or third failure, retryable failure / refused key / expired lease, retry from `FAILED`, cancel from `PENDING` or `RUNNING`. Every other transition is `409` (`## Data model` diagram).

## 8. Connections
Built from documents only (no business-model area for AI): marked thin.

| Id | Connection | Invariant or effect at risk | Source |
|---|---|---|---|
| X1 | `api_token` gains AI rows | the assistants list and revoke must not show or touch them; existing tokens stay `API` | `## Data model`, plan §2 |
| X2 | `app_user` gains the server-agent row | it must not appear as a person anywhere | `## Data model` |
| X3 | audit trail | an AI's change is not the person's click | AC5 |
| X4 | company export | no key in the archive | AC9 |
| X5 | project deletion | settings, token row and unattended jobs go with it | `## Error handling` |
| X6 | loss of project or company access | the next credential is refused | `## Error handling` |
| X7 | token rate limit | covers the assistant credential | `## API surface` |
| X8 | `packages/mcp` | the delete refusal; the gateway is a host that cannot confirm | `## Architecture` |
| X9 | public `/mcp` | the old token-over-HTTP use ends; stdio with a token is unchanged | `## Defaults taken` |
| X10 | tenancy | company A's job, key or lease never reaches B | `## Data model` |
| X11 | Account → Assistants and `POST /me/assistants` | consent mints an ordinary assistant token; the token path still works | `## Data flow`, S5 |
| X12 | shell and navigation | four new entry points, all hidden when off | `### Navigation` |

## Open questions and flags
Numbered in the suite (`Q-1`…`Q-9`, end of file). The test plan's `OQ1`–`OQ27` are its own.
