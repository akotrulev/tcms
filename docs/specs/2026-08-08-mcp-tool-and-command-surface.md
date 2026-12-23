# MCP Tool and CLI Command Surface Design

**Date:** 2026-08-08 · **Written by:** `ep-brainstorming`

Closes **§8 question 1** of [`docs/plans/2026-08-08-mcp-server-wip-plan.md`](../plans/2026-08-08-mcp-server-wip-plan.md)
— *"the command and tool list itself"*, which that plan calls **the only genuinely blocking one**.
It is what phases 4, 5, 7 and 8 of that plan's §7 are waiting for.

It also discharges the plan's §9 standing obligation to **read the `documentation` module before
answering**: §6w specified `list_criteria` and `get_doc_page` against a module that did not exist
when it was written, and what that module turned out to be changes two of the ten read tools §6w
named. §6 of the WIP plan moves from `[OPEN]` to `[SETTLED]` on this document.

**2026-12-12 (plan 034): the roles and permission keys this document names are superseded.** ~~Viewer, Test Engineer, Test Lead, Project Manager~~ are retired; a project has a Manager and Members, `Agent` equals Member, and the 59 project keys are 11 ([roles spec](2026-07-30-tcms-roles-permissions-naming.md) §A2–§A3; its §A8 maps each old key to its new one). The design reasoning below is kept as written; struck role names mark the statements that no longer hold, and on 2026-12-20 the gate tables and `Gate:` lines were rewritten with the adapters (plan 034 T1); the prose around them names the keys as they were.

**No code changes here.** This is a design, and the implementation plan is a separate artifact.

---

## 0. What the reading found, before any design

Four facts about the shipped system, each of which invalidates something §6w assumed. They are
listed first because three of the five reversals in §7 follow directly from them.

1. **There is no `acceptance_criterion` table and no migration has ever proposed one.** §6w.4's
   criteria model is unbuilt backend work (its own slice 1). So `list_criteria` has no data source,
   and `coverage_summary` — specified as three-axis coverage *over criteria* — has none either.
2. **This product already decided what a requirement is, and it is not a criterion row.** ERD
   resolved question #18: there is deliberately **no `requirement` table**; a requirement is a
   `doc_block`, and traceability is a query over `doc_link` joining blocks to the cases that verify
   them. `documentation/package-info.java` opens with this as the decision the whole module is built
   around. So the grounding surface §6w wanted from `list_criteria` exists — it is the doc page, and
   it is richer than a criteria list, because a block's id is permanent and links target
   `(page_id, block_id)`.
3. **`doc_link` has a writer** (§93, `BlockLinkService`) and `DocBlockView.links` is real and served.
   `POST …/doc-pages/{pageId}/blocks/{blockId}/links` is gated `doc:edit`, which is **inside the
   `Agent` grant** — so §6w's Wave-2 `link_case_to_criterion` is buildable today under a different
   name. **`package-info.java`'s "What is deliberately not built" section still says `doc_link` has
   no writer**; `DocBlockView` records the supersession and the package comment does not. That is a
   stale-comment defect to fix in the first implementation phase, not a design question.
4. **Per-block `coverage` is deliberately absent and will not be a tool.** `DocBlockView` states the
   reason: its five required fields include `passed`/`failed`/`notRun`, which are `test_execution`
   joined to `test_case` — two modules `documentation` may not name — and §81's rule puts a
   three-module query in `work`. When it lands it is a **field on an existing tool's response**, not
   a tool.

Two more facts that shape the surface rather than reverse it:

5. **88 REST paths; the `Agent` role holds 23 permissions** (`V40` §6). Reading the shared library
   (`GET /conditions`, `GET /shared-steps`) needs only `case:read` — `library:manage` gates the
   *writes* (`ConditionService`, line 97: *"Readable, and `library:manage` is not held"*). So §6w's
   `list_conditions` is buildable for an agent that cannot write the library, which is the intended
   shape.
6. **`audit_event` has no `via` column.** It has `actor_user_id`, `actor_token_id`, `action`,
   `user_agent` and `request_id`. §6w.3's *"every tool call writes an `audit_event` with … `via = MCP`"*
   was written against a table that does not have that column.

---

## 1. Architecture — one client, one core, two adapters

```
docs/specs/openapi.yaml
        │  npm run gen:api  (phase 4)
        ▼
generated TS client                     ← the only thing that makes an HTTP request
        │
        ▼
COMMAND CORE                            ← the rules that must not diverge
  · display-key resolution (TC-42 ⇄ uuid)
  · Idempotency-Key generation
  · lockVersion / If-Match threading
  · refusal copy (§6.2's 404-vs-403 table)
  · pagination and output-size budgets
        │
   ┌────┴────┐
   ▼         ▼
 CLI       MCP server
(ph. 5,7)   (ph. 8)
```

**Neither adapter contains a request.** The CLI and the MCP server are deliberately *different
shapes* (§2), so everything that differs between them must be presentation and nothing else. Every
rule whose divergence would be a defect — an edit that forgot `If-Match`, a refusal that named a
role it should not have — lives in the core, once.

### Why the two shapes differ

| | CLI | MCP |
|---|---|---|
| Reader | a person at a terminal | a model with a context budget |
| Cost of a wide surface | ~zero — `--help` is paged, and nobody loads all of it | high — definitions and results consume context; descriptions truncate at **2KB**, output warns at 10K tokens and is **capped at 25K** |
| Right granularity | close to REST, one command per operation | workflow-shaped, ~21 tools over 88 paths |

The WIP plan's §6 states the MCP half of this directly: *"Roughly 80–90 REST paths are in scope. **Do
not mirror them.**"* The mirror was considered and refused for a second reason beyond size: Claude
Code defers tool definitions behind tool search by default, **but the Messages API connector needs
`defer_loading` set explicitly and other clients do not defer at all**. A surface that is only
affordable in one client is a surface that breaks in the others.

---

## 2. The rule that decides the tool count

> **A tool never spans two permissions on its write path.**

§6w.3 filters `tools/list` by permission — *"an agent shown a tool it cannot use will call it, be
refused, and retry"*. A tool spanning two gates is therefore either **hidden** from a caller who
holds one of them, or **listed** for a caller who 403s on half of it. Both are the failure the
filtering exists to prevent, arriving through the merge.

Stated precisely, because the loose form is wrong: **a tool may merge arms only when every role that
can reach the tool holds all the arms' permissions together.** Three consequences, all real:

- `tcms_write_doc_page` merges create, edit, link-block and unlink-block. All four are `doc:edit`.
  ~~One gate, one tool.~~ → **five arms and two gates since §212**: `publish` joined them, and the
  merge is legal only because `V52` (§210) granted `doc:publish` to ~~Test Engineer~~ (retired 2026-12-12; roles spec §A8). Before it, that
  key was Lead-only while `doc:edit` was held by everyone who writes, so folding the two would have
  hidden the whole tool from every contributor — this rule's first consequence, exactly. **A tier
  widening is what makes an arm mergeable**, and it is the second time: `suite:delete` joined
  `tcms_write_suite` in §211 on the same migration. `tcms_write_run` is the third, taking
  `run:close` beside `run:create` — where the role that would have broken the merge is
  `Automation Service`, which holds the first without the second and is not a reachable
  intersection because `V41` made it non-assignable.
- `tcms_review_comment` and `tcms_review_verdict` are **two tools, and the first draft of this
  document had them as one.** The merge looked safe from the catalogue — no role holds a `*:review`
  without `case:comment` — and it is wrong, because the catalogue is not what a token holds. **The
  effective set is an intersection** (`evaluate(ownerId, projectId) ∩ permissionsOf(token.roleId)`),
  so a ~~**Viewer**-owned agent token comes out holding `case:comment` and no `*:review` at all~~ → (2026-12-12: no role splits
  the two any more; roles spec §A3). A
  merged tool would be hidden from a caller who can legitimately comment. `ReviewSubjectType` binds
  the three review keys per subject and `COMMENT_PERMISSION = "case:comment"` covers all three (§A3 —
  `suite:comment` and `plan:comment` deliberately do not exist), so commenting is one tool across
  subjects and verdicts are another.

  **The general form of the mistake is worth stating, because §2's rule is easy to apply to the wrong
  set:** the question is never *"does a role hold both"*, it is *"does every **reachable
  intersection** hold both"* — and the reachable intersections are `Agent ∩ each of the five
  assignable roles`. Checking the other multi-gate tools against that set clears them: ~~`Viewer`
  contributes nothing to any of them, and Test Engineer and up hold each tool's arms entire~~ (retired 2026-12-12; roles spec §A3). Two of
  those clearances rest on `Automation Service` being **non-assignable** (`V41`) and so never an
  owner — it is the one role holding `result:submit` without `run:execute`, and `case:read` without
  `report:view`. §134 is load-bearing for this surface in three separate places.
- **The same rule splits the status transitions apart, which is not where they look like they
  belong.** Submitting for review costs *edit* rights, not review rights — the contract says so per
  artifact, and §6g is the reason: `PUT …/suites/{id}/status`'s forward moves are `suite:manage`,
  `PUT …/plans/{id}/status`'s are `plan:edit`, and a case's `SUBMIT_FOR_REVIEW` is `SET_STATUS` with
  `lifecycleStatus: IN_REVIEW`. So submit is an arm of each **write** tool and never of
  `tcms_review`, and the approve moves are absent from all of them because `Agent` holds no
  `*:approve`.
- `tcms_write_case` merges create and edit — **and it is §134 that makes this safe.** `case:create`
  without `case:edit` exists in exactly one role, `Automation Service`, where it is additionally
  qualified *quarantine only*. That role is a CI credential, it is now non-assignable (`V41`), and it
  never carries this surface: an MCP token carries `Agent`. Had the two token roles been collapsed —
  the simplification §134 refused — this merge would list a create-only caller a tool whose edit arm
  403s.

The count below is the **outcome** of this rule, not a target.

---

## 3. The MCP surface — ~~21~~ ~~26~~ ~~28~~ ~~30~~ ~~34~~ ~~37~~ ~~39~~ ~~43~~ ~~44~~ ~~45~~ ~~51~~ ~~52~~ ~~54~~ ~~56~~ ~~58~~ ~~59~~ ~~61~~ ~~63~~ 65 tools (plan 049 T1 added `tcms_read_home` and `tcms_write_digest`, §3.25; plan 040 T1 added `tcms_write_sorting`, §3.16; plan 044 T1 `tcms_read_pack` and `tcms_write_pack`, §3.20; plan 048 T1 `tcms_read_refinement` and `tcms_write_refinement`, §3.21; plan 045 T1 `tcms_read_runbook`, `tcms_write_runbook` and `tcms_write_runbook_run`, §3.22; plan 047 T1 `tcms_read_case_suggestions` and `tcms_write_case_suggestions`, §3.23; plan 046 T1 `tcms_read_findings` and `tcms_write_finding`, §3.24)

Namespaced `tcms_*`. `projectId` and `companyId` **do not appear in any schema** (§4.1).

| # | Tool | Gate(s) | Wraps | Status |
|---|---|---|---|---|
| 1 | `tcms_whoami` | none | `GET /me`, `GET /me/permissions` | **Buildable** |
| 2 | `tcms_orient` | `project:read` | project detail + classification + statuses + suites + tags + case counts | **Buildable** |
| 3 | `tcms_search_cases` | `project:read` | `GET …/cases` (full filter block + facets) | **Buildable** |
| 4 | `tcms_open_case` | `project:read` | `GET …/cases/{caseId}` (+ `…/history`, `…/versions` on request) | **Buildable** |
| 5 | `tcms_list_suites` | `project:read` | `GET …/suites`, `GET …/suites/{suiteId}` | **Buildable** |
| 6 | `tcms_list_library` | `project:read` | `GET …/conditions`, `GET …/shared-steps` | **Buildable** (read-only by design — §0.5) |
| 7 | `tcms_doc_tree` | `project:contribute` | `GET …/doc-pages` | **Buildable** |
| 8 | `tcms_open_doc_page` | `project:contribute` | `GET …/doc-pages/{pageId}` | **Buildable** |
| 9 | `tcms_write_doc_page` | `project:contribute` | `POST`/`PATCH …/doc-pages`, block link `POST`/`DELETE`, `PUT …/doc-pages/{pageId}/status`, **`PUT`/`DELETE …/plans/{planId}/document`** (022 T3b — §3.0b) | **Buildable after §4.2** |
| 10 | `tcms_write_case` | `case:create` + `project:contribute` | `POST`/`PATCH …/cases`, submit-for-review | **edit arm buildable; create arm blocked — §5** |
| 11 | `tcms_write_suite` | `project:contribute` | `POST`/`PATCH …/suites`, membership, `PUT …/status` (submit / withdraw only) | **Buildable after §4.2** |
| 12 | `tcms_review_comment` | `project:contribute` | `GET …/reviews`, `POST …/comments` | **Buildable** |
| 13 | `tcms_review_verdict` | `project:contribute` | participations, assignees, comment resolution | **Buildable** |
| 14 | `tcms_list_plans` | `project:read` | `GET …/plans`, `…/{planId}`, `…/statistics` | **Buildable** |
| 15 | `tcms_write_plan` | `project:contribute` | `POST`/`PATCH …/plans`, `PUT …/status` (submit / withdraw only) | **Buildable** |
| 16 | `tcms_open_run` | `project:read` | `GET …/runs`, `…/{runId}`, `…/executions/{executionId}` | **Buildable** |
| 17 | `tcms_write_run` | `result:submit` ~~alone~~ + `project:contribute` (§212) | `POST …/runs`, `POST …/runs/{runId}/clone`, `PUT …/runs/{runId}/status` | **Buildable** |
| 18 | `tcms_record_result` | `project:contribute` + `result:submit` | `PATCH …/executions/{executionId}`, `POST …/evidence` | **Buildable** |
| 19 | `tcms_triage` | `project:read` + `project:contribute` | dashboard, quarantine state, `GET …/ingestions`, `…/automation-mappings` | **Buildable** |
| 20 | `tcms_write_issue` ~~`tcms_write_work_item`~~ | `issue:write` | `POST /issues`, `PATCH /issues/{key}`, `POST …/transitions`, `POST …/comments`, **`POST /boards/{id}/cards/{key}/move`, `PUT /issues/{key}/labels`** (012 T5 — §3.5) | 011 T5 — see §3.4 |
| 21 | `tcms_report` | `project:contribute` | `POST …/reports/generate`, poll, download | **Buildable** |
| 22 | `tcms_list_artifacts` | `project:read` | `GET …/artifacts` | Audit C10 |
| 23 | `tcms_write_artifact` | `project:contribute` | `POST`/`PATCH`/`DELETE …/artifacts` | Audit C10 |
| 24 | `tcms_shape` | **none** | **nothing — it reads no endpoint** | §253 |
| 25 | `tcms_list_proposals` | `project:read` | `GET …/ai-proposals`, `…/{proposalId}` | Shipped; this row was missing |
| 26 | `tcms_read_issue` | `project:read` | `GET /issues`, `GET /issues/{key}`, `…/comments`, `…/doc-links` | 011 T5 — see §3.4 |
| 27 | `tcms_read_board` | `project:read` | `GET /projects/{id}/boards`, `GET /boards/{id}`, `…/cards`, `GET /projects/{id}/backlog`, `…/labels` | 012 T5 — see §3.5 |
| 28 | `tcms_write_backlog` | **any of** `project:contribute` / `project:settings` | `PUT /issues/{key}/rank`, `POST /projects/{id}/labels`, `PATCH`/`DELETE /labels/{id}` | 012 T5 — see §3.5 |
| 29 | `tcms_read_release` | `project:contribute` | ~~`GET /projects/{id}/releases`, `GET /releases/{id}`, `…/readiness`, `GET /projects/{id}/roadmap`~~ → `GET …/stacks`, `GET …/releases?stackId`, `…/readiness`, `GET …/roadmap`, `…/contents` | 013 T4, **changed by 036 T1** — see §3.14; `contents` since 041 T1 — §3.17; testing since 043 T1 — §3.19 |
| 30 | `tcms_write_release` | ~~**any of** `project:contribute` / `release:cut`~~ → `project:contribute` | ~~`POST`/`PATCH`/`DELETE /releases`, `POST …/publish`~~ → `PATCH /releases/{id}` ~~only~~, `PUT …/areas`, `PUT …/issues/{key}/part` | 013 T4, **`update` only since 036 T1** — see §3.14; `set-area`, `move-part` since 041 T1 — §3.17; `started` since 043 T1 — §3.19 |
| 31 | `tcms_read_timesheet` | **any of** `time:log` / `time:approve` | `GET /timesheets/periods/current`, `GET /timesheets/periods`, `GET /timesheets/approvals` | 016 T1 — see §3.8 |
| 32 | `tcms_read_time_rollup` | `project:read` | `GET /time/rollup/issues/{key}`, `GET /time/rollup/epics/{key}` | 016 T1 — see §3.8 |
| 33 | `tcms_write_timesheet` | `time:log` | `POST /timesheets/entries`, `POST /timesheets/periods/{id}/submit` | 016 T1 — see §3.8 |
| 34 | `tcms_approve_timesheet` | `time:approve` | `POST /timesheets/periods/{id}/decision` | 016 T1 — see §3.8 |
| 35 | `tcms_read_staffing` | **any of** `staffing:directory` / `time:approve` | `GET /staffing/people`, `…/{userId}`, `GET /staffing/skills`, `GET /projects/{id}/staffing` | 017 T1 — see §3.9 |
| 36 | `tcms_write_allocation` | `time:approve` | `POST`/`PATCH`/`DELETE /projects/{id}/allocations` | 017 T1 — see §3.9 |
| 37 | `tcms_write_absence` | `staffing:absence` | `POST`/`DELETE /staffing/people/{userId}/absences` | 017 T1 — see §3.9 |
| 38 | `tcms_read_client` | `client:read` | `GET /clients`, `GET /clients/{clientId}` | 018 T1 — see §3.10 |
| 39 | `tcms_write_client` | **any of** `client:create` / `client:edit` | `POST`/`PUT`/`DELETE /clients…`, `…/contacts…` | 018 T1 — see §3.10 |
| 40 | `tcms_read_billing` | `billing:read` | `GET /billing/summary`, `GET /budgets`, `GET /invoices`, `…/{invoiceId}`, `GET /expenses` | 019 T1 — see §3.11 |
| 41 | `tcms_write_billing` | **any of** `billing:budget` / `billing:expense` / `billing:invoice` / `billing:issue` | `PUT`/`DELETE /projects/{id}/budget`, `POST`/`DELETE /expenses…`, `POST`/`DELETE /invoices…`, `POST …/issue` | 019 T1 — see §3.11 |
| 42 | `tcms_read_rate_card` | `ratecard:read` | `GET /rate-cards`, `…/{rateCardId}` | 019 T1 — see §3.11 |
| 43 | `tcms_write_rate_card` | `ratecard:manage` | `POST`/`PUT`/`DELETE /rate-cards…` | 019 T1 — see §3.11 |
| 44 | `tcms_read_analytics` | `project:contribute` | `GET …/analytics/burn-up`, `…/cycle-time`, `…/flow` | 020 T1 — see §3.12 |
| 45 | `tcms_process` | **none** | **nothing — it reads no endpoint** | 022 T3b — see §3.0b |
| 46 | `tcms_issue_files` | `project:read` | `GET /issues/{key}` | 035 T1 — see §3.13 |
| 47 | `tcms_issue_file_read` | `project:read` | `GET /issues/{key}`, `…/attachments/{id}/content` | 035 T1 — see §3.13 |
| 48 | `tcms_issue_attach` | `issue:write` | `POST /projects/{id}/uploads`, `POST /issues/{key}/attachments`, `…/upload-links` | 035 T1 — see §3.13 |
| 49 | `tcms_issue_file_remove` | `project:contribute` | `DELETE /issues/{key}/attachments/{id}` | 035 T1 — see §3.13 |
| 50 | `tcms_comment_edit` | `issue:write` | `PATCH /issues/{key}/comments/{commentId}` | 035 T1 — see §3.13 |
| 51 | `tcms_comment_delete` | `project:contribute` | `DELETE /issues/{key}/comments/{commentId}` | 035 T1 — see §3.13 |
| 53 | `tcms_read_pack` | `project:contribute` | `GET /releases/{id}/pack`, `…/pack/material`, `…/pack/prompt` | 044 T1 — see §3.20 |
| 54 | `tcms_write_pack` | `project:contribute` | `PUT /releases/{id}/issues/{key}/sheet` | 044 T1 — see §3.20 |
| 55 | `tcms_read_refinement` | `project:read` | `GET /issues/{key}/refinement`, `…/material` | 048 T1 — see §3.21 |
| 56 | `tcms_write_refinement` | `issue:write` | `POST /issues/{key}/refinement` | 048 T1 — see §3.21 |
| 57 | `tcms_read_runbook` | `project:contribute` | `GET /projects/{id}/runbook`, `GET /releases/{id}/runbook-runs`, `…/{runId}` | 045 T1 — see §3.22 |
| 58 | `tcms_write_runbook` | `project:contribute` | `PUT /projects/{id}/runbook/notes`, `POST /projects/{id}/runbook/tests`, `PUT /runbook-tests/{testId}` | 045 T1 — see §3.22 |
| 59 | `tcms_write_runbook_run` | `project:contribute` + `issue:write` | `POST /releases/{id}/runbook-runs`, `PUT …/results/{testId}`, `POST …/finish`, `POST /projects/{id}/upload-links` | 045 T1 — see §3.22 |
| 60 | `tcms_read_case_suggestions` | `project:contribute` | `GET /issues/{key}/test-cases`, `…/case-suggestions`, `…/case-suggestions/material`, `GET …/ai-proposals?issueKey`, `GET /releases/{id}/issues/{key}/cases` | 047 T1 — see §3.23 |
| 61 | `tcms_write_case_suggestions` | `issue:write` + `case:create` | `POST /issues/{key}/case-suggestions`, `POST …/ai-proposals` | 047 T1 — see §3.23 |
| 62 | `tcms_read_findings` | `project:contribute` | `GET /projects/{id}/findings`, `GET /releases/{id}/findings/{findingId}`, `…/similar` | 046 T1 — see §3.24 |
| 63 | `tcms_write_finding` | `project:contribute` + `issue:write` | `POST /releases/{id}/findings`, `PUT …/{findingId}`, `POST …/notes`, `POST /projects/{id}/upload-links` | 046 T1 — see §3.24 |
| 64 | `tcms_read_home` | none | `GET /home/needs-you`, `…/activity`, `…/ai-share` | 049 T1 — see §3.25 |
| 65 | `tcms_write_digest` | `project:contribute` | `PUT /projects/{id}/digest` | 049 T1 — see §3.25 |

Eighteen are buildable against today's contract; two need §4.2's contract addition first; one has a
blocked arm (§5).

> **~~Eighteen are buildable.~~ → AMENDED 2026-08-08 BY THE IMPLEMENTATION (§140).** §4.2's
> contract addition landed in §136 and §5's blocked arm was unblocked by §138, so tools 9, 10 and 11
> all shipped. **Two arms of two *Buildable* tools did not, and neither is a shortfall in the
> implementation** — both are decisions taken elsewhere meeting a transport this table reasoned
> about separately:
>
> | Tool | Arm dropped | Why it cannot exist here |
> |---|---|---|
> | 18 `tcms_record_result` | attaching evidence — `POST …/evidence` | The endpoint accepts **`multipart/form-data` only**; it takes a file. MCP tool arguments are JSON and a model has no bytes to send. The tool therefore declares the verdict's own keys, `project:contribute` + `result:submit`. ~~It did not declare `evidence:attach`.~~ → folded into `result:submit` (plan 034). |
> | 13 `tcms_review_verdict` | assignees — `POST …/reviews/{id}/assignees` | It needs a `userId` or a `teamId`, and **nothing on this surface can obtain either**: §3.3 excludes everything under `/users` and `/teams` as `COMPANY`-scope, and `V40` §6 withholds `company:read` from `Agent` deliberately — *a token is not a member*. A tool taking a UUID only a human can paste in is the CLI's job. The tool records verdicts and resolves threads. |
>
> This is the **second** time `V40` §6 has removed something this document asked for — §4.5's
> refusal copy was the first (§137). The general form: *the `Agent` grant bounds what a credential
> may **know** as well as what it may do, including the things a helpful client wants to know in
> order to be helpful.* Both are recorded in [§140](../handoff/140-the-mcp-server.md) §3.
>
> **§2's rule also needs a qualifier it does not have.** `GET /me/permissions` answers
> `{key, qualifier}` pairs and this document reasons entirely in keys; a `tools/list` filtered on
> keys alone lists a tool for rows the caller cannot touch, which is §65's SPA defect one client
> over. The resolution is **not** to hide — `OWN` still lets a caller act on their own rows — but to
> list the tool and compose the narrowing into its description, per session. §140 §2 has the
> argument.

`tcms_review_verdict` declares three permissions and is the one tool listed on a **per-subject**
basis rather than outright: a caller holding `case:review` but not `plan:review` sees it, and its
description names which subjects it will accept. That is the honest reading of §2 — the three keys
are one gate applied to three nouns, not three arms — and it is why the resolution of a comment
thread sits here rather than beside the commenting: §A3 is explicit that resolving a thread is not
commenting and costs the subject's `*:review`.

### 3.0a `tcms_shape` — the one tool that reads nothing (§253)

Added by the authoring-shape catalogue slice
([plan](../plans/2026-08-26-authoring-shape-catalogue.md)). It answers *what a payload must look
like*, which is a property of the **build** rather than of the instance, so it calls no endpoint and
carries no gate.

**Why it is not part of `tcms_orient`,** which is where it obviously belongs and does not: orient
opens with `session.projectId()` and every one of its five reads is project-scoped. The caller who
most needs the format is the one who has connected and has **not yet resolved a project**, and
folding this into orient would make the one tool that must work early depend on the thing that is
not there yet.

The division of labour is stated in both descriptions and checked: **orient owns the project's live
vocabulary** — statuses, classification dimensions and their value paths, tags in use — and
`tcms_shape` owns the shape. A second copy of orient's half here would go stale the moment a project
adds a dimension.

It also engages **none** of §3.1's rule: that governs tools fanning out to more than one *read*, and
this fans out to zero.

**A `resources` capability arrived with it** — `tcms://shape/{entity}`, serving the long-form guide,
which is the carrier for the pitfalls that do not fit in a 2KB tool description. Advertised
**without** `listChanged`, on the rule §3.2's `tools` capability already states: the set is compiled
into the build and cannot change within a session, so claiming a notification nothing emits would be
a claim a host plans around. Resources are **not permission-filtered**, unlike `tools/list`: the
shape of a test case is the same document whatever a credential holds, it names no project, no
company and no row, and withholding it would tell a caller nothing except that it must guess.

