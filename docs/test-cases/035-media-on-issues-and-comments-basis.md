# Test Basis — Media on issues and comments (035)

**Sources**: `docs/specs/2026-12-12-media-on-issues-and-comments-design.md` (spec) · `docs/test-plans/035-media-on-issues-and-comments.md` (plan rows `TP-`, assumptions `OQ1`–`OQ10` in §12) · plan `docs/plans/035-media-on-issues-and-comments.md` §2 and D11–D29 · `docs/specs/openapi.yaml` (operations of plan task C1) · roles spec `docs/specs/2026-07-30-tcms-roles-permissions-naming.md` §A3 · code at `b8ef248a` where cited `#observed`
**Scope**: AC1–AC18, journeys J1–J5. Out: what the test plan §3 lists as out of scope or deferred.
**Analyzed**: 2026-12-20 (before the behaviour is built: the ten new operations answer `501`)
**Status**: draft — the flagged items await the owner

## 1. Summary

A Member, or the Member's assistant, puts a file of up to 100 MB into an issue's description or a comment, and it shows where it was put. Descriptions and comments become Markdown; comments become editable and deletable; a file is removed by its uploader or a Manager; admins see disk use and uploads stop before the disk fills. The command line and the MCP server attach and read files.

## 2. Actors

| Actor | May, for this feature |
|---|---|
| Member | upload, attach, comment; edit own comment; delete own comment; remove a file they uploaded |
| Manager | the same, plus remove any file and delete any comment (`project:settings`). Never edit another's comment |
| Company Admin | all of the Manager's on every project of the company; the company Storage figures (`company:settings`) |
| Instance Admin | the instance Storage figures (`system:settings`) |
| Assistant | Member's work, capped by its owner (`issue:write`, `project:contribute`) |
| CI credential | attach, comment (`issue:write`, `project:read`); never remove or delete |
| Holder of an upload link | send one file, once, within 15 minutes, with no other credential |

## 3. Business rules

| # | Rule | Source |
|---|---|---|
| BR-1 | An upload from an editor, the command line or a link is a **draft**: owned by the uploader and the project, by no issue, and with no address | spec `## Architecture`; contract `uploadDraft` |
| BR-2 | A save (create, description, comment post, comment edit) claims every `attachment:<id>` in the text that is a draft of the saver in that project; any other id is left alone and the save succeeds | plan §2 Drafts |
| BR-3 | Claiming by `draftIds` is all or nothing: one id that is not such a draft is `409 not-your-draft`, nothing attached | contract; D18 |
| BR-4 | A draft nothing claimed is deleted after 24 h by an hourly sweep (minute 7), row then bytes | plan §2 Sweep |
| BR-5 | Remove a file: the uploader holding `project:contribute`, or `project:settings`. Row, bytes, audit entry naming the file | spec AC9; plan §2 |
| BR-6 | Edit a comment: its author holding `issue:write`, nobody else. Sets the edited time, keeps no version, notifies nobody | spec AC10 |
| BR-7 | Delete a comment: its author holding `project:contribute`, or `project:settings`. Comment, its files and their bytes go; audit entry | spec AC11 |
| BR-8 | Deleting an issue removes its and its comments' files. A delete refused for children (`409`) removes nothing | spec AC12; contract `deleteIssue` |
| BR-9 | A file may be 104,857,600 bytes; a request 110,100,480 bytes; a multipart form field 1,048,576 bytes. Over any: `413`, nothing stored | spec AC4; B1; D23 |
| BR-10 | A write that would leave less than 5% of the disk free is `507 disk-nearly-full`, nothing stored; checked before and after writing | spec AC13; plan §2 |
| BR-11 | A file downloads (`Content-Disposition: attachment`) when its declared type is `text/html`, `image/svg+xml`, `application/xml`, `text/xml`, `application/xhtml+xml`, or its name ends `.html`, `.htm`, `.svg`, `.xml`, `.xhtml`; otherwise `inline`. Always `nosniff` and `Content-Security-Policy: sandbox` | plan §2 Serve |
| BR-12 | PNG, JPEG, GIF, WebP are pictures; MP4, WebM players; anything else a card with name, size, download | spec AC5 |
| BR-13 | An upload link takes one file for 15 minutes. Unknown `404`; used or expired `410 link-expired`; issuer without `issue:write` `403`. A refused send does not spend it | spec AC16; contract |
| BR-14 | An assistant reading a file gets image content for PNG, JPEG, GIF, WebP of 5,242,880 bytes or less; anything else as name, size, type and how to fetch | spec AC17; D28; OQ4, OQ6 |
| BR-15 | A file is served only through its own issue: another company, no grant, another issue, a draft, a deleted issue are `404`; anonymous `401` | spec AC18; contract |

