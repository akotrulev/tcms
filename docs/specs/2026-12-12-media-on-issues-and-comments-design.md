# Media on issues and comments — Design

**Date:** 2026-12-12 · **Written by:** `/product:plan-feature`
**System plan:** docs/plans/024-ai-first-workspace-system.md F2

## Goal

A Member, or the Member's assistant, pastes, drops or picks a screenshot, a screen recording or any
other file into an issue's description or a comment, and it shows **where it was pasted**: images
as pictures, MP4 and WebM as players, anything else as a file card. A file may be up to 100 MB, on
issues and comments and everywhere else the product takes files. Descriptions and comments become
Markdown. Comments become editable by their author and deletable by their author or a Manager. A
file is removed by its uploader or a Manager. An assistant attaches from the command line, from the
local MCP server by path, and from the hosted MCP server through a one-time upload link. It sees the
images on an issue. The Instance Admin sees how full the disk is and what each company uses; a
Company Admin sees their company's total and each project's. Uploads stop before the disk does.

Builds on the system plan's §3 *Attachment* and file storage, D13 (100 MB) and F1's keys
(`docs/specs/2026-12-12-two-project-roles-design.md`): `issue:write` (Members, assistants, CI
credentials), `project:contribute` (Members and assistants), `project:settings` (Manager). Out:
evidence on a verdict (F10 reuses this); quotas and storage beyond the local disk (deferred, system
plan §2 Scope); converting video; keeping earlier versions of a comment.

## Architecture

The existing `storage` foundation module stays the one owner of file rows and bytes (approach A of
the interview). Issues, comments and drafts become three more owners of the same `attachment` table
that cases, executions, step results, doc pages and artifacts already use, so the 100 MB limit, the
disk check and the usage sums hold for every file in one place.

- **storage** (foundation, depends on `tenancy` only — unchanged) gains a streaming write, the three
  owner types, a free-space check and a usage sum. It still knows nothing of issues or permissions.
- **tracker** owns everything issue-shaped: drafts, claiming, removing, serving issue files, comment
  edit and delete, upload links and the draft sweeper.
- **identity** serves the two storage-usage reads (company and instance), because the admin screens
  and their keys live there; it reads the sums through `storage`'s port.
- **The web app** gets one Markdown renderer and one Markdown editor, used by the description, the
  new-issue form and comments, plus a Storage page under `/admin`.
- **`@tcms/cli` and `@tcms/mcp`** get the attach, list, fetch and remove commands and tools, and the
  comment edit and delete ones.

Every upload from a person's editor is a **draft** first: uploaded the moment it is pasted, owned by
the uploader and by no issue, and **claimed** onto the issue or comment when the text that names it is
saved. This one path serves a new issue that does not exist yet, a description being edited, a comment
being written and a comment being edited, and an abandoned paste costs nothing but a sweep.

## Components

### storage

- **`AttachmentStore.putStream(key, InputStream)`** → `StoredBlob` facts (size, SHA-256). Writes to a
  temp file beside the root while hashing, then moves it into place atomically; deletes the temp file
  in `finally`. `BlobUpload` gains a streaming variant that carries no `byte[]`. **Every existing
  upload path** (case files, run evidence, step-result evidence, doc pages, artifacts) moves to it in
  this feature, because the 100 MB limit reaches them too (AC4); the `byte[]` `put` is deleted once
  no caller is left.
- **`AttachmentOwner`** gains `ISSUE`, `ISSUE_COMMENT`, `DRAFT`. `Attachment` gains `forDraft(...)`,
  `claimForIssue(issueId)`, `claimForComment(commentId)` (legal only from `DRAFT`; anything else throws)
  and a `projectId` field set by every factory.
- **`DiskSpace`** (port + filesystem adapter): `free()`, `total()` of the attachment root's file
  store, and `admits(incomingBytes)` = free after the write ≥ `tcms.storage.min-free-percent` (default
  5) of total. Injectable, so tests set the numbers.
- **`StorageUsage`**: bytes by company and by project, summed from `attachment.size_bytes`.

### tracker

- **`IssueAttachmentService`** — `uploadDraft(project, part)`, `claim(owner, ids, caller)`,
  `attach(issue, draftIds)`, `remove(issue, attachmentId, caller)`, `list(issue)`,
  `open(issue, attachmentId, range)`. Remove: the uploader holding `project:contribute`, or anyone
  holding `project:settings`. Writes an audit row naming the file.
- **`MarkdownReferences`** — pulls every `attachment:<uuid>` out of a text. The only parser of the
  reference form on the server.
- **`CommentService`** (changed) — `edit(comment, body, caller)`: author only, `issue:write`, sets
  `edited_at`, claims new drafts, sends no notification. `delete(comment, caller)`: the author holding
  `project:contribute` or anyone holding `project:settings`; deletes the comment's file rows, then the
  comment, then the bytes; writes an audit row.