### 3.0b `tcms_process`, the prompts, and the four arms 022 added (022 T3b)

Added by the agent-facing-processes slice
([design](2026-09-07-agent-specification-formatter.md), [plan](../plans/implemented/022-agent-spec-formatter.md)).
`tcms_shape` answered *what does one of these look like*; **nothing answered *in what order are
they written***, and the order is where this surface is actually got wrong — a page is written,
cases are proposed against blocks whose ids only that write's response carries, and a plan adopts
the page. The server's `instructions` string carried one sentence of it and every other step was
folklore.

**The tool is the second on this surface that reads nothing**, and it earns its place on
`tcms_shape`'s three arguments unchanged: it calls no endpoint (so §3.1's composite rule is not
engaged), it needs no project (so it is callable before one is resolved, which is exactly when the
sequence is needed), and it carries no gate (a process description is the same document whatever a
credential holds). Each step still names the permission it costs, so a refusal maps to a sentence
rather than arriving three steps in.

**Four carriers, and the fourth is the first one a *person* reaches.**

| Carrier | Serves | Why it exists when the others do |
|---|---|---|
| `tcms_process [process]` | The catalogue, or one process's long guide | `tools/list` is not an optional capability; resources and prompts are. A minimal host reaches the sequence through this or not at all. |
| `tcms://process/{name}` | The long guide, `text/markdown`, unfiltered by permission like the shapes | The long form, for a host with a resource UI. |
| **`prompts/list` · `prompts/get`** | The same guide, plus the arguments a person filled in | The one carrier a **person** reaches: a host that surfaces prompts lists them as slash commands, so *"turn this specification into a page"* is `/tcms:ingest-spec` and a paste. |
| `tcms process [name]` | The same guide at a terminal | §6, beside `tcms format`. |

The **`prompts` capability is advertised without `listChanged`**, on the rule §3.0a's `resources`
capability already states: the catalogue is compiled into the build and cannot change within a
session, so claiming a notification nothing emits would be a claim a host plans around. `prompts/get`
serves the guide **verbatim** and appends the arguments under their own headings rather than
interpolating them into prose — one source, four carriers, and a fourth rendering of the same text
is a fourth thing to keep in step. A required argument the caller left out is named under *Still
needed* rather than invented.

**A step whose CLI spelling is absent says so.** `tcms_orient` and `tcms_report` reach **no** CLI
command, which is §6's `report` and `triage` asymmetry arriving in a third place, so
`processGuideFor` prints *"no command reaches this step; it is MCP-only"* instead of leaving the step
looking complete. `mcp/src/process.test.ts` asserts the other direction — that no step names a tool
this registry does not have — which is the cross-check the catalogue's own package cannot make.

**The four arms and two arguments that close the gaps the processes ran into.** All of them are
`doc:edit` or an existing arm's own key, so §2 is untouched:

| Tool | What is new | The decision |
|---|---|---|
| `tcms_write_doc_page` | `markdown` **instead of** `blocks` on `create` and `edit`; both is a refusal. The answer carries `anchors` — each `{#label}` → the block id it was given | The medium a model writes in is text and the medium the API takes is an id-carrying array. `@tcms/client`'s `core/markdown.ts` closes that gap client-side; there is deliberately no endpoint (design §2.1). A label is **never stored**, so the write's own answer is the only place its id exists — and it is what a proposal's `verifies` is written against. |
| `tcms_write_doc_page` | `dropLinked` on `edit` | An edit that drops a block cases claim deletes those claims. Refused, **naming the block and the cases**, unless the caller consents — the consent gate placed where the loss is computable rather than behind a generic prompt about a whole-page write. |
| `tcms_write_doc_page` | New arm **`adopt`** (`project:contribute`, `kind: 'state'`): `{page, plan}` → `PUT …/plans/{planId}/document`, `{page, plan: null}` → the `DELETE` | It lives on the **doc** tool because the contract says the gate is *"`project:contribute`, the same key as editing the page, because it is the same act seen from the other end"*. A `project:contribute` arm on a `plan:*`-gated tool is exactly the two-gate span §2 refuses. The unlink resolves the plan **off the page** rather than taking a second identifier that could disagree with it. |
| `tcms_open_doc_page` | `as: 'blocks' \| 'markdown'`, default `blocks` | Every block renders with `{#<its id>}`, which is what an edit starts from — keep the anchor and the block keeps its links however much the words change. **Not both in one answer**: a page is bounded at 200K (§4.6) and the two are the same content in two media. |
| `tcms_write_case propose` | `verifies: [{page, block, relationship?}]` | The claim travels with the proposal and becomes a link at acceptance (design §5). The page is a **display key** resolved here; the block id is not checked here, because it is checked at accept and pre-checking would suggest a guarantee filing cannot give. `relationship` **is** checked here — a closed three-word vocabulary is exactly the part of a claim that can be judged with no knowledge of the project's state, which is why the server validates it at file time and the client can too. |
| `tcms_write_plan` | `scopeText`, `outOfScopeText`, `entryCriteria`, `exitCriteria`, `sections`, `tags` on `create` and `edit` | The plan's *written for a specification* half, unreachable from either adapter until now — `core/rewrite.ts` records what that cost: with no argument to carry them, **every plan edit this surface ever made emptied `scopeText` and `outOfScopeText`**, silently. A section's `cases` and `suites` are display keys resolved **per section**, the way the plan's own are. |

**One defect the new arm exposed in an old one, recorded because it predates this slice.**
`DocPageInput` declares `required: [title]`, so a body edit sending **`blocks` and no `title`** is a
`400` on a field the caller never meant to change — which both adapters have composed since the arm
existed. Nothing caught it because no test had driven a whole-body page edit as far as the `PATCH`.
The markdown route added the first, the contract-exchange check named it on the first run, and the
repair is `core/rewrite.ts`'s `docPageInputFrom` on both surfaces: a whole-body edit reads the page
and lays the caller's words over its title. **The version still does not come from that read** —
§4.3's rule is untouched, and a read taken to answer a different question is not a licence to relax
it.

### 3.1 The ~~two~~ three composites, and why only three

`tcms_orient` and `tcms_open_case` are the only tools that fan out to more than one endpoint for a
*read*. They exist for one reason, which is §6w's own stated value: an agent must ground itself in
the repository that exists before proposing anything, and **an agent that has to assemble the
project's shape from six list calls will skip it and generate blind** — which is exactly the
file-based-tool failure mode §6w was written against.

Every other tool that spans endpoints does so along a single gate, per §2. No third composite is
added without the same argument, because a composite's cost is an output that is hard to bound.

~~The two composites~~ → **three, since 015 T4**, and the third is the argument above applied to a
narrower reader. `tcms_read_issue {context: true}` reaches `GET /issues/{key}/agent-context`, which
assembles a task with its parent story's acceptance criteria, the epic's goal, the target release,
the linked specification excerpts and the project's repositories. The same sentence governs it:
**an assistant that has to assemble what it is being judged against from six calls will skip it and
generate blind**, and the criteria are exactly the thing skipping loses.

Two things keep the cost bounded, and they are why this one is admissible where a fourth may not
be. **The fan-out is the server's** — one endpoint, one call from here, so the tool does not span
endpoints at all and §2's gate rule is untouched (`issue:read` throughout). And it is **opt-in**:
`context` is off by default, exactly as `tcms_open_case`'s sub-reads are, so the detail read a
caller already makes does not silently grow.

### 3.2 `tcms_whoami` and the capability summary

Per §6.2 of the WIP plan, unchanged and adopted here: `_meta["anthropic/alwaysLoad"]: true`, and the
same grouped summary is rendered into the server's instructions at connect. Grouped, never a 55-row
dump — instructions truncate at 2KB. The refusal-copy constraint in §4.5 governs what it may say.

### 3.3 What is not a tool

- **Nothing gated by a permission `Agent` does not hold.** No approve, no `run:close`, no
  `result:amend`, no `doc:publish`, ~~no delete of anything~~, no project configuration, no library
  write. These are absent from the surface entirely rather than present-and-refused: a tool the role
  can never hold is a definition nobody's `tools/list` will ever include, so it would be dead schema.

  **→ two of these are false as of 2026-08-15 and the bullet is kept because its ARGUMENT is still
  the rule.** A tool the credential can never reach is dead schema; what changed is the reach, not
  the reasoning. `V52` (§210) made `Agent` equal to ~~Test Engineer minus `company:read`~~ (→ Member, 2026-12-12; roles spec §A6a), so
  `run:close`, `result:amend`, `doc:publish` and every delete key are now **held**. Approve, project
  configuration and library write are unmoved and still correctly absent.

  **"No delete of anything" — superseded, and shipped in two slices.** The planning note this
  paragraph used to carry said *the ceiling has to move first, and moving it is not a one-line
  change*; that was right and §210 did it — a migration after `V51`, roles spec §A6a and its
  changelog row, and `SeedDataTest.agentIsTestEngineerMinusFive`, which was renamed to
  `agentIsTestEngineerMinusNothingItCouldUse` because the delta it computes became one key. §211
  then built the arms. **Three of the five delete keys are reachable**, as `delete` arms on the
  tools that already own those resources — `case:delete` on `tcms_write_case`, `suite:delete` on
  `tcms_write_suite`, `plan:delete` on `tcms_write_plan`.

  **Folding a delete into an existing tool is only legal because of `V52`, and this is the part
  worth carrying forward.** §2 merges arms only when every reachable intersection holds all of
  them. Before `V52`, `suite:delete` was Lead-only while `suite:manage` was a contributor's, so the
  fold would have hidden `tcms_write_suite` from every ~~Test Engineer~~ contributor — the exact failure §2's rule
  exists to prevent. Widening the tier is what made three deletes into three arms rather than three
  tools nobody but a lead would ever be shown.

  **The other two are excluded by decision, not by permission** (`packages/mcp/src/writes.ts`
  module header):

  | Key | Why not |
  |---|---|
  | `artifact:delete` | Artifacts have **no surface here at all** — no read, no write. A delete alone takes an id nothing on this transport can produce, which is the reviewer-assignment shape §140 recorded. It waits for a slice that gives the register a surface. |
  | `evidence:delete` | Reachable — `tcms_open_run` serves an execution's `evidence[].id` — and refused anyway. It is the **one hard delete** on this surface (the bytes leave the disk, deliberately), and this transport **cannot attach evidence at all**: `POST …/evidence` is `multipart/form-data` and a tool call carries no bytes. So the only evidence an agent could remove is a person's, irreversibly, offered to the one actor that can never create the thing. The consent prompt does not change that arithmetic. It wants the upload arm first. |

  Note the surface was **not** delete-free before any of this, which the struck sentence reads as
  claiming: the `unlink` arm of `tcms_write_doc_page` has been `kind: 'delete'` since §140. It was
  always permissible because detaching a `doc_link` costs `doc:edit`, not a delete permission — the
  ceiling is a statement about *permissions*, not about verbs.

  **The consent half is now server-side, and the client-side rule is a second layer rather than the
  gate.** `.claude/settings.json` carries an `autoMode.hard_deny` rule forcing a permission prompt
  for any `tcms_*` delete, matching on the `action` argument as well as the tool name since this
  surface expresses verbs as arguments (§2) — but that is a rule in **Claude Code's** classifier and
  no other client has one. What binds every MCP caller is in the server: `destructiveHint` on any
  tool with a delete arm, plus an **elicitation** prompt that **refuses when the client declares no
  elicitation capability**. That refusal is the decision to read before relaxing anything here — a
  consent gate that degrades to "cannot ask, carry on" fails open on exactly the minimal client an
  unattended agent is most likely to be. Both halves key on `ToolArm.kind`, so an arm added later is
  covered without anybody remembering; §211 added three and changed no gate code.

  **Neither reaches raw REST**, and §A6a records that objection as superseded rather than as wrong:
  the same `tcms_` bearer deletes over `curl` with nobody to ask. What still bounds it is the token
  intersection, soft delete, the audit trail, the required `expiresAt` and Revoke.

  One observation, still an **open question**: a gate phrased around *deletes* does not cover this
  surface's most destructive writes, which are tagged `edit`. Every COMPLETE-SET property discards
  what the caller omits — `blocks` on `tcms_write_doc_page` ("a block you omit is deleted"),
  `tagRules`/`cases`/`pre`/`postconditions` on `tcms_write_suite`, `suites`/`cases` on
  `tcms_write_plan`, `tags` on `tcms_write_case`. A read-modify-write that drops a paragraph or
  unfiles a case arrives through that shape and through no other. Whether those belong behind the
  same prompt is unsettled. (Line numbers were cited here and are gone: they rotted within one
  slice, and `citedFiles.test.ts` checks paths, not lines.)

  **What is held and still has no tool**, recorded so the gap is a decision rather than an
  oversight: `run:close`, `result:amend` as a distinct arm, `doc:publish`, and the whole
  `artifact:*` family. `tcms_record_result` amends today by re-recording — the server decides which
  key the call costs by whether a result exists — but nothing here closes a run or publishes a page.
- **Nothing under `/users`, `/teams`, `/roles`, `/role-assignments`, `/api-tokens`.** All are
  `COMPANY`-scope, and `Agent` deliberately does not hold `company:read` (`V40` §6: *a token is not a
  member*).
- **`POST /ingestions`.** CI already has `Automation Service` and a purpose-built path; an MCP tool
  here would duplicate the one endpoint in the product that is not context-constrained.
- **`POST …/cases/bulk`**, and it is the interesting exclusion. It is exactly the endpoint an agent
  would get the most leverage from — and **its gate is decided by the operation inside its payload**,
  so no single permission can be declared for a tool wrapping it and §2's rule refuses it outright.
  That is the same objection `documentation/package-info.java` already records about payload-decided
  gates (*"a gate that depends on the payload is one the SPA cannot render a disabled state for"*),
  reappearing one client over: what the SPA cannot render disabled, `tools/list` cannot filter. It
  stays in the CLI (§6), where a person reads the 403 and knows which of the operations they sent was
  refused. Splitting it into per-operation tools is available later and is not free — it is one tool
  per bulk operation, and the ceiling on this surface is the whole design.

### 3.4 The issue verbs (011 T5) — and the count 009 got wrong

009 said *"the six `work-item` verbs in `packages/cli` and `packages/mcp` become `issue` verbs"*.
**That counted nothing in the tree.** What existed was four sites, and the CLI's share of them was a
sentence saying it had none:

| Site | What it was |
|---|---|
| `mcp/src/writes.ts` | `tcms_write_work_item` — **one** tool, **two** arms (`create`, `move`) |
| `mcp/src/reads.ts` | one `GET /work-items` inside `tcms_triage`, kept for its `QUARANTINE` cards |
| `client/src/core/shapes.ts` | `WORK_ITEM_SHAPE`, registered under `workItem` |
| `cli/src/reads.ts` | a **comment** naming `work-item` as a noun §6 promises and does not deliver |

So this is not six verbs becoming six verbs. It is one tool growing from two arms to four, one read
changing its path, one catalogue entry being renamed, and **the CLI gaining five commands it never
had** — the asymmetry §6 recorded is closed for `work-item` and still open for `report` and `triage`.

#### Type and status are NAMES here, never UUIDs

`IssueInput.typeId` and `IssueTransitionInput.statusId` are UUIDs of per-project rows, and **an agent
handed a bare UUID field will invent one**. This is the problem `shapes.ts`'s execution status already
solved, in the words its own note uses — *a status guessed from another project is refused, and
`tcms_orient` serves this project's own list*.

Both surfaces therefore take a **name**, resolve it against `GET /projects/{projectId}/workflow`, and
refuse an unknown one **by listing what the project has**. The division of labour is deliberate and is
the CLI's `requireStatus` rule restated: **the client checks the vocabulary, the server checks the
legality.** A status this project does not have is refused here, with the list; a status it has that
the workflow forbids *from where this issue stands* is a 409 from `POST …/transitions`, whose `detail`
names the moves that are allowed. A client-side legal-move ladder would be a second copy of a rule
that lives in one place.

#### `tcms_write_issue` — typed input

Gate: **`issue:write`**, one key for every arm. ~~`any` of three keys, narrowed per session, so
that a read-only caller kept the comment arm.~~ → superseded 2026-12-12 (plan 034): the three keys
are one and there is no read-only project role.

| Field | Type | Arms | Notes |
|---|---|---|---|
| `action` | `create` / `update` / `move` / `comment` | all | required |
| `issue` | string — a key, `ACME-124` | update · move · comment | required for those, refused for `create` |
| `typeName` | string | create | a **name** from the project's workflow — `Story`, `Bug` |
| `statusName` | string | move | a **name** from the project's workflow — `In Review` |
| `title` | string | create · update | required on `create` |
| `description` | string or null | create · update | |
| `parentKey` | string or null | create · update | required for a `TASK`-level type, refused for an `EPIC`-level one |
| `priority` | `Priority` | create · update | enumerated, pinned to the contract by `shapesContract.test.ts` |
| `estimateHours` | number or null | create · update | hours, never points (011 D8) |
| `startDate` · `targetDate` | date or null | create · update | epics only, server-side |
| `dueDate` | date or null | create · update | |
| `acceptanceCriteria` | string[] | **create only** | see the shortfall below |
| `agentEligible` | boolean | create · update | D30 — a hint and a filter; it assigns nothing (015 T4) |
| `prUrl` | string | **attach-pr** | the PR *you* opened; this product never opens one (D25) |
| `body` | string | comment | required |

Arms, and the header each one's `kind` implies (§4.2/§4.3):

| Arm | Kind | Permission | Writes to |
|---|---|---|---|
| `create` | `create` | `issue:write` | `POST /issues` — carries `Idempotency-Key` |
| `update` | `edit` | `issue:write` | `PATCH /issues/{key}` — carries **no** `If-Match`; see below |
| `move` | `state` | `issue:write` | `POST /issues/{key}/transitions` |
| `attach-pr` | `edit` | `issue:write` | `PATCH /issues/{key}` — carries **no** `If-Match`, the same wall as `update` |
| `block` | `state` | `issue:write` | `POST /issues/{key}/block` — body `{reason}` (plan 037 T1) |
| `unblock` | `state` | `issue:write` | `POST /issues/{key}/unblock` — no body (plan 037 T1) |
| `need` · `unneed` | `state` · `delete` | `issue:write` | `PUT` · `DELETE /issues/{key}/needs/{needsKey}` (plan 042 T1, §3.18) |
| `comment` | `state` | `issue:write` | `POST /issues/{key}/comments` |

