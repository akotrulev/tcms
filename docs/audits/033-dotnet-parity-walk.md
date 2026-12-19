# 033 — parity walk, Java vs .NET (033 W1, 2026-12-19)

## Verdict

- The SPA looks and behaves the same on both backends on every screen walked, apart from the findings below.
- Fix before cutover: **W1-01** (Critical), **W1-02**, **W1-03** (Major).
- 16 findings: 1 Critical, 2 Major, 4 Minor, 3 Cosmetic, 6 where .NET is the better side. Nothing was fixed.

## Charter

- **Mission:** explore every SPA screen on Java and on .NET side by side and record every difference. Oracle: the other backend, then `docs/specs/openapi.yaml`.
- **Mode:** full. Both stacks were local and disposable, and seeded by `seed-demo-data`.
- **Target:** this checkout at `e9930f4d`, locally. Java on 8080, .NET on 8082, one Vite dev server per backend.
- **Accounts:** the demo accounts: Northwind admin, lead, engineer, viewer and two more, and the Vertex admin.
- **Driver:** scripted Playwright (headless Chromium, 1280×800) for screens; a differential HTTP client for the calls behind them.

| Java used | Port | What it is |
|---|---|---|
| shipped | 8080 | `backend/` as committed. Its seed needed four runs (D20) and leaves clients, billing, staffing, time, board, artifacts, report jobs, channels and tokens **empty**. |
| seed-patched | 8084 | A throwaway copy of `backend/` outside the repo with D20's two fixes, seeded in one run. All full comparisons use it. `backend/` is unchanged. |

Against the **shipped** (empty) Java the admin walk covered 200 screens: 161 identical, 39 differing for missing data only. Those 39: `home`, `account-assistants`, `timesheets`, `timesheet-approvals`, `staffing`, `directory`, `directory-person`, `clients`, `billing`, `admin-tokens`, `admin-audit`, both team boards, `settings` and `settings/general` of the projects, and each project's `dashboard`, `runs`, `work`, `staffing`, `analytics`, `audit`, `settings/notifications`, `reports`, `artifacts`, two run-execution screens and the ingestion screen. Each was compared again against the seed-patched Java. These gaps are not recorded as differences.

Evidence is in `evidence/2026-12-19-parity-walk/` (git-ignored, on the machine and checkout that ran the walk). Paths below are relative to it.

## What was compared

| Pass | Size | Result |
|---|---|---|
| Screens, seed-patched Java vs .NET | 213 per side × 5 accounts | identical: admin 203, viewer 206, engineer 204, lead 204, Vertex admin 212 |
| Read calls (`apidiff.py`) | 2,756 per side, 7 accounts | 32 differing signatures |
| Write journeys (`writes.py`) | 511 steps | 42 with a difference |
| `If-Match`, `Idempotency-Key`, parallel writes, token rate limit (`concurrency.py`) | — | W1-04, W1-10, W1-16 |
| Report generation, every type × format (`reports.py`) | 45 per side | same statuses and messages |
| Public screens, session, retry, faults (`ui*.cjs`) | — | see "Fault switch" |

The screen text differences that are not findings: elapsed times ("took 116ms", run durations), the ingestion title's timestamp, and W1-08's tie order.

## Findings

Severity is the effect on a user or operator after cutover.

### W1-01 — Critical — .NET answers 500 downloading a case attachment with a non-ASCII name

- **Screen:** case detail → Attachments.
- **Steps:** attach `screenshot Überblick.txt`; click its name.
- **Java:** `GET /projects/{p}/cases/{c}/attachments/{a}/content` → 200, the file downloads.
- **.NET:** same call → **500** `Something went wrong`; the row shows "The server ran into a problem." Log: `InvalidOperationException: Invalid non-ASCII or control character in header: 0x043E` at `Tcms.Repository.Attachments.CaseAttachmentEndpoints.ContentAsync`.
- **Scope:** reproduced with `é`, `Ü` and Cyrillic; ASCII names work. Doc-page attachments, artifacts and run evidence are **not** affected. The upload succeeds, so the file is stored and cannot be retrieved in the UI.
- **Contract:** 200 / 401 / 404. **Java matches.**
- **Screenshots:** `ui/net/download-non-ascii.png`, `ui/java/download-non-ascii.png`.