- **`IssueService`** (changed) — create and update claim the drafts the description names; delete
  removes the issue's and its comments' file rows and bytes.
- **`UploadLinkService`** — `issue(issue, caller)` returns a URL holding a 256-bit secret, valid 15
  minutes; stores only its SHA-256 (in `upload_link_lookup`) and the link row. `redeem(token, stream)`
  resolves the company from the lookup, opens that company's context, checks the link row (unexpired,
  unused, issuer still holds `issue:write` on the project), stores the bytes as a draft owned by the
  issuer and marks the link used, in one transaction.
- **`DraftSweeper`** — scheduled hourly; for each company, deletes `DRAFT` rows older than 24 hours,
  then their bytes.

### identity

- **`StorageUsageController`** — `GET /storage-usage` (`company:settings`): the company's total and
  each project's. `GET /storage-usage/instance` (`system:settings`): disk total, used and free, the warning
  flag (free < 10%), and each company's total.

### Web app

- **`MarkdownText`** — renders Markdown with GitHub tables, lists and code; raw HTML is shown as text;
  links open with `rel="noopener noreferrer"`. An image whose address is `attachment:<id>` becomes the
  file of that id in the owner's `attachments` list: an image (lazy-loaded, opens full size), an
  MP4/WebM player, or a file card. An id not in the list shows "File not available"; a removed file
  "File removed". An image from any other address becomes a plain link.
- **`MarkdownEditor`** — a textarea with paste, drop and a file button. Each file uploads as a draft
  at once and inserts `![<name>](attachment:<id>)` at the cursor (a placeholder line with progress
  and cancel until it lands). A pasted clipboard image is named `screenshot-<YYYY-MM-DD-HHmmss>.png`.
  Save is disabled while any upload is running.
- **`FileList`** — files of an owner that its text does not reference, each with download and, for
  the uploader or a Manager, remove.
- **Storage page** — `/admin/storage`.

### Command line and MCP

- CLI: `tcms issue attach <key> <path…>`, `tcms issue files <key>`,
  `tcms issue file-get <key> <id> [--out <path>]`, `tcms issue file-remove <key> <id>`,
  `tcms issue comment <key> --body <text> [--file <path>…]` (files appended to the body as
  references), `tcms comment edit <key> <commentId> --body <text> [--file <path>…]`,
  `tcms comment delete <key> <commentId>`.
- MCP tools: `issue_attach` (stdio: `paths`; `--http`: no path accepted, returns an upload link and
  the `curl` line to use, then claims with `draftIds`), `issue_files`, `issue_file_read` (an image of
  5 MB or less comes back as image content; anything else as name, size, type and the CLI line to
  fetch it), `issue_file_remove`, `comment_edit`, `comment_delete`. `issue_get` lists the issue's
  files. Delete tools keep the consent prompt the MCP server already puts on deletes.

## Data flow

1. **Paste in the web app.** Editor → `POST /projects/{projectId}/uploads` (multipart) → the server
   checks the disk, streams the bytes, inserts a `DRAFT` row owned by the caller → `201 Attachment`
   → the editor swaps the placeholder for `![name](attachment:<id>)`.
2. **Save.** `POST /issues`, `PATCH /issues/{key}`, `POST /issues/{key}/comments` or
   `PATCH /issues/{key}/comments/{id}` → the server finds every `attachment:` id in the saved text,
   claims each one that is a `DRAFT` owned by the caller (owner becomes the issue or comment), and
   ignores the rest. The response carries `attachments`.
3. **Read.** Issue and comment responses list their files with a `url` to
   `GET /issues/{key}/attachments/{id}/content`, which serves Range requests so video can seek.
4. **CLI / local MCP.** Upload a draft per path, then either `POST /issues/{key}/attachments
   {draftIds}` (straight to Files) or a comment whose body names the drafts.
5. **Hosted MCP.** `POST /issues/{key}/upload-links` → `{url, expiresAt}` → the assistant `PUT`s the
   bytes to `url` → `201 Attachment` (a draft) → the assistant claims it as in step 4.
6. **Sweep.** Hourly, drafts older than 24 hours are deleted, row then bytes.

## Error handling

- **Too large:** the servlet container refuses a file over 100 MB (request over 105 MB) with 413
  before any handler runs; the editor says "Files can be up to 100 MB".
- **Disk nearly full:** checked before the write from `Content-Length` and again after it; a failure
  deletes the temp file and answers 507 `disk-nearly-full`; the editor says "The server's disk is
  nearly full — ask your administrator".
- **Write ordering on upload:** bytes go to a temp file (deleted in `finally`); the row is inserted and
  the temp file moved into place inside one transaction, so a failed move rolls the row back.
