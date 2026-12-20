# 035 — Media on issues and comments — plan (2026-12-12)

**Goal:** A Member or their assistant pastes, drops or picks a screenshot, a recording or any file of up
to 100 MB into an issue's description or a comment, and it shows where it was pasted. Descriptions and
comments become Markdown; comments become editable and deletable; a file is removed by its uploader or
a Manager; the Instance Admin and Company Admins see disk use, and uploads stop before the disk fills.
The CLI and the MCP server attach and read files, the hosted MCP through one-time upload links. Spec:
`docs/specs/2026-12-12-media-on-issues-and-comments-design.md` (system plan 024, F2).

**Status:** C1, I1, B1, TD1, TD2, Q1, B2, B3, B4, T1 and FE1 built (2026-12-20): the contract and its three
generated copies, the lab proxy's upload caps and timeout (D20), `V17` and `V18`, the three owner types, the
100 MB limits, the test plan (`docs/test-plans/035-media-on-issues-and-comments.md`), 92 test cases
(`docs/test-cases/035-media-on-issues-and-comments.md`), 138 API acceptance tests; with B2 streaming uploads
on every existing path, the disk floor (`507 disk-nearly-full`) and the two storage reads; with B3 draft
uploads, claiming, files on issues and comments, safe serving, removal, issue deletion and the draft sweeper;
with B4 comment edit and delete and one-time upload links; with T1 the CLI and MCP file and comment commands;
with FE1 Markdown descriptions and new issues with pasted, dropped and picked files, and the 100 MB limit in
the browser. No operation answers `501`, every Q1 test is green and `Tcms.ContractTests` is 47 of 47. Next:
FE2, G1, DOC1. Built but unverified: no test case has been run; uploads and the upload-link `PUT` have crossed
Kestrel on one machine only (T1's smoke), and nothing has crossed a real network or a proxy since the disk
floor went in; the web app's file screens have never run against the real server; comments stay plain text
in the web app until FE2; the sweeper has not fired in a running host; no telemetry has been smoked; the lab
has not loaded the new Caddyfile or the two migrations.

Requires plan 034 (F1, two project roles), which has landed (D8). Re-based on the .NET backend on 2026-12-16
(D13; system plan 024 D25): the plan was written on 2026-12-12 against the Java backend, and every backend
and API-test task now targets the .NET tree. The contract, the proxy, the web app and the packages tasks
keep their content.

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. UI journeys J1–J5 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the lab in G1, not by a browser e2e
suite (D4).

---

## 1. What already exists, and what is missing

The `Today` column was read in the Java backend on 2026-12-12. The port copied that code class for
class (plan 025 D18), so each class named here is in `backend/src/Tcms.<Module>/` under the same name
once the rewrite has cut over (§4). Storage already differs: the .NET store is `IAttachmentStore`
with `PutAsync(string, ReadOnlyMemory<byte>, …)`, and the limits are `Storage:MaxFileBytes` (10 MiB)
and `Storage:MaxRequestBytes` (12 MiB), applied per endpoint by `WithUploadLimits` (plan 025 D37).

| Need | Today | Gap |
|---|---|---|
| Files on issues and comments | Owners are `CASE`, `EXECUTION`, `STEP_RESULT`, `DOC_PAGE`, `ARTIFACT` only (`backend/src/main/java/com/tcms/storage/AttachmentOwner.java:31`) | B1 (owner types, schema), B3 (behaviour) |
| A file pasted before its issue or comment is saved | Nothing; every upload names an existing owner | B1 (`DRAFT`), B3 (draft, claim, sweep) |
| 100 MB per file, everywhere | `max-file-size: 10MB` (`backend/src/main/resources/application.yml:79`); the lab proxy caps multipart at 12 MB and other bodies at 2 MB (`deploy/shanks/Caddyfile:150`) | B1 (server limit), I1 (lab proxy) |
| Uploads that do not sit in memory | `AttachmentStore.put(String, byte[])` and `BlobUpload`'s `byte[]` (`backend/src/main/java/com/tcms/storage/AttachmentStore.java`, `BlobUpload.java`) | B2 |
| Uploads refused before the disk is full | No free-space check anywhere in `backend/src/main/java/com/tcms/storage/` | B2 |
| Disk and per-company, per-project usage | No usage read; `attachment` has no project column (`V1__initial_schema.sql`) | B1 (`project_id`), B2 (sums and endpoints), FE2 (page) |
| Markdown descriptions and comments with files inline | Plain text in a `whitespace-pre-wrap` paragraph (`frontend/src/features/tracker/CommentFeed.tsx:72`, `TaskPanels.tsx:47`, `StoryPanels.tsx:59`); no Markdown library in `frontend/package.json` | FE1 (renderer, editor, description, new issue), FE2 (comments) |
| Editable, deletable comments | Only `GET` and `POST` (`backend/src/main/java/com/tcms/tracker/CommentController.java:35`, `:42`); `issue_comment.edited_at` exists and is never written (`V3__tracker_core.sql:220`) | C1, B4, FE2 |
| Video that seeks; risky types never rendered | Case files are served `inline` whole (`docs/specs/openapi.yaml:2609`) | B3 |
| An assistant attaches over the hosted MCP | The hosted MCP refuses bodies over 1 MB (`packages/mcp/src/http.ts:57`); no upload link exists | B4 (links), T1 (tool), I1 (proxy route) |
| CLI and MCP attach, list, read and remove files, edit and delete comments | No file commands or tools in `packages/cli/src/writes.ts`, `packages/mcp/src/tools.ts` | T1 |
| Deleting an issue removes its files | No files on issues yet | B3 |

## 2. The rules the tasks implement

- **Drafts.** `POST /projects/{projectId}/uploads` (`issue:write` on the project) stores a file as
  `owner_type = 'DRAFT'`, `owner_id = <caller's user id>`, `project_id = <projectId>`. A draft is
  claimed by exactly one save: `POST /issues`, `PATCH /issues/{key}` (description),
  `POST /issues/{key}/comments`, `PATCH /issues/{key}/comments/{commentId}` claim every
  `attachment:<uuid>` in the saved text that is a `DRAFT` owned by the caller in the issue's project;
  other ids are ignored. `POST /issues/{key}/attachments {draftIds}` claims explicitly and answers
  `409 not-your-draft` for any id that is not such a draft. Claiming sets `owner_type` to `ISSUE` or
  `ISSUE_COMMENT` and `owner_id` to the issue or comment.
- **Reference form.** `![<filename>](attachment:<uuid>)`; `MarkdownReferences` on the server and
  `MarkdownText` on the web app are the only parsers. The regex is
  `attachment:([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})`.
- **Sweep.** `DraftSweeper`, a hosted `BackgroundService` on `TimeProvider` that runs at minute 7 of
  every hour (~~`@Scheduled(cron = "0 7 * * * *")`~~ → re-based 2026-12-16, D13), iterates companies,
  opens a `CompanyJobScope` for each, and deletes `DRAFT` rows with `created_at < now() − 24h` (rows
  first, then bytes).
- **Remove a file.** `DELETE /issues/{key}/attachments/{id}`: allowed when (caller is `created_by`
  AND holds `project:contribute`) OR caller holds `project:settings`. Row, then bytes, then an
  `AuditEvent` naming the filename (pattern: `CaseAttachmentService`'s `auditEvents.save`).
- **Edit a comment.** `PATCH /issues/{key}/comments/{commentId}`: caller is the comment's
  `created_by` AND holds `issue:write`. Sets `edited_at`, claims drafts, publishes no notification
  event. **Delete a comment:** (author AND `project:contribute`) OR `project:settings`; deletes the
  comment's file rows, the comment, then the bytes; audit row.
- **Delete an issue.** The existing delete also deletes every `ISSUE` and `ISSUE_COMMENT` attachment of
  the issue and its comments, rows then bytes.
- **Serve.** `GET /issues/{key}/attachments/{id}/content` (`project:read`) answers `Range` with 206,
  bad ranges 416. `Content-Disposition: attachment` when the declared type is `text/html`,
  `image/svg+xml`, `application/xml`, `text/xml`, `application/xhtml+xml`, or the filename ends in
  `.html`, `.htm`, `.svg`, `.xml`, `.xhtml`; otherwise `inline`. Always `X-Content-Type-Options:
  nosniff` and `Content-Security-Policy: sandbox`.
- **Disk floor.** `Storage:MinFreePercent` (default `5`) and `Storage:WarnFreePercent` (default `10`),
  properties of `StorageOptions` with their defaults in the class and their range checked by
  `StorageOptionsValidator` (~~`tcms.storage.*` in `application.yml`~~ → re-based 2026-12-16, D13).
  Checked before the write from `Content-Length` and after it; refusal is `507` with `type`
  `…/disk-nearly-full`.
- **Upload links.** `POST /issues/{key}/upload-links` (`issue:write`) returns `{url, expiresAt}`;
  `url` is `<public origin>/api/v1/upload-links/<43-char base64url secret>`. Stored: `upload_link` row
  (RLS) and `upload_link_lookup(token_hash = sha256(secret), link_id, company_id)` (no RLS).
  `PUT /api/v1/upload-links/{token}` (raw body, `Content-Type` the file's, `X-Filename` header)
  is mapped `AllowAnonymous()` (~~`permitAll` in the security chain~~ → re-based 2026-12-16, D13); it
  resolves the company from the lookup, enters it with `ICompanyContext.EnterCompany` as the API-token
  path does after its own lookup, checks the row (unexpired, unused, issuer still holds `issue:write` on the
  project), stores a draft owned by the issuer, sets `used_at`, all in one transaction.
- **Limits.** `Storage:MaxFileBytes` 100 MiB and `Storage:MaxRequestBytes` 105 MiB, the defaults of
  `StorageOptions`, applied per upload endpoint by `WithUploadLimits`, with a 1 MiB memory threshold:
  parts above it go to disk, not memory (~~`spring.servlet.multipart.*`~~ → re-based 2026-12-16, D13).
  The upload-link `PUT` is capped at 105 MiB by `RequestSizeLimit` metadata on its endpoint. The lab Caddyfile allows 105 MB for multipart `POST` and for
  `PUT /api/v1/upload-links/*`.

## 3. Files and the task that owns each

| Tree | Files | Task |
|---|---|---|
| contract | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` | C1 |
| infra | `deploy/shanks/Caddyfile` | I1 |
| backend | `db/migrations/V17__issue_media.sql`, `V18__attachment_project_backfill.sql`; `src/Tcms.Storage/AttachmentOwner.cs`, `Persistence/Attachment*.cs` (re-scaffolded, plus `Attachment.Behaviour.cs`), `StorageOptions.cs`, `StorageOptionsValidator.cs`, `UploadLimits.cs`; `src/Tcms.Tracker/Persistence/UploadLink*.cs` (scaffolded); `src/Tcms.Http/Contract/ContractModels.g.cs` (regenerated); `tests/Tcms.Storage.UnitTests/UploadLimitAgreementTests.cs`; `docs/specs/2026-07-30-tcms-erd.md` §0.1 | B1 |
| backend | `src/Tcms.Storage/IAttachmentStore.cs`, `FilesystemAttachmentStore.cs`, `BlobRoot.cs`, `BlobUpload.cs`, `IDiskSpace.cs`, `FilesystemDiskSpace.cs`, `StorageUsage.cs`; `CaseAttachmentService` (`Tcms.Repository`), `EvidenceService` (`Tcms.Execution`), `DocPageAttachmentService` and `ArtifactWriteService` (`Tcms.Documentation`); `StorageUsageEndpoints.cs` (`Tcms.Identity`) | B2 |
| backend | `src/Tcms.Tracker/IssueAttachmentService.cs`, `IssueAttachmentEndpoints.cs`, `UploadEndpoints.cs`, `MarkdownReferences.cs`, `DraftSweeper.cs`; `IssueService`, `CommentService` (claim on post) | B3 |
| backend | `src/Tcms.Tracker/CommentService.cs`, the comment endpoints (edit, delete), `UploadLinkService.cs`, `UploadLinkEndpoints.cs` (the `PUT` mapped `AllowAnonymous()`) | B4 |
| packages | `packages/cli/src/writes.ts`, `reads.ts`, `commands.ts`; `packages/mcp/src/tools.ts`, `writes.ts`, `reads.ts`; `packages/client/src/` helpers for multipart and binary reads | T1 |
| frontend | `frontend/package.json` (react-markdown, remark-gfm), `src/components/MarkdownText.tsx`, `MarkdownEditor.tsx`, `FileList.tsx`, `ImageViewer.tsx`; `src/api/queries/attachments.ts`, `keys.ts`; `features/tracker/TaskPanels.tsx`, `StoryPanels.tsx`, `IssueNewPage.tsx` | FE1 |
| frontend | `features/tracker/CommentFeed.tsx`; `features/admin/StoragePage.tsx`; `src/api/queries/admin.ts`; `src/app/router.tsx` and the launcher entry | FE2 |

## 4. Running the gates

**Every gate runs locally** (`CLAUDE.md`, "Run the gates locally"; D13). ~~Every gate runs on shanks
through `~/bin/tcms-remote`~~ → superseded 2026-12-16. Docker must be running: the integration suite
boots Postgres 17 through Testcontainers.

**The backend is the .NET one.** This plan is built after the rewrite has cut over (plan 033), which
deletes the Java tree and renames `backend-dotnet/` to `backend/` (plan 025 §3, row 9). Every
`backend/…` path in this plan is that tree; a task that finds the rename not done reads it as
`backend-dotnet/…` and says so under As built. A Java class this plan names kept its name in the port
(`CommentService`), and a test class took a plural (`CaseAttachmentEndpointTest` →
`CaseAttachmentEndpointTests`): find one with `grep -rl "class CommentService" backend/src`.

```bash
cd backend
dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes    # warnings are errors
dotnet test --no-build tests/Tcms.Storage.UnitTests                      # one project per call (MSB1008)
dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Media."
(cd ../frontend && npm ci && npm run build && npm run lint && npx vitest run src/components)
(cd ../packages && npm ci && npm run build && npx vitest run --root cli src/writes.test.ts)
```

One gate runs at a time; this plan runs sequentially.

**The inner loop (2026-12-20, D14).** Inside a task, each edit is checked by the narrowest command
that can fail on it, and the task's `Gate:` runs once, whole, at close (`engineering:quality-constraints`
→ "The inner loop", and its `references/inner-loop.md`):

- **.NET:** `dotnet build Tcms.slnx` once, then `dotnet test --no-build tests/<Project> --filter
  "FullyQualifiedName~<Class>"` for the class being changed. A `dotnet test` without `--no-build`
  builds again, which is why every gate in this plan passes it after its build.
- **TypeScript:** `npx vitest related --run <changed source files>` from the workspace being changed
  (in `packages/`, with `--root client`, `--root cli` or `--root mcp`).
- **At close:** the task's `Gate:` exactly as written — whole-solution `dotnet format
  --verify-no-changes`, the filtered suites, the coverage floor. A scoped run never stands in for it.
- **Output goes to a log file, read by its tail, never into a pipe:**
  `dotnet build Tcms.slnx > /tmp/035-<id>-build.log 2>&1; tail -40 /tmp/035-<id>-build.log`. MSBuild
  leaves its worker nodes running for reuse, they inherit the pipe, and `dotnet build … | tail` never
  returns.
- **Integration tests stay filtered by namespace** (`--filter "FullyQualifiedName~…"`), not by the
  `[Category("<area>")]` tag the reference prefers: the suite's fixtures carry no NUnit categories, and
  tagging them is not this plan's work.

**Coverage floor.** .NET: coverlet and reportgenerator, already in the solution (plan 025 §4), ≥ 80% of
branches over the task's changed files:

```bash
dotnet test --no-build tests/Tcms.Storage.UnitTests --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"+*FilesystemAttachmentStore.cs;+*FilesystemDiskSpace.cs"
#   → "Branch coverage" in TestResults/coverage/Summary.txt
```

TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**Telemetry.** The .NET backend exports traces, metrics and logs (plan 026 O2). B2–B4's endpoints and
the sweeper take their span and metric names from plan 026's naming scheme, and G1 runs the telemetry
smoke (`deploy/local/smoke.sh`, plan 026 O1) for them.

**What a halfway stop leaves:** each landed task's own tests green on its files. After B1 the new
endpoints answer `501` and the changed ones ignore drafts. After B2 the old upload paths take 100 MB
and stream, and the disk floor holds, while issues still take no files. After B3 issues and comments
take files in the API, but comments cannot be edited, no upload link exists, and no screen shows any
of it until FE1. The Q1 acceptance tests have not run together until G1.

## Decisions

**D1 — The spec file is dated, not numbered.** `docs/specs/` names files `YYYY-MM-DD-<name>.md`, as
plan 034 D1 recorded. Cost: none.

**D2 — ~~Gates run on shanks through `~/bin/tcms-remote` with `TCMS_LOCAL_DIR` set to the worktree.~~**
→ superseded 2026-12-16 (D13): the owner's standing directive changed that day and gates run locally
(`CLAUDE.md`, "Run the gates locally"). The old reasoning, kept: the project's `CLAUDE.md` won over the
plan format's local-gate rule, at the cost of one shared remote tree.

**D3 — Q1 is written in the repository's own API test harness**, `backend/tests/Tcms.IntegrationTests`
(NUnit, Testcontainers, `TcmsAppFactory`), as plan 034 D5 (~~JUnit 5 + `IntegrationTestBase`, not
RestAssured + TestNG~~ → re-based 2026-12-16, D13). Cost: none.

**D4 — No browser e2e suite; the journeys are RTL journey tests in FE1 and FE2 plus a manual walk in
G1.** The repository has no Playwright or Selenium harness (plan 034 D6). The spec's `## Testing` says
the same. Cost: paste and drop are proven against jsdom events, not a real browser clipboard, until G1's
walk.

**D5 — The gate task is `fe-react`**, as plan 034 D7. Cost: a backend failure found in G1 is fixed by a
frontend-specialist session; G1's prompt carries the backend traps.

**D6 — Production's proxy is not in this repository.** Production runs a host-native Caddy whose
configuration lives on the host (`deploy/compose.prod.yaml:17`); only the lab's is here
(`deploy/shanks/Caddyfile`). I1 changes the lab's; DOC1's delivery note names the operator step for
production (105 MB for multipart `POST` and for `PUT /api/v1/upload-links/*`). Cost: production refuses
large files at the proxy until an operator makes that change.

**D7 — The lab proxy needs a third matcher.** Its `@notMultipart` matcher caps every non-multipart
body at 2 MB (`deploy/shanks/Caddyfile:153`), which would refuse the upload-link `PUT`. I1 adds a
`@uploadLink` matcher (`method PUT`, `path /api/v1/upload-links/*`) at 105 MB and excludes it from
`@notMultipart`, keeping the matchers mutually exclusive as the file's own comment requires. Cost: none.

**D8 — Plan 034 lands first.** This plan checks `issue:write`, `project:contribute` and
`project:settings`, and its migrations follow `V16`. B1 stops (`PLAN_QUEUE: BLOCKED`) if
`backend/db/migrations/V16__two_project_roles.sql` does not exist. Cost: F2 cannot be
built beside F1.

**D9 — Two migrations, `V17` (schema) and `V18` (backfill, then `SET NOT NULL`).** Schema and data in
separate files (`.claude/rules/data/data-migrations.md`). System plan 024 D17 left `V17` onward to later
features; F3 continues from `V19`. Cost: none.

**D10 — The Markdown renderer is `react-markdown` with `remark-gfm`, no `rehype-raw`.** Raw HTML is then
text by construction rather than by sanitising. FE1 pins exact versions at least two weeks old (read
with `npm view <pkg> time`). Cost: two runtime dependencies; FE1 measures the bundle change before and
after (`CLAUDE.md`, "Measure bundle changes before believing them").

**D11 — The disk-floor refusal tests set `Storage:MinFreePercent` to `100`** in a `TcmsAppFactory` of
their own instead of faking the filesystem (~~their own Spring context~~ → re-based 2026-12-16, D13).
Any upload is then refused, which is what the test needs. Cost: one extra in-process host in the
suite.

**D12 — The instance-wide usage sum iterates companies, each inside its own `CompanyJobScope`** (the
.NET company context is set once per DI scope, plan 025 D7, so each company takes a scope of its own). The
`attachment` table is RLS-forced and `tcms_app` has no `BYPASSRLS`; a `SECURITY DEFINER` function
would be a second way past the policy. The instance has few companies, so one query each is cheap. Cost:
the instance read is O(companies) queries.

**D13 (2026-12-16) — The plan is re-based on the .NET backend; nothing in it is built in Java.** The
owner's call (system plan 024 D25), as plan 034 D8. What changed here: B1–B4 run as `be-dotnet` and Q1
as `qa-api-dotnet`; V17 and V18 go to `backend/db/migrations/` and the entities they touch are
re-scaffolded (plan 025 D16); the C# contract models are regenerated in B1; the ten new operations
ride the contract stub table; the limits and the disk floor are `StorageOptions` properties, so the
Spring-property trap no longer applies; the sweeper is a hosted service; the anonymous `PUT` is
`AllowAnonymous()`; `Range` is ASP.NET Core's own; acceptance tests live in `Tcms.IntegrationTests`;
coverage is coverlet; gates run locally (D2); G1 also runs the telemetry smoke. What did not change:
the spec, the rules of §2 as behaviour, the contract, the proxy and the TypeScript tasks. Cost: the
plan waits for plan 033 and plan 034, and names .NET files by the class names the port kept, which
each backend task confirms against the tree before it edits.

**D14 (2026-12-20) — Tasks iterate on the inner loop; every gate builds once and tests with
`--no-build`.** The engineering rules gained an inner loop on 2026-12-19 (skills-library `0d276bd`,
`engineering:quality-constraints`): scoped build and tests while iterating, the whole gate once at close,
long output to a log file. This plan predates it: its prompts named only the close-out gate, every
`dotnet test` after `dotnet build Tcms.slnx` built the solution again, and nothing kept `dotnet` output
out of a pipe, where MSBuild's worker nodes hang it. Now each code prompt carries an "Inner loop"
paragraph, every `dotnet test` in a gate takes `--no-build`.
Kept: what each gate runs and filters, including whole-solution `dotnet format --verify-no-changes`
once per task — a task's gate is its close. Not adopted: the reference's `[Category("<area>")]`
filters; integration filters stay by namespace (§4). Cost: none to what the gates cover.

**D15 (2026-12-20, C1) — `X-Filename` is percent-encoded UTF-8, always decoded.** The spec and §2 name
the header and no encoding; an HTTP header carries ASCII only, so `snímek.png` could not be sent. A
plain ASCII name with no `%` is unchanged. Cost: B4 decodes, T1 encodes (in the `curl` line too).

**D16 (2026-12-20, C1) — A draft's `url` is the empty string.** `Attachment.url` is required, and the
endpoint map serves a file only through an issue. Not made nullable: every existing reader types it as a
string. Cost: no preview of a draft from the server; a reader must not render an empty `url`.

**D17 (2026-12-20, C1) — `507` is also declared on the four upload operations that already exist**
(case files, evidence, doc-page files, artifact files). C1's text lists the media operations; the spec's
error table says "every upload", and no later task edits the contract. Cost: none.

**D18 (2026-12-20, C1) — `POST /issues/{key}/attachments` answers `200` with the `Issue`, and claims all
ids or none.** The spec gives the status and no body; one id that is not the caller's draft answers
`409` with nothing attached, so a repeat of a successful call is a `409`. Cost: none.

**D19 (2026-12-20, C1) — The problem `type`s are bare slugs: `disk-nearly-full`, `not-your-draft`,
`link-expired`.** §2 writes `…/disk-nearly-full`; every `type` this API sends is a bare slug
(`backend/src/Tcms.Http/ProblemResults.cs`). Cost: none.

**D20 (2026-12-20, I1) — The two lab upload matchers also get `read_timeout 5m`.** §2, D7 and I1 name
sizes only. The file's server-wide `read_body 30s` bounds the whole body, so 105 MB needed 28 Mbit/s of
uplink and a slower upload was cut under the size cap (measured: 504 or 502 at 30 s). `request_body
{ read_timeout }` replaces that bound for the two upload matchers only; 5 minutes needs 2.8 Mbit/s,
close to the 3.3 the old 12 MB cap needed. Not chosen: raising `read_body`, which would loosen every
request on an internet-facing host. Also: Caddy's `105MB` is 105,000,000 bytes, not
`Storage:MaxRequestBytes`' 105 MiB (110,100,480). It still passes a 100 MiB file with about 142 kB for
the form, so the two limits are not equal numbers: each proxy cap is above `MaxFileBytes` and at or
below `MaxRequestBytes`. Cost: Caddy marks `read_timeout` experimental; an unsigned caller who sends a
multipart or upload-link request can hold a connection for 5 minutes, not 30 s; a body between
105,000,000 bytes and 105 MiB gets the proxy's bare 413 instead of the app's problem body.

**D21 (2026-12-20, I1) — `caddy validate` needs a certificate pair to run off the lab host.** I1's gate
as written fails on the unchanged file too: validation loads the `tls` files, which exist only on
shanks. Run with a self-signed pair from a scratch directory, the file untouched:
`-v <scratch>:/etc/caddy/tls:ro`, files `clearstep.TAILNET.ts.net.crt` and `.key`. Cost: none.

**D22 (2026-12-20, B1) — The owner-type equality is held by `AttachmentOwnerTests`, over the migration
scripts.** B1's deliverable names `CaseAttachmentEndpointTests` and "the live `CHECK`"; that class has no
such test (its header says the port left it out). The unit test now reads every migration and compares the
enum with the last spelling of the `CHECK`. Cost: the running constraint is not read back.

**D23 (2026-12-20, B1) — The 1 MiB threshold is enforced in `UploadFormFeature`, and a form field over it
is refused.** §2 says to apply it through `WithUploadLimits`. The framework option is set there, but the
upload endpoints read their forms with `UploadFormFeature`, which held every part in memory, so the option
alone changed nothing. A file part over 1 MiB now goes to a temporary file. A field (a caption, the artifact
JSON) is read into one string and was bounded by the file limit, now 100 MiB, so it is refused over 1 MiB
as too large. Cost: a caption over 1 MiB, accepted before, is a 413.

**D24 (2026-12-20, B1) — `ContractRouteTableTests` is run in `Tcms.ContractTests`.** B1's and B4's gates
filter `Tcms.Server.UnitTests` for it; the class moved in 033 C1, so that line passes with no test. Cost:
none.

**D25 (2026-12-20, B1) — `Tcms.ContractTests` stays red on three tests while the operations are stubs.**
`Should_ServeTheOperation` (the ten), `Should_NameTheSameMembers` (their bodies have no handler type) and
`Should_CompareEveryInlineShape` (the draft upload's multipart form). Not taught to skip stubs: they are the
checks that B2–B4 served what the contract declares, as in 034 B1. Cost: `ci.yml`'s `backend` job would be
red if this branch were pushed to `master` before B4.

**D26 (2026-12-20, B1) — `V18` fails on an attachment whose owner is gone; it deletes nothing.** The spec
says the table is empty in practice. No operation of the application leaves such a row, so one is for an
operator. Cost: an instance holding one cannot migrate until it is removed by hand.

**D27 (2026-12-20, TD1) — Q1's classes are cut so that each goes green in the task whose gate runs it.** Q1
lists `LimitAndDiskTests` as "AC4 on issues and on case files", and B2's gate needs that class and
`StorageUsageTests` green. Issues take no files until B3 and no upload link exists until B4. So
`LimitAndDiskTests` holds the old upload paths only, `StorageUsageTests` stages its files through case-file
uploads, and the draft and link arms of AC4 and AC13 sit in `IssueFilesTests` (B3) and
`UploadLinkAcceptanceTests` (B4). Cost: AC4 and AC13 are read across three classes.

**D28 (2026-12-20, TD1) — `issue_file_read` returns image content for PNG, JPEG, GIF and WebP only.** T1
says `image/*`, which includes SVG, TIFF and BMP, and a model takes only those four. They are also AC5's
pictures. Cost: any other image type reaches an assistant as text with the way to fetch it.

**D29 (2026-12-20, TD1) — A reference to a file that is not in the list reads "File removed".** The spec's
components give two messages: "File not available" for an unknown id, "File removed" for a removed file.
A removed row is deleted and the contract marks nothing, so after a reload the web app cannot tell them
apart, and AC9 asks for "File removed". Planned so until the owner says otherwise. Cost: another person's
unclaimed draft named in a text reads "File removed" too.

**D30 (2026-12-20, B2) — `PutStreamAsync` stages; publishing is a second call.** B2's first bullet reads as
one call that writes a temporary file, hashes, moves it and returns the facts, with the caller's row and the
move inside one transaction; the row needs the size and checksum, so a move inside that call would come before
it and a failed insert would leave bytes. It returns a `StagedBlob` instead: facts first, `Publish()` after the
insert, `Dispose()` removes what was not published. The copy also stays outside the transaction, so no
connection is held while 100 MB is written. Cost: a caller that forgets `Publish()` commits a row with no file.

**D31 (2026-12-20, B2) — The two floor checks err toward refusing.** Built as §2 says, before the write from
`Content-Length` and after it. (1) The first sits in `WithUploadLimits`, so no byte of a refused body is
buffered; it therefore answers `507` before the endpoint's own `403` or `404`. (2) The second reads the free
space there is. A multipart file over 1 MiB is already buffered in the process's temporary directory (D23);
where that shares the attachment volume, the file is on it twice at that moment, so it passes only with about
twice its size above the floor. Not chosen: discounting the buffer, which cannot tell whether the two share a
volume and would let a write through on one where they do not. Cost: within 200 MB of the floor an upload that
would have fitted is refused; no upload that breaches it is accepted.

**D32 (2026-12-20, B3) — The claim is one conditional `UPDATE` in `IssueFiles`; `ClaimForIssue` and `ClaimForComment`
are removed.** The spec's components and B1 put the claim on the `Attachment` entity. A loaded row cannot tell that
another save claimed it first, so two saves would both write and the last would win, where §2 says exactly one.
`ExecuteUpdate … WHERE owner_type = 'DRAFT' AND owner_id AND project_id` answers how many it took. The two methods had
no caller left, and they and their four unit tests are deleted. Cost: the only-from-draft rule is held by the query and
the acceptance tests, not by the entity.

**D33 (2026-12-20, B3) — A removal's audit rows commit with the file rows, before the bytes go.** §2 and B3's prompt
read "row, then bytes, then an `AuditEvent`", and the case-file pattern deletes the bytes before its commit. The spec
also says a failure between the two leaves bytes, never a reference to nothing, and the audit row is the only record
left of the file. So: rows and audit in one save, then the bytes; a delete that fails is logged with its key and
counted. Cost: none.

**D34 (2026-12-20, B4) — The link's public origin is `Tcms:Invitation:BaseUrl`.** §2 writes
`<public origin>` and names no setting. That option is the one public origin the server is configured with
(the OIDC landing uses it too); deriving it from the request would trust the `Host` header. No new key. Cost:
`TCMS_BASE_URL` must be an address that proxies `/api`; a compose stack without the SPA's dev server hands out
links on 5173 that nothing answers.

**D35 (2026-12-20, B4) — A link's expiry is judged when the request arrives.** §2 reads as one check inside one
transaction. The file is streamed outside it (D30), so the check comes before the body is read, and the
transaction asks again only whether the link is unspent and the issuer may write. Cost: a send begun at 14:59
may be stored after 15:00.

**D36 (2026-12-20, B4) — The `PUT` enters the company in child DI scopes, not in the request's.** §2 says
`ICompanyContext.EnterCompany` "as the API-token path does"; that path reads in scopes of their own, and a
request that carries a session has already entered one. So the request's scope is never touched and a session
sent with a file is ignored. Cost: none.

**D37 (2026-12-20, B4) — The secret is found by its digest; there is no constant-time comparison in code.**
B4's prompt asks for one. The lookup is the primary key on the SHA-256, so a `FixedTimeEquals` after it would
compare two equal strings. What an index lookup's timing could tell is about a digest, which gives no way back
to a secret; the API-token path works the same way. Cost: none.

**D38 (2026-12-20, B4) — The anonymous `PUT` has no rate limit.** The `/auth` buckets are shared by
invitations and sign-in callbacks, and an assistant sending many files would spend them. The token is 256
bits and an unknown one costs one indexed read. Cost: a flood of unknown tokens is bounded only by the proxy.

**D39 (2026-12-20, T1) — The six tools carry the surface's `tcms_` prefix, and `issue_get` is
`tcms_read_issue`.** `tcms_issue_attach`, `tcms_issue_files`, `tcms_issue_file_read`,
`tcms_issue_file_remove`, `tcms_comment_edit`, `tcms_comment_delete`. Every other tool on the server is
prefixed, and a second convention inside one surface is a defect. The contract is §3.13 of
`docs/specs/2026-08-08-mcp-tool-and-command-surface.md`, derived from the confirmed spec.

**D40 (2026-12-20, T1) — A session reads local paths only when the stdio entry point says so.**
`Session.localFiles` is false by default, so a new way of hosting the server cannot read its own disk on
a caller's behalf by forgetting a flag. A tool with a second shape (`hosted`) lists no `paths` there,
and refuses them if sent anyway.

**D41 (2026-12-20, T1) — What the adapters decide that the spec did not.** Over `--http`, `filename` and
`contentType` are optional and only fill the `curl` line. A picture is returned as an image only if its
first bytes match its declared type. The content type of an uploaded path comes from its extension. A
download never overwrites under a name the server chose (`--out <file>` does), and such a name never
starts with `.`. File and comment ids must be UUIDs: `..` as a comment id addresses the issue.

**D42 (2026-12-20, T1) — A file transfer has 600 s, a 413 is the caller's input and a 507 is not worth
repeating.** `TIMEOUTS.transfer`; in `client/src/core/outcome.ts`, 413 is `invalid_input` (exit 2, was
`failed`) and 507 is `unavailable` with `retryable: false`. Both apply to every command and tool.

**D43 (2026-12-20, FE1) — An epic's Goal is edited and shown like any description.** The task and the spec's
screen delta name `TaskPanels` and `StoryPanels`; AC1 and AC7 speak of every description, and the new-issue
form creates epics too, so a pasted screenshot there would read as raw Markdown. `EpicPanels` uses the same
panel. A story with no description now shows the panel, so that it can be written. Cost: none.

**D44 (2026-12-20, FE1) — A recording is read when Play is pressed.** The spec has the file become a player.
It does, but the box holds a Play button until pressed: without it, opening an issue would pull every
recording whole (OQ5), up to 100 MB each. Cost: one press.

## Answered questions (2026-12-12)

The interview's answers are in the spec's `## Decisions from the interview`. None arose while writing
this plan.

## Open questions

~~None.~~ → superseded 2026-12-20 (TD1). Ten are listed with the assumption planned on in
`docs/test-plans/035-media-on-issues-and-comments.md` §12; none stops a task. The owner's to decide first:

- **OQ1** — "File removed" against "File not available": nothing tells them apart after a reload (D29).
- **OQ2** — does AC6 reach case files, run evidence and doc-page files? They are still served `inline`.
- **OQ3** — AC16 says a sent file is on the issue; it is a draft until claimed, and is not bound to the
  link's issue.
- **OQ5** — the web app cannot point `<img>` or `<video>` at a file (bearer token, no cookie), so a video
  downloads whole before it plays. Is that enough for AC5?

## 5. Tasks

### C1 — the contract: uploads, issue files, comment edit and delete, upload links, storage usage

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** `docs/specs/openapi.yaml` carries the fourteen operations of the spec's
`### Endpoint map` with their responses (413, 507, 409 `not-your-draft`, 410 `link-expired`, 416, 206),
the changed `Attachment`, `Issue` and `IssueComment` schemas and the new `AttachDraftsInput`,
`CommentEditInput`, `UploadLink`, `CompanyStorage` and `SystemStorage`, each with its `required` array.
Both generated copies are regenerated and both fixture factories build the new shapes.
**Depends on:** —
**Budget:** ~115k. Floor 25k. Skill `tooling:tool-capability-contract` 8k. Spec `## API surface` and
`## Data flow` 6k; plan §2 3k. `openapi.yaml`'s `/issues*` paths, `/projects/{projectId}/cases/{caseId}/attachments*`
and the `Attachment`, `Issue`, `IssueComment` schemas ~18k. Both fixture factories and
`contractBodies.ts` ~8k. `openapi.yaml` modified 3k; two regenerated TypeScript copies (diff stat) 2k; fixtures 3k.
Read-back 10k. Churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts)`. Do not run the unfiltered
suites. No backend command runs here: the C# contract models are the third copy and are B1's, so from
C1 until B1 `Tcms.ContractGen.Tests` is red. Record that under As built for B1.

- Paths per the spec's endpoint map: `POST /projects/{projectId}/uploads` (multipart, `file`),
  `POST /issues/{key}/attachments`, `DELETE /issues/{key}/attachments/{attachmentId}`,
  `GET /issues/{key}/attachments/{attachmentId}/content` (`Range` header; 200, 206, 404, 416),
  `PATCH|DELETE /issues/{key}/comments/{commentId}`, `POST /issues/{key}/upload-links`,
  `PUT /upload-links/{token}` (`security: []`, raw body any type, `X-Filename` header; 201, 404, 410,
  403, 413, 507), `GET /storage-usage`, `GET /storage-usage/instance`.
- `POST /issues`, `PATCH /issues/{key}`, `POST /issues/{key}/comments`: descriptions say drafts named
  in the text are claimed (plan §2). The upload responses carry 413 and 507.
- Descriptions state the permission rule of each (plan §2), as the case-file operations do.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- **Not in C1:** server code (B1–B4), call sites (T1, FE1, FE2).
- **As built (2026-12-20):**
  - `docs/specs/openapi.yaml`: the ten new operations at `:9017`–`:9332` (`uploadDraft`,
    `attachIssueDrafts`, `deleteIssueFile`, `downloadIssueFile`, `updateIssueComment`,
    `deleteIssueComment`, `createUploadLink`, `redeemUploadLink`, `getStorageUsage`,
    `getInstanceStorageUsage`); shared responses `UploadTooLarge` and `DiskNearlyFull` (`:12443`);
    `Attachment` (`:15524`) requires `uploadedBy` and `commentId` (`uploadedBy` was already declared,
    optional); `Issue` and `IssueComment` require `attachments`; `CommentEditInput`,
    `AttachDraftsInput`, `UploadLink`, `CompanyStorage`, `SystemStorage` (`:20215`–`:20262`). Choices the
    spec left open or this task changed: D15–D19.
  - Both copies regenerated with `npm run gen:api` (openapi-typescript 7.13.0). Factories: the issue and
    comment ones carry `attachments: []`; new `anAttachment`, `anUploadLink`, `aCompanyStorage`,
    `aSystemStorage` (`frontend/src/test/fixtures.ts`) and `attachment`, `uploadLink`, `companyStorage`,
    `systemStorage` (`packages/client/src/test/fixtures.ts`). `contractBodies.ts` is unchanged.
  - Outside §3's file list, so the web app still builds: `frontend/src/api/types.ts` aliases
    `UploadLink`, `CompanyStorage`, `SystemStorage`, and five test literals gained `commentId: null`.
    No application code needed a change.
  - Gate, exit 0: 3 files, 13 tests. Also green: packages build and lint; `tierClaims`,
    `responseCredentials`, `contractExchange` (29 tests); the `cli`, `mcp` and `markdown` tests that
    serve these shapes (396); frontend build, lint and the 41 test files that do (610).
  - **For B1:** `Tcms.ContractGen.Tests` is red from here until B1 regenerates `ContractModels.g.cs`.
    `Tcms.ContractTests` (stub count, model pairing) is likely red too. No .NET command was run, so
    neither is observed.

### I1 — the lab proxy takes 100 MB uploads and upload links

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `deploy/shanks/Caddyfile` allows request bodies of 105 MB for multipart `POST` and for
`PUT /api/v1/upload-links/*`, keeps 2 MB for every other body, and its three matchers are mutually
exclusive. `caddy validate` passes on it.
**Depends on:** C1 (sequencing only: its files are disjoint, but the project runs one agent at a time).
**Budget:** ~55k. Floor 25k; skill `devops` rules 4k. Plan §2, D6, D7 3k. `Caddyfile` ~8k (read), modified
1.5k. Read-back 5k. Churn ×1.2. Under ~80k with no other `infra` task in the plan to merge with.
**Gate: own tests** — locally, from the repo root: `caddy validate --config deploy/shanks/Caddyfile --adapter caddyfile`
if `caddy` is on the PATH; otherwise `docker run --rm -v "$PWD/deploy/shanks:/c" caddy:2.8.4 caddy
validate --config /c/Caddyfile --adapter caddyfile`.
B1's `UploadLimitAgreementTest` reads this file.

- Add `@uploadLink` (`method PUT`, `path /api/v1/upload-links/*`); `request_body @uploadLink
  { max_size 105MB }`; `@multipart` `max_size 105MB`; `@notMultipart` excludes `@uploadLink`.
- Update the block's comment: why 105 MB (100 MB file plus envelope) and why a third matcher (D7).
- **Not in I1:** reloading Caddy on shanks or production (an operator step; DOC1 names it).
- **As built (2026-12-20):**
  - `deploy/shanks/Caddyfile`: `@multipart` (`:156`) and the new `@uploadLink` (`:160`) take 105MB with
    `read_timeout 5m` (`:175`–`:182`); `@notMultipart` (`:165`) is two `not` blocks and keeps 2MB. The
    server's `read_body 30s` is unchanged for every other body (D20). Both comments rewritten.
  - Gate, exit 0, `Valid configuration` on `caddy:2.8.4` and on `caddy:2.11.4` (the lab's), with a
    throwaway certificate pair mounted at `/etc/caddy/tls` (D21).
  - `caddy adapt`: `max_size` is `105000000` bytes on both uploads and `2000000` elsewhere; the three
    matchers are exclusive.
  - Also driven, once, not kept as a test: the unmodified file in a container with a stub on `:8080`.
    Multipart and upload-link bodies of 100 MiB pass; 105,000,001 bytes, a 2,000,001-byte JSON body,
    and 3 MB under the wrong method or type answer 413. A 39 s upload of 4 MB passes on HTTP/1.1 and
    HTTP/2 while a slow JSON body is still cut at 30 s; the old file cut the multipart one at 30 s.
  - **Unverified:** the file is not loaded on the lab; the Funnel path is not exercised; nothing drove
    an upload past the 5-minute bound.
  - **For B1:** the file holds four `max_size` values, not three: 105MB, 105MB and 2MB under
    `handle /api/*`, and 1MB in `(mcp_upstream)`. Caddy's MB is decimal (D20's second half).

### B1 — V17, V18, three owner types, 100 MB limits and 501 stubs

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `backend/db/migrations/V17__issue_media.sql` and `V18__attachment_project_backfill.sql`
apply on an empty database after `V16`. `AttachmentOwner` holds `Issue`, `IssueComment` and `Draft` and
equals the live `CHECK` (`CaseAttachmentEndpointTests`). `upload_link` is RLS-forced and
`upload_link_lookup` is on the ERD §0.1 exception list, which `SchemaConventionTests` reads.
`StorageOptions` defaults to 100 MiB / 105 MiB with a 1 MiB memory threshold and the two free-space
percentages, and `UploadLimitAgreementTests` proves the Caddyfile agrees. The C# contract models are
regenerated; the ten new operations answer `501` problem bodies from the contract stub table; the
three changed ones return `attachments: []`.
**Depends on:** C1 (the contract the stubs answer for), I1 (the Caddyfile the agreement test reads).
**Budget:** ~140k. Floor 25k; skills `be-dotnet` 8k and `data:data-migrations` 8k. Plan §2, D8, D9, D13
6k; spec `## Data model` 6k. `V1`'s `attachment` and `api_token_lookup` blocks ~6k,
`Persistence/Attachment*.cs`, `AttachmentOwner.cs`, `StorageOptions.cs`, `UploadLimits.cs` ~8k,
`SchemaConventionTests` ~8k, the ERD §0.1 table ~6k. V17 and V18 created 4k; entity and enum modified
3k; scaffold output and `ContractModels.g.cs` (diff stat only) 3k; one test created 2k; ERD row 1.5k.
Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet run --project tools/Tcms.ContractGen && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test --no-build tests/Tcms.ContractGen.Tests`, `dotnet test --no-build tests/Tcms.Storage.UnitTests`,
`dotnet test --no-build tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractRouteTable"`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Schema.SchemaConventionTests|FullyQualifiedName~.Schema.SchemaModelTests|FullyQualifiedName~.Tenancy.|FullyQualifiedName~.Repository.CaseAttachmentEndpointTests"`,
then the floor over `Attachment.Behaviour.cs`, `AttachmentOwner`, `StorageOptions` and its validator. Do
not run the unfiltered suite.

- First: if `backend/db/migrations/V16__two_project_roles.sql` is missing, stop with
  `PLAN_QUEUE: BLOCKED plan 034 not landed` (D8).
- V17 per the spec's `### Tables`: `attachment.project_id uuid` (nullable) with FK `ON DELETE CASCADE`
  and `idx_attachment_project (company_id, project_id)`; the owner-type `CHECK` dropped and re-created
  with eight values; `idx_attachment_owner_created (company_id, owner_type, created_at)`; `upload_link`
  with `ENABLE` and `FORCE ROW LEVEL SECURITY` and the policy `V1` uses; `upload_link_lookup` without
  RLS, `COMMENT ON TABLE` giving the reason as `api_token_lookup`'s does; grants to `tcms_app` as `V1`'s.
- V18: backfill `project_id` from `test_case`, `execution`, step result → execution, `doc_page`,
  `artifact` (read each owner table's project column in `V1`), then `SET NOT NULL`.
- Entities, through the house scaffold (plan 025 D16), never by hand: `tools/scaffold.sh Storage
  attachment` and `tools/scaffold.sh Tracker upload_link upload_link_lookup`.
- `Attachment.Behaviour.cs`: `ProjectId` on every factory (existing callers pass their project),
  `ForDraft(...)`, `ClaimForIssue(Guid)`, `ClaimForComment(Guid)` legal only from `Draft` (else
  `InvalidOperationException`); `OwnerType` and `OwnerId` become writable after insert.
- `StorageOptions`: `MaxFileBytes` 100 MiB, `MaxRequestBytes` 105 MiB, `MinFreePercent` 5,
  `WarnFreePercent` 10, each range-checked in `StorageOptionsValidator`; `WithUploadLimits` sets the
  1 MiB memory threshold.
- Contract models: `dotnet run --project tools/Tcms.ContractGen`. Stubs: write no handler; the contract
  stub table answers the ten new operations `501` (plan 025 D9, D22). Move `ContractRouteTableTests`'
  stubbed count from 0 to 10 with a comment naming this plan.
- `UploadLimitAgreementTests` (`backend/tests/Tcms.Storage.UnitTests`): reads `StorageOptions`' two
  defaults and the three `max_size` values of `deploy/shanks/Caddyfile`, found from the repository root,
  and asserts 100 MB / 105 MB agree.
- **Not in B1:** streaming and the disk floor (B2); claiming, serving, sweeping (B3); comment edit and
  links (B4).
- **As built (2026-12-20):**
  - `backend/db/migrations/V17__issue_media.sql` (DDL) and `V18__attachment_project_backfill.sql`. V18 loops
    the companies under `app.current_company` and stops, naming company and count, on a row whose owner is
    gone (D26). No `GRANT`: the default privileges cover a new table. `backend/` was already the .NET tree.
  - Proved once on a throwaway `postgres:17`, not kept as a test: `V1`–`V16` applied as `tcms_owner`, two
    companies seeded with one attachment per owner shape (a `PLAN`-scoped artifact included), then `V17`.
    With an orphan row V18 refused and no `project_id` was set; without it, 12 of 12 rows took their owner's
    project in both companies and the column is `NOT NULL`.
  - `AttachmentOwner.Issue`, `.IssueComment`, `.Draft`. `Attachment.Behaviour.cs`: `projectId` is the third
    argument of the five owner factories, `CopyForCase` takes the source's, `ForDraft` (`:37`),
    `ClaimForIssue` (`:68`) and `ClaimForComment` (`:72`) throw unless the row is a `DRAFT`. No concurrency
    guard on a claim: B3's.
  - Scaffold: `attachment` re-run; `UploadLink` and `UploadLinkLookup` new in `Tcms.Tracker/Persistence/`,
    from a run naming all 18 tracker tables (the script's own rule), which rewrote no other file.
  - `StorageOptions.cs:32`–`:45` (100 MiB, 105 MiB, 5, 10; both percentages 0–100 in the validator).
    `UploadLimits.MemoryThresholdBytes` = 1 MiB (D23). The percentages have no reader until B2.
  - `ContractModels.g.cs` regenerated. The ten operations are on the stub table (`ContractRouteTableTests`
    pins 10). `attachments: []` in `IssueViews` and `CommentService.View`; `commentId: null` in the case and
    doc-page file views. `ExportTables` excludes `upload_link_lookup` (`:22`). ERD §0.1 has its row.
  - The four upload refusals say "100 MB", not "10 MB". Two harness inserts carry `project_id`
    (`Seed.Provisioning.cs`, `Seed.Lifecycle.cs`); `SchemaConventionTests` pins 110 policies and 15
    instance-level tables; the case-file over-limit test sends 100 MiB + 1.
  - Gate, exit 0: build 0 warnings, format clean, `ContractGen.Tests` 23, `Storage.UnitTests` 154, the
    integration filter 114. `ContractRouteTable` 5 in `Tcms.ContractTests`; the gate's `Server.UnitTests`
    filter matches nothing (D24). Branch coverage 92.4% (73 of 79) over the changed `Tcms.Storage` files.
    `UploadLimitAgreementTests` is ignored where `deploy/shanks/` is absent (the public copy).
  - Also run: the other unit and architecture projects, green. `Tcms.ContractTests` 44 of 47 (D25).
    `.Schema.`, the attachment, evidence, artifact, clone, export, issue and comment integration tests, 398
    of 399: `ExportTablesTests`' reason-list assertion, red since 033 D47.

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/035-media-on-issues-and-comments.md` has a `TP-` scenario for each of
AC1–AC18, each bound to its executor: `qa-api-dotnet` (Q1) for the API-observable ones, `tooling-engineer`
(T1) for AC15–AC17's client side, `fe-react` (FE1, FE2) for the RTL journeys, and G1's manual walk for
paste and drop in a real browser. It names the harnesses and the Definition of Ready and Done.
**Depends on:** B1 (the stubs and the schema the harness runs against).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface`
~12k. Plan §2, §4 5k. `backend/tests/Tcms.IntegrationTests/Harness/` and `CaseAttachmentEndpointTests` ~8k.
Plan created 3k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test plan is a document; the agent's own review (every criterion traced, every
executor resolves) is the check.

- **Not in TD1:** the cases (TD2) and the tests (Q1, T1, FE1, FE2).
- **As built (2026-12-20):**
  - `docs/test-plans/035-media-on-issues-and-comments.md`: `TP-001`–`TP-068` (§10), 6 `existing`, 15
    `extend`, 47 `new`; every AC1–AC18 is traced and J1–J5 are `TP-001`–`TP-005`. Harnesses in §6, Ready and
    Done in §11, ten open questions in §12. No tests and no cases were written.
  - Checked: a script over §10 (ids in order, AC1–AC18 all traced, 3 field rows of 68); every `existing`
    row's file and line read this session.
  - Found in the tree, not in the plan: the web app's bearer token means a tag cannot load a file (OQ5);
    `api.upload` and the byte read abort at 60 s (`frontend/src/api/client.ts:418`, `:501`); case, evidence
    and doc-page files are served `inline` (OQ2). Decisions D27–D29.

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/035-media-on-issues-and-comments.md` holds a case for every one of
AC1–AC18 and a journey case for each of J1–J5, each citing
`docs/specs/2026-12-12-media-on-issues-and-comments-design.md AC<k>` and its `TP-` row.
**Depends on:** TD1.
**Budget:** ~90k. Floor 25k; skill 8k. TD1 ~6k; spec `## Acceptance criteria`, `## Experience`
`### Journeys`, `## Error handling` ~12k. Suite created 6k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test-case suite is a document; the agent's review is the check.

- Boundaries: exactly 100 MB and 100 MB + 1 byte; free space just above and below 5%; a draft 23h59 and
  24h01 old; a link at 14:59 and 15:01; a link used twice; a draft of another person named in a text;
  the uploader who has since lost `project:contribute`; a Manager who is also the uploader; a file named
  `x.svg` declared `image/png`.
- **Not in TD2:** automation.
- **As built (2026-12-20):**
  - `docs/test-cases/035-media-on-issues-and-comments.md`: `TC-MEDIA-001`–`092` (17 journeys, 44 rules, 17
    states and permissions, 10 connections, 4 field; P1 71, P2 16, P3 5), with its basis beside it
    (`…-basis.md`). Every AC1–AC18 and J1–J5 has a case, and each case cites the spec's `AC<k>` and a `TP-` row.
    `TP-028`, `054`, `056`, `060` and `068` have no manual case, with the reason under *TP → TC*.
  - Checked by a script over the suite: ids in order, the `AC → TC` and `TP → TC` tables equal to the cases'
    `Source` cells. No case was run: nothing serves the new operations yet.
  - The boundary "uploader who has since lost `project:contribute`": a person who loses the grant loses sight of
    the project and gets `404`; only a CI credential reaches the `403` (`TC-MEDIA-064`).
  - New questions, `Q-1`–`Q-11` in the basis, none stopping a task. Those that reach later tasks: `Q-1` the web
    app prints sizes in decimal, so a 100 MB file reads "105 MB"; `Q-2` a `Content-Length` pre-check counts the
    multipart envelope; `Q-4` a comment naming the description's file reads "File removed"; `Q-5` single line
    breaks in existing text collapse in Markdown.
  - The disk cases need a stack whose storage filesystem is exactly 209,715,200 bytes, assumed possible and not tried.

### Q1 — API acceptance tests for the API-observable criteria

**Stack:** `qa` · **Agent:** `qa-api-dotnet`
**Deliverable:** `backend/tests/Tcms.IntegrationTests/Acceptance/Media/` holds acceptance tests for AC1,
AC3 (the claim on Create), AC4, AC5 (Range and type), AC6, AC8–AC14, AC16 and AC18, each citing its
`AC<k>` and `TP-` id, each red for its recorded reason (`501 not-implemented`, or a missing refusal on
an old upload path), except where B1's limit change already holds the criterion (AC4 on case files),
which is green and recorded so.
**Depends on:** TD1 (its scenarios), B1 (the stubs, the schema).
**Budget:** ~150k. Floor 25k; `qa-dotnet` skills 16k. TD1's rows 6k; spec `## Acceptance criteria`,
`## API surface` 12k; plan §2 3k. The harness (`Harness/TcmsAppFactory.cs`, `ApiClient.cs`, `Seed.cs`),
`CaseAttachmentEndpointTests`, `CommentEndpointTests` as patterns ~20k. Eight classes created 16k; one
shared fixture 2k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Acceptance.Media."`;
every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from
a wrong path is a wiring defect to fix here.

- Classes: `IssueFilesTests` (AC1, AC3, AC8), `LimitAndDiskTests` (AC4 on issues and on case files; AC13
  in a `TcmsAppFactory` of its own with `Storage:MinFreePercent=100`, D11), `SafeServingTests` (AC5's
  `206` for an MP4 `Range`, AC6), `FileRemovalTests` (AC9 across uploader, other Member, Manager,
  assistant token, CI token; AC12 checks bytes gone through `IAttachmentStore.Exists`),
  `CommentLifecycleTests` (AC10, AC11, no notification row on edit), `StorageUsageTests` (AC14 for both
  reads and a Member's `403`), `UploadLinkAcceptanceTests` (AC16: within 15 minutes, second use `410`,
  expired `410` by moving the harness's fake `TimeProvider`, or a row whose `expires_at` the test sets
  in the past), `FileIsolationTests` (AC18: other company `404`, no grant `404`).
- AC3's 24-hour sweep is B3's own test (`DraftSweeperTests`, fake `TimeProvider`), not an acceptance
  test.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), fixing anything.
- **As built (2026-12-20):**
  - `backend/tests/Tcms.IntegrationTests/Acceptance/Media/`: the eight classes over one `MediaTest` base
    (`MediaWorld`, `MediaSeeder`, `MediaFlow`, `StorageHost`, row sources). Every test carries its `TP-`
    category, and its `AC<k>` but for TP-064, whose row cites `R-04` (marked `AC1`, the claim by a comment).
    All 29 `TP-` rows bound to `qa-api-dotnet` have a test.
  - Gate: `dotnet build Tcms.slnx` 0 warnings, 0 errors; `dotnet format Tcms.slnx --verify-no-changes`
    exit 0; the filtered run: `Failed: 133, Passed: 5, Skipped: 0, Total: 138`.
  - Recorded reasons. **132 red on `501 not-implemented`:** CommentLifecycle 16, FileIsolation 18,
    FileRemoval 15, IssueFiles 23, SafeServing 25, StorageUsage 13, UploadLink 22. **1 red on a missing
    refusal:** `LimitAndDiskTests.Should_Answer507AndStoreNothing_When_ACaseFileWouldBreachTheDiskFloor`
    answers `201`. **5 green:** TP-025, a file of exactly 104,857,600 bytes on a case, run evidence, step
    evidence, a documentation page and as an artifact (B1's limit holds).
  - Harness added, in `Harness/`: `GeneratedFileStream`, `StreamedContent` (a streamed or raw body through
    RestSharp), clients `UploadClient`, `IssueFileClient`, `UploadLinkClient`, `StorageUsageClient`,
    stream uploads on the four older clients, comment edit and delete on `IssueClient`, `MediaProbe`,
    `Seed.Media.cs`. The parts a `501` hides were run once through a throwaway test, then removed.
  - Unverified: every assertion after a test's first `501`. No acceptance test sends run evidence, a
    documentation-page file or an artifact to a full disk (TP-029 names case files, drafts and links).

### B2 — streaming storage, the disk floor, every upload path at 100 MB, storage usage

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** `IAttachmentStore.PutStreamAsync` writes through a temp file while hashing and never
holds a file in memory; case files, run and step evidence, doc-page files and artifact files use it; an
upload that would leave less than `MinFreePercent` free answers `507 disk-nearly-full` and leaves
nothing behind; `GET /storage-usage` and `GET /storage-usage/instance` answer per the spec. Q1's
`LimitAndDiskTests` and `StorageUsageTests` are green.
**Depends on:** Q1 (the tests it turns green), B1 (same solution).
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k and `be-dotnet-database-code` 8k. Plan §2, D12, D13
4k; spec `## Components` storage and identity 4k. `src/Tcms.Storage` ~20k (read); the four calling
services ~20k. `IDiskSpace`, `FilesystemDiskSpace`, `StorageUsage` created 6k; store, `BlobRoot`,
`BlobUpload` modified 4.5k; four services modified 6k; endpoints created 2k; three unit tests 6k.
Read-back 10k. Churn ×1.2. **Split point if over:** the four calling services move to the start of B3.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`for p in Storage Repository Execution Documentation Provisioning Identity; do dotnet test --no-build tests/Tcms.$p.UnitTests || break; done`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Storage.|FullyQualifiedName~.Repository.CaseAttachment|FullyQualifiedName~.Repository.CaseClone|FullyQualifiedName~.Documentation.DocPageAttachment|FullyQualifiedName~.Documentation.ArtifactFile|FullyQualifiedName~.Execution.|FullyQualifiedName~.Provisioning.ExportCompany|FullyQualifiedName~.Identity.|FullyQualifiedName~.Acceptance.Media.LimitAndDisk|FullyQualifiedName~.Acceptance.Media.StorageUsage"`,
then the floor over `src/Tcms.Storage` and `StorageUsageEndpoints`.

- `PutStreamAsync(string key, Stream content, CancellationToken)` → `StoredBlob` facts: temp file in
  the root's directory (same filesystem, so the move is atomic), `IncrementalHash` SHA-256 fed while
  copying, `File.Move` to the final key, temp deleted in `finally`. Callers insert the row and move
  inside one transaction (spec `## Error handling`).
- The upload endpoints hand the store the multipart section's stream; none reads a file into a byte
  array.
- `IDiskSpace` and `FilesystemDiskSpace`: the `DriveInfo` of the attachment root; `Admits(long incoming)`.
  The `507` goes through `Tcms.Http`'s problem helpers.
- `StorageUsage`: `SUM(size_bytes)` grouped by `project_id` for the caller's company. The instance read
  iterates the companies and sums each inside its own `CompanyJobScope` (D12), so `tcms_app` never
  needs `BYPASSRLS` and no migration is added.
- `StorageUsageEndpoints` in `Tcms.Identity`; both operations leave the stub table.
- Move the four services' uploads to streaming; delete `PutAsync(string, ReadOnlyMemory<byte>, …)` when
  no caller is left.
- **Not in B2:** anything issue-shaped (B3, B4).
- **As built (2026-12-20):**
  - `IAttachmentStore.PutStreamAsync` (`backend/src/Tcms.Storage/IAttachmentStore.cs`) returns a `StagedBlob`
    (`Written` = `BlobFacts(SizeBytes, Checksum)`, `Publish()`, `Dispose()`), D30. `BlobRoot.StageAsync` writes
    `.tcms-upload-*` in the root, 81,920 bytes in memory at a time. `PutAsync` is gone from this port; the two
    report stores keep theirs.
  - `BlobUpload(Filename, ContentType, SizeBytes, Stream Content)`; every `Attachment.For*` factory takes
    `upload, written` where it took `upload`.
  - The four services stage, insert, publish, commit: `CaseAttachmentService`, `EvidenceService`,
    `DocPageAttachmentService`, `ArtifactWriteService`. Their endpoints hand over the part's stream.
  - Floor: `IDiskSpace`, `FilesystemDiskSpace`, `DiskSpaceExtensions.Admits`/`IsBelow`,
    `DiskNearlyFullException`; checked in `WithUploadLimits` and `FilesystemAttachmentStore` (D31), answered by
    `TcmsExceptionHandler` through `ProblemResults.DiskNearlyFull()`.
  - **Which way the multipart boundary falls (basis Q-2):** the pre-write check counts the whole
    `Content-Length`, so a multipart file that would leave exactly 5% free is refused; a raw body of the same
    size passes. D31 has the second case, a shared temp volume.
  - Usage: `StorageUsage` (`Tcms.Storage`), `StorageUsageEndpoints`, `StorageUsageService` and
    `StorageUsageViews` (`Tcms.Identity`). Both operations left the stub table; `ContractRouteTableTests` pins 8.
    `Tcms.Identity` references `Tcms.Storage`: `ModuleRules`, the `ArchitectureRulesTests` case, and
    `AddTcmsStorage()` in the Identity and Auth unit-test hosts.
  - Signals: warning log "Upload refused, the disk is nearly full" with free and total bytes; counter
    `tcms.storage.upload.refused` (`Tcms.Storage`). The two reads have the HTTP server span, and the instance
    read one `job.company` span per company.
  - Gate, exit 0: build 0 warnings, format clean; unit Storage 182, Repository 672, Execution 539,
    Documentation 267, Provisioning 98, Identity 373; integration filter 1132 of 1132. Also green:
    Architecture 153, Server 290, Auth 280, Http 150, ContractGen 23. `Tcms.ContractTests` 44 of 47, the three
    reds naming only B3's and B4's operations.
  - Branches over `src/Tcms.Storage` and `StorageUsage*`: 90.2% from unit tests, 93.2% with the integration run
    (`StorageUsage` and the usage endpoints and service are covered by the integration run only).
  - **Unverified:** the after-write refusal and a full disk mid-write are not driven over HTTP (the store's unit
    tests hold them); a refusal of a large upload before its body is read has not been seen through Kestrel or
    Caddy, where a client may see the connection close instead of the 507; a process killed mid-upload leaves
    its `.tcms-upload-*` file, which nothing sweeps. No unit test drives a failed insert: the order (stage,
    insert, publish) is what leaves no bytes.
  - Left as found: a case clone copies files without asking the floor (`Copy` is not an upload); the artifact
    form's `artifact` description part, when sent as a file, is still read whole into a string (bounded by
    100 MB, not by D23's 1 MiB).

### B3 — drafts, claiming, issue files, safe serving, issue deletion, the sweeper

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Plan §2's drafts, claim, remove, serve and issue-delete rules behave as written, and
`DraftSweeper` deletes 24-hour-old drafts. Q1's `IssueFilesTests`, `SafeServingTests`,
`FileRemovalTests` and `FileIsolationTests` are green.
**Depends on:** B2.
**Budget:** ~150k. Floor 25k; skills `be-dotnet` 8k and `be-dotnet-database-code` 8k. Plan §2, D13 5k;
spec `## Components` tracker, `## Error handling` 5k. `IssueService`, `CommentService`, the case
attachment endpoints and service as pattern ~25k. Five classes created 12k; two services modified 3k;
four unit tests 8k (`MarkdownReferencesTests`, `DraftSweeperTests`, `IssueAttachmentServiceTests`,
`ContentDispositionTests`). Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`dotnet test --no-build tests/Tcms.Tracker.UnitTests`, `dotnet test --no-build tests/Tcms.ArchitectureTests`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Tracker.|FullyQualifiedName~.Acceptance.Media.IssueFiles|FullyQualifiedName~.Acceptance.Media.SafeServing|FullyQualifiedName~.Acceptance.Media.FileRemoval|FullyQualifiedName~.Acceptance.Media.FileIsolation|FullyQualifiedName~.Acceptance.Media.LimitAndDisk"`,
then the floor over the five new classes.

- Range: serve with `Results.File(…, enableRangeProcessing: true)`, which answers `206` and `416`
  itself; set `Content-Disposition`, `X-Content-Type-Options` and `Content-Security-Policy` per §2.
- `DraftSweeper` is a `BackgroundService` on `TimeProvider`, one `CompanyJobScope` per company (§2).
- The sweeper and the claim never cross modules: `Tcms.Tracker` references `Tcms.Storage` only
  (`Tcms.ArchitectureTests`).
- The issue and comment views gain `attachments`; the issue's list includes comment files with
  `commentId`. Each operation leaves the stub table as its endpoint lands.
- **Not in B3:** comment edit and delete, upload links (B4).
- **As built (2026-12-20):**
  - The new types are in `backend/src/Tcms.Tracker/Attachments/`, not the module root §3 names (the module keeps one
    folder per feature): `UploadEndpoints`, `IssueAttachmentEndpoints`, `IssueAttachmentService` (the gated upload,
    claim by id, remove and open), `IssueFiles` (the rows: `RowsOf`, `OfIssueAsync`, `ClaimAsync`/`ClaimNamedAsync`,
    `Remove`, `RemoveAllAsync`, `SweepDraftsAsync`, `DeleteBytes`), `MarkdownReferences`, `DraftSweeper` →
    `IDraftSweepPass` → `DraftSweepPass`. `IssueFiles` is apart from the service because `IssueViews` lists files and
    the service returns an issue view. Mapped in `TcmsApp` after `MapCommentEndpoints()`.
  - Claims on save are in `IssueWriteService` (create; update only when `description` is sent) and `CommentService`
    (post); `IssueService` is the reads. Create, update and post each commit the save and the claim in one transaction.
  - The claim is one conditional `UPDATE` (D32). Removal and issue delete commit the rows and the audit rows, then
    delete the bytes (D33); each file gets one `issue.file_removed` audit row on the issue, naming it.
  - `ProblemResults.NotYourDraft()`; `Tcms.Tracker` now lets `Tcms.IntegrationTests` see its internals.
  - Contract tests: route table pins 4 stubs, `FormOperations` is 5, `FormsWithNoType` has the draft upload.
    45 of 47 green; the two reds name only B4's four operations.
  - Signals: spans `tracker.attachment.upload`, `tracker.attachment.claim`, `tracker.attachment.remove`,
    `tracker.draft.sweep`; `tcms.tracker.attachment.size`, `.claimed`, `.removed{reason}`, `.orphaned`; an information
    log per sweep that removed something, a warning naming the storage key when bytes could not be deleted.
  - Tests: unit under `tests/Tcms.Tracker.UnitTests/Attachments/`; `tests/Tcms.IntegrationTests/Tracker/DraftSweepTests`
    drives the real pass over two companies (rows and bytes), which TP-061's unit level cannot, and a claim landing
    mid-pass (the file and its bytes stay). `Tracker/ConcurrentRemovalTests`: the second of two removals is a 404 with no
    audit row. Both races are made with a held row lock, and each test was seen failing with its guard taken out.
  - Gate, exit 0: build 0 warnings, format clean; `Tracker.UnitTests` 565, `ArchitectureTests` 153, integration filter
    374 of 374. Also green: Storage 174, Server 290, `SeedDemoData` 37. One earlier integration run failed to start
    Testcontainers' cleanup container (`ResourceReaperException`, no test ran); the same command passed next.
  - Branches over `Attachments/`: 86.2% (100 of 116), unit and integration runs merged; over the plan's 80% floor. The
    repository's 90% for authorization and deletion code is not reached by count in `IssueAttachmentService` (85.4%) and
    `IssueFiles` (87.5%): what is left is span tagging, the no-company guard, async state machines and a file with no
    uploader.
  - **Unverified:** the sweeper has not been seen firing in a running host (its timing is a fake clock, its pass is
    driven directly); `Range`, the headers and a non-ASCII filename have only crossed `TestServer`, not Kestrel or
    Caddy; no telemetry has been smoked.
  - **Not handled:** a claim or a post that lands while its issue is being deleted can leave a row owned by the deleted
    issue or its comment: not served, not swept, counted in storage. Read from the code, not reproduced.

### B4 — comment edit and delete, upload links

**Stack:** `be` · **Agent:** `be-dotnet`
**Deliverable:** Plan §2's comment-edit, comment-delete and upload-link rules behave as written; the
upload-link `PUT` works with no session and resolves its company from `upload_link_lookup`. Every Q1
test is green, and none of this plan's operations is left on the contract stub table.
**Depends on:** B3.
**Budget:** ~135k. Floor 25k; skills `be-dotnet` 8k and `be-dotnet-database-code` 8k. Plan §2, D13 4k;
spec `## Components`, `## Error handling` 4k. The API-token authentication handler, the
`api_token_lookup` reads and the authentication set-up ~15k; `CommentService` and its endpoints ~8k.
`UploadLinkService`, `UploadLinkEndpoints` created 6k; comment service and endpoints modified 3k; three
unit tests 6k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes`,
`for p in Tracker Auth Tenancy; do dotnet test --no-build tests/Tcms.$p.UnitTests || break; done`,
`dotnet test --no-build tests/Tcms.Server.UnitTests --filter "FullyQualifiedName~ContractRouteTable"`,
`dotnet test --no-build tests/Tcms.IntegrationTests --filter "FullyQualifiedName~.Tracker.|FullyQualifiedName~.Auth.|FullyQualifiedName~.Tenancy.|FullyQualifiedName~.Acceptance.Media."`,
then the floor over `UploadLink*` and the comment changes.

- The `PUT` is `AllowAnonymous()` and enters the company the way the API-token path does after its
  lookup; the secret is compared by digest only; `used_at` is set in the transaction that inserts the
  draft; the body is capped by `RequestSizeLimit` metadata.
- Comment edit publishes no notification event (check what `CommentService`'s post publishes and do not
  publish it on edit).
- `ContractRouteTableTests`' stubbed count returns to 0.
- **Not in B4:** CLI and MCP (T1).
- **As built (2026-12-20):**
  - Comments (`backend/src/Tcms.Tracker/Comments/`): `CommentService.EditAsync` (`:103`), `DeleteAsync` (`:118`);
    `PATCH`/`DELETE` in `CommentEndpoints`; `IssueComment.Edit`. An edit writes no audit row, follows nobody and
    publishes nothing. A delete removes the comment's row first, then `IssueFiles.RemoveOfCommentAsync`
    (`Attachments/IssueFiles.cs:131`) locks and removes its files' rows, in one transaction; one
    `issue.comment_deleted` row names `commentId`, each file has its `issue.file_removed` row; bytes go after.
    An edit or delete that finds the comment deleted under it is a 404.
  - Upload links (`Attachments/`, B3's folder): `UploadLinkEndpoints` (`:22`, `:23`), `UploadLinkRedeemer`
    (`RedeemAsync`, `:30`; singleton, child scopes, D36), `UploadLinkService` (`IssueAsync`, `CheckAsync`,
    `StoreAsync` `:94`), `UploadLinkSecret`, `LinkRedemption`, `SentFile`; `UploadLink.Issue`/`TakesAFileAt`,
    `UploadLinkLookup.For`. Order of a send: digest → lookup → unexpired, unused, issuer holds `issue:write` →
    name and declared size → stage → one transaction (spend by a write conditional on `used_at` null, the
    permission again, insert, publish). Answers: 201 draft, 400 on `X-Filename` or `file` (empty), 403, 404
    (unknown), 410 `link-expired`, 413, 507. Only a 201 spends the link.
  - Outside §3's list: `Tcms.Auth` (`PublicRoutes.cs:20` opens a `PUT` of one link and nothing else under the
    prefix; `PublicRoute.Of` templates the token, and `PublicRouteLimitMiddleware` puts that into the span's
    `url.path`; the two other refusal logs use it too), `ProblemResults.LinkExpired()`,
    `UploadEndpoints.TypeOf`/`TooLarge`, `TcmsApp`.
  - Signals: spans `tracker.comment.edit`, `tracker.comment.delete`, `tracker.upload_link.issue`,
    `tracker.upload_link.redeem`; counters `tcms.tracker.upload_link.issued`,
    `tcms.tracker.upload_link.redeemed{outcome}`; `tcms.tracker.attachment.removed{reason=comment_deleted}`; an
    information log for every refused send, without the link. The four new spans are marked failed on an
    exception; B3's `tracker.attachment.claim` and `.remove` are not (left for G1 to see).
  - Tests of its own: `Tracker/ConcurrentCommentTests`, `Tracker/UploadLinkRedemptionTests` (grant lost
    while the send is stored, chunked empty and over-limit bodies, another person's session on the `PUT`,
    nothing of the body read for an unknown or expired link), `Tracker/UnknownIssueKeyTests`; unit tests in
    Tracker and Auth. With the guards taken out, the race and chunked tests and TP-065 failed, six in all.
    `EndpointAccessTests` lists `/upload-links/{}`; `ContractRouteTableTests` pins none.
  - Gate, exit 0: build 0 warnings, format clean; `Tracker.UnitTests` 604, `Auth.UnitTests` 292,
    `Tenancy.UnitTests` 131, `ContractTests` 47, integration filter 623 of 623. Also green: Architecture 153,
    Server 290, Http 150, and the client package's `citedFiles` and `tierClaims`. One integration run failed
    to start Testcontainers' cleanup container (`ResourceReaperException`, no test ran); it passed next.
  - Branches over `UploadLink*`, the comment files and the two `PublicRoute*` files: 87.2% (164 of 188), unit
    and integration runs merged; the four spans' exception paths are among the branches no test takes.
  - The 403 of issuing a link was not reached through the API: the narrowest caller, a CI credential, holds
    `issue:write` since 034. A unit test holds the answer.
  - **Unverified:** the `PUT` has only crossed `TestServer`: through Kestrel or Caddy a refusal sent before a
    large body is read may reach the client as a closed connection (as B2's 507); no `curl` line was run; no
    span was seen exported, the templated `url.path` included.
  - **Not handled:** a link issued by an API token still works for its 15 minutes after the token is revoked
    (the send asks what the owner may do); a link of a deleted issue still takes a file, whose draft is swept;
    nothing deletes spent or expired `upload_link` rows.

### T1 — the CLI and the MCP server attach, read and remove files and edit comments

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** The spec's CLI commands and MCP tools exist and pass tests citing AC15, AC16 and AC17:
`issue attach` (paths), `issue files`, `issue file-get`, `issue file-remove`, `issue comment --file`,
`comment edit`, `comment delete`; `issue_attach` (stdio: paths; `--http`: an upload link and no path),
`issue_files`, `issue_file_read` (image content at 5 MB or less), `issue_file_remove`, `comment_edit`,
`comment_delete`; `issue_get` lists files.
**Depends on:** C1 (same package graph), B4 (the server the tools call).
**Budget:** ~140k. Floor 25k; skill `tooling:tool-capability-contract` 8k. Spec `## Components` CLI
and MCP, AC15–AC17 4k. `packages/cli/src/writes.ts`, `reads.ts`, `commands.ts`, `packages/mcp/src/tools.ts`,
`writes.ts`, `reads.ts`, `http.ts` ~40k (read in part). Modified 6 files 9k; client helper 2k; tests
created 4 files 8k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `(cd packages && npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp src/writes.test.ts src/writeConformance.test.ts src/reads.test.ts src/http.test.ts)`.

- Multipart from Node: `FormData` with a `Blob` from `fs.openAsBlob(path)` (Node 22), so the file is
  not read into memory first.
- `issue_file_read` returns MCP `image` content (base64) only for `image/*` of 5 MB or less; otherwise
  text naming the file, its size and `tcms issue file-get <key> <id>`.
- `--http` mode: `issue_attach` refuses `paths`, calls `POST /issues/{key}/upload-links`, and returns
  the URL with a `curl -X PUT --data-binary @<file> -H 'X-Filename: <name>' -H 'Content-Type: <type>'`
  line, then accepts `draftIds` to claim.
- The delete tools keep the existing consent prompt.
- **Not in T1:** the web app.
- **As built (2026-12-20):**
  - **Where:** `packages/client/src/core/files.ts` (upload, claim, download), `packages/cli/src/download.ts`,
    the commands in `cli/src/{reads,writes}.ts`, the tools in `mcp/src/{reads,writes}.ts`. 100 commands
    and 51 tools. `frontend/src/features/help/sections.tsx` lists them (both packages' `guideCopies`
    tests require it), and the "10 MB" sentence in `openapi.yaml` is corrected, three copies regenerated.
  - **Differs:** D39–D42. A 403 on editing or deleting another's comment or file says whose it is
    instead of naming a missing key; the consent text of the two delete tools says the removal is for
    good.
  - **Gate:** exit 0 (CLI 174, MCP 235 in the named files); all packages 741 of 741; `pack:release` and
    the frontend help test green. Merged branch coverage: `files.ts` 92.5%, `download.ts` 83.3%.
  - **Live:** `packages/scripts/smoke-files.mjs`, 39 of 39 against a local compose stack (no proxy): the
    built CLI, stdio MCP, `--http` MCP and the `curl` line as printed, a non-ASCII name included. A file
    over the limit is refused with exit 2 and the 100 MB message.
  - **Unverified:** anything through Caddy or on the lab; a transfer longer than 300 s (Node's `fetch` has
    its own timeouts, which may cut it before 600 s); the closed-connection message against a real
    server; how an MCP host renders the image block.
  - **Left:** `tcms issue show` still lists no files (`issue files` does). The default consent text says
    "soft delete" for older delete tools too, unchecked.

### FE1 — Markdown, the editor, files in descriptions and new issues

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** `MarkdownText`, `MarkdownEditor`, `FileList` and `ImageViewer` exist in
`frontend/src/components/`; the issue description (TaskPanels, StoryPanels) and the new-issue form use
them; RTL tests cite AC1, AC2, AC3, AC5, AC7, AC8 and AC9 (issue files) and walk J2.
**Depends on:** C1 (the regenerated schema), B4 (the server the screens call).
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k and `design` rules 4k. Spec `## Experience` 10k;
plan §2, D10 3k. `TaskPanels`, `StoryPanels`, `IssueNewPage`, `AttachmentList`, `queries/issues.ts`,
`keys.ts`, `fixtures.ts` ~25k. Four components created 12k; one query file 2k; three screens modified
4.5k; five test files 10k; `package.json` 0.5k. Read-back 18k (build and tests). Churn ×1.2.
**Gate: own tests** — `(cd frontend && npm ci && npm run build && npm run lint && npx vitest run src/components src/features/tracker src/api)`,
then the floor over the four components.

- Pin `react-markdown` and `remark-gfm` exactly (D10); record bundle size before and after in As built.
- No `rehype-raw`; `urlTransform` allows `attachment:`, `http(s):`, `mailto:` and nothing else; an
  image whose `src` is not `attachment:` renders as a link.
- Test ids per the spec's `### Screens`.
- **Not in FE1:** comments and the Storage page (FE2).
- **As built (2026-12-20):**
  - **Components:** `MarkdownText`, `MarkdownEditor`, `FileList`, `ImageViewer` and `AttachmentView` (image,
    player or card, by `fileKind` in `lib/attachments.ts`) in `frontend/src/components/`; `useObjectUrl` and
    `useNearViewport` in `lib/`; `IssueDescriptionPanel` and `RemoveFileButton` in `features/tracker/`;
    `api/queries/attachments.ts` (`useUploadDraft`, `useRemoveIssueFile`, `useAttachmentBlob`, which moved
    from `documentation.ts`). Every key was already in `keys.ts`. Epics use the panel too (D43).
  - **Transport:** progress is an `XMLHttpRequest` behind `request` in `api/client.ts`, so `tcmsFaults` and
    the refusal mapping cover it. `api.upload` and `fetchArtifact` default to `TIMEOUTS.transfer`, 600 s
    (D42's figure), for every upload and download in the app. Cancel exists on the new surfaces only, not on
    case files or run evidence.
  - **Also changed:** the browser limit is 100 MiB wherever it was 10 (case files, evidence, artifacts); 507
    reads "The server's disk is nearly full"; `useUpdateIssue` writes the answer into the cache; a download
    takes its name from `filename*`, so a non-ASCII name no longer saves as `_`.
  - **Video (OQ5):** the recording downloads whole before it plays or seeks, and only once **Play** is
    pressed (D44). One the browser cannot play becomes a download card.
  - **TD2's open questions, undecided:** a file of exactly 100 MiB reads "105 MB" (Q-1); plain text saved
    before this feature loses single line breaks (Q-5).
  - **Bundle (D10), all JS, before → after:** 2,080,262 → 2,265,119 B raw, 583,538 → 639,317 B gzip -9.
    `react-markdown` 10.1.0 and `remark-gfm` 4.0.1 land in `IssueDetailPage`: 35.6 → 211 kB (gzip 9.1 → 61.6).
  - **Evidence:** `npm ci`, `npm run build`, `npm run lint` and the gate's Vitest run: 32 files, 1024 tests.
    Branch coverage over the four components and `AttachmentView` 92.8%. `vitest related` for `client.ts`: 1844.
  - **Seen in Chromium on a stand-in API** (no backend): the view and edit states, light, dark and 390 px,
    a synthetic `DataTransfer` paste and drop, the full-size view, the remove dialog.
  - **Unverified:** the real server or the lab; a real clipboard paste or desktop drop; playing and seeking
    a real recording.
  - **Known:** a drop inserts at the cursor, not at the drop point; after a file is removed, keyboard focus
    falls to the page; a picture still loading at 4 s shows its skeleton and does not say so.

### FE2 — comments with files, edit and delete; the Storage page

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** The comment feed renders Markdown with files, shows "edited · time", and offers Edit
(author) and Delete (author or Manager, confirmed); the Storage page at `/admin/storage` shows the
Instance Admin's and Company Admin's figures; RTL tests cite AC9 (comment files), AC10, AC11 and AC14 and
walk J1, J3, J4 and J5.
**Depends on:** FE1.
**Budget:** ~130k. Floor 25k; skills `fe-react` 8k and `design` rules 4k. Spec `## Experience` 8k.
`CommentFeed.tsx`, `router.tsx` (admin routes), `AuditLogPage` as admin pattern, `queries/admin.ts`
~20k. Page created 3k; feed modified 1.5k; router and launcher 1k; query additions 2k; four test files
8k. Read-back 15k. Churn ×1.2.
**Gate: own tests** — `(cd frontend && npm run build && npm run lint && npx vitest run src/features/tracker src/features/admin src/app src/components)`,
then the floor over the changed files.

- The launcher entry for Storage shows for `company:settings` or `system:settings` (through
  `lib/permissions.ts`); a Member reaching the URL gets the existing forbidden state.
- **Not in FE2:** anything in FE1's files beyond using them.

### G1 — the whole set, once, under the lock

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** Locally these are green: the .NET solution's build with warnings as errors and every
test project (Q1 included), the frontend build, lint and full Vitest run, the packages build, lint,
tests and release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. The
telemetry smoke finds the spans of B2–B4's endpoints and of the sweeper. TD1's Definition of Done is
checked line by line. J1–J5, paste from the clipboard and drop from the desktop are walked on the lab,
or listed as unverified in `Status:`.
**Depends on:** FE2, T1, B4, TD2, I1.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k and `engineering:verify` 8k. Plan §4, D2–D7, D13 5k.
TD1's Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12) 36k. Fixes ~25k. Churn ×1.2.
**Gate (the last runnable task: the whole set once more across the plan, in run order):**

```bash
cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
for p in tests/*/; do dotnet test --no-build "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done
dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary" \
  -filefilters:"$(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/035-media-on-issues-and-comments.md)" HEAD -- src | sed 's#.*/#+*#' | paste -sd';' -)"
cd ..
(cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel035)
(cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
(cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/035-media-on-issues-and-comments.md)" HEAD -- 'src/**/*.ts' 'src/**/*.tsx' | grep -v test | sed 's#^#--coverage.include=#'))
```

Then read "Branch coverage" in `backend/TestResults/coverage/Summary.txt`, and run the telemetry smoke:
plan 026 O1's local stack up, the acceptance tests once more with
`OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`, then `deploy/local/smoke.sh` for the spans B2–B4
named. The fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what
failed, then the whole set once to close. A Q1 test you believe wrong stays red as a dated `D<n>`.

- Re-seed the lab (`seed-demo-data`) before the walk; reload the lab's Caddy with I1's file first (an
  operator step on the lab host).
- **Not in G1:** feature work, product documentation (DOC1).

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the work-area guide in `docs/business-model/` describe files on
issues and comments, Markdown, comment edit and delete, the Storage page, and the CLI and MCP commands.
`docs/deliveries/035-media-on-issues-and-comments.md` states what people can do now, what works
differently (the 100 MB limit everywhere, editable comments) and which acceptance criteria were not
delivered, and names the production operator step (D6).
**Depends on:** G1.
**Budget:** ~110k. Floor 25k; skills `product:doc-business-model` 8k and `product:business-documentation`
8k. `docs/business-model/INDEX.md` and the work guide ~10k; `docs/features.md` issue sections ~10k; the
code at HEAD ~15k. Guides modified 6k; delivery note 3k. Read-back 6k. Churn ×1.2.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over
`docs/deliveries/`. No product code runs.

- Glossary rows *File*, *Upload link* and *Edited* (2026-12-12) gain their "Called in code".
- Screenshots from the lab only; test logins are in the owner's password manager, never in the repo.
- This task deletes the last prompt block, so it files the plan (Close-out step 8).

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

Run them in order, one session each; each block is complete on its own. Nothing runs beside anything:
consecutive tasks share the contract, the .NET solution or the frontend tree, and the project's rule is
one agent at a time (C1 and I1 have disjoint files but still run one after the other). Every gate runs
locally (plan §4). No task starts before the .NET rewrite has cut over (plan 033) and plan 034 has
landed. No prompt may
push, deploy, or reload a proxy, except G1's walk, which re-seeds the lab and reloads its Caddy only.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | — | ~115k |
| I1 | `infra` | `devops-engineer` | C1 | — | ~55k |
| B1 | `be` | `be-dotnet` | C1, I1 | — | ~140k |
| TD1 | `qa` | `qa-test-planner` | B1 | — | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | — | ~90k |
| Q1 | `qa` | `qa-api-dotnet` | TD1, B1 | — | ~150k |
| B2 | `be` | `be-dotnet` | Q1, B1 | — | ~150k |
| B3 | `be` | `be-dotnet` | B2 | — | ~150k |
| B4 | `be` | `be-dotnet` | B3 | — | ~135k |
| T1 | `ts` | `tooling-engineer` | C1, B4 | — | ~140k |
| FE1 | `fe` | `fe-react` | C1, B4 | — | ~150k |
| FE2 | `fe` | `fe-react` | FE1 | — | ~130k |
| G1 | `fe` | `fe-react` | FE2, T1, B4, TD2, I1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

C1, I1, B1, TD1, TD2, Q1, B2, B3, B4, T1 and FE1 have landed (2026-12-20); every block below is live.

---

### FE2 — comments with files, edit and delete; the Storage page (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/035-media-on-issues-and-comments.md.

Deliverable: The comment feed renders Markdown with files, shows "edited · time", and offers Edit
(author) and Delete (author or Manager, confirmed); the Storage page at /admin/storage shows the
Instance Admin's and Company Admin's figures; RTL tests cite AC9 (comment files), AC10, AC11 and AC14
and walk J1, J3, J4 and J5.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules").
2. The plan: task FE2, "Close-out — every task".
3. The spec: `## Experience` (S1, the comment-feed delta, J1, J3, J4, J5).
4. frontend/src/features/tracker/CommentFeed.tsx; frontend/src/app/router.tsx (the /admin routes);
   the audit page under frontend/src/features/audit/ as the admin-page pattern;
   frontend/src/api/queries/admin.ts; frontend/src/lib/permissions.ts.

Do: the feed changes using FE1's components; StoragePage.tsx in frontend/src/features/admin/; the
route and the launcher entry gated on company:settings or system:settings; queries in admin.ts.

Traps:
- Edit shows for the author only; Delete for the author or a project:settings holder — gate on
  permissions, never role names.
- Optimistic delete rolls back on refusal (drivingAFailedWrite() in its test).
- Regions through DataRegion; each region loads and fails on its own.

From C1 (landed): `UploadLink`, `CompanyStorage`, `SystemStorage` are aliased in
frontend/src/api/types.ts; `CommentEditInput` is not yet. Factories `aCompanyStorage` and
`aSystemStorage` are in frontend/src/test/fixtures.ts. `diskTotalBytes - diskFreeBytes` is the used
figure; `lowSpace` is the warning.

From B4 (landed): `PATCH` answers the comment with `editedAt` and its `attachments`; an empty or blank body
is 400 on `body`; a non-author is 403 "Only the person who wrote a comment can edit it."; a refused delete is
403; a comment already deleted is 404 on both, so treat a 404 on delete as gone rather than rolling it back
into view.

From TD1 (docs/test-plans/035-media-on-issues-and-comments.md): your rows are TP-001, TP-003–TP-005, TP-040,
TP-041 (the Comment button), TP-045 and TP-046.

From FE1 (landed), reuse these:
- `MarkdownText {text, attachments, actions?}`: pass the comment's own files (`commentId === comment.id`);
  `actions(attachment)` renders what follows each file.
- `FileList {attachments, text, actions?, testId: 'Comment.Files'}`: lists what `text` does not name.
- `MarkdownEditor {value, onChange, onBusyChange, projectId, testId: 'Comment', label}` gives
  `Comment.Editor`, `.AttachButton`, `.Input`. `onBusyChange` is true while a file uploads **or has failed**:
  disable Comment and Save on it. Mount it under a `key` per comment; unmounting aborts its uploads.
- `features/tracker/RemoveFileButton {issueKey, projectId, attachment, testId}` confirms and removes. Its
  hook, `useRemoveIssueFile` in `api/queries/attachments.ts`, is optimistic on the issue's cache only; a
  comment's file goes after the refetch unless you patch the comments cache there too.
- `features/tracker/IssueDescriptionPanel.tsx` is the pattern for view, edit, save and failure.
- Tests: `src/test/files.ts` (`aFile`, awaited `pasteFiles` and `dropFiles`, `holdUploads`); where a picture
  renders, mock `fetchArtifact` and `URL.createObjectURL`/`revokeObjectURL`.

From TD2: a comment resolves references against its own `attachments`, so one naming the description's file
reads "File removed" (basis Q-4, TC-MEDIA-083). Not decided: build it as the spec says and name it under
As built.

Not in FE2: changes to FE1's components beyond using them.

Inner loop, while you iterate (plan §4, D14): run only the tests that cover what you changed —
`npx vitest related --run <changed source files>` from frontend/. `npm run build`, lint and the gate
below run once, at close; a scoped run never stands in for the gate.

Gate:
  (cd frontend && npm run build && npm run lint && npx vitest run src/features/tracker src/features/admin src/app src/components)
Then the ≥ 80% branch floor over the changed files.

From T1: the help guide's tool and command lists in `features/help/sections.tsx` are done (51 tools, the
six commands). Both packages' `guideCopies.test.ts` pin them, so run those if you edit that file.

Commit: `feat(tracker-ui,admin): comment files, edit and delete; storage page (035 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (fe-react, fe)

````
Depends on: FE2, T1, B4, TD2, I1
Agent: fe-react · Stack: fe

You are `fe-react`. Task G1 of docs/plans/035-media-on-issues-and-comments.md: the whole set, once, and
whatever it finds fixed.

Deliverable: locally, the .NET solution's build with warnings as errors and every test project (Q1
included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release
pack are green; branch coverage ≥ 80% over the plan's changed files in each stack; the telemetry smoke
finds the spans of B2–B4's endpoints and of the sweeper; TD1's Definition of Done is checked line by
line; J1–J5, paste from the clipboard and drop from the desktop are walked on the lab or listed as
unverified in Status.

Read, in this order:
1. CLAUDE.md ("Commands", "Run the gates locally", "Test-harness rules the suites enforce").
2. The plan: §4, D2–D7, D13, task G1, and "Close-out — every task".
3. docs/test-plans/035-media-on-issues-and-comments.md — the Definition of Done.
4. Each landed task's As built notes in the plan.

Output (plan §4, D14): the gate builds the solution once and runs each test project with
--no-build. Send every dotnet command's output to a log file and read its tail —
`… > /tmp/035-G1-<step>.log 2>&1; tail -60 /tmp/035-G1-<step>.log` — never `| tail`: MSBuild's worker nodes
inherit the pipe and the command never returns. In the fix loop, reproduce with
`dotnet test --no-build tests/<Project> --filter "FullyQualifiedName~<Class>"` after a build, or
`npx vitest related --run <file>`.

Gate, in this order:
  cd backend && dotnet build Tcms.slnx && dotnet format Tcms.slnx --verify-no-changes
  for p in tests/*/; do dotnet test --no-build "$p" --collect:"XPlat Code Coverage" --results-directory TestResults || break; done
  dotnet tool run reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:TestResults/coverage -reporttypes:"TextSummary" -filefilters:"$(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/035-media-on-issues-and-comments.md)" HEAD -- src | sed 's#.*/#+*#' | paste -sd';' -)"
  cd ..
  (cd packages && npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel035)
  (cd frontend && npm ci && npm run build && npm run lint && npm run test:run)
  (cd frontend && npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- ../docs/plans/035-media-on-issues-and-comments.md)" HEAD -- 'src/**/*.ts' 'src/**/*.tsx' | grep -v test | sed 's#^#--coverage.include=#'))
Then "Branch coverage" in backend/TestResults/coverage/Summary.txt, and the telemetry smoke: plan 026
O1's local stack up, the acceptance tests once more with
OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317, then deploy/local/smoke.sh for the spans B2–B4 named.

Fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then
rerun the whole set once to close. Never a full run to check one fix. A failure that moves between
runs is an isolation or scheduling defect: fix it in the code, never retry until green.

Traps:
- Q1's tests are the spec: a Q1 test you believe wrong stays red as a dated D<n> with both readings,
  for the user.
- tierClaims.test.ts and citedFiles.test.ts run in the packages suite and fail on comments in any
  tree: fix them where they are.
- Backend fixes: warnings are errors; a company-owned query in a scope with no company throws
  CompanyContextMissingException; time comes from TimeProvider; `dotnet test` takes one project per
  call; `backend/` is the .NET tree after plan 033's rename (plan §4).
- Frontend: THE gate is `npm run build` (tsc -b), not `tsc --noEmit`. Measure the bundle before and
  after (D10).
- The walk: reload the lab's Caddy with I1's file (an operator step on the lab host), re-seed the lab
  (`seed-demo-data`), then J1–J5 with a real clipboard paste and a real desktop drop; or list each as
  unverified. Push and deploy nothing.
- From I1: the lab proxy gives an upload 5 minutes and every other body 30 s (D20). In the walk, make
  one upload that takes longer than 30 s (a throttled browser), or list that as unverified: a fast
  network never reaches the old bound.
- From TD1: the walk is TP-010–TP-012 (test plan §8 lists the files it needs) and the telemetry smoke
  TP-068. In TP-012, pass 60 s on a download too.

From TD2 (docs/test-cases/035-media-on-issues-and-comments.md): for the walk use TC-MEDIA-001, 002, 004,
006 and 053 (paste and drop), 033 (players) and 088 (the lab proxy). The other cases are not part of this
gate; the disk ones (044–047, 051) need a storage filesystem of a set size (Setup, E-SMALL).

From B3: the spans to smoke are `tracker.attachment.upload`, `.claim`, `.remove` and `tracker.draft.sweep`; the
metrics `tcms.tracker.attachment.size`, `.claimed`, `.removed`. Only `Tcms.IntegrationTests`'
`Tracker.DraftSweepTests` emits the sweep span, so add it to the OTLP run beside the acceptance tests.

From B4: smoke `tracker.comment.edit`, `tracker.comment.delete`, `tracker.upload_link.issue` and `.redeem`;
the metrics `tcms.tracker.upload_link.issued`, `.redeemed`. In the trace of a `PUT`, `url.path` must read
`/api/v1/upload-links/{token}` and the secret must appear in no span or log line. In the walk, send one file
to an upload link with `curl` through the lab proxy (the lab's `TCMS_BASE_URL` must be its public address),
and once with a spent link and a file of some MB, noting whether the 410 arrives.

From T1: once the walk's lab is up, `cd packages && npm run build`, then
`TCMS_URL=<lab> TCMS_TOKEN=<an assistant scoped to one project> node scripts/smoke-files.mjs` walks the CLI,
both MCP shapes and the `curl` line (it leaves one issue behind). Its over-limit step expects the API's own
refusal; behind Caddy the proxy may cut that send first, which is a finding about the message, so record
what was said. Also upload one file from the CLI slowly enough to pass 300 s, or list that as unverified.

From FE1: its screens have only run in tests and on a stand-in API. In the walk paste a real screenshot, drop
a real file, play and seek an MP4 and a WebM, open an issue's picture full size and download a file with a
non-ASCII name. The web app allows a transfer 600 s; the lab proxy cuts an upload at 300 s.

Not in G1: feature work, product documentation (DOC1).

Commit: `test: plan 035 whole set green (035 G1)`.
Close out per the plan's "Close-out — every task" before you stop — step 6, the merge, is yours.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/035-media-on-issues-and-comments.md.

Deliverable: docs/features.md and the work-area guide in docs/business-model/ describe files on issues
and comments, Markdown, comment edit and delete, the Storage page, and the CLI and MCP commands.
docs/deliveries/035-media-on-issues-and-comments.md states what people can do now, what works
differently (the 100 MB limit everywhere, editable comments) and which acceptance criteria were not
delivered, and names the production operator step (D6).

Read, in this order:
1. The plan: Status, every As built note, D6, task DOC1, "Close-out — every task".
2. docs/business-model/INDEX.md and the work-area guide it names; docs/business-model/glossary.md
   (the 2026-12-12 F2 rows).
3. docs/features.md, the issue and comment sections.
4. The code at HEAD for what landed (the components and controllers the As built notes name).

Do: update the guides in place (keep Created, add Last updated); the delivery note; give the glossary
rows File, Upload link and Edited their "Called in code".

Traps:
- Describe what landed, not what the spec hoped: read the As built notes and G1's unverified list.
- Screenshots from the lab only; test logins are in the owner's password manager, never in the repo.
- The production operator step is size and time (D6, D20): 105 MB for multipart POST and for
  PUT /api/v1/upload-links/*, and, if that proxy bounds how long a request body may take, about 5
  minutes for those two. The lab's deploy/shanks/Caddyfile shows both.
- From B1: an upload over 1 MiB is buffered in the backend container's temp directory, so that
  directory needs room for concurrent uploads of 105 MB (operator note). A form field over 1 MiB is now
  refused (D23). CLAUDE.md still says 15 migrations, `V1`–`V15`: there are 18.
- From B4: an upload link's URL is built on `TCMS_BASE_URL` (D34), which must proxy `/api`. The URL is a
  credential for 15 minutes: a proxy that writes access logs would record it (the lab's writes none;
  production's is D6's host-native one), so the operator note says to leave them off or to redact
  `/api/v1/upload-links/`. A link issued by an API token outlives the token's revocation for those minutes.
- From T1: the commands are `issue attach|files|file-get|file-remove`, `issue comment --file` and
  `comment edit|delete`; the tools are `tcms_`-prefixed (D39). The in-app help already lists them.
- You delete the last prompt block, so you file the plan (Close-out step 8).

Gate: the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: media on issues and comments delivered (035 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
