# Test Plan — Media on issues and comments (035)

**Covers:** `docs/specs/2026-12-12-media-on-issues-and-comments-design.md` AC1–AC18 and journeys J1–J5
**Plan version:** 1 · 2026-12-20 (task TD1 of `docs/plans/035-media-on-issues-and-comments.md`)

## 1. Overview & references

Files of up to 100 MB go into issue descriptions and comments, which become Markdown. Comments become
editable and deletable, a file is removable, admins see disk use, and the CLI and MCP server attach and
read files. The headline risk is a file that reaches the wrong person, runs as script in the product's
origin, or is lost or left on disk.

| Basis | Source | Confidence |
|---|---|---|
| AC1–AC18, journeys J1–J5, endpoint map, error contract | the spec above | documented |
| Claim, sweep, remove, serve, link and limit rules | plan 035 §2, D11–D26 | documented |
| The new and changed operations | `docs/specs/openapi.yaml`, as C1 left it | documented |
| What exists today: stubs, limits, serving, web authentication, client timeouts | code at `7304665a`, cited in §7 and §12 | #observed |
| Defaults where the spec is silent or contradicts itself | §12 | #assumption |

No `docs/business-model/` area covers tracker issues or comments, so the cross-feature rows come from the
spec and the code. The spec's `## Testing` names `qa-api-java`; plan D13 replaced it.

## 2. Versions

**Under test**

| Item | Version | Source |
|---|---|---|
| Application | plan branch; planned against `7304665a` (C1, I1, B1). G1 records the commit it ran | detected: `git log` |
| Contract | `openapi.yaml`, `info.version` `0.1.0-mock`, as C1 left it | detected: `docs/specs/openapi.yaml:4` |
| Database schema | V18 | detected: `backend/db/migrations/V18__attachment_project_backfill.sql` |
| Lab proxy | the Caddyfile as I1 left it; not yet loaded on the lab | detected: `deploy/shanks/Caddyfile` · stated: plan Status |
| Spec | 2026-12-12 | stated |

**Tested on**

| Platform | Versions | Why these |
|---|---|---|
| Database | `postgres:17` | detected: `compose.yaml:68`, `Harness/PostgresFixture.cs:67`. RLS has no substitute |
| Component tests | jsdom `^28.1.0` | detected: `frontend/package.json` |
| Manual walk | one current desktop Chrome, on the lab | #assumption. The supported-browser matrix is `[TBD — product owner]` |
| Gate machine | the development Mac; Linux only in nightly `tests.yml` | stated: `CLAUDE.md`, "Run the gates locally" |

Mobile, other locales and screen sizes are not in the matrix: the plan changes no layout system.

**Tested with**

| Tool | Version | Source |
|---|---|---|
| .NET SDK | 10.0.405 (`latestFeature`) | detected: `backend/global.json` |
| NUnit · adapter · Test SDK | 4.6.1 · 6.4.0 · 18.13.0 | detected: `backend/Directory.Packages.props` |
| RestSharp · Mvc.Testing · Testcontainers.PostgreSql | 114.1.0 · 10.0.16 · 4.17.0 | same |
| TimeProvider.Testing · coverlet · ReportGenerator | 11.1.0 · 10.1.1 · 5.6.3 | same; `backend/.config/dotnet-tools.json` |
| Node | 22.12.0 (`packages`: `>=22.12.0`) | detected: `frontend/.nvmrc`, `packages/package.json` |
| Vitest · RTL · user-event | ^4.1.11 · ^16.3.2 · ^14.6.1 | detected: `frontend/package.json` |
| MCP SDK | ^1.32.0 | detected: `packages/mcp/package.json` |
| `react-markdown`, `remark-gfm` | `[TBD — FE1 pins exact versions, D10]` | — |

## 3. Scope

**In scope**