- **Write ordering on remove:** row first, then bytes, as case files do today
  (`docs/specs/openapi.yaml`, `deleteCaseFile`): a failure between them leaves bytes an operator can
  sweep, never a reference to nothing. Each removal writes an audit row with the file name.
- **Claim:** another person's draft, or a file already owned, is never claimed. Named in a text it is
  left alone and renders "File not available"; named in an explicit `draftIds` it is a 409.
- **Serving:** a row without bytes is 404, never an empty 200; a bad Range is 416. HTML, SVG and XML
  (by declared type or by extension) are served `attachment`; every file response carries
  `X-Content-Type-Options: nosniff` and `Content-Security-Policy: sandbox`.
- **Upload link:** unknown token 404; expired or used 410; the issuer no longer holding `issue:write`
  on the project 403.
- **Web:** a failed upload leaves its placeholder with retry and remove; removing a file or deleting a
  comment updates the view at once and rolls back if refused; refusals become copy through
  `lib/describeError.ts`.

## Testing

- **Backend** (Testcontainers, the .NET solution's tests, run locally; ~~`./gradlew build` on shanks~~ →
  2026-12-16, plan 035 D13): a 100 MB upload streams without the
  bytes on the heap (the multipart threshold forces disk, and the store writes from the stream) and
  one byte over is 413; draft → claim rules, including another person's draft and a non-draft; the
  remove and delete permission table across uploader, other Member, Manager, Company Admin, assistant
  and CI credential; RLS isolation for `upload_link`; `upload_link_lookup` on `SchemaConventionTest`'s
  exception list; the sweeper with an injected clock; the disk floor with an injected `DiskSpace`;
  Range and the safe-type headers; cross-company and no-grant reads answer 404; a text check that the
  server's limits (`StorageOptions`; ~~`application.yml`~~ → 2026-12-16) and `deploy/shanks/Caddyfile`
  state the same limit;
  the `owner_type` constraint and the enum stay equal, as `CaseAttachmentEndpointTest` checks today.
- **Frontend** (Vitest + RTL): `MarkdownText` shows raw HTML as text and outside images as links, and
  resolves the three file kinds; the editor's paste, drop, pick, progress, cancel and disabled Save;
  `FileList`; comment Edit and Delete shown by authorship and role; the Storage page for each admin.
- **Packages**: the CLI commands and MCP tools under contract conformance; `issue_file_read` returns
  image content at 5 MB and not above; `issue_attach` in `--http` mode returns a link and accepts no
  path.
- **QA**: `qa-api-java` over the endpoints and the permission table. The journeys "paste a
  screenshot into a new issue and see it after Create" and "post a comment with a recording and play
  it" are Vitest + RTL journey tests plus a manual walk on the lab: the repository has no browser e2e
  harness, as plan 034 D6 recorded, and building one is not this feature's work.

## Acceptance criteria

- **AC1** — A Member editing an issue's description pastes a screenshot; after Save every reader of
  the issue sees the picture at the place it was pasted.
- **AC2** — Dropping a file onto, or picking one into, the description editor, the new-issue form or a
  comment editor uploads it and places it where it was dropped or at the cursor.
- **AC3** — A screenshot pasted while writing a new issue is on the issue once Create is pressed; one
  pasted into a new-issue form that is abandoned is gone from the disk 24 hours later.
- **AC4** — A file of exactly 100 MB attaches; a larger one is refused with "Files can be up to
  100 MB". The same limit holds on test cases, run evidence and doc pages.
- **AC5** — PNG, JPEG, GIF and WebP show as pictures that open full size; MP4 and WebM play in place
  and can be skipped forward; any other file, a MOV recording included, shows as a card with its name,
  size and a download.
- **AC6** — An HTML, SVG or XML file downloads when opened and never renders in the browser.
- **AC7** — Descriptions and comments show headings, lists, links, code and tables written in
  Markdown; HTML typed into them shows as text; an image from an outside address shows as a link and
  is not loaded.
- **AC8** — Deleting a file's line from a description and saving leaves the file listed under the
  issue's Files, still downloadable.
- **AC9** — The person who uploaded a file can remove it; a Manager can remove any file; another
  Member sees no remove control and is refused if they try; a CI credential can attach a file and is
  refused when it removes one. Where text showed a removed file it shows "File removed", and the
  project's audit trail names the file.
- **AC10** — A comment's author edits its text and adds or drops files in it; the comment then shows
  "edited" with the time, keeps no earlier version and sends watchers no notification; nobody else can
  edit it.
- **AC11** — A comment's author or a Manager deletes the comment, and its files go with it; the audit
  trail records the deletion; another Member and a CI credential are refused.