### Calculations

| # | Figure | Formula | Rounding / order | Worked example | Where it shows | Source |
|---|---|---|---|---|---|---|
| C-1 | Project total | sum of the sizes of every file row of the project, whatever owns it | exact bytes | 3,000,000 + 1,500,000 = 4,500,000 | Company Admin's page | AC14; spec `### storage` |
| C-2 | Company total | sum of its project totals; lists largest first | exact bytes | 4,500,000 + 7,500,000 = 12,000,000 | both pages | AC14 |
| C-3 | Disk used | total − free | exact bytes | 209,715,200 − 188,743,680 = 20,971,520 | Instance Admin's page | contract `SystemStorage` |
| C-4 | Low-space warning | free < 10% of total | strictly below | 10% of 209,715,200 = 20,971,520; free 20,967,424 warns | Instance Admin's page | AC14 |
| C-5 | Upload admitted | free − incoming ≥ 5% of total | equal passes | 20,971,520 − 10,485,760 = 10,485,760 ≥ 10,485,760 | the upload's answer | AC13; TP-030 |
| C-6 | Printed size | decimal units: ÷ 1000; one decimal below 10, none from 10 | `toFixed` | 4,500,000 → "4.5 MB"; 12,000,000 → "12 MB" | file cards, Storage page | `#observed frontend/src/lib/format.ts:224` |

## 4. Validations and restrictions

| # | Action | Rule | On violation | Source |
|---|---|---|---|---|
| V-1 | Comment edit | body not empty | `400` on `body` | contract `CommentEditInput` |
| V-2 | Attach drafts | 1–20 ids | `400` | contract `AttachDraftsInput` |
| V-3 | Send by link | `X-Filename` present, percent-encoded UTF-8 | `400` | contract; D15 |
| V-4 | Any upload | the file is not empty; a path in the name is cut to its last part; no type means `application/octet-stream` | `400` for an empty file | contract `Attachment`; TP-066 |
| V-5 | Web save | disabled while an upload runs | control disabled | spec `MarkdownEditor` |
| V-6 | Markdown | raw HTML shows as text; an outside image is a link and is not requested | — | spec AC7 |
| V-7 | Any file action on a project the caller cannot see | invisible | `404` | spec `### Validation & error contract` |

## 5. Journeys and states

| # | Actor · goal | Business outcome, and where it shows | Source |
|---|---|---|---|
| J1 | Member · put a screenshot or recording in a comment | the comment shows it in place, to every reader | spec `### Journeys` |
| J2 | Member · write a new issue with its screenshots in one go | the new issue shows the picture in its description; an abandoned one leaves nothing on disk | spec; AC3 |
| J3 | Member · edit my comment | the change, the new file and "edited · time" | spec |
| J4 | Uploader or Manager · remove a file | gone from Files and disk; the text says "File removed"; the audit trail names it | spec; AC9 |
| J5 | Instance or Company Admin · check disk use | the figures on `/admin/storage` | spec; AC14 |
| J-6 | Member · show others a screenshot in an existing description | every reader sees it where it was pasted | AC1 |
| J-7 | Manager · take down a comment that should not be there | comment and files gone, audit entry | AC11 |
| J-8 | Member · attach from the command line | file on the issue; a comment that plays it; the file fetched back | AC15 |
| J-9 | Member's local assistant · attach by path | file on the issue | AC15 |
| J-10 | Assistant on the hosted MCP · attach | file on the issue through a one-time link | AC16 |
| J-11 | Assistant · look at an issue's screenshot | it sees the picture | AC17 |

**File states**: `DRAFT → ISSUE | ISSUE_COMMENT`; `DRAFT → deleted` (sweep); owned `→ deleted` (remove, comment delete, issue delete). **Illegal**: owned → draft or another owner.
**Link states**: issued → used | expired. Neither comes back.
**Editor upload states**: uploading → in the text | failed (retry, remove) | cancelled.

## 6. Data dictionary

| Field | Required | Range / format | On violation |
|---|---|---|---|
| File | yes | 1 – 104,857,600 bytes | `400` empty, `413` over |
| File name | yes | any; last path segment kept; may be non-ASCII | `400` when a link send has none |
| Content type | no | declared by the client | defaults to `application/octet-stream` |
| `draftIds` | yes | 1–20 UUIDs | `400`; `409` not yours |
| Comment `body` | yes | ≥ 1 character | `400` on `body` |
| Evidence caption (a form field) | no | ≤ 1,048,576 bytes (D23) | `413` |

