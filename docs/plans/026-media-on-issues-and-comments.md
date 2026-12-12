# 026 — Media on issues and comments — plan (2026-12-12)

**Goal:** A Member or their assistant pastes, drops or picks a screenshot, a recording or any file of up
to 100 MB into an issue's description or a comment, and it shows where it was pasted. Descriptions and
comments become Markdown; comments become editable and deletable; a file is removed by its uploader or
a Manager; the Instance Admin and Company Admins see disk use, and uploads stop before the disk fills.
The CLI and the MCP server attach and read files, the hosted MCP through one-time upload links. Spec:
`docs/specs/2026-12-12-media-on-issues-and-comments-design.md` (system plan 024, F2).

**Status:** Nothing built. Next: C1. Every acceptance test is unwritten. Requires plan 025 (F1, two
project roles) landed first: its keys `issue:write`, `project:contribute` and `project:settings` and its
migration `V16` are what this plan builds on (D8).

**Test design:** TD1 (test plan) and TD2 (test cases) cover AC1–AC18. UI journeys J1–J5 are proven by
Vitest + RTL journey tests in FE1 and FE2 and walked by hand on the lab in G1, not by a browser e2e
suite (D4).

---

## 1. What already exists, and what is missing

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
- **Sweep.** `DraftSweeper`, `@Scheduled(cron = "0 7 * * * *")`, iterates companies, opens each one's
  `CompanyContext`, deletes `DRAFT` rows with `created_at < now() − 24h` (rows first, then bytes).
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
- **Disk floor.** `tcms.storage.min-free-percent` (default `5`) and `tcms.storage.warn-free-percent`
  (default `10`). Checked before the write from `Content-Length` and after it; refusal is
  `507` with `type` `…/disk-nearly-full`. A required property with a default, so `${…:5}` is NOT the
  form in `application.yml`: write the literal value (`CLAUDE.md`, "Working agreement").