- **AC12** — Deleting an issue removes its files and its comments' files from the disk.
- **AC13** — An upload that would leave less than 5% of the disk free is refused with "The server's
  disk is nearly full — ask your administrator", and nothing of it is stored.
- **AC14** — The Instance Admin's Storage page shows the disk's total, used and free space, each
  company's total, and a warning when less than 10% is free. A Company Admin's shows their company's
  total and each project's. A Member cannot open it.
- **AC15** — From the command line, `tcms issue attach ACME-1 shot.png` puts the file on the issue,
  `tcms issue comment ACME-1 --body "…" --file rec.mp4` posts a comment that plays the recording, and
  `tcms issue file-get` downloads a file; the MCP server running on the person's machine attaches a
  file by its path.
- **AC16** — Over the hosted MCP connection, attaching gives the assistant an upload link; sending a
  file to it within 15 minutes puts the file on the issue; sending a second file to the same link, or
  any file after 15 minutes, is refused.
- **AC17** — An assistant reading an issue over MCP sees its images of 5 MB or less as pictures, and
  gets the name, size and a way to download for anything else.
- **AC18** — A person of another company, or one with no grant on the project, cannot fetch a file even
  with its address.

## Data model

**Engine:** PostgreSQL 17 (per §3). Plain SQL migrations applied by DbUp (~~Flyway~~ → 2026-12-16); F2
takes **V17** (schema) and **V18** (backfill), and
later features continue from V19.

### Builds on

| Entity | Owner (module · schema) | Defined in | This feature |
|---|---|---|---|
| Attachment | storage · one database | §3; `attachment` in `V1__initial_schema.sql` | three owner types, `project_id`, owner becomes claimable from `DRAFT` |
| Issue comment | tracker | `issue_comment` in `V3__tracker_core.sql:213` | none; `edited_at` starts being written |
| Issue | tracker | §3; `issue` in `V3__tracker_core.sql` | none |
| API token lookup | auth | `api_token_lookup` in `V1__initial_schema.sql` | the pattern `upload_link_lookup` copies |

### Conventions

All per §3: UUID ids, `company_id` first on every company-owned table with forced RLS, `timestamptz`
in UTC, hard delete with an audit row. One deviation, decided as `api_token_lookup` was (ERD §0.1):
`upload_link_lookup` is instance-level with no RLS, because a link is presented before any company
context exists. It holds a digest, a link id and the company it targets, nothing else.

### Entities

| Entity | Owning area · schema | Purpose | Lifecycle states | Volume / growth | New or changed |
|---|---|---|---|---|---|
| Attachment | Shared surface · storage | One stored file and its owner | `DRAFT → ISSUE \| ISSUE_COMMENT`; `DRAFT → deleted` (sweep); owned → deleted (remove) | Grows with every paste; drafts near zero in steady state | changed |
| Upload link | Work · tracker | One-time permission to send one file to one issue | issued → used \| expired | A few per assistant session; rows kept for audit | new |

### Tables

#### `attachment` — changed (`V1__initial_schema.sql`)

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `project_id` | uuid | no (after V18) | — | FK → `project.id` ON DELETE CASCADE, as `api_token.project_id`; set by every factory |
| `owner_type` | text | no | — | CHECK widens from `CASE, EXECUTION, STEP_RESULT, DOC_PAGE, ARTIFACT` to those plus `ISSUE, ISSUE_COMMENT, DRAFT`; becomes updatable, only by a claim from `DRAFT` |
| `owner_id` | uuid | no | — | for `DRAFT`, the uploader's user id; updatable only by a claim |

**Indexes**

| Index | Columns | Serves |
|---|---|---|
| `idx_attachment_project` | (`company_id`, `project_id`) | the usage sums per company and project; the FK |
| `idx_attachment_owner_created` | (`company_id`, `owner_type`, `created_at`) | the sweeper's "drafts older than 24 hours" |

The existing owner lookup index serves listing an issue's or comment's files. A project's deletion
removes its rows; their bytes are left for an operator's sweep, as today.

#### `upload_link` — new (tracker)

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `id` | uuid | no | — | PK |
| `company_id` | uuid | no | — | FK → `company.id`; RLS forced |
| `project_id` | uuid | no | — | FK → `project.id` ON DELETE CASCADE |
| `issue_id` | uuid | no | — | FK → `issue.id` ON DELETE CASCADE |
| `created_by` | uuid | no | — | FK → `app_user.id`; the person the draft will belong to |
| `created_at` | timestamptz | no | `now()` | |
| `expires_at` | timestamptz | no | — | `created_at + 15 minutes` |
| `used_at` | timestamptz | yes | — | set once, in the transaction that stores the draft |

**Indexes:** `idx_upload_link_issue` (`company_id`, `issue_id`) serves the FK and the cascade.