## 7. Observable implementation notes

- A draft's `url` is empty (D16). A claimed file's is `/issues/{key}/attachments/{id}/content`.
- The web app has a bearer token and no cookie, so it reads bytes itself and shows them from an object URL; a video downloads whole before it plays (OQ5).
- The web app's ordinary request timeout is 60 s (`#observed frontend/src/api/client.ts:418`, `:501`); an upload or download must not be cut by it.
- The lab proxy caps an upload request at 105,000,000 bytes, below the app's 110,100,480 (D20).
- The server's `413` and `507` carry `application/problem+json`; `507`'s `type` is `disk-nearly-full` (D19).

## 8. Connections

**Built from:** docs and code at `b8ef248a` (thin): `docs/business-model/` has no area for tracker issues or comments. Ids `T`, `S`, `I` are local to this basis.

| Id | Trigger or shared thing | Effect to test | On failure | Band |
|---|---|---|---|---|
| T1 | Issue deleted | its and its comments' files and bytes go | refused for children: nothing goes | P1 |
| T2 | Comment deleted | its files go; a text elsewhere naming one reads "File removed" | — | P1 |
| T3 | Hourly sweep | unclaimed drafts past 24 h go, in every company | a late run deletes later (Q-3) | P1 |
| T4 | Project grant removed | uploader, author and link issuer are refused on the next request | — | P1 |
| T5 | Any upload on any surface | disk floor and usage figures | `507`, nothing stored | P1 |
| S1 | File rows, written by cases, evidence, doc pages, artifacts, issues, comments, drafts | usage sums count all of them | — | P1 |
| S2 | The 100 MB limit, held by server, lab proxy, web client | the three agree | a smaller one refuses first | P1 |
| S3 | Text stored before this feature as plain text | now rendered as Markdown (Q-5) | — | P3, open |
| I1 | No file is read or listed outside its company, project or issue | claim, text reference, content address | `404` or ignored | P1 |
| I2 | No file runs script on the product's address | serving and the web renderer | — | P1 |
| I3 | A draft is claimed at most once; a link takes one file | concurrent saves and sends | one wins | P1 |

**KB candidates**: T1–T4 and I1–I3; `docs/business-model/` covers none of them.

## 9. Conditions and risk

| Band | Criteria |
|---|---|
| P1 | AC1–AC3, AC6, AC8–AC13, AC15–AC18; AC4's boundary; AC7's raw HTML and outside image; AC14's figures and its refusal |
| P2 | AC5's rendering variants, layout of the Storage page, editor conveniences |

## Open questions and flags

`OQ1`–`OQ10` are the test plan's (§12) and stand with their assumptions. New from this analysis:

| # | Item | Default the suite follows |
|---|---|---|
| Q-1 | ⚠️ **Conflict.** The web app prints sizes in decimal units (C-6), so a file of exactly 100 MB (104,857,600) reads "105 MB" on its card beside "Files can be up to 100 MB" | the figures as `format.ts` prints them `#observed` |
| Q-2 | ❓ The floor is checked from `Content-Length`, which on a multipart upload includes the envelope. A file leaving exactly 5% would pass by link and be refused by multipart | the exact boundary is driven by link only |
| Q-3 | ❓ AC3 says gone "24 hours later"; an hourly sweep removes it between 24 h and about 25 h. May a draft past 24 h, not yet swept, still be claimed? | gone after the next run; claim not decided |
| Q-4 | ❓ A comment that names a file of the description (or of another comment) resolves only against its own list, so it reads "File removed" though the file exists | none; the case records what happens |
| Q-5 | ❓ Single line breaks in existing plain-text descriptions and comments are one paragraph in Markdown. Are they kept? | none |
| Q-6 | ❓ A file whose name and declared type disagree (`x.svg` sent as `image/png`): picture or card in the web app? | no script and it downloads; picture or card not asserted |
| Q-7 | ❓ A person cannot keep the read and lose `project:contribute`: losing the grant makes them `404`, not `403`. Only a CI credential reaches the `403` | both as written here |
| Q-8 | ❓ A link used at exactly 15:00, or a send started before expiry and finished after | not asserted |
| Q-9 | ❓ AC10 "adds or drops files": takes out, or drags and drops? | both covered |
| Q-10 | ❓ A form field over 1 MiB is refused with the file's sentence ("…limited to 100 MB"), which names the wrong thing (`#observed backend/src/Tcms.Execution/Attachments/EvidenceEndpoints.cs:55`) | `413` asserted, wording not |
| Q-11 | ❓ A file a CI credential attached counts as uploaded by the credential's owner, who may then remove it. Intended? | yes `#assumption` |