**Blocked and the stack on a move (plan 037 T1).** Blocked is a mark on the card, not a status, so
`block` and `unblock` are arms of this tool (one key, one permission) and neither is a catalogue
action: `reason` is a property of `BlockInput`, not of `IssueInput`. `reason` is required, 1–500
characters, and refused before any request when it is not (`minLength`/`maxLength` in the schema,
`blockReasonOf` in `@tcms/client`). `unblock` on an issue that is not blocked is the server's no-op
and answers the issue with `blocked: null`. `move-card` gains `stack` (a stack NAME): it reaches the
server as `stackId` and means something only on the column whose default status holds the `DONE`
role (**In release**), so on any other column, with an unknown or archived stack, or with null, it
is refused before the move (`stackForMove`; OQ20). A move that ends done with no stack — several or
no active stacks and none named — is a **success** the contract has no field for (OQ2), so the answer
carries `notice`: *"ACME-124 is done but in no release…"*, with the call that fixes it. `tcms_read_issue`
and `tcms_read_board` show `blocked` (reason, since, by, or null), `stack`, `release` and
`releaseState`; the board also shows `kind`, `openReleases` and each card's `epicTitle`; both take
`blocked` as a filter (the board's only for a board, never the backlog). No tool was added: the surface
is still 51.

**Pull requests on an issue (plan 038 T1).** `tcms issue show` prints `Branch:` (the name to start a
branch with, so a pull request links itself), `Merge waiting:` (the reason as a sentence, or
*(not waiting)*) and a table of the pull requests, newest first: repository, number, state, `delivers`
or `mentions` (`(fork)` beside it), title, author, address. `tcms board show` has a `MERGE` column.
`tcms_read_issue` serves `branchName`, `pullRequests` (each field a key of its own, plus `kind`),
`mergeWaiting` and `mergeWaitingMeans`; `tcms_read_board` serves both on a card. A pull request's
`title` and `authorLogin` are other people's text: a field, never part of a sentence this surface
writes, and the CLI turns control characters in them into spaces. Connecting a repository is not on
this surface. No tool or command was added: 51 and 105.

**`comment` is a `state` arm, not a `create`.** `POST …/comments` declares no `Idempotency-Key`, and
`review comment` is declared the same way for the same reason: a `create` kind would send a header the
endpoint never reads, which is *the absence of the guarantee wearing the guarantee's name*.

**`update` sends no `If-Match`, and that is a recorded shortfall rather than an oversight.**
`PATCH /issues/{key}` declares no such parameter and `Issue` carries no `lockVersion` on the wire, so
there is nothing to precondition on — the same wall `tcms_write_artifact.edit` meets, and it is
recorded the same way, in `writeConformance.test.ts`'s `CREATE_WITHOUT_A_KEY` with what it costs. What
it costs is bounded by the endpoint being a **true delta**: an absent key is *leave it*, so two
concurrent editors lose only the fields they both named. Closing it is a contract change on both the
response and the request, not a header here.

**`acceptanceCriteria` is create-only, and this is a stated gap.** `IssueInput` takes `string[]`;
`IssueUpdate` takes `{text, done}[]` against an **inline** item schema with no component name, and
every nested pin in `shapesContract.test.ts` resolves a named one. So ticking a criterion off is not
on this surface — it is the story screen's (011 T6), and it is written down here rather than
discovered as a missing field.

#### `tcms_read_issue` — typed input

Gate: `project:read`. **Two branches, not a third composite.** With no `issue` it is a list; with one it
is the detail, and the two optional sub-reads are `tcms_open_case`'s shape exactly — opt-in and off by
default, so the tool never fans out unasked and §3.1's ceiling is untouched.

| Field | Type | Notes |
|---|---|---|
| `issue` | string — a key | omit to list |
| `level` | `EPIC` / `STORY` / `TASK` | list |
| `epic` · `parent` | string — a key | list |
| `unparented` | boolean | story-level issues with no epic |
| `queue` | boolean | list — **`agentEligible=true` AND `assigneeId=<the token's owner>`**; refused beside `issue` |
| `context` | boolean | detail — reads `GET …/agent-context` **instead of** the plain detail (§3.1's third composite) |
| `sort` | `key` / `title` / `status` / `dueDate` / `estimateHours` | list |
| `page` · `size` | integer | list — §4.6's window |
| `comments` | boolean | detail — also reads `GET …/comments` |
| `docLinks` | boolean | detail — also reads `GET …/doc-links` |
| `q` | string | list — **`GET /issues/search`**, across every project the caller can read; refused beside `issue` |

**`q` is the one branch that leaves the project** (021 D-j). Every other field here narrows within
`session.projectId()`; `q` reaches `GET /issues/search`, which matches a key prefix first and then a
title, case-insensitively, over each project the caller may read — the situation it exists for is
being handed a key and not knowing whose project it is, which is `/cases/search`'s argument one noun
over. There is no `/search` aggregate over the three corpora and there will not be one: an aggregate
would import three non-foundation modules, which ArchUnit refuses, so a caller wanting all three
calls `tcms_read_issue {q}`, `tcms_search_cases` and the doc search and groups them itself.

**Neither `q` nor `tcms issue search` is spelled yet** — 021 T1 landed the contract and `GET
/issues/search` is served by nothing until 021 T4, where both are built against a real answer rather
than against a 404.

**`allowedTransitions` comes back as NAMES**, and so do `type` and `status`. That is the read half of
the same decision the write half makes: the tool hands back exactly the token `move` takes, so an
assistant that can see which moves are legal does not attempt one that is not — the difference between
a refusal it can act on and a retry loop. The ids are dropped for §6's own rule (*UUIDs resolved to
display keys*), and because an id on this surface is a second handle nothing here accepts.

#### The shared output envelope

Unchanged, and named here because this section is where a reader will look for it:

- **A list** — `tcms_read_issue` with no `issue` — answers §4.6's one list shape,
  `{ items, page, size, total, hasMore, truncated }`. `GET /issues` is not paginated on the wire, so
  this is the client-side window `reads.ts`'s header describes; `hasMore` and `truncated` mean
  different things there and are kept apart.
- **A detail read** answers the projected resource, with `comments` and `docLinks` beside it when
  they were asked for.
- **Every write arm** answers the contract resource the endpoint returned, through `result.ts` — JSON,
  no prose — and a refusal is composed once by `core/outcome.ts`.

#### The three arms and modes 015 T4 adds — and why the count is still 30

`tcms_read_issue` gains `queue` and `context` (both `issue:read`); `tcms_write_issue` gains
`attach-pr` (`issue:edit`). **No tool was added**, so the surface is still 30 — every one of the
three is an arm or a mode of a tool whose gate already covers it, which is §2 doing exactly what it
was written to do. A `tcms_agent_queue` holding `issue:read` would be a second tool listed to every
caller who already has `tcms_read_issue`, and a `tcms_report_pr` holding `issue:edit` would be a
one-field tool listed to everyone holding `tcms_write_issue`.

**`queue` is two query terms and neither is optional.** `agentEligible=true` alone is the project's
whole flagged pool, which is not *mine*; `assigneeId` alone is everything on the owner's plate,
flagged or not. D30 has the flag assign nothing and D26 has a token act as its owner, so the
intersection is the only thing that means *the work waiting for me*. **The owner is resolved from
the session, never taken as an argument** — an owner parameter would let a token read somebody
else's queue, and there is no version of that this surface needs. `queue` beside `issue` is refused
rather than one of them silently winning.

**`context` replaces the detail read rather than riding beside it**, which is the one place it
differs from `comments`/`docLinks`. `AgentTaskContext` already carries the whole `Issue`, so
serving both would send the same resource twice; the arm projects the nested issue through the
*same* mapping the plain branch uses, so `allowedTransitions` is names on both paths.

**`attach-pr` sends one field and it is not nullable.** `IssueUpdate.prUrl` accepts null, but *take
the PR off this issue* is not something an assistant does — it reports what it opened, and the
server records it as `issue.pr_url_set` on the history. Clearing it is `update`'s job.

**None of the three is in the shape catalogue**, and `core/shapes.ts`'s `ISSUE_SHAPE` header
carries the rule: the catalogue holds an action only when it has a payload of its own to describe.
`attach-pr` is the sharpest case, because `prUrl` is the one of them that *has* a contract property
— it lives on `IssueUpdate` and nowhere else, so cataloguing it would pull that schema into
`shapesContract.test.ts`'s accounted set, where every other property is already offered at its
`IssueInput` site by the `update` action. The accounting would then have to be satisfied with a
dozen `UNOFFERED` lines declaring fields unoffered that this surface offers, and a check answered
by writing down the opposite of what is true is worse than no entry. `agentEligible` *is* a
catalogue field — it is a plain `IssueInput` property — which is what closed T1's
`UNOFFERED['IssueInput.agentEligible']` placeholder.

#### One measured gap in the §8.1 check

`declaredPermissionsOf` reads a gate out of an operation's prose by matching the literal word
**`Requires`**. The tracker operations state their gates as `` `issue:create` — Instance Admin, … ``
and do not use that word, so §8.1's permission assertion is **skipped, not satisfied**, for all four
write arms. The header half (§8.3) does cover them, because it reads `parameters` rather than prose.
Closing it is a contract-prose change plus a regeneration of both schema copies; it is recorded here
rather than left as a silent no-op, which is the failure that check's own vacuity guard exists to name.

### 3.5 The board verbs (012 T5) — and why they are two tools and two new arms, not one

The board contract (012 T1) adds ten operations. §2's rule decides how they land here, and it does
not put them where they look like they belong:

| Operation | Gate | ~~Roles holding it~~ (superseded 2026-12-12, roles spec §A3) |
|---|---|---|
| `listBoards` · `getBoardConfig` · `getBoardCards` · `getBacklog` · `listLabels` | `project:read` | **all seven** |
| `moveBoardCard` · `putIssueLabels` | `issue:write` | ~~Test Engineer and up~~ |
| `rankIssue` | `project:contribute` | ~~**Project Manager and up**~~ |
| `createLabel` · `updateLabel` · `deleteLabel` | `project:settings` | ~~**Project Manager and up**~~ |

So a single `tcms_write_board` is illegal: `Agent ∩ ~~Test Engineer~~` is a reachable intersection that
holds `issue:edit` and neither of the other two, and a merged tool would be listed to a caller who
403s on two thirds of it — §2's failure, arriving through exactly the merge that rule exists to
refuse. `board:rank` and `board:configure` are granted to the *same* three roles, so those two may
merge and do.

**`createBoard`, `updateBoard` and `deleteBoard` are on neither surface.** Defining a board's
columns is a screen with a status-claim rule the server enforces in a 422 naming which status was
claimed twice; an agent composing that array blind would spend its turns on the refusal. The board a
project has is what these verbs read, and §2's budget is better spent elsewhere.

**Three boards per project, not one — 021 T1.** ~~Every project is seeded exactly one board~~ →
superseded: **PM, Dev and QA** are seeded over one eleven-status workflow, and 021 R7 reversed the
half of story B2 that made every board claim every status. A board now claims a **subset**, so:

- A status a board does not claim is a status **that board does not show**. A card missing from a
  board is not a card missing — `tcms_read_board`'s description says so in those words, because a
  model that read an absence as a deletion would go looking for work that never left.
- `BoardSummary` carries `statusCount` beside `columnCount` — "5 of 11" — and the two are allowed
  to differ in both directions: a column may claim several statuses, and a board may claim a subset.
- `GET /projects/{projectId}/boards/coverage` (`getBoardCoverage`) is the status × board matrix and
  is **on neither surface**, for the reason the three board-configuration verbs are not: it is the
  settings screen's read, and its only action is to edit a board's columns, which no agent does.
- Shared columns are the hand-offs — the same status claimed by two boards, last on one and first
  on the next — so a `move-card` on one board *is* the arrival on the other, with nothing to notify.

**That screen landed in 012 T9** — `/projects/{projectId}/settings/boards`,
`frontend/src/features/settings/BoardSettingsPage.tsx` — and it settles the sentence above rather
than merely deferring it. The screen renders the claim rule as a status × board table that says the
invariant is failing, **by status name, before a save is attempted**; the three verbs are reachable
there and nowhere else. It is also where a label's `color` is chosen, which is the one field on
`LabelInput` an agent has no way to pick well: `tcms_write_backlog`'s `color` takes the token name a
person has already seen on a swatch.

**None of the eight commands or two tools has been run against a running instance.** Their gate is
the packages build and the contract suites, and every exchange in those crosses a `fetch` double
compared to `openapi.yaml` — which is the *contract's* shape and not a handler's answer. The eight
handlers exist (012 T3, T4) and five of the ten board operations have still never been driven over
HTTP at all.

#### `tcms_read_board` — typed input

Gate: `project:read`. **Three branches, not three tools**, all read-only, all the same gate.

| Field | Type | Notes |
|---|---|---|
| `board` | string — a board **name** | omit for the board list; §3.4's rule, one noun over |
| `backlog` | boolean | read the ranked backlog instead of a board's cards |
| `labels` | boolean | read the project's labels instead |
| `label` · `assignee` | string[] — **names** | OR within, AND across (scope §12.2) |
| `epic` | string — a key | |
| `level` | `EPIC` / `STORY` / `TASK` | |
| `priority` | `Priority`[] | |
| `unparented` | boolean | issues with no epic |
| `page` · `size` | integer | §4.6's window |

**Columns and lanes come back with their cards inside them**, not as a flat list with a `columnId`
to join on — the model is reading a board, and a join it has to perform itself is a turn spent
rebuilding the shape the endpoint already had. `rank` is passed through **as the string it is on the
wire** and is never parsed (see `RankResult.rank`).

##### Where the two name filters resolve — decided by the implementation (012 T5)

The table above says `label` and `assignee` are names and does not say against what, which is the
one thing the row could not settle: `labelId` and `assigneeId` are UUIDs on the wire and a tool that
passed a name through would send a filter matching nothing, which a model reads as *an empty board*
rather than as a mistake. So both are resolved before the request and an unknown one is refused with
the list:

| Filter | Resolved against | Why that endpoint |
|---|---|---|
| `label` | `GET /projects/{id}/labels` | The same read the tool's own `labels: true` branch serves — one list, one refusal message, shared with `tcms_write_issue label` and all three of `tcms_write_backlog`'s label arms. |
| `assignee` | `GET /projects/{id}/members` | §3.3 puts `/users` and `/teams` outside this surface as `COMPANY` scope, and an agent token holds no `company:read`. `…/members` costs **`project:read`** and answers *exactly the set the write side validates against*, so a filter built from it can never name somebody the server would refuse. |

The cost is one extra read per filtered call, paid only when the filter is given. The alternative —
filtering client-side on the display names the cards already carry — was rejected because it would
make a lane's `completion` roll-up disagree with the cards under it: the roll-up is the server's,
over the unfiltered lane.

#### `tcms_write_backlog` — typed input

Gate: **`any` of `project:contribute`, `project:settings`**, narrowed per session: a Member ranks,
and only a Manager keeps labels. ~~`all`, legal because one audience held both.~~ → superseded
2026-12-12 (plan 034): the two keys have two audiences, so an `all` gate would take ranking away
from every Member.

| Field | Type | Arms | Notes |
|---|---|---|---|
| `action` | `rank` / `label-create` / `label-update` / `label-delete` | all | required |
| `issue` | string — a key | rank | required for that arm |
| `after` · `before` | string — a key | rank | **exactly one**, never both — the endpoint answers 400 for both-or-neither, and the tool refuses it before the call |
| `label` | string — a **name** | label-update · label-delete | resolved against `tcms_read_board`'s label list |
| `name` | string | label-create · label-update | |
| `color` | string — a token name, `label-3` | label-create · label-update | a token, never a hex value; a stored `#RRGGBB` is invisible in the other colour scheme |

`rank` answers `RankResult`, and **`rebalanced: true` means the model's own copy of the order is
stale** — the read is made again rather than trusted, which is the same instruction the SPA follows.

#### The two arms `tcms_write_issue` gains

Both are `issue:edit`, which that tool already gates on, so they are arms rather than a third tool.

| Arm | Kind | Permission | Writes to |
|---|---|---|---|
| `move-card` | `state` | `issue:write` | `POST /boards/{boardId}/cards/{key}/move` |
| `label` | `state` | `issue:write` | `PUT /issues/{key}/labels` |

**`move-card` is not a duplicate of `move`.** `move` names a status and reaches
`POST …/transitions`; `move-card` names a **column** and lets the server resolve which of the
statuses that column claims the card takes (D2). On a board whose column claims one status they
agree; on a stakeholder board's three-status column only `move-card` can be spelled at all, because
the caller does not know which status the column means.

`label` **replaces the whole set**, matching the endpoint: the field is the labels the issue should
have afterwards, not the ones to add. A model that sends one label removes the rest, and the
description says so in those words.

#### `move-card` needs a board, and the tool takes one — decided by the implementation (012 T5)

`POST /boards/{boardId}/cards/{key}/move` has a board in its path and neither §3.5's table above nor
§6's spells one, because ~~every project is seeded exactly one and naming it would be an argument
with a single possible value~~ → superseded (021 D-i): **three are seeded**, so the moveless
spelling would refuse on every project rather than on the unusual one. The arm takes an optional
`board` **name** and refuses with the list when it is omitted and there is more than one — and the
CLI now resolves it from the **column** first, which the MCP arm does not, because `move-card` is
composed from a board the model has already read.
Defaulting silently to the first would move a card on a board nobody was looking at — and
because a board is a lens, the *move* would still be right and the caller's account of it wrong,
which is the failure that reads as correct behaviour. `tcms board move --board` is the same
decision, and `boardIn` / `boardOf` are the one place each surface answers it.

#### The §8.1 gap, again, for all ten board operations

§3.4's measured gap covers these too and for the same reason: `declaredPermissionsOf` matches the
literal word **`Requires`**, and the board operations state their gates as `` `board:read`, which
every role holds `` and *"Costs **`issue:edit`**, not a `board:move`"*. So §8.1's permission
assertion is **skipped, not satisfied**, for every arm added here. §8.3's header half does cover
them, because it reads `parameters` rather than prose — and it found one shortfall, recorded in
`writeConformance.test.ts`'s `CREATE_WITHOUT_A_KEY`: `PATCH /labels/{labelId}` declares no
`If-Match` and `Label` carries no `lockVersion` on the wire to precondition on, so two people
renaming one label at once lose a rename.

### 3.6 The release verbs (013 T4) — two tools, because the gates split two ways

The release contract (013 T1) adds eleven operations. §2's rule splits them three ways, and the split
is the reason there is no single `tcms_write_release` covering all of them:

| Operation | Gate | ~~Roles holding it~~ (superseded 2026-12-12, roles spec §A3) |
|---|---|---|
| `listReleases` · `getRelease` · `getReleaseReadiness` · `getRoadmap` | `project:contribute` | **six of seven — not Automation Service** |
| `listIssueTestCases` · `listCaseVerifications` | `project:read` | ~~Test Engineer and up, plus Viewer and Automation Service~~ |
| `createRelease` · `updateRelease` · `deleteRelease` | `project:contribute` | ~~**Project Manager and up**~~ |
| `publishRelease` | `release:cut` | ~~**Project Manager and up**~~ |
| `putIssueTestCases` | `issue:write` | ~~Test Engineer and up~~ |

`release:manage` and `release:publish` are granted to the **same three roles**, so they merge into
one `tcms_write_release` without violating anything: §2's rule is that a tool must not be listed to a
caller who 403s on part of it, and two keys with one audience cannot produce that caller. Two keys,
one tool.

**`putIssueTestCases` does not join them.** It costs `issue:edit`, and `Agent ∩ ~~Test Engineer~~` is a
reachable credential holding `issue:edit` and neither release key — §2's failure exactly. So it
becomes a **`cases` arm on the existing `tcms_write_issue`**, beside `label`, which is where every
other `issue:edit` write already lives.

#### `release:read` is the first gate on this surface an Automation Service credential does not hold

Every read tool before this one is listed to every credential that can reach the project at all.
`tcms_read_release` is not, and that is correct rather than awkward: a CI token posts results and has
no business reading a delivery plan. It is worth an explicit assertion in `server.test.ts` rather
than a tool count — a narrowing that nothing tests is a narrowing that comes back.

#### `tcms_read_release` — typed input

Gate: `project:contribute`. **Three branches, not three tools**, all read-only, all the same gate.

| Field | Type | Notes |
|---|---|---|
| `release` | string — a **version** | omit for the list; §3.4's rule, one noun over |
| `readiness` | boolean | with `release`: the full readiness rather than the summary |
| `roadmap` | boolean | the timeline instead of the list |

`release` is resolved against `GET /projects/{projectId}/releases` before the request, and an unknown
version is refused **with the list** — `tcms_read_board`'s label-and-assignee rule, for its reason: a
version passed through as a filter matching nothing reads to a model as *an empty release* rather
than as a mistake.

#### The one number a model must not round

`ReadinessSummary.casesPassed` and `casesFailed` are **null, not zero**, when `hasRun` is false, and
every rendering on both surfaces has to keep them that way. `tcms read` output and
`tcms release list` print the words **`no run yet`**; a `?? 0` anywhere between the wire and the
terminal turns *"nothing has been tested"* into *"nothing failed"*, which is the one sentence this
whole module exists to stop the product saying.

#### `putIssueTestCases` sends case KEYS on both surfaces

§4.4's rule: display keys in both directions. The endpoint takes `caseIds` as UUIDs, and neither a
person nor a model has one — `TC-311` is what a story lists and what a test plan names. Both surfaces
resolve keys through the project's case list before the request and refuse an unknown one by name.

#### `tcms_write_release` — typed input

Gate: **`any` of `project:contribute`, `release:cut`**, narrowed per session: a Member creates,
updates and deletes a release, and only a Manager publishes one. ~~`all`, legal because one audience
held both; `writes.test.ts` walked §A3 to prove it.~~ → superseded 2026-12-12 (plan 034).

| Field | Type | Arms | Notes |
|---|---|---|---|
| `action` | `create` / `update` / `delete` / `publish` | all | required |
| `release` | string — a **version** | update · delete · publish | required for those, refused for `create`; resolved against `GET /projects/{id}/releases` |
| `version` | string | create · update | the new version on `create`, a **rename** on `update` — which recomputes the ordering key, so the row moves |
| `description` | string or null | create · update | |
| `targetDate` | date or null | create · update | a date in the past is accepted; a release that slipped is a real state |

Arms, and the header each one's `kind` implies (§4.2/§4.3):

| Arm | Kind | Permission | Writes to |
|---|---|---|---|
| `create` | `create` | `project:contribute` | `POST /projects/{projectId}/releases` — carries `Idempotency-Key` |
| `update` | `edit` | `project:contribute` | `PATCH /releases/{releaseId}` — carries **no** `If-Match`; see below |
| `delete` | `delete` | `project:contribute` | `DELETE /releases/{releaseId}` |
| `publish` | `state` | `release:cut` | `POST /releases/{releaseId}/publish` |

**`delete` is a `delete` kind and not a `state`, and that distinction is the whole of the consent
gate.** Both kinds imply no header, so every assertion in `writeConformance.test.ts` passes either
way and nothing in the tree would have noticed the difference — but `annotationsFor` reads the kind
for `destructiveHint`, and `server.ts` refuses outright when there is no channel to ask on. An arm
that removes a row and calls itself a state transition loses its prompt silently. The CLI's
`release delete` is declared the same way for the same reason; plan 013 T4's own step spelled both
as `state`, and this is the correction.

**`update` sends no `If-Match`, and it is a recorded shortfall rather than an oversight.**
`PATCH /releases/{releaseId}` declares no such parameter and `Release` carries no `lockVersion` on
the wire, so there is nothing to precondition on — the third instance of the wall
`tcms_write_issue.update` and `tcms_write_backlog.label-update` already meet, and recorded the same
way in `writeConformance.test.ts`'s `CREATE_WITHOUT_A_KEY` with what it costs. It is bounded by the
endpoint being a **true delta** over three fields.

**Publishing is not gated on readiness, and the tool says so.** A team may ship a version with a
known failure and record that they did; a client that refused would be asserting a release policy
this product has no way to know. The description tells the model to read `tcms_read_release` and
*relay* what it says rather than withhold the call.

#### The two arms `tcms_write_issue` gains — and why `release` is one of them

Both are `issue:edit`, which that tool already gates on.

| Arm | Kind | Permission | Writes to |
|---|---|---|---|
| `cases` | `state` | `issue:write` | `PUT /issues/{key}/test-cases` |
| `release` | `edit` | `issue:write` | `PATCH /issues/{key}` — carries no `If-Match`, same wall as `update` |

`cases` is §3.6's own conclusion. **`release` is decided by the implementation (013 T4)** and is not
in the eleven operations above, because it is an *amendment*: `IssueUpdate` gained `releaseId`, and
without an arm for it the MCP could create a release, read it and publish it while having no way to
put a single story into one. It takes the **version**, resolved the same way `tcms_read_release`
resolves it, and an explicit `null` clears the target — absent is refused rather than treated as a
clear, because on a delta `PATCH` an absent field means *leave it* and a caller who named neither
would otherwise silently unschedule the issue.

**It is not offered on `create`, and that is recorded rather than silent**:
`shapesContract.test.ts`'s `UNOFFERED` carries `IssueInput.releaseId` with the reason — the product
itself targets releases by retargeting from the backlog (D-l: N `PATCH`es from a list somebody is
looking at), not at the moment a story is raised, and offering both would be two handles on one
field.

### 3.7 The import verbs (014 T1) — and why MCP gets none of them

**No tool, and this follows from §3.3 rather than from taste.** Every operation in plan 014 costs
`issue:import`. ~~`Agent` is Test Engineer minus `company:read` (`V52`, §210), and `issue:import` is
one of the three keys on the **Test Engineer → Test Lead** line~~ (superseded 2026-12-12: `issue:import` is inside
`project:contribute`, which `Agent` holds, so only the choice below keeps it off this surface) — `SeedDataTest`'s
`testEngineerToTestLeadBoundary` asserts that delta exactly, in both directions. So no MCP token
that can exist holds it, and a tool would be a definition nobody's `tools/list` will ever include:
§3.3's dead schema, arriving through a permission rather than through a decision.

**The CLI gets two, both reads** — see §6. It runs on a person's token, so a ~~Test Lead~~ Member reaches
them, and the release verbs (§3.6) already established that this surface serves operations `Agent`
cannot. The two writes are absent on purpose: `POST /imports` takes a Jira credential, which as a
CLI argument or an environment variable is shell history and a CI log — and the mapping step is a
confirmation a person makes **having read a preview**, which a flag file is that confirmation with
the reading removed. That is the property D32 exists to create.

**The five operations, recorded here so the absence is legible as a decision.** Three of them are
`POST` with a body carrying the credential — a token in a query string is in the access log, the
proxy log and the browser history — which is a second reason none of them is a tool: this surface's
`kind: 'read'` arms are the ones a model composes freely, and these three write to a third party.

| Operation | `operationId` | Gate | MCP | CLI |
|---|---|---|---|---|
| `POST /imports/source-projects` | `listSourceProjects` | `project:contribute` | — | — |
| `POST /imports/preview` | `previewImport` | `project:contribute` | — | — |
| `POST /imports` | `startImport` | `project:contribute` | — | — |
| `GET /imports` | `listImportRuns` | `project:contribute` | — | `tcms import list` (014 T6) |
| `GET /imports/{importRunId}` | `getImportRun` | `project:contribute` | — | `tcms import show` (014 T6) |

The two CLI rows were **declared here and spelled in §6 by 014 T6**, which has landed: `import` is
in `COMMANDS` as two reads and this table is what says why the other three never will be.

### 3.8 The time verbs (016 T1) — four tools, because the gates split two ways twice

Plan 016 (M6). Eleven operations over ten path items, tagged `time`.
[The plan](../plans/implemented/016-time.md) carries the decisions; what follows is only what they do to this
surface.

**Rows 29 and 30 of §3's table were missing before this slice** — 013 T4 shipped
`tcms_read_release` and `tcms_write_release` and updated the count in the heading without adding
the rows, so the table listed 28 tools under a heading saying 30. Added here rather than left,
because a table that disagrees with its own heading is the shape §6's own paragraph about two
numbers that never met is written about.

| Tool | Gate | Wraps |
|---|---|---|
| `tcms_read_timesheet` | **any of** `time:log` / `time:approve` | current period · period history · the approvals queue |
| `tcms_read_time_rollup` | `project:read` | the issue grain and the epic grain |
| `tcms_write_timesheet` | `time:log` | `log` · `submit` |
| `tcms_approve_timesheet` | `time:approve` | `approve` · `reject` · `withdraw-rejection` |

Four rather than two, and each split is §2's rule meeting a gate:

- **`tcms_read_timesheet` is this surface's first `any`-gated READ.** A timesheet has two readers
  with two keys: its owner reads their own period with `time:log`, which every role that can log
  hours holds, and an approver reads the queue with `time:approve`, which is ~~Project Manager~~ → the Manager and
  Company Admin. Gating it `all` would hide a person's own timesheet from everybody who can only
  log one; splitting it in two would put one noun on two tools whose arguments differ by a boolean.
  So it is listed on either key and carries a `narrow(held)` sentence naming the scope this
  credential actually reaches — `tcms_review_verdict`'s arrangement, on the read half.
- **`tcms_read_time_rollup` is `issue:read`, not a time key.** Estimate against actual is a property
  of the issue, and the panels that show it are the story's and the epic's. A caller who may read an
  issue may read what has been spent on it.
- **Logging and submitting are one tool because they are one key.** Submitting your own period is
  the same act as logging, one step later, and 016 D-e is explicit that it is not a fifth permission
  — `V2` seeded four and this module adds none.
- **Deciding is its own tool because ~~Test Lead~~ → a Member cannot do it.** `time:approve` is ~~Project Manager~~ → the Manager and
  Company Admin (§A3); 016 D-f records that as a decided consequence of D3 rather than an oversight
  this plan repairs. Merging the decision arms into `tcms_write_timesheet` would list them to every
  ~~Test Engineer~~ Member who can log an hour and 403 on half the tool.

**A period is decided whole, and the description says so.** A period is per person per date range
and **spans projects**, while `time:approve` is a PROJECT-scope grant — so approving one approves
entries against projects the approver does not hold (016 D-i). That is in
`tcms_approve_timesheet`'s description rather than only in the plan, because a model relaying
"approved" without it is relaying half of what happened.

**No verb on this surface returns a rate, a cost or an invoice value, and none ever will.** That is
M8's surface, gated on `billing:*` and `ratecard:read`, and neither key is on any tool or command
here. It is stated because it is a question an agent will otherwise try to answer from what it has:
hours are on this surface and money is not, and multiplying the first by a number it invented is the
failure this sentence exists to prevent. `timesheets.html` says the same thing to a person, on the
screen: *"Logging time tells you where the day went and nothing about what it is worth — that is a
different job, on a screen you do not have."*

**Two shortfalls, recorded rather than hidden.** `PATCH` and `DELETE /timesheets/entries/{entryId}`
have **no verb on either surface**. Amending is retyping four fields, which on the MCP side is a
`log` followed by a delete and on the CLI is two commands, and neither is worth a verb until
somebody asks for it; the operations exist in the contract because the SPA's edit pencil
(`timesheets.html`) is T4's and needs them. And **`TEST_RUN` is not a `TimeSubjectType`** — the
approvals mockup displays such a row and the log form cannot produce one, so the form wins (016
D-b). Adding it later is one member of an enum and one line of a `CHECK`.


### 3.9 The staffing verbs (017 T1) — three tools, because the gates split by SCOPE

Plan 017 (M7). Fifteen operations over twelve path items, tagged `staffing`.
[The plan](../plans/implemented/017-staffing.md) carries the decisions; what follows is only what they do to
this surface.

**The split here is not two keys, it is two SCOPES**, which is a sharper line than §3.8's and the
reason the tool count is three rather than one:

| Key | Scope | Held by | Answers |
|---|---|---|---|
| `time:approve` | `PROJECT` | Instance Admin, Company Admin, ~~**Project Manager**~~ → **Manager** | who is on *this* project, and who goes on it |
| `staffing:directory` | `COMPANY` | Instance Admin, Company Admin, Account Manager, **Finance** | who in the company has a skill, and when they are free |
| `staffing:profile` · `staffing:absence` | `COMPANY` | Instance Admin, Company Admin, Account Manager | maintaining people's records, and absence on their behalf |

A ~~Project Manager~~ → Manager holds **neither** company key and an Account Manager holds **neither** project
key, so any tool spanning the two would be listed to both and refuse half of itself for each — §2's
failure, arriving through a scope boundary rather than through a merge. Roles spec §43 is the
sharper version of the same rule from the server's side: a COMPANY-scope key granted to a
PROJECT-scope role is a row the evaluator can never reach.

| Tool | Gate | Wraps |
|---|---|---|
| `tcms_read_staffing` | **any of** `staffing:directory` / `time:approve` | the company directory · one person in full · the skill vocabulary · this project's allocations |
| `tcms_write_allocation` | `time:approve` | `allocate` · `change` · `remove` |
| `tcms_write_absence` | `staffing:absence` | `record` · `remove` |

- **`tcms_read_staffing` is the surface's SECOND `any`-gated read**, and it carries a `narrow(held)`
  sentence naming which half this credential reaches — `tcms_read_timesheet`'s arrangement, applied
  to a scope split rather than to an owner/approver one.
- **`skill` takes NAMES and is ANDed**, resolved against `GET /staffing/skills` before the filter is
  sent (§4.4). Nobody has a skill UUID, and an unresolved name filtered server-side would answer
  *nobody matches* for a typo — which is indistinguishable from a real answer, and is the one a
  model will relay as *the company has nobody with this skill*.
- **`person` takes a display name or an email on the write tools**, resolved against
  `GET …/members`, which costs `project:read`. A company member with no grant on this project is
  still allocatable and is named by id — the refusal says so rather than leaving it to be found.
- **`tcms_write_absence` defaults to the caller**, whose own absence needs no staffing permission at
  all (017 D-h). The gate is `staffing:absence` because that is what the `person` form costs, and it
  is what a refused caller has to go and ask for.

**Three things the descriptions say because a model relaying half of them would be wrong:**

- **A null hours figure is unknown, not zero and not forty.** A person with no `person_profile` row
  has no contracted hours, and every hours figure on them is null (017 correction 4). `0h` claims
  they have no capacity and `40h` invents one.
- **`utilisationPercent` is null, not zero, when nobody has allocated them** (017 D-i). `0%` says
  they are idle; the true statement is that nobody has planned their time.
- **Over-allocation is the highest single DAY, not a month's sum** (017 D-e). 100% for 1–15
  September and 100% for 16–30 September is not over-allocation, and a tool that summed the month
  would report 200% and send somebody to rearrange a schedule that is correct.

**An absence is not a note on a calendar**, and `tcms_write_absence` says so: it removes those hours
from that person's capacity on every surface that shows one, and from the utilisation computed
against it. A model that reports *recorded* without that has reported half of what happened — the
same shape `tcms_approve_timesheet`'s *decided whole* sentence exists for.

**`staffing:profile` has no tool, and that is a decision.** Maintaining somebody's contracted hours,
job title, location and skill set is `PUT /staffing/people/{userId}/profile` and
`PUT …/skills`, both of which take a **user UUID** — and §3.3 puts the company directory outside
this surface, so the only credential that could obtain one is a person's own session. It is the
`tcms_review_verdict` assignees exclusion again, one module over: a tool taking an id nothing here
can produce is a tool nobody can call.

**No verb on this surface returns a rate, a cost or an invoice value, and none ever will.** §3.8's
sentence, unchanged and repeated for the same reason: hours and percentages are on this surface and
money is not, and multiplying the first by a number the model invented is exactly what an agent
holding a capacity figure will otherwise try.

### 3.10 The client verbs (018 T1) — two tools, and the first tool §2 lets span two keys

Plan 018 (Mc). Eight operations over five path items, tagged `clients`.
[The plan](../plans/implemented/018-clients.md) carries the decisions; what follows is only what they do to
this surface.

| Tool | Gate | Arms / reads |
|---|---|---|
| `tcms_read_client` | `client:read` | the client list · one client in full, with its contacts and its projects |
| `tcms_write_client` | **any of** `client:create` / `client:edit` | `record` · `edit` · `contact-add` · `contact-edit` · `contact-remove` |

- **`tcms_read_client` needs no `any` gate**, unlike §3.8's and §3.9's reads, and the difference is
  worth stating because two slices running have now made `any` look like the default for a new
  noun. Both questions this tool answers are COMPANY scope and `client:read` answers both, so there
  is no half of it a holder is refused. Finance holds that key and not `client:edit` — an invoice
  has to name a client, and maintaining the record is the Account Manager's job.
- **`tcms_write_client` is the first tool on this surface to span two permissions**, and §2 is
  satisfied by the **arm table** rather than by splitting the tool. `record` costs `client:create`;
  the other four cost `client:edit`. `tools/list`'s filter and the refusal copy both read the arm,
  and `narrow(held)` tells a credential holding one key which half it reaches before it tries — so
  nobody is shown a tool that 403s on part of itself, which is the failure §2 exists to prevent.
  Splitting would have produced a one-arm `tcms_record_client` beside a four-arm sibling over one
  noun, which is §2's letter at the cost of its point.
- **Deleting a CLIENT has no arm**, and that is a decision rather than a gap.
  `DELETE /clients/{clientId}` exists and answers `409` while any project references the client;
  archiving is what that refusal points at, and it is `edit` with `status: ARCHIVED`. An
  agent-drivable delete of an organisation record whose whole purpose is to outlive the work it
  describes is a capability nobody asked for. `contact-remove` **is** a delete, and its target is
  one row on a list the client page renders in full.
- **The `edit` arm reads before it writes.** `PUT /clients/{clientId}` is a full replacement, so an
  arm that sent only `status` would blank the location, the industry and the notes — the
  save-that-discards defect `settingsUpdate.ts` exists to prevent one stack over. It narrows the
  lost-update window rather than closing it; `Client` carries no `lockVersion`, which is recorded
  in `CREATE_WITHOUT_A_KEY` beside the three other endpoints in the same state.
- **Neither create arm carries an `Idempotency-Key`**, and §4.2's own scoping is why: the parameter
  deduplicates within `(company, project, key)` and a client is addressed to no project. `record`
  is protected by a constraint instead — `uq_client_name UNIQUE (company_id, name)` — and
  `contact-add` is protected by nothing, which is stated rather than implied.
- **Attaching a PROJECT to a client is not on this tool.** It is the Client field on that project's
  settings and costs `project:settings`, a PROJECT-scope key a ~~Project Manager~~ → Manager holds and
  `client:read` is not (plan 010 D-M0-9). The description says so, because it is the first thing an
  agent holding `client:edit` will look for here.
- **Zero clients is a first-class answer and `tcms_read_client`'s description says so at length.**
  An empty array is the exact shape an agent is most likely to report as a failure, a permissions
  problem or unfinished setup; a company that builds its own products has no clients, every project
  it owns has a null client, and nothing in the product marks that as missing.
- **A client never signs in, and neither does a contact.** No arm here creates a user, a membership,
  an invitation or a credential, and there is no field that could ask for one. Both descriptions
  say it, because "add a contact" is the one operation on this surface a model is likely to
  describe as granting somebody access.

**No verb on this surface returns a rate, a cost or an invoice value, and none ever will.** §3.8's
and §3.9's sentence, unchanged and repeated here for the sharpest instance of it: an Account Manager
holds `client:read` and does not hold `billing:*`, and `client.html` renders the hours-and-invoices
table for them with the amounts absent. Those columns are M8's.


### 3.11 The billing verbs (019 T1) — four tools, and the first that spans four keys

Plan 019 (M8). Twelve operations over twelve path items, eleven tagged `billing` and one — the
client rollup — tagged `clients` because the tag names the screen a reader is on.
[The plan](../plans/implemented/019-billing.md) carries the decisions; what follows is only what they do to this
surface.

| Tool | Gate | Arms / reads |
|---|---|---|
| `tcms_read_billing` | `billing:read` | the company summary · budgets · invoices · one invoice in full · expenses |
| `tcms_write_billing` | **any of** `billing:budget` / `billing:expense` / `billing:invoice` / `billing:issue` | `set-budget` · `clear-budget` · `record-expense` · `remove-expense` · `draft-invoice` · `discard-invoice` · `issue-invoice` |
| `tcms_read_rate_card` | `ratecard:read` | the slots · one card |
| `tcms_write_rate_card` | `ratecard:manage` | `set` · `remove` |

- **`tcms_write_billing` spans FOUR permissions**, where §3.10's `tcms_write_client` spanned two and
  every tool before it spanned one. §2 is satisfied by the **arm table**, as it was there. Splitting
  would produce four tools listed to an *identical* audience: §A3 grants the seven money keys as a
  **block** to Instance Admin, Company Admin and Finance and to nobody else, so there is no caller
  in this product who holds one and not the rest. The arm table stays anyway, and `narrow(held)`
  names the missing keys — a credential holding a subset is unusual enough that the refusal copy
  says so, rather than quietly working around it.
- **`issue-invoice` is declared `kind: 'delete'` and deletes nothing.** It is the one irreversible
  act in the module — the lines become rows nothing updates, and the invoice becomes a document that
  was sent — and `destructiveHint` plus the elicitation prompt is exactly the right gate for it. The
  taxonomy's word is wrong and the behaviour is right; recorded here so a reviewer does not go
  looking for what it removes.
- **`GET /projects/{projectId}/budget-burn` is on NEITHER read tool**, and that is the sharpest
  decision on this surface. It is gated on `project:read` and carries a percentage and hours and no
  currency and no amount at all (019 D-h) — it belongs to the project surface, and listing it here
  would put a money-titled tool in front of every engineer in the company.
- **`tcms_write_rate_card`'s `set` arm replaces the WHOLE card, entries included**, and its
  description says so twice because it is the one thing a model asked to *"add a rate for Mira"*
  will get wrong. To add, read the card first and send its existing entries back beside the new one.
  It is one arm over two HTTP verbs — `POST` for a client with no card, `PUT` otherwise — because
  *"set a rate card"* is one thought and which method it is depends on a fact the caller has no
  reason to hold. §3.10's `edit` arm reads before it writes for the same reason.
- **A draft stores no lines, and `tcms_read_billing`'s description leads with it** (019 D-c). Its
  lines are the client's approved, priceable, unbilled hours recomputed on every read, so approving
  a timesheet period changes the draft with no further call. There is deliberately **no
  `recalculate` arm**, and an agent that goes looking for one is the reason the absence is stated
  rather than implied.
- **Every monetary figure carries its currency and the company totals are ARRAYS.** One entry per
  currency (019 D-l), and both read tools say *do not add them together*: a company with a EUR
  client and a CHF client has no single total, and one number across both is wrong in both. This is
  the failure mode a summarising model walks straight into.
- **An invoice always reports what it excluded.** Two buckets — `NOT_APPROVED` and `NO_RATE` — with
  the hours and the people named, and an empty array means every approved hour is on a line rather
  than that nothing was looked for (019 D-g). An hour that vanished from a draft with no explanation
  is the defect this module exists to remove, and a model relaying a total without the exclusions
  reintroduces it one layer up.
- **`periodApprovedBy` is who decided that person's timesheet PERIOD**, and both the schema
  description and the read tool's say so at length (019 D-f, 016 D-i). A period spans projects while
  `time:approve` is a PROJECT-scope grant, so approving one approves entries against projects the
  approver cannot see. *These hours were approved* is supported by the data; *somebody with
  authority over this project approved them* is not, and a model paraphrasing the first into the
  second is the specific failure the wording exists to prevent.
- **Neither create arm carries an `Idempotency-Key`**, for §3.10's reason: the parameter
  deduplicates within `(company, project, key)` and an invoice is addressed to a client. Unlike
  `record`, there is no constraint standing in for it either — two drafts over one period for one
  client are a legitimate state — so a lost response leaves a second draft. It cannot double-bill:
  both drafts offer the same hours and whichever issues first takes them. Recorded in
  `CREATE_WITHOUT_A_KEY` in both packages.
- **No arm on this surface bills a fixed fee, a retainer, a drawdown or an AI assistant's hours**
  (scope D24), and there is no field that could ask for one. `tcms_write_billing`'s description ends
  by telling a model to say the product does not do it rather than deriving one — an agent asked to
  *"invoice the retainer"* will otherwise assemble something out of the parts that are here.

**The money boundary, stated for the third time on this surface and for the last.** §3.8 and §3.9
each recorded that no verb of theirs returns a rate; §3.10 recorded it for the sharpest client case.
Here is the other side of it: **`tcms_read_billing` and `tcms_read_rate_card` are the only tools on
this surface that return money, and a credential without the money keys is not shown them at all.**
A ~~Test Engineer's~~ Member's `tools/list` contains neither, which is the same statement `billing.html` makes to
a person — the Billing entry is absent from their sidebar rather than greyed out.

---

### 3.12 The analytics verbs (020 T1) — one tool, three arms, and no write side at all

Plan 020 (M9), the last module of the expansion. Three operations over three path items, tagged
`analytics`, **every one a read**. [The plan](../plans/implemented/020-delivery-analytics.md) carries the
decisions; what follows is only what they do to this surface.

| Tool | Gate | Arms / reads |
|---|---|---|
| `tcms_read_analytics` | `project:contribute` | `burn-up` (one release) · `cycle-time` · `flow` |

- **One tool and not three.** §2's rule is workflow-shaped tools, and *"how is this release going"*
  is one workflow — a model that has fetched the burn-up will want the cycle time in the same
  breath. The arm table is what satisfies §2, as it did for `tcms_read_billing`.
- **There is no write tool in this module, and the absence is stated rather than left to be
  noticed.** Analytics is computed from `issue_fact` and nothing on this surface can change what it
  reports except by changing the work — which is `tcms_write_issue`'s, one section back.
- **This is the first tool since §3.7 to add NO permission key.** `report:view` already exists and is
  held by every project-scoped role that renders a rail at all — Instance Admin, Company Admin,
  ~~Project Admin, Test Lead, Test Engineer, Viewer and Automation Service~~ (2026-12-12: `project:contribute`, which the CI
  credential does not hold; roles spec §A3) — and by neither Account
  Manager nor Finance, who hold no `project:read` either. So M9 leaves the three matrix copies
  untouched, which is an answer and not an omission.
- **`measuredFrom` is on the wire, and the tool description leads with what it means.** Cycle time
  is measured from an issue's *creation*, not from when work started, because this product records
  no such moment: `issue_transition` is the workflow allow-list, not a history. A model that
  paraphrases the figure as *"how long the work took"* states something the data does not support,
  which is why the description forbids that phrasing in as many words. The enum has one member
  today; `STARTED` is what it gains the day a status-history table exists.
- **The flow has FOUR bands and the fourth is not a status.** `beforeCurrentStatus` is the issues
  that existed on a past date whose status *on that date* is recorded nowhere; it is zero at the
  newest point by construction and grows going backwards. The description tells a model not to add
  it to `notStarted` — folding it in would report a guess as a measurement, and would be
  systematically wrong in one direction the further back the window reaches.
- **`sufficient: false` is an answer at 200, with a `reason` in plain words**, and the description
  tells a model to repeat the reason rather than report the zeroes. *A report with too little data
  says so rather than drawing a flat line* is one of M9's four done-criteria, and an agent relaying
  an empty series as a finding breaks it one layer up from the screen that honours it.
- **`release` is required for the burn-up and there is no latest-release default.** A chart that
  silently changes which release it is about answers a question nobody asked — the same reason the
  screen has a picker rather than an inference.
- **No velocity verb, no sprint burndown, and no field that could ask for one** (scope D6). The
  description ends by telling a model to say the product has no sprint rather than deriving a number
  from these three — an agent asked for *"our velocity"* will otherwise assemble one out of the
  cycle-time bands, which measures a different thing over a cadence that does not exist.

**These are not report jobs, and the distinction is worth one line here** because both live under
`reporting`'s roof. §6e's `POST …/reports/generate` produces a *document* — asynchronous, polled,
downloadable, stored as an artifact — and nothing in this section touches it. Delivery analytics
answers synchronously because the screen above it has a release picker (020 D-b), and it is
registered in no computation registry, so `tcms_report`'s type catalogue does not list it.

### 3.13 The file and comment verbs (035 T1)

Derived from `docs/specs/2026-12-12-media-on-issues-and-comments-design.md` (`## Components`,
AC15–AC17) and the contract's operations in `docs/specs/openapi.yaml`. Built on
`@modelcontextprotocol/sdk` 1.32.1 and Node 22.

| Capability | Intent | Kind | MCP tool | Command | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|---|
| `issue.attach` | Put files on an issue | write | `tcms_issue_attach` | `issue attach <key> <path…>` | `issue:write` | no: a second claim is a 409, a second upload a second file | A, B |
| `issue.files` | Which files an issue and its comments hold | read | `tcms_issue_files` | `issue files <key>` | `project:read` | yes | C |
| `issue.file-get` | See or fetch one file | read | `tcms_issue_file_read` | `issue file-get <key> <id> [--out <path>]` | `project:read` | yes | C |
| `issue.file-remove` | Delete a file for good | destructive | `tcms_issue_file_remove` | `issue file-remove <key> <id>` | own: `project:contribute`; another's: `project:settings` | yes | C |
| `issue.comment` (`--file` added) | Comment with files in the text | write | `tcms_write_issue` (unchanged) | `issue comment <key> --body <text> [--file <path>…]` | `issue:write` | no | leaf |
| `comment.edit` | Replace the text of your own comment | write | `tcms_comment_edit` | `comment edit <key> <commentId> --body <text> [--file <path>…]` | `issue:write`, author only | yes | D |
| `comment.delete` | Delete a comment and its files for good | destructive | `tcms_comment_delete` | `comment delete <key> <commentId>` | own: `project:contribute`; another's: `project:settings` | yes | D |

The MCP names are the spec's with the surface's `tcms_` prefix; the spec's `issue_get` is
`tcms_read_issue` with `issue`, which now lists files in `attachments`.

#### Inputs

| Name | On | Type and constraint | Example | From |
|---|---|---|---|---|
| `issue` | all | display key | `ACME-124` | `tcms_read_issue` |
| `paths` | attach, stdio | 1–20 paths on the caller's machine; each a readable, non-empty file, 100 MB at most | `["/tmp/sign-out.png"]` | the user |
| `filename` | attach, `--http` | a name, not a path; fills the `curl` line | `sign-out.png` | the caller |
| `contentType` | attach, `--http` | media type; taken from the name when left out | `image/png` | the caller |
| `draftIds` | attach, `--http` | 1–20 UUIDs | `["0b7c5d9e-4f1a-4c2b-9d3e-8a6f2c1b4e70"]` | what the `curl` line answers |
| `file` | file-read, file-remove | UUID | `0b7c5d9e-4f1a-4c2b-9d3e-8a6f2c1b4e70` | `tcms_issue_files` |
| `page`, `size` | files | §4.6's window, default 25, max 200 | `0`, `25` | — |
| `commentId` | edit, delete | UUID | `7e2a9c14-3b6d-4f58-a1c0-5d9e8b2f6a43` | `tcms_read_issue` with `comments: true` |
| `body` | comment edit | non-empty Markdown; the whole new text | `Reproduced on production.` | the user |

File and comment ids are checked to be UUIDs before they become a path segment: `..` there would
address the issue itself.

#### Outputs

- A file is always `{id, filename, contentType, sizeBytes, uploadedBy, uploadedAt, commentId}`. The
  wire's `url` is dropped: it needs the token the server holds.
- `attach`: `{issue, attached: [file]}`; over `--http` without `draftIds`,
  `{issue, url, expiresAt, curl, next}`. The CLI prints the attached files; `--json` the `Issue`.
- `files`: the one list shape, `{items, page, size, total, hasMore, truncated}`.
- `file_read`: a PNG, JPEG, GIF or WebP of 5,242,880 bytes or less whose first bytes match its type is
  an MCP `image` block followed by the file as text with `picture: true`. Anything else is the file
  with `picture: false` and `fetchWith`, the CLI line.
- `file-get`: writes the file. The served name is reduced to one segment, never starts with `.`, and
  never overwrites; `--out` names a file or a folder, and a file named by `--out` is overwritten.

#### Errors, and what to do next

| What | Code (`FailureCode`, CLI exit) | Next |
|---|---|---|
| A path is missing, empty, not a file; more than 20 | `invalid_input`, 2 | Nothing was sent; fix the path |
| `paths` over `--http` | `invalid_input` | Call with `issue` alone, then `draftIds` |
| 409 `not-your-draft` | `conflict`, 6 | List the files first: a repeat of a successful claim is also a 409 |
| 403 on edit, delete, remove | `forbidden`, 4 | The message says whose it is and which key the other case takes |
| 404 | `not_found`, 5 | Re-read the issue for its ids |
| 413, a file over 100 MB | `invalid_input`, 2, not retryable | Attach a smaller file |
| 507 `disk-nearly-full` | `unavailable`, 9, not retryable | An administrator makes room |
| The connection closes during an upload | `failed`, 1 | Check the size and the disk, then send again |
| Deadline (600 s for a file, `--timeout` overrides) | `timeout`, 8 | Read the issue before sending again |

#### Flows

- **A — attach from this machine** (CLI, stdio): `attach(issue, paths)`. It uploads one draft per path
  into the issue's own project and claims them together. A failure between leaves drafts, which are
  deleted after 24 hours: run it again.
- **B — attach over the hosted connection**: `attach(issue, filename)` → run `curl` → carry the `id` it
  answers into `attach(issue, draftIds)`. A refused send does not spend the link; after a closed
  connection ask for a new one.
- **C — look**: `tcms_read_issue(issue)` → `attachments[].id` → `file_read(issue, file)` or
  `file_remove(issue, file)`.
- **D — correct a comment**: `tcms_read_issue(issue, comments: true)` → `comments[].id` →
  `comment_edit` or `comment_delete`.

#### Not exposed, and decisions

- No `--yes` on a tool: the two destructive tools put the MCP consent prompt on the delete arm, whose
  text says the removal is permanent; the two commands ask on a terminal and take `--yes`.
- `comment delete` and `file-remove` have no tool-side ownership check: the server decides.
- A session reads local paths only when the stdio entry point says so. Any other construction is the
  hosted one.
- Removing and editing are not arms of `tcms_write_issue`: they cost other keys (§2) or need consent.
- `If-Match`: the comment `PATCH` declares none and `IssueComment` has no `lockVersion`; recorded in
  both packages' `writeConformance.test.ts`.

### 3.14 Stacks and open releases (036 T1) — one arm left, and the release is a stack's

Derived from `docs/specs/2026-12-20-stacks-and-open-releases-design.md` (`### Command line and MCP`,
`## API surface`) and the contract's operations in `docs/specs/openapi.yaml`, with the code as built.
Stack TypeScript, `@modelcontextprotocol/sdk` 1.32.1; no tool was added, so the count stays **51**.
Everything below **extends** §3.6 and inherits the envelope, the error vocabulary and the paging of
the rest of the surface; §3.6 stays as the record of what it replaced.

A release now belongs to a **stack**, a version is unique only within one, each active stack has exactly
one `OPEN` release made with the stack, and `CUT` and `CLOSED` are frozen. So a version alone no longer
names a release, the surface takes `STACK [VERSION]`, and `create`, `delete` and `publish` are gone
with their operations.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms_read_release` with neither `stack` nor `version` | List the project's stacks, each with its open release, so a stack name can be set on an issue | read | `GET /projects/{id}/stacks` | `project:contribute` | yes | A |
| `tcms_read_release {stack}` | A stack's open release with its readiness summary | read | `GET …/stacks`, `GET …/releases?stackId` | `project:contribute` | yes | A |
| `tcms_read_release {stack, version}` | One of the stack's releases, whatever its state | read | as above | `project:contribute` | yes | A |
| `tcms_read_release {stack, [version], readiness}` | Whether it can ship | read | `GET /releases/{id}/readiness` | `project:contribute` | yes | A |
| `tcms_read_release {roadmap}` | One lane per stack, its releases and epics, then the unscheduled epics | read | `GET …/roadmap` | `project:contribute` | yes | leaf |
| `tcms_write_release {update}` | Rename, redate or describe a stack's release | write | `PATCH /releases/{id}` | `project:contribute` | edit, no `If-Match` | B |
| `tcms_write_issue {create, update}` + `stack`, `release` | Set an issue's stack and where it stands in that stack's open release | write | `POST /issues`, `PATCH /issues/{key}`, `POST …/release/include`, `…/exclude` | `issue:write` | create carries a key; update no `If-Match` | C |
| `tcms_write_run {create}` + `releaseStack` | Say which stack a run's `releaseVersion` belongs to | write | `POST …/runs` | `result:submit` | create | D |
| `tcms stack list [--archived]` | The stacks, each with its open release | read | `GET …/stacks` | `project:read` | yes | A |
| `tcms stack add NAME [--first-version V]` | Add a stack and its first open release | write | `POST …/stacks` | `project:settings` | create, key | E |
| `tcms stack rename OLD NEW` | Rename a stack | write | `PATCH /stacks/{id}` | `project:settings` | edit, no `If-Match` | E |
| `tcms stack archive NAME` · `unarchive NAME` | Retire a stack nothing uses, or bring it back with a new open release | write | `POST /stacks/{id}/archive`, `…/unarchive` | `project:settings` | state | E |
| `tcms stack delete NAME [--yes]` | Delete a stack that has never carried an issue | destructive | `DELETE /stacks/{id}` | `project:settings` | consent gate | E |
| `tcms release list [--stack NAME] [--state open\|cut\|closed]` | Releases by stack | read | `GET …/releases?stackId&status` | `project:contribute` | yes | A |
| `tcms release show STACK [VERSION]` | One release and whether it can ship; no version is the open one | read | `GET /releases/{id}/readiness` | `project:contribute` | yes | A |
| `tcms release edit STACK [VERSION] [--version] [--date] [--description]` | As `tcms_write_release update` | write | `PATCH /releases/{id}` | `project:contribute` | edit, no `If-Match` | B |
| `tcms issue edit KEY [--stack NAME\|none] [--release target\|in\|none]` | As the issue fields above | write | as above | `issue:write` | edit, no `If-Match` | C |
| `tcms issue create … [--stack] [--release]` · `tcms run create … [--stack]` | As the MCP arms | write | as above | `issue:write` · `result:submit` | create | C · D |
| ~~`tcms release create` · `publish` · `delete` · `tcms issue release`~~ | Removed: the operations are gone (`createRelease`, `publishRelease`, `deleteRelease`) and a release is no longer named by version alone | | | | | |
| ~~`tcms_write_release` `create` · `delete` · `publish`~~ | Removed with the same operations | | | | | |

The gate is `project:contribute` for every release verb, `issue:write` for the issue fields and
`project:settings` for the stack writes. `tcms_write_release` is therefore an `all` gate again with no
`narrow` sentence (its `any` over `release:cut` existed for `publish`), and it is no longer in the
destructive-hint list.

#### `tcms_read_release` and `tcms_write_release` — typed input

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `stack` | string — a stack **name** | read: no · write: yes | case-insensitive; an unknown name is refused with the project's stacks | `Backend` | Names come from `tcms_read_release` with no arguments |
| `version` (read) | string | no | with `stack`; omit for the open release | `1.4.0` | Case-insensitive; a version only another stack has is refused |
| `release` (write) | string — a **version** | no | omit for the stack's open release | `1.4.0` | The release to edit |
| `version` (write) | string, ≤ 40 | no | unique within the stack | `1.5.0` | The NEW version — it renames the release `release` names |
| `description` | string or null | no | | `Cut for QA` | |
| `targetDate` | date or null | no | `YYYY-MM-DD` | `2026-11-21` | Refused with `release-frozen` once cut |
| `readiness` | boolean | no | needs `stack` | `true` | |
| `roadmap` | boolean | no | | `true` | |
| `page`, `size` | integer | no | the surface's one paging style | | Over the stack list |

`version` or `readiness` without a `stack` is refused locally, because a version is unique only within a
stack. The stack list's rows are a **summary projection** — `name`, `position`, `issueCount`,
`openRelease {version, targetDate}` — with **no ids**, so a model has no UUID to invent.

#### `tcms_write_issue`, `tcms_write_run` — the delta

| Name | Type | Applies to | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `stack` | string or null | issue `create`, `update` | active stack name; null clears it **and the release** | `Backend` | Absent leaves it alone. Rendered from the catalogue to `stackId`. Epics take none (`epic-has-no-stack`). |
| `release` | `target` \| `in` \| null | issue `create`, `update` | needs a stack (`release-needs-stack`) | `target` | See the table below. Absent leaves it alone. |
| `releaseStack` | string or null, ≤ 40 | run `create` | trimmed; matched case-insensitively against stack names | `Backend` | Beside `releaseVersion`. CLI: `tcms run create --release V --stack NAME`. Not on `clone`. |

`release` is three words and the contract has two, so one word is up to two calls, decided once in
`releasePlanFor` (`packages/client/src/core/stacks.ts`):

| Word | CLI spelling | Calls |
|---|---|---|
| `target` | `target` | `PATCH release: TARGET`, then `POST …/release/exclude` — the PATCH alone leaves an issue already in the release in it, and exclude answers `200` unchanged for one that is only targeting, so there is no read of the issue first |
| `in` | `in` | `POST …/release/include` alone (it targets the open release first); on `create` the include follows the `POST /issues` |
| null | `none` | `PATCH release: NONE` |

With a `stack` in the same call the stack is written first, so `in` lands in the new stack's release.
`--stack none` and `stack: null` both clear the stack. A version in place of a word is refused naming
the three, because the release is always the stack's open one.

#### Errors — what the caller does next

| Condition | Code | Field | Retryable | The caller |
|---|---|---|---|---|
| Unknown stack | `validation_failed` | `stack` | no | Pick from the list the message carries |
| Archived stack set on an issue | `validation_failed` | `stack` | no | Pick from the active stacks the message lists |
| Unknown version in a stack | `validation_failed` | `release` / `version` | no | Pick from the stack's versions the message lists |
| Stack has no open release (archived) and no version given | `validation_failed` | `version` | no | Name a version |
| `release` not `target`, `in` or null | `validation_failed` | `release` | no | Use one of the three |
| `release-needs-stack`, `epic-has-no-stack`, `release-frozen`, `release-not-open`, `release-wrong-stack`, `stack-archived` (`422`) | `validation_failed` | | no | The server's `detail` says which issue and what to change |
| `stack-name-taken`, `release-version-taken`, `stack-in-use` (`409`) | `conflict` | | no | Rename, or move the issues out first |
| `stack-has-history` (`409`) | `conflict` | | no | `tcms stack archive` instead |
| Missing key | `forbidden` | | no | Ask a Manager (`project:settings` for stacks) |

CLI exit codes are the existing table's: `422` → 2, `409` → 6, `403` → 4.

#### Flows

- **A — find, then read.** `tcms_read_release` (no arguments) → `items[].name` → `tcms_read_release {stack}` or `{stack, version, readiness}`. Recovery: an unknown name lists the stacks.
- **B — edit the open release.** `tcms_read_release {stack}` → `tcms_write_release {action: update, stack, targetDate}`. Recovery: `release-frozen` means the release was cut; edit only its `description`.
- **C — plan an issue.** `tcms_read_release` → `stack` name → `tcms_write_issue {action: update, issue, stack, release: target}` → later `{issue, release: in}`. Recovery: `release-needs-stack` means set `stack` first.
- **D — post results against a stack.** `tcms run create --name N --release 1.4.0 --stack Backend`. Recovery: a non-zero `resultsWithoutStack` on the release says CI left the stack out.
- **E — a Manager's stack lifecycle (CLI).** `stack add` → work → `stack archive` (refused while the open release holds issues) → `stack unarchive`.

#### Not exposed, and decisions

- **No stack writes on the MCP.** Adding, renaming, archiving and deleting a stack are a Manager's
  (`project:settings`), and the design lists them as CLI commands only. `reorderStacks` is exposed by neither surface: ordering is the settings screen's.
- ~~**`tcms issue edit` carries only `--stack` and `--release`.**~~ → 040 T1 added `--area`, `--audience`, `--summary` (§3.16). It replaces `issue release`; the
  field-by-field update stays MCP-side (§6), and a person at a terminal reaches for these two.
- **`result post` is `run create`.** The spec's `tcms result post … --stack NAME` has no command of that
  name: `POST /ingestions` was never exposed (§3.3), so the stack rides on the run a person or script opens,
  as `--stack` beside `--release`, and the MCP field is `releaseStack` beside `releaseVersion`.
- **No `Requires` was added to any operation.** The stack operations lead with the key in backticks;
  `writeConformance.test.ts` in both packages read the existing prose and passed unchanged, and the new
  `edit` arms (`stack rename`, `issue edit`, `tcms_write_release.update`) are recorded in
  `CREATE_WITHOUT_A_KEY` for the missing `If-Match`.
- `tcms issue show` and `agent-context` print the issue's stack and `version (state) — targeting | in the release`.

### 3.15 A company's module switches (050 T1)

Time, Staffing, Clients and Billing can be switched off for a company
(`docs/specs/2026-12-20-operations-modules-design.md`). No tool, command or count changes, and nothing on
this surface changes a switch.

| Module | MCP tools that go with it | CLI commands the server refuses |
|---|---|---|
| Time | `tcms_read_timesheet`, `tcms_write_timesheet`, `tcms_approve_timesheet`, `tcms_read_time_rollup` | `tcms time …` |
| Staffing | `tcms_read_staffing`, `tcms_write_allocation`, `tcms_write_absence` | `tcms staffing …` |
| Clients | `tcms_read_client`, `tcms_write_client` | `tcms client …` |
| Billing | `tcms_read_billing`, `tcms_write_billing`, `tcms_read_rate_card`, `tcms_write_rate_card` | `tcms billing …`, `tcms rate-card …` |

- **MCP.** A tool names its `module`. The session keeps `modules` from `GET /me/permissions`, read at
  connect and again by `tcms_whoami`, which sends `tools/list_changed` when the list moves. An off
  module's tool is not listed, and is not named in the instructions as a missing permission. A call by
  name is answered without a request: `isError`, code `forbidden`, the sentence
  `<Module> is switched off for this company. A company administrator can switch it on under Administration → Modules.`
  Unlike a tool hidden by permission it does not answer "No tool named": the switch is the company's and
  every member can read it. An instance that answers no `modules` has all four on.
- **CLI.** Reads no switches and keeps every command in `help`. A `403` with `type: "module-off"` prints
  the server's `detail` and nothing else, and exits `4`, as any refusal.

### 3.16 Issue sorting (040 T1) — one tool, and the fields on the issue surface

| Capability | Intent | Kind | Source | MCP | CLI | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|---|---|
| `sorting.take` | Get the issues waiting to be sorted, with the names to sort them by | write (counts an attempt) | `packages/mcp/src/sorting.ts` | `tcms_write_sorting {take}` | none | `issue:write` | no | S |
| `sorting.apply` | Write area, audience, stack and summary answers back | write | `packages/mcp/src/sorting.ts` | `tcms_write_sorting {apply}` | none | `issue:write` | yes (a set field is skipped) | S |
| `issue.create` / `issue.update` (delta) | Set area, audience and summary by hand | write | `packages/mcp/src/writes.ts`, `packages/cli/src/writes.ts` | `tcms_write_issue {create, update}` | `issue create`, `issue edit` | `issue:write` | as before | leaf |
| `issue.show` (delta) | Read them, and which are suggested | read | `packages/mcp/src/reads.ts`, `packages/cli/src/reads.ts` | `tcms_read_issue` | `issue show`, `issue context` | `project:read` | yes | leaf |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `action` | `take` \| `apply` | yes | | `take` | |
| `limit` | integer | no (`take`) | 1 to 20, default 20 | `5` | |
| `results` | object[] | yes (`apply`) | 1 to 20 | | unknown fields, ids included, are refused |
| `results[].key` | string | yes | | `ACME-124` | from `take` |
| `results[].revision` | string | no | opaque | `rev-7` | from `take`; absent or unchanged ends the wait |
| `results[].area` / `audience` / `stack` | string (a **name**) | no | | `Payments` | passed through unresolved; an unknown area becomes a proposal |
| `results[].summary` | string | no | one line, ≤200 | `Refunds are no longer paid twice.` | |
| `area`, `audience` (`tcms_write_issue`) | string or null | no | a name or path of this project's list | `Payments` | resolved by `sortingValueToSet` (`@tcms/client`); null or `none` clears |
| `summary` (`tcms_write_issue`) | string or null | no | one line, ≤200 | | null clears |

CLI: `--area NAME`, `--audience NAME`, `--summary TEXT` on `issue create` and `issue edit`; `none` or an
empty string clears `--area` and `--audience`, an empty string clears `--summary`.

#### Outputs

`take` and `apply` answer the contract's `SortingBatch` and `SortingOutcome` as served. `tcms_read_issue`
with `issue` answers `area` and `audience` as names, `summary`, `proposedArea`, `suggested` (of `AREA`,
`AUDIENCE`, `STACK`, `SUMMARY`) and `sortingPending`. The issue **list** carries none of them: `IssueSummary`
has no such field. `issue show` and `issue context` print `Area`, `Audience` and `Summary` rows, a suggested
value (and a suggested `Stack`) marked `(suggested)`, and `Proposed area` when there is one.

#### Errors, and what to do next

| When | Answer | Do next |
|---|---|---|
| Unknown `area` / `audience` name on an issue write | refused before the write, with the list (CLI exit 2) | use a listed name |
| Two areas share the name | refused with their paths | name one by path |
| `apply` with an unknown `area` | success, `proposedArea` | a person accepts or dismisses it in the web app |
| `apply` with an unknown `audience` or `stack` | success, `skipped: unknown-value` | use a name from the batch |
| `skipped: confirmed`, `already-set`, `frozen`, `epic`, `not-found` | success | leave it |

#### Flows

- **S — sort.** `take` → for each issue answer the `fillable` fields, echoing `key` and `revision` →
  `apply`. Recovery: `skipped: unknown-value` — apply again with a name from the batch. An issue is
  handed out three times at most, so what is taken is answered.

#### Not exposed, and decisions

- **No confirm on either surface.** A token is refused (`403`); confirming is a signed-in person's.
- **No sorting commands on the CLI**: a shell has no model to write the answers.
- **No request-sorting or area-proposal commands**: the design gives them to the web app.
- Titles, descriptions and pull request titles in a batch are other people's text; the tool says they are data.

### 3.17 Cutting a release (041 T1) — the cut is the command line's, arranging it is both

Derived from `docs/specs/2026-12-20-cut-a-release-design.md` (`## API surface`, `## Error handling`) and
the operations in `docs/specs/openapi.yaml`, with the code as built. Stack TypeScript,
`@modelcontextprotocol/sdk` 1.32.1; no tool was added, so the count stays **52**. It **extends** §3.14 and
inherits its envelope, error vocabulary and paging.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms release cut STACK [--hold KEY]… [--next-version V] [--next-date D] [--yes]` | Show what goes to testing, then cut the stack's open release and open the next | destructive | `packages/cli/src/writes.ts:2461` → `GET /releases/{id}/cut-preview`, `POST …/cut` | `release:cut` | no key; see below | F |
| `tcms release show STACK [VERSION]` (delta) | A cut or closed release also lists its issues by audience, area and part | read | `packages/cli/src/reads.ts:1745` → `…/readiness`, `…/contents` | `project:contribute` | yes | F · G |
| `tcms release area STACK VERSION --area NAME\|none --part N [--owner NAME\|none] [--name TEXT]` | Say who tests an area of a cut release, or name a part | write | `packages/cli/src/writes.ts:2542` → `PUT /releases/{id}/areas` | `project:contribute` | yes; edit, no `If-Match` | G |
| `tcms release move-part STACK VERSION KEY --part N` | Move an issue to another part of its area, or a new one | write | `packages/cli/src/writes.ts:2605` → `PUT /releases/{id}/issues/{key}/part` | `project:contribute` | yes | G |
| `tcms_read_release {stack, [version], contents}` | What is in a release for testing, grouped as its page is | read | `packages/mcp/src/reads.ts:1568` → `GET /releases/{id}/contents` | `project:contribute` | yes | G |
| `tcms_write_release {set-area}` | As `release area` | write | `packages/mcp/src/writes.ts:2734` | `project:contribute` | yes; edit, no `If-Match` | G |
| `tcms_write_release {move-part}` | As `release move-part` | write | `packages/mcp/src/writes.ts:2887` | `project:contribute` | yes | G |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `STACK` / `stack` | string — a stack name | yes | case-insensitive | `Backend` | from `stack list` / `tcms_read_release` |
| `VERSION` / `release` (write), `version` (read) | string | `release area`, `move-part`, `set-area`: yes | a version of that stack; `cut` takes none, it cuts the open release | `2.4` | from `release list` |
| `--hold` | string — an issue key, repeatable | no | one of the keys the preview lists; anything else is refused before the cut | `ACME-130` | from the preview. A task goes with its story |
| `--next-version` | string ≤ 40 | no | unused in the stack; absent sends `null`, the server proposes | `2.5` | |
| `--next-date` | date | no | `YYYY-MM-DD`; absent sends `null`, no date | `2027-01-15` | |
| `--yes` | boolean | with no terminal: yes | skips the question | | |
| `--area` / `area` | string or null | yes | an area's name or path; `none` or null is "No area" | `Checkout` | from `contents` |
| `--part` / `part` | integer ≥ 1 | yes | `set-area`: a part the release has (an unsplit area is 1); `move-part`: at most one above the highest | `2` | from `contents` |
| `--owner` / `owner` | string or null | one of `owner`, `name` | a member's display name, email or id; `none` or null clears; two of one name are refused with emails | `Milo Tester` | left out, the current owner is sent back |
| `--name` / `name` | string or null, 1–60 | one of `owner`, `name` | `''` or null clears | `Card flows` | left out, the current name is sent back |
| `KEY` / `issue` | string — an issue key | `move-part`: yes | an issue of the release, not a task under its story | `ACME-101` | from `contents` |
| `contents` | boolean | no | needs `stack`; refused together with `readiness` | `true` | `page`, `size` page the issues (default 25) |

#### Outputs

- `release cut` prints the preview (proposed or given next version, earlier releases still in testing,
  merged work waiting outside, what needs a look with the keys, the list by audience and area, areas
  over the limit, the three counts), asks, then prints the cut and the next release. `--json` prints the
  `CutResult` as served; the preview goes to stderr when a question has to be answered, and is not printed
  under `--json --yes`.
- `release show` of a cut or closed release prints readiness, then the list. **`--json` of a cut or closed
  release prints `ReleaseContents` as served**; of an open one, `ReleaseReadiness`, as before.
- `tcms_read_release contents`: `stack`, `version`, `status`, `cutAt`, `cutBy`, `areaLimit`,
  `audiences[] {audience, issueCount, areas[] {area, part, parts, name, owner, issueCount, issues[]}}` and
  `page`, `size`, `total`, `hasMore`, `truncated`. Areas and owners are **names**, what the writes take;
  `null` is "No audience" / "No area". Counts are the whole release's, the issue rows one page.
- `set-area` answers the `ReleaseArea` as served; `move-part` answers
  `{stack, version, issue, area, part}`, not the whole release the endpoint returns.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| No terminal and no `--yes`, or the answer is no | — (130) | pass `--yes`, or nothing |
| `409 release-changed` | `conflict` (6) | run `release cut` again and read the new list |
| `409 release-version-taken` | `conflict` (6) | another `--next-version` |
| `422 release-not-open`, `release-empty` | `invalid_input` (2) | it is cut already, or there is nothing to cut |
| `422 release-not-cut` (`area`, `move-part` on an open release) | `invalid_input` (2) | cut it first |
| `422 release-frozen` (closed release) | `invalid_input` (2) | a closed release does not change |
| `422 not-a-release-issue` | `invalid_input` (2) | move its story |
| `400`: a part too high, or an owner without access | `invalid_input` (2) | read `contents`; pick a member. An owner who has left the project must be replaced or cleared before the part can be renamed |
| Unknown stack, version, area, owner or held key | `invalid_input` (2), before any write | the message lists what there is |
| `403` | `forbidden` (4) | a Manager cuts |

#### Flows

- **F — cut (CLI).** `release cut STACK` → read the list → answer → `release show STACK VERSION`.
  **A cut is not undone**, and it declares no `Idempotency-Key`: after a lost answer, run
  `release list --stack STACK --state cut` before cutting again, or the next release is cut too.
- **G — arrange a cut release.** `tcms_read_release {stack, version, contents: true}` → `area`, `part`,
  `key` → `tcms_write_release {set-area | move-part}`.

#### Not exposed

- **No cut on the MCP**: it costs `release:cut`, which an assistant does not hold, and it is not undone.
- **No `cut-preview` command of its own**: `release cut` with no terminal and no `--yes` prints it and
  changes nothing.

### 3.18 Issue needs and the joint cut (042 T1)

Derived from `docs/specs/2026-12-20-issues-that-ship-together-design.md` (`## API surface`) and the
operations in `docs/specs/openapi.yaml`. Stack TypeScript, `@modelcontextprotocol/sdk` 1.32.1; no tool
was added, so the count stays **52**. It **extends** §3.4 and §3.17 and inherits their envelope, error
vocabulary and paging.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms issue need KEY ON_KEY` | Say that an issue cannot work on an environment without an issue of another stack | write | `packages/cli/src/writes.ts:1927` → `PUT /issues/{key}/needs/{needsKey}` | `issue:write` | yes; no key, no `If-Match` | H |
| `tcms issue unneed KEY ON_KEY [--yes]` | Remove that need | destructive | `packages/cli/src/writes.ts:1952` → `DELETE`, same path | `issue:write` | yes | H |
| `tcms issue show KEY` (delta) | Also lists `Needs` and `Needed by`: key, title, stack, status, where each stands | read | `packages/cli/src/reads.ts:896` → `GET /issues/{key}` | `project:read` | yes | H |
| `tcms issue context KEY` (delta) | The brief also lists what the task needs | read | `packages/cli/src/reads.ts:1117` → `…/agent-context` | `project:read` | yes | leaf |
| `tcms release show STACK [VERSION]` (delta) | A cut or closed release's issues and tasks show their needs, behind ones marked | read | `packages/cli/src/reads.ts:1752` → `…/contents` | `project:contribute` | yes | leaf |
| `tcms release cut STACK --with STACK… [--accept-unmet]` | Cut several stacks' open releases at once, all or none, and be told what would go out without what it needs | destructive | `packages/cli/src/writes.ts:2511` → `…/cut-preview` per stack, `POST …/cut` | `release:cut` | no key; as §3.17 | I |
| `tcms_write_issue {need}` | As `issue need` | write | `packages/mcp/src/writes.ts:2001` | `issue:write` | yes | H |
| `tcms_write_issue {unneed}` | As `issue unneed`; asks the person first | destructive | `packages/mcp/src/writes.ts:2001` | `issue:write` | yes | H |
| `tcms_read_issue {issue}` (delta) | `needs`, `neededBy`; with `context`, the brief's `needs` too | read | `packages/mcp/src/reads.ts:710` | `project:read` | yes | H |
| `tcms_read_release {contents}` (delta) | `needs` on each issue and task | read | `packages/mcp/src/reads.ts:1589` | `project:contribute` | yes | leaf |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `KEY` / `issue` | string — an issue key | yes | `^[A-Za-z0-9]{1,10}-\d+$`, checked before any request; not a UUID | `ACME-124` | the needing issue; from `issue list` / `tcms_read_issue` |
| `ON_KEY` / `needs` | string — an issue key | yes | as above; another stack, the same project | `ACME-125` | the needed issue |
| `--with` | string — a stack name, repeatable | no | each stack once | `Backend` | from `stack list`; the positional stack is the first |
| `--accept-unmet` | boolean | to cut with unmet needs | does not answer the question; `--yes` does | | sends the printed pairs as `acknowledgedNeeds` |

With `--with`, `--hold` takes a key of any release in the cut, and `--next-version` and `--next-date`
are for the positional stack only: a `--with` stack takes its proposed version and no target date.

#### Outputs

- `issue need` prints the pair and where the needed work stands; `issue unneed` prints what was removed.
  `--json` prints the `Issue` as served, as the MCP arms answer it.
- A need read over MCP is `{key, title, stack, status, stage, version, mergeWaiting, behind}`; `stage` is
  `NOT_IN_RELEASE`, `OPEN`, `CUT` or `CLOSED`, `version` null for the first. `behind` is about the
  **needed** end, so on `neededBy` it says the issue being read is behind.
- `release cut` prints each release's preview, then `Needs something not in this cut:` with one line per
  unmet pair and why (held back; in another open release, with the `--with` that takes it; in no release,
  with `issue edit … --release in` when the work is done or merged), then the needed side's notes, which
  ask for nothing. Under `--json` these go to stderr, the unmet pairs under `--yes` too, and stdout is the
  `CutResult`.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| Unmet needs and no `--accept-unmet`, `--yes` or not | `conflict` (6), before any write | `--with` the other stack, `--hold` the needing issue, or `--accept-unmet` |
| `409 release-needs-unmet` (a need added after the preview) | `conflict` (6) | run `release cut` again; nothing was cut |
| A stack named twice; a value that is no issue key | — (2), before any write | name it once; give a key |
| `422 need-same-issue`, `need-without-stack`, `need-same-stack` | `invalid_input` (2) | `detail` says which; `issue edit KEY --stack NAME` gives a stack |
| `404` | `not_found` (5) | a key is no live issue of a project the caller can see |
| `unneed` over MCP from a host that cannot ask | refused, nothing sent | use a host with elicitation, or the CLI |

#### Flows

- **H — link.** `issue show KEY` / `tcms_read_issue {issue}` → `issue need KEY ON_KEY` /
  `tcms_write_issue {need}` → `issue show KEY`.
- **I — joint cut (CLI).** `release cut Frontend --with Backend` → read the warnings → answer → `release
  show` each. With unmet needs, run it again with what it named. §3.17's warning about a lost answer
  covers every stack of the command: look at `release list --state cut` first.

#### Not exposed

- **No cut and no `--accept-unmet` on the MCP** (§3.17).
- **`unneed` marks `tcms_write_issue` destructive**: the hint is per tool. Its other arms go on without
  asking, and the in-app assistant, which cannot be asked, can add a need and remove none.

---

### 3.19 Testing a cut release (043 T1)

Derived from `docs/specs/2026-12-20-test-and-close-a-release-design.md` (`## API surface`, "Consumers")
and the operations in `docs/specs/openapi.yaml`; no server implemented the testing operations when this
was written (plan 043 D13). Stack TypeScript, `@modelcontextprotocol/sdk` 1.32.1; no tool and no command
was added, so the count stays **52**. It **extends** §3.4, §3.13 and §3.17 and inherits their envelope,
error vocabulary and paging.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms release show STACK [VERSION]` (delta) | Each issue of a cut or closed release shows where its testing stands and what was recorded | read | `packages/cli/src/reads.ts` → `…/contents` | `project:contribute` | yes | J |
| `tcms release show … --passed-keys \| --failed-keys` | Print the keys alone, for a script or a release note | read | as above | `project:contribute` | yes | J |
| `tcms release area … --start` | Start testing an area or one of its parts | write | `packages/cli/src/writes.ts` → `PUT /releases/{id}/areas` | `project:contribute` | yes; a start happens once | J |
| `tcms issue edit KEY --must-test \| --no-must-test` | Say that a release cannot close unless this issue passes | write | `packages/cli/src/writes.ts` → `PATCH /issues/{key}` | `issue:write` | yes | K |
| `tcms issue create … --must-test` | As above, at the time it is raised | write | from the field catalogue → `POST /issues` | `issue:write` | as `issue create` | K |
| `tcms issue show KEY`, `issue context KEY` (delta) | Say that it is must-test; `context` also says why a tester failed it | read | `packages/cli/src/reads.ts` | `project:read` | yes | L |
| `tcms_read_release {contents}` (delta) | Test states, verdicts, counts and both key lists | read | `packages/mcp/src/reads.ts` | `project:contribute` | yes | J |
| `tcms_write_release {set-area}` + `started` | As `release area --start` | write | `packages/mcp/src/writes.ts` | `project:contribute` | yes | J |
| `tcms_write_issue {create, update}` + `mustTest` | As `--must-test` / `--no-must-test` | write | `packages/mcp/src/writes.ts` | `issue:write` | as before | K |
| `tcms_read_issue {issue}` (delta) | `mustTest`, `verdicts[]`; with `context`, `failedVerdict` | read | `packages/mcp/src/reads.ts` | `project:read` | yes | L |
| `tcms issue file-get`, `tcms_issue_file_read` (delta) | A verdict's file is readable by the id the verdict lists | read | `packages/client/src/core/files.ts` | `project:read` | yes | L |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `--passed-keys` | boolean | no | a cut or closed release; not with `--failed-keys` or `--json` | | |
| `--failed-keys` | boolean | no | as above | | `FAILED` and `RETEST` |
| `--start` / `started` | boolean | one of `owner`, `name`, start | `false` or absent changes nothing; a start is not undone | `true` | with no owner on the part and none given, the token's owner becomes it |
| `--must-test` / `--no-must-test` / `mustTest` | boolean | no | the two flags exclude each other | `true` | clearing it on an issue of a `CUT` release is refused to a token |

The other inputs are §3.17's and §3.4's.

#### Outputs

- `release show` of a cut or closed release adds `For testing` (the five counts) and, when any stop the
  close, `Must-test not passed`. Each issue has a `Test:` line: `to test`, `passed`, `failed`,
  `ready to re-test` or `not tested`, then the current verdict (result, screen or API, who, when, files)
  and its note on one line, cut at 200 characters. A `CLEARED` row is no verdict. Each area heading ends
  with `to do`, `in test` or `tested`. `--json` is unchanged: `ReleaseContents` as served.
- `--passed-keys` / `--failed-keys` print one line, the keys comma-separated in number order, and nothing
  else; an empty line when there are none. **After a close, the issues carried to the next release are no
  longer in the closed one**, so neither list names them; `--json` has them under `carried`.
- `tcms_read_release contents` adds `testing`, `passedKeys`, `failedKeys` (the whole release, not the
  page), on each area `testState` and `startedAt`, and on each issue `status`, `mustTest`, `testState`,
  `verdict` (or `null`; a note over 500 characters is cut and marked `noteTruncated`, the whole one is in
  `tcms_read_issue`) and `mergeWaiting`; tasks add `mustTest`. States and results are the contract's codes.
- `tcms_read_issue`'s `verdicts[]` and `failedVerdict` are `{result, checked, note, stack, version,
  recordedBy, recordedAt, attachments[]}`. Notes are text other people wrote.
- A need read over MCP adds `failed`; the CLI says `(failed testing)` beside where it stands.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| `--passed-keys` / `--failed-keys` on an open release, together, or with `--json` | — (2) | name a cut or closed version; one list per call |
| `403` `person-required` (clearing `mustTest` on a cut release's issue) | `forbidden` (4) | a signed-in person does it in the web app |
| `422 release-frozen`, `release-not-cut` (`--start`) | `invalid_input` (2) | only a cut release is tested |

#### Flows

- **J — follow testing.** `release show STACK VERSION` / `tcms_read_release {stack, version, contents}` →
  `release area … --start` / `set-area {started: true}` → test **in the web app** → `release show …
  --failed-keys` / `failedKeys`.
- **K — mark.** `issue edit KEY --must-test` / `tcms_write_issue {update, mustTest}` → `release show`
  lists it under `Must-test not passed` until it passes.
- **L — fix a failure.** `issue context KEY` / `tcms_read_issue {issue, context}` →
  `failedVerdict.attachments[].id` → `issue file-get KEY ID` / `tcms_issue_file_read`.

#### Not exposed

- **No command or tool records or clears a verdict, marks a release in production or takes that back,
  records a smoke test, or closes a release.** The server takes these from a signed-in person only; both
  helps say they are done in the web app. Verdicts for an assistant arrive with a run (the spec's F16).
- **No verdict history or smoke-test reads of their own**: an issue's `verdicts[]` and the release's
  `--json` carry them.

---

### 3.20 Area packs (044 T1)

Derived from `docs/specs/2026-12-20-area-packs-design.md` (`## API surface`, "Consumers") and the
operations in `docs/specs/openapi.yaml`; no server implemented them when this was written (plan 044
D13). Stack TypeScript, `@modelcontextprotocol/sdk` 1.32.1. It **extends** §3.17 and §3.19 and inherits
their envelope and error vocabulary. A part is bounded by the release's area limit and is not paged.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms release pack STACK [VERSION] --area A [--part n]` | Print what to check in one part of a cut or closed release | read | `packages/cli/src/reads.ts:1901` → `GET /releases/{id}/pack` | `project:contribute` | yes | M |
| `tcms release pack … --prompt` | Print the prompt that sets an assistant to work on the part, and nothing else | read | as above → `…/pack/prompt` | `project:contribute` | yes | M |
| `tcms release pack-save STACK VERSION KEY --body-file F` | Write the whole sheet entry of one issue | write | `packages/cli/src/writes.ts:2450` → `PUT /releases/{id}/issues/{key}/sheet` | `project:contribute` | yes; a held entry is refused | M |
| `tcms_read_pack {view: sheet}` | Read a part's entries, open questions and tester note | read | `packages/mcp/src/releasePack.ts:60` → `…/pack` | `project:contribute` | yes | N |
| `tcms_read_pack {view: material}` | Read what each entry is written from, and which to write | read | as above → `…/pack/material` | `project:contribute` | yes | N |
| `tcms_read_pack {view: prompt}` | Read the prompt for the part | read | as above → `…/pack/prompt` | `project:contribute` | yes | N |
| `tcms_write_pack {save}` | Write the whole sheet entry of one issue | write | `packages/mcp/src/releasePack.ts:109` → `PUT …/sheet` | `project:contribute` | yes; a held entry is refused | N |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `STACK`, `[VERSION]` | string | stack yes | a cut or closed release; `pack-save` needs the version and a cut one | `Backend 2.4` | the open release has no pack, so a version is needed in practice |
| `release` | uuid string | yes | the release's id | `c4000000-0000-4000-8000-000000000001` | from the part's prompt, or `tcms_read_release {stack, version}` → `id` |
| `--area` / `area` | string | yes | an area's name or path, its id, or `none` | `Payments` | `none` is always No area here; `release show` / `contents` name the areas |
| `--part` / `part` | integer | no | ≥ 1, default 1 | `2` | |
| `view` | enum | yes | `sheet`, `material`, `prompt` | `sheet` | |
| `KEY` / `issue` | string | yes | a key of the part | `ACME-124` | from `release pack` / `view: sheet` |
| `--body-file` / `body` | file path / string | yes | Markdown, 1–20 000 characters; `-` is stdin | `entry.md` | |
| `--question` / `questions` | `question::assumption`, repeatable / array of `{question, assume}` | tool: yes | at most 10, each side 1–500; split at the first `::` | `Which run proves it?::The latest on main.` | |
| `--evidence-only` / `evidenceOnly` | boolean | tool: yes | | `true` | |
| `materialVersion` | string | no | as served | `mv-3` | from `view: material`; the CLI sends none |

#### Outputs

- `release pack` prints the release, area and part, owner, testing state, the tester note, then each issue:
  key and title, test state, needs, the failing verdict, and the entry (drafted or held, its marks, the
  body, the open questions with their assumptions) or `Sheet: not written`. Text other people wrote is
  indented under its issue and loses its control characters; `--prompt` loses only those, which no
  prompt holds. `--json` is the response as served.
- `tcms_read_pack` answers `ReleasePack`, `PackMaterial` or `PackPrompt` as served, under the server's one
  envelope. Its result ceiling is raised (§4.6).
- `pack-save` prints the key, the number of open questions and the evidence mark; `tcms_write_pack` and
  `--json` answer the `PackIssue` as served. Neither sends `lockVersion`: a token may leave it out.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| `409 entry-held` | `conflict` (6) | leave it and go on; only a person can ask for a redraft. Not retried |
| `409 entry-changed` | `conflict` (6) | read the part again, then save |
| `422 release-not-cut`, `release-frozen`, `not-a-release-issue` | `invalid_input` (2) | name a cut release; a closed one is read only; save a key the part lists |
| the open release, an unknown area name, a bad `--question`, an empty body file | `invalid_input` (2) | as the message says; nothing was saved |
| `404` (a part the release does not have, an area with no issues in it) | `not_found` (5) | `release show` / `contents` list the areas and parts |

#### Flows

- **M — read and write by hand (CLI).** `release show STACK VERSION` → area and part → `release pack …
  --area A --part n` → key → `release pack-save STACK VERSION KEY --body-file F` → `release pack …`.
- **N — an assistant.** The part's prompt gives `release`, `area` and `part` → `tcms_read_pack {view:
  material}` → for each issue with `write: true`, `tcms_write_pack {save, materialVersion}` →
  `tcms_read_pack {view: sheet}`. On `entry-held`, the next issue.

#### Not exposed

- **No command or tool sets the tester note or a stack's test procedure, or asks for writing.** Another
  person's assistant follows the first two and the third spends the caller's account; the server takes all
  three from a signed-in person only.
- **Saving is not an arm of `tcms_write_release`**: the server's writing job is handed `tcms_read_pack`,
  `tcms_write_pack` and `tcms_open_doc_page`, and must not reach a release.

---

### 3.21 Story refinement (048 T1)

Derived from `docs/specs/2026-12-20-story-refinement-design.md` (`## API surface`, "Consumers" and "Shared
schemas"), the operations in `docs/specs/openapi.yaml` and plan 048 D17; no server implemented them when
this was written (plan 048 D13). Stack TypeScript, `@modelcontextprotocol/sdk` 1.32.1. It inherits the
envelope and error vocabulary of the rest of the surface. One round holds at most 15 criteria, 12 issues
and 10 questions, so nothing here is paged.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms issue refinement KEY` | Print what waits for review on an epic or story, and what was decided | read | `packages/cli/src/reads.ts` → `GET /issues/{key}/refinement` | `project:read` | yes | R |
| `tcms_read_refinement {view: proposal}` | Read what waits and what was decided | read | `packages/mcp/src/refinement.ts` → as above | `project:read` | yes | P |
| `tcms_read_refinement {view: material}` | Read what a proposal is written from | read | as above → `…/refinement/material` | `project:read` | yes | P |
| `tcms_write_refinement {action: propose}` | File proposed criteria, child issues and questions | write | `packages/mcp/src/refinement.ts` → `POST /issues/{key}/refinement` | `issue:write` | no: a second round | P |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `KEY` / `issue` | string | yes | an epic or story | `ACME-124` | from `tcms_read_issue` / `issue list` |
| `view` | enum | yes | `proposal`, `material` | `material` | |
| `action` | enum | yes | `propose` | `propose` | |
| `summary` | string | no | at most 1 000 characters | `Sessions end on every device.` | |
| `questions` | string[] | no | the first 10 are kept | `How long does a session last?` | |
| `criteria` | string[] | no | each at most 500 characters | `A session lasts thirty days` | criteria of the refined issue |
| `issues` | object[] | no | `typeName` and `title` required | `{typeName: Sub-task, title: Show the session list}` | |
| `issues[].ref` | string | no | | `api` | a name of this filing, for another issue's `needs` |
| `issues[].typeName` | string | yes | a name of `allowedTypes` | `Sub-task` | from `view: material` |
| `issues[].title` | string | yes | at most 500 characters | `Revoke one session from the API` | |
| `issues[].description` | string | no | Markdown, at most 4 000 characters | `One endpoint per session.` | |
| `issues[].stackName` | string | for a type that `needsStack`, with two or more stacks | a name of `stacks` | `Backend` | from `view: material` |
| `issues[].criteria` | string[] | no | at most 8 | `A revoked session answers 401` | |
| `issues[].needs` | string[] | no | a `ref` of this filing, or an existing child's key | `api` | child keys from `view: material` |

The body is the four members as given: the server resolves types and stacks by name. No
`Idempotency-Key`: the operation declares none.

#### Outputs

- `issue refinement` prints why the issue cannot be refined, if it cannot; the latest round (number, date,
  who, whether with a token, summary); each waiting item (a criterion's text; a proposed issue's type,
  title, stack, description, criteria and needs); the questions; the accepted and rejected counts and the
  rejected titles. An issue never refined prints that nothing was proposed. Other people's text loses its
  control characters. `--json` is the response as served.
- `tcms_read_refinement` answers `Refinement` or `RefinementMaterial` as served. Its result ceiling is
  raised (§4.6).
- `tcms_write_refinement` answers `RefinementOutcome`: each item with `added`, or `skipped` and why. When
  `proposalId` is null it adds `notice`, saying nothing was stored.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| an unknown `view` or `action`, a member of the wrong type, `422 not-refinable`, `issue-done`, `release-frozen`, `400` on a text over its length | `invalid_input` (2) | correct the input; a done or frozen issue takes no proposal |
| `403` | `forbidden` (4) | the message names `issue:write` |
| `404` | `not_found` (5) | check the key |
| an item `skipped` | success | `STACK_*`: use a name from `stacks`; `TYPE_NOT_ALLOWED`: use `allowedTypes`; `EXISTS`, `REJECTED_BEFORE`, `DUPLICATE`, `TOO_MANY`: leave it out |

#### Flows

- **P — an assistant.** `tcms_read_refinement {view: material}` → `allowedTypes`, `stacks`, `waiting` →
  `tcms_write_refinement {propose}`, filing again each waiting item still wanted → `tcms_read_refinement
  {view: proposal}`. A person accepts or rejects in the web app.
- **R — a person or a script (CLI).** `issue list` → key → `issue refinement KEY`.

#### Not exposed

- **No command or tool accepts, rejects or asks for a proposal.** Each is a signed-in person's, and both
  adapters hold a token.
- **No command files a proposal.** The design gives the CLI the read only.
- **Filing is not an arm of `tcms_write_issue`**: the server's refinement job is handed
  `tcms_read_refinement`, `tcms_write_refinement` and `tcms_open_doc_page`, and must not create an issue.

---

### 3.22 Runbooks and runbook runs (045 T1)

Derived from `docs/specs/2026-12-20-runbooks-and-runs-design.md` (`## API surface`, "Consumers") and the
operations in `docs/specs/openapi.yaml`; written beside the server, not after it (plan 045 D13). Stack
TypeScript, `@modelcontextprotocol/sdk` 1.32.1. It **extends** §3.20 and inherits its envelope and error
vocabulary. An area's runbook is one answer and is not paged.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms release runbook STACK [VERSION] --area A` | Print an area's notes and tests, as that stack's release runs them | read | `packages/cli/src/reads.ts` → `GET /projects/{id}/runbook` | `project:contribute` | yes | O, P |
| `tcms release runbook-save STACK VERSION --area A --notes-file F` | Save the area's whole notes | write | `packages/cli/src/writes.ts` → `PUT …/runbook/notes` | `project:contribute` | no; a stale `--replaces` is refused | P |
| `tcms release runbook-save … --test-file F [--test TEST_ID]` | Add a test, or replace one whole | write | as above → `POST …/runbook/tests`, `PUT /runbook-tests/{testId}` | `project:contribute` | update: stale `replaces` refused; add: no, a repeat adds twice | P |
| `tcms release run-start STACK VERSION --area A …` | Take the part and start a run | write | as above → `POST /releases/{id}/runbook-runs` | `project:contribute` | no; a repeat abandons the first run | O |
| `tcms release run-result STACK VERSION RUN_ID TEST_ID …` | Report one test, with its files | write | as above → `POST /projects/{id}/uploads`, `PUT …/results/{testId}` | `project:contribute` + `issue:write`, the run's starter | the text replaces; files are added again | O |
| `tcms release run-finish STACK VERSION RUN_ID --file F` | Finish: passes recorded, failures wait | write | as above → `POST …/finish` | `project:contribute`, the run's starter | no; a second finish is refused | O |
| `tcms release runs STACK VERSION --area A [--part n]` | List a part's runs | read | `packages/cli/src/reads.ts` → `GET /releases/{id}/runbook-runs` | `project:contribute` | yes | O |
| `tcms_read_runbook {view: runbook}` | Read an area's notes and tests | read | `packages/mcp/src/runbook.ts` → `GET /projects/{id}/runbook` | `project:contribute` | yes | Q |
| `tcms_read_runbook {view: runs \| run}` | Read a part's runs, or one run | read | as above → `GET …/runbook-runs`, `…/{runId}` | `project:contribute` | yes | Q |
| `tcms_write_runbook {save-notes \| save-test}` | Keep the runbook | write | as above → as `runbook-save` | `project:contribute` | as `runbook-save` | Q |
| `tcms_write_runbook_run {start \| result \| finish}` | Run a part and report it | write | as above → as `run-start`, `run-result`, `run-finish` | `project:contribute` | as the commands | Q |
| `tcms_write_runbook_run {upload-link}` | Get a one-time link for a file the server cannot read | write | as above → `POST /projects/{id}/upload-links` | `issue:write` | no; a repeat is a second link | Q |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `STACK`, `[VERSION]` | string | stack yes | `run-*` and `runbook-save` need the version; runs need a cut release | `Backend 2.4` | `runbook` without a version reads for the open release |
| `release` | uuid string | runs | the release's id | `c4000000-0000-4000-8000-000000000001` | from the part's prompt, or `tcms_read_release {stack, version}` → `id` |
| `--area` / `area` | string | yes, except `view: run`, `result`, `finish`, an update of a test | an area's name or path, its id, or `none` | `Payments` | `none` is No area |
| `--part` / `part` | integer | no | ≥ 1, default 1 | `2` | |
| `--notes-file` / `body` | file path / string | yes for notes | Markdown, ≤ 50 000; `-` is stdin | `notes.md` | |
| `--replaces` / `replaces` | uuid | when notes exist; on a test update | the revision as read | `d45…31` | from `release runbook` / `view: runbook` |
| `--test-file` | JSON path | yes for a test | `RunbookTestInput`: `title` ≤ 200, `body` ≤ 10 000, `carries` ≤ 50, `caseKeys`, `stackId`, `everyRun`, `retired`, `replaces` | `test.json` | a member it does not have is refused; MCP takes the members as arguments |
| `--test` / `testId` | uuid | on an update | the test's `id`, not `T1` | `d45…11` | from `release runbook` |
| `carries[]` | `{issueKey, checkId?, checkText?}` | — | no `checkId` carries the whole issue | `{"issueKey":"ACME-124"}` | `checkId` from `release pack` / `tcms_read_pack {view: sheet}` |
| `--build` / `build` | string | yes | 1–100 | `2.4.0+318` | |
| `--environment` / `environment` | string | yes | 1–60, a name | `staging` | never an address or a credential |
| `--assistant` / `assistant` | string | no | ≤ 100 | `Claude Code` | |
| `RUN_ID` / `runId` | uuid | yes | | `d45…01` | from `run-start` / `start` |
| `--outcome` / `outcome` | enum | yes | `PASSED`, `FAILED`, `NOT_RUN`; the CLI takes any case | `FAILED` | |
| `--checked` / `checked` | enum | with `PASSED`, `FAILED` | `SCREEN`, `API_ONLY`; refused with `NOT_RUN` | `SCREEN` | |
| `--observed` / `observed` | string | yes | 1–4 000; with `NOT_RUN`, why | `The export is empty.` | |
| `--file` / `paths` | path, repeatable | no | 100 MB each; 10 a result with `draftIds` | `csv.png` | CLI and stdio MCP only |
| `draftIds` | uuid array | no | drafts from an upload link | `["d45…21"]` | |
| `filename`, `contentType` | string | no | the name alone; a media type | `csv.png`, `image/png` | `upload-link` only |
| `--file` (finish) / `issues`, `assumptions`, `deviations`, `leftBehind` | `RunFinish` JSON / members | no | `{}` is valid | `{"issues":[{"key":"ACME-130","result":"PASS","note":"…"}]}` | a member it does not have is refused |