#### `upload_link_lookup` — new, instance-level, no RLS

| Column | Type | Null | Default | Constraint / note |
|---|---|---|---|---|
| `token_hash` | text | no | — | PK; SHA-256 of the secret |
| `link_id` | uuid | no | — | FK → `upload_link.id` ON DELETE CASCADE; UNIQUE |
| `company_id` | uuid | no | — | FK → `company.id`; the company the link targets |

Added to the ERD §0.1 exception list in the same commit, with this reason.

### Reference and seed data

None. **Existing data & backfill:** `attachment.project_id` for existing rows, from the owner's project
(case, execution, step result, doc page, artifact), in V18; then `SET NOT NULL`. Every instance is
rebuilt when F1 lands (D5), so the table is empty in practice; the backfill exists for any copy that
was not.

### Diagrams

```mermaid
stateDiagram-v2
    [*] --> DRAFT: paste, drop, pick, upload link
    DRAFT --> ISSUE: saved in a description, or attached
    DRAFT --> ISSUE_COMMENT: saved in a comment
    DRAFT --> [*]: older than 24 hours
    ISSUE --> [*]: removed, or issue deleted
    ISSUE_COMMENT --> [*]: removed, comment or issue deleted
```

No arrow from `ISSUE` or `ISSUE_COMMENT` back to `DRAFT` or to each other: a claim of anything not a
`DRAFT` is refused (409 on an explicit `draftIds`, ignored when only named in text).

### Ownership

| Table | Owner | Reader | How it reads |
|---|---|---|---|
| `attachment` | storage | tracker, identity | `storage`'s ports (`AttachmentStore`, `AttachmentRepository`, `StorageUsage`) |
| `upload_link`, `upload_link_lookup` | tracker | — | — |

### Migrations

| Order | Migration | Contains | Depends on | Online-safe? |
|---|---|---|---|---|
| 1 | `V17__issue_media.sql` | `attachment.project_id` (nullable) and its FK and index, the owner-type CHECK widened, the sweeper index, `upload_link` with RLS forced, `upload_link_lookup` | F1's `V16` | yes (table small; instances rebuilt) |
| 2 | `V18__attachment_project_backfill.sql` | backfill `project_id` from each owner type, then `SET NOT NULL` | V17 | yes |

### Open questions

None.

### Routed to data-architect

None.

## Experience

**Frontend agent:** `fe-react` (per §3) · **Discipline:** `design:app-structure`

### Builds on

| What | Defined in | This feature |
|---|---|---|
| Issue detail, description panel | `frontend/src/features/tracker/TaskPanels.tsx`, `StoryPanels.tsx` | Markdown, editor, Files |
| New issue | `frontend/src/features/tracker/IssueNewPage.tsx` | editor in the description |
| Comment feed | `frontend/src/features/tracker/CommentFeed.tsx` | Markdown, files, edit, delete |
| Admin destinations | `/admin/*` in `frontend/src/app/router.tsx` | adds `/admin/storage` |

### Actors and tasks

| Id | Actor | Task | Frequency | Stakes | Source |
|---|---|---|---|---|---|
| U1 | Member | paste a screenshot or recording into an issue or comment so others see it there | many times a day | routine | AC1–AC5, AC7 |
| U2 | Member | write a new issue with its screenshots in one go | daily | routine | AC3 |
| U3 | Member | edit or delete my own comment | weekly | routine | AC10, AC11 |
| U4 | Uploader, Manager | remove a file that should not be there | rare | privacy | AC8, AC9, AC11 |
| U5 | Instance Admin, Company Admin | see how much disk the files use | rare | availability | AC13, AC14 |
| U6 | Assistant | attach a file and look at an issue's screenshots | daily | routine | AC15–AC17 |

### Navigation

**Shell:** per §3 (48px top bar, launcher, project tabs). One destination added: **Storage** at
`/admin/storage`, beside Teams, Tokens, SSO and Audit, shown to holders of `company:settings` or
`system:settings`.

### Journeys

**J1 — U1 Paste into a comment** (target: 3 steps)
1. Issue detail, comment box — paste or drop → `POST /projects/{projectId}/uploads`; placeholder with
   progress, then the picture in the text
2. **Comment** → `POST /issues/{key}/comments`
3. The comment shows the picture or player in place
Failure: 413 or 507 → the placeholder says why, with retry and remove; Comment stays disabled.
**Acceptance:** AC1, AC2, AC4, AC5, AC7, AC13

**J2 — U2 New issue with a screenshot** (target: 3 steps)
1. New issue — fill in, paste into Description → draft upload
2. **Create** → `POST /issues`
3. Issue detail shows the picture in the description
**Acceptance:** AC2, AC3