| Item | Basis ref | Why it matters |
|---|---|---|
| Paste into a description, every reader sees it | AC1 | the feature's main use |
| Drop and pick in three editors | AC2, J1 | the other two ways in |
| Files of a new issue; abandoned uploads | AC3, J2 | a lost screenshot, or a disk that only fills |
| 100 MB everywhere | AC4 | four old upload paths change too |
| Pictures, players, file cards | AC5 | what a reader gets |
| HTML, SVG, XML never render | AC6 | script in the product's origin |
| Markdown, no raw HTML, no outside images | AC7 | injection and tracking |
| A cut reference keeps the file | AC8 | silent data loss |
| Remove a file | AC9, J4 | privacy, and who may |
| Edit and delete a comment | AC10, AC11, J3 | authorship |
| Issue deletion frees the disk | AC12 | bytes nobody can reach |
| Disk floor | AC13 | availability of the whole instance |
| Storage page | AC14, J5 | the only view of disk use |
| CLI and local MCP | AC15 | the assistant's path |
| Upload link on the hosted MCP | AC16 | the one anonymous write in the product |
| Assistants see images | AC17 | what an assistant reads |
| Isolation | AC18 | a file of another client |

**Out of scope**

| Item | Reason | Revisit when |
|---|---|---|
| Browser e2e suite | none exists (searched `playwright.config.*`, `e2e/`); D4 | the repository gets one |
| Performance and load | no number is stated; "not held in memory" is TP-056 | a number is stated |
| A separate security test pass | no task runs `qa-security`; authorization, isolation, serving and the anonymous `PUT` have rows | the owner asks |
| Accessibility audit | no criterion names it | a criterion does |
| Production's proxy | not in this repository (D6); DOC1 names the operator step | it is |
| `V18`'s backfill | proved once by B1 on a throwaway database; the table is empty in practice (spec; D26) | an instance holds files before upgrade |
| Company export and project deletion | no criterion; a deleted project's bytes are left as today. The existing export tests run in G1 | the spec changes |
| Video conversion, quotas, earlier comment versions | the spec excludes them | — |

**Deferred** (open questions in §12; no test asserts them)

| Item | Reason | Target |
|---|---|---|
| AC6 on case files, run evidence and doc-page files | the plan changes issue files only; those three are still served `inline` (§12 OQ2) | owner |
| An upload link whose issue is deleted before the `PUT` | no status is stated (§12 OQ8) | owner |

## 4. Risks driving the plan

| ID | Risk | L × I | Mitigation |
|---|---|---|---|
| R-01 | A file is read, claimed or listed across companies, projects or issues | L × H | TP-014, TP-058–TP-060 |
| R-02 | A stored file runs script in the product's origin. The web app must read files as blobs (§12 OQ5), and a blob URL has the app's origin | M × H | TP-023, TP-036, TP-012 |
| R-03 | A large upload exhausts memory or the disk | M × H | TP-029, TP-030, TP-056 |
| R-04 | A file is lost or orphaned: the sweeper takes a claimed one, a delete leaves bytes, two saves claim one draft | M × H | TP-018, TP-021, TP-022, TP-053, TP-061, TP-064 |
| R-05 | An upload link is reused, outlives 15 minutes, or survives its issuer's access | M × H | TP-051, TP-052, TP-065 |
| R-06 | The web app cannot show or finish: a tag cannot send the bearer token, and `api.upload` and the byte read abort at 60 s (`frontend/src/api/client.ts:418`, `:501`) while the proxy allows 5 minutes (D20) | certain × H | TP-036, TP-062, TP-063, TP-012 |
| R-07 | The wrong person removes a file or changes a comment | M × H | TP-017, TP-019, TP-021, TP-045 |
| R-08 | The new limit breaks an old upload path, or web, server and proxy disagree | M × M | TP-025–TP-028, TP-042, TP-012 |

## 5. Test approach

| Level | Covers | Automated | Executor |
|---|---|---|---|
| API acceptance | every API-observable criterion, permissions, isolation, concurrency | yes, written before the behaviour | `qa-api-dotnet` (Q1) |
| Backend unit | the sweep, floor arithmetic, streaming and write ordering | yes | `be-dotnet` (B2, B3) |
| Component and journey (RTL) | J1–J5, rendering, editor, gated controls | yes | `fe-react` (FE1, FE2) |
| Package tests | CLI commands and MCP tools under contract conformance | yes | `tooling-engineer` (T1) |
| Manual walk | real clipboard, desktop drop, playback, the proxy | no | `fe-react` (G1) |
| Telemetry smoke | spans of B2–B4's endpoints and the sweeper | yes | `fe-react` (G1) |

The weight is on API acceptance: the risks are authorization, bytes on disk and RLS, which need the real
database and store. A journey is automated at component level only (D4), so the walk is the one check
that the screens and the server agree, and the only proof of paste and drop in a browser.