`release pack-save` and `tcms_write_pack` gain `--no-screen` / `noScreen`, sent only when given: left
out, the entry keeps its mark.

#### Outputs

- `release runbook` prints the notes and every test with its **id and revision** (the next commands
  take them), its marks (retired, every run, this stack's or another's, changed since your last run),
  last result, what it carries and its body, indented and without control characters.
- `release runs` is a table; `run-finish` prints each issue as recorded, waiting (with the reason in
  words) or neither. `--json` is the response as served on all of them.
- The three tools answer `Runbook`, `RunSummary[]`, `RunbookRun`, `RunbookNotes`, `RunbookTest` or
  `RunResult` as served. `upload-link` answers `{url, expiresAt, curl, next}`.
  `tcms_read_runbook`'s result ceiling is raised (§4.6).
- `release pack` also prints the no-screen mark and each check with its `checkId` and tests; `issue
  context` and `tcms_read_issue {context: true}` show a failed verdict's `runEvidence` when set.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| `403 assistant-not-allowed` | `forbidden` (4) | use the tester's own API token; no role changes this |
| `403` on `result` / `finish` | `forbidden` (4) | only the run's starter reports to it: start a run of your own |
| `409 runbook-changed` | `conflict` (6) | read the runbook, merge, save with the new revision |
| `409 run-finished` | `conflict` (6) | the run never changes: read it, or start a new one |
| `422 area-owned`, `release-not-cut`, `release-frozen` | `invalid_input` (2) | as the server's sentence says |
| a member the file or action does not have, `replaces` without a test (or a test without it), a key where an id goes, `checked` with `NOT_RUN`, an unreadable or empty file, more than ten files | `invalid_input` (2) | as the message says; **nothing was sent** |
| `paths` on the `--http` server | `invalid_input` | `upload-link`, run the `curl` line, then `result` with `draftIds` |