**J3 — U3 Edit my comment** (target: 3 steps)
1. Comment → **Edit** (author only)
2. Change the text, drop a file → draft upload; **Save** → `PATCH /issues/{key}/comments/{id}`
3. The comment shows the change and "edited · time"
**Acceptance:** AC10

**J4 — U4 Remove a file** (target: 2 steps)
1. Files list or the file's card → **Remove** (uploader or Manager) → confirm
2. `DELETE /issues/{key}/attachments/{id}`; the text shows "File removed"
Failure: 403 → the view rolls back and says why.
**Acceptance:** AC8, AC9

**J5 — U5 Check disk use** (target: 2 steps)
1. Launcher → **Storage**
2. `GET /storage-usage/instance` or `GET /storage-usage`
**Acceptance:** AC14

### Screens

#### S1 — Storage

**Route:** `/admin/storage` · **Actors:** Instance Admin, Company Admin
**Page type:** overview · **Surface:** page
**Regions:** disk (Instance Admin only: total, used, free bar, warning below 10%) · companies (Instance
Admin: one row per company with its total) · projects (Company Admin: company total and one row per
project). Each region loading, loaded, failed and empty through `DataRegion`.
**Data needed:** disk total and free; each company's file total; this company's total; each project's
total.
**Test ids:** `Storage.Page` · `Storage.Disk` · `Storage.Disk.Warning` · `Storage.Companies` ·
`Storage.Projects`
**Serves:** U5 · **Journeys:** J5

#### Delta — issue description (TaskPanels, StoryPanels)

Description renders through `MarkdownText`; **Edit** opens `MarkdownEditor`; a **Files** region under
it lists unreferenced files. Test ids: `Issue.Description.Editor` · `Issue.Description.AttachButton` ·
`Issue.Files` · `Issue.Files.Remove`.

#### Delta — new issue (IssueNewPage)

The description field is `MarkdownEditor`; Create is disabled while an upload runs. Test ids:
`IssueNew.Description.Editor` · `IssueNew.Description.AttachButton`.

#### Delta — comment feed (CommentFeed)

Each comment renders through `MarkdownText`, shows "edited · time" when edited, lists its
unreferenced files, and offers **Edit** (author) and **Delete** (author or Manager, confirm dialog).
The new-comment box is `MarkdownEditor`. Test ids: `Comment.Editor` · `Comment.AttachButton` ·
`Comment.Edit` · `Comment.Delete` · `Comment.Delete.Confirm` · `Comment.Edited` · `Comment.Files`.

#### Shared pieces

`MarkdownText` (`Markdown.Image`, `Markdown.Video`, `Markdown.FileCard`, `Markdown.FileRemoved`),
`MarkdownEditor` (`Upload.Placeholder`, `Upload.Cancel`, `Upload.Retry`), the full-size image view
(~~`Image.Viewer`~~ → `Image.FullSize`, plan 035 D48: `Viewer` is a retired role name that no source may carry).

### Rendering plan

All routes are client-rendered React routes in the existing Vite SPA and shell; data through TanStack
Query hooks in `src/api/queries/` (an attachments section and a storage section, keys in `keys.ts`),
states through `DataRegion`.

```yaml
rendering_plan:
  stack: vite-spa
  routes:
    - path: /admin/storage
      mode: csr
      signals: signed-in admin tool
    - path: /projects/:projectId/issues/:key
      mode: csr
      signals: unchanged
  acceptance: []
```

### Screen ↔ endpoint matrix

| Screen | Endpoint | Purpose on this screen |
|---|---|---|
| Description, new issue, comment box | `POST /projects/{projectId}/uploads` | upload a draft |
| New issue | `POST /issues` (changed) | create and claim |
| Description | `PATCH /issues/{key}` (changed) | save and claim |
| Comment box | `POST /issues/{key}/comments` (changed) | post and claim |
| Comment | `PATCH /issues/{key}/comments/{commentId}` | edit |
| Comment | `DELETE /issues/{key}/comments/{commentId}` | delete |
| Files, file card | `DELETE /issues/{key}/attachments/{attachmentId}` | remove |
| Every rendered file | `GET /issues/{key}/attachments/{attachmentId}/content` | show, play, download |
| S1 | `GET /storage-usage`, `GET /storage-usage/instance` | the figures |

`POST /issues/{key}/attachments` and the upload-link pair have no screen: they serve the CLI and MCP.

### Cross-cutting

**Density:** unchanged · **Accelerators:** paste (Ctrl/Cmd+V) and drop are the accelerators ·
**Notification surface:** inline in the editor for upload failures, toast for remove and delete ·
**First run:** an empty Files region is not shown.
**Responsiveness budget (acceptance criteria for every frontend task):**
- [ ] every press acknowledged ≤ 100 ms (pressed state; submit disables with in-flight state)
- [ ] a region still loading at 300 ms shows a content-shaped skeleton, never a blank or page-centre spinner
- [ ] a region still loading at ~4 s says so; a timed-out region fails with retry, scoped to itself
- [ ] no layout shift on load; independent regions load independently (an image reserves its box)