### W1-02 — Major — four operator verbs do not run the documented way on .NET

- **Screen:** none (operator CLI). Blocks the plan's cutover step "re-provision: `provision-company` per client company".
- **Steps:** `docker compose --profile dotnet run --rm backend-dotnet provision-company --slug=… --name=… --admin-email=… --admin-name=…`.
- **Java** (`docker compose run --rm backend provision-company …`): exit 0, prints the `/accept-invitation` link.
- **.NET:** `ConnectionStrings:Owner is required: set ConnectionStrings__Owner in the environment.`, non-zero exit.
- **Same for:** `issue-invitation`, `grant-instance-admin`, `export-company`. `seed-demo-data` and `health` run.
- **Workaround:** `-e ConnectionStrings__Owner="…Username=tcms_owner;Password=…"` — then `provision-company` exits 0 with the same output as Java.
- **Why it matters:** `CLAUDE.md` documents `run --rm backend-dotnet <verb>`; `deploy/shanks/provision-host.sh` and `deploy/compose.prod.yaml` call these verbs on the `backend` service; I1's `compose.yaml` bullet gives that service "app connection only".

### W1-03 — Major — .NET drops the security and no-cache response headers

- **Screen:** every screen's API calls, including `POST /auth/login`, whose body carries the session token.
- **Java:** `X-Content-Type-Options: nosniff`, `X-XSS-Protection: 0`, `Cache-Control: no-cache, no-store, max-age=0, must-revalidate`, `Pragma: no-cache`, `Expires: 0`, `X-Frame-Options: DENY`.
- **.NET:** `Content-Type` and `Server: Kestrel` only (a few responses carry `no-cache,no-store`). The sweep counted the missing `Cache-Control` 2,724 times and `nosniff` and `DENY` 2,756 times.
- **Behind the lab's Caddy:** `nosniff` and `X-Frame-Options` are added by `deploy/shanks/Caddyfile`; `Cache-Control` is not, so an authenticated response may be cached.
- **Contract:** silent. **Screenshot:** none (headers). **Hand-off:** `qa-security`.

### W1-04 — Minor — a malformed id in a path is 404 on .NET, 400 on Java, and the screen says something else

- **Screen:** `/projects/abc`, `/projects/{p}/cases/abc`, `/projects/{p}/runs/abc`.
- **Java:** 400 `The request could not be read`; screen: "That address is not one this app can open. It may be mistyped, or a link that has gone stale."
- **.NET:** 404 `No such endpoint` / "There is no operation at this path…"; case and run screens: "It may have been deleted, or it may be in a project you cannot open."
- **Also:** the same on `POST /projects/abc/suites`, `/reviews/None/…`, `/invoices/None/issue`. A malformed id in a **query** is 400 on both. `/releases/abc` is 400 on both.
- **Contract:** these operations declare 404, not 400. **.NET matches.**
- **Screenshots:** `ui/java/bad-case-id.png`, `ui/net/bad-case-id.png`, `ui/*/bad-run-id.png`.

### W1-05 — Minor — blank sign-in is 400 on .NET

- **Screen:** none (the form blocks blank fields); API, CLI.
- **Steps:** `POST /auth/login` with `{}`.
- **Java:** 401, empty body. **.NET:** 400 `Validation failed`, `errors.email`, `errors.password`.
- **Contract:** 200 / 401 / 429. **Java matches.**

### W1-06 — Minor — validation problems are worded and shaped differently

- **Screen:** dialogs show the field errors, which match (`ui/net/team-duplicate.png`, `ui/java/team-duplicate.png`). API, CLI and MCP clients see the rest.

| Call | Java (400) | .NET (400) |
|---|---|---|
| team, token, assistant, identity provider, email domain: invalid input | `detail`: "Some of the details need correcting." | "Check the highlighted fields." |
| `POST …/cases` bad enum; attachment upload with no file | `The request could not be read` | `Validation failed`, `errors.body` / `errors.file` |
| `POST …/ingestions` unknown `format` | `The request could not be read` | `Validation failed`, `errors.format` names the four formats |
| non-numeric `If-Match` on a channel or tracker binding | `The request could not be read` | `Validation failed`, `errors.If-Match` |