## 6. Harness & tooling

| Level | Framework / runner | Where tests live | Status |
|---|---|---|---|
| API acceptance | NUnit + Testcontainers Postgres 17: `TcmsAppFactory`, `ApiClient`, `ApiTest`, `Seed` | `backend/tests/Tcms.IntegrationTests/Acceptance/Media/` (new folder) | detected: `backend/tests/Tcms.IntegrationTests/Harness/` |
| Backend unit | NUnit | `backend/tests/Tcms.{Storage,Tracker}.UnitTests` | detected |
| Component and journey | Vitest + RTL over `fetch` doubles checked against `openapi.yaml` | beside each component and screen under `frontend/src/` | detected: `frontend/src/test/contractDoubles.ts` |
| Package | Vitest | `packages/{cli,mcp}/src/*.test.ts` | detected |
| Telemetry smoke | shell | `deploy/local/smoke.sh` | detected |
| Manual walk | a browser | — | stated: plan D4 |

Every gate runs locally, with Docker running (plan §4).

What the API harness already does, and Q1 builds on:

- The three storage roots are per-host temp directories (`Harness/TcmsAppFactory.cs:104`), so a test can
  look for a blob under `StorageDirectory`.
- A host with its own settings: `TcmsAppFactory.WithSettings` (`:65`). Its sessions are signed with its
  own key (`SessionFor`, `:85`). AC13 uses `Storage:MinFreePercent=100` (D11); the low-space flag uses
  `Storage:WarnFreePercent=100` and `0`.
- The clock is a `FakeTimeProvider` (`:24`) shared by the whole suite: moving it also ages sessions and
  wakes the sweeper. An expiry test sets the row's `expires_at` by SQL (the `Seed.Identity.cs:243`
  pattern) or takes a host of its own.
- Personas: `Seed.InstanceAdminAsync` (`Seed.Identity.cs:177`), `ApiTokenAsync` (`:256`), `RoleIds`.

To build in Q1: typed clients for draft upload, issue files, comment edit and delete, upload links and
storage usage; a body generator that streams 100 MiB without a byte array.

A progress bar usually means `XMLHttpRequest`. The contract check and `tcmsFaults` sit on `fetch`, so an
XHR upload is covered by neither unless FE1 routes it through a seam that both see.

## 7. Existing automation & reuse

| Seam | Path | State |
|---|---|---|
| Case-file client and world | `Harness/Clients/CaseClient.cs`, `Harness/CaseAttachmentSeeder.cs` | reusable |
| Issue and comment client, filing flow | `Harness/Clients/IssueClient.cs`, `Harness/IssueFlow.cs` | reusable; no file, edit or delete-comment methods |
| Audit and row probes | `Harness/CaseWriteProbe.cs:132`, `Harness/TrackerProbe.cs` | reusable |
| Web doubles and factories | `frontend/src/test/{fixtures,contractDoubles,TestProviders,queryClient,permissions}.ts*` | reusable; `anAttachment`, `aCompanyStorage`, `aSystemStorage` exist |
| Authenticated byte read | `frontend/src/api/client.ts:450` (`fetchArtifact`), `frontend/src/lib/download.ts` (`saveBlob`) | reusable |
| Package fixtures | `packages/client/src/test/fixtures.ts:633` (`attachment`), `:647` (`uploadLink`) | reusable |
| CI lane | `.github/workflows/ci.yml`, `tests.yml` | integration tests only nightly; web CI runs the smoke set, which leaves out `src/features/**` |

Already covered:

| Feature surface | Existing test | Evidence (file:line) |
|---|---|---|
| Case file over 100 MiB is 413, nothing stored | `CaseAttachmentEndpointTests` | `backend/tests/Tcms.IntegrationTests/Repository/CaseAttachmentEndpointTests.cs:296` |
| Proxy caps agree with the server's limits | `UploadLimitAgreementTests` | `backend/tests/Tcms.Storage.UnitTests/UploadLimitAgreementTests.cs:18` |
| A claim only from `DRAFT` | `AttachmentTests` | `backend/tests/Tcms.Storage.UnitTests/AttachmentTests.cs:81`, `:98` |
| A file part over 1 MiB goes to disk; a field over it is refused | `UploadFormFeatureTests` | `backend/tests/Tcms.Storage.UnitTests/UploadFormFeatureTests.cs:52`, `:80` |
| Owner types equal the schema's `CHECK` | `AttachmentOwnerTests` | `backend/tests/Tcms.Storage.UnitTests/AttachmentOwnerTests.cs:33` |
| `upload_link` policy; `upload_link_lookup` on the exception list | `SchemaConventionTests` | `backend/tests/Tcms.IntegrationTests/Schema/SchemaConventionTests.cs:108`, `:132` |
| Partial: "100 MB" refusal copy of evidence and artifacts, not the endpoint | `EvidenceUploadRefusalTests`, `UploadTransportTests` | `.../Attachments/EvidenceUploadRefusalTests.cs:50`, `.../Artifacts/UploadTransportTests.cs:26` |
| Partial: post and list comments, no files, edit or delete | `CommentEndpointTests` | `backend/tests/Tcms.IntegrationTests/Tracker/CommentEndpointTests.cs` |
| Partial: web size refusal, at the old 10 MB | `attachments.test.ts`, `AttachmentList.test.tsx` | `frontend/src/lib/attachments.test.ts:19`, `:26`; `frontend/src/components/AttachmentList.test.tsx:225` |

Uncovered (searched the suites for attachment, upload, comment and storage): drafts, issue files, safe
serving, comment edit and delete, upload links, storage usage, Markdown rendering, the CLI and MCP file
verbs. `CommentFeed` has no test of its own.

## 8. Environments & test data

| Environment | Purpose | Access / accounts | External deps |
|---|---|---|---|
| Testcontainers, in-process host | API and unit tests | personas seeded per fixture | none |
| jsdom | RTL | `fetch` doubles | none |
| Node | package tests | stubbed `fetch` | none |
| Lab | G1's walk and nothing else | `seed-demo-data` accounts; passwords are not in the repository | Caddy reloaded with I1's file, an operator step |

Test data: each fixture seeds its own company and project through `Seed`. A second company is needed for
AC14 and AC18. Large files are generated, never checked in. Usage sums are asserted as literals of the
staged sizes. The walk needs a PNG, a playable MP4 of some minutes, a MOV, an HTML file, a 100 MiB file and
a throttled connection.

## 9. Artifacts

| Artifact | Produced by | Location |
|---|---|---|
| Test cases | `qa-test-case-designer` (TD2) | `docs/test-cases/035-media-on-issues-and-comments.md` |
| API acceptance tests | `qa-api-dotnet` (Q1) | `backend/tests/Tcms.IntegrationTests/Acceptance/Media/` |
| Unit tests | `be-dotnet` (B2, B3, B4) | `backend/tests/Tcms.{Storage,Tracker}.UnitTests/` |
| RTL tests | `fe-react` (FE1, FE2) | `frontend/src/` |
| CLI and MCP tests | `tooling-engineer` (T1) | `packages/{cli,mcp}/src/` |
| Walk record, unverified list, coverage figures | `fe-react` (G1) | the plan's As built and `Status:` |

## 10. Scenarios

**Coverage** is against what exists on 2026-12-20: `existing` = already automated (§7), `extend` = the
client, component or test file exists and the scenario does not, `new` = the seam is built first.
**Level:** API = acceptance over HTTP, RTL = component or journey, pkg = CLI or MCP, unit, walk.
Q1's class is named after the executor; an arm that needs a later endpoint sits in that endpoint's class,
so each build task's gate can go green.