### Open questions

None.

## API surface

### Builds on

`docs/specs/openapi.yaml`: `/issues` (`:8620`), `/issues/{key}` (`:8697`), `/issues/{key}/comments`
(`:8834`), the `Attachment` schema (`:15054`) and the case-file endpoints' shapes
(`/projects/{projectId}/cases/{caseId}/attachments`, `:2510`). Error envelope, ids, pagination and auth
are §3's; keys are F1's.

### API-wide contract

Inherited unchanged. Uploads are multipart through the API, as for case files; the upload link is the
one non-multipart write (a raw body).

### Endpoint map

| Service | Resource | Method | Path | Name | Auth | Success |
|---|---|---|---|---|---|---|
| tracker | Uploads | POST | `/api/v1/projects/{projectId}/uploads` | Upload a draft | `issue:write` on the project | 201 |
| tracker | Issue files | POST | `/api/v1/issues/{key}/attachments` | Attach drafts to the issue | `issue:write` | 200 |
| tracker | Issue files | DELETE | `/api/v1/issues/{key}/attachments/{attachmentId}` | Remove a file | uploader with `project:contribute`, or `project:settings` | 204 |
| tracker | Issue files | GET | `/api/v1/issues/{key}/attachments/{attachmentId}/content` | Download or stream | `project:read` | 200 / 206 |
| tracker | Issues | POST | `/api/v1/issues` (changed) | Create | as today | 201 |
| tracker | Issues | PATCH | `/api/v1/issues/{key}` (changed) | Update | as today | 200 |
| tracker | Issues | GET | `/api/v1/issues/{key}` (changed) | Read | as today | 200 |
| tracker | Comments | GET, POST | `/api/v1/issues/{key}/comments` (changed) | List, post | as today | 200, 201 |
| tracker | Comments | PATCH | `/api/v1/issues/{key}/comments/{commentId}` | Edit | author, with `issue:write` | 200 |
| tracker | Comments | DELETE | `/api/v1/issues/{key}/comments/{commentId}` | Delete | author with `project:contribute`, or `project:settings` | 204 |
| tracker | Upload links | POST | `/api/v1/issues/{key}/upload-links` | Issue a link | `issue:write` | 201 |
| tracker | Upload links | PUT | `/api/v1/upload-links/{token}` | Send the file | the link | 201 |
| identity | Storage | GET | `/api/v1/storage-usage` | Company usage | `company:settings` | 200 |
| identity | Storage | GET | `/api/v1/storage-usage/instance` | Instance usage | `system:settings` | 200 |

Default sort: files by `uploadedAt` ascending; projects and companies in usage by bytes descending.

### Shared schemas

