# What was delivered — Files on issues and comments

People and their assistants can now put screenshots, recordings and other files of up to 100 MB into issues and comments, and change or delete comments.

## New — what people can do now
| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1, AC2, AC4 | Members | Paste, drop or pick a file of up to 100 MB into a description, a new issue or a comment, and see it where they put it | [Put a file into a description](../business-model/areas/work.md#put-a-file-into-a-description) |
| AC3 | Members | Paste a screenshot while writing a new issue; if the issue is never created, the file is deleted a day later | [Start an issue with a file](../business-model/areas/work.md#start-an-issue-with-a-file) |
| AC5, AC6 | Everyone on the project | Open pictures full size, play MP4 and WEBM recordings, download anything else; HTML, SVG and XML files only download | [Open, play or download a file](../business-model/areas/work.md#open-play-or-download-a-file) |
| AC7 | Members | Write headings, lists, links, code and tables in Markdown | [Put a file into a description](../business-model/areas/work.md#put-a-file-into-a-description) |
| AC8 | Members | Cut a file's line from a description and still find the file under **Files** | [Rules and limits](../business-model/areas/work.md#rules-and-limits) |
| AC9 | Members, Managers | Remove a file they attached; a Manager removes any file; a CI credential removes none | [Remove a file you attached](../business-model/areas/work.md#remove-a-file-you-attached) |
| AC10 | Members | Edit their own comment, which then shows when it was edited | [Change your own comment](../business-model/areas/work.md#change-your-own-comment) |
| AC11 | Members, Managers | Delete their own comment with its files; a Manager deletes anybody's | [Delete your own comment](../business-model/areas/work.md#delete-your-own-comment) |
| AC12 | Programs that delete issues | Deleting an issue removes its files from the disk; no screen or command deletes an issue | [Rules and limits](../business-model/areas/work.md#rules-and-limits) |
| AC13 | Everyone who uploads | Uploads are refused before the server's disk is full, and nothing of a refused file is stored | [Whether an upload is accepted](../business-model/areas/storage.md#whether-an-upload-is-accepted) |
| AC14 | Instance Admins, Company Admins | See disk use on the new **Storage** page: the whole disk and each company, or one company and its projects | [Watch the server's disk](../business-model/areas/storage.md#watch-the-servers-disk) |
| AC15 | Members, pipeline owners | Attach, list, download and remove files and edit or delete comments from the command line | [Attach and read files from the command line](../business-model/areas/work.md#attach-and-read-files-from-the-command-line) |
| AC15, AC17 | People with assistants | Have the assistant attach a file by its path, and look at pictures of 5 MB or less one by one | [Have your assistant attach and read files](../business-model/areas/work.md#have-your-assistant-attach-and-read-files) |
| AC18 | Every company | Rely on nobody of another company, or without a grant on the project, fetching a file | [Open, play or download a file](../business-model/areas/work.md#open-play-or-download-a-file) |

## Changed — what works differently
| What | Before | Now | Who notices |
|---|---|---|---|
| Largest file, on test cases, run results, pages and artifacts too | 10 MB | 100 MB | Everyone who uploads |
| A nearly full disk | Uploads were not checked | Refused when less than 5% would stay free; copying a test case is not checked | Everyone who uploads |
| Comments | Posted once, never changed | The author edits; the author or a Manager deletes | Everyone |
| Descriptions and comments | Plain text | Markdown, older text included: its single line breaks join into paragraphs | Everyone |
| A downloaded file named with non-English letters | Saved with placeholder characters | Keeps its name | Everyone |
| A caption or similar text sent with an upload | Accepted up to the file limit | Refused above 1 MB | Programs that upload |
| The command line on a request that is too large | Ended as a general failure | Ends as an input error, with exit code 2 | Pipeline owners |

## Not delivered
| Criterion | What was planned | What the product does today |
|---|---|---|
| AC16 | A file sent to an upload link is on the issue | The file is held unsaved until the assistant attaches it in a second step, and is deleted after a day if it does not. It can be attached to any issue of that project. A second file, or a late one, is refused as planned |

## Before large files work in production

The server in front of production is not set up from this repository. Until an operator changes it, it can refuse large files.

```text
Allow 105 MB for these two, and keep the smaller limit for everything else:
  1. file uploads sent as a form (POST with a multipart content type)
  2. files sent with the PUT method to addresses under /api/v1/upload-links/
If that server limits how long a request body may take, allow about 5 minutes for those two.
The lab's file deploy/shanks/Caddyfile shows both settings.
```

- The public address setting, TCMS_BASE_URL, must pass requests on to the server part of the product. Upload links are built on it.
- An upload link is a secret for 15 minutes. Leave that server's access logs off, or hide the end of those link addresses.
- The server part holds an upload over 1 MB in its container's temporary folder. That folder needs room for several 105 MB uploads at once.
- Where that folder shares the disk with stored files, a file needs about twice its size free above the 5% reserve.
- If the front server cuts a slow upload, the web app, command line and assistant report a failed upload. A hand-run curl line prints nothing.
- The upgrade stops if a stored file's owner no longer exists. An operator removes that entry by hand.

## Not checked yet

These were built and tested by automated tests or on a local copy set up like the lab. Nobody has seen them work as below.

- Anything on the lab: it has not had this version, its front server has not been reloaded and it has no new sample data. So the guides have no screenshots.
- Pasting a screenshot copied on the desktop, and dragging a file in from the desktop, by hand.
- Encrypted connections, the lab's public address and production's front server.
- Firefox and Safari.
- The hourly clean-up of unsaved uploads running on its own on a live server.
- A really full disk of a known size.

## Small things to accept or have changed

| What happens | When it shows |
|---|---|
| A file of the largest size reads “105 MB”, and the refusal beside it says 100 MB | Attaching a very large file |
| A file can be left stored but not shown, and still counted on the **Storage** page | Attaching to an issue while somebody deletes it |
| An upload link keeps working for up to 15 minutes | The access that asked for it is revoked |
| The keyboard position is lost | **Play** or **Cancel** on a recording, or **Try again** on a file that did not load |
| A new issue's time panel can read “Not found” for a moment | Seen while testing; this part was not changed |
| The web app's own error reports are refused | Seen while testing; this part was not changed |

## Decisions still open

The test plan asked these ten. None has an answer; this is how the product behaves until there is one.

| Question | Today |
|---|---|
| Should a removed file and an unavailable one read differently? | Both read “File removed” |
| Should the download-only rule reach files on test cases, run results and pages? | The server sends those as before; the web app saves them |
| Should an upload link be tied to one issue? | The sent file can be attached to any issue of the project |
| Which pictures should an assistant see? | PNG, JPEG, GIF and WEBP |
| Is it enough that a recording downloads in full before it plays? | That is how it works |
| What do 100 MB and 5 MB mean? | 104,857,600 and 5,242,880 bytes |
| Should every refusal of a large file use the same words? | The new screens say “Files can be up to 100 MB”; older ones use their own sentence |
| What should a link do when its issue is deleted? | It still takes a file, which is deleted a day later |
| Should unsaved uploads count in disk use? | They count |
| Which browsers are supported? | Only Chrome was walked through by hand |

## Questions this raised
12 new questions for the product owner — in [Work](../business-model/areas/work.md#open-questions) and [Disk space used by files](../business-model/areas/storage.md#open-questions).

## About this document
**Delivered:** 2026-12-20
**Describes:** the product as it was on 2026-12-20

<!-- delivery · plan: 035 · source: documenter @ b4ecdae7 · spec: 2026-12-12-media-on-issues-and-comments · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC17, AC18 · audience: shareable -->