| ID | Scenario (behavior, not steps) | Layer | Level | Technique | P | Coverage | Executor | Traces to |
|---|---|---|---|---|---|---|---|---|
| TP-001 | J1: paste or drop into the comment box, post; the picture or player stands where it was put | journey | RTL | use-case | P1 | new | `fe-react` FE2 | AC1, AC2, AC5 |
| TP-002 | J2: paste into a new issue's description, Create; the issue shows the picture there | journey | RTL | use-case | P1 | extend | `fe-react` FE1 | AC2, AC3 |
| TP-003 | J3: the author edits a comment, drops a file, saves; the change, the file and "edited · time" show | journey | RTL | use-case | P1 | new | `fe-react` FE2 | AC10 |
| TP-004 | J4: the uploader or a Manager removes a file and confirms; it leaves the list and the text says "File removed" | journey | RTL | use-case | P1 | new | `fe-react` FE2 | AC8, AC9 |
| TP-005 | J5: an admin opens Storage from the launcher and reads the figures | journey | RTL | use-case | P2 | new | `fe-react` FE2 | AC14 |
| TP-006 | Upload a draft, save a description or post a comment naming it; a second member sees it listed and downloads the same bytes | journey | API | use-case | P1 | new | `qa-api-dotnet` IssueFiles | AC1, AC3 |
| TP-007 | Get a link, send a file with no credential, claim the draft; the file is on the issue | journey | API | use-case | P1 | new | `qa-api-dotnet` UploadLink | AC16 |
| TP-008 | CLI: attach, comment with `--file`, download the same bytes back | journey | pkg | use-case | P1 | extend | `tooling-engineer` | AC15 |
| TP-009 | An assistant reads an issue, finds a screenshot listed and gets it as a picture | journey | pkg | use-case | P1 | extend | `tooling-engineer` | AC17 |
| TP-010 | A real clipboard paste and desktop drop, J1–J5, in description, new issue and comment; a dropped file lands where dropped | journey | walk | use-case | P1 | new | `fe-react` G1 | AC1, AC2 |
| TP-011 | A recording plays and skips forward; a picture opens full size; a MOV is a card | journey | walk | EP | P1 | new | `fe-react` G1 | AC5 |
| TP-012 | Through the lab proxy: 100 MiB attaches and reads back, one upload and one download pass 60 s, an HTML file downloads | journey | walk | error guessing | P1 | new | `fe-react` G1 | AC4, AC6, R-06 |
| TP-013 | Create, description save, comment post and comment edit each claim the drafts their text names and return them | rule | API | decision table | P1 | new | `qa-api-dotnet` IssueFiles (edit arm: CommentLifecycle) | AC1, AC3, AC10 |
| TP-014 | A save claims only the caller's own draft of this project; another's, another project's, a claimed or unknown id is left alone and the save succeeds | rule | API | EP | P1 | new | `qa-api-dotnet` IssueFiles | AC18, R-04 |
| TP-015 | Claim by id is all or nothing: a foreign or claimed id is 409 `not-your-draft`, as is a repeat | rule | API | decision table | P1 | new | `qa-api-dotnet` IssueFiles | AC15, AC16 |
| TP-016 | Cut a file's line and save: the file stays on the issue and downloads | rule | API | state transition | P1 | new | `qa-api-dotnet` IssueFiles | AC8 |
| TP-017 | Remove: uploader Member, Manager, Company Admin and an assistant on its own file succeed; another Member, an assistant on another's and a CI credential on its own are 403 and the file stays. A CI credential can attach | rule | API | role × action | P1 | new | `qa-api-dotnet` FileRemoval | AC9 |
| TP-018 | A removal takes row and bytes and leaves an audit entry naming the file | rule | API | error guessing | P1 | new | `qa-api-dotnet` FileRemoval | AC9 |
| TP-019 | Only the author edits a comment; a Manager, a Company Admin and another Member are 403, nothing changes | rule | API | role × action | P1 | extend | `qa-api-dotnet` CommentLifecycle | AC10 |
| TP-020 | An edit sets the edited time, keeps no earlier version and tells no watcher | rule | API | state transition | P1 | extend | `qa-api-dotnet` CommentLifecycle | AC10 |
| TP-021 | Delete a comment: its author or a Manager, its files' bytes go, audit entry; another Member and a CI credential (its own comment too) are 403, nothing changes | rule | API | role × action | P1 | extend | `qa-api-dotnet` CommentLifecycle | AC11 |
| TP-022 | Deleting an issue removes its and its comments' bytes; a delete refused for children removes nothing | rule | API | state transition | P1 | new | `qa-api-dotnet` FileRemoval | AC12 |
| TP-023 | Each unsafe type and extension (any case, type with parameters, `x.svg` sent as `image/png`, `x.png` as `text/html`) downloads; PNG, MP4, PDF are inline; all carry `nosniff` and the sandbox policy | rule | API | decision table | P1 | new | `qa-api-dotnet` SafeServing | AC6 |
| TP-024 | A range answers 206 with those bytes, an unsatisfiable one 416, none the whole file with its type | rule | API | BVA | P1 | new | `qa-api-dotnet` SafeServing | AC5 |
| TP-025 | Exactly 104,857,600 bytes is accepted on case files, run and step evidence, doc pages and artifacts | rule | API | BVA | P1 | extend | `qa-api-dotnet` LimitAndDisk | AC4 |
| TP-026 | On a draft upload and on a link: 104,857,600 accepted, one byte more 413, nothing stored | rule | API | BVA | P1 | new | `qa-api-dotnet` IssueFiles; link arm: UploadLink | AC4 |
| TP-027 | A case file over the limit is refused | rule | API | BVA | P1 | existing | `Tcms.IntegrationTests` | AC4 |
| TP-028 | The proxy passes a full-size file and no more than the server takes | rule | unit | BVA | P2 | existing | `Tcms.Storage.UnitTests` | AC4 |
| TP-029 | Below the floor, an upload is 507 `disk-nearly-full` with no row and no bytes: case files here, drafts and links in their classes | rule | API | EP | P1 | new | `qa-api-dotnet` LimitAndDisk; IssueFiles, UploadLink | AC13 |
| TP-030 | A write leaving exactly 5% passes, one byte less fails; refused before writing, and after writing with the file removed | rule | unit | BVA 3-value | P1 | new | `be-dotnet` B2 | AC13 |
| TP-031 | Company total and each project's equal the staged sizes, largest project first | rule | API | calculation | P1 | new | `qa-api-dotnet` StorageUsage | AC14 |
| TP-032 | The instance read gives disk total and free and each of two companies' totals; the low-space flag follows the threshold | rule | API | calculation | P1 | new | `qa-api-dotnet` StorageUsage | AC14 |
| TP-033 | Warning below 10% free, none at exactly 10% | rule | unit | BVA | P2 | new | `be-dotnet` B2 | AC14 |
| TP-034 | Company read: Company Admin only of the company roles. Instance read: Instance Admin only. Member and Manager 403 | rule | API | role × action | P1 | new | `qa-api-dotnet` StorageUsage | AC14 |
| TP-035 | PNG, JPEG, GIF, WebP are pictures that open full size; MP4, WebM players; MOV, PDF, SVG cards with name, size, download | rule | RTL | EP | P1 | new | `fe-react` FE1 | AC5 |
| TP-036 | Bytes are read with the session and shown from an object URL, never a tag pointing at the API; HTML, SVG, XML are only saved, never opened or framed | rule | RTL | error guessing | P1 | new | `fe-react` FE1 | AC5, AC6 |
| TP-037 | Headings, lists, links, code and tables render; raw HTML is text; an outside image is a link and is not requested; a `javascript:` link is inert | rule | RTL | EP | P1 | new | `fe-react` FE1 | AC7 |
| TP-038 | A pasted image uploads as `screenshot-<date-time>.png`, shows progress and lands at the cursor; pasted text uploads nothing | rule | RTL | EP | P1 | new | `fe-react` FE1 | AC1, AC2 |
| TP-039 | Drop and the file button upload and insert, in the description and the new issue | rule | RTL | EP | P1 | new | `fe-react` FE1 | AC2 |
| TP-040 | The same in the new-comment and edit-comment editors | rule | RTL | EP | P1 | new | `fe-react` FE2 | AC2, AC10 |
| TP-041 | Save waits for uploads; cancel clears the placeholder; a failure keeps it with retry and remove (FE1; Comment button FE2) | state | RTL | state transition | P1 | new | `fe-react` FE1, FE2 | AC2 |
| TP-042 | 100 MiB passes the client check, one byte more says "Files can be up to 100 MB"; a 413 says the same, a 507 the disk sentence | rule | RTL | BVA | P1 | extend | `fe-react` FE1 | AC4, AC13 |
| TP-043 | The Files region holds what the text does not reference; Remove for the uploader or a Manager only; a refused removal rolls back | rule | RTL | role × action | P1 | new | `fe-react` FE1 | AC8, AC9 |
| TP-044 | A reference to a file not in the list shows "File removed", also after a reload, never a broken picture (§12 OQ1) | state | RTL | state transition | P1 | new | `fe-react` FE1 | AC9 |
| TP-045 | Edit for the author only; Delete for the author or a Manager, confirmed; a refusal rolls back; "edited · time" (comment files too) | rule | RTL | role × action | P1 | new | `fe-react` FE2 | AC9, AC10, AC11 |
| TP-046 | Each admin sees their regions and the warning; a Member has no entry and is refused at the address | rule | RTL | role × action | P1 | new | `fe-react` FE2 | AC14 |
| TP-047 | CLI: several paths attach; a missing path sends nothing; `file-get` honours `--out` and a served name cannot leave the folder; files, remove, comment edit and delete | rule | pkg | EP | P1 | extend | `tooling-engineer` | AC15 |
| TP-048 | Local MCP attaches by path; remove and delete tools ask for consent | rule | pkg | EP | P1 | extend | `tooling-engineer` | AC15 |
| TP-049 | Hosted MCP: no path is read; a link and a `curl` line with an encoded file name, then a claim by id | rule | pkg | EP | P1 | extend | `tooling-engineer` | AC16 |
| TP-050 | A PNG, JPEG, GIF or WebP of 5,242,880 bytes is a picture, one byte more is text with name, size and how to fetch; video and SVG are text | rule | pkg | BVA | P1 | extend | `tooling-engineer` | AC17 |
| TP-051 | A link lasts 15 minutes and one file: second use and after expiry 410, unknown 404, issuer without `issue:write` 403; a refused send does not spend it | state | API | decision table | P1 | new | `qa-api-dotnet` UploadLink | AC16 |
| TP-052 | Getting a link needs `issue:write` (no grant or another company: 404); sending needs no session; the secret is stored hashed | rule | API | role × action | P1 | new | `qa-api-dotnet` UploadLink | AC16, AC18 |
| TP-053 | A claimed file, or one never a draft, cannot be claimed | state | unit | state transition | P1 | existing | `Tcms.Storage.UnitTests` | AC3, R-04 |
| TP-054 | Owner types equal the schema's list | data | unit | EP | P3 | existing | `Tcms.Storage.UnitTests` | R-04 |
| TP-055 | The issue lists its own and its comments' files, oldest first, with the comment id; each comment its own; empty, never null | data | API | error guessing | P1 | new | `qa-api-dotnet` IssueFiles | AC1, AC8 |
| TP-056 | A large file is never held in memory; a failed write leaves no temp file and no row (part-to-disk exists, §7) | data | unit | error guessing | P1 | extend | `be-dotnet` B2 | R-03 |
| TP-057 | A field over 1 MiB in an upload form is 413 | field | unit | BVA | P3 | existing | `Tcms.Storage.UnitTests` | D23 |
| TP-058 | A file's content: another company 404, no grant 404, anonymous 401, under another issue's key 404, a draft 404, a deleted issue 404 | interaction | API | role × action | P1 | new | `qa-api-dotnet` FileIsolation | AC18 |
| TP-059 | Another company's or an ungranted project's file id in a text or a claim never attaches or lists it | interaction | API | EP | P1 | new | `qa-api-dotnet` FileIsolation | AC18 |
| TP-060 | `upload_link` is under RLS; the lookup is a declared exception | interaction | API | EP | P2 | existing | `Tcms.IntegrationTests` | AC18 |
| TP-061 | The sweep removes drafts past 24 h in every company, row then bytes; 23 h 59 and claimed files stay | temporal | unit | BVA | P1 | new | `be-dotnet` B3 | AC3 |
| TP-062 | An upload or download past the web's ordinary timeout is not aborted, and can be cancelled | temporal | RTL | error guessing | P1 | new | `fe-react` FE1 | AC4, R-06 |
| TP-063 | An upload past the CLI's and MCP's ordinary timeout budget is not aborted | temporal | pkg | error guessing | P2 | extend | `tooling-engineer` | AC15, R-06 |
| TP-064 | Two saves naming one draft at once: exactly one gets it | concurrency | API | error guessing | P1 | new | `qa-api-dotnet` IssueFiles | R-04 |
| TP-065 | Two sends on one link at once: one 201, one 410, one draft | concurrency | API | error guessing | P1 | new | `qa-api-dotnet` UploadLink | AC16 |
| TP-066 | A file name: a path is cut to its last part; non-ASCII survives both ways of sending; a link send with no name is 400; an empty file 400; no type is `application/octet-stream` | field | API | EP | P2 | new | `qa-api-dotnet` UploadLink | AC16 |
| TP-067 | A claim takes 1–20 ids (0 and 21 refused); an empty comment edit is 400 on `body` | field | API | BVA | P2 | new | `qa-api-dotnet` IssueFiles; CommentLifecycle | AC10, AC15 |
| TP-068 | The new endpoints and the sweeper emit their spans | interaction | walk | error guessing | P2 | extend | `fe-react` G1 | plan §4 |