- **`Attachment`** (changed) — adds `uploadedBy: UserRef` (nullable: an offboarded account) and
  `commentId: uuid | null` (set on an issue's list for files of its comments). `required` updated.
- **`Issue`** and **`IssueComment`** (changed) — add `attachments: Attachment[]`, required.
- **`AttachDraftsInput`** — `{ draftIds: uuid[] (1–20) }`, required.
- **`CommentEditInput`** — `{ body: string (min length 1) }`, required — the same rule as `IssueCommentInput`.
- **`UploadLink`** — `{ url: string, expiresAt: date-time }`, both required.
- **`CompanyStorage`** — `{ totalBytes: int64, projects: [{ projectId, name, bytes }] }`, all required.
- **`SystemStorage`** — `{ diskTotalBytes, diskFreeBytes, lowSpace: boolean, companies: [{ companyId,
  name, bytes }] }`, all required.
- Every new schema carries its `required` array, inline objects included.

### Validation & error contract

| Endpoint | Rule | Status |
|---|---|---|
| every upload | file over 100 MB, request over 105 MB | 413 |
| every upload, PUT upload link | the write would leave < `min-free-percent` free | 507 `disk-nearly-full` |
| POST `/issues/{key}/attachments` | an id is not a `DRAFT` owned by the caller in this project | 409 `not-your-draft` |
| DELETE attachment | caller is not the uploader and lacks `project:settings`; or is the uploader and lacks `project:contribute` | 403 |
| any `{attachmentId}` | not a file of this issue or of its comments | 404 |
| GET content | bytes missing | 404 |
| GET content | unsatisfiable Range | 416 |
| PATCH comment | caller is not the author | 403 |
| PATCH comment | empty body | 400 on `body` |
| DELETE comment | caller is not the author and lacks `project:settings`; or is the author and lacks `project:contribute` | 403 |
| PUT upload link | unknown token | 404 |
| PUT upload link | expired or used | 410 `link-expired` |
| PUT upload link | the issuer no longer holds `issue:write` on the project | 403 |
| storage reads | lacks the key | 403 |

Referential integrity for `{key}`, `{commentId}` and `{projectId}` is as today: invisible is 404.

### Endpoints

Per-endpoint blocks follow the tables above; the implementation plan's contract task writes them into
`openapi.yaml` with stubs answering `501`.

### Pagination, filtering & sorting

Files of one issue and the usage lists are small and unpaged.

### Versioning & deprecation

`/api/v1` unchanged; every change is additive. The limit change (10 → 100 MB) widens a rule.

### Outbound webhooks

None. Editing a comment sends no notification.

### Consumers

The web app (S1, the deltas); `@tcms/client` (regenerated schema); `@tcms/cli` and `@tcms/mcp` (the
commands and tools above); F10 later (a verdict as one more owner).

### Open questions

None.

## Decisions from the interview

- Framing → as written: files up to 100 MB on issues and comments, paste and drop, inline display,
  removal, disk usage; not verdict evidence, quotas or other storage → closes *scope*.
- Where a pasted file appears → inside the text, where it was pasted → closes *placement*; opens
  *markup*, *cut reference*.
- Who removes a file → its uploader or a Manager → closes *removal*.
- Pasting while writing a new issue → yes; files attach on Create → closes *new issue*.
- Markup → full Markdown in descriptions and comments, raw HTML not rendered → closes *markup*.
- A file whose line is cut from the text → stays, listed under Files, until removed on purpose →
  closes *cut reference*.
- Comments → become editable, files added or dropped later → closes *comment files*; opens *who
  edits*, *delete*, *history*.
- Who edits a comment → its author only → closes *who edits*.
- Deleting a comment → its author or a Manager; its files go with it → closes *delete*.
- Edit history → an "edited" mark with the time, no earlier versions, no notification → closes
  *history*.
- A recording the browser cannot play → a download card, no conversion → closes *video*.
- Disk usage → Instance Admin: disk total, used, free and per-company totals; Company Admin: company
  and per-project totals → closes *usage*.
- Nearly full disk → refuse uploads below 5% free, warn the Instance Admin below 10% → closes *disk
  full*.
- Assistants → see images of 5 MB or less, download any file → closes *AI reads*.
- Hosted MCP → a one-time upload link, 15 minutes, one file, one issue → closes *hosted attach*.
- 100 MB → applies to every place files attach → closes *limit scope*.
- Approach → extend the existing file record and storage (A), not upload links for every client (B)
  or a separate store (C).

## Engineering calls

- **E1** Uploads stream to disk; no file is held whole in memory, and the checksum is computed while
  writing — on issues and comments and on every existing upload path, since the limit rises there
  too — so a 100 MB upload cannot exhaust the server's memory.
- **E2** Server limits 100 MB per file and 105 MB per request; the lab proxy's multipart limit in
  `deploy/shanks/Caddyfile` raised to match — the error a person sees always names the file size.
- **E3** Every paste uploads a draft at once; saving claims the drafts the text names; unsaved drafts
  are swept after 24 hours — one path for new issues, edits and comments.
- **E4** The text references a file as `![name](attachment:<id>)`; outside images are not loaded —
  text stays portable and viewing an issue tells no outside server who looked.
- **E5** Files are served with Range support; HTML, SVG and XML always download, with `nosniff` and a
  sandbox policy — a file cannot run script on the product's address.
- **E6** "Manager" in the removal and deletion rules is `project:settings`; the uploader's or author's
  arm costs `project:contribute`, so a CI credential attaches but never removes; editing one's own
  comment costs `issue:write` — no new permission key, F1's catalogue stays at 11.
- **E7** `attachment` records its project, so per-project totals are one sum; F2 takes V17 and V18.
- **E8** Deleting an issue removes its and its comments' files from disk; every removal writes an
  audit row naming the file.
- **E9** CLI and MCP commands as listed under Components; on the hosted connection the upload link is
  single-use, 15 minutes, tied to the person and the issue, stored as a hash.
- **E10** A comment a Manager deletes disappears entirely; the audit trail records it.
- **E11** A pasted clipboard image is named `screenshot-<date-time>.png`; an upload in progress shows a
  placeholder line with progress and cancel.
- **E12** `upload_link_lookup` is instance-level with no RLS, on `api_token_lookup`'s exception and
  reasoning, and goes on the ERD §0.1 list — a link must resolve its company before a session exists.
- **E13** The draft sweeper runs hourly per company inside that company's context — RLS stays the
  backstop for the job like every other.