#### Flows

- **O — run a part (CLI).** `release runbook STACK --area A` → test ids → `release run-start STACK VERSION
  --area A --build B --environment E` → `RUN_ID` → `release run-result … RUN_ID TEST_ID …` for each test
  → `release run-finish … RUN_ID --file finish.json` → `release runs … --area A`.
- **P — keep the runbook (CLI).** `release pack … --area A` → `checkId` → `release runbook … --area A` →
  id and revision → `release runbook-save … --test-file test.json [--test TEST_ID]`.
- **Q — an assistant.** The part's prompt gives `release`, `area` and `part` → `tcms_read_runbook {view:
  runbook}` → `tcms_write_runbook_run {start}` → `result` for each test (`paths`, or `upload-link` +
  `draftIds`) → `finish` → `tcms_write_runbook` to save what it learned.

#### Not exposed

- **No command or tool confirms an assumption**, waits-list actions or an owner: a signed-in person does
  those in the web app.
- **No delete.** `retired: true` stops a test running and keeps it.
- **A run file's bytes are not read by `tcms_issue_file_read`**: it is the run's, not the issue's. The
  evidence carries its address.
- **No CLI command reads one run**; `tcms_read_runbook {view: run}` does.
- **No AI job is handed these tools**, and they are not arms of `tcms_open_run`, `tcms_write_run` or
  `tcms_record_result`, which are the test repository's runs.

---

### 3.23 Test cases mapped to issues (047 T1)

Derived from `docs/specs/2026-12-20-test-cases-by-area-design.md` (`## API surface`, "Consumers") and the
operations in `docs/specs/openapi.yaml`; no server implemented the case operations when this was written
(plan 047 D13). Stack TypeScript, `@modelcontextprotocol/sdk` 1.32. It **extends** §3.4 and §3.19 and
inherits their envelope, error vocabulary and paging. Nothing here is paged: an issue holds at most 20
waiting suggestions and 10 waiting proposals, and the material at most 200 candidates.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms issue cases KEY` (delta) | Print an issue's linked cases and what waits for review | read | `packages/cli/src/reads.ts`, `issueCases.ts` | `project:read` | yes | O |
| `tcms issue cases KEY --stack NAME --release V` | Print how each linked case did for a cut or closed release | read | as above → `GET /releases/{id}/issues/{key}/cases` | `project:contribute` | yes | O |
| `tcms_read_case_suggestions {view: waiting}` | Read an issue's linked, waiting and proposed cases | read | `packages/mcp/src/reads.ts` | `project:contribute` | yes | P |
| `tcms_read_case_suggestions {view: material}` | Read what suggestions are made from | read | as above → `…/case-suggestions/material` | `project:contribute` | yes | P |
| `tcms_read_case_suggestions {view: release}` | Read each linked case's result for a release | read | as above → `GET /releases/{id}/issues/{key}/cases` | `project:contribute` | yes | O |
| `tcms_write_case_suggestions {suggest}` | Put existing cases before a person for an issue | write | `packages/mcp/src/writes.ts` → `POST …/case-suggestions` | `issue:write` | yes; a repeat is `ALREADY_SUGGESTED` | P |
| `tcms_write_case_suggestions {propose}` | File one new case for an issue, with why | write | as above → `POST …/ai-proposals` | `case:create` | replayed by `Idempotency-Key`; a repeated title is refused | P |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `KEY` / `issue` | string | yes | an issue key | `ACME-124` | from `issue list` / `tcms_read_issue` |
| `--stack` + `--release` / `stack` + `release` | string | both or neither (tool: both with `view: release`) | a stack's name and a CUT or CLOSED version | `Backend`, `2.4` | from `release list` / `tcms_read_release` |
| `view` | enum | yes | `waiting`, `material`, `release` | `waiting` | |
| `action` | enum | yes | `suggest`, `propose` | `suggest` | |
| `suggestions` | array of `{caseKey, reason}` | `suggest` | 1–20; reason 1–500 | `[{"caseKey":"TC-42","reason":"Checks the full refund."}]` | keys from `view: material` or `tcms_search_cases` |
| `testCase` | object | `propose` | as `tcms_write_case` `propose` takes it | | |
| `reason` | string | `propose` | 1–500 | `No case covers what support may change.` | |

#### Outputs

- `issue cases` prints `Linked` (the table with each case's latest result anywhere), then `Waiting for
  review` (key, title, why) and `New cases waiting for review` (proposal id, title, why), each only when
  something is there. With a release, `Linked — results for STACK V` replaces the table: per case
  `passed`, `failed`, `blocked or skipped`, `not run` or `stale: from before the last change, not counted`,
  with the run, who and when; then what the results say and any unfinished run holding the cases.
- `issue cases --json` ~~is the linked cases as an array~~ → superseded by 047 T1: `{linked, waiting,
  proposed}` as served, plus `release` (`ReleaseIssueCases`) with a release.
- `view: waiting` answers `{issue, linked[], waiting[], proposed[]}` by case key, ids dropped except a
  proposal's. `view: release` answers `{issue, stack, release, suggestedResult, openRun, cases[]}`, `openRun`
  a run key or null, outcomes as the contract's codes. `view: material` is `CaseSuggestionMaterial` as served.
- `suggest` answers `CaseSuggestionsOutcome` as served; `propose` answers `{proposalId, status, issue, note}`.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| `--stack` without `--release` or the reverse; a key that is not an issue key | `invalid_input` (2) | give both, or neither; nothing was sent |
| `422 release-not-cut`, `not-a-release-issue` | `invalid_input` (2) | name a cut or closed release that holds the issue |
| a suggested case refused | not an error: `skipped` | leave it; `ALREADY_DECIDED` is not offered again |
| `409 already-proposed`, `too-many-proposals` | `conflict` (6) | do not refile; a person reviews what waits |

#### Flows

- **O — follow testing.** `issue cases KEY --stack NAME --release V` / `tcms_read_case_suggestions {issue,
  view: release, stack, release}`.
- **P — suggest.** `tcms_read_case_suggestions {issue, view: material}` → `tcms_search_cases` /
  `tcms_open_case` where needed → `tcms_write_case_suggestions {suggest}` → `{propose}` for a behaviour no
  case covers → `{view: waiting}` / `issue cases KEY`. A person decides in the web app.

#### Not exposed

- **No command or tool accepts, rejects or asks for suggestions.** The server takes these from a
  signed-in person only: a token may not.
- **No command suggests or proposes for an issue.** A person at a terminal links with `issue cases set`.

### 3.24 Findings (046 T1)

Derived from `docs/specs/2026-12-20-findings-design.md` (`## API surface`, "Consumers") and the operations
in `docs/specs/openapi.yaml`; written beside the server, not after it (plan 046 D12). Stack TypeScript,
`@modelcontextprotocol/sdk` 1.32.1. It **extends** §3.22 and inherits its envelope and error vocabulary.
The list is paged (`page` from 0, `size` 25 by default, 200 at most); the MCP tool and `--json` answer
`{items, page, size, total}` as served.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms release findings STACK VERSION [--status S]` | List a release's findings by number | read | `packages/cli/src/reads.ts` → `GET /projects/{id}/findings` | `project:contribute` | yes | R |
| `tcms release finding STACK VERSION N` | Read one finding and what looks like it | read | as above → `GET /releases/{id}/findings/{findingId}`, `…/similar` | `project:contribute` | yes | R |
| `tcms release finding-save STACK VERSION --run RUN_ID --report-file F` | Record a finding of a run | write | `packages/cli/src/writes.ts` → `POST /projects/{id}/uploads`, `POST /releases/{id}/findings` | `project:contribute` (+ `issue:write` for files), a tester on their own run | yes, by `Idempotency-Key` | R |
| `tcms release finding-save STACK VERSION N --report-file F` | Replace an open finding's report | write | as above → `PUT …/findings/{findingId}` | as above | stale `rowVersion` refused; files are added again | R |
| `tcms release finding-note STACK VERSION N --body TEXT [--run RUN_ID]` | Add a note | write | as above → `POST …/notes` | `project:contribute`, a tester | no; a repeat is a second note | R |
| `tcms_read_findings {view: list \| finding \| similar}` | Read a release's or an area's findings, one, or what looks like one | read | `packages/mcp/src/finding.ts` → as the reads | `project:contribute` | yes | S |
| `tcms_write_finding {create \| update \| note}` | Record, complete and annotate | write | as above → as the writes | as the commands | as the commands | S |
| `tcms_write_finding {upload-link}` | Get a one-time link for a file the server cannot read | write | as above → `POST /projects/{id}/upload-links` | `issue:write` | no; a repeat is a second link | S |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `STACK`, `VERSION` | string | yes | a cut or closed release | `Backend 2.4` | |
| `release` | uuid string | all but an area's list | the release's id | `c4000000-0000-4000-8000-000000000001` | from the part's prompt, or `tcms_read_release {stack, version}` → `id` |
| `N` / `findingId` | integer / uuid | to name a finding | the number in the release / the id | `3` / `f46…01` | from `release findings` / `view: list` or `create` |
| `--status` / `status` | enum | no | `OPEN`, `LOGGED`, `CLOSED`; the CLI takes any case | `CLOSED` | `OPEN` is to verify |
| `areaId` | uuid | list, without `release` | an area's id | `a40…02` | from a finding's `areaId`; MCP only |
| `--page`, `--size` / `page`, `size` | integer | no | from 0; 1–200, default 25 | `1` | |
| `--run` / `runId` | uuid | to record; optional on a note | a runbook run of the release | `d46…01` | from `run-start` / `tcms_write_runbook_run {start}` |
| `--report-file` / members | JSON path / arguments | yes | `FindingReport`: `title` ≤ 200, `kind` `BUG` \| `QUESTION`, `severity` `CRITICAL` \| `HIGH` \| `MEDIUM` \| `LOW`, `steps`, `actual` ≤ 10 000, `expected` ≤ 4 000, `decidedBy` ≤ 2 000, `environment` ≤ 60, `build` ≤ 100, `account`, `noFileReason` ≤ 500, `foundInKey`, `testId`, `stillFails`, `stackId`, `sameAsKey`, `draftIds` | `{"title":"Total is wrong","kind":"BUG"}` | `title` and `kind` required; a member it does not have is refused |
| `rowVersion` (in the file on the CLI) | integer | on a replacement | ≥ 1, as read | `37` | from `release finding` / `view: finding` |
| `--file` / `paths` | path, repeatable | no | 100 MB each; 20 a finding with `draftIds` | `api.log` | CLI and stdio MCP only |
| `--body` / `body` | string | for a note | 1–10 000 | `Seen again.` | |
| `--idempotency-key` | string | no | ≤ 200; with `--run` only | `ci-482` | MCP derives it from the call |
| `filename`, `contentType` | string | no | the name alone; a media type | `screen.png`, `image/png` | `upload-link` only |

#### Outputs

- `release findings` is a table: number, kind, state, severity, found in, what is missing, title.
  `release finding` prints the report, its files, notes, decisions, the **row version** and the similar
  issues and findings; each long text is indented and loses its control characters.
- A save prints the finding's **number**, what is still missing, its files and row version.
- `--json` is the response as served; `release finding` answers `{finding, similar}`.
- The tools answer `FindingSummaryPage`, `Finding`, `SimilarToFinding` or `FindingNote` as served.
  `upload-link` answers `{url, expiresAt, curl, next}`.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| `403 assistant-not-allowed` | `forbidden` (4) | use the tester's own API token; no role changes this |
| `403` on a record or a replacement | `forbidden` (4) | a token works only on a run its own person started; add a note instead |
| `403 person-required` | `forbidden` (4) | changing `kind` is a signed-in person's: do it in the web app |
| `409 finding-changed` | `conflict` (6) | read the finding, merge, save with the new `rowVersion` |
| `409 not-your-draft` | `conflict` (6) | a draft is claimed once: read the finding before sending the file again |
| `422 release-not-cut`, `release-frozen`, `finding-not-open`, `not-a-release-issue`, `not-a-run-result` | `invalid_input` (2) | as the server's sentence says; a note still goes on a finding that is not open |
| a member a report does not have, no `title`, `kind` or `rowVersion`, an id that is not one, an unreadable or empty file, more than twenty files, no such number | `invalid_input` (2) | as the message says; **nothing was sent** |
| `paths` on the `--http` server | `invalid_input` | `upload-link`, run the `curl` line, then `create` or `update` with `draftIds` |

#### Flows

- **R — record from a terminal.** `release findings STACK VERSION` (is it listed already?) → yes:
  `release finding-note … N --body …`; no: `release finding-save STACK VERSION --run RUN_ID --report-file
  report.json --file shot.png` → `N` → `release finding … N` → `rowVersion` → `release finding-save … N
  --report-file report.json` to complete it.
- **S — an assistant.** `tcms_read_findings {view: list, release}` (and `{view: list, areaId, status:
  CLOSED}` for what was ruled not a bug) → `tcms_write_finding {create, runId}` as soon as it is seen →
  `id` → `tcms_read_findings {view: finding}` → `missing`, `rowVersion` → `{update}` → `{note}` for a
  repeat.

#### Not exposed

- **No log, close, reopen or assign** command or arm: verifying and deciding are a signed-in person's.
- **No file is removed or downloaded** (`removeFindingFile`, `getFindingFile`): a finding's files are
  read on screen.
- **No command lists an area's findings across releases**; `tcms_read_findings {view: list, areaId}` does.
- **No AI job is handed these tools.**

### 3.25 Home (049 T1)

Derived from `docs/specs/2026-12-20-what-happened-design.md` (`## API surface`, "Consumers") and the
operations in `docs/specs/openapi.yaml`; bound to the contract, not to the server (plan 049 D14). Stack
TypeScript, `@modelcontextprotocol/sdk` 1.32.1. It inherits §3.24's envelope and error vocabulary.