- The SPA maps the title `The request could not be read` to its "wrong address" state (`frontend/src/lib/describeError.ts`); `Validation failed` does not get that state.
- **Contract:** 400 on both; copy is not specified.

### W1-07 — Minor — .NET mishandles a `"` in a multipart filename sent unencoded

- **Screen:** none. Browsers send `%22`, and then both behave alike. Affects scripts and non-browser clients.
- **Steps:** upload a 5-byte file with `filename="q"uote.txt"`, then with `filename="q\"uote.txt"`.
- **Java:** 201 both times, name `q"uote.txt`.
- **.NET:** raw quote → **413** `File too large` "Attachments are limited to 10 MB."; escaped → 201 with the name cut to `"uote.txt`.
- **Surfaces:** case and doc-page attachments, artifact files. **Contract:** 413 means too large. **Java matches.**

### W1-08 — Cosmetic — rows that tie are ordered differently

- **Screens:** team boards (equal priority), My work, report "Failures by feature" rows and sections, project audit (`run.started` and `execution.recorded` at one instant), timesheet entries of one day, `/timesheets/approvals`.
- **Java:** random (v4 ids; the approvals query has no `ORDER BY`). **.NET:** creation order (UUIDv7; approvals by `CreatedAt, Id`).
- Same rows and counts on both. **Contract:** no order stated. **Screenshots:** `walk/{java,net}/admin-at-northwind/team-board-*.png`, `timesheet-approvals.png`, `WEB_audit.png`.

### W1-09 — Cosmetic — wire differences no screen shows

| | Java | .NET |
|---|---|---|
| JSON `Content-Type` | `application/json` | `application/json; charset=utf-8` |
| `Server` header | none | `Kestrel` |
| bad bearer `WWW-Authenticate` | `Bearer error="invalid_token", error_description=…, error_uri=…` | `Bearer error="invalid_token"` |
| whole decimals | `5.0` | `5` |
| `Allow` | `POST, GET` | `GET, POST` |

### W1-10 — Cosmetic — `lockVersion` of a doc page moves by 2 per save on Java, 1 on .NET

- **Screen:** doc editor; plan document.
- **Steps:** create a page (`lockVersion` 0), patch it, publish it.
- **Java:** 2, then 3 (+2 per patch). **.NET:** 1, then 2. Stale `If-Match` is 409 on both.
- **Contract:** an opaque version. No client behaviour differs. **Screenshot:** none.

### Differences where .NET is the better side (no fix wanted unless parity is)

| Id | Screen / call | Java | .NET | Contract |
|---|---|---|---|---|
| W1-11 | `POST /issues` with `agentEligible: true` (new issue) | **500** (shipped; D20) | 201, `agentEligible: true` | .NET |
| W1-12 | run execution `preconditions[].declineCount` | field absent | `0` | .NET (required) |
| W1-13 | `POST /rate-cards`, `POST /expenses` response | echoes `100.555`, `12.345`; stored `100.56`, `12.35` | returns the stored value | .NET |
| W1-14 | download of a Cyrillic-named doc attachment, artifact or evidence | no `Content-Disposition` at all | `filename=…; filename*=UTF-8''…` | silent |
| W1-15 | `PUT …/conditions/{id}` with a quoted `If-Match` | 400 `could not be read` | 200 | silent ("decimal string") |
| W1-16 | 10 parallel creates: same release version; same `Idempotency-Key` | 500 for some (release) and for 9 of 10 (key) | 409; 200 replay | .NET |

No screenshot for W1-11 to W1-16: each is a response body or header, shown in `writes-all.json`, `concurrency-out.txt` and `parallel-repeat.txt`.

## By area

Screens are from the admin walk; write steps from `writes.py`.

### identity-access

- 11 screens; write steps: 84 (`identity`).
- W1-03, W1-05, W1-06. Sign-in, wrong password, lockout (401×5 then 429), invitation (bad, short password, accept, reuse), SSO error screen, session expiry: **no difference**.

### company-project-administration

- 13 screens; write steps: 30 (`admin_area`).
- W1-06 (copy only). Otherwise **no difference**.