Coverage targets: every journey J1–J5 has its main flow (TP-001–TP-005) and every criterion a row; the
permission tables are covered cell by cell (TP-017, TP-019, TP-021, TP-034); BVA is 3-value on the disk floor
and 2-value elsewhere.

## 11. Definition of Ready and Definition of Done

**Ready — testing may start when**

- [ ] C1, I1 and B1 are on the branch: the schema is at V18 and the ten new operations answer `501`
- [ ] Docker is running and `Tcms.IntegrationTests`' existing suites pass, the one known red apart
      (`ExportTablesTests`, 033 D47); `Tcms.ContractTests`' three reds (D25) are the only others
- [ ] `frontend` builds, lints and passes its suite; `packages` builds and passes
- [ ] OQ1–OQ3 in §12 are answered, or their assumptions stand
- [ ] For the walk only: the lab runs the branch's build, is re-seeded, and its Caddy has I1's file

**Done — testing is finished when**

- [ ] Every AC1–AC18 has at least one passing case
- [ ] Every P1 row is executed and passing; every `new` and `extend` P1 row outside the walk is automated
- [ ] No Q1 test is red. One believed wrong stays red as a dated `D<n>`, and this line stays unticked until
      the user decides
- [ ] G1's gate is green: every .NET test project, the frontend build, lint and full suite, the packages
      build, lint, tests and release pack (the known red above apart, named in `Status:`)