| Capability | Intent | Kind | Source | Auth | Idempotent | Flow |
|---|---|---|---|---|---|---|
| `tcms home [--project KEY] [--since 1d\|7d\|30d]` | Print what waits on you, then what was done | read | `packages/cli/src/reads.ts` → `GET /home/needs-you`, `…/activity` | any signed-in token; a project needs `project:read` | yes | T |
| `tcms_read_home {view: needs_you \| activity \| ai_share}` | Read what waits, what is in progress and done, or the share of changes AI made | read | `packages/mcp/src/home.ts` → as above and `GET /home/ai-share` | as above; listed to every session | yes | U |
| `tcms_write_digest` | Replace the digest everybody on the project reads | write | as above → `PUT /projects/{id}/digest` | `project:contribute` **and** an in-app assistant's or server agent's token | yes; one is kept | U |

#### Inputs

| Name | Type | Required | Constraints | Example | Notes |
|---|---|---|---|---|---|
| `view` | enum | yes | `needs_you`, `activity`, `ai_share` | `activity` | MCP only |
| `--project` / `project` | string | no | a project key or id the token can see | `ACME` | CLI: absent reads every visible project. MCP: absent reads the session's project, or every visible one when the session has none |
| `--since` / `since` | enum | no | `1d`, `7d`, `30d`; the server's default is `7d` | `7d` | the done period: `view: activity` only, and refused on another view |
| `page`, `size` | integer | no | from 0; 1–200, default 25 | `1` | MCP only; cuts `items` of `needs_you`, `issues` and `done` of `activity` |
| `body` | string | yes | 1–2000 characters, trimmed by the server; plain text | `OLB-5 was finished by Nora.` | |
| `periodFrom`, `periodTo` | ISO 8601 UTC | yes | from before to; `periodTo` not after now | `2026-12-22T00:00:00Z` | a digest job's input gives both |