### test-repository

- 52 screens; write steps: 79 (`repository`).
- **W1-01**, W1-06, W1-07, W1-15, W1-16. Health signals reach the same values after the same delay; suites, conditions, classification, search: **no difference**.

### test-execution

- 31 screens; write steps: 62 (`execution`).
- W1-06 (ingestion), W1-12. Run, plan and ingestion screens, stale record → 409: **no difference**.

### review-collaboration

- 13 screens; write steps: 30 (`reviews`), 28 (`integration`).
- W1-06 (`If-Match` on channels). Reviews, proposals, notifications: **no difference**.

### documentation

- 15 screens; write steps: 27 (`documents`).
- W1-10, W1-14. Otherwise **no difference**.

### tracker and board

- 43 screens; write steps: 59 (`tracker`).
- W1-08 (board order), W1-11, W1-16 (release). Workflow refusals, WIP, rank, bindings: **no difference** otherwise.

### time

- 2 screens; write steps: 46 (`time_staffing`).
- W1-08 (entries and approvals order). Submit, reject, withdraw, approve: **no difference** otherwise.

### staffing

- 8 screens; write steps: counted under time.
- **no difference**.

### clients

- 4 screens; write steps: 38 (`clients_billing`).
- **no difference**.

### billing

- 3 screens; write steps: counted under clients.
- W1-13. Draft, issue, budgets: **no difference** otherwise.

### reporting

- 13 screens; write steps: 28 (`reporting`).
- W1-08 (row order). Types, formats, refusals, job outcomes, aggregate report text and figures: **no difference** otherwise.

### administration

- 5 screens; write steps: counted under company-project-administration.
- **W1-02**, W1-08 (audit order). Audit entries have the same content; health, readiness, liveness and the closed management paths: **no difference**.

## Fault switch and session (once per backend)

| Probe | Both backends |
|---|---|
| `tcmsFaults.status(503, 30)`, in-app navigation | failed state toast; after `tcmsFaults.off()` "Try again" loads the screen — alike (but see S3) |
| `tcmsFaults.expire()`, in-app navigation | one `GET …/runs` 200, no sign-in dialog — alike |
| a real backend 401 (bearer corrupted on the wire) | "Your session has expired" dialog; signing in resumes on the same URL — alike |
| `POST /auth/logout` with the SPA's token | token still accepted — alike, and as the contract states |
| 503 + `Retry-After: 30` answered at the network | two requests, then the failed state; no retry storm — alike |

## Shared by both backends (not parity; found on the way)

| Id | What | Severity | To |
|---|---|---|---|
| S1 | Parallel creates with one name answer **500** (client, label, team; .NET answers some team ones 400). | Major | backend |
| S2 | `POST /identity-providers` with a taken key answers **500**. | Minor | backend |
| S3 | Under `tcmsFaults.status(503, 30)` the toast count climbs without stopping ("Occurred 5421 times" after 35 s) and the screen stays a skeleton. Not seen with a network 503, so it may be the fault switch itself. `ui/*/503.png`. | Minor | frontend |
| S4 | After a sign-in lockout (429, "Wait 15 minutes") the form says "Couldn't sign you in. Check your connection and try again." `ui/*/login-locked.png`. | Major | frontend |
| S5 | A Slack channel accepts `http://127.0.0.1:8080/x` as its webhook (201). | — | `qa-security` |
| S6 | `POST …/releases` ignores `Idempotency-Key`: replay → 409, same key with another body → 201. | Minor | backend |

Observations, one occurrence or no user effect: the .NET container logs `Cannot load library libgssapi_krb5.so.2`; the .NET seed logs three "Settings of project … was refused" lines (D28, known).

## Not covered

- Writes were driven through the API, not clicked through every dialog. Screens were walked read-only, plus the UI probes above.
- SSO sign-in against Keycloak, outbound e-mail (no SMTP), a real Jira or Azure DevOps (sync, import), PDF rendering (not installed on either).
- Other viewports, dark mode, accessibility: not a parity question.
- `tcmsFaults.hang()` and `.drift()`; `export-company` output and `migrate-gherkin-source`; the CLI and MCP server.