- [ ] Branch coverage of the changed files is at least 80% in each of the three stacks
- [ ] TP-068's spans are found by `deploy/local/smoke.sh`
- [ ] TP-010–TP-012 are walked, or each is listed as unverified in the plan's `Status:`
- [ ] 0 open blocker or major defects; each minor accepted by name
- [ ] Every §12 question is answered, or accepted by the owner in the delivery note

## 12. Assumptions & open questions

| # | Question, and the assumption planned on | Who answers |
|---|---|---|
| OQ1 | AC9 wants "File removed" where text showed a removed file. The spec's components also want "File not available" for an id not in the list. A removed row is deleted and nothing in the contract marks it, so after a reload the two look the same. #assumption: any id not in the list reads "File removed" (TP-044) | owner |
| OQ2 | AC6 and the spec's E5 ("a file cannot run script on the product's address") name no surface. Case files, evidence and doc-page files are still served `inline` (`CaseAttachmentEndpoints.cs:85`, `EvidenceEndpoints.cs:146`), and the plan changes issue files only. A plain link cannot open them (they need the token), but a client that shows the blob could. #assumption: AC6 is about issue and comment files | owner |
| OQ3 | AC16 says the sent file is on the issue; the contract makes it a draft until claimed, swept after 24 h if nobody does. The draft also keeps no link to the issue, so it can be claimed onto any issue of the project, against the interview's "one file, one issue". #assumption: the design stands | owner |
| OQ4 | T1 says images are `image/*`, which includes SVG, TIFF and BMP that a model may not take. #assumption: the four types AC5 names (TP-050) | owner |
| OQ5 | The web app signs requests with a bearer token and has no cookie (`frontend/src/api/client.ts:428`), so `<img>` and `<video>` cannot load a file's address. #assumption: blob and object URL, which means a video downloads whole before it plays and skips. If that is too slow for AC5, it needs a signed address or a cookie, a spec change | FE1; owner |
| OQ6 | "100 MB" is 104,857,600 bytes (B1). #assumption: "5 MB" is 5,242,880 | owner |
| OQ7 | AC4's sentence "Files can be up to 100 MB" against the older refusals ("Evidence files are limited to 100 MB…"). #assumption: the web app's new surfaces use AC4's words; old surfaces keep copy that names 100 MB | owner |
| OQ8 | A link's issue is deleted before the `PUT`: no status is stated | owner |
| OQ9 | Whether unclaimed drafts count in the usage figures. The design sums every row. #assumption: they count; no row asserts it | owner |
| OQ10 | Supported browsers, `[TBD]`; the walk uses one desktop Chrome | product owner |