The write takes no project: it writes to the session's, as every other write does (§4.1).

#### Outputs

- `tcms home` prints two tables of what waits, yours and then open to anyone (since, project, what, key,
  title), then what was done (when, project, what, who, key, title). It says when the server held rows
  back. Titles and names lose their control characters. The digests and the AI share are not printed.
- `--json` is `{needsYou, activity}`, each as served.
- `view: needs_you` answers `{items, page, size, total, hasMore, truncated}`. `total` is the server's, which
  can exceed the 200 it serves; `hasMore` only promises rows a next page holds.
- `view: activity` answers `HomeActivity` with `issues` and `done` each in that envelope, in place of
  `issuesTotal` and `doneTotal`; `view: ai_share` answers `AiShare` as served.
- `tcms_write_digest` answers `Digest`.

#### Errors, and what to do next

| When | Code (CLI exit) | Do next |
|---|---|---|
| a `--project` or `project` the token cannot see | `invalid_input` | use one of the keys the message lists |
| `404` on a read | `not_found` (5) | the project is archived or not readable: leave `project` out |
| `--since` or `since` that is not a period, `since` on another view, an argument a tool does not have | `invalid_input` (2) | as the message says; **nothing was read or written** |
| `403 ai-credential-required` | `forbidden` | only the in-app assistant or the server agent writes a digest; a person presses **Summarise** on Home. No role changes this |
| `400` on the digest | `invalid_input` | fix the field named under `fields` |
| `tcms_write_digest` from a session with no project | `invalid_input` | use a token bound to one project, or set `TCMS_PROJECT` |

#### Flows

- **T — from a terminal.** `tcms home` → a key under "Waiting on you" → `tcms issue show KEY`.
- **U — the digest job.** `tcms_read_home {view: activity, since: 7d}` → keep the `done.items` whose `at` is
  inside the job's period (page while `done.hasMore`) → `tcms_write_digest {body, periodFrom, periodTo}`.

#### Not exposed

- **No tool or command asks for a digest** (`requestDigest`) and none changes the daily switch: each is a
  signed-in person's.
- **No command writes a digest or prints the AI share**: the first takes an AI credential, which a person at
  a terminal does not hold; the second is read on Home.

#### Decisions

- **`tcms_read_home` has no gate.** The server answers any signed-in caller and filters by project, and a
  session bound to no project holds no project key: a `project:read` gate would hide Home from the session
  it serves best (§2 is about write paths).
- **A bound session reads its own project by default**, so a digest cannot take in another project's work
  because an argument was left out.

---

## 4. Cross-cutting rules — all of them in the command core

### 4.1 No `projectId`, no `companyId`, in any schema

The token is bound to one company and one project. §6w.3 required that context come from the token
and *"never from a tool argument"*; making the parameter **not exist in any tool schema** is the
enforceable spelling of that, and it is what §6w.3 itself already specified. The CLI takes
`--project` only because a person may hold a token for several; the core resolves it before the
client call, and the MCP adapter never offers it.

### 4.2 `Idempotency-Key` on every create arm — and the two the contract is missing

Verified against `openapi.yaml`: carried by cases, case clone, plans, plan clone, runs, run clone,
ingestions (required there), ~~work-items~~ **issues** (011 T5 — `POST /issues` inherited the
parameter when `POST /work-items` was removed), projects, users. **Absent from `POST …/suites` and
`POST …/doc-pages`** — the WIP plan's §6.1 audit, confirmed. **`POST /issues/{key}/comments` is
absent too**, which is why that arm is declared a `state` rather than a `create` on both surfaces.

Both are inside this surface, so **the contract addition is a prerequisite of tools 9 and 11**, not
a task to remember before the write phase. Conditions and shared steps stay without one, on their
own recorded reasons, and are outside the grant anyway.

The MCP adapter derives the key from the tool-call id; the CLI generates one per invocation and
accepts `--idempotency-key` for a scripted retry.

### 4.3 `If-Match` with `lockVersion` on every edit arm

The contract is explicit that *"omitting it is last-write-wins"*. A command that does not thread the
version silently clobbers a human's concurrent edit with no error, which is the single worst thing
this surface can do.

The rule has a structural consequence: **an edit arm may only exist where the paired read returns
`lockVersion`.** Verified present on `Suite`, `TestCase`, `Condition`, `TestPlan`, `DocPage` and the
execution detail. Where a write's contract records *"no `lockVersion` field"* — the run/plan status
transitions, whose precondition is the state rather than the version — the arm sends none, and its
tool description says so rather than leaving a model to guess.

### 4.4 Display keys in both directions

Every id parameter accepts either the display key (`TC-42`, `SU-7`) or a UUID; every response names
keys. `GET …/cases?q=` already short-circuits a key-shaped `q` to an exact lookup (§6q), so the read
path costs nothing. This is the WIP plan's *"UUIDs resolved to display keys"* requirement, and it is
also what makes a tool result readable at all — keys are company-sequential (§6t), so they are what
a human and an agent both name the row by.

### 4.5 Refusal copy — §6.2's table, unchanged

| Situation | What may be said |
|---|---|
| Past the read gate, write refused (403) | name the missing permission and the **lowest built-in role that holds it** |
| Not past the read gate (404), or an empty permission answer | **nothing about roles** — "no such project, or you cannot see it" |
| A switched-off module (403 `module-off`, 050) | the server's sentence, and no permission (§3.15) |

§6t's 404-not-403 rule is what this protects: `GET /me/permissions` answers the empty set
identically for an unreachable project and a non-existent one *"so this endpoint cannot be used to
probe for projects in other companies"*. Getting the table backwards turns the MCP server into the
enumeration oracle §6t exists to prevent — so this belongs in the core, computed in one place, and
never composed at a call site.

### 4.6 Output budgets

Default page size **25** on every list tool. **Four of the six lists have no pagination on the wire
at all** (§140) — suites, plans, runs and doc pages answer a plain array of the project's rows, as
`core/resolve.ts` records from the other side — so the page size there is a **client-side window
over a response that already arrived whole**. It bounds the tokens the model sees, which is what
this budget is for, and it buys the server nothing; the result says `truncated` rather than `more`,
because implying a next page the endpoint does not have would be worse than saying so.
`_meta["anthropic/maxResultSizeChars"]` is raised above
the default on ~~exactly two tools — `tcms_open_doc_page` and `tcms_open_case` — because both return
one authored document~~ → a few tools — `tcms_open_doc_page`, `tcms_open_case`, `tcms_shape`,
`tcms_process`, `tcms_write_sorting`, `tcms_read_pack` (plan 044: a part's material, which the
contract does not page), `tcms_read_refinement` (plan 048: an issue's material, the same),
`tcms_read_runbook` (plan 045: a whole runbook, where a cut answer loses tests) and
`tcms_read_case_suggestions` (plan 047: up to 200 candidate cases) — because each returns grounding
whose truncation would be silently misleading ~~grounding~~. Every other tool
paginates instead of raising its ceiling.

### 4.7 Audit

Every call is already audited by the endpoint it wraps; **the surface adds no audit code.** §6w.3's
*"`via = MCP`"* is not implementable as written (§0.6) and is not implemented: the carriers are
`actor_token_id` — real since §132, and previously empty for two milestones — plus the `user_agent`
the MCP server and CLI each set to a stable identifier. The tool name is **not** recorded, because
`action` already carries the operation and a tool name is a client-side alias for it.

§6w.3's requirement itself is met and is worth restating in its own words: *"An agent did it" is
never an acceptable audit line; "Ana's agent, holding Ana's grants, did it" is.* `actor_user_id` +
`actor_token_id` is that line.

---

## 5. The one blocked arm

**`tcms_write_case`'s create arm does not ship until phase 6's `ai_proposal` does.**

§1.3 of the WIP plan is `[SETTLED]`: *edits direct, creates as proposals*. Shipping a direct create
first would ship precisely what the review surface exists to prevent, and it would then have to be
taken away from a working tool — the worst version of this, because an agent's prompt history would
carry the old affordance.

The edit arm ships in phase 7 as normal. Until phase 6, `tcms_write_case` lists with a create arm
that is **absent from the schema**, not present-and-refusing.

This also settles the shape of §8 question 2 (*where the "new vs edit" line falls*) at the tool
layer, though not the question itself: the arm boundary **is** the line, so the candidate rule
already written there — *anything naming an existing case id and threading `If-Match` is an edit;
anything that would allocate a display key is a create* — falls out of §4.3 and §4.4 rather than
needing a separate decision. A bulk generation therefore decomposes per item.

---

## 6. The CLI surface

`tcms <noun> <verb>`, one command per operation the `Agent` role can reach — approximately ~~45~~ ~~53~~ 61,
against the MCP surface's ~~21~~ ~~28~~ ~~30~~ ~~34~~ ~~37~~ 45. **The registry holds ~~43~~ ~~53~~ ~~55~~ ~~58~~ ~~64~~ ~~68~~ ~~94~~ ~~100~~ ~~103~~ ~~105~~ ~~112~~ ~~113~~ ~~119~~ ~~123~~ 124** (counted 2026-12-23; plan 049 T1 added `home`, §3.25; plan 046 T1 added `release findings`, `finding`, `finding-save` and `finding-note`, §3.24; plan 045 T1 added `release runbook`, `runbook-save`, `run-start`, `run-result`, `run-finish` and `runs`, §3.22; plan 048 T1 added `issue refinement`, §3.21; plan 044 T1 added `release pack` and `release pack-save`, §3.20; plan 037 T1 added `issue block` and `issue unblock`) (`COMMANDS`, plan 036 T1 added seven — `stack list` and five stack writes and `issue edit` — and removed four: `release create`, `publish`, `delete` and `issue release`; six of them 035's (§3.13), the rest measured
022 T3b, eight of them 012's board verbs, ten 013's release verbs, two 014's import reads, three
015's issue verbs, six 016's time verbs, four 017's staffing verbs and three this slice's — `doc
adopt`, `process` and `spec import`),
and the two numbers have
never met: the count above is what the
`Agent` grant *reaches*, the registry is what has been *spelled*, and §6's own struck-through
paragraph names the families — `report` and `triage` — that are still reachable and unoffered. It is wide on purpose (§1): `--help` is paged and nobody loads all of
it.

- ~~**Nouns match the MCP tool families exactly** — `case`, `suite`, `plan`, `run`, `doc`, `review`,
  `work-item`, `report`, `triage`~~ → **superseded 2026-08-26.** Three of those nouns —
  `work-item`, `report` and `triage` — have **no CLI command at all**, and never did. What is true
  is the weaker claim, which is still the useful one: **where both surfaces offer a capability they
  spell it the same way**, so a person who has read one can predict the other for everything it
  covers. Which actions each surface offers is declared per action in the shape catalogue
  (`ActionSpec.cli` / `.mcp`) and printed by `tcms format`, so the asymmetry is a checked fact
  rather than a sentence here — see §253.
  - ~~Three of those nouns~~ → **two, since 011 T5.** `work-item` is gone as a noun and `issue` is
    the one that replaced it, and the CLI **delivers** it: `tcms issue list`, `issue show`,
    `issue create`, `issue move`, `issue comment`. `report` and `triage` are the two that remain
    undelivered, and the comment in `cli/src/reads.ts` that recorded the asymmetry now names those
    two rather than going on claiming a gap that has closed.


**The three commands 022 T3b adds, and the four flags that do not need one** (§3.0b carries the
arms and the reasons):

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms process [NAME]` | read, **offline** | none | nothing — it reads no instance, like `tcms format` |
| `tcms doc adopt DOC-1 --plan TP-3 \| --none` | `state` | `project:contribute` | `PUT`/`DELETE …/plans/{planId}/document` |
| `tcms spec import BUNDLE.json` | `create` | `project:contribute` (+ `case:create`, `project:contribute` as it runs) | `POST …/doc-pages`, `POST …/ai-proposals`, `POST …/plans`, `PUT …/plans/{planId}/document` |

And on commands that already existed: `doc create --from SPEC.md`, `doc edit --from SPEC.md
[--drop-linked]`, `doc show --markdown`, `case propose --verifies DOC-7:BLOCK` (repeatable), and
`plan create` / `plan edit` gaining `--scope-text`, `--out-of-scope-text` and `--tag`.

Six things there are decisions rather than spellings:

- **`--from` takes a PATH; the MCP argument takes the TEXT.** That asymmetry is the medium, not an
  inconsistency: a tool call carries a whole document in a JSON string and an argv word cannot, so
  the shell's own way of naming a document is the file it is in. `-` reads stdin, on `--file`'s rule.
- **`doc show --markdown` prints the text and nothing else.** `tcms doc show DOC-1 --markdown >
  spec.md` is the whole point of it, so a heading row above the document would be a heading row in
  the file. `--json` still answers the resource, with `markdown` in place of `blocks`.
- **`--verifies` is `PAGE:BLOCK`, one per flag, and spells no relationship.** Argv has no object;
  colon-separated because neither a display key nor a UUID contains one. The CLI files `VERIFIES`,
  which is the only value that is coverage — the other two are a judgement somebody makes on a
  screen, and the MCP argument is where they are spellable.
- **Three of the plan's six new fields have no flag and never will.** `entryCriteria`,
  `exitCriteria` and `sections` are object arrays, so they travel in `--file` exactly as a page's
  blocks do. `tcms format plan` prints which is which, from the same catalogue the command reads.
- **`spec import` is the CLI's alone**, and design §6 is the standing reason: it spans `doc:edit`,
  `case:create`, `plan:create` and `doc:edit` again, and a *tool* whose 403 could come from any of
  four is one no caller can predict. A person at a terminal reads which step's refusal it was, off
  the ledger the command prints to stderr before it exits. On MCP the same work is three processes
  with a check between each, which is the point of having them written down. It is the same
  argument §3.3 makes for excluding `POST …/cases/bulk`.
- **Every `spec import` create carries an `Idempotency-Key` derived from the bundle's content and
  the item's index**, so a run that died at case seven, re-run unchanged, replays the page and the
  first six rather than making a second page and six more proposals. Change the bundle and the keys
  change with it, which is correct: it is a different intent.

**The five issue commands**, and how each is spelled (§3.4 carries the typed inputs and the reasons):

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms issue list [--level L] [--epic K] [--parent K] [--unparented] [--blocked] [--sort F]` | read | `project:read` | `GET /issues` (`--blocked` sends `blocked=true`; plan 037 T1) |
| `tcms issue show ACME-124` | read | `project:read` | `GET /issues/{key}` + comments + doc-links |
| `tcms issue create --type Story --title T [...]` | `create` | `issue:write` | `POST /issues` |
| `tcms issue edit ACME-124 [--area N] [--audience N] [--summary T] [--stack] [--release]` | `edit` | `issue:write` | `PATCH /issues/{key}` (§3.14, §3.16) |
| `tcms issue move ACME-124 --status "In Review"` | `state` | `issue:write` | `POST …/transitions` |
| `tcms issue comment ACME-124 --body TEXT` | `state` | `issue:write` | `POST …/comments` |
| `tcms issue block ACME-124 --reason TEXT` | `state` | `issue:write` | `POST /issues/{key}/block` (plan 037 T1) |
| `tcms issue unblock ACME-124` | `state` | `issue:write` | `POST /issues/{key}/unblock` — reads the issue first only to say *Unchanged* when nothing was blocked |

`--type` and `--status` take **names**, not UUIDs, for §3.4's reason — and at a terminal the reason is
sharper still, because nobody has a `issue_status` UUID to paste. `issue create`'s option list is
rendered from the catalogue by `optionSpecFor`, so a field added there cannot be missing a flag here;
`format.test.ts` is what asserts it. ~~There is **no `tcms issue edit`**~~ → superseded: it exists (§3.14, §3.16). The three issue writes here were
the ones a person or a CI step actually reaches for, and the field-by-field update stays on the MCP
side, where it is composed from a read the model has already made.

**The three issue commands 015 T4 adds**, so the noun now carries eight of the CLI's commands:

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms issue queue [--page N] [--size N]` | read | `project:read` | `GET /issues` with **both** queue terms |
| `tcms issue context ACME-124` | read | `project:read` | `GET /issues/{key}/agent-context` |
| `tcms issue attach-pr ACME-124 --pr-url URL` | `edit` | `issue:write` | `PATCH /issues/{key}` |

Three things there are decisions rather than spellings:

- **`issue queue` takes no `--assignee`.** The owner comes from `/me`, for §3.4's reason: a flag
  there would let a token read somebody else's queue.
- **An empty queue prints a sentence, not `0 of 0`.** It is the ordinary answer on a project that
  has flagged nothing, and a bare zero reads as a failed request.
- **`--pr-url`, not `--url`, and this one was found rather than chosen.** `--url` is a GLOBAL flag
  naming the instance, so `attach-pr --url https://github.com/…/pull/482` parses as a command
  pointed at GitHub and writes to `PATCH /northwind/…/pull/482/api/v1/issues/…`. It fails loudly
  rather than silently, and it is still a flag nobody could use; the contract-exchange check named
  it. `issue create` gains `--agent-eligible` for free, rendered from the catalogue by
  `optionSpecFor` — the flag exists because the field does, which is what that renderer is for.