- **Upload links.** `POST /issues/{key}/upload-links` (`issue:write`) returns `{url, expiresAt}`;
  `url` is `<public origin>/api/v1/upload-links/<43-char base64url secret>`. Stored: `upload_link` row
  (RLS) and `upload_link_lookup(token_hash = sha256(secret), link_id, company_id)` (no RLS).
  `PUT /api/v1/upload-links/{token}` (raw body, `Content-Type` the file's, `X-Filename` header)
  is `permitAll` in the security chain; it resolves the company from the lookup, opens a
  `CompanyContext` for it, checks the row (unexpired, unused, issuer still holds `issue:write` on the
  project), stores a draft owned by the issuer, sets `used_at`, all in one transaction.
- **Limits.** `spring.servlet.multipart.max-file-size: 100MB`, `max-request-size: 105MB`,
  `file-size-threshold: 1MB` (parts above it go to disk, not memory). The upload-link `PUT` is capped
  at 105 MB in the controller. The lab Caddyfile allows 105 MB for multipart `POST` and for
  `PUT /api/v1/upload-links/*`.

## 3. Files and the task that owns each

| Tree | Files | Task |
|---|---|---|
| contract | `docs/specs/openapi.yaml`, `frontend/src/api/schema.d.ts`, `packages/client/src/schema.ts`, both `fixtures.ts`, both `contractBodies.ts` | C1 |
| infra | `deploy/shanks/Caddyfile` | I1 |
| backend | `V17__issue_media.sql`, `V18__attachment_project_backfill.sql`, `storage/AttachmentOwner.java`, `storage/Attachment.java`, `application.yml`, the stub controllers, `config/UploadLimitAgreementTest.java` | B1 |
| backend | `storage/AttachmentStore.java`, `FilesystemAttachmentStore.java`, `FilesystemBlobStore.java`, `BlobUpload.java`, `DiskSpace.java`, `FilesystemDiskSpace.java`, `StorageUsage.java`; `repository/CaseAttachmentService.java`, `execution/EvidenceService.java`, `documentation/DocPageAttachmentService.java`, `documentation/ArtifactWriteService.java`; `identity/StorageUsageController.java` | B2 |
| backend | `tracker/IssueAttachmentService.java`, `IssueAttachmentController.java`, `UploadController.java`, `MarkdownReferences.java`, `DraftSweeper.java`; `IssueService.java`, `CommentService.java` (claim on post) | B3 |
| backend | `tracker/CommentService.java`, `CommentController.java` (edit, delete), `UploadLinkService.java`, `UploadLinkController.java`, `UploadLink.java`, `UploadLinkRepository.java`; `auth/` security chain (`permitAll` for the `PUT`) | B4 |
| packages | `packages/cli/src/writes.ts`, `reads.ts`, `commands.ts`; `packages/mcp/src/tools.ts`, `writes.ts`, `reads.ts`; `packages/client/src/` helpers for multipart and binary reads | T1 |
| frontend | `frontend/package.json` (react-markdown, remark-gfm), `src/components/MarkdownText.tsx`, `MarkdownEditor.tsx`, `FileList.tsx`, `ImageViewer.tsx`; `src/api/queries/attachments.ts`, `keys.ts`; `features/tracker/TaskPanels.tsx`, `StoryPanels.tsx`, `IssueNewPage.tsx` | FE1 |
| frontend | `features/tracker/CommentFeed.tsx`; `features/admin/StoragePage.tsx`; `src/api/queries/admin.ts`; `src/app/router.tsx` and the launcher entry | FE2 |

## 4. Running the gates

**Every gate runs on shanks** through `~/bin/tcms-remote`, the project's standing directive
(`CLAUDE.md`, "Run the gates on `shanks`, not locally"). `~/bin/tcms-remote` syncs `$TCMS_LOCAL_DIR`,
which **defaults to `~/RiderProjects/tcms`, not this worktree**, so every command sets it:

```bash
R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.storage.*'"
R frontend "npm ci && npm run build && npm run lint && npx vitest run src/components"
R packages "npm ci && npm run build && npx vitest run --root cli src/writes.test.ts"
```

Read `docs/specs/shanks-runner-details.md` first. `Could not write XML test results` with zero
assertion failures is the fd limit (hence `ulimit -n 65535`). The remote tree is shared: one gate at a
time.

**Coverage floor.** Java: plan 025 B1's JaCoCo CSV (`backend/build/reports/jacoco/test/jacocoTestReport.csv`),
`BRANCH_COVERED ÷ (BRANCH_COVERED + BRANCH_MISSED)` over the task's changed classes, ≥ 80%.
TypeScript: `npx vitest run --coverage --coverage.reporter=text --coverage.include=<file> …`.

**What a halfway stop leaves:** each landed task's own tests green on its files. After B1 the new
endpoints answer `501` and the changed ones ignore drafts. After B2 the old upload paths take 100 MB
and stream, and the disk floor holds, while issues still take no files. After B3 issues and comments
take files in the API, but comments cannot be edited, no upload link exists, and no screen shows any
of it until FE1. The Q1 acceptance tests have not run together until G1.

## Decisions

**D1 — The spec file is dated, not numbered.** `docs/specs/` names files `YYYY-MM-DD-<name>.md`, as
plan 025 D1 recorded. Cost: none.

**D2 — Gates run on shanks through `~/bin/tcms-remote` with `TCMS_LOCAL_DIR` set to the worktree.** The
project's `CLAUDE.md` wins over the plan format's local-gate rule (`.claude/rules/product/plans.md`, "The
project wins"). Cost: one shared remote tree, so gates never overlap.

**D3 — Q1 is written in the repository's JUnit 5 + `IntegrationTestBase` harness**, not RestAssured +
TestNG, as plan 025 D5. Cost: none.

**D4 — No browser e2e suite; the journeys are RTL journey tests in FE1 and FE2 plus a manual walk in
G1.** The repository has no Playwright or Selenium harness (plan 025 D6). The spec's `## Testing` says
the same. Cost: paste and drop are proven against jsdom events, not a real browser clipboard, until G1's
walk.

**D5 — The gate task is `fe-react`**, as plan 025 D7. Cost: a backend failure found in G1 is fixed by a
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

**D8 — Plan 025 lands first.** This plan checks `issue:write`, `project:contribute` and
`project:settings`, and its migrations follow `V16`. B1 stops (`PLAN_QUEUE: BLOCKED`) if
`backend/src/main/resources/db/migration/V16__two_project_roles.sql` does not exist. Cost: F2 cannot be
built beside F1.

**D9 — Two migrations, `V17` (schema) and `V18` (backfill, then `SET NOT NULL`).** Schema and data in
separate files (`.claude/rules/data/data-migrations.md`). System plan 024 D17 left `V17` onward to later
features; F3 continues from `V19`. Cost: none.

**D10 — The Markdown renderer is `react-markdown` with `remark-gfm`, no `rehype-raw`.** Raw HTML is then
text by construction rather than by sanitising. FE1 pins exact versions at least two weeks old (read
with `npm view <pkg> time`). Cost: two runtime dependencies; FE1 measures the bundle change before and
after (`CLAUDE.md`, "Measure bundle changes before believing them").

**D11 — The disk-floor refusal tests set `tcms.storage.min-free-percent: 100`** in their own Spring
context instead of faking the filesystem. Any upload is then refused, which is what the test needs. Cost:
one extra application context in the suite.

**D12 — The instance-wide usage sum iterates companies, each inside its own `CompanyContext`.** The
`attachment` table is RLS-forced and `tcms_app` has no `BYPASSRLS`; a `SECURITY DEFINER` function
would be a second way past the policy. The instance has few companies, so one query each is cheap. Cost:
the instance read is O(companies) queries.

## Answered questions (2026-12-12)

The interview's answers are in the spec's `## Decisions from the interview`. None arose while writing
this plan.

## Open questions

None.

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
`contractBodies.ts` ~8k. `openapi.yaml` modified 3k; two regenerated copies (diff stat) 2k; fixtures 3k.
Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R packages "npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts"`;
`R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.contract.*'"`. Do not run the unfiltered
suites.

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

### I1 — the lab proxy takes 100 MB uploads and upload links

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `deploy/shanks/Caddyfile` allows request bodies of 105 MB for multipart `POST` and for
`PUT /api/v1/upload-links/*`, keeps 2 MB for every other body, and its three matchers are mutually
exclusive. `caddy validate` passes on it.
**Depends on:** C1 (sequencing only: its files are disjoint, but the project runs one agent at a time).
**Budget:** ~55k. Floor 25k; skill `devops` rules 4k. Plan §2, D6, D7 3k. `Caddyfile` ~8k (read), modified
1.5k. Read-back 5k. Churn ×1.2. Under ~80k with no other `infra` task in the plan to merge with.
**Gate: own tests** — `R backend "caddy validate --config ../deploy/shanks/Caddyfile --adapter caddyfile"`
if `caddy` is on shanks' PATH (`docs/specs/shanks-runner-details.md`); otherwise `docker run --rm -v
"$PWD/deploy/shanks:/c" caddy:2.8.4 caddy validate --config /c/Caddyfile --adapter caddyfile` on shanks.
B1's `UploadLimitAgreementTest` reads this file.

- Add `@uploadLink` (`method PUT`, `path /api/v1/upload-links/*`); `request_body @uploadLink
  { max_size 105MB }`; `@multipart` `max_size 105MB`; `@notMultipart` excludes `@uploadLink`.
- Update the block's comment: why 105 MB (100 MB file plus envelope) and why a third matcher (D7).
- **Not in I1:** reloading Caddy on shanks or production (an operator step; DOC1 names it).

### B1 — V17, V18, three owner types, 100 MB limits and 501 stubs

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** `V17__issue_media.sql` and `V18__attachment_project_backfill.sql` apply on an empty
database after `V16`. `AttachmentOwner` holds `ISSUE`, `ISSUE_COMMENT`, `DRAFT` and equals the live
`CHECK` (`CaseAttachmentEndpointTest`). `upload_link` is RLS-forced and `upload_link_lookup` is on
`SchemaConventionTest`'s exception list and the ERD §0.1 list. `application.yml` sets 100MB / 105MB /
1MB threshold and the two `tcms.storage.*` percentages, and `UploadLimitAgreementTest` proves the
Caddyfile agrees. The ten new operations answer `501` problem bodies; the three changed ones return
`attachments: []`.
**Depends on:** C1 (the contract the stubs implement), I1 (the Caddyfile the agreement test reads).
**Budget:** ~140k. Floor 25k; skills `be-java` 8k and `data:data-migrations` 8k. Plan §2, D8, D9 5k; spec
`## Data model` 6k. `V1`'s `attachment` and `api_token_lookup` blocks ~6k, `Attachment.java`,
`AttachmentOwner.java` ~6k, `SchemaConventionTest` ~8k, `ConfigConventionTest` as pattern ~5k, the ERD
§0.1 table ~6k. V17 and V18 created 4k; entity and enum modified 3k; 4 stub controllers 8k; one test
created 2k; ERD row 1.5k; yml 0.5k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew compileJava compileTestJava && ./gradlew test --tests 'com.tcms.tenancy.SchemaConventionTest' --tests 'com.tcms.tenancy.RlsIsolationTest' --tests 'com.tcms.repository.CaseAttachmentEndpointTest' --tests 'com.tcms.config.*' --tests 'com.tcms.storage.*' --tests 'com.tcms.contract.*' jacocoTestReport"`,
then the floor over `Attachment`, `AttachmentOwner` and the stubs. Do not run the unfiltered suite.

- First: if `V16__two_project_roles.sql` is missing, stop with `PLAN_QUEUE: BLOCKED plan 025 not landed` (D8).
- V17 per the spec's `### Tables`: `attachment.project_id uuid` (nullable) with FK `ON DELETE CASCADE`
  and `idx_attachment_project (company_id, project_id)`; the owner-type `CHECK` dropped and re-created
  with eight values; `idx_attachment_owner_created (company_id, owner_type, created_at)`; `upload_link`
  with `ENABLE` and `FORCE ROW LEVEL SECURITY` and the policy `V1` uses; `upload_link_lookup` without
  RLS, `COMMENT ON TABLE` giving the reason as `api_token_lookup`'s does; grants to `tcms_app` as `V1`'s.
- V18: backfill `project_id` from `test_case`, `execution`, step result → execution, `doc_page`,
  `artifact` (read each owner table's project column in `V1`), then `SET NOT NULL`.
- `Attachment`: `projectId` on every factory (existing callers pass their project), `forDraft(...)`,
  `claimForIssue(UUID)`, `claimForComment(UUID)` legal only from `DRAFT` (else `IllegalStateException`);
  `owner_type` and `owner_id` lose `updatable = false`.
- Stubs (`application/problem+json`, `type` `…/not-implemented`) for the ten new operations.
- `UploadLimitAgreementTest` (in `com.tcms.config`): reads `application.yml`'s two sizes and the
  Caddyfile's three `max_size` values and asserts 100MB / 105MB agree; `deploy/` is already a declared
  test input in `build.gradle.kts` (check; add if not).
- **Not in B1:** streaming and the disk floor (B2); claiming, serving, sweeping (B3); comment edit and
  links (B4).

### TD1 — the test plan

**Stack:** `qa` · **Agent:** `qa-test-planner`
**Deliverable:** `docs/test-plans/026-media-on-issues-and-comments.md` has a `TP-` scenario for each of
AC1–AC18, each bound to its executor: `qa-api-java` (Q1) for the API-observable ones, `tooling-engineer`
(T1) for AC15–AC17's client side, `fe-react` (FE1, FE2) for the RTL journeys, and G1's manual walk for
paste and drop in a real browser. It names the harnesses and the Definition of Ready and Done.
**Depends on:** B1 (the stubs and the schema the harness runs against).
**Budget:** ~85k. Floor 25k; skill 8k. Spec `## Acceptance criteria`, `## Testing`, `## API surface`
~12k. Plan §2, §4 5k. `IntegrationTestBase.java` and `CaseAttachmentEndpointTest` as the harness ~8k.
Plan created 3k. Read-back 6k. Churn ×1.2.
**Gate: none** — a test plan is a document; the agent's own review (every criterion traced, every
executor resolves) is the check.

- **Not in TD1:** the cases (TD2) and the tests (Q1, T1, FE1, FE2).

### TD2 — the test cases

**Stack:** `qa` · **Agent:** `qa-test-case-designer`
**Deliverable:** `docs/test-cases/026-media-on-issues-and-comments.md` holds a case for every one of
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

### Q1 — API acceptance tests for the API-observable criteria

**Stack:** `qa` · **Agent:** `qa-api-java`
**Deliverable:** `backend/src/test/java/com/tcms/acceptance/media/` holds acceptance tests for AC1, AC3
(the claim on Create), AC4, AC5 (Range and type), AC6, AC8–AC14, AC16 and AC18, each citing its
`AC<k>` and `TP-` id, each red for its recorded reason (`501 not-implemented`, or a missing refusal on
an old upload path), except where B1's limit change already holds the criterion (AC4 on case files),
which is green and recorded so.
**Depends on:** TD1 (its scenarios), B1 (the stubs, the schema).
**Budget:** ~150k. Floor 25k; skills `qa-java:qa-api-java` 8k and `qa-java:test-first` 8k. TD1's rows
6k; spec `## Acceptance criteria`, `## API surface` 12k; plan §2 3k. `IntegrationTestBase`,
`CaseAttachmentEndpointTest`, `CommentEndpointTest` as patterns ~20k. Eight classes created 16k; one
shared fixture 2k. Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.acceptance.media.*'"`;
every test runs and fails for its recorded reason. Red on a compile error, a wrong URL or a `404` from
a wrong path is a wiring defect to fix here.

- Classes: `IssueFilesTest` (AC1, AC3, AC8), `LimitAndDiskTest` (AC4 on issues and on case files; AC13
  in its own context with `tcms.storage.min-free-percent=100`, D11), `SafeServingTest` (AC5's `206` for
  an MP4 `Range`, AC6), `FileRemovalTest` (AC9 across uploader, other Member, Manager, assistant token,
  CI token; AC12 checks bytes gone through `AttachmentStore.exists`), `CommentLifecycleTest` (AC10,
  AC11, no notification row on edit), `StorageUsageTest` (AC14 for both reads and a Member's `403`),
  `UploadLinkAcceptanceTest` (AC16: within 15 minutes, second use `410`, expired `410` via the
  `Clock` bean the harness exposes, or a row whose `expires_at` the test sets in the past),
  `FileIsolationTest` (AC18: other company `404`, no grant `404`).
- AC3's 24-hour sweep is B3's own test (`DraftSweeperTest`, injected clock), not an acceptance test.
- **Read-only from here:** every later task but G1 treats these tests as the spec.
- **Not in Q1:** UI tests (FE1, FE2), package tests (T1), fixing anything.

### B2 — streaming storage, the disk floor, every upload path at 100 MB, storage usage

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** `AttachmentStore.putStream` writes through a temp file while hashing and never holds a
file in memory; case files, run and step evidence, doc-page files and artifact files use it; an upload
that would leave less than `min-free-percent` free answers `507 disk-nearly-full` and leaves nothing
behind; `GET /storage-usage` and `GET /storage-usage/instance` answer per the spec. Q1's
`LimitAndDiskTest` and `StorageUsageTest` are green.
**Depends on:** Q1 (the tests it turns green), B1 (same Gradle build).
**Budget:** ~150k. Floor 25k; skills `be-java` 8k and `be-java-database-code` 8k. Plan §2 3k; spec
`## Components` storage and identity 4k. `storage/` ~20k (read); the four calling services ~20k.
`DiskSpace`, `FilesystemDiskSpace`, `StorageUsage` created 6k; store, blob store, `BlobUpload` modified
4.5k; four services modified 6k; controller created 2k; three unit tests 6k. Read-back 10k. Churn ×1.2.
**Split point if over:** the four calling services move to the start of B3.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.storage.*' --tests 'com.tcms.repository.CaseAttachmentEndpointTest' --tests 'com.tcms.repository.CaseCloneEndpointTest' --tests 'com.tcms.documentation.DocPageAttachmentEndpointTest' --tests 'com.tcms.documentation.ArtifactFileEndpointTest' --tests 'com.tcms.execution.*' --tests 'com.tcms.provisioning.ExportCompanyTest' --tests 'com.tcms.identity.*' --tests 'com.tcms.acceptance.media.LimitAndDiskTest' --tests 'com.tcms.acceptance.media.StorageUsageTest' jacocoTestReport"`,
then the floor over `storage/*` and `StorageUsageController`.

- `putStream(String key, InputStream in)` → `StoredBlob` facts: temp file in the root's directory
  (same filesystem, so the move is atomic), `DigestInputStream` for SHA-256, `Files.move(…,
  ATOMIC_MOVE)`, temp deleted in `finally`. Callers insert the row and move inside one transaction
  (spec `## Error handling`).
- `DiskSpace`: `FileStore` of the attachment root; `admits(long incoming)`.
- `StorageUsage`: `SUM(size_bytes)` grouped by `project_id` for the caller's company. The instance read
  iterates the companies and sums each inside its own `CompanyContext` (D12), so `tcms_app` never
  needs `BYPASSRLS` and no migration is added.
- Move the four services' uploads to streaming; delete `put(String, byte[])` when no caller is left.
- **Not in B2:** anything issue-shaped (B3, B4).

### B3 — drafts, claiming, issue files, safe serving, issue deletion, the sweeper

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** Plan §2's drafts, claim, remove, serve and issue-delete rules behave as written, and
`DraftSweeper` deletes 24-hour-old drafts. Q1's `IssueFilesTest`, `SafeServingTest`, `FileRemovalTest`
and `FileIsolationTest` are green.
**Depends on:** B2.
**Budget:** ~150k. Floor 25k; skills `be-java` 8k and `be-java-database-code` 8k. Plan §2 4k; spec
`## Components` tracker, `## Error handling` 5k. `IssueService`, `CommentService`,
`CaseAttachmentController`/`Service` as pattern ~25k. Five classes created 12k; two services modified
3k; four unit tests 8k (`MarkdownReferencesTest`, `DraftSweeperTest`, `IssueAttachmentServiceTest`,
`ContentDispositionTest`). Read-back 10k. Churn ×1.2.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.tracker.*' --tests 'com.tcms.architecture.*' --tests 'com.tcms.acceptance.media.IssueFilesTest' --tests 'com.tcms.acceptance.media.SafeServingTest' --tests 'com.tcms.acceptance.media.FileRemovalTest' --tests 'com.tcms.acceptance.media.FileIsolationTest' --tests 'com.tcms.acceptance.media.LimitAndDiskTest' jacocoTestReport"`,
then the floor over the five new classes.

- Range: Spring's `ResourceRegion` / `HttpRange` over the stored file.
- The sweeper and the claim never cross modules: `tracker` calls `storage`'s ports only
  (`ArchitectureRules`).
- `IssueView` and `CommentView` gain `attachments`; the issue's list includes comment files with
  `commentId`.
- **Not in B3:** comment edit and delete, upload links (B4).

### B4 — comment edit and delete, upload links

**Stack:** `be` · **Agent:** `be-java`
**Deliverable:** Plan §2's comment-edit, comment-delete and upload-link rules behave as written; the
upload-link `PUT` works with no session and resolves its company from `upload_link_lookup`. Every Q1
test is green.
**Depends on:** B3.
**Budget:** ~135k. Floor 25k; skills `be-java` 8k and `be-java-database-code` 8k. Plan §2 3k; spec
`## Components`, `## Error handling` 4k. `ApiTokenAuthenticationFilter`, the `api_token_lookup` reads,
the security chain ~15k; `CommentService`/`Controller` ~8k. `UploadLink*` four classes created 8k;
comment service and controller modified 3k; security chain 1.5k; three unit tests 6k. Read-back 10k.
Churn ×1.2.
**Gate: own tests** — `R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.tracker.*' --tests 'com.tcms.auth.*' --tests 'com.tcms.tenancy.*' --tests 'com.tcms.acceptance.media.*' jacocoTestReport"`,
then the floor over `UploadLink*` and the comment changes.

- The `PUT` opens the company context the way the API-token path does after its lookup; the secret is
  compared by digest only; `used_at` is set in the transaction that inserts the draft.
- Comment edit publishes no notification event (check what `CommentService.post` publishes and do not
  publish it on edit).
- **Not in B4:** CLI and MCP (T1).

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
**Gate: own tests** — `R packages "npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp src/writes.test.ts src/writeConformance.test.ts src/reads.test.ts src/http.test.ts"`.

- Multipart from Node: `FormData` with a `Blob` from `fs.openAsBlob(path)` (Node 22), so the file is
  not read into memory first.
- `issue_file_read` returns MCP `image` content (base64) only for `image/*` of 5 MB or less; otherwise
  text naming the file, its size and `tcms issue file-get <key> <id>`.
- `--http` mode: `issue_attach` refuses `paths`, calls `POST /issues/{key}/upload-links`, and returns
  the URL with a `curl -X PUT --data-binary @<file> -H 'X-Filename: <name>' -H 'Content-Type: <type>'`
  line, then accepts `draftIds` to claim.
- The delete tools keep the existing consent prompt.
- **Not in T1:** the web app.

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
**Gate: own tests** — `R frontend "npm ci && npm run build && npm run lint && npx vitest run src/components src/features/tracker src/api"`,
then the floor over the four components.

- Pin `react-markdown` and `remark-gfm` exactly (D10); record bundle size before and after in As built.
- No `rehype-raw`; `urlTransform` allows `attachment:`, `http(s):`, `mailto:` and nothing else; an
  image whose `src` is not `attachment:` renders as a link.
- Test ids per the spec's `### Screens`.
- **Not in FE1:** comments and the Storage page (FE2).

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
**Gate: own tests** — `R frontend "npm run build && npm run lint && npx vitest run src/features/tracker src/features/admin src/app src/components"`,
then the floor over the changed files.

- The launcher entry for Storage shows for `company:settings` or `system:settings` (through
  `lib/permissions.ts`); a Member reaching the URL gets the existing forbidden state.
- **Not in FE2:** anything in FE1's files beyond using them.

### G1 — the whole set, once, under the lock

**Stack:** `fe` · **Agent:** `fe-react`
**Deliverable:** On shanks these are green: the full backend build (compile with `-Werror` and every
test, Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and
release pack. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of
Done is checked line by line. J1–J5, paste from the clipboard and drop from the desktop are walked on
the lab, or listed as unverified in `Status:`.
**Depends on:** FE2, T1, B4, TD2, I1.
**Budget:** ~150k. Floor 25k; skills `fe-react` 8k and `engineering:verify` 8k. Plan §4, D2–D7 5k. TD1's
Definition of Done 3k. Gate output and the fix loop (12k + 2k × 12) 36k. Fixes ~25k. Churn ×1.2.
**Gate (the last runnable task: the whole set once more across the plan, in run order):**

```bash
R backend "ulimit -n 65535; ./gradlew build jacocoTestReport"
R packages "npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel026"
R frontend "npm ci && npm run build && npm run lint && npm run test:run"
R frontend "npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/026-media-on-issues-and-comments.md)" HEAD -- 'frontend/src/**/*.ts' 'frontend/src/**/*.tsx' | grep -v test | sed 's#^frontend/#--coverage.include=#')"
```

Then read the JaCoCo CSV rows for the changed Java classes. The fix loop: reproduce each failure with
the narrowest filter, fix it there, rerun only what failed, then the whole set once to close. A Q1 test
you believe wrong stays red as a dated `D<n>`.

- Re-seed the lab (`seed-demo-data`) before the walk; reload the lab's Caddy with I1's file first (an
  operator step on shanks, per `docs/specs/shanks-runner-details.md`).
- **Not in G1:** feature work, product documentation (DOC1).

### DOC1 — the documentation and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** `docs/features.md` and the work-area guide in `docs/business-model/` describe files on
issues and comments, Markdown, comment edit and delete, the Storage page, and the CLI and MCP commands.
`docs/deliveries/026-media-on-issues-and-comments.md` states what people can do now, what works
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
consecutive tasks share the contract, the Gradle build or the frontend tree, and the project's rule is
one agent at a time (C1 and I1 have disjoint files but still run one after the other). Every gate runs
on shanks through `~/bin/tcms-remote` with `TCMS_LOCAL_DIR` set to the worktree (plan §4). No prompt may
push, deploy, or reload a proxy, except G1's walk, which re-seeds the lab and reloads its Caddy only.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| C1 | `ts` | `tooling-engineer` | none | — | ~115k |
| I1 | `infra` | `devops-engineer` | C1 | — | ~55k |
| B1 | `be` | `be-java` | C1, I1 | — | ~140k |
| TD1 | `qa` | `qa-test-planner` | B1 | — | ~85k |
| TD2 | `qa` | `qa-test-case-designer` | TD1 | — | ~90k |
| Q1 | `qa` | `qa-api-java` | TD1, B1 | — | ~150k |
| B2 | `be` | `be-java` | Q1, B1 | — | ~150k |
| B3 | `be` | `be-java` | B2 | — | ~150k |
| B4 | `be` | `be-java` | B3 | — | ~135k |
| T1 | `ts` | `tooling-engineer` | C1, B4 | — | ~140k |
| FE1 | `fe` | `fe-react` | C1, B4 | — | ~150k |
| FE2 | `fe` | `fe-react` | FE1 | — | ~130k |
| G1 | `fe` | `fe-react` | FE2, T1, B4, TD2, I1 | — | ~150k |
| DOC1 | `docs` | `documenter` | G1 | — | ~110k |

All prompts are live; none has landed.

---

### C1 — the contract: uploads, issue files, comment edit and delete, upload links, storage usage (tooling-engineer, ts)

````
Depends on: none
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task C1 of docs/plans/026-media-on-issues-and-comments.md: put plan 026's
contract into docs/specs/openapi.yaml and regenerate both copies.

Deliverable: docs/specs/openapi.yaml carries the fourteen operations of the spec's `### Endpoint map`
with their responses (413, 507, 409 not-your-draft, 410 link-expired, 416, 206), the changed
Attachment, Issue and IssueComment schemas and the new AttachDraftsInput, CommentEditInput,
UploadLink, CompanyStorage and SystemStorage, each with its `required` array. Both generated copies
are regenerated and both fixture factories build the new shapes.

Read, in this order:
1. CLAUDE.md ("Working agreement", "Test-harness rules the suites enforce").
2. The plan: §2 (the rules), §4 (running the gates), task C1, "Close-out — every task".
3. docs/specs/2026-12-12-media-on-issues-and-comments-design.md: `## API surface` and `## Data flow`.
4. docs/specs/openapi.yaml: /issues (~8620), /issues/{key} (~8697), /issues/{key}/comments (~8834),
   /projects/{projectId}/cases/{caseId}/attachments* (~2510–2650) as the pattern, the Attachment
   schema (~15054), Issue (~19411), IssueComment (~19623), IssueCommentInput (~19655).

Do:
- The ten new operations and the three changed ones, per plan §2 and the spec's endpoint map.
  PUT /upload-links/{token} has `security: []`, a raw body of any type and an `X-Filename` header.
- Attachment gains uploadedBy (UserRef, nullable) and commentId (uuid, nullable); Issue and
  IssueComment gain attachments (required).
- Each operation's description states its permission rule as plan §2 gives it.
- `cd frontend && npm run gen:api`; `cd packages/client && npm run gen:api`.
- Factories in frontend/src/test/fixtures.ts and packages/client/src/test/fixtures.ts.

Traps:
- `required` does not descend: every inline object needs its own.
- contractBodies.ts has a byte-identical region across both copies (contractPairing.test.ts): edit both
  or neither.
- A path you name in a YAML description must exist on disk (citedFiles.test.ts reads docs/specs/*.yaml).
- `~/bin/tcms-remote` syncs ~/RiderProjects/tcms unless TCMS_LOCAL_DIR is set.

Not in C1: server code (B1–B4), call sites (T1, FE1, FE2).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R packages "npm ci && npm run build -w @tcms/client && npx vitest run --root client src/test/contractPairing.test.ts src/test/shapesContract.test.ts src/test/citedFiles.test.ts"
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.contract.*'"
Do not run the unfiltered suites.

Commit: `feat(contract): media on issues and comments (026 C1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### I1 — the lab proxy takes 100 MB uploads and upload links (devops-engineer, infra)

````
Depends on: C1
Agent: devops-engineer · Stack: infra

You are `devops-engineer`. Task I1 of docs/plans/026-media-on-issues-and-comments.md: let the lab's
Caddy pass 100 MB files and the upload-link PUT.

Deliverable: deploy/shanks/Caddyfile allows request bodies of 105 MB for multipart POST and for
PUT /api/v1/upload-links/*, keeps 2 MB for every other body, and its three matchers are mutually
exclusive. `caddy validate` passes on it.

Read, in this order:
1. The plan: §2 ("Limits", "Upload links"), D6, D7, task I1, "Close-out — every task".
2. deploy/shanks/Caddyfile around the `request_body` block (~line 130–160) and its comment.
3. docs/specs/shanks-runner-details.md (how to run a command on shanks).

Do:
- Add `@uploadLink` (method PUT, path /api/v1/upload-links/*) with `request_body @uploadLink
  { max_size 105MB }`; raise `@multipart` to 105MB; make `@notMultipart` exclude `@uploadLink`.
- Rewrite the block's comment: why 105 MB, why three matchers and why they must not overlap.

Traps:
- Two `request_body` directives both apply when both match (the file's own comment says so); the
  matchers must stay mutually exclusive.
- Do not reload Caddy on shanks or anywhere: that is an operator step (G1's walk, DOC1's note).

Not in I1: the server limit (B1), production's proxy (D6).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "caddy validate --config ../deploy/shanks/Caddyfile --adapter caddyfile"
  (if caddy is not on PATH there: docker run --rm -v "$PWD/../deploy/shanks:/c" caddy:2.8.4 caddy validate --config /c/Caddyfile --adapter caddyfile)

Commit: `chore(deploy): lab proxy takes 100 MB uploads and upload links (026 I1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B1 — V17, V18, three owner types, 100 MB limits and 501 stubs (be-java, be)

````
Depends on: C1, I1
Agent: be-java · Stack: be

You are `be-java`. Task B1 of docs/plans/026-media-on-issues-and-comments.md: the schema, the owner
types, the limits and the stubs.

Deliverable: V17__issue_media.sql and V18__attachment_project_backfill.sql apply on an empty database
after V16. AttachmentOwner holds ISSUE, ISSUE_COMMENT, DRAFT and equals the live CHECK
(CaseAttachmentEndpointTest). upload_link is RLS-forced and upload_link_lookup is on
SchemaConventionTest's exception list and the ERD §0.1 list. application.yml sets 100MB / 105MB / 1MB
threshold and the two tcms.storage.* percentages, and UploadLimitAgreementTest proves the Caddyfile
agrees. The ten new operations answer 501 problem bodies; the three changed ones return
`attachments: []`.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend", "Working agreement" — the `${VAR:-x}` trap).
2. The plan: §2, §4, D8, D9, task B1, "Close-out — every task".
3. The spec docs/specs/2026-12-12-media-on-issues-and-comments-design.md: `## Data model`.
4. backend/src/main/resources/db/migration/V1__initial_schema.sql: the `attachment` table and policy,
   `api_token_lookup` (~line 485), the grants; docs/specs/2026-07-30-tcms-erd.md §0.1's exception table.
5. backend/src/main/java/com/tcms/storage/Attachment.java, AttachmentOwner.java;
   backend/src/test/java/com/tcms/tenancy/SchemaConventionTest.java;
   backend/src/test/java/com/tcms/config/ConfigConventionTest.java (pattern for reading file text).

Do:
- First: if backend/src/main/resources/db/migration/V16__two_project_roles.sql does not exist, stop
  and end with `PLAN_QUEUE: BLOCKED plan 025 not landed` (D8).
- V17 and V18 exactly as plan task B1 lists them.
- Attachment: projectId on every factory; forDraft, claimForIssue, claimForComment (from DRAFT only).
- Stubs answering 501 for the ten new operations; the three changed ones return `attachments: []`.
- application.yml: max-file-size 100MB, max-request-size 105MB, file-size-threshold 1MB, and
  tcms.storage.min-free-percent: 5, tcms.storage.warn-free-percent: 10 as literals; rewrite the
  10MB comment to say why 100MB (D13 of system plan 024).
- UploadLimitAgreementTest in com.tcms.config; confirm `deploy/` is a declared test input in
  build.gradle.kts.

Traps:
- Every repository interface carries @Transactional(readOnly = true) or RLS reads return zero rows.
- `${VAR:-x}` is a silent default in application.yml; write literals.
- upload_link_lookup must be added to the SchemaConventionTest exception list with the reason, or
  that test fails on a table with company_id and no policy.
- The owner-type CHECK and the enum must be equal (CaseAttachmentEndpointTest reads the live
  constraint).

Not in B1: streaming and the disk floor (B2); claim, serve, sweep (B3); comment edit, links (B4).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew compileJava compileTestJava && ./gradlew test --tests 'com.tcms.tenancy.SchemaConventionTest' --tests 'com.tcms.tenancy.RlsIsolationTest' --tests 'com.tcms.repository.CaseAttachmentEndpointTest' --tests 'com.tcms.config.*' --tests 'com.tcms.storage.*' --tests 'com.tcms.contract.*' jacocoTestReport"
Then the ≥ 80% branch floor over Attachment, AttachmentOwner and the stubs. Do not run the unfiltered suite.

Commit: `feat(storage): issue and comment owners, V17–V18, 100 MB limits (026 B1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD1 — the test plan (qa-test-planner, qa)

````
Depends on: B1
Agent: qa-test-planner · Stack: qa

You are `qa-test-planner`. Task TD1 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: docs/test-plans/026-media-on-issues-and-comments.md has a TP- scenario for each of
AC1–AC18, each bound to its executor: qa-api-java (Q1) for the API-observable ones, tooling-engineer
(T1) for AC15–AC17's client side, fe-react (FE1, FE2) for the RTL journeys, and G1's manual walk for
paste and drop in a real browser. It names the harnesses and the Definition of Ready and Done.

Read, in this order:
1. The plan: §2, §4, D3, D4, D11, task TD1, "Close-out — every task".
2. The spec: `## Acceptance criteria`, `## Testing`, `## API surface` endpoint map,
   `## Experience` `### Journeys`.
3. backend/src/test/java/com/tcms/IntegrationTestBase.java and
   backend/src/test/java/com/tcms/repository/CaseAttachmentEndpointTest.java (the harness).

Traps:
- AC3's 24-hour sweep is a unit test in B3 (injected clock), not an acceptance test.
- AC13 runs in its own Spring context with tcms.storage.min-free-percent=100 (D11).
- There is no browser e2e harness (D4): do not plan one.

Not in TD1: the cases (TD2) and the tests.

Gate: none — the document's own review (every criterion traced, every executor resolves).

Commit: `docs(test-plans): 026 media on issues and comments (026 TD1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### TD2 — the test cases (qa-test-case-designer, qa)

````
Depends on: TD1
Agent: qa-test-case-designer · Stack: qa

You are `qa-test-case-designer`. Task TD2 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: docs/test-cases/026-media-on-issues-and-comments.md holds a case for every one of
AC1–AC18 and a journey case for each of J1–J5, each citing
`docs/specs/2026-12-12-media-on-issues-and-comments-design.md AC<k>` and its TP- row.

Read, in this order:
1. The plan: task TD2 (its boundary list), "Close-out — every task".
2. docs/test-plans/026-media-on-issues-and-comments.md.
3. The spec: `## Acceptance criteria`, `## Experience` `### Journeys`, `## Error handling`.

Do: cover every boundary task TD2 lists (100 MB ± 1 byte, 5% free, 24 h, 15 minutes, double use,
another person's draft, the uploader without project:contribute, Manager-uploader, x.svg declared
image/png).

Not in TD2: automation.

Gate: none — the suite's own review.

Commit: `docs(test-cases): 026 media on issues and comments (026 TD2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### Q1 — API acceptance tests for the API-observable criteria (qa-api-java, qa)

````
Depends on: TD1, B1
Agent: qa-api-java · Stack: qa

You are `qa-api-java`. Task Q1 of docs/plans/026-media-on-issues-and-comments.md: the acceptance tests,
red before the code.

Deliverable: backend/src/test/java/com/tcms/acceptance/media/ holds acceptance tests for AC1, AC3 (the
claim on Create), AC4, AC5 (Range and type), AC6, AC8–AC14, AC16 and AC18, each citing its AC<k> and
TP- id, each red for its recorded reason (501 not-implemented, or a missing refusal on an old upload
path), except where B1's limit change already holds the criterion (AC4 on case files), which is green
and recorded so.

Read, in this order:
1. CLAUDE.md ("Commands" for the backend, "Tenancy").
2. The plan: §2, §4, D3, D11, task Q1 (its class list), "Close-out — every task".
3. docs/test-plans/026-media-on-issues-and-comments.md (the TP- rows).
4. The spec: `## Acceptance criteria`, `## API surface`.
5. backend/src/test/java/com/tcms/IntegrationTestBase.java,
   backend/src/test/java/com/tcms/repository/CaseAttachmentEndpointTest.java,
   backend/src/test/java/com/tcms/tracker/CommentEndpointTest.java.

Do: the eight classes task Q1 names, one shared fixture for the people (uploader Member, other
Member, Manager, assistant token, CI token, a person of another company, a person with no grant).

Traps:
- A 100 MB body in a test: build it as a streamed resource, not a 100 MB byte[] literal.
- AC13's class needs its own context (tcms.storage.min-free-percent=100); keep it to one class.
- Verify "bytes gone" through AttachmentStore.exists, not by listing the directory.
- Every test must fail for its stated reason; a 404 from a wrong path is your defect.

Not in Q1: UI tests, package tests, fixing anything they find.

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.acceptance.media.*'"

Commit: `test(acceptance): media on issues and comments, red (026 Q1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B2 — streaming storage, the disk floor, every upload path at 100 MB, storage usage (be-java, be)

````
Depends on: Q1, B1
Agent: be-java · Stack: be

You are `be-java`. Task B2 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: AttachmentStore.putStream writes through a temp file while hashing and never holds a file
in memory; case files, run and step evidence, doc-page files and artifact files use it; an upload that
would leave less than min-free-percent free answers 507 disk-nearly-full and leaves nothing behind;
GET /storage-usage and GET /storage-usage/instance answer per the spec. Q1's LimitAndDiskTest and
StorageUsageTest are green.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend").
2. The plan: §2 ("Disk floor", "Limits"), §4, task B2, "Close-out — every task".
3. The spec: `## Components` (storage, identity), `## Error handling`.
4. backend/src/main/java/com/tcms/storage/package-info.java (the ordering rules), AttachmentStore.java,
   FilesystemBlobStore.java, BlobUpload.java; the four callers: repository/CaseAttachmentService.java,
   execution/EvidenceService.java, documentation/DocPageAttachmentService.java,
   documentation/ArtifactWriteService.java.

Do: what task B2 lists. The instance-wide sum iterates the companies and sums each inside its own
CompanyContext (D12); never give tcms_app BYPASSRLS and add no migration.

Traps:
- storage depends on tenancy only (package-info, ArchitectureRules): no identity import in storage.
- The temp file must be in the same filesystem as the root, or the move is a copy.
- Q1's tests are read-only for you.

Not in B2: anything issue-shaped (B3, B4).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.storage.*' --tests 'com.tcms.repository.CaseAttachmentEndpointTest' --tests 'com.tcms.repository.CaseCloneEndpointTest' --tests 'com.tcms.documentation.DocPageAttachmentEndpointTest' --tests 'com.tcms.documentation.ArtifactFileEndpointTest' --tests 'com.tcms.execution.*' --tests 'com.tcms.provisioning.ExportCompanyTest' --tests 'com.tcms.identity.*' --tests 'com.tcms.acceptance.media.LimitAndDiskTest' --tests 'com.tcms.acceptance.media.StorageUsageTest' jacocoTestReport"
Then the ≥ 80% branch floor over storage/* and StorageUsageController.

Commit: `feat(storage): streaming uploads, disk floor, usage (026 B2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B3 — drafts, claiming, issue files, safe serving, issue deletion, the sweeper (be-java, be)

````
Depends on: B2
Agent: be-java · Stack: be

You are `be-java`. Task B3 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: Plan §2's drafts, claim, remove, serve and issue-delete rules behave as written, and
DraftSweeper deletes 24-hour-old drafts. Q1's IssueFilesTest, SafeServingTest, FileRemovalTest and
FileIsolationTest are green.

Read, in this order:
1. CLAUDE.md ("Tenancy", "Backend" — the foundation-module rule).
2. The plan: §2, §4, task B3, "Close-out — every task".
3. The spec: `## Components` (tracker), `## Data flow`, `## Error handling`.
4. backend/src/main/java/com/tcms/tracker/IssueService.java, CommentService.java, IssueView.java,
   CommentView.java; repository/CaseAttachmentController.java and CaseAttachmentService.java (the
   pattern, the audit row).

Do: IssueAttachmentService, IssueAttachmentController, UploadController, MarkdownReferences,
DraftSweeper; claim on issue create/update and comment post; attachments on IssueView and CommentView;
issue delete removes its and its comments' files; unit tests MarkdownReferencesTest, DraftSweeperTest
(injected Clock), IssueAttachmentServiceTest, ContentDispositionTest.

Traps:
- The sweeper runs with no request: open each company's CompanyContext through the scope guard; never
  query across companies as tcms_app.
- Permission checks name keys (issue:write, project:contribute, project:settings, project:read), never
  role names.
- Range responses: 206 with Content-Range; 416 for an unsatisfiable range.

Not in B3: comment edit and delete, upload links (B4).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.tracker.*' --tests 'com.tcms.architecture.*' --tests 'com.tcms.acceptance.media.IssueFilesTest' --tests 'com.tcms.acceptance.media.SafeServingTest' --tests 'com.tcms.acceptance.media.FileRemovalTest' --tests 'com.tcms.acceptance.media.FileIsolationTest' --tests 'com.tcms.acceptance.media.LimitAndDiskTest' jacocoTestReport"
Then the ≥ 80% branch floor over the five new classes.

Commit: `feat(tracker): files on issues and comments (026 B3)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### B4 — comment edit and delete, upload links (be-java, be)

````
Depends on: B3
Agent: be-java · Stack: be

You are `be-java`. Task B4 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: Plan §2's comment-edit, comment-delete and upload-link rules behave as written; the
upload-link PUT works with no session and resolves its company from upload_link_lookup. Every Q1 test
is green.

Read, in this order:
1. CLAUDE.md ("Tenancy" — company context from the session only, and why lookups exist).
2. The plan: §2 ("Edit a comment", "Upload links"), §4, task B4, "Close-out — every task".
3. The spec: `## Components` (UploadLinkService, CommentService), `## Error handling`.
4. backend/src/main/java/com/tcms/auth/ApiTokenAuthenticationFilter.java and how it reads
   api_token_lookup; the security chain configuration in backend/src/main/java/com/tcms/auth/;
   tracker/CommentService.java and CommentController.java.

Do: UploadLink, UploadLinkRepository, UploadLinkService, UploadLinkController; PATCH and DELETE
comment; permitAll for PUT /api/v1/upload-links/*; unit tests for link expiry, single use and digest
lookup; comment edit sends no notification.

Traps:
- The link's secret is never stored; only its SHA-256 in upload_link_lookup.
- used_at and the draft insert share one transaction, so two concurrent PUTs cannot both succeed
  (lock the link row FOR UPDATE).
- The issuer may have lost issue:write since issuing: re-check at redeem (403).

Not in B4: CLI and MCP (T1).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew test --tests 'com.tcms.tracker.*' --tests 'com.tcms.auth.*' --tests 'com.tcms.tenancy.*' --tests 'com.tcms.acceptance.media.*' jacocoTestReport"
Then the ≥ 80% branch floor over UploadLink* and the comment changes.

Commit: `feat(tracker): comment edit and delete, upload links (026 B4)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### T1 — the CLI and the MCP server attach, read and remove files and edit comments (tooling-engineer, ts)

````
Depends on: C1, B4
Agent: tooling-engineer · Stack: ts

You are `tooling-engineer`. Task T1 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: The spec's CLI commands and MCP tools exist and pass tests citing AC15, AC16 and AC17:
issue attach (paths), issue files, issue file-get, issue file-remove, issue comment --file, comment
edit, comment delete; issue_attach (stdio: paths; --http: an upload link and no path), issue_files,
issue_file_read (image content at 5 MB or less), issue_file_remove, comment_edit, comment_delete;
issue_get lists files.

Read, in this order:
1. CLAUDE.md (the packages commands; "Test-harness rules").
2. The plan: §2 ("Upload links"), task T1, "Close-out — every task".
3. The spec: `## Components` ("Command line and MCP"), AC15–AC17.
4. packages/cli/src/writes.ts and commands.ts (how `issue attach-pr` is wired, as the pattern);
   packages/mcp/src/tools.ts, writes.ts, reads.ts, http.ts (MAX_BODY_BYTES, the --http mode).

Do: what task T1 lists; tests in the existing writes/reads/writeConformance test files of both
packages.

Traps:
- Read files with fs.openAsBlob (Node 22), never readFile into memory for the upload.
- In --http mode the MCP server must not read the caller's paths: it does not run on their machine.
- Contract conformance compares every exchange to openapi.yaml: use the fixtures, anchor path regexes.
- Delete tools keep the consent prompt.

Not in T1: the web app.

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R packages "npm ci && npm run build && npm run lint --workspaces && npx vitest run --root cli src/writes.test.ts src/writeConformance.test.ts && npx vitest run --root mcp src/writes.test.ts src/writeConformance.test.ts src/reads.test.ts src/http.test.ts"

Commit: `feat(cli,mcp): attach, read and remove files; edit and delete comments (026 T1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE1 — Markdown, the editor, files in descriptions and new issues (fe-react, fe)

````
Depends on: C1, B4
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE1 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: MarkdownText, MarkdownEditor, FileList and ImageViewer exist in frontend/src/components/;
the issue description (TaskPanels, StoryPanels) and the new-issue form use them; RTL tests cite AC1,
AC2, AC3, AC5, AC7, AC8 and AC9 (issue files) and walk J2.

Read, in this order:
1. CLAUDE.md ("Frontend", "Test-harness rules", "Measure bundle changes").
2. The plan: §2 ("Reference form", "Serve"), D10, task FE1, "Close-out — every task".
3. The spec: `## Experience` (`### Screens` deltas and shared pieces, `### Journeys` J2),
   `## Components` (Web app).
4. frontend/src/features/tracker/TaskPanels.tsx, StoryPanels.tsx, IssueNewPage.tsx;
   frontend/src/components/AttachmentList.tsx; frontend/src/api/queries/issues.ts and keys.ts.

Do: the four components; frontend/src/api/queries/attachments.ts (upload with progress through
XMLHttpRequest or fetch streams, remove), keys in keys.ts; the three screens; pin react-markdown and
remark-gfm exactly; record bundle size before and after.

Traps:
- No rehype-raw; urlTransform allows attachment:, http(s):, mailto: only; outside images render as
  links.
- One keys factory only (keys.ts); never your own QueryClient in a test (createTestQueryClient).
- Save/Create disabled while an upload runs.
- An image reserves its box (no layout shift).

Not in FE1: comments and the Storage page (FE2).

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R frontend "npm ci && npm run build && npm run lint && npx vitest run src/components src/features/tracker src/api"
Then the ≥ 80% branch floor over the four components.

Commit: `feat(tracker-ui): Markdown and files in descriptions (026 FE1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### FE2 — comments with files, edit and delete; the Storage page (fe-react, fe)

````
Depends on: FE1
Agent: fe-react · Stack: fe

You are `fe-react`. Task FE2 of docs/plans/026-media-on-issues-and-comments.md.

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

Not in FE2: changes to FE1's components beyond using them.

Gate:
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R frontend "npm run build && npm run lint && npx vitest run src/features/tracker src/features/admin src/app src/components"
Then the ≥ 80% branch floor over the changed files.

Commit: `feat(tracker-ui,admin): comment files, edit and delete; storage page (026 FE2)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### G1 — the whole set, once, under the lock (fe-react, fe)

````
Depends on: FE2, T1, B4, TD2, I1
Agent: fe-react · Stack: fe

You are `fe-react`, running plan 026's gate task: G1 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: On shanks these are green: the full backend build (compile with -Werror and every test,
Q1 included), the frontend build, lint and full Vitest run, the packages build, lint, tests and release
pack. Branch coverage ≥ 80% over the plan's changed files in each stack. TD1's Definition of Done is
checked line by line. J1–J5, paste from the clipboard and drop from the desktop are walked on the lab,
or listed as unverified in Status:.

Read, in this order:
1. CLAUDE.md ("Commands", "What CI does and does not run").
2. docs/specs/shanks-runner-details.md.
3. The plan: §4, D2–D7, task G1, "Close-out — every task".
4. docs/test-plans/026-media-on-issues-and-comments.md (Definition of Done).

Gate (the whole set, in run order):
  R() { TCMS_LOCAL_DIR="$(git rev-parse --show-toplevel)" ~/bin/tcms-remote "$@"; }
  R backend "ulimit -n 65535; ./gradlew build jacocoTestReport"
  R packages "npm ci && npm run build && npm run lint --workspaces && npm run test:run --workspaces && npm run pack:release -- --version 0.0.0 --out /tmp/rel026"
  R frontend "npm ci && npm run build && npm run lint && npm run test:run"
  R frontend "npx vitest run --coverage --coverage.reporter=text $(git diff --name-only "$(git log --diff-filter=A --format=%h -1 -- docs/plans/026-media-on-issues-and-comments.md)" HEAD -- 'frontend/src/**/*.ts' 'frontend/src/**/*.tsx' | grep -v test | sed 's#^frontend/#--coverage.include=#')"
Then read the JaCoCo CSV rows for the changed Java classes.

Fix loop: reproduce each failure with the narrowest filter, fix it there, rerun only what failed, then
the whole set once to close. Never rerun until green. A Q1 test you believe wrong stays red as a dated
D<n>.

Traps (backend, since you are a frontend specialist here):
- Every repository interface carries @Transactional(readOnly = true); a zero-row read is RLS, not
  missing data.
- `Could not write XML test results` with zero failures is the fd limit, not a red suite.
- citedFiles.test.ts and tierClaims.test.ts (packages) read comments in every tree: fix them where they
  are.
- Before the walk: reload the lab's Caddy with I1's file and re-seed (`seed-demo-data`); nothing else on
  the lab, nothing in production.

Not in G1: feature work, product documentation (DOC1).

Commit: `test: plan 026 whole set green (026 G1)`.
Close out per the plan's "Close-out — every task" before you stop.
````

### DOC1 — the documentation and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/026-media-on-issues-and-comments.md.

Deliverable: docs/features.md and the work-area guide in docs/business-model/ describe files on issues
and comments, Markdown, comment edit and delete, the Storage page, and the CLI and MCP commands.
docs/deliveries/026-media-on-issues-and-comments.md states what people can do now, what works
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
- You delete the last prompt block, so you file the plan (Close-out step 8).

Gate: the documenter's doc lint over the documents you touched and over docs/deliveries/.

Commit: `docs: media on issues and comments delivered (026 DOC1)`.
Close out per the plan's "Close-out — every task" before you stop.
````