**The ninth issue command** (021 T1 contract, 021 T4 implementation), and it is the first CLI read
that is not scoped to one project:

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms issue search "guest checkout" [--limit N]` | read | `project:read` | `GET /issues/search` |

- **`tcms issue search`, not `tcms issues search`.** The plan spelled it plural; every noun on this
  surface is singular (`issue list`, `case`, `release`) and `findCommand` matches the noun literally,
  so the plural would be a tenth noun holding one verb. The row is the plan's, the spelling is §6's.
- **Company-scoped, and bounded by the caller's own project grants**, `/cases/search`'s rule exactly:
  two colleagues searching one word legitimately get different results, and a project you hold no
  grant on contributes no hit.
- **Not built in 021 T1.** The endpoint answers a real 404 until 021 T4; the row is here because the
  contract is, and a command written against a 404 is one whose gate proves only that it compiles.

**The eight board commands** (012 T5; §3.5 carries the typed inputs and the reasons). `board` is the
third noun the CLI gains, and unlike `work-item` it arrives delivered rather than promised:

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms board list` | read | `project:read` | `GET /projects/{projectId}/boards` |
| `tcms board show "Team board"` | read | `project:read` | `GET /boards/{boardId}` + `…/cards` |
| `tcms board move ACME-124 --column "In test" [--board "QA board"] [--stack NAME]` | `state` | `issue:write` | `POST /boards/{boardId}/cards/{key}/move` — `--stack` is sent as `stackId`, only for the done column (plan 037 T1; a move that ends done in no release prints the sentence on stderr and exits 0) |
| `tcms backlog [--label L] [--assignee A] [--epic K] [--level L] [--unparented]` | read | `project:read` | `GET /projects/{projectId}/backlog` |
| `tcms rank ACME-124 --after ACME-99` · `--before ACME-98` | `state` | `project:contribute` | `PUT /issues/{key}/rank` |
| `tcms label list` | read | `project:read` | `GET /projects/{projectId}/labels` |
| `tcms label add --name Flaky --color label-3` | `create` | `project:settings` | `POST /projects/{projectId}/labels` |
| `tcms label set ACME-124 --labels Flaky,Regression` | `state` | `issue:write` | `PUT /issues/{key}/labels` |

Three things about that table are decisions rather than spellings:

- **`--column`, `--label` and `--labels` take NAMES**, for §3.4's reason and more sharply here:
  nobody has a `board_column` UUID to paste. An unknown one is refused by listing what the board has.
- **`--after` and `--before` are mutually exclusive and one is required.** The endpoint answers 400
  for both-or-neither; the CLI refuses it before the call, because a terminal round-trip to learn
  that is a round-trip a `--help` line could have saved.
- **`label set` replaces the whole set.** `--labels` is what the issue should carry afterwards, and
  omitting one removes it. There is no `label unset`: an add/remove pair over a multi-select lets a
  stale client remove a label somebody else just added, which is the same argument the endpoint makes.
- **There is no `tcms board create`/`edit`/`delete`.** Defining columns is a screen with a
  status-claim rule (§3.5); the CLI reads the boards a project has and moves cards on them.
- **`--board NAME` is an eighth flag, not a ninth command** (012 T5). `board show` names its board
  as a positional and `board move` does not, because ~~the move's board is almost always the only one
  the project has~~ → superseded (021 D-i): **three boards are seeded** — PM, Dev and QA — so
  "almost always the only one" became "never the only one" and the moveless spelling above would
  refuse on every project.
- **`board move` resolves the board from `--column` when `--board` is absent** (021 D-i). A move is
  a status change, the column names the status, and a status is claimed by at most one column per
  board (021 R7) — so a column name found on exactly **one** board *names* that board. Found on
  several (`Ready to develop` is on PM and Dev, `Blocked` on all three) it is a usage error naming
  every one of them; found on none, the refusal is the board list, which is the caller's next
  question anyway. Silently taking the first would move the card correctly and describe it wrongly,
  which is the failure that reads as success. `boardOf` is the one place the CLI answers this and
  `boardIn` the MCP's — the MCP arm takes the board name only, because a model composing
  `move-card` has already read the board.
- **A WIP breach prints and the command still exits 0.** `board move` writes the breach to *stderr*
  and returns `ok`: the card is where it was asked to go, and a non-zero exit would make a limit
  something a CI step fails on — story B3's "a limit people route around" in its automation
  spelling. `tcms rank` does the same with a `rebalanced` answer, which is a success carrying an
  instruction to read the list again, not an error.
~~**The ten release commands** (013 T4; §3.6 carries the typed inputs and the reasons). `release` is
the fourth noun the CLI gains, and `roadmap` is a bare verb for `backlog`'s reason — it is the one
view of the project rather than one of several things a noun has:~~ → **plan 036 T1 replaced six of the ten**; §3.14 lists the commands now. The table is kept as the record:

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms release list` | read | `project:contribute` | `GET /projects/{projectId}/releases` |
| `tcms release show 2.4` | read | `project:contribute` | `GET /releases/{releaseId}/readiness` |
| `tcms roadmap` | read | `project:contribute` | `GET /projects/{projectId}/roadmap` |
| `tcms issue cases ACME-118 [--stack NAME --release V]` | read | `project:read`; `project:contribute` with a release | `GET /issues/{key}/test-cases` ~~only~~, `…/case-suggestions`, `GET …/ai-proposals?issueKey`; `GET /releases/{id}/issues/{key}/cases` (047 T1, §3.21) |
| `tcms release create --version 2.6 [--date D] [--description T]` | `create` | `project:contribute` | `POST /projects/{projectId}/releases` |
| `tcms release edit 2.6 [--version] [--date] [--description]` | `edit` | `project:contribute` | `PATCH /releases/{releaseId}` |
| `tcms release publish 2.4` | `state` | `release:cut` | `POST /releases/{releaseId}/publish` |
| `tcms release delete 2.6` | `delete` | `project:contribute` | `DELETE /releases/{releaseId}` |
| `tcms issue release ACME-118 --release 2.4 \| --none` | `edit` | `issue:write` | `PATCH /issues/{key}` |
| `tcms issue cases set ACME-118 --case TC-311` | `state` | `issue:write` | `PUT /issues/{key}/test-cases` |

**Ten, and plan 013 T4's own deliverable line said eight.** The pipe-list there names the six
`release` verbs, `roadmap` and `issue cases`; its Step 2 then spells `issue release` and
`issue cases set` as well, and both are the CLI's only writer for their field — there is no
`tcms issue edit` (above), so without the first a person at a terminal can create a release and
never put anything in it. The count in the plan is the summary being loose, not a scope decision,
and it is corrected there.

Five things about that table are decisions rather than spellings:

- **The version is the handle, never the id.** `release.id` is a UUID and every one of these is
  typed `tcms release publish 2.4`, so the version is resolved against the project's own list and an
  unknown one is refused by printing what the project has — `boardOf`'s and `labelIds`' rule, with a
  sharper reason: a version is *text a person typed*, so a typo is the expected input.
- **`release list` prints `no run yet` and never `0/0`.** `ReadinessSummary.casesPassed` and
  `casesFailed` are **null and not zero** when `hasRun` is false, and a `?? 0` anywhere between the
  wire and the cell turns *nothing has been tested* into *nothing failed*. The badge column is the
  **verdict's** vocabulary and not the status's (013 D-e), except for `RELEASED`, which is the one
  state a person set.
- **`release delete` declares a `delete` kind**, so it asks first and refuses outright with no
  terminal to ask at. See §3.6 — the plan spelled it `state`, which passes every header assertion in
  the tree and silently removes the prompt.
- **`issue release` takes `--none` rather than `--release ''`.** The empty-string clearing form the
  nullable text flags use is right for free text and wrong for a resolved reference, where `''`
  would have to be looked up before it could be recognised as a clear. Exactly one of the two flags
  is required, refused locally, for `rank`'s reason.
- **`issue cases set` replaces the whole set**, matching the endpoint, and takes case **keys**
  (§4.4). It is the surface's only three-word command name, which is why `findCommand` and
  `guideCopies.test.ts` both try three words before two — shortest-first would read
  `issue cases set ACME-118` as the *read* command with `set` as the issue key.

**The two import commands** (014 T6; §3.7 carries the operation table and the reason MCP gets
none of them). `import` is the fifth noun the CLI gains, and it is the first that arrives **read-only
by design** rather than because its writes have not been reached yet:

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms import list` | read | `project:contribute` | `GET /imports?projectId=…` |
| `tcms import show <importRunId>` | read | `project:contribute` | `GET /imports/{importRunId}` |

**There is no `tcms import run` and no `tcms import preview`, and the absence is a decision that is
recorded here so it is not read as an unfinished slice** (plan 014 D-l). Two reasons, and neither is
effort:

- **The credential.** `POST /imports` and `POST /imports/preview` carry a Jira API token in the
  body. At a terminal that token arrives as an argument or an environment variable, which is shell
  history and a CI log — and 014 D-a's whole point is that this credential has the shortest possible
  life: it is held for one operation and written nowhere, not on `import_run`, not encrypted, not
  anywhere. A CLI flag would defeat that in the one place the rest of the design cannot reach.
- **The confirmation.** The mapping step is a confirmation a person makes **having read a preview**.
  A flag file passed to a command is that confirmation with the reading removed, which is precisely
  the property D32 exists to create. `import-mapping.html`'s disabled Confirm and the endpoint's
  `400` on an unmapped status are the same argument from the other two sides.

Three things about the two that *are* here are decisions rather than spellings:

- **`import list` takes no `--project`.** The endpoint's `projectId` is a query parameter rather
  than a path segment, which makes this the easiest place on the surface to slip: no CLI command
  takes a project id (§4.1), so it is resolved from the context like every other project-scoped
  read and `--project` remains the one context flag.
- **`import show`'s dropped-field table is not truncated**, alone on this surface. §4.6's budget
  windows every other list, and the exception is the point of the module: the dropped list is the
  artifact the whole feature exists to produce, and a report that elides the thing it records
  answers *that field did not survive* and *it is not on screen* in the same words. The budget
  applies instead to the **status mapping**, a listing of what did arrive, which is capped and
  carries a *"n more"* line.
- **A run is named by its id, not by anything friendlier.** `release show 2.4` takes text a person
  typed; a run has no such handle, so `import list` prints the ids beside the dates that tell them
  apart.

**The six time commands** (016 T1; §3.8 carries the tool split and the reasons). `time` is the sixth
noun the CLI gains, and it is the first whose reads are split by **who is reading** rather than by
what is read:

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms time list [--on D] [--history]` | read | `time:log` | `GET /timesheets/periods/current`, `GET /timesheets/periods` |
| `tcms time queue [--on D]` | read | `time:approve` | `GET /timesheets/approvals` |
| `tcms time rollup ACME-118 [--epic]` | read | `project:read` | `GET /time/rollup/issues\|epics/{key}` |
| `tcms time log --hours 2 [--issue K \| --against C] [--on D] [--note T]` | `create` | `time:log` | `POST /timesheets/entries` |
| `tcms time submit <periodId>` | `state` | `time:log` | `POST /timesheets/periods/{id}/submit` |
| `tcms time approve <periodId> [--reject --note T \| --withdraw]` | `state` | `time:approve` | `POST /timesheets/periods/{id}/decision` |

**Six, and plan 016 T1's own prompt said five.** The fifth was `time approve`, whose only argument
is a period id — and before `time queue` there was **nowhere on this surface to get one that was
not your own**. `time list` prints the caller's id and nothing printed anybody else's, so the
approve verb was reachable only for a period the approver could not have submitted. `time queue` is
the read that makes the flow composable, which is the property the whole surface is built for; it is
one command, it wraps an operation the plan's own contract table already carries, and the plan's
prompts below T1 are corrected rather than this being left as a gap. Five things about the table are
decisions rather than spellings:

- **`time list` is always the caller's own, and there is deliberately no `--person`.**
  `GET /timesheets/periods/current` takes no person parameter at all, because one would let any
  credential holding `time:log` — which is every role that can log an hour — read somebody else's
  timesheet. Another person's period is `time queue`, and it costs `time:approve`.
- **A period is addressed by UUID, alone on this surface.** §4.4 says display keys in both
  directions and a period has none: it is not a keyed artifact and has no counter, because it is
  derived — `1–15` and `16–end of month`, arithmetically, from a date (016 D-a). So `time list` and
  `time queue` both print the id, which is the handle `submit` and `approve` take, and that is why
  the queue read is not optional.
- **`--issue` and `--against` are mutually exclusive, and refused locally in both directions.**
  Logging against a meeting or a day of leave is the same act in the same place as logging against
  an issue, and `--against MEETING --issue ACME-1` is the mistake that would otherwise drop the
  issue in silence. `rank`'s rule, applied to a pair where one side is the default.
- **`--reject` demands `--note`.** A rejection is never silent: the note is what the period's owner
  reads at the top of their unlocked timesheet, and the endpoint's own `400` is the same rule from
  the other side. `--withdraw` undoes a rejection made in error and keeps the note as history.
- **`time approve` prints what approving actually did.** The period is decided **whole** — it spans
  projects while `time:approve` is project-scoped (016 D-i) — so the output says that the hours went
  onto every issue in it, including entries against projects this caller does not hold. A success
  that understates its own reach is the shape `board move`'s WIP line exists to avoid.

**No time command prints or accepts a rate, a cost or an invoice value**, and none ever will: that
is M8's surface, gated on `billing:*` and `ratecard:read`. §3.8 carries the argument; it is repeated
here because a person at a terminal with hours and a spreadsheet is exactly who would otherwise
supply the missing number themselves.

**The four staffing commands** (017 T1; §3.9 carries the tool split and the reasons). `staffing` is
the seventh noun the CLI gains, and it is the first whose two reads are split by **scope** rather
than by what is read or by who is reading:

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms staffing directory [--skill NAME]... [--free-from D] [--from D] [--to D] [--person ID]` | read | `staffing:directory` (COMPANY) | `GET /staffing/people`, `GET /staffing/people/{userId}`, `GET /staffing/skills` |
| `tcms staffing project [--from D] [--to D]` | read | `time:approve` (PROJECT) | `GET /projects/{projectId}/staffing` |
| `tcms staffing allocate --person NAME --percent N --from D --to D [--note T]` | `create` | `time:approve` (PROJECT) | `POST /projects/{projectId}/allocations` |
| `tcms staffing absence --from D --to D [--person NAME] [--kind K] [--half-day] [--note T]` | `create` | `staffing:absence` (COMPANY) | `POST /staffing/people/{userId}/absences` |

**Four, and plan 017 T1's own prompt said three.** The fourth is `staffing project`, and the
argument is `time queue`'s exactly: `staffing allocate` is a PROJECT-scope write held by a Project
Manager, who holds **no** `staffing:directory` — so without a project-scope read the verb that
allocates would have had no read behind it on the only surface that can call it, and nothing would
have printed an allocation id anywhere. The plan's own draft comment named the command
(*"that is `tcms staffing project`"*) while its deliverable line counted three; the command is what
the reasoning asked for, and §T1 of the plan is corrected rather than this being left as a gap.

**The four client commands** (018 T1; §3.10 carries the tool split and the reasons). `client` is the
eighth noun the CLI gains, and the first with **no `--project` anywhere in it**: a client is COMPANY
scope, so none of these four has a project in its path at all.

| Command | Kind | Permission | Reaches |
|---|---|---|---|
| `tcms client list [--status ACTIVE\|ARCHIVED\|ALL]` | read | `client:read` (COMPANY) | `GET /clients` |
| `tcms client show <clientId>` | read | `client:read` (COMPANY) | `GET /clients/{clientId}` |
| `tcms client create --name N [--location L] [--industry I] [--notes T]` | `create` | `client:create` (COMPANY) | `POST /clients` |
| `tcms client contact-add <clientId> --name N [--role R] [--email E] [--phone P]` | `create` | `client:edit` (COMPANY) | `POST /clients/{clientId}/contacts` |

**A client is named by ID and not by a key**, which makes it the first noun here with no
`resolveId` step: a client has no readable key the way a case (`TC-42`) or an issue (`ACME-1`) does,
so there is nothing to resolve. `tcms client list` prints one id per row for exactly this.

**`client list` prints an explanation when the list is empty**, the way `staffing project` does for
a project nobody is allocated to — and here the sentence matters more, because an empty list is a
*complete* state rather than an unfilled one. A company building its own products never records a
client (scope D1 rule 2), and a bare empty table would read as a failure.

**There is no `client edit` and no `client delete`, and both omissions are deliberate.** Editing and
archiving are one call on the MCP surface (`tcms_write_client`); a person at a terminal reaches for
them rarely, and `client show` prints the ids that close the gap in one command whenever somebody
asks — `staffing allocate`'s recorded shortfall, in the same words. Deleting is different in kind:
it refuses while any project names the client, archiving is what that refusal points at, and a verb
for it would be a way to lose a record whose whole purpose is to survive the work.

Four things about that table are decisions rather than spellings:

- **`--skill` takes NAMES, repeats, and is ANDed.** *"Who knows Playwright and Java"* is one
  question. The names are resolved against the company's vocabulary first and an unknown one is
  refused by listing what there is — a directory answering *0 of 11 people match* for a typo is
  indistinguishable from a real answer, which is the whole failure the lookup prevents.
- **`--person` on the two writes takes a name or an email**, resolved against this project's
  members (`project:read`). Somebody who is a company member without a grant here is still
  allocatable and is named by id, and the refusal says so.
- **`staffing absence` with no `--person` records the caller's own, and needs no staffing key**
  (017 D-h). `staffing:absence` is what the `--person` form costs, and it is the permission the
  command declares because it is what a refused caller must go and ask for. `--half-day` is
  `dayFraction: 0.5`; a whole absence is `1`, and neither is a boolean column.
- **`staffing directory` prints an em dash where a person has no profile, never `0h`.** A person
  nobody has recorded contracted hours for has no capacity figure, and zero is the claim that they
  have none (017 correction 4).

**Two shortfalls, recorded rather than hidden.** `PATCH` and `DELETE …/allocations/{allocationId}`
and `DELETE …/absences/{absenceId}` have **no CLI verb** — all three are arms of the MCP tools, a
person at a terminal reaches for them rarely, and `staffing project` prints the ids so the gap is
one command wide whenever somebody asks. And **`staffing:profile`'s two writes are on neither
surface**: they take a user UUID and maintain a person's HR-shaped record, which §3.9 argues is not
this surface's to hold.

**No staffing command prints or accepts a rate, a cost or an invoice value either.** Utilisation is
`approved hours ÷ allocated capacity` and says so on its own row; it is not a price, and a person at
a terminal with a percentage and a spreadsheet is who this sentence is for.

- **Read commands are phase 5, writes are phase 7**, per the plan's order.
- **`--json` on every command**, so the CLI composes in a shell. Human-readable output is the
  default and the JSON is the generated client's response verbatim.
- **`--project` is the only context flag**, per §4.1.
- Refusal copy, keys, idempotency and `If-Match` all come from the core, so a CLI command and its MCP
  counterpart cannot disagree about any of them.
  - **This was aspirational until 2026-08-26 and the CLI half was simply not wired.** `describeRefusal`
    had exactly one consumer — `mcp/src/result.ts` — and the CLI printed the server's raw `detail`
    instead, so the same 403 read *"this token's role does not hold `case:edit`. Ask a project
    administrator…"* through a host and *"You do not have permission to do this."* in a terminal.
    The safe direction, and the wrong surface: the CLI is the one a **person** uses to find out what
    to ask for. Both adapters now go through `core/outcome.ts`, which classifies the failure and
    composes the copy once.

---

## 7. Reversals to write into §6w

Per the working agreement — *write superseded decisions and their reversal into the docs, struck
through, so the next reader doesn't think the old reasoning was never considered.* All five go into
[`docs/plans/2026-07-31-ai-integration-mcp-grounded-generation-and-coverage.md`](../plans/2026-07-31-ai-integration-mcp-grounded-generation-and-coverage.md)
§6w.3's Wave-1 list and §6w.4, struck through with a pointer here.

| §6w said | Now | Why |
|---|---|---|
| `list_criteria` | **Dropped** | No `acceptance_criterion` table exists (§0.1), and this product resolved ERD question #18 by deciding a requirement **is** a doc block (§0.2). `tcms_open_doc_page` is the tool §6w was reaching for, and it is the better one — a block id is permanent, so a link survives an edit to the text. |
| `coverage_summary` | **Deferred and demoted** | Not a tool. Per-block coverage is a three-module query that §81's rule puts in `work` (§0.4); when it lands it is a field on `tcms_open_doc_page`'s response. |
| `get_method` (the resolved skill bundle) | **Dropped from v1** | §6w.2a's bundles and `ai_provider` do not exist, and §6w.3's own argument is that an MCP agent brings its own model *and its own method*. |
| `repository_health` | **Folded** into `tcms_triage` | It is one read among four that answer one question, and four tools for one job is what §2's budget is spent avoiding. |
| audit `via = MCP` | **Not implementable as written** | `audit_event` has no `via` column (§0.6). `actor_token_id` + `user_agent` carry it; the requirement §6w.3 stated in prose is met. |

`link_case_to_criterion` (Wave 2) is **not** a reversal — it is renamed and shipped as an arm of
`tcms_write_doc_page`, because the edge it names is `doc_link` and that edge has existed since §93.

---

## 8. Testing

**A computed check, not a copied table** — the schema-wide-invariant rule, whose most expensive
instance is §108.

1. **Gate conformance.** For every tool, assert its declared permission set equals the permission set
   the wrapped endpoints actually enforce, derived from the code rather than from a list in this
   document. A tool whose endpoint's gate changes must fail the build, not be discovered by an agent.
   - **Built 2026-08-26**, in `mcp/src/writeConformance.test.ts`, after being specified here and left
     unwritten for as long as the surface existed. It reads the gate out of the operation's own prose
     in `openapi.yaml` (*"Requires `suite:manage`."*) via `declaredPermissionsOf`, resolving the
     operation from the URL the arm actually sent. That is a weaker source than the Java annotation
     and the strongest one a TypeScript test can reach; what matters is that it is **not a list kept
     beside the tool registry**, which is the whole of the requirement. Its own vacuity guard is a
     guard on the *reader*, because prose can quietly stop answering.
2. **The §2 merge rule, derived from the catalogue.** For every multi-arm tool, assert that no role
   in `role_permission` holds a strict subset of its arms' permissions. This is what would have
   caught the `Automation Service` case in §2 had §134 not already separated the two token roles, and
   it is what will catch the next role that is added.
   - **Built 2026-08-26**, in `mcp/src/writes.test.ts`, on `roleMatrix()` — the §A3 parser
     `matrixCopies.test.ts` and `tierClaims.test.ts` already trust. Every merge is legal today, which
     is exactly why it was worth writing: nothing fails now, and a migration narrowing one key would
     otherwise take a whole tool away from every contributor with the build staying green. The
     nearest thing that existed asserted each arm's permission is inside **its own tool's** gate,
     which a gate wrong in both places satisfies.
3. **`Idempotency-Key` and `If-Match` coverage.** Assert every create arm sends a key and every edit
   arm sends `If-Match`, over the tool registry rather than per tool — the same shape as
   `RepositoryTransactionTest` deriving its repository list from the live context.
4. **Refusal copy.** Assert the 404 branch's message contains no role name and no permission key.
   This is the one test whose failure is a security finding rather than a defect.
5. **The shape catalogue against the contract (§253).** `@tcms/client`'s `core/shapes.ts` is the one
   place either adapter answers *what fields does this object take*, and it is written by hand —
   §3.0a's tools take display keys where the API takes UUIDs, so it cannot be generated. That is only
   safe with `shapesContract.test.ts` beside it, which parses `openapi.yaml` and asks five questions:
   every declared enum equals the contract's, **both ways**; every unconditionally-required field
   matches the contract's `required` array, **both ways**; every field names a real contract property
   or carries a stated `surfaceOnly` reason; every contract property is either offered or in
   `UNOFFERED` with its reason; and every nested `object[]` is pinned to its own item schema. The
   fourth is the one that finds omissions rather than errors — it is what surfaced that a plan's
   `tags` reach neither adapter. The fifth was added after the doc-page blocks shipped as
   `{ type, text }` against a `DocBlockInput` that declares `blockType`, invisible to the other four
   because they read top-level properties only.
6. **The shape catalogue against the SURFACE (2026-08-26).** §5 pins the catalogue to the contract
   and asks nothing of the ~~eleven~~ twelve write tools, ~~ten~~ eleven of which hand-write their
   `inputSchema`. So
   `tcms_shape` could tell a model one thing about a suite and `tcms_write_suite` declare another
   with nothing firing. `mcp/src/writes.test.ts` now asserts that every field the catalogue offers
   for a body-carrying arm is a property that tool accepts, and `cli/src/format.test.ts` the same
   for flags. It found three live disagreements: `tcms format plan` printed `--milestone-name`
   where the command takes `--milestone` (a flag the surface's own help screen refused in strict
   mode), the same for a run's `--release-version` / `--build-number` / `--commit-sha`, and
   `doc edit` had no `--parent` at all while `tcms_write_doc_page` accepted one.
7. **The shipped user guide against both registries (2026-08-26).** `frontend/src/features/help/`
   enumerates the tools and commands in prose, and it went stale the slice it was written in —
   `tcms_shape` and `tcms format` shipped in §253 and neither list gained them. `guideCopies.test.ts`
   in each package compares the prose to the registry, both ways for the tools, and to the tool
   count beside it.

## 9. Verification obligations (§65)

Per the WIP plan's §9 and the standing policy: rows go in
[`docs/verification/backend-mutation-checks.md`](../verification/backend-mutation-checks.md) for the
agent-token path and every write arm, in executable form. **Nothing goes in the frontend queue** —
neither a CLI nor a remote MCP server is a browser lane.

Landing any implementation phase without those rows skips the check outright, which is what batching
exists to avoid.

---

## 10. Scope boundary

This document specifies **the surface**. It does not specify the MCP server's transport and
deployment (§4 of the WIP plan, `[SETTLED]` there), the TS client's generation (phase 4), rate
limiting (phase 9), or `ai_proposal`'s schema and review UI (phase 6). Each is its own slice, and
each now has a surface to build against.
